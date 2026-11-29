using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan.EditorTools
{
    // Shared helpers for the room builders (kitchen, bedroom, ...).
    public static class BuildKit
    {
        public const string MaterialFolder = "Assets/Yunfan/Materials";
        public const string Furn = "Assets/Yunfan/Models/KenneyFurniture/";
        public const string Food = "Assets/Yunfan/Models/KenneyFood/";

        public static readonly StringBuilder report = new StringBuilder();
        public static string Tag = "[Build]";
        public static int interactableLayer;
        public static Material matMetal, matMetalDark, psSoft, psAdd, psFlame, psSmoke, psStar;

        // Call first in every builder: folders, shared materials, hint panel assets.
        public static void Begin(string tag)
        {
            Tag = tag;
            report.Length = 0;
            EnsureFolder("Assets/Yunfan", "Prefabs");
            EnsureFolder("Assets/Yunfan", "Audio");
            EnsureFolder("Assets/Yunfan", "Textures");
            EnsureFolder("Assets/Yunfan", "Fonts");
            EnsureFolder("Assets/Yunfan", "Resources");
            EnsureFolder("Assets/Yunfan/Resources", "Yunfan");
            interactableLayer = LayerMask.NameToLayer("Interactable");

            matMetal = Lit("Kitchen_Metal", new Color(0.72f, 0.74f, 0.76f), 0.6f, 0.8f);
            matMetalDark = Lit("Kitchen_MetalDark", new Color(0.25f, 0.26f, 0.28f), 0.5f, 0.6f);
            var tex = SoftParticleTexture();
            psSoft = ParticleMaterial("Particle_Soft", tex, false);
            psAdd = ParticleMaterial("Particle_Additive", tex, true);
            psFlame = ParticleMaterial("Particle_Flame", ParticleTexture("Particle_Flame"), true);
            psSmoke = ParticleMaterial("Particle_Smoke", ParticleTexture("Particle_Smoke"), false);
            psStar = ParticleMaterial("Particle_Star", ParticleTexture("Particle_Star"), true);

            // Background of hint panels, loaded by name at runtime.
            string path = PlaceholderSfx.ResourceFolder + "/PanelBackground.mat";
            var panel = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (panel == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                panel = new Material(shader);
                AssetDatabase.CreateAsset(panel, path);
            }
            var c = new Color(0.07f, 0.09f, 0.13f, 0.88f);
            panel.color = c;
            if (panel.HasProperty("_BaseColor")) panel.SetColor("_BaseColor", c);
            MakeTransparent(panel, false);

            PlaceholderSfx.Get("sfx_error");
            PlaceholderSfx.Get("sfx_info");
        }

        // Model scaled so its bounds match size (model axes, before yaw). size.y = 0 keeps proportions from x and z.
        public static GameObject FurnitureSized(Transform parent, string name, string model, Vector3 minCorner, Vector3 size, float yaw = 0f)
        {
            var probe = Model(Furn, model, name, parent);
            var b = BoundsOf(probe);
            // some models come in with a scale on the root already
            var own = probe.transform.localScale;
            Object.DestroyImmediate(probe);
            var s = new Vector3(size.x / b.size.x * own.x, 0f, size.z / b.size.z * own.z);
            s.y = size.y > 0f ? size.y / b.size.y * own.y : (s.x + s.z) * 0.5f;
            report.AppendLine(Tag + " " + model + " native size " + b.size.ToString("F2") + " scale " + s.ToString("F3"));
            return Furniture(parent, name, model, minCorner, s, yaw);
        }

        // Call on a room just before it is saved as a prefab: mixer groups, handwriting font, task note backgrounds.
        public static void Finish(GameObject root)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Yunfan/Audio/HouseMixer.mixer");
            if (mixer == null) Debug.LogError(Tag + " HouseMixer.mixer not found");
            else
            {
                var music = mixer.FindMatchingGroups("Music")[0];
                var sfx = mixer.FindMatchingGroups("SFX")[0];
                var ambience = mixer.FindMatchingGroups("Ambience")[0];
                // anything that keeps sounding counts as ambience
                var steady = new HashSet<AudioSource>();
                foreach (var fb in root.GetComponentsInChildren<FeedbackPlayer>(true))
                    if (fb.isLoop && fb.source != null) steady.Add(fb.source);
                foreach (var r in root.GetComponentsInChildren<Radio>(true)) steady.Add(r.speaker);
                int m = 0, s = 0, a = 0;
                foreach (var src in root.GetComponentsInChildren<AudioSource>(true))
                {
                    if (src.spatialBlend == 0f || src.GetComponent<MusicBox>() != null || src.GetComponent<Gramophone>() != null) { src.outputAudioMixerGroup = music; m++; }
                    else if (steady.Contains(src)) { src.outputAudioMixerGroup = ambience; a++; }
                    else { src.outputAudioMixerGroup = sfx; s++; }
                }
                report.AppendLine(Tag + " audio sources: music=" + m + " sfx=" + s + " ambience=" + a);
            }

            var hand = HandFont();
            int texts = 0;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                // hidden ink keeps the default font: its material is tied to that atlas
                var mat = t.fontSharedMaterial;
                if (hand == null || (mat != null && mat.shader.name == "Yunfan/HiddenInk")) continue;
                t.font = hand;
                texts++;
            }
            foreach (var tracker in root.GetComponentsInChildren<TaskTracker>(true))
            {
                var paper = tracker.transform.Find("Paper") ?? tracker.transform.Find("Cork");
                if (paper != null) tracker.paper = paper.GetComponent<Renderer>();
            }
            report.AppendLine(Tag + " handwriting font on " + texts + " texts");

            // Doors, lids and loose props must not shape the baked NavMesh; neither may trigger volumes.
            int ignored = 0;
            foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true)) ignored += NavIgnore(rb.gameObject, true);
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                if (!c.isTrigger) continue;
                bool solid = false;
                foreach (var other in c.GetComponents<Collider>()) solid |= !other.isTrigger;
                if (!solid) ignored += NavIgnore(c.gameObject, false);
            }
            report.AppendLine(Tag + " left out of the NavMesh bake: " + ignored + " objects");

            int saved = 0;
            foreach (var p in props)
                if (p != null && p.transform.IsChildOf(root.transform)) { SaveProp(p); saved++; }
            props.Clear();
            report.AppendLine(Tag + " props saved as their own prefabs: " + saved);
        }

        // ---------------------------------------------------------------- props
        // Things the NPC uses (doors, chairs, the cup ...) are prefabs of their own, nested in the room.

        static readonly List<GameObject> props = new List<GameObject>();

        public static void Prop(GameObject go) { props.Add(go); }

        public static void SaveProp(GameObject go)
        {
            EnsureFolder("Assets/Yunfan/Prefabs", "Props");
            // The asset can't keep references to things outside the prop; they go back on the instance.
            var outside = new List<(Component, string, Object)>();
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                var p = new SerializedObject(c).GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.objectReferenceValue == null) continue;
                    var target = p.objectReferenceValue;
                    var tt = target is GameObject tg ? tg.transform : target is Component tc ? tc.transform : null;
                    if (tt != null && tt.gameObject.scene.IsValid() && !tt.IsChildOf(go.transform)) outside.Add((c, p.propertyPath, target));
                }
            }
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, "Assets/Yunfan/Prefabs/Props/" + go.name + ".prefab", InteractionMode.AutomatedAction);
            foreach (var (c, path, target) in outside)
            {
                var so = new SerializedObject(c);
                so.FindProperty(path).objectReferenceValue = target;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ------------------------------------------------------- notes and books

        static readonly Quaternion Flat = Quaternion.LookRotation(Vector3.down, Vector3.forward);

        // Sheet with writing on its top face (local +Y); the top of the text points along local +Z.
        public static GameObject Note(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size, float fontSize,
            string content, Color paper, Color ink, bool grabbable)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var mat = Lit("Note_" + ColorUtility.ToHtmlStringRGB(paper), paper, 0.05f, 0f);
            Prim(PrimitiveType.Cube, "Paper", go.transform, Vector3.zero, new Vector3(size.x, 0.002f, size.y), mat, 0);
            var text = Label(go.transform, "Text", new Vector3(0f, 0.0016f, 0f), Flat, size - new Vector2(0.02f, 0.016f), fontSize, ink, content);
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = fontSize * 0.6f;
            if (!grabbable) return go;
            go.AddComponent<BoxCollider>().size = new Vector3(size.x, 0.01f, size.y);
            Grabbable(go, 0.02f);
            GripPose(go, new Vector3(size.x * 0.42f, 0f, -size.y * 0.4f), new Vector3(45f, 0f, 0f));
            return go;
        }

        // Book that lies open on one page; the trigger turns the page while it's held.
        public static Book BookProp(Transform parent, string name, Vector3 pos, float yaw, string[] pages, Material cover, string signal)
        {
            const float w = 0.2f, d = 0.27f;
            var go = Root(name, parent, pos, yaw);
            var t = go.transform;
            Prim(PrimitiveType.Cube, "Cover", t, new Vector3(0f, 0.006f, 0f), new Vector3(w + 0.012f, 0.012f, d + 0.012f), cover, 0);
            // unlit, so it can be read in a dark room
            var page = Prim(PrimitiveType.Cube, "Page", t, new Vector3(0f, 0.014f, 0f), new Vector3(w, 0.004f, d), Unlit("Book_Page", new Color(0.93f, 0.89f, 0.76f), null), 0);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.008f, 0f);
            box.size = new Vector3(w + 0.012f, 0.018f, d + 0.012f);
            Grabbable(go, 0.25f);
            GripPose(go, new Vector3(w * 0.42f, 0f, -d * 0.42f), new Vector3(45f, 0f, 0f));
            var ink = new Color(0.13f, 0.10f, 0.08f);
            var book = go.AddComponent<Book>();
            book.pages = pages;
            book.text = Label(t, "Text", new Vector3(0f, 0.0165f, 0.008f), Flat, new Vector2(w - 0.024f, d - 0.05f), 0.115f, ink, pages[0]);
            book.text.enableAutoSizing = true;
            book.text.fontSizeMax = 0.115f;
            book.text.fontSizeMin = 0.07f;
            book.footer = Label(t, "Footer", new Vector3(0f, 0.0165f, -d * 0.5f + 0.014f), Flat, new Vector2(w - 0.024f, 0.02f), 0.08f, ink, "", TextAlignmentOptions.Center);
            book.paper = page.GetComponent<Renderer>();
            book.lastPageSignal = signal;
            book.flip = Feedback(t, "FlipFeedback", Vector3.zero, "sfx_page");
            Tutorial(go, "book", "Hold the book and pull the trigger to turn the page.", new Vector3(0f, 0.3f, 0f));
            return book;
        }

        public static int NavIgnore(GameObject go, bool children)
        {
            foreach (var m in go.GetComponentsInParent<NavMeshModifier>(true))
                if (m.gameObject == go || m.applyToChildren) return 0;
            var mod = go.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;
            mod.applyToChildren = children;
            return 1;
        }

        public static TMP_FontAsset HandFont()
        {
            const string path = "Assets/Yunfan/Fonts/PatrickHand SDF.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset != null) return asset;
            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/Yunfan/Fonts/PatrickHand-Regular.ttf");
            if (ttf == null)
            {
                Debug.LogError(Tag + " PatrickHand-Regular.ttf not found");
                return null;
            }
            asset = TMP_FontAsset.CreateFontAsset(ttf);
            AssetDatabase.CreateAsset(asset, path);
            asset.material.name = "PatrickHand Material";
            asset.atlasTexture.name = "PatrickHand Atlas";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            asset.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // ============================================================== helpers

        public static GameObject Root(string name, Transform parent, Vector3 worldPos, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        public static Transform Marker(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        public static GameObject Model(string folder, string model, string name, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(folder + model + ".fbx");
            if (prefab == null)
            {
                Debug.LogError(Tag + " model not found: " + folder + model);
                return new GameObject(name + "_MISSING");
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(parent, false);
            return go;
        }

        public static GameObject Furniture(Transform parent, string name, string model, Vector3 minCorner, Vector3 scale, float yaw = 0f)
        {
            var go = Model(Furn, model, name, parent);
            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.position = Vector3.zero;
            var b = BoundsOf(go);
            go.transform.position = minCorner - b.min;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            SetStatic(go);
            return go;
        }

        public static GameObject Visual(GameObject root, string folder, string model, float scale, Vector3 localPos, Vector3 euler, int colliderMode)
        {
            var go = Model(folder, model, "Visual_" + model, root.transform);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = Vector3.one * scale;
            AddMeshColliders(go, colliderMode);
            return go;
        }

        public static GameObject VisualFitHeight(GameObject root, string folder, string model, float height, int colliderMode)
        {
            var go = Model(folder, model, "Visual_" + model, root.transform);
            go.transform.localPosition = Vector3.zero;
            float h = BoundsOf(go).size.y;
            go.transform.localScale = Vector3.one * (h > 0.0001f ? height / h : 1f);
            AddMeshColliders(go, colliderMode);
            return go;
        }

        public static void AddMeshColliders(GameObject go, int colliderMode)
        {
            if (colliderMode == 0) return;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = colliderMode == 2;
            }
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, int colliderMode, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (colliderMode != 1) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (colliderMode == 2)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                mc.convex = true;
            }
            return go;
        }

        // world-space box from its two corners
        public static GameObject Block(Transform parent, string name, Vector3 min, Vector3 max, Material mat, bool collider = true)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, Vector3.zero, max - min, mat, collider ? 1 : 0);
            go.transform.position = (min + max) * 0.5f;
            return go;
        }

        public static Material Unlit(string name, Color color, Texture2D tex)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Lit material whose emission a script switches through a property block.
        public static Material Glowing(string name, Color color, Color emission)
        {
            var mat = Lit(name, color, 0.3f, 0f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Rigidbody Grabbable(GameObject root, float mass)
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var grab = root.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            // follows the hand through physics, so a held object stops at walls instead of passing through
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            SetLayer(root);
            return rb;
        }

        // The object jumps to this pose in the hand instead of staying where it was grabbed.
        // The grip's forward ends up along the controller's pointing direction, its up along the controller's up.
        public static void GripPose(GameObject root, Vector3 localPos, Vector3 euler)
        {
            var grip = Marker(root.transform, "Grip", localPos);
            grip.localRotation = Quaternion.Euler(euler);
            var grab = root.GetComponent<XRGrabInteractable>();
            grab.useDynamicAttach = false;
            grab.attachTransform = grip;
        }

        // Grabbable swinging door on a HingeJoint. A locked one stays put until KeyLock.Release() frees it.
        public static Rigidbody HingedDoor(GameObject door, Vector3 anchor, Vector3 axis, float min, float max, float mass, bool locked, params Collider[] grabColliders)
        {
            var rb = door.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.useGravity = false;
            rb.angularDamping = 2f;
            rb.isKinematic = locked;
            var hinge = door.AddComponent<HingeJoint>();
            hinge.anchor = anchor;
            hinge.axis = axis;
            hinge.useLimits = true;
            hinge.limits = new JointLimits { min = min, max = max };
            var grab = door.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            // listed by hand so buttons and handles on the door keep their own colliders
            foreach (var c in grabColliders) grab.colliders.Add(c);
            grab.enabled = !locked;
            return rb;
        }

        public static TextMeshPro Label(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector2 size, float fontSize, Color color, string content,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var text = go.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = size;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = content;
            return text;
        }

        // Material for text that only shows from one direction, or only under the blacklight.
        public static Material InkMaterial(string name, Color color, bool blacklight, Vector3 viewDir, float inner, float outer)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var shader = Shader.Find("Yunfan/HiddenInk");
            if (shader == null) Debug.LogError(Tag + " shader Yunfan/HiddenInk not found");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            // TextMeshPro only keeps a material that uses the atlas of its font
            mat.SetTexture("_MainTex", TMP_Settings.defaultFontAsset.atlasTexture);
            mat.SetColor("_InkColor", color);
            mat.SetFloat("_Blacklight", blacklight ? 1f : 0f);
            mat.SetVector("_ViewDir", viewDir);
            mat.SetFloat("_InnerAngle", inner);
            mat.SetFloat("_OuterAngle", outer);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static PressButton Button(Transform parent, string name, Vector3 worldPos, Quaternion rotation, bool round, Material capMat, string sfx)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = rotation;
            GameObject cap;
            var box = go.AddComponent<BoxCollider>();
            if (round)
            {
                Prim(PrimitiveType.Cylinder, "Base", go.transform, new Vector3(0f, 0.003f, 0f), new Vector3(0.046f, 0.003f, 0.046f), matMetalDark, 0);
                cap = Prim(PrimitiveType.Cylinder, "Cap", go.transform, new Vector3(0f, 0.014f, 0f), new Vector3(0.034f, 0.008f, 0.034f), capMat, 0);
                box.center = new Vector3(0f, 0.013f, 0f);
                box.size = new Vector3(0.05f, 0.03f, 0.05f);
            }
            else
            {
                Prim(PrimitiveType.Cube, "Plate", go.transform, new Vector3(0f, 0.004f, 0f), new Vector3(0.12f, 0.008f, 0.08f), matMetal, 0);
                cap = Prim(PrimitiveType.Cube, "Cap", go.transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.07f, 0.014f, 0.045f), capMat, 0);
                box.center = new Vector3(0f, 0.013f, 0f);
                box.size = new Vector3(0.09f, 0.03f, 0.06f);
            }
            go.AddComponent<XRSimpleInteractable>();
            var filter = go.AddComponent<XRPokeFilter>();
            var so = new SerializedObject(filter);
            SetProp(so, "m_PokeCollider", p => p.objectReferenceValue = box);
            SetProp(so, "m_PokeConfiguration.m_UseConstant", p => p.boolValue = true);
            SetProp(so, "m_PokeConfiguration.m_ConstantValue.m_PokeDirection", p => p.intValue = 5); // negative Y
            SetProp(so, "m_PokeConfiguration.m_ConstantValue.m_EnablePokeAngleThreshold", p => p.boolValue = true);
            SetProp(so, "m_PokeConfiguration.m_ConstantValue.m_PokeAngleThreshold", p => p.floatValue = 60f);
            so.ApplyModifiedPropertiesWithoutUndo();

            var button = go.AddComponent<PressButton>();
            button.cap = cap.transform;
            button.feedback = Feedback(go.transform, "PressFeedback", Vector3.zero, sfx);
            return button;
        }

        public static void SetProp(SerializedObject so, string path, System.Action<SerializedProperty> set)
        {
            var p = so.FindProperty(path);
            if (p == null) report.AppendLine(Tag + " WARNING poke filter property not found: " + path);
            else set(p);
        }

        public static void Tutorial(GameObject go, string key, string message, Vector3 offset, bool completeOnGrab = false)
        {
            var t = go.AddComponent<TutorialPopup>();
            t.key = key;
            t.message = message;
            t.offset = offset;
            t.completeOnGrab = completeOnGrab;
        }

        public static FeedbackPlayer Feedback(Transform parent, string name, Vector3 localPos, string sfx, ParticleSystem burst = null, int count = 10)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var fb = go.AddComponent<FeedbackPlayer>();
            fb.source = Source(go);
            fb.clip = PlaceholderSfx.Get(sfx);
            fb.particles = burst;
            fb.burstCount = count;
            return fb;
        }

        public static FeedbackPlayer Loop(Transform parent, string name, Vector3 localPos, string sfx, float volume, ParticleSystem particles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var loop = go.AddComponent<FeedbackPlayer>();
            loop.isLoop = true;
            if (sfx != null)
            {
                loop.source = Source(go);
                loop.clip = PlaceholderSfx.Get(sfx);
            }
            loop.volume = volume;
            loop.particles = particles;
            return loop;
        }

        public static AudioSource Source(GameObject go)
        {
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 0.4f;
            s.maxDistance = 8f;
            return s;
        }

        public static ParticleSystem Particles(string name, Transform parent, Vector3 localPos, Quaternion localRot, Material mat, bool burst,
            float rate, float life, float speed, float size, Color color, float gravity, float coneAngle, float radius)
        {
            // drawn sprites for fire, vapour and glints; everything else stays a soft dot
            if (name.Contains("Flame")) { mat = psFlame; size *= name == "MatchFlame" ? 1f : 1.8f; }
            else if (name == "Steam" || name == "WhistleJet" || name == "Mist" || name == "Puff") { mat = psSmoke; size *= 1.8f; }
            else if (name == "Sparkle") { mat = psStar; size *= 1.5f; }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = burst;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = ps.emission;
            emission.rateOverTime = burst ? 0f : rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = radius;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        public static float SurfaceY(string what, float x, float z, float fromY = 1.4f)
        {
            Physics.SyncTransforms();
            if (Physics.Raycast(new Vector3(x, fromY, z), Vector3.down, out var hit, fromY, ~0, QueryTriggerInteraction.Ignore))
            {
                report.AppendLine(Tag + " surface under " + what + " (" + x.ToString("F2") + ", " + z.ToString("F2") + ") y=" + hit.point.y.ToString("F3") + " on " + hit.collider.name);
                return hit.point.y;
            }
            report.AppendLine(Tag + " WARNING no surface found under " + what + ", using 0.9");
            return 0.9f;
        }

        public static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static void SetStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        }

        public static void SetLayer(GameObject go)
        {
            if (interactableLayer < 0) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = interactableLayer;
        }

        public static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
                AssetDatabase.CreateFolder(parent, child);
        }

        public static Material Lit(string name, Color color, float smoothness, float metallic)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material ParticleMaterial(string name, Texture2D tex, bool additive)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null)
                {
                    report.AppendLine(Tag + " WARNING URP particle shader not found, using Sprites/Default");
                    shader = Shader.Find("Sprites/Default");
                }
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            MakeTransparent(mat, additive);
            return mat;
        }

        public static void MakeTransparent(Material m, bool additive)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
        }

        // white-on-black sprite sheets: brightness becomes the alpha
        static Texture2D ParticleTexture(string name)
        {
            string path = "Assets/Yunfan/Textures/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { report.AppendLine(Tag + " WARNING particle texture missing: " + path); return SoftParticleTexture(); }
            if (importer.alphaSource != TextureImporterAlphaSource.FromGrayScale)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 256;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Texture2D SoftParticleTexture()
        {
            const string path = "Assets/Yunfan/Textures/SoftParticle.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
