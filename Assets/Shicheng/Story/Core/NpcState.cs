using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story
{
    public enum NpcStat { Energy, Hunger, Trust, Suspicion, Longing, Mood, Detection, MaskCrack }

    public enum NpcFlag
    {
        PlayerIdle, InForbiddenZone, HoldingSuspiciousItem, PlayerOutOfSight,
        NoiseMade, PlayerSpotted, DoorTampered, NearExit,
    }

    /// <summary>Blackboard keys owned by the NPC state model (read-only for scripts, except where noted).</summary>
    public static class NpcKeys
    {
        public static readonly string[] Stats =
        {
            "energy", "hunger", "trust", "suspicion", "longing", "mood", "detection", "mask_crack",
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

        /// <summary>Other mirrored keys: game hour (float), night (bool), humming (bool), current activity (string).</summary>
        public static readonly string[] SystemKeys = { Hour, IsNight, Humming, Activity };

        public static IEnumerable<string> All
        {
            get
            {
                foreach (var k in Stats) yield return k;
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

        /// <summary>Scripts may set / add stats (mask_crack only upward) and set door_tampered; everything else is read-only.</summary>
        public static bool IsScriptWritable(string key) => TryStat(key, out _) || key == "door_tampered";

        public static bool IsOwned(string key) =>
            Array.IndexOf(Stats, key) >= 0 || Array.IndexOf(Flags, key) >= 0 || Array.IndexOf(SystemKeys, key) >= 0;
    }

    /// <summary>
    /// Every tunable number of the NPC state model (real seconds). Lives in the NpcStatsConfig ScriptableObject
    /// (Runtime); tests construct it directly.
    /// </summary>
    [Serializable]
    public class NpcStatsSettings
    {
        [Header("Start values (0-100)")]
        public float energy = 80f;
        public float hunger = 20f;
        public float trust = 20f;
        public float suspicion = 0f;
        public float longing = 20f;
        public float mood = 50f;
        public float detection = 0f;
        public float maskCrack = 0f;

        [Header("Energy (per second; activities.csv energy_rate overrides while doing an activity)")]
        public float energyWalk = -0.1f;
        public float energyIdle = 0f;
        [Tooltip("Below this the routine inserts 'go to sleep'.")]
        public float sleepBelow = 20f;
        [Tooltip("While in an inserted sleep, wake up above this.")]
        public float wakeAbove = 90f;

        [Header("Hunger")]
        public float hungerRate = 0.03f;
        [Tooltip("Above this the routine inserts cook + eat.")]
        public float hungryAbove = 70f;

        [Header("Look up (PlayerGazeProbe -> player:look_up)")]
        [Tooltip("Camera pitch (degrees, upward) that counts as looking up.")]
        public float lookUpAngle = 45f;
        [Tooltip("Seconds the pitch must stay at or above lookUpAngle.")]
        public float lookUpHoldSeconds = 3f;
        [Tooltip("After the signal fired, the pitch must drop below this before it can fire again.")]
        public float lookUpResetAngle = 30f;

        [Header("Trust (P3a: chores, finished tasks and 'caught' are in Data/rewards.csv)")]
        [Tooltip("Passive trust per second while she works and the player is within togetherDistance (Passive Dynamics demo).")]
        public float trustWorkNearRate = 0.05f;
        [Tooltip("Only used when rewards.csv has no story:caught row.")]
        public float trustCaught = -10f;

        [Header("Suspicion")]
        public float suspicionForbiddenEnter = 15f;
        public float suspicionItem = 10f;
        public float suspicionDoor = 20f;
        public float suspicionDecay = 0.05f;
        [Tooltip(">= this: cold face, no humming.")]
        public float coldAbove = 40f;
        [Tooltip(">= this: emit env:flicker (again every flickerRepeat seconds).")]
        public float flickerAbove = 70f;
        public float flickerRepeat = 20f;

        [Header("Longing")]
        public float longingUnseen = 0.15f;
        public float longingFar = 0.05f;
        public float longingTogether = -0.5f;
        [Tooltip("Visible but farther than this = 'far'.")]
        public float farDistance = 6f;
        [Tooltip("Within this (and visible, or talking) = 'together'; also the 'player near while working' range.")]
        public float togetherDistance = 3f;
        [Tooltip("Above this, nudge lines use the '<id>_impatient' variant when it exists.")]
        public float impatientAbove = 70f;

        [Header("Mood")]
        [Tooltip("Time constant (s) of the move toward the target mood.")]
        public float moodSmoothing = 5f;
        public float moodLowEnergy = 30f;
        public float moodPenalty = 15f;
        public float joyAbove = 65f;
        public float sadBelow = 35f;

        [Header("Detection")]
        public float detectionGain = 40f;
        public float detectionRange = 8f;
        public float detectionDecay = 10f;
        [Tooltip("Only used when rewards.csv has no story:caught row.")]
        public float caughtSuspicion = 30f;

        [Header("Mask crack")]
        public float maskCrackRate = 0.02f;
        public float maskLongingAbove = 80f;
        public float maskSuspicionAbove = 60f;
        public float talkDistanceFar = 2.0f;
        public float talkDistanceNear = 1.1f;
        public float glitchAbove = 50f;
        public float glitchIntervalMin = 60f;
        public float glitchIntervalMax = 120f;
        public float glitchDuration = 0.3f;

        [Header("Flags")]
        public float idleSeconds = 20f;
        public float idleDistance = 0.5f;
        public float noiseSeconds = 2f;
        public float nightStart = 22f;
        public float nightEnd = 6f;
        public float visionAngle = 110f;
        public float visionRange = 15f;
        public string forbiddenPrefix = "forbidden_";
        public string exitPrefix = "exit_";
        [Tooltip("item_pickup:<id> with these ids sets holding_suspicious_item.")]
        public string[] suspiciousItems = { "knife", "cellar_key", "matches", "lockpick" };

        [Header("Routine needs")]
        public string sleepPoint = "study_room";
        public string cookPoint = "kitchen_stove";
        public string eatPoint = "dining_table";
        public float cookSeconds = 20f;
        public float eatSeconds = 15f;

        [Header("Clock (P3a)")]
        [Tooltip("Speed of the 'flow' idle mode: game minutes per real second.")]
        public float idleMinutesPerSecond = 0.5f;

        public float Start(NpcStat s)
        {
            switch (s)
            {
                case NpcStat.Energy: return energy;
                case NpcStat.Hunger: return hunger;
                case NpcStat.Trust: return trust;
                case NpcStat.Suspicion: return suspicion;
                case NpcStat.Longing: return longing;
                case NpcStat.Mood: return mood;
                case NpcStat.Detection: return detection;
                default: return maskCrack;
            }
        }

        public bool IsNight(float hour) =>
            nightStart > nightEnd ? hour >= nightStart || hour < nightEnd : hour >= nightStart && hour < nightEnd;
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
        public bool IsNight;
        public bool IsMoving;
        /// <summary>A line is playing (talking counts as being together when the player is in range).</summary>
        public bool IsSpeaking;
        /// <summary>Current activity name, or null.</summary>
        public string Activity;
        /// <summary>Energy per second for that activity (NaN = no activity data).</summary>
        public float ActivityEnergyRate;
        public float ActivityHungerRate;
        public bool ActivityResetsHunger;
    }

    /// <summary>
    /// The NPC's 8 stats (0-100) and 8 flags. Pure logic: fed with signals (<see cref="OnSignal"/>) and per-frame
    /// inputs (<see cref="Tick"/>), mirrors itself into the blackboard (<see cref="WriteTo"/>), and emits
    /// story:caught / env:flicker / story:suspicion_max through <see cref="Emitted"/>.
    /// Flags can be forced for testing (<see cref="SetOverride"/>); the forced value is used everywhere.
    /// </summary>
    public sealed class NpcStateModel
    {
        public const int Count = 8;

        public readonly NpcStatsSettings Settings;
        public event Action<string> Emitted;

        readonly float[] values = new float[Count];
        readonly bool[] rawFlags = new bool[Count];
        readonly bool[] flags = new bool[Count];
        readonly bool?[] overrides = new bool?[Count];

        /// <summary>
        /// P3a: when true (default, P2 behaviour) reaching detection 100 also applies caughtSuspicion / trustCaught.
        /// NpcDirector turns it off when rewards.csv has a story:caught row, which then applies the values instead.
        /// </summary>
        public bool ApplyCaughtPenalty = true;

        readonly HashSet<string> forbiddenAreas = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> exitAreas = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> heldItems = new HashSet<string>(StringComparer.Ordinal);
        double noiseUntil = double.NegativeInfinity;
        bool doorTampered;
        Vector3 idleAnchor;
        double idleSince;
        bool hasIdleAnchor;
        string lastActivity;
        bool caughtLatched, flickering, maxLatched;
        double nextFlicker;

        /// <summary>How many times detection reached 100 (story:caught).</summary>
        public int CaughtCount { get; private set; }

        public bool Humming { get; private set; }

        /// <param name="seed">Unused since P3a (gift trust moved to rewards.csv); kept for API compatibility.</param>
        public NpcStateModel(NpcStatsSettings settings, int seed = 12345)
        {
            Settings = settings ?? new NpcStatsSettings();
            for (int i = 0; i < Count; i++) values[i] = Mathf.Clamp(Settings.Start((NpcStat)i), 0f, 100f);
        }

        // ------------------------------------------------------------------ access

        public float Get(NpcStat s) => values[(int)s];

        /// <summary>Set a stat (clamped 0-100). mask_crack never goes down unless force is true (debug keys).</summary>
        public void Set(NpcStat s, float value, bool force = false)
        {
            value = Mathf.Clamp(value, 0f, 100f);
            if (s == NpcStat.MaskCrack && !force && value < values[(int)s]) return;
            values[(int)s] = value;
        }

        public void Add(NpcStat s, float amount) => Set(s, Get(s) + amount);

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

        public float TalkDistance => Mathf.Lerp(Settings.talkDistanceFar, Settings.talkDistanceNear, Get(NpcStat.MaskCrack) / 100f);
        public bool IsCold => Get(NpcStat.Suspicion) >= Settings.coldAbove;

        /// <summary>Default face from mood: joy / sad / neutral.</summary>
        public string MoodExpression
        {
            get
            {
                float m = Get(NpcStat.Mood);
                return m > Settings.joyAbove ? "joy" : m < Settings.sadBelow ? "sad" : "neutral";
            }
        }

        // ------------------------------------------------------------------ signals

        public void OnSignal(string signal, double now, float playerDistance)
        {
            if (string.IsNullOrEmpty(signal)) return;
            var s = Settings;
            if (TryArg(signal, "enter:", out string area))
            {
                if (area.StartsWith(s.forbiddenPrefix, StringComparison.Ordinal))
                {
                    if (forbiddenAreas.Add(area)) Add(NpcStat.Suspicion, s.suspicionForbiddenEnter);
                }
                if (area.StartsWith(s.exitPrefix, StringComparison.Ordinal)) exitAreas.Add(area);
            }
            else if (TryArg(signal, "exit:", out area))
            {
                forbiddenAreas.Remove(area);
                exitAreas.Remove(area);
            }
            else if (TryArg(signal, "item_pickup:", out string item))
            {
                if (Array.IndexOf(s.suspiciousItems, item) >= 0)
                {
                    heldItems.Add(item);
                    Add(NpcStat.Suspicion, s.suspicionItem);
                }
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
                Add(NpcStat.Suspicion, s.suspicionDoor);
            }
            // P3a: chores (watered: / fed: / ...), task_done and gifts no longer change trust here: Data/rewards.csv does.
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
            SetRaw(NpcFlag.InForbiddenZone, forbiddenAreas.Count > 0);
            SetRaw(NpcFlag.HoldingSuspiciousItem, heldItems.Count > 0);
            SetRaw(NpcFlag.PlayerOutOfSight, !(input.HasPlayer && input.SeesPlayer));
            SetRaw(NpcFlag.NoiseMade, now < noiseUntil);
            SetRaw(NpcFlag.DoorTampered, doorTampered);
            SetRaw(NpcFlag.NearExit, exitAreas.Count > 0);
            bool sees = !GetFlag(NpcFlag.PlayerOutOfSight);
            bool inForbidden = GetFlag(NpcFlag.InForbiddenZone);
            SetRaw(NpcFlag.PlayerSpotted, sees && (input.IsNight || inForbidden));

            // ---- stats ----
            bool hasActivity = !float.IsNaN(input.ActivityEnergyRate);
            float energyRate = input.IsMoving ? s.energyWalk : hasActivity ? input.ActivityEnergyRate : s.energyIdle;
            Add(NpcStat.Energy, energyRate * dt);

            if (input.Activity != lastActivity)
            {
                lastActivity = input.Activity;
                if (input.Activity != null && input.ActivityResetsHunger) Set(NpcStat.Hunger, 0f);
            }
            Add(NpcStat.Hunger, (s.hungerRate + (hasActivity ? input.ActivityHungerRate : 0f)) * dt);

            float dist = input.HasPlayer ? input.PlayerDistance : float.PositiveInfinity;
            bool working = hasActivity && input.ActivityEnergyRate < 0f && !input.IsMoving;
            if (working && dist <= s.togetherDistance) Add(NpcStat.Trust, s.trustWorkNearRate * dt);

            Add(NpcStat.Suspicion, -s.suspicionDecay * dt);

            bool together = (sees && dist <= s.togetherDistance) || (input.IsSpeaking && dist <= s.farDistance);
            float longingRate = together ? s.longingTogether : !sees ? s.longingUnseen : dist > s.farDistance ? s.longingFar : 0f;
            Add(NpcStat.Longing, longingRate * dt);

            float target = 50f + (Get(NpcStat.Trust) - Get(NpcStat.Suspicion)) / 2f;
            if (Get(NpcStat.Energy) < s.moodLowEnergy || Get(NpcStat.Hunger) > s.hungryAbove) target -= s.moodPenalty;
            target = Mathf.Clamp(target, 0f, 100f);
            float k = s.moodSmoothing > 1e-3f ? 1f - Mathf.Exp(-dt / s.moodSmoothing) : 1f;
            Set(NpcStat.Mood, Get(NpcStat.Mood) + (target - Get(NpcStat.Mood)) * k);

            float gain = sees && inForbidden ? s.detectionGain * (1f - dist / Mathf.Max(0.01f, s.detectionRange)) : 0f;
            Add(NpcStat.Detection, gain > 0f ? gain * dt : -s.detectionDecay * dt);
            if (Get(NpcStat.Detection) >= 100f && !caughtLatched)
            {
                caughtLatched = true;
                CaughtCount++;
                if (ApplyCaughtPenalty)
                {
                    Add(NpcStat.Suspicion, s.caughtSuspicion);
                    Add(NpcStat.Trust, s.trustCaught);
                }
                Emit("story:caught");   // P3a: rewards.csv "story:caught" applies the values when present
            }
            else if (Get(NpcStat.Detection) <= 0f)
            {
                caughtLatched = false;
            }

            if (Get(NpcStat.Longing) > s.maskLongingAbove || Get(NpcStat.Suspicion) > s.maskSuspicionAbove)
                Add(NpcStat.MaskCrack, s.maskCrackRate * dt);

            // ---- thresholds ----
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

            // >= 99.5: the +30 that pushes it to 100 is followed by the natural decay in the same frame.
            if (susp >= 99.5f && !maxLatched)
            {
                maxLatched = true;
                Emit("story:suspicion_max");
            }
            else if (susp < 95f)
            {
                maxLatched = false;
            }

            Humming = Get(NpcStat.Mood) > s.joyAbove && !IsCold;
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

        /// <summary>Mirror stats (rounded to 0.01), flags and humming into the blackboard.</summary>
        public void WriteTo(Blackboard board)
        {
            for (int i = 0; i < Count; i++)
            {
                board.SetSystem(NpcKeys.Stats[i], StoryValue.From(Math.Round(values[i], 2)));
                board.SetSystem(NpcKeys.Flags[i], StoryValue.From(flags[i]));
            }
            board.SetSystem(NpcKeys.Humming, StoryValue.From(Humming));
        }

        /// <summary>
        /// Blackboard.WriteInterceptor body: script writes to stats go into the model (mask_crack only upward),
        /// door_tampered can be set, other owned keys are read-only (warning). Returns true when the key is owned.
        /// </summary>
        public bool HandleScriptWrite(string key, StoryValue value, Blackboard board)
        {
            if (NpcKeys.TryStat(key, out var stat))
            {
                float before = Get(stat);
                Set(stat, value.AsFloat);
                if (stat == NpcStat.MaskCrack && value.AsFloat < before)
                    StoryLog.Warn($"[Story] mask_crack only grows; ignored {key} = {value.ToLiteral()}.");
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
            if (NpcKeys.IsOwned(key))
            {
                StoryLog.Warn($"[Story] '{key}' is read-only (owned by the NPC state); write ignored.");
                return true;
            }
            return false;
        }
    }
}
