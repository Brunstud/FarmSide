using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>Owns Finale's playback sources and caps short sounds and whispers.</summary>
    [DisallowMultipleComponent]
    public sealed class FinaleAudio : MonoBehaviour
    {
        public FinaleAudioConfig config;
        public GlowDoor exitDoor;
        public FinaleController controller;
        public ChaserDirector director;

        sealed class Voice
        {
            public AudioSource Source;
            public Transform Follow;
            public bool Whisper;
        }

        readonly List<Voice> voices = new List<Voice>();
        AudioSource ambience, exitSource, returnSource, wallSource;
        bool spatializerAvailable, wasPresent;
        static bool warnedMissingGrabWhisper;
        public bool IsMuted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAudioStatics() => warnedMissingGrabWhisper = false;

        public int Active3DSources
        {
            get
            {
                int count = Count3D(ambience) + Count3D(exitSource) + Count3D(returnSource) + Count3D(wallSource);
                foreach (var voice in voices) count += Count3D(voice.Source);
                if (director != null)
                    foreach (var robot in director.Chasers)
                        if (robot != null) count += Count3D(robot.ServoSource);
                return count;
            }
        }

        static int Count3D(AudioSource source) =>
            source != null && source.isPlaying && source.spatialBlend == 1f ? 1 : 0;

        void Awake()
        {
            if (controller == null) controller = GetComponent<FinaleController>();
            if (director == null) director = GetComponent<ChaserDirector>();
            if (director != null) director.audioHub = this;
            if (controller != null)
            {
                if (config == null && controller.config != null) config = controller.config.finaleAudio;
                if (controller.entryGate != null) controller.entryGate.audioHub = this;
                if (controller.returnDoor != null) controller.returnDoor.audioHub = this;
                if (controller.nameWall != null) controller.nameWall.audioHub = this;
                if (controller.wristTag != null) controller.wristTag.audioHub = this;
            }
        }

        void OnEnable()
        {
            string selectedPlugin = AudioSettings.GetSpatializerPluginName();
            spatializerAvailable = !string.IsNullOrEmpty(selectedPlugin);
#if UNITY_EDITOR
            // Plugin enumeration is Editor-only; players query the current platform's plugin above.
            string[] availablePlugins = AudioSettings.GetSpatializerPluginNames();
            spatializerAvailable = spatializerAvailable && availablePlugins != null &&
                System.Array.IndexOf(availablePlugins, selectedPlugin) >= 0;
#endif
            if (director != null) director.RobotSpawned += OnRobotSpawned;
            if (controller != null)
            {
                controller.CaughtStarted += OnCaught;
                controller.WokeAfterDeath += OnRestart;
            }
            FlashlightBeam.AudioCue += OnFlashlightCue;
        }

        void OnDisable()
        {
            if (director != null)
                director.RobotSpawned -= OnRobotSpawned;
            if (controller != null)
            {
                controller.CaughtStarted -= OnCaught;
                controller.WokeAfterDeath -= OnRestart;
            }
            FlashlightBeam.AudioCue -= OnFlashlightCue;
            if (exitDoor != null) exitDoor.SetGlowMultiplier(1f);
            wasPresent = false;
            ClearPlayback();
        }

        void LateUpdate()
        {
            var camera = FinalePlayer.Camera;
            if (!InAudioZone(camera))
            {
                if (wasPresent)
                {
                    if (exitDoor != null) exitDoor.SetGlowMultiplier(1f);
                    ClearPlayback();
                }
                wasPresent = false;
                return;
            }
            if (!wasPresent && director != null)
                foreach (var robot in director.Chasers)
                    if (robot != null) robot.ResetAudioMotion();
            wasPresent = true;

            foreach (var voice in voices)
            {
                if (voice.Source == null || ReferenceEquals(voice.Follow, null)) continue;
                if (voice.Follow == null || !voice.Follow.gameObject.activeInHierarchy || !voice.Source.isPlaying)
                {
                    voice.Source.Stop();
                    voice.Follow = null;
                }
                else voice.Source.transform.position = voice.Follow.position;
            }

            if (controller.State == FinaleController.FinaleState.Idle) return;

            UpdateLoop(ref ambience, "Room ambience", config.darkRoomAmbience.AsSound(), transform, 1f, config.darkRoomAmbience.spatial);
            if (exitDoor != null && exitDoor.isActiveAndEnabled)
            {
                float distance = Vector3.Distance(camera.transform.position, exitDoor.transform.position);
                float proximity = Mathf.SmoothStep(0f, 1f, 1f - distance / Mathf.Max(0.1f, config.exitPulseDistance));
                float pulse = Mathf.Sin(Time.time * config.exitPulseSpeed);
                exitDoor.SetGlowMultiplier(1f + proximity * pulse * config.exitPulseAmount);
                var hum = config.coldDoorHum.clip != null ? config.coldDoorHum : config.exitHum;
                UpdateLoop(ref exitSource, "Cold door hum", hum, exitDoor.transform,
                    Mathf.Lerp(config.exitFarVolume, 1f, proximity), true);
            }
            else
            {
                if (exitSource != null && exitSource.isPlaying) exitSource.Stop();
                if (exitDoor != null) exitDoor.SetGlowMultiplier(1f);
            }
            var warm = controller.returnDoor;
            if (warm != null && warm.isActiveAndEnabled && warm.IsLit)
                UpdateLoop(ref returnSource, "Warm door hum", config.lockHum, warm.transform, 1f, true);
            else if (returnSource != null && returnSource.isPlaying) returnSource.Stop();

            if (director != null)
                foreach (var robot in director.Chasers)
                    if (robot != null && robot.isActiveAndEnabled)
                        robot.UpdateAudio(director.isActiveAndEnabled && director.Running, camera.transform.position);
        }

        bool InAudioZone(Camera camera)
        {
            if (config == null || camera == null || controller == null || !controller.isActiveAndEnabled ||
                controller.State == FinaleController.FinaleState.Escaped || controller.State == FinaleController.FinaleState.Returned)
                return false;
            var atmosphere = controller.atmosphere;
            return atmosphere != null && !atmosphere.Suppressed &&
                (atmosphere.ForceOn || atmosphere.CameraInDarkZone(camera));
        }

        void ClearPlayback()
        {
            IsMuted = false;
            foreach (var voice in voices)
            {
                StopAndUnmute(voice.Source);
                voice.Follow = null;
            }
            StopAndUnmute(ambience);
            StopAndUnmute(exitSource);
            StopAndUnmute(returnSource);
            StopAndUnmute(wallSource);
            if (director != null)
                foreach (var robot in director.Chasers)
                    if (robot != null)
                    {
                        StopAndUnmute(robot.ServoSource);
                        robot.HideWakeEyes();
                    }
        }

        static void StopAndUnmute(AudioSource source)
        {
            if (source == null) return;
            source.Stop();
            source.mute = false;
        }

        void OnRobotSpawned(Chaser robot, bool landing)
        {
            if (landing && config != null && robot != null)
                PlayAt(config.landing, robot.transform.position);
        }

        void OnCaught()
        {
            if (InAudioZone(FinalePlayer.Camera)) PlayAt(config.caught, transform.position, spatial: false);
        }

        void OnRestart()
        {
            if (InAudioZone(FinalePlayer.Camera)) PlayAt(config.restart, transform.position, spatial: false);
        }

        void OnFlashlightCue(FlashlightBeam lamp, FlashlightBeam.SoundCue cue)
        {
            if (lamp == null || !InAudioZone(FinalePlayer.Camera) ||
                controller.config == null || lamp.config != controller.config)
                return;
            switch (cue)
            {
                case FlashlightBeam.SoundCue.Toggle: Play(config.flashlightToggle, lamp.transform); break;
                case FlashlightBeam.SoundCue.Mode: Play(config.flashlightMode, lamp.transform); break;
                case FlashlightBeam.SoundCue.Flash: Play(config.flash, lamp.transform); break;
                case FlashlightBeam.SoundCue.Ready: PlayAt(config.flashReady, lamp.transform.position, spatial: false); break;
            }
        }

        internal void Play(FinaleAudioConfig.Sound sound, Transform emitter, float pitch = 1f, float volumeScale = 1f)
        {
            if (emitter != null) PlayAt(sound, emitter.position, pitch: pitch, volumeScale: volumeScale);
        }

        internal void PlayGrabWhisper()
        {
            if (config == null || !InAudioZone(FinalePlayer.Camera)) return;
            if (config.grabWhisper.clip != null)
            {
                PlayAt(config.grabWhisper, transform.position, spatial: false);
                return;
            }
            if (config.whisper.clip != null)
            {
                PlayAt(config.whisper, transform.position, spatial: false);
                return;
            }
            if (!warnedMissingGrabWhisper)
            {
                warnedMissingGrabWhisper = true;
                Debug.LogWarning("[Finale] FinaleAudioConfig.grabWhisper and whisper clips are missing; DeathCam whisper plays silently.", this);
            }
        }

        internal bool PlayWhisper(Transform emitter)
        {
            if (config == null || config.whisper.clip == null || emitter == null) return false;
            int count = 0;
            foreach (var voice in voices)
                if (voice.Whisper && voice.Source != null && voice.Source.isPlaying) count++;
            return count < config.maxSimultaneousWhispers &&
                PlayAt(config.whisper, emitter.position, follow: emitter, whisper: true);
        }

        internal bool PlayAt(FinaleAudioConfig.Sound sound, Vector3 position, bool spatial = true, float pitch = 1f,
            Transform follow = null, bool whisper = false, float volumeScale = 1f)
        {
            if (!isActiveAndEnabled || sound.clip == null) return false;
            Voice available = null;
            for (int i = voices.Count - 1; i >= 0; i--)
            {
                var voice = voices[i];
                if (voice.Source == null) { voices.RemoveAt(i); continue; }
                if (!voice.Source.isPlaying) { available = voice; break; }
                if (voice.Source.priority > sound.priority &&
                    (available == null || voice.Source.priority > available.Source.priority)) available = voice;
            }
            if (available == null || available.Source.isPlaying && voices.Count < VoiceLimit)
            {
                if (voices.Count >= VoiceLimit) return false;
                available = new Voice { Source = CreateSource("Finale cue", transform) };
                voices.Add(available);
            }
            var source = available.Source;
            source.Stop();
            available.Follow = follow;
            available.Whisper = whisper;
            source.transform.position = position;
            Configure(source, sound, spatial, false, pitch, volumeScale);
            source.Play();
            return true;
        }

        int VoiceLimit => config != null ? Mathf.Clamp(config.oneShotVoiceLimit, 1, 16) : 12;

        internal AudioSource CreateSource(string label, Transform parent)
        {
            var holder = new GameObject(label);
            holder.transform.SetParent(parent, false);
            var source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        internal void Configure(AudioSource source, FinaleAudioConfig.Sound sound, bool spatial, bool loop, float pitch = 1f, float volumeScale = 1f)
        {
            source.clip = sound.clip;
            source.volume = Mathf.Clamp01(sound.volume * volumeScale);
            float lo = Mathf.Clamp(sound.pitchRange.x <= 0f ? 1f : sound.pitchRange.x, 0.1f, 3f);
            float hi = Mathf.Clamp(sound.pitchRange.y <= 0f ? 1f : sound.pitchRange.y, lo, 3f);
            source.pitch = Mathf.Clamp(pitch * Random.Range(lo, hi), 0.1f, 3f);
            source.minDistance = Mathf.Max(0f, sound.minDistance);
            source.maxDistance = Mathf.Max(source.minDistance + 0.1f, sound.maxDistance);
            source.priority = sound.priority;
            source.spatialBlend = spatial ? 1f : 0f;
            source.spatialize = spatial && spatializerAvailable;
            source.loop = loop;
            source.mute = IsMuted;
        }

        void UpdateLoop(ref AudioSource source, string label, FinaleAudioConfig.Sound sound, Transform emitter, float gain, bool spatial)
        {
            if (sound.clip == null) { if (source != null) source.Stop(); return; }
            // Keep room-owned sources on the hub even if a door is removed.
            if (source == null) source = CreateSource(label, transform);
            source.transform.position = emitter.position;
            if (source.clip != sound.clip || !source.isPlaying)
            {
                Configure(source, sound, spatial, true);
                source.volume = sound.volume * gain;
                source.Play();
            }
            else source.volume = sound.volume * gain;
        }

        internal void StartWallSound(FinaleAudioConfig.Sound sound, Vector3 point)
        {
            StopWallSound();
            if (sound.clip == null || !isActiveAndEnabled) return;
            if (wallSource == null) wallSource = CreateSource("Name wall strokes", transform);
            wallSource.transform.position = point;
            Configure(wallSource, sound, true, true);
            wallSource.Play();
        }

        internal void StopWallSound()
        {
            if (wallSource != null) wallSource.Stop();
        }

        internal void ToggleMute()
        {
            if (!InAudioZone(FinalePlayer.Camera)) return;
            IsMuted = !IsMuted;
            wasPresent = true;
            foreach (var voice in voices) SetMute(voice.Source);
            SetMute(ambience);
            SetMute(exitSource);
            SetMute(returnSource);
            SetMute(wallSource);
            if (director != null)
                foreach (var robot in director.Chasers)
                    if (robot != null) SetMute(robot.ServoSource);
        }

        void SetMute(AudioSource source)
        {
            if (source != null) source.mute = IsMuted;
        }
    }
}
