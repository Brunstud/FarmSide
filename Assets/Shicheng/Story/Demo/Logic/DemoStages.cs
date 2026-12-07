using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FarmSide.Story
{
    public static class DemoStages
    {
        /// <summary>Stage rows shown per page in the demo bed panel.</summary>
        public const int PageSize = 4;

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
            bool sleepBlocked, bool chaseActive, bool finaleActive, Blackboard board, bool hasChoices) =>
            BedPanelBlockReason(bedSkip, fromDebug, day, hour, isSleeping, sessionReady, gameplayPaused, isStoryPhase,
                sleepBlocked, chaseActive, finaleActive, board, hasChoices ? 1 : 0) == null;

        /// <summary>
        /// Why the demo bed panel would NOT open (null = it may open). Same rules as <see cref="CanShowBedPanel"/>,
        /// in the same order, so the Console line "[DemoBed] not shown: ..." names the first failing condition.
        /// </summary>
        public static string BedPanelBlockReason(bool bedSkip, bool fromDebug, int day, float hour,
            bool isSleeping, bool sessionReady, bool gameplayPaused, bool isStoryPhase,
            bool sleepBlocked, bool chaseActive, bool finaleActive, Blackboard board, int targetCount)
        {
            if (!fromDebug && !bedSkip) return "bedSkip=false (DemoOptions)";
            if (day < 1 || day > 2) return $"day={day} (Days 1-2 only)";
            if (targetCount <= 0) return "targets=0 (no later demo stage)";
            if (!sessionReady) return "session not ready";
            if (gameplayPaused) return "gameplay paused (another UI)";
            if (!isStoryPhase) return "phase is not Story";
            if (sleepBlocked) return "sleepBlocked";
            if (chaseActive) return "chase active";
            if (finaleActive) return "finale active";
            var decision = SleepRules.Decide(isSleeping, false, hour, board);
            switch (decision)
            {
                case SleepDecision.TooEarly: return null;
                case SleepDecision.Locked: return "bed_locked";
                case SleepDecision.Sleep: return $"hour={StoryClock.Format(hour)} (bedtime or sleep.allowed: normal sleep)";
                default: return $"sleep rule={decision} at {StoryClock.Format(hour)}";
            }
        }

        // ------------------------------------------------------------------ paging

        public static int PageCount(int count, int perPage = PageSize) =>
            count <= 0 || perPage <= 0 ? 1 : (count + perPage - 1) / perPage;

        public static int PageOf(int index, int perPage = PageSize) =>
            index <= 0 || perPage <= 0 ? 0 : index / perPage;

        /// <summary>Wraps around: page 0 minus one is the last page.</summary>
        public static int StepPage(int page, int delta, int count, int perPage = PageSize)
        {
            int pages = PageCount(count, perPage);
            return ((page + delta) % pages + pages) % pages;
        }

        /// <summary>Number of rows on <paramref name="page"/> (0..perPage).</summary>
        public static int RowsOnPage(int page, int count, int perPage = PageSize)
        {
            if (count <= 0 || page < 0) return 0;
            return Math.Max(0, Math.Min(perPage, count - page * perPage));
        }

        // ------------------------------------------------------------------ text (ASCII only: the TMP font has no fancy glyphs)

        public const string Title = "Rest a while?";
        public const string StageTitle = "Rest until...";

        public static string Subtitle(float hour)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            if (hour < 12f) return "It's still early in the day.";
            if (hour < 18f) return "It's only the afternoon.";
            return "The night is still young.";
        }

        public static string SkipCaption(int day) => $"Skip to next morning (Day {day + 1}, 08:30)";

        public static string StageCaption(int day, float hour, string label) =>
            Ascii($"Day {day}  {StoryClock.Format(hour)}   {label}");

        public static string PageCaption(int page, int count, int perPage = PageSize) =>
            $"Page {page + 1} / {PageCount(count, perPage)}";

        /// <summary>Replaces common typographic characters with ASCII and drops anything else outside 0x20-0x7E.</summary>
        public static string Ascii(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c >= 0x20 && c <= 0x7E) { sb.Append(c); continue; }
                switch (c)
                {
                    case '\u2018': case '\u2019': case '\u2032': sb.Append('\''); break;
                    case '\u201C': case '\u201D': sb.Append('"'); break;
                    case '\u2013': case '\u2014': case '\u2212': sb.Append('-'); break;
                    case '\u2026': sb.Append("..."); break;
                    case '\u00B7': case '\u2022': sb.Append('-'); break;
                    case '\u2192': sb.Append("->"); break;
                    case '\u00A0': case '\t': sb.Append(' '); break;
                    case '\n': sb.Append(' '); break;
                }
            }
            return sb.ToString().Trim();
        }
    }
}
