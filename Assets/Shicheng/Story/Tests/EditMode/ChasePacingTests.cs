using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// Dynamic chase pacing (pure): a player who keeps running is never caught by speed alone, standing still is
    /// punished, bursts happen, mercy happens when she stays close, and the Demo preset is more forgiving.
    /// Simulated 1-D: the player runs at playerSpeed(t), she follows at the pacer's speed, 20 steps per second.
    /// </summary>
    public class ChasePacingTests
    {
        const float Ref = 2f, Dt = 0.05f;

        struct Result { public float MinDistance; public bool Caught; public int Bursts, Mercies; }

        static Result Simulate(ChaseDifficulty difficulty, int tier, System.Func<double, float> playerSpeed, float seconds = 90f)
        {
            var p = new ChasePacingSettings { difficulty = difficulty };
            var pacer = new ChasePacer(42);
            pacer.Reset(0, p);
            float d = 6f, hold = System.Math.Max(0.15f, p.MinCatchHold);
            double since = -1;
            var r = new Result { MinDistance = d };
            for (int i = 0; i * Dt < seconds; i++)
            {
                double t = i * Dt;
                float ps = playerSpeed(t);
                string sig = pacer.Step(new ChasePaceInput
                {
                    Now = t, State = ChaseState.Chase, Sees = true, Distance = d, PlayerSpeed = ps, Tier = tier, PlayerRefSpeed = Ref,
                }, p);
                if (sig == ChasePacer.SignalBurst) r.Bursts++;
                if (sig == ChasePacer.SignalMercy) r.Mercies++;
                d = System.Math.Max(0.3f, d + (ps - pacer.Speed) * Dt);
                r.MinDistance = System.Math.Min(r.MinDistance, d);
                if (d <= 1f) { if (since < 0) since = t; if (t - since >= hold - 1e-6) { r.Caught = true; break; } }
                else since = -1;
            }
            return r;
        }

        [Test]
        public void RunningStraightIsNeverCaught([Values] ChaseDifficulty difficulty, [Values(0, 3)] int tier)
        {
            var r = Simulate(difficulty, tier, t => Ref);
            Assert.IsFalse(r.Caught, $"{difficulty} tier {tier + 1}: min distance {r.MinDistance:0.0} m");
            Assert.Greater(r.Bursts, 0, "bursts keep the tension");
        }

        [Test]
        public void RunningStraightOnNormalStaysVisiblyClose()
        {
            var r = Simulate(ChaseDifficulty.Normal, 1, t => Ref);
            Assert.Less(r.MinDistance, 8f, "she should stay within sight, not fall far behind");
        }

        [Test]
        public void StandingStillForFiveSecondsIsCaught([Values] ChaseDifficulty difficulty)
        {
            var r = Simulate(difficulty, 1, t => t >= 20 && t < 25 ? 0f : Ref);
            Assert.IsTrue(r.Caught);
        }

        [Test]
        public void DemoForgivesATwoSecondStopEvenAtTopAnxiety()
        {
            var r = Simulate(ChaseDifficulty.Demo, 3, t => t >= 20 && t < 22 ? 0f : Ref);
            Assert.IsFalse(r.Caught, $"min distance {r.MinDistance:0.0} m");
        }

        [Test]
        public void StayingCloseTriggersMercyExceptOnHard()
        {
            System.Func<double, float> sloppy = t => t % 10 < 3 ? 1.5f : Ref;
            Assert.Greater(Simulate(ChaseDifficulty.Normal, 3, sloppy).Mercies, 0);
            Assert.AreEqual(0, Simulate(ChaseDifficulty.Hard, 3, sloppy).Mercies);
        }

        [Test]
        public void NearCapHoldsWhateverTheScale()
        {
            var p = new ChasePacingSettings { difficulty = ChaseDifficulty.Hard, tierScale = new[] { 2f, 2f, 2f, 2f } };
            var pacer = new ChasePacer(1);
            pacer.Reset(0, p);
            for (int i = 0; i < 40; i++)
                pacer.Step(new ChasePaceInput { Now = i * Dt, State = ChaseState.Chase, Sees = true, Distance = 3f, PlayerSpeed = Ref, Tier = 3, PlayerRefSpeed = Ref }, p);
            Assert.AreEqual(ChasePaceMode.Steady, pacer.Mode);
            Assert.LessOrEqual(pacer.Ratio, p.nearCap + 1e-4f);
        }

        [Test]
        public void SpottingThePlayerAgainStartsABurst()
        {
            var p = new ChasePacingSettings();
            var pacer = new ChasePacer(3);
            pacer.Reset(0, p);
            pacer.Step(new ChasePaceInput { Now = 0, State = ChaseState.Patrol, Distance = 10f, PlayerSpeed = Ref, PlayerRefSpeed = Ref }, p);
            Assert.AreEqual(ChasePaceMode.Patrol, pacer.Mode);
            string sig = pacer.Step(new ChasePaceInput { Now = 0.05, State = ChaseState.Chase, Sees = true, Distance = 10f, PlayerSpeed = Ref, PlayerRefSpeed = Ref }, p);
            Assert.AreEqual(ChasePacer.SignalBurst, sig);
            Assert.AreEqual(ChasePaceMode.Burst, pacer.Mode);
        }

        [Test]
        public void WalkStatesStopThePacer()
        {
            var p = new ChasePacingSettings();
            var pacer = new ChasePacer(4);
            pacer.Reset(0, p);
            pacer.Step(new ChasePaceInput { Now = 0, State = ChaseState.Search, PlayerRefSpeed = Ref }, p);
            Assert.AreEqual(NpcGait.Walk, pacer.Gait);
            Assert.AreEqual(0f, pacer.Speed);
        }

        [Test]
        public void BurstShoutPicksOnlySightLinesAndNeverRepeats()
        {
            double[] neverSaid = { -1e9, -1e9, -1e9, -1e9 };
            // Tier 1 has two sight lines (1 and 2); non-sight lines 3 and 4 must never be picked.
            int first = ChaseShoutRules.PickSightOnly(1, -1, neverSaid, 10.0, n => n >= 1 && n <= 4, 0.0);
            Assert.AreEqual(1, first);
            int second = ChaseShoutRules.PickSightOnly(1, first, neverSaid, 11.0, n => n >= 1 && n <= 4, 0.0);
            Assert.AreEqual(2, second);

            // Tier 0 (only n=2) and Tier 2 (only n=3): picking again while that line was just said returns -1.
            Assert.AreEqual(2, ChaseShoutRules.PickSightOnly(0, -1, neverSaid, 10.0, n => n >= 1 && n <= 3, 0.5));
            Assert.AreEqual(-1, ChaseShoutRules.PickSightOnly(0, 2, neverSaid, 11.0, n => n >= 1 && n <= 3, 0.5));
            Assert.AreEqual(3, ChaseShoutRules.PickSightOnly(2, -1, neverSaid, 10.0, n => n >= 1 && n <= 3, 0.5));
            Assert.AreEqual(-1, ChaseShoutRules.PickSightOnly(2, 3, neverSaid, 11.0, n => n >= 1 && n <= 3, 0.5));
        }

        [Test]
        public void BurstShoutCooldownEnforcesThreeSeconds()
        {
            Assert.IsFalse(ChaseShoutRules.CanBurstShout(12.9, 10.0, ChaseShoutRules.BurstCooldownSeconds));
            Assert.IsTrue(ChaseShoutRules.CanBurstShout(13.0, 10.0, ChaseShoutRules.BurstCooldownSeconds));
            Assert.IsTrue(ChaseShoutRules.CanBurstShout(13.1, 10.0, ChaseShoutRules.BurstCooldownSeconds));
        }

        [Test]
        public void PacingDefaultsMatchBatch0Settings()
        {
            var p = new ChasePacingSettings();
            Assert.AreEqual(3f, p.burstShoutCooldown, 1e-5f);
            Assert.AreEqual(0.6f, p.mercyLookAwaySeconds, 1e-5f);
        }
    }
}
