using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P0 wrap-up: the last <see cref="Capacity"/> signals on GameEvents with where they came from (debug panel "Log").
    ///   Panel  - raised by the Story Signal Panel / VR debug panel (<see cref="RaiseAs"/>);
    ///   System - raised by the story system itself (director emits, NPC state, sleep transition, receive);
    ///   Scene  - everything else (teammates' interactions, triggers, sensors).
    /// GameEvents.Raise is synchronous, so the source is simply "who is raising right now".
    /// </summary>
    public static class StorySignalLog
    {
        public enum Source { Scene, Panel, System }

        public struct Entry
        {
            public float Time;
            public float GameHour;
            public string Id;
            public Source From;
        }

        public const int Capacity = 50;

        static readonly List<Entry> entries = new List<Entry>();
        static bool hooked;
        static Source? current;

        /// <summary>Raised after an entry is added or the log is cleared.</summary>
        public static event Action Changed;

        /// <summary>Oldest first.</summary>
        public static IReadOnlyList<Entry> Entries => entries;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (hooked) GameEvents.OnEvent -= OnEvent;
            hooked = false;
            current = null;
            entries.Clear();
            Changed = null;
        }

        /// <summary>Start recording (idempotent).</summary>
        public static void Ensure()
        {
            if (hooked) return;
            GameEvents.OnEvent += OnEvent;
            hooked = true;
        }

        /// <summary>Raise a signal on GameEvents, logged with the given source.</summary>
        public static void RaiseAs(Source source, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            Ensure();
            var previous = current;
            current = source;
            try { StoryBus.Raise(id); }
            finally { current = previous; }
        }

        /// <summary>Story system emits (director, NPC state): logged as System.</summary>
        public static void RaiseSystem(string id) => RaiseAs(Source.System, id);

        public static void Clear()
        {
            entries.Clear();
            Changed?.Invoke();
        }

        static void OnEvent(string id)
        {
            entries.Add(new Entry
            {
                Time = UnityEngine.Time.time,
                GameHour = GameClock.I != null ? GameClock.I.hour : -1f,
                Id = id,
                From = current ?? Source.Scene,
            });
            if (entries.Count > Capacity) entries.RemoveAt(0);
            Changed?.Invoke();
        }
    }
}
