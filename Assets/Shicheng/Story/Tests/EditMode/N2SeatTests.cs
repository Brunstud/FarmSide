using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>N2: pure logic only: the chair slide, the seat state machine, the NavMesh fallback and the alignment maths.</summary>
    public class N2SeatTests
    {
        // ------------------------------------------------------------------ chair

        [Test]
        public void Chair_AfterManySlides_IsExactlyHome()
        {
            var slide = new ChairSlide();
            Vector3 home = new Vector3(4.55f, 0.013f, -4.75f), back = new Vector3(0.6f, 0f, -0.8f);
            for (int round = 0; round < 50; round++)
            {
                slide.Begin(0.35f, 0.6f);
                for (int i = 0; i < 100 && slide.Moving; i++) slide.Step(0.0137f);
                Assert.AreEqual(0.35f, slide.Offset, "lands exactly on the target");
                Assert.IsFalse(slide.AtHome);
                slide.Begin(0f, 0.6f);
                for (int i = 0; i < 100 && slide.Moving; i++) slide.Step(0.0171f);
            }
            Assert.IsTrue(slide.AtHome);
            Assert.IsTrue(home.Equals(slide.Position(home, back)), "bit-exact home, no accumulated error");
        }

        [Test]
        public void Chair_CutHalfWay_ContinuesFromThereAndStillEndsHome()
        {
            var slide = new ChairSlide();
            slide.Begin(0.35f, 0.6f);
            slide.Step(0.3f);
            float half = slide.Offset;
            Assert.Greater(half, 0f);
            Assert.Less(half, 0.35f);
            slide.Begin(0f, 0.6f);
            Assert.AreEqual(half, slide.Offset, "no jump");
            slide.Step(10f);
            Assert.IsTrue(slide.AtHome);
            slide.Begin(0.35f, 0f);
            Assert.AreEqual(0.35f, slide.Offset, "zero seconds = at once");
            Assert.IsFalse(slide.Moving);
        }

        // ------------------------------------------------------------------ state machine

        [Test]
        public void Seat_FullRound_EntersAndLeaves()
        {
            var f = new SeatFlow();
            Assert.IsTrue(f.Begin());
            Assert.IsFalse(f.Begin(), "one seat at a time");
            Assert.IsTrue(f.Walking);
            Assert.IsFalse(f.BodyLocked);
            Assert.IsFalse(f.Advance(SeatPhase.Entering), "no skipping the alignment");
            Assert.IsTrue(f.Advance(SeatPhase.Aligning));
            Assert.IsTrue(f.BodyLocked);
            Assert.IsFalse(f.BeginLeave(), "not seated yet");
            Assert.IsTrue(f.Advance(SeatPhase.Entering));
            Assert.IsTrue(f.Advance(SeatPhase.Seated));
            Assert.IsTrue(f.Seated);
            Assert.IsFalse(f.Advance(SeatPhase.Leaving), "leaving has its own door");
            Assert.IsTrue(f.BeginLeave());
            Assert.IsTrue(f.Finish());
            Assert.IsFalse(f.Busy);
        }

        [Test]
        public void Seat_InterruptFromEveryPhase_FreesHerAndStopsTheOldCoroutines()
        {
            for (var cut = SeatPhase.Walking; cut <= SeatPhase.Leaving; cut++)
            {
                var f = new SeatFlow();
                f.Begin();
                while (f.Phase < cut && f.Phase < SeatPhase.Seated) f.Advance(f.Phase + 1);
                if (cut == SeatPhase.Leaving) f.BeginLeave();
                Assert.AreEqual(cut, f.Phase);
                int run = f.Run;
                Assert.AreEqual(cut, f.Interrupt());
                Assert.AreNotEqual(run, f.Run, "running coroutines see a new run");
                Assert.IsFalse(f.Busy);
                Assert.IsFalse(f.Advance(SeatPhase.Seated), "a stale coroutine cannot seat her again");
                Assert.IsTrue(f.Begin(), "she can sit down again at once");
            }
            Assert.AreEqual(SeatPhase.None, new SeatFlow().Interrupt());
        }

        // ------------------------------------------------------------------ NavMesh fallback

        [Test]
        public void PickStand_OnMesh_Nearest_None()
        {
            Vector3 approach = new Vector3(1f, 0f, 2f), mesh = new Vector3(1.8f, 0f, 2f);
            bool Near(Vector3 p, float r, out Vector3 hit) { hit = approach + Vector3.right * 0.05f; return true; }
            bool Wide(Vector3 p, float r, out Vector3 hit) { hit = mesh; return r >= 0.8f; }
            bool Never(Vector3 p, float r, out Vector3 hit) { hit = new Vector3(99f, 99f, 99f); return false; }

            Assert.AreEqual(SeatMath.StandSource.OnMesh, SeatMath.PickStand(approach, 0.35f, 2.5f, Near, out var stand));
            Assert.AreEqual(1.05f, stand.x, 1e-5f);
            Assert.AreEqual(SeatMath.StandSource.Nearest, SeatMath.PickStand(approach, 0.35f, 2.5f, Wide, out stand));
            Assert.AreEqual(mesh, stand);
            Assert.AreEqual(SeatMath.StandSource.None, SeatMath.PickStand(approach, 0.35f, 2.5f, Never, out stand));
            Assert.AreEqual(approach, stand, "never the failed sample's garbage");
        }

        // ------------------------------------------------------------------ alignment

        [Test]
        public void Converge_ReachesTheTarget_ForwardsAndBackwards()
        {
            foreach (var (a, b, step) in new[] { (0.3f, 0.7f, 0.017f), (0.6f, 0.2f, -0.013f) })
            {
                float x = 1.7f, last = 0f;
                for (float n = a - step * 5f; a < b ? n < b + 0.05f : n > b - 0.05f; n += step)
                {
                    float w = SeatMath.WindowProgress(n, a, b);
                    if (w <= last) continue;
                    x += 0.004f;   // the clip's own root motion keeps pushing
                    x = Mathf.Lerp(x, -2f, SeatMath.ConvergeFactor(last, w));
                    last = w;
                }
                Assert.AreEqual(1f, last, "window finished");
                Assert.AreEqual(-2f, x, 1e-4f);
            }
        }

        [Test]
        public void ChairWay_FlatDistance_IgnoresHeight()
        {
            Vector3 home = Vector3.zero, outside = new Vector3(0f, 0f, 1f);
            Assert.AreEqual(0.5f, SeatMath.FlatDistanceToSegment(new Vector3(0.5f, 1.6f, 0.5f), home, outside), 1e-5f);
            Assert.AreEqual(1f, SeatMath.FlatDistanceToSegment(new Vector3(0f, 0f, 2f), home, outside), 1e-5f);
            Assert.AreEqual(2f, SeatMath.FlatDistanceToSegment(new Vector3(2f, 0f, 0f), home, home), 1e-5f, "chair at home = a point");
        }

        [Test]
        public void GetOffTiming_ExitsEarlyAndDetectsTransitionOut()
        {
            Assert.That(SeatTiming.DefaultGetOffExitTime, Is.InRange(0.6f, 0.7f));
            Assert.That(SeatTiming.DefaultGetOffBlend, Is.InRange(0.15f, 0.25f));
            Assert.AreEqual(0.4f, SeatTiming.ClampGetOffExitTime(0.1f), 1e-5f);
            Assert.AreEqual(0.95f, SeatTiming.ClampGetOffExitTime(1.2f), 1e-5f);
            Assert.AreEqual(0.05f, SeatTiming.ClampGetOffBlend(0f), 1e-5f);
            Assert.AreEqual(0.5f, SeatTiming.ClampGetOffBlend(1f), 1e-5f);

            var win = SeatTiming.ClampWindowBeforeExit(new Vector2(0.35f, 0.75f), 0.65f);
            Assert.LessOrEqual(win.y, 0.60f + 1e-5f, "MatchTarget ends before getOffExitTime");
            Assert.Less(win.x, win.y);

            const int SitToStandHash = 100, IdleHash = 200;
            Assert.IsFalse(SeatTiming.ReachedOrTransitioningOut(true, false, SitToStandHash, 0, SitToStandHash, 0.50f, 0.65f, true));
            Assert.IsTrue(SeatTiming.ReachedOrTransitioningOut(true, false, SitToStandHash, 0, SitToStandHash, 0.65f, 0.65f, true), "exit time reached");
            Assert.IsTrue(SeatTiming.ReachedOrTransitioningOut(true, true, SitToStandHash, IdleHash, SitToStandHash, 0.62f, 0.65f, true), "animator started blending out");
            Assert.IsTrue(SeatTiming.ReachedOrTransitioningOut(true, false, IdleHash, 0, SitToStandHash, 0.10f, 0.65f, true), "animator already in Idle");
        }
    }
}
