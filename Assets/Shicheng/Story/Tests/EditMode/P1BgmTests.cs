using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P1: slot matching of the Assign BGM Clips menu, the music priorities, and the Ending B pacing (pure logic).</summary>
    public class P1BgmTests
    {
        static readonly string[] Files =
        {
            "Assets/Shicheng/Audio/BGM/MusicMenu-MakenCat.mp3",
            "Assets/Shicheng/Audio/BGM/Sleep.mp3",
            "Assets/Shicheng/Audio/BGM/米塔の小曲 mp3.mp3",
            "Assets/Shicheng/Audio/BGM/米塔の小曲【Lighting Moment】.mp3",
            "Assets/Shicheng/Audio/BGM/稻香-周杰伦.mp3",
            "Assets/Shicheng/Audio/BGM/Carefree.mp3",
        };

        // ---------------------------------------------------------------- slot matching

        [Test]
        public void KeywordMatchesTheFileNameOnly()
        {
            Assert.AreEqual(Files[1], BgmSlots.Pick(Files, "Sleep.mp3"));
            Assert.AreEqual(Files[4], BgmSlots.Pick(Files, "稻香"));
            Assert.IsNull(BgmSlots.Pick(Files, "BGM"), "the folder name is not part of the match");
            Assert.IsNull(BgmSlots.Pick(Files, "Catch You Now"));
            Assert.IsNull(BgmSlots.Pick(null, "Sleep.mp3"));
        }

        [Test]
        public void TwoMitaFilesPreferTheReferencedOneThenLightingMoment()
        {
            var referenced = new System.Collections.Generic.HashSet<string> { Files[2] };
            Assert.AreEqual(Files[2], BgmSlots.Pick(Files, "米塔の小曲", referenced, "Lighting Moment"));
            Assert.AreEqual(Files[3], BgmSlots.Pick(Files, "米塔の小曲", new System.Collections.Generic.HashSet<string>(), "Lighting Moment"));
            Assert.AreEqual(Files[3], BgmSlots.Pick(Files, "米塔の小曲", null, "Lighting Moment"));
        }

        [Test]
        public void FillsOnlyWhatIsMissing()
        {
            Assert.IsTrue(BgmSlots.MayAssign(true, false, false));
            Assert.IsFalse(BgmSlots.MayAssign(false, false, true), "an assigned clip is kept");
            Assert.IsTrue(BgmSlots.MayAssign(false, true, true), "the old placeholder default is replaced");
            Assert.IsFalse(BgmSlots.MayAssign(false, true, false));
        }

        [Test]
        public void EveryCueSlotHasAKeywordAndTheQuietOneIsQuieter()
        {
            foreach (var slot in BgmSlots.Cues)
            {
                Assert.IsFalse(string.IsNullOrEmpty(slot.Cue));
                Assert.IsFalse(string.IsNullOrEmpty(slot.Keyword));
            }
            var investigation = System.Array.Find(BgmSlots.Cues, s => s.Cue == "investigation");
            Assert.AreEqual(0.6f, investigation.VolumeScale, 1e-4f);
        }

        // ---------------------------------------------------------------- priorities

        [Test]
        public void WakeBoxBeatsFarmWorkButNotAStoryCue()
        {
            var m = new MusicArbiter();
            m.Start("farm_work", MusicLayer.Daily, 10, false);
            m.Start("wake_box", MusicLayer.Daily, 20, false);
            Assert.AreEqual("wake_box", m.Best());
            m.Start("graves", MusicLayer.Story, 10, false);
            Assert.AreEqual("graves", m.Best());
            m.End("graves");
            m.End("wake_box");
            Assert.AreEqual("farm_work", m.Best(), "back to the farm work when the music box is over");
        }

        [Test]
        public void EndingBLockBeatsEveryCueAndForgetsThem()
        {
            var m = new MusicArbiter();
            m.Start("ending_a", MusicLayer.Story, 70, false);
            m.Start("wake_box", MusicLayer.Daily, 20, false);
            Assert.IsTrue(m.TryLock("ending_b_song"));
            Assert.IsNull(m.Best(), "nothing from before the lock comes back");
            Assert.IsFalse(m.TryLock("other"), "one lock at a time");
            Assert.IsTrue(m.Unlock("ending_b_song"));
        }

        // ---------------------------------------------------------------- Ending B pacing

        const float Vocal = 1035468f / 44100f;   // 23.48 s: the marked first vocal
        static readonly float[] Seal = { 1f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 1.5f };

        [Test]
        public void SealSecondsIsTheEndOfTheLastSound()
        {
            Assert.AreEqual(2.58f, EndingBPacing.SealSeconds(Seal, 0.18f), 1e-3f);
            Assert.AreEqual(0f, EndingBPacing.SealSeconds(null, 0.18f));
        }

        [Test]
        public void EarlyCutIsLeftAlone()
        {
            var p = EndingBPacing.Decide(10f, Vocal, Seal, 1f, 4f);
            Assert.IsFalse(p.Compressed);
            Assert.AreEqual(0.18f, p.Gap, 1e-4f);
            Assert.AreEqual(1f, p.Hold);
            Assert.AreEqual(4f, p.Black);
            Assert.AreEqual(13.58f, p.BlackoutAt, 1e-3f);
            Assert.AreEqual(0f, p.Overshoot);
        }

        [Test]
        public void LateCutShrinksGapFirstThenHoldThenBlack()
        {
            var gapOnly = EndingBPacing.Decide(19.3f, Vocal, Seal, 1f, 4f);   // 19.3 + 2.58 + 1 = 22.88 > 22.48; with the small gap 22.04
            Assert.IsTrue(gapOnly.GapCompressed);
            Assert.IsFalse(gapOnly.HoldCompressed);
            Assert.AreEqual(0f, gapOnly.Overshoot);

            var gapAndHold = EndingBPacing.Decide(20f, Vocal, Seal, 1f, 4f);   // gap alone: 22.74 > 22.48; hold 0.5: 22.24
            Assert.IsTrue(gapAndHold.GapCompressed && gapAndHold.HoldCompressed);
            Assert.IsFalse(gapAndHold.BlackCompressed);
            Assert.AreEqual(0f, gapAndHold.Overshoot);

            var all = EndingBPacing.Decide(25f, Vocal, Seal, 1f, 4f);
            Assert.IsTrue(all.GapCompressed && all.HoldCompressed && all.BlackCompressed);
            Assert.AreEqual(1f, all.Black);
            Assert.AreEqual(25f + 1.74f + 0.5f - (Vocal - 1f), all.Overshoot, 1e-3f, "what is left is reported, nothing else is cut");
        }

        [Test]
        public void NoSongOrNoVocalMarkKeepsTheOldWaits()
        {
            var p = EndingBPacing.Decide(0f, 0f, Seal, 1f, 4f);
            Assert.IsFalse(p.Compressed);
            Assert.AreEqual(0.18f, p.Gap, 1e-4f);
            Assert.AreEqual(1f, p.Hold);
            Assert.AreEqual(0f, p.Overshoot);
            Assert.IsFalse(EndingBPacing.Decide(0f, 0f, null, 1f, 4f).Compressed);   // no seal speaker either
        }

        [Test]
        public void HoldBelowTheMinimumIsNeverRaised()
        {
            var p = EndingBPacing.Decide(30f, Vocal, Seal, 0.2f, 4f);
            Assert.AreEqual(0.2f, p.Hold, 1e-4f);
            Assert.IsFalse(p.HoldCompressed);
        }

        [Test]
        public void DustPlanFollowsTheTimeLeftBeforeTheVocal()
        {
            var early = EndingBPacing.DustPlan(20f, 4f);   // plenty of time: dust after the black part, long slow fade-in
            Assert.AreEqual(4f, early.From, 1e-4f);
            Assert.AreEqual(11.2f, early.Seconds, 1e-3f);
            var late = EndingBPacing.DustPlan(2f, 4f);     // the cut was late: dust at once, shortest fade-in
            Assert.AreEqual(0f, late.From, 1e-4f);
            Assert.AreEqual(2.5f, late.Seconds, 1e-4f);
            var old = EndingBPacing.DustPlan(Vocal, 4f);   // the old timing (song started with the rig)
            Assert.AreEqual(4f, old.From, 1e-4f);
            Assert.AreEqual(12f, old.Seconds, 1e-4f);
        }
    }
}
