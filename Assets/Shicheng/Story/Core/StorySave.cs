using System;
using System.Collections.Generic;
using System.Globalization;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Story
{
    [Serializable]
    public sealed class SaveValue
    {
        public string key;
        /// <summary>bool | int | float | string</summary>
        public string kind;
        public string value;
    }

    [Serializable]
    public sealed class SaveStat
    {
        public string name;
        public float value;
    }

    [Serializable]
    public sealed class SaveCooldown
    {
        public string id;
        public float left;
    }

    [Serializable]
    public sealed class SaveBoardTask
    {
        public string id;
        public int count;
        public bool done;
    }

    [Serializable]
    public sealed class SaveCommission
    {
        public int kind;
        public bool done;
        public double postedAt;
        public double doneAt;
    }

    /// <summary>
    /// P3b: everything the story needs to continue in a new session (JSON, <see cref="StorySave.CurrentVersion"/>).
    /// Every field has a default, so older / partial files still load.
    /// </summary>
    [Serializable]
    public sealed class StorySaveData
    {
        public int version = StorySave.CurrentVersion;
        public bool stageDailyHandoff, approximateStage;
        public string savedAt = "";
        public int statsModelVersion;
        public int day;
        public string checkpointLabel;
        public bool hasPlayer;
        public string playerPointId;
        public Vector3 playerPosition;
        public float playerYaw;
        public string outfit;
        public bool hasMusic;
        public List<string> musicCues = new List<string>();
        public string sustainedCue, exclusiveSong, musicClip, currentCue;
        public int songSample;
        public bool outdoorMusicLatched;
        public List<SaveCooldown> musicHolds = new List<SaveCooldown>();
        public List<SaveCooldown> musicDelays = new List<SaveCooldown>();
        /// <summary>Script keys only (the NPC state keys are saved in <see cref="stats"/>; flags are recomputed).</summary>
        public List<SaveValue> blackboard = new List<SaveValue>();
        public List<SaveStat> stats = new List<SaveStat>();
        /// <summary>Finished once tasks (lessons included).</summary>
        public List<string> completed = new List<string>();
        public List<SaveCooldown> cooldowns = new List<SaveCooldown>();
        /// <summary>RewardBook.OnceGiven: "pattern|signal".</summary>
        public List<string> rewardOnce = new List<string>();
        /// <summary>Story task that was running ("" = none); after loading it starts again from its first step.</summary>
        public string currentStory = "";
        public bool hasHour;
        public float hour;
        /// <summary>"fixed" | "flow" | "" (unknown: keep).</summary>
        public string idleMode = "";
        public float idleMinutesPerSecond;
        public bool hasNpc;
        public Vector3 npcPosition;
        public float npcYaw;
        /// <summary>P1 (version 2): the control floor of this identity (raised by Tea deaths).</summary>
        public float controlFloor;
        /// <summary>P1 (version 2): the run's identities (SunshineRegistry): seed, names, deaths.</summary>
        public bool hasIdentity;
        public IdentitySnapshot identity = new IdentitySnapshot();
        /// <summary>C: task board snapshot (FixedTaskBoard for Day 1-2, CommissionBoard for Day 3+).</summary>
        public bool hasTaskBoard, hasCommissionClock;
        public double commissionClock;
        public int fixedBoardDay;
        public List<SaveBoardTask> fixedBoardTasks = new List<SaveBoardTask>();
        public List<SaveCommission> commissions = new List<SaveCommission>();
        public List<int> commissionsUsedToday = new List<int>();
    }

    /// <summary>
    /// P3b: capture / restore of the story state. Pure data in and out (the file and the NavMesh warp are the
    /// Runtime's job): blackboard, the 8 NPC stats, once / cooldown history, reward once-records, the running story
    /// task, the GameClock hour and idle mode, and the NPC's pose.
    /// P1 (version 2): the KuriStateSystem v1.1 stats (mood is derived and not saved), the control floor and the
    /// identity run (SunshineRegistry). Version 1 files load: longing / mask_crack / mood are dropped with a warning,
    /// the new stats (affection, control, anxiety) take their defaults for the current identity.
    /// </summary>
    public static class StorySave
    {
        public const int CurrentVersion = 2;

        public static StorySaveData Capture(Director director, Blackboard board, NpcStateModel state, RewardBook rewards,
            StoryClock clock, bool hasNpc = false, Vector3 npcPosition = default, float npcYaw = 0f, SunshineIdentity identity = null,
            FixedTaskBoard fixedBoard = null, CommissionBoard commissionBoard = null, double? boardNow = null)
        {
            var data = new StorySaveData { version = CurrentVersion, statsModelVersion = NpcStatsSettings.NpcStatsModelVersion, savedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };

            data.stageDailyHandoff = director.DailyAfterSeek;
            data.approximateStage = director.ApproximateStage;
            foreach (var kv in board.Snapshot())
            {
                if (NpcKeys.IsOwned(kv.Key)) continue;
                if (!SignalMemory.IsSaved(kv.Key)) continue;   // P0: held.* is not saved
                data.blackboard.Add(new SaveValue { key = kv.Key, kind = KindName(kv.Value.Kind), value = Encode(kv.Value) });
            }

            for (int i = 0; i < NpcStateModel.StatCount; i++)
                data.stats.Add(new SaveStat { name = NpcKeys.Stats[i], value = state.Get((NpcStat)i) });
            data.controlFloor = 0f;   // D3-A: no control floor any more (field kept, ignored on load)
            if (identity != null)
            {
                data.hasIdentity = true;
                data.identity = identity.Capture();
            }

            data.completed.AddRange(director.Completed);
            data.completed.Sort(string.CompareOrdinal);
            foreach (var kv in director.CooldownsLeft()) data.cooldowns.Add(new SaveCooldown { id = kv.Key, left = (float)kv.Value });
            data.cooldowns.Sort((a, b) => string.CompareOrdinal(a.id, b.id));

            if (rewards != null)
            {
                data.rewardOnce.AddRange(rewards.OnceGiven);
                data.rewardOnce.Sort(string.CompareOrdinal);
            }

            if (director.Story.IsActive && director.Story.Task != null) data.currentStory = director.Story.Task.Id;

            if (clock != null && clock.Available)
            {
                data.hasHour = true;
                data.hour = clock.Hour;
                data.idleMode = clock.IdleMode == IdleClockMode.Flow ? "flow" : "fixed";
                data.idleMinutesPerSecond = clock.IdleMinutesPerSecond;
            }

            data.hasNpc = hasNpc;
            data.npcPosition = npcPosition;
            data.npcYaw = npcYaw;

            if (fixedBoard != null || commissionBoard != null)
            {
                data.hasTaskBoard = true;
                data.hasCommissionClock = boardNow.HasValue;
                data.commissionClock = boardNow.GetValueOrDefault();
                if (fixedBoard != null)
                {
                    data.fixedBoardDay = fixedBoard.Day;
                    foreach (var e in fixedBoard.Entries)
                        if (e != null && e.Def != null)
                            data.fixedBoardTasks.Add(new SaveBoardTask { id = e.Def.Id, count = e.Count, done = e.Done });
                }
                if (commissionBoard != null)
                {
                    foreach (var e in commissionBoard.Entries)
                        if (e != null)
                            data.commissions.Add(new SaveCommission { kind = (int)e.Kind, done = e.Done, postedAt = e.PostedAt, doneAt = e.DoneAt });
                    foreach (var k in commissionBoard.UsedTodayKinds)
                        data.commissionsUsedToday.Add((int)k);
                    data.commissionsUsedToday.Sort();
                }
            }
            data.day = Mathf.Max(1, board.GetInt("day", 1));
            SetLabel(data);
            return data;
        }

        public static void SetLabel(StorySaveData data)
        {
            string period = data.hour < 6 || data.hour >= 21 ? "Night" : data.hour < 12 ? "Morning" : data.hour < 18 ? "Afternoon" : "Evening";
            data.checkpointLabel = $"Day {data.day} · {period}";
        }

        public static string ToJson(StorySaveData data) => JsonUtility.ToJson(data, true);

        /// <summary>Parse a save file. Null (with a warning) when the text is not a save; a newer version warns and is read as far as possible.</summary>
        public static StorySaveData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            StorySaveData data;
            try
            {
                data = JsonUtility.FromJson<StorySaveData>(json);
            }
            catch (Exception e)
            {
                StoryLog.Warn("[Story] save file is not valid JSON, ignored: " + e.Message);
                return null;
            }
            if (data == null) return null;

            if (data.blackboard == null) data.blackboard = new List<SaveValue>();
            if (data.stats == null) data.stats = new List<SaveStat>();
            if (data.completed == null) data.completed = new List<string>();
            if (data.cooldowns == null) data.cooldowns = new List<SaveCooldown>();
            if (data.rewardOnce == null) data.rewardOnce = new List<string>();
            if (data.currentStory == null) data.currentStory = "";
            if (data.idleMode == null) data.idleMode = "";
            if (data.identity == null) data.identity = new IdentitySnapshot();
            if (data.fixedBoardTasks == null) data.fixedBoardTasks = new List<SaveBoardTask>();
            if (data.commissions == null) data.commissions = new List<SaveCommission>();
            if (data.commissionsUsedToday == null) data.commissionsUsedToday = new List<int>();
            if (data.version > CurrentVersion)
                StoryLog.Warn($"[Story] save file version {data.version} is newer than this build ({CurrentVersion}); reading what is known, the rest is ignored.");
            return data;
        }

        /// <summary>
        /// Restore the saved state into the running objects. Running tasks are aborted; the saved story task (if any)
        /// starts again from its first step on the next Tick. Missing fields keep their defaults (var declarations
        /// fill missing blackboard keys; no hour = the clock is left alone).
        /// P1: restoreIdentity receives the saved identity run (version 2) and returns the restored run (NpcDirector:
        /// SunshineRegistry.Restore); stats missing from the file take the defaults of that identity.
        /// </summary>
        public static void Apply(StorySaveData data, Director director, Blackboard board, NpcStateModel state, RewardBook rewards, StoryClock clock,
            Func<IdentitySnapshot, SunshineIdentity> restoreIdentity = null,
            FixedTaskBoard fixedBoard = null, CommissionBoard commissionBoard = null, double? boardNow = null)
        {
            if (data == null) return;

            var cooldowns = new Dictionary<string, double>(StringComparer.Ordinal);
            if (data.cooldowns != null)
                foreach (var c in data.cooldowns) if (c != null && !string.IsNullOrEmpty(c.id)) cooldowns[c.id] = c.left;
            director.RestoreProgress(data.completed, cooldowns);
            director.DailyAfterSeek = data.stageDailyHandoff;
            director.ApproximateStage = data.approximateStage;

            // Blackboard: script keys are replaced by the saved ones; the NPC state mirror stays under the state model.
            var keys = new List<string>(board.Keys);
            foreach (var k in keys)
                if (!NpcKeys.IsOwned(k)) board.Remove(k);
            if (data.blackboard != null)
                foreach (var v in data.blackboard)
                {
                    if (v == null || string.IsNullOrEmpty(v.key) || NpcKeys.IsOwned(v.key) || !SignalMemory.IsSaved(v.key)) continue;
                    if (SignalMemory.IsSystemKey(v.key)) board.SetSystem(v.key, Decode(v));   // P0: seen.* is read-only for scripts
                    else board.Set(v.key, Decode(v));
                }
            director.Library.ApplyDefaults(board);
            if (data.day > 0 && (data.day != 1 || board.Has("day"))) board.Set("day", data.day);

            // P1: identity first (the stat defaults depend on it).
            SunshineIdentity run = null;
            if (data.hasIdentity && data.identity != null && restoreIdentity != null) run = restoreIdentity(data.identity);
            ApplyStats(data, state, run);
            state.WriteTo(board);

            if (rewards != null)
            {
                rewards.OnceGiven.Clear();
                if (data.rewardOnce != null)
                    foreach (var r in data.rewardOnce) if (!string.IsNullOrEmpty(r)) rewards.OnceGiven.Add(r);
            }

            if (clock != null)
            {
                if (data.idleMode == "flow") clock.SetIdleMode(IdleClockMode.Flow, data.idleMinutesPerSecond > 0f ? data.idleMinutesPerSecond : (float?)null);
                else if (data.idleMode == "fixed") clock.SetIdleMode(IdleClockMode.Fixed);
                if (data.hasHour && clock.Available) clock.RestoreHour(Mathf.Repeat(data.hour, 24f));
            }

            if (data.hasTaskBoard)
            {
                if (fixedBoard != null)
                {
                    var items = new List<(string, int, bool)>();
                    if (data.fixedBoardTasks != null)
                        foreach (var t in data.fixedBoardTasks)
                            if (t != null && !string.IsNullOrEmpty(t.id)) items.Add((t.id, t.count, t.done));
                    fixedBoard.Restore(data.fixedBoardDay, items);
                }
                if (commissionBoard != null)
                {
                    double offset = data.hasCommissionClock && boardNow.HasValue ? boardNow.Value - data.commissionClock : 0;
                    var items = new List<(CommissionKind, bool, double, double)>();
                    if (data.commissions != null)
                        foreach (var c in data.commissions)
                            if (c != null) items.Add(((CommissionKind)c.kind, c.done, c.postedAt + offset, c.done ? c.doneAt + offset : 0));
                    var used = new List<CommissionKind>();
                    if (data.commissionsUsedToday != null)
                        foreach (int k in data.commissionsUsedToday) used.Add((CommissionKind)k);
                    commissionBoard.Restore(items, used);
                }
            }
            if (!string.IsNullOrEmpty(data.currentStory))
            {
                if (director.Library.Find(data.currentStory) == null)
                    StoryLog.Warn($"[Story] save: story task '{data.currentStory}' no longer exists; it is not restarted.");
                else
                    director.StartTaskById(data.currentStory);
            }
        }

        /// <summary>
        /// P1: stats from the file; removed v1 stats (longing, mask_crack, stored mood) are dropped with a warning; stats
        /// the file lacks take the start defaults (D3-A: no trust step, no control floor).
        /// </summary>
        static void ApplyStats(StorySaveData data, NpcStateModel state, SunshineIdentity run)
        {
            if (data.statsModelVersion == 0 && (data.stats == null || data.stats.Count == 0)) return;   // no stats in the file: the model keeps its values
            var s = state.Settings;
            int index = run != null ? run.CurrentIndex : s.firstPlayerIndex;
            // D3-A: no control floor; old files' controlFloor is ignored (no save migration: every launch is a new game).

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var dropped = new List<string>();
            if (data.stats != null)
                foreach (var st in data.stats)
                {
                    if (st == null || string.IsNullOrEmpty(st.name)) continue;
                    if (NpcKeys.TryStat(st.name, out var stat))
                    {
                        // P1-a patch: affection of this run never goes down; a save cannot lower it (max(memory, file)).
                        float value = stat == NpcStat.Affection && data.statsModelVersion == 0 ? Mathf.Max(st.value, state.Get(NpcStat.Affection)) : st.value;
                        state.Set(stat, value, true);
                        seen.Add(st.name);
                    }
                    else dropped.Add(st.name);
                }
            if (dropped.Count > 0)
                StoryLog.Warn($"[Story] save (version {data.version}): dropped old stat(s) {string.Join(", ", dropped)} (state migration: longing -> anxiety, mask_crack -> control, mood is derived).");

            var defaulted = new List<string>();
            for (int i = 0; i < NpcStateModel.StatCount; i++)
            {
                var stat = (NpcStat)i;
                if (seen.Contains(NpcKeys.Stats[i])) continue;
                if (stat == NpcStat.Affection && data.statsModelVersion == 0) continue;   // P1-a patch: keep the run's affection
                float v = s.Start(stat);
                state.Set(stat, v, true);
                defaulted.Add(NpcKeys.Stats[i]);
            }
            if (defaulted.Count > 0 && data.stats != null && data.stats.Count > 0)
                StoryLog.Warn($"[Story] save (version {data.version}): no value for {string.Join(", ", defaulted)}; using the defaults of identity #{index}.");
        }

        // ------------------------------------------------------------------ values

        static string KindName(StoryValueKind kind)
        {
            switch (kind)
            {
                case StoryValueKind.Bool: return "bool";
                case StoryValueKind.Int: return "int";
                case StoryValueKind.Float: return "float";
                default: return "string";
            }
        }

        static string Encode(StoryValue v)
        {
            switch (v.Kind)
            {
                case StoryValueKind.Bool: return v.AsBool ? "true" : "false";
                case StoryValueKind.Int: return v.AsInt.ToString(CultureInfo.InvariantCulture);
                case StoryValueKind.Float: return v.AsNumber.ToString("R", CultureInfo.InvariantCulture);
                default: return v.AsString;
            }
        }

        static StoryValue Decode(SaveValue v)
        {
            string text = v.value ?? "";
            switch (v.kind)
            {
                case "bool": return StoryValue.From(text == "true");
                case "int":
                    return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? StoryValue.From(i) : StoryValue.From(text);
                case "float":
                    return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? StoryValue.From(d) : StoryValue.From(text);
                default: return StoryValue.From(text);
            }
        }
    }
}
