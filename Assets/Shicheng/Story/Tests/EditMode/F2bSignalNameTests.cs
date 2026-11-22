using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// F2b: signal entry translation (SignalAliases): the names Yunfan's code already raises replace ours, the old names stay
    /// accepted; "player_in_bed:&lt;day&gt;" equals the plain signal; the Day 3 bed window is 18:00-05:00 and decided on our side.
    /// Pure logic (no scene).
    /// </summary>
    public class F2bSignalNameTests : StoryTestBase
    {
        static Director MakeDirector(string script, Blackboard board)
        {
            var lib = Load(script);
            lib.ApplyDefaults(board);
            return new Director(lib, board, new FakeActor()) { AutoRunStory = false };
        }

        // ------------------------------------------------------------------ renames

        [Test]
        public void EveryOldNameIsTranslatedAndTheCanonicalNameIsStable()
        {
            Assert.GreaterOrEqual(SignalAliases.Renames.Length, 8);
            foreach (var r in SignalAliases.Renames)
            {
                Assert.AreEqual(r.Canonical, SignalAliases.Canonical(r.Old), r.Old);
                Assert.AreEqual(r.Canonical, SignalAliases.Canonical(r.Canonical), "idempotent: " + r.Canonical);
                Assert.IsTrue(SignalAliases.IsOldName(r.Old));
                Assert.IsFalse(SignalAliases.IsOldName(r.Canonical));
                CollectionAssert.Contains(SignalAliases.OldNamesOf(r.Canonical).ToList(), r.Old);
                Assert.AreEqual(r.Owner, SignalCatalog.SuggestOwner(r.Canonical, SignalUseKind.Wait, null), "owner of " + r.Canonical);
                Assert.AreEqual(r.Owner, SignalCatalog.SuggestOwner(r.Old, SignalUseKind.Wait, null), "owner of the old name " + r.Old);
            }
            Assert.AreEqual("kettle_filled", SignalAliases.Canonical("kettle_filled"), "not an alias");
            Assert.IsNull(SignalAliases.Canonical(null));
        }

        [Test]
        public void TheShippedScriptsOnlyUseTheNewNames()
        {
            foreach (var path in Directory.GetFiles("Assets/Shicheng/Story/Data", "*.story", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(path);
                foreach (var r in SignalAliases.Renames)
                {
                    Assert.IsFalse(Word(text, r.Old), $"{Path.GetFileName(path)} still writes the old name {r.Old}");
                    string oldKey = "seen." + SignalMemory.ToKeyPart(r.Old);
                    Assert.IsFalse(Word(text, oldKey), $"{Path.GetFileName(path)} still reads {oldKey}");
                }
            }
        }

        /// <summary>Whole-word match (safe_open must not hit safe_opened).</summary>
        static bool Word(string text, string word) => Regex.IsMatch(text, "(?<![A-Za-z0-9_])" + Regex.Escape(word) + "(?![A-Za-z0-9_])");

        [Test]
        public void AnOldNameSatisfiesAWaitOnTheNewNameAndViceVersa()
        {
            // new script, old signal
            var board = new Blackboard();
            var d = MakeDirector("var done false\ntask t\n  wait_until seen.task_done.sweep_dust\n  set done true\nend\n", board);
            d.StartTaskById("t");
            d.Tick();
            Assert.IsFalse(board.GetBool("done"));
            d.PostSignal("task_done:indoor_sweep");
            d.Tick();
            Assert.IsTrue(board.GetBool("done"), "old name -> new seen key");
            Assert.IsTrue(board.GetBool("seen.task_done.sweep_dust"));
            Assert.IsTrue(board.GetBool("seen.task_done.indoor_sweep"), "the old seen key keeps being written");

            // old script (pattern + condition written with the old name), new signal
            var board2 = new Blackboard();
            var d2 = MakeDirector("var a false\nvar b false\ntask t\n  wait_signal outfit:work\n  set a true\n  wait_until seen.outfit.work\n  set b true\nend\n", board2);
            d2.StartTaskById("t");
            d2.Tick();
            d2.PostSignal("task_done:get_dressed");
            d2.Tick();
            d2.Tick();
            Assert.IsTrue(board2.GetBool("a"), "old pattern matches the new signal");
            Assert.IsTrue(board2.GetBool("b"), "old seen key is set by the new signal");
        }

        [Test]
        public void PatternsWrittenWithAFormerNameStillMatch()
        {
            Assert.IsTrue(SignalPattern.Match("outfit:work", "task_done:get_dressed"));
            Assert.IsTrue(SignalPattern.Match("task_done:get_dressed", "outfit:work"));
            Assert.IsTrue(SignalPattern.Match("light_on:bedroom|outfit:work", "task_done:get_dressed"));
            Assert.IsFalse(SignalPattern.Match("outfit:work", "task_done:make_tea"));
        }

        // ------------------------------------------------------------------ player_in_bed:<day>

        [TestCase("player_in_bed:1", "player_in_bed")]
        [TestCase("player_in_bed:3", "player_in_bed")]
        [TestCase("player_in_bed:12", "player_in_bed")]
        [TestCase("player_out_of_bed:3", "player_out_of_bed")]
        [TestCase("player_in_bed", "player_in_bed")]
        [TestCase("player_in_bed:", "player_in_bed:")]
        [TestCase("player_in_bed:x", "player_in_bed:x")]
        [TestCase("player_in_bed:3x", "player_in_bed:3x")]
        [TestCase("player_in_bedroom:3", "player_in_bedroom:3")]
        public void BedSignalWithADayIsTheSameSignal(string raw, string expected)
        {
            Assert.AreEqual(expected, SignalAliases.Canonical(raw));
        }

        [Test]
        public void BedSignalDayIsParsedButNotNeeded()
        {
            Assert.IsTrue(SignalAliases.TryStripDay("player_in_bed:3", out var bare, out int day));
            Assert.AreEqual("player_in_bed", bare);
            Assert.AreEqual(3, day);
            Assert.IsFalse(SignalAliases.TryStripDay("player_in_bed", out _, out _));
        }

        [Test]
        public void BedSignalWithAndWithoutADayMakeTheSameBoardState()
        {
            foreach (var raw in new[] { "player_in_bed", "player_in_bed:1", "player_in_bed:3", "player_in_bed:3" })   // repeated on purpose
            {
                var board = new Blackboard();
                var d = MakeDirector("var x false\ntask t\n  set x true\nend\n", board);
                d.PostSignal(raw);
                Assert.IsTrue(board.GetBool(SignalMemory.PlayerInBedKey), raw);
                Assert.IsTrue(board.GetBool("seen.player_in_bed"), raw);
            }
            var b = new Blackboard();
            var dir = MakeDirector("var x false\ntask t\n  set x true\nend\n", b);
            dir.PostSignal("player_in_bed:3");
            dir.PostSignal("player_out_of_bed:3");
            Assert.IsFalse(b.GetBool(SignalMemory.PlayerInBedKey), "the day suffix does not change out-of-bed either");
            Assert.IsTrue(b.GetBool("seen.player_out_of_bed"));
        }

        // ------------------------------------------------------------------ sleep decision (F2b: 18:00-05:00, decided by us)

        [TestCase(17.99f, SleepDecision.TooEarly)]
        [TestCase(18f, SleepDecision.Sleep)]
        [TestCase(23f, SleepDecision.Sleep)]
        [TestCase(0f, SleepDecision.Sleep)]
        [TestCase(4.99f, SleepDecision.Sleep)]
        [TestCase(5f, SleepDecision.TooEarly)]
        [TestCase(8.5f, SleepDecision.TooEarly)]
        [TestCase(12f, SleepDecision.TooEarly)]
        public void Day3WindowInsideAndOutside(float hour, SleepDecision expected)
        {
            var board = new Blackboard();
            Assert.AreEqual(expected, SleepRules.Decide(false, false, hour, board, freeMode: true));
            Assert.AreEqual(expected == SleepDecision.Sleep, SleepRules.InFreeSleepWindow(hour));
        }

        [Test]
        public void WindowIsDefinedInOnePlace()
        {
            Assert.AreEqual(18f, SleepRules.FreeSleepFrom);
            Assert.AreEqual(5f, SleepRules.FreeSleepUntil);
            Assert.AreEqual("18:00-05:00", SleepRules.FreeWindowLabel);
        }

        [TestCase(20f)]
        [TestCase(3f)]
        [TestCase(12f)]
        public void SleepBlockedNeverSleepsInOrOutOfTheWindow(float hour)
        {
            var board = new Blackboard();
            Assert.AreEqual(SleepDecision.Blocked, SleepRules.Decide(false, false, hour, board, true, sleepBlocked: true));
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, true, hour, board, true, true), "a forced sleep still sleeps");
        }

        [Test]
        public void RepeatedBedSignalsAreIdempotent()
        {
            var board = new Blackboard();
            // first click starts the transition; every further click while it runs is Busy (nothing happens twice)
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, false, 20f, board, true));
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(SleepDecision.Busy, SleepRules.Decide(true, false, 20f, board, true));
            // Day 1: the old task_done:sleep_day1 may arrive as well; it is not a sleep request for us (only player_in_bed is)
            Assert.AreEqual("task_done:sleep_day1", SignalAliases.Canonical("task_done:sleep_day1"));
            Assert.IsFalse(SignalAliases.IsOldName("task_done:sleep_day1"));
        }

        [Test]
        public void DayOneAndTwoBedRulesStayAsTheyWere()
        {
            var board = new Blackboard();
            Assert.AreEqual(SleepDecision.TooEarly, SleepRules.Decide(false, false, 21.9f, board));
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, false, 22f, board));
            Assert.AreEqual(SleepDecision.TooEarly, SleepRules.Decide(false, false, 19f, board), "Day 1-2: 18:00 is still too early");
        }
    }
}
