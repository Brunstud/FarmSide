using System;
using System.Collections.Generic;
using System.Globalization;

namespace FarmSide.Story
{
    /// <summary>
    /// P0: optional body query used by lead (NpcActor; tests: FakeActor). Without it lead simply does not detect a
    /// player walking the wrong way (the distance rules still work).
    /// </summary>
    public interface ILeadActor
    {
        /// <summary>Walking (NavMesh path) distance from the player to an NPCPoint; +Infinity when unknown.</summary>
        float PlayerPathDistanceTo(string pointId);
    }

    /// <summary>
    /// R1: optional body query for waypoints ("lead ... via"): her horizontal distance to an NPCPoint (+Infinity when
    /// unknown). Without it a via point ends when the body reports the arrival.
    /// </summary>
    public interface IWaypointActor
    {
        float DistanceToPoint(string pointId);
    }

    /// <summary>
    /// R2-P1: optional body query for "goto &lt;point&gt; optional": false while the point is missing or not placed yet
    /// (still at the origin, or its placement not confirmed). Without it every point counts as placed.
    /// </summary>
    public interface IPointQuery
    {
        bool IsPointPlaced(string pointId);
    }

    /// <summary>
    /// M1-lite (#009): optional body hook for "lead ... via". Set NextGoalIsVia just before GoToPoint: the body then passes
    /// that waypoint without braking or stopping (and without the final turn). The body clears it when it takes the goal.
    /// </summary>
    public interface IViaGoalActor
    {
        bool NextGoalIsVia { get; set; }
    }

    /// <summary>
    /// Patch J: optional body hook with the global default wait distance of "lead" (NPCMotor.tuning.leadWaitDistance).
    /// Without it (EditMode logic tests) lead falls back to <see cref="Steps.LeadStep.DefaultWait"/>.
    /// </summary>
    public interface ILeadTuningActor
    {
        float LeadWaitDistance { get; }
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// P0: lead &lt;pointId&gt; [near=3] [wait=6] [back=12] [chat=&lt;lineId prefix | id,id,...&gt;] [require=&lt;condition&gt;]
    ///                    [else=lineId] [catchup=lineId] [run]
    /// She walks ahead to the point while the player follows. States (d = her walking distance to the player):
    ///   Advance  d &lt;= near (or still within wait while already advancing): walk to the point; every 8-12 s one random
    ///            chat line (not while another line plays).
    ///   Wait     d &gt; wait, or require is false: stop, face the player; after 3 s (require: 0.5 s) say else= once per wait.
    ///            Back to Advance when d &lt;= near and require holds.
    ///   CatchUp  d &gt; back, or the player's own path distance to the point kept growing for 3 s: run back to 2.5 m of
    ///            the player, say catchup= (default: else=), then Advance. Unreachable for UnreachableTimeout: Wait.
    ///   Arrived  at the point: stand, face the player, finish when d &lt;= near and require holds.
    /// R1 "via": the point is a waypoint (Playtest #006): while advancing, the step finishes as soon as she is within
    /// <see cref="ViaRadius"/> m of it (or arrived), without stopping, turning or waiting, so the next lead / goto takes
    /// over the walk. Falling behind still makes her wait / come back as usual. Default (no via) = an action point.
    /// R2-P1 "timeout=&lt;s&gt;": she gives up on a player who does not follow — once the player has not been within near= m for
    /// that many seconds (the count restarts whenever they are), the step ends where she is and the system key
    /// lead.gave_up is true (false when a lead step finishes normally). Without timeout= she waits as long as it takes.
    /// I-A: each chat line is spoken once per task run (<see cref="TaskRunner.LeadChatPlayed"/>); when the pool is used up she is quiet.
    /// Pausing (director) exits the step like any other: she stops, the line in progress may finish first, the gait is
    /// restored; on resume the step starts again in Advance. While advancing, an unreachable point for
    /// UnreachableTimeout skips the step (same rule as goto).
    /// </summary>
    public sealed class LeadStep : Step
    {
        public const float DefaultNear = 3f, DefaultWait = 5f, DefaultBack = 12f; // P1-04: wait when the player is more than 5 m behind
        public const float CatchUpDistance = 2.5f;
        public const float ChatMinSeconds = 8f, ChatMaxSeconds = 12f;
        public const float WaitElseDelay = 3f, RequireElseDelay = 0.5f;
        public const float WrongWaySeconds = 3f, WrongWayMargin = 0.5f;
        /// <summary>No new catch-up for this long after one ended.</summary>
        public const float CatchUpCooldown = 4f;

        public string PointId;
        public float Near = DefaultNear, Back = DefaultBack;
        float waitOverride = float.NaN;
        /// <summary>wait= from the script (setting it makes it an override); without one: the fallback constant. At runtime use <see cref="EffectiveWait"/>.</summary>
        public float Wait { get => float.IsNaN(waitOverride) ? DefaultWait : waitOverride; set => waitOverride = value; }
        /// <summary>True when the script gave wait= (it beats the global default).</summary>
        public bool HasWaitOverride => !float.IsNaN(waitOverride);

        /// <summary>
        /// Patch J: the wait distance in force: the script's wait= if any, else the body's global default
        /// (NPCMotor.tuning.leadWaitDistance), else the constant. Never above Back (keeps near &lt;= wait &lt; back).
        /// </summary>
        public float EffectiveWait(INpcActor actor)
        {
            float w = HasWaitOverride ? waitOverride
                    : actor is ILeadTuningActor t && t.LeadWaitDistance >= 1f ? t.LeadWaitDistance : DefaultWait;
            return Math.Max(Near, Math.Min(w, Back - 0.1f));
        }
        /// <summary>Explicit chat line ids (chat=a,b,c), or null.</summary>
        public List<string> ChatIds;
        /// <summary>chat=&lt;prefix&gt;: every line id starting with it, or null.</summary>
        public string ChatPrefix;
        public Condition Require;
        public string ElseLine;
        public string CatchUpLine;
        /// <summary>P1-b: missing=&lt;lineId&gt; — said instead of else= while waiting because require= is false (null = else=).</summary>
        public string MissingLine;
        /// <summary>Lead at a run (catch-up always runs).</summary>
        public bool Run;
        /// <summary>R1: waypoint — pass through without stopping (see the class summary).</summary>
        public bool Via;
        /// <summary>R1: a via point counts as passed within this horizontal distance.</summary>
        public const float ViaRadius = 1.5f;
        /// <summary>R2-P1: timeout= seconds (&lt;= 0 = none).</summary>
        public float Timeout;
        /// <summary>R2-P1: system key (read-only, not saved): the last lead step gave up (timeout=).</summary>
        public const string GaveUpKey = "lead.gave_up";

        /// <summary>Random source for chat lines and intervals (tests replace it for determinism).</summary>
        public static Random Random = new Random();

        public enum Phase { Advance, Wait, CatchUp, CatchUpTalk, Arrived }

        sealed class LeadRun
        {
            public Phase Phase;
            public double PhaseStart;
            public double NextChat;
            public string LastChat;
            public bool ElseSaid;
            public bool WaitForRequire;
            public int Handle;
            public bool Issued;
            public double UnreachableSince = -1;
            public double LastCatchUpEnd = -1e9;
            public float RefDistance = float.PositiveInfinity;
            public double RefTime;
            public bool GaitSaved;
            public NpcGait SavedGait;
            public float SavedSpeed;
            /// <summary>R2-P1: since when the player has not been within near (timeout=).</summary>
            public double AwaySince = -1;
            public double Now;
        }

        static LeadRun Run_(StepContext c) => c.State as LeadRun;

        public override StepStatus Enter(StepContext c)
        {
            var r = new LeadRun { RefTime = c.Now };
            c.State = r;
            c.Board.SetSystem(GaveUpKey, StoryValue.From(false));
            if (c.Actor is IGaitActor body)
            {
                r.GaitSaved = true;
                r.SavedGait = body.Gait;
                r.SavedSpeed = body.GaitSpeed;
                if (Run) body.SetGait(NpcGait.Run, body.GaitSpeed);
            }
            ScheduleChat(c, r);
            EnterAdvance(c, r);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            var r = Run_(c);
            if (r == null) return StepStatus.Done;
            if (r.Handle != 0 && !c.Actor.IsSpeaking(r.Handle)) r.Handle = 0;

            float d = c.Actor.PlayerPathDistance;
            bool required = Require == null || Require.Evaluate(c.Board);
            double now = c.Now;

            if (Timeout > 0f)
            {
                if (d <= Near) r.AwaySince = -1;
                else if (r.AwaySince < 0) r.AwaySince = now;
                if (r.AwaySince >= 0 && now - r.AwaySince >= Timeout && r.Handle == 0)
                {
                    StoryLog.Info($"[Story] {Location} lead {PointId}: the player has not followed for {Timeout:0} s; she gives up (lead.gave_up).");
                    c.Actor.StopMoving();
                    c.Board.SetSystem(GaveUpKey, StoryValue.From(true));
                    return StepStatus.Done;
                }
            }

            switch (r.Phase)
            {
                case Phase.Advance:
                {
                    if (!required) { EnterWait(c, r, true); break; }
                    if (ShouldCatchUp(c, r, d)) { EnterCatchUp(c, r); break; }
                    if (d > EffectiveWait(c.Actor)) { EnterWait(c, r, false); break; }

                    var status = c.Actor.MoveStatus;
                    if (Via && (status == MoveStatus.Arrived ||
                                (c.Actor is IWaypointActor way && way.DistanceToPoint(PointId) <= ViaRadius)))
                    {
                        StoryLog.Info($"[Story] {Location} lead: passed '{PointId}' (via).");
                        return StepStatus.Done;
                    }
                    if (status == MoveStatus.Arrived) { EnterArrived(c, r); break; }
                    if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
                    {
                        if (r.UnreachableSince < 0) r.UnreachableSince = now;
                        if (now - r.UnreachableSince >= c.Runner.UnreachableTimeout)
                        {
                            StoryLog.Warn($"[Story] {Location} '{Source}': '{PointId}' not reachable for {c.Runner.UnreachableTimeout:0} s, skipping the step.");
                            c.Actor.StopMoving();
                            return StepStatus.Done;
                        }
                    }
                    else r.UnreachableSince = -1;

                    if (now >= r.NextChat && r.Handle == 0) Chat(c, r);
                    break;
                }

                case Phase.Wait:
                {
                    if (ShouldCatchUp(c, r, d)) { EnterCatchUp(c, r); break; }
                    if (required && d <= Near) { EnterAdvance(c, r); break; }
                    r.WaitForRequire = !required;
                    float delay = r.WaitForRequire ? RequireElseDelay : WaitElseDelay;
                    if (!r.ElseSaid && now - r.PhaseStart >= delay && r.Handle == 0)
                    {
                        r.ElseSaid = true;
                        Say(c, r, r.WaitForRequire && MissingLine != null ? MissingLine : ElseLine);
                    }
                    break;
                }

                case Phase.CatchUp:
                {
                    var status = c.Actor.MoveStatus;
                    if (status == MoveStatus.Arrived)
                    {
                        RestoreGait(c, r, Run);
                        c.Actor.Face(TargetNames.Player);
                        r.Phase = Phase.CatchUpTalk;
                        r.PhaseStart = now;
                        Say(c, r, CatchUpLine ?? ElseLine);
                        break;
                    }
                    if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
                    {
                        if (r.UnreachableSince < 0) r.UnreachableSince = now;
                        if (now - r.UnreachableSince >= c.Runner.UnreachableTimeout)
                        {
                            StoryLog.Warn($"[Story] {Location} lead: cannot reach the player for {c.Runner.UnreachableTimeout:0} s, waiting instead.");
                            RestoreGait(c, r, Run);
                            r.LastCatchUpEnd = now;
                            EnterWait(c, r, !required);
                            break;
                        }
                    }
                    else r.UnreachableSince = -1;
                    break;
                }

                case Phase.CatchUpTalk:
                    if (r.Handle == 0)
                    {
                        r.LastCatchUpEnd = now;
                        ResetWrongWay(c, r);
                        EnterAdvance(c, r);
                    }
                    break;

                case Phase.Arrived:
                    if (required && d <= Near) return StepStatus.Done;
                    if (!required && !r.ElseSaid && now - r.PhaseStart >= RequireElseDelay && r.Handle == 0)
                    {
                        r.ElseSaid = true;
                        Say(c, r, MissingLine ?? ElseLine);
                    }
                    break;
            }
            r.Now = now;
            c.WaitReason = Describe(r, d, required);
            return StepStatus.Running;
        }

        string Describe(LeadRun r, float d, bool required)
        {
            string text = DescribePhase(r, d, required);
            if (Timeout > 0f && r.AwaySince >= 0) text += $" · gives up in {Math.Max(0, Timeout - (r.Now - r.AwaySince)):0} s";
            return text;
        }

        string DescribePhase(LeadRun r, float d, bool required)
        {
            switch (r.Phase)
            {
                case Phase.Advance: return $"lead {PointId}{(Via ? " (via)" : "")}: advancing (player {Format(d)})";
                case Phase.Wait: return $"lead {PointId}: waiting ({(required ? "player " + Format(d) : "require " + Require)})";
                case Phase.CatchUp: return $"lead {PointId}: running back to the player ({Format(d)})";
                case Phase.CatchUpTalk: return $"lead {PointId}: talking after catching up";
                default: return $"lead {PointId}: arrived, waiting for the player ({(required ? Format(d) : "require " + Require)})";
            }
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            var r = Run_(c);
            if (interrupted)
            {
                c.Actor.StopMoving();
                if (r != null && r.Handle != 0 && c.Actor.IsSpeaking(r.Handle)) c.Actor.StopSpeaking();
            }
            if (r != null) RestoreGait(c, r, false);
        }

        // Let a line finish before a graceful pause (P2 rule).
        public override bool CanPauseNow(StepContext c)
        {
            var r = Run_(c);
            return r == null || r.Handle == 0 || !c.Actor.IsSpeaking(r.Handle);
        }

        public override void CollectRefs(StoryRefs refs)
        {
            refs.Point(PointId, this);
            if (!string.IsNullOrEmpty(ElseLine)) refs.Line(ElseLine, this);
            if (!string.IsNullOrEmpty(CatchUpLine)) refs.Line(CatchUpLine, this);
            if (!string.IsNullOrEmpty(MissingLine)) refs.Line(MissingLine, this);
            if (ChatIds != null) foreach (var id in ChatIds) refs.Line(id, this);
            refs.Read(Require, File, Line);
        }

        // ------------------------------------------------------------------ phases

        void EnterAdvance(StepContext c, LeadRun r)
        {
            r.Phase = Phase.Advance;
            r.PhaseStart = c.Now;
            r.UnreachableSince = -1;
            c.Actor.Face(TargetNames.None);
            if (c.Actor is IViaGoalActor viaBody) viaBody.NextGoalIsVia = Via;   // a via point is passed, not stopped at
            c.Actor.GoToPoint(PointId);
            if (c.Now >= r.NextChat) ScheduleChat(c, r);
        }

        void EnterWait(StepContext c, LeadRun r, bool forRequire)
        {
            r.Phase = Phase.Wait;
            r.PhaseStart = c.Now;
            r.ElseSaid = false;
            r.WaitForRequire = forRequire;
            c.Actor.StopMoving();
            c.Actor.Face(TargetNames.Player);
            StoryLog.Info($"[Story] {Location} lead: waiting for the player ({(forRequire ? "require " + Require : "too far")}).");
        }

        void EnterCatchUp(StepContext c, LeadRun r)
        {
            r.Phase = Phase.CatchUp;
            r.PhaseStart = c.Now;
            r.UnreachableSince = -1;
            if (c.Actor is IGaitActor body) body.SetGait(NpcGait.Run, body.GaitSpeed);
            c.Actor.Approach(TargetNames.Player, CatchUpDistance);
            StoryLog.Info($"[Story] {Location} lead: running back to the player.");
        }

        void EnterArrived(StepContext c, LeadRun r)
        {
            r.Phase = Phase.Arrived;
            r.PhaseStart = c.Now;
            r.ElseSaid = false;
            c.Actor.Face(TargetNames.Player);
            StoryLog.Info($"[Story] {Location} lead: arrived at '{PointId}', waiting for the player.");
        }

        bool ShouldCatchUp(StepContext c, LeadRun r, float d)
        {
            if (c.Now - r.LastCatchUpEnd < CatchUpCooldown) return false;
            if (d > Back && !float.IsInfinity(d)) return true;
            if (!(c.Actor is ILeadActor nav)) return false;
            float toTarget = nav.PlayerPathDistanceTo(PointId);
            if (float.IsInfinity(toTarget) || float.IsNaN(toTarget)) return false;
            if (toTarget <= r.RefDistance)
            {
                r.RefDistance = toTarget;
                r.RefTime = c.Now;
                return false;
            }
            return toTarget > r.RefDistance + WrongWayMargin && c.Now - r.RefTime >= WrongWaySeconds;
        }

        static void ResetWrongWay(StepContext c, LeadRun r)
        {
            r.RefDistance = float.PositiveInfinity;
            r.RefTime = c.Now;
        }

        void RestoreGait(StepContext c, LeadRun r, bool keepRun)
        {
            if (!r.GaitSaved || !(c.Actor is IGaitActor body)) return;
            if (keepRun) body.SetGait(NpcGait.Run, r.SavedSpeed);
            else body.SetGait(r.SavedGait, r.SavedSpeed);
        }

        // ------------------------------------------------------------------ lines

        void ScheduleChat(StepContext c, LeadRun r)
        {
            double span;
            lock (Random) span = ChatMinSeconds + Random.NextDouble() * (ChatMaxSeconds - ChatMinSeconds);
            r.NextChat = c.Now + span;
        }

        void Chat(StepContext c, LeadRun r)
        {
            var pool = ChatPool(c);
            ScheduleChat(c, r);
            // I-A: every chat line is spoken once per task run (never again after a pause / resume or on the next leg)
            var played = c.Runner?.LeadChatPlayed;
            if (played != null) pool.RemoveAll(played.Contains);
            if (pool.Count == 0) return;
            if (pool.Count > 1 && r.LastChat != null) pool.Remove(r.LastChat);
            string id;
            lock (Random) id = pool[Random.Next(pool.Count)];
            r.LastChat = id;
            if (Say(c, r, id)) played?.Add(id);
        }

        /// <summary>Chat lines available now (explicit ids, or every line whose id starts with the prefix).</summary>
        public List<string> ChatPool(StepContext c)
        {
            var pool = new List<string>();
            if (ChatIds != null) pool.AddRange(ChatIds);
            else if (!string.IsNullOrEmpty(ChatPrefix) && c.Library != null)
                foreach (var line in c.Library.Lines.All)
                    if (line.Id.StartsWith(ChatPrefix, StringComparison.Ordinal)) pool.Add(line.Id);
            return pool;
        }

        static bool Say(StepContext c, LeadRun r, string lineId)
        {
            if (string.IsNullOrEmpty(lineId)) return false;
            if (!c.Actor.Say(lineId, out int handle)) return false;
            r.Handle = handle;
            return true;
        }

        static string Format(float d) => float.IsInfinity(d) ? "no player" : d.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        /// <summary>Current phase (debug / tests), or null when the step is not running.</summary>
        public static Phase? PhaseOf(StepContext c) => (c.State as LeadRun)?.Phase;
    }
}
