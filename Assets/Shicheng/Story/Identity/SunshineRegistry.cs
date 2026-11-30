using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Identity
{
    /// <summary>
    /// P1 + V0.5 S3 (Finale.md M7.2): the run's identity service — a static facade over one <see cref="SunshineIdentity"/>,
    /// not in any scene. Initialized by RuntimeInitializeOnLoadMethod (a fresh run with a random seed); the menu's Start /
    /// Restart calls <see cref="Reset"/> for a new run. The name pool is Resources/SunshineNames (CSV: name,sex,origin;
    /// '#' comments, explicit sex M/F, no guessing from spelling), falling back to a built-in list.
    /// Readers: the wrist band (PlayerIdentity.Provider), the Finale (CopyRegistry / ChaserDirector / NameTag / WristTag /
    /// NameWall), the graveyard sync, photos/records, and the NPC state (identity reset).
    /// Writers: RecordDeath (Tea / Chase1 / Finale) and the save.
    /// </summary>
    public static class SunshineRegistry
    {
        public const string NamesResource = "SunshineNames";
        public const int MaxNameLength = 10;

        static SunshineIdentity instance;
        static List<NamePoolEntry> entries;
        static List<string> names;

        /// <summary>The current Sunshine changed after a death (not on Reset / Restore: see <see cref="OnRunStarted"/>).</summary>
        public static event Action<SunshineIdentity> OnIdentityChanged;
        /// <summary>A death was recorded (the record of the one who died).</summary>
        public static event Action<IdentityRecord> OnDeathRecorded;
        /// <summary>A new run started, or a saved run was restored: everything derived from the history must be rebuilt.</summary>
        public static event Action<SunshineIdentity> OnRunStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            entries = null;
            names = null;
            OnIdentityChanged = null;
            OnDeathRecorded = null;
            OnRunStarted = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            if (instance == null) Reset();
        }

        /// <summary>The run (created on first use).</summary>
        public static SunshineIdentity Instance
        {
            get
            {
                if (instance == null) Reset();
                return instance;
            }
        }

        public static string CurrentName => Instance.CurrentName;
        public static int CurrentIndex => Instance.CurrentIndex;
        public static SunshineSex CurrentSex => Instance.CurrentSex;
        public static string CurrentModel => Instance.CurrentModel;
        public static SunshineProfile CurrentProfile => Instance.CurrentProfile;
        public static int Seed => Instance.Seed;
        public static IReadOnlyList<IdentityRecord> Predecessors => Instance.Predecessors;
        public static IReadOnlyList<IdentityRecord> History => Instance.History;
        public static int PreFinaleTeaDeaths => Instance.TeaDeaths;
        public static int PreFinaleChase1Deaths => Instance.Chase1Deaths;
        public static int FinaleDeaths => Instance.FinaleDeaths;
        public static int Version => Instance.Version;

        /// <summary>A new run: new seed (or the given one), the pool shuffled again, #5 again. Raises <see cref="OnRunStarted"/>.</summary>
        public static void Reset(int? seed = null)
        {
            int s = seed ?? NewSeed();
            Use(new SunshineIdentity(Entries(), s));
            Debug.Log($"[Identity] new run (seed {s}): #1 {instance.Predecessors[0].Name} ({instance.Predecessors[0].Sex}), " +
                      $"#2 {instance.Predecessors[1].Name} ({instance.Predecessors[1].Sex}), " +
                      $"#3 {instance.Predecessors[2].Name} ({instance.Predecessors[2].Sex}), " +
                      $"#4 {SunshineIdentity.FixedName} ({SunshineIdentity.FixedSex}), " +
                      $"you are #{instance.CurrentIndex} {instance.CurrentName} ({instance.CurrentSex}).");
        }

        /// <summary>Restore a saved run (save loading). Raises <see cref="OnRunStarted"/>, not <see cref="OnIdentityChanged"/>.</summary>
        public static void Restore(IdentitySnapshot snapshot)
        {
            if (snapshot == null) return;
            Use(SunshineIdentity.Restore(Entries(), snapshot));
            Debug.Log($"[Identity] restored run (seed {instance.Seed}): you are #{instance.CurrentIndex} {instance.CurrentName} ({instance.CurrentSex}), {instance.History.Count} death(s).");
        }

        /// <summary>The current Sunshine dies (Tea, Chase1 or Finale); the next name takes over. Returns the record of the dead one.</summary>
        public static IdentityRecord RecordDeath(DeathCause cause)
        {
            var record = Instance.RecordDeath(cause);
            Debug.Log($"[Identity] {record} [{record.Sex}] died; you are now #{instance.CurrentIndex} {instance.CurrentName} ({instance.CurrentSex}).");
            return record;
        }

        public static IdentitySnapshot Capture() => Instance.Capture();

        static void Use(SunshineIdentity next)
        {
            if (instance != null)
            {
                instance.IdentityChanged -= RaiseIdentityChanged;
                instance.DeathRecorded -= RaiseDeathRecorded;
            }
            instance = next;
            instance.IdentityChanged += RaiseIdentityChanged;
            instance.DeathRecorded += RaiseDeathRecorded;
            OnRunStarted?.Invoke(instance);
        }

        static void RaiseIdentityChanged(SunshineIdentity id) => OnIdentityChanged?.Invoke(id);
        static void RaiseDeathRecorded(IdentityRecord r) => OnDeathRecorded?.Invoke(r);

        static int NewSeed() => Guid.NewGuid().GetHashCode() & 0x7fffffff;

        // ------------------------------------------------------------------ name pool

        /// <summary>The sex-tagged name pool (resource or built-in), cleaned. Loaded once per play session.</summary>
        public static IReadOnlyList<NamePoolEntry> Entries()
        {
            if (entries != null) return entries;
            var asset = Resources.Load<TextAsset>(NamesResource);
            var parsed = asset != null ? ParseEntries(asset.text, NamesResource) : null;
            if (!HasMinimumPool(parsed))
            {
                if (asset == null) Debug.LogWarning($"[Identity] Resources/{NamesResource} not found; using the built-in name pool.");
                else Debug.LogWarning($"[Identity] Resources/{NamesResource} has too few male/female entries; using the built-in name pool.");
                parsed = SunshineIdentity.CleanEntries(BuiltInEntries);
            }
            entries = parsed;
            names = entries.ConvertAll(e => e.Name);
            return entries;
        }

        static bool HasMinimumPool(List<NamePoolEntry> list)
        {
            if (list == null || list.Count < SunshineIdentity.PredecessorCauses.Length + 2) return false;
            int m = 0, f = 0;
            foreach (var e in list)
            {
                if (e.Sex == SunshineSex.Female) f++;
                else m++;
            }
            return m >= SunshineIdentity.PredecessorMaleCount && f >= SunshineIdentity.PredecessorFemaleCount;
        }

        /// <summary>The name pool names (resource or built-in), cleaned. Loaded once per play session.</summary>
        public static IReadOnlyList<string> Names()
        {
            if (names != null) return names;
            Entries();
            return names;
        }

        /// <summary>
        /// CSV parser for V0.5 S3: columns name,sex[,origin]. '#' comments, blank lines and a 'name' header are skipped;
        /// Sora is dropped. Rows without an explicit M/F (or Male/Female) sex column are warned and skipped (no guessing).
        /// </summary>
        public static List<NamePoolEntry> ParseEntries(string text, string label = "names")
        {
            var raw = new List<NamePoolEntry>();
            if (string.IsNullOrEmpty(text)) return raw;
            foreach (var line in text.Replace("\r", "").Split('\n'))
            {
                string l = line.Trim();
                if (l.Length == 0 || l.StartsWith("#", StringComparison.Ordinal)) continue;
                int c1 = l.IndexOf(',');
                string n = (c1 >= 0 ? l.Substring(0, c1) : l).Trim().Trim('"');
                if (n.Length == 0 || string.Equals(n, "name", StringComparison.OrdinalIgnoreCase)) continue;
                if (c1 < 0)
                {
                    StoryLog.Warn($"[Identity] {label}: '{n}' has no explicit sex column (M/F); skipped.");
                    continue;
                }
                string rest = l.Substring(c1 + 1);
                int c2 = rest.IndexOf(',');
                string sexCol = (c2 >= 0 ? rest.Substring(0, c2) : rest).Trim().Trim('"');
                if (!SunshineAvatar.TryParseSex(sexCol, out var sex))
                {
                    StoryLog.Warn($"[Identity] {label}: '{n}' has invalid sex '{sexCol}' (expected M or F); skipped.");
                    continue;
                }
                if (n.Length > MaxNameLength)
                    StoryLog.Warn($"[Identity] {label}: '{n}' is longer than {MaxNameLength} letters (it may not fit the name tags).");
                raw.Add(new NamePoolEntry(n, sex));
            }
            return SunshineIdentity.CleanEntries(raw);
        }

        /// <summary>One name per line (first CSV column); '#' comments, blank lines and a 'name' header are skipped. Sora is dropped.</summary>
        public static List<string> ParseNames(string text, string label = "names")
        {
            var raw = new List<string>();
            if (string.IsNullOrEmpty(text)) return raw;
            foreach (var line in text.Replace("\r", "").Split('\n'))
            {
                string l = line.Trim();
                if (l.Length == 0 || l.StartsWith("#", StringComparison.Ordinal)) continue;
                int comma = l.IndexOf(',');
                string n = (comma >= 0 ? l.Substring(0, comma) : l).Trim().Trim('"');
                if (n.Length == 0 || string.Equals(n, "name", StringComparison.OrdinalIgnoreCase)) continue;
                if (n.Length > MaxNameLength) StoryLog.Warn($"[Identity] {label}: '{n}' is longer than {MaxNameLength} letters (it may not fit the name tags).");
                raw.Add(n);
            }
            return SunshineIdentity.Clean(raw);
        }

        /// <summary>Fallback sex-tagged pool (exact match to Resources/SunshineNames.csv: 23 Male + 22 Female = 45).</summary>
        public static readonly NamePoolEntry[] BuiltInEntries =
        {
            new NamePoolEntry("Ana", SunshineSex.Female),
            new NamePoolEntry("Ben", SunshineSex.Male),
            new NamePoolEntry("Chen", SunshineSex.Male),
            new NamePoolEntry("Dara", SunshineSex.Female),
            new NamePoolEntry("Eli", SunshineSex.Male),
            new NamePoolEntry("Femi", SunshineSex.Male),
            new NamePoolEntry("Gus", SunshineSex.Male),
            new NamePoolEntry("Hana", SunshineSex.Female),
            new NamePoolEntry("Ivo", SunshineSex.Male),
            new NamePoolEntry("Jun", SunshineSex.Female),
            new NamePoolEntry("Kai", SunshineSex.Male),
            new NamePoolEntry("Lena", SunshineSex.Female),
            new NamePoolEntry("Mio", SunshineSex.Female),
            new NamePoolEntry("Nils", SunshineSex.Male),
            new NamePoolEntry("Omar", SunshineSex.Male),
            new NamePoolEntry("Pia", SunshineSex.Female),
            new NamePoolEntry("Quinn", SunshineSex.Female),
            new NamePoolEntry("Ravi", SunshineSex.Male),
            new NamePoolEntry("Sami", SunshineSex.Male),
            new NamePoolEntry("Tomo", SunshineSex.Female),
            new NamePoolEntry("Uma", SunshineSex.Female),
            new NamePoolEntry("Vera", SunshineSex.Female),
            new NamePoolEntry("Wim", SunshineSex.Male),
            new NamePoolEntry("Xia", SunshineSex.Female),
            new NamePoolEntry("Yuki", SunshineSex.Female),
            new NamePoolEntry("Zane", SunshineSex.Male),
            new NamePoolEntry("Aiko", SunshineSex.Female),
            new NamePoolEntry("Bo", SunshineSex.Male),
            new NamePoolEntry("Cleo", SunshineSex.Female),
            new NamePoolEntry("Dev", SunshineSex.Male),
            new NamePoolEntry("Emre", SunshineSex.Male),
            new NamePoolEntry("Finn", SunshineSex.Male),
            new NamePoolEntry("Gael", SunshineSex.Male),
            new NamePoolEntry("Hugo", SunshineSex.Male),
            new NamePoolEntry("Ines", SunshineSex.Female),
            new NamePoolEntry("Jae", SunshineSex.Female),
            new NamePoolEntry("Kofi", SunshineSex.Male),
            new NamePoolEntry("Lior", SunshineSex.Female),
            new NamePoolEntry("Mira", SunshineSex.Female),
            new NamePoolEntry("Noor", SunshineSex.Female),
            new NamePoolEntry("Otto", SunshineSex.Male),
            new NamePoolEntry("Rosa", SunshineSex.Female),
            new NamePoolEntry("Taro", SunshineSex.Male),
            new NamePoolEntry("Ugo", SunshineSex.Male),
            new NamePoolEntry("Zoe", SunshineSex.Female),
        };

        /// <summary>Fallback bare names (same order as <see cref="BuiltInEntries"/>).</summary>
        public static readonly string[] BuiltInNames =
        {
            "Ana", "Ben", "Chen", "Dara", "Eli", "Femi", "Gus", "Hana", "Ivo", "Jun",
            "Kai", "Lena", "Mio", "Nils", "Omar", "Pia", "Quinn", "Ravi", "Sami", "Tomo",
            "Uma", "Vera", "Wim", "Xia", "Yuki", "Zane", "Aiko", "Bo", "Cleo", "Dev",
            "Emre", "Finn", "Gael", "Hugo", "Ines", "Jae", "Kofi", "Lior", "Mira", "Noor",
            "Otto", "Rosa", "Taro", "Ugo", "Zoe",
        };
    }
}
