using System.Collections.Generic;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    // ====================================================================== lesson: runtime

    public class LessonTests : StoryTestBase
    {
        const string Water =
            "lesson water_crops\n" +
            "  intro L_in \"[fun]start\"\n" +
            "  demo water field_a 4\n" +
            "  stay_near player 3\n" +
            "  expect watered:field_b timeout=10 hint=L_hint \"[think]hint\" max_hints=2\n" +
            "  on_wrong watered:field_a say=L_wrong \"[sad]wrong\"\n" +
            "  praise L_good \"[joy]good\"\n" +
            "  fail_soft L_skip \"[fun]skip\"\n" +
            "end\n";

        sealed class Fixture
        {
            public FakeActor Actor;
            public Blackboard Board;
            public TaskRunner Runner;
            public double T;
            public readonly List<string> Emitted = new List<string>();
        }

        Fixture Start(string script = Water, string taskId = "water_crops", float playerDistance = 2f)
        {
            var f = new Fixture
            {
                Actor = new FakeActor { PlayerDistance = playerDistance },
                Board = new Blackboard(),
            };
            var lib = Load(script);
            lib.ApplyDefaults(f.Board);
            f.Runner = new TaskRunner(lib, f.Board, f.Actor) { BufferWhilePaused = true };
            f.Runner.Emitted += f.Emitted.Add;
            f.Runner.Start(lib.Find(taskId));
            return f;
        }

        /// <summary>Tick every 0.25 s of fake time for the given number of seconds.</summary>
        static void Run(Fixture f, double seconds)
        {
            double end = f.T + seconds;
            while (f.T < end - 1e-9)
            {
                f.T += 0.25;
                f.Actor.Now = f.T;
                f.Runner.Tick();
            }
        }

        static void RunToExpect(Fixture f)
        {
            for (int i = 0; i < 200 && !(f.Runner.CurrentStep is LessonExpectStep); i++) Run(f, 0.25);
            Assert.IsInstanceOf<LessonExpectStep>(f.Runner.CurrentStep, "the lesson reached its expect step");
        }

        static int Hints(Fixture f) => f.Board.GetInt("lesson.water_crops.hints");
        static int Wrong(Fixture f) => f.Board.GetInt("lesson.water_crops.wrong");
        static bool Helped(Fixture f) => f.Board.GetBool("lesson.water_crops.helped");
        static bool Done(Fixture f) => f.Board.GetBool("lesson.water_crops.done");

        [Test]
        public void ExpectedSignalSucceedsAtOnce()
        {
            var f = Start();
            RunToExpect(f);
            StringAssert.Contains("expect watered:field_b", f.Runner.WaitReason);
            Assert.IsFalse(Done(f));

            f.Runner.PostSignal("watered:field_b");
            Run(f, 4);
            Assert.AreEqual(RunnerState.Finished, f.Runner.State);
            Assert.IsTrue(Done(f));
            Assert.IsFalse(Helped(f));
            Assert.AreEqual(0, Hints(f));
            Assert.AreEqual(0, Wrong(f));
            Assert.Greater(f.Board.GetFloat("lesson.water_crops.seconds"), 0f);
            Assert.AreEqual(1, f.Actor.Count("say L_good"));
            Assert.AreEqual(0, f.Actor.Count("say L_skip"));
            CollectionAssert.Contains(f.Emitted, "lesson_done:water_crops");
        }

        [Test]
        public void WrongAnswerIsCorrectedGentlyAndTheWaitContinues()
        {
            var f = Start();
            RunToExpect(f);

            f.Runner.PostSignal("watered:field_a");
            Run(f, 0.5);
            Assert.AreEqual(1, Wrong(f));
            Assert.AreEqual(1, f.Actor.Count("say L_wrong"));
            Run(f, 3);   // the correction is over
            Assert.AreEqual(RunnerState.Running, f.Runner.State);
            Assert.IsInstanceOf<LessonExpectStep>(f.Runner.CurrentStep, "a wrong answer never ends the lesson");

            f.Runner.PostSignal("watered:field_b");
            Run(f, 4);
            Assert.AreEqual(RunnerState.Finished, f.Runner.State);
            Assert.IsFalse(Helped(f));
            Assert.AreEqual(1, Wrong(f));
            Assert.AreEqual(0, Hints(f));
            Assert.AreEqual(0, f.Actor.Count("say L_skip"));
        }

        [Test]
        public void HintsRunOutThenShePicksUpTheTaskAndTheStoryGoesOn()
        {
            var f = Start();
            Run(f, 70);   // the player does nothing

            Assert.AreEqual(RunnerState.Finished, f.Runner.State, "never stuck");
            Assert.AreEqual(2, Hints(f));
            Assert.AreEqual(2, f.Actor.Count("say L_hint"));
            Assert.IsTrue(Helped(f));
            Assert.AreEqual(1, f.Actor.Count("say L_skip"));
            Assert.AreEqual(2, f.Actor.Count("goto field_a"), "demo + the same action again");
            Assert.AreEqual(2, f.Actor.Count("act water 4"));
            Assert.AreEqual(0, f.Actor.Count("say L_good"), "no praise when she helped");
            Assert.IsTrue(Done(f));
            CollectionAssert.Contains(f.Emitted, "lesson_done:water_crops");
        }

        [Test]
        public void InterruptionAndResumeKeepTheLessonProgress()
        {
            var f = Start();
            RunToExpect(f);
            Run(f, 12.75);   // first hint said and over
            Assert.AreEqual(1, Hints(f));

            Assert.IsTrue(f.Runner.Pause());
            f.Runner.PostSignal("watered:field_a");   // a mistake while she is busy elsewhere (buffered)
            Assert.IsTrue(f.Runner.Resume());
            Run(f, 3);
            Assert.AreEqual(1, Wrong(f), "the buffered wrong signal is answered after the resume");
            Assert.AreEqual(1, Hints(f), "hints are not reset by the interruption");

            Run(f, 80);
            Assert.AreEqual(RunnerState.Finished, f.Runner.State);
            Assert.AreEqual(2, f.Actor.Count("say L_hint"), "only one more hint is left (max_hints=2)");
            Assert.IsTrue(Helped(f));
        }

        [Test]
        public void BufferedSuccessSignalWhilePausedCompletesTheLesson()
        {
            var f = Start();
            RunToExpect(f);
            f.Runner.Pause();
            f.Runner.PostSignal("watered:field_b");
            f.Runner.Resume();
            Run(f, 4);
            Assert.AreEqual(RunnerState.Finished, f.Runner.State);
            Assert.IsFalse(Helped(f));
            Assert.AreEqual(1, f.Actor.Count("say L_good"));
        }

        [Test]
        public void StayNearWalksToThePlayerWithoutResettingTheWait()
        {
            var f = Start();
            RunToExpect(f);
            double expectStart = f.T;
            f.Actor.StatusAfterMoveCommand = MoveStatus.Moving;

            f.Actor.PlayerDistance = 8f;   // the player walked away
            Run(f, 0.5);
            Assert.AreEqual(1, f.Actor.Count("approach player 2"));
            Run(f, 2);
            Assert.AreEqual(1, f.Actor.Count("approach player 2"), "one walk, not one command per frame");

            f.Actor.MoveStatus = MoveStatus.Arrived;
            int faces = f.Actor.Count("face player");
            Run(f, 0.5);
            Assert.Greater(f.Actor.Count("face player"), faces, "she turns to the player when she arrives");

            // The hint still comes 10 s after the wait began: following did not restart anything.
            Run(f, expectStart + 10.5 - f.T);
            Assert.AreEqual(1, f.Actor.Count("say L_hint"));
            Assert.AreEqual(1, Hints(f));
            Assert.IsInstanceOf<LessonExpectStep>(f.Runner.CurrentStep);
        }

        [Test]
        public void StayNearDoesNothingWhileThePlayerIsClose()
        {
            var f = Start();
            RunToExpect(f);
            f.Actor.PlayerDistance = 3.2f;   // inside range + margin
            Run(f, 3);
            Assert.AreEqual(0, f.Actor.Count("approach player 2"));
            f.Actor.PathDistance = 6f;       // the straight line says close, the walking path says far
            Run(f, 0.5);
            Assert.AreEqual(1, f.Actor.Count("approach player 2"), "stay_near uses the walking distance");
        }

        [Test]
        public void StepsAfterExpectRunAfterTheBranchAndBeforeDone()
        {
            var f = Start(
                "lesson l7\n" +
                "  expect a:b timeout=0\n" +
                "  praise L_p \"[joy]p\"\n" +
                "  set after true\n" +
                "end\n", "l7");
            Run(f, 1);
            Assert.IsFalse(f.Board.GetBool("after"));
            f.Runner.PostSignal("a:b");
            Run(f, 4);
            Assert.IsTrue(f.Board.GetBool("after"));
            Assert.IsTrue(f.Board.GetBool("lesson.l7.done"));
            Assert.AreEqual(1, f.Actor.Count("say L_p"));
            Assert.AreEqual(0, Hints(f));
        }

        [Test]
        public void LessonWithoutHintLineHelpsAfterTheFirstTimeout()
        {
            var f = Start("lesson l8\n  expect a:b timeout=5\n  fail_soft L_s \"[fun]s\"\nend\n", "l8");
            Run(f, 12);
            Assert.AreEqual(RunnerState.Finished, f.Runner.State);
            Assert.IsTrue(f.Board.GetBool("lesson.l8.helped"));
            Assert.AreEqual(1, f.Actor.Count("say L_s"));
        }
    }

    // ====================================================================== lesson / new commands: parsing

    public class LessonParserTests : StoryTestBase
    {
        const string Water =
            "lesson water_crops time=frozen\n" +
            "  when intro_done and !lesson.water_crops.done\n" +
            "  intro L_in \"[fun]start\"\n" +
            "  demo water field_a 4\n" +
            "  stay_near player 3\n" +
            "  expect watered:field_b timeout=10 hint=L_hint \"[think]hint\" max_hints=2\n" +
            "  on_wrong watered:field_a say=L_wrong \"[sad]wrong\"\n" +
            "  on_wrong item_drop:watering_can say=L_drop \"[think]drop\"\n" +
            "  praise L_good \"[joy]good\"\n" +
            "  fail_soft L_skip \"[fun]skip\"\n" +
            "end\n";

        static bool HasError(ParseResult r, string text) =>
            r.Errors.Exists(e => e.IsError && e.Message.Contains(text));

        [Test]
        public void LessonCompilesToAnOrdinaryTask()
        {
            var lib = Load(Water);
            var t = lib.Find("water_crops");
            Assert.IsTrue(t.IsLesson);
            Assert.IsTrue(t.Once, "lessons are taught once");
            Assert.IsTrue(t.FreezesClock);
            Assert.IsNotNull(t.When);
            Assert.AreEqual(12, t.Steps.Count);
            Assert.IsInstanceOf<LessonBeginStep>(t.Steps[0]);
            Assert.IsInstanceOf<LessonDoneStep>(t.Steps[t.Steps.Count - 1]);

            var expect = (LessonExpectStep)t.Steps.Find(s => s is LessonExpectStep);
            Assert.AreEqual("watered:field_b", expect.Pattern);
            Assert.AreEqual(10f, expect.Timeout, 1e-4f);
            Assert.AreEqual("L_hint", expect.HintLine);
            Assert.AreEqual(2, expect.MaxHints);
            Assert.AreEqual(3f, expect.StayNear, 1e-4f);
            Assert.AreEqual(2, expect.Wrongs.Count);

            foreach (var k in new[] { "done", "hints", "wrong", "seconds", "helped" })
                Assert.IsNotNull(lib.Vars.Find(v => v.Key == "lesson.water_crops." + k), "var lesson.water_crops." + k);
            foreach (var id in new[] { "L_in", "L_hint", "L_wrong", "L_drop", "L_good", "L_skip" })
                Assert.IsTrue(lib.Lines.Contains(id), id + " is defined inline");
            Assert.AreEqual(0, StoryValidator.CountErrors(StoryValidator.Validate(lib)));
        }

        [Test]
        public void LessonErrorsAreReportedWithLines()
        {
            Assert.IsTrue(HasError(StoryParser.Parse("lesson l1\n  intro L_a \"x\"\nend\n", "x.story"), "needs an 'expect"));
            Assert.IsTrue(HasError(StoryParser.Parse("task t\n  expect a:b\nend\n", "x.story"), "only valid inside a lesson"));
            Assert.IsTrue(HasError(StoryParser.Parse("lesson l2\n  expect a:b\n  if x\n  end\nend\n", "x.story"), "not supported inside a lesson"));
            Assert.IsTrue(HasError(StoryParser.Parse("lesson l3\n  expect a:b\n  expect c:d\nend\n", "x.story"), "one 'expect'"));
            Assert.IsTrue(HasError(StoryParser.Parse("lesson Bad_Id\n  expect a:b\nend\n", "x.story"), "lowercase"));
            Assert.IsTrue(HasError(StoryParser.Parse("lesson l4\n  expect a:b\n  intro L_a \"x\"\nend\n", "x.story"), "before 'expect'"));
            Assert.IsTrue(HasError(StoryParser.Parse("lesson l5\n  expect a:b stuff=1\nend\n", "x.story"), "unknown option"));
            Assert.IsTrue(HasError(StoryParser.Parse("lesson l6\n  expect a:b\n  on_wrong c:d\nend\n", "x.story"), "say="));
            Assert.IsTrue(HasError(StoryParser.Parse("lesson l9\n  stay_near player 0\n  expect a:b\nend\n", "x.story"), "bad distance"));

            var missingEnd = StoryParser.Parse("lesson l10\n  expect a:b\ntask t\n  wait 1\nend\n", "x.story");
            Assert.IsTrue(HasError(missingEnd, "lesson 'l10' (line 1) is missing 'end' before the next task"));
        }

        [Test]
        public void ValidatorChecksLessonLineIds()
        {
            var lib = Load("lesson l\n  expect a:b hint=L_nope\n  on_wrong c:d say=L_nope2\nend\n");
            var errors = StoryValidator.Validate(lib).FindAll(e => e.IsError);
            Assert.AreEqual(2, errors.Count, string.Join("\n", errors));
            Assert.IsTrue(errors.Exists(e => e.Message.Contains("L_nope'")));
            Assert.IsTrue(errors.Exists(e => e.Message.Contains("L_nope2")));
        }

        [Test]
        public void LineDirectiveDefinesWithoutPlaying()
        {
            var lib = new StoryLibrary();
            lib.AddScript("x.story",
                "line L_nudge \"[think]nudge\"\n" +
                "task t\n" +
                "  line L_inside \"[joy]inside\"\n" +
                "  wait_player 2 timeout=5 else=L_nudge\n" +
                "  say L_inside\n" +
                "end\n");
            Assert.IsFalse(lib.HasErrors, string.Join("\n", lib.Issues));
            Assert.IsTrue(lib.Lines.Contains("L_nudge"));
            Assert.IsTrue(lib.Lines.Contains("L_inside"));
            Assert.AreEqual(2, lib.Find("t").Steps.Count, "'line' adds no step");
            Assert.AreEqual(0, StoryValidator.CountErrors(StoryValidator.Validate(lib)));

            var bad = StoryParser.Parse("line L-x \"t\"\nline L_y\nline L_z \"\"\n", "y.story");
            Assert.AreEqual(3, bad.Errors.FindAll(e => e.IsError).Count);

            var clash = new StoryLibrary();
            clash.AddScript("a.story", "line L_c \"one\"\n");
            clash.AddScript("b.story", "line L_c \"two\"\n");
            Assert.AreEqual(1, StoryValidator.CountErrors(clash.Issues));
        }

        [Test]
        public void AppearBehindPlayerParsesAndRuns()
        {
            var lib = Load("task t\n  appear behind player 2\n  appear behind player\nend\n");
            var actor = new FakeActor();
            var runner = new TaskRunner(lib, new Blackboard(), actor);
            runner.Start(lib.Find("t"));
            runner.Tick();
            CollectionAssert.AreEqual(new[] { "appear 2", "appear 1.2" }, actor.Log);
            Assert.AreEqual(RunnerState.Finished, runner.State);

            Assert.IsTrue(HasError(StoryParser.Parse("task t\n  appear above player\nend\n", "x"), "only 'appear behind player"));
            Assert.IsTrue(HasError(StoryParser.Parse("task t\n  appear behind player 0.1\nend\n", "x"), "bad distance"));

            var failing = new FakeActor { AppearResult = false };
            var r2 = new TaskRunner(lib, new Blackboard(), failing);
            r2.Start(lib.Find("t"));
            r2.Tick();
            Assert.AreEqual(2, Warnings.Count, "no spot behind the player: warned, the story goes on");
            Assert.AreEqual(RunnerState.Finished, r2.State);
        }
    }

    // ====================================================================== save / load

    public class SaveTests : P3aTestBase
    {
        const string Script =
            "var gold 5\n" +
            "task a priority=story once when go\n" +
            "  set a_done true\n" +
            "end\n" +
            "task b priority=story cooldown=100 when go2\n" +
            "  set b_runs 1\n" +
            "end\n" +
            "task long priority=story once when go3\n" +
            "  wait 1000\n" +
            "end\n";

        sealed class World
        {
            public FakeActor Actor = new FakeActor();
            public Blackboard Board = new Blackboard();
            public NpcStateModel State;
            public RewardBook Rewards;
            public FakeClock Dev = new FakeClock();
            public StoryClock Clock;
            public Director Dir;
        }

        World Make(string script)
        {
            var w = new World();
            var lib = Load(script);
            w.State = new NpcStateModel(new NpcStatsSettings());
            lib.ApplyDefaults(w.Board);
            w.Board.WriteInterceptor = (k, v) => w.State.HandleScriptWrite(k, v, w.Board);
            w.State.WriteTo(w.Board);
            w.Rewards = new RewardBook(new RewardTable(), (k, d) => w.Board.Add(k, d));
            w.Clock = new StoryClock(w.Dev);
            w.Dir = new Director(lib, w.Board, w.Actor) { Clock = w.Clock, Rewards = w.Rewards };
            return w;
        }

        static StorySaveData Capture(World w, bool npc = false) =>
            StorySave.Capture(w.Dir, w.Board, w.State, w.Rewards, w.Clock, npc, new Vector3(1f, 0f, 2f), 30f);

        static void Apply(World w, StorySaveData d) => StorySave.Apply(d, w.Dir, w.Board, w.State, w.Rewards, w.Clock);

        /// <summary>A world in the middle of the day: a done, b on cooldown, 'long' running, stats and clock changed.</summary>
        World MidGame()
        {
            var w = Make(Script);
            w.Clock.SetIdleMode(IdleClockMode.Flow, 0.5f);
            w.Board.Set("go", true);
            TickAt(w.Dir, w.Actor, 0);          // a
            w.Board.Set("go2", true);
            TickAt(w.Dir, w.Actor, 1);          // b (cooldown 100 from t=1)
            w.Board.Set("go2", false);
            w.Board.Set("go3", true);
            TickAt(w.Dir, w.Actor, 2);          // long starts
            TickAt(w.Dir, w.Actor, 30);
            w.Board.Set("name", "小禾");
            w.Board.Set("count", 3);
            w.Board.Set("ratio", 0.25f);
            w.State.Set(NpcStat.Trust, 75f);   // P1: trust starts at 70 (#5) and only grows
            w.State.Set(NpcStat.Suspicion, 12f);
            w.State.Set(NpcStat.Control, 7f);
            w.State.WriteTo(w.Board);
            w.Rewards.OnceGiven.Add("lesson_done:*|lesson_done:water_crops");
            w.Dev.Hour = 13.5f;
            return w;
        }

        [Test]
        public void CheckpointIsCapturedBeforeBodyAndRepeatedApplyIsStable()
        {
            var w = Make(Script);
            StorySaveData checkpoint = null;
            w.Dir.TaskStarting += task =>
            {
                if (task.Id == "a" && checkpoint == null) checkpoint = Capture(w);
            };
            w.Board.Set("day", 2);
            w.Board.Set("go", true);
            TickAt(w.Dir, w.Actor, 0);
            Assert.IsTrue(w.Board.GetBool("a_done"));
            Assert.AreEqual("a", checkpoint.currentStory);
            Assert.AreEqual(2, checkpoint.day);
            Assert.IsFalse(checkpoint.blackboard.Exists(v => v.key == "a_done" && v.value == "true"));
            w.State.Set(NpcStat.Affection, 99, true);
            Apply(w, checkpoint);
            Apply(w, checkpoint);
            Assert.IsFalse(w.Board.GetBool("a_done"));
            Assert.AreEqual(0, w.Dir.Story.Top.Index);
            Assert.AreEqual(checkpoint.stats.Find(v => v.name == "affection").value, w.State.Get(NpcStat.Affection));
        }

        [Test]
        public void SaveThenLoadRoundTrip()
        {
            var w1 = MidGame();
            Assert.AreEqual("long", w1.Dir.Story.Task.Id);
            string json = StorySave.ToJson(Capture(w1, npc: true));

            var w2 = Make(Script);
            w2.Actor.Now = 500;                 // a new session: the clock of the body starts elsewhere
            var data = StorySave.FromJson(json);
            Assert.IsNotNull(data);
            Apply(w2, data);

            Assert.IsTrue(w2.Board.GetBool("a_done"));
            Assert.AreEqual(1, w2.Board.GetInt("b_runs"));
            Assert.AreEqual(5, w2.Board.GetInt("gold"));
            Assert.AreEqual("小禾", w2.Board.GetString("name"));
            Assert.AreEqual(3, w2.Board.GetInt("count"));
            Assert.AreEqual(0.25f, w2.Board.GetFloat("ratio"), 1e-5f);
            Assert.AreEqual(75f, w2.State.Get(NpcStat.Trust), 0.01f);
            Assert.AreEqual(12f, w2.State.Get(NpcStat.Suspicion), 0.01f);
            Assert.AreEqual(7f, w2.State.Get(NpcStat.Control), 0.01f);
            Assert.AreEqual(75f, w2.Board.GetFloat("trust"), 0.01f, "the blackboard mirror follows");

            CollectionAssert.AreEquivalent(new[] { "a" }, w2.Dir.Completed, "finished once tasks only ('long' is still running)");
            var b = w2.Dir.Library.Find("b");
            Assert.AreEqual(71.0, w2.Dir.CooldownLeft(b), 0.5, "cooldown remainder survives, whatever the new session's clock says");
            CollectionAssert.Contains(w2.Rewards.OnceGiven, "lesson_done:*|lesson_done:water_crops");

            Assert.AreEqual(13.5f, w2.Dev.Hour, 1e-4f);
            Assert.AreEqual(IdleClockMode.Flow, w2.Clock.IdleMode);
            Assert.AreEqual(0.5f, w2.Clock.IdleMinutesPerSecond, 1e-4f);

            Assert.IsTrue(data.hasNpc);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), data.npcPosition);
            Assert.AreEqual(30f, data.npcYaw, 1e-4f);

            // The running story task starts again from its first step.
            Assert.AreEqual("long", w2.Dir.Story.Task.Id);
            Assert.AreEqual(0, w2.Dir.Story.Top.Index);

            // A second capture matches the first (stable round trip).
            var again = Capture(w2, npc: true);
            var first = StorySave.FromJson(json);
            Assert.AreEqual(first.completed.Count, again.completed.Count);
            Assert.AreEqual(first.blackboard.Count, again.blackboard.Count);
            for (int i = 0; i < first.blackboard.Count; i++)
            {
                Assert.AreEqual(first.blackboard[i].key, again.blackboard[i].key);
                Assert.AreEqual(first.blackboard[i].value, again.blackboard[i].value, first.blackboard[i].key);
            }
            for (int i = 0; i < first.stats.Count; i++) Assert.AreEqual(first.stats[i].value, again.stats[i].value, 0.01f, first.stats[i].name);
            Assert.AreEqual(first.rewardOnce.Count, again.rewardOnce.Count);
            Assert.AreEqual(first.currentStory, again.currentStory);
            Assert.AreEqual(first.hour, again.hour, 1e-4f);
        }

        [Test]
        public void SavedBlackboardHasScriptKeysOnly()
        {
            var data = Capture(MidGame());
            var keys = data.blackboard.ConvertAll(v => v.key);
            CollectionAssert.Contains(keys, "gold");
            CollectionAssert.Contains(keys, "a_done");
            foreach (var owned in new[] { "trust", "hour", "player_idle", "humming" })
                CollectionAssert.DoesNotContain(keys, owned, owned + " belongs to the state model / clock");
            Assert.AreEqual(NpcStateModel.StatCount, data.stats.Count);
        }

        [Test]
        public void OlderFileWithMissingFieldsLoadsWithDefaults()
        {
            var w = Make(Script);
            w.Board.Set("go", true);
            float trustBefore = w.State.Get(NpcStat.Trust);
            float hourBefore = w.Dev.Hour;
            var data = StorySave.FromJson("{\"version\":1,\"blackboard\":[{\"key\":\"gold\",\"kind\":\"int\",\"value\":\"9\"}]}");
            Assert.IsNotNull(data);
            Assert.DoesNotThrow(() => Apply(w, data));

            Assert.AreEqual(9, w.Board.GetInt("gold"));
            Assert.AreEqual(trustBefore, w.State.Get(NpcStat.Trust), 1e-4f, "no stats in the file: the model keeps its values");
            Assert.AreEqual(0, w.Dir.Completed.Count);
            Assert.AreEqual(hourBefore, w.Dev.Hour, 1e-4f, "no hour in the file: the clock is left alone");
            CollectionAssert.IsEmpty(w.Dev.Log);
            Assert.IsFalse(w.Dir.Story.IsActive);
        }

        [Test]
        public void NewerOrBrokenFilesAreHandled()
        {
            var newer = StorySave.FromJson("{\"version\":99,\"blackboard\":[{\"key\":\"gold\",\"kind\":\"int\",\"value\":\"2\"}],\"somethingNew\":true}");
            Assert.IsNotNull(newer, "read as far as known");
            Assert.AreEqual(1, newer.blackboard.Count);
            Assert.AreEqual(1, Warnings.FindAll(m => m.Contains("newer")).Count);

            Assert.IsNull(StorySave.FromJson("this is not json"));
            Assert.IsNull(StorySave.FromJson(""));
        }

        [Test]
        public void OnceTaskDoesNotRepeatAfterLoading()
        {
            const string once =
                "task intro priority=story once when go\n" +
                "  add runs 1\n" +
                "end\n";
            var w1 = Make(once);
            w1.Board.Set("go", true);
            TickAt(w1.Dir, w1.Actor, 0);
            TickAt(w1.Dir, w1.Actor, 1);
            Assert.AreEqual(1, w1.Board.GetInt("runs"));
            string json = StorySave.ToJson(Capture(w1));

            var w2 = Make(once);
            Apply(w2, StorySave.FromJson(json));
            for (int t = 0; t < 5; t++) TickAt(w2.Dir, w2.Actor, t);
            Assert.AreEqual(1, w2.Board.GetInt("runs"), "the once task is in the completed set");
            Assert.IsFalse(w2.Dir.Story.IsActive);
        }

        [Test]
        public void LessonInProgressRestartsFromItsFirstStepAndLoadedLessonsStayDone()
        {
            const string script =
                "lesson one when !lesson.one.done\n" +
                "  intro L_a \"[joy]a\"\n" +
                "  expect x:y timeout=0\n" +
                "end\n" +
                "lesson two when lesson.one.done and !lesson.two.done\n" +
                "  expect p:q timeout=0\n" +
                "end\n";
            var w1 = Make(script);
            TickAt(w1.Dir, w1.Actor, 0);
            Assert.AreEqual("one", w1.Dir.Story.Task.Id);
            var mid = Capture(w1);
            Assert.AreEqual("one", mid.currentStory);

            // Finish it, then save again: the next session starts with lesson two.
            double time = 0;
            for (; time < 3; time += 0.5) TickAt(w1.Dir, w1.Actor, time + 0.5);   // intro line over, waiting at expect
            Assert.IsInstanceOf<LessonExpectStep>(w1.Dir.Story.CurrentStep);
            w1.Dir.PostSignal("x:y");
            for (; time < 8; time += 0.5) TickAt(w1.Dir, w1.Actor, time + 0.5);
            Assert.IsTrue(w1.Board.GetBool("lesson.one.done"));
            var after = Capture(w1);
            Assert.AreEqual("two", after.currentStory);

            var w2 = Make(script);
            Apply(w2, StorySave.FromJson(StorySave.ToJson(mid)));
            Assert.AreEqual("one", w2.Dir.Story.Task.Id);
            Assert.AreEqual(0, w2.Dir.Story.Top.Index, "restarts from the beginning");
            Assert.IsFalse(w2.Board.GetBool("lesson.one.done"));

            var w3 = Make(script);
            Apply(w3, StorySave.FromJson(StorySave.ToJson(after)));
            CollectionAssert.Contains(w3.Dir.Completed, "one");
            Assert.IsTrue(w3.Board.GetBool("lesson.one.done"));
            Assert.AreEqual("two", w3.Dir.Story.Task.Id);
        }

        [Test]
        public void RewardOnceRecordsSurviveSoTheSameLessonIsNotPaidTwice()
        {
            var w1 = Make(Script);
            var table = RewardTable.Parse("signal,affection,trust,suspicion,once,note\nlesson_done:*,0,5,0,true,x\n", "r.csv", null);
            w1.Rewards.Table = table;
            w1.Rewards.OnSignal("lesson_done:water_crops", 0);
            Assert.AreEqual(1, w1.Rewards.OnceGiven.Count);
            var data = StorySave.FromJson(StorySave.ToJson(Capture(w1)));

            var w2 = Make(Script);
            w2.Rewards.Table = table;
            Apply(w2, data);
            Assert.AreEqual(0, w2.Rewards.OnSignal("lesson_done:water_crops", 1), "already paid before the save");
            Assert.AreEqual(1, w2.Rewards.OnSignal("lesson_done:feed_chickens", 2));
        }
    }
}
