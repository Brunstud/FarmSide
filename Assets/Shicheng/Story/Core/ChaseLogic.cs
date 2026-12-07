using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>D3-B: states of the shared chase core (danger tea and Chase 1). None = no chase.</summary>
    public enum ChaseState { None, Prepare, Chase, Lost, Search, Patrol, Guard, Caught, Exit }

    /// <summary>
    /// D3-B (D-08..D-10): every tunable number of the chase. Lives in NpcStatsConfig &gt; settings &gt; chase; the defaults
    /// are the decisions' values. Distances in metres, times in real seconds, speeds in m/s.
    /// </summary>
    [Serializable]
    public class ChaseSettings
    {
        [Header("Vision (D-08: only a real line of sight updates the player's position)")]
        [Tooltip("Detection range while chasing (m).")]
        public float visionRange = 25f;
        [Tooltip("Field of view while chasing (degrees, full cone).")]
        public float visionAngle = 130f;
        [Tooltip("While she sees the player, the last-seen position (and her goal) is refreshed this often (s).")]
        public float sightUpdateInterval = 0.2f;
        [Tooltip("Continuous seconds without seeing the player before Chase -> Lost.")]
        public float loseSightSeconds = 6f;

        [Header("Catch (D-08)")]
        [Tooltip("Horizontal distance to the player's head (m).")]
        public float catchDistance = 1f;
        [Tooltip("Continuous seconds within catchDistance with a clear line before she catches the player.")]
        public float catchHoldSeconds = 0.15f;
        [Tooltip("Seconds of the stab before DeathCoordinator.Die: about when the knife lands in the Stabbing clip (80 frames ≈ 2.7 s; the exact hit frame is not measured yet).")]
        public float caughtDelay = 0.6f;
        [Tooltip("V0.2 B06: no catch when the player's feet are more than this far above / below hers (m): never through a floor.")]
        public float catchMaxHeight = 1.2f;
        [Tooltip("V0.2 B06: no catch unless the NavMesh path to the player is at most catchDistance x this (no path = no catch): never through a wall.")]
        public float catchPathFactor = 1.6f;
        [Tooltip("Stop distance of the chase walk toward the player (m). Keep it below catchDistance.")]
        public float approachStop = 0.6f;

        [Header("Prepare (placeholder: interrupt the activity; knife / face later)")]
        public float prepareSeconds = 0.5f;

        [Header("Search / patrol / guard (D-09 / D-10)")]
        [Tooltip("Look-around at a reached point: random seconds between min and max.")]
        public float lookAroundMin = 2f;
        public float lookAroundMax = 3f;
        [Tooltip("Player inside the estate, sight lost: she circles on the spot at the last-seen position for this long (s), then patrols.")]
        public float spinWaitSeconds = 8f;
        [Tooltip("Seconds per full turn while circling.")]
        public float spinSecondsPerTurn = 3f;
        [Tooltip("A walk to one point is given up after this many seconds (or 2 s unreachable).")]
        public float legTimeout = 25f;
        [Tooltip("Patrol candidates (StoryPoints). Missing / unplaced / unreachable ones are skipped (warned once). Never inside the maze.")]
        public string[] patrolPoints =
        {
            "farmhouse_door", "living_room", "kitchen_stove", "study_room", "bed_side", "basement_entrance",
            "farm_field", "sheep_pen", "barn", "cemetery", "stargazing_kuri", "maze_return_gate",
        };
        [Tooltip("Guard points (the nearest reachable one is used). None placed: she stands where she is.")]
        public string[] guardPoints = { "guard_maze_exit" };
        [Tooltip("StoryZone id of the whole estate (the maze is outside it).")]
        public string estateZone = "estate";

        [Header("Gait (D-08): Anxiety tiers 0-33 / 34-66 / 67-99 / 100")]
        [Tooltip("Lowest Anxiety of tiers 2, 3 and 4.")]
        public float[] anxietyTierFrom = { 34f, 67f, 100f };
        [Tooltip("Target speed (m/s) per tier = this share of playerRefSpeed (not the Animator rate; ChaseSpeedTuner derives that, clamped 0.6-1.6). Tiers 1-3 jog, tier 4 runs. Patrol jogs too (B09).")]
        public float[] tierSpeedRatio = { 0.75f, 0.85f, 0.95f, 1.10f };
        [Tooltip("The player's continuous XR move speed (m/s). Reference value 2 m/s (tuned by hand in the NpcStatsConfig asset); calibrate with the measured speed in F1.")]
        public float playerRefSpeed = 2f;
        [Tooltip("Start estimate of the Jog clip's speed at playback 1 (m/s); refined while she jogs.")]
        public float jogClipSpeed = 2.6f;
        [Tooltip("Start estimate of the Run clip's speed at playback 1 (m/s); refined while she runs.")]
        public float runClipSpeed = 3.6f;
        [Tooltip("Turn speed multiplier while chasing (one notch slower than normal).")]
        public float chaseTurnSpeedScale = 0.7f;
        [Tooltip("While chasing she keeps jogging / running until this close to her goal (normal run: 1.6 m).")]
        public float chaseFastToWalkDistance = 0.6f;

        [Header("Dynamic pacing (rubber band, bursts, mercy, prediction)")]
        [Tooltip("Replaces the fixed tier speed while pacing.enabled. Difficulty preset Demo / Normal / Hard.")]
        public ChasePacingSettings pacing = new ChasePacingSettings();
    }

    /// <summary>D3-B: "lost after N continuous seconds unseen". Pure.</summary>
    public sealed class LostSightTimer
    {
        public float LoseAfter = 6f;
        double lastSeen = double.NaN;

        /// <summary>Start counting from now (as if she just saw the player).</summary>
        public void Reset(double now) => lastSeen = now;

        public void Seen(double now) => lastSeen = now;

        public double Unseen(double now) => double.IsNaN(lastSeen) ? 0 : Math.Max(0, now - lastSeen);

        public bool IsLost(double now) => !double.IsNaN(lastSeen) && now - lastSeen >= LoseAfter;
    }

    /// <summary>
    /// D3-B (D-08): catch = within distance AND for hold seconds without a break AND a clear line. Any frame that fails
    /// (too far, blocked) resets the count, so passing by never catches. Pure.
    /// </summary>
    public sealed class CatchTimer
    {
        public float Distance = 1f;
        public float Hold = 0.4f;
        double since = double.NaN;

        public bool Counting => !double.IsNaN(since);

        public double Held(double now) => Counting ? Math.Max(0, now - since) : 0;

        public void Reset() => since = double.NaN;

        /// <summary>One sample. Returns true once the conditions held for <see cref="Hold"/> seconds.</summary>
        public bool Step(double now, float distance, bool clearLine)
        {
            if (!(distance <= Distance) || !clearLine)
            {
                since = double.NaN;
                return false;
            }
            if (double.IsNaN(since)) since = now;
            return now - since >= Hold - 1e-6;
        }
    }

    /// <summary>D3-B (D-08): Anxiety -&gt; tier (0-3), gait and target speed. Pure.</summary>
    public static class ChaseGaitTable
    {
        public static readonly float[] DefaultTierFrom = { 34f, 67f, 100f };
        public static readonly float[] DefaultRatio = { 0.75f, 0.85f, 0.95f, 1.10f };

        /// <summary>0-based tier: 0 (0-33), 1 (34-66), 2 (67-99), 3 (100).</summary>
        public static int Tier(float anxiety, float[] tierFrom = null)
        {
            var from = tierFrom != null && tierFrom.Length >= 3 ? tierFrom : DefaultTierFrom;
            int tier = 0;
            for (int i = 0; i < 3; i++) if (anxiety >= from[i] - 1e-4f) tier = i + 1;
            return tier;
        }

        /// <summary>Tiers 0-2 jog, only the top tier runs.</summary>
        public static NpcGait GaitOf(int tier) => tier >= 3 ? NpcGait.Run : NpcGait.Jog;

        public static float Ratio(int tier, float[] ratios = null)
        {
            var r = ratios != null && ratios.Length >= 4 ? ratios : DefaultRatio;
            return r[Mathf.Clamp(tier, 0, 3)];
        }

        public static float TargetSpeed(int tier, float playerRefSpeed, float[] ratios = null) =>
            Mathf.Max(0.1f, playerRefSpeed) * Ratio(tier, ratios);

        public static string Describe(int tier) =>
            tier <= 0 ? "1 (0-33)" : tier == 1 ? "2 (34-66)" : tier == 2 ? "3 (67-99)" : "4 (100)";
    }

    /// <summary>
    /// D3-B: random choice that never repeats the previous pick (unless it is the only candidate). Candidates that fail
    /// <c>usable</c> are skipped. Pure (seeded System.Random).
    /// </summary>
    public sealed class NoRepeatPicker
    {
        readonly System.Random random;
        public int Last { get; private set; } = -1;

        public NoRepeatPicker(int seed) { random = new System.Random(seed); }

        public void Forget() => Last = -1;

        /// <summary>Index of the next pick among count candidates, or -1 when none is usable.</summary>
        public int Next(int count, Func<int, bool> usable = null)
        {
            var options = new List<int>();
            for (int i = 0; i < count; i++)
                if (i != Last && (usable == null || usable(i))) options.Add(i);
            if (options.Count == 0 && Last >= 0 && Last < count && (usable == null || usable(Last))) options.Add(Last);
            if (options.Count == 0) return -1;
            Last = options[random.Next(options.Count)];
            return Last;
        }

        /// <summary>Random int in [min, max] (inclusive).</summary>
        public int Range(int min, int max) => max <= min ? min : random.Next(min, max + 1);

        public float Range(float min, float max) => max <= min ? min : min + (float)random.NextDouble() * (max - min);

        public double NextDouble() => random.NextDouble();
    }

    /// <summary>D3-B: state rules shared by every state (pure).</summary>
    public static class ChaseRules
    {
        /// <summary>D-09: seeing the player again in Lost / Search / Patrol / Guard goes straight back to Chase.</summary>
        public static ChaseState OnSight(ChaseState state, bool seen)
        {
            if (!seen) return state;
            switch (state)
            {
                case ChaseState.Lost:
                case ChaseState.Search:
                case ChaseState.Patrol:
                case ChaseState.Guard:
                    return ChaseState.Chase;
                default:
                    return state;
            }
        }

        /// <summary>After the search: outside the estate (player now, or where she was last seen) = guard, else patrol.</summary>
        public static ChaseState AfterSearch(bool playerInEstate, bool lastSeenInEstate) =>
            playerInEstate && lastSeenInEstate ? ChaseState.Patrol : ChaseState.Guard;
    }

    /// <summary>
    /// D3-B: playback rate that makes the root-motion speed match a target. Starts from the configured clip speed and
    /// follows the measured speed while she moves steadily (2 s time constant). Pure.
    /// </summary>
    public sealed class ChaseSpeedTuner
    {
        public const float MinRate = 0.6f, MaxRate = 1.6f;
        public float ClipSpeed;
        public float TimeConstant = 2f;

        public ChaseSpeedTuner(float clipSpeed) { ClipSpeed = Mathf.Max(0.3f, clipSpeed); }

        public float RateFor(float targetSpeed) => Mathf.Clamp(targetSpeed / Mathf.Max(0.3f, ClipSpeed), MinRate, MaxRate);

        /// <summary>One frame of steady movement at <paramref name="rate"/> measured at <paramref name="measured"/> m/s.</summary>
        public void Observe(float measured, float rate, float dt)
        {
            if (rate < 0.1f || measured < 0.3f || dt <= 0f) return;
            float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.05f, TimeConstant));
            ClipSpeed = Mathf.Clamp(Mathf.Lerp(ClipSpeed, measured / rate, k), 0.5f, 8f);
        }
    }
}
