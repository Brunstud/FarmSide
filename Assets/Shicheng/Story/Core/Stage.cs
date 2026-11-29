using System.Globalization;

namespace FarmSide.Story
{
    /// <summary>
    /// P1-b: optional body capability for "offstage" / "onstage" (NpcActor; tests: FakeActor). While offstage she is
    /// hidden: renderers and colliders off, NavMeshAgent off, no routine and no reaction that needs her body (Director).
    /// </summary>
    public interface IStageActor
    {
        /// <summary>True while hidden.</summary>
        bool IsOffstage { get; }

        /// <summary>True while a hide was requested and waits until the player cannot see her.</summary>
        bool OffstagePending { get; }

        /// <summary>Hide as soon as she is out of the player's view (at once when she already is).</summary>
        void GoOffstage();

        /// <summary>Show her again where she is (also cancels a pending hide). Does nothing when she is on stage.</summary>
        void ComeOnstage();
    }

    /// <summary>
    /// P1-b: optional body capability for "wait_gaze": how far (degrees) her head is from the centre of the player's view.
    /// </summary>
    public interface IGazeActor
    {
        /// <summary>Angle between the player's view direction and the line to her head; 180 with no player or while offstage.</summary>
        float PlayerGazeAngle { get; }
    }

    /// <summary>P1-b: stage helpers shared by the steps, the Director and the runtime.</summary>
    public static class Stage
    {
        /// <summary>Read-only blackboard key (system write, not saved): true while she is offstage or about to hide.</summary>
        public const string OffstageKey = "npc.offstage";

        /// <summary>Hidden, or a hide is pending (she is leaving the stage).</summary>
        public static bool IsOffstage(INpcActor actor) => actor is IStageActor s && (s.IsOffstage || s.OffstagePending);

        /// <summary>Actually hidden right now.</summary>
        public static bool IsHidden(INpcActor actor) => actor is IStageActor s && s.IsOffstage;

        /// <summary>Write npc.offstage (system write).</summary>
        public static void Mirror(Blackboard board, INpcActor actor)
        {
            if (board == null) return;
            bool off = IsOffstage(actor);
            if (!board.TryGet(OffstageKey, out var current) || current.AsBool != off)
                board.SetSystem(OffstageKey, StoryValue.From(off));
        }
    }

    /// <summary>
    /// P1-b: "does she see the player right now" for the on_see= option of goto / approach. Reads the NPC state's vision
    /// flag (player_out_of_sight: her 110 degree / 15 m cone with a clear line of sight, NpcStatsConfig visionAngle /
    /// visionRange). Never while hidden. Debug: the system key debug.sees_player = true counts as one sighting (consumed).
    /// </summary>
    public static class SightWatch
    {
        /// <summary>The NPC state flag written every frame by NpcDirector (false = she sees the player).</summary>
        public const string OutOfSightKey = "player_out_of_sight";

        /// <summary>Debug panel: one forced sighting (system key, consumed by the step that reacts to it, not saved).</summary>
        public const string DebugKey = "debug.sees_player";

        public static bool Sees(Blackboard board, INpcActor actor)
        {
            if (board == null) return false;
            if (board.GetBool(DebugKey)) return true;
            if (Stage.IsHidden(actor)) return false;
            return board.TryGet(OutOfSightKey, out var v) && !v.AsBool;   // no key = no vision data = not seen
        }

        /// <summary>
        /// Shared by goto / approach: when she sees the player, stop walking and call the on_see task (the step then
        /// ends; the script continues after it once the task returns). Returns true when it fired.
        /// </summary>
        internal static bool Fire(StepContext c, Step step, string taskId)
        {
            if (string.IsNullOrEmpty(taskId) || !Sees(c.Board, c.Actor)) return false;
            bool debug = c.Board.GetBool(DebugKey);
            if (debug) c.Board.SetSystem(DebugKey, StoryValue.From(false));
            var task = c.Library != null ? c.Library.Find(taskId) : null;
            if (task == null)
            {
                StoryLog.Warn($"[Story] {step.Location} on_see: task '{taskId}' not found; she keeps walking.");
                return false;
            }
            c.Actor.StopMoving();
            c.CallTask = task;
            StoryLog.Info($"[Story] {step.Location} she sees the player{(debug ? " (debug)" : "")} -> call '{taskId}'");
            return true;
        }
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// P1-b: offstage — she leaves the stage: once her current walk is over she hides as soon as the player cannot see
    /// her (renderers, colliders and the NavMeshAgent off; no routine and no body reaction meanwhile). The step does not
    /// wait for the hide itself, so the story goes on (e.g. the player's investigation). Bodies without
    /// <see cref="IStageActor"/> stay visible (warned once).
    /// </summary>
    public sealed class OffstageStep : Step
    {
        static bool warned;

        public override StepStatus Enter(StepContext c) => Tick(c);

        public override StepStatus Tick(StepContext c)
        {
            if (!(c.Actor is IStageActor stage))
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} offstage: this NPC body cannot hide (no IStageActor); she stays visible.");
                warned = true;
                return StepStatus.Done;
            }
            if (c.Actor.MoveStatus == MoveStatus.Moving)
            {
                c.WaitReason = "offstage: finishing her walk first";
                return StepStatus.Running;
            }
            stage.GoOffstage();
            Stage.Mirror(c.Board, c.Actor);
            StoryLog.Info($"[Story] {Location} offstage: she hides as soon as the player cannot see her{(stage.IsOffstage ? " (hidden now)" : "")}.");
            return StepStatus.Done;
        }
    }

    /// <summary>
    /// P1-b: onstage &lt;pointId&gt; [face=player|point] [onlyUnseen=true|false] — she comes back: warp to the point and
    /// show her again. Same view rule as warp (B1): only while neither the point nor (when she is visible) her current
    /// place is in the player's view; retried every 0.25 s. After <see cref="MaxWait"/> s a hidden body appears anyway
    /// (warning; she must come back), a visible one walks there (like warp). Bodies without IStageActor behave like warp.
    /// </summary>
    public sealed class OnstageStep : Step
    {
        public const float RetryInterval = 0.25f;
        public const float MaxWait = 15f;

        public string PointId;
        public bool FacePlayer;
        public bool OnlyUnseen = true;

        // c.Flag = walking fallback; c.ValueA = next retry time.
        public override StepStatus Enter(StepContext c)
        {
            c.TimerStart = c.Now;
            c.ValueA = c.Now;
            return Attempt(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            if (c.Flag) return MoveWait.Tick(c, this, "walking to " + PointId + " (onstage fallback)");
            if (c.Now < c.ValueA) return StepStatus.Running;
            return Attempt(c);
        }

        StepStatus Attempt(StepContext c)
        {
            var warp = c.Actor as IWarpActor;
            bool hidden = Stage.IsHidden(c.Actor);
            double waited = c.Now - c.TimerStart;
            bool unseen = !OnlyUnseen || warp == null || warp.IsOutOfPlayerView(PointId);
            if (unseen) return Show(c, warp);
            if (waited >= MaxWait)
            {
                if (hidden)
                {
                    StoryLog.Warn($"[Story] {Location} onstage '{PointId}': the player kept looking for {MaxWait:0} s; she appears anyway.");
                    return Show(c, warp);
                }
                StoryLog.Warn($"[Story] {Location} onstage '{PointId}': the player kept looking for {MaxWait:0} s; walking there instead.");
                return Walk(c);
            }
            c.ValueA = c.Now + RetryInterval;
            c.WaitReason = $"onstage {PointId}: waiting until unseen ({waited:0.0}/{MaxWait:0} s)";
            return StepStatus.Running;
        }

        StepStatus Show(StepContext c, IWarpActor warp)
        {
            bool wasOff = Stage.IsOffstage(c.Actor);
            if (c.Actor is IStageActor stage) stage.ComeOnstage();
            Stage.Mirror(c.Board, c.Actor);
            bool placed = false;
            if (warp != null)
            {
                WarpContext.Begin(WarpReason.Onstage);
                try { placed = warp.WarpToPoint(PointId, FacePlayer); }
                finally { WarpContext.End(); }
            }
            if (!placed)
            {
                StoryLog.Warn($"[Story] {Location} onstage: could not warp to '{PointId}'; walking there.");
                return Walk(c);
            }
            StoryLog.Info($"[Story] {Location} onstage at '{PointId}'{(wasOff ? "" : " (she was not offstage)")}.");
            return StepStatus.Done;
        }

        StepStatus Walk(StepContext c)
        {
            if (c.Actor is IStageActor stage) stage.ComeOnstage();
            Stage.Mirror(c.Board, c.Actor);
            c.Flag = true;
            c.TimerStart = -1;
            c.Actor.GoToPoint(PointId);
            if (FacePlayer) c.Actor.Face(TargetNames.Player);
            return MoveWait.Tick(c, this, "walking to " + PointId + " (onstage fallback)");
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted && c.Flag) c.Actor.StopMoving();
        }

        public override void CollectRefs(StoryRefs refs) => refs.Point(PointId, this);
    }

    /// <summary>
    /// P1-b: wait_gaze [angle=20] [hold=0.5] [timeout=s] [else=lineId] [nudges=n] — waits until the player looks at her
    /// (her head within angle degrees of the centre of the player's view for hold seconds). Used for the silences of the
    /// fireside talk: "wait 5" + "wait_gaze timeout=5" = 5-10 s of silence that a look ends early. Bodies without
    /// <see cref="IGazeActor"/> finish at once (warned once).
    /// </summary>
    public sealed class WaitGazeStep : NudgeWaitStep
    {
        public const float DefaultAngle = 20f;
        public const float DefaultHold = 0.5f;

        public float Angle = DefaultAngle;
        public float Hold = DefaultHold;

        static bool warned;

        // c.ValueA = time the look started, c.ValueB = 1 while looking.
        protected override bool Satisfied(StepContext c)
        {
            if (!(c.Actor is IGazeActor gaze))
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} wait_gaze: this NPC body cannot tell where the player looks (no IGazeActor); continuing.");
                warned = true;
                return true;
            }
            if (gaze.PlayerGazeAngle > Angle)
            {
                c.ValueB = 0;
                return false;
            }
            if (c.ValueB < 0.5)
            {
                c.ValueB = 1;
                c.ValueA = c.Now;
            }
            return c.Now - c.ValueA >= Hold - 1e-6;
        }

        protected override string Describe(StepContext c)
        {
            string now = c.Actor is IGazeActor g ? g.PlayerGazeAngle.ToString("0", CultureInfo.InvariantCulture) + "°" : "?";
            return $"wait gaze within {Angle.ToString("0.#", CultureInfo.InvariantCulture)}° (now {now})";
        }
    }
}
