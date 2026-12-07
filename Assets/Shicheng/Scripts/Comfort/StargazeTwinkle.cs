using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEngine;

namespace FarmSide.Comfort
{
    /// <summary>
    /// I-B: stronger star twinkle, only while the player stargazes (Day 1 d1_stars). Main's StarField (a paused ParticleSystem,
    /// shader FarmSide/Stars) already twinkles per star (random phase in the vertex alpha) through _Twinkle (amount) and
    /// _TwinkleSpeed. This component only raises those two values while stargazing; nothing shared is edited:
    ///   - amount: StarField.twinkle (its public field; StarField copies it into the renderer's MaterialPropertyBlock each frame);
    ///   - speed: written into the same renderer MaterialPropertyBlock (the shared material is untouched).
    /// Signals: story emits stargaze:start / stargaze:end (day1.story d1_stars). Fade 1 s both ways. The component is disabled
    /// (no Update at all) whenever the weight is 0 and no stargaze is running; the baseline values are restored exactly.
    /// S6: the stars are also brighter and bigger while stargazing (<see cref="stargazeStarBoost"/>, faded with the same weight).
    /// The shader has no size / brightness property and _Shared is not ours, so the boost multiplies the _Fade the StarField writes
    /// every frame (after it, LateUpdate order 200): a soft dot with alpha core^2 * fade grows its bright core and its halo, so the
    /// star reads brighter and larger. Nothing else (no new effect). Restored by StarField itself on the next frame.
    /// Safety net: auto-end after <see cref="maxSeconds"/>, and on sleep:start / player_awake (interrupted story, load, death).
    /// U-D: while <see cref="StargazeClimaxSettings.enabled"/> the constant S6 boost is replaced by the climax curve (StargazeClimaxRig: rises with the
    /// stargazing song, flashes on its first beat, settles); everything is put back by Restore (also when the StarField is destroyed by a reload).
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(200)]
    public sealed class StargazeTwinkle : MonoBehaviour
    {
        public const string SignalStart = "stargaze:start";
        public const string SignalEnd = "stargaze:end";

        [Header("Twinkle while stargazing")]
        [Tooltip("Dim depth of each star (shader _Twinkle, 0..1). 0 = steady, 1 = fully dimming. The sky's normal value is the StarField's own (0.3).")]
        [Range(0f, 1f)] public float twinkleAmount = 0.75f;
        [Tooltip("Twinkle speed (shader _TwinkleSpeed). The sky's normal value is the material's (1.5).")]
        [Min(0f)] public float twinkleSpeed = 3f;
        [Tooltip("Slow random wobble of the amount (0 = none, 0.3 = +-30 %), so the sparkle never looks like a metronome.")]
        [Range(0f, 0.5f)] public float amountNoise = 0.25f;
        [Tooltip("Noise rate in Hz.")]
        [Min(0.01f)] public float noiseRate = 0.35f;
        [Tooltip("Fade in / out (real seconds).")]
        [Min(0.05f)] public float fadeSeconds = 1f;
        [Header("Star boost while stargazing (S6)")]
        [Tooltip("Brightness and apparent size of the stars while stargazing (1 = no boost). Multiplies the shader's _Fade, faded in / out with the twinkle. " +
                 "U-D: replaced by the climax curve (Resources/StargazeClimaxConfig, or its C# defaults) unless that is switched off.")]
        [Min(1f)] public float stargazeStarBoost = 1.8f;
        [Tooltip("Safety net: switch off after this many real seconds if stargaze:end never arrives.")]
        [Min(10f)] public float maxSeconds = 300f;

        static StargazeTwinkle instance;
        static readonly int SpeedId = Shader.PropertyToID("_TwinkleSpeed");
        static readonly int FadeId = Shader.PropertyToID("_Fade");
        float lastBoosted = -1f;
        readonly StargazeClimaxRig climax = new StargazeClimaxRig();
        ParticleSystem starParticles;

        /// <summary>True from stargaze:start until stargaze:end (the fade-out is not counted). FovRestrictor stays off meanwhile.</summary>
        public static bool Active => instance != null && instance.wanted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => GetOrAdd();

        public static StargazeTwinkle GetOrAdd()
        {
            if (instance != null) return instance;
            var go = new GameObject("Shicheng Stargaze Twinkle");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StargazeTwinkle>();
            return instance;
        }

        StarField stars;
        ParticleSystemRenderer psr;
        MaterialPropertyBlock block;
        bool wanted, captured, warned;
        float weight, startedAt, baseAmount, baseSpeed, nextScan;

        void Awake()
        {
            instance = this;
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
            enabled = false;   // nothing runs until stargaze:start
        }

        void OnDestroy()
        {
            StoryBus.Signal -= OnSignal;
            Restore();
            if (instance == this) instance = null;
        }

        internal static void CancelForStage() => instance?.OnSignal(SignalEnd);

        void OnSignal(string id)
        {
            switch (id)
            {
                case SignalStart:
                    wanted = true;
                    startedAt = Time.unscaledTime;
                    enabled = true;
                    climax.Begin(starParticles);   // U-D (a no-op when disabled in the settings)
                    break;
                case SignalEnd:
                case SignalMemory.SignalSleepStart:
                case SignalMemory.SignalAwake:
                    wanted = false;   // Update fades out, restores the baseline and disables itself
                    climax.End();     // U-D: the curve stands still, the dialogue gate opens at once
                    break;
            }
        }

        void Update()
        {
            // U-D: the StarField is gone (a scene reload / unload): nothing to restore on it, the stargazing is over
            if (captured && stars == null)
            {
                captured = false;
                psr = null;
                starParticles = null;
                wanted = false;
                weight = 0f;
                climax.Restore();
            }
            if (wanted && Time.unscaledTime - startedAt > maxSeconds) { wanted = false; climax.End(); }
            weight = Mathf.MoveTowards(weight, wanted ? 1f : 0f, Time.unscaledDeltaTime / fadeSeconds);

            if (weight <= 0f && !wanted)
            {
                Restore();
                enabled = false;
                return;
            }
            if (!Bind()) return;

            float noise = amountNoise <= 0f ? 1f
                : 1f + amountNoise * (Mathf.PerlinNoise(Time.unscaledTime * noiseRate, 17.3f) * 2f - 1f);
            // U-D: with the climax on, the twinkle is the sky's own until the rise starts and then BUILDS with the climb (amount with the
            // energy, speed with energy^exponent: gentle during the rise, fast only for the seconds around the peak). Off = the old constant twinkle.
            float build = climax.Active ? Mathf.Clamp01(climax.Energy) : 1f;
            float speedTarget = climax.Active ? baseSpeed * (1f + climax.TwinkleExtra) : twinkleSpeed;
            stars.twinkle = Mathf.Lerp(baseAmount, Mathf.Clamp01(twinkleAmount * noise), weight * build);
            Write(Mathf.Lerp(baseSpeed, speedTarget, weight));
            if (wanted && climax.Active) climax.Tick(Time.unscaledDeltaTime, starParticles, stars.transform);   // U-D
        }

        void LateUpdate()
        {
            climax.LateApply(weight);   // U-D: sky exposure, after SkyController's LateUpdate (order 200)
            float boost = climax.Active ? climax.Boost : stargazeStarBoost;
            if (!captured || psr == null || weight <= 0f || boost <= 1f) { lastBoosted = -1f; return; }
            psr.GetPropertyBlock(block);
            float fade = block.GetFloat(FadeId);
            // 0 = the stars are off (day) or not written yet; equal to our own last value = StarField has not rewritten it this frame
            if (fade <= 0.001f || Mathf.Approximately(fade, lastBoosted)) return;
            lastBoosted = fade * Mathf.Lerp(1f, boost, weight);
            block.SetFloat(FadeId, lastBoosted);
            psr.SetPropertyBlock(block);
        }

        /// <summary>Find StarField once (it is in Main) and remember the sky's own values. False while it is not there.</summary>
        bool Bind()
        {
            if (stars != null && captured) return true;
            if (Time.unscaledTime < nextScan) return false;
            nextScan = Time.unscaledTime + 1f;
            stars = FindFirstObjectByType<StarField>();
            if (stars == null)
            {
                if (!warned) { warned = true; Debug.LogWarning("[StargazeTwinkle] No StarField in the loaded scenes; the stars keep their normal twinkle.", this); }
                return false;
            }
            psr = stars.GetComponent<ParticleSystemRenderer>();
            if (psr == null) return false;
            starParticles = stars.GetComponent<ParticleSystem>();
            block = new MaterialPropertyBlock();
            baseAmount = stars.twinkle;
            var mat = psr.sharedMaterial;
            baseSpeed = mat != null && mat.HasProperty(SpeedId) ? mat.GetFloat(SpeedId) : 1.5f;
            captured = true;
            return true;
        }

        void Write(float speed)
        {
            psr.GetPropertyBlock(block);
            block.SetFloat(SpeedId, speed);
            psr.SetPropertyBlock(block);
        }

        void Restore()
        {
            climax.Restore(starParticles);   // U-D: star colours, sky exposure, gate, meteors
            if (!captured || stars == null || psr == null) { captured = false; return; }
            stars.twinkle = baseAmount;
            Write(baseSpeed);
            captured = false;
        }
    }
}
