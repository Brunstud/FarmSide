using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// R2 music (pure logic): A outdoor song per day, C the Day 2 fireside soundscape (one music source), F zone music on any day.
    /// </summary>
    public class R2MusicTests
    {
        // ------------------------------------------------------------------ A: outdoor song per day

        [Test]
        public void OutdoorTableMatchesTheExactDayOnly()
        {
            var rows = new List<int> { 1, 2 };
            Assert.AreEqual(0, OutdoorDayTable.RowFor(rows, 1));
            Assert.AreEqual(1, OutdoorDayTable.RowFor(rows, 2));
            Assert.AreEqual(-1, OutdoorDayTable.RowFor(rows, 3), "Day 3+ uses the old default outdoor song");
            Assert.AreEqual(-1, OutdoorDayTable.RowFor(rows, 7));
            Assert.AreEqual(-1, OutdoorDayTable.RowFor(null, 1));
        }

        [Test]
        public void StickyDayListParsesAlternatives()
        {
            Assert.IsTrue(OutdoorDayTable.DayListed("2", 2));
            Assert.IsTrue(OutdoorDayTable.DayListed("2|3", 3));
            Assert.IsTrue(OutdoorDayTable.DayListed(" 2 , 3", 3));
            Assert.IsFalse(OutdoorDayTable.DayListed("2", 1));
            Assert.IsFalse(OutdoorDayTable.DayListed("", 2));
            Assert.IsFalse(OutdoorDayTable.DayListed("x|", 2));
        }

        [Test]
        public void Day2OutdoorSongStaysIndoorsUntilNightAndResetsNextDay()
        {
            var latch = new OutdoorLatch();
            Assert.AreEqual(DailyKind.Indoor, latch.Apply(DailyKind.Indoor, 2, true), "never outside yet: indoor song");
            Assert.AreEqual(DailyKind.Outdoor, latch.Apply(DailyKind.Outdoor, 2, true));
            Assert.AreEqual(DailyKind.Outdoor, latch.Apply(DailyKind.Indoor, 2, true), "back in the house: the outdoor song goes on");
            Assert.AreEqual(DailyKind.Night, latch.Apply(DailyKind.Night, 2, true), "the night song takes over");
            Assert.AreEqual(DailyKind.Indoor, latch.Apply(DailyKind.Indoor, 2, true), "and the latch is gone");
            latch.Apply(DailyKind.Outdoor, 2, true);
            Assert.AreEqual(DailyKind.Indoor, latch.Apply(DailyKind.Indoor, 3, true), "a new day starts clean");
        }

        [Test]
        public void ANonStickyDayIsNotLatched()
        {
            var latch = new OutdoorLatch();
            Assert.AreEqual(DailyKind.Outdoor, latch.Apply(DailyKind.Outdoor, 3, false));
            Assert.AreEqual(DailyKind.Indoor, latch.Apply(DailyKind.Indoor, 3, false));
        }

        // ------------------------------------------------------------------ C: one music during the fireside talk

        [Test]
        public void RoomSourcesAreFoundByPathAndTheRadioWins()
        {
            string fire = AmbienceRules.DefaultFireTokens, candle = AmbienceRules.DefaultCandleTokens, radio = AmbienceRules.DefaultRadioTokens;
            Assert.AreEqual(AmbienceKind.Fire, AmbienceRules.Classify("LivingRoom/Fireplace/Fire/FireLoop", fire, candle, radio));
            Assert.AreEqual(AmbienceKind.Fire, AmbienceRules.Classify("LivingRoom/Fireplace/Fire/EmberLoop", fire, candle, radio));
            Assert.AreEqual(AmbienceKind.Candle, AmbienceRules.Classify("LivingRoom/Candle_A/Wick/FlameLoop", fire, candle, radio));
            Assert.AreEqual(AmbienceKind.Candle, AmbienceRules.Classify("LivingRoom/candle_b/flameloop", fire, candle, radio), "case-insensitive");
            Assert.AreEqual(AmbienceKind.Radio, AmbienceRules.Classify("LivingRoom/Radio/Radio", fire, candle, radio));
            Assert.AreEqual(AmbienceKind.None, AmbienceRules.Classify("Kitchen/Stove/PourLoop", fire, candle, radio));
            Assert.AreEqual(AmbienceKind.None, AmbienceRules.Classify("", fire, candle, radio));
            Assert.AreEqual(AmbienceKind.None, AmbienceRules.Classify("LivingRoom/Radio", "", "", ""), "empty tokens match nothing");
        }

        [Test]
        public void FireVolumeIsQuarteredAndTheOriginalComesBackExactly()
        {
            var v = new DuckedVolume();
            Assert.AreEqual(0.8f, v.Step(0.8f, 1f), 1e-5f);
            float written = v.Step(0.8f, AmbienceRules.TalkMultiplier);
            Assert.AreEqual(0.2f, written, 1e-5f);
            // nobody rewrote it: our own value must not be taken as the new original (no decay frame after frame)
            for (int i = 0; i < 50; i++) written = v.Step(written, AmbienceRules.TalkMultiplier);
            Assert.AreEqual(0.2f, written, 1e-5f);
            Assert.AreEqual(0.8f, v.Natural, 1e-5f);
            Assert.AreEqual(0.8f, v.Step(written, 1f), 1e-5f, "restored");
        }

        [Test]
        public void ALoopThatRewritesItsVolumeEveryFrameIsStillQuartered()
        {
            var v = new DuckedVolume();
            v.Step(0.4f, 1f);
            // Yunfan's FeedbackPlayer fades the loop in: volume = 0.8 * level, a new value every frame
            for (float level = 0.5f; level <= 1f; level += 0.1f)
            {
                float natural = 0.8f * level;
                Assert.AreEqual(natural * 0.25f, v.Step(natural, 0.25f), 1e-4f);
            }
        }

        [Test]
        public void TheRadioIsMutedInTheTalkAndAnAlreadyRunningOneStaysMutedAfterwards()
        {
            var gate = new RadioGate();
            gate.TalkStart(true);                       // on since the chores
            Assert.IsFalse(gate.Audible(true));
            gate.TalkEnd(true);
            Assert.IsFalse(gate.Audible(true), "the old radio stays muted after the talk (the investigation music is the only one)");
            gate.Update(false);                         // the player switches it off ...
            gate.Update(true);                          // ... and on again by themselves
            Assert.IsTrue(gate.Audible(true), "their own switch-on is heard");
        }

        [Test]
        public void ARadioThatWasOffAtTheTalkEndIsFreeAndOneSwitchedOnInTheTalkIsHeardAfterwards()
        {
            var gate = new RadioGate();
            gate.TalkStart(false);
            gate.TalkEnd(false);
            Assert.IsFalse(gate.Muted);
            Assert.IsTrue(gate.Audible(true));

            gate.TalkStart(false);
            gate.Update(true);                          // switched on during the talk: muted ...
            Assert.IsFalse(gate.Audible(true));
            gate.TalkEnd(true);                         // ... and heard from the talk end
            Assert.IsTrue(gate.Audible(true));
        }

        [Test]
        public void AtMostOneMusicSourceSoundsAtAnyTime()
        {
            var gate = new RadioGate();
            // chores: the radio is on, the night song is covered by it
            bool radioPlaying = true;
            Assert.AreEqual(1, AmbienceRules.AudibleMusicSources(true, 0f, gate.Audible(radioPlaying)), "radio only (BGM faded out)");
            // the talk: the radio is muted, the fireside cue is the only music
            gate.TalkStart(radioPlaying);
            Assert.AreEqual(1, AmbienceRules.AudibleMusicSources(true, 1f, gate.Audible(radioPlaying)));
            // after the talk: the old radio stays muted, the investigation song plays
            gate.TalkEnd(radioPlaying);
            Assert.AreEqual(1, AmbienceRules.AudibleMusicSources(true, 1f, gate.Audible(radioPlaying)));
            // the player switches the radio off and on: radio only
            gate.Update(false);
            gate.Update(true);
            Assert.AreEqual(1, AmbienceRules.AudibleMusicSources(true, 0f, gate.Audible(true)));
            // off again: BGM back
            Assert.AreEqual(1, AmbienceRules.AudibleMusicSources(true, 1f, gate.Audible(false)));
        }

        [Test]
        public void TheFiresideTalkHasOneBgmEvenWithTheNightSongOnTheClock()
        {
            // the arbiter picks ONE cue: the fireside cue (Story layer) beats the daily night music, which is no cue at all
            var arbiter = new MusicArbiter();
            var fireside = new object();
            arbiter.Start(fireside, MusicLayer.Story, 10, false);
            Assert.AreSame(fireside, arbiter.Best());
            arbiter.End(fireside);
            Assert.IsNull(arbiter.Best(), "after the talk the daily music (or the investigation cue) takes over, never both");
        }

        // ------------------------------------------------------------------ F: zone music on any day

        [Test]
        public void EnteringTheBasementStartsItsCueOnEveryDay()
        {
            for (int day = 1; day <= 7; day++)
            {
                Assert.IsTrue(ZoneBgm.TryFind("enter:basement", day, out var spec), "day " + day);
                Assert.AreEqual(ZoneBgm.BasementCue, spec.CueName);
                Assert.IsTrue(SignalPattern.Match(ZoneBgm.StartSignal(spec), "enter:basement"));
                Assert.IsTrue(SignalPattern.Match(ZoneBgm.EndSignal(spec), "exit:basement"));
            }
            Assert.IsFalse(ZoneBgm.TryFind("enter:bedroom", 3, out _));
        }

        [Test]
        public void BasementMusicPlaysUnderTheChaseAndComesBackWhenTheChaseEnds()
        {
            var arbiter = new MusicArbiter();
            var basement = new object(); var chase = new object(); var tea = new object();
            var spec = ZoneBgm.Specs.First(s => s.CueName == ZoneBgm.BasementCue);
            arbiter.Start(tea, MusicLayer.Story, 30, false);
            arbiter.Start(basement, MusicLayer.Story, spec.Priority, false);
            Assert.AreSame(basement, arbiter.Best(), "above the dangerous tea");
            arbiter.Start(chase, MusicLayer.Story, 40, false);
            Assert.AreSame(chase, arbiter.Best(), "below the chase");
            arbiter.End(chase);
            Assert.AreSame(basement, arbiter.Best(), "back to the basement song");
            arbiter.End(basement);
            Assert.AreSame(tea, arbiter.Best(), "leaving restores the old priorities");
        }

        [Test]
        public void ZoneCuesSitBetweenTheExistingPriorities()
        {
            var defaults = BgmCueTable.Defaults.ToDictionary(c => c.Name, c => c.Priority);
            var basement = ZoneBgm.Specs.First(s => s.CueName == ZoneBgm.BasementCue);
            var study = ZoneBgm.Specs.First(s => s.CueName == ZoneBgm.StudyCue);
            Assert.Greater(basement.Priority, defaults["tea_danger"]);
            Assert.Less(basement.Priority, defaults["chase"]);
            Assert.Less(basement.Priority, defaults["chase1"]);
            Assert.Greater(study.Priority, defaults["investigation"]);
            Assert.Less(study.Priority, defaults["gramophone"]);
            foreach (var s in ZoneBgm.Specs) Assert.IsTrue(defaults.ContainsKey(s.SourceCue), "the clip comes from the existing cue " + s.SourceCue);
        }

        [Test]
        public void TheStudySongStaysOutWhileTheGramophonePlays()
        {
            Assert.IsTrue(ZoneBgm.IsSuppressed(ZoneBgm.StudyCue, true));
            Assert.IsFalse(ZoneBgm.IsSuppressed(ZoneBgm.StudyCue, false));
            Assert.IsFalse(ZoneBgm.IsSuppressed(ZoneBgm.BasementCue, true), "the basement never yields");
            var study = ZoneBgm.Specs.First(s => s.CueName == ZoneBgm.StudyCue);
            Assert.IsTrue(SignalPattern.Match(ZoneBgm.EndSignal(study), "study_gramophone:play"), "the gramophone ends a waiting start");
            Assert.IsTrue(SignalPattern.Match(ZoneBgm.EndSignal(study), "exit:study"));
        }
    }
}
