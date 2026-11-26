using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>V1.0 BGM: slot matching against the real folder, indoor / outdoor settling, voice ducking, delayed cue start, alarm envelope (pure logic).</summary>
    public class V1MusicTests
    {
        const string Folder = "Assets/Shicheng/Audio/BGM";

        static string[] RealFiles()
        {
            if (!Directory.Exists(Folder)) Assert.Ignore("run from the project root");
            return Directory.GetFiles(Folder).Where(f => f.EndsWith(".mp3") || f.EndsWith(".ogg") || f.EndsWith(".wav"))
                .Select(f => f.Replace('\\', '/')).ToArray();
        }

        // ---------------------------------------------------------------- slots against the real files

        [Test]
        public void EveryCueSlotAndFieldFindsExactlyOneRealFile()
        {
            var files = RealFiles();
            foreach (var slot in BgmSlots.Cues)
            {
                var m = BgmSlots.Resolve(files, slot.Keyword);
                if (slot.Cue == "ending_a") { Assert.AreEqual(2, m.Candidates.Count, "two versions of the song: ambiguous unless one is already bound"); continue; }
                Assert.AreEqual(BgmSlots.MatchKind.Single, m.Kind, $"{slot.Cue} '{slot.Keyword}': {string.Join(" | ", m.Candidates)}");
            }
            foreach (string keyword in new[] { BgmSlots.DefaultDay, BgmSlots.Night, BgmSlots.Menu, BgmSlots.FarmWorkAlt, BgmSlots.Gramophone, BgmSlots.EndingB })
                Assert.AreEqual(BgmSlots.MatchKind.Single, BgmSlots.Resolve(files, keyword).Kind, keyword);
        }

        [Test]
        public void TheTwoStarsongFilesAreNeverMixedUp()
        {
            var files = RealFiles();
            var graves = BgmSlots.Resolve(files, BgmSlots.Cues.First(s => s.Cue == "graves").Keyword);
            var fireside = BgmSlots.Resolve(files, BgmSlots.Cues.First(s => s.Cue == "fireside").Keyword);
            StringAssert.Contains("feat.Eda", graves.Path);
            StringAssert.Contains("I Know That", fireside.Path);
            Assert.AreNotEqual(graves.Path, fireside.Path);
        }

        [Test]
        public void CatchMeNowIsNotTheGramophoneSong()
        {
            var files = new[] { "x/Jessica EP -_Catch You Now_ _ Reverse_ 1999.mp3" };
            Assert.AreEqual(files[0], BgmSlots.Resolve(files, BgmSlots.Gramophone).Path);
            Assert.AreEqual(BgmSlots.MatchKind.None, BgmSlots.Resolve(new[] { "x/Catch Me Now.mp3" }, BgmSlots.Gramophone).Kind, "a look-alike is never bound");
        }

        [Test]
        public void EncodedSpaceInAFileNameIsReadAsASpace()
        {
            var files = new[] { "Assets/Shicheng/Audio/BGM/Chase%20Pulse.mp3", "Assets/Shicheng/Audio/BGM/Darkest%20Child.mp3" };
            Assert.AreEqual(files[0], BgmSlots.Resolve(files, "Chase Pulse").Path);
            Assert.AreEqual("Chase Pulse.mp3", BgmSlots.FileName(files[0]));
        }

        [Test]
        public void SeveralVersionsAreAmbiguousUnlessOneIsAlreadyBound()
        {
            var files = new[] { "a/Song.mp3", "a/Song [Lighting Moment].mp3" };
            Assert.AreEqual(BgmSlots.MatchKind.Ambiguous, BgmSlots.Resolve(files, "Song").Kind);
            Assert.IsNull(BgmSlots.Resolve(files, "Song").Path);
            var bound = BgmSlots.Resolve(files, "Song", new System.Collections.Generic.HashSet<string> { files[1] });
            Assert.AreEqual(BgmSlots.MatchKind.Referenced, bound.Kind);
            Assert.AreEqual(files[1], bound.Path);
        }

        [Test]
        public void ADifferentClipIsAConflictUntilOverwriteIsChosen()
        {
            Assert.AreEqual(BgmSlots.SlotAction.Fill, BgmSlots.Decide(true, false, false));
            Assert.AreEqual(BgmSlots.SlotAction.Same, BgmSlots.Decide(false, true, true));
            Assert.AreEqual(BgmSlots.SlotAction.KeepConflict, BgmSlots.Decide(false, false, false));
            Assert.AreEqual(BgmSlots.SlotAction.Overwrite, BgmSlots.Decide(false, false, true));
        }

        [Test]
        public void EveryCueSlotHasADefaultCueAndTheTableIsConsistent()
        {
            var defaults = BgmCueTable.Defaults;
            Assert.AreEqual(defaults.Length, defaults.Select(d => d.Name).Distinct().Count(), "cue names are unique");
            foreach (var slot in BgmSlots.Cues)
                Assert.IsTrue(defaults.Any(d => d.Name == slot.Cue), "no default cue '" + slot.Cue + "'");

            var chase1 = defaults.First(d => d.Name == "chase1");
            Assert.Greater(chase1.Delay, 0f, "the alarm is heard alone first");
            Assert.Greater(chase1.Priority, defaults.First(d => d.Name == "chase").Priority);
            Assert.Less(chase1.Priority, defaults.First(d => d.Name == "basement").Priority, "the old-door plea beats the chase music");

            var explore = defaults.First(d => d.Name == "basement_explore");
            var finale = defaults.First(d => d.Name == "finale");
            Assert.Less(explore.Priority, finale.Priority);
            Assert.AreEqual("story:finale_enter", explore.Start);
            Assert.AreEqual("finale:deep", finale.Start);
            Assert.IsFalse(finale.End.Contains("finale:give_up"), "a give-up restarts the round, the escape music goes on");
            StringAssert.Contains("finale:deep", explore.End);
        }

        // ---------------------------------------------------------------- Chase 1 / Finale priority walk

        [Test]
        public void Chase1MusicSurvivesTheEndOfTheTeaChaseAndYieldsToTheOldDoor()
        {
            var m = new MusicArbiter();
            m.Start("chase", MusicLayer.Story, 40, false);
            m.Start("chase1", MusicLayer.Story, 45, false);
            Assert.AreEqual("chase1", m.Best());
            m.End("chase");
            Assert.AreEqual("chase1", m.Best(), "chase:end of the tea chase does not end Chase 1");
            m.Start("basement", MusicLayer.Story, 50, false);
            m.End("chase1");   // alarm:loop_off at the same moment
            Assert.AreEqual("basement", m.Best());
        }

        [Test]
        public void FinaleGoesFromTheFirstStepsToTheEscapeAndStays()
        {
            var m = new MusicArbiter();
            m.Start("basement_explore", MusicLayer.Story, 55, false);
            m.Start("finale", MusicLayer.Story, 60, false);
            m.End("basement_explore");
            Assert.AreEqual("finale", m.Best());
            m.Start("finale", MusicLayer.Story, 60, false);   // finale:deep again after a restart
            Assert.AreEqual("finale", m.Best());
        }

        // ---------------------------------------------------------------- indoors / outdoors

        [Test]
        public void DailyChoiceNightBeatsPlaceAndNoHouseZoneMeansIndoors()
        {
            Assert.AreEqual(DailyKind.Night, DailyMusic.Choose(true, true, false));
            Assert.AreEqual(DailyKind.Outdoor, DailyMusic.Choose(false, true, false));
            Assert.AreEqual(DailyKind.Indoor, DailyMusic.Choose(false, true, true));
            Assert.AreEqual(DailyKind.Indoor, DailyMusic.Choose(false, false, false), "no confirmed house zone: the old single daytime song");
        }

        [Test]
        public void ADoorwayCrossedBackAndForthNeverSwitchesTheSong()
        {
            var s = new SettleValue();
            Assert.AreEqual(0, s.Step(0, 0f, 0.8f), "the first wish is accepted at once");
            // out, in, out, in ... every 0.3 s for 3 seconds
            float t = 0f;
            for (int i = 0; i < 10; i++)
            {
                t += 0.3f;
                Assert.AreEqual(0, s.Step(i % 2 == 0 ? 1 : 0, t, 0.8f), "flapping at " + t);
            }
        }

        [Test]
        public void AWishThatHoldsIsAcceptedAfterTheDelay()
        {
            var s = new SettleValue();
            s.Step(0, 0f, 0.8f);
            Assert.AreEqual(0, s.Step(1, 1f, 0.8f));
            Assert.AreEqual(0, s.Step(1, 1.7f, 0.8f));
            Assert.AreEqual(1, s.Step(1, 1.85f, 0.8f));
            Assert.AreEqual(1, s.Step(1, 5f, 0.8f), "stays");
        }

        // ---------------------------------------------------------------- ducking

        [Test]
        public void FiveDbIsAboutAHalfAndTheGainStaysInRange()
        {
            Assert.AreEqual(0.562f, DuckMath.DbToGain(5f), 0.001f);
            Assert.AreEqual(1f, DuckMath.DbToGain(0f), 1e-6f);
            Assert.AreEqual(1f, DuckMath.DbToGain(-3f), 1e-6f, "never louder");
        }

        [Test]
        public void DuckAttackIsQuickAndReleaseIsSlowerAndNeverOvershoots()
        {
            float min = DuckMath.DbToGain(5f);
            float g = 1f;
            float t = 0f;
            while (g > min + 1e-4f && t < 2f) { g = DuckMath.Step(g, true, min, 0.01f, 0.18f, 0.5f); t += 0.01f; }
            Assert.AreEqual(0.18f, t, 0.03f, "attack time");
            Assert.GreaterOrEqual(g, min - 1e-5f);
            t = 0f;
            while (g < 1f - 1e-4f && t < 3f) { g = DuckMath.Step(g, false, min, 0.01f, 0.18f, 0.5f); t += 0.01f; }
            Assert.AreEqual(0.5f, t, 0.03f, "release time");
            Assert.LessOrEqual(g, 1f);
        }

        [Test]
        public void TwoSpeakersKeepTheMusicDownUntilBothEnded()
        {
            var d = new VoiceDuck();
            d.Begin(1, 0f, 4f);
            d.Begin(2, 1f, 2f);
            Assert.IsTrue(d.Active(2f, 0.4f));
            d.End(2, 3f);
            Assert.IsTrue(d.Active(3.2f, 0.4f), "speaker 1 still talks");
            d.End(1, 3.5f);
            Assert.IsTrue(d.Active(3.8f, 0.4f), "tail");
            Assert.IsFalse(d.Active(4.0f, 0.4f), "released after the tail");
            Assert.AreEqual(0, d.Count, "expired entries are dropped");
        }

        [Test]
        public void TwoLinesInARowNeverReleaseInBetween()
        {
            var d = new VoiceDuck();
            d.Begin(1, 0f, 2f);
            d.End(1, 2.2f);               // line 1 over (after its tail wait)
            Assert.IsTrue(d.Active(2.4f, 0.4f));
            d.Begin(1, 2.5f, 3f);         // line 2, 0.3 s later, same speaker
            Assert.IsTrue(d.Active(2.6f, 0.4f));
            Assert.IsTrue(d.Active(4.9f, 0.4f));
        }

        [Test]
        public void AnInterruptedLineThatNeverEndsStillReleasesByItself()
        {
            var d = new VoiceDuck();
            d.Begin(7, 10f, 2f);          // clip 2 s, nobody calls End (speaker destroyed)
            Assert.IsTrue(d.Active(14f, 0.4f));
            Assert.IsFalse(d.Active(10f + 2f + VoiceDuck.FailSafe + 0.5f, 0.4f));
        }

        [Test]
        public void ClearingForgetsEverySpeaker()
        {
            var d = new VoiceDuck();
            d.Begin(1, 0f, 10f);
            d.Clear();
            Assert.IsFalse(d.Active(1f, 0.4f));
        }

        // ---------------------------------------------------------------- delayed start / alarm

        [Test]
        public void ADelayedStartWaitsAndTheEndSignalCancelsIt()
        {
            var s = new DelayedStarts();
            var cue = new object();
            s.Schedule(cue, 5f);
            s.Schedule(cue, 9f);          // a second signal keeps the earlier moment
            Assert.IsNull(s.TakeDue(4.9f));
            var due = s.TakeDue(5f);
            Assert.AreEqual(1, due.Count);
            Assert.AreSame(cue, due[0]);
            Assert.IsNull(s.TakeDue(6f), "taken once");
            s.Schedule(cue, 7f);
            s.Cancel(cue);
            Assert.IsNull(s.TakeDue(8f));
        }

        [Test]
        public void TheAlarmIsHeardAloneThenFadesToSilence()
        {
            Assert.AreEqual(1f, AlarmEnvelope.Level(0f, 1.2f, 4.5f, 0f), 1e-6f);
            Assert.AreEqual(1f, AlarmEnvelope.Level(1.2f, 1.2f, 4.5f, 0f), 1e-6f);
            Assert.AreEqual(0.5f, AlarmEnvelope.Level(1.2f + 2.25f, 1.2f, 4.5f, 0f), 1e-4f);
            Assert.AreEqual(0f, AlarmEnvelope.Level(1.2f + 4.5f, 1.2f, 4.5f, 0f), 1e-6f);
            Assert.AreEqual(0f, AlarmEnvelope.Level(60f, 1.2f, 4.5f, 0f), 1e-6f, "stays silent");
            Assert.AreEqual(0.2f, AlarmEnvelope.Level(60f, 1.2f, 4.5f, 0.2f), 1e-6f, "or settles at the tail level");
        }

        [Test]
        public void TheChaseMusicStartsInsideTheAlarmFadeNotAfterIt()
        {
            var chase1 = BgmCueTable.Defaults.First(d => d.Name == "chase1");
            Assert.GreaterOrEqual(chase1.Delay, 0.5f);
            Assert.LessOrEqual(chase1.Delay, 1.5f);
            // default alarm: solo 1.2 s, fade 4.5 s: the music cue (1.2 s delay) comes in exactly when the alarm starts to drop
            Assert.AreEqual(chase1.Delay, 1.2f, 1e-4f);
        }
    }
}
