using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// S6: pure rules of the VR player anchors (PlayerAnchorController). The story asks with "anchor:enter:&lt;name&gt;" and the
    /// controller answers "anchor:ready:&lt;name&gt;" (also when it skips: unplaced point, no XR rig, player too far), so a
    /// script never waits for nothing. The lock is always temporary: an end signal, "anchor:release", an interruption
    /// (sleep, chase, death) or the watchdog ends it.
    /// </summary>
    public static class AnchorLogic
    {
        public const string EnterPrefix = "anchor:enter:";
        public const string ReadyPrefix = "anchor:ready:";
        public const string Release = "anchor:release";
        public const string Released = "anchor:released";

        /// <summary>Real seconds added to <see cref="Def.ExpectedSeconds"/> before the watchdog lets the player go.</summary>
        public const float WatchdogGraceSeconds = 60f;
        /// <summary>The player farther than this (m, flat) from the anchor is not snapped (no yanking across the farm).</summary>
        public const float MaxSnapDistance = 5f;

        public sealed class Def
        {
            public string Name, PointId, EndSignal;
            /// <summary>How long the anchored scene normally lasts (real seconds); the watchdog adds the grace on top.</summary>
            public float ExpectedSeconds;
        }

        public static readonly Def[] Defs =
        {
            // 21:00 -> First Step (107.77 s) + a margin
            new Def { Name = "stargaze", PointId = "PlayerAnchor_Stargaze", EndSignal = "stargaze:end", ExpectedSeconds = 125f },
            // the lunch talk (45-65 s of lines) + eating
            new Def { Name = "lunch", PointId = "PlayerAnchor_Lunch", EndSignal = "task_done:d2_lunch", ExpectedSeconds = 120f },
            // the fireside talk (about two minutes of lines and silences)
            new Def { Name = "fireside", PointId = "PlayerAnchor_Fireside", EndSignal = "task_done:d2_fireside", ExpectedSeconds = 240f },
        };

        public static Def Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var def in Defs)
                if (string.Equals(def.Name, name, StringComparison.OrdinalIgnoreCase)) return def;
            return null;
        }

        /// <summary>The anchor name inside "anchor:enter:&lt;name&gt;", or null for any other signal.</summary>
        public static string ParseEnter(string signal)
        {
            if (signal == null || !signal.StartsWith(EnterPrefix, StringComparison.Ordinal)) return null;
            string name = signal.Substring(EnterPrefix.Length);
            return name.Length == 0 ? null : name;
        }

        /// <summary>How a running lock is ended; decides the fade and where the player ends up.</summary>
        public enum EndKind
        {
            /// <summary>Not an end signal.</summary>
            None,
            /// <summary>The scene is over: fade, stand the player back where they were, unlock.</summary>
            Normal,
            /// <summary>Chase / caught / watchdog: stand back and unlock at once (no fade, no waiting).</summary>
            Abort,
            /// <summary>Sleep, wake-up: another system moves the player; only unlock.</summary>
            UnlockOnly,
        }

        static readonly HashSet<string> AbortSignals = new HashSet<string>(StringComparer.Ordinal)
        {
            "chase:start", "chase:caught", "story:finale_enter", "finale:caught",
        };

        static readonly HashSet<string> UnlockSignals = new HashSet<string>(StringComparer.Ordinal)
        {
            "sleep:start", "player_awake",
        };

        public static EndKind Classify(Def active, string signal)
        {
            if (active == null || string.IsNullOrEmpty(signal)) return EndKind.None;
            if (signal == Release || signal == active.EndSignal) return EndKind.Normal;
            if (AbortSignals.Contains(signal)) return EndKind.Abort;
            if (UnlockSignals.Contains(signal)) return EndKind.UnlockOnly;
            return EndKind.None;
        }

        public static float WatchdogSeconds(Def def) => (def != null ? def.ExpectedSeconds : 0f) + WatchdogGraceSeconds;

        /// <summary>True when the player is close enough to be snapped (flat distance, metres).</summary>
        public static bool CloseEnough(float flatDistance) => flatDistance <= MaxSnapDistance;

        /// <summary>A point still at the origin was only created by the fill-missing tool; it has not been placed.</summary>
        public static bool LooksUnplaced(float x, float y, float z) =>
            Math.Abs(x) < 1e-4f && Math.Abs(y) < 1e-4f && Math.Abs(z) < 1e-4f;
    }
}
