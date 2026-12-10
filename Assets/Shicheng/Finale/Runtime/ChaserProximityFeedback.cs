using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    /// <summary>
    /// Proximity warning feedback for Finale chasers (Batch 2):
    ///   - 2D heartbeat AudioSource timed by distance-mapped BPM (no spatialization; silent with once-warning if no clip).
    ///   - Stereo controller haptics synced to each heartbeat inside hapticDistance, weighted left/right by angle.
    ///   - Strong both-hand haptic + red peripheral edge flash when a chaser starts Reaching.
    ///   - Dark-red peripheral edge vignette pulse only when the nearest moving chaser is out of view and close.
    /// Attached and configured automatically by FinaleController.Awake.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChaserProximityFeedback : MonoBehaviour
    {
        public FinaleController controller;
        public ChaserDirector director;
        public FinaleConfig config;

        AudioSource heartbeatSource;
        float beatTimer = float.MaxValue;
        float heartbeatFade;
        float beatPulse;
        float beatPulseTargetAlpha;
        float reachPulseAlpha;
        float edgeOverrideAlpha;
        bool subscribed;

        GameObject edgeQuad;
        Camera edgeAttachedTo;
        Material edgeMaterial;
        Texture2D edgeTexture;

        static bool warnedMissingHeartbeatClip;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => warnedMissingHeartbeatClip = false;

        public void Configure(FinaleController ctrl, ChaserDirector dir, FinaleConfig cfg)
        {
            if (director != dir && subscribed && director != null)
            {
                director.ChaserReachStarted -= OnChaserReachStarted;
                subscribed = false;
            }
            controller = ctrl;
            director = dir;
            config = cfg;
            EnsureSubscription();
        }

        void Awake()
        {
            if (controller == null) controller = GetComponent<FinaleController>();
            if (director == null) director = GetComponent<ChaserDirector>();
            if (config == null && controller != null) config = controller.config;
        }

        void OnEnable() => EnsureSubscription();

        void OnDisable()
        {
            if (subscribed && director != null)
            {
                director.ChaserReachStarted -= OnChaserReachStarted;
                subscribed = false;
            }
            StopFeedback();
        }

        void OnDestroy()
        {
            if (edgeQuad != null) Destroy(edgeQuad);
            if (edgeMaterial != null) Destroy(edgeMaterial);
            if (edgeTexture != null) Destroy(edgeTexture);
        }

        void EnsureSubscription()
        {
            if (subscribed || director == null || !isActiveAndEnabled) return;
            director.ChaserReachStarted += OnChaserReachStarted;
            subscribed = true;
        }

        public void StopFeedback()
        {
            heartbeatFade = 0f;
            beatPulse = 0f;
            beatPulseTargetAlpha = 0f;
            reachPulseAlpha = 0f;
            edgeOverrideAlpha = 0f;
            beatTimer = float.MaxValue;
            if (heartbeatSource != null && heartbeatSource.isPlaying) heartbeatSource.Stop();
            UpdateEdgeVisual(0f);
        }

        public void SetEdgeOverride(float alpha)
        {
            edgeOverrideAlpha = Mathf.Clamp01(alpha);
            UpdateEdgeVisual(Mathf.Max(edgeOverrideAlpha, Mathf.Max(beatPulse * beatPulseTargetAlpha, reachPulseAlpha)));
        }

        public void SendDualHaptic(float amplitude, float duration) =>
            SendHaptic(amplitude, duration, HapticsUtility.Controller.Both);

        void OnChaserReachStarted(Chaser c)
        {
            if (config == null || controller == null || controller.State != FinaleController.FinaleState.Running) return;
            SendHaptic(config.reachHapticStrength, config.reachHapticDuration, HapticsUtility.Controller.Both);
            reachPulseAlpha = Mathf.Max(reachPulseAlpha, config.reachEdgeAlpha);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (config == null)
            {
                UpdateEdgeVisual(edgeOverrideAlpha);
                return;
            }

            float reachDecay = config.reachEdgeAlpha / Mathf.Max(0.05f, config.reachEdgeDecaySeconds);
            reachPulseAlpha = Mathf.MoveTowards(reachPulseAlpha, 0f, reachDecay * dt);
            beatPulse = Mathf.MoveTowards(beatPulse, 0f, dt / Mathf.Max(0.05f, config.edgePulseDecaySeconds));

            bool active = controller != null && controller.State == FinaleController.FinaleState.Running
                && director != null && director.Running
                && director.ChaserMode == FinaleConfig.ChaserMode.Normal
                && FinalePlayer.Exists && FinalePlayer.Camera != null;

            Chaser nearest = null;
            float nearestDist = float.PositiveInfinity;
            if (active)
            {
                Vector3 feet = FinalePlayer.Feet;
                var chasers = director.Chasers;
                for (int i = 0; i < chasers.Count; i++)
                {
                    var c = chasers[i];
                    if (c == null || !c.IsActivelyChasing || c.IsLitByFreezingBeam || c.DebugFrozen) continue;
                    float d = FinalePlayer.Flat(c.transform.position, feet);
                    if (d < nearestDist)
                    {
                        nearestDist = d;
                        nearest = c;
                    }
                }
            }

            if (active && nearest != null && nearestDist <= config.heartbeatDistance)
            {
                heartbeatFade = Mathf.MoveTowards(heartbeatFade, 1f, dt / 0.15f);
                float bpm = ChaserPacingMath.HeartbeatBpm(
                    nearestDist, config.heartbeatDistance, config.heartbeatMinDistance,
                    config.heartbeatBpmMin, config.heartbeatBpmMax);
                float targetVol = ChaserPacingMath.HeartbeatVolume(
                    nearestDist, config.heartbeatDistance, config.heartbeatMinDistance,
                    config.heartbeatVolumeMin, config.heartbeatVolumeMax);
                float period = 60f / Mathf.Max(1f, bpm);

                if (beatTimer > period) beatTimer = period;   // beat immediately on entering range
                beatTimer += dt;
                if (beatTimer >= period)
                {
                    beatTimer %= period;
                    TriggerBeat(nearest, nearestDist, targetVol);
                }
            }
            else
            {
                heartbeatFade = Mathf.MoveTowards(heartbeatFade, 0f, dt / Mathf.Max(0.05f, config.heartbeatFadeOutSeconds));
                if (heartbeatFade <= 0.001f) beatTimer = float.MaxValue;
            }

            if (heartbeatSource != null && heartbeatSource.isPlaying)
            {
                bool muted = director != null && director.audioHub != null && director.audioHub.IsMuted;
                heartbeatSource.volume = muted ? 0f : heartbeatSource.volume;
                if (heartbeatFade <= 0.001f) heartbeatSource.Stop();
            }

            float totalEdgeAlpha = Mathf.Clamp01(Mathf.Max(edgeOverrideAlpha, Mathf.Max(beatPulse * beatPulseTargetAlpha, reachPulseAlpha)));
            UpdateEdgeVisual(totalEdgeAlpha);
        }

        void TriggerBeat(Chaser nearest, float dist, float volume)
        {
            PlayHeartbeatAudio(volume * heartbeatFade);

            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            Transform camT = cam.transform;

            if (dist <= config.hapticDistance)
            {
                Vector3 toRobot = nearest.HeadPoint - camT.position;
                toRobot.y = 0f;
                Vector3 camRight = camT.right;
                camRight.y = 0f;
                float side = (toRobot.sqrMagnitude > 1e-4f && camRight.sqrMagnitude > 1e-4f)
                    ? Vector3.Dot(toRobot.normalized, camRight.normalized)
                    : 0f;

                float baseStrength = ChaserPacingMath.HapticStrength(
                    dist, config.hapticDistance, config.hapticMinDistance,
                    config.hapticStrengthMin, config.hapticStrengthMax);
                ChaserPacingMath.SplitStereoHaptic(baseStrength, side, config.hapticOffSideScale, out float leftAmp, out float rightAmp);
                SendHaptic(leftAmp, config.hapticBeatDuration, HapticsUtility.Controller.Left);
                SendHaptic(rightAmp, config.hapticBeatDuration, HapticsUtility.Controller.Right);
            }

            if (dist <= config.edgeDistance)
            {
                Vector3 toHead = nearest.HeadPoint - camT.position;
                if (toHead.sqrMagnitude > 1e-4f && Vector3.Angle(camT.forward, toHead) > config.edgeOutOfViewAngle)
                {
                    beatPulse = 1f;
                    float t = Mathf.InverseLerp(config.edgeDistance, config.hapticMinDistance, dist);
                    beatPulseTargetAlpha = Mathf.Min(config.edgePulseMaxAlpha, Mathf.Lerp(config.edgePulseMaxAlpha * 0.4f, config.edgePulseMaxAlpha, t));
                }
            }
        }

        void PlayHeartbeatAudio(float effectiveVolume)
        {
            var hub = director != null ? director.audioHub : null;
            var audioCfg = hub != null ? hub.config : (config != null ? config.finaleAudio : null);
            if (audioCfg == null || audioCfg.heartbeat.clip == null)
            {
                if (!warnedMissingHeartbeatClip)
                {
                    warnedMissingHeartbeatClip = true;
                    Debug.LogWarning("[Finale] FinaleAudioConfig.heartbeat clip is missing; heartbeat plays silently.", this);
                }
                return;
            }
            if (hub != null && hub.IsMuted) return;

            if (heartbeatSource == null)
            {
                var go = new GameObject("Proximity heartbeat");
                go.transform.SetParent(transform, false);
                heartbeatSource = go.AddComponent<AudioSource>();
                heartbeatSource.playOnAwake = false;
                heartbeatSource.loop = false;
                heartbeatSource.spatialBlend = 0f;
                heartbeatSource.dopplerLevel = 0f;
            }
            heartbeatSource.clip = audioCfg.heartbeat.clip;
            heartbeatSource.priority = audioCfg.heartbeat.priority;
            heartbeatSource.volume = Mathf.Clamp01(effectiveVolume * (audioCfg.heartbeat.volume > 0f ? audioCfg.heartbeat.volume : 1f));
            heartbeatSource.PlayOneShot(audioCfg.heartbeat.clip, 1f);
        }

        void SendHaptic(float amplitude, float duration, HapticsUtility.Controller target)
        {
            if (amplitude <= 0.001f || duration <= 0f) return;
            if (HapticsUtility.SendHapticImpulse(amplitude, duration, target)) return;

            if (target == HapticsUtility.Controller.Left || target == HapticsUtility.Controller.Both)
                SendFallbackHaptic(InteractorHandedness.Left, amplitude, duration);
            if (target == HapticsUtility.Controller.Right || target == HapticsUtility.Controller.Both)
                SendFallbackHaptic(InteractorHandedness.Right, amplitude, duration);
        }

        static void SendFallbackHaptic(InteractorHandedness hand, float amplitude, float duration)
        {
            Transform controllerTransform = FinalePlayer.FindController(hand);
            if (controllerTransform == null) return;
            var player = controllerTransform.GetComponentInChildren<HapticImpulsePlayer>(true);
            if (player != null) player.SendHapticImpulse(amplitude, duration);
        }

        void UpdateEdgeVisual(float alpha)
        {
            if (alpha <= 0.001f)
            {
                if (edgeQuad != null && edgeQuad.activeSelf) edgeQuad.SetActive(false);
                return;
            }
            if (!EnsureEdgeQuad()) return;
            Color c = config != null ? config.edgeDangerColor : new Color(0.45f, 0.02f, 0.02f, 1f);
            c.a = Mathf.Clamp01(alpha);
            if (edgeMaterial.HasProperty(BaseColorId)) edgeMaterial.SetColor(BaseColorId, c);
            if (edgeMaterial.HasProperty(ColorId)) edgeMaterial.SetColor(ColorId, c);
            if (!edgeQuad.activeSelf) edgeQuad.SetActive(true);
        }

        bool EnsureEdgeQuad()
        {
            var cam = FinalePlayer.Camera;
            if (cam == null) return false;
            if (edgeQuad != null && edgeAttachedTo == cam) return true;
            if (edgeQuad != null) Destroy(edgeQuad);

            if (edgeTexture == null) edgeTexture = BuildRadialEdgeTexture(128);
            if (edgeMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) return false;
                edgeMaterial = new Material(shader);
                ScreenFader.MakeTransparent(edgeMaterial);
                edgeMaterial.renderQueue = 4985;   // drawn beneath ScreenFader (5000)
                if (edgeMaterial.HasProperty(BaseMapId)) edgeMaterial.SetTexture(BaseMapId, edgeTexture);
                edgeMaterial.mainTexture = edgeTexture;
            }

            edgeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            edgeQuad.name = "FinaleDangerEdge";
            Destroy(edgeQuad.GetComponent<Collider>());
            var renderer = edgeQuad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = edgeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            edgeQuad.transform.SetParent(cam.transform, false);
            float dist = Mathf.Max(0.25f, cam.nearClipPlane + 0.05f);
            float height = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f;
            float width = height * Mathf.Max(0.5f, cam.aspect);
            edgeQuad.transform.localPosition = new Vector3(0f, 0f, dist);
            edgeQuad.transform.localRotation = Quaternion.identity;
            edgeQuad.transform.localScale = new Vector3(width, height, 1f);
            edgeAttachedTo = cam;
            return true;
        }

        static Texture2D BuildRadialEdgeTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "FinaleDangerEdgeTex"
            };
            var pixels = new Color32[size * size];
            float inv = 2f / (size - 1);
            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.SmoothStep(0.58f, 1.05f, r);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(edge) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
