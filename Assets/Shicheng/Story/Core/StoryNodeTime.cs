using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FarmSide.Story
{
    public enum NodeTimeSource
    {
        /// <summary>A helper task (kuri_social.story body holders, ...): jumping to it does not touch the clock.</summary>
        None,
        /// <summary>The task's own first time-setting step (clock jump / free_time from=).</summary>
        Script,
        /// <summary>A clock gate in the task's when condition (hour &gt;= X).</summary>
        WhenGate,
        /// <summary>The fallback table (StoryMasterOutline section 9 as given for the debug panel).</summary>
        Table,
        /// <summary>Neither the script nor the table says: the start of the previous node of the same file.</summary>
        Inherited,
    }

    /// <summary>Where and when a story node begins (what the debug panel's jump restores).</summary>
    public struct NodeStart
    {
        public string TaskId;
        /// <summary>False: a helper task; the jump leaves day and clock alone.</summary>
        public bool HasTime;
        public int Day;
        /// <summary>Game hours 0..24 (the minute is the fraction).</summary>
        public float Hour;
        public NodeTimeSource Source;
        /// <summary>Why: "clock jump (step 1)", "free_time from=", "when hour >= 14", "table: stars", ...</summary>
        public string Detail;
        public IdleClockMode Mode;

        /// <summary>"Day 1 21:00".</summary>
        public string Label => HasTime ? $"Day {Day} {StoryClock.Format(Hour)}" : "no time (helper task)";
        /// <summary>"Day 1 21:00 · fixed".</summary>
        public string LabelWithMode => HasTime ? $"{Label} · {(Mode == IdleClockMode.Flow ? "flow" : "fixed")}" : Label;
    }

    /// <summary>
    /// U-E: the start time of every story node, for the Story Debug Panel's "jump to task". The first one that can be determined wins:
    ///   a. the task's own first time-setting step: <c>clock jump H</c> or <c>free_time ... from=H</c> (the DSL's two clock setters);
    ///   b. a clock gate in the task's when condition: <c>hour &gt;= H</c> / <c>hour &gt; H</c> (the lowest one);
    ///   c. the fallback table below (the outline's time axis); a node that is in no row keeps the start of the previous node of its file.
    /// Day: day1.story = 1, day2.story = 2, every Day 3+ file = 3 (a jump never lowers a later day). Clock mode: Day 1-2 Fixed, Day 3+ Flow.
    /// Pure logic (tested in JumpTimeTests); NpcDirector.JumpToNode applies it.
    /// </summary>
    public static class StoryNodeTime
    {
        public const int FreeFromDay = StoryMode.FreeFromDay;

        /// <summary>Files whose tasks only hold the body for a coordinator (never a story beat): jumping to them changes no time.</summary>
        static readonly HashSet<string> HelperFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "kuri_social.story", "menu.story" };

        /// <summary>The fallback table: day, beat id, hour (game hours).</summary>
        public static readonly (int Day, string Beat, float Hour)[] Table =
        {
            (1, "wake", 8.5f), (1, "chores", 9.5f), (1, "field", 13f), (1, "tea", 17.5f), (1, "graves", 19.5f), (1, "stars", 21f),
            (2, "wake", 8.5f), (2, "sheep", 9.5f), (2, "harvest", 10.5f), (2, "cook", 12f), (2, "fireside", 18f), (2, "leave", 22f),
            (3, "wake", 8.5f),
        };

        /// <summary>Which table row a node belongs to (nodes that are the row's own beat, and the ones that follow inside it).</summary>
        static readonly Dictionary<string, (int Day, string Beat)> BeatOf = new Dictionary<string, (int, string)>(StringComparer.Ordinal)
        {
            ["intro_wake"] = (1, "wake"), ["d1_dress"] = (1, "wake"), ["d1_chores"] = (1, "chores"), ["d1_field"] = (1, "field"),
            ["d1_tea"] = (1, "tea"), ["d1_graves"] = (1, "graves"), ["d1_stars"] = (1, "stars"),
            ["d2_wake"] = (2, "wake"), ["d2_morning"] = (2, "wake"), ["d2_sheep"] = (2, "sheep"), ["d2_harvest"] = (2, "harvest"),
            ["d2_lunch"] = (2, "cook"), ["d2_fireside"] = (2, "fireside"), ["d2_leave"] = (2, "leave"),
            ["d3_chase1_go"] = (3, "wake"), ["d3_basement"] = (3, "wake"), ["d3_tea_run"] = (3, "wake"), ["ending_b_house"] = (3, "wake"),
        };

        static readonly Regex HourGate = new Regex(@"\bhour\s*(>=|>)\s*(-?\d+(?:\.\d+)?)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static IdleClockMode ModeFor(int day) => day >= FreeFromDay ? IdleClockMode.Flow : IdleClockMode.Fixed;

        /// <summary>The story day of a file (0 = not a story day file).</summary>
        public static int DayOfFile(string file)
        {
            if (string.IsNullOrEmpty(file)) return 0;
            string f = file.Replace('\\', '/');
            int slash = f.LastIndexOf('/');
            if (slash >= 0) f = f.Substring(slash + 1);
            if (HelperFiles.Contains(f)) return 0;
            if (string.Equals(f, "day1.story", StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(f, "day2.story", StringComparison.OrdinalIgnoreCase)) return 2;
            if (f.StartsWith("d3_", StringComparison.OrdinalIgnoreCase) || f.StartsWith("ending_b", StringComparison.OrdinalIgnoreCase)) return FreeFromDay;
            return 0;
        }

        public static NodeStart Resolve(StoryLibrary library, StoryTask task)
        {
            var node = new NodeStart { TaskId = task != null ? task.Id : null };
            if (task == null) return node;
            int day = DayOfFile(task.File);
            if (day == 0) { node.Source = NodeTimeSource.None; node.Detail = "helper task"; return node; }
            node.HasTime = true;
            node.Day = day;
            node.Mode = ModeFor(day);

            // a. the first time-setting step of the task itself
            for (int i = 0; i < task.Steps.Count; i++)
            {
                var step = task.Steps[i];
                if (step is Steps.ClockStep clock && clock.Mode == Steps.ClockStep.Kind.Jump)
                    return With(node, NodeTimeSource.Script, clock.Hour, $"clock jump (step {i + 1})");
                if (step is Steps.FreeTimeStep free)
                    return With(node, NodeTimeSource.Script, free.From, $"free_time from= (step {i + 1})");
            }

            // b. a clock gate in the when condition
            if (task.When != null && TryWhenGate(task.When.Source, out float gate))
                return With(node, NodeTimeSource.WhenGate, gate, "when hour >= " + gate.ToString("0.##", CultureInfo.InvariantCulture));

            // c. the table
            if (task.Id != null && BeatOf.TryGetValue(task.Id, out var beat))
                foreach (var row in Table)
                    if (row.Day == beat.Day && row.Beat == beat.Beat)
                        return With(node, NodeTimeSource.Table, row.Hour, $"table: day {row.Day} {row.Beat}");

            // d. in no row: the start of the previous node of the file
            if (library != null)
            {
                StoryTask previous = null;
                foreach (var t in library.Tasks)
                {
                    if (t == task) break;
                    if (t.Priority == TaskPriority.Story && t.File == task.File) previous = t;
                }
                if (previous != null)
                {
                    var prev = Resolve(library, previous);
                    if (prev.HasTime) return With(node, NodeTimeSource.Inherited, prev.Hour, "start of '" + previous.Id + "'");
                }
            }
            node.Hour = Table[0].Hour;
            node.Source = NodeTimeSource.Table;
            node.Detail = "table: first row (nothing else known)";
            return node;
        }

        /// <summary>The lowest "hour &gt;= H" / "hour &gt; H" in a condition (an upper bound like hour &lt; 10 is not a start).</summary>
        public static bool TryWhenGate(string condition, out float hour)
        {
            hour = 0f;
            if (string.IsNullOrEmpty(condition)) return false;
            bool found = false;
            foreach (Match m in HourGate.Matches(condition))
            {
                if (!float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float h)) continue;
                if (!found || h < hour) hour = h;
                found = true;
            }
            return found;
        }

        /// <summary>Hours since 06:00 (so 00:10 after midnight sorts after 23:30 inside one story day).</summary>
        public static float DayOrder(float hour) => (((hour - 6f) % 24f) + 24f) % 24f;

        static NodeStart With(NodeStart node, NodeTimeSource source, float hour, string detail)
        {
            node.Source = source;
            node.Hour = ((hour % 24f) + 24f) % 24f;
            node.Detail = detail;
            return node;
        }
    }
}
