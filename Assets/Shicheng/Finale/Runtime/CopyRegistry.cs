using System;
using System.Collections.Generic;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// The Finale's record of the run: who the player is, the robots' names, the deaths inside the Finale (time, notes
    /// read, place). P1: the names come from SunshineRegistry (Story/Identity) — CurrentName is the registry's current
    /// Sunshine; InitialNames (the robots present from the start, count unchanged = FinaleConfig.InitialRobotCount) are
    /// #1-#3 followed by this run's deaths before the Finale (Tea / Chase1), repeated when there are fewer names than
    /// robots; a death in the Finale calls SunshineRegistry.RecordDeath(Finale). Robot counts, layers and the name wall
    /// clearing are unchanged (A/B/C layers are P3).
    /// </summary>
    public class CopyRegistry : MonoBehaviour
    {
        public enum DeathCause { None, Captured, GaveUp, Debug }

        public readonly struct Round
        {
            public readonly string Name;
            public readonly float Seconds;
            public readonly int UVNotesRead;
            public readonly DeathCause Cause;
            public readonly int DeathNumber;
            public readonly Vector3 DeathFeet;
            public readonly Vector3 DeathForward;

            public Round(string name, float seconds, int uvNotesRead, DeathCause cause, int deathNumber,
                Vector3 deathFeet, Vector3 deathForward)
            {
                Name = name;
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

        /// <summary>P1: the registry's current Sunshine.</summary>
        public string CurrentName => SunshineRegistry.CurrentName;
        /// <summary>Deaths inside the Finale (this scene).</summary>
        public int Deaths => deaths.Count;
        /// <summary>P1: the registry's Sunshine number (#5 = the first player identity).</summary>
        public int CopyNumber => SunshineRegistry.CurrentIndex;
        public int PoolCount => SunshineRegistry.Instance.Pool.Count;
        public int PoolPosition => PoolCount == 0 ? 0 : (CopyNumber - SunshineIdentity.FirstPlayerIndex + SunshineIdentity.PredecessorCauses.Length) % PoolCount + 1;
        public int UVNotesRead => readNotes.Count;
        public IReadOnlyList<string> InitialNames
        {
            get
            {
                RefreshInitialNames();
                return initialNames;
            }
        }
        public IReadOnlyList<Round> Rounds => rounds;
        public IReadOnlyList<Round> DeathRecords => deaths;

        readonly List<string> initialNames = new List<string>();
        int initialVersion = -1;
        readonly List<Round> rounds = new List<Round>();
        readonly List<Round> deaths = new List<Round>();
        readonly HashSet<int> readNotes = new HashSet<int>();
        float roundStart;
        int roundNotesRead;

        void Awake() => ResetRun();

        public void ResetRun()
        {
            initialNames.Clear();
            initialVersion = -1;
            rounds.Clear();
            deaths.Clear();
            readNotes.Clear();
            roundNotesRead = 0;
            RefreshInitialNames();
        }

        /// <summary>P1: rebuild the robots' names when the registry changed (a Tea / Chase1 death before the Finale, a new run).</summary>
        void RefreshInitialNames()
        {
            var run = SunshineRegistry.Instance;
            if (initialVersion == run.Version && initialNames.Count > 0) return;
            initialVersion = run.Version;
            initialNames.Clear();
            int count = config != null ? config.InitialRobotCount : 0;
            var source = BuildNameSource(run);
            for (int i = 0; i < count; i++) initialNames.Add(source.Count == 0 ? "?" : source[i % source.Count]);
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
            // P1: every death inside the Finale is a Finale death for the identity system (new name, grave, state reset).
            SunshineRegistry.RecordDeath(FarmSide.Story.Identity.DeathCause.Finale);
            return round;
        }

        Round CreateRound(DeathCause cause, int number, Vector3 feet, Vector3 forward) =>
            new Round(CurrentName, Mathf.Max(0f, Time.time - roundStart), roundNotesRead, cause, number, feet, forward);

        public static bool IsReservedName(string name) =>
            string.Equals(name, FinaleConfig.ReturnedName, StringComparison.OrdinalIgnoreCase);
    }
}
