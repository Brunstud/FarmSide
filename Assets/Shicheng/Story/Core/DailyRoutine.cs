using System;
using System.Collections.Generic;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    /// <summary>
    /// S-D (pure logic): why she is or is not in her daily routine right now, as one stable line (NpcDirector logs it when it changes).
    /// Order = the order the director decides in: free mode, routine switch, provider, hold, story layer, chase, reaction, planner.
    /// Wait reasons are cut at their first '(' so a changing distance does not make a new line every frame.
    /// </summary>
    public static class RoutineGate
    {
        public static string Why(bool freeMode, bool enabled, bool hasProvider, bool parked, float holdLeft,
                                 string storyTask, string storyWait, string reactionTask, string reactionWait, bool chase,
                                 string dailyReason, string routineTask)
        {
            if (!freeMode) return "not free mode (Day 1-2: the story drives her)";
            if (!enabled) return "routine switched off (debug start / sandbox / panel 'Routine')";
            if (!hasProvider) return parked ? "routine parked: a routine task started by hand is running" : "no routine provider";
            if (holdLeft > 0f) return $"routine held for {holdLeft:0} s more (social session / Finale / debug)";
            if (storyTask != null) return $"story task '{storyTask}' holds her{Wait(storyWait)}";
            if (chase) return "a chase holds her";
            if (reactionTask != null) return $"reaction '{reactionTask}' holds her{Wait(reactionWait)}";
            if (routineTask != null) return $"routine: '{Strip(routineTask)}'";
            return dailyReason == "nothing available" ? "routine: nothing to do now (no activity window / point reachable)" : $"routine: idle ({dailyReason ?? "-"})";
        }

        static string Wait(string wait)
        {
            if (string.IsNullOrEmpty(wait)) return "";
            int cut = wait.IndexOf('(');
            return " (" + (cut > 0 ? wait.Substring(0, cut).TrimEnd() : wait) + ")";
        }

        /// <summary>daily:read#12 -&gt; daily:read (the serial changes with every pick).</summary>
        static string Strip(string id)
        {
            int hash = id.IndexOf('#');
            return hash > 0 ? id.Substring(0, hash) : id;
        }
    }

    /// <summary>
    /// P1 (StoryMasterOutline section 8): the free-mode daily routine. Needs first — sleep when the state model wants
    /// sleep (energy / bedtime rules, <see cref="NpcStateModel.WantsSleep"/>), cook + eat when hungry outside 22:00-05:00 —
    /// otherwise a weighted random pick among the activities of activities.csv whose window contains the hour (never the
    /// same one twice in a row unless it is the only one). Each pick is one task: [invitation] -&gt; goto point -&gt; act for
    /// its game minutes. The same task object is returned until it finishes (the director compares references).
    /// Used only in free mode (Day 3+, Farm Life, Sandbox, ending B); Day 1-2 belong to the story.
    /// </summary>
    public sealed class DailyPlanner
    {
        public const string SleepKey = "need:sleep";
        public const string FoodKey = "need:food";
        public const string TaskPrefix = "daily:";
        /// <summary>reactions.story task called before tea / stargaze when she invites the player.</summary>
        public const string InvitePrefix = "routine_invite_";

        public readonly RoutineData Data;
        public readonly NpcStatsSettings Settings;

        /// <summary>Game minutes per real second (converts activity durations). Null or &lt;= 0 = Settings.freeClockMinPerSec (D3-A).</summary>
        public Func<float> MinutesPerSecond;
        /// <summary>Clear sky for "clear" windows (stargaze). Null = always clear.</summary>
        public Func<bool> ClearSky;
        /// <summary>Library lookup for the invitation tasks. Null = no invitations.</summary>
        public Func<string, StoryTask> FindTask;

        public string CurrentActivity { get; private set; }
        /// <summary>"sleep", "hungry", "picked", "nothing available", "-".</summary>
        public string Reason { get; private set; } = "-";
        public string LastPicked { get; private set; }
        /// <summary>The current pick starts with an invitation.</summary>
        public bool Inviting { get; private set; }
        /// <summary>Candidates of the last pick ("tea x2, read x2").</summary>
        public string LastCandidates { get; private set; } = "";

        readonly Func<string, bool> canNavigate;
        readonly Random rng;
        StoryTask current;
        int serial;
        string lastNothing;

        public DailyPlanner(RoutineData data, NpcStatsSettings settings, Func<string, bool> canNavigate = null, int seed = 0)
        {
            Data = data ?? new RoutineData();
            Settings = settings ?? new NpcStatsSettings();
            this.canNavigate = canNavigate;
            rng = new Random(seed != 0 ? seed : Environment.TickCount);
        }

        public StoryTask Current => current;

        /// <summary>The routine task for now.</summary>
        public StoryTask Choose(float hour, bool wantsSleep, float hunger, float affection)
        {
            var s = Settings;
            if (wantsSleep)
            {
                if (current == null || current.Id != SleepKey)
                {
                    current = BuildSleep();
                    StoryLog.Info("[Story] daily: going to sleep.");
                }
                Reason = "sleep";
                CurrentActivity = "sleep";
                return current;
            }
            if (current != null && current.Id == SleepKey)
            {
                StoryLog.Info("[Story] daily: up.");
                current = null;
            }

            if (current != null) return current;   // keep doing it until it ends (the food task included)

            if (hunger > s.hungryAbove && s.CanCook(hour))
            {
                current = BuildFood();
                LastPicked = "cook";
                Inviting = false;
                Reason = "hungry";
                CurrentActivity = "cook/eat";
                StoryLog.Info($"[Story] daily: hunger {hunger:0} > {s.hungryAbove:0}, cooking and eating.");
                return current;
            }

            current = Pick(hour, affection);
            return current;
        }

        /// <summary>The director reports finished routine tasks: the next Choose picks again.</summary>
        public void OnTaskFinished(StoryTask task)
        {
            if (task != null && task == current) current = null;
        }

        /// <summary>Forget the current task (session change / reload).</summary>
        public void Reset() => current = null;

        // ------------------------------------------------------------------ picking

        /// <summary>Activities that may be picked at this hour (window, weight, clear sky, reachable point).</summary>
        public List<ActivityDef> Candidates(float hour)
        {
            var list = new List<ActivityDef>();
            foreach (var a in Data.Activities.Ordered)
            {
                if (a.Weight <= 0f || !a.InWindow(hour)) continue;
                if (a.NeedsClearSky && ClearSky != null && !ClearSky()) continue;
                if (!string.IsNullOrEmpty(a.Point) && !CanNavigate(a.Point)) continue;
                list.Add(a);
            }
            return list;
        }

        StoryTask Pick(float hour, float affection)
        {
            var all = Candidates(hour);
            var pool = all.FindAll(a => a.Name != LastPicked);
            if (pool.Count == 0) pool = all;   // the only thing she can do now: allow the repeat rather than idling
            LastCandidates = string.Join(", ", pool.ConvertAll(a => a.Name + " x" + a.Weight.ToString("0.##")));
            if (pool.Count == 0)
            {
                Reason = "nothing available";
                CurrentActivity = null;
                Inviting = false;
                string key = ((int)hour).ToString();
                if (lastNothing != key)
                {
                    lastNothing = key;
                    StoryLog.Info($"[Story] daily: nothing to do at {StoryClock.Format(hour)}; she waits.");
                }
                return null;
            }
            lastNothing = null;

            float total = 0f;
            foreach (var a in pool) total += a.Weight;
            double roll = rng.NextDouble() * total;
            var chosen = pool[pool.Count - 1];
            foreach (var a in pool)
            {
                roll -= a.Weight;
                if (roll < 0) { chosen = a; break; }
            }

            LastPicked = chosen.Name;
            Reason = "picked";
            CurrentActivity = chosen.Name;
            Inviting = ShouldInvite(chosen.Name, affection);
            StoryLog.Info($"[Story] daily: {chosen.Name} at {StoryClock.Format(hour)} (from {LastCandidates}){(Inviting ? ", inviting the player first" : "")}.");
            return BuildActivity(chosen, Inviting);
        }

        bool ShouldInvite(string activity, float affection)
        {
            var s = Settings;
            if (FindTask == null || affection < s.inviteAbove || s.inviteActivities == null) return false;
            if (Array.IndexOf(s.inviteActivities, activity) < 0) return false;
            if (FindTask(InvitePrefix + activity) == null) return false;
            return rng.NextDouble() < s.inviteChance;
        }

        // ------------------------------------------------------------------ builders

        float Seconds(float gameMinutes)
        {
            float mps = MinutesPerSecond != null ? MinutesPerSecond() : 0f;
            if (!(mps > 0f)) mps = Settings.freeClockMinPerSec > 0f ? Settings.freeClockMinPerSec : StoryClock.DefaultFlowMinutesPerSecond;
            return Math.Max(1f, gameMinutes / mps);
        }

        float MinutesOf(string activity, float fallback) =>
            Data.Activities.TryGet(activity, out var def) && !float.IsNaN(def.GameMinutes) ? def.GameMinutes : fallback;

        StoryTask NewTask(string id) =>
            new StoryTask { Id = id, File = "activities.csv", Line = 0, Priority = TaskPriority.Routine };

        static void Add(StoryTask t, Step step, string source)
        {
            step.File = t.File;
            step.Line = t.Line;
            step.Source = source;
            t.Steps.Add(step);
        }

        bool CanNavigate(string id) => !string.IsNullOrEmpty(id) && (canNavigate?.Invoke(id) ?? true);

        void AddDestination(StoryTask task, string id)
        {
            if (CanNavigate(id)) Add(task, new GotoStep { PointId = id }, "goto " + id);
        }

        StoryTask BuildSleep()
        {
            var t = NewTask(SleepKey);
            AddDestination(t, Settings.sleepPoint);
            Add(t, new HoldActivityStep { Activity = "sleep" }, "hold sleep");
            return t;
        }

        StoryTask BuildFood()
        {
            var s = Settings;
            var t = NewTask(FoodKey);
            AddDestination(t, s.cookPoint);
            float cook = Seconds(MinutesOf("cook", 20f));
            Add(t, new ActStep { Activity = "cook", Seconds = cook }, $"act cook {cook:0}");
            AddDestination(t, s.eatPoint);
            float eat = Seconds(MinutesOf("eat", 15f));
            Add(t, new ActStep { Activity = "eat", Seconds = eat }, $"act eat {eat:0}");
            return t;
        }

        StoryTask BuildActivity(ActivityDef a, bool invite)
        {
            var t = NewTask(TaskPrefix + a.Name + "#" + (++serial));
            t.Line = a.Line;
            if (invite) Add(t, new CallStep { TaskId = InvitePrefix + a.Name }, "call " + InvitePrefix + a.Name);
            if (!string.IsNullOrEmpty(a.Point)) AddDestination(t, a.Point);
            float seconds = Seconds(float.IsNaN(a.GameMinutes) ? 30f : a.GameMinutes);
            Add(t, new ActStep { Activity = a.Name, Seconds = seconds }, $"act {a.Name} {seconds:0}");
            return t;
        }
    }
}
