using System.Collections.Generic;
using KuriSubtitle;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale
{
    /// <summary>
    /// World-space text for the finale clues.
    ///   lit = false: the TMP default (unlit) material - the text shows its own colour even in total darkness (wrist tag,
    ///                "too dark" line). Keep the colour faint.
    ///   lit = true : a copy of the font material on the TMP URP Lit shader graph (FinaleConfig.litTextShader) - dark
    ///                until a light reaches it (carved names, painted messages, robot tags).
    /// Font: FinaleConfig.textFont, else the KuriSubtitle CJK font (font set slot or a runtime Microsoft YaHei
    /// placeholder), else the TMP default font.
    /// </summary>
    public static class FinaleText
    {
        public const string LitShaderName = "TextMeshPro/SRP/TMP_SDF-URP Lit";

        static readonly Dictionary<TMP_FontAsset, Material> LitMaterials = new Dictionary<TMP_FontAsset, Material>();
        static bool warnedLit, warnedFont;

        public static TMP_FontAsset Font(FinaleConfig cfg)
        {
            TMP_FontAsset font = cfg != null ? cfg.textFont : null;
            if (font == null) font = SubtitleFontSet.Resolve(cfg != null ? cfg.subtitleFontSet : null, SubtitleLanguage.Zh);
            if (font == null) font = TMP_Settings.defaultFontAsset;
            if (font == null && !warnedFont)
            {
                warnedFont = true;
                Debug.LogWarning("[Finale] no TMP font found for the finale texts.");
            }
            return font;
        }

        /// <summary>
        /// A TextMeshPro child with its pivot at the given point. Alignment decides where the pivot is on the line:
        /// MidlineLeft = left end, Center = centre, MidlineRight = right end.
        /// </summary>
        public static TextMeshPro Create(Transform parent, string objectName, FinaleConfig cfg, string text, float fontSize,
            Color color, bool lit, TextAlignmentOptions alignment, Vector2 rectSize)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            var font = Font(cfg);
            if (font != null) t.font = font;
            t.fontSize = fontSize;
            t.alignment = alignment;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.color = color;
            t.rectTransform.sizeDelta = rectSize;
            t.rectTransform.pivot = PivotFor(alignment);
            t.text = text;

            if (lit && font != null)
            {
                var m = LitMaterial(font, cfg);
                if (m != null) t.fontSharedMaterial = m;
            }

            var r = go.GetComponent<MeshRenderer>();
            if (r != null)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = lit;
            }
            return t;
        }

        static Vector2 PivotFor(TextAlignmentOptions a)
        {
            switch (a)
            {
                case TextAlignmentOptions.MidlineLeft:
                case TextAlignmentOptions.Left:
                    return new Vector2(0f, 0.5f);
                case TextAlignmentOptions.MidlineRight:
                case TextAlignmentOptions.Right:
                    return new Vector2(1f, 0.5f);
                default:
                    return new Vector2(0.5f, 0.5f);
            }
        }

        /// <summary>One lit copy of the font material per font (colour comes from the vertex colour). Null when the lit shader is missing.</summary>
        public static Material LitMaterial(TMP_FontAsset font, FinaleConfig cfg)
        {
            if (font == null || font.material == null) return null;
            if (LitMaterials.TryGetValue(font, out var cached) && cached != null) return cached;

            Shader shader = cfg != null && cfg.litTextShader != null ? cfg.litTextShader : Shader.Find(LitShaderName);
            if (shader == null || !shader.isSupported)
            {
                if (!warnedLit)
                {
                    warnedLit = true;
                    Debug.LogWarning($"[Finale] lit TMP shader '{LitShaderName}' not available: carved / painted text uses the unlit TMP material and will be visible without light.");
                }
                return null;
            }
            var m = new Material(font.material) { name = font.name + " (Finale lit)", shader = shader };
            if (m.HasProperty("_FaceColor")) m.SetColor("_FaceColor", Color.white);
            LitMaterials[font] = m;
            return m;
        }

        /// <summary>Plain world width of a line of text at the text's current settings (for strikes).</summary>
        public static float LineWidth(TextMeshPro t)
        {
            if (t == null) return 0f;
            t.ForceMeshUpdate();
            return t.GetPreferredValues(t.text).x;
        }
    }
}
