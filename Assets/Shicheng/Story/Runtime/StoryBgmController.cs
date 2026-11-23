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
            [Tooltip("Seconds to fade in; negative = use Crossfade Seconds.")]
            public float fadeIn = -1f;
            [Tooltip("Seconds to fade out when this cue is left; negative = use Crossfade Seconds.")]
            public float fadeOut = -1f;
            [Tooltip("When the cue ends: fade back to the default music (on). Off = the cue's music simply keeps playing until another cue starts or a reset.")]
            public bool restoreDefaultOnEnd = true;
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

        [Header("Cues")]
        public List<Cue> cues = new List<Cue>();
        [Tooltip("Extra signals (SignalPattern) that send the music back to the default, e.g. a menu-return signal.")]
        public string resetSignals = "";

        [Header("Global")]
        [Min(0.01f)] public float crossfadeSeconds = 1.5f;
        [Tooltip("Multiplied into every volume (for a music volume slider later).")]
        [Range(0f, 1f)] public float musicVolumeMultiplier = 1f;

        public static StoryBgmController Instance { get; private set; }

        /// <summary>The cue that is playing now (null = the default music).</summary>
        public Cue Current => current;

        sealed class Channel
        {
            public AudioSource Source;
            public float Level, Target, Seconds = 1f, ClipVolume = 0.25f;
            public bool Heard;
        }

        Channel a, b, active;
        Cue current;
        readonly List<Cue> on = new List<Cue>();
        AudioClip resolvedDefault;
        float resolvedVolume;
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
            for (int i = on.Count - 1; i >= 0; i--)
                if (!string.IsNullOrEmpty(on[i].endSignal) && SignalPattern.Match(on[i].endSignal, signal)) { OnEnded(on[i]); on.RemoveAt(i); changed = true; }
            foreach (var cue in cues)
            {
                if (cue == null || string.IsNullOrEmpty(cue.startSignal) || !SignalPattern.Match(cue.startSignal, signal)) continue;
                if (cue.clip == null) { WarnEmpty(cue); continue; }
                if (onlyInStory && !InStory()) continue;
                // an endless cue is replaced by a cue of the same or higher priority
                for (int i = on.Count - 1; i >= 0; i--)
                    if (on[i] != cue && string.IsNullOrEmpty(on[i].endSignal) && cue.priority >= on[i].priority) on.RemoveAt(i);
                on.Remove(cue);
                on.Add(cue);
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
            on.Clear();
            lingering = false;
            Evaluate(true);
        }

        // ------------------------------------------------------------------ choosing

        Cue Best()
        {
            Cue best = null;
            foreach (var cue in on)   // later = started later, so >= makes the newest of equal priority win
                if (best == null || cue.priority >= best.priority) best = cue;
            return best;
        }

        void Evaluate(bool forceDefault)
        {
            var best = forceDefault ? null : Best();
            if (best == null && !forceDefault && lingering && current != null) return;   // restoreDefaultOnEnd off: keep the music
            if (best != null) lingering = false;
            if (best == current && (best != null || IsDefaultPlaying())) return;
            SwitchTo(best);
        }

        bool IsDefaultPlaying() => current == null && active != null && active.Target > 0f && active.Source.clip == resolvedDefault;

        void SwitchTo(Cue next)
        {
            AudioClip clip = next != null ? next.clip : resolvedDefault;
            float volume = next != null ? next.volume : resolvedVolume;
            float fadeIn = next != null && next.fadeIn >= 0f ? next.fadeIn : crossfadeSeconds;
            float fadeOut = current != null && current.fadeOut >= 0f ? current.fadeOut : crossfadeSeconds;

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
            fresh.Level = 0f;
            fresh.Target = 1f;
            fresh.Seconds = Mathf.Max(0.01f, fadeIn);
            fresh.Heard = false;
            fresh.Source.volume = 0f;
            fresh.Source.Play();
            active = fresh;
            Debug.Log($"[BGM] {(next != null ? "cue '" + next.name + "'" : "default")} (fade in {fadeIn:0.#} s, out {fadeOut:0.#} s).", this);
        }

        // ------------------------------------------------------------------ fading

        void Update()
        {
            if (!ready) return;
            float dt = Time.unscaledDeltaTime;
            Step(a, dt);
            Step(b, dt);
            // a clip that does not loop has ended: the cue is over
            if (current != null && !current.loop && active != null && active.Source != null)
            {
                if (active.Source.isPlaying) active.Heard = true;
                else if (active.Heard && active.Level >= 1f) { var done = current; on.Remove(done); OnEnded(done); Evaluate(false); }
            }
        }

        void Step(Channel c, float dt)
        {
            if (c.Source == null) return;
            if (!Mathf.Approximately(c.Level, c.Target)) c.Level = Mathf.MoveTowards(c.Level, c.Target, dt / c.Seconds);
            Apply(c);
            if (c.Level <= 0f && c.Target <= 0f && c.Source.isPlaying) { c.Source.Stop(); c.Source.clip = null; }
        }

        void Apply(Channel c) => c.Source.volume = c.Level * c.ClipVolume * musicVolumeMultiplier;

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
        public static readonly (string Name, string Start, string End, int Priority)[] DefaultCues =
        {
            // farm_day is the default music itself (defaultClip), not a cue
            ("stargaze", "stargaze:start", "stargaze:end", 10),                                                                 // day1 d1_stars
            ("fireside", "fireside:start", "fireside:end", 10),                                                                 // day2 d2_fireside .. d2_leave
            ("tea_danger", "tea:offer", "tea:accepted|tea:expired|chase:start", 30),                                            // d3 danger tea: offered -> drunk / expired / chase
            ("chase", "chase:start", "chase:end", 40),                                                                          // ChaseTask (tea chase and Chase 1)
            ("basement", "finale:gate_unlocked", "story:finale_enter", 50),                                                      // MainLine: gate unlocked -> Finale entered
            ("finale", "story:finale_enter", "story:finale_escaped|story:finale_returned|finale:give_up", 60),                  // FinaleController -> ending
        };
    }
}
