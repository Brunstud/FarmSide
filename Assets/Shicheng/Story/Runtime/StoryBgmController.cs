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
    ///   exclusive song = <see cref="PlayExclusiveOnce"/>: one clip, once, on one AudioSource. Until it has really ended nothing here may
    ///                    switch, stop, restart or seek it (P1: only <see cref="SetExclusiveDuck"/> lowers it, for the Ending B dialogue);
    ///                    cues, resets and clock changes are only remembered. Afterwards the music
    ///                    that fits NOW fades in (a cue that was on before the song is forgotten).
    ///   back to default on: death (DeathCoordinator.Died, except a Finale round), a scene unload (return to the menu / restart), any resetSignals match.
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

        [Header("Spare clips (P1; no cue plays them)")]
        [Tooltip("Alternative farm-work song (Carefree). Unused: drag it into the farm_work cue to switch.")]
        public AudioClip farmWorkAlt;
        [Tooltip("B09-S: the study gramophone song (Catch You Now). The study's local 3-D AudioSource plays it (Yunfan); the 'gramophone' cue stays without a clip so it never becomes global music.")]
        public AudioClip gramophoneClip;

        [Header("Cues")]
        public List<Cue> cues = new List<Cue>();
        [Tooltip("Extra signals (SignalPattern) that send the music back to the default, e.g. a menu-return signal.")]
        public string resetSignals = "";

        [Header("Global")]
        [Min(0.01f)] public float crossfadeSeconds = 1.5f;
        [Tooltip("Multiplied into every volume (for a music volume slider later).")]
        [Range(0f, 1f)] public float musicVolumeMultiplier = 1f;

        public static StoryBgmController Instance { get; private set; }

        /// <summary>P1: set by MenuSceneFlow (Mode == Menu). Static, so the order of Awake / Start between the two never matters.</summary>
        public static bool MenuMode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { MenuMode = false; duckUntil = 0f; }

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
        readonly MusicArbiter arbiter = new MusicArbiter();
        readonly ExclusivePlayback exclusivePlayback = new ExclusivePlayback();
        readonly CueHold holds = new CueHold();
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
            if (resolvedDefault != null && (src.clip != resolvedDefault || !src.isPlaying))
            {
                src.clip = resolvedDefault;
                src.Play();
            }
            a.Level = a.Target = 1f;
            a.ClipVolume = resolvedVolume;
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
            if (!string.IsNullOrEmpty(resetSignals) && SignalPattern.Match(resetSignals, signal)) { ResetToDefault(); return; }
            bool changed = false;
            // ends first, so a signal that ends one cue and starts the next (story:finale_enter) hands over cleanly
            foreach (var cue in cues)
                if (cue != null && !string.IsNullOrEmpty(cue.endSignal) && SignalPattern.Match(cue.endSignal, signal) && arbiter.End(cue)) { holds.Cancel(cue); OnEnded(cue); changed = true; }
            foreach (var cue in cues)
            {
                if (cue == null || string.IsNullOrEmpty(cue.startSignal) || !SignalPattern.Match(cue.startSignal, signal)) continue;
                if (cue.clip == null) { WarnEmpty(cue); continue; }
                if (onlyInStory && !InStory()) continue;
                // an endless cue is replaced by a cue of the same or higher priority
                arbiter.Start(cue, cue.layer, cue.priority, string.IsNullOrEmpty(cue.endSignal) && cue.holdSeconds <= 0f);
                holds.Arm(cue, Time.unscaledTime, cue.holdSeconds);
                changed = true;
            }
            if (changed) Evaluate(false);
        }

        void OnEnded(Cue cue)
        {
            // a cue that is not allowed to fall back to the default keeps playing until something else starts (Evaluate handles it)
            if (cue == current && !cue.restoreDefaultOnEnd) lingering = true;
        }

        bool lingering;

        // a death inside the Finale is a round restart: the finale cue keeps its music (the others go back to the default)
        void OnDied(DeathCause cause, IdentityRecord record) { if (cause != DeathCause.Finale) ResetToDefault(); }

        void OnSceneUnloaded(Scene scene) => ResetToDefault();

        public void ResetToDefault()
        {
            if (!ready) return;
            arbiter.Clear();
            holds.Clear();
            lingering = false;
            Evaluate(true);
        }

        // ------------------------------------------------------------------ choosing

        void Evaluate(bool forceDefault)
        {
            if (arbiter.Locked) return;   // S2: the exclusive song; the request is remembered and judged again when it ends
            var best = forceDefault ? null : (Cue)arbiter.Best();
            if (best == null && !forceDefault && lingering && current != null) return;   // restoreDefaultOnEnd off: keep the music
            if (best != null) lingering = false;
            if (best == current && (best != null || IsDefaultPlaying())) return;
            SwitchTo(best);
        }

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
            bool night = false;
            if (nightClip != null && GameClock.I != null)
            {
                float h = GameClock.I.hour;
                night = nightFrom > dayFrom ? h >= nightFrom || h < dayFrom : h >= nightFrom && h < dayFrom;
            }
            volume = night ? nightVolume : resolvedVolume;
            return night ? nightClip : resolvedDefault;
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
            if (!arbiter.Locked && current == null) SwitchTo(null);
        }

        void SwitchTo(Cue next)
        {
            AudioClip clip = Daily(out float volume);
            if (next != null) { clip = next.clip; volume = next.volume; }
            float fadeIn = next != null && next.fadeIn >= 0f ? next.fadeIn : MenuMode && next == null && menuFade >= 0f ? menuFade : crossfadeSeconds;
            float fadeOut = current != null && current.fadeOut >= 0f ? current.fadeOut : crossfadeSeconds;
            if (next == null && MenuMode && menuLeaving && leaveFade > 0f) fadeOut = leaveFade;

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
        public bool PlayExclusiveOnce(AudioClip clip, string lockId, float volume = 0.5f)
        {
            if (clip == null || !ready || !isActiveAndEnabled) return false;
            if (IsExclusive(lockId)) return true;
            if (!arbiter.TryLock(lockId)) return false;
            holds.Clear();   // the lock forgot every cue that was on

            float fadeOut = current != null && current.fadeOut >= 0f ? current.fadeOut : crossfadeSeconds;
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
            exclusive.Level = exclusive.Target = 1f;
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
            exclusiveDuckDb = 0f;
            exclusiveGain = 1f;
            source.Stop();
            source.clip = null;
            exclusive = null;
            arbiter.Unlock(arbiter.LockId);
            SwitchTo((Cue)arbiter.Best());   // judged now; nothing from before the song is replayed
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
                    if (arbiter.End(cue)) { OnEnded(cue); any = true; }
                if (any) Evaluate(false);
            }
            // S2: day / night change (P1: and Menu <-> game) while the daily music plays (never under the lock)
            if (!arbiter.Locked && current == null && Time.unscaledTime >= nextDailyCheck)
            {
                nextDailyCheck = Time.unscaledTime + 0.5f;
                var want = Daily(out _);
                if (active.Source.clip != want && !(want == null && active.Target <= 0f)) SwitchTo(null);
            }
            // a clip that does not loop has ended: the cue is over
            if (current != null && !current.loop && active != null && active.Source != null)
            {
                if (active.Source.isPlaying) active.Heard = true;
                else if (active.Heard && active.Level >= 1f) { var done = current; arbiter.End(done); OnEnded(done); Evaluate(false); }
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

        void Apply(Channel c) => c.Source.volume = c.Level * c.ClipVolume * musicVolumeMultiplier * (c == exclusive ? exclusiveGain : duckGain);

        // ------------------------------------------------------------------ S7 dialogue ducking

        [Header("Dialogue ducking (S7)")]
        [Tooltip("The normal music (default / cues) is lowered by this many dB while a voice line plays. 1-3 is gentle; 0 = off. The exclusive song ignores it (see SetExclusiveDuck).")]
        [Range(0f, 6f)] public float duckDb = 2f;
        [Tooltip("Seconds to reach / leave the ducked level.")]
        [Min(0.01f)] public float duckFadeSeconds = 0.35f;

        static float duckUntil;
        float duckGain = 1f;
        float exclusiveDuckDb, exclusiveGain = 1f;

        /// <summary>
        /// P1: lowers the exclusive song by this many dB (0 = back to full), fading over <see cref="duckFadeSeconds"/>. Only the Ending B
        /// welcome / sealing calls it (the song itself is never switched or seeked); the level also returns to full when the song ends.
        /// </summary>
        public void SetExclusiveDuck(float db) => exclusiveDuckDb = Mathf.Max(0f, db);

        /// <summary>Called when a voice clip starts: lowers the normal music for its length (+ a short tail). No-op without a controller.</summary>
        public static void DuckForVoice(float clipSeconds) => duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + clipSeconds + 0.25f);

        void StepDuck(float dt)
        {
            float target = Time.unscaledTime < duckUntil && duckDb > 0f ? Mathf.Pow(10f, -duckDb / 20f) : 1f;
            float step = dt * (1f - Mathf.Pow(10f, -6f / 20f)) / duckFadeSeconds;
            if (!Mathf.Approximately(duckGain, target)) duckGain = Mathf.MoveTowards(duckGain, target, step);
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

        /// <summary>The default cue table: name, start, end, priority, loop, restoreDefaultOnEnd. Used by the Fill Default BGM Cues menu.</summary>
        public static readonly (string Name, string Start, string End, int Priority, MusicLayer Layer, float Hold, bool Loop, bool Restore)[] DefaultCues =
        {
            // farm_day / farm_night are the default music itself (defaultClip / nightClip), not cues
            // V03-B: B03 farm work (Daily layer, below every story cue). Start = the story's farm_work:start (day1 d1_field) or any real field
            // action (Day 1 teaching, Day 2 harvest, Day 3 field work); each one only renews the 45 s hold, so a hoe swing never restarts the song.
            // End = farm_work:end (reserved, nobody emits it yet) / the end of the Day 1 field lesson, else the hold runs out.
            ("farm_work", "farm_work:start|tilled:plot_*|sowed:plot_*|fertilized:plot_*|watered:plot_*|harvested:plot_*", "farm_work:end|task_done:d1_field", 10, MusicLayer.Daily, 45f, true, true),
            ("graves", "cemetery_talk:start", "task_done:d1_graves", 10, MusicLayer.Story, 0f, true, true),                       // B05 day1 d1_graves (after she arrives)
            ("stargaze", "stargaze:start", "stargaze:end", 10, MusicLayer.Story, 0f, true, true),                                 // B06 day1 d1_stars (First Step)
            ("lunch", "lunch:seated", "task_done:d2_lunch", 10, MusicLayer.Story, 0f, true, true),                                 // B07 day2 d2_lunch: sat down .. lunch over
            ("fireside", "fireside:start", "fireside:end", 10, MusicLayer.Story, 0f, true, true),                                  // B08 day2 d2_fireside .. d2_leave
            ("investigation", "fireside:end", "task_done:d2_investigate|sfx:front_door", 10, MusicLayer.Story, 0f, true, true),   // B09 day2: she left .. note read / she is back
            ("gramophone", "study_gramophone:play", "study_gramophone:stop", 20, MusicLayer.Story, 0f, true, true),                // B09-S interface only: Yunfan's AudioSource plays the song; leave the clip empty
            ("tea_danger", "tea:offer", "tea:accepted|tea:expired|chase:start", 30, MusicLayer.Story, 0f, true, true),            // B10 d3 danger tea: offered -> drunk / expired / chase
            ("chase", "chase:start", "chase:end", 40, MusicLayer.Story, 0f, true, true),                                           // B10 ChaseTask (tea chase and Chase 1)
            ("basement", "finale:gate_unlocked", "story:finale_enter", 50, MusicLayer.Story, 0f, true, true),                      // B11 old door: gate unlocked -> Finale entered
            ("finale", "story:finale_enter", "story:finale_escaped|story:finale_returned|finale:give_up", 60, MusicLayer.Story, 0f, true, true),   // B13 FinaleController -> ending
            // B12 Ending B reunion: short cue, plays once and then stays silent until the blackout (the Ending B song takes the lock there)
            ("reunion", "ending_b:welcome", "ending_b:blackout", 20, MusicLayer.Story, 0f, false, false),
            // P1: music box on every wake-up (Day 1 intro_wake emits wake:start; later mornings and a death wake raise player_awake). Daily layer,
            // above farm_work. It ends when the player leaves the bed, or when Kuri's wake-up lines are over; the 40 s hold is the safety net.
            ("wake_box", "wake:start|player_awake", "player_out_of_bed|task_done:intro_wake|task_done:react_good_morning", 20, MusicLayer.Daily, 40f, true, true),
            // P1: Ending A song, from the arrival in the Menu to the revealed Home (Menu music takes over; MenuSceneFlow raises both signals)
            ("ending_a", "ending_a:start", "ending_a:end", 70, MusicLayer.Story, 0f, true, true),
        };
    }
}
