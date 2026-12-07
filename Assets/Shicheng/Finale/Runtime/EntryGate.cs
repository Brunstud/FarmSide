using System.Collections.Generic;
using KuriSubtitle;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    public sealed class EntryGate : MonoBehaviour
    {
        public enum GateState { Locked, Unlocked, Open, Sealed }

        public const string SignalUnlocked = "finale:gate_unlocked";
        public const string SignalOpen = "finale:gate_open";

        public FinaleConfig config;
        public Transform hinge;
        public BoxCollider leaf;
        public AudioSource audioSource;
        internal FinaleAudio audioHub;

        public GateState State { get; private set; }
        public bool CanUnlock => State == GateState.Locked && !opening;
        internal bool RequirePhysicalAccess { get; set; }
        internal bool UsedDebugUnlock { get; private set; }

        readonly Dictionary<string, float> voiceReadyAt = new();
        Transform leftHand, rightHand;
        Quaternion closedRotation;
        AudioClip creak, click;
        SubtitlePlayer subtitles;
        bool opening;
        float elapsed;

        void Awake()
        {
            if (hinge != null) closedRotation = hinge.localRotation;
        }

        void Update()
        {
            if (State == GateState.Open || config == null || leaf == null || hinge == null) return;
            if (opening)
            {
                elapsed += Time.deltaTime;
                float progress = config.gateOpenSeconds > 0f ? Mathf.Clamp01(elapsed / config.gateOpenSeconds) : 1f;
                SetAngle(Mathf.SmoothStep(0f, 1f, progress));
                if (progress >= 1f)
                {
                    OpenImmediately();
                    GameEvents.Raise(SignalOpen);
                }
                return;
            }

            if (!PlayerIsPushing()) return;
            if (State == GateState.Locked)
            {
                if (RequirePhysicalAccess || !config.SkipGateRequirements) { Speak(config.gateLockedText); return; }
                UsedDebugUnlock = true;
                State = GateState.Unlocked;
            }

            opening = true;
            if (audioHub != null && audioHub.config != null) audioHub.Play(audioHub.config.gateCreak, hinge);
            else Play(config.gateCreakClip, ref creak, config.gateCreakFrequency, config.gateOpenSeconds, true);
        }

        bool PlayerIsPushing()
        {
            if (leftHand == null) leftHand = FinalePlayer.FindController(InteractorHandedness.Left);
            if (rightHand == null) rightHand = FinalePlayer.FindController(InteractorHandedness.Right);
            if (HandNearLeaf(leftHand) || HandNearLeaf(rightHand)) return true;

            var camera = FinalePlayer.Camera;
            if (camera == null) return false;
            Vector3 point = camera.transform.position;
            Vector3 closest = leaf.ClosestPoint(point);
            Vector3 toward = closest - point;
            if (toward.sqrMagnitude == 0f) toward = leaf.transform.TransformPoint(leaf.center) - point;
            return Vector3.Distance(point, closest) < config.gateHeadDistance
                && Vector3.Dot(camera.transform.forward, toward.normalized) > config.gateHeadFacingDot;
        }

        bool HandNearLeaf(Transform hand)
        {
            return hand != null && hand.gameObject.activeInHierarchy
                && Vector3.Distance(hand.position, leaf.ClosestPoint(hand.position)) < config.gateHandDistance;
        }

        internal void Speak(string line)
        {
            var camera = FinalePlayer.Camera;
            if (camera == null || string.IsNullOrWhiteSpace(line)) return;
            float now = Time.unscaledTime;
            if (voiceReadyAt.TryGetValue(line, out float readyAt) && now < readyAt) return;
            voiceReadyAt[line] = now + config.gateVoiceCooldown;
            if (subtitles == null)
            {
                var caption = new GameObject("Gate Subtitle", typeof(RectTransform), typeof(Canvas), typeof(SubtitlePlayer));
                caption.transform.SetParent(transform, false);
                caption.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)caption.transform;
                rect.pivot = new Vector2(0.5f, 0f);
                rect.sizeDelta = new Vector2(800f, 400f);
                subtitles = caption.GetComponent<SubtitlePlayer>();
                subtitles.ConfigureEnglish(config.innerVoiceSubtitleStyle, config.subtitleFontSet);
                subtitles.ForcedLanguage = SubtitleLanguage.En;
                subtitles.SpeakerTintOverride = config.innerVoiceColor;
            }

            var view = camera.transform;
            // Keep the shared world-space subtitles on the player's side of the closed door.
            float distance = config.innerVoiceDistance;
            if (leaf != null && leaf.enabled && leaf.Raycast(new Ray(view.position, view.forward), out var hit, distance))
                distance = Mathf.Max(camera.nearClipPlane * 1.1f, hit.distance - camera.nearClipPlane);
            subtitles.transform.SetPositionAndRotation(
                view.position + view.forward * distance + view.up * (config.innerVoiceHeightOffset * distance / config.innerVoiceDistance),
                view.rotation);
            subtitles.transform.localScale = Vector3.one * (0.0015f * distance / config.innerVoiceDistance);
            subtitles.Show(line, null, null);
            subtitles.FinishCurrent();
        }

        internal void PrepareStageEntrance()
        {
            if (State == GateState.Locked) State = GateState.Unlocked;
        }

        public void Unlock() => Unlock(null);

        internal void Unlock(Transform keyLock)
        {
            if (!CanUnlock || config == null) return;
            State = GateState.Unlocked;
            if (audioHub != null && audioHub.config != null)
                audioHub.Play(audioHub.config.keyClick, keyLock != null ? keyLock : transform);
            else Play(config.lockClickClip, ref click, config.lockClickFrequency, config.lockClickSeconds, false);
            GameEvents.Raise(SignalUnlocked);
        }

        internal void SealForEnding()
        {
            State = GateState.Sealed;
            opening = false;
            SetAngle(0f);
            leaf.enabled = true;
            enabled = false;
        }

        public void OpenImmediately()
        {
            if (State == GateState.Sealed) return;
            SetAngle(1f);
            if (leaf != null) leaf.enabled = false;
            opening = false;
            State = GateState.Open;
        }

        void SetAngle(float fraction)
        {
            if (hinge != null && config != null)
                hinge.localRotation = closedRotation * Quaternion.AngleAxis(-config.gateOpenAngle * fraction, Vector3.up);
        }

        void Play(AudioClip assigned, ref AudioClip placeholder, float frequency, float duration, bool isCreak)
        {
            if (audioSource == null) return;
            if (assigned == null && placeholder == null)
            {
                int sampleRate = Mathf.Max(1, config.gatePlaceholderSampleRate);
                var samples = new float[Mathf.Max(1, Mathf.CeilToInt(duration * sampleRate))];
                var random = new System.Random(0);
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / sampleRate;
                    float progress = (float)i / samples.Length;
                    float envelope = isCreak ? Mathf.Sin(progress * Mathf.PI) : 1f - progress;
                    float phase = 2f * Mathf.PI * frequency * t;
                    float tone = Mathf.Sin(phase + (isCreak ? Mathf.Sin(phase * 0.07f) * 3f : 0f));
                    float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                    samples[i] = (tone * 0.65f + noise * 0.35f) * envelope * envelope;
                }
                placeholder = AudioClip.Create(isCreak ? "Gate creak" : "Lock click", samples.Length, 1, sampleRate, false);
                placeholder.SetData(samples, 0);
            }
            audioSource.PlayOneShot(assigned != null ? assigned : placeholder,
                assigned != null ? 1f : config.gatePlaceholderVolume);
        }

        void OnDestroy()
        {
            if (creak != null) Destroy(creak);
            if (click != null) Destroy(click);
        }
    }
}

