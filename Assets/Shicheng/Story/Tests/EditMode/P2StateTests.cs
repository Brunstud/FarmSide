using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    public class StateModelTests : StoryTestBase
    {
        const float Dt = 0.1f;

        static NpcStateInput Input(double now, float dist = 10f, bool sees = true, string activity = null, float energyRate = float.NaN)
        {
            return new NpcStateInput
            {
                Now = now,
                HasPlayer = true,
                PlayerPosition = new Vector3(5f, 0f, 5f),
                PlayerDistance = dist,
                SeesPlayer = sees,
                Activity = activity,
                ActivityEnergyRate = energyRate,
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

        [Test]
        public void SixtySecondsOfWorkWhileThePlayerIsAway()
        {
            var s = new NpcStatsSettings();
            var m = new NpcStateModel(s);
            m.Set(NpcStat.Suspicion, 30f);
            // Working (till: -0.3/s), player unseen 10 m away.
            Run(m, 0, 60f, t => Input(t, 10f, false, "till", -0.3f));

            Assert.AreEqual(80f - 0.3f * 60f, m.Get(NpcStat.Energy), 0.05f, "energy: work -0.3/s");
            Assert.AreEqual(20f + 0.03f * 60f, m.Get(NpcStat.Hunger), 0.05f, "hunger +0.03/s");
            Assert.AreEqual(20f + 0.15f * 60f, m.Get(NpcStat.Longing), 0.05f, "longing unseen +0.15/s");
            Assert.AreEqual(30f - 0.05f * 60f, m.Get(NpcStat.Suspicion), 0.05f, "suspicion decay -0.05/s");
            Assert.AreEqual(20f, m.Get(NpcStat.Trust), 0.001f, "no trust gain when the player is far");
            // Mood target = 50 + (20 - 27)/2 = 46.5; after 60 s (12 time constants) it is there.
            Assert.AreEqual(46.5f, m.Get(NpcStat.Mood), 0.2f);
        }

        [Test]
        public void TogetherWhileWorkingBuildsTrustAndEasesLonging()
        {
            var settings = new NpcStatsSettings();   // P3a: default rate 0.05/s (was 0.2)
            var m = new NpcStateModel(settings);
            m.Set(NpcStat.Longing, 50f);
            Run(m, 0, 60f, t => Input(t, 2f, true, "feed", -0.2f));
            Assert.AreEqual(20f + settings.trustWorkNearRate * 60f, m.Get(NpcStat.Trust), 0.05f, "passive trust while she works and the player is within 3 m");
            Assert.AreEqual(50f - 0.5f * 60f, m.Get(NpcStat.Longing), 0.05f, "together -0.5/s");

            // Sitting / sleeping restore energy; walking costs.
            var e = new NpcStateModel(new NpcStatsSettings { energy = 50f });
            Run(e, 0, 10f, t => Input(t, 10f, false, "sleep", 1f));
            Assert.AreEqual(60f, e.Get(NpcStat.Energy), 0.05f);
            Run(e, 10, 10f, t => { var i = Input(t, 10f, false); i.IsMoving = true; return i; });
            Assert.AreEqual(59f, e.Get(NpcStat.Energy), 0.05f);
        }

        [Test]
        public void EatingResetsHunger()
        {
            var m = new NpcStateModel(new NpcStatsSettings { hunger = 80f });
            var input = Input(0, 10f, false, "eat", 0.5f);
            input.ActivityResetsHunger = true;
            m.Tick(Dt, input);
            Assert.Less(m.Get(NpcStat.Hunger), 0.01f);
        }

        [Test]
        public void DetectionSettlesOnlyOnce()
        {
            var m = new NpcStateModel(new NpcStatsSettings());
            var emitted = new List<string>();
            m.Emitted += emitted.Add;

            m.OnSignal("enter:forbidden_cellar", 0, 4f);
            Assert.AreEqual(15f, m.Get(NpcStat.Suspicion), 0.001f, "entering a forbidden zone: +15");

            // Seen at 4 m: +40 * (1 - 4/8) = +20/s -> 100 after 5 s; keep standing there for 10 more seconds.
            double t = Run(m, 0, 15f, now => Input(now, 4f, true));
            Assert.AreEqual(100f, m.Get(NpcStat.Detection), 0.001f);
            Assert.AreEqual(1, m.CaughtCount);
            Assert.AreEqual(1, emitted.FindAll(x => x == "story:caught").Count, "caught is emitted exactly once");
            Assert.Greater(m.Get(NpcStat.Suspicion), 15f + 30f - 1f, "suspicion +30 on caught");
            Assert.AreEqual(10f, m.Get(NpcStat.Trust), 0.01f, "trust -10 on caught");

            // Hidden (not seen): -10/s back to 0, which re-arms the settlement.
            t = Run(m, t, 10f, now => Input(now, 4f, false));
            Assert.AreEqual(0f, m.Get(NpcStat.Detection), 0.001f);
            Run(m, t, 6f, now => Input(now, 4f, true));
            Assert.AreEqual(2, m.CaughtCount, "a new sighting after a full decay settles again");
        }

        [Test]
        public void FarAwayInForbiddenZoneDoesNotRaiseDetection()
        {
            var m = new NpcStateModel(new NpcStatsSettings());
            m.OnSignal("enter:forbidden_cellar", 0, 9f);
            m.Set(NpcStat.Detection, 50f);
            Run(m, 0, 1f, t => Input(t, 9f, true));
            Assert.AreEqual(40f, m.Get(NpcStat.Detection), 0.05f, "beyond 8 m it decays");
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
            m.OnSignal("item_pickup:knife", 24, 10f);
            m.Tick(Dt, Input(24));
            Assert.IsTrue(m.GetFlag(NpcFlag.HoldingSuspiciousItem));
            m.OnSignal("item_drop:knife", 25, 10f);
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
            var m = new NpcStateModel(new NpcStatsSettings());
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
        public void SuspicionThresholdsEmitSignals()
        {
            var s = new NpcStatsSettings();
            var m = new NpcStateModel(s);
            var emitted = new List<string>();
            m.Emitted += emitted.Add;

            m.Set(NpcStat.Suspicion, 45f);
            m.Tick(Dt, Input(0));
            Assert.IsTrue(m.IsCold);
            Assert.IsFalse(m.Humming);
            Assert.IsEmpty(emitted);

            m.Set(NpcStat.Suspicion, 75f);
            m.Tick(Dt, Input(1));
            m.Tick(Dt, Input(2));
            CollectionAssert.AreEqual(new[] { "env:flicker" }, emitted);
            m.Tick(Dt, Input(21.5));
            Assert.AreEqual(2, emitted.FindAll(x => x == "env:flicker").Count, "repeats every 20 s while >= 70");

            m.Set(NpcStat.Suspicion, 100f);
            m.Tick(Dt, Input(22));
            m.Tick(Dt, Input(23));
            Assert.AreEqual(1, emitted.FindAll(x => x == "story:suspicion_max").Count);
        }

        [Test]
        public void MaskCrackOnlyGrowsAndShrinksTalkDistance()
        {
            var s = new NpcStatsSettings();
            var m = new NpcStateModel(s);
            Assert.AreEqual(2.0f, m.TalkDistance, 1e-4);
            m.Set(NpcStat.Longing, 90f);
            Run(m, 0, 10f, t => Input(t, 10f, false));
            Assert.AreEqual(0.2f, m.Get(NpcStat.MaskCrack), 0.01f, "+0.02/s while longing > 80");

            m.Set(NpcStat.MaskCrack, 80f);
            m.Set(NpcStat.MaskCrack, 10f);   // ignored
            Assert.AreEqual(80f, m.Get(NpcStat.MaskCrack), 1e-4);
            Assert.AreEqual(1.28f, m.TalkDistance, 1e-3, "lerp(2.0, 1.1, 0.8)");
            m.Set(NpcStat.MaskCrack, 10f, force: true);   // debug keys may lower it
            Assert.AreEqual(10f, m.Get(NpcStat.MaskCrack), 1e-4);
        }

        [Test]
        public void BlackboardMirrorIsReadOnlyExceptStatsAndDoorTampered()
        {
            var m = new NpcStateModel(new NpcStatsSettings());
            var b = new Blackboard();
            b.WriteInterceptor = (k, v) => m.HandleScriptWrite(k, v, b);
            m.OnSignal("door_tamper:door_cellar", 0, 10f);
            m.Tick(Dt, Input(0));
            m.WriteTo(b);
            Assert.IsTrue(b.GetBool("door_tampered"));
            Assert.AreEqual(20f, b.GetFloat("suspicion"), 0.01f, "door tamper +20");

            b.Add("trust", 5);                       // like 'add trust 5' in a script
            Assert.AreEqual(25f, m.Get(NpcStat.Trust), 0.01f);
            Assert.AreEqual(25f, b.GetFloat("trust"), 0.01f);

            b.Set("door_tampered", false);           // allowed
            Assert.IsFalse(m.DoorTampered);
            Assert.IsFalse(b.GetBool("door_tampered"));

            b.Set("player_idle", true);              // read-only: ignored with a warning
            Assert.IsFalse(b.GetBool("player_idle"));
            Assert.AreEqual(1, Warnings.Count);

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

            // Low energy: sleep until rested (> 90), even after energy rises above 20.
            Assert.AreEqual(RoutinePlanner.SleepKey, planner.Choose(10f, 15f, 20f).Id);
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
