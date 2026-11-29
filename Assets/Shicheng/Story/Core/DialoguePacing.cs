using System;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// H Part 1: every number that sets the speed of a spoken line, in one place (NpcStatsConfig > Dialogue Pacing).
    /// NpcDirector publishes its copy as <see cref="Current"/> every frame, so Inspector edits apply live; NpcLinePlayer
    /// and NpcActor read it. Without a director (menu scene) the defaults below are used.
    /// A line with a voice clip is timed by the clip (+ <see cref="audioTailGap"/>); a line without one by these numbers.
    /// </summary>
    [Serializable]
    public class DialoguePacing
    {
        /// <summary>The copy in use (set by NpcDirector from NpcStatsConfig; defaults when none).</summary>
        public static DialoguePacing Current = new DialoguePacing();

        [Header("Master")]
        [Tooltip("Global multiplier: >1 = faster typing, shorter holds / gaps / pauses. Voice clips keep their own length.")]
        [Range(0.7f, 1.5f)] public float speed = 1f;

        [Header("Text only (no voice clip)")]
        [Tooltip("Subtitle typing speed in characters per second. Was 8.3 (0.12 s per char); +40% = 11.7.")]
        public float charsPerSecond = 11.7f;
        [Tooltip("Hold after the last sentence: minimum seconds. Was 1.0.")]
        public float holdMin = 0.2f;
        [Tooltip("Hold after the last sentence: extra seconds per character.")]
        public float holdPerChar = 0.004f;
        [Tooltip("Hold after the last sentence: upper limit (seconds).")]
        public float holdMax = 0.3f;
        [Tooltip("Gap between two sentences of one line (seconds).")]
        public float sentenceGap = 0.15f;
        [Tooltip("Extra pause after a comma (, ， 、 ; ；).")]
        public float commaPause = 0.06f;
        [Tooltip("Extra pause after a full stop / ! / ? (. 。 ! ！ ? ？).")]
        public float periodPause = 0.12f;
        [Tooltip("Extra pause after an ellipsis (… or ...). Capped by ellipsisCap.")]
        public float ellipsisPause = 0.3f;
        [Tooltip("An ellipsis never pauses longer than this.")]
        public float ellipsisCap = 0.35f;

        [Header("Voice clip")]
        [Tooltip("Hold after the voice ends, before the line counts as finished.")]
        public float audioTailGap = 0.25f;
        [Tooltip("Subtitle typing never slower than this many characters per second (the text may finish before a slow voice).")]
        public float minCharsPerSecond = 6f;
        [Tooltip("Subtitle typing never faster than this many characters per second.")]
        public float maxCharsPerSecond = 24f;
        [Tooltip("Volume of her voice (AudioSource.volume). Hook a volume slider to this later.")]
        [Range(0f, 1f)] public float voiceVolume = 1f;
        [Tooltip("Largest mouth opening while she talks (ExpressionController.MouthWeightScale). Keeps the mouth sane on top of a smile.")]
        [Range(0f, 1f)] public float maxMouthOpen = 0.7f;

        [Header("Before speaking")]
        [Tooltip("Longest wait (seconds) for her to turn toward a point after arriving, before she talks anyway. Was 2.5.")]
        public float turnWait = 1.5f;

        public float Speed => Mathf.Clamp(speed, 0.7f, 1.5f);

        /// <summary>Seconds a text-only sentence takes: typing + punctuation pauses, divided by the speed.</summary>
        public float TextSeconds(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            int chars = 0;
            float pauses = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) continue;
                chars++;
                switch (c)
                {
                    case ',': case '，': case '、': case ';': case '；': pauses += commaPause; break;
                    case '!': case '！': case '?': case '？': case '。': pauses += periodPause; break;
                    case '.':
                        // "..." counts once, as an ellipsis; a single dot is a full stop.
                        if (i + 1 < text.Length && text[i + 1] == '.') break;
                        pauses += i > 0 && text[i - 1] == '.' ? Mathf.Min(ellipsisPause, ellipsisCap) : periodPause;
                        break;
                    case '…':
                        if (i + 1 < text.Length && text[i + 1] == '…') break;   // "……" is one ellipsis
                        pauses += Mathf.Min(ellipsisPause, ellipsisCap);
                        break;
                }
            }
            return (chars / Mathf.Max(1f, charsPerSecond) + pauses) / Speed;
        }

        /// <summary>Hold after a text-only line.</summary>
        public float HoldFor(int chars) => Mathf.Min(holdMax, holdMin + holdPerChar * chars) / Speed;

        /// <summary>Gap between two sentences of one line.</summary>
        public float Gap => sentenceGap / Speed;

        /// <summary>Hold after a voiced line.</summary>
        public float AudioTail => audioTailGap / Speed;

        /// <summary>
        /// Subtitle typing time for a sentence of <paramref name="chars"/> characters whose voice part lasts
        /// <paramref name="audioSeconds"/>: chars / audio length, kept between min and max characters per second.
        /// </summary>
        public float SubtitleSeconds(int chars, float audioSeconds)
        {
            if (chars <= 0) return audioSeconds;
            float cps = audioSeconds > 0.01f ? chars / audioSeconds : maxCharsPerSecond;
            cps = Mathf.Clamp(cps, Mathf.Max(0.5f, minCharsPerSecond), Mathf.Max(minCharsPerSecond, maxCharsPerSecond));
            return chars / cps;
        }
    }
}
