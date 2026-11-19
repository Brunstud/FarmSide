using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// Who the player is, and who the robots used to be.
    /// Start of a run: the current character is name #(baseCount+1) of the pool; the first baseCount names are the
    /// "previous" characters, one per initial robot. Every death: the current name goes to the new robot and the player
    /// becomes the next name of the pool. Each round records the name and how long it lasted.
    /// F1.5: nothing is shown as UI any more; the name wall, the wrist tag and the robots' tags read this data.
    /// </summary>
    public class CopyRegistry : MonoBehaviour
    {
        public struct Round
        {
            public string Name;
            public float Seconds;
        }

        public FinaleConfig config;

        public string CurrentName { get; private set; } = "";
        public int Deaths { get; private set; }
        /// <summary>1-based number of the current character in the pool (baseCount + deaths + 1).</summary>
        public int CopyNumber => BaseCount + Deaths + 1;
        /// <summary>Characters that did not make it, oldest first (the initial robots, then every death).</summary>
        public IReadOnlyList<string> PreviousNames => previous;
        public IReadOnlyList<Round> Rounds => rounds;
        /// <summary>The round that ended last (empty before the first death).</summary>
        public Round LastRound => rounds.Count > 0 ? rounds[rounds.Count - 1] : default;

        readonly List<string> previous = new List<string>();
        readonly List<Round> rounds = new List<Round>();
        float roundStart;

        int BaseCount => config != null ? config.baseCount : 6;

        void Awake() => ResetRun();

        /// <summary>A fresh run: no deaths, the first baseCount names are the robots.</summary>
        public void ResetRun()
        {
            Deaths = 0;
            previous.Clear();
            rounds.Clear();
            for (int i = 0; i < BaseCount; i++) previous.Add(NameAt(i));
            CurrentName = NameAt(BaseCount);
        }

        public void BeginRound() => roundStart = Time.time;

        /// <summary>Record the round that just ended (the current character died or escaped).</summary>
        public Round EndRound()
        {
            var r = new Round { Name = CurrentName, Seconds = Mathf.Max(0f, Time.time - roundStart) };
            rounds.Add(r);
            return r;
        }

        /// <summary>The current character died: it becomes a robot, the player becomes the next name.</summary>
        public void NextCharacter()
        {
            previous.Add(CurrentName);
            Deaths++;
            CurrentName = NameAt(BaseCount + Deaths);
            Debug.Log($"[Finale] copy #{CopyNumber}: you are {CurrentName} now ({Deaths} death(s)).");
        }

        /// <summary>
        /// Names for a round of 'count' robots: the original ones (oldest first) plus the most recent deaths, so a
        /// newly dead character always has its robot. When the cap is lower than that, the newest deaths win.
        /// </summary>
        public List<string> NamesForRound(int count)
        {
            var result = new List<string>(count);
            if (count <= 0) return result;
            int deadSinceStart = previous.Count - BaseCount;   // == Deaths
            int recent = Mathf.Clamp(deadSinceStart, 0, count);
            int originals = Mathf.Min(count - recent, Mathf.Min(BaseCount, previous.Count));
            for (int i = 0; i < originals; i++) result.Add(previous[i]);
            for (int i = previous.Count - recent; i < previous.Count; i++) result.Add(previous[i]);
            while (result.Count < count) result.Add(NameAt(result.Count));   // only if the pool is shorter than needed
            return result;
        }

        /// <summary>A name for an extra robot spawned behind the player (one of the previous characters, at random).</summary>
        public string RandomPreviousName(System.Random rng)
        {
            if (previous.Count == 0) return "?";
            return previous[rng.Next(previous.Count)];
        }

        /// <summary>Pool name i; past the end of the pool the names repeat with a number ("Ren 2").</summary>
        public string NameAt(int i)
        {
            var pool = config != null ? config.characterNames : null;
            if (pool == null || pool.Count == 0) return "#" + (i + 1);
            string n = pool[i % pool.Count];
            int lap = i / pool.Count;
            return lap == 0 ? n : n + " " + (lap + 1);
        }
    }
}
