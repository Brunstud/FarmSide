namespace FarmSide.Story
{
    /// <summary>B2: body postures. Stand is the normal locomotion state.</summary>
    public enum NpcPose { Stand, Sit, Lie }

    public enum NpcHand { Right, Left }

    /// <summary>
    /// V0.2 B04: Kuri is left-handed (every clip was edited to left-hand actions). The one place that says which hand
    /// "hold" / "receive" use by default and which hand the danger tea, the knife and the clean-up look at.
    /// </summary>
    public static class NpcHands
    {
        public const NpcHand Dominant = NpcHand.Left;
    }

    /// <summary>
    /// B2: optional body capability for "pose" (NpcActor; tests: FakeActor). While sitting / lying she cannot walk:
    /// the next movement command stands her up first.
    /// </summary>
    public interface IPoseActor
    {
        NpcPose Pose { get; }
        /// <summary>True while aligning to the point, sitting / lying down or standing up.</summary>
        bool PoseChanging { get; }
        /// <summary>Enter the pose. pointId: align to the point's position and forward first (null = where she stands).</summary>
        bool SetPose(NpcPose pose, string pointId);
    }

    /// <summary>B2: optional capability for hold / release (hand attach points on the humanoid hand bones).</summary>
    public interface IHoldActor
    {
        /// <summary>Put a prop in her hand: an item id (ItemCatalog), a Resources prefab path or a scene object name.</summary>
        bool Hold(string prop, NpcHand hand);
        /// <summary>Let go of what the hand holds. False when it was empty.</summary>
        bool Release(NpcHand hand);
        /// <summary>Item id / name in the hand, or null.</summary>
        string HeldIn(NpcHand hand);
    }

    /// <summary>
    /// B2: optional capability for "receive": she reaches out (faces the player, open hand) and a receive zone near her hand
    /// takes a matching item from the player. The body raises gift:&lt;itemId&gt; when it gets the item.
    /// </summary>
    public interface IReceiveActor
    {
        void BeginReceive(string itemId, NpcHand hand);
        void EndReceive();
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// B2: pose sit|lie|stand [at=&lt;pointId&gt;]. With at=: walk to the point (standing up first if needed), then align to
    /// its position and forward and enter the pose. "pose stand" stands up where she is. Finishes when the body has
    /// settled. Bodies without <see cref="IPoseActor"/> just play the animation tag (warned once).
    /// </summary>
    public sealed class PoseStep : Step
    {
        public NpcPose Pose;
        public string PointId;
        /// <summary>Safety limit for the sit-down / stand-up animation (seconds).</summary>
        public const float SettleTimeout = 8f;
        /// <summary>N2: the same with a real seat (walking to it, chairs and the sit / lie clip included).</summary>
        public const float SeatSettleTimeout = 45f;

        static bool warned;

        public static string Tag(NpcPose pose) => pose == NpcPose.Sit ? "sit" : pose == NpcPose.Lie ? "lie" : "stand";

        public override StepStatus Enter(StepContext c)
        {
            if (!(c.Actor is IPoseActor body))
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} pose: this NPC body has no postures (no IPoseActor); playing 'anim {Tag(Pose)}'.");
                warned = true;
                if (PointId != null && Pose != NpcPose.Stand) { c.Counter = 0; c.Actor.GoToPoint(PointId); return Tick(c); }
                c.Actor.PlayAction(Tag(Pose));
                return StepStatus.Done;
            }
            if (body.Pose == Pose && !body.PoseChanging) return StepStatus.Done;   // already in that pose
            if (PointId != null && Pose != NpcPose.Stand && !HasSeat(c))
            {
                c.Counter = 0;   // walking (a movement command stands her up first)
                c.Actor.GoToPoint(PointId);
                return Tick(c);
            }
            Begin(c, body, PointId);
            return Tick(c);
        }

        bool HasSeat(StepContext c) => PointId != null && c.Actor is ISeatActor s && s.HasSeat(Pose, PointId);

        void Begin(StepContext c, IPoseActor body, string point)
        {
            c.Counter = 1;   // posing
            c.TimerStart = c.Now;
            // Q3: which branch this pose takes (seat sequence or the plain slide-and-trigger pose)
            StoryLog.Info($"[Story] {Location} pose {Tag(Pose)}{(point != null ? " at=" + point : "")}: " +
                          (Pose == NpcPose.Stand ? "standing up" : PoseRules.UsesSeat(Pose, point, HasSeat(c)) ? "seat sequence (NpcSeatController)" : "plain pose (no placed SeatPoint for this point)"));
            if (!body.SetPose(Pose, point)) StoryLog.Warn($"[Story] {Location} pose {Tag(Pose)}: the body refused (no animator state?), continuing.");
        }

        public override StepStatus Tick(StepContext c)
        {
            var body = c.Actor as IPoseActor;
            if (c.Counter == 0)
            {
                var status = MoveWait.Tick(c, this, "walking to " + PointId + " to " + Tag(Pose));
                if (status == StepStatus.Running) return status;
                if (body == null) { c.Actor.PlayAction(Tag(Pose)); return StepStatus.Done; }
                bool arrived = c.Actor.MoveStatus == MoveStatus.Arrived;
                if (!arrived) StoryLog.Warn($"[Story] {Location} pose: '{PointId}' not reached; posing where she stands.");
                Begin(c, body, arrived ? PointId : null);
            }
            if (body == null || !body.PoseChanging) return StepStatus.Done;
            float limit = PoseRules.SettleLimit(Pose, HasSeat(c));
            if (c.Now - c.TimerStart > limit)
            {
                StoryLog.Warn($"[Story] {Location} pose {Tag(Pose)}: still changing after {limit:0} s, continuing.");
                // Q3: a get-up that never ends must not leave her half-lying while the next step walks: up at once
                if (PoseRules.ForceStandOnTimeout(Pose) && c.Actor is IForceStandActor force) force.ForceStandNow("pose stand timeout");
                return StepStatus.Done;
            }
            c.WaitReason = Pose == NpcPose.Stand ? "standing up" : Pose == NpcPose.Sit ? "sitting down" : "lying down";
            return StepStatus.Running;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted && (c.Counter == 0 || (c.Actor is ISeatActor s && s.SeatWalking))) c.Actor.StopMoving();
        }

        public override void CollectRefs(StoryRefs refs)
        {
            if (PointId != null) refs.Point(PointId, this);
        }
    }

    /// <summary>B2: hold &lt;propPrefabOrId&gt; [hand=right|left] (default: her dominant hand, <see cref="NpcHands.Dominant"/>).</summary>
    public sealed class HoldStep : Step
    {
        public string Prop;
        public NpcHand Hand = NpcHands.Dominant;
        static bool warned;

        public override StepStatus Enter(StepContext c)
        {
            if (c.Actor is IHoldActor body)
            {
                if (!body.Hold(Prop, Hand)) StoryLog.Warn($"[Story] {Location} hold: '{Prop}' not found (item id / Resources prefab / scene object), continuing.");
            }
            else
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} hold: this NPC body has no hand attach points (no IHoldActor); ignored.");
                warned = true;
            }
            return StepStatus.Done;
        }
    }

    /// <summary>B2: release [hand=right|left|both] (default both).</summary>
    public sealed class ReleaseStep : Step
    {
        /// <summary>Null = both hands.</summary>
        public NpcHand? Hand;

        public override StepStatus Enter(StepContext c)
        {
            if (c.Actor is IHoldActor body)
            {
                if (Hand.HasValue) body.Release(Hand.Value);
                else { body.Release(NpcHand.Right); body.Release(NpcHand.Left); }
            }
            return StepStatus.Done;
        }
    }

    /// <summary>
    /// B2: receive &lt;itemId&gt; [hand=right|left] [timeout=s] [else=lineId] [nudges=n] [must]
    /// (also "receive &lt;itemId&gt; &lt;timeout&gt; [elseLine]"). She reaches out; the body's receive zone takes a matching
    /// item from the player's hand, attaches it to hers and raises gift:&lt;itemId&gt;, which finishes the step (the debug
    /// panel can raise it too). Nudges like wait_signal; with "must" she keeps waiting after the last nudge.
    /// </summary>
    public sealed class ReceiveStep : NudgeWaitStep, ISignalWait
    {
        public string ItemId;
        public NpcHand Hand = NpcHands.Dominant;
        public bool Must;

        public const string GiftPrefix = "gift:";
        public string WaitPattern => GiftPrefix + ItemId;
        public override bool WantsSignals => true;
        protected override bool KeepWaitingAfterNudges => Must;
        protected override bool AnswersClicks => true;

        public override StepStatus Enter(StepContext c)
        {
            (c.Actor as IReceiveActor)?.BeginReceive(ItemId, Hand);
            return base.Enter(c);
        }

        protected override bool Satisfied(StepContext c) => c.Flag;
        protected override string Describe(StepContext c) => $"receive {ItemId} ({Hand.ToString().ToLowerInvariant()} hand)";

        public override void OnSignal(StepContext c, string signal)
        {
            if (c.Flag || signal != WaitPattern) return;
            c.Flag = true;
            StoryLog.Info($"[Story] {Location} received '{ItemId}'.");
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            (c.Actor as IReceiveActor)?.EndReceive();
            base.Exit(c, interrupted);
        }

        public override void CollectRefs(StoryRefs refs)
        {
            base.CollectRefs(refs);
            refs.EmitSignal(WaitPattern, this);
        }
    }
}
