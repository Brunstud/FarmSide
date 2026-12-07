using System;
using System.Collections.Generic;
using System.Linq;

namespace FarmSide.Story
{
    public static class DemoStages
    {
        public static StoryStage NextMorning(this StageTimeline timeline, int day)
        {
            if (day == 1) return timeline.Resolve(2,8.5f);
            return day == 2 ? timeline.Find("d3_new") : null;
        }

        public static List<StoryStage> DemoAfter(this StageTimeline timeline, int day, float hour, string activeTask, IEnumerable<string> completed)
        {
            if (day < 1 || day > 2) return new List<StoryStage>();
            var rows = timeline.Rows;
            var current = timeline.Find(activeTask);
            if (current == null || current.Day != day) current = timeline.Resolve(day,hour);
            int order = current?.Order ?? -1;
            var done = new HashSet<string>(completed);
            foreach (var row in rows)
                if (row.Day <= day && done.Contains(row.Task)) order = Math.Max(order, row.Order);
            return rows.Where(s => s.Order > order && s.Day >= day && s.DemoSkip).ToList();
        }

        public static bool CanShowBedPanel(bool bedSkip, bool fromDebug, int day, float hour,
            bool isSleeping, bool sessionReady, bool gameplayPaused, bool isStoryPhase,
            bool sleepBlocked, bool chaseActive, bool finaleActive, Blackboard board, bool hasChoices)
        {
            if (!fromDebug && !bedSkip) return false;
            if (day < 1 || day > 2 || !hasChoices) return false;
            if (!sessionReady || gameplayPaused || !isStoryPhase || sleepBlocked || chaseActive || finaleActive) return false;
            return SleepRules.Decide(isSleeping, false, hour, board) == SleepDecision.TooEarly;
        }
    }
}
