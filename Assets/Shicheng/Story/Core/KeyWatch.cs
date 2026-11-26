using System;

namespace FarmSide.Story
{
    /// <summary>
    /// U-B: every tunable number of "she sees the player holding a key" (NpcStatsConfig &gt; settings &gt; keyWatch). Only the Day 3+ free mode
    /// (and Farm Life / Sandbox when allowSettled); never during a chase, the Finale or MainLineLogic.Blocked (Ending B done / released).
    /// Times are REAL seconds, distances metres.
    /// </summary>
    [Serializable]
    public class KeyWatchSettings
    {
        [UnityEngine.Tooltip("Master switch.")]
        public bool enabled = true;
        [UnityEngine.Tooltip("Item ids (ItemCatalog) that count as 'a key' (held.<id> is true). old_door_key is not in the default list.")]
        public string[] keyItems = { "study_key", "gate_key" };
        [UnityEngine.Tooltip("Also run in Farm Life / Sandbox (StatPhase.Settled). The formal story runs it from Day 3 (StatPhase.Free) either way.")]
        public bool allowSettled = true;

        [UnityEngine.Header("Notice")]
        [UnityEngine.Tooltip("She must see the player holding a key this long in a row before she walks over (s).")]
        public float noticeSeconds = 0.8f;
        [UnityEngine.Tooltip("After a session ended (key put down / given up) she does not start another within this time (s).")]
        public float cooldownSeconds = 20f;
        [UnityEngine.Tooltip("She gives up walking over after this long (s) and goes back to her routine (then the cooldown runs).")]
        public float approachGiveUpSeconds = 45f;

        [UnityEngine.Header("Tiers by Control")]
        [UnityEngine.Tooltip("Control below this: she asks what the key is for and stays near (Ask).")]
        public float demandFromControl = 40f;
        [UnityEngine.Tooltip("From this Control she follows close and keeps up at a jog (Pursue). Between the two: she asks outright and follows (Demand).")]
        public float pursueFromControl = 70f;

        [UnityEngine.Header("Distance (path distance to the player, m)")]
        public float askDistance = 2.2f;
        public float demandDistance = 1.5f;
        public float pursueDistance = 1.1f;
        [UnityEngine.Tooltip("Every escalation level brings her this much closer (never nearer than minDistance).")]
        public float tightenPerLevel = 0.15f;
        public float minDistance = 0.9f;
        [UnityEngine.Tooltip("She re-walks to the player once they are this much farther than her wanted distance (m).")]
        public float slack = 0.7f;
        [UnityEngine.Tooltip("Pursue: she jogs while farther than this (m), else walks.")]
        public float jogBeyond = 3f;

        [UnityEngine.Header("Escalation (the player keeps holding it)")]
        [UnityEngine.Tooltip("Every this many seconds (not counting while she speaks) the pressure rises one level: Suspicion up, a heavier line.")]
        public float escalateSeconds = 20f;
        [UnityEngine.Tooltip("Highest level. At the cap she keeps staying close but nothing rises any more. Nothing ever holds the player's movement.")]
        public int maxLevel = 3;
        [UnityEngine.Tooltip("Suspicion added at each escalation.")]
        public float suspicionPerLevel = 5f;

        public float DistanceFor(KeyWatchTier tier, int level)
        {
            float d = tier == KeyWatchTier.Pursue ? pursueDistance : tier == KeyWatchTier.Demand ? demandDistance : askDistance;
            return Math.Max(minDistance, d - tightenPerLevel * Math.Max(0, level));
        }

        public bool IsKey(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || keyItems == null) return false;
            foreach (var k in keyItems) if (string.Equals(k, itemId, StringComparison.Ordinal)) return true;
            return false;
        }
    }

    public enum KeyWatchTier { Ask, Demand, Pursue }
    public enum KeyWatchCue { None, Ask, Demand, Press, Release }
    public enum KeyWatchStage { Idle, Approach, Watch }

    /// <summary>What the coordinator knows this frame.</summary>
    public struct KeyWatchInput
    {
        /// <summary>The rules allow it (<see cref="KeyWatchRules.Allowed"/>) and she is free to act (not asleep, no story task, ...).</summary>
        public bool Allowed;
        /// <summary>She sees the player.</summary>
        public bool Sees;
        /// <summary>The player holds a key item.</summary>
        public bool Holding;
        /// <summary>She stands near enough (Approach -&gt; Watch).</summary>
        public bool Arrived;
        /// <summary>She is talking (the escalation timer waits).</summary>
        public bool Speaking;
        public float Control;
    }

    public struct KeyWatchResult
    {
        public KeyWatchCue Cue;
        public float SuspicionAdd;
        /// <summary>A session starts now (the coordinator walks her over; on failure it calls <see cref="KeyWatch.Cancel"/>).</summary>
        public bool Started;
        /// <summary>The session is over (Cue = Release when the player put the key down after she had spoken).</summary>
        public bool Ended;
    }

    public static class KeyWatchRules
    {
        public static KeyWatchTier TierFor(KeyWatchSettings s, float control) =>
            control >= s.pursueFromControl ? KeyWatchTier.Pursue : control >= s.demandFromControl ? KeyWatchTier.Demand : KeyWatchTier.Ask;

        /// <summary>
        /// The world allows it: the formal story from Day 3 (Free), or Farm Life / Sandbox (Settled) when allowed. Never Day 1-2 (Story), the
        /// Ending B life, a chase (Chase 1 loop, danger tea chase), the tea flow, nor MainLineLogic.Blocked (Ending B done / Finale released).
        /// </summary>
        public static bool Allowed(KeyWatchSettings s, StatPhase phase, bool blocked, bool chase1Loop, bool chaseActive, bool teaActive)
        {
            if (!s.enabled || blocked || chase1Loop || chaseActive || teaActive) return false;
            return phase == StatPhase.Free || (phase == StatPhase.Settled && s.allowSettled);
        }
    }

    /// <summary>
    /// U-B: the pure state machine. Idle -&gt; (she sees a key in hand for noticeSeconds) Approach -&gt; (arrived) Watch -&gt; (key put down) Release.
    /// In Watch the pressure rises one level every escalateSeconds up to maxLevel (Suspicion + a heavier line); a Control rise from Ask to Demand
    /// makes her say the request outright once. Putting the key down ends it at once (one soothing line if she had spoken); she then keeps off
    /// for cooldownSeconds. Nothing here touches the player.
    /// </summary>
    public sealed class KeyWatch
    {
        public KeyWatchStage Stage { get; private set; }
        public KeyWatchTier Tier { get; private set; }
        public int Level { get; private set; }
        /// <summary>Real seconds since the last line / level (Watch) or since the walk began (Approach).</summary>
        public float Clock { get; private set; }
        public float Cooldown { get; private set; }
        public float Noticed { get; private set; }
        /// <summary>She has said at least her first line in this session (so a release gets a soothing line).</summary>
        public bool Spoke { get; private set; }
        public bool Active => Stage != KeyWatchStage.Idle;

        KeyWatchTier spokenTier;

        public KeyWatchResult Tick(float dt, KeyWatchInput input, KeyWatchSettings s)
        {
            dt = Math.Max(0f, dt);
            if (Cooldown > 0f) Cooldown = Math.Max(0f, Cooldown - dt);
            var r = new KeyWatchResult();
            switch (Stage)
            {
                case KeyWatchStage.Idle:
                    if (!input.Allowed || !input.Sees || !input.Holding || Cooldown > 0f) { Noticed = 0f; return r; }
                    Noticed += dt;
                    if (Noticed < s.noticeSeconds) return r;
                    Stage = KeyWatchStage.Approach;
                    Tier = KeyWatchRules.TierFor(s, input.Control);
                    Level = 0;
                    Clock = 0f;
                    Noticed = 0f;
                    Spoke = false;
                    r.Started = true;
                    return r;

                case KeyWatchStage.Approach:
                    if (!input.Allowed || !input.Holding) return End(r, s, silent: true);   // put it down on the way: nothing was said, nothing to soothe
                    Raise(s, input.Control);
                    if (input.Arrived)
                    {
                        Stage = KeyWatchStage.Watch;
                        Clock = 0f;
                        Spoke = true;
                        spokenTier = Tier;
                        r.Cue = Tier == KeyWatchTier.Ask ? KeyWatchCue.Ask : KeyWatchCue.Demand;
                        return r;
                    }
                    Clock += dt;
                    if (Clock > s.approachGiveUpSeconds) return End(r, s, silent: true);
                    return r;

                case KeyWatchStage.Watch:
                    if (!input.Allowed) return End(r, s, silent: true);
                    if (!input.Holding) return End(r, s, silent: false);
                    Raise(s, input.Control);
                    if (spokenTier == KeyWatchTier.Ask && Tier != KeyWatchTier.Ask)
                    {
                        spokenTier = Tier;   // Control rose while she watched: now she says it outright
                        Clock = 0f;
                        r.Cue = KeyWatchCue.Demand;
                        return r;
                    }
                    if (!input.Speaking) Clock += dt;
                    if (Clock >= s.escalateSeconds && Level < s.maxLevel)
                    {
                        Level++;
                        Clock = 0f;
                        r.Cue = KeyWatchCue.Press;
                        r.SuspicionAdd = s.suspicionPerLevel;
                    }
                    return r;
            }
            return r;
        }

        /// <summary>The coordinator could not start her (task missing, no player): back to Idle with the cooldown.</summary>
        public void Cancel(KeyWatchSettings s)
        {
            Stage = KeyWatchStage.Idle;
            Cooldown = s.cooldownSeconds;
            Noticed = 0f;
        }

        /// <summary>Stop at once (taken over, player asleep, save loaded): no line, the cooldown does not run.</summary>
        public void Reset()
        {
            Stage = KeyWatchStage.Idle;
            Cooldown = 0f;
            Noticed = 0f;
            Level = 0;
            Clock = 0f;
            Spoke = false;
        }

        void Raise(KeyWatchSettings s, float control)
        {
            var wanted = KeyWatchRules.TierFor(s, control);
            if (wanted > Tier) Tier = wanted;   // the pressure never drops within a session
        }

        KeyWatchResult End(KeyWatchResult r, KeyWatchSettings s, bool silent)
        {
            r.Ended = true;
            if (!silent && Spoke) r.Cue = KeyWatchCue.Release;
            Stage = KeyWatchStage.Idle;
            Cooldown = s.cooldownSeconds;
            Noticed = 0f;
            return r;
        }
    }
}
