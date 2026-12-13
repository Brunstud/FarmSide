using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P1-b: offstage / onstage, on_see=, wait_gaze, lead missing=, sleep.hold and the offstage director rules.</summary>
    public class P1bStageTests : StoryTestBase
    {
        static FakeActor Actor() => new FakeActor { LineDuration = 1 };

        static void TickUntil(TaskRunner r, FakeActor a, double until, double step = 0.25)
        {
            for (double t = a.Now; t <= until + 1e-9; t += step) TickAt(r, a, t);
        }

        // ------------------------------------------------------------------ parsing

        [Test]
        public void NewCommandsParse()
        {
            var lib = Load(
                "task t\n" +
                "  offstage\n" +
                "  onstage cemetery face=player onlyUnseen=false\n" +
                "  goto farmhouse_door run on_see=seen_task\n" +
                "  approach player 2 run on_see=seen_task\n" +
                "  wait_gaze angle=15 hold=1 timeout=5\n" +
                "  lead kitchen_counter require=\"held.carrot and held.tomato\" missing=L_both else=L_wait\n" +
                "end\n" +
                "task seen_task priority=routine\n" +
                "  wait 1\n" +
                "end\n" +
                "line L_both \"[fun]Both!\"\n" +
                "line L_wait \"[fun]Wait!\"\n");
            var steps = lib.Find("t").Steps;
            Assert.IsInstanceOf<OffstageStep>(steps[0]);
            var on = (OnstageStep)steps[1];
            Assert.AreEqual("cemetery", on.PointId);
            Assert.IsTrue(on.FacePlayer);
            Assert.IsFalse(on.OnlyUnseen);
            var go = (GotoStep)steps[2];
            Assert.IsTrue(go.Run);
            Assert.AreEqual("seen_task", go.OnSee);
            var ap = (ApproachStep)steps[3];
            Assert.AreEqual(2f, ap.Distance);
            Assert.AreEqual("seen_task", ap.OnSee);
            var gz = (WaitGazeStep)steps[4];
            Assert.AreEqual(15f, gz.Angle);
            Assert.AreEqual(1f, gz.Hold);
            Assert.AreEqual(5f, gz.Timeout);
            var lead = (LeadStep)steps[5];
            Assert.AreEqual("L_both", lead.MissingLine);
            Assert.AreEqual("L_wait", lead.ElseLine);
        }

        [TestCase("offstage now")]
        [TestCase("onstage")]
        [TestCase("onstage cemetery face=back")]
        [TestCase("goto bed_side on_see=")]
        [TestCase("goto bed_side see=x")]
        [TestCase("wait_gaze angle=0")]
        [TestCase("wait_gaze 5")]
        [TestCase("wait_gaze else=L_x")]
        public void BadNewCommandsAreErrors(string line)
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t\n  " + line + "\nend\n");
            Assert.IsTrue(lib.Issues.Any(i => i.IsError), line + " should be an error");
        }

        [Test]
        public void OnSeeTaskMustExist()
        {
            var lib = Load("task t\n  goto bed_side on_see=nobody\nend\n");
            var issues = StoryValidator.Validate(lib, new[] { "bed_side" });
            Assert.IsTrue(issues.Any(i => i.IsError && i.ToString().Contains("nobody")), string.Join("\n", issues));
        }

        // ------------------------------------------------------------------ offstage / onstage

        [Test]
        public void OffstageHidesAfterTheWalkAndDoesNotBlock()
        {
            var lib = Load("task t\n  goto cemetery\n  offstage\n  set after true\nend\n");
            var a = Actor();
            a.StatusAfterMoveCommand = MoveStatus.Moving;
            var board = new Blackboard();
            var r = StartTask(lib, "t", a, board);
            TickAt(r, a, 0.5);
            CollectionAssert.DoesNotContain(a.Log, "offstage", "still walking");
            a.MoveStatus = MoveStatus.Arrived;
            TickAt(r, a, 1);
            CollectionAssert.Contains(a.Log, "offstage");
            Assert.IsTrue(board.GetBool("after"), "offstage does not wait for the hide");
            Assert.IsTrue(board.GetBool(Stage.OffstageKey));
            Assert.AreEqual(RunnerState.Finished, r.State);
        }

        [Test]
        public void OnstageWaitsUntilUnseenThenWarpsAndShows()
        {
            var lib = Load("task t\n  onstage cemetery\n  set back true\nend\n");
            var a = Actor();
            a.IsOffstage = true;
            a.Unseen = false;
            var board = new Blackboard();
            var r = StartTask(lib, "t", a, board);
            TickUntil(r, a, 3);
            Assert.IsTrue(a.IsOffstage, "the point is watched: she stays hidden");
            Assert.IsFalse(board.GetBool("back"));
            a.Unseen = true;
            TickUntil(r, a, 3.5);
            Assert.IsFalse(a.IsOffstage);
            CollectionAssert.Contains(a.Log, "warp cemetery point");
            Assert.Less(a.Log.IndexOf("onstage"), a.Log.IndexOf("warp cemetery point"), "shown, then placed (same frame)");
            Assert.IsTrue(board.GetBool("back"));
        }

        [Test]
        public void OnstageAppearsAnywayWhenTheHiddenPointStaysWatched()
        {
            var lib = Load("task t\n  onstage cemetery\nend\n");
            var a = Actor();
            a.IsOffstage = true;
            a.Unseen = false;
            var r = StartTask(lib, "t", a, new Blackboard());
            TickUntil(r, a, OnstageStep.MaxWait + 0.5);
            Assert.AreEqual(RunnerState.Finished, r.State);
            Assert.IsFalse(a.IsOffstage);
            CollectionAssert.Contains(a.Log, "warp cemetery point");
            Assert.IsTrue(Warnings.Any(w => w.Contains("appears anyway")), string.Join("\n", Warnings));
        }

        [Test]
        public void OnstageOfAVisibleBodyWalksWhenWatched()
        {
            var lib = Load("task t\n  onstage cemetery\nend\n");
            var a = Actor();
            a.Unseen = false;
            a.StatusAfterMoveCommand = MoveStatus.Moving;
            var r = StartTask(lib, "t", a, new Blackboard());
            TickUntil(r, a, OnstageStep.MaxWait + 0.5);
            CollectionAssert.Contains(a.Log, "goto cemetery");
            CollectionAssert.DoesNotContain(a.Log, "warp cemetery point");
        }

        // ------------------------------------------------------------------ on_see

        const string RouteScript =
            "task route\n" +
            "  goto farmhouse_door on_see=spotted\n" +
            "  if !spotted_flag\n" +
            "    goto study_room\n" +
            "  end\n" +
            "end\n" +
            "task spotted priority=routine\n" +
            "  set spotted_flag true\n" +
            "  say L_hey \"[surprised]Hey!\"\n" +
            "end\n";

        [Test]
        public void OnSeeStopsTheWalkAndCallsTheTask()
        {
            var lib = Load(RouteScript);
            var a = Actor();
            a.StatusAfterMoveCommand = MoveStatus.Moving;
            var board = new Blackboard();
            board.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(true));
            var r = StartTask(lib, "route", a, board);
            TickUntil(r, a, 1);
            CollectionAssert.Contains(a.Log, "goto farmhouse_door");
            Assert.IsFalse(board.GetBool("spotted_flag"));

            board.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(false));   // she sees the player
            TickUntil(r, a, 4);
            Assert.IsTrue(board.GetBool("spotted_flag"));
            CollectionAssert.Contains(a.Log, "say L_hey");
            Assert.Less(a.Log.LastIndexOf("stop"), a.Log.IndexOf("say L_hey"), "she stops before reacting");
            CollectionAssert.DoesNotContain(a.Log, "goto study_room", "the script skips the rest of the route");
        }

        [Test]
        public void NobodySeenMeansTheRouteGoesOn()
        {
            var lib = Load(RouteScript);
            var a = Actor();
            var board = new Blackboard();
            board.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(true));
            var r = StartTask(lib, "route", a, board);
            TickUntil(r, a, 2);
            CollectionAssert.Contains(a.Log, "goto study_room");
            CollectionAssert.DoesNotContain(a.Log, "say L_hey");
        }

        [Test]
        public void HiddenNeverSeesAndTheDebugSightingIsUsedOnce()
        {
            var board = new Blackboard();
            var a = Actor();
            board.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(false));
            a.IsOffstage = true;
            Assert.IsFalse(SightWatch.Sees(board, a), "hidden: no vision");
            a.IsOffstage = false;
            Assert.IsTrue(SightWatch.Sees(board, a));
            Assert.IsFalse(SightWatch.Sees(new Blackboard(), a), "no vision data = not seen");

            var lib = Load(RouteScript);
            a.StatusAfterMoveCommand = MoveStatus.Moving;
            var b2 = new Blackboard();
            b2.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(true));
            b2.SetSystem(SightWatch.DebugKey, StoryValue.From(true));
            var r = StartTask(lib, "route", a, b2);
            TickUntil(r, a, 3);
            Assert.IsTrue(b2.GetBool("spotted_flag"), "debug sighting");
            Assert.IsFalse(b2.GetBool(SightWatch.DebugKey), "consumed");
        }

        // ------------------------------------------------------------------ wait_gaze

        [Test]
        public void WaitGazeEndsWhenThePlayerLooksAtHer()
        {
            var lib = Load("task t\n  wait_gaze timeout=5\n  set done true\nend\n");
            var a = Actor();
            var board = new Blackboard();
            var r = StartTask(lib, "t", a, board);
            TickUntil(r, a, 2);
            Assert.IsFalse(board.GetBool("done"));
            a.PlayerGazeAngle = 10f;
            TickAt(r, a, 2.25);
            Assert.IsFalse(board.GetBool("done"), "must hold for 0.5 s");
            TickUntil(r, a, 3);
            Assert.IsTrue(board.GetBool("done"));
        }

        [Test]
        public void WaitGazeTimesOutAsSilence()
        {
            var lib = Load("task t\n  wait 5\n  wait_gaze timeout=5\n  set done true\nend\n");
            var a = Actor();
            var board = new Blackboard();
            var r = StartTask(lib, "t", a, board);
            TickUntil(r, a, 9.75);
            Assert.IsFalse(board.GetBool("done"));
            TickUntil(r, a, 10.5);
            Assert.IsTrue(board.GetBool("done"), "5 + 5 s of silence at most");
        }

        // ------------------------------------------------------------------ lead missing=

        [Test]
        public void LeadSaysTheMissingLineWhenTheRequirementFails()
        {
            var lib = Load(
                "task t\n  lead kitchen_counter require=\"held.carrot and held.tomato\" missing=L_both else=L_wait\nend\n" +
                "line L_both \"[fun]Both!\"\nline L_wait \"[fun]Wait!\"\n");
            var a = Actor();
            a.PlayerDistance = 1f;
            a.StatusAfterMoveCommand = MoveStatus.Moving;
            var board = new Blackboard();
            board.SetSystem("held.carrot", StoryValue.From(true));
            var r = StartTask(lib, "t", a, board);
            TickUntil(r, a, 2);
            CollectionAssert.Contains(a.Log, "say L_both");
            CollectionAssert.DoesNotContain(a.Log, "say L_wait");
        }

        // ------------------------------------------------------------------ sleep.hold

        [Test]
        public void SleepHoldKeepsThePlayerAwakeInBed()
        {
            var board = new Blackboard();
            board.Set(SleepRules.HoldKey, true);
            Assert.AreEqual(SleepDecision.Held, SleepRules.Decide(false, false, 23.5f, board));
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, true, 23.5f, board), "sleep:request still sleeps");
            board.Set(SleepRules.LockedKey, true);
            Assert.AreEqual(SleepDecision.Locked, SleepRules.Decide(false, false, 23.5f, board), "locked refuses first");
            board.Set(SleepRules.LockedKey, false);
            board.Set(SleepRules.HoldKey, false);
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, false, 23.5f, board));
        }

        // ------------------------------------------------------------------ director while offstage

        const string OffstageDirectorScript =
            "task leave once\n" +
            "  offstage\n" +
            "  wait_until go_on\n" +
            "end\n" +
            "task think_only priority=reaction interrupt=story cooldown=5 on=bed_refused\n" +
            "  think L_t \"I can't sleep.\"\n" +
            "end\n" +
            "task body_reaction priority=reaction interrupt=story cooldown=5 on=gift:*\n" +
            "  face player\n" +
            "  say L_g \"[joy]For me?\"\n" +
            "end\n" +
            "task r priority=routine\n" +
            "  goto field_a\n" +
            "  act till 100\n" +
            "end\n";

        [Test]
        public void OffstageRunsNoRoutineAndOnlyBodyFreeReactions()
        {
            var lib = Load(OffstageDirectorScript);
            var a = Actor();
            var board = new Blackboard();
            var d = new Director(lib, board, a);
            var routine = lib.Find("r");
            d.RoutineProvider = () => routine;
            Assert.IsFalse(d.NeedsBody(lib.Find("think_only")));
            Assert.IsTrue(d.NeedsBody(lib.Find("body_reaction")));

            a.Now = 0; d.Tick();
            Assert.IsTrue(a.IsOffstage);
            Assert.IsTrue(board.GetBool(Stage.OffstageKey));
            a.Now = 0.5; d.Tick();
            Assert.IsFalse(d.Routine.IsActive, "no routine offstage");

            d.PostSignal("gift:flower");
            a.Now = 1; d.Tick();
            Assert.IsFalse(d.Reaction.IsActive, "a reaction that needs her body waits");
            d.PostSignal("bed_refused");
            a.Now = 1.5; d.Tick();
            Assert.AreEqual("think_only", d.Reaction.Task?.Id, "the inner voice may run");

            // Back on stage: the routine may run again once the story is over.
            a.ComeOnstage();
            board.Set("go_on", true);
            for (double t = 2; t < 6; t += 0.25) { a.Now = t; d.Tick(); }
            Assert.IsTrue(d.Routine.IsActive);
        }

        [Test]
        public void NeedsBodyFollowsCalls()
        {
            var lib = Load(
                "task a priority=reaction cooldown=1\n  set x true\n  call b\nend\n" +
                "task b priority=routine\n  emit hello\n  call c\nend\n" +
                "task c priority=routine\n  goto bed_side\nend\n" +
                "task d priority=reaction cooldown=1\n  wait_until x timeout=3\n  think L_q \"hm\"\nend\n");
            var dir = new Director(lib, new Blackboard(), Actor());
            Assert.IsTrue(dir.NeedsBody(lib.Find("a")), "a -> b -> c uses goto");
            Assert.IsFalse(dir.NeedsBody(lib.Find("d")), "a wait without else= and a thought need no body");
        }

        [Test]
        public void AbortAllBringsHerBack()
        {
            var lib = Load("task t\n  offstage\n  wait 10\nend\n");
            var a = Actor();
            var d = new Director(lib, new Blackboard(), a);
            a.Now = 0; d.Tick();
            Assert.IsTrue(a.IsOffstage);
            d.AbortAll();
            Assert.IsFalse(a.IsOffstage);
        }

        // ------------------------------------------------------------------ debug panel

        [Test]
        public void SightAndGazeWaitsHaveDebugButtons()
        {
            var lib = Load(RouteScript + "task g\n  wait_gaze timeout=5\nend\n");
            var a = Actor();
            a.StatusAfterMoveCommand = MoveStatus.Moving;
            var board = new Blackboard();
            board.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(true));
            var r = StartTask(lib, "route", a, board);
            TickAt(r, a, 0.5);
            var need = WaitInspector.InspectRunner(r, board);
            Assert.AreEqual(WaitKind.Sight, need.Kind);
            Assert.IsFalse(need.CanSatisfy, "not being seen is a valid outcome (no auto advance)");
            var study = need.Actions.FirstOrDefault(x => x.Label == "she sees you in the study");
            Assert.IsNotNull(study, string.Join(", ", need.Actions.Select(x => x.Label)));
            Assert.AreEqual("enter:study", study.Signal);
            var last = study;
            while (last.Then != null) last = last.Then;
            Assert.AreEqual(SightWatch.DebugKey, last.Key);
            Assert.IsTrue(need.Actions.Any(x => x.Label.Contains("hallway")));

            var g = StartTask(lib, "g", a, board);
            TickAt(g, a, 1);
            var gaze = WaitInspector.InspectRunner(g, board);
            Assert.AreEqual(WaitKind.Gaze, gaze.Kind);
            Assert.AreEqual(WaitActionKind.TeleportPlayer, gaze.Satisfy[0].Kind);

            Assert.AreEqual("enter:study", SignalCatalog.SignalForKey("player.in.study", true));
            Assert.AreEqual("exit:study", SignalCatalog.SignalForKey("player.in.study", false));
        }

        [Test]
        public void StageKeysAreReadOnlyAndNotSaved()
        {
            Assert.IsTrue(SignalMemory.IsSystemKey(Stage.OffstageKey));
            Assert.IsTrue(SignalMemory.IsSystemKey(SightWatch.DebugKey));
            Assert.IsFalse(SignalMemory.IsSaved(Stage.OffstageKey));
            Assert.IsFalse(SignalMemory.IsSaved(SightWatch.DebugKey));
        }
    }

    /// <summary>P1-b: the shipped day2.story (with day1.story, reactions.story and lines.csv).</summary>
    public class P1bDay2Tests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        static readonly string[] NavigationPoints =
        {
            "bedroom_door", "bed_side", "living_room", "fireplace", "farmhouse_door", "sheep_pen", "sheep_fence", "farm_junction", "farm_field", "stargaze_return",
            "kitchen_stove", "kitchen_counter", "dining_table", "house_rear_right", "house_rear_left", "stargazing_kuri", "cemetery", "study_room",
            "knife_rack", "task_board_kuri", "basement_entrance", "maze_entrance", "maze_return_gate",
        };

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

        static readonly string[] Beats =
            { "d2_wake", "d2_sheep", "d2_harvest", "d2_lunch", "d2_fireside", "d2_leave", "d2_investigate", "d2_return" };

        [Test]
        public void Day2ValidatesWithoutErrorsOrWarnings()
        {
            var lib = LoadShipped();
            var issues = StoryValidator.Validate(lib, NavigationPoints);
            // D3-A: the Day 1 stargazing length warnings (day1.story, "clock flow until=") are content warnings for the author.
            issues = issues.Where(i => !i.Message.StartsWith("clock flow until=", System.StringComparison.Ordinal)).ToList();
            Assert.IsEmpty(issues.Select(i => i.ToString()).ToList(), string.Join("\n", issues));
            foreach (var id in Beats)
            {
                var t = lib.Find(id);
                Assert.IsNotNull(t, id);
                Assert.AreEqual(TaskPriority.Story, t.Priority, id);
                Assert.IsTrue(t.Once, id);
            }
        }

        [Test]
        public void Day2LinesAreEnglishWithAToneAndTheFiresideIsLong()
        {
            var lib = LoadShipped();
            var voiced = lib.InlineLines.Where(l => l.File == "day2.story" && LineTable.IsVoiced(l)).ToList();
            Assert.Greater(voiced.Count, 60);
            foreach (var line in voiced)
            {
                Assert.IsFalse(line.Draft, line.Id);
                StringAssert.StartsWith("L_d2_", line.Id);
                Assert.IsNotEmpty(line.Tone, line.Id + " needs tone=\"...\"");
                string clean = TtsScript.CleanText(line.Text);
                Assert.IsFalse(clean.Any(c => c >= 0x4E00 && c <= 0x9FFF), line.Id + ": English only");
            }
            int fireside = lib.Find("d2_fireside").Steps.OfType<SayStep>().Count();
            // I-A: the fireside talk was compressed (about 35 -> 22 spoken lines); it is still the longest scene of the day
            Assert.GreaterOrEqual(fireside, 20, "the fireside talk is the longest scene");
            foreach (var other in lib.Tasks.Where(t => t.Id.StartsWith("d2_") && t.Id != "d2_fireside"))
                Assert.LessOrEqual(other.Steps.OfType<SayStep>().Count(), fireside, other.Id);
            Assert.IsTrue(voiced.Any(l => l.Text.Contains("If only it could stay like this forever.")));
            Assert.AreEqual(6, lib.Find("d2_fireside").Steps.OfType<WaitGazeStep>().Count(), "six answered silences");
        }

        [Test]
        public void TheNightNeedsNoHerVoiceWhileSheIsAway()
        {
            // D2-07 runs while she is offstage: hints are the player's thoughts, never her nudge lines.
            var lib = LoadShipped();
            foreach (var step in lib.Find("d2_investigate").Steps)
            {
                Assert.IsFalse(step is SayStep, step.Source);
                if (step is NudgeWaitStep wait) Assert.IsNull(wait.ElseLine, step.Source);
            }
        }

        // ------------------------------------------------------------------ D2-08 branches through the director

        sealed class Run
        {
            public FakeActor Actor;
            public Blackboard Board;
            public Director Director;

            public void Until(double seconds)
            {
                for (double t = Actor.Now; t < seconds; t += 0.25)
                {
                    Actor.Now = t;
                    Director.Tick();
                }
            }
        }

        static Run JumpToReturn(bool seen, string zone, bool inBed)
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1, ThinkDuration = 1 };
            var d = new Director(lib, board, actor);
            board.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(!seen));
            if (zone != null) board.SetSystem(StoryZoneCatalog.PlayerInKey(zone), StoryValue.From(true));
            if (inBed) SignalMemory.Record(board, "player_in_bed");
            Assert.IsNotNull(d.JumpToTask("d2_return"));
            return new Run { Actor = actor, Board = board, Director = d };
        }

        [Test]
        public void SeenInTheStudyIsSeriousAndWritesSuspicion25()
        {
            var run = JumpToReturn(true, "study", false);
            run.Until(15);
            CollectionAssert.Contains(run.Actor.Log, "say L_d2_caught_what");
            CollectionAssert.Contains(run.Actor.Log, "say L_d2_caught_late");
            Assert.AreEqual(25f, run.Board.GetFloat("suspicion"), 0.01f);
            Assert.IsTrue(run.Board.GetBool("d2.caught_study"));
            Assert.IsFalse(run.Board.GetBool("bed_locked"));
            CollectionAssert.DoesNotContain(run.Actor.Log, "goto bed_side", "the route stops where she saw the player");
        }

        [Test]
        public void SeenInTheHallwayIsGentleAndWritesSuspicion5()
        {
            var run = JumpToReturn(true, null, false);
            run.Until(15);
            CollectionAssert.Contains(run.Actor.Log, "say L_d2_caught_hall");
            Assert.AreEqual(5f, run.Board.GetFloat("suspicion"), 0.01f);
            Assert.IsTrue(run.Board.GetBool("d2.caught_hall"));
        }

        [Test]
        public void UnseenAndInBedGetsASoftGoodnight()
        {
            var run = JumpToReturn(false, "bedroom", true);
            run.Until(20);
            CollectionAssert.Contains(run.Actor.Log, "goto bed_side");
            CollectionAssert.Contains(run.Actor.Log, "say L_d2_goodnight_soft");
            Assert.AreEqual(0f, run.Board.GetFloat("suspicion"), 0.01f);
            Assert.IsFalse(run.Board.GetBool(SleepRules.HoldKey), "after her good night the player may fall asleep");
        }

        [Test]
        public void UnseenAndNotInBedSheGoesLooking()
        {
            var run = JumpToReturn(false, null, false);
            run.Until(15);
            Assert.IsTrue(run.Actor.Log.Any(e => e.StartsWith("approach player")), "she goes to find the player");
            CollectionAssert.Contains(run.Actor.Log, "say L_d2_caught_hall", "found outside the rooms");
        }

        [Test]
        public void JumpingIntoDay2DoesNotReplayDay1()
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1 };
            var d = new Director(lib, board, actor);
            Assert.IsNotNull(d.JumpToTask("d2_fireside"));
            foreach (var id in new[] { "intro_wake", "d1_dress", "d1_tea", "d1_bedtime", "d2_wake", "d2_lunch" })
                CollectionAssert.Contains(d.Completed, id);
            Assert.IsNotNull(d.JumpToTask("d2_investigate"));
            Assert.AreEqual("d2_investigate", d.Story.Task.Id);
            Assert.IsTrue(board.GetBool("d2.left"));
        }

        [Test]
        public void WakeUpOnDayThreeAbortsReturnAndMarksDayTwoDone()
        {
            var run = JumpToReturn(true, null, false);
            var emitted = new List<string>();
            run.Director.Emitted += emitted.Add;
            run.Until(25);
            Assert.IsTrue(run.Director.Story.IsActive);
            Assert.AreEqual("d2_return", run.Director.Story.Task.Id);

            run.Board.Set(SleepRules.DayKey, 3);
            run.Director.PostSignal(SignalMemory.SignalAwake);
            run.Actor.Log.Clear();
            emitted.Clear();

            run.Until(40);
            Assert.IsTrue(run.Board.GetBool("d2.done"), "d2.done should be true after waking on Day 3");
            Assert.IsFalse(run.Director.Story.IsActive, "d2_return should stay finished and not restart");
            Assert.IsFalse(run.Actor.Log.Any(e => e.Contains("L_d2_nag_") || e.Contains("L_d2_goodnight_soft")),
                "no nag or goodnight lines after waking up");
            Assert.IsFalse(emitted.Any(s => s == "bedtime:start" || s == SleepRules.SignalRequest),
                "no bedtime:start or sleep:request after waking up");
        }

        [Test]
        public void BedNagExitsImmediatelyWhenAlreadyDayThree()
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            board.Set(SleepRules.DayKey, 3);
            var actor = new FakeActor { LineDuration = 1, ThinkDuration = 1 };
            var d = new Director(lib, board, actor) { AutoRunStory = false, AutoRunReactions = false };
            var emitted = new List<string>();
            d.Emitted += emitted.Add;

            Assert.IsTrue(d.StartTaskById("d2_bed_nag"));
            d.Tick();
            Assert.IsFalse(d.Story.IsActive, "d2_bed_nag should exit immediately on Day 3+");
            Assert.IsFalse(actor.Log.Any(e => e.Contains("L_d2_nag_") || e.Contains("L_d2_goodnight_soft")));
            Assert.IsFalse(emitted.Any(s => s == "bedtime:start" || s == SleepRules.SignalRequest));
        }
    }
}
