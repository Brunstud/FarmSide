using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>What she faces after stopping at a behaviour point (an explicit Face target always wins).</summary>
    public enum FinalFacing { PointForward, Player, None }

    /// <summary>
    /// M1-lite: every movement-feel parameter of the NPC body in one place (NPCMotor.tuning).
    /// Stop at point (#009), door flow (#003) and follow distance (#011).
    /// </summary>
    [Serializable]
    public sealed class NpcMoveTuning
    {
        [Header("Stop at point (#009)")]
        [Tooltip("Within this distance of a behaviour point (never a via point) she starts turning towards the final facing. " +
                 "At least NPCMotor.brakeDistance + restartMargin + 0.3 is used, because the stop clip starts there.")]
        public float brakeRadius = 1.5f;
        [Tooltip("Facing used when no explicit Face target is set: the point's blue arrow, the player, or leave it.")]
        public FinalFacing finalFacing = FinalFacing.PointForward;
        [Tooltip("Maximum turn speed (degrees per second) of the final turn. Shortest arc, never a full spin.")]
        public float maxYawSpeed = 120f;
        [Tooltip("Position error (m) that counts as arrived at the point.")]
        public float positionTolerance = 0.25f;
        [Tooltip("Facing error (degrees) that counts as facing the final direction.")]
        public float angleTolerance = 10f;
        [Tooltip("Standing still and still not facing it after this long (s): snap to the final facing.")]
        public float snapAfterSeconds = 0.8f;
        [Tooltip("Stood still after braking for a behaviour point and still farther than brakeDistance + restartMargin + this (m) " +
                 "from it: only then may she walk again. Closer than that she counts as arrived (no ping-pong). She may end up to ~1 m short of the point.")]
        public float arrivalLatchExtra = 1.0f;
        [Tooltip("At most this many automatic restarts per behaviour-point goal; after that she counts as arrived where she stands.")]
        public int maxAutoRestarts = 2;
        [Tooltip("Debug: log every behaviour-point arrival to the Console ([NPCMotor-arrival]): remaining at brake start / when standing, restarts.")]
        public bool logArrival = false;
        [Tooltip("A turn-in-place clip that runs longer than this (s) is cut and finished with the controlled turn.")]
        public float maxClipTurnSeconds = 2.5f;

        [Header("Door flow (#003, normal mode only; chase mode keeps its own 0.8 s wait)")]
        [Tooltip("She stops this far (m, from the door leaf centre) in front of a closed door.")]
        public float doorHoldDistance = 1.0f;
        [Tooltip("Minimum pause (s) once she stands in front of the door.")]
        public float doorPauseSeconds = 0.7f;
        [Tooltip("She waits this long (s) after the door started opening before she walks on.")]
        public float doorOpenWaitSeconds = 1.2f;
        [Tooltip("Give up waiting after this long (s) and walk on (door held shut by the player, never opened, ...). Keep below NpcActor.stuckSeconds.")]
        public float doorMaxHoldSeconds = 3.5f;
        [Tooltip("N1: she asks a door on her path to open when the path distance to it is at most this (m), without braking. " +
                 "Never less than walking speed x (door open time + 0.1 s) + 0.5 m. The hold above is only the fallback for locked / held doors.")]
        public float doorPreOpenDistance = 2.0f;
        [Tooltip("N1: about to set off with a door this close (path metres) that is not opening yet: wait for it ...")]
        public float doorStartGateDistance = 2.5f;
        [Tooltip("... at most this long (s), then walk anyway.")]
        public float doorStartGateSeconds = 1.0f;

        [Header("Door approach (P3, normal mode): go through a waypoint before the door")]
        [Tooltip("Doors (NPCDoorSensor object name) whose crossing is routed through an NPCPoint first, so she does not clip the door's side " +
                 "when she leaves at a shallow angle. Only the point's position is used. Add more doors here later.")]
        public List<DoorApproachEntry> doorApproachWaypoints = new List<DoorApproachEntry>
        {
            new DoorApproachEntry { doorName = "FrontDoor", pointId = "door_in" },
        };

        [Header("Follow (#011, 'follow on')")]
        [Tooltip("Distance (m) she keeps from the player while following. The talk distance (affection / control) is not used here.")]
        public float followDistance = 3.0f;
        [Tooltip("Extra distance (m) beyond the stop clip before she starts walking again (replaces NPCMotor.restartMargin while following).")]
        public float followResumeMargin = 0.75f;
        [Tooltip("lead 领路时玩家落后超过这个距离她就停下等，不是 follow 的 3 m；单条 lead 的 wait= 优先 " +
                 "(Patch J; global default for 'lead', a script's wait= wins).")]
        [Min(1f)]
        public float leadWaitDistance = 5.0f;
    }

    /// <summary>P3: one row of <see cref="NpcMoveTuning.doorApproachWaypoints"/>.</summary>
    [Serializable]
    public sealed class DoorApproachEntry
    {
        [Tooltip("Name of the NPCDoorSensor object, e.g. FrontDoor.")]
        public string doorName;
        [Tooltip("NPCPoint id she walks to first (position only, no stop, no arrival logic), e.g. door_in.")]
        public string pointId;
        [Tooltip("Also route the way IN (outside to inside). Default off: only from inside to outside.")]
        public bool applyWhenEntering = false;
    }

    /// <summary>Pure movement logic (no scene dependency), unit-tested by M1LiteMoveTests.</summary>
    public static class NpcMoveMath
    {
        /// <summary>
        /// Walk-cycle hysteresis of NPCMotor. Walking: stop (brake) once remaining &lt;= brakeDistance, unless the goal moves
        /// (then only when about to run into it, remaining &lt;= overrunGuard). Standing: start only when remaining &gt;
        /// brakeDistance + restartMargin. Remaining = path distance minus the stopping distance.
        /// </summary>
        public static bool NextWalking(bool walking, float remaining, float brakeDistance, float restartMargin,
                                       bool goalMoving, float overrunGuard)
        {
            if (walking) return !(remaining <= overrunGuard || (!goalMoving && remaining <= brakeDistance));
            return remaining > brakeDistance + restartMargin;
        }

        /// <summary>
        /// After she braked for a behaviour point and stands still: may she walk again? Only when she is farther than
        /// brakeDistance + restartMargin + latchExtra from the stop point and has not yet restarted maxRestarts times.
        /// Otherwise she counts as arrived (the latch), however short of the point she stopped.
        /// </summary>
        public static bool ShouldRestartAfterBrake(float remaining, float brakeDistance, float restartMargin, float latchExtra,
                                                   int restartsSoFar, int maxRestarts)
        {
            if (restartsSoFar >= maxRestarts) return false;
            return remaining > brakeDistance + restartMargin + latchExtra;
        }

        /// <summary>One turn step along the shortest arc: never overshoots and never turns more than 180 degrees in total.</summary>
        public static float YawStep(float currentYaw, float targetYaw, float maxDegreesPerSecond, float dt)
        {
            float delta = Mathf.DeltaAngle(currentYaw, targetYaw);
            float step = Mathf.Max(0f, maxDegreesPerSecond) * Mathf.Max(0f, dt);
            if (Mathf.Abs(delta) <= step) return targetYaw;
            return currentYaw + Mathf.Sign(delta) * step;
        }

        /// <summary>
        /// True when the path start..corners passes within <paramref name="radius"/> (flat) of <paramref name="point"/> AHEAD of her,
        /// looking at most <paramref name="lookahead"/> metres along it. A point behind the walking direction does not count.
        /// </summary>
        public static bool PathPassesNear(Vector3 start, Vector3[] corners, int count, Vector3 point, float radius, float lookahead)
        {
            float walked = 0f;
            Vector3 a = start;
            for (int i = 0; i < count && walked <= lookahead; i++)
            {
                Vector3 b = corners[i];
                Vector3 ab = Flat(b - a), ap = Flat(point - a);
                float len2 = ab.sqrMagnitude;
                if (len2 > 1e-8f)
                {
                    float t = Vector3.Dot(ap, ab) / len2;
                    if (t > 0f && (ap - ab * Mathf.Min(t, 1f)).magnitude <= radius) return true;
                }
                walked += Mathf.Sqrt(len2);
                a = b;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }

    /// <summary>
    /// #009: the controlled final turn at a behaviour point. Closed loop on the yaw (shortest arc, capped speed), so the
    /// turn can never run away like the open-loop turn clips did; after snapAfterSeconds standing still it snaps.
    /// </summary>
    public sealed class FinalTurn
    {
        /// <summary>Standing = slower than this (m/s).</summary>
        public const float StandingSpeed = 0.1f;

        /// <summary>Facing within tolerance while standing (or nothing to face): the arrival turn is finished.</summary>
        public bool Done { get; private set; }
        /// <summary>The turn was cut short by a snap (time-out).</summary>
        public bool Snapped { get; private set; }
        float sinceStanding;

        public void Reset()
        {
            Done = Snapped = false;
            sinceStanding = 0f;
        }

        /// <summary>Nothing to face: the turn is finished at once.</summary>
        public void Skip() { Done = true; }

        /// <summary>
        /// Advance one frame; returns the new yaw (degrees). While she is not standing (the stop clip still moves her) the
        /// yaw is returned unchanged: turning then would bend the path of the clip's root motion.
        /// </summary>
        public float Step(float yaw, float targetYaw, bool standing, float dt, NpcMoveTuning t)
        {
            if (Done) return yaw;
            if (!standing)
            {
                sinceStanding = 0f;
                return yaw;
            }
            sinceStanding += dt;

            float err = Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw));
            if (err > t.angleTolerance && sinceStanding >= t.snapAfterSeconds)
            {
                Snapped = true;
                yaw = targetYaw;
            }
            else yaw = NpcMoveMath.YawStep(yaw, targetYaw, t.maxYawSpeed, dt);

            if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) <= t.angleTolerance) Done = true;
            return yaw;
        }
    }
}
