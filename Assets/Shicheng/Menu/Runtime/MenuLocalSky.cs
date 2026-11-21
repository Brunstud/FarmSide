using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    // StarField builds and positions its particles first; the menu supplies the displayed phase.
    [DefaultExecutionOrder(200)]
    public sealed class MenuLocalSky : MonoBehaviour
    {
        public enum PreviewTime { DeviceTime, Sunrise, Noon, Sunset, Midnight }

        [SerializeField] MenuConfig config;

        // Legacy builder references identify the objects to remove in the Editor migration.
        [SerializeField, HideInInspector] SkyController curves;
        [SerializeField, HideInInspector] Light sun, moon;
        [SerializeField, HideInInspector] Renderer moonDisc;

        Camera viewer;
        SkyController sharedSky;
        StarField stars;
        Renderer sharedDisc, starRenderer;
        Skybox cameraSky, retiringSky;
        Material runtimeSky, previousSky;
        CameraClearFlags previousClearFlags;
        Light previousSceneSun;
        LightState sunState, moonState;
        VisualState moonStateVisual, starStateVisual;
        MaterialPropertyBlock display;
        bool previousSkyEnabled, addedCameraSky, attached, waitingForSkybox;
        double nextSync;
        Color dayTint, dayGround;
        float moonPeak, hour, night;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        PreviewTime preview;
#endif

        public void Configure(MenuConfig settings) => config = settings;

        // Read-only views for menu presentation (fog, night props). They do not change ownership or timing.
        public bool IsAttached => attached;
        public float LocalHour => hour;
        public float Night => night;
        public Material SkyMaterial => runtimeSky;

        void Awake()
        {
            display = new MaterialPropertyBlock();
            // An older saved scene can still be used until its in-place migration is saved.
            if (curves != null && curves.gameObject.scene == gameObject.scene) curves.enabled = false;
            if (sun != null && sun.gameObject.scene == gameObject.scene) sun.enabled = false;
            if (moon != null && moon.gameObject.scene == gameObject.scene) moon.enabled = false;
            if (moonDisc != null && moonDisc.gameObject.scene == gameObject.scene) moonDisc.enabled = false;
        }

        void OnEnable()
        {
            SceneManager.activeSceneChanged += ActiveSceneChanged;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (config != null) preview = config.skyPreview;
#endif
            RefreshOwnership();
        }

        void OnDisable()
        {
            SceneManager.activeSceneChanged -= ActiveSceneChanged;
            Restore();
            if (runtimeSky != null) Destroy(runtimeSky);
            runtimeSky = null;
        }

        internal void BindMain(Camera camera, SkyController sky, StarField starField)
        {
            Restore();
            viewer = camera;
            sharedSky = sky;
            stars = starField;
            RefreshOwnership();
        }

        public void ReleaseSky() => enabled = false;

        void ActiveSceneChanged(Scene previous, Scene next) => RefreshOwnership();

        void RefreshOwnership()
        {
            waitingForSkybox = false;
            if (!isActiveAndEnabled || gameObject.scene != SceneManager.GetActiveScene())
            {
                Restore();
                return;
            }
            if (attached || viewer == null || sharedSky == null || sharedSky.isActiveAndEnabled || config == null) return;

            var material = config.skybox;
            if (material == null || !material.HasProperty("_Exposure") || !material.HasProperty("_AtmosphereThickness") ||
                !material.HasProperty("_SkyTint") || !material.HasProperty("_GroundColor"))
            {
                Debug.LogWarning("[Menu] Local time requires the configured procedural skybox.", this);
                return;
            }

            cameraSky = viewer.GetComponent<Skybox>();
            if (cameraSky != null && cameraSky == retiringSky)
            {
                waitingForSkybox = true;
                return;
            }
            if (runtimeSky == null)
            {
                runtimeSky = new Material(material) { name = "Menu Local Sky (Runtime)" };
                dayTint = runtimeSky.GetColor("_SkyTint");
                dayGround = runtimeSky.GetColor("_GroundColor");
            }

            sharedSky.EnsureDefaults();
            moonPeak = 0f;
            foreach (var key in sharedSky.moonIntensity.keys) moonPeak = Mathf.Max(moonPeak, key.value);
            sharedDisc = sharedSky.moonVisual != null ? sharedSky.moonVisual.GetComponent<Renderer>() : null;
            starRenderer = stars != null ? stars.GetComponent<ParticleSystemRenderer>() : null;
            sunState = new LightState(sharedSky.sun);
            moonState = new LightState(sharedSky.moon);
            moonStateVisual = new VisualState(sharedDisc);
            starStateVisual = new VisualState(starRenderer);
            previousSceneSun = RenderSettings.sun;
            if (sharedSky.sun != null) RenderSettings.sun = sharedSky.sun;

            addedCameraSky = cameraSky == null;
            if (addedCameraSky) cameraSky = viewer.gameObject.AddComponent<Skybox>();
            previousSky = cameraSky.material;
            previousSkyEnabled = cameraSky.enabled;
            previousClearFlags = viewer.clearFlags;
            cameraSky.material = runtimeSky;
            cameraSky.enabled = true;
            viewer.clearFlags = CameraClearFlags.Skybox;

            attached = true;
            SyncNow();
        }

        void Restore()
        {
            if (!attached) return;
            attached = false;
            sunState.Restore();
            moonState.Restore();
            moonStateVisual.Restore();
            starStateVisual.Restore();
            if (gameObject.scene == SceneManager.GetActiveScene() && sharedSky != null && RenderSettings.sun == sharedSky.sun)
                RenderSettings.sun = previousSceneSun;

            if (cameraSky != null && cameraSky.material == runtimeSky)
            {
                cameraSky.material = previousSky;
                cameraSky.enabled = !addedCameraSky && previousSkyEnabled;
                if (viewer != null && viewer.clearFlags == CameraClearFlags.Skybox) viewer.clearFlags = previousClearFlags;
            }
            if (addedCameraSky && cameraSky != null)
            {
                // URP can still find a disabled camera override; remove only the component owned by this adapter.
                retiringSky = cameraSky;
                Destroy(cameraSky);
            }
        }

        void Update()
        {
            if (waitingForSkybox) RefreshOwnership();
            if (attached && Time.realtimeSinceStartupAsDouble >= nextSync) SyncNow();
        }

        void OnApplicationFocus(bool focused) { if (focused) SyncNow(); }
        void OnApplicationPause(bool paused) { if (!paused) SyncNow(); }

        void SyncNow()
        {
            if (!attached || viewer == null || sharedSky == null) return;
            nextSync = Time.realtimeSinceStartupAsDouble + Mathf.Max(10f, config.skySyncSeconds);
            var local = DateTime.Now;
            hour = local.Hour + local.Minute / 60f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            hour = preview switch
            {
                PreviewTime.Sunrise => 6f,
                PreviewTime.Noon => 12f,
                PreviewTime.Sunset => 18f,
                PreviewTime.Midnight => 0f,
                _ => hour,
            };
#endif
            float sample = hour / 24f;
            float moonIntensity = sharedSky.moonIntensity.Evaluate(sample);
            night = Mathf.Clamp01(moonIntensity / Mathf.Max(0.0001f, moonPeak));
            ApplyLight(sharedSky.sun, (hour - 6f) * 15f, sharedSky.sunColor.Evaluate(sample),
                sharedSky.sunIntensity.Evaluate(sample));
            ApplyLight(sharedSky.moon, (hour - 18f) * 15f, sharedSky.moonColor, moonIntensity);

            runtimeSky.SetFloat("_Exposure", sharedSky.exposure.Evaluate(sample));
            runtimeSky.SetFloat("_AtmosphereThickness", sharedSky.atmosphere.Evaluate(sample));
            runtimeSky.SetColor("_SkyTint", Color.Lerp(dayTint, config.nightSkyTint, night));
            runtimeSky.SetColor("_GroundColor", Color.Lerp(dayGround, config.nightGroundTint, night));
            if (sharedDisc != null)
            {
                sharedDisc.enabled = sharedSky.moon != null && night > 0.01f;
                sharedDisc.GetPropertyBlock(display);
                var tint = sharedSky.moonColor;
                tint.a = night;
                display.SetColor("_Color", tint);
                sharedDisc.SetPropertyBlock(display);
            }
        }

        void ApplyLight(Light light, float pitch, Color color, float intensity)
        {
            if (light == null) return;
            light.transform.rotation = Quaternion.Euler(pitch, sharedSky.sunYaw, 0f);
            light.color = color;
            light.intensity = Mathf.Max(0f, intensity);
            light.enabled = light.intensity > 0.001f;
        }

        void LateUpdate()
        {
            if (!attached || viewer == null || sharedSky == null) return;
            if (sharedDisc != null && sharedDisc.enabled)
            {
                float distance = Mathf.Min(sharedSky.moonDistance, viewer.farClipPlane * 0.9f);
                Vector3 direction = -sharedSky.moon.transform.forward;
                sharedDisc.transform.SetPositionAndRotation(viewer.transform.position + direction * distance,
                    Quaternion.LookRotation(direction));
                float size = 2f * distance * Mathf.Tan(sharedSky.moonAngularSize * 0.5f * Mathf.Deg2Rad);
                sharedDisc.transform.localScale = new Vector3(size, size, 1f);
            }

            if (starRenderer == null || !stars.isActiveAndEnabled) return;
            Vector3 axis = Quaternion.Euler(0f, sharedSky.sunYaw, 0f) * Vector3.right;
            stars.transform.SetPositionAndRotation(viewer.transform.position, Quaternion.AngleAxis(hour * 15f, axis));
            starRenderer.enabled = night > 0.01f;
            if (!starRenderer.enabled) return;
            starRenderer.GetPropertyBlock(display);
            display.SetFloat("_Fade", night);
            display.SetFloat("_Twinkle", stars.twinkle);
            starRenderer.SetPropertyBlock(display);
        }

        readonly struct LightState
        {
            readonly Light light;
            readonly Quaternion rotation;
            readonly Color color;
            readonly float intensity;
            readonly bool enabled;

            public LightState(Light source)
            {
                light = source;
                rotation = source != null ? source.transform.localRotation : Quaternion.identity;
                color = source != null ? source.color : default;
                intensity = source != null ? source.intensity : 0f;
                enabled = source != null && source.enabled;
            }

            public void Restore()
            {
                if (light == null) return;
                light.transform.localRotation = rotation;
                light.color = color;
                light.intensity = intensity;
                light.enabled = enabled;
            }
        }

        readonly struct VisualState
        {
            readonly Renderer renderer;
            readonly MaterialPropertyBlock properties;
            readonly Vector3 position, scale;
            readonly Quaternion rotation;
            readonly bool enabled;

            public VisualState(Renderer source)
            {
                this = default;
                if (source == null) return;
                renderer = source;
                properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                var transform = renderer.transform;
                position = transform.localPosition;
                rotation = transform.localRotation;
                scale = transform.localScale;
                enabled = renderer.enabled;
            }

            public void Restore()
            {
                if (renderer == null) return;
                renderer.transform.SetLocalPositionAndRotation(position, rotation);
                renderer.transform.localScale = scale;
                renderer.SetPropertyBlock(properties);
                renderer.enabled = enabled;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void Preview(PreviewTime time) { if (Application.isPlaying) { preview = time; SyncNow(); } }
        [ContextMenu("Preview Sky/Real Time")] void DeviceTime() => Preview(PreviewTime.DeviceTime);
        [ContextMenu("Preview Sky/06:00")] void Sunrise() => Preview(PreviewTime.Sunrise);
        [ContextMenu("Preview Sky/12:00")] void Noon() => Preview(PreviewTime.Noon);
        [ContextMenu("Preview Sky/18:00")] void Sunset() => Preview(PreviewTime.Sunset);
        [ContextMenu("Preview Sky/00:00")] void Midnight() => Preview(PreviewTime.Midnight);
#endif
    }
}
