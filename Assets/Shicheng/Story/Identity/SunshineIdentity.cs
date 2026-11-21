using System;
using System.Collections.Generic;

namespace FarmSide.Story.Identity
{
    /// <summary>How a Sunshine died (Finale.md M7.2).</summary>
    public enum DeathCause { Tea, Chase1, Finale }

    /// <summary>One Sunshine: name, number (#1 ...) and how they died.</summary>
    [Serializable]
    public struct IdentityRecord
    {
        public string Name;
        public int Index;
        public DeathCause Cause;

        public IdentityRecord(string name, int index, DeathCause cause)
        {
            Name = name;
            Index = index;
            Cause = cause;
        }

        public override string ToString() => $"#{Index} {Name} ({Cause})";
    }

    /// <summary>Everything needed to restore a run (saved with the story save).</summary>
    [Serializable]
    public sealed class IdentitySnapshot
    {
        public int seed;
        /// <summary>Next pool position to draw.</summary>
        public int cursor;
        public string currentName = "";
        public int currentIndex;
        public List<string> predecessors = new List<string>();
        public List<IdentityRecord> history = new List<IdentityRecord>();
    }

    /// <summary>
    /// P1 (Finale.md M7, KuriCharacterBible 32): the Sunshines of one run. The name pool is shuffled once from the run's
    /// seed; #1, #2 (died of Tea) and #3 (died in Chase 1) take the first three names, #4 is always Sora (never dies),
    /// the player starts as #5 with the next name, and every death takes the next one (the pool repeats when used up).
    /// Pure logic; <see cref="SunshineRegistry"/> holds the run's instance.
    /// </summary>
    public sealed class SunshineIdentity
    {
        public const string FixedName = "Sora";
        public const int FixedIndex = 4;
        public const int FirstPlayerIndex = 5;
        public static readonly DeathCause[] PredecessorCauses = { DeathCause.Tea, DeathCause.Tea, DeathCause.Chase1 };

        readonly List<string> pool = new List<string>();
        readonly List<IdentityRecord> predecessors = new List<IdentityRecord>();
        readonly List<IdentityRecord> history = new List<IdentityRecord>();
        int cursor;

        public int Seed { get; private set; }
        public string CurrentName { get; private set; } = "";
        public int CurrentIndex { get; private set; } = FirstPlayerIndex;
        /// <summary>Shuffled pool of this run (Sora excluded).</summary>
        public IReadOnlyList<string> Pool => pool;
        /// <summary>#1-#3 (Tea, Tea, Chase1). Sora (#4) is not listed.</summary>
        public IReadOnlyList<IdentityRecord> Predecessors => predecessors;
        /// <summary>The player's identities that died in this run, oldest first.</summary>
        public IReadOnlyList<IdentityRecord> History => history;
        /// <summary>Increments on every change (reset, death, restore).</summary>
        public int Version { get; private set; }

        public int TeaDeaths => Count(DeathCause.Tea);
        public int Chase1Deaths => Count(DeathCause.Chase1);
        public int FinaleDeaths => Count(DeathCause.Finale);

        /// <summary>After a death: the new identity (index, name).</summary>
        public event Action<SunshineIdentity> IdentityChanged;
        /// <summary>A death was recorded (the record of the identity that died).</summary>
        public event Action<IdentityRecord> DeathRecorded;

        /// <param name="names">Name pool (cleaned: trimmed, de-duplicated, Sora removed).</param>
        public SunshineIdentity(IEnumerable<string> names, int seed)
        {
            Seed = seed;
            foreach (var n in Clean(names)) pool.Add(n);
            Shuffle(pool, seed);
            predecessors.Clear();
            for (int i = 0; i < PredecessorCauses.Length; i++)
                predecessors.Add(new IdentityRecord(Draw(), i + 1, PredecessorCauses[i]));
            CurrentIndex = FirstPlayerIndex;
            CurrentName = Draw();
            Version++;
        }

        /// <summary>Trimmed, non-empty, unique (case-insensitive) names without Sora, in input order.</summary>
        public static List<string> Clean(IEnumerable<string> names)
        {
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (names == null) return list;
            foreach (var raw in names)
            {
                string n = raw?.Trim();
                if (string.IsNullOrEmpty(n) || string.Equals(n, FixedName, StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.Add(n)) list.Add(n);
            }
            return list;
        }

        static void Shuffle(List<string> list, int seed)
        {
            var rng = new Random(seed);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        string Draw()
        {
            if (pool.Count == 0) return "?";
            string n = pool[cursor % pool.Count];
            cursor++;
            return n;
        }

        int Count(DeathCause cause)
        {
            int n = 0;
            foreach (var r in history) if (r.Cause == cause) n++;
            return n;
        }

        /// <summary>The current Sunshine dies: recorded, and the next name takes over. Returns the record of the dead one.</summary>
        public IdentityRecord RecordDeath(DeathCause cause)
        {
            var record = new IdentityRecord(CurrentName, CurrentIndex, cause);
            history.Add(record);
            CurrentIndex++;
            CurrentName = Draw();
            Version++;
            DeathRecorded?.Invoke(record);
            IdentityChanged?.Invoke(this);
            return record;
        }

        /// <summary>Names for the graveyard's small fixed graves (#1-#3).</summary>
        public List<string> PredecessorNames() => predecessors.ConvertAll(r => r.Name);

        /// <summary>Names of the dead in grave order: this run's deaths, oldest first.</summary>
        public List<string> DeadNames() => history.ConvertAll(r => r.Name);

        // ------------------------------------------------------------------ save

        public IdentitySnapshot Capture() => new IdentitySnapshot
        {
            seed = Seed,
            cursor = cursor,
            currentName = CurrentName,
            currentIndex = CurrentIndex,
            predecessors = PredecessorNames(),
            history = new List<IdentityRecord>(history),
        };

        /// <summary>Restore a saved run. The pool is rebuilt from the seed; the saved names win where they exist.</summary>
        public static SunshineIdentity Restore(IEnumerable<string> names, IdentitySnapshot snap)
        {
            var id = new SunshineIdentity(names, snap?.seed ?? 0);
            if (snap == null) return id;
            id.cursor = Math.Max(0, snap.cursor);
            if (snap.predecessors != null)
                for (int i = 0; i < id.predecessors.Count && i < snap.predecessors.Count; i++)
                    if (!string.IsNullOrEmpty(snap.predecessors[i]))
                        id.predecessors[i] = new IdentityRecord(snap.predecessors[i], i + 1, PredecessorCauses[i]);
            id.history.Clear();
            if (snap.history != null) id.history.AddRange(snap.history);
            if (!string.IsNullOrEmpty(snap.currentName)) id.CurrentName = snap.currentName;
            id.CurrentIndex = snap.currentIndex >= FirstPlayerIndex ? snap.currentIndex : FirstPlayerIndex + id.history.Count;
            id.Version++;
            return id;
        }
    }
}
