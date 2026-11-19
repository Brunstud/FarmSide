using System.Collections.Generic;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public class RunnerTests : StoryTestBase
    {
        [Test]
        public void StepsRunInOrder()
        {
            var lib = Load(
                "task t\n" +
                "  goto a\n" +
                "  face player\n" +
                "  look player\n" +
                "  say L1\n" +
                "  anim wave\n" +
                "  act water 3\n" +
                "  follow on\n" +
                "  set x 1\n" +
                "  emit done:x\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            var emitted = new List<string>();
            runner.Emitted += emitted.Add;

            TickAt(runner, actor, 0);     // goto (instant) .. say (2 s)
            CollectionAssert.AreEqual(new[] { "goto a", "face player", "look player", "say L1" }, actor.Log);
            Assert.AreEqual(RunnerState.Running, runner.State);

            TickAt(runner, actor, 2.1);   // say done -> anim -> act (3 s)
            TickAt(runner, actor, 4);
            Assert.IsTrue(runner.WaitReason.StartsWith("act water"), runner.WaitReason);
            TickAt(runner, actor, 5.2);   // act done -> follow, set, emit -> finished

            CollectionAssert.AreEqual(new[]
            {
                "goto a", "face player", "look player", "say L1", "anim wave", "act water 3", "end_act", "follow on",
            }, actor.Log);
            Assert.AreEqual(1, board.GetInt("x"));
            CollectionAssert.AreEqual(new[] { "done:x" }, emitted);
            Assert.AreEqual(RunnerState.Finished, runner.State);
        }

        [Test]
        public void IfElseNestingPicksTheRightBranch()
        {
            const string script =
                "task t\n" +
                "  if a\n" +
                "    if b\n" +
                "      set r \"ab\"\n" +
                "    else\n" +
                "      set r \"a\"\n" +
                "    end\n" +
                "  else\n" +
                "    set r \"none\"\n" +
                "  end\n" +
                "  set finished true\n" +
                "end\n";

            string Run(bool a, bool b)
            {
                var lib = Load(script);
                var board = new Blackboard();
                board.Set("a", a);
                board.Set("b", b);
                var actor = new FakeActor();
                var runner = StartTask(lib, "t", actor, board);
                TickAt(runner, actor, 0);
                Assert.AreEqual(RunnerState.Finished, runner.State);
                Assert.IsTrue(board.GetBool("finished"));
                return board.GetString("r");
            }

            Assert.AreEqual("ab", Run(true, true));
            Assert.AreEqual("a", Run(true, false));
            Assert.AreEqual("none", Run(false, true));
            Assert.AreEqual("none", Run(false, false));
        }

        [Test]
        public void WaitPlayerTimeoutSaysElseLineTwiceThenContinues()
        {
            var lib = Load(
                "task t\n" +
                "  wait_player 3 timeout=10 else=L_nudge\n" +
                "  say L_after\n" +
                "end\n");
            var actor = new FakeActor { PlayerDistance = 8f };
            var runner = StartTask(lib, "t", actor, new Blackboard());

            TickAt(runner, actor, 0);
            TickAt(runner, actor, 9.9);
            Assert.AreEqual(0, actor.Count("say L_nudge"));
            TickAt(runner, actor, 10);     // timeout 1 -> nudge 1 (plays 2 s)
            Assert.AreEqual(1, actor.Count("say L_nudge"));
            TickAt(runner, actor, 12.5);   // nudge over: timer restarts at 12.5
            TickAt(runner, actor, 22.4);
            Assert.AreEqual(1, actor.Count("say L_nudge"));
            TickAt(runner, actor, 22.5);   // timeout 2 -> nudge 2
            Assert.AreEqual(2, actor.Count("say L_nudge"));
            TickAt(runner, actor, 25);     // nudge over: timer restarts at 25
            TickAt(runner, actor, 34.9);
            Assert.AreEqual(0, actor.Count("say L_after"));
            TickAt(runner, actor, 35);     // timeout 3: no nudges left -> continue
            Assert.AreEqual(2, actor.Count("say L_nudge"));
            Assert.AreEqual(1, actor.Count("say L_after"));
        }

        [Test]
        public void WaitPlayerEndsWhenThePlayerComesClose()
        {
            var lib = Load(
                "task t\n" +
                "  wait_player 3 timeout=10 else=L_nudge\n" +
                "  set met true\n" +
                "end\n");
            var actor = new FakeActor { PlayerDistance = 8f };
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);

            TickAt(runner, actor, 0);
            TickAt(runner, actor, 10);   // nudge
            actor.PlayerDistance = 2.5f;
            TickAt(runner, actor, 10.5); // close enough, even while the nudge is playing
            Assert.IsTrue(board.GetBool("met"));
            Assert.AreEqual(RunnerState.Finished, runner.State);
        }

        [Test]
        public void WaitSignalMatchesWildcardsAndIgnoresEarlierSignals()
        {
            var lib = Load(
                "task t\n" +
                "  wait_signal enter:field_*\n" +
                "  set got true\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);

            runner.PostSignal("enter:field_a");   // before the step has started: does not count
            TickAt(runner, actor, 0);
            Assert.IsFalse(board.GetBool("got"));

            runner.PostSignal("enter:kitchen");
            TickAt(runner, actor, 1);
            Assert.IsFalse(board.GetBool("got"));
            Assert.AreEqual("wait signal enter:field_*", runner.WaitReason);

            runner.PostSignal("enter:field_b");
            TickAt(runner, actor, 2);
            Assert.IsTrue(board.GetBool("got"));

            Assert.IsTrue(SignalPattern.Match("enter:field_*", "enter:field_"));
            Assert.IsTrue(SignalPattern.Match("*:door_?", "unlock:door_1"));
            Assert.IsFalse(SignalPattern.Match("enter:field_*", "exit:field_a"));
            Assert.IsFalse(SignalPattern.Match("noise", "noise2"));
        }

        [Test]
        public void WaitSignalTimeoutWithElseLine()
        {
            var lib = Load(
                "task t\n" +
                "  wait_signal enter:kitchen timeout=5 else=L_hurry nudges=1\n" +
                "  set late true\n" +
                "end\n");
            var actor = new FakeActor { LineDuration = 1 };
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);

            TickAt(runner, actor, 0);
            TickAt(runner, actor, 5);    // nudge 1/1
            TickAt(runner, actor, 6.5);  // nudge over, timer restarts
            TickAt(runner, actor, 11.5); // second timeout: continue
            Assert.AreEqual(1, actor.Count("say L_hurry"));
            Assert.IsTrue(board.GetBool("late"));
        }

        [Test]
        public void PauseResumeReentersTheCurrentStep()
        {
            var lib = Load(
                "task t\n" +
                "  say L1\n" +
                "  wait 5\n" +
                "  set done true\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            int enters = 0;
            runner.StepEntered += s => enters++;

            TickAt(runner, actor, 0);          // say L1
            actor.Now = 1;
            Assert.IsTrue(runner.Pause());     // interrupts the line
            Assert.AreEqual(1, actor.Count("stop_speaking"));
            TickAt(runner, actor, 50);         // paused: nothing happens
            Assert.AreEqual(RunnerState.Paused, runner.State);
            Assert.AreEqual(1, actor.Count("say L1"));

            Assert.IsTrue(runner.Resume());
            TickAt(runner, actor, 50);         // say L1 again (re-entered)
            Assert.AreEqual(2, actor.Count("say L1"));
            TickAt(runner, actor, 52.5);       // say done -> wait 5 starts at 52.5
            Assert.AreEqual(1, runner.CallStack[0].Index, "now on step #1 (wait)");

            actor.Now = 55;
            runner.Pause();
            runner.Resume();
            TickAt(runner, actor, 56);         // wait re-entered at 56: needs until 61
            TickAt(runner, actor, 60.9);
            Assert.IsFalse(board.GetBool("done"));
            TickAt(runner, actor, 61);
            Assert.IsTrue(board.GetBool("done"));
            Assert.AreEqual(5, enters, "say, say(re), wait, wait(re), set");
        }

        [Test]
        public void AbortExitsTheCurrentStep()
        {
            var lib = Load(
                "task t\n" +
                "  goto far_away\n" +
                "  set reached true\n" +
                "end\n");
            var actor = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving };
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            StoryTask endedTask = null;
            RunnerState endedState = RunnerState.Idle;
            runner.TaskEnded += (task, state) => { endedTask = task; endedState = state; };

            TickAt(runner, actor, 0);
            TickAt(runner, actor, 3);
            Assert.AreEqual(RunnerState.Running, runner.State);

            runner.Abort();
            Assert.AreEqual(RunnerState.Aborted, runner.State);
            Assert.AreEqual("stop", actor.Log[actor.Log.Count - 1], "movement stopped on abort");
            Assert.AreEqual("t", endedTask.Id);
            Assert.AreEqual(RunnerState.Aborted, endedState);
            TickAt(runner, actor, 10);
            Assert.IsFalse(board.GetBool("reached"));
        }

        [Test]
        public void UnreachableTargetIsSkippedAfterTimeout()
        {
            var lib = Load(
                "task t\n" +
                "  goto island\n" +
                "  set after true\n" +
                "end\n");
            var actor = new FakeActor { StatusAfterMoveCommand = MoveStatus.Unreachable };
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);

            TickAt(runner, actor, 0);
            TickAt(runner, actor, 14.9);
            Assert.IsFalse(board.GetBool("after"));
            TickAt(runner, actor, 15);
            Assert.IsTrue(board.GetBool("after"));
            CollectionAssert.Contains(actor.Log, "stop");
            Assert.AreEqual(1, Warnings.Count, string.Join("\n", Warnings));
        }

        [Test]
        public void CallRunsSubTaskAndReturns()
        {
            var lib = Load(
                "task main\n" +
                "  say A\n" +
                "  call sub\n" +
                "  say C\n" +
                "end\n" +
                "task sub priority=routine\n" +
                "  say B\n" +
                "end\n");
            var actor = new FakeActor { LineDuration = 1 };
            var runner = StartTask(lib, "main", actor, new Blackboard());

            TickAt(runner, actor, 0);   // A
            TickAt(runner, actor, 1);   // B (inside sub)
            Assert.AreEqual(2, runner.CallStack.Count);
            Assert.AreEqual("sub", runner.Top.Task.Id);
            TickAt(runner, actor, 2);   // back in main: C
            Assert.AreEqual(1, runner.CallStack.Count);
            TickAt(runner, actor, 3);
            CollectionAssert.AreEqual(new[] { "say A", "say B", "say C" }, actor.Log);
            Assert.AreEqual(RunnerState.Finished, runner.State);
        }

        [Test]
        public void SkipStepMovesOn()
        {
            var lib = Load(
                "task t\n" +
                "  wait 100\n" +
                "  set skipped true\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            Assert.IsTrue(runner.SkipStep());
            TickAt(runner, actor, 1);
            Assert.IsTrue(board.GetBool("skipped"));
        }

        [Test]
        public void UnlockHintAndAddEmitAndWrite()
        {
            var lib = Load(
                "task t\n" +
                "  add day 1\n" +
                "  add day 1\n" +
                "  unlock door_cellar\n" +
                "  hint \"去厨房看看\"\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            var emitted = new List<string>();
            runner.Emitted += emitted.Add;
            TickAt(runner, actor, 0);
            Assert.AreEqual(2, board.GetInt("day"));
            CollectionAssert.AreEqual(new[] { "unlock:door_cellar", "hint:去厨房看看" }, emitted);
        }
    }

    public class SchedulerTests : StoryTestBase
    {
        [Test]
        public void RunsEligibleStoryTasksInOrderOnce()
        {
            var lib = Load(
                "task first priority=story once\n" +
                "  when !intro_done\n" +
                "  set intro_done true\n" +
                "end\n" +
                "task second priority=story once\n" +
                "  when intro_done\n" +
                "  add runs 1\n" +
                "end\n" +
                "task chores priority=routine\n" +
                "  set chores true\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var scheduler = new StoryScheduler(lib, board, actor);
            var emitted = new List<string>();
            scheduler.Emitted += emitted.Add;

            scheduler.Tick();
            Assert.AreEqual("first", scheduler.Runner.Task.Id);
            Assert.IsTrue(board.GetBool("intro_done"));
            scheduler.Tick();
            Assert.AreEqual("second", scheduler.Runner.Task.Id);
            scheduler.Tick();
            scheduler.Tick();
            Assert.AreEqual(1, board.GetInt("runs"), "once tasks do not repeat");
            Assert.IsFalse(board.GetBool("chores"), "routine tasks are not auto-started in P1");
            CollectionAssert.AreEqual(new[] { "task_done:first", "task_done:second" }, emitted);
        }

        [Test]
        public void CooldownDelaysRepeats()
        {
            var lib = Load(
                "task loop priority=story cooldown=10\n" +
                "  add count 1\n" +
                "end\n");
            var actor = new FakeActor();
            var board = new Blackboard();
            var scheduler = new StoryScheduler(lib, board, actor);

            actor.Now = 0; scheduler.Tick();
            actor.Now = 5; scheduler.Tick();
            Assert.AreEqual(1, board.GetInt("count"));
            actor.Now = 10; scheduler.Tick();
            Assert.AreEqual(2, board.GetInt("count"));
        }

        [Test]
        public void WaitsUntilTheActorIsReady()
        {
            var lib = Load("task t once\n  set ran true\nend\n");
            var actor = new FakeActor { IsReady = false };
            var board = new Blackboard();
            var scheduler = new StoryScheduler(lib, board, actor);
            scheduler.Tick();
            Assert.IsFalse(board.GetBool("ran"));
            actor.IsReady = true;
            scheduler.Tick();
            Assert.IsTrue(board.GetBool("ran"));
        }
    }
}
