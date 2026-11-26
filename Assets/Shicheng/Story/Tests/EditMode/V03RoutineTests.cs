using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// Batch V03-R (shared routine, danger tea, old-door plea, chase shouts): the pure rules (shout pick: no sight-only line without
    /// sight, no repeat, no "again"; the old-door plea: stay -> Affection line -> stay -> Anxiety line, leaving ends it) and the
    /// shipped scripts (honey, the tea timer starts after the invitation, the warp-then-release order of the old door).
    /// </summary>
    public class V03RoutineTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";
        static string Read(string relative) => File.ReadAllText(Path.Combine(DataFolder, relative));

        static double[] Never() => new[] { -1e9, -1e9, -1e9, -1e9 };

        // ------------------------------------------------------------------ chase shouts

        [Test]
        public void WithoutSightOnlyTheCallsThatNeedNoSightAreUsed()
        {
            for (int tier = 0; tier < 3; tier++)
                for (double r = 0; r < 1.0; r += 0.05)
                {
                    int n = ChaseShoutRules.Pick(tier, false, -1, Never(), 0, _ => true, r);
                    Assert.Greater(n, 0, "tier " + tier);
                    Assert.IsFalse(ChaseShoutRules.NeedsSight(tier, n), $"tier {tier} line {n} implies she sees the player");
                }
        }

        [Test]
        public void WithSightEveryLineCanComeAndTheLastOneNever()
        {
            var seen = new HashSet<int>();
            for (double r = 0; r < 1.0; r += 0.01) seen.Add(ChaseShoutRules.Pick(1, true, 2, Never(), 0, _ => true, r));
            CollectionAssert.AreEquivalent(new[] { 1, 3, 4 }, seen, "line 2 was the last one");
        }

        [Test]
        public void ALineIsNotRepeatedWithin45SecondsWhileAnotherIsLeft()
        {
            var said = Never();
            said[0] = 100;   // line 1 said at t = 100
            said[1] = 100;
            for (double r = 0; r < 1.0; r += 0.05)
            {
                int n = ChaseShoutRules.Pick(1, true, -1, said, 120, _ => true, r);
                Assert.That(n, Is.EqualTo(3).Or.EqualTo(4), "1 and 2 are still cooling down at t = 120");
            }
            // after the cooldown they are back
            var back = new HashSet<int>();
            for (double r = 0; r < 1.0; r += 0.01) back.Add(ChaseShoutRules.Pick(1, true, -1, said, 100 + ChaseShoutRules.RepeatSeconds, _ => true, r));
            CollectionAssert.Contains(back, 1);
        }

        [Test]
        public void IfEveryLineIsCoolingDownTheCooldownIsRelaxedButNotTheSightRule()
        {
            var said = new[] { 100.0, 100.0, 100.0, 100.0 };
            int n = ChaseShoutRules.Pick(0, false, 1, said, 101, _ => true, 0.3);
            Assert.AreEqual(3, n, "tier 0 without sight: only line 1 and 3 qualify, 1 was the last one");
            Assert.AreEqual(-1, ChaseShoutRules.Pick(0, false, 1, said, 101, k => k == 2, 0.3), "line 2 needs sight: silence rather than a leak");
        }

        [Test]
        public void SightNeedsTheChaseStateAndAClearLine()
        {
            Assert.IsTrue(ChaseShoutRules.Sees(ChaseState.Chase, true));
            Assert.IsFalse(ChaseShoutRules.Sees(ChaseState.Chase, false));
            foreach (var s in new[] { ChaseState.Lost, ChaseState.Search, ChaseState.Patrol })
                Assert.IsFalse(ChaseShoutRules.Sees(s, true), s.ToString());
        }

        [Test]
        public void NoShoutSaysAgainAndTheNoSightOnesNameNoActionOrPlace()
        {
            var lib = LoadShipped();
            for (int tier = 0; tier < 3; tier++)
                for (int n = 1; n <= ChaseShoutRules.PerTier; n++)
                {
                    string id = ChaseShoutRules.LineId(tier, n);
                    if (!lib.Lines.Contains(id)) continue;
                    string text = LineText(lib, id).ToLowerInvariant();
                    StringAssert.DoesNotContain("again", text, id);
                    if (ChaseShoutRules.NeedsSight(tier, n)) continue;
                    foreach (var word in new[] { "run", "where are you going", "stop", "behind", "corner", "over here", "in here", "over there" })
                        StringAssert.DoesNotContain(word, text, id + " is used without sight");
                }
        }

        // ------------------------------------------------------------------ old-door plea

        static readonly OldDoorPleaSettings Defaults = new OldDoorPleaSettings();

        [Test]
        public void PleaFirstLineByAffectionThenClosingLineByAnxiety()
        {
            foreach (var (aff, expectFirst) in new[] { (80f, OldDoorPlea.AffectionHigh), (40f, OldDoorPlea.AffectionOther), (Defaults.affectionHigh, OldDoorPlea.AffectionHigh) })
                foreach (var (anx, expectLast) in new[] { (70f, OldDoorPlea.AnxietyHigh), (10f, OldDoorPlea.AnxietyLow), (Defaults.anxietyHigh, OldDoorPlea.AnxietyHigh) })
                {
                    var plea = new OldDoorPlea();
                    plea.Begin();
                    Assert.IsNull(plea.Tick(Defaults.firstStaySeconds - 0.5f, true, false, aff, anx, Defaults), "not yet");
                    Assert.AreEqual(expectFirst, plea.Tick(1f, true, false, aff, anx, Defaults));
                    Assert.IsNull(plea.Tick(Defaults.secondStaySeconds - 0.5f, true, true, aff, anx, Defaults), "she is still speaking: the stay timer waits");
                    Assert.IsNull(plea.Tick(Defaults.secondStaySeconds - 0.5f, true, false, aff, anx, Defaults));
                    Assert.AreEqual(expectLast, plea.Tick(1f, true, false, aff, anx, Defaults));
                    Assert.IsFalse(plea.Active, "two lines at most");
                    Assert.IsNull(plea.Tick(100f, true, false, aff, anx, Defaults));
                }
        }

        [Test]
        public void ThePlayerWalkingAwayEndsThePleaForGood()
        {
            var plea = new OldDoorPlea();
            plea.Begin();
            Assert.IsNull(plea.Tick(Defaults.firstStaySeconds - 1f, true, false, 80f, 80f, Defaults));
            Assert.IsNull(plea.Tick(0.1f, false, false, 80f, 80f, Defaults), "left");
            Assert.AreEqual(OldDoorPlea.Stage.Done, plea.Current);
            Assert.IsNull(plea.Tick(100f, true, false, 80f, 80f, Defaults), "coming back does not restart it");
            // the Finale stops it too
            plea.Begin();
            plea.Stop();
            Assert.IsNull(plea.Tick(100f, true, false, 80f, 80f, Defaults));
        }

        [Test]
        public void NothingHappensBeforeTheCoreLineIsSaid()
        {
            var plea = new OldDoorPlea();
            Assert.IsNull(plea.Tick(100f, true, false, 80f, 80f, Defaults));
            Assert.IsFalse(plea.Active);
        }

        // ------------------------------------------------------------------ shipped scripts

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", Read("Scripts/reactions.story"));
            foreach (var f in new[] { "day1", "day2", "d3_main", "d3_tea", "kuri_social", "ending_b" }) lib.AddScript(f + ".story", Read("Scripts/" + f + ".story"));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        static string LineText(StoryLibrary lib, string id) { Assert.IsTrue(lib.Lines.TryGet(id, out var e), id); return e.Text; }

        [Test]
        public void TheTeaTimerStartsAfterTheInvitationLineAndTheExcuseIsHoney()
        {
            var lib = LoadShipped();
            var honey = lib.InlineLines.Single(l => l.Id == "L_d3_tea_sugar");
            Assert.AreEqual("Oh! I forgot the honey. Just a moment, Sunshine~", TtsScript.CleanText(honey.Text));
            string src = Read("Scripts/d3_tea.story");
            int say = src.IndexOf("  say L_d3_tea_offer", System.StringComparison.Ordinal);
            int offer = src.IndexOf("  emit tea:offer", System.StringComparison.Ordinal);
            int reach = src.IndexOf("  anim reachout", System.StringComparison.Ordinal);
            Assert.That(reach, Is.GreaterThan(0).And.LessThan(say), "the arm is out first");
            Assert.That(say, Is.GreaterThan(0).And.LessThan(offer), "the invitation is said, THEN the offer timer starts");
            Assert.AreEqual(10f, new TeaFlow().OfferSeconds, "still 10 s");
        }

        [Test]
        public void TheOldDoorWarpsOutOfSightBeforeTheKnifeIsPutAwayAndEveryoneHearsTheCoreLine()
        {
            string src = Read("Scripts/d3_main.story");
            int task = src.IndexOf("task d3_basement", System.StringComparison.Ordinal);
            string body = src.Substring(task);
            int warp = body.IndexOf("warp basement_entrance onlyUnseen=true", System.StringComparison.Ordinal);
            int release = body.IndexOf("  release", System.StringComparison.Ordinal);
            int core = body.IndexOf("say L_d3_base_core", System.StringComparison.Ordinal);
            int start = body.IndexOf("emit d3:plea_start", System.StringComparison.Ordinal);
            Assert.That(warp, Is.GreaterThan(0).And.LessThan(release), "no visible vanish with a dropped knife");
            Assert.That(release, Is.LessThan(core));
            Assert.That(core, Is.GreaterThan(0).And.LessThan(start));
            StringAssert.DoesNotContain("onlyUnseen=false", body);
            var lib = LoadShipped();
            foreach (var id in new[] { OldDoorPlea.CoreLine, OldDoorPlea.AffectionHigh, OldDoorPlea.AffectionOther, OldDoorPlea.AnxietyHigh, OldDoorPlea.AnxietyLow })
                Assert.IsTrue(lib.Lines.Contains(id), id);
            Assert.AreEqual("Please… it's dangerous out there. Don't go.", TtsScript.CleanText(LineText(lib, OldDoorPlea.CoreLine)));
        }

        [Test]
        public void TheSharedRoutineLinesAreSpecificAndHaveNoRainOrEmptyPraise()
        {
            var lib = LoadShipped();
            Assert.IsFalse(lib.Lines.Contains("L_d3_chat_f_2"), "the rain line is gone (the sky is always clear)");
            Assert.IsFalse(lib.Lines.Contains("L_d3_chat_c_6"), "'good days are the best days' is gone");
            foreach (var id in new[] { "L_d3_chat_g_1", "L_d3_chat_sheep", "L_d3_chat_fire", "L_d3_done_houseplant_2", "L_d3_boundary_1", "L_d3_busy_1" })
                Assert.IsTrue(lib.Lines.Contains(id), id);
            foreach (var l in lib.InlineLines.Where(l => (l.File ?? "").StartsWith("kuri_social", System.StringComparison.Ordinal)))
                StringAssert.DoesNotContain("rain", l.Text.ToLowerInvariant(), l.Id);
            var busy = lib.Find("react_click_busy");
            Assert.AreEqual(TaskPriority.Reaction, busy.Priority);
            var order = lib.Tasks.Select(t => t.Id).ToList();
            Assert.Less(order.IndexOf("react_click_busy"), order.IndexOf("react_click"), "the director takes the first eligible reaction of a signal");
        }
    }
}
