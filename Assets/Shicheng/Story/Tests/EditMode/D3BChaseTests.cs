using System.Collections.Generic;
using System.Linq;
using FarmSide.Story.Identity;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// D3-B (chase core, pure logic): losing sight after 6 s, the catch timer (1 m, 0.4 s, clear line, reset on a break),
    /// the Anxiety tiers and gaits, the no-repeat random pick, "seen again -> Chase" from any search state, and the
    /// chase start / stop command.
    /// </summary>
    public class D3BChaseTests : StoryTestBase
    {
        // ------------------------------------------------------------------ lost sight

        [Test]
        public void SixUnseenSecondsMeanLost()
        {
            var t = new LostSightTimer { LoseAfter = 6f };
            t.Reset(10.0);
            Assert.IsFalse(t.IsLost(15.9));
            Assert.IsTrue(t.IsLost(16.0));
            Assert.AreEqual(6.0, t.Unseen(16.0), 1e-9);
        }

        [Test]
        public void SeeingAgainRestartsTheLostCount()
        {
            var t = new LostSightTimer { LoseAfter = 6f };
            t.Reset(0.0);
            t.Seen(5.0);                          // glimpse at 5 s
            Assert.IsFalse(t.IsLost(10.9), "only 5.9 s since the last sight");
            Assert.IsTrue(t.IsLost(11.0));
        }

        // ------------------------------------------------------------------ catch

        static CatchTimer Catch() => new CatchTimer { Distance = 1f, Hold = 0.4f };

        [Test]
        public void CatchNeedsPointFourSecondsWithinOneMetreAndAClearLine()
        {
            var c = Catch();
            Assert.IsFalse(c.Step(0.0, 0.9f, true));
            Assert.IsFalse(c.Step(0.2, 0.9f, true));
            Assert.IsFalse(c.Step(0.39, 1.0f, true), "exactly 1 m still counts, but only 0.39 s");
            Assert.IsTrue(c.Step(0.4, 0.95f, true));
        }

        [Test]
        public void LeavingTheMetreResetsTheCatchTimer()
        {
            var c = Catch();
            c.Step(0.0, 0.8f, true);
            c.Step(0.3, 0.8f, true);
            Assert.IsFalse(c.Step(0.35, 1.2f, true), "moved out of 1 m");
            Assert.IsFalse(c.Counting);
            Assert.IsFalse(c.Step(0.5, 0.8f, true), "count starts again at 0.5");
            Assert.IsFalse(c.Step(0.85, 0.8f, true));
            Assert.IsTrue(c.Step(0.9, 0.8f, true));
        }

        [Test]
        public void ABlockedLineResetsTheCatchTimer()
        {
            var c = Catch();
            c.Step(0.0, 0.5f, true);
            Assert.IsFalse(c.Step(0.3, 0.5f, false), "a wall / door between them");
            Assert.IsFalse(c.Step(0.6, 0.5f, true));
            Assert.AreEqual(0.0, c.Held(0.6), 1e-9);
            Assert.IsTrue(c.Step(1.0, 0.5f, true));
        }

        [Test]
        public void PassingByDoesNotCatch()
        {
            var c = Catch();
            float[] distances = { 1.5f, 1.1f, 0.9f, 0.7f, 0.9f, 1.1f, 1.5f };   // 0.1 s apart: 0.3 s inside 1 m
            bool caught = false;
            for (int i = 0; i < distances.Length; i++) caught |= c.Step(i * 0.1, distances[i], true);
            Assert.IsFalse(caught);
        }

        // ------------------------------------------------------------------ Anxiety tiers

        [TestCase(0f, 0, NpcGait.Jog)]
        [TestCase(32f, 0, NpcGait.Jog)]
        [TestCase(33f, 0, NpcGait.Jog)]
        [TestCase(34f, 1, NpcGait.Jog)]
        [TestCase(66f, 1, NpcGait.Jog)]
        [TestCase(67f, 2, NpcGait.Jog)]
        [TestCase(99f, 2, NpcGait.Jog)]
        [TestCase(100f, 3, NpcGait.Run)]
        public void AnxietyPicksTierAndGait(float anxiety, int tier, NpcGait gait)
        {
            var s = new ChaseSettings();
            Assert.AreEqual(tier, ChaseGaitTable.Tier(anxiety, s.anxietyTierFrom));
            Assert.AreEqual(gait, ChaseGaitTable.GaitOf(tier));
        }

        [Test]
        public void TierSpeedsAreShareOfThePlayersSpeed()
        {
            var s = new ChaseSettings { playerRefSpeed = 2f };
            float[] expected = { 1.7f, 1.84f, 2.0f, 2.2f };
            for (int tier = 0; tier < 4; tier++)
                Assert.AreEqual(expected[tier], ChaseGaitTable.TargetSpeed(tier, s.playerRefSpeed, s.tierSpeedRatio), 1e-4f);
        }

        [Test]
        public void SpeedTunerFollowsTheMeasuredClipSpeed()
        {
            var tuner = new ChaseSpeedTuner(2.6f);
            Assert.AreEqual(1f, tuner.RateFor(2.6f), 1e-4f, "target = clip speed -> playback 1");
            for (int i = 0; i < 600; i++) tuner.Observe(3.0f, 1f, 0.02f);   // 12 s at playback 1 measuring 3 m/s
            Assert.AreEqual(3.0f, tuner.ClipSpeed, 0.05f);
            Assert.AreEqual(ChaseSpeedTuner.MinRate, tuner.RateFor(1.0f), 1e-4f, "clamped to the chase range");
        }

        // ------------------------------------------------------------------ random points

        [Test]
        public void RandomPickNeverRepeatsThePreviousOne()
        {
            var picker = new NoRepeatPicker(1234);
            int last = -1;
            for (int i = 0; i < 200; i++)
            {
                int next = picker.Next(5);
                Assert.AreNotEqual(last, next);
                last = next;
            }
        }

        [Test]
        public void RandomPickSkipsUnusableCandidates()
        {
            var picker = new NoRepeatPicker(7);
            var usable = new HashSet<int> { 1, 3 };
            var seen = new List<int>();
            for (int i = 0; i < 20; i++) seen.Add(picker.Next(6, k => usable.Contains(k)));
            CollectionAssert.IsSubsetOf(seen.Distinct().ToList(), usable.ToList());
            for (int i = 1; i < seen.Count; i++) Assert.AreNotEqual(seen[i - 1], seen[i]);
            Assert.AreEqual(-1, new NoRepeatPicker(1).Next(3, k => false), "nothing usable");
        }

        [Test]
        public void SingleCandidateMayRepeat()
        {
            var picker = new NoRepeatPicker(3);
            Assert.AreEqual(0, picker.Next(1));
            Assert.AreEqual(0, picker.Next(1), "the only point: she goes back to it rather than standing still");
        }

        // ------------------------------------------------------------------ state rules

        [TestCase(ChaseState.Lost)]
        [TestCase(ChaseState.Search)]
        [TestCase(ChaseState.Patrol)]
        [TestCase(ChaseState.Guard)]
        public void SeeingThePlayerAgainGoesBackToChase(ChaseState state)
        {
            Assert.AreEqual(ChaseState.Chase, ChaseRules.OnSight(state, true));
            Assert.AreEqual(state, ChaseRules.OnSight(state, false));
        }

        [TestCase(ChaseState.Prepare)]
        [TestCase(ChaseState.Caught)]
        [TestCase(ChaseState.Chase)]
        public void SightDoesNotInterruptPrepareOrCaught(ChaseState state)
        {
            Assert.AreEqual(state, ChaseRules.OnSight(state, true));
        }

        [Test]
        public void OutsideTheEstateMeansGuardInsideMeansPatrol()
        {
            Assert.AreEqual(ChaseState.Patrol, ChaseRules.AfterSearch(true, true));
            Assert.AreEqual(ChaseState.Guard, ChaseRules.AfterSearch(false, true));
            Assert.AreEqual(ChaseState.Guard, ChaseRules.AfterSearch(true, false), "last seen outside (e.g. in the maze)");
        }

        // ------------------------------------------------------------------ command

        [Test]
        public void ChaseStartAndStopParse()
        {
            var r = StoryParser.Parse(
                "task t priority=story once\n" +
                "  chase start cause=Tea\n" +
                "  chase start cause=Chase1 from=maze_return_gate\n" +
                "  wait_signal chase:end\n" +
                "  chase stop\n" +
                "end\n", "c.story");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Errors));
            var steps = r.Tasks[0].Steps;
            var a = (ChaseStep)steps[0];
            Assert.IsTrue(a.Begin);
            Assert.AreEqual(DeathCause.Tea, a.Cause);
            Assert.IsNull(a.From);
            var b = (ChaseStep)steps[1];
            Assert.AreEqual(DeathCause.Chase1, b.Cause);
            Assert.AreEqual("maze_return_gate", b.From);
            Assert.IsFalse(((ChaseStep)steps[3]).Begin);
        }

        [TestCase("  chase start\n")]
        [TestCase("  chase start cause=Finale\n")]
        [TestCase("  chase go cause=Tea\n")]
        [TestCase("  chase stop cause=Tea\n")]
        public void BadChaseCommandsAreErrors(string line)
        {
            var r = StoryParser.Parse("task t priority=story once\n" + line + "end\n", "c.story");
            Assert.IsTrue(r.HasErrors);
        }
    }
}
