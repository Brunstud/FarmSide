using TMPro;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// V0.2 B11: look of the player's name on the wrist band (colour, outline, optional glow). Everything is read from FinaleConfig
    /// (wristName*), nothing is hard-coded except the fallbacks used when no config is assigned. The size is not here: the layout in
    /// WristDial.BuildPlayerBand scales the name line by FinaleConfig.wristNameScale.
    /// </summary>
    public static class WristNameStyle
    {
        public static readonly Color DefaultColor = new Color32(0xFF, 0xC9, 0x4A, 0xFF);   // warm amber
        static readonly Color DefaultOutline = new Color32(0x3A, 0x22, 0x00, 0xFF);

        public static Color BaseColor(FinaleConfig cfg) => cfg != null ? cfg.wristNameColor : DefaultColor;

        public static void Apply(TMP_Text text, FinaleConfig cfg)
        {
            if (text == null) return;
            text.color = BaseColor(cfg);
            float outline = cfg != null ? cfg.wristNameOutlineWidth : 0.18f;
            if (outline > 0f)
            {
                // These setters make a material instance of the (shared) font material: the other texts are not touched.
                text.outlineColor = (Color32)(cfg != null ? cfg.wristNameOutlineColor : DefaultOutline);
                text.outlineWidth = outline;
            }
            float glow = cfg != null ? cfg.wristNameGlow : 0.25f;
            var material = glow > 0f ? text.fontMaterial : null;
            // Only shaders with a glow (TMP_SDF); the mobile SDF shader has none and is simply left alone.
            if (material != null && material.HasProperty("_GlowColor"))
            {
                var color = BaseColor(cfg);
                color.a = glow;
                material.EnableKeyword("GLOW_ON");
                material.SetColor("_GlowColor", color);
                material.SetFloat("_GlowPower", glow);
                material.SetFloat("_GlowOuter", 0.35f);
            }
        }
    }
}
