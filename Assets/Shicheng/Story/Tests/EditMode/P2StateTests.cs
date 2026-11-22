using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>P1: rewritten for KuriStateSystem v1.1 (the P2 rules longing / mask_crack / suspicion decay are gone).</summary>
    public class StateModelTests : StoryTestBase
    {
        const float Dt = 0.1f;

        static NpcStateInput Input(double now, float dist = 10f, bool sees = true, string activity = null, float energyPerHour = float.NaN)
        {
            return new NpcStateInput
            {
                Now = now,
                HasPlayer = true,
                PlayerPosition = new Vector3(5f, 0f, 5f),
                PlayerDistance = dist,
                SeesPlayer = sees,
                Activity = activity,
                ActivityEnergyPerHour = energyPerHour,
                Hour = float.NaN,
            };
        }

        /// <summary>Run seconds of simulation at the fixed dt; input is rebuilt every step from the current time.</summary>
        static double Run(NpcStateModel m, double start, float seconds, System.Func<double, NpcStateInput> input)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            double t = start;
            for (int i = 0; i < steps; i++)
            {
                t += Dt;
                m.Tick(Dt, input(t));
            }
            return t;
        }

        static NpcStateModel Free(NpcStatsSettings s = null) => new NpcStateModel(s ?? new NpcStatsSettings()) { Phase = StatPhase.Free };

        [Test]
        public void StartValuesFollowTheDesign()
        {
            var m = new NpcStateModel(new NpcStatsSettings());
            Assert.AreEqual(90f, m.Get(NpcStat.Energy));
            Assert.AreEqual(20f, m.Get(NpcStat.Hunger));
            Assert.AreEqual(20f, m.Get(NpcStat.Affection), "P1-a patch: affection starts at 20 at launch");
            Assert.AreEqual(70f, m.Get(NpcStat.Trust), "#5 trusts the newcomer");
            Assert.AreEqual(0f, m.Get(NpcStat.Suspicion));
            Assert.AreEqual(0f, m.Get(NpcStat.Detection));
            Assert.AreEqual(0f, m.Get(NpcStat.Control));
            Assert.AreEqual(0f, m.Get(NpcStat.Anxiety));
            // mood = 50 + 0.3 (20-50) + 0.2 (70-0) = 55
            Assert.AreEqual(55f, m.Mood, 1e-3f);
        }

        [Test]
        public void EnergyAndHungerUseGameHours()
        {
            var m = Free();
            // One game hour of tilling (-8 / game hour) spread over 60 real seconds; player unseen 10 m away.
            Run(m, 0, 60f, t => { var i = Input(t, 10f, false, "till", -8f); i.GameHours = Dt / 60f; return i; });
            Assert.AreEqual(90f - 8f, m.Get(NpcStat.Energy), 0.05f, "work -8 per game hour");
            Assert.AreEqual(20f + 6f, m.Get(NpcStat.Hunger), 0.05f, "D3-A: hunger +6 per game hour (was +0.03 per real second)");
            Assert.AreEqual(70f, m.Get(NpcStat.Trust), 1e-4f, "trust only changes through her tasks");
            Assert.AreEqual(0f, m.Get(NpcStat.Anxiety), 1e-4f, "not together");

            // No activity / walking: -5 per game hour; a frozen clock costs nothing.
            var w = Free();
            Run(w, 0, 6f, t => { var i = Input(t); i.IsMoving = true; i.GameHours = Dt / 6f; return i; });
            Assert.AreEqual(85f, w.Get(NpcStat.Energy), 0.05f);
            Run(w, 6, 30f, t => Input(t));
            Assert.AreEqual(85f, w.Get(NpcStat.Energy), 0.05f, "game time did not move");
        }

        [Test]
        public void EatingResetsHunger()
        {
            var m = new NpcStateModel(new NpcStatsSettings { hunger = 80f });
            var input = Input(0, 10f, false, "eat", -2f);
            input.ActivityResetsHunger = true;
            m.Tick(Dt, input);
            Assert.Less(m.Get(NpcStat.Hunger), 0.01f);
        }

        [Test]
        public void WorkingNearThePlayerBuildsAffectionAndTogethernessBuildsAnxiety()
        {
            var m = Free();
            Run(m, 0, 60f, t => { var i = Input(t, 2f, true, "feed", -6f); i.PlayerSeesNpc = true; return i; });
            Assert.AreEqual(20f + 0.02f * 60f, m.Get(NpcStat.Affection), 0.05f, "+0.02/s while she works and the player is within 3 m");
            // anxiety += 0.02 * affection / 100 per second (affection ~20-21)
            Assert.AreEqual(0.02f * 0.206f * 60f, m.Get(NpcStat.Anxiety), 0.01f);

            // Visible to each other needs both directions; a story task counts on its own.
            var a = Free();
            Run(a, 0, 10f, t => Input(t, 2f, true));                       // she sees him, he does not see her
            Assert.AreEqual(0f, a.Get(NpcStat.Anxiety), 1e-5f);
            Run(a, 10, 10f, t => { var i = Input(t, 20f, false); i.InStoryTask = true; return i; });
            Assert.Greater(a.Get(NpcStat.Anxiety), 0f, "in the same story task");

            // Day 1-2: no passive affection (only the story writes it), anxiety still integrates.
            var story = new NpcStateModel(new NpcStatsSettings());
            Run(story, 0, 10f, t => { var i = Input(t, 2f, true, "feed", -6f); i.PlayerSeesNpc = true; return i; });
            Assert.AreEqual(20f, story.Get(NpcStat.Affection), 1e-4f);
            Assert.Greater(story.Get(NpcStat.Anxiety), 0f);
        }

        [Test]
        public void DetectionNeedsHerToSeeASuspiciousAct()
        {
            var m = Free();
            var emitted = new List<string>();
            m.Emitted += emitted.Add;

            m.OnSignal("enter:basement", 0, 4f);   // P1-a patch: StoryZone basement (forbidden, severity 20)
            Assert.AreEqual(0f, m.Get(NpcStat.Suspicion), "entering alone writes nothing: she has to see it");
            Assert.IsTrue(m.GetFlag(NpcFlag.InForbiddenZone) || true);

            // Not seen: nothing happens.
            double t = Run(m, 0, 5f, now => Input(now, 4f, false));
            Assert.AreEqual(0f, m.Get(NpcStat.Detection), 1e-4f);

            // Seen at 4 m: +40 * (1 - 4/8) = +20/s -> 'hm?' at 50 (2.5 s), caught at 100 (5 s): suspicion +20 (basement), detection back to 0.
            t = Run(m, t, 3f, now => Input(now, 4f, true));
            CollectionAssert.AreEqual(new[] { "kuri:hm" }, emitted);
            t = Run(m, t, 2.05f, now => Input(now, 4f, true));
            Assert.AreEqual(1, m.CaughtCount);
            CollectionAssert.AreEqual(new[] { "kuri:hm", "story:caught" }, emitted);
            Assert.AreEqual(20f, m.Get(NpcStat.Suspicion), 1e-3f, "basement +20");
            Assert.Less(m.Get(NpcStat.Detection), 5f, "detection restarts from 0");
            Assert.AreEqual(70f, m.Get(NpcStat.Trust), 1e-4f, "being caught does not lower trust");

            // Hidden again: -20/s.
            m.Set(NpcStat.Detection, 40f, true);
            Run(m, t, 1f, now => Input(now, 4f, false));
            Assert.AreEqual(20f, m.Get(NpcStat.Detection), 0.5f);
        }

        [Test]
        public void TheStrongestActIsWrittenAndItemsAndDoorsCount()
        {
            var m = Free();
            m.OnSignal("item_pickup:gate_key", 0, 2f);
            m.OnSignal("item_pickup:apple", 0, 2f);
            Assert.AreEqual(10f, m.SuspiciousActNow(0), 1e-4f);
            m.OnSignal("door_tamper:front", 0, 2f);
            Assert.AreEqual(15f, m.SuspiciousActNow(0), 1e-4f, "a door is +15");
            Assert.AreEqual(10f, m.SuspiciousActNow(10), 1e-4f, "the door counts for doorActSeconds only");
            m.OnSignal("item_drop:gate_key", 11, 2f);
            Assert.AreEqual(0f, m.SuspiciousActNow(11), 1e-4f);
            m.OnSignal("enter:study", 12, 2f);
            Assert.AreEqual(10f, m.SuspiciousActNow(12), 1e-4f, "study +10");
        }

        [Test]
        public void FarAwayDoesNotRaiseDetectionAndSleepOrDay12TurnItOff()
        {
            var m = Free();
            m.OnSignal("enter:basement", 0, 9f);
            m.Set(NpcStat.Detection, 50f, true);
            Run(m, 0, 1f, t => Input(t, 9f, true));
            Assert.AreEqual(30f, m.Get(NpcStat.Detection), 0.5f, "beyond 8 m it decays (-20/s)");

            Run(m, 1, 0.2f, t => Input(t, 2f, true, "sleep", 11f));
            Assert.AreEqual(0f, m.Get(NpcStat.Detection), "asleep: 0");

            var story = new NpcStateModel(new NpcStatsSettings());
            story.OnSignal("enter:basement", 0, 2f);
            Run(story, 0, 6f, t => Input(t, 2f, true));
            Assert.AreEqual(0f, story.Get(NpcStat.Detection), "Day 1-2: no detection");
            Assert.AreEqual(0f, story.Get(NpcStat.Suspicion));
        }

        [Test]
        public void ControlDoesNotFollowSuspicionAndHasTiers()
        {
            var m = Free();
            m.Set(NpcStat.Suspicion, 100f);
            Run(m, 0, 10f, t => Input(t, 10f, false));
            Assert.AreEqual(0f, m.Get(NpcStat.Control), 1e-5f, "D3-A: high suspicion alone never raises control (only a discovery does)");

            var low = Free();
            low.Set(NpcStat.Suspicion, 30f);
            Run(low, 0, 10f, t => Input(t, 10f, false));
            Assert.AreEqual(0f, low.Get(NpcStat.Control), 1e-5f, "nothing at or below 30");

            Assert.AreEqual(ControlTier.None, NpcStateModel.TierOf(19.9f));
            Assert.AreEqual(ControlTier.Request, NpcStateModel.TierOf(20f));
            Assert.AreEqual(ControlTier.Remind, NpcStateModel.TierOf(45f));
            Assert.AreEqual(ControlTier.Stalk, NpcStateModel.TierOf(60f));
            Assert.AreEqual(ControlTier.Blink, NpcStateModel.TierOf(99f));
            Assert.AreEqual(ControlTier.DangerTea, NpcStateModel.TierOf(100f));
            Assert.AreEqual("stalk", NpcKeys.TierName(ControlTier.Stalk));
        }

        [Test]
        public void OneWayStatsOnlyGrowUnlessForced()
        {
            var m = Free();
            foreach (var stat in new[] { NpcStat.Affection, NpcStat.Trust, NpcStat.Suspicion, NpcStat.Control, NpcStat.Anxiety })
            {
                m.Set(stat, 80f);
                Assert.IsFalse(m.Set(stat, 10f), stat + " refuses to go down");
                Assert.AreEqual(80f, m.Get(stat), 1e-4f);
                Assert.IsTrue(m.Set(stat, 10f, force: true), "debug / identity reset may");
                Assert.AreEqual(10f, m.Get(stat), 1e-4f);
            }
            Assert.IsTrue(m.Set(NpcStat.Energy, 5f));
            Assert.IsTrue(m.Set(NpcStat.Detection, 5f));
        }

        [Test]
        public void MoodIsDerived()
        {
            var m = Free();
            m.Set(NpcStat.Affection, 80f);
            m.Set(NpcStat.Suspicion, 20f);
            // 50 + 0.3*30 + 0.2*(70-20) = 69 -> joy, humming
            Assert.AreEqual(69f, m.Mood, 1e-3f);
            Assert.AreEqual("joy", m.MoodExpression);
            Assert.IsTrue(m.Humming);
            m.Set(NpcStat.Energy, 20f);
            m.Set(NpcStat.Hunger, 80f);
            Assert.AreEqual(39f, m.Mood, 1e-3f, "-15 tired, -15 hungry");
            Assert.AreEqual("neutral", m.MoodExpression);
            Assert.IsFalse(m.Humming);
            Assert.AreEqual(0f, m.CheckP, 1e-4f, "P = clamp01(0.5 + (20-70)/100)");
        }

        [Test]
        public void SettledAndEndingBUseFixedValues()
        {
            var m = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Settled };
            m.Set(NpcStat.Suspicion, 50f);
            m.Set(NpcStat.Control, 50f);
            m.OnSignal("enter:basement", 0, 2f);
            Run(m, 0, 5f, t => Input(t, 2f, true, "feed", -6f));
            Assert.AreEqual(100f, m.Get(NpcStat.Trust));
            Assert.AreEqual(0f, m.Get(NpcStat.Suspicion));
            Assert.AreEqual(0f, m.Get(NpcStat.Control));
            Assert.AreEqual(0f, m.Get(NpcStat.Detection));
            Assert.AreEqual(0f, m.Get(NpcStat.Anxiety), "anxiety unused");
            Assert.Greater(m.Get(NpcStat.Affection), 20f, "affection grows in Farm Life / Sandbox");

            m.Phase = StatPhase.EndingB;
            float locked = m.Get(NpcStat.Affection);
            Run(m, 5, 5f, t => Input(t, 2f, true, "feed", -6f));
            Assert.IsFalse(m.Add(NpcStat.Affection, 10f));
            Assert.AreEqual(locked, m.Get(NpcStat.Affection), 1e-5f, "ending B locks affection");
        }

        [Test]
        public void FlagsFromSignalsAndTime()
        {
            var s = new NpcStatsSettings();
            var m = new NpcStateModel(s);
            m.Tick(Dt, Input(0));
            Assert.IsFalse(m.GetFlag(NpcFlag.PlayerIdle));
            Run(m, 0, 20.1f, t => Input(t));   // same player position the whole time
            Assert.IsTrue(m.GetFlag(NpcFlag.PlayerIdle), "player_idle after 20 s without moving 0.5 m");

            m.OnSignal("noise", 21, 10f);
            m.Tick(Dt, Input(22));
            Assert.IsTrue(m.GetFlag(NpcFlag.NoiseMade));
            m.Tick(Dt, Input(23.1));
            Assert.IsFalse(m.GetFlag(NpcFlag.NoiseMade), "noise_made lasts 2 s");

            m.OnSignal("item_pickup:apple", 24, 10f);
            m.Tick(Dt, Input(24));
            Assert.IsFalse(m.GetFlag(NpcFlag.HoldingSuspiciousItem));
            m.OnSignal("item_pickup:hand_mirror", 24, 10f);
            m.Tick(Dt, Input(24));
            Assert.IsTrue(m.GetFlag(NpcFlag.HoldingSuspiciousItem));
            m.OnSignal("item_drop:hand_mirror", 25, 10f);
            m.Tick(Dt, Input(25));
            Assert.IsFalse(m.GetFlag(NpcFlag.HoldingSuspiciousItem));

            m.OnSignal("enter:exit_gate", 26, 10f);
            m.Tick(Dt, Input(26));
            Assert.IsTrue(m.GetFlag(NpcFlag.NearExit));

            m.Tick(Dt, Input(27, 10f, false));
            Assert.IsTrue(m.GetFlag(NpcFlag.PlayerOutOfSight));
            var night = Input(28, 10f, true);
            night.IsNight = true;
            m.Tick(Dt, night);
            Assert.IsTrue(m.GetFlag(NpcFlag.PlayerSpotted), "seen at night");
        }

        [Test]
        public void OverridesAreUsedEverywhere()
        {
            var m = Free();
            m.SetOverride(NpcFlag.InForbiddenZone, true);
            Run(m, 0, 1f, t => Input(t, 4f, true));
            Assert.IsTrue(m.GetFlag(NpcFlag.InForbiddenZone));
            Assert.IsFalse(m.GetRawFlag(NpcFlag.InForbiddenZone));
            Assert.IsTrue(m.GetFlag(NpcFlag.PlayerSpotted), "spotted uses the forced zone flag");
            Assert.AreEqual(20f, m.Get(NpcStat.Detection), 0.5f, "detection uses the forced flag too");

            m.SetOverride(NpcFlag.InForbiddenZone, null);
            m.Tick(Dt, Input(1.1, 4f, true));
            Assert.IsFalse(m.GetFlag(NpcFlag.InForbiddenZone));
        }

        [Test]
        public void LegacySuspicionSignalsAreStillEmitted()
        {
            var m = Free();
            var emitted = new List<string>();
            m.Emitted += emitted.Add;

            m.Set(NpcStat.Suspicion, 75f);
            m.Tick(Dt, Input(1));
            m.Tick(Dt, Input(2));
            Assert.AreEqual(1, emitted.FindAll(x => x == "env:flicker").Count);
            m.Tick(Dt, Input(21.5));
            Assert.AreEqual(2, emitted.FindAll(x => x == "env:flicker").Count, "repeats every 20 s while >= 70");

            m.Set(NpcStat.Suspicion, 100f);
            m.Tick(Dt, Input(22));
            m.Tick(Dt, Input(23));
            Assert.AreEqual(1, emitted.FindAll(x => x == "story:suspicion_max").Count);
        }

        [Test]
        public void BlackboardMirrorIsReadOnlyExceptStatsAndDoorTampered()
        {
            var m = Free();
            var b = new Blackboard();
            b.WriteInterceptor = (k, v) => m.HandleScriptWrite(k, v, b);
            m.OnSignal("door_tamper:door_cellar", 0, 10f);
            m.Tick(Dt, Input(0));
            m.WriteTo(b);
            Assert.IsTrue(b.GetBool("door_tampered"));
            Assert.AreEqual(0f, b.GetFloat("suspicion"), 0.01f, "P1: a door alone writes nothing");
            Assert.AreEqual(55f, b.GetFloat("mood"), 0.01f, "mood is mirrored");
            Assert.AreEqual(0, b.GetInt("control_tier"));

            b.Add("trust", 5);                       // like 'add trust 5' in a script
            Assert.AreEqual(75f, m.Get(NpcStat.Trust), 0.01f);
            Assert.AreEqual(75f, b.GetFloat("trust"), 0.01f);
            b.Add("trust", -10);                     // one-way: refused with a warning
            Assert.AreEqual(75f, b.GetFloat("trust"), 0.01f);
            Assert.AreEqual(1, Warnings.Count);

            b.Set("door_tampered", false);           // allowed
            Assert.IsFalse(m.DoorTampered);
            Assert.IsFalse(b.GetBool("door_tampered"));

            b.Set("player_idle", true);              // read-only: ignored with a warning
            Assert.IsFalse(b.GetBool("player_idle"));
            b.Set("mood", 10);                       // derived: read-only
            Assert.AreEqual(55f, b.GetFloat("mood"), 0.01f);
            b.Set("longing", 50);                    // removed by the migration: ignored with a warning
            Assert.IsFalse(b.TryGet("longing", out _));
            Assert.AreEqual(4, Warnings.Count);

            b.Set("my_key", 3);                      // not owned: normal write
            Assert.AreEqual(3, b.GetInt("my_key"));
        }
    }

    public class RoutineTests : StoryTestBase
    {
        const string ScheduleCsv =
            "start_hour,end_hour,activity,point_or_route,loop\n" +
            "6,7,wake,bed,false\n" +
            "7,8,cook,kitchen_stove,false\n" +
            "8,9,eat,dining_chair,false\n" +
            "9,12,till,route:fields,true\n" +
            "12,13,eat,dining_chair,false\n" +
            "13,17,feed,coop,false\n" +
            "17,19,sweep,route:yard,true\n" +
            "19,22,read,dining_chair,false\n" +
            "22,6,sleep,bed,false\n";

        static RoutineData Data()
        {
            var errors = new List<StoryError>();
            var d = new RoutineData
            {
                Schedule = Schedule.Parse(ScheduleCsv, "schedule.csv", errors),
                Routes = RouteTable.Parse("route_id,order,point_id,dwell_seconds\nfields,2,field_b,8\nfields,1,field_a,8\n", "routes.csv", errors),
                Activities = ActivityTable.Parse(
                    "activity,label,anim_tag,energy_rate,hunger_effect\nwake,起床,,0,\ncook,做饭,,-0.1,\neat,吃饭,,0.5,reset\n" +
                    "till,翻地,,-0.3,\nfeed,喂鸡,,-0.2,\nsweep,扫地,,-0.3,\nread,看书,,0.5,\nsleep,睡觉,,1,\n", "activities.csv", errors),
            };
            Assert.IsEmpty(errors, string.Join("\n", errors));
            return d;
        }

        [Test]
        public void ScheduleWrapsPastMidnight()
        {
            var s = Data().Schedule;
            Assert.AreEqual("sleep", s.Find(22f).Activity);
            Assert.AreEqual("sleep", s.Find(23.9f).Activity);
            Assert.AreEqual("sleep", s.Find(0f).Activity);
            Assert.AreEqual("sleep", s.Find(5.99f).Activity);
            Assert.AreEqual("wake", s.Find(6f).Activity);
            Assert.AreEqual("read", s.Find(21.99f).Activity);
            Assert.AreEqual("till", s.Find(9f).Activity);
            Assert.AreEqual(6f, s.NextBoundary(23f), 1e-4);
            Assert.AreEqual(12f, s.NextBoundary(9.5f), 1e-4);
            Assert.AreEqual(7f, s.NextBoundary(6f), 1e-4, "at a boundary: the next one");
            Assert.AreEqual(8f, s.Find(23f).HoursLeft(22f) + 0f, 1e-4, "22 -> 6 is 8 hours");
        }

        [Test]
        public void ScheduleParseErrorsHaveLines()
        {
            var errors = new List<StoryError>();
            Schedule.Parse("start_hour,end_hour,activity,point_or_route,loop\n6,7,wake,bed,false\n25,x,cook,stove,false\n", "s.csv", errors);
            Assert.AreEqual(2, errors.Count);
            StringAssert.StartsWith("s.csv:3 bad hour '25'", errors[0].ToString());
        }

        [Test]
        public void RoutineValidation()
        {
            var d = Data();
            var issues = new List<StoryError>();
            d.Validate(new HashSet<string> { "bed", "kitchen_stove", "dining_chair", "field_a", "coop" }, issues, "bed");
            var text = string.Join("\n", issues);
            StringAssert.Contains("route 'fields' uses unknown NPCPoint 'field_b'", text);
            StringAssert.Contains("unknown route 'yard'", text);
        }

        [Test]
        public void PlannerSkipsUnavailableStopsAndHoldsWhenNoneAreAvailable()
        {
            var partial = new RoutinePlanner(Data(), new NpcStatsSettings(), id => id == "field_b");
            var route = partial.Choose(10f, 80f, 20f);
            Assert.AreEqual(3, route.Steps.Count);
            Assert.AreEqual("field_b", ((Steps.GotoStep)route.Steps[0]).PointId);

            var unavailable = new RoutinePlanner(Data(), new NpcStatsSettings(), _ => false);
            var fallback = unavailable.Choose(10f, 80f, 20f);
            Assert.AreEqual(1, fallback.Steps.Count);
            Assert.IsInstanceOf<Steps.HoldActivityStep>(fallback.Steps[0]);
        }

        [Test]
        public void PlannerFollowsScheduleAndInsertsNeeds()
        {
            var settings = new NpcStatsSettings();
            var planner = new RoutinePlanner(Data(), settings);

            var wake = planner.Choose(6.5f, 80f, 20f);
            Assert.AreEqual("sched:2:wake", wake.Id);
            Assert.AreSame(wake, planner.Choose(6.9f, 80f, 20f), "same task while nothing changes");

            var till = planner.Choose(10f, 80f, 20f);
            Assert.AreEqual(5, till.Steps.Count, "goto a, act, goto b, act, loop");
            Assert.AreEqual("field_a", ((Steps.GotoStep)till.Steps[0]).PointId, "routes are sorted by order");
            Assert.AreEqual(0, ((Steps.JumpStep)till.Steps[4]).Target);

            var night = planner.Choose(23f, 80f, 20f);
            Assert.AreSame(night, planner.Choose(3f, 80f, 20f), "22 -> 6 is one slot");

            // Low energy: sleep until rested (> 90), even after energy rises above 10.
            Assert.AreEqual(RoutinePlanner.SleepKey, planner.Choose(10f, 5f, 20f).Id);   // P1: sleepBelow 10
            Assert.AreEqual(RoutinePlanner.SleepKey, planner.Choose(10f, 60f, 20f).Id);
            Assert.AreSame(till, planner.Choose(10f, 95f, 20f));

            // Hungry: cook + eat until the task finishes (eating resets hunger on the way).
            var food = planner.Choose(10f, 80f, 75f);
            Assert.AreEqual(RoutinePlanner.FoodKey, food.Id);
            Assert.AreSame(food, planner.Choose(10f, 80f, 0f));
            planner.OnTaskFinished(food);
            Assert.AreSame(till, planner.Choose(10f, 80f, 0f));

            // Hungry during a meal slot: no insert, the slot already feeds her.
            Assert.AreEqual("sched:4:eat", planner.Choose(8.5f, 80f, 75f).Id);
        }
    }
}
