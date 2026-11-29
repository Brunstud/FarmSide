using FarmSide.Story;
using UnityEngine;

namespace FarmSide.Comfort
{
    /// <summary>
    /// U-D: optional asset (Resources/StargazeClimaxConfig) holding the Day 1 stargazing climax settings. Everything has a C# default
    /// (<see cref="StargazeClimaxSettings"/>), so the game runs without this asset; the asset only carries the two song marks that
    /// FarmSide/Tools/Debug/Song Cue Marker writes (riseStartSample / climaxSample) and any tuned numbers.
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "FarmSide/Stargaze Climax Config")]
    public sealed class StargazeClimaxConfig : ScriptableObject
    {
        public const string ResourceName = "StargazeClimaxConfig";
        /// <summary>Where the Song Cue Marker creates it (a Resources folder, so the game finds it by name).</summary>
        public const string AssetPath = "Assets/Shicheng/Story/Resources/StargazeClimaxConfig.asset";

        [Tooltip("The stargazing song the sample marks belong to (set by the Song Cue Marker). If another clip plays, the marks are ignored (fallback + warning).")]
        public AudioClip song;
        [Tooltip("OFF (default): every number comes from the C# defaults (StargazeClimaxSettings) and only the two sample marks are read from 'settings' below " +
                 "(an asset created earlier would otherwise keep the old numbers). ON: use all the numbers below.")]
        public bool overrideSettings;
        public StargazeClimaxSettings settings = new StargazeClimaxSettings();

        /// <summary>The settings the game uses: the C# defaults plus the marks, or the asset's own numbers when overrideSettings is on.</summary>
        public StargazeClimaxSettings Resolve() =>
            overrideSettings ? settings : new StargazeClimaxSettings { riseStartSample = settings.riseStartSample, climaxSample = settings.climaxSample };

        /// <summary>The config asset, or null (then the C# defaults are used).</summary>
        public static StargazeClimaxConfig Load() => Resources.Load<StargazeClimaxConfig>(ResourceName);
    }
}
