using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Finale.Tests
{
    public class ChaserPacingMathTests
    {
        [Test]
        public void CreepReachesMaxMultiplierAfterFourSeconds()
        {
            float creep = 0f;
            for (int i = 0; i < 40; i++)
                creep = ChaserPacingMath.StepCreep(creep, 0.1f, 4f, canGrow: true, shouldReset: false);
            Assert.AreEqual(1f, creep, 1e-4f);
            Assert.AreEqual(1.6f, ChaserPacingMath.CreepMultiplier(creep, 1.6f), 1e-4f);
        }

        [Test]
        public void CreepResetsToZeroWhenLitOrWaitingOrStunned()
        {
            float creep = 0.75f;
            Assert.AreEqual(0f, ChaserPacingMath.StepCreep(creep, 0.1f, 4f, canGrow: false, shouldReset: true), 1e-6f);
        }

        [Test]
        public void CreepDoesNotGrowWhenWatchedOrOverflow()
        {
            float creep = 0.4f;
            float next = ChaserPacingMath.StepCreep(creep, 1.0f, 4f, canGrow: false, shouldReset: false);
            Assert.AreEqual(0.4f, next, 1e-6f);
        }

        [Test]
        public void WatchedMultiplierSlowsRobotSpeed()
        {
            float unwatched = ChaserPacingMath.ComputeSpeed(1.0f, 1.0f, 1.6f, watched: false, 0.6f, hasFullSlot: true, 0.4f, 2.2f);
            float watched = ChaserPacingMath.ComputeSpeed(1.0f, 1.0f, 1.6f, watched: true, 0.6f, hasFullSlot: true, 0.4f, 2.2f);
            Assert.AreEqual(1.6f, unwatched, 1e-4f);
            Assert.AreEqual(0.96f, watched, 1e-4f);
        }

        [Test]
        public void SlotsAssignedOnlyToNearestMaxChasing()
        {
            float[] distances = { 10f, 2.5f, 6f, 1.5f, 4f };
            bool[] slots = ChaserPacingMath.AssignFullSlots(distances, 3);
            Assert.AreEqual(5, slots.Length);
            Assert.IsFalse(slots[0]); // 10m
            Assert.IsTrue(slots[1]);  // 2.5m (2nd)
            Assert.IsFalse(slots[2]); // 6m
            Assert.IsTrue(slots[3]);  // 1.5m (1st)
            Assert.IsTrue(slots[4]);  // 4m (3rd)
        }

        [Test]
        public void ExitConeRejectsCandidatesWithinFortyFiveDegrees()
        {
            Vector3 player = Vector3.zero;
            Vector3 exit = new Vector3(0f, 0f, 10f);
            // Straight toward exit (0 deg) and at 30 deg -> rejected.
            Assert.IsTrue(ChaserPacingMath.IsInExitCone(player, new Vector3(0f, 0f, 5f), exit, 45f));
            Assert.IsTrue(ChaserPacingMath.IsInExitCone(player, Quaternion.Euler(0f, 30f, 0f) * Vector3.forward * 5f, exit, 45f));
            // At 60 deg and behind (-Z) -> allowed.
            Assert.IsFalse(ChaserPacingMath.IsInExitCone(player, Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 5f, exit, 45f));
            Assert.IsFalse(ChaserPacingMath.IsInExitCone(player, new Vector3(0f, 0f, -5f), exit, 45f));
        }

        [Test]
        public void FinalSpeedNeverExceedsMaxRobotSpeed()
        {
            float speed = ChaserPacingMath.ComputeSpeed(3.0f, 1.0f, 1.8f, watched: false, 0.6f, hasFullSlot: true, 0.4f, 2.2f);
            Assert.AreEqual(2.2f, speed, 1e-4f);
        }

        [Test]
        public void DifficultyPresetsOverrideWithoutMutatingInspectorFields()
        {
            var cfg = ScriptableObject.CreateInstance<FinaleConfig>();
            try
            {
                cfg.difficulty = FinaleDifficulty.Demo;
                var demo = cfg.EffectivePacing();
                Assert.AreEqual(1.4f, demo.CreepMaxMultiplier, 1e-4f);
                Assert.AreEqual(2, demo.MaxChasing);
                Assert.AreEqual(45f, demo.RespawnIntervalMin, 1e-4f);
                Assert.AreEqual(60f, demo.RespawnIntervalMax, 1e-4f);
                Assert.AreEqual(0.6f, demo.ReachSeconds, 1e-4f);
                Assert.AreEqual(TutorialRobotMode.EveryRound, demo.TutorialMode);

                // Inspector fields stay untouched at Normal defaults.
                Assert.AreEqual(1.6f, cfg.creepMaxMultiplier, 1e-4f);
                Assert.AreEqual(3, cfg.maxChasing);

                cfg.difficulty = FinaleDifficulty.Hard;
                var hard = cfg.EffectivePacing();
                Assert.AreEqual(1.8f, hard.CreepMaxMultiplier, 1e-4f);
                Assert.AreEqual(4, hard.MaxChasing);
                Assert.AreEqual(18f, hard.RespawnIntervalMin, 1e-4f);
                Assert.AreEqual(30f, hard.RespawnIntervalMax, 1e-4f);
                Assert.AreEqual(0.3f, hard.ReachSeconds, 1e-4f);
                Assert.AreEqual(TutorialRobotMode.None, hard.TutorialMode);

                cfg.difficulty = FinaleDifficulty.Normal;
                cfg.maxChasing = 5;
                var normal = cfg.EffectivePacing();
                Assert.AreEqual(5, normal.MaxChasing);
                Assert.AreEqual(TutorialRobotMode.FirstRoundOnly, normal.TutorialMode);
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void ReachCatchesOnlyAfterDurationAndWithinCatchDistance()
        {
            Assert.AreEqual(ReachOutcome.Continue,
                ChaserPacingMath.EvaluateReach(0.2f, 0.4f, 0.5f, 0.2f, 0.8f, 1.5f, invincible: false, lit: false));
            Assert.AreEqual(ReachOutcome.Catch,
                ChaserPacingMath.EvaluateReach(0.4f, 0.4f, 0.75f, 0.2f, 0.8f, 1.5f, invincible: false, lit: false));
            Assert.AreEqual(ReachOutcome.Miss,
                ChaserPacingMath.EvaluateReach(0.4f, 0.4f, 0.95f, 0.2f, 0.8f, 1.5f, invincible: false, lit: false));
            Assert.AreEqual(ReachOutcome.Miss,
                ChaserPacingMath.EvaluateReach(0.4f, 0.4f, 0.5f, 0.2f, 0.8f, 1.5f, invincible: true, lit: false));
        }

        [Test]
        public void ReachDoesNotCatchWhenLitDuringWindup()
        {
            Assert.AreEqual(ReachOutcome.Miss,
                ChaserPacingMath.EvaluateReach(0.4f, 0.4f, 0.4f, 0.1f, 0.8f, 1.5f, invincible: false, lit: true));
        }

        [Test]
        public void HeartbeatBpmAndVolumeMapLinearlyWithDistance()
        {
            Assert.AreEqual(60f, ChaserPacingMath.HeartbeatBpm(4f, 4f, 1f, 60f, 120f), 1e-4f);
            Assert.AreEqual(90f, ChaserPacingMath.HeartbeatBpm(2.5f, 4f, 1f, 60f, 120f), 1e-4f);
            Assert.AreEqual(120f, ChaserPacingMath.HeartbeatBpm(1f, 4f, 1f, 60f, 120f), 1e-4f);
            Assert.AreEqual(0.2f, ChaserPacingMath.HeartbeatVolume(4f, 4f, 1f, 0.2f, 0.6f), 1e-4f);
            Assert.AreEqual(0.6f, ChaserPacingMath.HeartbeatVolume(1f, 4f, 1f, 0.2f, 0.6f), 1e-4f);
        }

        [Test]
        public void HapticStrengthMapsLinearlyWithDistanceAndZeroOutsideRange()
        {
            Assert.AreEqual(0f, ChaserPacingMath.HapticStrength(2.6f, 2.5f, 1f, 0.1f, 0.45f), 1e-4f);
            Assert.AreEqual(0.1f, ChaserPacingMath.HapticStrength(2.5f, 2.5f, 1f, 0.1f, 0.45f), 1e-4f);
            Assert.AreEqual(0.45f, ChaserPacingMath.HapticStrength(1f, 2.5f, 1f, 0.1f, 0.45f), 1e-4f);
        }

        [Test]
        public void StereoHapticsFavorSideOfNearestRobot()
        {
            ChaserPacingMath.SplitStereoHaptic(0.4f, side: -1f, offSideScale: 0.3f, out float leftL, out float rightL);
            Assert.AreEqual(0.4f, leftL, 1e-4f);
            Assert.AreEqual(0.12f, rightL, 1e-4f);

            ChaserPacingMath.SplitStereoHaptic(0.4f, side: 1f, offSideScale: 0.3f, out float leftR, out float rightR);
            Assert.AreEqual(0.12f, leftR, 1e-4f);
            Assert.AreEqual(0.4f, rightR, 1e-4f);
        }

        [Test]
        public void DeathCamKeepsDirectionWithinAngleAndSnapsToForwardOutside()
        {
            Vector3 fwd = Vector3.forward;
            Vector3 head = Vector3.zero;

            // Within +-40 deg (30 deg right): keeps direction toward chaser.
            Vector3 insideChaser = Quaternion.Euler(0f, 30f, 0f) * Vector3.forward * 1.2f;
            Vector3 kept = ChaserPacingMath.ComputeDeathCamDirection(fwd, head, insideChaser, 40f);
            Assert.AreEqual(insideChaser.normalized.x, kept.x, 1e-4f);
            Assert.AreEqual(insideChaser.normalized.z, kept.z, 1e-4f);

            // Behind player (170 deg): snaps to flatForward.
            Vector3 behindChaser = Quaternion.Euler(0f, 170f, 0f) * Vector3.forward * 1.2f;
            Vector3 snapped = ChaserPacingMath.ComputeDeathCamDirection(fwd, head, behindChaser, 40f);
            Assert.AreEqual(0f, snapped.x, 1e-4f);
            Assert.AreEqual(1f, snapped.z, 1e-4f);
        }

        [Test]
        public void DeathCamClampsDistanceWhenWallIsCloser()
        {
            Assert.AreEqual(0.55f, ChaserPacingMath.ClampDeathCamDistance(0.55f, 0.35f, wallHit: false, wallHitDistance: 0.2f), 1e-4f);
            Assert.AreEqual(0.4f, ChaserPacingMath.ClampDeathCamDistance(0.55f, 0.35f, wallHit: true, wallHitDistance: 0.5f, wallClearance: 0.1f), 1e-4f);
            Assert.AreEqual(0.35f, ChaserPacingMath.ClampDeathCamDistance(0.55f, 0.35f, wallHit: true, wallHitDistance: 0.2f, wallClearance: 0.1f), 1e-4f);
        }

        [Test]
        public void TutorialTriggerRespectsDifficultyAndFinaleDeaths()
        {
            Assert.IsTrue(ChaserPacingMath.ShouldTriggerTutorial(TutorialRobotMode.EveryRound, 0));
            Assert.IsTrue(ChaserPacingMath.ShouldTriggerTutorial(TutorialRobotMode.EveryRound, 3));
            Assert.IsTrue(ChaserPacingMath.ShouldTriggerTutorial(TutorialRobotMode.FirstRoundOnly, 0));
            Assert.IsFalse(ChaserPacingMath.ShouldTriggerTutorial(TutorialRobotMode.FirstRoundOnly, 1));
            Assert.IsFalse(ChaserPacingMath.ShouldTriggerTutorial(TutorialRobotMode.None, 0));
        }

        [Test]
        public void TutorialCandidatePrefersNearestDormantLayerAThenFallsBack()
        {
            Vector3 target = new Vector3(0f, 0f, 6f);
            var pos = new[]
            {
                new Vector3(0f, 0f, 6.2f), // dormant Layer B (closer overall)
                new Vector3(0f, 0f, 9.0f), // active Layer A (not dormant)
                new Vector3(0f, 0f, 8.0f), // dormant Layer A (should win)
            };
            var dormant = new[] { true, false, true };
            var layerA = new[] { false, true, true };
            Assert.AreEqual(2, ChaserPacingMath.SelectTutorialCandidateIndex(pos, dormant, layerA, target));

            // When no dormant Layer A exists, falls back to nearest dormant non-A.
            Assert.AreEqual(0, ChaserPacingMath.SelectTutorialCandidateIndex(pos, new[] { true, true, false }, new[] { false, false, true }, target));
        }

        [Test]
        public void ExitSurgeBoostsCreepAndSlotsWhileRespectingSpeedCap()
        {
            ChaserPacingMath.ApplySurge(1.6f, 3, 1.125f, 2, out float surgeCreep, out int surgeSlots);
            Assert.AreEqual(1.8f, surgeCreep, 1e-4f);
            Assert.AreEqual(5, surgeSlots);

            float cappedSpeed = ChaserPacingMath.ComputeSpeed(1.5f, 1.0f, surgeCreep, watched: false, 0.6f, hasFullSlot: true, 0.4f, 2.2f);
            Assert.AreEqual(2.2f, cappedSpeed, 1e-4f);
        }
    }
}
