using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// S2: music layers, low to high. A higher layer always wins; inside a layer the higher priority wins, then the newest.
    /// Exclusive is the Ending B song: it is not a cue, it is the lock of <see cref="MusicArbiter"/>.
    /// </summary>
    public enum MusicLayer { Daily = 0, Story = 1, Exclusive = 2 }

    /// <summary>
    /// S2 (pure logic of StoryBgmController): which cue should play, and the exclusive lock. While locked the cues are still
    /// recorded (they start, end and are cleared as usual) but nothing may switch; after the lock <see cref="Best"/> is the
    /// answer for NOW. Locking forgets every cue that was on before, so the music from before the lock never comes back.
    /// </summary>
    public sealed class MusicArbiter
    {
        sealed class Entry
        {
            public object Cue;
            public MusicLayer Layer;
            public int Priority;
            public bool Endless;
        }

        readonly List<Entry> on = new List<Entry>();   // in start order

        public string LockId { get; private set; }
        public bool Locked => LockId != null;

        /// <summary>False when another lock (or the same one) is already held, or the id is empty.</summary>
        public bool TryLock(string id)
        {
            if (string.IsNullOrEmpty(id) || Locked) return false;
            LockId = id;
            on.Clear();
            return true;
        }

        public bool Unlock(string id)
        {
            if (!Locked || LockId != id) return false;
            LockId = null;
            return true;
        }

        /// <summary>An endless cue (no end signal) is replaced by a cue of the same or a higher rank.</summary>
        public void Start(object cue, MusicLayer layer, int priority, bool endless)
        {
            on.RemoveAll(e => e.Cue == cue || (e.Endless && Rank(layer, priority, e) >= 0));
            on.Add(new Entry { Cue = cue, Layer = layer, Priority = priority, Endless = endless });
        }

        public bool End(object cue) => on.RemoveAll(e => e.Cue == cue) > 0;

        public bool IsOn(object cue) => on.Exists(e => e.Cue == cue);

        public void Clear() => on.Clear();

        /// <summary>The cue that should play (null = the daily music). The newest wins between equals.</summary>
        public object Best() => Best(null);

        /// <summary>S-C: the same, among the cues that may play now (<paramref name="eligible"/> null = all).</summary>
        public object Best(Func<object, bool> eligible)
        {
            Entry best = null;
            foreach (var e in on)
            {
                if (eligible != null && !eligible(e.Cue)) continue;
                if (best == null || Rank(e.Layer, e.Priority, best) >= 0) best = e;
            }
            return best?.Cue;
        }

        /// <summary>S-C: the cues that are on now (start order), for dropping the ones that may no longer play.</summary>
        public List<object> OnNow()
        {
            var list = new List<object>(on.Count);
            foreach (var e in on) list.Add(e.Cue);
            return list;
        }

        static int Rank(MusicLayer layer, int priority, Entry other) =>
            layer != other.Layer ? layer.CompareTo(other.Layer) : priority.CompareTo(other.Priority);
    }

    /// <summary>
    /// V03-B (hysteresis of the farm-work cue): a cue that has a hold time is kept alive by every matching start signal and ends by
    /// itself after that many real seconds without one. A repeated start signal (every hoe swing) only moves the deadline: it never
    /// restarts the music, because the cue is already the best one. Pure logic; time is passed in.
    /// </summary>
    public sealed class CueHold
    {
        readonly Dictionary<object, float> until = new Dictionary<object, float>();

        public IReadOnlyDictionary<object, float> Deadlines => until;

        public bool IsHeld(object cue) => until.ContainsKey(cue);

        /// <summary>A start signal arrived: the cue stays on until now + seconds (seconds &lt;= 0 = no hold, nothing recorded).</summary>
        public void Arm(object cue, float now, float seconds)
        {
            if (seconds > 0f) until[cue] = now + seconds;
        }

        public void Cancel(object cue) => until.Remove(cue);

        public void Clear() => until.Clear();

        /// <summary>The cues whose hold has run out (removed from the table).</summary>
        public List<object> TakeExpired(float now)
        {
            List<object> done = null;
            foreach (var kv in until)
                if (now >= kv.Value) (done ?? (done = new List<object>())).Add(kv.Key);
            if (done == null) return null;
            foreach (var cue in done) until.Remove(cue);
            return done;
        }
    }

    public enum ExclusiveStep
    {
        /// <summary>Nothing to do (not started, app suspended, or inside the grace time).</summary>
        Waiting,
        Playing,
        /// <summary>The source fell silent in the middle: un-pause it (never Play again).</summary>
        Resume,
        /// <summary>The clip reached its end.</summary>
        Finished,
        /// <summary>The clip never started, or was stopped from outside: release the lock.</summary>
        Lost,
    }

    /// <summary>
    /// S2 (pure logic): has the exclusive clip been played to its end? Judged only by the source's own progress
    /// (timeSamples / isPlaying), never by game time, so Time.timeScale, loads and long frames cannot end it early.
    /// A pause of the application or a lost focus is waited out.
    /// </summary>
    public sealed class ExclusivePlayback
    {
        /// <summary>Real seconds of silence in the middle of the clip before it counts as stopped from outside.</summary>
        public const float StallGrace = 1.5f;
        /// <summary>Real seconds a clip may take to start (a compressed clip that is still loading).</summary>
        public const float StartGrace = 10f;
        /// <summary>Last heard position this close to the end (seconds) = the clip has ended (a source reports 0 after its end).</summary>
        public const float EndWindow = 1f;

        int total, window, last;
        bool heard, resumed;
        float silent;

        public int LastSample => last;
        public bool Heard => heard;

        public void Begin(int totalSamples, int frequency)
        {
            total = totalSamples;
            window = (int)(EndWindow * frequency);
            last = 0;
            heard = resumed = false;
            silent = 0f;
        }

        /// <summary>realDelta = unscaled seconds since the last call (a long frame counts as 0.1 s at most).</summary>
        public ExclusiveStep Tick(bool isPlaying, int timeSamples, bool suspended, float realDelta)
        {
            if (isPlaying)
            {
                heard = true;
                resumed = false;
                silent = 0f;
                if (timeSamples > last) last = timeSamples;
                return timeSamples >= total - 1 ? ExclusiveStep.Finished : ExclusiveStep.Playing;
            }
            if (suspended) return ExclusiveStep.Waiting;
            if (heard && last >= total - window) return ExclusiveStep.Finished;
            silent += realDelta < 0.1f ? realDelta : 0.1f;
            if (silent >= (heard ? StallGrace : StartGrace)) return ExclusiveStep.Lost;
            if (!heard || resumed) return ExclusiveStep.Waiting;
            resumed = true;
            return ExclusiveStep.Resume;
        }
    }

    /// <summary>V1.0: which daily song fits now. Night beats the place; indoors is the safe default.</summary>
    public enum DailyKind { Indoor = 0, Outdoor = 1, Night = 2 }

    public static class DailyMusic
    {
        /// <summary>
        /// houseKnown = the scene has a confirmed house zone (without one nothing can tell indoors from outdoors, so everything stays
        /// "indoor" = the old single daily song). inside = the head is in the house zone (or another indoor zone).
        /// </summary>
        public static DailyKind Choose(bool night, bool houseKnown, bool inside) =>
            night ? DailyKind.Night : (houseKnown && !inside ? DailyKind.Outdoor : DailyKind.Indoor);

        /// <summary>
        /// Doorway settle delay applies only to Indoor &lt;-&gt; Outdoor; switching into or out of Night (e.g. waking up at 08:30
        /// or jumping past 19:00 / 06:00) takes effect immediately so the night track never leaks into morning.
        /// </summary>
        public static float SettleDelay(DailyKind current, DailyKind wish, float doorwayDelay) =>
            current == DailyKind.Night || wish == DailyKind.Night ? 0f : Math.Max(0f, doorwayDelay);
    }

    /// <summary>
    /// V1.0 (pure logic): a wish only becomes the accepted value after it held for the delay (a doorway crossed back and forth never
    /// switches the song). The first wish is accepted at once. A wish that flips back before the delay restarts the clock.
    /// </summary>
    public sealed class SettleValue
    {
        int accepted, pending;
        bool has;
        float since;

        public bool HasValue => has;
        public int Value => accepted;

        public int Step(int want, float now, float delay)
        {
            if (!has) { has = true; accepted = pending = want; since = now; return accepted; }
            if (want == accepted) { pending = want; since = now; return accepted; }
            if (want != pending) { pending = want; since = now; }
            if (now - since >= delay) { accepted = want; since = now; }
            return accepted;
        }

        public void Reset() { has = false; }
    }

    /// <summary>
    /// V1.0 (pure logic): who is speaking now. Every speaker (an NpcLinePlayer, the Menu presenter) holds one entry while its line plays;
    /// the music is ducked while any entry is alive plus a short tail (so two lines in a row never release in between). An entry that
    /// is never ended expires by itself (clip length + <see cref="FailSafe"/>), so an interrupted line cannot leave the music down.
    /// </summary>
    public sealed class VoiceDuck
    {
        public const float FailSafe = 3f;
        readonly Dictionary<int, float> until = new Dictionary<int, float>();
        readonly List<int> scratch = new List<int>();

        public int Count => until.Count;

        public void Begin(int speaker, float now, float clipSeconds)
        {
            float end = now + (clipSeconds > 0f ? clipSeconds : 0f) + FailSafe;
            until[speaker] = until.TryGetValue(speaker, out var old) && old > end ? old : end;
        }

        /// <summary>The speaker stopped (line finished, cut, component disabled): its entry ends now; the tail still applies.</summary>
        public void End(int speaker, float now)
        {
            if (until.ContainsKey(speaker)) until[speaker] = now;
        }

        public void Clear() => until.Clear();

        public bool Active(float now, float tail)
        {
            bool any = false;
            scratch.Clear();
            foreach (var kv in until)
            {
                if (now < kv.Value + tail) any = true;
                else scratch.Add(kv.Key);
            }
            foreach (int id in scratch) until.Remove(id);
            return any;
        }
    }

    /// <summary>V1.0 (pure logic): the ducking curve. Attack and release have their own times; the gain never leaves [minGain, 1].</summary>
    public static class DuckMath
    {
        public static float DbToGain(float db) => (float)Math.Pow(10.0, -Math.Max(0f, db) / 20.0);

        public static float Step(float gain, bool ducked, float minGain, float dt, float attackSeconds, float releaseSeconds)
        {
            minGain = Math.Min(1f, Math.Max(0f, minGain));
            float target = ducked ? minGain : 1f;
            float span = 1f - minGain;
            if (span <= 0f) return 1f;
            float seconds = target < gain ? attackSeconds : releaseSeconds;
            float step = dt * span / Math.Max(0.01f, seconds);
            float next = gain < target ? Math.Min(target, gain + step) : Math.Max(target, gain - step);
            return Math.Min(1f, Math.Max(minGain, next));
        }
    }

    /// <summary>V1.0 (pure logic): a cue whose start waits a while after its signal (the alarm is heard alone before the chase music).</summary>
    public sealed class DelayedStarts
    {
        readonly Dictionary<object, float> due = new Dictionary<object, float>();
        public IReadOnlyDictionary<object, float> Deadlines => due;
        public int Count => due.Count;
        public bool Has(object cue) => due.ContainsKey(cue);

        /// <summary>A second signal for a cue that already waits keeps the earlier moment.</summary>
        public void Schedule(object cue, float at)
        {
            if (!due.ContainsKey(cue)) due[cue] = at;
        }

        public void Cancel(object cue) => due.Remove(cue);
        public void Clear() => due.Clear();

        public List<object> TakeDue(float now)
        {
            List<object> done = null;
            foreach (var kv in due)
                if (now >= kv.Value) (done ?? (done = new List<object>())).Add(kv.Key);
            if (done == null) return null;
            foreach (var cue in done) due.Remove(cue);
            return done;
        }
    }

    /// <summary>
    /// Q1 (Day 1 hand-over): the names and signals of the two special Day 1 cues. Matching is by CUE NAME (the scene's cue table is not
    /// edited): "farm_work" is sustained from its farm_work:start (only day1 d1_field emits it) until stargaze:start, "stargaze" is the
    /// song that plays once and to its natural end (an exclusive lock that still ducks for voices).
    /// </summary>
    public static class Day1Music
    {
        public const string FarmWorkCue = "farm_work", StargazeCue = "stargaze";
        public const string SustainStartSignal = "farm_work:start";
        public const string SustainReleaseSignal = "stargaze:start";
        public const string SleepStartSignal = "sleep:start", AwakeSignal = "player_awake";
        /// <summary>Lock id of the First Step song (Ending B uses its own id, so the two never mix).</summary>
        public const string StargazeLockId = "stargaze_song";

        /// <summary>U-F: the graves song (B05) is sustained too: from cemetery_talk:start through the walk to the stargazing spot and her lying down, until stargaze:start.</summary>
        public const string GravesCue = "graves", GravesStartSignal = "cemetery_talk:start";

        public static bool IsSustainStart(string cueName, string signal) =>
            (cueName == FarmWorkCue && signal == SustainStartSignal) || (cueName == GravesCue && signal == GravesStartSignal);
        public static bool IsSongCue(string cueName) => cueName == StargazeCue;
        /// <summary>Falling asleep / waking up (the sleep transition adds the day in between) drops the sustained cue and the unfinished song.</summary>
        public static bool IsDropSignal(string signal) => signal == SleepStartSignal || signal == AwakeSignal;
    }

    /// <summary>
    /// Q1 (pure logic): one cue that stays on until an explicit release. While sustained, its end signals and its hold time cannot end it
    /// (a higher cue may still cover it: the arbiter keeps it on, so it comes back when the higher one ends). With
    /// "resume after override" off, a sustained cue that is no longer the best one is dropped instead.
    /// </summary>
    public sealed class CueSustain
    {
        object cue;

        public bool Active => cue != null;
        public object Cue => cue;
        public bool Holds(object c) => cue != null && ReferenceEquals(cue, c);
        public void Begin(object c) => cue = c;
        public void Clear() => cue = null;

        /// <summary>An end signal / expired hold may end the cue only when it is not sustained (or the signal is the release).</summary>
        public bool MayEnd(object c, bool isRelease) => !Holds(c) || isRelease;

        /// <summary>True when the sustained cue lost to another cue and must be forgotten (resumeAfterOverride off).</summary>
        public bool ShouldDrop(object best, bool resumeAfterOverride) => cue != null && !resumeAfterOverride && !ReferenceEquals(best, cue);
    }

    /// <summary>
    /// R2-A (pure logic): the daytime OUTDOOR song per day, as a data table (StoryBgmController.outdoorByDay mirrors it): a row with the exact
    /// day wins, every other day uses the old default outdoor song. Day 1 = the farm-guide song (Daoxiang; the licence may force a swap: only
    /// that one row changes), Day 2 = the farm-care song, Day 3+ = the old default. Night, the stargazing song and story cues keep their
    /// priority: this only picks the daily song of the "outdoors" kind.
    /// </summary>
    public static class OutdoorDayTable
    {
        public const int Day1 = 1, Day2 = 2;
        /// <summary>Cue whose clip fills Day 2 when the table has no row for it (provisional: the author has not confirmed the Day 2 song yet).</summary>
        public const string Day2FallbackCue = "sheep_care";

        /// <summary>Index of the row for exactly this day (-1 = none: the default outdoor song).</summary>
        public static int RowFor(IList<int> rowDays, int day)
        {
            if (rowDays == null) return -1;
            for (int i = 0; i < rowDays.Count; i++) if (rowDays[i] == day) return i;
            return -1;
        }

        /// <summary>Days listed in "2" or "2|3" (alternatives separated by '|' or ','); bad tokens are ignored.</summary>
        public static bool DayListed(string list, int day)
        {
            if (string.IsNullOrWhiteSpace(list)) return false;
            foreach (string token in list.Split('|', ','))
                if (int.TryParse(token.Trim(), out int d) && d == day) return true;
            return false;
        }
    }

    /// <summary>
    /// R2-A (pure logic): "plays until the outdoor segment of the day ends". On a sticky day the first time the head is outdoors in the
    /// daytime the outdoor song is latched: walking back into the house keeps it (a doorway never switches the song), until the night
    /// song takes over or the day changes. Other days are not touched.
    /// </summary>
    public sealed class OutdoorLatch
    {
        bool latched;
        int day = -1;

        public bool Latched => latched;

        public DailyKind Apply(DailyKind wish, int currentDay, bool stickyDay)
        {
            if (currentDay != day) { day = currentDay; latched = false; }
            if (!stickyDay || wish == DailyKind.Night) { latched = false; return wish; }
            if (wish == DailyKind.Outdoor) latched = true;
            return latched ? DailyKind.Outdoor : wish;
        }

        public void Reset() { latched = false; day = -1; }
    }

    /// <summary>
    /// R2-F (pure logic): music of the places that must sound on ANY day. The basement song plays whenever the head is in the "basement" zone,
    /// the study song in the "study" zone; both end when the head leaves, and the music of the normal priorities comes back. The zone
    /// signals are raised by NpcDirector (enter:&lt;zone&gt; / exit:&lt;zone&gt;). The day is deliberately NOT a condition.
    /// Priorities (Story layer): study 15 (above the plain story cues, below the gramophone 20), basement 35 (above the dangerous tea 30,
    /// below the chase 40 / 45 and the Finale cues).
    /// </summary>
    public static class ZoneBgm
    {
        public struct Spec
        {
            public string CueName, ZoneId, SourceCue;
            public int Priority;
            /// <summary>Real seconds the start waits (the end signals cancel it).</summary>
            public float Delay;
            /// <summary>Extra end signal(s), '|' separated.</summary>
            public string EndExtra;
            /// <summary>The cue stays out while Yunfan's study gramophone plays its own song.</summary>
            public bool YieldsToGramophone;
            /// <summary>S-E: the cue may start on this day only (0 = any day). The study song (Sleep) is the Day 2 night investigation's music.</summary>
            public int OnlyDay;
        }

        public const string BasementCue = "zone_basement", StudyCue = "zone_study";

        public static readonly Spec[] Specs =
        {
            new Spec { CueName = BasementCue, ZoneId = "basement", SourceCue = "basement_explore", Priority = 35, Delay = 0f, EndExtra = "" },
            new Spec { CueName = StudyCue,    ZoneId = "study",    SourceCue = "investigation",    Priority = 15, Delay = 0.6f, EndExtra = "study_gramophone:play", YieldsToGramophone = true, OnlyDay = 2 },
        };

        public static string StartSignal(Spec s) => "enter:" + s.ZoneId;
        public static string EndSignal(Spec s) => "exit:" + s.ZoneId + (string.IsNullOrEmpty(s.EndExtra) ? "" : "|" + s.EndExtra);

        /// <summary>The zone cue a signal starts. The basement plays on any day; the study song only on its day (S-E: Day 2).</summary>
        public static bool TryFind(string signal, int day, out Spec spec)
        {
            foreach (var s in Specs)
                if (signal == StartSignal(s) && (s.OnlyDay == 0 || s.OnlyDay == day)) { spec = s; return true; }
            spec = default;
            return false;
        }

        /// <summary>S-E: may this cue (by name) start on this day? Non-zone cues: always.</summary>
        public static bool DayAllows(string cueName, int day)
        {
            foreach (var s in Specs) if (s.CueName == cueName) return s.OnlyDay == 0 || s.OnlyDay == day;
            return true;
        }

        public static bool IsSuppressed(string cueName, bool gramophoneOn)
        {
            if (!gramophoneOn) return false;
            foreach (var s in Specs) if (s.CueName == cueName) return s.YieldsToGramophone;
            return false;
        }
    }

    /// <summary>
    /// S-C: the three music tiers of the author's priority list, high to low: Scene (stargazing, study, basement, fireside talk: the
    /// song of a place / a scene) &gt; Story (every other cue; unchanged) &gt; Daytime (the general daytime outdoor songs: Day 1 Daoxiang =
    /// farm_work, Day 2 guardian song = sheep_care, Day 3+ default). The night ambient song is the daily music, so it sits below every
    /// cue that may play at night and above every daytime cue (those may not play at night at all).
    /// </summary>
    public enum MusicTier { Daytime = 0, Story = 1, Scene = 2 }

    /// <summary>S-C (pure logic of StoryBgmController): tiers, night eligibility, crossfade length, the switch log line.</summary>
    public static class MusicPriority
    {
        public const string FiresideCue = "fireside", GramophoneCue = "gramophone", SheepCareCue = "sheep_care";
        /// <summary>Scene-specific songs (by cue name; the scene's cue table is not edited).</summary>
        public static readonly string[] SceneCues = { Day1Music.StargazeCue, FiresideCue, ZoneBgm.StudyCue, ZoneBgm.BasementCue, GramophoneCue };
        /// <summary>Daytime outdoor songs played as cues (the daily outdoor song itself is chosen by the clock and is never a night song).</summary>
        public static readonly string[] DaytimeCues = { Day1Music.FarmWorkCue, SheepCareCue };
        /// <summary>A switch between two songs is a real crossfade of this length (s): the new one fades in while the old one fades out.</summary>
        public const float MinCrossfade = 2f, MaxCrossfade = 3f;

        public static MusicTier TierOf(string cueName)
        {
            if (cueName == null) return MusicTier.Story;
            if (Array.IndexOf(SceneCues, cueName) >= 0) return MusicTier.Scene;
            if (Array.IndexOf(DaytimeCues, cueName) >= 0) return MusicTier.Daytime;
            return MusicTier.Story;
        }

        /// <summary>
        /// May this cue play now? At night (the existing night hours of StoryBgmController) a daytime cue may neither start nor come back.
        /// The one exception is the Day 1 Daoxiang while it is sustained (farm_work:start .. stargaze:start): it plays up to the moment the
        /// stargazing starts (<paramref name="sustainedDay1"/>).
        /// </summary>
        public static bool Eligible(string cueName, bool night, bool sustainedDay1) =>
            !(night && TierOf(cueName) == MusicTier.Daytime && !sustainedDay1);

        /// <summary>The crossfade length used for a switch (the configured value, kept inside 2-3 s).</summary>
        public static float Crossfade(float configured) =>
            float.IsNaN(configured) ? MinCrossfade : Math.Min(MaxCrossfade, Math.Max(MinCrossfade, configured));

        /// <summary>One line per switch (development builds): old cue, new cue, reason, tier / priority.</summary>
        public static string SwitchLine(string oldName, string newName, string reason, string tier, MusicLayer layer, int priority, bool night, float fade) =>
            $"[BGM] switch '{oldName ?? "-"}' -> '{newName ?? "-"}' ({reason ?? "re-evaluated"}; tier {tier}, layer {layer}, priority {priority}, {(night ? "night" : "day")}, crossfade {fade:0.#} s)";

        /// <summary>
        /// Pure-logic priority check: Exclusive lock &gt; Scene/Story/eligible Daily cue &gt; Menu &gt; Night &gt; Daytime Outdoor &gt; Indoor.
        /// True when the night track must be silenced/suppressed (another track owns output or it is no longer night).
        /// </summary>
        public static bool ShouldSuppressNight(bool exclusiveLocked, bool hasActiveCue, bool menuMode, bool isNight) =>
            exclusiveLocked || hasActiveCue || menuMode || !isNight;

        /// <summary>Pure-logic resolver describing the winning BGM source right now (for priority and override verification).</summary>
        public static string ResolveOwner(bool exclusiveLocked, string exclusiveId, string bestEligibleCue, bool menuMode, DailyKind dailyKind)
        {
            if (exclusiveLocked) return "exclusive:" + (exclusiveId ?? "");
            if (!string.IsNullOrEmpty(bestEligibleCue)) return "cue:" + bestEligibleCue;
            if (menuMode) return "menu";
            return dailyKind == DailyKind.Night ? "daily:night" : dailyKind == DailyKind.Outdoor ? "daily:outdoor" : "daily:indoor";
        }
    }

    /// <summary>V1.0 (pure logic): the front-gate alarm is heard alone for a moment, then fades away while the chase music takes over.</summary>
    public static class AlarmEnvelope
    {
        /// <summary>Level (0..1 of the alarm volume) <paramref name="t"/> seconds after the alarm started.</summary>
        public static float Level(float t, float soloSeconds, float fadeSeconds, float tailLevel)
        {
            tailLevel = Math.Min(1f, Math.Max(0f, tailLevel));
            if (t <= soloSeconds) return 1f;
            if (fadeSeconds <= 0f || t >= soloSeconds + fadeSeconds) return tailLevel;
            float k = (t - soloSeconds) / fadeSeconds;
            return 1f + (tailLevel - 1f) * k;
        }
    }
}
