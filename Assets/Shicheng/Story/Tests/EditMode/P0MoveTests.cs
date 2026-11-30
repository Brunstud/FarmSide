using System;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P0: gait (run) and lead.</summary>
    public class P0MoveTests : StoryTestBase
    {
        // ------------------------------------------------------------------ gait

        [Test]
        public void GaitAndRunOptionsParse()
        {
            var lib = Load(
                "task t\n" +
                "  gait run 1.1\n" +
                "  gait walk\n" +
                "  goto farm_field run\n" +
                "  approach player 2 run\n" +
                "  approach player run\n" +
                "  approach player 1.5\n" +
                "end\n");
            var s = lib.Find("t").Steps;
            Assert.AreEqual(NpcGait.Run, ((GaitStep)s[0]).Gait);
            Assert.AreEqual(1.1f, ((GaitStep)s[0]).Speed, 1e-5);
            Assert.AreEqual(NpcGait.Walk, ((GaitStep)s[1]).Gait);
            Assert.IsTrue(((GotoStep)s[2]).Run);
            Assert.AreEqual(2f, ((ApproachStep)s[3]).Distance);
            Assert.IsTrue(((ApproachStep)s[3]).Run);
            Assert.AreEqual(-1f, ((ApproachStep)s[4]).Distance);
            Assert.IsTrue(((ApproachStep)s[4]).Run);
            Assert.IsFalse(((ApproachStep)s[5]).Run);
        }

        [Test]
        public void GaitErrors()
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t\n  gait run 2\n  gait walk 1\n  gait sprint\n  goto a fast\nend\n");
            var errors = lib.Issues.Where(e => e.IsError).Select(e => e.ToString()).ToList();
            Assert.AreEqual(4, errors.Count, string.Join("\n", errors));
            StringAssert.StartsWith("bad.story:2 bad run speed", errors[0]);
            StringAssert.StartsWith("bad.story:3", errors[1]);
            StringAssert.StartsWith("bad.story:4", errors[2]);
            StringAssert.StartsWith("bad.story:5", errors[3]);
        }

        [Test]
        public void GaitPersistsAndGotoRunRestoresTheOldGait()
        {
            var lib = Load("task t\n  gait run 1.2\n  goto a\n  gait walk\n  goto b run\n  goto c\nend\n");
            var actor = new FakeActor();
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            Assert.AreEqual(RunnerState.Finished, runner.State);
            CollectionAssert.AreEqual(new[]
            {
                "gait run 1.2", "goto a", "gait walk 1.2", "gait run 1.2", "goto b", "gait walk 1.2", "goto c",
            }, actor.Log);
            Assert.AreEqual(NpcGait.Walk, actor.Gait);
        }

        [Test]
        public void InterruptedRunRestoresTheGait()
        {
            var lib = Load("task t\n  goto far run\nend\n");
            var actor = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            Assert.AreEqual(NpcGait.Run, actor.Gait);
            runner.Pause();
            Assert.AreEqual(NpcGait.Walk, actor.Gait);
            runner.Resume();
            TickAt(runner, actor, 1);
            Assert.AreEqual(NpcGait.Run, actor.Gait, "re-entered on resume");
            Assert.AreEqual(2, actor.Count("goto far"));
        }

        [Test]
        public void GaitSpeedIsClamped()
        {
            Assert.AreEqual(1f, GaitLimits.Clamp(0f));
            Assert.AreEqual(0.8f, GaitLimits.Clamp(0.5f));
            Assert.AreEqual(1.25f, GaitLimits.Clamp(3f));
            Assert.AreEqual(1.1f, GaitLimits.Clamp(1.1f), 1e-6);
        }

        // ------------------------------------------------------------------ lead: parsing

        [Test]
        public void LeadParsesDefaultsAndOptions()
        {
            var lib = Load(
                "line L_wait \"Over here!\"\n" +
                "line L_back \"There you are!\"\n" +
                "line L_c1 \"Nice day!\"\n" +
                "task t\n" +
                "  lead living_room\n" +
                "  lead kitchen_counter near=2 wait=5 back=10 chat=L_c1,L_wait require=\"held.carrot and held.tomato\" else=L_wait catchup=L_back run\n" +
                "  lead farm_field chat=L_c\n" +
                "end\n");
            var s = lib.Find("t").Steps;
            var a = (LeadStep)s[0];
            Assert.AreEqual("living_room", a.PointId);
            Assert.AreEqual(LeadStep.DefaultNear, a.Near);
            Assert.AreEqual(LeadStep.DefaultWait, a.Wait);
            Assert.AreEqual(LeadStep.DefaultBack, a.Back);
            Assert.IsNull(a.Require);
            var b = (LeadStep)s[1];
            Assert.AreEqual(2f, b.Near);
            Assert.AreEqual(5f, b.Wait);
            Assert.AreEqual(10f, b.Back);
            CollectionAssert.AreEqual(new[] { "L_c1", "L_wait" }, b.ChatIds);
            Assert.AreEqual("L_wait", b.ElseLine);
            Assert.AreEqual("L_back", b.CatchUpLine);
            Assert.IsTrue(b.Run);
            var board = new Blackboard();
            Assert.IsFalse(b.Require.Evaluate(board));
            board.SetSystem("held.carrot", StoryValue.From(true));
            board.SetSystem("held.tomato", StoryValue.From(true));
            Assert.IsTrue(b.Require.Evaluate(board));
            Assert.AreEqual("L_c", ((LeadStep)s[2]).ChatPrefix);

            var issues = StoryValidator.Validate(lib, new[] { "living_room", "kitchen_counter", "farm_field" });
            Assert.IsFalse(issues.Any(i => i.IsError), string.Join("\n", issues));
            Assert.IsFalse(issues.Any(i => i.Message.Contains("chat=")), "L_c matches L_c1");
        }

        [Test]
        public void LeadErrorsAndWarnings()
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story",
                "task t\n" +
                "  lead a near=7\n" +             // near > wait
                "  lead a speed=3\n" +            // unknown option
                "  lead a chat=L-x\n" +           // bad prefix
                "  lead a require=\"x and\"\n" +  // bad condition
                "  lead\n" +                      // no point
                "  lead a walk\n" +               // bad flag
                "end\n");
            var errors = lib.Issues.Where(e => e.IsError).Select(e => e.ToString()).ToList();
            Assert.AreEqual(6, errors.Count, string.Join("\n", errors));
            for (int i = 0; i < 6; i++) StringAssert.StartsWith($"bad.story:{i + 2}", errors[i]);

            var ok = Load("task t\n  lead a chat=L_nothing_\n  lead b else=L_missing\nend\n");
            var issues = StoryValidator.Validate(ok);
            Assert.AreEqual(1, issues.Count(i => !i.IsError && i.Message.Contains("chat=L_nothing_")));
            Assert.AreEqual(1, issues.Count(i => i.IsError && i.Message.Contains("L_missing")));
        }

        // ------------------------------------------------------------------ lead: behaviour

        sealed class Rig
        {
            public FakeActor Actor;
            public Blackboard Board;
            public TaskRunner Runner;
        }

        Rig MakeLead(string leadLine, string extraLines = "")
        {
            LeadStep.Random = new Random(7);
            var lib = Load(
                "line L_wait \"Over here, Sunshine!\"\n" +
                "line L_back \"There you are!\"\n" +
                "line L_walk_a \"Watch your step!\"\n" +
                "line L_walk_b \"Lovely weather.\"\n" +
                extraLines +
                "task t\n  " + leadLine + "\n  set done true\nend\n");
            var rig = new Rig
            {
                Actor = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving, PathDistance = 2f, LineDuration = 2 },
                Board = new Blackboard(),
            };
            rig.Runner = StartTask(lib, "t", rig.Actor, rig.Board);
            TickAt(rig.Runner, rig.Actor, 0);
            return rig;
        }

        [Test]
        public void LeadWalksArrivesAndWaitsForThePlayer()
        {
            var r = MakeLead("lead kitchen_stove");
            Assert.AreEqual(1, r.Actor.Count("goto kitchen_stove"));
            StringAssert.Contains("advancing", r.Runner.WaitReason);

            r.Actor.MoveStatus = MoveStatus.Arrived;
            r.Actor.PathDistance = 5f;      // within wait: still fine, but not near enough to finish
            TickAt(r.Runner, r.Actor, 1);
            StringAssert.Contains("arrived", r.Runner.WaitReason);
            Assert.AreEqual("face player", r.Actor.Log.Last());
            TickAt(r.Runner, r.Actor, 2);
            Assert.AreEqual(RunnerState.Running, r.Runner.State);
            r.Actor.PathDistance = 2.5f;
            TickAt(r.Runner, r.Actor, 3);
            Assert.AreEqual(RunnerState.Finished, r.Runner.State);
            Assert.IsTrue(r.Board.GetBool("done"));
        }

        [Test]
        public void LeadWaitsForALaggingPlayerAndNudgesOnce()
        {
            var r = MakeLead("lead farm_field else=L_wait");
            r.Actor.PathDistance = 4.5f;               // between near and wait: keeps advancing
            TickAt(r.Runner, r.Actor, 1);
            StringAssert.Contains("advancing", r.Runner.WaitReason);
            r.Actor.PathDistance = 7f;                 // beyond wait
            TickAt(r.Runner, r.Actor, 2);
            StringAssert.Contains("waiting", r.Runner.WaitReason);
            Assert.AreEqual(MoveStatus.Idle, r.Actor.MoveStatus, "she stops");
            Assert.AreEqual("face player", r.Actor.Log.Last());
            TickAt(r.Runner, r.Actor, 4.9);
            Assert.AreEqual(0, r.Actor.Count("say L_wait"), "not before 3 s");
            TickAt(r.Runner, r.Actor, 5.1);
            Assert.AreEqual(1, r.Actor.Count("say L_wait"));
            TickAt(r.Runner, r.Actor, 12);
            Assert.AreEqual(1, r.Actor.Count("say L_wait"), "once per wait");
            r.Actor.PathDistance = 4f;                 // closer, but not within near: still waiting
            TickAt(r.Runner, r.Actor, 13);
            StringAssert.Contains("waiting", r.Runner.WaitReason);
            r.Actor.PathDistance = 2.9f;
            TickAt(r.Runner, r.Actor, 14);
            StringAssert.Contains("advancing", r.Runner.WaitReason);
            Assert.AreEqual(2, r.Actor.Count("goto farm_field"), "walks on");
        }

        [Test]
        public void LeadRunsBackToAFarAwayPlayer()
        {
            var r = MakeLead("lead farm_field else=L_wait catchup=L_back");
            r.Actor.PathDistance = 13f;                // beyond back
            TickAt(r.Runner, r.Actor, 1);
            StringAssert.Contains("running back", r.Runner.WaitReason);
            Assert.AreEqual(NpcGait.Run, r.Actor.Gait);
            Assert.AreEqual(1, r.Actor.Count("approach player 2.5"));

            r.Actor.MoveStatus = MoveStatus.Arrived;
            r.Actor.PathDistance = 2.5f;
            TickAt(r.Runner, r.Actor, 4);
            Assert.AreEqual(NpcGait.Walk, r.Actor.Gait, "walks again after catching up");
            Assert.AreEqual(1, r.Actor.Count("say L_back"));
            TickAt(r.Runner, r.Actor, 5);
            StringAssert.Contains("talking", r.Runner.WaitReason);
            TickAt(r.Runner, r.Actor, 6.1);            // line over
            StringAssert.Contains("advancing", r.Runner.WaitReason);
            Assert.AreEqual(2, r.Actor.Count("goto farm_field"));
        }

        [Test]
        public void LeadNoticesAPlayerWalkingTheWrongWay()
        {
            var r = MakeLead("lead farm_field");
            // V0.5: wrong-way catch-up only triggers once the player is beyond the wait tolerance (> 6.5 m).
            r.Actor.PathDistance = 7f;
            r.Actor.PlayerToTarget = 20f;
            TickAt(r.Runner, r.Actor, 1);
            r.Actor.PlayerToTarget = 19f;              // getting closer: fine
            TickAt(r.Runner, r.Actor, 2);
            r.Actor.PlayerToTarget = 20f;              // walking away...
            TickAt(r.Runner, r.Actor, 3);
            r.Actor.PlayerToTarget = 21f;
            TickAt(r.Runner, r.Actor, 4.5);
            StringAssert.Contains("waiting", r.Runner.WaitReason, "not yet 3 s");
            r.Actor.PlayerToTarget = 22f;
            TickAt(r.Runner, r.Actor, 5.1);
            StringAssert.Contains("running back", r.Runner.WaitReason);
        }

        [Test]
        public void LeadRequireStopsHerUntilItHolds()
        {
            var r = MakeLead("lead kitchen_counter require=\"held.carrot and held.tomato\" else=L_need",
                "line L_need \"We'll need both!\"\n");
            StringAssert.Contains("waiting", r.Runner.WaitReason);
            TickAt(r.Runner, r.Actor, 0.6);
            Assert.AreEqual(1, r.Actor.Count("say L_need"), "said quickly for require");
            SignalMemory.Record(r.Board, "item_pickup:carrot");
            SignalMemory.Record(r.Board, "item_pickup:tomato");
            TickAt(r.Runner, r.Actor, 3);
            StringAssert.Contains("advancing", r.Runner.WaitReason);
            SignalMemory.Record(r.Board, "item_drop:tomato");
            TickAt(r.Runner, r.Actor, 4);
            StringAssert.Contains("waiting", r.Runner.WaitReason);
            TickAt(r.Runner, r.Actor, 4.6);
            Assert.AreEqual(2, r.Actor.Count("say L_need"), "a new wait says it again");

            SignalMemory.Record(r.Board, "item_pickup:tomato");
            TickAt(r.Runner, r.Actor, 7);
            r.Actor.MoveStatus = MoveStatus.Arrived;
            TickAt(r.Runner, r.Actor, 8);
            StringAssert.Contains("arrived", r.Runner.WaitReason);
            SignalMemory.Record(r.Board, "item_drop:carrot");
            TickAt(r.Runner, r.Actor, 9);
            Assert.AreEqual(RunnerState.Running, r.Runner.State, "arrival also needs require");
            SignalMemory.Record(r.Board, "item_pickup:carrot");
            TickAt(r.Runner, r.Actor, 10);
            Assert.AreEqual(RunnerState.Finished, r.Runner.State);
        }

        [Test]
        public void LeadChatsEveryEightToTwelveSecondsWithoutRepeating()
        {
            var r = MakeLead("lead farm_field chat=L_walk_");
            var said = new System.Collections.Generic.List<(double, string)>();
            for (double t = 0.5; t <= 40; t += 0.5)
            {
                int before = r.Actor.Log.Count;
                TickAt(r.Runner, r.Actor, t);
                foreach (var entry in r.Actor.Log.Skip(before))
                    if (entry.StartsWith("say ")) said.Add((t, entry.Substring(4)));
            }
            // I-A + V0.5: first line plays within ~1 s of lead start, subsequent lines 8-12 s apart, each once per task run
            Assert.GreaterOrEqual(said.Count, 2, string.Join(", ", said));
            Assert.AreEqual(said.Count, said.Select(s => s.Item2).Distinct().Count(), "each line only once: " + string.Join(", ", said));
            Assert.GreaterOrEqual(said[0].Item1, 0.5);
            Assert.LessOrEqual(said[0].Item1, 1.5);
            for (int i = 1; i < said.Count; i++)
            {
                Assert.AreNotEqual(said[i - 1].Item2, said[i].Item2, "no line twice in a row");
                double gap = said[i].Item1 - said[i - 1].Item1;
                Assert.That(gap, Is.InRange(7.5, 12.5));
            }
            Assert.IsTrue(said.All(s => s.Item2.StartsWith("L_walk_")));
        }

        [Test]
        public void LeadSkipsAnUnreachablePoint()
        {
            var r = MakeLead("lead nowhere");
            r.Actor.MoveStatus = MoveStatus.Unreachable;
            TickAt(r.Runner, r.Actor, 1);
            TickAt(r.Runner, r.Actor, 15.5);
            Assert.AreEqual(RunnerState.Running, r.Runner.State);
            TickAt(r.Runner, r.Actor, 16.1);
            Assert.AreEqual(RunnerState.Finished, r.Runner.State);
            Assert.AreEqual(1, Warnings.Count(w => w.Contains("not reachable")));
        }

        [Test]
        public void LeadPausesGracefullyAndResumesAdvancing()
        {
            var r = MakeLead("lead farm_field chat=L_walk_a");
            TickAt(r.Runner, r.Actor, 12.5);           // chat started (8-12 s)
            Assert.AreEqual(1, r.Actor.Count("say L_walk_a"));
            Assert.IsFalse(r.Runner.RequestPause(3f), "the chat line may finish");
            TickAt(r.Runner, r.Actor, 13);
            Assert.AreEqual(RunnerState.Running, r.Runner.State);
            TickAt(r.Runner, r.Actor, 14.6);           // line over -> pauses
            Assert.AreEqual(RunnerState.Paused, r.Runner.State);
            Assert.AreEqual(MoveStatus.Idle, r.Actor.MoveStatus, "stopped while paused");
            Assert.AreEqual(0, r.Actor.Count("stop_speaking"));

            r.Runner.Resume();
            TickAt(r.Runner, r.Actor, 20);
            StringAssert.Contains("advancing", r.Runner.WaitReason);
            Assert.AreEqual(2, r.Actor.Count("goto farm_field"));
        }

        [Test]
        public void LeadAtARunRestoresTheGaitWhenDone()
        {
            var r = MakeLead("lead farm_field run");
            Assert.AreEqual(NpcGait.Run, r.Actor.Gait);
            r.Actor.MoveStatus = MoveStatus.Arrived;
            TickAt(r.Runner, r.Actor, 1);
            TickAt(r.Runner, r.Actor, 2);
            Assert.AreEqual(RunnerState.Finished, r.Runner.State);
            Assert.AreEqual(NpcGait.Walk, r.Actor.Gait);
        }
    }
}
