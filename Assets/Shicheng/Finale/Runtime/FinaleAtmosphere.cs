using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale
{
    /// <summary>
    /// Real darkness. On while Camera.main is inside the room (Finale_Root space: X -w/2..w/2, Z 0..length) or in the
    /// strip outside the entry door (darkZoneDoorwayDepth deep, darkZoneDoorwayHalfWidth around the door), so looking in
    /// from the basement is dark too; off when it leaves. <see cref="ForceOn"/> (dev mode) keeps it on;
    /// <see cref="Suppressed"/> (after an ending) keeps it off.
    /// While on (every original value is recorded and restored):
    ///   - the shared SkyController is disabled and its sun / moon lights switched off (skipped when there is none);
    ///   - flat black ambient (ambientMode Flat, ambientLight, ambientIntensity, ambientProbe), reflectionIntensity 0;
    ///   - black ExponentialSquared fog.
    /// Runs late (DefaultExecutionOrder 1000) and re-writes the values in LateUpdate in case anything else touches them.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class FinaleAtmosphere : MonoBehaviour
    {
        public FinaleConfig config;
        [Tooltip("Finale_Root (room space).")]
        public Transform roomRoot;

        public bool IsApplied { get; private set; }
        /// <summary>Dev mode: dark from the start, wherever the camera is.</summary>
        public bool ForceOn { get; set; }
        /// <summary>After an ending: never dark again.</summary>
        public bool Suppressed { get; set; }

        // recorded originals
        bool savedFog;
        Color savedFogColor;
        float savedFogDensity;
        FogMode savedFogMode;
        AmbientMode savedAmbientMode;
        Color savedAmbientLight;
        float savedAmbientIntensity;
        SphericalHarmonicsL2 savedAmbientProbe;
        float savedReflectionIntensity;
        SkyController sky;
        bool savedSkyEnabled, savedSunEnabled, savedMoonEnabled;

        void Update()
        {
            bool want = !Suppressed && config != null && (ForceOn || CameraInDarkZone());
            if (want && !IsApplied) Apply();
            else if (!want && IsApplied) Restore();
        }

        void LateUpdate()
        {
            if (IsApplied && config != null) Write();
        }

        void OnDisable() => Restore();

        /// <summary>The camera is in the room or the doorway strip outside it.</summary>
        public bool CameraInDarkZone() => CameraInDarkZone(FinalePlayer.Camera);

        internal bool CameraInDarkZone(Camera cam)
        {
            if (cam == null || config == null) return false;
            Vector3 p = roomRoot != null ? roomRoot.InverseTransformPoint(cam.transform.position) : cam.transform.position;
            if (p.y < -1f || p.y > config.ceilingHeight + 1f) return false;
            float hw = config.roomWidth * 0.5f;
            if (Mathf.Abs(p.x) <= hw && p.z >= 0f && p.z <= config.roomLength) return true;
            return p.z < 0f && p.z >= -config.darkZoneDoorwayDepth
                   && Mathf.Abs(p.x - config.entryDoorCenterX) <= config.darkZoneDoorwayHalfWidth;
        }

        public void Apply()
        {
            if (config == null || IsApplied) return;
            savedFog = RenderSettings.fog;
            savedFogColor = RenderSettings.fogColor;
            savedFogDensity = RenderSettings.fogDensity;
            savedFogMode = RenderSettings.fogMode;
            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientIntensity = RenderSettings.ambientIntensity;
            savedAmbientProbe = RenderSettings.ambientProbe;
            savedReflectionIntensity = RenderSettings.reflectionIntensity;

            sky = FindAnyObjectByType<SkyController>();
            if (sky != null)
            {
                savedSkyEnabled = sky.enabled;
                savedSunEnabled = sky.sun != null && sky.sun.enabled;
                savedMoonEnabled = sky.moon != null && sky.moon.enabled;
                sky.enabled = false;
                if (sky.sun != null) sky.sun.enabled = false;
                if (sky.moon != null) sky.moon.enabled = false;
            }

            IsApplied = true;
            Write();
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(config.darkAmbientColor * config.darkAmbientIntensity);
            RenderSettings.ambientProbe = probe;
            Debug.Log($"[Finale] darkness on (SkyController {(sky != null ? "disabled" : "not found")})", this);
        }

        public void Restore()
        {
            if (!IsApplied) return;
            IsApplied = false;
            RenderSettings.fog = savedFog;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientIntensity = savedAmbientIntensity;
            RenderSettings.ambientProbe = savedAmbientProbe;
            RenderSettings.reflectionIntensity = savedReflectionIntensity;
            if (sky != null)
            {
                if (sky.sun != null) sky.sun.enabled = savedSunEnabled;
                if (sky.moon != null) sky.moon.enabled = savedMoonEnabled;
                sky.enabled = savedSkyEnabled;   // its next LateUpdate drives sun / moon / fog colour again
            }
            sky = null;
            Debug.Log("[Finale] darkness off (restored)", this);
        }

        void Write()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = config.darkFogMode;
            RenderSettings.fogColor = config.darkFogColor;
            RenderSettings.fogDensity = config.darkFogDensity;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = config.darkAmbientColor;
            RenderSettings.ambientIntensity = config.darkAmbientIntensity;
            RenderSettings.reflectionIntensity = config.darkReflectionIntensity;
        }
    }
}
