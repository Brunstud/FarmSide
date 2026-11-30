using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>N2: where she is in the sit / lie sequence. From Aligning on the body is locked (no walking).</summary>
    public enum SeatPhase { None, Walking, Aligning, Entering, Seated, Leaving }

    /// <summary>
    /// N2: optional body capability (NpcActor): some story points have a real seat (SeatPoint). Then "pose sit|lie at=" does not walk
    /// to the story point first: the seat sequence itself walks to the seat's approach point.
    /// </summary>
    public interface ISeatActor
    {
        bool HasSeat(NpcPose pose, string pointId);
        /// <summary>Still walking to the seat (an interrupted step has to stop that walk).</summary>
        bool SeatWalking { get; }
    }

    /// <summary>
    /// N2: pure seat state machine (NpcSeatController). Only the legal order is accepted; <see cref="Interrupt"/> is legal from
    /// every phase and invalidates the running coroutines through <see cref="Run"/> (each one remembers the value it started with).
    /// </summary>
    public sealed class SeatFlow
    {
        public SeatPhase Phase { get; private set; } = SeatPhase.None;

        /// <summary>Changes with every Begin / Interrupt; a coroutine with an older value must stop.</summary>
        public int Run { get; private set; }

        public bool Busy => Phase != SeatPhase.None;
        /// <summary>Still on her feet: a movement command simply cancels the seat.</summary>
        public bool Walking => Phase == SeatPhase.Walking;
        public bool Seated => Phase == SeatPhase.Seated;
        public bool BodyLocked => Phase >= SeatPhase.Aligning;

        /// <summary>Start walking to a seat. False while a seat is in use.</summary>
        public bool Begin()
        {
            if (Busy) return false;
            Run++;
            Phase = SeatPhase.Walking;
            return true;
        }

        /// <summary>Next phase of the entry (Walking, Aligning, Entering, Seated). Anything else is refused.</summary>
        public bool Advance(SeatPhase next)
        {
            if (Phase == SeatPhase.None || next > SeatPhase.Seated || next != Phase + 1) return false;
            Phase = next;
            return true;
        }

        public bool BeginLeave()
        {
            if (Phase != SeatPhase.Seated) return false;
            Phase = SeatPhase.Leaving;
            return true;
        }

        public bool Finish()
        {
            if (Phase != SeatPhase.Leaving) return false;
            Phase = SeatPhase.None;
            return true;
        }

        /// <summary>Back to None from anywhere; returns the phase that was cut.</summary>
        public SeatPhase Interrupt()
        {
            var cut = Phase;
            Run++;
            Phase = SeatPhase.None;
            return cut;
        }
    }

    /// <summary>
    /// N2: one chair's slide along its back direction. The offset is absolute (0 = home), never accumulated, and the last step
    /// lands exactly on the target, so home is always exactly the saved position.
    /// </summary>
    public static class ChairRest
    {
        /// <summary>Where a chair rests while she sits on it: pushed in from the pulled-out distance, but never past the gap that leaves her room (0..pull).</summary>
        public static float SeatedOffset(float pull, float seatedGap) => Mathf.Clamp(seatedGap, 0f, Mathf.Max(0f, pull));
    }

    public sealed class ChairSlide
    {
        float from, to, seconds, time;

        public float Offset { get; private set; }
        public bool Moving { get; private set; }
        public bool AtHome => !Moving && Offset == 0f;

        /// <summary>Slide from the current offset to <paramref name="target"/> (metres, never negative).</summary>
        public void Begin(float target, float duration)
        {
            from = Offset;
            to = Mathf.Max(0f, target);
            seconds = duration;
            time = 0f;
            Moving = true;
            if (seconds <= 0f) Finish();
        }

        /// <summary>Advance; returns the new offset.</summary>
        public float Step(float dt)
        {
            if (!Moving) return Offset;
            time += Mathf.Max(0f, dt);
            if (time >= seconds) Finish();
            else Offset = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, time / seconds));
            return Offset;
        }

        void Finish()
        {
            Offset = to;
            Moving = false;
        }

        /// <summary>World position of the chair for the current offset.</summary>
        public Vector3 Position(Vector3 home, Vector3 back) => Offset == 0f ? home : home + back * Offset;
    }

    /// <summary>
    /// S-A (P0 sit / lie regression): why a seat sequence cannot start, in the order NpcSeatController checks it. Null = it can.
    /// The regression was "no story body": NpcSeatController lives in the scene (Create Seat Points) and cached NpcActor in Awake,
    /// but NpcActor is added at run time by FarmNpcContent.Bind after the scene's Awake, so the cache stayed null for the whole game.
    /// </summary>
    public static class SeatChecks
    {
        public static string EntryProblem(bool hasSeat, bool seatPlaced, bool hasMotor, bool hasActor, bool hasController, bool busy)
        {
            if (!hasSeat) return "no SeatPoint";
            if (!seatPlaced) return "the SeatPoint is not placed (approach / seat missing or at the origin)";
            if (!hasMotor) return "no NPCMotor on the NPC";
            if (!hasActor) return "no NpcActor bound (component order: NpcActor is added at run time)";
            if (!hasController) return "the Animator has no controller (outfit swap lost it?)";
            if (busy) return "a seat sequence is still running";
            return null;
        }
    }

    /// <summary>N2: pure helpers of the seat sequence.</summary>
    public static class SeatMath
    {
        public delegate bool Sampler(Vector3 position, float radius, out Vector3 hit);

        public enum StandSource { OnMesh, Nearest, None }

        /// <summary>
        /// Where she stands in front of the seat: on the NavMesh within <paramref name="near"/> of the approach point, otherwise the
        /// nearest NavMesh point within <paramref name="wide"/> (the caller warns), otherwise the approach point itself (None).
        /// </summary>
        public static StandSource PickStand(Vector3 approach, float near, float wide, Sampler sample, out Vector3 stand)
        {
            if (sample(approach, near, out stand)) return StandSource.OnMesh;
            if (sample(approach, wide, out stand)) return StandSource.Nearest;
            stand = approach;
            return StandSource.None;
        }

        /// <summary>0-1 progress of <paramref name="n"/> inside the window a..b; works for reversed windows (a &gt; b).</summary>
        public static float WindowProgress(float n, float a, float b) =>
            Mathf.Abs(b - a) < 1e-5f ? (n >= b ? 1f : 0f) : Mathf.Clamp01((n - a) / (b - a));

        /// <summary>
        /// Lerp factor that brings a body onto its target by the time the progress reaches 1, whatever root motion happened before:
        /// applied every frame with the previous and the current progress.
        /// </summary>
        public static float ConvergeFactor(float previous, float now)
        {
            if (now >= 1f) return 1f;
            if (now <= previous) return 0f;
            return Mathf.Clamp01((now - previous) / (1f - previous));
        }

        /// <summary>Flat distance from a point to the segment a..b (a chair's way home: is anybody in it?).</summary>
        public static float FlatDistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            point.y = a.y = b.y = 0f;
            Vector3 ab = b - a;
            float len = ab.sqrMagnitude;
            float t = len < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(point - a, ab) / len);
            return Vector3.Distance(point, a + ab * t);
        }
    }

    /// <summary>
    /// A: getting off (SitToStand) exits early around 60-70% with a 0.15-0.25 s crossfade so the trailing bent-over posture
    /// never plays and code wait + Animator exit time stay in lockstep.
    /// </summary>
    public static class SeatTiming
    {
        public const float DefaultGetOffExitTime = 0.65f;
        public const float DefaultGetOffBlend = 0.2f;

        public static float ClampGetOffExitTime(float exitTime) => Mathf.Clamp(exitTime, 0.4f, 0.95f);
        public static float ClampGetOffBlend(float blendSeconds) => Mathf.Clamp(blendSeconds, 0.05f, 0.5f);

        /// <summary>Clamp a MatchTarget window so it finishes before <paramref name="exitTime"/>.</summary>
        public static Vector2 ClampWindowBeforeExit(Vector2 window, float exitTime)
        {
            float end = Mathf.Clamp(exitTime, 0.2f, 0.99f);
            float y = Mathf.Min(window.y, Mathf.Max(0.15f, end - 0.05f));
            float x = Mathf.Min(window.x, Mathf.Max(0.05f, y - 0.05f));
            return new Vector2(x, y);
        }

        /// <summary>True when the clip reached <paramref name="endN"/> or the Animator already began transitioning out after entering.</summary>
        public static bool ReachedOrTransitioningOut(bool entered, bool inTransition, int currentHash, int nextHash, int targetHash,
            float normalizedTime, float endN, bool forward)
        {
            if (entered)
            {
                if (!inTransition && currentHash != targetHash) return true;
                if (inTransition && currentHash == targetHash && nextHash != targetHash) return true;
            }
            return forward ? normalizedTime >= endN : normalizedTime <= endN;
        }
    }
}
