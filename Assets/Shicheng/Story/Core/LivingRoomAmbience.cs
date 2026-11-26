using System;

namespace FarmSide.Story
{
    public enum AmbienceKind { None, Fire, Candle, Radio }

    /// <summary>
    /// R2-C (pure logic): the living-room soundscape during the Day 2 fireside talk (fireside:start .. fireside:end). The talk has exactly ONE
    /// music: StoryBgmController's fireside cue. Everything else of the room is handled here without touching the scene:
    ///   fire / candle loops = volume x <see cref="TalkMultiplier"/>, the radio speaker = muted (the player may use the radio again afterwards).
    /// Sources are found at run time by hierarchy path tokens (case-insensitive); the exact names are still to be returned by Yunfan.
    /// </summary>
    public static class AmbienceRules
    {
        public const float TalkMultiplier = 0.25f;
        public const string DefaultFireTokens = "FireLoop|EmberLoop|Fireplace";
        public const string DefaultCandleTokens = "Candle";
        public const string DefaultRadioTokens = "Radio";

        /// <summary>Which kind of room sound an AudioSource is, from its hierarchy path ("LivingRoom/Radio/Radio"). Radio is checked first, then candles, then fire.</summary>
        public static AmbienceKind Classify(string path, string fireTokens, string candleTokens, string radioTokens)
        {
            if (string.IsNullOrEmpty(path)) return AmbienceKind.None;
            if (HasToken(path, radioTokens)) return AmbienceKind.Radio;
            if (HasToken(path, candleTokens)) return AmbienceKind.Candle;
            if (HasToken(path, fireTokens)) return AmbienceKind.Fire;
            return AmbienceKind.None;
        }

        public static bool HasToken(string path, string tokens)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrWhiteSpace(tokens)) return false;
            foreach (string token in tokens.Split('|'))
            {
                string t = token.Trim();
                if (t.Length > 0 && path.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>
        /// How many music sources are audible at the same time: the BGM (playing and not faded out by an external source) plus the radio when
        /// it is audible. The talk and every steady state must stay at 1 or below.
        /// </summary>
        public static int AudibleMusicSources(bool bgmPlaying, float externalGain, bool radioAudible)
        {
            int n = 0;
            if (bgmPlaying && externalGain > 0.01f) n++;
            if (radioAudible) n++;
            return n;
        }
    }

    /// <summary>
    /// R2-C (pure logic): scales a volume that somebody else may rewrite every frame (Yunfan's FeedbackPlayer loops set volume = volume * level in
    /// Update). Call <see cref="Step"/> once per frame AFTER them (LateUpdate) with the volume the source has right now: a value that is not the
    /// one written last time is a new original (cached), otherwise the cached original stays. The original is never lost, so the exact value
    /// returns when the multiplier goes back to 1.
    /// </summary>
    public sealed class DuckedVolume
    {
        float natural, written;
        bool has;

        public float Natural => natural;

        public float Step(float current, float multiplier)
        {
            if (!has || Math.Abs(current - written) > 1e-5f) natural = current;
            has = true;
            written = natural * multiplier;
            return written;
        }
    }

    /// <summary>
    /// R2-C (pure logic): is the living-room radio allowed to be heard? Muted from the talk start. The radio keeps playing under the mute, so
    /// at the talk end a radio that was already on stays muted until it has been switched off (the player's own later switch-on is then heard);
    /// a radio the player switched on DURING the talk is heard at the talk end.
    /// </summary>
    public sealed class RadioGate
    {
        enum Phase { Free, Talk, Carry }

        Phase phase;
        bool wasPlaying, startedInTalk;

        public bool Muted => phase != Phase.Free;
        public bool Audible(bool radioPlaying) => !Muted && radioPlaying;

        public void TalkStart(bool radioPlaying)
        {
            phase = Phase.Talk;
            wasPlaying = radioPlaying;
            startedInTalk = false;
        }

        public void TalkEnd(bool radioPlaying)
        {
            if (phase != Phase.Talk) return;
            phase = radioPlaying && !startedInTalk ? Phase.Carry : Phase.Free;
        }

        public void Update(bool radioPlaying)
        {
            if (phase == Phase.Talk && radioPlaying && !wasPlaying) startedInTalk = true;
            if (phase == Phase.Carry && !radioPlaying) phase = Phase.Free;
            wasPlaying = radioPlaying;
        }
    }
}
