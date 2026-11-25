using System;
using UnityEngine;

namespace FarmSide.Comfort
{
    /// <summary>
    /// I-B: player comfort options. FOV restriction strength (0 = off .. 1 = strongest), persisted in PlayerPrefs
    /// under <see cref="FovRestrictionKey"/>. The Menu Settings slider writes it; <see cref="FovRestrictor"/> reads it every frame.
    /// </summary>
    public static class ComfortSettings
    {
        public const string FovRestrictionKey = "FarmSide.FovRestriction";
        public const float DefaultFovRestriction = 0.5f;

        static float fov = DefaultFovRestriction;
        static bool loaded, dirty;

        /// <summary>Raised when the strength changes (new value).</summary>
        public static event Action<float> FovRestrictionChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            loaded = dirty = false;
            fov = DefaultFovRestriction;
            FovRestrictionChanged = null;
        }

        /// <summary>0 = off (the mask is not even rendered), 1 = strongest. Default 0.5.</summary>
        public static float FovRestriction
        {
            get
            {
                if (!loaded)
                {
                    fov = Mathf.Clamp01(PlayerPrefs.GetFloat(FovRestrictionKey, DefaultFovRestriction));
                    loaded = true;
                }
                return fov;
            }
            set
            {
                value = Mathf.Clamp01(value);
                if (loaded && Mathf.Approximately(value, fov)) return;
                loaded = true;
                fov = value;
                PlayerPrefs.SetFloat(FovRestrictionKey, value);
                dirty = true;
                FovRestrictionChanged?.Invoke(value);
            }
        }

        /// <summary>Write PlayerPrefs to disk if the value changed since the last save (call when leaving Settings / on pause).</summary>
        public static void Save()
        {
            if (!dirty) return;
            PlayerPrefs.Save();
            dirty = false;
        }

        /// <summary>Settings page text for the slider.</summary>
        public static string Label(float value)
        {
            if (value < 0.05f) return "Off";
            if (value < 0.4f) return "Low";
            if (value < 0.75f) return "Medium";
            return "High";
        }
    }
}
