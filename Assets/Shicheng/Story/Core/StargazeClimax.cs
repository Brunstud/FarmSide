using System;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// U-D: every number of the Day 1 stargazing climax (stars rise toward the peak of the song, flash on its first beat, settle).
    /// Defaults live here (C#); a StargazeClimaxConfig asset (Resources) only overrides them and holds the two sample marks written by
    /// FarmSide/Tools/Debug/Song Cue Marker. Seconds are never hard-coded: song seconds = sample / clip.frequency at run time.
    /// </summary>
    [Serializable]
    public class StargazeClimaxSettings
    {
        [Tooltip("Off = the old S6 behaviour (a constant StargazeTwinkle.stargazeStarBoost while stargazing).")]
        public bool enabled = true;

        [Header("Brightness (multiplier of the normal night sky; one curve drives brightness, star size, colour and twinkle)")]
        [Tooltip("The height of the climax: the rise (riseStartSample -> climaxSample) climbs from 1x to this.")]
        [Min(1f)] public float peakBoost = 5f;
        [Tooltip("The first beat of the climax: an instant jump to this, falling back to peakBoost within flashSeconds (the ring sweeps from the zenith outward with the ripple).")]
        [Min(1f)] public float flashBoost = 6.5f;
        [Min(0.05f)] public float flashSeconds = 0.5f;
        [Tooltip("After the flash: seconds to ease from peakBoost down to settleBoost (it then stays there until the stargazing ends).")]
        [Min(0f)] public float settleSeconds = 24f;
        [Min(1f)] public float settleBoost = 1.2f;
        [Tooltip("Hard cap of the final multiplier (keeps the additive stars out of HDR overflow).")]
        [Min(1f)] public float maxBoost = 8f;
        [Tooltip("Shape of the rise: 1 = a plain smooth climb, 2 = slow at first and steep near the top (the build-up the song itself has). The curve never goes down during the rise.")]
        [Range(1f, 4f)] public float riseExponent = 1.8f;
        [Tooltip("Boost before the rise starts (1 = the normal night sky; the old constant S6 boost is replaced while this is enabled).")]
        [Min(1f)] public float preRiseBoost = 1f;

        [Header("Song marks (samples of the stargazing song clip; -1 = not set; set them with FarmSide/Tools/Debug/Song Cue Marker)")]
        [Min(-1)] public int riseStartSample = -1;
        [Min(-1)] public int climaxSample = -1;

        [Header("Ripple (the gain spreads from the zenith to the horizon)")]
        [Tooltip("Seconds from the point straight above the player to the horizon. 0 = the whole sky changes at once.")]
        [Min(0f)] public float rippleSeconds = 3.5f;

        [Header("Spectacle (all follow the same curve; 0 switches one off)")]
        [Tooltip("The stars themselves grow: +this fraction of their size at full boost (0.9 = nearly double). The soft dot's halo cannot outgrow its quad, so this is what makes them BIG.")]
        [Min(0f)] public float sizeGrowth = 0.9f;
        [Tooltip("At full boost the stars lean toward this warm white (a golden shower), by tintStrength.")]
        public Color tint = new Color(1f, 0.93f, 0.78f);
        [Range(0f, 1f)] public float tintStrength = 0.35f;
        [Tooltip("Extra twinkle speed at the very top of the climax (4 = 5x as fast). It builds with energy^twinkleExponent, so it stays gentle during the rise and is only fast for the few seconds around the peak.")]
        [Min(0f)] public float twinkleGain = 4f;
        [Range(1f, 8f)] public float twinkleExponent = 4f;

        [Header("Fallback (no song, no marks, song not playing)")]
        [Tooltip("A slow rise from stargaze:start to peakBoost over this many seconds, no flash. One warning in the log.")]
        [Min(1f)] public float fallbackRiseSeconds = 60f;
        [Tooltip("Seconds after stargaze:start the song may still take to start before the fallback ramp is used.")]
        [Min(0f)] public float bindGraceSeconds = 6f;

        [Header("Extras (each can be switched off)")]
        public bool skyExposure = true;
        [Tooltip("The procedural sky's exposure rises by this fraction at full boost (0.3 = +30 %; the flash lifts it a little more). There is no separate Milky Way object in the project.")]
        [Range(0f, 0.6f)] public float skyExposureGain = 0.3f;
        public bool meteors = true;
        [Range(0, 8)] public int meteorMin = 5;
        [Range(0, 8)] public int meteorMax = 8;
        [Tooltip("The meteors cross the sky within this many seconds after the climax.")]
        [Min(1f)] public float meteorWindowSeconds = 12f;
        [Tooltip("Seconds one meteor takes to cross (slow).")]
        [Min(1f)] public float meteorSeconds = 4.5f;
        [Tooltip("A meteor never enters this cone (full half-angle, degrees) around where the player looks.")]
        [Range(5f, 80f)] public float meteorAvoidDegrees = 30f;
        public bool quietDialogue = true;
        [Tooltip("No NPC line starts from this many song seconds before the climax until this many after it (held, not cut).")]
        [Min(0f)] public float quietSeconds = 8f;

        public bool HasMarks => riseStartSample >= 0 && climaxSample > riseStartSample;
    }

    /// <summary>U-D: the curve (pure maths; tested in StargazeClimaxTests).</summary>
    public static class StargazeClimaxCurve
    {
        public static float Smoothstep(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>
        /// Brightness multiplier at song time t (seconds). pre = preRiseBoost; riseStart..climax = smoothstep up to peakBoost; at
        /// <paramref name="climaxAt"/> the flash jumps to flashBoost and falls back to peakBoost in flashSeconds; then settle to settleBoost.
        /// </summary>
        public static float Boost(StargazeClimaxSettings s, float riseStart, float climaxAt, float t, float climaxNominal)
        {
            float pre = Mathf.Max(1f, s.preRiseBoost);
            float peak = Mathf.Max(pre, s.peakBoost);
            float value;
            if (t < climaxAt)
            {
                float span = Mathf.Max(0.01f, climaxNominal - riseStart);
                float u = Mathf.Clamp01((t - riseStart) / span);
                value = Mathf.Lerp(pre, peak, Mathf.Pow(u, Mathf.Max(1f, s.riseExponent)));   // slow start, steep top: monotone, reaches peakBoost at the climax
            }
            else
            {
                float age = t - climaxAt;
                float flashLength = Mathf.Max(0.05f, s.flashSeconds);
                if (age < flashLength)
                {
                    float k = 1f - age / flashLength;
                    value = peak + (Mathf.Max(peak, s.flashBoost) - peak) * k * k;
                }
                else
                {
                    float settle = Mathf.Max(s.settleSeconds, 0.01f);
                    value = Mathf.Lerp(peak, Mathf.Min(peak, Mathf.Max(1f, s.settleBoost)), Smoothstep((age - flashLength) / settle));
                }
            }
            return Mathf.Min(value, Mathf.Max(1f, s.maxBoost));
        }

        /// <summary>The slow time-based rise used when the song cannot drive it: 1 -> peakBoost over fallbackRiseSeconds, no flash.</summary>
        public static float FallbackBoost(StargazeClimaxSettings s, float seconds)
        {
            float pre = Mathf.Max(1f, s.preRiseBoost);
            return Mathf.Min(Mathf.Lerp(pre, Mathf.Max(pre, s.peakBoost), Smoothstep(seconds / Mathf.Max(1f, s.fallbackRiseSeconds))), Mathf.Max(1f, s.maxBoost));
        }

        /// <summary>
        /// Delay (seconds) of a star: 0 straight above the player, rippleSeconds at the horizon and below.
        /// <paramref name="worldUpComponent"/> = the star direction's Y (cos of the angle to the zenith).
        /// </summary>
        public static float RippleDelay(float rippleSeconds, float worldUpComponent)
        {
            if (rippleSeconds <= 0f) return 0f;
            float angle = Mathf.Acos(Mathf.Clamp(worldUpComponent, -1f, 1f)) * Mathf.Rad2Deg;   // 0 = zenith, 90 = horizon
            return rippleSeconds * Mathf.Clamp01(angle / 90f);
        }

        /// <summary>How far up the stars are: 0 at the normal sky, 1 at peakBoost, up to 1.3 in the flash (drives size, tint, twinkle, sky exposure).</summary>
        public static float Energy(StargazeClimaxSettings s, float boost) =>
            Mathf.Clamp((boost - 1f) / Mathf.Max(0.01f, s.peakBoost - 1f), 0f, 1.3f);

        /// <summary>The share of the sky exposure gain (same as <see cref="Energy"/>).</summary>
        public static float ExposureShare(StargazeClimaxSettings s, float boost) => Energy(s, boost);

        /// <summary>Meteor start times (seconds after the climax): count in [min, max], spread over the window, never in the first 0.8 s.</summary>
        public static float[] MeteorTimes(StargazeClimaxSettings s, System.Random rng)
        {
            int lo = Math.Max(0, Math.Min(s.meteorMin, s.meteorMax)), hi = Math.Max(lo, Math.Max(s.meteorMin, s.meteorMax));
            int count = lo + (hi > lo ? rng.Next(hi - lo + 1) : 0);
            var times = new float[count];
            float from = 0.8f, to = Mathf.Max(from + 0.1f, s.meteorWindowSeconds - s.meteorSeconds * 0.5f);
            for (int i = 0; i < count; i++)
            {
                float slot = (to - from) / Math.Max(1, count);
                times[i] = from + slot * i + (float)rng.NextDouble() * slot * 0.8f;
            }
            return times;
        }
    }

    /// <summary>What the song looks like this frame (StoryBgmController's exclusive stargazing song).</summary>
    public struct StargazeSongFrame
    {
        public bool Playing;
        public int TimeSamples;
        public int Frequency;
    }

    public enum StargazeClimaxMode { Pending, Song, Fallback }

    /// <summary>
    /// U-D: the state machine. Begin() at stargaze:start; Tick() every frame with the song position. Song mode needs the playing song and
    /// both marks; otherwise (after bindGraceSeconds) the time-based fallback runs, with one warning. The flash fires once per stargaze.
    /// dt must be 0 while the game is paused / out of focus (the song does not move then either).
    /// </summary>
    public sealed class StargazeClimaxTimeline
    {
        readonly StargazeClimaxSettings s;
        float elapsed, songT, climaxAt, riseStart, climaxNominal;
        bool bound, climaxSeen, started;
        string warning;

        public StargazeClimaxTimeline(StargazeClimaxSettings settings) { s = settings; }

        public StargazeClimaxMode Mode { get; private set; } = StargazeClimaxMode.Pending;
        public bool Started => started;
        public bool ClimaxSeen => climaxSeen;
        /// <summary>Song seconds (Song mode) or seconds since stargaze:start (Fallback).</summary>
        public float Time { get; private set; }
        /// <summary>Seconds since the climax frame (0 before it).</summary>
        public float ClimaxAge => climaxSeen ? Mathf.Max(0f, songT - climaxAt) : 0f;
        /// <summary>The one-time warning text of the fallback (null when none / already reported).</summary>
        public string TakeWarning() { var w = warning; warning = null; return w; }
        public bool Fallback => Mode == StargazeClimaxMode.Fallback;
        /// <summary>NPC lines are held now (song mode, [climax - quiet, climax + quiet)).</summary>
        public bool Quiet { get; private set; }

        public struct Frame
        {
            public float Boost;
            public bool FlashStarted;
        }

        public void Begin()
        {
            elapsed = songT = climaxAt = 0f;
            bound = climaxSeen = false;
            started = true;
            Mode = StargazeClimaxMode.Pending;
            Time = 0f;
            Quiet = false;
            warning = null;
            riseStart = 0f;
            climaxNominal = 0f;
        }

        public void End() { started = false; Quiet = false; }

        public Frame Tick(float dt, StargazeSongFrame song)
        {
            var frame = new Frame { Boost = 1f };
            if (!started) return frame;
            dt = Mathf.Max(0f, dt);
            elapsed += dt;

            bool heard = song.Playing && song.Frequency > 0;
            if (heard)
            {
                bound = true;
                songT = Mathf.Max(songT, (float)song.TimeSamples / song.Frequency);   // never backwards: the flash fires once
            }
            else if (bound) songT += dt;   // the song ended / stopped: the curve goes on with the frame time

            if (bound && s.HasMarks && song.Frequency > 0) { Mode = StargazeClimaxMode.Song; }
            else if (!bound && elapsed < s.bindGraceSeconds) Mode = StargazeClimaxMode.Pending;
            else if (Mode != StargazeClimaxMode.Fallback)
            {
                Mode = StargazeClimaxMode.Fallback;
                warning = !bound ? "the stargazing song is not playing" : "riseStartSample / climaxSample are not set";
            }

            if (Mode == StargazeClimaxMode.Song)
            {
                if (song.Frequency > 0)
                {
                    riseStart = (float)s.riseStartSample / song.Frequency;
                    climaxNominal = (float)s.climaxSample / song.Frequency;
                }
                Time = songT;
                if (!climaxSeen && songT >= climaxNominal)
                {
                    climaxSeen = true;
                    climaxAt = songT;   // the first frame at / after the marked sample: the flash is at full strength right here
                    frame.FlashStarted = true;
                }
                Quiet = s.quietDialogue && songT >= climaxNominal - s.quietSeconds && songT < climaxNominal + s.quietSeconds;
            }
            else
            {
                Time = elapsed;
                Quiet = false;
            }
            frame.Boost = Eval(0f);
            return frame;
        }

        /// <summary>The boost a star with the given ripple delay (s) shows now (0 = straight overhead).</summary>
        public float Eval(float delay)
        {
            switch (Mode)
            {
                case StargazeClimaxMode.Song:
                    return StargazeClimaxCurve.Boost(s, riseStart, climaxSeen ? climaxAt : climaxNominal, Time - delay, climaxNominal);
                case StargazeClimaxMode.Fallback:
                    return StargazeClimaxCurve.FallbackBoost(s, Time - delay);
                default:
                    return Mathf.Max(1f, s.preRiseBoost);
            }
        }
    }

    /// <summary>U-D: NPC lines (say steps) wait while this is closed. Set by the stargazing climax; held lines start when it opens.</summary>
    public static class DialogueGate
    {
        /// <summary>A line that waits longer than this (real seconds) goes on anyway: a stuck gate never hangs the story.</summary>
        public const float MaxHoldSeconds = 40f;

        public static bool Closed { get; private set; }
        public static string Reason { get; private set; }

        public static void Set(bool closed, string reason)
        {
            Closed = closed;
            Reason = closed ? reason : null;
        }
    }
}
