using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// D3-D (pure logic): the find / check interval formulas and their end points, timers that stand still while paused, the task
    /// board (only signals after the posting, no repeated kind, at most 3 open, 08:00 clears only the done lines), the rewards
    /// (Control untouched by default, D-19), the stalk chances and the "seen for 1 s in a row" watch with its reset, the
    /// no-repeat line pick, and the shipped kuri_social.story (parses, validates, English lines with tones, the 3 + 1 tasks).
    /// </summary>
    public class D3DSocialTests : StoryTestBase
    {
        static SocialSettings NoJitter() => new SocialSettings { jitter = 0f };

        // ------------------------------------------------------------------ intervals

        [Test]
        public void FindIntervalGoesFrom240To90WithAffectionAndSpreadsAQuarter()
        {
            var s = new SocialSettings();
            Assert.AreEqual(240f, SocialTimers.FindInterval(s, 0f, 0.5f), 1e-3f, "affection 0, no spread");
            Assert.AreEqual(90f, SocialTimers.FindInterval(s, 100f, 0.5f), 1e-3f, "affection 100, no spread");
            Assert.AreEqual(165f, SocialTimers.FindInterval(s, 50f, 0.5f), 1e-3f);
            Assert.AreEqual(240f * 0.75f, SocialTimers.FindInterval(s, 0f, 0f), 1e-3f, "-25 %");
            Assert.AreEqual(240f * 1.25f, SocialTimers.FindInterval(s, 0f, 1f), 1e-3f, "+25 %");
            Assert.AreEqual(90f * 0.75f, SocialTimers.FindInterval(s, 100f, 0f), 1e-3f);
            Assert.AreEqual(90f * 1.25f, SocialTimers.FindInterval(s, 100f, 1f), 1e-3f);
        }

        [Test]
        public void CheckIntervalGoesFrom150To30WithPressure()
        {
            var s = new SocialSettings();
            Assert.AreEqual(150f, SocialTimers.CheckInterval(s, 0f, 0.5f), 1e-3f);
            Assert.AreEqual(30f, SocialTimers.CheckInterval(s, 1f, 0.5f), 1e-3f);
            Assert.AreEqual(90f, SocialTimers.CheckInterval(s, 0.5f, 0.5f), 1e-3f);
            Assert.AreEqual(30f * 0.75f, SocialTimers.CheckInterval(s, 1f, 0f), 1e-3f);
            Assert.AreEqual(150f * 1.25f, SocialTimers.CheckInterval(s, 0f, 1f), 1e-3f);
            // out-of-range inputs are clamped, not extrapolated
            Assert.AreEqual(240f, SocialTimers.FindInterval(s, -20f, 0.5f), 1e-3f);
            Assert.AreEqual(30f, SocialTimers.CheckInterval(s, 3f, 0.5f), 1e-3f);
        }

        // ------------------------------------------------------------------ timers

        [Test]
        public void TimersStandStillWhilePausedAndRunIndependently()
        {
            var s = NoJitter();
            var t = new SocialTimers();
            t.ScheduleFind(s, 0f, 0.5f);       // 240
            t.ScheduleCheck(s, 1f, 0.5f);      // 30
            for (int i = 0; i < 100; i++) t.Tick(10f, true);   // 1000 paused seconds
            Assert.AreEqual(240.0, t.FindLeft, 1e-6, "nothing accumulated while paused");
            Assert.AreEqual(30.0, t.CheckLeft, 1e-6);
            Assert.IsFalse(t.FindDue);
            Assert.IsFalse(t.CheckDue);

            t.Tick(20f, false);
            Assert.AreEqual(220.0, t.FindLeft, 1e-6);
            t.Tick(10f, false);
            Assert.IsTrue(t.CheckDue, "30 s of running time");
            Assert.IsFalse(t.FindDue, "the find timer is independent");
            t.Tick(5f, true);
            Assert.AreEqual(210.0, t.FindLeft, 1e-6, "paused again: unchanged");
            t.Tick(210f, false);
            Assert.IsTrue(t.FindDue);
        }

        // ------------------------------------------------------------------ task board

        static CommissionBoard NewBoard() => new CommissionBoard { Capacity = 5, MaxActive = 3 };

        [Test]
        public void OnlySignalsAfterThePostingCount()
        {
            var board = NewBoard();
            Assert.IsNull(board.OnSignal("watered:plot_1", 1.0), "nothing posted yet: the early signal is lost");
            Assert.IsNotNull(board.Post(CommissionKind.Water, 5.0));
            Assert.IsNull(board.OnSignal("harvested:plot_1", 6.0), "another kind does not count");
            var done = board.OnSignal("watered:plot_2", 7.0);
            Assert.IsNotNull(done);
            Assert.IsTrue(done.Done);
            Assert.AreEqual(2.0, done.DoneAt - done.PostedAt, 1e-9);
            Assert.IsNull(board.OnSignal("watered:plot_2", 8.0), "a done line does not complete twice");
        }

        [Test]
        public void EveryKindIsCompletedBySignalsThatExist()
        {
            foreach (var def in CommissionCatalog.All)
            {
                var board = NewBoard();
                board.Post(def.Kind, 0);
                Assert.IsNotNull(board.OnSignal(def.PanelSignal, 1), def.Id + ": the panel button must complete it");
            }
            var b = NewBoard();
            b.Post(CommissionKind.Dish, 0);
            Assert.IsNotNull(b.OnSignal("served:dish", 1), "served:* (Yunfan)");
            var c = NewBoard();
            c.Post(CommissionKind.Sweep, 0);
            Assert.IsNull(c.OnSignal("task_done:indoor_day1", 1), "only the sweep task counts");
            Assert.IsNotNull(c.OnSignal("task_done:sweep_dust", 2));
        }

        [Test]
        public void NoRepeatedKindAndAtMostThreeOpen()
        {
            var board = NewBoard();
            Assert.IsNotNull(board.Post(CommissionKind.Water, 0));
            Assert.IsNull(board.Post(CommissionKind.Water, 1), "same kind twice");
            Assert.IsNotNull(board.Post(CommissionKind.Sweep, 2));
            Assert.IsNotNull(board.Post(CommissionKind.Tea, 3));
            Assert.AreEqual(3, board.ActiveCount);
            Assert.IsFalse(board.CanPost(CommissionKind.Dish), "three open already");
            Assert.IsEmpty(board.Postable());

            board.OnSignal("task_done:sweep_dust", 4);   // one done: two open
            Assert.IsTrue(board.CanPost(CommissionKind.Dish), "room for one more open");
            Assert.IsFalse(board.CanPost(CommissionKind.Sweep), "a done line still counts as on the board: no repeat before 08:00");
            // G: the pool grew (milk / till / shear / house plant, all real teammate signals)
            CollectionAssert.AreEquivalent(new[] { CommissionKind.Dish, CommissionKind.Harvest, CommissionKind.FeedSheep,
                CommissionKind.MilkCow, CommissionKind.Till, CommissionKind.ShearSheep, CommissionKind.Houseplant }, board.Postable());
        }

        [Test]
        public void TheBoardNeverHoldsMoreThanItsCapacity()
        {
            var board = new CommissionBoard { Capacity = 5, MaxActive = 10 };
            foreach (var def in CommissionCatalog.All.Take(5)) Assert.IsNotNull(board.Post(def.Kind, 0));
            Assert.IsFalse(board.CanPost(CommissionKind.FeedSheep), "5 lines is the board");
            Assert.AreEqual(5, board.Entries.Count);
        }

        [Test]
        public void EightOClockClearsOnlyTheDoneLines()
        {
            var board = NewBoard();
            board.Post(CommissionKind.Water, 0);
            board.Post(CommissionKind.Sweep, 0);
            board.Post(CommissionKind.Tea, 0);
            board.OnSignal("watered:plot_1", 1);
            board.OnSignal("gift:tea", 1);
            Assert.AreEqual(2, board.ClearDone());
            Assert.AreEqual(1, board.Entries.Count);
            Assert.AreEqual(CommissionKind.Sweep, board.Entries[0].Kind, "the open line crosses the day");
            Assert.IsFalse(board.Entries[0].Done);
            Assert.AreEqual(0, board.ClearDone(), "nothing left to clear");
            Assert.IsTrue(board.CanPost(CommissionKind.Water), "a cleared kind can be handed out again");
        }

        [Test]
        public void NothingIsHandedOutAtControl100OrDuringTheTeaOrAChase()
        {
            Assert.IsTrue(CommissionGate.MayPost(99f, false, false));
            Assert.IsFalse(CommissionGate.MayPost(100f, false, false), "danger tea territory");
            Assert.IsFalse(CommissionGate.MayPost(10f, true, false), "the tea is running");
            Assert.IsFalse(CommissionGate.MayPost(10f, false, true), "a chase is running");
        }

        [Test]
        public void RewardsPayAffectionAndTrustAndLeaveControlAloneByDefault()
        {
            var s = new SocialSettings();
            Assert.AreEqual(2, CommissionReward.Compute(s, 10, 0.0).Affection);
            Assert.AreEqual(4, CommissionReward.Compute(s, 10, 0.999999).Affection);
            for (double r = 0; r <= 1.0; r += 0.05)
            {
                int a = CommissionReward.Compute(s, 10, r).Affection;
                Assert.That(a, Is.InRange(2, 4));
            }
            Assert.AreEqual(2, CommissionReward.Compute(s, 100, 0.5).Trust, "fast");
            Assert.AreEqual(1, CommissionReward.Compute(s, 400, 0.5).Trust, "slow");
            Assert.AreEqual(0, CommissionReward.Compute(s, 5000, 0.5).Trust, "very late");
            Assert.AreEqual(0f, CommissionReward.Compute(s, 10, 0.5).ControlDelta, "D-19: commissions do not lower Control");
            s.controlReduction = 8f;
            Assert.AreEqual(-8f, CommissionReward.Compute(s, 10, 0.5).ControlDelta, "the optional parameter");
        }

        [Test]
        public void TheBoardTextShowsAtMostFiveLinesWithGreenCheckAndStrikethroughWhenDone()
        {
            var board = new CommissionBoard { Capacity = 5, MaxActive = 10 };
            foreach (var def in CommissionCatalog.All) board.Post(def.Kind, 0);   // only 5 fit
            Assert.AreEqual(5, board.Entries.Count);
            board.OnSignal("watered:plot_1", 1);
            string text = CommissionBoardText.Format(board.Entries, 5);
            Assert.AreEqual(5 + 1, text.Split('\n').Length, "header + 5 lines");
            StringAssert.Contains("<s>", text);
            StringAssert.Contains(CommissionBoardText.Check, text);
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(text, "<s>").Count, "only the done line is struck");
            StringAssert.Contains("(nothing yet)", CommissionBoardText.Format(null));
        }

        // ------------------------------------------------------------------ stalk

        [Test]
        public void StalkChanceFollowsTheControlTier()
        {
            var s = new SocialSettings();
            Assert.AreEqual(0f, StalkRules.Chance(s, 59.9f));
            Assert.AreEqual(0.30f, StalkRules.Chance(s, 60f), 1e-6f);
            Assert.AreEqual(0.30f, StalkRules.Chance(s, 79.9f), 1e-6f);
            Assert.AreEqual(0.60f, StalkRules.Chance(s, 80f), 1e-6f);
            Assert.AreEqual(0.60f, StalkRules.Chance(s, 99.9f), 1e-6f);
            Assert.AreEqual(0f, StalkRules.Chance(s, 100f), "100 = the danger tea owns her");
            Assert.IsTrue(StalkRules.ShouldStalk(s, 65f, 0.29));
            Assert.IsFalse(StalkRules.ShouldStalk(s, 65f, 0.31));
            Assert.IsTrue(StalkRules.ShouldStalk(s, 90f, 0.59));
            Assert.IsFalse(StalkRules.ShouldStalk(s, 30f, 0.0));
        }

        [Test]
        public void SeenForOneSecondInARowIsBustedAndAnyBreakResetsIt()
        {
            var w = new StalkWatch(1f, 25f);
            Assert.AreEqual(StalkEvent.None, w.Tick(0.4f, true));
            Assert.AreEqual(StalkEvent.None, w.Tick(0.4f, true));
            Assert.AreEqual(0.8f, w.SeenFor, 1e-5f);
            Assert.AreEqual(StalkEvent.None, w.Tick(0.1f, false), "out of view for a moment");
            Assert.AreEqual(0f, w.SeenFor, "the 1 s starts over");
            Assert.AreEqual(StalkEvent.None, w.Tick(0.4f, true));
            Assert.AreEqual(StalkEvent.None, w.Tick(0.4f, true));
            Assert.AreEqual(StalkEvent.Busted, w.Tick(0.4f, true), "1.2 s in a row");
            Assert.AreEqual(StalkEvent.None, w.Tick(0.4f, true), "settled once");
            Assert.AreEqual(StalkEvent.Busted, w.Result);
        }

        [Test]
        public void TheStalkGivesUpAfterTwentyFiveSecondsAndNeverBeforeWhileUnseen()
        {
            var w = new StalkWatch(1f, 25f);
            for (int i = 0; i < 24; i++) Assert.AreEqual(StalkEvent.None, w.Tick(1f, false));
            Assert.AreEqual(StalkEvent.GaveUp, w.Tick(1f, false));
            Assert.AreEqual(StalkEvent.None, w.Tick(1f, true), "already over");
            Assert.AreEqual(25f, w.Elapsed, 1e-4f);
        }

        [Test]
        public void TheFollowPointIsSideBehindAndOutsideTheViewCone()
        {
            var fwd = new Vector3(0f, 0f, 1f);
            foreach (float side in new[] { 1f, -1f })
            {
                var dir = StalkRules.BehindDirection(fwd, 110f, 25f, side);
                Assert.AreEqual(1f, dir.magnitude, 1e-4f);
                Assert.IsFalse(StalkRules.InViewCone(fwd, dir * 4f, 110f), "a point 4 m that way is outside the 110 degree cone");
                Assert.AreEqual(135f, Vector3.Angle(fwd, dir), 0.1f);
                Assert.AreEqual(side > 0f ? 1 : -1, System.Math.Sign(dir.x), "on the requested side");
            }
            // a wide headset FOV pushes the point further round, never into view
            var wide = StalkRules.BehindDirection(fwd, 300f, 25f, 1f);
            Assert.IsFalse(StalkRules.InViewCone(fwd, wide, 290f));
            Assert.IsTrue(StalkRules.InViewCone(fwd, fwd * 3f, 110f));
        }

        // ------------------------------------------------------------------ lines

        [Test]
        public void TheLinePickNeverRepeatsTheLastLineAndStaysInRange()
        {
            for (int count = 2; count <= 6; count++)
                for (int last = -1; last < count; last++)
                    for (double r = 0; r <= 1.0; r += 0.01)
                    {
                        int n = LinePick.Next(count, last, r);
                        Assert.That(n, Is.InRange(0, count - 1));
                        if (last >= 0) Assert.AreNotEqual(last, n, $"count {count} last {last} r {r}");
                    }
            Assert.AreEqual(0, LinePick.Next(1, 0, 0.5), "a single line has to repeat");
            // every line can be reached
            var seen = new System.Collections.Generic.HashSet<int>();
            for (double r = 0; r < 1.0; r += 0.01) seen.Add(LinePick.Next(6, 2, r));
            CollectionAssert.AreEquivalent(new[] { 0, 1, 3, 4, 5 }, seen);
        }

        // ------------------------------------------------------------------ the shipped script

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
            lib.AddScript("kuri_social.story", Read("Scripts/kuri_social.story"));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        [Test]
        public void TheSocialScriptValidatesAndHasItsFourTasks()
        {
            var lib = LoadShipped();
            Assert.IsEmpty(lib.Issues.Where(i => i.IsError).Select(i => i.ToString()).ToList());
            var issues = StoryValidator.Validate(lib, Points)
                .Where(i => (i.File ?? "").StartsWith("kuri_social", System.StringComparison.Ordinal)).ToList();
            Assert.IsEmpty(issues.Select(i => i.ToString()).ToList(), string.Join("\n", issues));
            foreach (var id in new[] { "d3_social_find", "d3_social_check", "d3_social_hold" })
                Assert.AreEqual(TaskPriority.Story, lib.Find(id).Priority, id);
            var hm = lib.Find("d3_hm");
            Assert.AreEqual(TaskPriority.Reaction, hm.Priority);
            Assert.AreEqual(10f, hm.Cooldown, "the Hm? cooldown");
            Assert.IsFalse(hm.InterruptStory, "Hm? never interrupts a story task, a chase or the tea");
        }

        [Test]
        public void TheSocialLinesAreEnglishWithATone()
        {
            var lib = LoadShipped();
            var voiced = lib.InlineLines.Where(l => (l.File ?? "").StartsWith("kuri_social", System.StringComparison.Ordinal) && LineTable.IsVoiced(l)).ToList();
            Assert.GreaterOrEqual(voiced.Count, 40);
            foreach (var line in voiced)
            {
                StringAssert.StartsWith("L_d3_", line.Id);
                Assert.IsNotEmpty(line.Tone, line.Id + " needs tone=\"...\"");
                Assert.IsFalse(TtsScript.CleanText(line.Text).Any(c => c >= 0x4E00 && c <= 0x9FFF), line.Id + ": English only");
            }
            Assert.AreEqual(voiced.Count, voiced.Select(l => l.Text).Distinct().Count(), "no two lines say the same thing");

            int Count(string prefix, int max) => Enumerable.Range(1, max).Count(n => lib.Lines.Contains(prefix + n));
            Assert.That(Count("L_d3_chat_c_", 8), Is.InRange(4, 8), "close chat");
            Assert.That(Count("L_d3_chat_f_", 8), Is.InRange(4, 8), "familiar chat");
            Assert.That(Count("L_d3_check_req_", 3), Is.InRange(2, 3), "request");
            Assert.That(Count("L_d3_check_rem_", 3), Is.InRange(2, 3), "reminder");
            Assert.That(Count("L_d3_cover_", 3), Is.InRange(2, 3), "cover");
            foreach (var def in CommissionCatalog.All)
            {
                Assert.That(Count("L_d3_post_" + def.Id + "_", 2), Is.InRange(1, 2), def.Id + " post");
                Assert.IsTrue(lib.Lines.Contains("L_d3_done_" + def.Id), def.Id + " done");
            }
            Assert.IsTrue(voiced.Any(l => l.Text.Contains("Oh! There you are, Sunshine.")));
            Assert.IsTrue(voiced.Any(l => l.Text.Contains("Could you not...? For me?")));
            Assert.IsTrue(voiced.Any(l => l.Id == "L_d3_hm" && l.Tone == "curious, wary"));
        }

        [Test]
        public void OvernightMixedCompletedAndUnfinishedTasksAcrossTwoDays_SurviveRefreshAndSaveRestore()
        {
            // Day 1 fixed board: complete water, partial progress on wood (2/5), untouched stone (0/3).
            var fixedBoard = new FixedTaskBoard();
            fixedBoard.Reset(1);
            var completed = new System.Collections.Generic.List<BoardTaskEntry>();
            fixedBoard.OnSignal("collected:wood", completed);
            fixedBoard.OnSignal("collected:wood", completed);
            fixedBoard.OnSignal("task_done:water_houseplant", completed);
            Assert.AreEqual(1, completed.Count);
            Assert.AreEqual("water", completed[0].Def.Id);

            // Day 3+ commission board: post 3, finish 2, leave 1 open.
            var commBoard = NewBoard();
            commBoard.Post(CommissionKind.Water, 10);
            commBoard.Post(CommissionKind.Sweep, 12);
            commBoard.Post(CommissionKind.Tea, 14);
            commBoard.OnSignal("watered:plot_1", 20);
            commBoard.OnSignal("gift:tea_cup", 22);

            // Save & restore via StorySave.
            var lib = new StoryLibrary();
            var board = new Blackboard();
            var state = new NpcStateModel(new NpcStatsSettings());
            var dir = new Director(lib, board, new FakeActor());
            var save = StorySave.Capture(dir, board, state, null, null, fixedBoard: fixedBoard, commissionBoard: commBoard);
            string json = StorySave.ToJson(save);

            var fixed2 = new FixedTaskBoard();
            var comm2 = NewBoard();
            StorySave.Apply(StorySave.FromJson(json), new Director(lib, new Blackboard(), new FakeActor()), new Blackboard(),
                new NpcStateModel(new NpcStatsSettings()), null, null, fixedBoard: fixed2, commissionBoard: comm2);

            Assert.AreEqual(1, fixed2.Day);
            Assert.AreEqual(3, fixed2.Entries.Count);
            Assert.AreEqual(2, fixed2.Entries.First(e => e.Def.Id == "wood").Count);
            Assert.IsFalse(fixed2.Entries.First(e => e.Def.Id == "wood").Done);
            Assert.IsTrue(fixed2.Entries.First(e => e.Def.Id == "water").Done);
            Assert.AreEqual(3, comm2.Entries.Count);
            Assert.AreEqual(1, comm2.ActiveCount);

            // Overnight refresh to Day 2 on fixed board: done "water" is removed, unfinished "wood (2/5)" & "stone (0/3)" stay, Day 2 tasks added.
            int removedFixed = fixed2.RefreshDay(2);
            Assert.AreEqual(1, removedFixed);
            CollectionAssert.AreEquivalent(new[] { "wood", "stone", "milk", "sweep" }, fixed2.Entries.Select(e => e.Def.Id).ToArray());
            Assert.AreEqual(2, fixed2.Entries.First(e => e.Def.Id == "wood").Count, "partial progress kept overnight");

            // Overnight refresh on commission board (Day 3 -> Day 4): done Water & Tea removed, unfinished Sweep kept.
            int removedComm = comm2.ClearDone();
            Assert.AreEqual(2, removedComm);
            Assert.AreEqual(1, comm2.Entries.Count);
            Assert.AreEqual(CommissionKind.Sweep, comm2.Entries[0].Kind);
            Assert.IsFalse(comm2.Entries[0].Done);
        }
    }
}
