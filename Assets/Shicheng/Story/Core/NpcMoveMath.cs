using System;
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
        [Tooltip("Hard cap (s) from the start of the final turn: snap even if she is still moving.")]
        public float maxSettleSeconds = 3f;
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

        [Header("Follow (#011, 'follow on')")]
        [Tooltip("Distance (m) she keeps from the player while following. The talk distance (affection / control) is not used here.")]
        public float followDistance = 3.0f;
        [Tooltip("Extra distance (m) beyond the stop clip before she starts walking again (replaces NPCMotor.restartMargin while following).")]
        public float followResumeMargin = 0.75f;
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
        /// <summary>Seconds since the first Step.</summary>
        public float Elapsed => sinceStart;

        float sinceStart, sinceStanding;

        public void Reset()
        {
            Done = Snapped = false;
            sinceStart = sinceStanding = 0f;
        }

        /// <summary>Nothing to face: the turn is finished at once.</summary>
        public void Skip() { Done = true; }

        /// <summary>Advance one frame; returns the new yaw (degrees).</summary>
        public float Step(float yaw, float targetYaw, bool standing, float dt, NpcMoveTuning t)
        {
            if (Done) return yaw;
            sinceStart += dt;
            sinceStanding = standing ? sinceStanding + dt : 0f;

            float err = Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw));
            bool timedOut = (standing && sinceStanding >= t.snapAfterSeconds) || sinceStart >= t.maxSettleSeconds;
            if (err > t.angleTolerance && timedOut)
            {
                Snapped = true;
                yaw = targetYaw;
            }
            else yaw = NpcMoveMath.YawStep(yaw, targetYaw, t.maxYawSpeed, dt);

            if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) <= t.angleTolerance && standing) Done = true;
            return yaw;
        }
    }
}
