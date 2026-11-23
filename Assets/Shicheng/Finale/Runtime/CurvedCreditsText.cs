using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// Session E (Ending B credits): wraps a TextMeshPro (3D) onto a vertical cylinder around its parent's origin and fades
    /// its vertex alpha. The text object sits at local (0, y, radius) with no rotation under the rig; every generated vertex
    /// (x, y) moves to (R sin(x/R), y, R cos(x/R) - R) in text space, i.e. onto the cylinder of radius R around the rig origin,
    /// so a line keeps the same distance from the head at every angle. The curve is applied in TMP's OnPreRenderText, so any
    /// regeneration (enable, text change, fallback glyphs) stays curved; TMP recalculates the mesh bounds after it.
    /// Alpha: <see cref="Alpha"/> x an optional vertical window (soft top / bottom edges of the scroll, in rig-space metres).
    /// Sub-meshes from fallback fonts get an overlay copy of their material (ZTest Always, the given queue), so a glyph that is
    /// missing in Fredoka is not hidden behind the black ScreenFader cover.
    /// </summary>
    [RequireComponent(typeof(TextMeshPro))]
    [DisallowMultipleComponent]
    public sealed class CurvedCreditsText : MonoBehaviour
    {
        [Min(0.1f)] public float radius = 2.4f;
        [Tooltip("Render queue of fallback-font sub-meshes (the main material is assigned by the rig builder).")]
        public int overlayQueue = 4996;
        [Tooltip("TextMeshPro/Distance Field Overlay (ZTest Always) for fallback-font sub-meshes.")]
        public Shader overlayShader;

        TextMeshPro text;
        Color32[][] baseColors = Array.Empty<Color32[]>();
        float alpha = 1f;
        bool windowed, dirty = true, generated;
        float windowLow, windowHigh, windowBand;
        readonly Dictionary<Material, Material> overlayCopies = new();

        public TextMeshPro Text => text != null ? text : text = GetComponent<TextMeshPro>();

        /// <summary>Overall alpha multiplier (0..1) on top of the generated vertex colours (gradients are kept).</summary>
        public float Alpha
        {
            get => alpha;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(value, alpha)) return;
                alpha = value;
                dirty = true;
            }
        }

        /// <summary>Soft vertical window in parent (rig) space: fully visible between low+band and high-band, 0 outside low..high.</summary>
        public void SetWindow(float low, float high, float band)
        {
            windowed = true;
            windowLow = low;
            windowHigh = high;
            windowBand = Mathf.Max(0.01f, band);
            dirty = true;
        }

        void OnEnable()
        {
            Text.OnPreRenderText += Curve;
            generated = false;
            dirty = true;
        }

        void OnDisable()
        {
            if (text != null) text.OnPreRenderText -= Curve;
        }

        void OnDestroy()
        {
            foreach (var copy in overlayCopies.Values)
                if (copy != null) Destroy(copy);
            overlayCopies.Clear();
        }

        void Curve(TMP_TextInfo info)
        {
            if (info == null || info.meshInfo == null) return;
            generated = true;
            if (baseColors.Length < info.meshInfo.Length) Array.Resize(ref baseColors, info.meshInfo.Length);
            float r = Mathf.Max(0.1f, radius);
            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                var vertices = info.meshInfo[m].vertices;
                var colors = info.meshInfo[m].colors32;
                if (vertices == null || colors == null) continue;
                int count = Mathf.Min(info.meshInfo[m].vertexCount, vertices.Length);
                for (int i = 0; i < count; i++)
                {
                    var v = vertices[i];
                    float theta = v.x / r;
                    vertices[i] = new Vector3(r * Mathf.Sin(theta), v.y, v.z + r * (Mathf.Cos(theta) - 1f));
                }
                if (baseColors[m] == null || baseColors[m].Length != colors.Length) baseColors[m] = new Color32[colors.Length];
                Array.Copy(colors, baseColors[m], colors.Length);
                ApplyAlpha(info, m);
            }
        }

        void LateUpdate()
        {
            PatchSubMeshes();
            if (!generated || (!dirty && !windowed)) return;   // nothing uploaded before TMP built the mesh once
            var info = Text.textInfo;
            if (info == null || info.meshInfo == null) return;
            for (int m = 0; m < info.meshInfo.Length; m++) ApplyAlpha(info, m);
            Text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            dirty = false;
        }

        void ApplyAlpha(TMP_TextInfo info, int m)
        {
            if (m >= baseColors.Length || baseColors[m] == null) return;
            var source = baseColors[m];
            var colors = info.meshInfo[m].colors32;
            var vertices = info.meshInfo[m].vertices;
            if (colors == null || vertices == null) return;
            int count = Mathf.Min(info.meshInfo[m].vertexCount, Mathf.Min(colors.Length, source.Length));
            float offset = transform.localPosition.y;
            for (int i = 0; i < count; i++)
            {
                float a = alpha;
                if (windowed)
                {
                    float y = vertices[i].y + offset;
                    a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(windowLow, windowLow + windowBand, y)) *
                         Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(windowHigh, windowHigh - windowBand, y));
                }
                var c = source[i];
                c.a = (byte)Mathf.RoundToInt(c.a * a);
                colors[i] = c;
            }
        }

        void PatchSubMeshes()
        {
            if (overlayShader == null) return;
            foreach (var sub in GetComponentsInChildren<TMP_SubMesh>(false))
            {
                var r = sub != null ? sub.renderer : null;
                var current = r != null ? r.sharedMaterial : null;
                if (current == null || (current.shader == overlayShader && current.renderQueue >= overlayQueue)) continue;
                if (!overlayCopies.TryGetValue(current, out var copy) || copy == null)
                {
                    copy = new Material(current) { name = current.name + " (Ending B overlay)", shader = overlayShader, renderQueue = overlayQueue };
                    overlayCopies[current] = copy;
                    overlayCopies[copy] = copy;
                }
                r.sharedMaterial = copy;
                r.sortingOrder = Text.renderer.sortingOrder;
            }
        }
    }
}
