using System;
using System.Collections.Generic;
using FarmSide.Finale;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B2: the player's current name, for the watch engraving (later SunshineRegistry, NameTag, CopyRegistry).
    /// Resolution order: <see cref="Provider"/> (set by the future SunshineRegistry) -&gt; CopyRegistry.CurrentName (Finale)
    /// -&gt; blackboard player.name -&gt; "Sunshine".
    /// </summary>
    public static class PlayerIdentity
    {
        public const string BoardKey = "player.name";
        public const string DefaultName = "Sunshine";

        /// <summary>Set by the identity system that owns the name (SunshineRegistry). Return null / empty to fall through.</summary>
        public static Func<string> Provider;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Provider = null;

        public static string Current
        {
            get
            {
                string n = Provider?.Invoke();
                if (!string.IsNullOrWhiteSpace(n)) return n;
                var registry = UnityEngine.Object.FindAnyObjectByType<CopyRegistry>();
                if (registry != null && !string.IsNullOrWhiteSpace(registry.CurrentName)) return registry.CurrentName;
                var director = UnityEngine.Object.FindAnyObjectByType<NpcDirector>();
                if (director != null && director.Board != null)
                {
                    n = director.Board.GetString(BoardKey);
                    if (!string.IsNullOrWhiteSpace(n)) return n;
                }
                return DefaultName;
            }
        }
    }

    /// <summary>
    /// B2: a watch on the player's left wrist with only an hour hand (12-hour dial, no AM / PM) driven by GameClock, and the
    /// current name engraved under the dial. Everything is generated at runtime (one dial mesh with the 12 ticks, one hand
    /// mesh, one TextMeshPro): three draw calls, no textures, unlit, no shadows.
    /// Dial space: the face looks along -Z (like UI), 12 o'clock is +Y. Mounted on the left controller with
    /// <see cref="localPosition"/> / <see cref="faceNormal"/> / <see cref="twelveDirection"/> (controller space) so that
    /// raising the wrist turns the dial towards the eyes.
    /// </summary>
    public sealed class PlayerWristWatch : MonoBehaviour
    {
        [Header("Mount (left controller space)")]
        public Vector3 localPosition = new Vector3(-0.012f, 0.028f, -0.135f);
        [Tooltip("Direction the dial faces, in controller space (up and a little outward = the back of the left wrist).")]
        public Vector3 faceNormal = new Vector3(-0.5f, 0.866f, 0f);
        [Tooltip("Where 12 o'clock points, in controller space (towards the fingers).")]
        public Vector3 twelveDirection = new Vector3(0f, 0f, 1f);

        [Header("Look")]
        public float radius = 0.019f;
        public Color dialColor = new Color(0.93f, 0.9f, 0.82f);
        public Color markColor = new Color(0.15f, 0.13f, 0.12f);
        public Color rimColor = new Color(0.42f, 0.33f, 0.22f);
        public float nameFontSize = 0.06f;

        public static PlayerWristWatch Instance { get; private set; }

        Transform root, hand;
        TextMeshPro nameText;
        float nextName, nextSearch;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        /// <summary>Create the watch once (NpcDirector calls it in story, Farm Life and Sandbox sessions).</summary>
        public static PlayerWristWatch Ensure(Transform owner)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Player Wrist Watch");
            if (owner != null) go.transform.SetParent(owner, false);
            return go.AddComponent<PlayerWristWatch>();
        }

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (root != null) root.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
            foreach (var o in owned) if (o != null) Destroy(o);
        }

        void Update()
        {
            if (root == null)
            {
                if (Time.unscaledTime < nextSearch) return;
                nextSearch = Time.unscaledTime + 0.5f;
                var controller = FinalePlayer.FindController(InteractorHandedness.Left);
                if (controller == null) return;
                Build(controller);
            }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);

            float hour = GameClock.I != null ? GameClock.I.hour : 12f;
            hand.localRotation = Quaternion.Euler(0f, 0f, -HourAngle(hour));

            if (Time.unscaledTime >= nextName)
            {
                nextName = Time.unscaledTime + 1f;
                string n = PlayerIdentity.Current;
                if (nameText.text != n) nameText.text = n;
            }
        }

        /// <summary>Clockwise degrees of the hour hand from 12 o'clock (12-hour dial: 15:00 and 03:00 look the same).</summary>
        public static float HourAngle(float hour) => Mathf.Repeat(hour, 12f) / 12f * 360f;

        void Build(Transform controller)
        {
            root = new GameObject("WristWatch").transform;
            root.SetParent(controller, false);
            root.localPosition = localPosition;
            Vector3 n = faceNormal.sqrMagnitude > 1e-6f ? faceNormal.normalized : Vector3.up;
            Vector3 up = Vector3.ProjectOnPlane(twelveDirection, n);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.forward, n);
            root.localRotation = Quaternion.LookRotation(-n, up.normalized);   // dial looks along -Z = faceNormal

            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material Mat(Color c, string name)
            {
                var m = new Material(unlit) { name = name, color = c };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // double-sided: thin parts stay visible from any angle
                owned.Add(m);
                return m;
            }

            Part("Dial", DialMesh(radius, 32), Mat(dialColor, "Watch Dial"), Vector3.zero);
            Part("Rim", RingMesh(radius, radius * 1.18f, 32, 0.0015f), Mat(rimColor, "Watch Rim"), Vector3.zero);
            Part("Marks", MarksMesh(radius), Mat(markColor, "Watch Marks"), new Vector3(0f, 0f, -0.0004f));
            hand = Part("HourHand", HandMesh(radius * 0.62f, radius * 0.11f), Mat(markColor, "Watch Hand"), new Vector3(0f, 0f, -0.0008f)).transform;

            var textGo = new GameObject("Name");
            textGo.transform.SetParent(root, false);
            textGo.transform.localPosition = new Vector3(0f, -radius * 1.75f, -0.0006f);
            nameText = textGo.AddComponent<TextMeshPro>();
            nameText.rectTransform.sizeDelta = new Vector2(radius * 3.2f, radius * 0.8f);
            nameText.alignment = TextAlignmentOptions.Center;
            nameText.enableAutoSizing = true;
            nameText.fontSizeMax = nameFontSize;
            nameText.fontSizeMin = nameFontSize * 0.4f;
            nameText.fontStyle = FontStyles.SmallCaps;
            nameText.color = new Color(0.86f, 0.8f, 0.68f);
            nameText.text = PlayerIdentity.Current;
            Debug.Log($"[Watch] wrist watch on {controller.name} ({nameText.text}).", this);
        }

        GameObject Part(string name, Mesh mesh, Material material, Vector3 offset)
        {
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = offset;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        // ------------------------------------------------------------------ meshes (XY plane, facing -Z)

        static Mesh DialMesh(float r, int segments)
        {
            var v = new List<Vector3> { Vector3.zero };
            var t = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                v.Add(new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f));
                if (i > 0) { t.Add(0); t.Add(i); t.Add(i + 1); }
            }
            return Make("WatchDial", v, t);
        }

        /// <summary>Flat ring plus a short outer wall towards +Z (the case).</summary>
        static Mesh RingMesh(float inner, float outer, int segments, float depth)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                v.Add(dir * inner + new Vector3(0f, 0f, -0.0005f));
                v.Add(dir * outer + new Vector3(0f, 0f, -0.0005f));
                v.Add(dir * outer + new Vector3(0f, 0f, depth));
                if (i == 0) continue;
                int p = (i - 1) * 3, c = i * 3;
                t.AddRange(new[] { p, c, p + 1, p + 1, c, c + 1 });           // face
                t.AddRange(new[] { p + 1, c + 1, p + 2, p + 2, c + 1, c + 2 }); // wall
            }
            return Make("WatchRim", v, t);
        }

        /// <summary>12 ticks (12, 3, 6, 9 longer and wider).</summary>
        static Mesh MarksMesh(float r)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < 12; i++)
            {
                bool major = i % 3 == 0;
                float len = r * (major ? 0.26f : 0.14f), w = r * (major ? 0.09f : 0.05f);
                float a = i * Mathf.PI * 2f / 12f;
                var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                var side = new Vector3(dir.y, -dir.x, 0f) * (w * 0.5f);
                Vector3 outer = dir * (r * 0.9f), inner = dir * (r * 0.9f - len);
                int b = v.Count;
                v.Add(inner - side); v.Add(inner + side); v.Add(outer + side); v.Add(outer - side);
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            return Make("WatchMarks", v, t);
        }

        /// <summary>Tapered hand pointing to +Y (12 o'clock) with a hub.</summary>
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
            return Make("WatchHand", v, t);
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
    }
}
