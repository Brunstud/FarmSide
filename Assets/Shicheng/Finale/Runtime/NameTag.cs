using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale
{
    /// <summary>
    /// The ribbon name tag: a flat ribbon ring around the wrist and a small plate with the name.
    /// Tag space: the ring goes around local Z (the forearm, +Z toward the hand); the plate sits on the ring at +Y
    /// (outside of the wrist), its text reading along +Z with its face toward +Y.
    ///   Player (WristTag): plate glows faintly and the text is unlit (readable in the dark).
    ///   Robots: plate and text are lit (dark until the flashlight reaches them).
    /// No colliders; no shadows.
    /// </summary>
    public class NameTag : MonoBehaviour
    {
        public TextMeshPro Text { get; private set; }
        public Renderer Ribbon { get; private set; }
        public Renderer Plate { get; private set; }

        static Mesh ringMesh, cubeMesh;
        static float ringMeshRadius, ringMeshWidth;

        /// <summary>Build a tag under parent (local identity = tag space).</summary>
        public static NameTag Build(Transform parent, FinaleConfig cfg, string displayName, bool playerGlow)
        {
            var go = new GameObject(playerGlow ? "WristTag_Visual" : "NameTag");
            go.transform.SetParent(parent, false);
            var tag = go.AddComponent<NameTag>();

            float r = cfg != null ? cfg.tagRingRadius : 0.034f;
            float w = cfg != null ? cfg.tagRingWidth : 0.014f;
            Vector3 plate = cfg != null ? cfg.tagPlateSize : new Vector3(0.056f, 0.028f, 0.003f);

            // ribbon ring
            var ringGo = new GameObject("Ribbon");
            ringGo.transform.SetParent(go.transform, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = RingMesh(r, w);
            var ringR = ringGo.AddComponent<MeshRenderer>();
            ringR.sharedMaterial = cfg != null && cfg.tagRibbonMaterial != null ? cfg.tagRibbonMaterial : FallbackLit(new Color(0.35f, 0.08f, 0.08f));
            NoShadows(ringR);
            tag.Ribbon = ringR;

            // plate (x across the wrist, y = thickness outward, z along the forearm)
            var plateGo = new GameObject("Plate");
            plateGo.transform.SetParent(go.transform, false);
            plateGo.transform.localPosition = new Vector3(0f, r + plate.z * 0.5f + 0.001f, 0f);
            plateGo.transform.localScale = new Vector3(plate.y, plate.z, plate.x);
            plateGo.AddComponent<MeshFilter>().sharedMesh = CubeMesh();
            var plateR = plateGo.AddComponent<MeshRenderer>();
            if (playerGlow && cfg != null && cfg.tagGlowMaterial != null)
            {
                var m = new Material(cfg.tagGlowMaterial) { name = "WristTag Plate (instance)" };
                SetGlow(m, cfg.wristTagPlateGlow);
                plateR.sharedMaterial = m;
            }
            else
            {
                plateR.sharedMaterial = cfg != null && cfg.tagPlateMaterial != null ? cfg.tagPlateMaterial : FallbackLit(new Color(0.55f, 0.47f, 0.3f));
            }
            NoShadows(plateR);
            tag.Plate = plateR;

            // name: face +Y, reading along +Z
            float size = playerGlow ? (cfg != null ? cfg.wristTagFontSize : 0.16f) : (cfg != null ? cfg.robotTagFontSize : 0.16f);
            Color color = playerGlow ? (cfg != null ? cfg.wristTagTextColor : Color.gray) : (cfg != null ? cfg.robotTagTextColor : Color.black);
            var text = FinaleText.Create(go.transform, "Name", cfg, displayName, size, color, !playerGlow,
                TextAlignmentOptions.Center, new Vector2(plate.x * 0.92f, plate.y * 0.9f));
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = size * 0.4f;
            text.transform.localPosition = new Vector3(0f, r + plate.z + 0.0015f, 0f);
            text.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.left);
            tag.Text = text;
            return tag;
        }

        /// <summary>Robots: hang an unlit-looking (lit material) tag on the left wrist, following the hand bone.</summary>
        public static NameTag AttachToWrist(Transform hand, Transform lowerArm, Transform hips, FinaleConfig cfg, string displayName)
        {
            Vector3 axis = hand.position - lowerArm.position;
            if (axis.sqrMagnitude < 1e-6f) axis = hand.forward;
            axis.Normalize();
            // Outward = away from the body, perpendicular to the forearm.
            Vector3 outward = hips != null ? hand.position - hips.position : hand.right;
            outward.y = 0f;
            outward = Vector3.ProjectOnPlane(outward, axis);
            if (outward.sqrMagnitude < 1e-6f) outward = Vector3.ProjectOnPlane(Vector3.up, axis);
            if (outward.sqrMagnitude < 1e-6f) outward = Vector3.Cross(axis, Vector3.right);
            outward.Normalize();

            var holder = new GameObject("WristTagHolder");
            holder.transform.SetPositionAndRotation(hand.position - axis * 0.04f, Quaternion.LookRotation(axis, outward));
            holder.transform.localScale = Vector3.one;
            var tag = Build(holder.transform, cfg, displayName, false);
            holder.transform.SetParent(hand, true);   // keeps the world size whatever the bone scale is
            return tag;
        }

        public static void SetGlow(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", 1f);
        }

        static void NoShadows(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Material fallbackLit;
        static Material FallbackLit(Color c)
        {
            if (fallbackLit == null)
            {
                fallbackLit = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "NameTag fallback" };
                Debug.LogWarning("[Finale] name tag materials missing in FinaleConfig (run FarmSide/Finale/Build Finale Scene); using a runtime Lit material.");
            }
            fallbackLit.SetColor("_BaseColor", c);
            return fallbackLit;
        }

        static Mesh CubeMesh()
        {
            if (cubeMesh != null) return cubeMesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return cubeMesh;
        }

        /// <summary>A flat double-sided band around Z (radius r, width w along Z), shared by every tag.</summary>
        static Mesh RingMesh(float r, float w)
        {
            if (ringMesh != null && Mathf.Approximately(r, ringMeshRadius) && Mathf.Approximately(w, ringMeshWidth)) return ringMesh;
            const int seg = 20;
            var verts = new Vector3[(seg + 1) * 4];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[seg * 12];
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var p = n * r;
                // outside pair, then inside pair
                verts[i * 4 + 0] = p + Vector3.back * (w * 0.5f);
                verts[i * 4 + 1] = p + Vector3.forward * (w * 0.5f);
                verts[i * 4 + 2] = verts[i * 4 + 0];
                verts[i * 4 + 3] = verts[i * 4 + 1];
                normals[i * 4 + 0] = normals[i * 4 + 1] = n;
                normals[i * 4 + 2] = normals[i * 4 + 3] = -n;
                float u = (float)i / seg * 4f;
                uvs[i * 4 + 0] = uvs[i * 4 + 2] = new Vector2(u, 0f);
                uvs[i * 4 + 1] = uvs[i * 4 + 3] = new Vector2(u, 1f);
            }
            int k = 0;
            for (int i = 0; i < seg; i++)
            {
                int a0 = i * 4, b0 = (i + 1) * 4;
                // outside faces (+n). Unity front faces: Cross(b - a, c - a) points toward the viewer.
                tris[k++] = a0 + 0; tris[k++] = b0 + 0; tris[k++] = b0 + 1;
                tris[k++] = a0 + 0; tris[k++] = b0 + 1; tris[k++] = a0 + 1;
                // inside faces (-n): reversed
                tris[k++] = a0 + 2; tris[k++] = b0 + 3; tris[k++] = b0 + 2;
                tris[k++] = a0 + 2; tris[k++] = a0 + 3; tris[k++] = b0 + 3;
            }
            ringMesh = new Mesh { name = "NameTagRing", vertices = verts, normals = normals, uv = uvs, triangles = tris };
            ringMesh.RecalculateBounds();
            ringMeshRadius = r;
            ringMeshWidth = w;
            return ringMesh;
        }
    }
}
