using System.Collections.Generic;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public class ArbiterTests : StoryTestBase
    {
        [Test]
        public void LayerPriority()
        {
            Assert.AreEqual(Layer.Story, Arbiter.Active(true, true, false, true), "story beats reaction and routine");
            Assert.AreEqual(Layer.Reaction, Arbiter.Active(true, true, true, true), "interrupt=story beats story");
            Assert.AreEqual(Layer.Reaction, Arbiter.Active(false, true, false, true), "reaction beats routine");
            Assert.AreEqual(Layer.Routine, Arbiter.Active(false, false, false, true));
            Assert.AreEqual(Layer.None, Arbiter.Active(false, false, false, false));
        }

        [Test]
        public void ReactionStartRules()
        {
            var D = Arbiter.ReactionDecision.Start;
            var R = Arbiter.ReactionDecision.Reject;
            var X = Arbiter.ReactionDecision.ReplaceCurrent;
            // (storyActive, reactionActive, runningInterrupts, candidateInterrupts)
            Assert.AreEqual(D, Arbiter.CanStartReaction(false, false, false, false), "idle: start");
            Assert.AreEqual(R, Arbiter.CanStartReaction(true, false, false, false), "story running: ordinary reaction waits");
            Assert.AreEqual(D, Arbiter.CanStartReaction(true, false, false, true), "story running: interrupt=story starts");
            Assert.AreEqual(R, Arbiter.CanStartReaction(false, true, false, false), "one reaction at a time");
            Assert.AreEqual(X, Arbiter.CanStartReaction(false, true, false, true), "interrupt=story replaces an ordinary reaction");
            Assert.AreEqual(R, Arbiter.CanStartReaction(false, true, true, true), "never replaces another interrupt=story");
            Assert.IsTrue(Arbiter.MustPause(Layer.Routine, Layer.Story));
            Assert.IsFalse(Arbiter.MustPause(Layer.None, Layer.Story));
        }
    }

    public class DirectorTests : StoryTestBase
    {
        static Director Make(string script, FakeActor actor, Blackboard board, string routineId = null)
        {
            var lib = Load(script);
            var d = new Director(lib, board, actor);
            if (routineId != null)
            {
                var r = lib.Find(routineId);
                d.RoutineProvider = () => r;
            }
            return d;
        }

        static void TickAt(Director d, FakeActor a, double t)
        {
            a.Now = t;
            d.Tick();
        }

        const string RoutineAndStory =
            "task r priority=routine\n" +
            "  goto field_a\n" +
            "  act till 100\n" +
            "end\n" +
            "task s priority=story once\n" +
            "  when go\n" +
            "  say S1\n" +
            "  set s_done true\n" +
            "end\n";

        [Test]
        public void StoryInterruptsRoutineWhichResumesAtTheCurrentStep()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = Make(RoutineAndStory, actor, board, "r");
            var emitted = new List<string>();
            d.Emitted += emitted.Add;

            TickAt(d, actor, 0);
            Assert.AreEqual(Layer.Routine, d.ActiveLayer);
            CollectionAssert.AreEqual(new[] { "reset", "goto field_a", "act till 100" }, actor.Log);

            board.Set("go", true);
            TickAt(d, actor, 1);
            Assert.AreEqual(Layer.Story, d.ActiveLayer);
            Assert.AreEqual(RunnerState.Paused, d.Routine.State);
            CollectionAssert.AreEqual(new[] { "reset", "goto field_a", "act till 100", "capture neutral", "end_act", "reset", "say S1" }, actor.Log);

            TickAt(d, actor, 3.5);   // line over -> story finished
            Assert.IsTrue(board.GetBool("s_done"));
            CollectionAssert.Contains(emitted, "task_done:s");

            TickAt(d, actor, 4);     // routine resumes: body restored, current step (act) re-entered, goto not replayed
            Assert.AreEqual(Layer.Routine, d.ActiveLayer);
            Assert.AreEqual(RunnerState.Running, d.Routine.State);
            Assert.AreEqual(1, actor.Count("goto field_a"));
            Assert.AreEqual(2, actor.Count("act till 100"));
            Assert.AreEqual("restore neutral", actor.Log[actor.Log.Count - 2]);
        }

        const string ReactionAndStory =
            "task react priority=reaction cooldown=100\n" +
            "  when r_go\n" +
            "  say R1\n" +
            "  say R2\n" +
            "end\n" +
            "task s priority=story once\n" +
            "  when go\n" +
            "  say S1\n" +
            "end\n";

        [Test]
        public void InterruptedLineFinishesThenNextStepWaits()
        {
            var actor = new FakeActor { LineDuration = 2 };
            var board = new Blackboard();
            var d = Make(ReactionAndStory, actor, board);

            board.Set("r_go", true);
            TickAt(d, actor, 0);                 // reaction: say R1 (until 2.0)
            Assert.AreEqual(Layer.Reaction, d.ActiveLayer);

            board.Set("go", true);
            TickAt(d, actor, 0.5);               // story wants the body; R1 keeps playing
            Assert.AreEqual(Layer.Reaction, d.ActiveLayer);
            Assert.AreEqual(Layer.Story, d.SwitchingTo);
            Assert.IsTrue(d.Reaction.PausePending);
            TickAt(d, actor, 1.5);
            Assert.AreEqual(0, actor.Count("say S1"));

            TickAt(d, actor, 2.1);               // R1 done -> paused at the boundary (R2 not started) -> story
            Assert.AreEqual(Layer.Story, d.ActiveLayer);
            Assert.AreEqual(RunnerState.Paused, d.Reaction.State);
            Assert.AreEqual(0, actor.Count("say R2"));
            Assert.AreEqual(0, actor.Count("stop_speaking"));
            Assert.AreEqual(1, actor.Count("say S1"));

            TickAt(d, actor, 4.5);               // story done
            TickAt(d, actor, 5);                 // reaction resumes with R2 (R1 is not repeated)
            Assert.AreEqual(Layer.Reaction, d.ActiveLayer);
            Assert.AreEqual(1, actor.Count("say R1"));
            Assert.AreEqual(1, actor.Count("say R2"));
        }

        [Test]
        public void LongLineIsCutAfterTheGraceTime()
        {
            var actor = new FakeActor { LineDuration = 10 };
            var board = new Blackboard();
            var d = Make(ReactionAndStory, actor, board);

            board.Set("r_go", true);
            TickAt(d, actor, 0);
            board.Set("go", true);
            TickAt(d, actor, 0.5);               // grace until 3.5
            TickAt(d, actor, 3.4);
            Assert.AreEqual(Layer.Reaction, d.ActiveLayer);
            TickAt(d, actor, 3.6);
            Assert.AreEqual(1, actor.Count("stop_speaking"));
            Assert.AreEqual(Layer.Story, d.ActiveLayer);
            Assert.AreEqual(1, actor.Count("say S1"));
        }

        [Test]
        public void ReactionCooldown()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = Make("task rx priority=reaction cooldown=10\n  when poke\n  add runs 1\nend\n", actor, board);
            board.Set("poke", true);
            TickAt(d, actor, 0);
            Assert.AreEqual(1, board.GetInt("runs"));
            TickAt(d, actor, 5);
            TickAt(d, actor, 9.9);
            Assert.AreEqual(1, board.GetInt("runs"), "no repeat inside the cooldown");
            Assert.AreEqual(0.1, d.CooldownLeft(d.Library.Find("rx")), 1e-6);
            TickAt(d, actor, 10);
            Assert.AreEqual(2, board.GetInt("runs"));
        }

        [Test]
        public void OrdinaryReactionWaitsForStoryButInterruptStoryDoesNot()
        {
            const string script =
                "task s priority=story once\n" +
                "  when go\n" +
                "  say S1\n" +
                "  say S2\n" +
                "end\n" +
                "task normal priority=reaction cooldown=100\n" +
                "  when poke\n" +
                "  add normal_runs 1\n" +
                "end\n" +
                "task urgent priority=reaction interrupt=story cooldown=100\n" +
                "  when alarm\n" +
                "  say U1\n" +
                "end\n";
            var actor = new FakeActor { LineDuration = 2 };
            var board = new Blackboard();
            var d = Make(script, actor, board);

            board.Set("go", true);
            TickAt(d, actor, 0);                 // S1
            board.Set("poke", true);
            TickAt(d, actor, 0.5);
            Assert.IsFalse(d.Reaction.IsActive, "ordinary reaction does not start during a story");

            board.Set("alarm", true);
            TickAt(d, actor, 1);                 // urgent starts, story finishes its line first
            Assert.IsTrue(d.Reaction.IsActive);
            Assert.AreEqual("urgent", d.Reaction.Task.Id);
            TickAt(d, actor, 2.1);               // S1 done -> story paused -> U1
            Assert.AreEqual(Layer.Reaction, d.ActiveLayer);
            Assert.AreEqual(1, actor.Count("say U1"));
            Assert.AreEqual(0, actor.Count("say S2"));

            TickAt(d, actor, 4.5);               // U1 done
            TickAt(d, actor, 5);                 // story resumes with S2
            Assert.AreEqual(Layer.Story, d.ActiveLayer);
            Assert.AreEqual(1, actor.Count("say S2"));
            Assert.AreEqual(0, board.GetInt("normal_runs"));

            TickAt(d, actor, 7.5);               // story done
            TickAt(d, actor, 8);                 // now the ordinary reaction may run
            Assert.AreEqual(1, board.GetInt("normal_runs"));
        }

        [Test]
        public void InterruptStoryReactionReplacesOrdinaryReaction()
        {
            const string script =
                "task chat priority=reaction cooldown=100\n" +
                "  when poke\n" +
                "  say N1\n" +
                "end\n" +
                "task caught priority=reaction interrupt=story cooldown=100 on=story:caught\n" +
                "  say C1\n" +
                "end\n";
            var actor = new FakeActor { LineDuration = 5 };
            var board = new Blackboard();
            var d = Make(script, actor, board);
            board.Set("poke", true);
            TickAt(d, actor, 0);
            Assert.AreEqual("chat", d.Reaction.Task.Id);

            TickAt(d, actor, 1);
            Assert.AreEqual("chat", d.Reaction.Task.Id, "on= task waits for its signal");
            d.PostSignal("story:caught");
            TickAt(d, actor, 1.5);
            Assert.AreEqual("caught", d.Reaction.Task.Id);
            Assert.AreEqual(1, actor.Count("stop_speaking"), "the ordinary reaction is aborted at once");
            Assert.AreEqual(1, actor.Count("say C1"));
        }

        [Test]
        public void OnSignalTriggerIsConsumed()
        {
            var actor = new FakeActor { LineDuration = 0 };
            var board = new Blackboard();
            var d = Make("task g priority=reaction cooldown=1 on=gift:*\n  add gifts 1\nend\n", actor, board);
            TickAt(d, actor, 0);
            Assert.AreEqual(0, board.GetInt("gifts"));
            d.PostSignal("gift:flower");
            TickAt(d, actor, 0.1);
            Assert.AreEqual(1, board.GetInt("gifts"));
            TickAt(d, actor, 5);
            Assert.AreEqual(1, board.GetInt("gifts"), "one trigger, one run");
        }

        [Test]
        public void RoutineSwitchesToTheCurrentSlotAfterAnInterruption()
        {
            const string script =
                "task morning priority=routine\n" +
                "  goto kitchen_stove\n" +
                "  act cook 100\n" +
                "end\n" +
                "task noon priority=routine\n" +
                "  goto field_a\n" +
                "  act till 100\n" +
                "end\n" +
                "task s priority=story once\n" +
                "  when go\n" +
                "  say S1\n" +
                "end\n";
            var actor = new FakeActor { LineDuration = 2 };
            var board = new Blackboard();
            var lib = Load(script);
            var d = new Director(lib, board, actor);
            var current = lib.Find("morning");
            d.RoutineProvider = () => current;

            TickAt(d, actor, 0);
            board.Set("go", true);
            TickAt(d, actor, 1);                 // story interrupts "morning"
            current = lib.Find("noon");          // the clock moved on meanwhile
            TickAt(d, actor, 3.5);               // story finishes
            TickAt(d, actor, 4);
            Assert.AreEqual("noon", d.Routine.Task.Id);
            Assert.AreEqual(1, actor.Count("act cook 100"), "the past slot is not resumed");
            Assert.AreEqual(1, actor.Count("goto field_a"));
        }

        [Test]
        public void ImpatientNudgeWhenAnxietyIsHigh()
        {
            var lib = Load(
                "task t\n" +
                "  wait_player 3 timeout=5 else=L_n\n" +
                "end\n");
            lib.LoadLines("id,text\nL_n,come\nL_n_impatient,come NOW\n", "lines.csv");
            var actor = new FakeActor { PlayerDistance = 9f };
            var board = new Blackboard();
            var runner = StartTask(lib, "t", actor, board);
            TickAt(runner, actor, 0);
            TickAt(runner, actor, 5);
            Assert.AreEqual(1, actor.Count("say L_n"));

            board.Set("anxiety", 80f);   // P1: longing was replaced by anxiety
            TickAt(runner, actor, 7.5);   // nudge 1 over
            TickAt(runner, actor, 12.5);  // second nudge, impatient
            Assert.AreEqual(1, actor.Count("say L_n_impatient"));
        }

        [Test]
        public void ParserP2Options()
        {
            var r = StoryParser.Parse(
                "task react_x priority=reaction cooldown=120 interrupt=story on=gift:* when player_idle and trust >= 30\n" +
                "  approach player\n" +
                "  approach player 2\n" +
                "end\n", "p.story");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Errors));
            var t = r.Tasks[0];
            Assert.IsTrue(t.InterruptStory);
            Assert.AreEqual("gift:*", t.OnSignal);
            Assert.AreEqual(120f, t.Cooldown);
            Assert.AreEqual("player_idle and trust >= 30", t.When.Source);
            Assert.AreEqual(-1f, ((ApproachStep)t.Steps[0]).Distance, "no distance = talk distance");
            Assert.AreEqual(2f, ((ApproachStep)t.Steps[1]).Distance);

            var bad = StoryParser.Parse("task x interrupt=always\nend\n", "b.story");
            Assert.IsTrue(bad.HasErrors);
        }

        [Test]
        public void ValidatorKnowsNpcKeysAndWarnsOnReadOnlyWrites()
        {
            var lib = new StoryLibrary();
            lib.AddScript("v.story",
                "task t priority=reaction cooldown=5 when player_idle and trust >= 30\n" +   // 1
                "  set player_idle false\n" +                                              // 2 read-only
                "  set door_tampered false\n" +                                            // 3 allowed
                "  add control 3\n" +      // P1: was mask_crack                                                   // 4 allowed
                "end\n");
            var issues = StoryValidator.Validate(lib);
            Assert.AreEqual(1, issues.Count, string.Join("\n", issues));
            StringAssert.StartsWith("v.story:2 'player_idle' is read-only", issues[0].ToString());
            Assert.IsFalse(issues[0].IsError);
        }
    }
}
