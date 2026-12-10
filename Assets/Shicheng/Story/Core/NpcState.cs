using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>P1 (KuriStateSystem v1.1): the 8 stored stats. mood is derived (<see cref="NpcStateModel.Mood"/>), never stored.</summary>
    public enum NpcStat { Energy, Hunger, Affection, Trust, Suspicion, Detection, Control, Anxiety }

    public enum NpcFlag
    {
        PlayerIdle, InForbiddenZone, HoldingSuspiciousItem, PlayerOutOfSight,
        NoiseMade, PlayerSpotted, DoorTampered, NearExit,
    }

    /// <summary>
    /// P1: which state rules apply (KuriStateSystem section 5).
    /// Story = Day 1-2 (only scripts write the relationship stats; anxiety still integrates; no detection / control).
    /// Free = Day 3 on in a story session (everything on).
    /// Settled = Farm Life / Sandbox (trust 100, suspicion / control 0, detection off, anxiety unused; affection grows).
    /// EndingB = the free life after ending B (as Settled, and affection is locked).
    /// </summary>
    public enum StatPhase { Story, Free, Settled, EndingB }

    /// <summary>P1: control level (KuriStateSystem 3.7). The behaviours each tier unlocks are P2.</summary>
    public enum ControlTier { None = 0, Request = 1, Remind = 2, Stalk = 3, Blink = 4, DangerTea = 5 }

    /// <summary>Blackboard keys owned by the NPC state model (read-only for scripts, except where noted).</summary>
    public static class NpcKeys
    {
        public static readonly string[] Stats =
        {
            "energy", "hunger", "affection", "trust", "suspicion", "detection", "control", "anxiety",
        };

        public static readonly string[] Flags =
        {
            "player_idle", "in_forbidden_zone", "holding_suspicious_item", "player_out_of_sight",
            "noise_made", "player_spotted", "door_tampered", "near_exit",
        };

        public const string Hour = "hour";
        public const string IsNight = "is_night";
        public const string Humming = "humming";
        public const string Activity = "activity";
        /// <summary>P1: derived mood (0-100), read-only, not saved.</summary>
        public const string Mood = "mood";
        /// <summary>P1: control tier 0-5 (int), read-only.</summary>
        public const string ControlTierKey = "control_tier";

        /// <summary>Other mirrored keys: game hour (float), night (bool), humming (bool), current activity (string).</summary>
        public static readonly string[] SystemKeys = { Hour, IsNight, Humming, Activity };

        /// <summary>P1: derived, read-only values mirrored every frame.</summary>
        public static readonly string[] Derived = { Mood, ControlTierKey };

        /// <summary>P1: keys removed by the migration (longing -&gt; anxiety, mask_crack -&gt; control). Writes are ignored with a warning.</summary>
        public static readonly string[] Removed = { "longing", "mask_crack" };

        public static IEnumerable<string> All
        {
            get
            {
                foreach (var k in Stats) yield return k;
                foreach (var k in Derived) yield return k;
                foreach (var k in Flags) yield return k;
                foreach (var k in SystemKeys) yield return k;
            }
        }

        public static bool TryStat(string key, out NpcStat stat)
        {
            int i = Array.IndexOf(Stats, key);
            stat = (NpcStat)Math.Max(0, i);
            return i >= 0;
        }

        public static bool TryFlag(string key, out NpcFlag flag)
        {
            int i = Array.IndexOf(Flags, key);
            flag = (NpcFlag)Math.Max(0, i);
            return i >= 0;
        }

        public static string Key(NpcStat s) => Stats[(int)s];
        public static string Key(NpcFlag f) => Flags[(int)f];

        public static bool IsRemoved(string key) => Array.IndexOf(Removed, key) >= 0;

        /// <summary>Scripts may set / add stats (the one-way ones only upward) and set door_tampered; everything else is read-only.</summary>
        public static bool IsScriptWritable(string key) => TryStat(key, out _) || key == "door_tampered";

        public static bool IsOwned(string key) =>
            Array.IndexOf(Stats, key) >= 0 || Array.IndexOf(Flags, key) >= 0 || Array.IndexOf(SystemKeys, key) >= 0 ||
            Array.IndexOf(Derived, key) >= 0;

        /// <summary>KuriStateSystem 1.3: affection, trust, suspicion, control and anxiety only grow within one identity.</summary>
        public static bool OnlyGrows(NpcStat s) =>
            s == NpcStat.Affection || s == NpcStat.Trust || s == NpcStat.Suspicion || s == NpcStat.Control || s == NpcStat.Anxiety;

        public static readonly string[] TierNames = { "none", "request", "remind", "stalk", "blink", "danger tea" };

        public static string TierName(ControlTier tier) => TierNames[Mathf.Clamp((int)tier, 0, TierNames.Length - 1)];
    }

    /// <summary>P1: a suspicious place or item and how much suspicion it writes when she catches the player (KuriStateSystem 3.5).</summary>
    [Serializable]
    public class SuspiciousEntry
    {
        public string id;
        public float suspicion;
        [Tooltip("Suspicious only from this story day on (0 = always). hand_mirror: 3.")]
        public int fromDay;

        public SuspiciousEntry() { }

        public SuspiciousEntry(string id, float suspicion, int fromDay = 0)
        {
            this.id = id;
            this.suspicion = suspicion;
            this.fromDay = fromDay;
        }
    }

    /// <summary>
    /// Every tunable number of the NPC state model (KuriStateSystem v1.1, section 7). Lives in the NpcStatsConfig
    /// ScriptableObject (Runtime); tests construct it directly. Rates are per real second unless the name says per hour
    /// (energy uses game hours: 1 game hour = 60 real seconds at the Day 3 flow speed).
    /// </summary>
    [Serializable]
    public class NpcStatsSettings
    {
        // 公式改了就加 1
        public const int NpcStatsModelVersion = 1;
        [Header("Start values (0-100; trust and control depend on the identity, KuriStateSystem 6)")]
        public float energy = 90f;
        public float hunger = 20f;
        [Tooltip("P1-a patch: affection at game launch. It then only grows for the whole run (identity changes, Restart, " +
                 "Farm Life and ending B keep it; not saved to disk).")]
        public float affection = 20f;
        public float suspicion = 0f;
        public float detection = 0f;
        public float anxiety = 0f;

        [Header("Identity (KuriStateSystem 6)")]
        [Tooltip("Index of the first Sunshine the player plays (#5).")]
        public int firstPlayerIndex = 5;
        [Tooltip("Trust at the start of the run (#5). D3-A (D-04): a new identity keeps the current trust.")]
        public float trustFirst = 70f;

        [Header("Death protection (D3-A, D-05/06): after any death control / anxiety = min(before, cap)")]
        public float controlCapOnDeath = 80f;
        public float anxietyCapOnDeath = 80f;

        [Header("Energy (per GAME hour; activities.csv energy_per_game_hour overrides while doing an activity)")]
        [Tooltip("Awake without an activity, or walking.")]
        public float energyAwakePerHour = -5f;
        [Tooltip("Asleep (used when the sleep activity has no energy_per_game_hour, and during clock jumps).")]
        public float energySleepPerHour = 11f;
        [Tooltip("Below this she must sleep (a daytime nap is allowed).")]
        public float sleepBelow = 10f;
        [Tooltip("While asleep, at or above this she must get up.")]
        public float wakeAbove = 90f;
        [Tooltip("Latest bedtime: from this hour she must sleep (unless she already woke up rested in this window).")]
        public float latestSleepHour = 1f;
        [Tooltip("Latest wake-up: reaching this hour asleep wakes her.")]
        public float latestWakeHour = 8f;
        [Tooltip("Clock jumps are simulated in steps of at most this many game hours (sleep rules applied per step).")]
        public float jumpStepHours = 0.25f;

        [Header("Hunger (D3-A, D-04: per GAME hour of normal flow; clock jumps add nothing)")]
        public float hungerPerGameHour = 6f;
        [Tooltip("Above this the routine inserts cook + eat.")]
        public float hungryAbove = 70f;
        [Tooltip("No cooking from this hour ...")]
        public float noCookFrom = 22f;
        [Tooltip("... until this hour.")]
        public float noCookUntil = 5f;

        [Header("Affection")]
        [Tooltip("Passive affection per second while she does an activity and the player is within nearDistance (Day 3+, Farm Life, Sandbox).")]
        public float affectionWorkNearRate = 0.02f;
        public float nearDistance = 3f;
        public float familiarAbove = 34f;
        public float intimateAbove = 67f;

        [Header("Trust (only from her assigned tasks, KuriStateSystem 3.4; the task board is P2)")]
        public float trustWithinT = 8f;
        public float trustWithin2T = 4f;
        public float trustWithin3T = 1f;

        [Header("Suspicion (written only when detection reaches 100, or by scripts)")]
        [Tooltip("Places: the forbidden StoryZones (severity on the StoryZone component, Shicheng_NPC/StoryZones). " +
                 "This value is only used by the debug overrides (Shift+n) of in_forbidden_zone / holding_suspicious_item.")]
        public float suspicionDebugOverride = 10f;
        [Tooltip("Key items (KuriStateSystem 3.5) and their suspicion. held.<id> comes from the XR selection (ItemCatalog) " +
                 "or item_pickup / item_drop signals. fromDay: suspicious only from that story day on.")]
        public SuspiciousEntry[] suspiciousItems =
        {
            new SuspiciousEntry("hand_mirror", 10f, 3), new SuspiciousEntry("fuse", 10f), new SuspiciousEntry("study_key", 10f),
            new SuspiciousEntry("gate_key", 10f), new SuspiciousEntry("old_door_key", 10f),
        };
        [Tooltip("door_tamper:* (touching / forcing a door).")]
        public float suspicionDoor = 15f;
        [Tooltip("A door_tamper counts as 'doing something suspicious' for this many seconds.")]
        public float doorActSeconds = 4f;
        [Tooltip("Legacy P2 signals kept for the scene: env:flicker at >= flickerAbove (every flickerRepeat s), story:suspicion_max at 100.")]
        public float flickerAbove = 70f;
        public float flickerRepeat = 20f;

        [Header("Detection (KuriStateSystem 3.6)")]
        [Tooltip("Per second at distance 0 while she sees the player doing something suspicious: gain * (1 - distance / detectionRange).")]
        public float detectionGain = 40f;
        public float detectionRange = 8f;
        public float detectionDecay = 20f;
        [Tooltip("At this value she goes 'hm?' (signal kuri:hm, once until detection is back to 0).")]
        public float detectionWarnAt = 50f;

        [Header("Control (D3-A, D-04: only an effective sighting raises it)")]
        [Tooltip("Added once each time detection reaches 100 (a discovery). Nothing else changes control.")]
        public float controlPerDiscovery = 15f;

        [Header("Anxiety (KuriStateSystem 3.8)")]
        [Tooltip("d(anxiety)/dt = r * affection / 100 while together.")]
        public float anxietyRate = 0.02f;
        [Tooltip("Together = within this distance and visible to each other, or in a story task.")]
        public float togetherDistance = 6f;
        [Tooltip("Player view cone (full angle) used for 'she is visible to the player'.")]
        public float playerViewAngle = 110f;
        [Tooltip("Above this, nudge lines use the '<id>_impatient' variant when it exists (key anxiety).")]
        public float impatientAbove = 70f;

        [Header("Mood (derived, KuriStateSystem 3.9)")]
        public float moodLowEnergy = 30f;
        public float moodPenalty = 15f;
        public float joyAbove = 65f;
        public float sadBelow = 35f;

        [Header("Talk distance (P1-a patch): d = max - affectionShrink*affection/100 - controlShrink*max(0, control-from)/(100-from)")]
        [Tooltip("Distance at affection 0 and control <= talkControlFrom (m).")]
        public float talkDistance = 2f;
        [Tooltip("Never closer than this (m).")]
        public float talkDistanceMin = 1f;
        [Tooltip("The more she likes the player, the closer she stands: -this at affection 100.")]
        public float talkAffectionShrink = 0.6f;
        [Tooltip("Control above talkControlFrom brings her closer (pressure): -this at control 100.")]
        public float talkControlShrink = 0.4f;
        public float talkControlFrom = 40f;

        [Header("Story zones (P1-a patch)")]
        [Tooltip("Enter / exit of a StoryZone is accepted after the head stayed in / out this long (seconds).")]
        public float zoneHysteresis = 0.3f;

        [Header("Settled sessions (Farm Life / Sandbox / ending B)")]
        public float settledTrust = 100f;

        [Header("Look up (PlayerGazeProbe -> player:look_up)")]
        [Tooltip("Camera pitch (degrees, upward) that counts as looking up.")]
        public float lookUpAngle = 45f;
        [Tooltip("Seconds the pitch must stay at or above lookUpAngle.")]
        public float lookUpHoldSeconds = 3f;
        [Tooltip("After the signal fired, the pitch must drop below this before it can fire again.")]
        public float lookUpResetAngle = 30f;

        [Header("Flags")]
        public float idleSeconds = 20f;
        public float idleDistance = 0.5f;
        public float noiseSeconds = 2f;
        public float nightStart = 22f;
        public float nightEnd = 6f;
        public float visionAngle = 110f;
        public float visionRange = 15f;
        public string exitPrefix = "exit_";

        [Header("Routine (StoryMasterOutline 8)")]
        public string sleepPoint = "study_room";
        public string cookPoint = "kitchen_stove";
        public string eatPoint = "dining_table";
        [Tooltip("Legacy schedule planner only (seconds).")]
        public float cookSeconds = 20f;
        [Tooltip("Legacy schedule planner only (seconds).")]
        public float eatSeconds = 15f;
        [Tooltip("At or above this affection she may invite the player before tea / stargaze.")]
        public float inviteAbove = 67f;
        [Range(0f, 1f)] public float inviteChance = 0.5f;
        [Tooltip("Activities with an invitation: the task 'routine_invite_<activity>' in reactions.story.")]
        public string[] inviteActivities = { "tea", "stargaze" };
        [Tooltip("Stargazing needs a clear sky. Without a weather system it is always clear.")]
        public string clearSkyKey = "weather.clear";

        [Header("Dialogue pacing (H: typing speed, holds, gaps, pauses, voice tail; speed = global multiplier 0.7-1.5)")]
        public DialoguePacing dialoguePacing = new DialoguePacing();

        [Header("Clock (D3-A, D-02: the one flow speed of the whole game)")]
        [Tooltip("Game minutes per real second whenever the clock flows: free_time blocks, the Day 1 stargazing, 'clock flow' " +
                 "without a speed and the Day 3+ free mode (3 = 24 game hours in 8 real minutes).")]
        public float freeClockMinPerSec = StoryClock.DefaultFlowMinutesPerSecond;

        [Header("Bedtime (R2-P1, Day 1-2: after her good night, player not in bed)")]
        [Tooltip("Real seconds until the tired thought and the darker view edges (vision:drowsy). Clamped 10-600.")]
        public float bedtimeDrowsySeconds = BedtimeLimits.DefaultDrowsySeconds;
        [Tooltip("Real seconds after that until the eyes close (sleep:request -> next day). Clamped 10-600.")]
        public float bedtimeSleepSeconds = BedtimeLimits.DefaultSleepSeconds;
        [Tooltip("Darkest view edges of the drowsy vignette (0 = none, 1 = black). Clamped 0.1-0.95; the centre stays clear.")]
        public float drowsyVignetteStrength = BedtimeLimits.DefaultVignetteStrength;
        [Tooltip("Real seconds for the drowsy vignette to reach its strength. Clamped 1-120.")]
        public float drowsyVignetteSeconds = BedtimeLimits.DefaultVignetteSeconds;

        [Header("Chase (D3-B, D-08..D-10: shared by the danger tea and Chase 1)")]
        public ChaseSettings chase = new ChaseSettings();

        [Header("Social (D3-D, D-17..D-19: find / check on the player, stalk, task board)")]
        public SocialSettings social = new SocialSettings();

        [Header("Old-door plea (V03-R: stay near her after the core line -> Affection line -> Anxiety line)")]
        public OldDoorPleaSettings oldDoorPlea = new OldDoorPleaSettings();

        [Header("Key watch (U-B: she sees the player holding study_key / gate_key in the Day 3+ free mode)")]
        public KeyWatchSettings keyWatch = new KeyWatchSettings();

        /// <summary>Start value of a stat for the first identity (trust: <see cref="TrustStart"/>; control: 0).</summary>
        public float Start(NpcStat s)
        {
            switch (s)
            {
                case NpcStat.Energy: return energy;
                case NpcStat.Hunger: return hunger;
                case NpcStat.Affection: return affection;
                case NpcStat.Trust: return trustFirst;
                case NpcStat.Suspicion: return suspicion;
                case NpcStat.Detection: return detection;
                case NpcStat.Anxiety: return anxiety;
                default: return 0f;
            }
        }

        /// <summary>D3-A (D-04): trust no longer starts lower for later identities (always trustFirst at the run start).</summary>
        public float TrustStart(int identityIndex) => trustFirst;

        public bool IsNight(float hour) => InWindow(hour, nightStart, nightEnd);

        /// <summary>No cooking between noCookFrom and noCookUntil (22:00-05:00).</summary>
        public bool CanCook(float hour) => float.IsNaN(hour) || !InWindow(hour, noCookFrom, noCookUntil);

        /// <summary>hour in [from, to), wrapping past midnight when from &gt; to. from == to = never.</summary>
        public static bool InWindow(float hour, float from, float to)
        {
            if (float.IsNaN(hour)) return false;
            hour = ((hour % 24f) + 24f) % 24f;
            if (from < to) return hour >= from && hour < to;
            if (from > to) return hour >= from || hour < to;
            return false;
        }

        /// <summary>P1-a patch: suspicion of being caught in a zone (forbidden StoryZones only; see StoryZoneCatalog).</summary>
        public float AreaSuspicion(string area) => StoryZoneCatalog.Suspicion(area);

        /// <summary>Suspicion of holding this item on story day <paramref name="day"/> (0 = unknown: fromDay is ignored).</summary>
        public float ItemSuspicion(string item, int day = 0)
        {
            if (string.IsNullOrEmpty(item) || suspiciousItems == null) return 0f;
            foreach (var e in suspiciousItems)
                if (e != null && e.id == item) return day > 0 && day < e.fromDay ? 0f : e.suspicion;
            return 0f;
        }

        public bool IsSuspiciousItem(string item)
        {
            if (string.IsNullOrEmpty(item) || suspiciousItems == null) return false;
            foreach (var e in suspiciousItems) if (e != null && e.id == item) return true;
            return false;
        }

        /// <summary>P1-a patch: talk distance from affection and control, clamped to [talkDistanceMin, talkDistance].</summary>
        public float TalkDistanceFor(float affection, float control)
        {
            float from = Mathf.Clamp(talkControlFrom, 0f, 99f);
            float d = talkDistance - talkAffectionShrink * Mathf.Clamp(affection, 0f, 100f) / 100f
                      - talkControlShrink * Mathf.Max(0f, Mathf.Clamp(control, 0f, 100f) - from) / (100f - from);
            return Mathf.Clamp(d, Mathf.Min(talkDistanceMin, talkDistance), talkDistance);
        }

        /// <summary>P1-a patch: 0..1, how much she comes to stand in front of the player (control above talkControlFrom).</summary>
        public float TalkFrontalFor(float control)
        {
            float from = Mathf.Clamp(talkControlFrom, 0f, 99f);
            return Mathf.Clamp01(Mathf.Max(0f, control - from) / (100f - from));
        }
    }

    /// <summary>Per-frame inputs from the scene (vision, player, clock, activity).</summary>
    public struct NpcStateInput
    {
        public double Now;
        public bool HasPlayer;
        /// <summary>Player position (only the horizontal part is used, for player_idle).</summary>
        public Vector3 PlayerPosition;
        public float PlayerDistance;
        /// <summary>Raw vision result (before the player_out_of_sight override).</summary>
        public bool SeesPlayer;
        /// <summary>P1: she is inside the player's view cone with a clear line (anxiety: "visible to each other").</summary>
        public bool PlayerSeesNpc;
        /// <summary>P1: a story task is running (anxiety: "in the same story task").</summary>
        public bool InStoryTask;
        public bool IsNight;
        public bool IsMoving;
        /// <summary>A line is playing.</summary>
        public bool IsSpeaking;
        /// <summary>Current activity name, or null.</summary>
        public string Activity;
        /// <summary>P1: energy per game hour of that activity (NaN = no activity data).</summary>
        public float ActivityEnergyPerHour;
        public float ActivityHungerRate;
        public bool ActivityResetsHunger;
        /// <summary>P1: current game hour (NaN = no clock).</summary>
        public float Hour;
        /// <summary>P1: game hours that passed since the last tick (&gt;= 0).</summary>
        public float GameHours;
        /// <summary>P1: the clock jumped (faster than its flow): energy follows the sleep rules instead of the actual activity.</summary>
        public bool ClockJumped;

        public static NpcStateInput Empty(double now) =>
            new NpcStateInput { Now = now, Hour = float.NaN, ActivityEnergyPerHour = float.NaN };
    }

    /// <summary>
    /// P1 (KuriStateSystem v1.1): the NPC's 8 stored stats (0-100), the derived mood and 8 flags. Pure logic: fed with
    /// signals (<see cref="OnSignal"/>) and per-frame inputs (<see cref="Tick"/>), mirrors itself into the blackboard
    /// (<see cref="WriteTo"/>) and emits kuri:hm / story:caught (and the legacy env:flicker / story:suspicion_max)
    /// through <see cref="Emitted"/>. Which rules run depends on <see cref="Phase"/>.
    /// Flags can be forced for testing (<see cref="SetOverride"/>); the forced value is used everywhere.
    /// </summary>
    public sealed class NpcStateModel
    {
        public const int StatCount = 8;
        /// <summary>D3-A: emitted once when control reaches 100 (for the danger tea, later batches).</summary>
        public const string SignalControlMax = "control_max";
        public const int FlagCount = 8;
        /// <summary>Number of stored stats (kept for older callers; equals <see cref="StatCount"/>).</summary>
        public const int Count = StatCount;

        public readonly NpcStatsSettings Settings;
        public event Action<string> Emitted;

        readonly float[] values = new float[StatCount];
        readonly bool[] rawFlags = new bool[FlagCount];
        readonly bool[] flags = new bool[FlagCount];
        readonly bool?[] overrides = new bool?[FlagCount];

        /// <summary>P1-a patch: StoryZones the player is in (zone tracker, or enter:/exit: signals of known zones).</summary>
        readonly HashSet<string> playerZones = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> exitAreas = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> heldItems = new HashSet<string>(StringComparer.Ordinal);
        double noiseUntil = double.NegativeInfinity;
        double doorActUntil = double.NegativeInfinity;
        bool doorTampered;
        Vector3 idleAnchor;
        double idleSince;
        bool hasIdleAnchor;
        string lastActivity;
        bool warned, flickering, maxLatched, controlMaxLatched;
        double nextFlicker;
        float lastHour = float.NaN;
        bool wokeInWindow;

        /// <summary>Which rules run (set every frame by NpcDirector).</summary>
        public StatPhase Phase = StatPhase.Story;

        /// <summary>
        /// KuriStateSystem 5 (P1-a patch): affection does not change in the ending B free life itself; it keeps growing
        /// afterwards in Farm Life. It never goes down.
        /// </summary>
        public bool AffectionLocked => Phase == StatPhase.EndingB;

        /// <summary>P1-a patch: the rule for affection changes (grow only; a future rule may lower it).</summary>
        public IAffectionPolicy AffectionPolicy = GrowOnlyAffectionPolicy.Instance;

        /// <summary>P1-a patch: the run's affection memory (NpcDirector attaches <see cref="FarmSide.Story.AffectionMemory.Run"/>).</summary>
        public AffectionMemory AffectionMemory { get; private set; }

        /// <summary>P1-a patch: current story day (Blackboard 'day'; 0 = unknown). Items with fromDay count from that day.</summary>
        public int Day;

        /// <summary>How many times detection reached 100 (story:caught).</summary>
        public int CaughtCount { get; private set; }

        /// <summary>Suspicion written by the last catch.</summary>
        public float LastCaughtSuspicion { get; private set; }

        /// <summary>Sleep rules (KuriStateSystem 3.1): she should be asleep now. The routine follows it.</summary>
        public bool WantsSleep { get; private set; }

        /// <param name="seed">Unused since P3a; kept for API compatibility.</param>
        public NpcStateModel(NpcStatsSettings settings, int seed = 12345)
        {
            Settings = settings ?? new NpcStatsSettings();
            for (int i = 0; i < StatCount; i++) values[i] = Mathf.Clamp(Settings.Start((NpcStat)i), 0f, 100f);
        }

        // ------------------------------------------------------------------ access

        public float Get(NpcStat s) => values[(int)s];

        /// <summary>
        /// Set a stat (clamped 0-100). The one-way stats (affection, trust, suspicion, control, anxiety) never go down and
        /// affection does not change while locked, unless force is true (debug panel, save loading, death protection).
        /// Returns false when the write was refused.
        /// </summary>
        public bool Set(NpcStat s, float value, bool force = false)
        {
            value = Mathf.Clamp(value, 0f, 100f);
            if (!force)
            {
                if (s == NpcStat.Affection)
                {
                    if (AffectionLocked && value != values[(int)s]) return false;
                    float allowed = Mathf.Clamp((AffectionPolicy ?? GrowOnlyAffectionPolicy.Instance)
                        .Apply(values[(int)s], value, AffectionChange.Grow), 0f, 100f);
                    if (allowed != value && allowed == values[(int)s]) return false;
                    value = allowed;
                }
                else if (NpcKeys.OnlyGrows(s) && value < values[(int)s]) return false;
            }
            values[(int)s] = value;
            if (s == NpcStat.Affection) AffectionMemory?.Store(value);
            return true;
        }

        /// <summary>
        /// P1-a patch: use the run's affection memory. The model takes max(own value, remembered value) and from then on
        /// every affection change is remembered (identity changes, Restart, Farm Life, ending B keep it).
        /// </summary>
        public void AttachAffectionMemory(AffectionMemory memory)
        {
            AffectionMemory = memory;
            if (memory == null) return;
            float v = memory.HasValue ? Mathf.Max(memory.Value, Get(NpcStat.Affection)) : Get(NpcStat.Affection);
            Set(NpcStat.Affection, v, true);
        }

        public bool Add(NpcStat s, float amount) => Set(s, Get(s) + amount);

        /// <summary>Effective flag (forced value when overridden).</summary>
        public bool GetFlag(NpcFlag f) => flags[(int)f];
        public bool GetRawFlag(NpcFlag f) => rawFlags[(int)f];
        public bool? GetOverride(NpcFlag f) => overrides[(int)f];
        public void SetOverride(NpcFlag f, bool? value)
        {
            overrides[(int)f] = value;
            flags[(int)f] = value ?? rawFlags[(int)f];
        }

        public bool DoorTampered
        {
            get => doorTampered;
            set => doorTampered = value;
        }

        /// <summary>
        /// P1-a patch: stop distance for 'approach player' without a distance: 2.0 - 0.6*affection/100
        /// - 0.4*max(0, control-40)/60, clamped to [1.0, 2.0] m (NpcStatsConfig).
        /// </summary>
        public float TalkDistance => Settings.TalkDistanceFor(Get(NpcStat.Affection), Get(NpcStat.Control));

        /// <summary>P1-a patch: 0..1, how much she approaches from in front of the player (control above 40).</summary>
        public float TalkFrontal => Settings.TalkFrontalFor(Get(NpcStat.Control));

        /// <summary>P1-a patch: StoryZones the player is in.</summary>
        public IReadOnlyCollection<string> PlayerZones => playerZones;

        public bool PlayerInZone(string zoneId) => zoneId != null && playerZones.Contains(zoneId);

        /// <summary>P1-a patch: the zone tracker (or a signal) says the player entered / left a zone.</summary>
        public void SetPlayerZone(string zoneId, bool inside)
        {
            if (string.IsNullOrEmpty(zoneId)) return;
            if (inside) playerZones.Add(zoneId);
            else playerZones.Remove(zoneId);
        }

        /// <summary>KuriStateSystem 3.9: 50 + 0.3(affection-50) + 0.2(trust-suspicion) - 15[energy&lt;30] - 15[hunger&gt;70], 0-100.</summary>
        public float Mood
        {
            get
            {
                var s = Settings;
                float m = 50f + 0.3f * (Get(NpcStat.Affection) - 50f) + 0.2f * (Get(NpcStat.Trust) - Get(NpcStat.Suspicion));
                if (Get(NpcStat.Energy) < s.moodLowEnergy) m -= s.moodPenalty;
                if (Get(NpcStat.Hunger) > s.hungryAbove) m -= s.moodPenalty;
                return Mathf.Clamp(m, 0f, 100f);
            }
        }

        /// <summary>KuriStateSystem 4.1: check-in pressure P = clamp01(0.5 + (suspicion - trust) / 100).</summary>
        public float CheckP => Mathf.Clamp01(0.5f + (Get(NpcStat.Suspicion) - Get(NpcStat.Trust)) / 100f);

        public ControlTier Tier => TierOf(Get(NpcStat.Control));

        public static ControlTier TierOf(float control)
        {
            if (control >= 100f) return ControlTier.DangerTea;
            if (control >= 80f) return ControlTier.Blink;
            if (control >= 60f) return ControlTier.Stalk;
            if (control >= 40f) return ControlTier.Remind;
            if (control >= 20f) return ControlTier.Request;
            return ControlTier.None;
        }

        /// <summary>Default face from mood: joy / sad / neutral.</summary>
        public string MoodExpression
        {
            get
            {
                float m = Mood;
                return m > Settings.joyAbove ? "joy" : m < Settings.sadBelow ? "sad" : "neutral";
            }
        }

        /// <summary>KuriStateSystem 3.9: hums when mood &gt; 65.</summary>
        public bool Humming => Mood > Settings.joyAbove;

        /// <summary>Strongest suspicious behaviour going on right now (0 = none): area, held key item or a door just touched.</summary>
        public float SuspiciousActNow(double now)
        {
            float best = 0f;
            foreach (var a in playerZones) best = Mathf.Max(best, Settings.AreaSuspicion(a));
            foreach (var i in heldItems) best = Mathf.Max(best, Settings.ItemSuspicion(i, Day));
            if (now < doorActUntil) best = Mathf.Max(best, Settings.suspicionDoor);
            return best;
        }

        // ------------------------------------------------------------------ identity / tasks

        /// <summary>
        /// D3-A (D-04/05/06): a new Sunshine after a death (Tea / Chase1 / Finale). Death protection: control and anxiety
        /// = min(before, controlCapOnDeath / anxietyCapOnDeath); detection -&gt; 0. Trust, suspicion (history), affection,
        /// energy and hunger stay. There is no control floor any more. The arguments are only logged.
        /// </summary>
        public void ResetForIdentity(int identityIndex, int teaDeaths = 0)
        {
            var s = Settings;
            Set(NpcStat.Control, Mathf.Min(Get(NpcStat.Control), s.controlCapOnDeath), true);
            Set(NpcStat.Anxiety, Mathf.Min(Get(NpcStat.Anxiety), s.anxietyCapOnDeath), true);
            Set(NpcStat.Detection, 0f, true);
            warned = false;
            if (Get(NpcStat.Control) < 100f) controlMaxLatched = false;
            StoryLog.Info($"[Story] state: identity #{identityIndex}: control {Get(NpcStat.Control):0} / anxiety {Get(NpcStat.Anxiety):0} " +
                          $"(capped), trust {Get(NpcStat.Trust):0} and affection {Get(NpcStat.Affection):0} kept.");
        }

        /// <summary>
        /// KuriStateSystem 3.4 (interface for the P2 task board): one of her assigned tasks was finished. expected = T
        /// (seconds); &lt;= T +8, &lt;= 2T +4, &lt;= 3T +1, slower or abandoned (elapsed &lt; 0) +0. Returns the trust gained.
        /// </summary>
        public float OnAssignedTaskCompleted(float expected, float elapsed)
        {
            float gain = TrustForTask(Settings, expected, elapsed);
            if (gain > 0f) Add(NpcStat.Trust, gain);
            StoryLog.Info($"[Story] state: assigned task done in {elapsed:0.#}/{expected:0.#} s -> trust +{gain:0.#}");
            return gain;
        }

        public static float TrustForTask(NpcStatsSettings s, float expected, float elapsed)
        {
            if (expected <= 0f || elapsed < 0f) return 0f;
            if (elapsed <= expected) return s.trustWithinT;
            if (elapsed <= 2f * expected) return s.trustWithin2T;
            if (elapsed <= 3f * expected) return s.trustWithin3T;
            return 0f;
        }

        // ------------------------------------------------------------------ signals

        public void OnSignal(string signal, double now, float playerDistance)
        {
            if (string.IsNullOrEmpty(signal)) return;
            var s = Settings;
            if (TryArg(signal, "enter:", out string area))
            {
                // P1-a patch: only StoryZones count (no guessing from area names); exit_* areas are AreaTrigger exits.
                if (StoryZoneCatalog.IsZone(area)) playerZones.Add(area);
                if (area.StartsWith(s.exitPrefix, StringComparison.Ordinal)) exitAreas.Add(area);
            }
            else if (TryArg(signal, "exit:", out area))
            {
                playerZones.Remove(area);
                exitAreas.Remove(area);
            }
            else if (TryArg(signal, "item_pickup:", out string item))
            {
                if (s.IsSuspiciousItem(item)) heldItems.Add(item);
            }
            else if (TryArg(signal, "item_drop:", out item))
            {
                heldItems.Remove(item);
            }
            else if (signal == "noise")
            {
                noiseUntil = now + s.noiseSeconds;
            }
            else if (signal.StartsWith("door_tamper:", StringComparison.Ordinal))
            {
                doorTampered = true;
                doorActUntil = now + s.doorActSeconds;
            }
            // P1: suspicion is written only when detection reaches 100 (KuriStateSystem 3.5); rewards.csv handles the rest.
        }

        static bool TryArg(string signal, string prefix, out string arg)
        {
            arg = null;
            if (!signal.StartsWith(prefix, StringComparison.Ordinal)) return false;
            arg = signal.Substring(prefix.Length);
            return true;
        }

        // ------------------------------------------------------------------ per frame

        public void Tick(float dt, NpcStateInput input)
        {
            var s = Settings;
            double now = input.Now;
            bool asleep = input.Activity == "sleep";

            // ---- flags (raw, then overrides) ----
            if (input.HasPlayer)
            {
                Vector3 p = input.PlayerPosition;
                p.y = 0f;
                if (!hasIdleAnchor || (p - idleAnchor).magnitude > s.idleDistance)
                {
                    idleAnchor = p;
                    idleSince = now;
                    hasIdleAnchor = true;
                }
            }
            SetRaw(NpcFlag.PlayerIdle, input.HasPlayer && hasIdleAnchor && now - idleSince >= s.idleSeconds);
            SetRaw(NpcFlag.InForbiddenZone, InForbiddenZoneNow());
            SetRaw(NpcFlag.HoldingSuspiciousItem, HoldingSuspiciousNow());
            SetRaw(NpcFlag.PlayerOutOfSight, !(input.HasPlayer && input.SeesPlayer));
            SetRaw(NpcFlag.NoiseMade, now < noiseUntil);
            SetRaw(NpcFlag.DoorTampered, doorTampered);
            SetRaw(NpcFlag.NearExit, exitAreas.Count > 0);
            bool sees = !GetFlag(NpcFlag.PlayerOutOfSight);
            bool inForbidden = GetFlag(NpcFlag.InForbiddenZone);
            SetRaw(NpcFlag.PlayerSpotted, sees && (input.IsNight || inForbidden));

            bool settled = Phase == StatPhase.Settled || Phase == StatPhase.EndingB;
            float dist = input.HasPlayer ? input.PlayerDistance : float.PositiveInfinity;

            // ---- energy (game hours) and the sleep rules ----
            TickEnergy(input, asleep);

            // ---- hunger ----
            if (input.Activity != lastActivity)
            {
                lastActivity = input.Activity;
                if (input.Activity != null && input.ActivityResetsHunger) Set(NpcStat.Hunger, 0f);
            }
            // D3-A (D-04): hunger per game hour of normal flow; a clock jump (sleep, clock jump) adds nothing.
            if (!input.ClockJumped) Add(NpcStat.Hunger, s.hungerPerGameHour * Mathf.Max(0f, input.GameHours));
            Add(NpcStat.Hunger, input.ActivityHungerRate * dt);

            // ---- affection: passive while she does something and the player is near (not in Day 1-2) ----
            bool working = input.Activity != null && !asleep && !input.IsMoving;
            if (Phase != StatPhase.Story && working && dist <= s.nearDistance)
                Add(NpcStat.Affection, s.affectionWorkNearRate * dt);

            // ---- anxiety: integral of affection over shared time (Day 1-2 and Day 3+) ----
            if (Phase == StatPhase.Story || Phase == StatPhase.Free)
            {
                bool together = (sees && input.PlayerSeesNpc && dist <= s.togetherDistance) || input.InStoryTask;
                if (together) Add(NpcStat.Anxiety, s.anxietyRate * Get(NpcStat.Affection) / 100f * dt);
            }

            // ---- detection -> suspicion (Day 3+ only; 0 while she sleeps) ----
            if (Phase == StatPhase.Free && !asleep)
            {
                float act = SuspiciousActNow(now);
                // Debug overrides (Shift+n) count as the behaviour too.
                if (act <= 0f && (GetOverride(NpcFlag.InForbiddenZone) == true || GetOverride(NpcFlag.HoldingSuspiciousItem) == true))
                    act = s.suspicionDebugOverride;
                float gain = sees && act > 0f ? s.detectionGain * (1f - dist / Mathf.Max(0.01f, s.detectionRange)) : 0f;
                Set(NpcStat.Detection, Get(NpcStat.Detection) + (gain > 0f ? gain * dt : -s.detectionDecay * dt));
                float d = Get(NpcStat.Detection);
                if (d >= s.detectionWarnAt && !warned)
                {
                    warned = true;
                    Emit("kuri:hm");
                }
                if (d >= 100f)
                {
                    LastCaughtSuspicion = act;
                    CaughtCount++;
                    Add(NpcStat.Suspicion, act);
                    Set(NpcStat.Detection, 0f, true);
                    warned = false;
                    Emit("story:caught");
                    // D3-A (D-04): one discovery = one control step; nothing else raises control.
                    Add(NpcStat.Control, s.controlPerDiscovery);
                }
                else if (d <= 0f)
                {
                    warned = false;
                }
            }
            else
            {
                Set(NpcStat.Detection, 0f, true);   // Day 1-2, settled sessions and sleep: detection is off
                warned = false;
            }

            // ---- settled sessions: fixed values ----
            if (settled)
            {
                Set(NpcStat.Trust, s.settledTrust, true);
                Set(NpcStat.Suspicion, 0f, true);
                Set(NpcStat.Control, 0f, true);
                Set(NpcStat.Detection, 0f, true);
            }

            // ---- D3-A: control reached 100 (once; again after it dropped below 100, e.g. death protection) ----
            if (Get(NpcStat.Control) >= 100f)
            {
                if (!controlMaxLatched)
                {
                    controlMaxLatched = true;
                    Emit(SignalControlMax);
                }
            }
            else controlMaxLatched = false;

            // ---- legacy threshold signals (scene light flicker, P2 contract) ----
            float susp = Get(NpcStat.Suspicion);
            if (susp >= s.flickerAbove)
            {
                if (!flickering || now >= nextFlicker)
                {
                    flickering = true;
                    nextFlicker = now + s.flickerRepeat;
                    Emit("env:flicker");
                }
            }
            else if (susp < s.flickerAbove - 5f)
            {
                flickering = false;
            }

            if (susp >= 99.5f && !maxLatched)
            {
                maxLatched = true;
                Emit("story:suspicion_max");
            }
            else if (susp < 95f)
            {
                maxLatched = false;
            }
        }

        void TickEnergy(NpcStateInput input, bool asleep)
        {
            var s = Settings;
            float hours = Mathf.Max(0f, input.GameHours);
            if (input.ClockJumped && hours > 0f && !float.IsNaN(input.Hour))
            {
                // A clock jump (sleep transition, day script, debug): simulate it in small steps, following the sleep
                // rules instead of whatever she happens to be doing in this frame.
                float step = Mathf.Max(0.01f, s.jumpStepHours);
                float hour = input.Hour - hours;
                float left = hours;
                while (left > 1e-5f)
                {
                    float h = Mathf.Min(step, left);
                    hour += h;
                    left -= h;
                    UpdateSleepRules(hour);
                    Set(NpcStat.Energy, Get(NpcStat.Energy) + (WantsSleep ? s.energySleepPerHour : s.energyAwakePerHour) * h);
                }
                UpdateSleepRules(input.Hour);
                return;
            }

            float rate;
            if (input.IsMoving) rate = s.energyAwakePerHour;
            else if (!float.IsNaN(input.ActivityEnergyPerHour)) rate = input.ActivityEnergyPerHour;
            else rate = asleep ? s.energySleepPerHour : s.energyAwakePerHour;
            if (hours > 0f) Set(NpcStat.Energy, Get(NpcStat.Energy) + rate * hours);
            UpdateSleepRules(input.Hour);
        }

        /// <summary>
        /// KuriStateSystem 3.1 hard rules. Awake: energy &lt; 10, or inside the latest-bedtime window (01:00-08:00) unless she
        /// already woke up rested in this window -&gt; sleep. Asleep: energy &gt;= 90, or the clock passes 08:00 -&gt; get up.
        /// </summary>
        void UpdateSleepRules(float hour)
        {
            var s = Settings;
            bool known = !float.IsNaN(hour);
            bool inWindow = known && NpcStatsSettings.InWindow(hour, s.latestSleepHour, s.latestWakeHour);
            bool crossedWake = known && !float.IsNaN(lastHour) && Crossed(lastHour, hour, s.latestWakeHour);
            if (known) lastHour = hour;
            if (!inWindow) wokeInWindow = false;

            float energy = Get(NpcStat.Energy);
            if (WantsSleep)
            {
                if (energy >= s.wakeAbove || crossedWake)
                {
                    WantsSleep = false;
                    if (inWindow) wokeInWindow = true;
                }
            }
            else if (energy < s.sleepBelow || (inWindow && !wokeInWindow))
            {
                WantsSleep = true;
            }
        }

        /// <summary>Moving forward from 'from' to 'to' (wrapping) passes 'mark' (from excluded, to included).</summary>
        public static bool Crossed(float from, float to, float mark)
        {
            float span = ((to - from) % 24f + 24f) % 24f;
            float at = ((mark - from) % 24f + 24f) % 24f;
            return span > 0f && at > 0f && at <= span;
        }

        bool InForbiddenZoneNow()
        {
            foreach (var z in playerZones) if (StoryZoneCatalog.IsForbidden(z)) return true;
            return false;
        }

        bool HoldingSuspiciousNow()
        {
            foreach (var i in heldItems) if (Settings.ItemSuspicion(i, Day) > 0f) return true;
            return false;
        }

        void SetRaw(NpcFlag f, bool value)
        {
            rawFlags[(int)f] = value;
            flags[(int)f] = overrides[(int)f] ?? value;
        }

        void Emit(string signal)
        {
            StoryLog.Info("[Story] state: " + signal);
            Emitted?.Invoke(signal);
        }

        // ------------------------------------------------------------------ blackboard

        /// <summary>Mirror stats (rounded to 0.01), mood, control tier, flags and humming into the blackboard.</summary>
        public void WriteTo(Blackboard board)
        {
            for (int i = 0; i < StatCount; i++) board.SetSystem(NpcKeys.Stats[i], StoryValue.From(Math.Round(values[i], 2)));
            for (int i = 0; i < FlagCount; i++) board.SetSystem(NpcKeys.Flags[i], StoryValue.From(flags[i]));
            board.SetSystem(NpcKeys.Mood, StoryValue.From(Math.Round(Mood, 2)));
            board.SetSystem(NpcKeys.ControlTierKey, StoryValue.From((int)Tier));
            board.SetSystem(NpcKeys.Humming, StoryValue.From(Humming));
            // P1-a patch: player.in.<zoneId> for every known zone (read-only, not saved).
            foreach (var id in StoryZoneCatalog.KnownIds())
                board.SetSystem(StoryZoneCatalog.PlayerInKey(id), StoryValue.From(playerZones.Contains(id)));
            foreach (var id in playerZones)
                board.SetSystem(StoryZoneCatalog.PlayerInKey(id), StoryValue.From(true));
        }

        /// <summary>
        /// Blackboard.WriteInterceptor body: script writes to stats go into the model (the one-way stats only upward),
        /// door_tampered can be set, other owned keys are read-only (warning), removed keys (longing, mask_crack) are
        /// ignored with a warning. Returns true when the key is owned.
        /// </summary>
        public bool HandleScriptWrite(string key, StoryValue value, Blackboard board)
        {
            if (NpcKeys.TryStat(key, out var stat))
            {
                float before = Get(stat);
                if (!Set(stat, value.AsFloat))
                {
                    if (stat == NpcStat.Affection && AffectionLocked)
                        StoryLog.Warn($"[Story] affection is locked in the ending B free life; ignored {key} = {value.ToLiteral()}.");
                    else
                        StoryLog.Warn(stat == NpcStat.Affection
                            ? $"[Story] affection only grows (for the whole run); ignored {key} = {value.ToLiteral()} (now {before:0.##})."
                            : $"[Story] {key} only grows within one identity; ignored {key} = {value.ToLiteral()} (now {before:0.##}).");
                }
                board.SetSystem(key, StoryValue.From(Math.Round(Get(stat), 2)));
                return true;
            }
            if (key == "door_tampered")
            {
                doorTampered = value.AsBool;
                SetRaw(NpcFlag.DoorTampered, doorTampered);
                board.SetSystem(key, StoryValue.From(GetFlag(NpcFlag.DoorTampered)));
                return true;
            }
            if (NpcKeys.IsRemoved(key))
            {
                StoryLog.Warn($"[Story] '{key}' was removed by the state migration (longing -> anxiety, mask_crack -> control); write ignored.");
                return true;
            }
            if (NpcKeys.IsOwned(key))
            {
                StoryLog.Warn($"[Story] '{key}' is read-only (owned by the NPC state); write ignored.");
                return true;
            }
            return false;
        }
    }
}
