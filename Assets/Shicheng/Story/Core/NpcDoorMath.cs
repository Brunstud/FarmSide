using System;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// N1: why an NPC body is moved by a teleport (NpcTeleport.Warp). The first block is the whitelist of story teleports;
    /// the second block is mechanical re-binding / loading that has no story meaning. Anything else (Unspecified) logs an
    /// error in development builds and is still executed.
    /// </summary>
    public enum WarpReason
    {
        Unspecified = 0,

        // Whitelist (story teleports)
        Day1Morning,
        Day2Morning,
        EndingB,
        BeforeFinalRoom,
        DeathReset,       // Tea / Chase1 / Finale death resets
        OldDoorFlash,     // the old door: she flashes to basement_entrance
        FinaleReset,

        // Mechanical (added by N1, not story teleports; strike them from WarpRules.IsMechanical to make them errors)
        SaveLoad,         // restoring the saved position
        Onstage,          // coming back from offstage
        AppearBehind,     // "appear behind player"
        Rebind,           // putting the agent back onto the NavMesh next to where she already is (spawn, pose end, onstage)
    }

    public static class WarpRules
    {
        /// <summary>The story teleports named by the design.</summary>
        public static bool IsWhitelisted(WarpReason reason)
        {
            switch (reason)
            {
                case WarpReason.Day1Morning:
                case WarpReason.Day2Morning:
                case WarpReason.EndingB:
                case WarpReason.BeforeFinalRoom:
                case WarpReason.DeathReset:
                case WarpReason.OldDoorFlash:
                case WarpReason.FinaleReset:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Loading / re-binding teleports that are not a story event.</summary>
        public static bool IsMechanical(WarpReason reason) =>
            reason == WarpReason.SaveLoad || reason == WarpReason.Onstage ||
            reason == WarpReason.AppearBehind || reason == WarpReason.Rebind;

        /// <summary>True when NpcTeleport should log an error (development builds) for this reason.</summary>
        public static bool IsViolation(WarpReason reason) => !IsWhitelisted(reason) && !IsMechanical(reason);

        /// <summary>Parses the optional "reason=" of the warp command. Unspecified / unknown names fail.</summary>
        public static bool TryParse(string text, out WarpReason reason)
        {
            reason = WarpReason.Unspecified;
            return !string.IsNullOrEmpty(text) && Enum.TryParse(text, false, out reason) && reason != WarpReason.Unspecified &&
                   Enum.IsDefined(typeof(WarpReason), reason);
        }
    }

    /// <summary>
    /// N1: the reason of the warp that is being executed right now, for callers that go through an interface without a
    /// reason parameter (IWarpActor.WarpToPoint). The warp / onstage steps set it around the call.
    /// </summary>
    public static class WarpContext
    {
        public static WarpReason Pending { get; private set; }

        public static void Begin(WarpReason reason) => Pending = reason;
        public static void End() => Pending = WarpReason.Unspecified;
    }

    /// <summary>Pure door logic of N1 (pre-opening and the start gate); no scene dependency.</summary>
    public static class NpcDoorMath
    {
        /// <summary>
        /// Path distance (m) from a door at which she asks it to open: she must not arrive before it is open.
        /// speed x (open time + sensor scan 0.1 s) + margin, never less than <paramref name="minimum"/> (tuning, about 2 m).
        /// </summary>
        public static float PreOpenDistance(float speed, float openSeconds, float minimum, float margin = 0.5f, float scanSeconds = 0.1f)
        {
            float need = Mathf.Max(0f, speed) * (Mathf.Max(0f, openSeconds) + scanSeconds) + margin;
            return Mathf.Max(minimum, need);
        }

        // Feet-space aperture. Positive distance is on the blue-arrow side of the door plane.
        // Keeping the last non-coplanar side avoids classifying a corner that only touches the plane.
        public static bool Crossing(Vector3 start, Vector3[] corners, int count, Vector3 center,
                                    Vector3 normal, float halfWidth, float floorTolerance,
                                    out float distance, out int entrySide)
        {
            distance = 0f;
            entrySide = 0;
            float walked = 0f;
            float previous = Vector3.Dot(start - center, normal);
            int side = Side(previous);
            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            Vector3 a = start;
            float contact = -1f;
            for (int i = 0; i < count; i++)
            {
                var b = corners[i];
                float next = Vector3.Dot(b - center, normal);
                int nextSide = Side(next);
                float length = Vector3.Distance(a, b);
                if (side != 0 && nextSide != side && Mathf.Abs(previous - next) > 0.00001f)
                {
                    float t = Mathf.Clamp01(previous / (previous - next));
                    Vector3 offset = Vector3.Lerp(a, b, t) - center;
                    bool inOpening = Mathf.Abs(Vector3.Dot(offset, tangent)) <= halfWidth &&
                                     Mathf.Abs(offset.y) <= floorTolerance;
                    if (inOpening && contact < 0f) contact = walked + length * t;
                    if (!inOpening) contact = -1f;
                    if (nextSide != 0 && contact >= 0f)
                    {
                        distance = contact;
                        entrySide = side;
                        return true;
                    }
                }
                if (nextSide != 0) { side = nextSide; contact = -1f; }
                previous = next;
                a = b;
                walked += length;
            }
            return false;
        }

        static int Side(float d) => d > 0.001f ? 1 : d < -0.001f ? -1 : 0;

        /// <summary>
        /// Distance along the path (start, then the corners) to the point where it passes closest to <paramref name="point"/>,
        /// when that passage is within <paramref name="radius"/> (flat) and AHEAD of her. False for a point behind her or beyond
        /// <paramref name="maxDistance"/> metres of path.
        /// </summary>
        public static bool PathDistanceTo(Vector3 start, Vector3[] corners, int count, Vector3 point, float radius, float maxDistance,
                                          out float distance)
        {
            distance = 0f;
            float walked = 0f;
            Vector3 a = start;
            for (int i = 0; i < count && walked <= maxDistance; i++)
            {
                Vector3 b = corners[i];
                Vector3 ab = Flat(b - a), ap = Flat(point - a);
                float len2 = ab.sqrMagnitude;
                if (len2 > 1e-8f)
                {
                    float t = Vector3.Dot(ap, ab) / len2;
                    if (t > 0f && (ap - ab * Mathf.Min(t, 1f)).magnitude <= radius)
                    {
                        distance = walked + Mathf.Sqrt(len2) * Mathf.Min(t, 1f);
                        return distance <= maxDistance;
                    }
                }
                walked += Mathf.Sqrt(len2);
                a = b;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }

    /// <summary>
    /// P3: pure rules of the door approach (route through a waypoint such as door_in before a door whose side she tends to
    /// get stuck on). Only positions are used; the waypoint's facing never matters.
    /// </summary>
    public static class DoorApproachMath
    {
        /// <summary>Entering this radius (m, flat) of the waypoint counts as reached: she switches to the next leg without stopping.</summary>
        public const float AcceptRadius = 0.7f;
        /// <summary>A path detour is only worth it when she is at least this far from the waypoint (she would not even start walking closer).</summary>
        public const float MinStartDistance = AcceptRadius + 0.5f;
        /// <summary>Stuck fallback: within this distance (m) of a configured door ...</summary>
        public const float StuckRadius = 1.5f;
        /// <summary>... for this long (s) ...</summary>
        public const float StuckSeconds = 2f;
        /// <summary>... moving less than this (m) while she still wants to walk.</summary>
        public const float StuckMinMove = 0.1f;
        /// <summary>A detour that has not reached the waypoint after this long (s) is given up (she resumes the original goal).</summary>
        public const float DetourMaxSeconds = 8f;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>True when the point is on the waypoint's side of the door (the side the waypoint lies on).</summary>
        public static bool IsInside(Vector3 point, Vector3 doorCenter, Vector3 waypoint) =>
            Vector3.Dot(Flat(point - doorCenter), Flat(waypoint - doorCenter)) > 0f;

        public static bool Reached(Vector3 position, Vector3 waypoint, float acceptRadius = AcceptRadius) =>
            Flat(position - waypoint).magnitude <= acceptRadius;

        /// <summary>
        /// Insert the waypoint before the door? Yes when she starts on the waypoint's side and the path ends on the other side
        /// (leaving), or the reverse with <paramref name="applyWhenEntering"/>; never when she is already near the waypoint or the
        /// waypoint lies on top of the door.
        /// </summary>
        public static bool ShouldInsert(Vector3 position, Vector3 pathEnd, Vector3 doorCenter, Vector3 waypoint, bool applyWhenEntering)
        {
            if (Flat(waypoint - doorCenter).sqrMagnitude < 0.09f) return false;   // waypoint on the door: no side to speak of
            if (Flat(position - waypoint).magnitude < MinStartDistance) return false;
            bool startInside = IsInside(position, doorCenter, waypoint), endInside = IsInside(pathEnd, doorCenter, waypoint);
            if (startInside && !endInside) return true;                      // inside -> outside (default)
            return applyWhenEntering && !startInside && endInside;           // outside -> inside (off by default)
        }
    }

    /// <summary>
    /// P3 stuck fallback: wants to walk, near a door, and has not moved <see cref="DoorApproachMath.StuckMinMove"/> m for
    /// <see cref="DoorApproachMath.StuckSeconds"/> s. Feed it every frame; it is true once per call after the time has passed.
    /// </summary>
    public sealed class DoorStuckWatch
    {
        Vector3 anchor;
        float since = -1f;

        public void Reset() => since = -1f;

        public bool Update(Vector3 position, bool nearDoor, bool wantsToWalk, float now)
        {
            if (!nearDoor || !wantsToWalk) { since = -1f; return false; }
            Vector3 d = position - anchor;
            d.y = 0f;
            if (since < 0f || d.magnitude >= DoorApproachMath.StuckMinMove) { anchor = position; since = now; return false; }
            return now - since >= DoorApproachMath.StuckSeconds;
        }
    }

    /// <summary>
    /// N1 start gate: she is about to set off, the first door on her path (within 2.5 m) is not opening yet: wait for it,
    /// but never longer than <see cref="DefaultMaxWait"/> s. After the time-out she walks anyway.
    /// </summary>
    public sealed class StartGateTimer
    {
        public const float DefaultMaxWait = 1f;

        float since = -1f;

        /// <summary>Seconds waited so far (0 when not waiting).</summary>
        public float Waited(float now) => since < 0f ? 0f : now - since;

        public bool IsWaiting => since >= 0f;

        public void Reset() => since = -1f;

        /// <summary>
        /// True while she should still stand and wait. <paramref name="doorNeedsWait"/> false (the door is on its way) ends the
        /// wait at once; otherwise it ends after <paramref name="maxWait"/> s. <paramref name="timedOut"/> tells which one.
        /// </summary>
        public bool Hold(bool doorNeedsWait, float now, float maxWait, out bool timedOut)
        {
            timedOut = false;
            if (!doorNeedsWait) { since = -1f; return false; }
            if (since < 0f) since = now;
            if (now - since + 1e-4f >= maxWait) { timedOut = true; since = -1f; return false; }
            return true;
        }
    }
}
