using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// P1 / V1.0 (pure logic): which audio file fills which BGM slot (used by the Rebind BGM menu), and the Ending B song timing
    /// (when the black cut may happen so that the title still lands on the first vocal frame).
    /// Files are matched by a keyword inside the FILE NAME (folder excluded, "%20" read as a space). Keywords are ASCII wherever the
    /// file name has an ASCII part, because Unity / Windows may store accents and kana in different Unicode forms.
    /// </summary>
    public static class BgmSlots
    {
        public struct CueSlot
        {
            public string Cue;          // StoryBgmController.Cue.name
            public string Keyword;      // matched against the FILE NAME (not the folder), case-insensitive
            public float VolumeScale;   // x controller.defaultVolume when the clip is assigned here
            public float FadeIn, FadeOut;   // seconds; negative = leave the cue's own value
            public string Fallback;     // Pick only: second keyword used to choose between several matches
        }

        /// <summary>Cue slots, in assignment order. Controller fields (default / night / menu / spare clips) are listed in the constants below.</summary>
        public static readonly CueSlot[] Cues =
        {
            new CueSlot { Cue = "farm_work",        Keyword = "稻香",                  VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B03 farm guide / field work (Carefree: see FarmWorkAlt)
            new CueSlot { Cue = "graves",           Keyword = "Starsong (feat",        VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B05 "Echo of Starsong" (NOT the "I Know That..." file of the same album)
            new CueSlot { Cue = "stargaze",         Keyword = "First Step",            VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B06
            new CueSlot { Cue = "investigation",    Keyword = "Sleep.mp3",             VolumeScale = 0.6f, FadeIn = -1f, FadeOut = -1f },   // B09 quiet (the first secret sneak into the study)
            new CueSlot { Cue = "wake_box",         Keyword = "Hoshi Ga Matataku",     VolumeScale = 1f,   FadeIn = 1f,  FadeOut = 3f },    // music box on every wake-up
            new CueSlot { Cue = "ending_a",         Keyword = "米塔の小曲.mp3",         VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // the plain version (not 【Lighting Moment】)
            new CueSlot { Cue = "tea_evening",      Keyword = "Gogo no Nemuri",        VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // V1.0 Day 1 evening tea
            new CueSlot { Cue = "sheep_care",       Keyword = "Cattails",              VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // V1.0 Day 2 tending the sheep
            new CueSlot { Cue = "lunch",            Keyword = "Grand Caf",             VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B07 Le Grand Café de Lumière
            new CueSlot { Cue = "fireside",         Keyword = "I Know That",           VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B08 "I Know That I'll Always Have a Place Here"
            new CueSlot { Cue = "tea_danger",       Keyword = "Darkest Child",         VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B10 Day 3 dangerous tea
            new CueSlot { Cue = "chase",            Keyword = "Chase Pulse",           VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B10 tea chase
            new CueSlot { Cue = "chase1",           Keyword = "Chase Pulse",           VolumeScale = 1f,   FadeIn = 1.5f, FadeOut = 2f },   // V1.0 Chase 1: after the alarm
            new CueSlot { Cue = "basement_explore", Keyword = "Double Back",           VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // V1.0 first steps into the basement
            new CueSlot { Cue = "finale",           Keyword = "Nightmare Assembly",    VolumeScale = 1f,   FadeIn = -1f, FadeOut = -1f },   // B13 the escape
        };

        public const string DefaultDay = "breakfast at the Kuonjis";   // B02 -> defaultClip (久遠寺邸で朝食を): daytime indoors
        public const string Night = "The Road Home";                    // B04 -> nightClip (帰り道)
        public const string Menu = "MusicMenu";                         // B01 -> menuClip
        public const string FarmWorkAlt = "Carefree";                   // spare field; outdoors when StoryBgmController.outdoorUsesAlt
        public const string Gramophone = "Catch You Now";               // B09-S spare field only (the cue stays clip-less)
        public const string EndingB = "RADWIMPS";                       // CreditsConfig.endingBSong (夢灯籠)
        public const string EndingAPlaceholder = "米塔の小曲";          // the old default clip (Main referenced it): replaced by the day music
        /// <summary>Wrong spellings seen in notes; when a file matches one of these and not the real title it is reported, never bound.</summary>
        public static readonly string[] GramophoneLookalikes = { "Catch Me Now" };
        /// <summary>Named as a spare in the music list but not wired to any field (reported when found).</summary>
        public static readonly string[] Spares = { "Somewhere Sunny" };

        /// <summary>How a keyword found its file.</summary>
        public enum MatchKind { None, Single, Referenced, Ambiguous }

        public struct Match
        {
            public MatchKind Kind;
            /// <summary>The file to bind (null for None / Ambiguous).</summary>
            public string Path;
            /// <summary>Every file whose name contains the keyword (path order).</summary>
            public List<string> Candidates;
        }

        /// <summary>
        /// The file whose NAME contains the keyword. Several matches: one that is already <paramref name="referenced"/> (an Inspector
        /// choice) wins, otherwise the answer is Ambiguous and nothing is bound (the caller lists the candidates and asks).
        /// </summary>
        public static Match Resolve(IEnumerable<string> paths, string keyword, ICollection<string> referenced = null)
        {
            var hits = Hits(paths, keyword);
            var result = new Match { Candidates = hits };
            if (hits.Count == 0) return result;
            if (hits.Count == 1) { result.Kind = MatchKind.Single; result.Path = hits[0]; return result; }
            if (referenced != null)
                foreach (string h in hits)
                    if (referenced.Contains(h)) { result.Kind = MatchKind.Referenced; result.Path = h; return result; }
            result.Kind = MatchKind.Ambiguous;
            return result;
        }

        /// <summary>
        /// Old API (tests, tools): like <see cref="Resolve"/> but an ambiguous keyword is settled with <paramref name="fallback"/>, then the
        /// first path. Null = nothing matches.
        /// </summary>
        public static string Pick(IEnumerable<string> paths, string keyword, ICollection<string> referenced = null, string fallback = null)
        {
            var hits = Hits(paths, keyword);
            if (hits.Count == 0) return null;
            if (hits.Count == 1) return hits[0];
            if (referenced != null)
                foreach (string h in hits) if (referenced.Contains(h)) return h;
            if (!string.IsNullOrEmpty(fallback))
                foreach (string h in hits) if (FileName(h).IndexOf(fallback, StringComparison.OrdinalIgnoreCase) >= 0) return h;
            return hits[0];
        }

        static List<string> Hits(IEnumerable<string> paths, string keyword)
        {
            var hits = new List<string>();
            if (paths == null || string.IsNullOrEmpty(keyword)) return hits;
            foreach (string p in paths)
                if (!string.IsNullOrEmpty(p) && FileName(p).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) hits.Add(p);
            hits.Sort(StringComparer.Ordinal);
            return hits;
        }

        /// <summary>The file name without folder, with URL-style "%20" read as a space.</summary>
        public static string FileName(string path)
        {
            int cut = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            string name = cut >= 0 ? path.Substring(cut + 1) : path;
            return name.Replace("%20", " ");
        }

        /// <summary>
        /// "Fill only what is missing": true when the slot may be written. An empty slot always; a slot that still holds the old
        /// placeholder only when <paramref name="replacePlaceholder"/> says so (the day music replaces the old default clip).
        /// </summary>
        public static bool MayAssign(bool slotEmpty, bool slotIsPlaceholder, bool replacePlaceholder) => slotEmpty || (slotIsPlaceholder && replacePlaceholder);

        /// <summary>Which clip a slot with a current value and a wanted value ends up with. Overwrite only replaces a different clip.</summary>
        public enum SlotAction { Fill, Same, KeepConflict, Overwrite }

        public static SlotAction Decide(bool slotEmpty, bool sameClip, bool overwrite) =>
            slotEmpty ? SlotAction.Fill : sameClip ? SlotAction.Same : overwrite ? SlotAction.Overwrite : SlotAction.KeepConflict;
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

    /// <summary>
    /// The default BGM cue table (name, start signal, end signal, priority, layer, hold seconds, loop, restoreDefaultOnEnd, start delay seconds).
    /// StoryBgmController.DefaultCues returns it; Fill Default BGM Cues / Rebind BGM build the controller's cues from it.
    /// </summary>
    public static class BgmCueTable
    {
        public static readonly (string Name, string Start, string End, int Priority, MusicLayer Layer, float Hold, bool Loop, bool Restore, float Delay)[] Defaults =
        {
            // farm_day / farm_night are the default music itself (defaultClip / nightClip), not cues
            // V03-B: B03 farm work (Daily layer, below every story cue). Start = the story's farm_work:start (day1 d1_field) or any real field
            // action (Day 1 teaching, Day 2 harvest, Day 3 field work); each one only renews the 45 s hold, so a hoe swing never restarts the song.
            // End = farm_work:end (reserved, nobody emits it yet) / the end of the Day 1 field lesson, else the hold runs out.
            // Q1: from farm_work:start (Day 1 only) the cue is SUSTAINED instead (Day1Music / CueSustain): it ignores these end signals and the hold, comes back
            // after a higher cue, and is released by stargaze:start (sleep:start / player_awake drop it).
            ("farm_work", "farm_work:start|tilled:plot_*|sowed:plot_*|fertilized:plot_*|watered:plot_*|harvested:plot_*", "farm_work:end|task_done:d1_field", 10, MusicLayer.Daily, 45f, true, true, 0f),
            ("graves", "cemetery_talk:start", "task_done:d1_graves", 10, MusicLayer.Story, 0f, true, true, 0f),                       // B05 day1 d1_graves (after she arrives)
            ("stargaze", "stargaze:start", "stargaze:end", 10, MusicLayer.Story, 0f, true, true, 0f),                                 // B06 day1 d1_stars (First Step). Q1: played ONCE under the lock "stargaze_song"; the end signal / loop are not used
            ("lunch", "lunch:seated", "task_done:d2_lunch", 10, MusicLayer.Story, 0f, true, true, 0f),                                 // B07 day2 d2_lunch: sat down .. lunch over
            ("fireside", "fireside:start", "fireside:end", 10, MusicLayer.Story, 0f, true, true, 0f),                                  // B08 day2 d2_fireside .. d2_leave
            ("investigation", "fireside:end", "task_done:d2_investigate|sfx:front_door", 10, MusicLayer.Story, 0f, true, true, 0f),   // B09 day2: she left .. note read / she is back
            ("gramophone", "study_gramophone:play", "study_gramophone:stop", 20, MusicLayer.Story, 0f, true, true, 0f),                // B09-S interface only: Yunfan's AudioSource plays the song; leave the clip empty
            ("tea_danger", "tea:offer", "tea:accepted|tea:expired|chase:start", 30, MusicLayer.Story, 0f, true, true, 0f),            // B10 d3 danger tea: offered -> drunk / expired / chase
            ("chase", "chase:start", "chase:end", 40, MusicLayer.Story, 0f, true, true, 0f),                                           // B10 ChaseTask (tea chase and Chase 1)
            ("basement", "finale:gate_unlocked", "story:finale_enter", 50, MusicLayer.Story, 0f, true, true, 0f),                      // B11 old door: gate unlocked -> Finale entered
            // V1.0: Chase 1. AlarmPlayer raises alarm:loop_on when the alarm state starts (also after a load) and alarm:loop_off when it ends (old door
            // unlocked / Finale / Ending B). The alarm sounds alone for startDelay seconds, then the chase music fades in under its tail. A Chase 1
            // death is a retry (OnDied keeps this cue), so the farm music never comes back in between. Same clip as "chase": no restart when both are on.
            ("chase1", "alarm:loop_on", "alarm:loop_off", 45, MusicLayer.Story, 0f, true, true, 1.2f),
            // V1.0: Finale in two halves. First steps into the basement (Double Back) until the return door lights (FinaleController raises finale:deep
            // the first time the player is deeper than returnDoorLightZ, and again after every restart: the door is lit from the start then) ...
            ("basement_explore", "story:finale_enter", "finale:deep|story:finale_escaped|story:finale_returned|finale:give_up", 55, MusicLayer.Story, 0f, true, true, 0f),
            // ... then the underground escape (Nightmare Assembly Line) until the ending. A give-up / death restart keeps it.
            ("finale", "finale:deep", "story:finale_escaped|story:finale_returned", 60, MusicLayer.Story, 0f, true, true, 0f),   // B13 FinaleController -> ending
            // V1.0: Day 1 evening tea (day1 d1_tea emits tea_evening:start; the cue ends with the task) and Day 2 sheep care (day2 d2_sheep emits sheep_care:start)
            ("tea_evening", "tea_evening:start", "task_done:d1_tea", 10, MusicLayer.Story, 0f, true, true, 0f),
            ("sheep_care", "sheep_care:start", "task_done:d2_sheep", 10, MusicLayer.Story, 0f, true, true, 0f),
            // B12 Ending B reunion: short cue, plays once and then stays silent until the blackout (the Ending B song takes the lock there)
            ("reunion", "ending_b:welcome", "ending_b:blackout", 20, MusicLayer.Story, 0f, false, false, 0f),
            // P1: music box on every wake-up (Day 1 intro_wake emits wake:start; later mornings and a death wake raise player_awake). Daily layer,
            // above farm_work. It ends when the player leaves the bed, or when Kuri's wake-up lines are over; the 40 s hold is the safety net.
            ("wake_box", "wake:start|player_awake", "player_out_of_bed|task_done:intro_wake|task_done:react_good_morning", 20, MusicLayer.Daily, 40f, true, true, 0f),
            // P1: Ending A song, from the arrival in the Menu to the revealed Home (Menu music takes over; MenuSceneFlow raises both signals)
            ("ending_a", "ending_a:start", "ending_a:end", 70, MusicLayer.Story, 0f, true, true, 0f),
        };
    }
}
