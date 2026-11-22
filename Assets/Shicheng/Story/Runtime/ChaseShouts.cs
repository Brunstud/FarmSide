using System;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-C: she calls out while she hunts (the chase core of D3-B has no voice). Listens to chase:state:*; while the state is
    /// Chase / Lost / Search / Patrol she says one line every 8-15 s, picked by the current Anxiety tier (&lt; 34 pleading,
    /// 34-66 frantic, &gt; 66 sobbing: lines L_d3_shout_&lt;tier&gt;_&lt;n&gt; in d3_main.story). Never talks over herself and never
    /// repeats the previous line of the tier. ChaseTask is not touched.
    /// </summary>
    public sealed class ChaseShouts : MonoBehaviour
    {
        public NpcDirector director;
        [Min(1f)] public float minSeconds = ChaseShoutRules.MinSeconds;
        [Min(1f)] public float maxSeconds = ChaseShoutRules.MaxSeconds;

        readonly int[] lastPick = { -1, -1, -1 };
        System.Random rng = new System.Random(Environment.TickCount);
        ChaseState state = ChaseState.None;
        double nextAt;
        int handle;

        public static ChaseShouts Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<ChaseShouts>(out var s)) s = director.gameObject.AddComponent<ChaseShouts>();
            s.director = director;
            return s;
        }

        static double Now => Time.timeAsDouble;

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable() => StoryBus.Signal -= OnSignal;

        void OnSignal(string signal)
        {
            if (signal == ChaseTask.SignalStart)
            {
                ScheduleNext();
            }
            else if (signal == ChaseTask.SignalEnd)
            {
                state = ChaseState.None;
            }
            else if (signal != null && signal.StartsWith(ChaseTask.SignalStatePrefix, StringComparison.Ordinal) &&
                     Enum.TryParse(signal.Substring(ChaseTask.SignalStatePrefix.Length), true, out ChaseState parsed))
            {
                state = parsed;
            }
        }

        void ScheduleNext() => nextAt = Now + minSeconds + rng.NextDouble() * Math.Max(0f, maxSeconds - minSeconds);

        void Update()
        {
            if (director == null || !director.isActiveAndEnabled || director.State == null || director.actor == null) return;
            if (!ChaseShoutRules.Shouts(state) || Now < nextAt) return;
            var actor = director.actor;
            if (handle != 0 && actor.IsSpeaking(handle)) return;   // never over her own line
            ScheduleNext();
            int tier = ChaseShoutRules.Tier(director.State.Get(NpcStat.Anxiety));
            // two or three lines per tier; take one that exists and differs from the last
            int pick = -1;
            int start = rng.Next(1, 4);
            for (int i = 0; i < 3 && pick < 0; i++)
            {
                int n = (start - 1 + i) % 3 + 1;
                if (n != lastPick[tier] && director.Library.Lines.Contains(ChaseShoutRules.LineId(tier, n))) pick = n;
            }
            if (pick < 0) return;
            lastPick[tier] = pick;
            if (actor.Say(ChaseShoutRules.LineId(tier, pick), out int h)) handle = h;
        }
    }
}
