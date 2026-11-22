using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Identity
{
    /// <summary>
    /// P1 (Finale.md M7.2): the run's identity service — a static facade over one <see cref="SunshineIdentity"/>, not in
    /// any scene. Initialized by RuntimeInitializeOnLoadMethod (a fresh run with a random seed); the menu's Start /
    /// Restart calls <see cref="Reset"/> for a new run. The name pool is Resources/SunshineNames (one name per line,
    /// '#' comments, an optional 'name' header), falling back to a built-in list.
    /// Readers: the wrist band (PlayerIdentity.Provider), the Finale (CopyRegistry / NameTag / WristTag / NameWall), the
    /// graveyard sync and the NPC state (identity reset). Writers: RecordDeath (Tea / Chase1 / Finale) and the save.
    /// </summary>
    public static class SunshineRegistry
    {
        public const string NamesResource = "SunshineNames";
        public const int MaxNameLength = 10;

        static SunshineIdentity instance;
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
            Use(new SunshineIdentity(Names(), s));
            Debug.Log($"[Identity] new run (seed {s}): #1 {instance.Predecessors[0].Name}, #2 {instance.Predecessors[1].Name}, #3 {instance.Predecessors[2].Name}, #4 {SunshineIdentity.FixedName}, you are #{instance.CurrentIndex} {instance.CurrentName}.");
        }

        /// <summary>Restore a saved run (save loading). Raises <see cref="OnRunStarted"/>, not <see cref="OnIdentityChanged"/>.</summary>
        public static void Restore(IdentitySnapshot snapshot)
        {
            if (snapshot == null) return;
            Use(SunshineIdentity.Restore(Names(), snapshot));
            Debug.Log($"[Identity] restored run (seed {instance.Seed}): you are #{instance.CurrentIndex} {instance.CurrentName}, {instance.History.Count} death(s).");
        }

        /// <summary>The current Sunshine dies (Tea, Chase1 or Finale); the next name takes over. Returns the record of the dead one.</summary>
        public static IdentityRecord RecordDeath(DeathCause cause)
        {
            var record = Instance.RecordDeath(cause);
            Debug.Log($"[Identity] {record} died; you are now #{instance.CurrentIndex} {instance.CurrentName}.");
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

        /// <summary>The name pool (resource or built-in), cleaned. Loaded once per play session.</summary>
        public static IReadOnlyList<string> Names()
        {
            if (names != null) return names;
            var asset = Resources.Load<TextAsset>(NamesResource);
            names = asset != null ? ParseNames(asset.text, NamesResource) : null;
            if (names == null || names.Count < SunshineIdentity.PredecessorCauses.Length + 2)
            {
                if (asset == null) Debug.LogWarning($"[Identity] Resources/{NamesResource} not found; using the built-in name pool.");
                else Debug.LogWarning($"[Identity] Resources/{NamesResource} has too few names; using the built-in name pool.");
                names = SunshineIdentity.Clean(BuiltInNames);
            }
            return names;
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

        /// <summary>Fallback pool (same as Resources/SunshineNames.csv at the time of writing).</summary>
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
