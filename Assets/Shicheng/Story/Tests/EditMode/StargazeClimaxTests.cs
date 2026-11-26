using System.Collections.Generic;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>U-D: the Day 1 stargazing climax curve driven by a sequence of song timeSamples (pure logic of Core/StargazeClimax.cs).</summary>
    public class StargazeClimaxTests
    {
        const int Hz = 44100;

        [Test]
        public void RisesMonotonicallyFlashesOnceOnTheClimaxFrameThenSettlesAndKeepsItsRulesInTheFallback()
        {
            var s = new StargazeClimaxSettings { riseStartSample = 20 * Hz, climaxSample = 80 * Hz };
            var t = new StargazeClimaxTimeline(s);
            t.Begin();

            var boosts = new List<float>();
            int flashes = 0;
            float flashFrameBoost = 0f, afterFlash = 0f;
            // 60 fps from sample 0 to 110 s of the song
            for (int frame = 0; frame <= 110 * 60; frame++)
            {
                int sample = (int)((long)frame * Hz / 60);
                var f = t.Tick(1f / 60f, new StargazeSongFrame { Playing = true, TimeSamples = sample, Frequency = Hz });
                boosts.Add(f.Boost);
                if (f.FlashStarted) { flashes++; flashFrameBoost = f.Boost; }
                if (frame == 80 * 60 + 60) afterFlash = f.Boost;   // one second after the climax: the 0.4 s flash is over
                Assert.LessOrEqual(f.Boost, s.maxBoost + 1e-4f, "never beyond the HDR cap");
                if (frame == 10 * 60) Assert.AreEqual(1f, f.Boost, 1e-4f, "before the rise starts: the normal sky");
            }
            Assert.AreEqual(StargazeClimaxMode.Song, t.Mode);
            Assert.AreEqual(1, flashes, "one flash per stargazing");
            Assert.AreEqual(s.flashBoost, flashFrameBoost, 1e-3f, "the climax frame jumps straight to flashBoost");
            Assert.AreEqual(s.peakBoost, afterFlash, 0.01f, "after flashSeconds it is back at peakBoost");

            // the rise [20 s, 80 s) never goes down and reaches the peak
            for (int frame = 20 * 60 + 1; frame < 80 * 60; frame++)
                Assert.GreaterOrEqual(boosts[frame], boosts[frame - 1] - 1e-6f, "rise, frame " + frame);
            Assert.AreEqual(s.peakBoost, boosts[80 * 60 - 1], 0.02f);
            // after the flash: slowly down toward settleBoost, never below it, never a second flash
            for (int frame = 80 * 60 + 60; frame < boosts.Count; frame++)
            {
                Assert.LessOrEqual(boosts[frame], s.peakBoost + 1e-4f);
                Assert.GreaterOrEqual(boosts[frame], s.settleBoost - 1e-4f);
            }

            // ripple: a star near the horizon lags the zenith star, so during the rise it is dimmer; the delay is 0 overhead, rippleSeconds at the horizon
            Assert.AreEqual(0f, StargazeClimaxCurve.RippleDelay(3f, 1f), 1e-4f);
            Assert.AreEqual(3f, StargazeClimaxCurve.RippleDelay(3f, 0f), 1e-4f);
            Assert.AreEqual(0f, StargazeClimaxCurve.RippleDelay(0f, 0f), "0 switches the ripple off");
            Assert.Less(t.Eval(3f), s.peakBoost + 0.01f);
            Assert.AreEqual(5f, s.peakBoost, "default: 1x climbs to 5x");
            Assert.AreEqual(0f, StargazeClimaxCurve.Energy(s, 1f), 1e-4f);
            Assert.AreEqual(1f, StargazeClimaxCurve.Energy(s, s.peakBoost), 1e-4f);
            Assert.Greater(StargazeClimaxCurve.Energy(s, s.flashBoost), 1f, "the flash goes a little past the peak");
            // the rise builds up: slow at first, steep at the top (the same climb, the second half carries most of it)
            Assert.Less(boosts[50 * 60] - 1f, (s.peakBoost - 1f) * 0.5f, "half way through the rise it is well below half way up");

            // quiet window: lines are held from 8 s before to 8 s after the climax (song time), nowhere else
            var q = new StargazeClimaxTimeline(s);
            q.Begin();
            bool before = true, inside = false, after = false;
            for (int sec = 0; sec <= 100; sec++)
            {
                q.Tick(1f, new StargazeSongFrame { Playing = true, TimeSamples = sec * Hz, Frequency = Hz });
                bool expected = sec >= 72 && sec < 88;
                if (q.Quiet != expected) { before = false; }
                if (q.Quiet) inside = true;
                if (sec > 88 && q.Quiet) after = true;
            }
            Assert.IsTrue(before && inside && !after, "the dialogue gate follows the song time window");

            // fallback: no marks (or no song): a slow time-based rise to the peak over fallbackRiseSeconds, no flash, one warning
            var none = new StargazeClimaxSettings();
            var fb = new StargazeClimaxTimeline(none);
            fb.Begin();
            float last = 0f, top = 0f;
            int fbFlashes = 0;
            string warning = null;
            for (int sec = 0; sec <= 90; sec++)
            {
                var f = fb.Tick(1f, default);
                if (f.FlashStarted) fbFlashes++;
                warning = warning ?? fb.TakeWarning();
                Assert.GreaterOrEqual(f.Boost, last - 1e-6f);
                last = f.Boost;
                top = f.Boost;
                if (sec == 30) Assert.Less(f.Boost, none.peakBoost - 0.1f, "half way at 30 s");
            }
            Assert.AreEqual(StargazeClimaxMode.Fallback, fb.Mode);
            Assert.AreEqual(0, fbFlashes);
            Assert.AreEqual(none.peakBoost, top, 0.01f);
            Assert.IsNotNull(warning, "the fallback says why, once");
            Assert.IsNull(fb.TakeWarning());

            // paused game: dt 0 and a song that does not move change nothing (resume continues, no second flash)
            var p = new StargazeClimaxTimeline(s);
            p.Begin();
            p.Tick(1f / 60f, new StargazeSongFrame { Playing = true, TimeSamples = 79 * Hz, Frequency = Hz });
            var atClimax = p.Tick(1f / 60f, new StargazeSongFrame { Playing = true, TimeSamples = 80 * Hz, Frequency = Hz });
            Assert.IsTrue(atClimax.FlashStarted);
            for (int i = 0; i < 100; i++)
                Assert.IsFalse(p.Tick(0f, new StargazeSongFrame { Playing = true, TimeSamples = 80 * Hz, Frequency = Hz }).FlashStarted);
        }
    }
}
