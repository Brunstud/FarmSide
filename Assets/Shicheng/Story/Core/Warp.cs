using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// B1 patch: optional body capability for the "warp" command (NpcActor; tests: FakeActor). Bodies without it
    /// walk to the point instead (the step warns once).
    /// </summary>
    public interface IWarpActor
    {
        /// <summary>
        /// True when neither her current position nor the NPCPoint is inside the player's view
        /// (<see cref="ViewCone.HalfAngle"/> cone with a clear line of sight). True when there is no player.
        /// </summary>
        bool IsOutOfPlayerView(string pointId);

        /// <summary>Teleport onto the point (NavMeshAgent.Warp). facePlayer: turn to the player; otherwise take the point's forward. False = failed.</summary>
        bool WarpToPoint(string pointId, bool facePlayer);
    }

    /// <summary>B1 patch: the player's view cone used by "warp ... onlyUnseen" (pure maths; the body adds the line-of-sight test).</summary>
    public static class ViewCone
    {
        /// <summary>Half angle of the cone around the head's forward (so the cone is 110 degrees wide).</summary>
        public const float HalfAngle = 55f;

        /// <summary>True when target lies within the cone around forward, seen from head.</summary>
        public static bool Contains(Vector3 head, Vector3 forward, Vector3 target, float halfAngle = HalfAngle)
        {
            Vector3 to = target - head;
            if (to.sqrMagnitude < 1e-6f || forward.sqrMagnitude < 1e-6f) return true;   // on top of the player
            return Vector3.Angle(forward, to) <= halfAngle;
        }
    }

    /// <summary>
    /// B1 patch: pure detector behind PlayerGazeProbe. Feed it the camera pitch (degrees, positive = looking up) every frame.
    /// Fires once after the pitch stayed &gt;= TriggerAngle for HoldSeconds without a break (dropping below TriggerAngle
    /// restarts the hold). After firing it stays latched until the pitch drops below ResetAngle; then the timer starts over
    /// and it can fire again.
    /// </summary>
    public sealed class LookUpDetector
    {
        public float TriggerAngle = 45f;
        public float ResetAngle = 30f;
        public float HoldSeconds = 3f;

        float held;
        bool armed = true;

        /// <summary>Seconds the pitch has been held above the trigger angle.</summary>
        public float Held => held;

        /// <summary>True while a fired detection waits for the pitch to drop below the reset angle.</summary>
        public bool Latched => !armed;

        public void Reset()
        {
            held = 0f;
            armed = true;
        }

        /// <summary>Returns true on the frame the signal should fire.</summary>
        public bool Update(float pitchDegrees, float dt)
        {
            if (!armed)
            {
                if (pitchDegrees < ResetAngle) armed = true;   // look below 30 degrees to re-arm
                held = 0f;
                return false;
            }
            if (pitchDegrees >= TriggerAngle)
            {
                held += dt;
                if (held + 1e-4f >= HoldSeconds)   // epsilon: 30 x 0.1 s must count as 3 s
                {
                    armed = false;
                    held = 0f;
                    return true;
                }
            }
            else
            {
                held = 0f;
            }
            return false;
        }

        /// <summary>Camera pitch in degrees from its forward vector (positive = up).</summary>
        public static float PitchOf(Vector3 forward) =>
            Mathf.Asin(Mathf.Clamp(forward.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// B1 patch: warp &lt;pointId&gt; [face=player|point] [onlyUnseen=true|false]
    /// Teleports her onto the point (NavMeshAgent.Warp). face=point (default) takes the point's forward, face=player turns to
    /// the player. With onlyUnseen=true (default) she only warps while neither she nor the target point is in the player's
    /// view; otherwise it retries every 0.25 s for up to 5 s, then warns and walks there instead. onlyUnseen=false warps at
    /// once (e.g. behind a black screen).
    /// </summary>
    public sealed class WarpStep : Step
    {
        public const float RetryInterval = 0.25f;
        public const float MaxWait = 5f;

        public string PointId;
        public bool FacePlayer;
        public bool OnlyUnseen = true;
        /// <summary>N1: why she teleports (reason=Day1Morning ...). Unspecified is reported as an error in development builds.</summary>
        public WarpReason Reason = WarpReason.Unspecified;

        static bool warned;

        // c.Flag = walking fallback is active; c.ValueA = next retry time.
        public override StepStatus Enter(StepContext c)
        {
            if (!(c.Actor is IWarpActor body))
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} warp: this NPC body cannot warp (no IWarpActor); walking to '{PointId}'.");
                warned = true;
                return StartWalking(c);
            }
            c.TimerStart = c.Now;
            c.ValueA = c.Now;
            return Attempt(c, body);
        }

        public override StepStatus Tick(StepContext c)
        {
            if (c.Flag) return MoveWait.Tick(c, this, "walking to " + PointId + " (warp fallback)");
            if (!(c.Actor is IWarpActor body)) return StartWalking(c);
            if (c.Now < c.ValueA && c.Now - c.TimerStart < MaxWait) return StepStatus.Running;   // retry every 0.25 s; the 5 s limit is exact
            return Attempt(c, body);
        }

        StepStatus Attempt(StepContext c, IWarpActor body)
        {
            double waited = c.Now - c.TimerStart;
            if (!OnlyUnseen || body.IsOutOfPlayerView(PointId))
            {
                WarpContext.Begin(Reason);
                bool placed;
                try { placed = body.WarpToPoint(PointId, FacePlayer); }
                finally { WarpContext.End(); }
                if (placed) return StepStatus.Done;
                StoryLog.Warn($"[Story] {Location} warp to '{PointId}' failed; walking there instead.");
                return StartWalking(c);
            }
            if (waited >= MaxWait)
            {
                StoryLog.Warn($"[Story] {Location} warp to '{PointId}': the player kept looking for {MaxWait:0} s; walking there instead.");
                return StartWalking(c);
            }
            c.ValueA = c.Now + RetryInterval;
            c.WaitReason = $"warp {PointId}: waiting until unseen ({waited:0.0}/{MaxWait:0} s)";
            return StepStatus.Running;
        }

        StepStatus StartWalking(StepContext c)
        {
            c.Flag = true;
            c.TimerStart = -1;
            c.Actor.GoToPoint(PointId);
            if (FacePlayer) c.Actor.Face(TargetNames.Player);
            return MoveWait.Tick(c, this, "walking to " + PointId + " (warp fallback)");
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted && c.Flag) c.Actor.StopMoving();
        }

        public override void CollectRefs(StoryRefs refs) => refs.Point(PointId, this);
    }
}
