using System;
using System.Collections.Generic;
using System.Globalization;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    /// <summary>One row of schedule.csv: start_hour,end_hour,activity,point_or_route,loop[,weight].</summary>
    public sealed class ScheduleEntry
    {
        public float Start;
        public float End;
        public string Activity;
        /// <summary>NPCPoint id, or "route:&lt;id&gt;".</summary>
        public string Target;
        public bool Loop;
        /// <summary>Optional column "weight" (StoryMasterOutline section 8). Default 1. Reserved for the P1 weighted picker.</summary>
        public float Weight = 1f;
        public string File;
        public int Line;

        public string Key => $"sched:{Line}:{Activity}";
        public bool IsRoute => Target != null && Target.StartsWith(RouteTable.Prefix, StringComparison.Ordinal);
        public string RouteId => IsRoute ? Target.Substring(RouteTable.Prefix.Length) : null;

        /// <summary>Hour in [Start, End), wrapping past midnight when Start &gt; End (22 -&gt; 6). Start == End = all day.</summary>
        public bool Contains(float hour)
        {
            if (Start < End) return hour >= Start && hour < End;
            if (Start > End) return hour >= Start || hour < End;
            return true;
        }

        /// <summary>Game hours left in this slot at the given hour.</summary>
        public float HoursLeft(float hour) => ((End - hour) % 24f + 24f) % 24f;

        public override string ToString() => $"{Start:0.##}-{End:0.##} {Activity} @ {Target}{(Loop ? " (loop)" : "")}";
    }

    public sealed class Schedule
    {
        public readonly List<ScheduleEntry> Entries = new List<ScheduleEntry>();

        /// <summary>First entry (file order) whose slot contains hour; null if none.</summary>
        public ScheduleEntry Find(float hour)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            foreach (var e in Entries) if (e.Contains(hour)) return e;
            return null;
        }

        /// <summary>The next slot start after hour (wrapping). Returns hour itself when there is none.</summary>
        public float NextBoundary(float hour)
        {
            float best = float.PositiveInfinity, result = hour;
            foreach (var e in Entries)
            {
                float delta = ((e.Start - hour) % 24f + 24f) % 24f;
                if (delta < 1e-3f) delta += 24f;
                if (delta < best) { best = delta; result = e.Start; }
            }
            return result;
        }

        public static Schedule Parse(string csv, string file, List<StoryError> errors)
        {
            var schedule = new Schedule();
            foreach (var row in RoutineCsv.Rows(csv, file, errors, "start_hour", "end_hour", "activity", "point_or_route", "loop", "weight?"))
            {
                if (!RoutineCsv.Hour(row, 0, out float start, errors) | !RoutineCsv.Hour(row, 1, out float end, errors)) continue;
                string activity = row.Get(2);
                if (activity.Length == 0) { errors?.Add(row.Error("activity is empty")); continue; }
                float weight = 1f;
                if (row.Get(5).Length > 0 && (!RoutineCsv.TryFloat(row.Get(5), out weight) || weight < 0f))
                {
                    errors?.Add(row.Error($"bad weight '{row.Get(5)}' (a number >= 0)"));
                    weight = 1f;
                }
                schedule.Entries.Add(new ScheduleEntry
                {
                    Start = start,
                    End = end,
                    Activity = activity,
                    Target = row.Get(3),
                    Loop = RoutineCsv.Bool(row.Get(4)),
                    Weight = weight,
                    File = file,
                    Line = row.Line,
                });
            }
            return schedule;
        }
    }

    public sealed class RouteTable
    {
        public const string Prefix = "route:";

        public struct Stop
        {
            public string Point;
            public float Dwell;
            public int Order;
            public int Line;
        }

        public readonly Dictionary<string, List<Stop>> Routes = new Dictionary<string, List<Stop>>(StringComparer.Ordinal);

        public bool TryGet(string id, out List<Stop> stops) => Routes.TryGetValue(id ?? "", out stops);

        public static RouteTable Parse(string csv, string file, List<StoryError> errors)
        {
            var table = new RouteTable();
            foreach (var row in RoutineCsv.Rows(csv, file, errors, "route_id", "order", "point_id", "dwell_seconds"))
            {
                string id = row.Get(0), point = row.Get(2);
                if (id.Length == 0 || point.Length == 0) { errors?.Add(row.Error("route_id and point_id are required")); continue; }
                if (!int.TryParse(row.Get(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int order))
                {
                    errors?.Add(row.Error($"bad order '{row.Get(1)}'"));
                    continue;
                }
                float dwell = 0f;
                if (row.Get(3).Length > 0 && !RoutineCsv.TryFloat(row.Get(3), out dwell)) { errors?.Add(row.Error($"bad dwell_seconds '{row.Get(3)}'")); continue; }
                if (!table.Routes.TryGetValue(id, out var list)) table.Routes[id] = list = new List<Stop>();
                list.Add(new Stop { Point = point, Dwell = Math.Max(0f, dwell), Order = order, Line = row.Line });
            }
            foreach (var list in table.Routes.Values) list.Sort((a, b) => a.Order.CompareTo(b.Order));
            return table;
        }
    }

    /// <summary>
    /// One row of activities.csv: activity,label,anim_tag,energy_rate,hunger_effect and (P1, StoryMasterOutline section 8,
    /// all optional) window,weight,game_minutes,energy_per_game_hour,point.
    /// </summary>
    public sealed class ActivityDef
    {
        public string Name;
        /// <summary>Overhead label (English, subtitle font), e.g. "Cooking…".</summary>
        public string Label;
        /// <summary>Animator trigger / state to play if the controller has it.</summary>
        public string AnimTag;
        /// <summary>Legacy (P2): energy per real second. P1 uses <see cref="EnergyPerHour"/>; this is its fallback (x 60).</summary>
        public float EnergyRate;
        /// <summary>hunger_effect "reset": hunger becomes 0 when the activity starts.</summary>
        public bool HungerReset;
        /// <summary>hunger_effect as a number: extra hunger per second while doing it.</summary>
        public float HungerRate;
        /// <summary>P1: energy_per_game_hour column (NaN = derive from energy_rate x 60).</summary>
        public float EnergyPerHourColumn = float.NaN;
        /// <summary>P1: hours she may pick it at random (window "07-18", wraps past midnight). False = need-driven / never picked.</summary>
        public bool HasWindow;
        public float WindowFrom, WindowTo;
        /// <summary>P1: window "21-01 clear" needs a clear sky.</summary>
        public bool NeedsClearSky;
        /// <summary>P1: random-pick weight (0 = need-driven or not picked: "need" or empty).</summary>
        public float Weight;
        /// <summary>P1: duration in game minutes (NaN = until something else ends it, e.g. "until awake").</summary>
        public float GameMinutes = float.NaN;
        /// <summary>P1: NPCPoint where she does it (empty = where she stands).</summary>
        public string Point = "";
        public int Line;

        /// <summary>P1: energy per game hour while doing it.</summary>
        public float EnergyPerHour => float.IsNaN(EnergyPerHourColumn) ? EnergyRate * 60f : EnergyPerHourColumn;

        /// <summary>P1: inside its window at this hour (the clear-sky check is the planner's).</summary>
        public bool InWindow(float hour) => HasWindow && NpcStatsSettings.InWindow(hour, WindowFrom, WindowTo);
    }

    public sealed class ActivityTable
    {
        public readonly Dictionary<string, ActivityDef> ByName = new Dictionary<string, ActivityDef>(StringComparer.Ordinal);
        /// <summary>P1: activities in file order (the weighted picker walks them in this order).</summary>
        public readonly List<ActivityDef> Ordered = new List<ActivityDef>();

        public bool TryGet(string name, out ActivityDef def) => ByName.TryGetValue(name ?? "", out def);

        public static ActivityTable Parse(string csv, string file, List<StoryError> errors)
        {
            var table = new ActivityTable();
            foreach (var row in RoutineCsv.Rows(csv, file, errors, "activity", "label", "anim_tag", "energy_rate", "hunger_effect",
                         "window?", "weight?", "game_minutes?", "energy_per_game_hour?", "point?"))
            {
                string name = row.Get(0);
                if (name.Length == 0) { errors?.Add(row.Error("activity is empty")); continue; }
                var def = new ActivityDef { Name = name, Label = row.Get(1), AnimTag = row.Get(2), Line = row.Line, Point = row.Get(9) };
                if (def.Label.Length == 0) def.Label = name;
                if (row.Get(3).Length > 0 && !RoutineCsv.TryFloat(row.Get(3), out def.EnergyRate))
                    errors?.Add(row.Error($"bad energy_rate '{row.Get(3)}'"));
                string hunger = row.Get(4);
                if (hunger == "reset") def.HungerReset = true;
                else if (hunger.Length > 0 && !RoutineCsv.TryFloat(hunger, out def.HungerRate))
                    errors?.Add(row.Error($"hunger_effect must be 'reset' or a number (got '{hunger}')"));
                ParseWindow(row, def, errors);
                string weight = row.Get(6);
                if (weight.Length > 0 && weight != "need" && (!RoutineCsv.TryFloat(weight, out def.Weight) || def.Weight < 0f))
                {
                    errors?.Add(row.Error($"bad weight '{weight}' (a number >= 0, need or empty)"));
                    def.Weight = 0f;
                }
                string minutes = row.Get(7);
                if (minutes.Length > 0 && RoutineCsv.TryFloat(minutes, out float m))
                {
                    if (m > 0f) def.GameMinutes = m;
                    else errors?.Add(row.Error($"game_minutes must be > 0 (got '{minutes}')"));
                }
                string perHour = row.Get(8);
                if (perHour.Length > 0 && !RoutineCsv.TryFloat(perHour, out def.EnergyPerHourColumn))
                {
                    errors?.Add(row.Error($"bad energy_per_game_hour '{perHour}'"));
                    def.EnergyPerHourColumn = float.NaN;
                }
                if (table.ByName.ContainsKey(name)) errors?.Add(row.Error($"duplicate activity '{name}'"));
                else
                {
                    table.ByName.Add(name, def);
                    table.Ordered.Add(def);
                }
            }
            return table;
        }

        /// <summary>"07-18" or "21-01 clear"; anything else ("need", "after cook", empty) = no window.</summary>
        static void ParseWindow(RoutineCsv.Row row, ActivityDef def, List<StoryError> errors)
        {
            string w = row.Get(5);
            if (w.Length == 0) return;
            string[] words = w.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int dash = words[0].IndexOf('-');
            if (dash <= 0)
            {
                if (char.IsDigit(words[0][0])) errors?.Add(row.Error($"bad window '{w}' (e.g. 07-18 or 21-01 clear)"));
                return;
            }
            if (!RoutineCsv.TryFloat(words[0].Substring(0, dash), out float from) || !RoutineCsv.TryFloat(words[0].Substring(dash + 1), out float to) ||
                from < 0f || from > 24f || to < 0f || to > 24f)
            {
                errors?.Add(row.Error($"bad window '{w}' (e.g. 07-18 or 21-01 clear)"));
                return;
            }
            def.HasWindow = true;
            def.WindowFrom = from % 24f;
            def.WindowTo = to % 24f;
            for (int i = 1; i < words.Length; i++)
            {
                if (string.Equals(words[i], "clear", StringComparison.OrdinalIgnoreCase)) def.NeedsClearSky = true;
                else errors?.Add(row.Error($"unknown window option '{words[i]}' (only: clear)", StorySeverity.Warning));
            }
        }
    }

    /// <summary>schedule.csv + routes.csv + activities.csv together, with validation.</summary>
    public sealed class RoutineData
    {
        public Schedule Schedule = new Schedule();
        public RouteTable Routes = new RouteTable();
        public ActivityTable Activities = new ActivityTable();

        /// <param name="pointIds">Known NPCPoint ids, or null to skip point checks.</param>
        public void Validate(ICollection<string> pointIds, List<StoryError> issues, string sleepPoint = null)
        {
            foreach (var e in Schedule.Entries)
            {
                if (!Activities.TryGet(e.Activity, out _))
                    issues.Add(new StoryError(e.File, e.Line, $"activity '{e.Activity}' is not in activities.csv"));
                if (e.IsRoute)
                {
                    if (!Routes.TryGet(e.RouteId, out var stops))
                        issues.Add(new StoryError(e.File, e.Line, $"unknown route '{e.RouteId}' (not in routes.csv)"));
                    else if (pointIds != null)
                        foreach (var s in stops)
                            if (!pointIds.Contains(s.Point))
                                issues.Add(new StoryError(e.File, e.Line, $"route '{e.RouteId}' uses unknown NPCPoint '{s.Point}' (routes.csv:{s.Line})"));
                }
                else if (string.IsNullOrEmpty(e.Target))
                {
                    if (e.Activity != "sleep") issues.Add(new StoryError(e.File, e.Line, "point_or_route is empty (she does the activity where she stands)", StorySeverity.Warning));
                }
                else if (pointIds != null && !pointIds.Contains(e.Target))
                {
                    issues.Add(new StoryError(e.File, e.Line, $"unknown NPCPoint '{e.Target}'"));
                }
            }

            // Every half hour should be covered by some slot.
            if (Schedule.Entries.Count > 0)
                for (float h = 0f; h < 24f; h += 0.5f)
                    if (Schedule.Find(h) == null)
                    {
                        var first = Schedule.Entries[0];
                        issues.Add(new StoryError(first.File, 1, $"no schedule slot covers {h:0.#}h (she stands idle)", StorySeverity.Warning));
                        break;
                    }

            // P1: points of the daily activities (StoryMasterOutline section 8).
            if (pointIds != null)
                foreach (var a in Activities.Ordered)
                    if (!string.IsNullOrEmpty(a.Point) && !pointIds.Contains(a.Point))
                        issues.Add(new StoryError("activities.csv", a.Line, $"activity '{a.Name}' uses unknown NPCPoint '{a.Point}'", StorySeverity.Warning));

            if (pointIds != null && !string.IsNullOrEmpty(sleepPoint) && !pointIds.Contains(sleepPoint))
                issues.Add(new StoryError("NpcStatsConfig", 0, $"sleep point '{sleepPoint}' not found", StorySeverity.Warning));
        }
    }

    /// <summary>
    /// Picks the routine task for "now": inserted needs first (sleep when energy is low until rested, then cook + eat
    /// when hungry), otherwise the schedule slot of the current hour. Tasks are cached per key, so the same object
    /// comes back while nothing changes (the director compares references). After an interruption the director asks
    /// again, so she continues with what she should be doing now, never with a past slot.
    /// </summary>
    public sealed class RoutinePlanner
    {
        public const string SleepKey = "need:sleep";
        public const string FoodKey = "need:food";

        public readonly RoutineData Data;
        public readonly NpcStatsSettings Settings;

        public bool NeedSleep { get; private set; }
        public bool NeedFood { get; private set; }
        public ScheduleEntry CurrentEntry { get; private set; }
        public string CurrentActivity { get; private set; }
        /// <summary>"schedule", "energy low", "hungry" or "no slot".</summary>
        public string Reason { get; private set; } = "-";

        readonly Dictionary<string, StoryTask> cache = new Dictionary<string, StoryTask>(StringComparer.Ordinal);
        readonly Func<string, bool> canNavigate;

        public RoutinePlanner(RoutineData data, NpcStatsSettings settings, Func<string, bool> canNavigate = null)
        {
            Data = data ?? new RoutineData();
            Settings = settings ?? new NpcStatsSettings();
            this.canNavigate = canNavigate;
        }

        public StoryTask Choose(float hour, float energy, float hunger)
        {
            var s = Settings;
            if (NeedSleep && energy > s.wakeAbove)
            {
                NeedSleep = false;
                StoryLog.Info($"[Story] routine: rested (energy {energy:0}), back to the schedule.");
            }
            else if (!NeedSleep && energy < s.sleepBelow)
            {
                NeedSleep = true;
                StoryLog.Info($"[Story] routine: energy {energy:0} < {s.sleepBelow:0}, going to sleep.");
            }

            var entry = Data.Schedule.Find(hour);
            CurrentEntry = entry;

            if (NeedSleep && (entry == null || entry.Activity != "sleep"))
            {
                Reason = "energy low";
                CurrentActivity = "sleep";
                return Cached(SleepKey, () => BuildHold(SleepKey, "sleep", s.sleepPoint, "NpcStatsConfig", 0));
            }

            bool mealSlot = entry != null && (entry.Activity == "eat" || entry.Activity == "cook");
            if (!NeedFood && hunger > s.hungryAbove && !mealSlot)
            {
                NeedFood = true;
                StoryLog.Info($"[Story] routine: hunger {hunger:0} > {s.hungryAbove:0}, cooking and eating.");
            }
            if (NeedFood)
            {
                Reason = "hungry";
                CurrentActivity = "cook/eat";
                return Cached(FoodKey, BuildFood);
            }

            if (entry == null)
            {
                Reason = "no slot";
                CurrentActivity = null;
                return null;
            }
            Reason = "schedule";
            CurrentActivity = entry.Activity;
            return Cached(entry.Key, () => BuildEntry(entry));
        }

        /// <summary>The director reports finished routine tasks (ends the inserted meal).</summary>
        public void OnTaskFinished(StoryTask task)
        {
            if (task != null && task.Id == FoodKey) NeedFood = false;
        }

        StoryTask Cached(string key, Func<StoryTask> build)
        {
            if (!cache.TryGetValue(key, out var t)) cache[key] = t = build();
            return t;
        }

        // ------------------------------------------------------------------ builders

        static StoryTask NewTask(string id, string file, int line) =>
            new StoryTask { Id = id, File = file, Line = line, Priority = TaskPriority.Routine };

        static void Add(StoryTask t, Step step, string source)
        {
            step.File = t.File;
            step.Line = t.Line;
            step.Source = source;
            t.Steps.Add(step);
        }

        StoryTask BuildEntry(ScheduleEntry e)
        {
            var t = NewTask(e.Key, e.File, e.Line);
            if (e.IsRoute && Data.Routes.TryGet(e.RouteId, out var stops) && stops.Count > 0)
            {
                foreach (var stop in stops)
                {
                    if (!CanNavigate(stop.Point)) continue;
                    Add(t, new GotoStep { PointId = stop.Point }, $"goto {stop.Point}  [{e.Target}]");
                    float dwell = Math.Max(1f, stop.Dwell);   // never 0: a looping route must not spin within one frame
                    Add(t, new ActStep { Activity = e.Activity, Seconds = dwell }, $"act {e.Activity} {dwell:0.#}  [{e.Target}]");
                }
                if (e.Loop && t.Steps.Count > 0) Add(t, new JumpStep { Target = 0 }, "loop " + e.Target);
                else Add(t, new HoldActivityStep { Activity = e.Activity }, $"hold {e.Activity}");
                return t;
            }

            if (e.IsRoute) StoryLog.Warn($"[Story] {e.File}:{e.Line} route '{e.RouteId}' not found; doing '{e.Activity}' where she stands.");
            else AddDestination(t, e.Target);
            Add(t, new HoldActivityStep { Activity = e.Activity }, "hold " + e.Activity);
            return t;
        }

        StoryTask BuildHold(string key, string activity, string point, string file, int line)
        {
            var t = NewTask(key, file, line);
            AddDestination(t, point);
            Add(t, new HoldActivityStep { Activity = activity }, "hold " + activity);
            return t;
        }

        StoryTask BuildFood()
        {
            var s = Settings;
            var t = NewTask(FoodKey, "NpcStatsConfig", 0);
            AddDestination(t, s.cookPoint);
            Add(t, new ActStep { Activity = "cook", Seconds = s.cookSeconds }, $"act cook {s.cookSeconds:0}");
            AddDestination(t, s.eatPoint);
            Add(t, new ActStep { Activity = "eat", Seconds = s.eatSeconds }, $"act eat {s.eatSeconds:0}");
            return t;
        }

        bool CanNavigate(string id) => !string.IsNullOrEmpty(id) && (canNavigate?.Invoke(id) ?? true);

        void AddDestination(StoryTask task, string id)
        {
            if (CanNavigate(id)) Add(task, new GotoStep { PointId = id }, "goto " + id);
        }
    }

    /// <summary>Small CSV helpers for the routine tables (header-based columns, file:line errors).</summary>
    static class RoutineCsv
    {
        public sealed class Row
        {
            public string File;
            public int Line;
            public string[] Values;
            public string Get(int i) => i >= 0 && i < Values.Length ? Values[i] ?? "" : "";
            public StoryError Error(string message, StorySeverity severity = StorySeverity.Error) => new StoryError(File, Line, message, severity);
        }

        /// <summary>
        /// Rows with values in the order of the requested columns (looked up by header name, case-insensitive).
        /// A column name ending in '?' is optional: no error when the header lacks it (its values read as "").
        /// </summary>
        public static IEnumerable<Row> Rows(string csv, string file, List<StoryError> errors, params string[] columns)
        {
            var records = Csv.Parse(csv, out string error, out int errorLine);
            if (error != null) errors?.Add(new StoryError(file, errorLine, error));
            if (records.Count == 0) yield break;

            var index = new int[columns.Length];
            for (int c = 0; c < columns.Length; c++)
            {
                index[c] = -1;
                bool optional = columns[c].EndsWith("?", StringComparison.Ordinal);
                string column = optional ? columns[c].Substring(0, columns[c].Length - 1) : columns[c];
                for (int h = 0; h < records[0].Fields.Count; h++)
                    if (string.Equals(records[0].Fields[h].Trim(), column, StringComparison.OrdinalIgnoreCase)) index[c] = h;
                if (index[c] < 0 && !optional) errors?.Add(new StoryError(file, records[0].Line, $"missing column '{column}'"));
            }

            for (int r = 1; r < records.Count; r++)
            {
                var rec = records[r];
                string first = rec.Get(0).Trim();
                if (first.StartsWith("#", StringComparison.Ordinal)) continue;
                var values = new string[columns.Length];
                bool any = false;
                for (int c = 0; c < columns.Length; c++)
                {
                    values[c] = rec.Get(index[c]).Trim();
                    any |= values[c].Length > 0;
                }
                if (!any) continue;
                yield return new Row { File = file, Line = rec.Line, Values = values };
            }
        }

        public static bool TryFloat(string s, out float value) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        public static bool Hour(Row row, int column, out float hour, List<StoryError> errors)
        {
            if (TryFloat(row.Get(column), out hour) && hour >= 0f && hour <= 24f)
            {
                if (hour >= 24f) hour = 0f;
                return true;
            }
            errors?.Add(row.Error($"bad hour '{row.Get(column)}' (0-24)"));
            return false;
        }

        public static bool Bool(string s) =>
            s == "1" || string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(s, "yes", StringComparison.OrdinalIgnoreCase);
    }
}
