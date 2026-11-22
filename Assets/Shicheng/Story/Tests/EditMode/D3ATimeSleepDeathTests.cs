using System.Collections.Generic;
using FarmSide.Story.Identity;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// D3-A (Day 3 free mode basics, pure logic): the day service (08:00 once per logical day), the Day 3 sleep window
    /// and SleepBlocked, control only from discoveries, the death protection caps and the single death commit.
    /// </summary>
    public class D3ATimeSleepDeathTests : StoryTestBase
    {
        // ------------------------------------------------------------------ day service

        /// <summary>Feed the service a natural flow from 'from' for 'hours' game hours in small steps; returns the ticks.</summary>
        static List<int> Flow(DayService days, ref int boardDay, float from, float hours, float step = 0.05f)
        {
            var ticks = new List<int>();
            float h = from;
            for (float done = 0f; done < hours - 1e-4f; done += step)
            {
                h = (h + step) % 24f;
                int d = days.Observe(h, boardDay);
                if (d > 0) { ticks.Add(d); boardDay = d; }
            }
            return ticks;
        }

        [Test]
        public void NaturalFlowTicksEachMorningOnceOverSeveralDays()
        {
            var days = new DayService();
            int board = 3;
            Assert.AreEqual(0, days.Observe(10f, board), "the first call only records the hour");
            var ticks = Flow(days, ref board, 10f, 72f);   // three full days
            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, ticks);
            Assert.AreEqual(6, board);
        }

        [Test]
        public void MidnightDoesNotTickAndAJumpOverEightTicksOnce()
        {
            var days = new DayService();
            int board = 3;
            days.Observe(21f, board);
            Assert.IsEmpty(Flow(days, ref board, 21f, 6f), "21:00 -> 03:00 passes midnight, not 08:00");
            Assert.AreEqual(3, board);

            // Sleep / clock jump 03:00 -> 08:30 in one go: one tick; the same frame's second call finds nothing.
            int d = days.Observe(8.5f, board);
            Assert.AreEqual(4, d);
            board = d;
            Assert.AreEqual(0, days.Observe(8.5f, board), "the director's per-frame call right after the sleep");
            Assert.AreEqual(0, days.Observe(8.6f, board));
            Assert.AreEqual(4, days.SettledDay);
        }

        [Test]
        public void TheSameLogicalDayIsNeverSettledTwice()
        {
            var days = new DayService();
            days.Observe(7.9f, 3);
            Assert.AreEqual(4, days.Observe(8.1f, 3));
            // Repeated notifications in the same morning (same hour, float noise backwards, later hours): nothing.
            Assert.AreEqual(0, days.Observe(8.1f, 4));
            Assert.AreEqual(0, days.Observe(8.0999f, 4), "float noise just below: not a whole day");
            Assert.AreEqual(0, days.Observe(8.3f, 4));
            Assert.AreEqual(4, days.LastTickDay);
            Assert.AreEqual(4, days.SettledDay);
        }

        [Test]
        public void ExactlyEightCountsOnceAndDayOneTwoOnlyCountWhenAsked()
        {
            var free = new DayService();
            free.Observe(7.99f, 3);
            Assert.AreEqual(4, free.Observe(8f, 3), "reaching 08:00 exactly counts");
            Assert.AreEqual(0, free.Observe(8f, 4));

            var days = new DayService();
            days.Observe(7.99f, 1);
            Assert.AreEqual(0, days.Observe(8f, 1, count: false), "Day 1-2 outside a sleep: noted only");
            Assert.AreEqual(1, days.SettledDay);
            days.Observe(23f, 1, count: false);
            Assert.AreEqual(2, days.Observe(8.5f, 1, count: true), "the sleep transition counts");
            Assert.AreEqual(0, days.Observe(8.5f, 2, count: true));
        }

        // ------------------------------------------------------------------ sleep window (D-03)

        // F2b: the window is 18:00-05:00 (the same as Yunfan's Bed.nightFrom / nightTo); see F2bSignalNameTests as well
        [TestCase(17f + 59f / 60f, SleepDecision.TooEarly)]
        [TestCase(18f, SleepDecision.Sleep)]
        [TestCase(22f, SleepDecision.Sleep)]
        [TestCase(4f + 59f / 60f, SleepDecision.Sleep)]
        [TestCase(5f, SleepDecision.TooEarly)]
        [TestCase(8f, SleepDecision.TooEarly)]
        [TestCase(1f, SleepDecision.Sleep)]
        [TestCase(14f, SleepDecision.TooEarly)]
        public void DayThreeBedWindowIsSixPmToFiveAm(float hour, SleepDecision expected)
        {
            var board = new Blackboard();
            Assert.AreEqual(expected, SleepRules.Decide(false, false, hour, board, freeMode: true));
            Assert.AreEqual(SleepDecision.Blocked, SleepRules.Decide(false, false, hour, board, true, sleepBlocked: true),
                "SleepBlocked: only the inner voice, inside or outside the window");
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, true, hour, board, true, true), "a forced sleep (Tea death) still sleeps");
        }

        [Test]
        public void DayOneTwoRulesAreUnchanged()
        {
            var board = new Blackboard();
            Assert.AreEqual(SleepDecision.TooEarly, SleepRules.Decide(false, false, 21.9f, board));
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, false, 23f, board));
            Assert.AreEqual(SleepDecision.TooEarly, SleepRules.Decide(false, false, 7f, board), "Day 1-2: 06:00-22:00 is too early");
            Assert.AreEqual(SleepDecision.Sleep, SleepRules.Decide(false, false, 23f, board, false, true), "SleepBlocked is a free-mode input only");
        }

        // ------------------------------------------------------------------ state (D-04 / D-06)

        static NpcStateModel Free(NpcStatsSettings s = null) => new NpcStateModel(s ?? new NpcStatsSettings()) { Phase = StatPhase.Free };

        /// <summary>The player 4 m away; she sees them or not; the debug override counts as a suspicious act.</summary>
        static double Run(NpcStateModel m, double t, float seconds, bool sees, float dt = 0.05f)
        {
            for (float done = 0f; done < seconds - 1e-4f; done += dt)
            {
                t += dt;
                var input = NpcStateInput.Empty(t);
                input.HasPlayer = true;
                input.SeesPlayer = sees;
                input.PlayerDistance = 4f;
                m.Tick(dt, input);
            }
            return t;
        }

        [Test]
        public void ADiscoveryAddsControlOnceAndNothingElseDoes()
        {
            var m = Free();
            var emitted = new List<string>();
            m.Emitted += emitted.Add;
            m.SetOverride(NpcFlag.InForbiddenZone, true);   // a suspicious act (debug override)

            // Long high suspicion without being seen: control does not move.
            m.Set(NpcStat.Suspicion, 90f);
            double t = Run(m, 0, 60f, sees: false);
            Assert.AreEqual(0f, m.Get(NpcStat.Control), 1e-5f, "history / time alone never raises control");

            // Seen at 4 m: +20 detection per second -> one discovery after 5 s.
            t = Run(m, t, 5.1f, sees: true);
            Assert.AreEqual(1, m.CaughtCount);
            Assert.AreEqual(m.Settings.controlPerDiscovery, m.Get(NpcStat.Control), 1e-4f, "one discovery = +15 once");
            CollectionAssert.Contains(emitted, "story:caught");

            // Hidden again: nothing more.
            Run(m, t, 30f, sees: false);
            Assert.AreEqual(15f, m.Get(NpcStat.Control), 1e-4f);
            Assert.AreEqual(1, m.CaughtCount);
        }

        [Test]
        public void ControlMaxIsSignalledOnceAndAgainAfterTheDeathCap()
        {
            var m = Free();
            var emitted = new List<string>();
            m.Emitted += emitted.Add;
            m.SetOverride(NpcFlag.InForbiddenZone, true);
            m.Set(NpcStat.Control, 90f);
            double t = Run(m, 0, 5.1f, sees: true);   // one discovery: 90 + 15 -> 100
            Assert.AreEqual(100f, m.Get(NpcStat.Control), 1e-4f);
            t = Run(m, t, 2f, sees: false);
            Assert.AreEqual(1, emitted.FindAll(e => e == NpcStateModel.SignalControlMax).Count, "once while it stays at 100");

            m.ResetForIdentity(6);                     // death: min(100, 80)
            Assert.AreEqual(80f, m.Get(NpcStat.Control), 1e-4f);
            m.Set(NpcStat.Control, 100f);
            Run(m, t, 0.5f, sees: false);
            Assert.AreEqual(2, emitted.FindAll(e => e == NpcStateModel.SignalControlMax).Count, "can fire again after the reset");
        }

        [Test]
        public void DeathProtectionCapsControlAndAnxietyAndKeepsTheRest()
        {
            var m = Free();
            m.Set(NpcStat.Trust, 55f, true);
            m.Set(NpcStat.Suspicion, 40f);
            m.Set(NpcStat.Affection, 60f);
            m.Set(NpcStat.Detection, 70f);
            m.Set(NpcStat.Control, 95f);
            m.Set(NpcStat.Anxiety, 85f);
            m.ResetForIdentity(6, 1);
            Assert.AreEqual(80f, m.Get(NpcStat.Control), 1e-4f, "min(95, 80)");
            Assert.AreEqual(80f, m.Get(NpcStat.Anxiety), 1e-4f, "min(85, 80)");
            Assert.AreEqual(55f, m.Get(NpcStat.Trust), 1e-4f, "trust stays");
            Assert.AreEqual(40f, m.Get(NpcStat.Suspicion), 1e-4f, "suspicion keeps its history");
            Assert.AreEqual(60f, m.Get(NpcStat.Affection), 1e-4f);
            Assert.AreEqual(0f, m.Get(NpcStat.Detection), 1e-4f);

            var low = Free();
            low.Set(NpcStat.Control, 30f);
            low.Set(NpcStat.Anxiety, 10f);
            low.ResetForIdentity(7, 2);
            Assert.AreEqual(30f, low.Get(NpcStat.Control), 1e-4f, "below the cap: unchanged (no floor)");
            Assert.AreEqual(10f, low.Get(NpcStat.Anxiety), 1e-4f);
        }

        [Test]
        public void DayOneTwoControlNeverMovesBySelf()
        {
            var m = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Story };
            m.SetOverride(NpcFlag.InForbiddenZone, true);
            m.Set(NpcStat.Suspicion, 90f);
            Run(m, 0, 30f, sees: true);
            Assert.AreEqual(0f, m.Get(NpcStat.Control), 1e-5f, "Day 1-2: story only");
            Assert.AreEqual(0, m.CaughtCount);
        }

        // ------------------------------------------------------------------ death entry (D-05)

        [Test]
        public void TheSameDeathIsCommittedOnlyOnce()
        {
            var gate = new DeathGate();
            Assert.IsTrue(gate.TryCommit(DeathCause.Tea, 10.0));
            Assert.IsFalse(gate.TryCommit(DeathCause.Tea, 10.0), "same frame");
            Assert.IsFalse(gate.TryCommit(DeathCause.Chase1, 10.6), "within 1 s, whatever the cause");
            Assert.AreEqual(1, gate.Committed);
            Assert.IsTrue(gate.TryCommit(DeathCause.Chase1, 11.2), "a later death is a new one");
            Assert.AreEqual(2, gate.Committed);
            Assert.AreEqual(DeathCause.Chase1, gate.LastCause);
        }
    }
}
