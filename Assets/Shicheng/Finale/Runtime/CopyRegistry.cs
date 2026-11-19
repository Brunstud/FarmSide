using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Finale
{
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

        public string CurrentName { get; private set; } = "";
        public int Deaths => deaths.Count;
        public int CopyNumber => InitialNames.Count + Deaths + 1;
        public int PoolCount => pool.Count;
        public int PoolPosition => PoolCount == 0 ? 0 : (CopyNumber - 1) % PoolCount + 1;
        public int UVNotesRead => readNotes.Count;
        public IReadOnlyList<string> InitialNames => initialNames;
        public IReadOnlyList<Round> Rounds => rounds;
        public IReadOnlyList<Round> DeathRecords => deaths;

        readonly List<string> pool = new List<string>();
        readonly List<string> initialNames = new List<string>();
        readonly List<Round> rounds = new List<Round>();
        readonly List<Round> deaths = new List<Round>();
        readonly HashSet<int> readNotes = new HashSet<int>();
        float roundStart;
        int roundNotesRead;

        void Awake() => ResetRun();

        public void ResetRun()
        {
            pool.Clear();
            initialNames.Clear();
            rounds.Clear();
            deaths.Clear();
            readNotes.Clear();
            roundNotesRead = 0;

            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (config != null)
            {
                foreach (string candidate in config.characterNames)
                {
                    string name = candidate?.Trim();
                    if (!string.IsNullOrEmpty(name) && !IsReservedName(name) && unique.Add(name))
                        pool.Add(name);
                }
            }

            // Seed independently of the robot spawn RNG and preserve this order across deaths.
            var rng = new System.Random(Guid.NewGuid().GetHashCode());
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int count = config != null ? config.InitialRobotCount : 0;
            for (int i = 0; i < count; i++) initialNames.Add(NameAt(i));
            CurrentName = NameAt(count);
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
            CurrentName = NameAt(CopyNumber - 1);
            return round;
        }

        Round CreateRound(DeathCause cause, int number, Vector3 feet, Vector3 forward) =>
            new Round(CurrentName, Mathf.Max(0f, Time.time - roundStart), roundNotesRead, cause, number, feet, forward);

        public static bool IsReservedName(string name) =>
            string.Equals(name, FinaleConfig.ReturnedName, StringComparison.OrdinalIgnoreCase);

        string NameAt(int index) => pool.Count == 0 ? "?" : pool[index % pool.Count];
    }
}
