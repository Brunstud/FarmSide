using System.IO;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// R1 (Pacing_Plan, Playtest_R1): free_time blocks (contact / time-out exits, the early-end clock jump, pause and
    /// resume, debug requests), seek, lead ... via, clock flow until=, and the study thoughts of reactions.story.
    /// </summary>
    public class R1FreeTimeTests : StoryTestBase
    {
        const string Block =
            "var how \"none\"\n" +
            "var after false\n" +
            "task t once\n" +
            "  free_time blk from=14.5 to=17.5 at=sheep_fence act=tend_sheep on_contact=found on_timeout=late\n" +
            "  clock jump 17.5 3\n" +
            "  set after true\n" +
            "end\n" +
            "task found priority=routine\n" +
            "  say L_found \"Oh, you found me~\" tone=\"x\"\n" +
            "  set how \"contact\"\n" +
            "end\n" +
            "task late priority=routine\n" +
            "  say L_late \"There you are.\" tone=\"x\"\n" +
            "  set how \"timeout\"\n" +
            "end\n" +
            "task poke priority=reaction interrupt=story cooldown=1 on=poke\n" +
            "  say L_hm \"Hm?\" tone=\"x\"\n" +
            "end\n";

        /// <summary>Director + fake GameClock that advances while flowing (1 game minute per second at speed 1).</summary>
        sealed class Sim
        {
            public FakeActor A;
            public Blackboard B;
            public Director D;
            public FakeClock C;

            public void Run(double seconds, double dt = 0.25)
            {
                double end = A.Now + seconds;
                while (A.Now < end - 1e-9)
                {
                    A.Now += dt;
                    if (C.Flowing) C.Hour = (C.Hour + C.MinutesPerSecond / 60f * (float)dt) % 24f;
                    D.Tick();
                }
            }

            public void Seen(bool seen, float distance)
            {
                B.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(!seen));
                A.PlayerDistance = distance;
            }
        }

        Sim Make(string script = Block, float hour = 13f)
        {
            var lib = Load(script);
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1 };
            var clock = new FakeClock { Hour = hour };
            var d = new Director(lib, board, actor) { Clock = new StoryClock(clock) };
            var sim = new Sim { A = actor, B = board, D = d, C = clock };
            sim.Seen(false, 20f);
            return sim;
        }

        // ------------------------------------------------------------------ the two exits

        [Test]
        public void ContactEndsTheBlockEarlyAndFixesTheClockWhereItIs()
        {
            var s = Make();
            s.Run(0.5);
            CollectionAssert.Contains(s.C.Log, "jump 14.5 3", "the block starts at from= (smooth blend)");
            Assert.AreEqual("blk", s.B.GetString(FreeTime.ActiveKey));
            CollectionAssert.Contains(s.A.Log, "goto sheep_fence");
            CollectionAssert.Contains(s.A.Log, "act tend_sheep 0", "she keeps doing her activity at the point");
            Assert.IsFalse(s.C.Flowing, "no flow during the blend");

            s.Run(30);
            Assert.IsTrue(s.C.Flowing, "D3-A: the flow speed (3 game minutes per second) while the story task runs");
            CollectionAssert.Contains(s.C.Log, "start 3");
            Assert.Greater(s.C.Hour, 14.9f);

            // Seen within 2.5 m: contact after 1 s.
            s.Seen(true, 2f);
            s.Run(0.5);
            Assert.AreEqual("none", s.B.GetString("how"), "must be seen for 1 s");
            s.Run(3);
            Assert.AreEqual("contact", s.B.GetString("how"));
            CollectionAssert.Contains(s.A.Log, "say L_found");
            CollectionAssert.DoesNotContain(s.A.Log, "say L_late");
            Assert.AreEqual("", s.B.GetString(FreeTime.ActiveKey));

            // The next beat jumps to its nominal hour (no catching up); the clock is fixed again afterwards.
            s.Run(2);
            Assert.IsTrue(s.B.GetBool("after"));
            CollectionAssert.Contains(s.C.Log, "jump 17.5 3", "early end: the next beat jumps to 17:30");
            Assert.IsFalse(s.C.Flowing);
            float h = s.C.Hour;
            s.Run(10);
            Assert.AreEqual(h, s.C.Hour, 1e-4f, "fixed");
        }

        [Test]
        public void TimeOutStopsAtTheEndHourAndSheSeeksThePlayer()
        {
            var s = Make();
            s.A.StatusAfterMoveCommand = MoveStatus.Arrived;
            s.Run(3.5 + 60 + 2);
            Assert.AreEqual(17.5f, s.C.Hour, 0.02f, "D3-A: 3 game hours = 1 real minute at 3 min/s, then the clock stops at to=");
            Assert.IsFalse(s.C.Flowing);
            Assert.IsTrue(s.A.Log.Contains("approach player 2.5"), "she comes to find the player");
            CollectionAssert.Contains(s.A.Log, "say L_late");
            Assert.AreEqual("timeout", s.B.GetString("how"));
            Assert.IsTrue(s.B.GetBool("after"));
            Assert.AreEqual(0, s.C.Log.Count(e => e.StartsWith("jump 17.5")), "time-out: already 17:30, the next beat's jump is skipped");
        }

        [Test]
        public void ANextBeatJumpToAnHourJustPassedIsSkippedNotAWholeDay()
        {
            var dev = new FakeClock { Hour = 17.51f };
            var clock = new StoryClock(dev);
            clock.Jump(17.5f, 3f);
            CollectionAssert.IsEmpty(dev.Log, "already there: no wrap through a whole day");
            StringAssert.Contains("skipped", clock.LastAction);
            clock.Jump(18f, 3f);
            CollectionAssert.AreEqual(new[] { "jump 18 3" }, dev.Log);
        }

        [Test]
        public void SeenOnlyInsideTheNoContactZoneDoesNotEndTheBlock()
        {
            var s = Make(Block.Replace("on_timeout=late", "on_timeout=late no_contact_in=study"));
            s.Run(5);
            s.B.SetSystem(StoryZoneCatalog.PlayerInKey("study"), StoryValue.From(true));
            s.Seen(true, 1.5f);
            s.Run(3);
            Assert.AreEqual("none", s.B.GetString("how"), "in the study = intrusion, not contact");
            s.B.SetSystem(StoryZoneCatalog.PlayerInKey("study"), StoryValue.From(false));
            s.Run(3);
            Assert.AreEqual("contact", s.B.GetString("how"), "at the door = contact");
        }

        [Test]
        public void TheFaceToFaceOpeningDoesNotCountUntilThePlayerHasSteppedAway()
        {
            var s = Make();
            s.Seen(true, 1.5f);   // she announced the block right in front of the player
            s.Run(10);
            Assert.AreEqual("none", s.B.GetString("how"), "not armed yet");
            s.Seen(true, 6f);
            s.Run(1);
            s.Seen(true, 2f);
            s.Run(3);
            Assert.AreEqual("contact", s.B.GetString("how"), "came back to her: found");
        }

        [Test]
        public void ClickCountsAsContact()
        {
            var s = Make();
            s.Run(5);
            s.D.PostSignal(FreeTime.ClickSignal);
            s.Run(2);
            Assert.AreEqual("contact", s.B.GetString("how"));
        }

        // ------------------------------------------------------------------ pause / resume, debug

        [Test]
        public void AReactionPausesTheBlockButTheClockKeepsFlowingAndItResumesWithoutASecondJump()
        {
            var s = Make();
            s.Run(10);
            float before = s.C.Hour;
            s.D.PostSignal("poke");
            s.Run(0.5);
            Assert.AreEqual(Layer.Reaction, s.D.ActiveLayer);
            CollectionAssert.Contains(s.A.Log, "say L_hm");
            s.Run(0.5);
            Assert.IsTrue(s.C.Flowing, "the block's time keeps flowing during the reaction");
            s.Run(3);
            Assert.AreEqual(Layer.Story, s.D.ActiveLayer);
            Assert.Greater(s.C.Hour, before);
            Assert.AreEqual(1, s.C.Log.Count(e => e == "jump 14.5 3"), "resumed, not restarted");
            Assert.AreEqual(2, s.A.Log.Count(e => e == "goto sheep_fence"), "she walks back to her point");
            Assert.AreEqual("blk", s.B.GetString(FreeTime.ActiveKey));
        }

        [Test]
        public void DebugRequestsEndTheBlockEitherWay()
        {
            var s = Make();
            s.Run(5);
            var need = WaitInspector.Current(s.D);
            Assert.AreEqual(WaitKind.FreeTime, need.Kind);
            StringAssert.Contains("left", need.What, "the panel shows the time left");
            Assert.AreEqual(3, need.Actions.Count);
            Assert.IsTrue(need.CanSatisfy, "auto advance ends it early");
            Assert.IsTrue(s.D.RequestFreeTimeEnd(true));
            s.Run(3);
            CollectionAssert.Contains(s.C.Log, "jump 17.5 1", "time-out: the clock jumps to the end hour");
            Assert.AreEqual("timeout", s.B.GetString("how"));

            var s2 = Make();
            s2.Run(5);
            Assert.IsTrue(s2.D.RequestFreeTimeEnd(false));
            s2.Run(3);
            Assert.AreEqual("contact", s2.B.GetString("how"));
            Assert.IsFalse(s2.D.RequestFreeTimeEnd(false), "no block any more");
        }

        [Test]
        public void JumpingAwayDropsTheWindowAndFreezesTheClock()
        {
            var s = Make(Block + "task other once when after\n  wait 1\nend\n");
            s.Run(10);
            Assert.IsTrue(s.C.Flowing);
            s.D.JumpToTask("other");
            s.Run(0.5);
            Assert.IsFalse(s.C.Flowing);
            Assert.AreEqual("", s.B.GetString(FreeTime.ActiveKey));
        }

        // ------------------------------------------------------------------ seek, via, clock flow until=

        [Test]
        public void SeekWalksToThePlayerAndStopsAtTwoAndAHalfMetres()
        {
            var lib = Load("task t once\n  seek player\n  set done true\nend\n");
            var board = new Blackboard();
            var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving, PlayerDistance = 10f };
            a.SetGait(NpcGait.Run, 1f);
            var r = StartTask(lib, "t", a, board);
            TickAt(r, a, 0);
            CollectionAssert.Contains(a.Log, "approach player 2.5");
            Assert.AreEqual(NpcGait.Jog, a.Gait, "jogs while seeking (P1-05)");
            TickAt(r, a, 3);
            Assert.IsFalse(board.GetBool("done"));
            a.PlayerDistance = 2.7f;
            TickAt(r, a, 4);
            Assert.IsTrue(board.GetBool("done"));
            Assert.AreEqual("face player", a.Log.Last(e => e.StartsWith("face")));
            Assert.AreEqual(NpcGait.Run, a.Gait, "gait restored");

            var a2 = new FakeActor { StatusAfterMoveCommand = MoveStatus.Arrived, PlayerDistance = 9f };
            var b2 = new Blackboard();
            var r2 = StartTask(lib, "t", a2, b2);
            TickAt(r2, a2, 0);
            Assert.IsTrue(b2.GetBool("done"), "the body reports the arrival");
        }

        [Test]
        public void LeadViaPassesTheWaypointWithoutStopping()
        {
            var lib = Load("task t once\n  lead sheep_fence\n  lead farm_junction via\n  lead farm_field\nend\n");
            var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving, PlayerDistance = 2f, PathDistance = 2f };
            var board = new Blackboard();
            var r = StartTask(lib, "t", a, board);
            TickAt(r, a, 0);
            a.MoveStatus = MoveStatus.Arrived;   // action point: arrives, faces the player, waits until near
            TickAt(r, a, 1);
            TickAt(r, a, 2);
            CollectionAssert.Contains(a.Log, "goto farm_junction");
            int faces = a.Log.Count(e => e == "face player");
            a.PointDistance["farm_junction"] = 5f;
            TickAt(r, a, 3);
            CollectionAssert.DoesNotContain(a.Log, "goto farm_field");
            a.PointDistance["farm_junction"] = 1.2f;
            int stops = a.Log.Count(e => e == "stop");
            TickAt(r, a, 4);
            CollectionAssert.Contains(a.Log, "goto farm_field", "passed the waypoint");
            Assert.AreEqual(stops, a.Log.Count(e => e == "stop"), "no stop at a waypoint");
            Assert.AreEqual(faces, a.Log.Count(e => e == "face player"), "no turn to the player at a waypoint");
        }

        [Test]
        public void ClockFlowUntilFlowsInsideAStoryTaskAndStopsAtTheHour()
        {
            var s = Make("task t once\n  clock jump 21 0\n  clock flow 1 until=23\n  wait 200\n  clock fixed\n  clock jump 23 3\n  set done true\nend\n", 20f);
            s.Run(1);
            Assert.IsTrue(s.C.Flowing, "the story task does not freeze the clock while the window flows");
            s.Run(125);
            Assert.AreEqual(23f, s.C.Hour, 0.02f);
            Assert.IsFalse(s.C.Flowing, "stops at until=");
            s.Run(80);
            Assert.IsTrue(s.B.GetBool("done"));
            Assert.AreEqual(23f, s.C.Hour, 0.02f);
            Assert.IsFalse(s.C.Log.Contains("jump 23 3"), "already 23:00: the jump is skipped");
        }

        // ------------------------------------------------------------------ parser

        [Test]
        public void NewCommandsParse()
        {
            var lib = Load(
                "task t once\n" +
                "  free_time d2_afternoon from=15 to=18 at=study_room act=rest pose=sit no_contact_in=study contact=3 seen=0.5 blend=2 on_contact=t on_timeout=t\n" +
                "  seek player 2\n" +
                "  lead farm_junction via\n" +
                "  lead farm_field run via\n" +
                "  clock flow 1 until=23\n" +
                "end\n");
            var steps = lib.Find("t").Steps;
            var ft = (FreeTimeStep)steps[0];
            Assert.AreEqual("d2_afternoon", ft.Id);
            Assert.AreEqual(15f, ft.From);
            Assert.AreEqual(18f, ft.To);
            Assert.AreEqual("study_room", ft.At);
            Assert.AreEqual("rest", ft.Activity);
            Assert.AreEqual(NpcPose.Sit, ft.Pose);
            Assert.AreEqual("study", ft.NoContactZone);
            Assert.AreEqual(3f, ft.ContactDistance);
            Assert.AreEqual(0.5f, ft.SeenSeconds);
            Assert.AreEqual(2f, ft.Blend);
            Assert.AreEqual(2f, ((SeekStep)steps[1]).Distance);
            Assert.IsTrue(((LeadStep)steps[2]).Via);
            Assert.IsTrue(((LeadStep)steps[3]).Via && ((LeadStep)steps[3]).Run);
            Assert.AreEqual(23f, ((ClockStep)steps[4]).Until);
        }

        [TestCase("free_time x from=14 to=17 at=p")]
        [TestCase("free_time x from=14 at=p act=a")]
        [TestCase("free_time x from=14 to=14 at=p act=a")]
        [TestCase("free_time from=14 to=17 at=p act=a")]
        [TestCase("free_time x from=14 to=17 at=p act=a pose=stand")]
        [TestCase("free_time x from=14 to=17 at=p act=a speed=2")]
        [TestCase("seek kuri")]
        [TestCase("lead p fast")]
        [TestCase("clock flow until=25")]
        public void BadNewCommandsAreErrors(string line)
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t once\n  " + line + "\nend\n");
            Assert.IsTrue(lib.Issues.Any(i => i.IsError), line + " should be an error");
        }

        [Test]
        public void FreeTimeKeysAreSystemKeysAndNotSaved()
        {
            Assert.IsTrue(SignalMemory.IsSystemKey(FreeTime.ActiveKey));
            Assert.IsTrue(SignalMemory.IsSystemKey(FreeTime.RequestKey));
            Assert.IsFalse(SignalMemory.IsSaved(FreeTime.ActiveKey));
            Assert.IsFalse(SignalMemory.IsSaved(FreeTime.RequestKey));
        }
    }

    /// <summary>R1: the study thoughts and the gentle walk-out (reactions.story, with the shipped day scripts).</summary>
    public class R1StudyTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        static string Read(string relative) => File.ReadAllText(Path.Combine(DataFolder, relative));

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", Read("Scripts/reactions.story"));
            lib.AddScript("day1.story", Read("Scripts/day1.story"));
            lib.AddScript("day2.story", Read("Scripts/day2.story"));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        sealed class Run
        {
            public FakeActor A;
            public Blackboard B;
            public Director D;

            public void For(double seconds)
            {
                double end = A.Now + seconds;
                while (A.Now < end - 1e-9) { A.Now += 0.25; D.Tick(); }
            }

            public void Enter()
            {
                B.SetSystem(StoryZoneCatalog.PlayerInKey("study"), StoryValue.From(true));
                D.PostSignal("enter:study");
            }

            public void Leave()
            {
                B.SetSystem(StoryZoneCatalog.PlayerInKey("study"), StoryValue.From(false));
                D.PostSignal("exit:study");
            }
        }

        static Run Make(int day, string freeBlock, bool firesideDone = false)
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            board.Set("day", day);
            if (firesideDone) board.Set("d2.fireside_done", true);
            board.SetSystem(FreeTime.ActiveKey, StoryValue.From(freeBlock));
            var actor = new FakeActor { LineDuration = 1, ThinkDuration = 1, PlayerDistance = 1f };
            var d = new Director(lib, board, actor) { AutoRunStory = false };
            return new Run { A = actor, B = board, D = d };
        }

        [Test]
        public void Day1EnteringTheStudyIsOnlyAThought()
        {
            var run = Make(1, "d1_afternoon");
            run.Enter();
            run.For(5);
            CollectionAssert.Contains(run.A.Log, "think L_r_think_study_private");
            CollectionAssert.DoesNotContain(run.A.Log, "say L_r_study_need", "never blocks");
        }

        [Test]
        public void Day2MorningIsStillHerPrivateRoom()
        {
            var run = Make(2, "d2_morning");
            run.Enter();
            run.For(5);
            CollectionAssert.Contains(run.A.Log, "think L_r_think_study_private");
            CollectionAssert.DoesNotContain(run.A.Log, "think L_r_think_study_resting");
        }

        [Test]
        public void Day2AfternoonSheIsRestingAndWalksAnIntruderOut()
        {
            var run = Make(2, "d2_afternoon");
            run.Enter();
            run.For(1);
            CollectionAssert.Contains(run.A.Log, "think L_r_think_study_resting");
            CollectionAssert.DoesNotContain(run.A.Log, "think L_r_think_study_private");
            run.For(8);
            CollectionAssert.Contains(run.A.Log, "pose sit study_room", "she sits at her desk");
            CollectionAssert.Contains(run.A.Log, "say L_r_study_need");
            CollectionAssert.Contains(run.A.Log, "goto living_room", "she leads the player out");
            CollectionAssert.Contains(run.A.Log, "say L_r_study_rest");
            Assert.AreEqual(0f, run.B.GetFloat("suspicion"), 1e-4f, "no suspicion");
            Assert.AreEqual(10f, run.B.GetFloat("detection"), 1e-4f, "detection +10 (the state model zeroes it on Day 1-2)");

            // Just a glance (out again within 3 s): the thought only.
            var glance = Make(2, "d2_afternoon");
            glance.Enter();
            glance.For(1);
            glance.Leave();
            glance.For(6);
            CollectionAssert.Contains(glance.A.Log, "think L_r_think_study_resting");
            CollectionAssert.DoesNotContain(glance.A.Log, "say L_r_study_need");
        }

        [Test]
        public void FromTheNightOnTheStudyIsOpen()
        {
            var night = Make(2, "", firesideDone: true);
            night.Enter();
            night.For(5);
            Assert.IsFalse(night.A.Log.Any(e => e.StartsWith("think L_r_think_study")), "D2-06 on: the investigation needs the study");

            var free = Make(3, "");
            free.Enter();
            free.For(5);
            Assert.IsFalse(free.A.Log.Any(e => e.StartsWith("think L_r_think_study")), "free mode: no thought");
        }
    }

    /// <summary>R1: the shipped day1.story / day2.story follow Pacing_Plan (structure, signals, free-time blocks).</summary>
    public class R1ShippedTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        static string Read(string relative) => File.ReadAllText(Path.Combine(DataFolder, relative));

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", Read("Scripts/reactions.story"));
            lib.AddScript("day1.story", Read("Scripts/day1.story"));
            lib.AddScript("day2.story", Read("Scripts/day2.story"));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        static T Single<T>(StoryLibrary lib, string task) where T : Step => lib.Find(task).Steps.OfType<T>().Single();

        [Test]
        public void TheThreeFreeTimeBlocksMatchThePlan()
        {
            var lib = LoadShipped();
            var d1 = Single<FreeTimeStep>(lib, "d1_afternoon");
            Assert.AreEqual((14.5f, 17.5f, "sheep_pen", "tend_sheep"), (d1.From, d1.To, d1.At, d1.Activity));
            var am = Single<FreeTimeStep>(lib, "d2_morning");
            Assert.AreEqual((8.5f, 10.5f, "sheep_pen", "feed"), (am.From, am.To, am.At, am.Activity));
            var pm = Single<FreeTimeStep>(lib, "d2_afternoon");
            Assert.AreEqual((12f, 18f, "study_room", "rest"), (pm.From, pm.To, pm.At, pm.Activity));
            Assert.AreEqual("study", pm.NoContactZone, "walking into the study is an intrusion, not finding her");
            foreach (var ft in new[] { d1, am, pm })
            {
                Assert.IsNotNull(lib.Find(ft.OnContact), ft.Id);
                Assert.IsNotNull(lib.Find(ft.OnTimeout), ft.Id);
                Assert.IsTrue(lib.Find(ft.OnContact).Steps.OfType<RewardStep>().Any(r => r.Key == "affection" && r.Amount == 1), "found early: affection +1");
            }
            // The next beats follow the blocks.
            StringAssert.Contains("d1.afternoon_done", lib.Find("d1_tea").When.ToString());
            StringAssert.Contains("d2.morning_done", lib.Find("d2_sheep").When.ToString());
            StringAssert.Contains("d2.afternoon_done", lib.Find("d2_fireside").When.ToString());
        }

        [Test]
        public void Day1RouteChoresAndSowingFollowThePlan()
        {
            var lib = LoadShipped();
            var walk = lib.Find("d1_walk").Steps.OfType<LeadStep>().ToList();
            CollectionAssert.AreEqual(new[] { "sheep_fence", "farm_junction", "farm_field" }, walk.Select(l => l.PointId).ToArray());
            CollectionAssert.AreEqual(new[] { false, true, false }, walk.Select(l => l.Via).ToArray());
            // R1: off the D1-04 walk to the field. (R2-P1 puts it back on the D1-09 walk home: stargaze_return -> farmhouse_door.)
            Assert.IsFalse(lib.Find("d1_walk").Steps.Any(st => st is LeadStep l && l.PointId == "farmhouse_door"), "farmhouse_door is off the D1-04 route");

            // K-B: the chores / field beats are teach steps (skip themselves when already done).
            var plants = lib.Find("d1_chores").Steps.OfType<TeachStep>()
                .Where(w => w.WaitPattern.Contains("water_houseplant")).ToList();
            Assert.AreEqual(1, plants.Count, "the plants are optional: one wait with a timeout");
            Assert.AreEqual(20f, plants[0].Timeout);
            Assert.IsEmpty(plants[0].Nudge, "no nagging");
            Assert.IsFalse(plants[0].Must, "optional: she never waits forever");

            var sow = lib.Find("d1_field").Steps.OfType<TeachStep>().Where(w => w.WaitPattern.Contains("sowed")).ToList();
            Assert.IsNotEmpty(sow);
            Assert.IsTrue(sow.All(w => w.Needs.Length == 1), "one crop (any sowed:*) is enough");

            var stars = lib.Find("d1_stars").Steps;
            // D3-A: the one flow speed (no speed of its own) until she has finished (cap 03:00, may pass midnight); no jump to 23:00 afterwards.
            var flow = stars.OfType<ClockStep>().Single(c => c.Mode == ClockStep.Kind.Flow);
            Assert.AreEqual(3f, flow.Until.Value, 1e-4f);
            Assert.LessOrEqual(flow.MinutesPerSecond, 0f, "no own speed: StoryClock.FlowMinutesPerSecond (NpcStatsConfig freeClockMinPerSec)");
            Assert.IsFalse(stars.OfType<ClockStep>().Any(c => c.Mode == ClockStep.Kind.Jump && c.Hour == 23f));
        }

        [Test]
        public void Day2UsesTheSummarySignalsAndRaisesDayStart()
        {
            var lib = LoadShipped();
            Assert.IsTrue(lib.Find("d2_wake").Steps.OfType<EmitStep>().Any(e => e.Signal == "day_start:2"));
            Assert.IsFalse(lib.Find("d2_wake").Steps.OfType<GotoStep>().Any(g => g.PointId == "sheep_pen"), "the morning block walks her there");

            var harvest = lib.Find("d2_harvest").Steps;
            Assert.IsTrue(harvest.OfType<LeadStep>().All(l => l.Require == null), "no 'both in hand' check any more");
            StringAssert.Contains("seen.task_done.harvest", harvest.OfType<IfStep>().First().Condition.ToString(), "already harvested -> skip the lesson");
            Assert.IsFalse(lib.Lines.Contains("L_d2_need_both"));

            // K-B: cooking beats are teach steps; the table beat keeps its wait_until.
            string lunch = string.Join(" | ", lib.Find("d2_lunch").Steps.OfType<WaitUntilStep>().Select(w => w.Condition.ToString())
                .Concat(lib.Find("d2_lunch").Steps.OfType<TeachStep>().Select(t => t.WaitPattern)));
            StringAssert.Contains("task_done:cook_soup", lunch);
            StringAssert.Contains("seen.served.dish", lunch);
            foreach (var old in new[] { "pot_added", "stirred", "served.plate", "stove_on" })
                StringAssert.DoesNotContain(old, lunch);
            // S6: the only wait_signal left is the VR anchor answer (anchor:ready:lunch)
            Assert.IsFalse(lib.Find("d2_lunch").Steps.OfType<WaitSignalStep>().Any(w => !w.Pattern.StartsWith("anchor:ready:")), "no wait_signal stove_on");
            Assert.IsTrue(lib.Find("d2_lunch").Steps.OfType<ClockStep>().Any(c => c.Mode == ClockStep.Kind.Jump && c.Hour == 12f), "D3-A: lunch ends at 12:00");

            var fire = lib.Find("d2_fireside").Steps.OfType<IfStep>().Select(i => i.Condition.ToString()).ToList();
            // S5 (V0.2): the fireside no longer lists the chores of the two days.
            Assert.IsFalse(fire.Any(c => c.Contains("harvest")));
        }

        // ------------------------------------------------------------------ through the director

        sealed class Run
        {
            public FakeActor A;
            public Blackboard B;
            public Director D;
            public FakeClock C;

            public void For(double seconds)
            {
                double end = A.Now + seconds;
                while (A.Now < end - 1e-9)
                {
                    A.Now += 0.25;
                    if (C.Flowing) C.Hour = (C.Hour + C.MinutesPerSecond / 60f * 0.25f) % 24f;
                    D.Tick();
                }
            }
        }

        static Run JumpTo(string task, float hour)
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1, ThinkDuration = 1, PlayerDistance = 20f };
            var clock = new FakeClock { Hour = hour };
            var d = new Director(lib, board, actor) { Clock = new StoryClock(clock) };
            board.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(true));
            Assert.IsNotNull(d.JumpToTask(task));
            return new Run { A = actor, B = board, D = d, C = clock };
        }

        [Test]
        public void Day1AfternoonFoundEarlyGoesToTeaAt1730()
        {
            var run = JumpTo("d1_afternoon", 13f);
            run.For(10);
            Assert.AreEqual("d1_afternoon", run.B.GetString(FreeTime.ActiveKey));
            Assert.IsTrue(run.C.Flowing);
            run.B.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(false));
            run.A.PlayerDistance = 2f;
            run.For(6);
            CollectionAssert.Contains(run.A.Log, "say L_d1_free_found");
            Assert.IsTrue(run.B.GetBool("did.found_d1"));
            Assert.AreEqual("d1_tea", run.D.Story.Task?.Id);
            CollectionAssert.Contains(run.C.Log, "jump 17.5 3", "the tea beat jumps to its nominal hour");
            CollectionAssert.Contains(run.A.Log, "say L_d1_echo_found");
        }

        [Test]
        public void Day2MorningTimeOutSeeksThePlayerThenTheSheep()
        {
            var run = JumpTo("d2_morning", 8.5f);
            run.For(125);
            Assert.AreEqual(10.5f, run.C.Hour, 0.02f);
            Assert.IsTrue(run.A.Log.Contains("approach player 2.5"));
            CollectionAssert.Contains(run.A.Log, "say L_d2_free_invite_am");
            run.For(3);
            Assert.AreEqual("d2_sheep", run.D.Story.Task?.Id);
            Assert.IsFalse(run.B.GetBool("did.found_d2_am"));
            CollectionAssert.DoesNotContain(run.A.Log, "say L_d2_echo_found");
            Assert.Less(run.B.GetInt("day"), 3, "no Day 3 by accident");
            Assert.IsFalse(run.B.GetBool(StoryMode.FreeKey));
        }
    }
}
