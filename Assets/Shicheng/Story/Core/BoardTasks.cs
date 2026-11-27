using System;
using System.Collections.Generic;
using System.Text;

namespace FarmSide.Story
{
    /// <summary>
    /// I-C: one line of the fixed Day 1-2 task board: a counted (or single) optional chore, completed by teammate signals.
    /// </summary>
    public sealed class BoardTaskDef
    {
        public readonly string Id;
        public readonly string Label;
        /// <summary>Counting signal pattern (SignalPattern: '*' wildcard, '|' alternatives); every match counts once.</summary>
        public readonly string Pattern;
        /// <summary>Panel button signal (a concrete signal that matches <see cref="Pattern"/>).</summary>
        public readonly string PanelSignal;
        /// <summary>How many matching signals complete it (1 = a plain line without a counter).</summary>
        public readonly int Target;
        /// <summary>First story day on which the line is on the board.</summary>
        public readonly int FirstDay;

        public BoardTaskDef(string id, string label, string pattern, string panelSignal, int target, int firstDay)
        {
            Id = id;
            Label = label;
            Pattern = pattern;
            PanelSignal = panelSignal;
            Target = Math.Max(1, target);
            FirstDay = Math.Max(1, firstDay);
        }
    }

    /// <summary>I-C: the fixed list of Day 1-2 (Day 3+ uses the commission pool). Signals are the teammates' real ones; wood / stone are requested from Zijian.</summary>
    public static class BoardTaskCatalog
    {
        public const int LastFixedDay = 2;
        /// <summary>Concrete reward signal (rewards.csv row board_done:*) fed to the reward table when a line is done.</summary>
        public const string RewardPrefix = "board_done:";

        // K-B: THE one place for task names (board text, panel tooltips). Labels without a counter are plain lines;
        // for Target > 1 the board appends " (n/Target)". Keep them long and concrete (the player reads them on the board).
        public static readonly BoardTaskDef[] All =
        {
            // Zijian: not sent yet (FarmCare.CollectWood / CollectStone raise nothing); see Handoff_Zijian "木头与石头"
            new BoardTaskDef("wood", "Collect the wood", "collected:wood", "collected:wood", 5, 1),
            new BoardTaskDef("stone", "Mine the rocks", "mined:stone", "mined:stone", 3, 1),
            // K-B: once, not 3 waterings. Yunfan Plant.cs (taskId water_houseplant) raises it once per day, TaskTracker resets it on the day update.
            new BoardTaskDef("water", "Water the plant in the living room", "task_done:water_houseplant", "task_done:water_houseplant", 1, 1),
            // Zijian FarmAnimalCare.cs:35: once per cow per day
            new BoardTaskDef("milk", "Milk the cows", "milked:cow", "milked:cow", 2, 2),
            // Yunfan TaskTracker: one task_done:sweep_dust when all three dust piles are gone (resets on day_tick)
            new BoardTaskDef("sweep", "Sweep up the dust in the house", "task_done:sweep_dust", "task_done:sweep_dust", 1, 2),
        };
    }

    public sealed class BoardTaskEntry
    {
        public BoardTaskDef Def;
        public int Count;
        public bool Done;
    }

    /// <summary>
    /// I-C: the Day 1-2 board in fixed-list mode. <see cref="Reset"/>(day) rebuilds the lines of that day with zeroed counts
    /// (also what 08:00 does: done lines are cleared and counting starts again); <see cref="Off"/> leaves the mode (Day 3+).
    /// </summary>
    public sealed class FixedTaskBoard
    {
        readonly List<BoardTaskEntry> entries = new List<BoardTaskEntry>();

        /// <summary>0 = off (commission mode).</summary>
        public int Day { get; private set; }
        public bool Active => Day > 0;
        public IReadOnlyList<BoardTaskEntry> Entries => entries;

        public void Reset(int day)
        {
            entries.Clear();
            Day = Math.Max(1, day);
            foreach (var def in BoardTaskCatalog.All)
                if (def.FirstDay <= Day) entries.Add(new BoardTaskEntry { Def = def });
        }

        /// <summary>
        /// Overnight day refresh: remove tasks completed on the previous day, keep unfinished tasks with their counts intact,
        /// and add any newly unlocked tasks for <paramref name="day"/>.
        /// </summary>
        public int RefreshDay(int day)
        {
            int targetDay = Math.Max(1, day);
            int prevDay = Day;
            int removed = entries.RemoveAll(e => e.Done);
            Day = targetDay;
            foreach (var def in BoardTaskCatalog.All)
            {
                if (def.FirstDay > targetDay) continue;
                bool unlockedToday = prevDay <= 0 ? def.FirstDay <= targetDay : def.FirstDay > prevDay;
                if (unlockedToday && !entries.Exists(e => e.Def.Id == def.Id))
                    entries.Add(new BoardTaskEntry { Def = def });
            }
            return removed;
        }

        public void Restore(int day, IEnumerable<(string Id, int Count, bool Done)> saved)
        {
            entries.Clear();
            Day = Math.Max(0, day);
            if (saved == null) return;
            foreach (var item in saved)
            {
                BoardTaskDef match = null;
                foreach (var def in BoardTaskCatalog.All)
                    if (def.Id == item.Id) { match = def; break; }
                if (match == null) continue;
                entries.Add(new BoardTaskEntry
                {
                    Def = match,
                    Count = Math.Max(0, item.Count),
                    Done = item.Done,
                });
            }
        }

        public void Off()
        {
            entries.Clear();
            Day = 0;
        }

        /// <summary>A signal came in: every unfinished line it matches counts once. Lines that just reached their target are appended to <paramref name="completed"/>. Returns true when anything changed.</summary>
        public bool OnSignal(string signal, List<BoardTaskEntry> completed)
        {
            if (!Active || string.IsNullOrEmpty(signal)) return false;
            bool changed = false;
            foreach (var e in entries)
            {
                if (e.Done || !SignalPattern.Match(e.Def.Pattern, signal)) continue;
                e.Count++;
                changed = true;
                if (e.Count >= e.Def.Target) { e.Done = true; completed?.Add(e); }
            }
            return changed;
        }
    }

    /// <summary>I-C: the board text of the fixed list ("Collect the wood (2/5)"); done lines get the green check + strikethrough like the commission lines.</summary>
    public static class BoardTaskText
    {
        public static string Line(BoardTaskEntry e) => e.Def.Target > 1 ? $"{e.Def.Label} ({Math.Min(e.Count, e.Def.Target)}/{e.Def.Target})" : e.Def.Label;

        public static string Format(IReadOnlyList<BoardTaskEntry> entries)
        {
            var sb = new StringBuilder("<b>Tasks</b>");
            if (entries == null || entries.Count == 0) return sb.Append("\n<color=#8A8A8A>(nothing yet)</color>").ToString();
            foreach (var e in entries)
            {
                sb.Append('\n');
                if (e.Done) sb.Append("<color=#4CC95C>").Append(CommissionBoardText.Check).Append("</color> <s><color=#7FA886>").Append(Line(e)).Append("</color></s>");
                else sb.Append("- ").Append(Line(e));
            }
            return sb.ToString();
        }
    }
}
