using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>V0.5 S2 (pure logic): check-in line routing (#16 zone vs item, #17 control tiers) and the click reply priority (Part 2).</summary>
    public class S2LogicTests : StoryTestBase
    {
        static string One(float control, bool zone, bool item, int streak, out string key)
        {
            var pool = CheckLines.Pool(new SocialSettings(), control, zone, item, streak, out key);
            return string.Join("|", pool);
        }

        [Test]
        public void RequestIsRoutedByContextAndUnknownFallsBackToZone()
        {
            Assert.AreEqual("L_d3_check_req_1_zone|L_d3_check_req_2", One(10f, true, false, 1, out string k1));
            Assert.AreEqual("check_req_zone", k1);
            Assert.AreEqual("L_d3_check_req_1_item|L_d3_check_req_3", One(10f, false, true, 1, out string k2));
            Assert.AreEqual("check_req_item", k2);
            // unknown context (a suspicious act / detection only) and "both" -> the zone line
            Assert.AreEqual("L_d3_check_req_1_zone|L_d3_check_req_2", One(10f, false, false, 1, out _));
            Assert.AreEqual("L_d3_check_req_1_zone|L_d3_check_req_2", One(10f, true, true, 1, out _));
            Assert.IsFalse(One(10f, true, false, 1, out _).Contains("L_d3_check_req_1|"), "the old id is gone");
        }

        [Test]
        public void ReminderTiersFollowTheConfiguredControlThresholds()
        {
            var s = new SocialSettings();
            Assert.IsFalse(CheckLines.IsReminder(s, 39f));
            Assert.IsTrue(CheckLines.IsReminder(s, 40f));
            // 40-59: rem_1 / rem_2 / rem_3 (rem_2 = the 40-59 line), never the high one
            Assert.AreEqual("L_d3_check_rem_1|L_d3_check_rem_2|L_d3_check_rem_3", One(59f, true, false, 5, out string key));
            Assert.AreEqual("check_rem", key);
            // >= 60: the high line only on a repeated violation; the first reminder stays rem_2's pool
            Assert.AreEqual("L_d3_check_rem_1|L_d3_check_rem_2|L_d3_check_rem_3", One(75f, true, false, 1, out _));
            Assert.AreEqual("L_d3_check_rem_2_high", One(60f, true, false, 2, out _));
            Assert.AreEqual("L_d3_check_rem_2_high", One(100f, false, true, 3, out _));
            // thresholds are configurable, not hardcoded
            var custom = new SocialSettings { remindControl = 20f, remindHighControl = 30f, repeatedViolationChecks = 1 };
            Assert.IsTrue(CheckLines.IsReminder(custom, 20f));
            Assert.IsTrue(CheckLines.UseHigh(custom, 30f, 1));
            Assert.IsFalse(CheckLines.UseHigh(custom, 29f, 9));
        }

        [Test]
        public void ClickReplyPriorityIsHintThenCommissionThenBusyThenPool()
        {
            var c = new ClickContext { MainHintReady = true, MainHintLine = "H", CommissionLine = "C", BusyActivity = true, BusyReady = true, PoolLine = "P" };
            Assert.AreEqual(ClickReplyKind.MainHint, ClickReplyPlanner.Decide(c, out string line));
            Assert.AreEqual("H", line);
            c.MainHintReady = false; c.MainHintLine = null;
            Assert.AreEqual(ClickReplyKind.Commission, ClickReplyPlanner.Decide(c, out line));
            Assert.AreEqual("C", line);
            c.CommissionLine = null;
            Assert.AreEqual(ClickReplyKind.Busy, ClickReplyPlanner.Decide(c, out _));
            c.BusyReady = false;   // react_click_busy cools down 90 s: the pool answers instead
            Assert.AreEqual(ClickReplyKind.Pool, ClickReplyPlanner.Decide(c, out line));
            Assert.AreEqual("P", line);
            c.PoolLine = null;
            Assert.AreEqual(ClickReplyKind.FaceOnly, ClickReplyPlanner.Decide(c, out _));

            // mid-walk: WalkOverlay (main hint preferred over follow-me fallback), never FaceOnly unless protected/rapid
            var walk = new ClickContext { Walking = true, MainHintLine = "H", WalkFollowLine = "L_r_study_this_way", CommissionLine = "C", PoolLine = "P" };
            Assert.AreEqual(ClickReplyKind.WalkOverlay, ClickReplyPlanner.Decide(walk, out line));
            Assert.AreEqual("H", line);
            walk.MainHintLine = null;
            Assert.AreEqual(ClickReplyKind.WalkOverlay, ClickReplyPlanner.Decide(walk, out line));
            Assert.AreEqual("L_r_study_this_way", line);

            // never interrupt: protected states, rapid clicks and scripted Day 1-2 click owners only turn / look
            var full = new ClickContext { MainHintReady = true, MainHintLine = "H", WalkFollowLine = "L_r_study_this_way", CommissionLine = "C", PoolLine = "P", BusyActivity = true, BusyReady = true };
            full.Protected = true; full.Walking = true;
            Assert.AreEqual(ClickReplyKind.FaceOnly, ClickReplyPlanner.Decide(full, out _));
            full.Protected = false; full.Rapid = true;
            Assert.AreEqual(ClickReplyKind.FaceOnly, ClickReplyPlanner.Decide(full, out _));
            full.Rapid = false; full.Walking = false; full.MainHintReady = false; full.ScriptedClickOwner = true;
            Assert.AreEqual(ClickReplyKind.FaceOnly, ClickReplyPlanner.Decide(full, out _), "Day 1-2 scripted click owners (d2_fridge_hint, arrived free time) keep the click");
        }

        [Test]
        public void MidWalkClickDoesNotStopHerAndPromotesToLeadUntilArrival()
        {
            const string Script =
                "var how \"none\"\n" +
                "task t once\n" +
                "  free_time blk from=8.5 to=10.5 at=sheep_pen act=feed on_contact=found on_timeout=late\n" +
                "end\n" +
                "task found priority=routine\n" +
                "  set how \"contact\"\n" +
                "end\n" +
                "task late priority=routine\n" +
                "  set how \"timeout\"\n" +
                "end\n";
            var lib = Load(Script);
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving, PlayerDistance = 4f };
            var dir = new Director(lib, board, actor);
            dir.Tick();

            // Mid-walk to sheep_pen: FreeTimeStep is Walking, clicking does NOT stop her or end the block
            var ft = dir.Story.CurrentStep as Steps.FreeTimeStep;
            var ctx = dir.Story.CurrentContext;
            Assert.IsNotNull(ft);
            Assert.IsTrue(ft.IsWalkingNow(ctx));
            ft.OnWalkClick(ctx);
            dir.PostSignal(FreeTime.ClickSignal);
            actor.Now += 0.5;
            dir.Tick();
            Assert.AreEqual("none", board.GetString("how"), "mid-walk click must not end free_time");
            Assert.AreEqual(MoveStatus.Moving, actor.MoveStatus, "mid-walk click must not stop her");
            CollectionAssert.DoesNotContain(actor.Log, "stop");
            Assert.IsTrue(Steps.FreeTimeStep.IsLeadMode(ctx), "promoted to lead");
            Assert.IsFalse(Steps.FreeTimeStep.IsLeadWaiting(ctx), "player within 6.5 m: keep walking");

            // Player lags behind > 6.5 m -> waits; catches up <= 3.5 m -> resumes walking
            actor.PlayerDistance = 9f;
            actor.Now += 0.5;
            dir.Tick();
            Assert.IsTrue(Steps.FreeTimeStep.IsLeadWaiting(ctx), "waits when player falls past leadWaitDistance");
            actor.PlayerDistance = 2.5f;
            actor.Now += 0.5;
            dir.Tick();
            Assert.IsFalse(Steps.FreeTimeStep.IsLeadWaiting(ctx), "resumes once player catches up");
            Assert.AreEqual(MoveStatus.Moving, actor.MoveStatus);

            // Arrival restores normal click-to-contact logic
            actor.MoveStatus = MoveStatus.Arrived;
            actor.Now += 0.5;
            dir.Tick();
            Assert.IsFalse(ft.IsWalkingNow(ctx), "arrived: no longer walking");
            dir.PostSignal(FreeTime.ClickSignal);
            actor.Now += 0.5;
            dir.Tick();
            Assert.AreEqual("contact", board.GetString("how"), "after arrival, click triggers on_contact");
        }

        [Test]
        public void TeachStepAnswersClickWithTaskHintWithoutConsumingNudge()
        {
            ClickHints.Reset();
            const string Script =
                "line L_intro \"Do the chore.\" tone=\"x\"\n" +
                "line L_nudge \"Hint for the chore.\" tone=\"x\"\n" +
                "line L_praise \"Great job.\" tone=\"x\"\n" +
                "task t once\n" +
                "  teach intro=L_intro nudge=L_nudge wait=task_done:chore praise=L_praise timeout=45 nudges=1 must\n" +
                "end\n";
            var lib = Load(Script);
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1.0 };
            var dir = new Director(lib, board, actor);
            dir.Tick();
            actor.Now += 1.5;   // intro finishes -> enters Phase.Wait
            dir.Tick();
            Assert.IsTrue(ClickHints.MainHintReady, "teach wait exposes its task hint");
            Assert.AreEqual("L_nudge", ClickHints.CurrentHintLine);
            ClickHints.Request();
            actor.Now += 0.1;
            dir.Tick();
            CollectionAssert.Contains(actor.Log, "say L_nudge", "click speaks the task hint immediately");
            Assert.AreEqual(0, dir.Story.CurrentContext.Counter, "click hint does not consume a timed nudge");
            ClickHints.Reset();
        }

        [Test]
        public void FishExportStripsEveryFaceTagIncludingMidTextAndKeepsTheTonePrompt()
        {
            string dir = System.IO.Path.Combine(UnityEngine.Application.dataPath, "Shicheng", "Story", "Data", "Scripts");
            string all = string.Join("\n", System.Linq.Enumerable.Select(System.IO.Directory.GetFiles(dir, "*.story"), System.IO.File.ReadAllText));
            foreach (string id in new[] { "L_d1_tea_honey", "L_d1_stars_terrible", "L_d3_key_release", "L_d3_cover_3", "L_menu_m14_ending_welcome_1" })
            {
                var m = System.Text.RegularExpressions.Regex.Match(all, @"^\s*(?:line|say) " + id + @" ""([^""]*)""(?: tone=""([^""]*)"")?", System.Text.RegularExpressions.RegexOptions.Multiline);
                Assert.IsTrue(m.Success, id + " is declared");
                string text = m.Groups[1].Value, tone = m.Groups[2].Value;
                Assert.IsFalse(tone.Contains("[") || tone.Contains("]"), id + ": no face tag in the tone");
                Assert.GreaterOrEqual(System.Text.RegularExpressions.Regex.Matches(text, @"\[[a-z]+\]").Count, 2, id + ": two face tags (mid-text change)");
                string clean = TtsScript.CleanText(text);
                Assert.IsFalse(clean.Contains("[") || clean.Contains("]"), id + ": clean text has no tag");
                string s2 = TtsScript.S2Text(text, tone);
                if (tone.Length > 0) Assert.IsTrue(s2.StartsWith("[" + tone + "] "), id + ": the tone is the Fish prompt");
                Assert.AreEqual(tone.Length > 0 ? 1 : 0, System.Text.RegularExpressions.Regex.Matches(s2, @"\[").Count, id + ": only the tone bracket remains");
            }
        }

        [Test]
        public void ClickHintChannelIsOneShotAndExpires()
        {
            ClickHints.Reset();
            Assert.IsFalse(ClickHints.MainHintReady);
            ClickHints.MarkReady();
            Assert.IsTrue(ClickHints.MainHintReady);
            Assert.IsFalse(ClickHints.TryTake(), "nothing requested");
            ClickHints.Request();
            Assert.IsTrue(ClickHints.TryTake());
            Assert.IsFalse(ClickHints.TryTake(), "taken once");
            ClickHints.Reset();
        }
    }
}
