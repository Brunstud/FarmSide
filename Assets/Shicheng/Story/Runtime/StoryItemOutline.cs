using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// I-C: a vertex outline (inverted hull, Shaders/FarmSide_OutlineHull.shader) on a key story item. Added at run time by the
    /// scanner below (GetOrAdd; no scene / prefab is edited). Every MeshRenderer under the item gets an outline MATERIAL INSTANCE:
    /// appended to the renderer's material array when the mesh has one sub-mesh, otherwise a child renderer with the same mesh
    /// draws the hull (an appended material would only hit the last sub-mesh). The shared materials are never touched.
    /// The outline is always on until the item was picked up (XR select) or used (an item_pickup / use signal of the list), then
    /// it is removed for good. Global switch: <see cref="Enabled"/> (PlayerPrefs "FarmSide.ItemOutline", default on).
    /// Hidden (inactive) objects are not processed; they are picked up when they appear (HandMirror before the sweep).
    /// Not done: D3_Knife (her prop, not a grabbable; red group exists for it) and the optional TeaCup.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryItemOutline : MonoBehaviour
    {
        public const string PrefKey = "FarmSide.ItemOutline";
        public const string ShaderName = "FarmSide/OutlineHull";
        const string MaterialResource = "FarmSide_OutlineHull";

        public enum Group { Key, Tool, Danger }

        // Colours by group: high contrast and distinguishable for the common colour-vision types (cyan / yellow / red).
        // Static so a colour-blind setting can change them later and call RefreshAll().
        public static Color KeyColor = new Color32(0x00, 0xE5, 0xFF, 255);      // keys, fuse
        public static Color ToolColor = new Color32(0xFF, 0xD4, 0x00, 255);     // hand mirror, flashlight
        public static Color DangerColor = new Color32(0xFF, 0x3B, 0x30, 255);   // knife

        public static Color ColorOf(Group group) => group == Group.Key ? KeyColor : group == Group.Tool ? ToolColor : DangerColor;

        // ------------------------------------------------------------------ global switch

        static int enabledCache = -1;

        public static bool Enabled
        {
            get
            {
                if (enabledCache < 0) enabledCache = PlayerPrefs.GetInt(PrefKey, 1) != 0 ? 1 : 0;
                return enabledCache == 1;
            }
            set
            {
                if (Enabled == value) return;
                enabledCache = value ? 1 : 0;
                PlayerPrefs.SetInt(PrefKey, enabledCache);
                RefreshAll();
            }
        }

        static event Action Changed;

        /// <summary>Re-apply every outline (after Enabled or the group colours changed).</summary>
        public static void RefreshAll() => Changed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            enabledCache = -1;
            Changed = null;
        }

        // ------------------------------------------------------------------ the item

        [Tooltip("Colour group (see the static colours).")]
        public Group group = Group.Key;
        [Tooltip("World units at the reference distance.")]
        [Min(0f)] public float width = 0.004f;
        [Range(0f, 1f)] public float distanceScale;
        [Range(0f, 1f)] public float smoothBlend = 0.35f;
        [Tooltip("Signals (SignalPattern, 'a|b') that switch the outline off for good: item_pickup:<id>, a use signal. Grabbing the object does too.")]
        public string offSignals = "";

        /// <summary>Picked up / used: never shown again this session.</summary>
        public bool Finished { get; private set; }

        sealed class Applied
        {
            public MeshRenderer Renderer;
            public Material[] Original;   // null = a child renderer carries the hull
            public GameObject Child;
            public Material Outline;
        }

        readonly List<Applied> applied = new List<Applied>();
        XRGrabInteractable grab;

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
            Changed += Rebuild;
            grab = GetComponent<XRGrabInteractable>();
            if (grab != null) grab.selectEntered.AddListener(OnGrabbed);
            Rebuild();
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            Changed -= Rebuild;
            if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
            Remove();
        }

        void OnGrabbed(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args) => Finish("grabbed");

        void OnSignal(string signal)
        {
            if (Finished || string.IsNullOrEmpty(offSignals) || string.IsNullOrEmpty(signal)) return;
            if (SignalPattern.Match(offSignals, signal)) Finish(signal);
        }

        void Finish(string why)
        {
            if (Finished) return;
            Finished = true;
            Remove();
            Debug.Log($"[Outline] {name}: off ({why}).", this);
        }

        // ------------------------------------------------------------------ apply / remove

        static Material template;
        static bool warnedShader;

        static Material Template()
        {
            if (template != null) return template;
            template = Resources.Load<Material>(MaterialResource);
            if (template == null)
            {
                var shader = Shader.Find(ShaderName);
                if (shader != null) template = new Material(shader) { name = MaterialResource };
            }
            if (template == null && !warnedShader)
            {
                warnedShader = true;
                Debug.LogWarning($"[Outline] shader '{ShaderName}' / material '{MaterialResource}' not found (Assets/Shicheng/Shaders): no item outlines.");
            }
            return template;
        }

        static readonly string[] SkipNames = { "beam", "glow", "halo", "steam", "particle", "outline" };

        static bool Skip(string rendererName)
        {
            string n = rendererName.ToLowerInvariant();
            foreach (var s in SkipNames) if (n.Contains(s)) return true;
            return false;
        }

        void Rebuild()
        {
            Remove();
            if (Finished || !Enabled || !isActiveAndEnabled) return;
            var source = Template();
            if (source == null) return;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r == null || !r.enabled || Skip(r.name)) continue;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                if (mesh == null) continue;

                var outline = new Material(source) { name = "Outline (" + name + ")" };
                outline.SetColor("_OutlineColor", ColorOf(group));
                outline.SetFloat("_OutlineWidth", width);
                outline.SetFloat("_DistanceScale", distanceScale);
                outline.SetFloat("_SmoothBlend", smoothBlend);
                outline.SetVector("_OutlineCenter", mesh.bounds.center);

                var entry = new Applied { Renderer = r, Outline = outline };
                if (mesh.subMeshCount <= 1)
                {
                    var original = r.sharedMaterials;
                    entry.Original = original;
                    var all = new Material[original.Length + 1];
                    Array.Copy(original, all, original.Length);
                    all[original.Length] = outline;
                    r.sharedMaterials = all;
                }
                else
                {
                    // several sub-meshes: an appended material would only draw the last one, so a child renderer draws the hull for all
                    var child = new GameObject("StoryOutline_Hull") { layer = r.gameObject.layer };
                    child.transform.SetParent(r.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var hull = child.AddComponent<MeshRenderer>();
                    var mats = new Material[mesh.subMeshCount];
                    for (int i = 0; i < mats.Length; i++) mats[i] = outline;
                    hull.sharedMaterials = mats;
                    hull.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    hull.receiveShadows = false;
                    entry.Child = child;
                }
                applied.Add(entry);
            }
        }

        void Remove()
        {
            foreach (var a in applied)
            {
                if (a.Renderer != null && a.Original != null) a.Renderer.sharedMaterials = a.Original;
                if (a.Child != null) Destroy(a.Child);
                if (a.Outline != null) Destroy(a.Outline);
            }
            applied.Clear();
        }

        void OnDestroy() => Remove();

        // ------------------------------------------------------------------ the scanner (GetOrAdd)

        /// <summary>
        /// Key story items by object name (exact, "(Clone)" and a trailing number ignored), group, the signals that mean "used" and
        /// (optional) the signal ItemSightSignal raises when the player sees the item ("" = none).
        /// </summary>
        static readonly (string Name, Group Group, string OffSignals, string Sight)[] Targets =
        {
            ("GateKey_Front", Group.Key, "item_pickup:gate_key|gate_open:front", ""),
            ("OldDoorKey", Group.Key, "item_pickup:old_door_key", "sight:old_door_key"),   // d3_main.story: d3_old_key_sight (inner voice)
            ("Fuse", Group.Key, "item_pickup:fuse|task_done:restore_power", ""),
            ("StudyKey", Group.Key, "item_pickup:study_key", ""),
            ("HandMirror", Group.Tool, "item_pickup:hand_mirror", ""),
            ("Flashlight", Group.Tool, "item_pickup:flashlight", ""),
            // ("D3_Knife", Group.Danger, ...): her prop (not an XR grabbable), only shown for the Day 3 chase preparation: not done
        };

        sealed class Scanner : MonoBehaviour
        {
            readonly HashSet<string> found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            float next, bornAt;
            bool warned;

            void Awake() => bornAt = Time.realtimeSinceStartup;

            void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 4f;
                foreach (var g in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    string key = Normalize(g.name);
                    foreach (var t in Targets)
                    {
                        if (!string.Equals(key, t.Name, StringComparison.OrdinalIgnoreCase)) continue;
                        // sight signal: independent of the outline switch
                        if (!string.IsNullOrEmpty(t.Sight) && !g.TryGetComponent<ItemSightSignal>(out _))
                            g.gameObject.AddComponent<ItemSightSignal>().signal = t.Sight;
                        if (Enabled && !g.TryGetComponent<StoryItemOutline>(out _))
                        {
                            var o = g.gameObject.AddComponent<StoryItemOutline>();
                            o.group = t.Group;
                            o.offSignals = t.OffSignals;
                            o.Rebuild();   // OnEnable already ran with the defaults before the fields were set
                        }
                        found.Add(t.Name);
                        break;
                    }
                }
                if (!Enabled) return;
                // one warning for items that never showed up (they may simply spawn later: they are picked up when they appear)
                if (!warned && Time.realtimeSinceStartup - bornAt > 60f && found.Count > 0)
                {
                    warned = true;
                    var missing = new List<string>();
                    foreach (var t in Targets) if (!found.Contains(t.Name)) missing.Add(t.Name);
                    if (missing.Count > 0) Debug.LogWarning("[Outline] no active item named: " + string.Join(", ", missing) + " (skipped; hidden / not loaded yet items get an outline when they appear).");
                }
            }
        }

        /// <summary>"OldDoorKey (1)" / "OldDoorKey(Clone)" -> "OldDoorKey".</summary>
        static string Normalize(string objectName)
        {
            string n = objectName.Trim();
            int paren = n.IndexOf('(');
            if (paren > 0) n = n.Substring(0, paren).TrimEnd();
            return n;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("StoryItemOutlineScanner");
            DontDestroyOnLoad(go);
            go.AddComponent<Scanner>();
        }
    }
}
