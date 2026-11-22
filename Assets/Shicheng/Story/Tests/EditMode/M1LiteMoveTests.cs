using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// M1-lite: pure movement logic. Follow hysteresis (NpcMoveMath.NextWalking), the controlled final turn (YawStep /
    /// FinalTurn: shortest arc, never a spin) and the door-path test. No scene, no NavMesh.
    /// </summary>
    public class M1LiteMoveTests
    {
        const float Follow = 3.0f, Margin = 0.75f, Dt = 1f / 60f;

        // Follow numbers with an ideal stop (brakeDistance 0): remaining = player distance - followDistance.
        static bool Next(bool walking, float playerDistance) =>
            NpcMoveMath.NextWalking(walking, playerDistance - Follow, 0f, Margin, false, 0f);

        [Test]
        public void Follow_Hysteresis_StopsAt3_ResumesAbove3_75()
        {
            Assert.IsFalse(Next(true, 3.0f), "walking: stops at 3.0 m");
            Assert.IsTrue(Next(true, 3.01f), "walking: keeps walking just beyond 3.0 m");
            Assert.IsFalse(Next(false, 3.75f), "standing: 3.75 m is not enough to start");
            Assert.IsTrue(Next(false, 3.76f), "standing: starts beyond 3.75 m");
        }

        [Test]
        public void Follow_Hysteresis_JitterInsideBandNeverToggles()
        {
            bool walking = false;
            int toggles = 0;
            // The player wobbles between 3.1 m and 3.7 m: she must stay standing.
            for (int i = 0; i < 600; i++)
            {
                float d = 3.4f + 0.3f * Mathf.Sin(i * 0.37f);
                bool next = Next(walking, d);
                if (next != walking) toggles++;
                walking = next;
            }
            Assert.AreEqual(0, toggles);

            // Once walking, the same wobble keeps her walking until she is inside 3.0 m.
            walking = true;
            for (int i = 0; i < 600; i++)
            {
                float d = 3.4f + 0.3f * Mathf.Sin(i * 0.37f);
                bool next = Next(walking, d);
                if (next != walking) toggles++;
                walking = next;
            }
            Assert.AreEqual(0, toggles);
            Assert.IsTrue(walking);
        }

        [Test]
        public void Follow_WithStopClip_ResumesOnlyBeyondClipPlusMargin()
        {
            // The real prefab has a stop clip that travels brakeDistance: she brakes brake m before the stop distance and
            // starts again only brake + margin beyond it.
            float brake = 1.76f;
            Assert.IsFalse(NpcMoveMath.NextWalking(false, brake + Margin - 0.01f, brake, Margin, false, 0.25f));
            Assert.IsTrue(NpcMoveMath.NextWalking(false, brake + Margin + 0.01f, brake, Margin, false, 0.25f));
            Assert.IsFalse(NpcMoveMath.NextWalking(true, brake, brake, Margin, false, 0.25f));
            Assert.IsTrue(NpcMoveMath.NextWalking(true, brake, brake, Margin, true, 0.25f), "a moving goal is not braked for");
        }

        [TestCase(0f, 90f)]
        [TestCase(0f, 179f)]
        [TestCase(0f, -179f)]
        [TestCase(170f, -170f)]    // shortest arc crosses 180: 20 degrees, not 340
        [TestCase(-170f, 170f)]
        [TestCase(10f, 350f)]
        public void YawStep_Converges_ShortestArc_NeverSpins(float from, float to)
        {
            float yaw = from, travelled = 0f;
            float expected = Mathf.Abs(Mathf.DeltaAngle(from, to));
            int frames = 0;
            while (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) > 0.001f && frames++ < 1000)
            {
                float next = NpcMoveMath.YawStep(yaw, to, 120f, Dt);
                float step = Mathf.Abs(Mathf.DeltaAngle(yaw, next));
                Assert.LessOrEqual(step, 120f * Dt + 1e-3f, "speed cap");
                travelled += step;
                yaw = next;
            }
            Assert.Less(frames, 1000, "converged");
            Assert.AreEqual(expected, travelled, 0.01f, "total rotation = the shortest arc, never more");
            Assert.LessOrEqual(travelled, 180.001f);
        }

        [Test]
        public void FinalTurn_StandingAndWithinTolerance_IsDone()
        {
            var t = new NpcMoveTuning();
            var turn = new FinalTurn();
            float yaw = turn.Step(0f, 5f, true, Dt, t);   // 5 degrees off, tolerance 10
            Assert.IsTrue(turn.Done);
            Assert.That(yaw, Is.InRange(0f, 5f));
            Assert.AreEqual(yaw, turn.Step(yaw, 5f, true, Dt, t), 1e-6f, "done: no further turning");
        }

        [Test]
        public void FinalTurn_SnapsAfterSnapSeconds_WhenTooSlow()
        {
            var t = new NpcMoveTuning { maxYawSpeed = 10f };   // far too slow to finish in 0.8 s
            var turn = new FinalTurn();
            float yaw = 0f, total = 0f;
            float time = 0f;
            while (!turn.Done && time < 5f)
            {
                float next = turn.Step(yaw, 180f, true, Dt, t);
                total += Mathf.Abs(Mathf.DeltaAngle(yaw, next));
                yaw = next;
                time += Dt;
            }
            Assert.IsTrue(turn.Done);
            Assert.IsTrue(turn.Snapped);
            Assert.AreEqual(t.snapAfterSeconds, time, 0.05f);
            Assert.AreEqual(180f, Mathf.Abs(Mathf.DeltaAngle(0f, yaw)), 0.01f);
            Assert.LessOrEqual(total, 180.01f, "one arc at most, never several revolutions");
        }

        [Test]
        public void FinalTurn_StillMoving_SnapsOnlyAtHardCap()
        {
            var t = new NpcMoveTuning { maxYawSpeed = 10f };
            var turn = new FinalTurn();
            float yaw = 0f;
            float time = 0f;
            while (time < t.maxSettleSeconds - 0.1f)
            {
                yaw = turn.Step(yaw, 150f, false, Dt, t);
                time += Dt;
            }
            Assert.IsFalse(turn.Snapped, "moving: no snap before the hard cap");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(yaw, 150f)), 150f);
            for (int i = 0; i < 20; i++) yaw = turn.Step(yaw, 150f, false, Dt, t);
            Assert.IsTrue(turn.Snapped);
            Assert.AreEqual(150f, yaw, 0.01f);
        }

        [Test]
        public void FinalTurn_TargetMovesWhileTurning_StillOneShortArcPerFrame()
        {
            var t = new NpcMoveTuning();
            var turn = new FinalTurn();
            float yaw = 0f;
            // The target keeps swinging (the player walks round her): every step stays within the speed cap.
            for (int i = 0; i < 120; i++)
            {
                float target = 170f * Mathf.Sign(Mathf.Sin(i * 0.2f));
                float next = turn.Step(yaw, target, false, Dt, t);
                Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(yaw, next)), t.maxYawSpeed * Dt + 1e-3f);
                yaw = next;
            }
        }

        [Test]
        public void PathPassesNear_DoorAheadYes_DoorBehindNo()
        {
            var door = new Vector3(0f, 0f, 3f);
            var corners = new[] { new Vector3(0f, 0f, 6f) };
            Assert.IsTrue(NpcMoveMath.PathPassesNear(Vector3.zero, corners, 1, door, 0.8f, 10f), "walking through the door");
            Assert.IsFalse(NpcMoveMath.PathPassesNear(new Vector3(0f, 0f, 3.5f), corners, 1, door, 0.8f, 10f), "door is behind her");
            Assert.IsFalse(NpcMoveMath.PathPassesNear(Vector3.zero, new[] { new Vector3(6f, 0f, 0f) }, 1, door, 0.8f, 10f), "walking past it");
        }
    }
}
