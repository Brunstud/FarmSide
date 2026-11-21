using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    // Menu presentation that follows the device-time sky: fog, night ambient, the manor window,
    // day seeds / night fireflies and the ambience loops. It only reads MenuLocalSky; sky timing and
    // ownership stay with MenuLocalSky. During Ending A free roam Main's SkyController owns the fog colour.
    // The fog colour is the sky's own horizon colour (MenuSkyHorizon), mixed slightly towards a day/night
    // tint, so fogged hills meet the skybox without a grey band.
    [ExecuteAlways]
    [DefaultExecutionOrder(210)]
    public sealed class MenuAtmosphere : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] MenuConfig config;
        [SerializeField] MenuLocalSky localSky;
        [SerializeField] Renderer windowGlow;
        [SerializeField] ParticleSystem daySeeds;
        [SerializeField] ParticleSystem nightFireflies;
        [SerializeField] AudioSource dayAmbience;
        [SerializeField] AudioSource nightAmbience;

        SkyController mainSky;
        MaterialPropertyBlock block;
        float seedRate, fireflyRate, shownNight = -1f, nextSkySearch;
        bool captured, savedFog;
        FogMode savedFogMode;
        float savedDensity;
        Color savedFogColour, savedAmbient;

        /// <summary>0 by day, 1 at full night, as currently presented.</summary>
        public float Night => Mathf.Max(0f, shownNight);

        public void Configure(MenuConfig settings, MenuLocalSky sky, Renderer window, ParticleSystem seeds,
            ParticleSystem fireflies, AudioSource day, AudioSource night)
        {
            config = settings;
            localSky = sky;
            windowGlow = window;
            daySeeds = seeds;
            nightFireflies = fireflies;
            dayAmbience = day;
            nightAmbience = night;
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (daySeeds != null) seedRate = daySeeds.emission.rateOverTimeMultiplier;
            if (nightFireflies != null) fireflyRate = nightFireflies.emission.rateOverTimeMultiplier;
        }

        void OnDisable()
        {
            RestoreScene();
#if UNITY_EDITOR
            HookFogPreview(false);
#endif
        }

        void FindMainSky()
        {
            if (mainSky != null || Time.realtimeSinceStartup < nextSkySearch) return;
            // Main may not be loaded (standalone preview); look again at most once a second.
            nextSkySearch = Time.realtimeSinceStartup + 1f;
            mainSky = FindAnyObjectByType<SkyController>();
        }

        void Update()
        {
            if (!Application.isPlaying || config == null) return;
            float night;
            bool ownsFogColour = true;
            FindMainSky();
            if (localSky != null && localSky.IsAttached)
                night = localSky.Night;
            else if (mainSky != null && mainSky.isActiveAndEnabled)
            {
                // Ending A free roam: the farm clock drives Main's sky and fog colour.
                night = mainSky.NightFactor;
                ownsFogColour = false;
            }
            else
            {
                var now = DateTime.Now;
                float hour = now.Hour + now.Minute / 60f;
                night = hour < 5.5f || hour > 19.5f ? 1f : 0f;
            }

            shownNight = shownNight < 0f ? night : Mathf.MoveTowards(shownNight, night, Time.unscaledDeltaTime * 0.5f);
            ApplyScene(ownsFogColour);
            ApplyProps();
        }

        /// <summary>
        /// Fog colour: the horizon colour of the sky being rendered, mixed towards the day or night tint.
        /// Falls back to Main's fog gradient when the skybox is not procedural.
        /// </summary>
        public Color FogColour(Material sky, float night)
        {
            Color horizon;
            if (MenuSkyHorizon.TryHorizon(sky, RenderSettings.sun, out var linear))
            {
                linear.r = Mathf.Clamp01(linear.r);
                linear.g = Mathf.Clamp01(linear.g);
                linear.b = Mathf.Clamp01(linear.b);
                horizon = linear.gamma;
            }
            else if (mainSky != null && mainSky.fogColor != null)
                horizon = mainSky.fogColor.Evaluate(Mathf.Repeat(GameClock.I != null ? GameClock.I.hour : 12f, 24f) / 24f);
            else
                horizon = Color.Lerp(new Color(0.75f, 0.82f, 0.90f), new Color(0.08f, 0.10f, 0.15f), night);
            var tint = Color.Lerp(config.fogDayTint, config.fogNightTint, night);
            var colour = Color.Lerp(horizon, tint, Mathf.Lerp(config.fogTintBlend.x, config.fogTintBlend.y, night));
            colour.a = 1f;
            return colour;
        }

        Material CurrentSky => localSky != null && localSky.SkyMaterial != null ? localSky.SkyMaterial : RenderSettings.skybox;

        void ApplyScene(bool ownsFogColour)
        {
            // RenderSettings belong to the active scene; never write Main's.
            if (gameObject.scene != SceneManager.GetActiveScene()) return;
            if (!captured)
            {
                captured = true;
                savedFog = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedDensity = RenderSettings.fogDensity;
                savedFogColour = RenderSettings.fogColor;
                savedAmbient = RenderSettings.ambientLight;
            }

            // Same fog mode as Main, so the build keeps one set of fog shader variants.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = config.fogDensity;
            if (ownsFogColour) RenderSettings.fogColor = FogColour(CurrentSky, shownNight);
            if (RenderSettings.ambientMode == AmbientMode.Flat)
                RenderSettings.ambientLight = Color.Lerp(savedAmbient, config.nightAmbient, shownNight);
        }

        void RestoreScene()
        {
            if (!captured || gameObject.scene != SceneManager.GetActiveScene()) return;
            captured = false;
            RenderSettings.fog = savedFog;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogDensity = savedDensity;
            RenderSettings.fogColor = savedFogColour;
            RenderSettings.ambientLight = savedAmbient;
        }

        void ApplyProps()
        {
            float threshold = config.nightThreshold;
            float lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold * 0.5f, Mathf.Min(1f, threshold + 0.25f), shownNight));

            if (windowGlow != null)
            {
                bool on = lit > 0.01f;
                if (windowGlow.enabled != on) windowGlow.enabled = on;
                if (on)
                {
                    windowGlow.GetPropertyBlock(block);
                    block.SetColor(BaseColor, config.windowGlow * lit);
                    windowGlow.SetPropertyBlock(block);
                }
            }

            if (daySeeds != null)
            {
                var emission = daySeeds.emission;
                emission.rateOverTimeMultiplier = seedRate * (1f - shownNight);
            }
            if (nightFireflies != null)
            {
                var emission = nightFireflies.emission;
                emission.rateOverTimeMultiplier = fireflyRate * lit;
            }

            SetVolume(dayAmbience, config.ambienceVolume * (1f - shownNight));
            SetVolume(nightAmbience, config.ambienceVolume * shownNight);
        }

        static void SetVolume(AudioSource source, float volume)
        {
            if (source == null) return;
            source.volume = volume;
            if (!source.isPlaying && source.clip != null && source.isActiveAndEnabled) source.Play();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Jumps the presented day/night state; MenuLocalSky's own previews drive the sky itself.
        [ContextMenu("Snap To Current Sky")] void Snap() => shownNight = -1f;
#endif

#if UNITY_EDITOR
        // Edit-mode fog preview. Fog is applied only while each frame renders and restored right after,
        // so no scene's RenderSettings (Main's included) keep any change. It follows the sky shown in the
        // editor (Main's skybox, sun and night factor). Not saved; it ends on script reload.
        [NonSerialized] bool previewFog, previewApplied, previewSavedFog;
        [NonSerialized] FogMode previewSavedMode;
        [NonSerialized] float previewSavedDensity;
        [NonSerialized] Color previewSavedColour;

        [ContextMenu("Preview Fog/On")]
        void PreviewFogOn()
        {
            if (Application.isPlaying)
            {
                Debug.Log("[Menu M7] Play Mode already shows the menu fog.", this);
                return;
            }
            HookFogPreview(true);
            Debug.Log("[Menu M7] Previewing the menu fog in the editor (enable Fog in the Scene view effects menu). " +
                "Use Preview Fog/Off to stop; nothing is saved.", this);
        }

        [ContextMenu("Preview Fog/Off")]
        void PreviewFogOff() => HookFogPreview(false);

        void HookFogPreview(bool on)
        {
            RenderPipelineManager.beginContextRendering -= BeginFogPreview;
            RenderPipelineManager.endContextRendering -= EndFogPreview;
            previewFog = on;
            if (on)
            {
                RenderPipelineManager.beginContextRendering += BeginFogPreview;
                RenderPipelineManager.endContextRendering += EndFogPreview;
            }
            UnityEditor.SceneView.RepaintAll();
        }

        void BeginFogPreview(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (this == null || !previewFog || Application.isPlaying || config == null) return;
            FindMainSky();
            previewSavedFog = RenderSettings.fog;
            previewSavedMode = RenderSettings.fogMode;
            previewSavedDensity = RenderSettings.fogDensity;
            previewSavedColour = RenderSettings.fogColor;
            previewApplied = true;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = config.fogDensity;
            RenderSettings.fogColor = FogColour(RenderSettings.skybox, mainSky != null ? mainSky.NightFactor : 0f);
        }

        void EndFogPreview(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!previewApplied) return;
            previewApplied = false;
            RenderSettings.fog = previewSavedFog;
            RenderSettings.fogMode = previewSavedMode;
            RenderSettings.fogDensity = previewSavedDensity;
            RenderSettings.fogColor = previewSavedColour;
        }
#endif
    }
}
