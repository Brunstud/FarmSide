using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Bridge between the story system and the shared GameEvents string bus.
    /// Every GameEvents.Raise(id) is forwarded to <see cref="Signal"/> (StoryRunner -> TaskRunner.PostSignal),
    /// and story emits go out through <see cref="Raise"/> (= GameEvents.Raise, so teammates see them too).
    /// Keeps the last <see cref="RecentCapacity"/> signals for the debug overlay.
    /// F2b: every signal is translated by <see cref="SignalAliases.Canonical"/> before the listeners see it.
    /// </summary>
    public static class StoryBus
    {
        public struct Entry
        {
            public float Time;
            public string Id;
        }

        public const int RecentCapacity = 10;

        /// <summary>Every signal seen on GameEvents.</summary>
        public static event Action<string> Signal;

        static readonly List<Entry> recent = new List<Entry>();
        static bool hooked;

        /// <summary>Newest last.</summary>
        public static IReadOnlyList<Entry> Recent => recent;

        // Reset statics when entering Play mode with domain reload disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (hooked) GameEvents.OnEvent -= OnGameEvent;
            hooked = false;
            StageTransitionActive = false;
            Signal = null;
            recent.Clear();
        }

        /// <summary>Subscribe to GameEvents (idempotent).</summary>
        public static void Ensure()
        {
            if (hooked) return;
            GameEvents.OnEvent += OnGameEvent;
            hooked = true;
        }

        /// <summary>Raise a signal on GameEvents (it comes back through <see cref="Signal"/>).</summary>
        internal static bool StageTransitionActive;

        public static void Raise(string id)
        {
            if (StageTransitionActive || string.IsNullOrEmpty(id)) return;
            Ensure();
            GameEvents.Raise(id);
        }

        static void OnGameEvent(string id)
        {
            id = SignalAliases.Canonical(id);   // F2b: the single entry translation (old names, "player_in_bed:<day>")
            recent.Add(new Entry { Time = UnityEngine.Time.time, Id = id });
            if (recent.Count > RecentCapacity) recent.RemoveAt(0);
            Signal?.Invoke(id);
        }
    }
}
