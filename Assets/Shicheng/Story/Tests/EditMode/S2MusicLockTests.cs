using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>S2: the pure logic behind StoryBgmController (layers, the exclusive lock, the end of the exclusive song).</summary>
    public class S2MusicLockTests
    {
        const int Rate = 48000, Total = 128 * Rate;
        const float Frame = 1f / 72f;

        static ExclusivePlayback Begin()
        {
            var p = new ExclusivePlayback();
            p.Begin(Total, Rate);
            return p;
        }

        // ---------------------------------------------------------------- V03-B: hold (hysteresis)

        [Test]
        public void HeldCueOnlyRenewsAndEndsAfterQuiet()
        {
            var h = new CueHold();
            var m = new MusicArbiter();
            for (int swing = 0; swing < 5; swing++)
            {
                m.Start("farm_work", MusicLayer.Daily, 10, false);   // every swing is a start signal again
                h.Arm("farm_work", swing * 10f, 45f);
                Assert.AreEqual("farm_work", m.Best());
                Assert.IsNull(h.TakeExpired(swing * 10f + 20f), "still inside the hold");
            }
            Assert.IsNull(h.TakeExpired(40f + 44f));
            var done = h.TakeExpired(40f + 45f);
            Assert.AreEqual(1, done.Count);
            Assert.IsTrue(m.End(done[0]));
            Assert.IsNull(m.Best(), "back to the daily music of now");
            Assert.IsFalse(h.IsHeld("farm_work"));
        }

        [Test]
        public void ZeroHoldIsNotRecordedAndCancelForgets()
        {
            var h = new CueHold();
            h.Arm("a", 0f, 0f);
            Assert.IsFalse(h.IsHeld("a"));
            h.Arm("b", 0f, 5f);
            h.Cancel("b");
            Assert.IsNull(h.TakeExpired(100f));
        }

        // ---------------------------------------------------------------- layers and lock

        [Test]
        public void StoryLayerBeatsDailyWhateverThePriority()
        {
            var m = new MusicArbiter();
            m.Start("chase", MusicLayer.Story, 1, false);
            m.Start("farm_work", MusicLayer.Daily, 99, false);
            Assert.AreEqual("chase", m.Best());
            m.End("chase");
            Assert.AreEqual("farm_work", m.Best());
            m.End("farm_work");
            Assert.IsNull(m.Best(), "nothing on = the daily music");
        }

        [Test]
        public void InsideALayerPriorityThenNewestWins()
        {
            var m = new MusicArbiter();
            m.Start("a", MusicLayer.Story, 10, false);
            m.Start("low", MusicLayer.Story, 5, false);
            Assert.AreEqual("a", m.Best());
            m.Start("b", MusicLayer.Story, 10, false);
            Assert.AreEqual("b", m.Best());
        }

        [Test]
        public void EndlessCueIsReplacedByTheSameOrAHigherRankOnly()
        {
            var m = new MusicArbiter();
            m.Start("endless", MusicLayer.Story, 10, true);
            m.Start("low", MusicLayer.Daily, 50, false);
            m.End("low");
            Assert.AreEqual("endless", m.Best());
            m.Start("same", MusicLayer.Story, 10, false);
            m.End("same");
            Assert.IsNull(m.Best());
        }

        [Test]
        public void LockIsHeldOnceAndOnlyItsOwnerReleasesIt()
        {
            var m = new MusicArbiter();
            Assert.IsTrue(m.TryLock("ending_b_song"));
            Assert.IsFalse(m.TryLock("ending_b_song"), "never started twice");
            Assert.IsFalse(m.TryLock("other"));
            Assert.IsFalse(m.Unlock("other"));
            Assert.IsTrue(m.Locked);
            Assert.IsTrue(m.Unlock("ending_b_song"));
            Assert.IsFalse(m.Locked);
            Assert.IsFalse(new MusicArbiter().TryLock(""));
        }

        [Test]
        public void CuesUnderTheLockAreQueuedAndOldOnesAreForgotten()
        {
            var m = new MusicArbiter();
            m.Start("before", MusicLayer.Story, 60, false);
            m.TryLock("song");
            m.Start("during", MusicLayer.Daily, 1, false);
            m.Start("over", MusicLayer.Story, 40, false);
            m.End("over");
            Assert.IsTrue(m.Locked, "no cue breaks the lock");
            m.Unlock("song");
            Assert.AreEqual("during", m.Best(), "what is on now, not what played before the song");
        }

        // ---------------------------------------------------------------- the end of the song

        [Test]
        public void FinishesOnlyAtItsOwnEnd()
        {
            var p = Begin();
            for (int s = 0; s < Total - Rate; s += Rate) Assert.AreEqual(ExclusiveStep.Playing, p.Tick(true, s, false, Frame));
            p.Tick(true, Total - 2000, false, Frame);
            Assert.AreEqual(ExclusiveStep.Finished, p.Tick(false, 0, false, Frame), "a source that ended reports 0 samples");
        }

        [Test]
        public void LastSampleCountsAsTheEnd()
        {
            var p = Begin();
            Assert.AreEqual(ExclusiveStep.Finished, p.Tick(true, Total - 1, false, Frame));
        }

        [Test]
        public void ALongFrameInTheMiddleDoesNotEndIt()
        {
            var p = Begin();
            p.Tick(true, 10 * Rate, false, Frame);
            Assert.AreEqual(ExclusiveStep.Resume, p.Tick(false, 10 * Rate, false, 30f));
            Assert.AreEqual(ExclusiveStep.Playing, p.Tick(true, 11 * Rate, false, Frame));
        }

        [Test]
        public void PauseAndFocusLossAreWaitedOutThenResumedOnce()
        {
            var p = Begin();
            p.Tick(true, 40 * Rate, false, Frame);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(ExclusiveStep.Waiting, p.Tick(false, 0, true, 1f));
            Assert.AreEqual(ExclusiveStep.Resume, p.Tick(false, 40 * Rate, false, Frame));
            Assert.AreEqual(ExclusiveStep.Waiting, p.Tick(false, 40 * Rate, false, Frame));
            Assert.AreEqual(ExclusiveStep.Playing, p.Tick(true, 40 * Rate + 700, false, Frame));
            Assert.AreEqual(40 * Rate + 700, p.LastSample);
        }

        [Test]
        public void StoppedFromOutsideReleasesAfterTheGrace()
        {
            var p = Begin();
            p.Tick(true, 40 * Rate, false, Frame);
            var step = ExclusiveStep.Waiting;
            int frames = 0;
            while (step != ExclusiveStep.Lost && frames++ < 1000) step = p.Tick(false, 0, false, Frame);
            Assert.AreEqual(ExclusiveStep.Lost, step);
            Assert.GreaterOrEqual(frames * Frame, ExclusivePlayback.StallGrace * 0.95f);
        }

        // ---------------------------------------------------------------- no usable clip

        [Test]
        public void AClipThatNeverStartsReleasesTheLockInsteadOfHanging()
        {
            var p = Begin();
            var step = ExclusiveStep.Waiting;
            int frames = 0;
            while (step != ExclusiveStep.Lost && frames++ < 10000)
            {
                step = p.Tick(false, 0, false, Frame);
                Assert.AreNotEqual(ExclusiveStep.Finished, step);
            }
            Assert.AreEqual(ExclusiveStep.Lost, step);
            Assert.IsFalse(p.Heard);
        }

        // ---------------------------------------------------------------- B: priority & night override

        [Test]
        public void NightTrackPriorityAndOverride_ClearsOnDaytimeAndStoryCues()
        {
            // Night <-> Daytime transitions never wait for doorway settle delay; only Indoor <-> Outdoor settles.
            Assert.AreEqual(0f, DailyMusic.SettleDelay(DailyKind.Night, DailyKind.Indoor, 0.8f), 1e-5f);
            Assert.AreEqual(0f, DailyMusic.SettleDelay(DailyKind.Night, DailyKind.Outdoor, 0.8f), 1e-5f);
            Assert.AreEqual(0f, DailyMusic.SettleDelay(DailyKind.Indoor, DailyKind.Night, 0.8f), 1e-5f);
            Assert.AreEqual(0.8f, DailyMusic.SettleDelay(DailyKind.Indoor, DailyKind.Outdoor, 0.8f), 1e-5f);

            // Priority hierarchy: Exclusive > Scene/Story cue > Menu > Night > Outdoor > Indoor.
            Assert.AreEqual("exclusive:ending_b_song", MusicPriority.ResolveOwner(true, "ending_b_song", "fireside", true, DailyKind.Night));
            Assert.AreEqual("cue:fireside", MusicPriority.ResolveOwner(false, null, "fireside", false, DailyKind.Night));
            Assert.AreEqual("menu", MusicPriority.ResolveOwner(false, null, null, true, DailyKind.Night));
            Assert.AreEqual("daily:night", MusicPriority.ResolveOwner(false, null, null, false, DailyKind.Night));
            Assert.AreEqual("daily:outdoor", MusicPriority.ResolveOwner(false, null, null, false, DailyKind.Outdoor));
            Assert.AreEqual("daily:indoor", MusicPriority.ResolveOwner(false, null, null, false, DailyKind.Indoor));

            // Night track must be suppressed when exclusive locked, an eligible cue plays, in menu, or when daytime begins.
            Assert.IsFalse(MusicPriority.ShouldSuppressNight(false, false, false, true));
            Assert.IsTrue(MusicPriority.ShouldSuppressNight(true, false, false, true), "exclusive lock overrides night");
            Assert.IsTrue(MusicPriority.ShouldSuppressNight(false, true, false, true), "story/scene cue overrides night");
            Assert.IsTrue(MusicPriority.ShouldSuppressNight(false, false, false, false), "daytime overrides night");

            // Arbiter + Eligible: Story cue beats Daily cue and overrides night; daytime cue blocked at night unless sustained Day 1.
            var m = new MusicArbiter();
            m.Start("sheep_care", MusicLayer.Daily, 10, false);
            Assert.IsNull(m.Best(c => MusicPriority.Eligible((string)c, true, false)), "daytime cue cannot play at night");
            m.Start("fireside", MusicLayer.Story, 10, false);
            Assert.AreEqual("fireside", m.Best(c => MusicPriority.Eligible((string)c, true, false)), "story cue overrides night");
            m.End("fireside");
            Assert.AreEqual("sheep_care", m.Best(c => MusicPriority.Eligible((string)c, false, false)), "daytime cue plays once morning arrives");
        }
    }
}
