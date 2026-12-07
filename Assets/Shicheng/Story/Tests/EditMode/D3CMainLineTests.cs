using System.IO;
using System.Linq;
using FarmSide.Story.Identity;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// D3-C (pure logic): the danger-tea stage machine with its 30 s offer timer, and the once-only rules of the main line
    /// (alarm, escalation of a Tea chase, restart after a capture, old-door lock, ending B). Plus: the shipped d3_*.story files
    /// parse and validate, and use the new "chase start ... from=marked".
    /// </summary>
    public class D3CMainLineTests : StoryTestBase
    {
        const double T0 = 100.0;

        /// <summary>A tea flow that is offering since T0.</summary>
        static MainLineLogic Offering()
        {
            var logic = new MainLineLogic();
            Assert.IsTrue(logic.OnControlMax(false));
            Assert.IsTrue(logic.Tea.BeginBrewing(false));
            Assert.IsTrue(logic.Tea.BeginOffer(T0));
            return logic;
        }

        // ------------------------------------------------------------------ danger tea

        [Test]
        public void ThePlayerMovingNeverRestartsTheTenSeconds()
        {
            var logic = Offering();
            var tea = logic.Tea;
            // a second tea:offer (or anything else that looks like a new offer) does not move the start
            Assert.IsFalse(tea.BeginOffer(T0 + 4), "already offering");
            Assert.AreEqual(T0, tea.OfferStart, 1e-9);
            Assert.AreEqual(6.0, tea.OfferLeft(T0 + 4), 1e-9);
            Assert.AreEqual(TeaEvent.None, tea.Poll(T0 + 9.9));
            Assert.AreEqual(TeaEvent.Expired, tea.Poll(T0 + 10.0), "10 real seconds after the cup was held out (V0.2 B07)");
        }

        [Test]
        public void AcceptingTheCupSettlesOnlyOnce()
        {
            var logic = Offering();
            var tea = logic.Tea;
            Assert.IsTrue(tea.Accept(T0 + 4));
            Assert.IsFalse(tea.Accept(T0 + 4), "same frame again");
            Assert.IsFalse(tea.Accept(T0 + 5));
            Assert.AreEqual(TeaEvent.None, tea.Poll(T0 + 11), "no expiry after the cup was taken");
            Assert.AreEqual(TeaEvent.None, tea.ForceExpire(), "V0.2 B07: the panel's tea:expired never settles after an accept");
            Assert.AreEqual(1, tea.Settled);
            Assert.AreEqual(TeaStage.Accepted, tea.Stage);
        }

        [Test]
        public void TimeoutSettlesOnlyOnceAndALateGrabIsTooLate()
        {
            var logic = Offering();
            var tea = logic.Tea;
            Assert.AreEqual(TeaEvent.Expired, tea.Poll(T0 + 30));
            Assert.AreEqual(TeaEvent.None, tea.Poll(T0 + 30), "same frame again");
            Assert.AreEqual(TeaEvent.None, tea.Poll(T0 + 45));
            Assert.IsFalse(tea.Accept(T0 + 30), "the grab in the same frame as the expiry loses");
            Assert.AreEqual(1, tea.Settled);
            Assert.AreEqual(TeaStage.Hunting, tea.Stage);
        }

        [Test]
        public void AGrabInTheExpiryFrameBeforeThePollDoesNotCountEither()
        {
            var logic = Offering();
            var tea = logic.Tea;
            Assert.IsFalse(tea.Accept(T0 + 30), "time is up: the expiry settles it");
            Assert.AreEqual(TeaEvent.Expired, tea.Poll(T0 + 30));
            Assert.AreEqual(1, tea.Settled);
        }

        [Test]
        public void RepeatedControlMaxStartsOneTea()
        {
            var logic = new MainLineLogic();
            Assert.IsTrue(logic.OnControlMax(false));
            Assert.IsFalse(logic.OnControlMax(false), "pending");
            Assert.IsFalse(logic.Tea.BeginBrewing(true), "she is asleep: wait for the natural wake-up");
            Assert.AreEqual(TeaStage.Pending, logic.Tea.Stage);
            Assert.IsTrue(logic.Tea.BeginBrewing(false));
            Assert.IsFalse(logic.OnControlMax(false), "brewing");
            logic.Tea.Finish();
            Assert.IsTrue(logic.OnControlMax(false), "after the tea is over (Control was capped on death) it can start again");
        }

        [Test]
        public void ControlMaxIsIgnoredDuringAChaseOrTheChase1Loop()
        {
            var logic = new MainLineLogic();
            Assert.IsFalse(logic.OnControlMax(true), "a chase is running");
            Assert.AreEqual(TeaStage.Idle, logic.Tea.Stage);
            logic.OnGateOpenFront(false);
            Assert.IsFalse(logic.OnControlMax(false), "alarm went off: the Chase 1 loop owns the world");
        }

        // ------------------------------------------------------------------ alarm, escalation

        [Test]
        public void TheAlarmIsHandledOnlyOnce()
        {
            var logic = new MainLineLogic();
            var first = logic.OnGateOpenFront(false);
            Assert.AreEqual(AlarmAction.StartChase1, first.Action);
            Assert.IsTrue(first.Prepare, "a fresh chase runs Prepare");
            Assert.IsFalse(first.RecycleCup);
            Assert.IsTrue(logic.AlarmHandled);
            Assert.AreEqual(DeathCause.Chase1, logic.Cause);
            Assert.AreEqual(AlarmAction.Ignore, logic.OnGateOpenFront(false).Action);
            Assert.AreEqual(AlarmAction.Ignore, logic.OnGateOpenFront(true).Action);
        }

        [Test]
        public void TheAlarmDuringTheTeaUpgradesTheRunningChaseWithoutANewPrepare()
        {
            var logic = Offering();
            logic.Tea.Poll(T0 + 30);        // Hunting
            logic.Tea.ChaseStarted();       // the Tea chase runs
            Assert.AreEqual(TeaStage.Chasing, logic.Tea.Stage);

            var r = logic.OnGateOpenFront(true);
            Assert.AreEqual(AlarmAction.UpgradeRunningChase, r.Action);
            Assert.IsFalse(r.Prepare, "no new Prepare");
            Assert.IsTrue(r.RecycleCup, "the cup is gone at once if it is still in her hand");
            Assert.AreEqual(DeathCause.Chase1, logic.Cause, "the cause becomes Chase1");
            Assert.AreEqual(TeaStage.Idle, logic.Tea.Stage, "the tea flow is over");
            Assert.AreEqual(AlarmAction.Ignore, logic.OnGateOpenFront(true).Action);
        }

        [Test]
        public void TheAlarmWhileOfferingTheCupRecyclesItAndStartsChase1()
        {
            var logic = Offering();
            var r = logic.OnGateOpenFront(false);
            Assert.AreEqual(AlarmAction.StartChase1, r.Action);
            Assert.IsTrue(r.RecycleCup);
            Assert.AreEqual(TeaStage.Idle, logic.Tea.Stage);
            Assert.IsFalse(logic.Tea.Accept(T0 + 5), "the cup is gone: a late grab does nothing");
        }

        // ------------------------------------------------------------------ restart after a capture

        [Test]
        public void ChaseOneRestartsOnlyOncePerReset()
        {
            var logic = new MainLineLogic();
            Assert.IsFalse(logic.OnChase1Reset(), "no alarm yet (a panel 'simulate Chase1 death'): nothing to restart");
            logic.OnGateOpenFront(false);
            Assert.IsTrue(logic.OnChase1Reset());
            Assert.IsFalse(logic.OnChase1Reset(), "the same reset again");
            Assert.IsTrue(logic.ConfirmRestart());
            Assert.IsFalse(logic.ConfirmRestart(), "one restart per reset");
            Assert.AreEqual(1, logic.RestartsIssued);
            Assert.IsTrue(logic.OnChase1Reset(), "caught again: a new reset");
            Assert.IsTrue(logic.ConfirmRestart());
            Assert.AreEqual(2, logic.RestartsIssued);
        }

        [Test]
        public void UnlockingTheOldDoorEndsTheLoopOnce()
        {
            var logic = new MainLineLogic();
            logic.OnGateOpenFront(false);
            Assert.IsTrue(logic.OnChase1Reset());
            Assert.IsTrue(logic.OnGateUnlocked());
            Assert.IsFalse(logic.OnGateUnlocked(), "repeated finale:gate_unlocked");
            Assert.IsTrue(logic.Chase1Done);
            Assert.IsFalse(logic.ConfirmRestart(), "the pending restart is cancelled");
            Assert.IsFalse(logic.OnChase1Reset(), "no more restarts after did.chase1_done");
            Assert.IsFalse(logic.Chase1Loop);
        }

        [Test]
        public void ARestoredSaveKeepsTheAlarmHandled()
        {
            var logic = new MainLineLogic();
            logic.Restore(true, false);
            Assert.AreEqual(AlarmAction.Ignore, logic.OnGateOpenFront(false).Action);
            Assert.IsTrue(logic.Chase1Loop);
        }

        // ------------------------------------------------------------------ ending B, Finale

        [Test]
        public void EndingBDoneIgnoresEverything()
        {
            var logic = new MainLineLogic { EndingBDone = true };
            Assert.IsFalse(logic.OnControlMax(false));
            Assert.AreEqual(TeaStage.Idle, logic.Tea.Stage);
            Assert.AreEqual(AlarmAction.Ignore, logic.OnGateOpenFront(false).Action);
            Assert.IsFalse(logic.AlarmHandled);
            Assert.IsFalse(logic.OnChase1Reset());
            Assert.IsFalse(logic.OnGateUnlocked());
            Assert.IsFalse(logic.Chase1Done);
        }

        [Test]
        public void FinaleEnterReleasesTheStoryForGood()
        {
            var logic = new MainLineLogic();
            logic.OnGateOpenFront(false);
            logic.OnChase1Reset();
            Assert.IsTrue(logic.OnFinaleEnter());
            Assert.IsFalse(logic.OnFinaleEnter(), "once");
            Assert.IsTrue(logic.Released);
            Assert.IsFalse(logic.ConfirmRestart());
            Assert.IsFalse(logic.OnControlMax(false), "retries inside the Finale never start the tea");
            Assert.AreEqual(AlarmAction.Ignore, logic.OnGateOpenFront(false).Action);
            Assert.IsFalse(logic.OnGateUnlocked());
        }

        // ------------------------------------------------------------------ shouts

        [TestCase(0f, 0)]
        [TestCase(33.9f, 0)]
        [TestCase(34f, 1)]
        [TestCase(66f, 1)]
        [TestCase(66.1f, 2)]
        [TestCase(100f, 2)]
        public void ShoutTiersFollowAnxiety(float anxiety, int tier) => Assert.AreEqual(tier, ChaseShoutRules.Tier(anxiety));

        [Test]
        public void ShoutsOnlyWhileHunting()
        {
            foreach (var s in new[] { ChaseState.Chase, ChaseState.Lost, ChaseState.Search, ChaseState.Patrol })
                Assert.IsTrue(ChaseShoutRules.Shouts(s), s.ToString());
            foreach (var s in new[] { ChaseState.None, ChaseState.Prepare, ChaseState.Guard, ChaseState.Caught, ChaseState.Exit })
                Assert.IsFalse(ChaseShoutRules.Shouts(s), s.ToString());
        }

        // ------------------------------------------------------------------ scripts

        const string DataFolder = "Assets/Shicheng/Story/Data";

        static readonly string[] Points =
        {
            "bedroom_door", "bed_side", "living_room", "fireplace", "farmhouse_door", "sheep_pen", "sheep_fence", "farm_junction", "farm_field", "stargaze_return",
            "kitchen_stove", "kitchen_counter", "dining_table", "stargazing_kuri", "cemetery", "study_room",
            "knife_rack", "task_board_kuri", "basement_entrance", "maze_entrance", "maze_return_gate", "Chase1_Checkpoint", "ending_b_kuri_wait",
        };

        static string Read(string relative) => File.ReadAllText(Path.Combine(DataFolder, relative));

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", Read("Scripts/reactions.story"));
            lib.AddScript("day1.story", Read("Scripts/day1.story"));
            lib.AddScript("day2.story", Read("Scripts/day2.story"));
            lib.AddScript("d3_main.story", Read("Scripts/d3_main.story"));
            lib.AddScript("d3_tea.story", Read("Scripts/d3_tea.story"));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        [Test]
        public void TheDay3ScriptsValidateWithoutErrors()
        {
            var lib = LoadShipped();
            Assert.IsEmpty(lib.Issues.Where(i => i.IsError).Select(i => i.ToString()).ToList());
            var issues = StoryValidator.Validate(lib, Points)
                .Where(i => (i.File ?? "").StartsWith("d3_", System.StringComparison.Ordinal)).ToList();
            Assert.IsEmpty(issues.Select(i => i.ToString()).ToList(), string.Join("\n", issues));
            foreach (var id in new[] { "d3_tea_run", "d3_chase1_go", "d3_basement" })
            {
                var t = lib.Find(id);
                Assert.IsNotNull(t, id);
                Assert.AreEqual(TaskPriority.Story, t.Priority, id);
            }
            foreach (var id in new[] { "d3_fuse", "d3_gate_key", "d3_old_key" })
                Assert.AreEqual(TaskPriority.Reaction, lib.Find(id).Priority, id);
        }

        [Test]
        public void TheDay3LinesAreEnglishWithATone()
        {
            var lib = LoadShipped();
            var voiced = lib.InlineLines.Where(l => (l.File ?? "").StartsWith("d3_", System.StringComparison.Ordinal) && LineTable.IsVoiced(l)).ToList();
            Assert.GreaterOrEqual(voiced.Count, 14);   // tea 2 + basement 3 + shouts 9
            foreach (var line in voiced)
            {
                StringAssert.StartsWith("L_d3_", line.Id);
                Assert.IsNotEmpty(line.Tone, line.Id + " needs tone=\"...\"");
                Assert.IsFalse(TtsScript.CleanText(line.Text).Any(c => c >= 0x4E00 && c <= 0x9FFF), line.Id + ": English only");
            }
            // every shout tier has the lines ChaseShouts looks for (2-3 each)
            for (int tier = 0; tier < 3; tier++)
                Assert.GreaterOrEqual(Enumerable.Range(1, 3).Count(n => lib.Lines.Contains(ChaseShoutRules.LineId(tier, n))), 2, "tier " + tier);
            Assert.IsTrue(voiced.Any(l => l.Text.Contains("You look tired, Sunshine. I made you some tea.")));
            Assert.IsTrue(voiced.Any(l => l.Text.Contains("Oh! I forgot the honey. Just a moment, Sunshine~")));
            Assert.IsTrue(voiced.Any(l => l.Text.Contains("Please… it's dangerous out there. Don't go.")));
        }

        [Test]
        public void ChaseStartFromMarkedParsesAndNeedsNoStoryPoint()
        {
            var r = StoryParser.Parse("task t priority=story once\n  chase start cause=Tea from=marked\n  wait_signal chase:end\nend\n", "c.story");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Errors));
            var step = (ChaseStep)r.Tasks[0].Steps[0];
            Assert.AreEqual(ChaseTask.FromMarked, step.From);
            var refs = new StoryRefs();
            step.CollectRefs(refs);
            Assert.IsEmpty(refs.Points, "'marked' is not a StoryPoint");
        }

        [Test]
        public void TeaCupCandidateFiltersGrabbedAndFarCups()
        {
            Assert.IsFalse(TeaCupCandidateLogic.IsEligible(true, 1.0f));
            Assert.IsFalse(TeaCupCandidateLogic.IsEligible(false, 4.1f));
            Assert.IsFalse(TeaCupCandidateLogic.IsEligible(false, float.PositiveInfinity));
            Assert.IsFalse(TeaCupCandidateLogic.IsEligible(false, float.NaN));
            Assert.IsTrue(TeaCupCandidateLogic.IsEligible(false, 4.0f));

            Assert.AreEqual(-1, TeaCupCandidateLogic.PickBest(new[]
            {
                new TeaCupCandidateLogic.Candidate(0, true, 0.5f),
                new TeaCupCandidateLogic.Candidate(1, false, 4.5f),
                new TeaCupCandidateLogic.Candidate(2, false, float.PositiveInfinity),
            }));

            Assert.AreEqual(2, TeaCupCandidateLogic.PickBest(new[]
            {
                new TeaCupCandidateLogic.Candidate(0, true, 0.4f),
                new TeaCupCandidateLogic.Candidate(1, false, 3.6f),
                new TeaCupCandidateLogic.Candidate(2, false, 1.8f),
                new TeaCupCandidateLogic.Candidate(3, false, 5.2f),
            }));
        }

        [Test]
        public void SeekWithMaxTimeoutAndSilentContinuesWithoutCallLine()
        {
            foreach (var status in new[] { MoveStatus.Moving, MoveStatus.Unreachable })
            {
                var lib = Load("task t once\n  seek player max=6 silent=true\n  set done true\nend\n");
                var actor = new FakeActor { StatusAfterMoveCommand = status, PlayerDistance = 12f, Talk = 2f };
                var board = new Blackboard();
                var runner = StartTask(lib, "t", actor, board);
                TickAt(runner, actor, 0.0);
                TickAt(runner, actor, 5.9);
                Assert.IsFalse(board.GetBool("done"));
                Assert.AreEqual(0, actor.Count("say L_seek_call"));
                TickAt(runner, actor, 6.0);
                Assert.IsTrue(board.GetBool("done"));
                Assert.AreEqual(0, actor.Count("say L_seek_call"));
                CollectionAssert.Contains(actor.Log, "stop");
                CollectionAssert.Contains(actor.Log, "face player");
            }

            var shipped = LoadShipped();
            var seek = shipped.Find("d3_tea_run").Steps.OfType<SeekStep>().Single();
            Assert.AreEqual(6f, seek.MaxSeconds);
            Assert.IsTrue(seek.Silent);
        }

        [Test]
        public void TeaMoveWatchdogAdvancesMoveStepsWhenStalled()
        {
            var go = new GotoStep { PointId = "kitchen_stove" };
            var seek = new SeekStep();
            var follow = new FollowStep { On = true };
            var wait = new WaitSignalStep { Pattern = "tea:accepted" };

            Assert.AreEqual(TeaWatchdogAction.None, TeaMoveWatchdog.Evaluate(go, false, 5.9f));
            Assert.AreEqual(TeaWatchdogAction.AdvanceStep, TeaMoveWatchdog.Evaluate(go, false, 6.0f));
            Assert.AreEqual(TeaWatchdogAction.AdvanceStep, TeaMoveWatchdog.Evaluate(seek, false, 6.1f));
            Assert.AreEqual(TeaWatchdogAction.AdvanceStep, TeaMoveWatchdog.Evaluate(follow, true, 6.0f));
            Assert.AreEqual(TeaWatchdogAction.None, TeaMoveWatchdog.Evaluate(wait, false, 6.5f));
            Assert.AreEqual(TeaWatchdogAction.StopFollow, TeaMoveWatchdog.Evaluate(wait, true, 6.0f));
        }

        // ------------------------------------------------------------------ Day 2 night early escape

        sealed class FakeChaseWorld : IChaseWorld
        {
            public ChaseSettings Settings { get; } = new ChaseSettings();
            public bool HasPlayer => true;
            public Vector3 PlayerPosition => new Vector3(0f, 0f, 10f);
            public float PlayerDistance => 10f;
            public Vector3 NpcPosition => Vector3.zero;
            public Vector3 NpcForward => Vector3.forward;
            public bool CanSeePlayer(float range, float fovDegrees) => false;
            public bool ClearLineToPlayer() => false;
            public bool PlayerInEstate => true;
            public bool InEstate(Vector3 groundPosition) => true;
            public float Anxiety => 0f;
            public bool TryReachablePoint(string pointId, out Vector3 position) { position = new Vector3(0f, 0f, 10f); return true; }
            public void GoToMoving(Vector3 position, float stopDistance) { }
            public void ApplyGait(NpcGait gait, float targetSpeed) { }
            public float MeasuredSpeed => 0f;
            public void LookAt(Vector3 worldPoint) { }
            public void ClearLook() { }
            public void Begin() { }
            public void End() { }
        }

        [Test]
        public void Day2NightEarlyEscapeEligibilityAndFormalRules()
        {
            // Day 2 night (d2.left = true, d2.done = false, awake) triggers
            Assert.IsTrue(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Story, 2, true, false, false));

            // Negative gates
            Assert.IsFalse(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Story, 2, false, false, false), "d2.left false (Day 2 daytime)");
            Assert.IsFalse(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Story, 2, true, true, false), "d2.done true");
            Assert.IsFalse(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Story, 2, true, false, true), "player sleeping");
            Assert.IsFalse(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Story, 1, true, false, false), "Day 1 never triggers");
            Assert.IsFalse(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Settled, 2, true, false, false), "Sandbox / Farm Life never triggers");
            Assert.IsFalse(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.EndingB, 2, true, false, false), "Ending B never triggers");

            // Formal gate
            Assert.IsTrue(EarlyEscapeRules.IsFormal(StatPhase.Free, false), "Day 3+ formal story unchanged");
            Assert.IsFalse(EarlyEscapeRules.IsFormal(StatPhase.Story, false), "Day 1-2 without d2.escape");
            Assert.IsTrue(EarlyEscapeRules.IsFormal(StatPhase.Story, true), "Day 2 early escape is formal");
            Assert.IsFalse(EarlyEscapeRules.IsFormal(StatPhase.Settled, true), "Sandbox unaffected");
            Assert.IsFalse(EarlyEscapeRules.IsFormal(StatPhase.EndingB, true), "Ending B unaffected");
        }

        [Test]
        public void Day2NightEarlyEscapeWarpsUnseenToKnifeRackStartsChase1OnceAndHandlesChain()
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            board.Set("day", 2);
            board.Set("d1.wake", true);
            board.Set("d1.done", true);
            board.Set("d2.fireside_done", true);
            board.Set("d2.left", true);
            board.Set("bed_locked", true);
            board.Set("sleep.hold", true);

            var actor = new FakeActor { IsOffstage = true, Unseen = true };
            var director = new Director(lib, board, actor);
            director.Chase.World = new FakeChaseWorld();
            director.Bedtime.OnSignal(BedtimeCurfew.SignalStart, 0, board);

            // Start d2_investigate as in Day 2 night
            Assert.IsTrue(director.StartTaskById("d2_investigate"));
            director.Tick();
            Assert.IsTrue(director.Story.IsActive);
            Assert.AreEqual("d2_investigate", director.Story.Task.Id);

            // Trigger Day 2 night early escape
            Assert.IsTrue(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Story, board.GetInt("day", 1),
                board.GetBool("d2.left"), board.GetBool("d2.done"), false));
            director.AbortAll(keepOffstage: true);
            Assert.IsTrue(actor.IsOffstage, "stays offstage until unseen warp to knife_rack");
            Assert.AreEqual(BedtimeCurfew.Phase.Off, director.Bedtime.Current);

            board.Set(SleepRules.LockedKey, false);
            board.Set(SleepRules.HoldKey, false);
            board.Set("d2.left", true);
            board.Set("d2.note_read", true);
            board.Set("d2.done", true);
            board.Set("d2.escape", true);
            board.Set("d2.escape_warp", true);

            Assert.IsTrue(EarlyEscapeRules.IsFormal(StatPhase.Story, board.GetBool("d2.escape")));
            var logic = new MainLineLogic();
            var first = logic.OnGateOpenFront(director.Chase.IsActive);
            Assert.AreEqual(AlarmAction.StartChase1, first.Action);
            board.Set("did.alarm", true);

            // Second gate_open:front does not repeat
            Assert.AreEqual(AlarmAction.Ignore, logic.OnGateOpenFront(director.Chase.IsActive).Action);

            Assert.IsTrue(director.StartTaskById("d3_chase1_go"));
            for (int i = 0; i < 20; i++)
            {
                actor.Now += 0.1;
                director.Tick();
            }

            Assert.IsFalse(actor.IsOffstage, "came onstage at knife_rack");
            CollectionAssert.Contains(actor.Log, "warp knife_rack point");
            CollectionAssert.DoesNotContain(actor.Log, "goto knife_rack");
            CollectionAssert.Contains(actor.Log, "hold knife left");
            Assert.IsTrue(director.Chase.IsActive);
            Assert.AreEqual(DeathCause.Chase1, director.Chase.Cause);
            Assert.AreEqual(2, board.GetInt("day", 1), "day remains 2");
            Assert.IsFalse(board.GetBool("mode.free"), "clock / mode stays Day 2 Story");
            Assert.IsFalse(board.GetBool("d2.escape_warp"));

            // Chase 1 reset, old door unlock, finale enter all remain valid under Formal
            director.Chase.Stop("caught");
            Assert.IsTrue(logic.OnChase1Reset());
            Assert.IsTrue(logic.ConfirmRestart());
            Assert.IsTrue(logic.OnGateUnlocked());
            Assert.IsTrue(logic.Chase1Done);
            Assert.IsTrue(logic.OnFinaleEnter());
            Assert.IsTrue(logic.Released);
        }

        [Test]
        public void D2EscapeSurvivesStorySaveCaptureAndApply()
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            board.Set("day", 2);
            board.Set("d2.left", true);
            board.Set("d2.note_read", true);
            board.Set("d2.done", true);
            board.Set("d2.escape", true);
            board.Set("did.alarm", true);

            var actor = new FakeActor();
            var director = new Director(lib, board, actor);
            var state = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Story, Day = 2 };
            var data = StorySave.Capture(director, board, state, new RewardBook(new RewardTable()), null);
            var savedEscape = data.blackboard.Find(v => v.key == "d2.escape");
            Assert.IsNotNull(savedEscape);
            Assert.AreEqual("true", savedEscape.value);

            var board2 = new Blackboard();
            var actor2 = new FakeActor();
            var director2 = new Director(lib, board2, actor2);
            var state2 = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Story };
            StorySave.Apply(data, director2, board2, state2, new RewardBook(new RewardTable()), null);

            Assert.AreEqual(2, board2.GetInt("day", 1));
            Assert.IsTrue(board2.GetBool("d2.escape"));
            Assert.IsTrue(board2.GetBool("did.alarm"));
            Assert.IsTrue(EarlyEscapeRules.IsFormal(StatPhase.Story, board2.GetBool("d2.escape")));

            var logic2 = new MainLineLogic();
            logic2.Restore(board2.GetBool("did.alarm"), board2.GetBool("did.chase1_done"));
            Assert.IsTrue(logic2.Chase1Loop);
            Assert.AreEqual(AlarmAction.Ignore, logic2.OnGateOpenFront(false).Action);
        }

        [Test]
        public void Day3NormalChase1StillWalksToKnifeRackAndSandboxIsUnaffected()
        {
            var lib = LoadShipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            board.Set("day", 3);

            var actor = new FakeActor();
            var director = new Director(lib, board, actor);
            director.Chase.World = new FakeChaseWorld();
            Assert.IsTrue(EarlyEscapeRules.IsFormal(StatPhase.Free, false));
            Assert.IsFalse(EarlyEscapeRules.IsDay2NightEarlyEscape(StatPhase.Settled, 2, true, false, false));

            Assert.IsTrue(director.StartTaskById("d3_chase1_go"));
            for (int i = 0; i < 20; i++)
            {
                actor.Now += 0.1;
                director.Tick();
            }

            CollectionAssert.Contains(actor.Log, "goto knife_rack");
            CollectionAssert.DoesNotContain(actor.Log, "warp knife_rack point");
            CollectionAssert.Contains(actor.Log, "hold knife left");
            Assert.IsTrue(director.Chase.IsActive);
        }
    }
}
