using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>Q1 (Day 1 music hand-over, pure logic): the sustained farm-work song, First Step playing to its natural end, drop on sleep / new day.</summary>
    public class Q1MusicTests
    {
        sealed class Cue { public string Name; }

        static readonly Cue FarmWork = new Cue { Name = "farm_work" };
        static readonly Cue Graves = new Cue { Name = "graves" };

        // ---------------------------------------------------------------- farm-work song

        [Test]
        public void OnlyTheFarmWorkStartSignalSustains_Days2And3KeepTheHysteresis()
        {
            Assert.IsTrue(Day1Music.IsSustainStart("farm_work", "farm_work:start"));
            Assert.IsFalse(Day1Music.IsSustainStart("farm_work", "tilled:plot_1"), "a hoe swing is only the 45 s hold (Day 2 / 3 unchanged)");
            Assert.IsFalse(Day1Music.IsSustainStart("graves", "farm_work:start"));
            var plain = new CueSustain();   // nothing sustained: every end signal / hold expiry still works
            Assert.IsTrue(plain.MayEnd(FarmWork, false));
        }

        [Test]
        public void SustainedSongIgnoresTaskEndAndHoldButStargazeStartReleasesIt()
        {
            var sustain = new CueSustain();
            sustain.Begin(FarmWork);
            Assert.IsTrue(sustain.Holds(FarmWork));
            Assert.IsFalse(sustain.MayEnd(FarmWork, false), "task_done:d1_field / farm_work:end / hold expiry cannot end it");
            Assert.IsTrue(sustain.MayEnd(Graves, false), "other cues are not affected");
            Assert.IsTrue(sustain.MayEnd(FarmWork, true), "the release signal ends it");
            Assert.AreEqual("stargaze:start", Day1Music.SustainReleaseSignal);
        }

        [Test]
        public void HigherCueCoversTheSongAndTheSongComesBack()
        {
            var arbiter = new MusicArbiter();
            var sustain = new CueSustain();
            sustain.Begin(FarmWork);
            arbiter.Start(FarmWork, MusicLayer.Daily, 10, false);
            Assert.AreSame(FarmWork, arbiter.Best());

            arbiter.Start(Graves, MusicLayer.Story, 10, false);
            Assert.AreSame(Graves, arbiter.Best());
            Assert.IsFalse(sustain.ShouldDrop(arbiter.Best(), true), "resume on: kept while covered");

            arbiter.End(Graves);
            Assert.AreSame(FarmWork, arbiter.Best(), "the song is back after the graves cue");
        }

        [Test]
        public void ResumeOffDropsACoveredSong()
        {
            var arbiter = new MusicArbiter();
            var sustain = new CueSustain();
            sustain.Begin(FarmWork);
            arbiter.Start(FarmWork, MusicLayer.Daily, 10, false);
            arbiter.Start(Graves, MusicLayer.Story, 10, false);
            Assert.IsTrue(sustain.ShouldDrop(arbiter.Best(), false));
            Assert.IsFalse(sustain.ShouldDrop(FarmWork, false), "not covered = not dropped");
            Assert.IsFalse(new CueSustain().ShouldDrop(Graves, false), "nothing sustained = nothing to drop");
        }

        // ---------------------------------------------------------------- First Step

        const int Frequency = 44100;
        static readonly int Total = (int)(107.77 * Frequency);

        [Test]
        public void StargazeSongRunsPastStargazeEndAndFinishesOnlyAtItsOwnEnd()
        {
            var play = new ExclusivePlayback();
            play.Begin(Total, Frequency);
            // stargaze:end at song time 107 s, the dialogue and the walk home go on: only the source's own progress counts
            Assert.AreEqual(ExclusiveStep.Playing, play.Tick(true, 107 * Frequency, false, 0.016f));
            Assert.AreEqual(ExclusiveStep.Playing, play.Tick(true, Total - 100, false, 0.016f));
            Assert.AreEqual(ExclusiveStep.Finished, play.Tick(true, Total - 1, false, 0.016f), "natural end");
        }

        [Test]
        public void NoOtherMusicCanStartUnderTheSongAndTheDefaultComesAfterIt()
        {
            var arbiter = new MusicArbiter();
            Assert.IsTrue(arbiter.TryLock(Day1Music.StargazeLockId));
            arbiter.Start(Graves, MusicLayer.Story, 10, false);   // an ordinary cue under the lock is only remembered
            Assert.IsTrue(arbiter.Locked, "the controller does not switch while Locked");
            Assert.IsFalse(arbiter.TryLock("ending_b"), "no second lock");
            Assert.IsTrue(arbiter.Unlock(Day1Music.StargazeLockId));
            arbiter.End(Graves);
            Assert.IsNull(arbiter.Best(), "nothing left: the daily music of NOW (night) fades in");
        }

        [Test]
        public void StoppedFromOutsideReleasesTheLockToo()
        {
            var play = new ExclusivePlayback();
            play.Begin(Total, Frequency);
            play.Tick(true, 5 * Frequency, false, 0.016f);
            ExclusiveStep step = ExclusiveStep.Waiting;
            for (int i = 0; i < 40 && step != ExclusiveStep.Lost; i++) step = play.Tick(false, 0, false, 0.1f);
            Assert.AreEqual(ExclusiveStep.Lost, step);
        }

        // ---------------------------------------------------------------- sleep / new day

        [Test]
        public void SleepAndNewDayDropTheSongAndTheSustainedCue()
        {
            Assert.IsTrue(Day1Music.IsDropSignal(SignalMemory.SignalSleepStart));
            Assert.IsTrue(Day1Music.IsDropSignal(SignalMemory.SignalAwake));
            Assert.IsFalse(Day1Music.IsDropSignal("stargaze:end"), "stargaze:end must not cut the song");
            Assert.IsFalse(Day1Music.IsDropSignal("bgm:stargazing"));

            var arbiter = new MusicArbiter();
            arbiter.TryLock(Day1Music.StargazeLockId);
            Assert.IsFalse(arbiter.Unlock("ending_b_song"), "a foreign lock id is not released");
            Assert.IsTrue(arbiter.Unlock(Day1Music.StargazeLockId));
            Assert.IsFalse(arbiter.Locked);

            var sustain = new CueSustain();
            sustain.Begin(FarmWork);
            sustain.Clear();
            Assert.IsFalse(sustain.Active);
        }

        [Test]
        public void SignalNamesMatchTheCueTableAndTheSleepSystem()
        {
            Assert.AreEqual("sleep:start", SignalMemory.SignalSleepStart);
            Assert.AreEqual("player_awake", SignalMemory.SignalAwake);
            var farm = BgmCueTable.Defaults.First(c => c.Name == Day1Music.FarmWorkCue);
            var star = BgmCueTable.Defaults.First(c => c.Name == Day1Music.StargazeCue);
            StringAssert.Contains(Day1Music.SustainStartSignal, farm.Start);
            Assert.AreEqual(Day1Music.SustainReleaseSignal, star.Start);
        }
    }
}
