using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// F2b: the one place that translates an incoming signal name into the name the story uses (the "canonical" name).
    /// It runs at the signal entry (StoryBus.OnGameEvent for the runtime listeners, Director.PostSignal for the story layers),
    /// so everything behind it only ever sees canonical names. Two kinds of translation:
    ///   1. Day argument of the bed signals: "player_in_bed:3" / "player_out_of_bed:3" (Yunfan appends the story day) is the
    ///      same signal as the plain "player_in_bed" / "player_out_of_bed". The day is only informational.
    ///   2. Renames (<see cref="Renames"/>): our former names, now the names the teammates' code already raises. The old
    ///      name stays accepted forever, so old tests, scripts and the debug panel keep working.
    /// Idempotent: Canonical(Canonical(x)) == Canonical(x). Data only, no logic per entry.
    /// </summary>
    public static class SignalAliases
    {
        /// <summary>One accepted old name. <see cref="Owner"/> = who raises the canonical signal (catalog / flow lint).</summary>
        public readonly struct Rename
        {
            public readonly string Old, Canonical, Owner;
            public Rename(string old, string canonical, string owner) { Old = old; Canonical = canonical; Owner = owner; }
        }

        /// <summary>
        /// Old name (ours) -> the name Yunfan's code already raises (TaskTracker.cs:65 raises "task_done:" + id; Keypad.cs:53 raises
        /// its inspector openEvent). Add a row here to accept one more alias; nothing else needs to change.
        /// Only pairs with the SAME meaning are listed; uncertain ones (clue_*, radio, candles, plates, lights) stay open questions.
        /// </summary>
        public static readonly Rename[] Renames =
        {
            new Rename("task_done:indoor_sweep",   "task_done:sweep_dust",      "Yunfan"),   // Cleanable.cs:55, all dust gone
            new Rename("task_done:indoor_windows", "task_done:clean_window",    "Yunfan"),   // Cleanable.cs:55, all panes clean
            new Rename("task_done:indoor_plants",  "task_done:water_houseplant", "Yunfan"),  // Plant.cs:39
            new Rename("outfit:work",              "task_done:get_dressed",     "Yunfan"),   // GrabReport.cs:37 (WorkClothes)
            new Rename("fireplace_lit",            "task_done:light_fire",      "Yunfan"),   // Flammable.cs:29 (Fire)
            new Rename("tea_poured",               "task_done:make_tea",        "Yunfan"),   // TeaCup.cs:37, cup full of hot water
            new Rename("cooked:dish",              "task_done:cook_soup",       "Yunfan"),   // SoupPot.cs:31, stirring finished
            new Rename("safe_open",                "task_done:safe_opened",     "Yunfan"),   // Keypad.cs:53 (Study.prefab openEvent)
        };

        /// <summary>Bed signals that may carry the story day after a colon.</summary>
        static readonly string[] DayArgumentSignals = { SignalMemory.SignalInBed, SignalMemory.SignalOutOfBed };

        static readonly Dictionary<string, string> toCanonical = BuildMap();

        static Dictionary<string, string> BuildMap()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var r in Renames) map[r.Old] = r.Canonical;
            return map;
        }

        /// <summary>The name the story uses for <paramref name="signal"/> (unchanged when it is not an alias).</summary>
        public static string Canonical(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return signal;
            if (TryStripDay(signal, out string bare, out _)) return bare;
            return toCanonical.TryGetValue(signal, out var name) ? name : signal;
        }

        /// <summary>"player_in_bed:3" -> ("player_in_bed", 3). False for anything else (including a missing / non-numeric day).</summary>
        public static bool TryStripDay(string signal, out string bare, out int day)
        {
            bare = null;
            day = 0;
            if (string.IsNullOrEmpty(signal)) return false;
            foreach (var name in DayArgumentSignals)
            {
                if (signal.Length <= name.Length + 1 || signal[name.Length] != ':' || !signal.StartsWith(name, StringComparison.Ordinal)) continue;
                for (int i = name.Length + 1; i < signal.Length; i++)
                    if (signal[i] < '0' || signal[i] > '9') return false;
                if (!int.TryParse(signal.Substring(name.Length + 1), out day)) return false;
                bare = name;
                return true;
            }
            return false;
        }

        /// <summary>True when <paramref name="signal"/> is a former name that is translated (not a canonical one).</summary>
        public static bool IsOldName(string signal) => signal != null && toCanonical.ContainsKey(signal);

        /// <summary>The former names accepted for a canonical signal (empty for most).</summary>
        public static IEnumerable<string> OldNamesOf(string canonical)
        {
            foreach (var r in Renames)
                if (r.Canonical == canonical) yield return r.Old;
        }

        /// <summary>Owner of a renamed signal's canonical name ("Yunfan"), or null.</summary>
        public static string OwnerOf(string canonical)
        {
            foreach (var r in Renames)
                if (r.Canonical == canonical) return r.Owner;
            return null;
        }
    }
}
