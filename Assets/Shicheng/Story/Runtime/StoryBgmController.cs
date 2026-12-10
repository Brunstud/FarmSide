using System;
using System.Collections.Generic;
using FarmSide.Story.Identity;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// I-C: story-driven background music. Put it on the same object as Main's BGM_Player (a plain looping AudioSource; this
    /// component does not depend on any BGM_Player class). That AudioSource is one of two channels (the second is created next to
    /// it for the crossfade); the music volume slider in the mixer ("Music" group) is untouched, volumes here are the AudioSource volumes.
    ///   default music  = defaultClip / defaultVolume (empty clip = whatever the AudioSource already plays)
    ///   cue            = a clip that fades in on its startSignal and, on its endSignal, fades back to the default (or to the next cue that is
    ///                    still on). Signals use the SignalPattern syntax: '*' wildcard, 'a|b' alternatives. A cue without endSignal stays on
    ///                    until a cue with the same or higher priority starts. A cue with a lower priority than the playing one is remembered
    ///                    (it plays when the higher one ends) but never interrupts it.
    ///   layers (S2)    = the exclusive song (Ending B lock) > Story cues (Finale / chase / fixed story) > Daily cues (farm work) > the daily
    ///                    music (defaultClip, or nightClip in the night hours). Priority decides inside a layer.
    ///   daily music (V1.0) = night (nightClip, from nightFrom) > daytime outdoors (outdoorClip = the farm-guide song, when the head is outside the
    ///                    confirmed "farmhouse" StoryZone) > daytime indoors (defaultClip). The choice must hold ambientSettleSeconds before it switches
    ///                    and crossfades over ambientCrossfadeSeconds; an identical clip is never restarted.
    ///   Day 1 (Q1)     = cue "farm_work" is sustained from farm_work:start to stargaze:start (CueSustain); cue "stargaze" is played once, to its natural end,
    ///                    under the exclusive lock "stargaze_song" (it still ducks for voices; the daily music fades in afterwards; sleep:start / player_awake drop it).
    ///   ducking (V1.0) = BeginVoice / EndVoice from every voice player; the normal music sinks duckDb (default 5) while any voice lives.
    ///   exclusive song = <see cref="PlayExclusiveOnce"/>: one clip, once, on one AudioSource. Until it has really ended nothing here may
    ///                    switch, stop, restart or seek it (P1: only <see cref="SetExclusiveDuck"/> lowers it, for the Ending B dialogue);
    ///                    cues, resets and clock changes are only remembered. Afterwards the music
    ///                    that fits NOW fades in (a cue that was on before the song is forgotten).
    ///   back to default on: death (DeathCoordinator.Died, except a Finale round), a scene unload (return to the menu / restart), any resetSignals match.
    ///   priority (S-C)  = scene songs (stargazing, study, basement, fireside) &gt; the other story cues &gt; the night song &gt; daytime songs. At night
    ///                    (nightFrom..dayFrom) a daytime cue (MusicPriority.DaytimeCues: farm_work = Day 1 Daoxiang, sheep_care = Day 2) may not
    ///                    start, is dropped when the night begins and never comes back in the night; only the sustained Day 1 Daoxiang plays on
    ///                    until stargaze:start. Every switch is a crossfade of 2-3 s (MusicPriority.Crossfade) and is logged once (development
    ///                    builds): old cue, new cue, reason, tier / priority.
    /// Cues without a clip are ignored. Signals come from StoryBus (GameEvents); nothing here raises signals.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class StoryBgmController : MonoBehaviour
    {
        [Serializable]
        public class Cue
        {
            public string name;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.25f;
            public bool loop = true;
            [Tooltip("Signal that turns the cue on (wildcard '*' and alternatives 'a|b' allowed).")]
            public string startSignal;
            [Tooltip("Signal that turns the cue off. Empty = the cue is replaced by the next cue of the same or higher priority (or a reset).")]
            public string endSignal;
            [Tooltip("The higher cue wins. A lower cue never interrupts a higher one.")]
            public int priority;
            [Tooltip("S2: Story = Finale / chase / fixed story music (beats every Daily cue). Daily = farm work and the like.")]
            public MusicLayer layer = MusicLayer.Story;
            [Tooltip("V1.0: the cue starts this many real seconds after its start signal (the front-gate alarm is heard alone first). " +
                     "Its end signal cancels a start that still waits. 0 = at once.")]
            public float startDelay;
            [Tooltip("Seconds to fade in; negative = use Crossfade Seconds.")]
            public float fadeIn = -1f;
            [Tooltip("Seconds to fade out when this cue is left; negative = use Crossfade Seconds.")]
            public float fadeOut = -1f;
            [Tooltip("When the cue ends: fade back to the default music (on). Off = the cue's music simply keeps playing until another cue starts or a reset.")]
            public bool restoreDefaultOnEnd = true;
            [Tooltip("V03-B hysteresis: > 0 = every start signal keeps the cue alive for this many real seconds; it ends by itself when none arrives " +
                     "(farm work: many hoe swings = one song, never restarted). 0 = off.")]
            public float holdSeconds;
        }

        /// <summary>R2-A: one row of the daytime outdoor song table (exact day). Change the clip of a row to swap that day's song.</summary>
        [Serializable]
        public class OutdoorDaySong
        {
            [Min(1)] public int day = 1;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.25f;
        }

        [Header("Player")]
        [Tooltip("Off = this component does nothing and the AudioSource is left alone (use it if another script owns the player).")]
        public bool takeOverPlayer = true;
        [Tooltip("Only react to cues while the formal story (Day 1-3+) is running; Menu / Sandbox / Farm Life keep the default music.")]
        public bool onlyInStory;

        [Header("Default music")]
        [Tooltip("Empty = keep the clip the AudioSource already has.")]
        public AudioClip defaultClip;
        [Range(0f, 1f)] public float defaultVolume = 0.25f;
        [Tooltip("S2: daily music in the night hours. Empty = the default music all day.")]
        public AudioClip nightClip;
        [Range(0f, 1f)] public float nightVolume = 0.25f;
        [Range(0f, 24f)] public float nightFrom = 19f;
        [Range(0f, 24f)] public float dayFrom = 6f;
        [Tooltip("P1 (B01): the Menu music. Plays while MenuMode is on (MenuSceneFlow.Mode == Menu), under every cue. P2: MenuSceneFlow overwrites it at runtime " +
                 "(MenuConfig: Initial = MakenCat, Revealed = the Ending A song) through SetMenuMusic; this field is only the fallback. " +
                 "Empty = the daily music also plays in the Menu (after a short wait for the Menu to load).")]
        public AudioClip menuClip;
        [Range(0f, 1f)] public float menuVolume = 0.25f;

        [Header("Daytime outdoors (V1.0)")]
        [Tooltip("The farm-guide song, also the default music outside the farmhouse in the daytime (same clip as the farm_work cue, no copy). " +
                 "Empty = the daytime indoor music plays outdoors too.")]
        public AudioClip outdoorClip;
        [Range(0f, 1f)] public float outdoorVolume = 0.25f;
        [Tooltip("On = outdoors plays 'Farm Work Alt' (Carefree, instrumental) instead of 'Outdoor Clip'. Rebind BGM keeps the farm_work cue in step.")]
        public bool outdoorUsesAlt;
        [Tooltip("R2-A: the outdoor song per day (daytime, outside the farmhouse). A row with the exact day wins; any other day uses 'Outdoor Clip' (Day 3+ = the old default). " +
                 "Missing rows are filled at run time: Day 1 = Outdoor Clip (Daoxiang: when the licence forces a swap, change only this row), Day 2 = the clip of cue 'sheep_care' (PROVISIONAL, not confirmed by the author).")]
        public List<OutdoorDaySong> outdoorByDay = new List<OutdoorDaySong>();
        [Tooltip("R2-A: days whose outdoor song, once started outside, stays on when she walks back into the house, until the night song or the next day ('2' = Day 2; '2|3' = several).")]
        public string stickyOutdoorDays = "2";
        [Tooltip("Story zone id of the whole farmhouse (a confirmed StoryZone covering every room, floor to ceiling). Without a confirmed zone of " +
                 "this id the scene cannot tell indoors from outdoors and the daytime indoor music plays everywhere (the old behaviour).")]
        public string houseZoneId = "farmhouse";
        [Tooltip("More zones that count as indoors (alternatives separated by '|'), e.g. rooms that stick out of the house zone.")]
        public string extraIndoorZoneIds = "bedroom|study|basement";
        [Tooltip("The indoor / outdoor / night choice must hold this long before the music changes (a doorway crossed back and forth never switches).")]
        [Min(0f)] public float ambientSettleSeconds = 0.8f;
        [Tooltip("Crossfade between the daytime indoor, outdoor and night songs (a real switch only; the same clip is never restarted).")]
        [Min(0.01f)] public float ambientCrossfadeSeconds = 2.5f;

        [Header("Spare clips (P1; no cue plays them)")]
        [Tooltip("Alternative farm-guide song (Carefree). Used outdoors when 'Outdoor Uses Alt' is on; otherwise drag it into the farm_work cue to switch.")]
        public AudioClip farmWorkAlt;
        [Tooltip("B09-S: the study gramophone song (Catch You Now). The study's local 3-D AudioSource plays it (Yunfan); the 'gramophone' cue stays without a clip so it never becomes global music.")]
        public AudioClip gramophoneClip;

        [Header("Cues")]
        public List<Cue> cues = new List<Cue>();
        [Tooltip("Extra signals (SignalPattern) that send the music back to the default, e.g. a menu-return signal.")]
        public string resetSignals = "";

        [Header("Day 1 hand-over (Q1)")]
        [Tooltip("Day 1: the farm-work song (cue farm_work) plays from farm_work:start (field lesson) until stargaze:start, no matter how the task or the " +
                 "hold time goes. A higher cue (graves ...) may cover it; On = the song comes back afterwards, Off = it is dropped once covered.")]
        public bool farmWorkResumeAfterOverride = true;
        [Tooltip("Seconds the daily music fades in after the stargazing song ended by itself.")]
        [Min(0.01f)] public float afterSongFadeInSeconds = 2f;
        [Tooltip("Seconds the unfinished stargazing song fades out when the player falls asleep / a new day starts (it is dropped).")]
        [Min(0.01f)] public float songDropFadeSeconds = 1.5f;

        [Header("Global")]
        [Min(0.01f)] public float crossfadeSeconds = 1.5f;
        [Tooltip("Multiplied into every volume (for a music volume slider later).")]
        [Range(0f, 1f)] public float musicVolumeMultiplier = 1f;

        public static StoryBgmController Instance { get; private set; }

        /// <summary>P1: set by MenuSceneFlow (Mode == Menu). Static, so the order of Awake / Start between the two never matters.</summary>
        public static bool MenuMode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { MenuMode = false; ExternalMusic = false; voiceDuck.Clear(); }

        /// <summary>
        /// R2-C: another music source (the living-room radio the player switched on) is audible: the BGM fades out over <see cref="externalFadeSeconds"/>
        /// (it keeps playing silently, so it comes back at the same place) and returns when this is cleared. Static, set by LivingRoomAmbience.
        /// </summary>
        public static bool ExternalMusic;

        /// <summary>The cue that is playing now (null = the default music).</summary>
        public Cue Current => current;

        sealed class Channel
        {
            public AudioSource Source;
            public float Level, Target, Seconds = 1f, ClipVolume = 0.25f;
            public bool Heard;
            /// <summary>P2: the clip volume this channel glides to (negative = none). The clip itself keeps playing.</summary>
            public float ClipTarget = -1f, VolumeStep;

            public void GlideTo(float volume, float seconds)
            {
                ClipTarget = volume;
                VolumeStep = Mathf.Abs(volume - ClipVolume) / Mathf.Max(0.01f, seconds);
            }
        }

        Channel a, b, active;
        Cue current;
        readonly OutdoorLatch outdoorLatch = new OutdoorLatch();   // R2-A
        float externalGain = 1f;                                    // R2-C
        bool gramophoneOn;                                          // R2-F: Yunfan's gramophone plays in the study (the study zone cue stays out)
        readonly MusicArbiter arbiter = new MusicArbiter();
        readonly ExclusivePlayback exclusivePlayback = new ExclusivePlayback();
        readonly CueHold holds = new CueHold();
        readonly DelayedStarts delayedStarts = new DelayedStarts();
        readonly CueSustain sustain = new CueSustain();   // Q1: the Day 1 farm-work cue
        float nextFadeIn = -1f, nextFadeOut = -1f;         // Q1: one-shot overrides, used by the next SwitchTo
        readonly SettleValue dailySettle = new SettleValue();
        Channel exclusive;                 // the channel of the exclusive song while its lock is held
        bool appPaused, appUnfocused;
        AudioClip resolvedDefault;
        float resolvedVolume, nextDailyCheck;
        bool ready, warnedEmpty;
        NpcDirector director;
        float nextDirectorScan;

        // ------------------------------------------------------------------ setup

        void Reset()
        {
            var src = GetComponent<AudioSource>();
            if (src == null) return;
            defaultClip = src.clip;
            defaultVolume = src.volume;
        }

        void Awake()
        {
            Instance = this;
            if (!takeOverPlayer) return;
            var src = GetComponent<AudioSource>();
            if (src == null) { Debug.LogWarning("[BGM] StoryBgmController needs an AudioSource on the same object.", this); return; }

            resolvedDefault = defaultClip != null ? defaultClip : src.clip;
            // P2: the scene's Play On Awake must not start the default music before we know whether this is the Menu (Start decides).
            src.playOnAwake = false;
            if (src.isPlaying) src.Stop();
            resolvedVolume = defaultVolume;
            a = new Channel { Source = src };
            var second = new GameObject("StoryBgm_B");
            second.transform.SetParent(transform, false);
            var src2 = second.AddComponent<AudioSource>();
            src2.playOnAwake = false;
            b = new Channel { Source = src2 };
            CopySettings(src, src2);
            src.loop = true;
            active = a;
            ready = true;
            FillOutdoorTable();
            EnsureZoneCues();
        }

        void Start()
        {
            if (!ready) return;
            var src = a.Source;
            if (MenuMode)
            {
                // P2: the game opens in the Menu (MenuMode is set before the first Start): the default music never starts. The Menu layer
                // (SetMenuMusic, called when the Menu scene is active) fades in the Menu song; menuWaitUntil is the safety net.
                src.Stop();
                src.clip = null;
                menuWaitUntil = Time.unscaledTime + MenuLoadWaitSeconds;
                a.Level = a.Target = 1f;
                a.ClipVolume = resolvedVolume;
                return;
            }
            wasNight = IsNightNow();
            UpdateDailyKind();   // V1.0: a night start already begins with the night song's kind
            var startClip = Daily(out float startVolume);
            if (startClip == null) { startClip = resolvedDefault; startVolume = resolvedVolume; }
            if (startClip != null && (src.clip != startClip || !src.isPlaying))
            {
                src.clip = startClip;
                src.Play();
            }
            a.Level = a.Target = 1f;
            a.ClipVolume = startVolume;
            Apply(a);
        }

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
            DeathCoordinator.Died += OnDied;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            DeathCoordinator.Died -= OnDied;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Output group, spatial setup and priority follow the main player (the mixer group is assigned at runtime by MenuSceneFlow).</summary>
        static void CopySettings(AudioSource from, AudioSource to)
        {
            to.outputAudioMixerGroup = from.outputAudioMixerGroup;
            to.spatialBlend = from.spatialBlend;
            to.priority = from.priority;
            to.bypassEffects = from.bypassEffects;
            to.bypassListenerEffects = from.bypassListenerEffects;
            to.bypassReverbZones = from.bypassReverbZones;
            to.ignoreListenerPause = from.ignoreListenerPause;
            to.pitch = from.pitch;
        }

        // ------------------------------------------------------------------ signals

        void OnSignal(string signal)
        {
            if (!ready || string.IsNullOrEmpty(signal)) return;
            if (!string.IsNullOrEmpty(resetSignals) && SignalPattern.Match(resetSignals, signal)) { ResetToDefault("reset signal '" + signal + "'"); return; }
            if (signal == StudyGramophoneTrigger.SignalPlay) gramophoneOn = true;
            else if (signal == StudyGramophoneTrigger.SignalStop) gramophoneOn = false;
            bool changed = false;
            string why = $"signal '{signal}'";
            // B: night <-> day jumps (sleep / awake / day tick / day start) settle immediately so the night track never leaks into morning
            if (Day1Music.IsDropSignal(signal) || signal.StartsWith(DayService.SignalPrefix, StringComparison.Ordinal) || signal.StartsWith("day_start:", StringComparison.Ordinal))
            {
                wasNight = IsNightNow();
                UpdateDailyKind();
                if (!IsNightNow() && nightClip != null && active != null && active.Source != null && active.Source.clip == nightClip)
                    changed = true;
            }
            // Q1: sleeping / a new day drops the sustained farm-work song and an unfinished stargazing song (nothing is carried into Day 2)
            if (Day1Music.IsDropSignal(signal)) changed |= DropDay1Music();
            // Q1: stargaze:start hands the sustained farm-work song over (it fades out with its own fadeOut / the crossfade time)
            if (sustain.Active && signal == Day1Music.SustainReleaseSignal)
            {
                var sustained = (Cue)sustain.Cue;
                sustain.Clear();
                holds.Cancel(sustained);
                if (arbiter.End(sustained)) { OnEnded(sustained); changed = true; }
            }
            // ends first, so a signal that ends one cue and starts the next (story:finale_enter) hands over cleanly
            foreach (var cue in cues)
            {
                if (cue == null || string.IsNullOrEmpty(cue.endSignal) || !SignalPattern.Match(cue.endSignal, signal)) continue;
                if (!sustain.MayEnd(cue, false)) continue;   // Q1: a sustained cue ignores its end signals (task_done:d1_field ...)
                delayedStarts.Cancel(cue);   // V1.0: a start that still waits is dropped by the end signal
                if (arbiter.End(cue)) { holds.Cancel(cue); OnEnded(cue); changed = true; }
            }
            foreach (var cue in cues)
            {
                if (cue == null || string.IsNullOrEmpty(cue.startSignal) || !SignalPattern.Match(cue.startSignal, signal)) continue;
                if (cue.clip == null) { WarnEmpty(cue); continue; }
                if (onlyInStory && !InStory()) continue;
                // Q1: First Step plays once, to its natural end, as a lock (its end signal is not used)
                if (Day1Music.IsSongCue(cue.name)) { StartStargazeSong(cue); continue; }
                if (ZoneBgm.IsSuppressed(cue.name, gramophoneOn)) { BgmTrace($"cue '{cue.name}' ({signal}) held back: the study gramophone plays"); continue; }   // R2-F
                if (!ZoneBgm.DayAllows(cue.name, CurrentDay())) { BgmTrace($"cue '{cue.name}' ({signal}) refused: not its day (study song = Day 2 night only; from Day 3 the gramophone plays)"); continue; }   // S-E
                bool sustainStart = Day1Music.IsSustainStart(cue.name, signal) && !arbiter.Locked;
                // S-C: a daytime song may not start at night (the sustained Day 1 Daoxiang excepted)
                if (!MusicPriority.Eligible(cue.name, IsNightNow(), sustain.Holds(cue) || sustainStart)) { BgmTrace($"cue '{cue.name}' ({signal}) refused: a daytime song at night"); continue; }
                if (cue.startDelay > 0f && !arbiter.IsOn(cue)) { delayedStarts.Schedule(cue, Time.unscaledTime + cue.startDelay); continue; }
                if (sustainStart) { sustain.Begin(cue); holds.Cancel(cue); }
                if (StartCue(cue)) { changed = true; why = $"'{cue.name}' started by '{signal}'"; }
            }
            // Q1: with "resume after override" off a covered sustained cue is forgotten (the higher cue ends, the daily music returns)
            if (sustain.Active && sustain.ShouldDrop(arbiter.Best(), farmWorkResumeAfterOverride))
            {
                var covered = (Cue)sustain.Cue;
                sustain.Clear();
                arbiter.End(covered);
                changed = true;
            }
            if (changed) Evaluate(false, why);
        }

        bool StartCue(Cue cue)
        {
            // an endless cue is replaced by a cue of the same or higher priority
            arbiter.Start(cue, cue.layer, cue.priority, string.IsNullOrEmpty(cue.endSignal) && cue.holdSeconds <= 0f);
            if (!sustain.Holds(cue)) holds.Arm(cue, Time.unscaledTime, cue.holdSeconds);   // Q1: a sustained cue has no hold time
            return true;
        }

        // ------------------------------------------------------------------ Q1: Day 1 hand-over

        /// <summary>The song of the stargazing cue: once, to its natural end, fades in like a cue, still ducks for voices, then the daily music fades in over afterSongFadeInSeconds.</summary>
        void StartStargazeSong(Cue cue)
        {
            float fadeIn = cue.fadeIn >= 0f ? cue.fadeIn : MusicPriority.Crossfade(crossfadeSeconds);   // S-C: crossfades over the Daoxiang
            PlayExclusiveOnce(cue.clip, Day1Music.StargazeLockId, cue.volume, fadeIn, true, afterSongFadeInSeconds);
        }

        /// <summary>Sleep / a new day: forget the sustained cue and drop an unfinished stargazing song (it fades out over songDropFadeSeconds). True = something changed.</summary>
        bool DropDay1Music()
        {
            bool any = false;
            if (sustain.Active)
            {
                var sustained = (Cue)sustain.Cue;
                sustain.Clear();
                holds.Cancel(sustained);
                if (arbiter.End(sustained)) OnEnded(sustained);
                any = true;
            }
            if (IsExclusive(Day1Music.StargazeLockId))
            {
                ReleaseExclusive();
                nextFadeOut = songDropFadeSeconds;   // the song channel is still the active one: SwitchTo fades it out with this
                Debug.Log("[BGM] stargazing song dropped (sleep / new day).", this);
                any = true;
            }
            return any;
        }

        void OnEnded(Cue cue)
        {
            // a cue that is not allowed to fall back to the default keeps playing until something else starts (Evaluate handles it)
            if (cue == current && !cue.restoreDefaultOnEnd) lingering = true;
        }

        bool lingering;

        // a death inside the Finale is a round restart: the finale cue keeps its music (the others go back to the default).
        // V1.0: a Chase 1 death is a retry of the same chase (she goes out again from the checkpoint): the chase music stays, the farm music never returns in between.
        void OnDied(DeathCause cause, IdentityRecord record) { if (cause != DeathCause.Finale && cause != DeathCause.Chase1) ResetToDefault("death " + cause); }

        void OnSceneUnloaded(Scene scene)
        {
            voiceDuck.Clear();
            ResetToDefault($"scene '{scene.name}' unloaded");
        }

        internal void CaptureMusic(StorySaveData data)
        {
            data.hasMusic = ready;
            if (!ready) return;
            foreach (Cue cue in arbiter.OnNow()) data.musicCues.Add(cue.name);
            data.sustainedCue = (sustain.Cue as Cue)?.name;
            data.exclusiveSong = arbiter.LockId;
            data.songSample = active?.Source != null ? active.Source.timeSamples : 0;
            data.musicClip = active?.Source?.clip?.name;
            data.currentCue = current?.name;
            data.outdoorMusicLatched = outdoorLatch.Latched;
            foreach (var entry in holds.Deadlines)
                data.musicHolds.Add(new SaveCooldown { id = ((Cue)entry.Key).name, left = Mathf.Max(0f, entry.Value - Time.unscaledTime) });
            foreach (var entry in delayedStarts.Deadlines)
                data.musicDelays.Add(new SaveCooldown { id = ((Cue)entry.Key).name, left = Mathf.Max(0f, entry.Value - Time.unscaledTime) });
        }

        internal void RestoreMusic(StorySaveData data)
        {
            if (!ready) return;
            if (arbiter.Locked) ReleaseExclusive();
            outdoorLatch.Reset();
            if (data.outdoorMusicLatched) outdoorLatch.Apply(DailyKind.Outdoor, data.day, true);
            ReevaluateAfterJump("checkpoint");
            if (!data.hasMusic) return;
            if (data.exclusiveSong == Day1Music.StargazeLockId)
            {
                var song = cues.Find(c => c != null && Day1Music.IsSongCue(c.name));
                if (song != null) StartStargazeSong(song);
            }
            if (data.musicCues != null)
                foreach (var name in data.musicCues)
                {
                    var cue = FindCue(name);
                    if (cue == null) continue;
                    if (name == data.sustainedCue) sustain.Begin(cue);
                    StartCue(cue);
                }
            if (data.musicHolds != null)
                foreach (var entry in data.musicHolds)
                {
                    var cue = FindCue(entry.id);
                    if (cue != null) holds.Arm(cue, Time.unscaledTime, Mathf.Max(0.001f, entry.left));
                }
            if (data.musicDelays != null)
                foreach (var entry in data.musicDelays)
                {
                    var cue = FindCue(entry.id);
                    if (cue != null) delayedStarts.Schedule(cue, Time.unscaledTime + entry.left);
                }
            Evaluate(false, "restore checkpoint");
            if (!arbiter.Locked && current == null && !string.IsNullOrEmpty(data.currentCue))
            {
                var cue = FindCue(data.currentCue);
                if (cue != null) { SwitchTo(cue, "restore lingering cue"); lingering = true; }
            }
            if (active?.Source?.clip != null && active.Source.clip.name == data.musicClip)
                active.Source.timeSamples = Mathf.Clamp(data.songSample, 0, active.Source.clip.samples - 1);
        }

        public void ResetToDefault() => ResetToDefault("reset");

        /// <summary>
        /// U-E: the story was jumped to another beat (Story Debug Panel) and the clock with it. The old beat's music (sustained farm-work song,
        /// unfinished stargazing song, cues) is forgotten and the daily music is judged again at once for the new hour and place: night song
        /// &gt; outdoors &gt; indoors (V1.0 / Q6-C order), without the settle delay.
        /// </summary>
        public void ReevaluateAfterJump(string why)
        {
            if (!ready) return;
            DropDay1Music();
            voiceDuck.Clear();
            wasNight = IsNightNow();
            dailySettle.Reset();   // the first step after a reset is accepted at once
            UpdateDailyKind();
            ResetToDefault("story jump to '" + why + "'");
            nextDailyCheck = 0f;
        }

        void ResetToDefault(string why)
        {
            if (!ready) return;
            if (sustain.Active || current != null) BgmTrace($"reset to the daily music: {why} (cue '{(current != null ? current.name : "-")}', Day 1 sustain {(sustain.Active ? "dropped" : "off")})");
            arbiter.Clear();
            holds.Clear();
            delayedStarts.Clear();
            sustain.Clear();
            lingering = false;
            Evaluate(true, why);
        }

        // ------------------------------------------------------------------ choosing

        void Evaluate(bool forceDefault, string why = null)
        {
            if (arbiter.Locked) return;   // S2: the exclusive song; the request is remembered and judged again when it ends
            DropIneligible();
            var best = forceDefault ? null : (Cue)arbiter.Best(IsEligible);
            if (best == null && !forceDefault && lingering && current != null && IsEligible(current)) return;   // restoreDefaultOnEnd off: keep the music
            if (best != null) lingering = false;
            if (best == current && (best != null || IsDefaultPlaying())) return;
            SwitchTo(best, why);
        }

        /// <summary>S-C: may this cue play now (night rule; the sustained Day 1 Daoxiang plays on until stargaze:start).</summary>
        bool IsEligible(object cue) => cue is Cue c && MusicPriority.Eligible(c.name, IsNightNow(), sustain.Holds(c));

        /// <summary>S-C: at night the daytime cues are forgotten, so they can never come back in the night (nor the next morning).</summary>
        void DropIneligible()
        {
            if (!IsNightNow()) return;
            foreach (var o in arbiter.OnNow())
            {
                if (IsEligible(o)) continue;
                var cue = (Cue)o;
                arbiter.End(cue);
                holds.Cancel(cue);
                delayedStarts.Cancel(cue);
                BgmTrace($"cue '{cue.name}' dropped: a daytime song at night");
            }
        }

        bool wasNight;

        /// <summary>S-C: name of the daily song for the switch log.</summary>
        string DailyName(AudioClip clip = null)
        {
            if (clip == null) clip = active != null && active.Source != null ? active.Source.clip : null;
            var kind = (DailyKind)dailySettle.Value;
            return "daily:" + kind.ToString().ToLowerInvariant() + (clip != null ? ":" + clip.name : "");
        }

        /// <summary>S-C (development builds): one line per decision. Release builds: nothing.</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void BgmTrace(string message) => Debug.Log("[BGM] " + message, this);

        bool IsDefaultPlaying() => current == null && active != null && active.Target > 0f && active.Source.clip == Daily(out _);

        /// <summary>S2: the daily music that fits the clock NOW (the one place to extend with mode / region).</summary>
        AudioClip Daily(out float volume)
        {
            if (MenuMode)
            {
                if (menuLeaving) { volume = 0f; return null; }   // Start was pressed: the Menu song is fading out, nothing new starts
                if (menuClip != null) { volume = menuVolume; return menuClip; }
                if (Time.unscaledTime < menuWaitUntil) { volume = 0f; return null; }   // the Menu scene has not told us its song yet
            }
            // V1.0: the settled kind (see UpdateDailyKind): night > outdoors (daytime, outside the farmhouse) > indoors (the default clip)
            var kind = (DailyKind)dailySettle.Value;
            if (kind == DailyKind.Night && nightClip != null)
            {
                volume = nightVolume;
                return nightClip;
            }
            if (kind == DailyKind.Outdoor)
            {
                var outdoor = OutdoorSong(out float outdoorVol);
                if (outdoor != null)
                {
                    volume = outdoorVol;
                    return outdoor;
                }
            }
            volume = resolvedVolume;
            return resolvedDefault;
        }

        // ------------------------------------------------------------------ R2-A: outdoor song per day

        /// <summary>The story day (blackboard "day"; 1 when no director is there yet).</summary>
        int CurrentDay()
        {
            EnsureDirector();
            return director != null && director.Board != null ? director.Board.GetInt(SleepRules.DayKey, 1) : 1;
        }

        /// <summary>The daytime outdoor song of TODAY: the table row with exactly this day, else the old default outdoor song (null = none).</summary>
        AudioClip OutdoorSong(out float volume)
        {
            int day = CurrentDay();
            foreach (var row in outdoorByDay)
                if (row != null && row.day == day && row.clip != null) { volume = row.volume; return row.clip; }
            volume = outdoorVolume;
            return OutdoorClipNow;
        }

        bool HasOutdoorRow(int day)
        {
            foreach (var row in outdoorByDay)
                if (row != null && row.day == day && row.clip != null) return true;
            return false;
        }

        Cue FindCue(string cueName)
        {
            foreach (var cue in cues) if (cue != null && cue.name == cueName) return cue;
            return null;
        }

        /// <summary>Rows the scene did not fill: Day 1 = the farm-guide song, Day 2 = the farm-care cue's song (provisional). Nothing is written to the scene.</summary>
        void FillOutdoorTable()
        {
            if (!HasOutdoorRow(OutdoorDayTable.Day1) && outdoorClip != null)
                outdoorByDay.Add(new OutdoorDaySong { day = OutdoorDayTable.Day1, clip = outdoorClip, volume = outdoorVolume });
            if (!HasOutdoorRow(OutdoorDayTable.Day2))
            {
                var care = FindCue(OutdoorDayTable.Day2FallbackCue);
                if (care != null && care.clip != null)
                {
                    outdoorByDay.Add(new OutdoorDaySong { day = OutdoorDayTable.Day2, clip = care.clip, volume = outdoorVolume });
                    Debug.Log($"[BGM] outdoor song of Day 2 = '{care.clip.name}' (cue '{care.name}'; provisional, set the Day 2 row of Outdoor By Day to change it).", this);
                }
            }
        }

        // ------------------------------------------------------------------ R2-F: zone cues (basement / study, any day)

        /// <summary>
        /// Zone cues are built at run time from the cue table: the basement song plays whenever the head is in the "basement" zone, the study
        /// song in the "study" zone, on ANY day (not only in the Finale / on Day 2 night). Their clips are the ones of the existing cues
        /// (basement_explore / investigation), so nothing has to be dragged into the scene. A cue of the same name in the scene wins.
        /// </summary>
        void EnsureZoneCues()
        {
            foreach (var spec in ZoneBgm.Specs)
            {
                if (FindCue(spec.CueName) != null) continue;
                var source = FindCue(spec.SourceCue);
                if (source == null || source.clip == null)
                {
                    Debug.LogWarning($"[BGM] zone cue '{spec.CueName}' ({spec.ZoneId}) is off: the source cue '{spec.SourceCue}' has no clip (run FarmSide/Tools/Audio/Rebind BGM).", this);
                    continue;
                }
                cues.Add(new Cue
                {
                    name = spec.CueName,
                    clip = source.clip,
                    volume = source.volume,
                    loop = true,
                    startSignal = ZoneBgm.StartSignal(spec),
                    endSignal = ZoneBgm.EndSignal(spec),
                    priority = spec.Priority,
                    layer = MusicLayer.Story,
                    startDelay = spec.Delay,
                    fadeIn = source.fadeIn,
                    fadeOut = source.fadeOut,
                    restoreDefaultOnEnd = true,
                });
            }
        }

        /// <summary>The song outside the farmhouse in the daytime: Carefree when chosen, else the farm-guide clip (null = none, the indoor music goes on).</summary>
        AudioClip OutdoorClipNow => outdoorUsesAlt && farmWorkAlt != null ? farmWorkAlt : outdoorClip;

        bool IsNightNow()
        {
            if (nightClip == null || GameClock.I == null) return false;
            float h = GameClock.I.hour;
            return nightFrom > dayFrom ? h >= nightFrom || h < dayFrom : h >= nightFrom && h < dayFrom;
        }

        // ------------------------------------------------------------------ V1.0: indoors / outdoors

        float zonesTrustedAt = -1f;
        const float ZoneWarmupSeconds = 1f;

        /// <summary>True when the scene has a confirmed house zone (without one indoors cannot be told from outdoors).</summary>
        bool HouseZoneKnown()
        {
            if (string.IsNullOrWhiteSpace(houseZoneId)) return false;
            string id = houseZoneId.Trim();
            foreach (var zone in StoryZone.Active)
                if (zone != null && zone.Configured && zone.ZoneId != null && zone.ZoneId.Trim() == id) return true;
            return false;
        }

        /// <summary>
        /// The head is inside the house (or an extra indoor zone), by the debounced zone state the NPC director already keeps (head camera,
        /// 3D box test, 0.3 s hysteresis; nothing is sampled here). Until that state has had a moment to form, "indoors" is assumed (the game
        /// opens in the bedroom), so the first frames never play the outdoor song.
        /// </summary>
        bool PlayerIndoors()
        {
            EnsureDirector();
            if (director == null || director.State == null) { zonesTrustedAt = -1f; return true; }   // a new director (scene reload) gets its own warm-up
            if (zonesTrustedAt < 0f) zonesTrustedAt = Time.unscaledTime + ZoneWarmupSeconds;
            if (Time.unscaledTime < zonesTrustedAt) return true;
            var state = director.State;
            if (state.PlayerInZone(houseZoneId.Trim())) return true;
            if (!string.IsNullOrWhiteSpace(extraIndoorZoneIds))
                foreach (string id in extraIndoorZoneIds.Split('|'))
                    if (!string.IsNullOrWhiteSpace(id) && state.PlayerInZone(id.Trim())) return true;
            return false;
        }

        /// <summary>The raw wish (night / outdoors / indoors) goes through the settle delay; Daily() reads the settled kind.</summary>
        void UpdateDailyKind()
        {
            bool houseKnown = !MenuMode && HouseZoneKnown();
            bool inside = !houseKnown || PlayerIndoors();
            var wish = DailyMusic.Choose(IsNightNow(), houseKnown, inside);
            int day = CurrentDay();   // R2-A: a sticky day keeps its outdoor song indoors until the night song / the next day
            wish = outdoorLatch.Apply(wish, day, OutdoorDayTable.DayListed(stickyOutdoorDays, day));
            var currentKind = dailySettle.HasValue ? (DailyKind)dailySettle.Value : DailyKind.Indoor;
            float settle = DailyMusic.SettleDelay(currentKind, wish, Mathf.Max(0f, ambientSettleSeconds));
            dailySettle.Step((int)wish, Time.unscaledTime, settle);
        }

        void EnsureDirector()
        {
            if (director == null && Time.unscaledTime >= nextDirectorScan)
            {
                nextDirectorScan = Time.unscaledTime + 2f;
                director = FindFirstObjectByType<NpcDirector>();
            }
        }

        // ------------------------------------------------------------------ P2: the Menu layer

        const float MenuLoadWaitSeconds = 4f;
        float menuFade = -1f, menuWaitUntil, leaveFade = -1f;
        bool menuLeaving;

        /// <summary>
        /// P2: the Menu song (MenuSceneFlow calls it whenever a Menu becomes active, with the song for Initial / Revealed). It is the Daily
        /// layer while MenuMode is on, so every cue (Ending A song, Finale ...) still beats it and the Ending B lock ignores it. A song that
        /// already plays on the active channel (the Ending A song handing over) goes on without restart or seek. No clip = nothing changes.
        /// </summary>
        public void SetMenuMusic(AudioClip clip, float volume, float fadeSeconds)
        {
            menuLeaving = false;
            if (clip == null) return;
            menuClip = clip;
            menuVolume = Mathf.Clamp01(volume);
            menuFade = fadeSeconds;
            nextDailyCheck = 0f;   // judged in the next Update
        }

        /// <summary>P2: Start / Farm Life was pressed: the Menu song fades out over these seconds (with the eye fade) and nothing replaces it until the game's own music.</summary>
        public void BeginMenuFadeOut(float seconds)
        {
            if (!ready || !MenuMode || menuLeaving) return;
            menuLeaving = true;
            leaveFade = Mathf.Max(0.01f, seconds);
            if (!arbiter.Locked && current == null) SwitchTo(null, "menu fades out");
        }

        bool ambientSwitch;

        void SwitchTo(Cue next, string why = null)
        {
            AudioClip clip = Daily(out float volume);
            if (next != null) { clip = next.clip; volume = next.volume; }
            // V1.0: a change of the daily song because of the place / the clock (ambientSwitch) uses the longer ambient crossfade
            // S-C: every switch is a real crossfade of 2-3 s (the scene's 1.5 s is lifted to 2 s)
            float baseFade = MusicPriority.Crossfade(ambientSwitch && next == null && !MenuMode ? ambientCrossfadeSeconds : crossfadeSeconds);
            ambientSwitch = false;
            float fadeIn = next != null && next.fadeIn >= 0f ? next.fadeIn : MenuMode && next == null && menuFade >= 0f ? menuFade : baseFade;
            float fadeOut = current != null && current.fadeOut >= 0f ? current.fadeOut : baseFade;
            if (next == null && MenuMode && menuLeaving && leaveFade > 0f) fadeOut = leaveFade;
            // Q1: one-shot fade times (daily music after the stargazing song; the dropped song)
            if (nextFadeIn >= 0f) fadeIn = nextFadeIn;
            if (nextFadeOut >= 0f) fadeOut = nextFadeOut;
            nextFadeIn = nextFadeOut = -1f;
            BgmTrace(MusicPriority.SwitchLine(current != null ? current.name : DailyName(), next != null ? next.name : DailyName(clip), why,
                                              next != null ? MusicPriority.TierOf(next.name).ToString() : "daily music", next != null ? next.layer : MusicLayer.Daily,
                                              next != null ? next.priority : -1, IsNightNow(), Mathf.Max(fadeIn, fadeOut)).Substring(6));

            // P2: the very clip that plays on the active channel just goes on (Ending A song -> Menu layer): same position, new level.
            if (clip != null && active != null && active.Target > 0f && active.Source.clip == clip && active.Source.isPlaying)
            {
                current = next;
                active.Source.loop = next == null || next.loop;
                active.GlideTo(volume, fadeIn);
                Debug.Log($"[BGM] {(next != null ? "cue '" + next.name + "'" : "default")}: '{clip.name}' already plays, continued (no restart).", this);
                return;
            }

            var old = active;
            old.Target = 0f;
            old.Seconds = Mathf.Max(0.01f, fadeOut);
            current = next;
            if (clip == null) return;   // no default music at all: just fade the old one out

            var fresh = old == a ? b : a;
            CopySettings(a.Source, b.Source);   // the mixer group may have been assigned after Awake
            fresh.Source.clip = clip;
            fresh.Source.loop = next == null || next.loop;
            fresh.ClipVolume = volume;
            fresh.ClipTarget = -1f;
            fresh.Level = 0f;
            fresh.Target = 1f;
            fresh.Seconds = Mathf.Max(0.01f, fadeIn);
            fresh.Heard = false;
            fresh.Source.volume = 0f;
            fresh.Source.Play();
            active = fresh;
            Debug.Log($"[BGM] {(next != null ? "cue '" + next.name + "'" : "default")} (fade in {fadeIn:0.#} s, out {fadeOut:0.#} s).", this);
        }

        // ------------------------------------------------------------------ S2: the exclusive song

        /// <summary>
        /// Play a clip exactly once, exclusively, at full level from its first sample (the running music fades out under it).
        /// False = nothing happened (no clip, no player, another lock); the caller goes on without music.
        /// Calling it again with the same id while it plays changes nothing and returns true.
        /// </summary>
        /// <param name="fadeIn">Q1: seconds to fade the song in (0 = full level at once, the Ending B behaviour).</param>
        /// <param name="duckForVoice">Q1: the song also sinks with the dialogue ducking (Ending B does not: it has its own duck).</param>
        /// <param name="afterFadeIn">Q1: seconds the music of NOW fades in after the song ended by itself (negative = the usual crossfade time).</param>
        public bool PlayExclusiveOnce(AudioClip clip, string lockId, float volume = 0.5f, float fadeIn = 0f, bool duckForVoice = false, float afterFadeIn = -1f)
        {
            if (clip == null || !ready || !isActiveAndEnabled) return false;
            if (IsExclusive(lockId)) return true;
            if (!arbiter.TryLock(lockId)) return false;
            holds.Clear();   // the lock forgot every cue that was on
            delayedStarts.Clear();
            sustain.Clear();
            exclusiveDucks = duckForVoice;
            exclusiveAfterFadeIn = afterFadeIn;

            float fadeOut = current != null && current.fadeOut >= 0f ? current.fadeOut : MusicPriority.Crossfade(crossfadeSeconds);
            BgmTrace($"switch '{(current != null ? current.name : DailyName())}' -> exclusive '{clip.name}' (lock {lockId}; crossfade out {fadeOut:0.#} s, in {fadeIn:0.#} s)");
            var old = active;
            old.Target = 0f;
            old.Seconds = Mathf.Max(0.01f, fadeOut);
            current = null;
            lingering = false;

            exclusive = old == a ? b : a;
            CopySettings(a.Source, b.Source);
            exclusive.Source.Stop();
            exclusive.Source.clip = clip;
            exclusive.Source.loop = false;
            exclusive.ClipVolume = volume;
            exclusive.ClipTarget = -1f;
            exclusive.Target = 1f;
            exclusive.Level = fadeIn > 0f ? 0f : 1f;
            exclusive.Seconds = Mathf.Max(0.01f, fadeIn);
            Apply(exclusive);
            exclusivePlayback.Begin(clip.samples, clip.frequency);
            exclusive.Source.Play();
            active = exclusive;
            Debug.Log($"[BGM] exclusive '{clip.name}' (lock {lockId}, {clip.length:0.##} s) started.", this);
            return true;
        }

        /// <summary>The exclusive song with this lock id is still running.</summary>
        public bool IsExclusive(string lockId) => arbiter.Locked && arbiter.LockId == lockId;
        public AudioClip ExclusiveClip => exclusive != null ? exclusive.Source.clip : null;
        /// <summary>Position of the exclusive song in samples of its clip (the source's own progress).</summary>
        public int ExclusiveTimeSamples => exclusive != null ? exclusive.Source.timeSamples : 0;

        void OnApplicationPause(bool paused) => appPaused = paused;
        void OnApplicationFocus(bool focused) => appUnfocused = !focused;

        void StepExclusive(float dt)
        {
            if (exclusive == null) return;
            var source = exclusive.Source;
            bool suspended = appPaused || AudioListener.pause || (appUnfocused && !Application.runInBackground);
            var step = exclusivePlayback.Tick(source.isPlaying, source.timeSamples, suspended, dt);
            if (step == ExclusiveStep.Resume) source.UnPause();
            if (step != ExclusiveStep.Finished && step != ExclusiveStep.Lost) return;

            if (step == ExclusiveStep.Lost)
                Debug.LogWarning($"[BGM] exclusive '{arbiter.LockId}' {(exclusivePlayback.Heard ? "was stopped from outside" : "never started")} (last sample {exclusivePlayback.LastSample}); the lock is released.", this);
            else Debug.Log($"[BGM] exclusive '{arbiter.LockId}' finished; back to the music of now.", this);
            exclusive.Level = exclusive.Target = 0f;
            Apply(exclusive);
            source.Stop();
            source.clip = null;
            if (exclusiveAfterFadeIn >= 0f) nextFadeIn = exclusiveAfterFadeIn;   // Q1: the daily music comes in softly
            ReleaseExclusive();
            DropIneligible();
            SwitchTo((Cue)arbiter.Best(IsEligible), "exclusive song " + (step == ExclusiveStep.Lost ? "lost" : "finished"));   // judged now; nothing from before the song is replayed
        }

        /// <summary>Gives up the exclusive lock and its per-song settings; the channel itself is left as it is (the caller silences or fades it).</summary>
        void ReleaseExclusive()
        {
            exclusiveDuckDb = 0f;
            exclusiveGain = 1f;
            exclusiveDucks = false;
            exclusiveAfterFadeIn = -1f;
            exclusive = null;
            arbiter.Unlock(arbiter.LockId);
        }

        // ------------------------------------------------------------------ fading

        void Update()
        {
            if (!ready) return;
            float dt = Time.unscaledDeltaTime;
            StepDuck(dt);
            Step(a, dt);
            Step(b, dt);
            StepExclusive(dt);
            // V03-B: a held cue (farm work) whose last start signal is long enough ago ends by itself (also recorded under the lock)
            var expired = holds.TakeExpired(Time.unscaledTime);
            if (expired != null)
            {
                bool any = false;
                foreach (Cue cue in expired)
                    if (sustain.MayEnd(cue, false) && arbiter.End(cue)) { OnEnded(cue); any = true; }
                if (any) Evaluate(false, "hold time ran out");
            }
            // V1.0: cues whose start waits (the chase music after the alarm)
            var due = delayedStarts.TakeDue(Time.unscaledTime);
            if (due != null)
            {
                bool any = false;
                foreach (Cue cue in due) if (cue != null && cue.clip != null && !ZoneBgm.IsSuppressed(cue.name, gramophoneOn) && IsEligible(cue) && ZoneBgm.DayAllows(cue.name, CurrentDay())) any |= StartCue(cue);
                if (any) Evaluate(false, "delayed start");
            }
            // S2: day / night change (P1: and Menu <-> game; V1.0: indoors <-> outdoors) while the daily music plays (never under the lock)
            if (Time.unscaledTime >= nextDailyCheck)
            {
                nextDailyCheck = Time.unscaledTime + 0.25f;
                UpdateDailyKind();
                // S-C: the night began / ended: a daytime cue that plays is dropped (the night song takes over), then judged as usual
                bool night = IsNightNow();
                if (night != wasNight)
                {
                    wasNight = night;
                    if (!arbiter.Locked && current != null) Evaluate(false, night ? "night began" : "day began");
                }
                else if (!arbiter.Locked && current != null && !IsEligible(current)) Evaluate(false, "a daytime song may not play at night");
                if (!arbiter.Locked && current == null)
                {
                    var want = Daily(out _);
                    if (active.Source.clip != want && !(want == null && active.Target <= 0f)) { ambientSwitch = true; SwitchTo(null, night ? "daily music: night" : "daily music: place / clock"); }
                }
            }
            // B: explicitly ensure the night track is overridden whenever a story cue owns output or daytime has begun
            if (!arbiter.Locked && nightClip != null && active != null && active.Source != null && active.Source.clip == nightClip)
            {
                if (current != null) SwitchTo(current, "override night track");
                else if (!IsNightNow()) { UpdateDailyKind(); SwitchTo(null, "daytime overrides night"); }
            }
            // a clip that does not loop has ended: the cue is over
            if (current != null && !current.loop && active != null && active.Source != null)
            {
                if (active.Source.isPlaying) active.Heard = true;
                else if (active.Heard && active.Level >= 1f) { var done = current; arbiter.End(done); OnEnded(done); Evaluate(false, $"'{done.name}' clip ended"); }
            }
        }

        void Step(Channel c, float dt)
        {
            if (c.Source == null) return;
            if (!Mathf.Approximately(c.Level, c.Target)) c.Level = Mathf.MoveTowards(c.Level, c.Target, dt / c.Seconds);
            if (c.ClipTarget >= 0f)
            {
                c.ClipVolume = Mathf.MoveTowards(c.ClipVolume, c.ClipTarget, c.VolumeStep * dt);
                if (Mathf.Approximately(c.ClipVolume, c.ClipTarget)) c.ClipTarget = -1f;
            }
            Apply(c);
            if (c.Level <= 0f && c.Target <= 0f && c.Source.isPlaying) { c.Source.Stop(); c.Source.clip = null; }
        }

        void Apply(Channel c) => c.Source.volume = c.Level * c.ClipVolume * musicVolumeMultiplier *
            (c == exclusive ? exclusiveGain * (exclusiveDucks ? duckGain : 1f) : duckGain * externalGain);

        bool exclusiveDucks;           // Q1: the running exclusive song follows the voice ducking too
        float exclusiveAfterFadeIn = -1f;

        // ------------------------------------------------------------------ S7 dialogue ducking

        [Header("Dialogue ducking (S7 / V1.0)")]
        [Tooltip("The normal music (default / cues) is lowered by this many dB while any NPC voice line plays (4-6 dB is the target, 5 the default; 0 = off). " +
                 "It multiplies the AudioSource volume only: the Settings music volume (mixer) and the crossfades are separate factors and stay intact. " +
                 "The exclusive song ignores it (see SetExclusiveDuck).")]
        [Range(0f, 8f)] public float duckDb = 5f;
        [Tooltip("Seconds to reach the ducked level when a voice starts (0.1-0.25 sounds natural).")]
        [Min(0.01f)] public float duckAttackSeconds = 0.18f;
        [Tooltip("Seconds to come back to the normal level after the last voice ended (0.35-0.7).")]
        [Min(0.01f)] public float duckReleaseSeconds = 0.5f;
        [Tooltip("The music stays down this long after a voice ended, so two lines in a row never release in between.")]
        [Min(0f)] public float duckHoldSeconds = 0.4f;
        [Tooltip("Seconds to reach / leave the level of the exclusive song's own duck (Ending B welcome / sealing).")]
        [Min(0.01f)] public float duckFadeSeconds = 0.35f;
        [Tooltip("R2-C: seconds the BGM fades out when the player's radio plays its own music (and back in when it is off).")]
        [Min(0.05f)] public float externalFadeSeconds = 1f;

        static readonly VoiceDuck voiceDuck = new VoiceDuck();
        float duckGain = 1f;
        float exclusiveDuckDb, exclusiveGain = 1f;

        /// <summary>The factor the normal music is multiplied with right now (1 = not ducked). Other music sources may follow it.</summary>
        public static float DuckGain => Instance != null ? Instance.duckGain : 1f;

        /// <summary>
        /// P1: lowers the exclusive song by this many dB (0 = back to full), fading over <see cref="duckFadeSeconds"/>. Only the Ending B
        /// welcome / sealing calls it (the song itself is never switched or seeked); the level also returns to full when the song ends.
        /// </summary>
        public void SetExclusiveDuck(float db) => exclusiveDuckDb = Mathf.Max(0f, db);

        /// <summary>
        /// V1.0: a speaker (an NpcLinePlayer, the Menu presenter ...) starts a voice line: the normal music is ducked until <see cref="EndVoice"/>
        /// (or, if that never comes, the clip length + 3 s). Several speakers overlap: the music comes back only after all of them ended.
        /// </summary>
        public static void BeginVoice(int speakerId, float clipSeconds) => voiceDuck.Begin(speakerId, Time.unscaledTime, clipSeconds);

        /// <summary>V1.0: that speaker's line finished, was cut, or the speaker was disabled / unloaded.</summary>
        public static void EndVoice(int speakerId) => voiceDuck.End(speakerId, Time.unscaledTime);

        /// <summary>Old entry point (one anonymous speaker): ducks for the clip length. Prefer <see cref="BeginVoice"/> / <see cref="EndVoice"/>.</summary>
        public static void DuckForVoice(float clipSeconds) => voiceDuck.Begin(0, Time.unscaledTime, clipSeconds - VoiceDuck.FailSafe + 0.25f);

        void StepDuck(float dt)
        {
            bool ducked = duckDb > 0f && voiceDuck.Active(Time.unscaledTime, duckHoldSeconds);
            duckGain = DuckMath.Step(duckGain, ducked, DuckMath.DbToGain(duckDb), dt, duckAttackSeconds, duckReleaseSeconds);
            float step = dt * (1f - Mathf.Pow(10f, -6f / 20f)) / duckFadeSeconds;
            externalGain = Mathf.MoveTowards(externalGain, ExternalMusic ? 0f : 1f, dt / Mathf.Max(0.05f, externalFadeSeconds));   // R2-C
            float exclusiveTarget = Mathf.Pow(10f, -exclusiveDuckDb / 20f);
            if (!Mathf.Approximately(exclusiveGain, exclusiveTarget)) exclusiveGain = Mathf.MoveTowards(exclusiveGain, exclusiveTarget, step);
        }

        /// <summary>For a music volume slider: scales every volume (0..1).</summary>
        public float MusicVolumeMultiplier { get => musicVolumeMultiplier; set => musicVolumeMultiplier = Mathf.Clamp01(value); }

        // ------------------------------------------------------------------ helpers

        bool InStory()
        {
            if (director == null && Time.unscaledTime >= nextDirectorScan)
            {
                nextDirectorScan = Time.unscaledTime + 2f;
                director = FindFirstObjectByType<NpcDirector>();
            }
            return director != null && (director.Phase == StatPhase.Story || director.Phase == StatPhase.Free);
        }

        void WarnEmpty(Cue cue)
        {
            if (warnedEmpty) return;
            warnedEmpty = true;
            Debug.LogWarning($"[BGM] cue '{cue.name}' has no clip yet: ignored (drag a clip into it; more cues without a clip are skipped silently).", this);
        }

        /// <summary>The default cue table (V1.0: lives in Core as <see cref="BgmCueTable.Defaults"/> so tests can read it). Used by the Fill Default BGM Cues menu.</summary>
        public static (string Name, string Start, string End, int Priority, MusicLayer Layer, float Hold, bool Loop, bool Restore, float Delay)[] DefaultCues => BgmCueTable.Defaults;
    }
}
