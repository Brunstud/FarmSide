using System;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    [CreateAssetMenu(fileName = "FaceLightConfig", menuName = "FarmSide/Face Light Config")]
    public sealed class FaceLightConfig : ScriptableObject
    {
        public const string AssetPath = "Assets/Shicheng/Story/FaceLightConfig.asset";

        [Min(0f), Tooltip("Estimated linear luminance at which the low-light knee starts.")]
        public float lowerLuminance = 0.35f;
        [Min(0.001f), Tooltip("Estimated linear luminance at which the high-light knee starts.")]
        public float upperLuminance = 1.2f;
        [Range(0f, 1f), Tooltip("Lowest RGB scale in Auto or Fixed mode.")]
        public float kMin = 0.65f;
        [Min(1f), Tooltip("Highest RGB scale in Auto or Fixed mode.")]
        public float kMax = 1.15f;
        [Min(0f), Tooltip("Exponential smoothing time constant in seconds.")]
        public float smoothingSeconds = 0.5f;
        [Min(0f), Tooltip("Maximum added linear emission in Auto mode.")]
        public float liftStrength = 0.05f;
        [Min(0.1f), Tooltip("Runtime ceiling for effective face radiance (Y * scale). Clamps scale down whenever incoming light exceeds this threshold.")]
        public float maxFaceLuminance = FaceLightMath.DefaultMaxFaceLuminance;

        [Serializable]
        public struct ZoneOverride
        {
            public string zoneId;
            public FaceLightMode mode;
            [Min(0f)] public float fixedScale;
        }

        [Tooltip("Match StoryZone IDs. Unlisted zones use Auto.")]
        public ZoneOverride[] zones = { new ZoneOverride { zoneId = "basement", mode = FaceLightMode.Off, fixedScale = 1f } };

        public ZoneOverride Resolve(string zoneId)
        {
            if (!string.IsNullOrEmpty(zoneId) && zones != null)
                foreach (var entry in zones)
                    if (string.Equals(entry.zoneId?.Trim(), zoneId, StringComparison.Ordinal)) return entry;
            return default;
        }

        void OnValidate()
        {
            lowerLuminance = Mathf.Max(0f, lowerLuminance);
            upperLuminance = Mathf.Max(lowerLuminance + 0.001f, upperLuminance);
            kMin = Mathf.Clamp01(kMin);
            kMax = Mathf.Max(1f, kMax);
            smoothingSeconds = Mathf.Max(0f, smoothingSeconds);
            liftStrength = Mathf.Max(0f, liftStrength);
            maxFaceLuminance = Mathf.Max(0.1f, maxFaceLuminance);
        }
    }
}
