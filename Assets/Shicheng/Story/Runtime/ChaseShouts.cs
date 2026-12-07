using System;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-C: she calls out while she hunts (the chase core of D3-B has no voice). Listens to chase:state:*; while the state is
    /// Chase / Lost / Search / Patrol she says one line every 8-15 s, picked by the current Anxiety tier (&lt; 34 pleading,
    /// 34-66 frantic, &gt; 66 sobbing: lines L_d3_shout_&lt;tier&gt;_&lt;n&gt; in d3_main.story). Never talks over herself.
    /// Batch V03-R (R08): lines that imply she sees the player ("don't run", "where are you going") are only said while she
    /// really sees them (Chase state + a clear line); in Lost / Search / Patrol only the calls that name no place or action.
    /// No line is said again within 45 s while another one is left, and never the previous one. ChaseTask is not touched.
    /// </summary>
    public sealed class ChaseShouts : MonoBehaviour
    {
        public NpcDirector director;
        [Min(1f)] public float minSeconds = ChaseShoutRules.MinSeconds;
        [Min(1f)] public float maxSeconds = ChaseShoutRules.MaxSeconds;

        readonly int[] lastPick = { -1, -1, -1 };
        // when each line (tier, n - 1) was last said; very old = never
        readonly double[][] saidAt =
        {
            NewSaid(), NewSaid(), NewSaid(),
        };
        System.Random rng = new System.Random(Environment.TickCount);
        ChaseState state = ChaseState.None;
        double nextAt;
        double lastShoutAt = -1e9;
        int handle;

        static double[] NewSaid()
        {
            var a = new double[ChaseShoutRules.PerTier];
            for (int i = 0; i < a.Length; i++) a[i] = -1e9;
            return a;
        }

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
                lastShoutAt = -1e9;
                ScheduleNext();
            }
            else if (signal == ChaseTask.SignalEnd)
            {
                state = ChaseState.None;
            }
            else if (signal == ChasePacer.SignalBurst)
            {
                TryBurstShout();
            }
            else if (signal != null && signal.StartsWith(ChaseTask.SignalStatePrefix, StringComparison.Ordinal) &&
                     Enum.TryParse(signal.Substring(ChaseTask.SignalStatePrefix.Length), true, out ChaseState parsed))
            {
                state = parsed;
            }
        }

        void ScheduleNext() => nextAt = Now + minSeconds + rng.NextDouble() * Math.Max(0f, maxSeconds - minSeconds);

        void TryBurstShout()
        {
            if (director == null || !director.isActiveAndEnabled || director.State == null || director.actor == null) return;
            if (!ChaseShoutRules.Shouts(state)) return;
            var actor = director.actor;
            if (handle != 0 && actor.IsSpeaking(handle)) return;   // never over her own line
            var chaseSettings = director.Settings != null ? director.Settings.chase : null;
            float cooldown = chaseSettings != null && chaseSettings.pacing != null
                ? chaseSettings.pacing.burstShoutCooldown
                : ChaseShoutRules.BurstCooldownSeconds;
            if (!ChaseShoutRules.CanBurstShout(Now, lastShoutAt, cooldown)) return;
            int tier = ChaseShoutRules.Tier(director.State.Get(NpcStat.Anxiety));
            int pick = ChaseShoutRules.PickSightOnly(tier, lastPick[tier], saidAt[tier], Now,
                n => director.Library.Lines.Contains(ChaseShoutRules.LineId(tier, n)), rng.NextDouble());
            if (pick < 0) return;
            if (actor.Say(ChaseShoutRules.LineId(tier, pick), out int h))
            {
                handle = h;
                lastPick[tier] = pick;
                saidAt[tier][pick - 1] = Now;
                lastShoutAt = Now;
                ScheduleNext();
            }
        }

        void Update()
        {
            if (director == null || !director.isActiveAndEnabled || director.State == null || director.actor == null) return;
            if (!ChaseShoutRules.Shouts(state) || Now < nextAt) return;
            var actor = director.actor;
            if (handle != 0 && actor.IsSpeaking(handle)) return;   // never over her own line
            ScheduleNext();
            int tier = ChaseShoutRules.Tier(director.State.Get(NpcStat.Anxiety));
            bool sees = ChaseShoutRules.Sees(state, director.SeesPlayerRaw);
            int pick = ChaseShoutRules.Pick(tier, sees, lastPick[tier], saidAt[tier], Now,
                n => director.Library.Lines.Contains(ChaseShoutRules.LineId(tier, n)), rng.NextDouble());
            if (pick < 0) return;
            if (actor.Say(ChaseShoutRules.LineId(tier, pick), out int h))
            {
                handle = h;
                lastPick[tier] = pick;
                saidAt[tier][pick - 1] = Now;
                lastShoutAt = Now;
            }
        }
    }
}
