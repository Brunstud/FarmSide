using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B01: the front-gate alarm loop. MainLineCoordinator raises alarm:on (after did.alarm is set); this plays the clip in a 2D loop.
    /// What counts as "alarm should sound" is the main-line state itself (MainLineLogic.Chase1Loop = did.alarm and not did.chase1_done),
    /// which is why it
    ///   - keeps sounding through Chase 1 deaths / retries (they never touch those flags),
    ///   - comes back after a load / scene re-entry (the coordinator restores the flags from the blackboard),
    ///   - stops by itself on finale:gate_unlocked (did.chase1_done), story:finale_enter (Released), ending B (EndingBDone),
    ///     and in Menu / Sandbox / Farm Life sessions (director phase is not Free).
    /// The stop signals are also handled directly so the fade-out never waits for the coordinator's next tick.
    /// The clip lives in NpcStatsConfig.alarmClip (Audio/alarm is not under Resources); volume = NpcStatsConfig.alarmVolume.
    /// V1.0 hand-over to the chase music: the alarm is heard alone for <see cref="soloSeconds"/>, then fades to <see cref="tailLevel"/> (0 =
    /// silence) over <see cref="fadeAwaySeconds"/> while StoryBgmController's chase1 cue (started by alarm:loop_on, delayed by its startDelay)
    /// fades Chase Pulse in. The envelope restarts only when the alarm state starts again, never on a Chase 1 death / retry, so a retry never
    /// stacks a new alarm. Raises alarm:loop_on / alarm:loop_off on every change of the state above (the music cue follows the state, also after a load).
    /// </summary>
    public sealed class AlarmPlayer : MonoBehaviour
    {
        public NpcDirector director;
        [Tooltip("Seconds to fade in / out.")]
        [Min(0.05f)] public float fadeSeconds = 0.6f;
        [Header("Hand-over to the chase music (V1.0)")]
        [Tooltip("Seconds the alarm is heard alone at full volume after it starts.")]
        [Min(0f)] public float soloSeconds = 1.2f;
        [Tooltip("Seconds the alarm then takes to fade down to the tail level (the chase music fades in meanwhile).")]
        [Min(0f)] public float fadeAwaySeconds = 4.5f;
        [Tooltip("Level the alarm settles at after the fade (0 = silent until the state ends).")]
        [Range(0f, 1f)] public float tailLevel = 0f;
        /// <summary>Alarm state started / ended (StoryBgmController cue chase1).</summary>
        public const string SignalLoopOn = "alarm:loop_on", SignalLoopOff = "alarm:loop_off";
        [Tooltip("Overrides NpcStatsConfig.alarmClip when set.")]
        public AudioClip clipOverride;

        AudioSource source;
        float level, wantedSince;
        bool suppressed, wantedLast, warnedNoClip;

        public static AlarmPlayer Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<AlarmPlayer>(out var p)) p = director.gameObject.AddComponent<AlarmPlayer>();
            p.director = director;
            return p;
        }

        /// <summary>Is the alarm currently sounding (debug / tests).</summary>
        public bool Sounding => source != null && source.isPlaying;

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            if (source != null) source.Stop();
            level = 0f;
        }

        void OnSignal(string signal)
        {
            switch (signal)
            {
                case MainLineCoordinator.SignalAlarmOn:
                    suppressed = false;
                    break;
                case MainLineCoordinator.SignalGateUnlocked:
                case MainLineCoordinator.SignalFinaleEnter:
                    suppressed = true;   // fades out now; the state check keeps it off afterwards
                    break;
            }
        }

        /// <summary>State rule (see class summary).</summary>
        bool Wanted()
        {
            if (suppressed || director == null || !director.isActiveAndEnabled || director.Phase != StatPhase.Free) return false;
            var main = director.MainLine;
            if (main == null) return false;
            var logic = main.Logic;
            return logic.Chase1Loop && !logic.Blocked;
        }

        void Update()
        {
            bool wanted = Wanted();
            if (wanted != wantedLast)
            {
                wantedLast = wanted;
                Debug.Log(wanted ? "[D3] alarm: loop starts." : "[D3] alarm: loop stops.", this);
                if (wanted) wantedSince = Time.unscaledTime;   // V1.0: the envelope starts over only with a new alarm state
                StorySignalLog.RaiseSystem(wanted ? SignalLoopOn : SignalLoopOff);
            }

            if (wanted && source == null) source = BuildSource();
            if (source == null) return;

            var clip = ResolveClip();
            if (wanted && clip == null)
            {
                if (!warnedNoClip)
                {
                    warnedNoClip = true;
                    Debug.LogWarning("[D3] alarm: no clip. Run FarmSide/Tools/Build/NPC/Fill Alarm Clip (fills NpcStatsConfig.alarmClip).", this);
                }
                return;
            }

            float target = wanted ? 1f : 0f;
            if (!Mathf.Approximately(level, target)) level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeSeconds));

            // V1.0: solo -> fade away -> silence while the state lasts; the source is stopped (never restarted) once it is silent
            float envelope = wanted ? AlarmEnvelope.Level(Time.unscaledTime - wantedSince, soloSeconds, fadeAwaySeconds, tailLevel) : 1f;
            bool audible = wanted && envelope > 0.001f;
            if (audible)
            {
                if (source.clip != clip) source.clip = clip;
                if (!source.isPlaying) source.Play();
                RouteMixer();
            }
            else if ((level <= 0f || wanted) && source.isPlaying) source.Stop();

            float volume = director != null && director.config != null ? director.config.alarmVolume : 0.35f;
            source.volume = level * envelope * volume;
        }

        AudioClip ResolveClip()
        {
            if (clipOverride != null) return clipOverride;
            return director != null && director.config != null ? director.config.alarmClip : null;
        }

        AudioSource BuildSource()
        {
            var go = new GameObject("AlarmAudio");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;            // the clip is looped by the source, not by the file
            s.spatialBlend = 0f;      // 2D: the alarm is "in the house", not at a spot
            s.volume = 0f;
            s.priority = 64;
            return s;
        }

        /// <summary>The house mixer group is assigned to Main's BGM_Player at runtime (MenuSceneFlow); follow it so the master slider applies.</summary>
        void RouteMixer()
        {
            if (source.outputAudioMixerGroup != null) return;
            var bgm = StoryBgmController.Instance;
            if (bgm != null && bgm.TryGetComponent<AudioSource>(out var bgmSource) && bgmSource.outputAudioMixerGroup != null)
                source.outputAudioMixerGroup = bgmSource.outputAudioMixerGroup;
        }
    }
}
