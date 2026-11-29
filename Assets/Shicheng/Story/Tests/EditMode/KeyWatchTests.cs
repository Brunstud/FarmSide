using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>U-B: she sees the player holding a key: when it starts, when it escalates, when it ends (pure logic of Core/KeyWatch.cs).</summary>
    public class KeyWatchTests
    {
        static KeyWatchInput In(bool holding = true, bool sees = true, float control = 10f, bool arrived = false, bool speaking = false, bool allowed = true) =>
            new KeyWatchInput { Allowed = allowed, Sees = sees, Holding = holding, Control = control, Arrived = arrived, Speaking = speaking };

        /// <summary>Run the machine until it reports Started (the notice time passes with the key in sight).</summary>
        static KeyWatchResult Start(KeyWatch w, KeyWatchSettings s, float control = 10f)
        {
            KeyWatchResult r = default;
            for (int i = 0; i < 20 && !r.Started; i++) r = w.Tick(0.1f, In(control: control), s);
            return r;
        }

        [Test]
        public void StartsOnlyInFreeModeWhenSheSeesAKeyInHandForAMoment()
        {
            var s = new KeyWatchSettings();
            // the world: Day 3+ free mode and Farm Life yes; Day 1-2 story, Ending B life, chase, tea, Blocked no
            Assert.IsTrue(KeyWatchRules.Allowed(s, StatPhase.Free, false, false, false, false));
            Assert.IsTrue(KeyWatchRules.Allowed(s, StatPhase.Settled, false, false, false, false));
            Assert.IsFalse(KeyWatchRules.Allowed(s, StatPhase.Story, false, false, false, false), "Day 1-2");
            Assert.IsFalse(KeyWatchRules.Allowed(s, StatPhase.EndingB, false, false, false, false));
            Assert.IsFalse(KeyWatchRules.Allowed(s, StatPhase.Free, true, false, false, false), "MainLineLogic.Blocked (Ending B done / Finale)");
            Assert.IsFalse(KeyWatchRules.Allowed(s, StatPhase.Free, false, true, false, false), "the Chase 1 loop");
            Assert.IsFalse(KeyWatchRules.Allowed(s, StatPhase.Free, false, false, true, false), "a chase");
            Assert.IsFalse(KeyWatchRules.Allowed(s, StatPhase.Free, false, false, false, true), "the tea");
            s.allowSettled = false;
            Assert.IsFalse(KeyWatchRules.Allowed(s, StatPhase.Settled, false, false, false, false));
            s = new KeyWatchSettings();

            // which items count: the two keys by default, not the old door key
            Assert.IsTrue(s.IsKey("study_key"));
            Assert.IsTrue(s.IsKey("gate_key"));
            Assert.IsFalse(s.IsKey("old_door_key"));

            // she must SEE it, and for noticeSeconds in a row; any break resets the notice
            var w = new KeyWatch();
            Assert.IsFalse(w.Tick(0.3f, In(sees: false), s).Started);
            Assert.IsFalse(w.Tick(0.3f, In(holding: false), s).Started);
            Assert.IsFalse(w.Tick(0.3f, In(allowed: false), s).Started);
            Assert.IsFalse(w.Tick(0.5f, In(), s).Started, "0.5 s < 0.8 s");
            Assert.IsFalse(w.Tick(0.2f, In(sees: false), s).Started, "lost sight: starts counting again");
            Assert.AreEqual(0f, w.Noticed);
            Assert.IsFalse(w.Tick(0.5f, In(), s).Started);
            var r = w.Tick(0.4f, In(), s);
            Assert.IsTrue(r.Started);
            Assert.AreEqual(KeyWatchStage.Approach, w.Stage);
            Assert.AreEqual(KeyWatchCue.None, r.Cue, "she first walks over");

            // tiers by Control: low = ask, 40+ = demand, 70+ = pursue
            Assert.AreEqual(KeyWatchTier.Ask, KeyWatchRules.TierFor(s, 0f));
            Assert.AreEqual(KeyWatchTier.Demand, KeyWatchRules.TierFor(s, 40f));
            Assert.AreEqual(KeyWatchTier.Pursue, KeyWatchRules.TierFor(s, 70f));
            Assert.Less(s.DistanceFor(KeyWatchTier.Pursue, 0), s.DistanceFor(KeyWatchTier.Ask, 0), "higher tiers stand closer");
            Assert.GreaterOrEqual(s.DistanceFor(KeyWatchTier.Pursue, 99), s.minDistance, "never closer than minDistance");
        }

        [Test]
        public void EscalatesEveryIntervalUpToTheCapAndNeverWhileSheSpeaks()
        {
            var s = new KeyWatchSettings { escalateSeconds = 10f, maxLevel = 2, suspicionPerLevel = 5f };
            var w = new KeyWatch();
            Start(w, s, control: 10f);

            // arrive: the low tier asks (no suspicion), the high tier says it outright
            var r = w.Tick(0.1f, In(arrived: true), s);
            Assert.AreEqual(KeyWatchCue.Ask, r.Cue);
            Assert.AreEqual(KeyWatchStage.Watch, w.Stage);
            Assert.AreEqual(0f, r.SuspicionAdd);

            // her own speech does not count toward the next level
            for (int i = 0; i < 30; i++) Assert.AreEqual(KeyWatchCue.None, w.Tick(1f, In(speaking: true), s).Cue);
            Assert.AreEqual(0, w.Level);

            // 9.9 s of waiting: nothing; the 10th second: level 1, Suspicion +5, the heavier line
            for (int i = 0; i < 9; i++) Assert.AreEqual(KeyWatchCue.None, w.Tick(1f, In(), s).Cue);
            r = w.Tick(1f, In(), s);
            Assert.AreEqual(KeyWatchCue.Press, r.Cue);
            Assert.AreEqual(5f, r.SuspicionAdd);
            Assert.AreEqual(1, w.Level);
            // the next interval: level 2 (the cap); after that nothing rises and she stays (no end, no more suspicion)
            for (int i = 0; i < 9; i++) w.Tick(1f, In(), s);
            r = w.Tick(1f, In(), s);
            Assert.AreEqual(KeyWatchCue.Press, r.Cue);
            Assert.AreEqual(2, w.Level);
            float total = 0f;
            for (int i = 0; i < 100; i++)
            {
                r = w.Tick(1f, In(), s);
                total += r.SuspicionAdd;
                Assert.AreEqual(KeyWatchCue.None, r.Cue);
                Assert.IsFalse(r.Ended);
            }
            Assert.AreEqual(0f, total);
            Assert.AreEqual(KeyWatchStage.Watch, w.Stage);

            // a rise of Control while she watches at the low tier: she says the request outright once, the pressure never drops again
            var w2 = new KeyWatch();
            Start(w2, s, control: 10f);
            w2.Tick(0.1f, In(arrived: true), s);
            r = w2.Tick(0.1f, In(control: 45f), s);
            Assert.AreEqual(KeyWatchCue.Demand, r.Cue);
            Assert.AreEqual(KeyWatchTier.Demand, w2.Tier);
            Assert.AreEqual(KeyWatchCue.None, w2.Tick(0.1f, In(control: 45f), s).Cue, "once");
            w2.Tick(0.1f, In(control: 5f), s);
            Assert.AreEqual(KeyWatchTier.Demand, w2.Tier, "a session never relaxes");
            // already high when she noticed: the first line is the demand
            var w3 = new KeyWatch();
            Start(w3, s, control: 75f);
            Assert.AreEqual(KeyWatchCue.Demand, w3.Tick(0.1f, In(arrived: true, control: 75f), s).Cue);
            Assert.AreEqual(KeyWatchTier.Pursue, w3.Tier);
        }

        [Test]
        public void EndsWhenTheKeyIsPutDownWithOneSoothingLineAndThenCoolsDown()
        {
            var s = new KeyWatchSettings();
            // put down while she was still on her way: she never spoke, so she just goes back (no line)
            var w = new KeyWatch();
            Start(w, s);
            var r = w.Tick(0.1f, In(holding: false), s);
            Assert.IsTrue(r.Ended);
            Assert.AreEqual(KeyWatchCue.None, r.Cue);
            Assert.AreEqual(KeyWatchStage.Idle, w.Stage);

            // put down after she asked: one soothing line, then idle; the same key picked up at once does not start again until the cooldown is over
            w = new KeyWatch();
            Start(w, s);
            w.Tick(0.1f, In(arrived: true), s);
            r = w.Tick(0.1f, In(holding: false), s);
            Assert.IsTrue(r.Ended);
            Assert.AreEqual(KeyWatchCue.Release, r.Cue);
            Assert.AreEqual(KeyWatchStage.Idle, w.Stage);
            for (int i = 0; i < 100; i++) Assert.IsFalse(w.Tick(0.1f, In(), s).Started, "cooldown " + i);   // 10 s of 20 s
            bool again = false;
            for (int i = 0; i < 150 && !again; i++) again = w.Tick(0.1f, In(), s).Started;
            Assert.IsTrue(again, "after the cooldown she can notice a key again");

            // the world stops allowing it mid-session (chase / blocked): it ends silently, no soothing line over a chase
            w = new KeyWatch();
            Start(w, s);
            w.Tick(0.1f, In(arrived: true), s);
            r = w.Tick(0.1f, In(allowed: false), s);
            Assert.IsTrue(r.Ended);
            Assert.AreEqual(KeyWatchCue.None, r.Cue);

            // she cannot reach the player: gives up after approachGiveUpSeconds
            s = new KeyWatchSettings { approachGiveUpSeconds = 5f };
            w = new KeyWatch();
            Start(w, s);
            for (int i = 0; i < 49; i++) Assert.IsFalse(w.Tick(0.1f, In(), s).Ended);
            Assert.IsTrue(w.Tick(0.2f, In(), s).Ended);
        }
    }
}
