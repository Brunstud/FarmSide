using System;
using System.Collections.Generic;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// The Finale's record of the run: who the player is, the robots' names, the deaths inside the Finale (time, notes
    /// read, place). Every name and death count comes from SunshineRegistry (Story/Identity):
    ///   - <see cref="Roster"/>: the robots by layer (Finale.md M7.3, <see cref="FinaleRoster"/>): A = #1, #2 + Tea deaths,
    ///     B = #3 + Chase 1 deaths, C = Finale deaths; caps and speeds in FinaleConfig. No deaths = 3 robots (2 A + 1 B).
    ///   - <see cref="WallNames"/>: #1-#3 (crossed), Sora, then every death of this run (crossed).
    ///   - A death in the Finale calls SunshineRegistry.RecordDeath(Finale); this component keeps where it happened
    ///     (the C robot of that death stands there), numbered by the run's Finale deaths.
    /// </summary>
    public class CopyRegistry : MonoBehaviour
    {
        public enum DeathCause { None, Captured, GaveUp, Debug }

        public readonly struct Round
        {
            public readonly string Name;
            public readonly SunshineSex Sex;
            public readonly string Model;
            public readonly float Seconds;
            public readonly int UVNotesRead;
            public readonly DeathCause Cause;
            /// <summary>Finale death number of this run (1 = the first), 0 for a round that ended without dying.</summary>
            public readonly int DeathNumber;
            public readonly Vector3 DeathFeet;
            public readonly Vector3 DeathForward;

            public Round(string name, float seconds, int uvNotesRead, DeathCause cause, int deathNumber,
                Vector3 deathFeet, Vector3 deathForward, SunshineSex sex = SunshineSex.Male, string model = null)
            {
                Name = name;
                Sex = sex;
                Model = SunshineAvatar.NormalizeModel(model, sex);
                Seconds = seconds;
                UVNotesRead = uvNotesRead;
                Cause = cause;
                DeathNumber = deathNumber;
                DeathFeet = deathFeet;
                DeathForward = deathForward;
            }
        }

        public const string NoteReadSignalPrefix = "finale:note_read:";

        public FinaleConfig config;

        /// <summary>The registry's current Sunshine.</summary>
        public string CurrentName => SunshineRegistry.CurrentName;
        public SunshineSex CurrentSex => SunshineRegistry.CurrentSex;
        public string CurrentModel => SunshineRegistry.CurrentModel;
        /// <summary>Deaths inside the Finale in this run (SunshineRegistry).</summary>
        public int Deaths => SunshineRegistry.Instance.FinaleDeaths;
        /// <summary>The registry's Sunshine number (#5 = the first player identity).</summary>
        public int CopyNumber => SunshineRegistry.CurrentIndex;
        public int PoolCount => SunshineRegistry.Instance.Pool.Count;
        public int PoolPosition => PoolCount == 0 ? 0 : (CopyNumber - SunshineIdentity.FirstPlayerIndex + SunshineIdentity.PredecessorCauses.Length) % PoolCount + 1;
        public int UVNotesRead => readNotes.Count;

        /// <summary>The robots of the current roster, A first, then B, then C (rebuilt when the registry changed).</summary>
        public IReadOnlyList<RobotSlot> Roster
        {
            get
            {
                Refresh();
                return roster;
            }
        }

        /// <summary>The name wall entries (rebuilt when the registry changed).</summary>
        public IReadOnlyList<WallName> WallNames
        {
            get
            {
                Refresh();
                return wall;
            }
        }

        /// <summary>Names of the robots present at the entrance (A and B layers).</summary>
        public List<string> InitialNames
        {
            get
            {
                var list = new List<string>();
                foreach (var s in Roster) if (s.Layer != RobotLayer.C) list.Add(s.Name);
                return list;
            }
        }

        public IReadOnlyList<Round> Rounds => rounds;
        /// <summary>Deaths that happened while this Finale scene was loaded (with their place).</summary>
        public IReadOnlyList<Round> DeathRecords => deaths;

        readonly List<RobotSlot> roster = new List<RobotSlot>();
        readonly List<WallName> wall = new List<WallName>();
        int builtVersion = -1;
        FinaleConfig builtConfig;
        readonly List<Round> rounds = new List<Round>();
        readonly List<Round> deaths = new List<Round>();
        readonly HashSet<int> readNotes = new HashSet<int>();
        float roundStart;
        int roundNotesRead;

        void Awake() => ResetRun();

        public void ResetRun()
        {
            builtVersion = -1;
            rounds.Clear();
            deaths.Clear();
            readNotes.Clear();
            roundNotesRead = 0;
            Refresh();
        }

        void Refresh()
        {
            var run = SunshineRegistry.Instance;
            if (builtVersion == run.Version && builtConfig == config) return;
            builtVersion = run.Version;
            builtConfig = config;
            roster.Clear();
            roster.AddRange(FinaleRoster.Build(run, config != null ? config.RosterLimits : new FinaleRosterLimits()));
            wall.Clear();
            wall.AddRange(FinaleRoster.WallNames(run));
        }

        /// <summary>The place of a Finale death (run numbering), if it happened while this scene was loaded.</summary>
        public bool TryGetDeath(int finaleDeathNumber, out Round round)
        {
            foreach (var d in deaths)
                if (d.DeathNumber == finaleDeathNumber)
                {
                    round = d;
                    return true;
                }
            round = default;
            return false;
        }

        /// <summary>
        /// Signer of UV note <paramref name="signerIndex"/>: #1-#3, then this run's deaths before the Finale (Tea /
        /// Chase 1), cycled (unchanged since F1.5; the clue layout of M7.4 is P3).
        /// </summary>
        public string SignerName(int signerIndex)
        {
            var source = BuildNameSource(SunshineRegistry.Instance);
            if (source.Count == 0 || signerIndex < 0) return "?";
            return source[signerIndex % source.Count];
        }

        /// <summary>#1-#3, then this run's deaths before the Finale (Tea / Chase1), oldest first. Sora never becomes a robot.</summary>
        public static List<string> BuildNameSource(SunshineIdentity run)
        {
            var list = new List<string>();
            if (run == null) return list;
            foreach (var p in run.Predecessors) if (!IsReservedName(p.Name)) list.Add(p.Name);
            foreach (var h in run.History)
                if (h.Cause != FarmSide.Story.Identity.DeathCause.Finale && !IsReservedName(h.Name)) list.Add(h.Name);
            return list;
        }

        public void BeginRound()
        {
            roundStart = Time.time;
            roundNotesRead = 0;
        }

        public bool MarkNoteRead(int index)
        {
            if (!readNotes.Add(index)) return false;
            roundNotesRead++;
            GameEvents.Raise(NoteReadSignalPrefix + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }

        public void EndRound() => rounds.Add(CreateRound(DeathCause.None, 0, default, default));

        public Round RecordDeath(DeathCause cause, Vector3 feet, Vector3 forward)
        {
            var round = CreateRound(cause, Deaths + 1, feet, forward);
            deaths.Add(round);
            rounds.Add(round);
            // Every death inside the Finale is a Finale death for the identity system (new name, grave, C robot).
            // D3-A: through the single death entry (dedupe); the Finale keeps its own checkpoint retry.
            FarmSide.Story.Identity.DeathCoordinator.Die(FarmSide.Story.Identity.DeathCause.Finale);
            return round;
        }

        Round CreateRound(DeathCause cause, int number, Vector3 feet, Vector3 forward) =>
            new Round(CurrentName, Mathf.Max(0f, Time.time - roundStart), roundNotesRead, cause, number, feet, forward, CurrentSex, CurrentModel);

        public static bool IsReservedName(string name) =>
            string.Equals(name, FinaleConfig.ReturnedName, StringComparison.OrdinalIgnoreCase);
    }
}
