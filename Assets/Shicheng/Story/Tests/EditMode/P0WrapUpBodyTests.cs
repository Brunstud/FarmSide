using System.IO;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P0 wrap-up B2: pose / hold / release / receive commands, sleep rules, Day 1 wiring.</summary>
    public class P0WrapUpBodyTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        static ParseResult Parse(string body) => StoryParser.Parse("task t\n" + body + "\nend\n", "t.story");

        static T Single<T>(string body) where T : Step
        {
            var r = Parse(body);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Errors));
            return (T)r.Tasks[0].Steps.Single();
        }

        // ------------------------------------------------------------------ parser

        [Test]
        public void PoseHoldReleaseReceiveParse()
        {
            var sit = Single<PoseStep>("pose sit at=dining_table");
            Assert.AreEqual(NpcPose.Sit, sit.Pose);
            Assert.AreEqual("dining_table", sit.PointId);
            Assert.AreEqual(NpcPose.Lie, Single<PoseStep>("pose lie").Pose);
            Assert.IsNull(Single<PoseStep>("pose stand").PointId);

            var hold = Single<HoldStep>("hold tea_cup hand=left");
            Assert.AreEqual("tea_cup", hold.Prop);
            Assert.AreEqual(NpcHand.Left, hold.Hand);
            Assert.AreEqual(NpcHands.Dominant, Single<HoldStep>("hold Props/Cup").Hand);   // V0.2 B04: left-handed by default
            Assert.IsNull(Single<ReleaseStep>("release").Hand);
            Assert.AreEqual(NpcHand.Right, Single<ReleaseStep>("release hand=right").Hand);
            Assert.IsNull(Single<ReleaseStep>("release hand=both").Hand);

            var r1 = StoryParser.Parse("line L_x \"Here~\"\ntask t\n  receive tea_cup timeout=40 else=L_x nudges=2 must\nend\n", "t.story");
            Assert.IsFalse(r1.HasErrors, string.Join("\n", r1.Errors));
            var rec = (ReceiveStep)r1.Tasks[0].Steps[0];
            Assert.AreEqual("tea_cup", rec.ItemId);
            Assert.AreEqual(40f, rec.Timeout);
            Assert.AreEqual("L_x", rec.ElseLine);
            Assert.IsTrue(rec.Must);
            Assert.AreEqual("gift:tea_cup", rec.WaitPattern);

            var r2 = StoryParser.Parse("line L_x \"Here~\"\ntask t\n  receive tea_cup 30 L_x hand=left\nend\n", "t.story");
            Assert.IsFalse(r2.HasErrors, string.Join("\n", r2.Errors));
            var pos = (ReceiveStep)r2.Tasks[0].Steps[0];
            Assert.AreEqual(30f, pos.Timeout);
            Assert.AreEqual("L_x", pos.ElseLine);
            Assert.AreEqual(NpcHand.Left, pos.Hand);
            Assert.IsFalse(pos.Must);
        }

        [TestCase("pose dance")]
        [TestCase("pose stand at=chair")]
        [TestCase("pose sit where=chair")]
        [TestCase("hold")]
        [TestCase("hold cup hand=middle")]
        [TestCase("release cup")]
        [TestCase("receive")]
        [TestCase("receive tea_cup else=L_x")]
        [TestCase("receive tea_cup hand=up")]
        public void BadBodyCommandsAreErrors(string line)
        {
            Assert.IsTrue(Parse(line).HasErrors, line);
        }

        // ------------------------------------------------------------------ pose

        [Test]
        public void PoseAtAPointWalksThereThenSitsAndWaitsForTheBody()
        {
            var lib = Load("task t\n  pose sit at=dining_table\n  set done true\nend\nvar done false\n");
            var actor = new FakeActor { PoseDuration = 1.0, StatusAfterMoveCommand = MoveStatus.Moving };
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            CollectionAssert.Contains(actor.Log, "goto dining_table");
            CollectionAssert.DoesNotContain(actor.Log, "pose sit dining_table");

            actor.MoveStatus = MoveStatus.Arrived;
            TickAt(runner, actor, 1);
            CollectionAssert.Contains(actor.Log, "pose sit dining_table");
            Assert.IsFalse(board.GetBool("done"), "still sitting down");
            TickAt(runner, actor, 2.1);
            Assert.IsTrue(board.GetBool("done"));
            Assert.AreEqual(NpcPose.Sit, actor.Pose);
        }

        [Test]
        public void PoseIsSkippedWhenAlreadyInIt()
        {
            var lib = Load("task t\n  pose sit at=dining_table\n  pose stand\n  pose stand\nend\n");
            var actor = new FakeActor { Pose = NpcPose.Sit };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            Assert.AreEqual(RunnerState.Finished, runner.State);
            Assert.AreEqual(1, actor.Log.Count(l => l.StartsWith("pose")), "only the first stand does something");
            CollectionAssert.DoesNotContain(actor.Log, "goto dining_table");
        }

        [Test]
        public void UnreachablePoseSitsWhereSheStands()
        {
            var lib = Load("task t\n  pose lie at=stargazing_kuri\nend\n");
            var actor = new FakeActor { StatusAfterMoveCommand = MoveStatus.Unreachable };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            runner.UnreachableTimeout = 5f;
            TickAt(runner, actor, 0);
            TickAt(runner, actor, 6);
            CollectionAssert.Contains(actor.Log, "pose lie");
            Assert.IsTrue(Warnings.Any(w => w.Contains("not reached")));
        }

        // ------------------------------------------------------------------ hold / receive

        [Test]
        public void HoldAndReleaseUseTheHands()
        {
            // V0.2 B04: "hold" without hand= is her dominant (left) hand
            var lib = Load("task t\n  hold tea_cup\n  hold flower hand=right\n  release hand=left\n  release\nend\n");
            var actor = new FakeActor();
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            CollectionAssert.AreEqual(new[] { "hold tea_cup left", "hold flower right", "release left", "release right" },
                actor.Log.Where(l => l.StartsWith("hold") || l.StartsWith("release")).ToArray());
        }

        [Test]
        public void ReceiveWaitsForTheGiftNudgesAndWithMustKeepsWaiting()
        {
            var lib = Load("line L_give \"I'm right here~\"\ntask t\n  receive tea_cup timeout=10 else=L_give nudges=1 must\n  set done true\nend\nvar done false\n");
            var actor = new FakeActor { LineDuration = 1 };
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var d = new Director(lib, board, actor) { AutoRunStory = false };
            d.StartTaskById("t");
            d.Tick();
            CollectionAssert.Contains(actor.Log, "receive tea_cup left");   // V0.2 B04: left-handed by default
            Assert.AreEqual("tea_cup", actor.Receiving);

            actor.Now = 10.5; d.Tick();
            Assert.AreEqual(1, actor.Count("say L_give"));
            actor.Now = 30; d.Tick();
            actor.Now = 60; d.Tick();
            Assert.IsFalse(board.GetBool("done"), "must: still waiting after the last nudge");
            Assert.AreEqual(1, actor.Count("say L_give"));

            d.PostSignal("gift:flower");
            d.Tick();
            Assert.IsFalse(board.GetBool("done"), "another item does not count");
            d.PostSignal("gift:tea_cup");
            d.Tick();
            Assert.IsTrue(board.GetBool("done"));
            Assert.IsNull(actor.Receiving);
            CollectionAssert.Contains(actor.Log, "receive end");
            Assert.IsTrue(board.GetBool("seen.gift.tea_cup"));
        }

        [Test]
        public void ReceiveWithoutMustContinuesAfterTheNudges()
        {
            var lib = Load("task t\n  receive tea_cup timeout=5\n  set done true\nend\nvar done false\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            TickAt(runner, actor, 5.1);
            Assert.IsTrue(board.GetBool("done"));
        }

        [Test]
        public void DebugPanelSatisfiesReceiveWithTheGiftSignal()
        {
            var lib = Load("task t\n  receive tea_cup\nend\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = new Director(lib, board, actor) { AutoRunStory = false };
            d.StartTaskById("t");
            d.Tick();
            var need = WaitInspector.Current(d);
            Assert.AreEqual(WaitKind.Signal, need.Kind);
            Assert.AreEqual("gift:tea_cup", need.Satisfy.Single().Signal);
            var catalog = SignalCatalog.FromLibrary(lib);
            Assert.IsTrue(catalog.Uses.Any(u => u.Kind == SignalUseKind.Receive && u.Signal == "gift:tea_cup"));
        }

        // ------------------------------------------------------------------ sleep rules

        [TestCase(21.9f, false, false, false, SleepDecision.TooEarly)]
        [TestCase(22.0f, false, false, false, SleepDecision.Sleep)]
        [TestCase(2.0f, false, false, false, SleepDecision.Sleep)]
        [TestCase(15f, false, true, false, SleepDecision.Sleep)]
        [TestCase(23f, true, false, false, SleepDecision.Locked)]
        [TestCase(23f, true, false, true, SleepDecision.Sleep)]
        [TestCase(10f, false, false, true, SleepDecision.Sleep)]
        public void SleepDecisions(float hour, bool locked, bool allowed, bool forced, SleepDecision expected)
        {
            var board = new Blackboard();
            board.Set(SleepRules.LockedKey, locked);
            board.Set(SleepRules.AllowedKey, allowed);
            Assert.AreEqual(expected, SleepRules.Decide(false, forced, hour, board));
            Assert.AreEqual(SleepDecision.Busy, SleepRules.Decide(true, true, hour, board));
        }

        [Test]
        public void SleepAddsADayAndWakesAtHalfPastEight()
        {
            var board = new Blackboard();
            Assert.AreEqual(2, SleepRules.NextDay(board), "day starts at 1");
            board.Set("day", 2);
            Assert.AreEqual(3, SleepRules.NextDay(board));
            Assert.AreEqual(10.5f, SleepRules.HoursUntilWake(22f), 1e-4f);
            Assert.AreEqual(24f, SleepRules.HoursUntilWake(8.5f), 1e-4f, "at 08:30 it is the next morning");
        }

        // ------------------------------------------------------------------ Day 1

        static StoryLibrary Day1()
        {
            var lib = new StoryLibrary();
            lib.AddScript("day1.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/day1.story")));
            lib.AddScript("reactions.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/reactions.story")));
            lib.LoadLines(File.ReadAllText(Path.Combine(DataFolder, "lines.csv")), "lines.csv");
            return lib;
        }

        [Test]
        public void Day1TeaSitsAndReceivesTheCupAndStargazingLiesDown()
        {
            var lib = Day1();
            Assert.IsFalse(lib.HasErrors, string.Join("\n", lib.Issues));
            var tea = lib.Find("d1_tea");
            var sit = tea.Steps.OfType<PoseStep>().First();
            Assert.AreEqual(NpcPose.Sit, sit.Pose);
            Assert.AreEqual("dining_table", sit.PointId);
            var receive = tea.Steps.OfType<ReceiveStep>().Single();
            Assert.AreEqual("tea_cup", receive.ItemId);
            Assert.IsTrue(receive.Must);
            Assert.IsTrue(tea.Steps.OfType<ReleaseStep>().Any());
            Assert.AreEqual(NpcPose.Stand, tea.Steps.OfType<PoseStep>().Last().Pose);
            Assert.IsFalse(tea.Steps.OfType<AnimStep>().Any(a => a.Tag == "sit" || a.Tag == "receive" || a.Tag == "stand"));

            var stars = lib.Find("d1_stars");
            var lie = stars.Steps.OfType<PoseStep>().First();
            Assert.AreEqual(NpcPose.Lie, lie.Pose);
            Assert.AreEqual("stargazing_kuri", lie.PointId);
            Assert.IsNotNull(lib.Find("react_bed_early"));
        }

        [Test]
        public void Day1BedtimeWaitsForTheSleepTransitionOrSkipsWhenAlreadySlept()
        {
            var lib = Day1();
            var actor = new FakeActor();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var d = new Director(lib, board, actor) { AutoRunStory = false, AutoRunReactions = false };

            // Not slept yet: drowsiness, then the sleep transition raises player_awake after setting day 2.
            d.StartTaskById("d1_bedtime");
            d.Tick();
            d.PostSignal("player_in_bed");
            actor.Now = 1; d.Tick();
            actor.Now = 2; d.Tick();
            Assert.IsTrue(d.Story.IsActive, "waits for player_awake");
            board.Set("day", 2);   // SleepController (runtime) while the screen is black
            d.PostSignal("player_awake");
            actor.Now = 3; d.Tick();
            Assert.IsTrue(board.GetBool("d1.done"));
            Assert.AreEqual(2, board.GetInt("day"));

            // Already asleep during the good night (day is 2): no drowsiness.
            var board2 = new Blackboard();
            lib.ApplyDefaults(board2);
            board2.Set("day", 2);
            var actor2 = new FakeActor();
            var d2 = new Director(lib, board2, actor2) { AutoRunStory = false, AutoRunReactions = false };
            d2.StartTaskById("d1_bedtime");
            d2.Tick();
            Assert.IsTrue(board2.GetBool("d1.done"));
            Assert.AreEqual(2, board2.GetInt("day"));
        }

        [Test]
        public void Day1BedtimeFallsBackToDayTwoWithoutASleepTransition()
        {
            var lib = Day1();
            var actor = new FakeActor();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var d = new Director(lib, board, actor) { AutoRunStory = false, AutoRunReactions = false };
            d.StartTaskById("d1_bedtime");
            d.Tick();
            d.PostSignal("player_in_bed");
            for (double t = 1; t < 200; t += 1) { actor.Now = t; d.Tick(); }
            Assert.IsTrue(board.GetBool("d1.done"));
            Assert.AreEqual(2, board.GetInt("day"));
        }
    }
}
