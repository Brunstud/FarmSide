using System;
using System.Collections.Generic;
using System.Linq;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    public sealed partial class Director
    {
        public StageTimeline Timeline;
        public Action<int,float> StageClock;
        public Func<StoryStage,string> StagePlacement;
        public Action<bool> StageTransition;
        public bool ApplySkippedRewards = true;
        internal bool DailyAfterSeek { get; set; }
        internal bool ApproximateStage { get; set; }
        bool changingStage;
        readonly HashSet<string> localRewardLedger = new HashSet<string>();

        internal bool AcceptStageReward(StoryTask task, RewardStep reward)
        {
            var ledger = Rewards?.OnceGiven ?? localRewardLedger;
            string token = reward.OnceToken(task);
            bool first = ledger.Add(token);
            ledger.Remove("unpaid|" + token);
            return first || !ledger.Contains("stage-entered");
        }

        public string SeekToTime(int day, float hour, TimeSource source)
        {
            if (day < 1 || !(hour >= 0 && hour < 24)) return null;
            if (source == TimeSource.Story) { Clock?.Jump(hour, 0f); return null; }
            if (day < 3) return EnterStage(Timeline?.Resolve(day,hour)?.Id);
            SetChangingStage(true);
            try
            {
                AbortAll();
                Board.ClearStageAssumptions();
                DailyAfterSeek = ApproximateStage = true;
                SetStageTime(day,hour);
                return "Day " + day + " · " + StoryClock.Format(hour);
            }
            finally { SetChangingStage(false); }
        }

        public string SkipToNextMorning()
        {
            int nextDay = Math.Max(1, Board.GetInt("day", 1)) + 1;
            if (nextDay == 2) return EnterStage(Timeline?.Resolve(2, SleepRules.WakeHour)?.Id ?? "d2_wake");
            if (nextDay == 3 && Timeline?.Find("d3_new") != null) return EnterStage("d3_new");
            SetChangingStage(true);
            try
            {
                AbortAll();
                Board.ClearStageAssumptions();
                DailyAfterSeek = ApproximateStage = true;
                Board.Set("wake.after_death", false);
                SetStageTime(nextDay, SleepRules.WakeHour);
                string warning = StagePlacement?.Invoke(new StoryStage
                {
                    Id = "day_" + nextDay + "_morning",
                    Day = nextDay,
                    Minute = (int)Math.Round(SleepRules.WakeHour * 60f),
                    Task = "react_good_morning",
                    Label = "Morning",
                    Kind = "morning",
                    PlayerPoint = "WakeSpawn",
                    NpcPoint = "bedroom_door",
                    Order = int.MaxValue,
                    DemoSkip = false,
                    WorldDeps = ""
                });
                if (Library.Find("react_good_morning") != null) StartTaskById("react_good_morning");
                return "Day " + nextDay + " · " + StoryClock.Format(SleepRules.WakeHour) +
                    (string.IsNullOrEmpty(warning) ? "" : " · " + warning);
            }
            finally { SetChangingStage(false); }
        }

        void SetChangingStage(bool active)
        {
            changingStage = active;
            StageTransition?.Invoke(active);
        }

        void SetStageTime(int day, float hour)
        {
            Board.Set("day", day);
            if (StageClock != null) StageClock(day, hour);
            else Clock?.RestoreHour(hour);
        }

        public string EnterStage(string stageId, bool assumeOccurred = false, bool? applySkippedRewards = null)
        {
            var stage = Timeline?.Find(stageId);
            if (stage == null || (stage.Task.Length > 0 && Library.Find(stage.Task) == null)) return null;
            SetChangingStage(true);
            try
            {
                if (stage.Task.Length > 0 && LoadCheckpoint?.Invoke(stage.Task) == true) return stage.Id + " · exact";
                AbortAll();
                DailyAfterSeek = stage.Day >= 3;
                ApproximateStage = true;
                (Rewards?.OnceGiven ?? localRewardLedger).Add("stage-entered");
                Board.ClearStageAssumptions();
                var tasks = Timeline.Rows.Where(r => r.Day <= 2).Select(r => (row:r, task:Library.Find(r.Task)))
                    .Where(t => t.task != null && t.task.Once).ToList();
                var defaults = Library.Vars.GroupBy(v => v.Key).ToDictionary(g => g.Key, g => g.Last().Default);
                var keys = new HashSet<string>();
                foreach (var pair in tasks)
                    foreach (var set in pair.task.Steps.OfType<SetStep>())
                        if (set.Key != "day" && !SignalMemory.IsSystemKey(set.Key) && defaults.ContainsKey(set.Key))
                            keys.Add(set.Key);
                // Side tasks (e.g. caught in the study) may have written flags during a later beat.
                foreach (var task in Dependencies().LaterHelpers(stage))
                {
                    if (task.Once) completed.Remove(task.Id);
                    foreach (var set in task.Steps.OfType<SetStep>())
                        if (set.Key != "day" && !SignalMemory.IsSystemKey(set.Key) && defaults.ContainsKey(set.Key))
                            keys.Add(set.Key);
                }
                foreach (string key in keys) Board.Set(key, defaults[key]);
                foreach (var pair in tasks)
                {
                    if (pair.row.Order >= stage.Order) { completed.Remove(pair.task.Id); continue; }
                    bool wasDone = completed.Contains(pair.task.Id);
                    completed.Add(pair.task.Id);
                    ProjectSkipped(pair.task, keys, wasDone, applySkippedRewards ?? ApplySkippedRewards);
                }
                if (assumeOccurred)
                    foreach (string key in Assumptions(stage)) Board.AssumeForStage(key);
                SetStageTime(stage.Day, stage.Hour);
                string warning = StagePlacement?.Invoke(stage);
                if (stage.Task.Length > 0) StartTaskById(stage.Task);
                return stage.Id + " · approx" + (string.IsNullOrEmpty(warning) ? "" : " · " + warning);
            }
            finally { SetChangingStage(false); }
        }

        // Interpret only branches, declared progress writes and numeric rewards. Never run DSL actions.
        void ProjectSkipped(StoryTask task, HashSet<string> keys, bool wasDone, bool pay)
        {
            var ledger = Rewards?.OnceGiven ?? localRewardLedger;
            for (int i=0; i<task.Steps.Count; i++)
            {
                var step = task.Steps[i];
                if (step is IfStep cond && !cond.Condition.Evaluate(Board)) i = cond.ElseIndex - 1;
                else if (step is JumpStep jump) i = jump.Target - 1;
                else if (step is SetStep set && keys.Contains(set.Key)) Board.Set(set.Key,set.Value);
                else if (step is RewardStep reward)
                {
                    string token = reward.OnceToken(task);
                    // A pre-timeline save only knows that the whole task finished.
                    if (wasDone && !ledger.Contains("unpaid|" + token)) ledger.Add(token);
                    if (pay && ledger.Add(token)) Board.Add(reward.Key,reward.Amount);
                    if (ledger.Contains(token)) ledger.Remove("unpaid|" + token);
                    else ledger.Add("unpaid|" + token);
                }
            }
        }

        StageDependencies dependencies;
        StoryLibrary dependencyLibrary;
        StageTimeline dependencyTimeline;

        StageDependencies Dependencies()
        {
            if (dependencies == null || dependencyLibrary != Library || dependencyTimeline != Timeline)
            {
                dependencyLibrary = Library;
                dependencyTimeline = Timeline;
                dependencies = new StageDependencies(Timeline,Library);
            }
            return dependencies;
        }

        public IEnumerable<string> Assumptions(StoryStage stage) => Dependencies().Assumptions(stage);
    }
}
