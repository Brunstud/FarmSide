using System.Collections.Generic;
using FarmSide.Story;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale
{
    /// <summary>
    /// R2-P1: the hour-hand dial on the player's wrist band (merged from the old PlayerWristWatch). Only 12 ticks
    /// (12 / 3 / 6 / 9 longer) and an hour hand - no minute hand, no numbers, no AM / PM (a story clue). No other text or
    /// decoration. Drawn on the band plate with self-lit materials (readable in the dark like the name). Dial space: XY
    /// plane, face toward -Z, 12 o'clock = +Y. The hour comes only from GameClock.I.hour (no own timer).
    /// Fading (name scramble, removal) lerps the marks toward the plate colour, so the opaque materials need no blending.
    /// </summary>
    public sealed class WristDial
    {
        public Transform Root { get; private set; }
        public Transform Hand { get; private set; }
        public float Alpha { get; private set; } = 1f;

        readonly List<Object> owned = new List<Object>();
        readonly List<Renderer> renderers = new List<Renderer>();
        Material markMaterial;
        Color markColor, faceColor;

        /// <summary>Build the dial under <paramref name="parent"/> (dial space = parent space, centred at <paramref name="center"/>).</summary>
        public static WristDial Build(Transform parent, Vector3 center, float radius, Color mark, Color face, Material glowTemplate)
        {
            var dial = new WristDial { markColor = mark, faceColor = face };
            var root = new GameObject("Dial").transform;
            root.SetParent(parent, false);
            root.localPosition = center;
            dial.Root = root;
            dial.markMaterial = dial.MakeMaterial(glowTemplate, mark);
            dial.Part(root, "Ticks", TicksMesh(radius), new Vector3(0f, 0f, -0.0002f));
            dial.Hand = dial.Part(root, "HourHand", HandMesh(radius * 0.68f, radius * 0.13f), new Vector3(0f, 0f, -0.0004f)).transform;
            return dial;
        }

        /// <summary>Point the hand at the hour (12-hour dial).</summary>
        public void SetHour(float hour)
        {
            if (Hand != null) Hand.localRotation = Quaternion.Euler(0f, 0f, -WristBandRules.HourAngle(hour));
        }

        /// <summary>Show or hide the hand (no GameClock = no time to show; the ticks stay).</summary>
        public void SetHandVisible(bool visible)
        {
            if (Hand != null && Hand.gameObject.activeSelf != visible) Hand.gameObject.SetActive(visible);
        }

        /// <summary>0 = gone (marks take the plate colour, renderers off), 1 = fully visible.</summary>
        public void SetAlpha(float alpha)
        {
            Alpha = Mathf.Clamp01(alpha);
            if (markMaterial != null)
            {
                var c = Color.Lerp(faceColor, markColor, Alpha);
                NameTag.SetGlow(markMaterial, c);
                markMaterial.color = c;
            }
            bool on = Alpha > 0.01f;
            foreach (var r in renderers) if (r != null && r.enabled != on) r.enabled = on;
        }

        public void Destroy()
        {
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        Material MakeMaterial(Material glowTemplate, Color color)
        {
            Material m;
            if (glowTemplate != null) m = new Material(glowTemplate);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                m = new Material(shader);
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            }
            m.name = "WristBand Dial (instance)";
            NameTag.SetGlow(m, color);
            m.color = color;
            owned.Add(m);
            return m;
        }

        GameObject Part(Transform root, string name, Mesh mesh, Vector3 offset)
        {
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = offset;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = markMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            renderers.Add(r);
            return go;
        }

        // ------------------------------------------------------------------ meshes (XY plane, facing -Z)

        /// <summary>12 ticks (12, 3, 6, 9 longer and wider).</summary>
        static Mesh TicksMesh(float r)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < 12; i++)
            {
                bool major = i % 3 == 0;
                float len = r * (major ? 0.3f : 0.16f), w = r * (major ? 0.11f : 0.06f);
                float a = i * Mathf.PI * 2f / 12f;
                var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                var side = new Vector3(dir.y, -dir.x, 0f) * (w * 0.5f);
                Vector3 outer = dir * r, inner = dir * (r - len);
                int b = v.Count;
                v.Add(inner - side); v.Add(inner + side); v.Add(outer + side); v.Add(outer - side);
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            return Make("WristDialTicks", v, t);
        }

        /// <summary>Tapered hand pointing to +Y (12 o'clock) with a round hub.</summary>
        static Mesh HandMesh(float length, float width)
        {
            var v = new List<Vector3>
            {
                new Vector3(-width * 0.5f, -width * 0.8f, 0f), new Vector3(width * 0.5f, -width * 0.8f, 0f),
                new Vector3(width * 0.25f, length, 0f), new Vector3(-width * 0.25f, length, 0f),
            };
            var t = new List<int> { 0, 3, 2, 0, 2, 1 };
            int c = v.Count;
            v.Add(Vector3.zero);
            for (int i = 0; i <= 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                v.Add(new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * width);
                if (i > 0) { t.Add(c); t.Add(c + i); t.Add(c + i + 1); }
            }
            return Make("WristDialHand", v, t);
        }

        static Mesh Make(string name, List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            var normals = new Vector3[v.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.back;
            m.normals = normals;
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ the player band (ribbon + plate + dial + name)

        /// <summary>
        /// The player's band in tag space (ring around Z, plate on top at +Y; see <see cref="NameTag"/>). The plate face
        /// reads along +Z with its "up" toward -X; the dial sits on the upper half, the name (auto-sized to the width,
        /// never taller than wristNameMaxHeight, ellipsis as a last resort) on the lower half.
        /// </summary>
        public static NameTag BuildPlayerBand(Transform parent, FinaleConfig cfg, string displayName, out WristDial dial)
        {
            var tag = NameTag.Build(parent, cfg, displayName, true);
            dial = null;
            float r = cfg != null ? cfg.tagRingRadius : 0.034f;
            float thick = cfg != null ? cfg.tagPlateSize.z : 0.003f;
            float dialR = cfg != null ? cfg.wristDialRadius : 0.011f;
            // V0.2 B11: the name line is larger than the R2-P1 layout (wristNameScale); the plate below is sized from the scaled values
            float nameScale = cfg != null ? Mathf.Max(0.1f, cfg.wristNameScale) : 1.4f;
            float nameH = (cfg != null ? cfg.wristNameMaxHeight : 0.005f) * nameScale;
            float nameW = (cfg != null ? cfg.wristNameWidth : 0.042f) * nameScale;
            float margin = cfg != null ? cfg.wristBandMargin : 0.002f;
            bool clock = cfg == null || cfg.wristBandShowsClock;
            if (!clock) dialR = 0f;

            // Re-shape the plate for dial + name (x across the wrist, y thickness, z along the forearm).
            Vector2 size = WristBandRules.PlateSize(dialR, nameH, nameW, clock ? margin : margin * 0.5f);
            tag.Plate.transform.localScale = new Vector3(size.x, thick, size.y);

            // Reading frame on the plate face: x = along the forearm (+Z), y = up when read (-X), visible side = -z.
            var face = new GameObject("Face").transform;
            face.SetParent(tag.transform, false);
            face.localPosition = new Vector3(0f, r + thick + 0.0015f, 0f);
            face.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.left);

            float top = size.x * 0.5f;
            float nameY = -top + margin + nameH * 0.5f;
            var text = tag.Text;
            text.transform.SetParent(face, false);
            text.transform.localRotation = Quaternion.identity;
            text.transform.localPosition = new Vector3(0f, clock ? nameY : 0f, 0f);
            text.rectTransform.sizeDelta = new Vector2(nameW, nameH * 1.6f);
            float maxFont = WristBandRules.NameFontSize(nameH, cfg != null ? cfg.wristTagFontSize : 0.16f);
            text.enableAutoSizing = true;
            text.fontSizeMax = maxFont;
            text.fontSizeMin = WristBandRules.NameMinFontSize(maxFont);
            text.fontSize = maxFont;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            WristNameStyle.Apply(text, cfg);

            if (clock)
            {
                Color mark = cfg != null ? cfg.wristTagTextColor : new Color(0.55f, 0.52f, 0.46f);
                Color plate = cfg != null ? cfg.wristTagPlateGlow : new Color(0.035f, 0.03f, 0.025f);
                dial = Build(face, new Vector3(0f, top - margin - dialR, 0f), dialR, mark, plate, cfg != null ? cfg.tagGlowMaterial : null);
            }
            return tag;
        }
    }
}
