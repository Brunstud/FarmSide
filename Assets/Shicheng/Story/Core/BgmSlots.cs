using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// P1 (pure logic): which audio file fills which BGM slot (used by the Assign BGM Clips menu), and the Ending B song timing
    /// (when the black cut may happen so that the title still lands on the first vocal frame).
    /// </summary>
    public static class BgmSlots
    {
        public struct CueSlot
        {
            public string Cue;          // StoryBgmController.Cue.name
            public string Keyword;      // matched against the FILE NAME (not the folder), case-insensitive
            public float VolumeScale;   // x controller.defaultVolume when the clip is assigned here
            public float FadeIn, FadeOut;   // seconds; negative = leave the cue's own value
            public string Fallback;     // second keyword used to choose between several matches (nothing referenced yet)
        }

        /// <summary>Cue slots, in assignment order. Controller fields (default / night / menu / spare clips) are listed in <see cref="FieldKeywords"/>.</summary>
        public static readonly CueSlot[] Cues =
        {
            new CueSlot { Cue = "farm_work",     Keyword = "稻香",              VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B03
            new CueSlot { Cue = "graves",        Keyword = "Echo of Starsong",  VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B05
            new CueSlot { Cue = "stargaze",      Keyword = "First Step",        VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B06
            new CueSlot { Cue = "investigation", Keyword = "Sleep.mp3",         VolumeScale = 0.6f, FadeIn = -1f, FadeOut = -1f },   // B09 quiet
            new CueSlot { Cue = "wake_box",      Keyword = "Hoshi Ga Matataku", VolumeScale = 1f,   FadeIn = 1f,  FadeOut = 3f },    // music box on every wake-up
            new CueSlot { Cue = "ending_a",      Keyword = "米塔の小曲",        VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f, Fallback = "Lighting Moment" },
        };

        public const string DefaultDay = "久遠寺邸で朝食を";   // B02 -> StoryBgmController.defaultClip (replaces the old placeholder)
        public const string Night = "帰り道";                   // B04 -> nightClip
        public const string Menu = "MusicMenu";                  // B01 -> menuClip
        public const string FarmWorkAlt = "Carefree";            // spare field only
        public const string Gramophone = "Catch You Now";        // B09-S spare field only (the cue stays clip-less)
        public const string EndingB = "夢灯籠";                  // CreditsConfig.endingBSong
        public const string EndingAPlaceholder = "米塔の小曲";   // the old default clip (Main referenced it): replaced by the day music

        /// <summary>
        /// The file whose NAME contains the keyword. Several matches: one that is already <paramref name="referenced"/> wins, then one whose
        /// name contains <paramref name="fallback"/>, then the first in path order. Null = nothing matches.
        /// </summary>
        public static string Pick(IEnumerable<string> paths, string keyword, ICollection<string> referenced = null, string fallback = null)
        {
            if (paths == null || string.IsNullOrEmpty(keyword)) return null;
            var hits = new List<string>();
            foreach (string p in paths)
                if (!string.IsNullOrEmpty(p) && FileName(p).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) hits.Add(p);
            if (hits.Count == 0) return null;
            hits.Sort(StringComparer.Ordinal);
            if (hits.Count == 1) return hits[0];
            if (referenced != null)
                foreach (string h in hits) if (referenced.Contains(h)) return h;
            if (!string.IsNullOrEmpty(fallback))
                foreach (string h in hits) if (FileName(h).IndexOf(fallback, StringComparison.OrdinalIgnoreCase) >= 0) return h;
            return hits[0];
        }

        static string FileName(string path)
        {
            int cut = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return cut >= 0 ? path.Substring(cut + 1) : path;
        }

        /// <summary>
        /// "Fill only what is missing": true when the slot may be written. An empty slot always; a slot that still holds the old
        /// placeholder only when <paramref name="replacePlaceholder"/> says so (the day music replaces the old default clip).
        /// </summary>
        public static bool MayAssign(bool slotEmpty, bool slotIsPlaceholder, bool replacePlaceholder) => slotEmpty || (slotIsPlaceholder && replacePlaceholder);
    }

    /// <summary>
    /// P1 (pure logic): Ending B timeline. The song starts at the teleport; the black cut + credits rig must begin before the first vocal
    /// so the title can land on its frame. Waits are only compressed, never lines or the song speed.
    /// </summary>
    public static class EndingBPacing
    {
        public const float DefaultSealGap = 0.18f, MinSealGap = 0.04f;
        public const float MinSealHold = 0.5f, MinBlack = 1f;
        /// <summary>The black cut should happen at least this long before the first vocal.</summary>
        public const float Margin = 1f;

        public struct Plan
        {
            public float Gap, Hold, Black;
            /// <summary>Song progress at which the black cut starts under this plan.</summary>
            public float BlackoutAt;
            /// <summary>Seconds the black cut is still later than vocal - margin after every compression (0 = fits).</summary>
            public float Overshoot;
            public bool GapCompressed, HoldCompressed, BlackCompressed;
            public bool Compressed => GapCompressed || HoldCompressed || BlackCompressed;
        }

        /// <summary>Seconds from the first seal sound to the end of the last one: the clip i starts at i * gap.</summary>
        public static float SealSeconds(IList<float> clipLengths, float gap)
        {
            float end = 0f;
            if (clipLengths == null) return end;
            for (int i = 0; i < clipLengths.Count; i++) end = Math.Max(end, i * gap + Math.Max(0f, clipLengths[i]));
            return end;
        }

        /// <summary>
        /// The waits of the sealing phase. songNow = song progress now (seconds), vocalSeconds = first vocal (0 or less = no sync: nothing is
        /// compressed). Order of compression: 1 gap between the seal sounds, 2 the seal hold, 3 the black heartbeat part (does not move the
        /// cut; it only brings the petals / heartbeat forward). Each step is applied only while the cut is still too late.
        /// </summary>
        public static Plan Decide(float songNow, float vocalSeconds, IList<float> sealClipLengths, float hold, float black)
        {
            var plan = new Plan { Gap = DefaultSealGap, Hold = hold, Black = black };
            plan.BlackoutAt = songNow + SealSeconds(sealClipLengths, plan.Gap) + plan.Hold;
            if (vocalSeconds <= 0f) return plan;
            float deadline = vocalSeconds - Margin;

            if (plan.BlackoutAt > deadline)
            {
                plan.Gap = MinSealGap;
                plan.GapCompressed = true;
                plan.BlackoutAt = songNow + SealSeconds(sealClipLengths, plan.Gap) + plan.Hold;
            }
            if (plan.BlackoutAt > deadline && plan.Hold > MinSealHold)
            {
                plan.Hold = MinSealHold;
                plan.HoldCompressed = true;
                plan.BlackoutAt = songNow + SealSeconds(sealClipLengths, plan.Gap) + plan.Hold;
            }
            if (plan.BlackoutAt > deadline && plan.Black > MinBlack)
            {
                plan.Black = MinBlack;
                plan.BlackCompressed = true;
            }
            plan.Overshoot = Math.Max(0f, plan.BlackoutAt - deadline);
            return plan;
        }

        /// <summary>
        /// Petals before the title. vocalLeft = seconds from the rig start to the first vocal. Dust starts after the black part (normally)
        /// but never later than 3 s before the vocal, and fades in over 70 % of the rest (2.5 .. 12 s).
        /// </summary>
        public static (float From, float Seconds) DustPlan(float vocalLeft, float black)
        {
            float from = Math.Min(Math.Max(vocalLeft - 3f, 0f), Math.Max(0f, black));
            float seconds = Math.Min(12f, Math.Max(2.5f, (vocalLeft - from) * 0.7f));
            return (from, seconds);
        }
    }
}
