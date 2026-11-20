using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    public sealed class MenuLocalSky : MonoBehaviour
    {
        public enum PreviewTime { DeviceTime, Sunrise, Noon, Sunset, Midnight }

        [SerializeField] MenuConfig config;
        [SerializeField] SkyController curves;
        [SerializeField] Light sun, moon;
        [SerializeField] Renderer moonDisc;

        Camera viewer;
        Skybox cameraSky, retiringSky;
        Material runtimeSky, previousSky;
        CameraClearFlags previousClearFlags;
        bool previousSkyEnabled, addedCameraSky, attached, retryAttachment, missingProceduralSkyLogged;
        double nextSync;
        Color dayTint, dayGround;
        float moonPeak, moonDistance;
        Vector3 moonDirection;
        MaterialPropertyBlock moonProperties;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        PreviewTime preview;
#endif

        public void Configure(MenuConfig settings, SkyController profile, Light sunLight, Light moonLight, Renderer disc)
        {
            config = settings;
            curves = profile;
            sun = sunLight;
            moon = moonLight;
            moonDisc = disc;
        }

        void OnEnable()
        {
            SceneManager.activeSceneChanged += ActiveSceneChanged;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            preview = config.skyPreview;
#endif
            RefreshOwnership();
        }

        void OnDisable()
        {
            SceneManager.activeSceneChanged -= ActiveSceneChanged;
            RestoreCamera();
            SetLightsOff();
            if (runtimeSky != null) Destroy(runtimeSky);
            runtimeSky = null;
        }

        public void SetCamera(Camera camera)
        {
            if (viewer != camera) RestoreCamera();
            viewer = camera;
            RefreshOwnership();
        }

        public void ReleaseSky() => enabled = false;

        void ActiveSceneChanged(Scene previous, Scene next) => RefreshOwnership();

        void RefreshOwnership()
        {
            retryAttachment = false;
            if (!isActiveAndEnabled || gameObject.scene != SceneManager.GetActiveScene() || viewer == null)
            {
                RestoreCamera();
                SetLightsOff();
                return;
            }

            if (runtimeSky == null)
            {
                if (config.skybox == null || !config.skybox.HasProperty("_Exposure") ||
                    !config.skybox.HasProperty("_AtmosphereThickness") ||
                    !config.skybox.HasProperty("_SkyTint") || !config.skybox.HasProperty("_GroundColor"))
                {
                    if (!missingProceduralSkyLogged)
                        Debug.LogWarning("[Menu] Local time sky requires a procedural skybox material.", this);
                    missingProceduralSkyLogged = true;
                    sun.enabled = true;
                    return;
                }

                runtimeSky = new Material(config.skybox) { name = "Menu Local Sky (Runtime)" };
                dayTint = runtimeSky.GetColor("_SkyTint");
                dayGround = runtimeSky.GetColor("_GroundColor");
                // The inactive SkyController supplies its authored profile without running its clock or render lifecycle.
                curves.EnsureDefaults();
                foreach (var key in curves.moonIntensity.keys) moonPeak = Mathf.Max(moonPeak, key.value);
                moonProperties = new MaterialPropertyBlock();
            }

            if (!attached)
            {
                cameraSky = viewer.GetComponent<Skybox>();
                if (cameraSky != null && cameraSky == retiringSky)
                {
                    retryAttachment = true;
                    return;
                }
                addedCameraSky = cameraSky == null;
                if (addedCameraSky) cameraSky = viewer.gameObject.AddComponent<Skybox>();
                previousSky = cameraSky.material;
                previousSkyEnabled = cameraSky.enabled;
                previousClearFlags = viewer.clearFlags;
                cameraSky.material = runtimeSky;
                cameraSky.enabled = true;
                viewer.clearFlags = CameraClearFlags.Skybox;
                attached = true;
            }
            SyncNow();
        }

        void RestoreCamera()
        {
            if (!attached) return;
            if (cameraSky != null && cameraSky.material == runtimeSky)
            {
                cameraSky.material = previousSky;
                cameraSky.enabled = !addedCameraSky && previousSkyEnabled;
                if (viewer != null && viewer.clearFlags == CameraClearFlags.Skybox) viewer.clearFlags = previousClearFlags;
            }
            if (addedCameraSky && cameraSky != null)
            {
                // URP finds this component even when disabled, so remove an owned override on exit.
                retiringSky = cameraSky;
                Destroy(cameraSky);
            }
            attached = false;
        }

        void SetLightsOff()
        {
            sun.enabled = false;
            moon.enabled = false;
            if (moonDisc != null) moonDisc.enabled = false;
        }

        void Update()
        {
            if (retryAttachment) RefreshOwnership();
            if (attached && Time.realtimeSinceStartupAsDouble >= nextSync) SyncNow();
        }

        void OnApplicationFocus(bool focused) { if (focused) SyncNow(); }
        void OnApplicationPause(bool paused) { if (!paused) SyncNow(); }

        void SyncNow()
        {
            if (!attached || viewer == null) return;
            nextSync = Time.realtimeSinceStartupAsDouble + Mathf.Max(10f, config.skySyncSeconds);
            var local = DateTime.Now;
            float hour = local.Hour + local.Minute / 60f;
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
            // Match the shared sky's daily phase while keeping both directions on Menu-owned lights.
            sun.transform.rotation = Quaternion.Euler((hour - 6f) * 15f, curves.sunYaw, 0f);
            moon.transform.rotation = Quaternion.Euler((hour - 18f) * 15f, curves.sunYaw, 0f);
            sun.color = curves.sunColor.Evaluate(sample);
            sun.intensity = Mathf.Max(0f, curves.sunIntensity.Evaluate(sample));
            moon.color = curves.moonColor;
            moon.intensity = Mathf.Max(0f, curves.moonIntensity.Evaluate(sample));
            sun.enabled = sun.intensity > 0.001f && hour >= 6f && hour <= 18f;
            moonDirection = -moon.transform.forward;
            moon.enabled = moon.intensity > 0.001f && (hour < 6f || hour >= 18f);
            float night = Mathf.Clamp01(moon.intensity / Mathf.Max(0.001f, moonPeak));
            runtimeSky.SetFloat("_Exposure", Mathf.Max(0f, curves.exposure.Evaluate(sample)));
            runtimeSky.SetFloat("_AtmosphereThickness", Mathf.Max(0f, curves.atmosphere.Evaluate(sample)));
            runtimeSky.SetColor("_SkyTint", Color.Lerp(dayTint, config.nightSkyTint, night));
            runtimeSky.SetColor("_GroundColor", Color.Lerp(dayGround, config.nightGroundTint, night));
            if (moonDisc == null) return;
            moonDisc.enabled = moon.enabled && night > 0.01f;
            if (!moonDisc.enabled) return;
            var tint = moon.color;
            tint.a = night;
            moonProperties.SetColor("_Color", tint);
            moonDisc.SetPropertyBlock(moonProperties);
            moonDistance = Mathf.Min(curves.moonDistance, viewer.farClipPlane * 0.9f);
            moonDisc.transform.rotation = Quaternion.LookRotation(moonDirection, moon.transform.right);
            moonDisc.transform.localScale = Vector3.one *
                (2f * moonDistance * Mathf.Tan(curves.moonAngularSize * Mathf.Deg2Rad * 0.5f));
            PositionMoon();
        }

        void LateUpdate()
        {
            if (!attached || viewer == null || moonDisc == null || !moonDisc.enabled) return;
            PositionMoon();
        }

        void PositionMoon() => moonDisc.transform.position = viewer.transform.position + moonDirection * moonDistance;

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
