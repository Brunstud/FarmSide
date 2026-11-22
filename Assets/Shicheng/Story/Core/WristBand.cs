using System;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// R2-P1: pure rules of the player's wrist band (the Finale WristTag with the hour-hand dial merged in). The runtime
    /// (Finale/Runtime/WristTag.cs, Story/Runtime/PlayerIdentity.cs) calls these; tests call them directly.
    /// </summary>
    public static class WristBandRules
    {
        /// <summary>World font size per metre of text height (TMP world text: font size 0.1 is about 1 cm).</summary>
        public const float FontSizePerMeter = 10f;
        /// <summary>A lossy scale component closer to zero than this is treated as 1 (no compensation).</summary>
        public const float MinScale = 1e-3f;

        /// <summary>
        /// Clockwise degrees of the hour hand from 12 o'clock. 12-hour dial, hour hand only, no AM / PM (a story clue):
        /// 15:00 and 03:00 look the same; 24:00, 00:00 and 12:00 all point up; values outside 0-24 wrap.
        /// </summary>
        public static float HourAngle(float hour) => Mathf.Repeat(hour, 12f) / 12f * 360f;

        /// <summary>
        /// Local scale that cancels the parent's lossy scale (each axis 1 / s), so the band keeps its size in metres
        /// on a scaled XR rig. Degenerate axes (|s| &lt; <see cref="MinScale"/>) stay 1.
        /// </summary>
        public static Vector3 ScaleCompensation(Vector3 lossyScale) =>
            new Vector3(Inverse(lossyScale.x), Inverse(lossyScale.y), Inverse(lossyScale.z));

        static float Inverse(float s) => Mathf.Abs(s) < MinScale ? 1f : 1f / s;

        /// <summary>True when the lossy scale is 1 on every axis (within 0.1 %): nothing to compensate.</summary>
        public static bool IsUnitScale(Vector3 lossyScale) =>
            Mathf.Abs(lossyScale.x - 1f) < 1e-3f && Mathf.Abs(lossyScale.y - 1f) < 1e-3f && Mathf.Abs(lossyScale.z - 1f) < 1e-3f;

        /// <summary>
        /// Largest name font size: the configured size, capped so a line is never taller than
        /// <paramref name="maxHeightMeters"/> (TMP auto-size then shrinks long names to the band width).
        /// </summary>
        public static float NameFontSize(float maxHeightMeters, float configFontSize)
        {
            float cap = Mathf.Max(0.0005f, maxHeightMeters) * FontSizePerMeter;
            return configFontSize > 0f ? Mathf.Min(configFontSize, cap) : cap;
        }

        /// <summary>Smallest auto-size font (a long name shrinks to this, then ends with an ellipsis).</summary>
        public static float NameMinFontSize(float maxFontSize) => maxFontSize * 0.35f;

        /// <summary>
        /// The ambient band (created by NpcDirector for story / Farm Life / Sandbox) shows only when no scene band
        /// (the Finale's WristTag) has been seen this session, the Finale scene is not still loading, and the story has not
        /// untied the ribbon. So there is never more than one wrist UI, and none comes back after the ending removed it.
        /// </summary>
        public static bool ShowAmbient(bool sceneBandSeen, bool finaleLoading, bool removedByStory) =>
            !sceneBandSeen && !finaleLoading && !removedByStory;

        /// <summary>Plate size of the player band (across the wrist = dial over the name; along the forearm).</summary>
        public static Vector2 PlateSize(float dialRadius, float nameHeight, float nameWidth, float margin)
        {
            float across = 2f * dialRadius + nameHeight + 3f * margin;
            float along = Mathf.Max(2f * dialRadius, nameWidth) + 2f * margin;
            return new Vector2(across, along);
        }

        /// <summary>Dial alpha during the name scramble: 1 -> 0 at the middle -> 1 (the dial fades out and back in).</summary>
        public static float GlitchDialAlpha(float t01) => 1f - Mathf.Sin(Mathf.PI * Mathf.Clamp01(t01));
    }

    /// <summary>
    /// R2-P1: the player's name for the wrist band (moved out of the old PlayerWristWatch). Resolution order:
    /// the identity provider (SunshineRegistry) -&gt; CopyRegistry.CurrentName (Finale) -&gt; blackboard player.name -&gt;
    /// "Sunshine". Sources are evaluated lazily, first non-blank wins.
    /// </summary>
    public static class PlayerNameChain
    {
        public const string BoardKey = "player.name";
        public const string DefaultName = "Sunshine";

        public static string Resolve(Func<string> provider, Func<string> copyRegistry, Func<string> board, string fallback = DefaultName)
        {
            foreach (var source in new[] { provider, copyRegistry, board })
            {
                if (source == null) continue;
                string n = source();
                if (!string.IsNullOrWhiteSpace(n)) return n.Trim();
            }
            return string.IsNullOrWhiteSpace(fallback) ? DefaultName : fallback;
        }
    }
}
