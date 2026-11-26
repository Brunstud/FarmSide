using System;
using System.Collections.Generic;

namespace FarmSide.Story.Identity
{
    /// <summary>How a Sunshine died (Finale.md M7.2).</summary>
    public enum DeathCause { Tea, Chase1, Finale }

    /// <summary>V0.5 S3: explicit sex of a Sunshine, driving Player.vrm (Male) vs Plaxer.vrm (Female).</summary>
    public enum SunshineSex { Male = 0, Female = 1 }

    /// <summary>V0.5 S3: canonical VRM asset paths and explicit sex parsing (never guessed from name spelling).</summary>
    public static class SunshineAvatar
    {
        public const string MaleVrmPath = "Assets/Shicheng/Characters/Player.vrm";
        public const string FemaleVrmPath = "Assets/Shicheng/Characters/Plaxer.vrm";

        public static string ModelPath(SunshineSex sex) =>
            sex == SunshineSex.Female ? FemaleVrmPath : MaleVrmPath;

        public static string NormalizeModel(string model, SunshineSex sex)
        {
            if (!string.IsNullOrWhiteSpace(model))
            {
                string m = model.Trim().Replace('\\', '/');
                if (string.Equals(m, FemaleVrmPath, StringComparison.OrdinalIgnoreCase) ||
                    m.EndsWith("/Plaxer.vrm", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(m, "Plaxer.vrm", StringComparison.OrdinalIgnoreCase))
                    return FemaleVrmPath;
                if (string.Equals(m, MaleVrmPath, StringComparison.OrdinalIgnoreCase) ||
                    m.EndsWith("/Player.vrm", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(m, "Player.vrm", StringComparison.OrdinalIgnoreCase))
                    return MaleVrmPath;
            }
            return ModelPath(sex);
        }

        public static bool TryParseSex(string raw, out SunshineSex sex)
        {
            sex = SunshineSex.Male;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim().Trim('"');
            if (string.Equals(s, "M", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "Male", StringComparison.OrdinalIgnoreCase))
            {
                sex = SunshineSex.Male;
                return true;
            }
            if (string.Equals(s, "F", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "Female", StringComparison.OrdinalIgnoreCase))
            {
                sex = SunshineSex.Female;
                return true;
            }
            return false;
        }
    }

    /// <summary>One name in the Sunshine pool with its explicit sex.</summary>
    [Serializable]
    public struct NamePoolEntry
    {
        public string Name;
        public SunshineSex Sex;

        public string Model => SunshineAvatar.ModelPath(Sex);

        public NamePoolEntry(string name, SunshineSex sex)
        {
            Name = name;
            Sex = sex;
        }

        public override string ToString() => $"{Name} ({Sex})";
    }

    /// <summary>Unified identity record (name, #index, sex and VRM path) for any Sunshine, living or dead.</summary>
    [Serializable]
    public struct SunshineProfile
    {
        public string Name;
        public int Index;
        public SunshineSex Sex;
        public string Model;

        public SunshineProfile(string name, int index, SunshineSex sex, string model = null)
        {
            Name = name ?? "";
            Index = index;
            Sex = sex;
            Model = SunshineAvatar.NormalizeModel(model, sex);
        }

        public override string ToString() => $"#{Index} {Name} ({Sex})";
    }

    /// <summary>One dead Sunshine: name, number (#1 ...), how they died, and their saved sex / VRM model.</summary>
    [Serializable]
    public struct IdentityRecord
    {
        public string Name;
        public int Index;
        public DeathCause Cause;
        public SunshineSex Sex;
        public string Model;

        public IdentityRecord(string name, int index, DeathCause cause)
            : this(name, index, cause, SunshineSex.Male, null) { }

        public IdentityRecord(string name, int index, DeathCause cause, SunshineSex sex, string model = null)
        {
            Name = name;
            Index = index;
            Cause = cause;
            Sex = sex;
            Model = SunshineAvatar.NormalizeModel(model, sex);
        }

        public SunshineProfile Profile => new SunshineProfile(Name, Index, Sex, Model);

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
        public bool hasCurrentSex;
        public SunshineSex currentSex;
        public string currentModel = "";
        public List<string> predecessors = new List<string>();
        public List<IdentityRecord> predecessorRecords = new List<IdentityRecord>();
        public List<IdentityRecord> history = new List<IdentityRecord>();
    }

    /// <summary>
    /// P1 + V0.5 S3 (Finale.md M7, KuriCharacterBible 32): the Sunshines of one run.
    ///   - Earlier four Sunshines (#1-#4): 2 Male + 2 Female. #4 is always Sora (Female, died of old age, main grave on
    ///     the flower hill, NOT a death model in the starting basement). #1, #2 (Tea) and #3 (Chase 1) are the 3 starting
    ///     basement predecessors: 2 Male + 1 Female, shuffled from the run's seed.
    ///   - From #5 onward, every name in the pool carries an explicit sex and is drawn in randomized (M, F) pairs (~1:1).
    ///   - Name + sex + VRM model path are bound when generated and persisted together across death, respawn, save and load.
    /// Pure logic; <see cref="SunshineRegistry"/> holds the run's instance.
    /// </summary>
    public sealed class SunshineIdentity
    {
        public const string FixedName = "Sora";
        public const int FixedIndex = 4;
        public const SunshineSex FixedSex = SunshineSex.Female;
        public static string FixedModel => SunshineAvatar.FemaleVrmPath;
        public static SunshineProfile FixedProfile => new SunshineProfile(FixedName, FixedIndex, FixedSex, FixedModel);

        public const int FirstPlayerIndex = 5;
        public const int PredecessorMaleCount = 2;
        public const int PredecessorFemaleCount = 1;
        public static readonly DeathCause[] PredecessorCauses = { DeathCause.Tea, DeathCause.Tea, DeathCause.Chase1 };

        readonly List<NamePoolEntry> poolEntries = new List<NamePoolEntry>();
        readonly List<string> pool = new List<string>();
        readonly List<IdentityRecord> predecessors = new List<IdentityRecord>();
        readonly List<IdentityRecord> history = new List<IdentityRecord>();
        int cursor;

        public int Seed { get; private set; }
        public string CurrentName { get; private set; } = "";
        public int CurrentIndex { get; private set; } = FirstPlayerIndex;
        public SunshineSex CurrentSex { get; private set; }
        public string CurrentModel { get; private set; } = SunshineAvatar.MaleVrmPath;
        public SunshineProfile CurrentProfile => new SunshineProfile(CurrentName, CurrentIndex, CurrentSex, CurrentModel);

        /// <summary>Shuffled pool names of this run (Sora excluded).</summary>
        public IReadOnlyList<string> Pool => pool;
        /// <summary>Shuffled pool entries (name + sex + model) of this run (Sora excluded).</summary>
        public IReadOnlyList<NamePoolEntry> PoolEntries => poolEntries;
        /// <summary>#1-#3 (Tea, Tea, Chase1; 2 Male + 1 Female). Sora (#4) is not listed here.</summary>
        public IReadOnlyList<IdentityRecord> Predecessors => predecessors;
        /// <summary>The player's identities that died in this run, oldest first.</summary>
        public IReadOnlyList<IdentityRecord> History => history;
        /// <summary>Increments on every change (reset, death, restore).</summary>
        public int Version { get; private set; }

        public int TeaDeaths => Count(DeathCause.Tea);
        public int Chase1Deaths => Count(DeathCause.Chase1);
        public int FinaleDeaths => Count(DeathCause.Finale);

        /// <summary>After a death: the new identity (index, name, sex, model).</summary>
        public event Action<SunshineIdentity> IdentityChanged;
        /// <summary>A death was recorded (the record of the identity that died).</summary>
        public event Action<IdentityRecord> DeathRecorded;

        /// <param name="entries">Sex-tagged name pool (cleaned: trimmed, de-duplicated, Sora removed).</param>
        public SunshineIdentity(IEnumerable<NamePoolEntry> entries, int seed)
        {
            Seed = seed;
            BuildPool(CleanEntries(entries), seed);
            predecessors.Clear();
            for (int i = 0; i < PredecessorCauses.Length; i++)
            {
                var e = DrawEntry();
                predecessors.Add(new IdentityRecord(e.Name, i + 1, PredecessorCauses[i], e.Sex, e.Model));
            }
            CurrentIndex = FirstPlayerIndex;
            SetCurrent(DrawEntry());
            Version++;
        }

        /// <summary>Legacy overload for callers/tests supplying bare names (deterministic alternating sex, no spelling heuristics).</summary>
        public SunshineIdentity(IEnumerable<string> names, int seed)
            : this(ToDeterministicEntries(names), seed) { }

        /// <summary>Trimmed, non-empty, unique (case-insensitive) entries without Sora, in input order.</summary>
        public static List<NamePoolEntry> CleanEntries(IEnumerable<NamePoolEntry> entries)
        {
            var list = new List<NamePoolEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (entries == null) return list;
            foreach (var raw in entries)
            {
                string n = raw.Name?.Trim();
                if (string.IsNullOrEmpty(n) || string.Equals(n, FixedName, StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.Add(n)) list.Add(new NamePoolEntry(n, raw.Sex));
            }
            return list;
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

        static List<NamePoolEntry> ToDeterministicEntries(IEnumerable<string> names)
        {
            var cleaned = Clean(names);
            var list = new List<NamePoolEntry>(cleaned.Count);
            for (int i = 0; i < cleaned.Count; i++)
                list.Add(new NamePoolEntry(cleaned[i], (i & 1) == 0 ? SunshineSex.Male : SunshineSex.Female));
            return list;
        }

        void BuildPool(List<NamePoolEntry> cleaned, int seed)
        {
            poolEntries.Clear();
            pool.Clear();
            if (cleaned.Count == 0) return;

            var rng = new Random(seed);
            var males = new List<NamePoolEntry>();
            var females = new List<NamePoolEntry>();
            foreach (var e in cleaned)
                (e.Sex == SunshineSex.Female ? females : males).Add(e);

            ShuffleList(males, rng);
            ShuffleList(females, rng);

            int mIdx = 0, fIdx = 0;
            var head = new List<NamePoolEntry>(PredecessorCauses.Length);
            for (int i = 0; i < PredecessorMaleCount && mIdx < males.Count; i++) head.Add(males[mIdx++]);
            for (int i = 0; i < PredecessorFemaleCount && fIdx < females.Count; i++) head.Add(females[fIdx++]);
            while (head.Count < PredecessorCauses.Length && (mIdx < males.Count || fIdx < females.Count))
                head.Add(mIdx < males.Count ? males[mIdx++] : females[fIdx++]);
            ShuffleList(head, rng);
            poolEntries.AddRange(head);

            // From #5 onward: pair remaining males and females and flip each pair so draws stay ~1:1 without M-F-M-F lockstep.
            while (mIdx < males.Count && fIdx < females.Count)
            {
                var m = males[mIdx++];
                var f = females[fIdx++];
                if (rng.Next(2) == 0) { poolEntries.Add(m); poolEntries.Add(f); }
                else { poolEntries.Add(f); poolEntries.Add(m); }
            }
            while (mIdx < males.Count) poolEntries.Add(males[mIdx++]);
            while (fIdx < females.Count) poolEntries.Add(females[fIdx++]);

            foreach (var e in poolEntries) pool.Add(e.Name);
        }

        static void ShuffleList<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        NamePoolEntry DrawEntry()
        {
            if (poolEntries.Count == 0)
            {
                var fallbackSex = (cursor & 1) == 0 ? SunshineSex.Male : SunshineSex.Female;
                cursor++;
                return new NamePoolEntry("?", fallbackSex);
            }
            var e = poolEntries[cursor % poolEntries.Count];
            cursor++;
            return e;
        }

        void SetCurrent(NamePoolEntry entry)
        {
            CurrentName = entry.Name;
            CurrentSex = entry.Sex;
            CurrentModel = entry.Model;
        }

        SunshineSex FindPoolSex(string name, SunshineSex fallback)
        {
            if (!string.IsNullOrEmpty(name))
                foreach (var e in poolEntries)
                    if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
                        return e.Sex;
            return fallback;
        }

        int Count(DeathCause cause)
        {
            int n = 0;
            foreach (var r in history) if (r.Cause == cause) n++;
            return n;
        }

        /// <summary>The current Sunshine dies: recorded with its already-generated sex/model, and the next entry takes over.</summary>
        public IdentityRecord RecordDeath(DeathCause cause)
        {
            var record = new IdentityRecord(CurrentName, CurrentIndex, cause, CurrentSex, CurrentModel);
            history.Add(record);
            CurrentIndex++;
            SetCurrent(DrawEntry());
            Version++;
            DeathRecorded?.Invoke(record);
            IdentityChanged?.Invoke(this);
            return record;
        }

        /// <summary>The four earlier Sunshines (#1-#3 + #4 Sora): 2 Male + 2 Female.</summary>
        public List<SunshineProfile> EarlierSunshines()
        {
            var list = new List<SunshineProfile>(predecessors.Count + 1);
            foreach (var p in predecessors) list.Add(p.Profile);
            list.Add(FixedProfile);
            return list;
        }

        /// <summary>Look up any Sunshine record (#1..CurrentIndex) across predecessors, Sora (#4), dead history, and current.</summary>
        public bool TryGetProfile(int index, out SunshineProfile profile)
        {
            if (index >= 1 && index <= predecessors.Count)
            {
                profile = predecessors[index - 1].Profile;
                return true;
            }
            if (index == FixedIndex)
            {
                profile = FixedProfile;
                return true;
            }
            if (index == CurrentIndex)
            {
                profile = CurrentProfile;
                return true;
            }
            foreach (var h in history)
                if (h.Index == index)
                {
                    profile = h.Profile;
                    return true;
                }
            profile = default;
            return false;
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
            hasCurrentSex = true,
            currentSex = CurrentSex,
            currentModel = CurrentModel,
            predecessors = PredecessorNames(),
            predecessorRecords = new List<IdentityRecord>(predecessors),
            history = new List<IdentityRecord>(history),
        };

        /// <summary>Restore a saved run. The pool is rebuilt from the seed; the saved name + sex + model records win where they exist.</summary>
        public static SunshineIdentity Restore(IEnumerable<NamePoolEntry> entries, IdentitySnapshot snap)
        {
            var id = new SunshineIdentity(entries, snap?.seed ?? 0);
            if (snap == null) return id;
            id.cursor = Math.Max(0, snap.cursor);

            if (snap.predecessorRecords != null && snap.predecessorRecords.Count > 0)
            {
                for (int i = 0; i < id.predecessors.Count && i < snap.predecessorRecords.Count; i++)
                {
                    var r = snap.predecessorRecords[i];
                    if (!string.IsNullOrEmpty(r.Name))
                        id.predecessors[i] = new IdentityRecord(r.Name, i + 1, PredecessorCauses[i], r.Sex, r.Model);
                }
            }
            else if (snap.predecessors != null)
            {
                for (int i = 0; i < id.predecessors.Count && i < snap.predecessors.Count; i++)
                {
                    string pName = snap.predecessors[i];
                    if (!string.IsNullOrEmpty(pName))
                    {
                        var sex = id.FindPoolSex(pName, id.predecessors[i].Sex);
                        id.predecessors[i] = new IdentityRecord(pName, i + 1, PredecessorCauses[i], sex, null);
                    }
                }
            }

            id.history.Clear();
            if (snap.history != null)
            {
                foreach (var h in snap.history)
                {
                    bool hasExplicitModel = !string.IsNullOrEmpty(h.Model);
                    var sex = hasExplicitModel ? h.Sex : id.FindPoolSex(h.Name, h.Sex);
                    id.history.Add(new IdentityRecord(h.Name, h.Index, h.Cause, sex, h.Model));
                }
            }

            if (!string.IsNullOrEmpty(snap.currentName))
            {
                var sex = snap.hasCurrentSex ? snap.currentSex : id.FindPoolSex(snap.currentName, id.CurrentSex);
                string model = snap.hasCurrentSex ? SunshineAvatar.NormalizeModel(snap.currentModel, sex) : SunshineAvatar.ModelPath(sex);
                id.CurrentName = snap.currentName;
                id.CurrentSex = sex;
                id.CurrentModel = model;
            }
            else if (snap.hasCurrentSex)
            {
                id.CurrentSex = snap.currentSex;
                id.CurrentModel = SunshineAvatar.NormalizeModel(snap.currentModel, snap.currentSex);
            }

            id.CurrentIndex = snap.currentIndex >= FirstPlayerIndex ? snap.currentIndex : FirstPlayerIndex + id.history.Count;
            id.Version++;
            return id;
        }

        /// <summary>Legacy overload for callers/tests supplying bare names.</summary>
        public static SunshineIdentity Restore(IEnumerable<string> names, IdentitySnapshot snap) =>
            Restore(ToDeterministicEntries(names), snap);
    }
}
