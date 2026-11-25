using System;
using System.Collections.Generic;
using System.Linq;
using KuriSubtitle;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Menu
{
    // M7 visual revamp: migrates the existing Menu_root in place. Components and serialized references
    // are reused; only geometry, materials and layout change. Generated nodes carry MenuM7Part so a
    // rebuild updates them. Authored roots (Farm Stand, Signboard, Kuri, texts, buttons) keep their
    // Transform after the first migration.
    static partial class MenuSceneBuilder
    {
        const string M7Command = "FarmSide/Tools/Build/Menu Scene (M7 Revamp)";
        const string M7Undo = "Build Menu Scene (M7)";
        const string LegacyTitle = "Cozy Farm Simulator";
        const string LegacySubtitle = "CS 417 · Intro to Extended Reality";
        const string LegacyProject = "SIM Project";
        const float LegacySubtitleHeight = 0.9f;
        static readonly Vector3 LegacyKuriPosition = new(0.62f, 0f, 1.27f);
        // Phase 2 defaults that Phase 3 moved: the manor sat behind the signboard, the windmill behind Kuri.
        static readonly Vector2 LegacyManorPlacement = new(-12f, 165f);
        static readonly Vector2 LegacyWindmillPlacement = new(42f, 70f);
        static readonly Vector2[] LegacyRoadPoints =
        {
            new(1.35f, 1.0f), new(2.2f, 3.6f), new(3.0f, 8f), new(2.0f, 16f), new(-1.5f, 30f),
            new(-7f, 52f), new(-13f, 82f), new(-22f, 120f), new(-31f, 158f),
        };

        internal enum ButtonPlace { Crate, CreditsPlank, Basket }
        internal enum CrateGoods { None, Tomatoes, SeedBags, HoneyJars, Empty, Carrots }

        internal readonly struct ButtonSpec
        {
            public readonly MenuButton.Command command;
            public readonly ButtonPlace place;
            public readonly int slot;
            public readonly string label;
            public readonly CrateGoods goods;

            public ButtonSpec(MenuButton.Command action, ButtonPlace where, int index, string text, CrateGoods contents)
            {
                command = action;
                place = where;
                slot = index;
                label = text;
                goods = contents;
            }
        }

        // Every MenuButton command appears exactly once. Settings Back is the UGUI button of MenuAudioSettings.
        // Four crates run left to right with Quit rightmost, next to Kuri. Farm Life is the plank on the
        // tomato basket at the left end of the counter (Revealed only).
        internal static readonly ButtonSpec[] M7Buttons =
        {
            new(MenuButton.Command.FarmLife, ButtonPlace.Basket, 0, "Farm Life", CrateGoods.None),
            new(MenuButton.Command.Start, ButtonPlace.Crate, 1, "Start", CrateGoods.Tomatoes),
            new(MenuButton.Command.Settings, ButtonPlace.Crate, 2, "Settings", CrateGoods.SeedBags),
            new(MenuButton.Command.Credits, ButtonPlace.Crate, 3, "Credits", CrateGoods.HoneyJars),
            new(MenuButton.Command.Quit, ButtonPlace.Crate, 4, "Quit", CrateGoods.Empty),
            new(MenuButton.Command.ToggleCreditsPause, ButtonPlace.CreditsPlank, -1, "Pause", CrateGoods.None),
            new(MenuButton.Command.Back, ButtonPlace.CreditsPlank, 1, "Back", CrateGoods.None),
        };

        /// <summary>Crate angle in degrees (0 = straight ahead, + = right). Slots 1-4 are centred on the spawn.</summary>
        internal static float SlotAngle(int slot, float slotDegrees) => (slot - 2.5f) * slotDegrees;

        internal const string FarmLifeLabel = "Farm Life\n<size=48%>open every day~</size>";
        /// <summary>Height of the Farm Life plank's centre above the counter top.</summary>
        internal const float FarmLifeSignHeight = 0.19f;

        // Home signboard layout (Sign Face space, metres). The report checks the Revealed rows against these.
        internal static readonly Vector3 HomeTitlePosition = new(0f, 0.175f, 0f);
        internal static readonly Vector3 HomeStatusPosition = new(0f, -0.115f, 0f);
        static readonly Vector3 LegacyStatusPosition = new(0f, -0.075f, 0f);
        internal const float RevealedTitleDrop = 0.125f, RevealedSubtitleDrop = 0.10f;
        internal static readonly (MenuM7Art.Doodle doodle, Vector2 centre, float size)[] HomeDoodles =
        {
            (MenuM7Art.Doodle.Rabbit, new Vector2(-0.37f, 0.19f), 0.13f),
            (MenuM7Art.Doodle.Cat, new Vector2(0.37f, 0.19f), 0.13f),
            (MenuM7Art.Doodle.Hedgehog, new Vector2(-0.30f, -0.205f), 0.16f),
            (MenuM7Art.Doodle.Fox, new Vector2(0f, -0.215f), 0.16f),
            (MenuM7Art.Doodle.Sheep, new Vector2(0.30f, -0.205f), 0.16f),
        };

        [MenuItem(M7Command, true)]
        static bool CanBuildM7() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(M7Command, false, 1021)]
        static void BuildM7()
        {
            try
            {
                var scene = SceneManager.GetSceneByPath(ScenePath);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Build();
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) return;
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                }
                var root = FindMenuControllerRoot(scene);
                if (root == null)
                {
                    // The original builder creates and saves the base hierarchy in the loaded scene.
                    Build();
                    root = FindMenuControllerRoot(scene);
                    if (root == null) return;
                }
                UpgradeToM7(scene, root);
            }
            catch (Exception error)
            {
                Debug.LogError($"[Menu M7] Build failed. Nothing was kept from this run. {error}");
            }
        }

        static GameObject FindMenuControllerRoot(Scene scene)
        {
            var roots = scene.GetRootGameObjects().Where(item => item.GetComponent<MenuController>() != null).ToArray();
            if (roots.Length > 1) throw new InvalidOperationException("Resolve the duplicate MenuController roots before the M7 build.");
            return roots.Length == 1 ? roots[0] : null;
        }

        static void UpgradeToM7(Scene scene, GameObject root)
        {
            var config = AssetDatabase.LoadAssetAtPath<MenuConfig>(ConfigPath)
                ?? throw new InvalidOperationException($"Missing {ConfigPath}.");
            Validate(config);
            EnsureM3Assets(config);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(M7Undo);
            try
            {
                MigrateM7Config(config);
                var art = new MenuM7Art(config);
                if (root.name != RootName)
                {
                    Undo.RecordObject(root, M7Undo);
                    root.name = RootName;
                }
                new M7Build(root, config, art).Run();
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
            Selection.activeGameObject = root;
            ReportM7(root, config);
            Debug.Log("[Menu M7] Menu_root upgraded in place (one Undo step). Review it, then save Shicheng_Menu.", root);
        }

        // Replace texts only while they still hold the previous defaults, so edited values survive.
        static void MigrateM7Config(MenuConfig config)
        {
            Undo.RecordObject(config, M7Undo);
            bool changed = false;
            changed |= ReplaceDefault(ref config.initialTitle, LegacyTitle, "Sunshine Farm");
            changed |= ReplaceDefault(ref config.initialSubtitle, LegacySubtitle, "a cozy farm life sim");
            changed |= ReplaceDefault(ref config.initialProjectLabel, LegacyProject, "CS 417 Project");
            if (Mathf.Approximately(config.subtitleHeight, LegacySubtitleHeight))
            {
                config.subtitleHeight = 1.65f;
                changed = true;
            }
            var defaults = ScriptableObject.CreateInstance<MenuConfig>();
            try
            {
                if (config.manorPlacement == LegacyManorPlacement)
                {
                    config.manorPlacement = defaults.manorPlacement;
                    changed = true;
                }
                if (Mathf.Approximately(config.counterHalfAngle, 56f))
                {
                    // Room for the tomato basket and Farm Life plank at the left end of the counter.
                    config.counterHalfAngle = defaults.counterHalfAngle;
                    changed = true;
                }
                if (config.revealed != null && (config.revealed.farmLife == null || !config.revealed.farmLife.IsSet))
                {
                    config.revealed.farmLife = defaults.revealed.farmLife;
                    changed = true;
                }
                if (config.windmillPlacement == LegacyWindmillPlacement)
                {
                    config.windmillPlacement = defaults.windmillPlacement;
                    changed = true;
                }
                if (config.roadPoints != null && config.roadPoints.SequenceEqual(LegacyRoadPoints))
                {
                    config.roadPoints = (Vector2[])defaults.roadPoints.Clone();
                    changed = true;
                }
            }
            finally { ScriptableObject.DestroyImmediate(defaults); }
            if (changed) EditorUtility.SetDirty(config);

            var credits = config.credits;
            if (credits != null && credits.initialTitle == LegacyTitle)
            {
                Undo.RecordObject(credits, M7Undo);
                credits.initialTitle = "Sunshine Farm";
                EditorUtility.SetDirty(credits);
            }
            AssetDatabase.SaveAssetIfDirty(config);
            if (credits != null) AssetDatabase.SaveAssetIfDirty(credits);

            static bool ReplaceDefault(ref string value, string legacy, string current)
            {
                if (value != legacy) return false;
                value = current;
                return true;
            }
        }

        sealed partial class M7Build
        {
            const float SlateDepth = 0.025f, FrameDepth = 0.05f, SignDepth = 0.016f, PlankDepth = 0.018f;
            const float PostCap = 0.10f;
            static readonly Vector2 PlankSize = new(0.24f, 0.085f);

            readonly GameObject root;
            readonly MenuConfig config;
            readonly MenuM7Art art;
            readonly Dictionary<string, MenuM7Part> parts = new();
            readonly MenuStandAdapter.Layout design;
            Transform stand, signboard;
            Vector3 boardPosition;
            Quaternion boardRotation;
            AudioSource pressSource;
            readonly List<GameObject> freeRoamColliders = new();

            public M7Build(GameObject menuRoot, MenuConfig settings, MenuM7Art assets)
            {
                root = menuRoot;
                config = settings;
                art = assets;
                design = MenuStandAdapter.Compute(config.fitDesignEyeHeight, config.StandFit);
                foreach (var part in root.GetComponentsInChildren<MenuM7Part>(true))
                {
                    if (string.IsNullOrEmpty(part.id)) continue;
                    if (parts.ContainsKey(part.id))
                        Debug.LogWarning($"[Menu M7] Duplicate generated id '{part.id}'. The first one is updated.", part);
                    else parts.Add(part.id, part);
                }
            }

            public void Run()
            {
                var controller = root.GetComponent<MenuController>();
                var references = new SerializedObject(controller);
                var home = Ref<GameObject>(references, "home");
                var settingsPage = Ref<GameObject>(references, "settings");
                var creditsPage = Ref<GameObject>(references, "credits");
                var kuri = Ref<MenuKuriPresenter>(references, "kuri");
                if (home == null || settingsPage == null || creditsPage == null || kuri == null)
                    throw new InvalidOperationException("MenuController is missing its pages or Kuri. Fix the references before the M7 build.");

                // Farm Stand and the reused signboard.
                stand = Part(root.transform, "stand", "Farm Stand", out bool newStand);
                if (newStand) SetLocal(stand, config.standPosition, Quaternion.identity);
                var pages = home.transform.parent;
                signboard = AdoptSignboard(pages);
                boardPosition = signboard.localPosition;
                boardRotation = signboard.localRotation;
                pages = Adopt(pages.gameObject, "pages", "Pages", stand, out bool newPages);
                if (newPages) SetLocal(pages, Vector3.zero, Quaternion.identity);

                pressSource = BuildPressAudio();
                var counterBase = BuildCounterBase();
                var counter = Part(stand, "counter", "Counter", out _);
                SetLocal(counter, Vector3.up * design.counter, Quaternion.identity);
                BuildCounterTop(counter);
                var crates = Part(counter, "crates", "Crates", out _);
                SetLocal(crates, Vector3.zero, Quaternion.identity);
                BuildCrates(crates);
                var posts = BuildPosts();
                var awning = BuildAwning();
                BuildBoard();

                // Pages: sign content follows the signboard, crate signs follow the counter.
                var homeFace = SignFace(home.transform, "home.face");
                var crateSigns = Part(home.transform, "home.crates", "Crate Signs", out _);
                SetLocal(crateSigns, Vector3.up * design.counter, Quaternion.identity);
                var settingsFace = SignFace(settingsPage.transform, "settings.face");
                var creditsFace = SignFace(creditsPage.transform, "credits.face");

                MigrateHome(references, home.transform, homeFace);
                var buttons = MigrateButtons(references, home.transform, crateSigns, creditsFace);
                MigrateSettings(settingsPage.transform, settingsFace);
                MigrateCredits(references, creditsPage.transform, creditsFace);
                MigrateKuri(kuri);
                BuildEnvironment();
                var revealedProps = BuildRevealedProps(references, homeFace, counter);
                ConfigureKuriNightFill(kuri);

                var adapter = stand.GetComponent<MenuStandAdapter>();
                if (adapter == null) adapter = Undo.AddComponent<MenuStandAdapter>(stand.gameObject);
                Undo.RecordObject(adapter, M7Undo);
                adapter.Configure(config, controller,
                    new[] { counter, crateSigns },
                    new[] { signboard, awning, homeFace, settingsFace, creditsFace },
                    new[] { counterBase }, new[] { posts }, freshTag.ToArray(), freeRoamColliders.ToArray(), PostCap);

                references.Update();
                references.FindProperty("farmLifeSign").objectReferenceValue = buttons[MenuButton.Command.FarmLife];
                references.FindProperty("stand").objectReferenceValue = adapter;
                references.FindProperty("revealedProps").objectReferenceValue = revealedProps;
                references.ApplyModifiedProperties();

                // Edit-mode preview of the current default titles.
                var title = Ref<TMP_Text>(references, "title");
                var subtitle = Ref<TMP_Text>(references, "subtitle");
                var project = Ref<TMP_Text>(references, "projectLabel");
                bool revealed = config.defaultTitleMode == MenuTitleMode.Revealed;
                SetText(title, revealed ? config.revealedTitle : config.initialTitle);
                SetText(subtitle, revealed ? config.revealedSubtitle : config.initialSubtitle);
                SetText(project, config.initialProjectLabel);
            }

            // ---------- Hierarchy helpers ----------

            static T Ref<T>(SerializedObject references, string field) where T : UnityEngine.Object =>
                references.FindProperty(field)?.objectReferenceValue as T;

            Transform Part(Transform parent, string id, string name, out bool created)
            {
                if (parts.TryGetValue(id, out var existing) && existing != null)
                {
                    if (existing.transform.parent != parent) Reparent(existing.transform, parent);
                    if (existing.name != name)
                    {
                        Undo.RecordObject(existing.gameObject, M7Undo);
                        existing.name = name;
                    }
                    created = false;
                    return existing.transform;
                }
                var node = new GameObject(name);
                node.transform.SetParent(parent, false);
                Undo.RegisterCreatedObjectUndo(node, M7Undo);
                Mark(node, id);
                created = true;
                return node.transform;
            }

            // Brings an existing (authored) object under the M7 hierarchy once, keeping its components.
            Transform Adopt(GameObject existing, string id, string name, Transform parent, out bool firstTime)
            {
                if (parts.TryGetValue(id, out var marked) && marked != null)
                {
                    firstTime = false;
                    if (marked.transform.parent != parent) Reparent(marked.transform, parent);
                    return marked.transform;
                }
                firstTime = true;
                if (existing == null) return Part(parent, id, name, out _);
                if (existing.transform.parent != parent) Reparent(existing.transform, parent);
                if (existing.name != name)
                {
                    Undo.RecordObject(existing, M7Undo);
                    existing.name = name;
                }
                Mark(existing, id);
                return existing.transform;
            }

            // Re-parents while keeping local coordinates (the documented Undo overload keeps world space).
            static void Reparent(Transform item, Transform parent)
            {
                item.GetLocalPositionAndRotation(out var position, out var rotation);
                var scale = item.localScale;
                Undo.SetTransformParent(item, parent, M7Undo);
                Undo.RecordObject(item, M7Undo);
                item.SetLocalPositionAndRotation(position, rotation);
                item.localScale = scale;
            }

            void Mark(GameObject item, string id)
            {
                var marker = item.GetComponent<MenuM7Part>();
                if (marker == null) marker = Undo.AddComponent<MenuM7Part>(item);
                Undo.RecordObject(marker, M7Undo);
                marker.id = id;
                parts[id] = marker;
            }

            void RemovePart(string id)
            {
                if (!parts.TryGetValue(id, out var part) || part == null) return;
                parts.Remove(id);
                Undo.DestroyObjectImmediate(part.gameObject);
            }

            static void SetLocal(Transform item, Vector3 position, Quaternion rotation, Vector3? scale = null)
            {
                Undo.RecordObject(item, M7Undo);
                item.SetLocalPositionAndRotation(position, rotation);
                item.localScale = scale ?? Vector3.one;
            }

            static void SetActive(GameObject item, bool active)
            {
                if (item.activeSelf == active) return;
                Undo.RecordObject(item, M7Undo);
                item.SetActive(active);
            }

            static void SetText(TMP_Text text, string value)
            {
                if (text == null || text.text == value) return;
                Undo.RecordObject(text, M7Undo);
                text.text = value;
            }

            MeshRenderer MeshPart(Transform parent, string id, string name, Mesh mesh, Material material,
                bool castShadows, Vector3 position = default, Quaternion rotation = default, bool keepPlacement = false)
            {
                var node = Part(parent, id, name, out bool created);
                // keepPlacement: only a newly created part gets the computed placement (hand-tuned ones are kept).
                if (created || !keepPlacement) SetLocal(node, position, MenuMeshKit.OrIdentity(rotation));
                var filter = node.GetComponent<MeshFilter>();
                if (filter == null) filter = Undo.AddComponent<MeshFilter>(node.gameObject);
                var renderer = node.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = Undo.AddComponent<MeshRenderer>(node.gameObject);
                Undo.RecordObject(filter, M7Undo);
                Undo.RecordObject(renderer, M7Undo);
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = material;
                // Props and signs only receive shadows; the stand body and awning cast them.
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return renderer;
            }

            // A prefab override replaces the procedural mesh with the same id prefix.
            bool Override(Transform parent, string id, GameObject prefab, Vector3 position, Quaternion rotation)
            {
                string prefabId = id + ".prefab";
                if (prefab == null)
                {
                    RemovePart(prefabId);
                    return false;
                }
                RemovePart(id);
                if (parts.TryGetValue(prefabId, out var existing) && existing != null &&
                    PrefabUtility.GetCorrespondingObjectFromSource(existing.gameObject) != prefab)
                    RemovePart(prefabId);
                if (!parts.TryGetValue(prefabId, out existing) || existing == null)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    Undo.RegisterCreatedObjectUndo(instance, M7Undo);
                    Mark(instance, prefabId);
                    existing = parts[prefabId];
                }
                else if (existing.transform.parent != parent) Reparent(existing.transform, parent);
                SetLocal(existing.transform, position, rotation, existing.transform.localScale);
                return true;
            }

            Transform ColliderGroup(Transform parent, string id, string name)
            {
                var group = Part(parent, id, name, out _);
                SetLocal(group, Vector3.zero, Quaternion.identity);
                // Off in the saved scene; MenuStandAdapter enables them only for Ending A free roam.
                SetActive(group.gameObject, false);
                freeRoamColliders.Add(group.gameObject);
                return group;
            }

            void BoxCollider(Transform group, string id, Vector3 centre, Vector3 size, Quaternion rotation)
            {
                var node = Part(group, id, "Collider", out _);
                SetLocal(node, centre, rotation);
                var box = node.GetComponent<BoxCollider>();
                if (box == null) box = Undo.AddComponent<BoxCollider>(node.gameObject);
                Undo.RecordObject(box, M7Undo);
                box.center = Vector3.zero;
                box.size = size;
            }

            static Mesh SaveMesh(string name, MenuMeshKit kit)
            {
                var mesh = kit.ToMesh(name);
                string path = $"{MenuM7Art.Root}/Meshes/{name}.asset";
                var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (stored == null)
                {
                    AssetDatabase.CreateAsset(mesh, path);
                    return mesh;
                }
                EditorUtility.CopySerialized(mesh, stored);
                UnityEngine.Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(stored);
                AssetDatabase.SaveAssetIfDirty(stored);
                return stored;
            }

            static Vector3 Polar(float degrees, float radius, float y = 0f)
            {
                float a = degrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
            }

            static Quaternion Facing(float degrees) => Quaternion.Euler(0f, degrees, 0f);

            // ---------- Signboard ----------

            Transform AdoptSignboard(Transform pages)
            {
                var legacyBoard = pages.parent != null && pages.parent != stand && pages.parent != root.transform
                    ? pages.parent.gameObject : null;
                var board = Adopt(legacyBoard, "signboard", "Signboard", stand, out bool firstTime);
                if (!firstTime) return board;
                SetLocal(board, new Vector3(config.signboardPosition.x, design.sign, config.signboardPosition.z), Quaternion.identity);
                // The original chalkboard geometry: plain cube meshes only. Anything customised is kept.
                foreach (var name in new[] { "Slate", "Top Rail", "Bottom Rail", "Left Rail", "Right Rail", "Left Leg", "Right Leg" })
                {
                    var legacy = board.Find(name);
                    if (legacy == null) continue;
                    if (IsPlainMesh(legacy)) Undo.DestroyObjectImmediate(legacy.gameObject);
                    else Debug.LogWarning($"[Menu M7] Kept customised legacy board part '{name}'.", legacy);
                }
                return board;
            }

            static bool IsPlainMesh(Transform item) => item.childCount == 0 && item.GetComponents<Component>()
                .All(component => component is Transform || component is MeshFilter || component is MeshRenderer);

            void BuildBoard()
            {
                float w = config.signboardSize.x, h = config.signboardSize.y, f = config.signboardFrame;
                var frame = new MenuMeshKit().Local(2.2f, new Vector2(0.3f, 0.1f));
                frame.Box(new Vector3(0f, (h - f) * 0.5f, 0f), new Vector3(w, f, FrameDepth));
                frame.Box(new Vector3(0f, -(h - f) * 0.5f, 0f), new Vector3(w, f, FrameDepth));
                frame.Box(new Vector3(-(w - f) * 0.5f, 0f, 0f), new Vector3(f, h - 2f * f, FrameDepth));
                frame.Box(new Vector3((w - f) * 0.5f, 0f, 0f), new Vector3(f, h - 2f * f, FrameDepth));
                // A narrow chalk ledge under the board.
                frame.Box(new Vector3(0f, -h * 0.5f + f * 0.5f, -FrameDepth * 0.5f - 0.012f), new Vector3(w * 0.7f, 0.012f, 0.03f));
                MeshPart(signboard, "board.frame", "Board Frame", SaveMesh("M7_BoardFrame", frame), art.StandWood, true);

                var slate = new MenuMeshKit().Local(1f / (w - 2f * f));
                slate.Box(Vector3.zero, new Vector3(w - 2f * f + 0.004f, h - 2f * f + 0.004f, SlateDepth));
                MeshPart(signboard, "board.slate", "Slate", SaveMesh("M7_Slate", slate), art.SlateMat, false);
            }

            Transform SignFace(Transform page, string id)
            {
                var face = Part(page, id, "Sign Face", out _);
                SetLocal(face, boardPosition + boardRotation * new Vector3(0f, 0f, -(SlateDepth * 0.5f + 0.003f)), boardRotation);
                return face;
            }

            // ---------- Counter ----------

            Transform BuildCounterBase()
            {
                var node = Part(stand, "counter.base", "Counter Base", out _);
                SetLocal(node, Vector3.zero, Quaternion.identity);
                float r0 = config.counterRadii.x, r1 = config.counterRadii.y, a = config.counterHalfAngle;
                float height = design.counter - config.counterThickness;

                if (config.counterPrefab == null)
                {
                    var kit = new MenuMeshKit().Local(2.4f);
                    // Front skirt of vertical planks, side panels, back legs and a low shelf.
                    kit.Sector(r0 + 0.02f, r0 + 0.045f, -a + 0.5f, a - 0.5f, 0f, height, 16, bottomFace: false);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float edge = side * (a - 1.2f);
                        kit.Box(Polar(edge, (r0 + r1) * 0.5f, height * 0.5f), new Vector3(0.03f, height, r1 - r0 - 0.03f), Facing(edge));
                    }
                    foreach (float leg in new[] { -a + 3f, 0f, a - 3f })
                        kit.Box(Polar(leg, r1 - 0.04f, height * 0.5f), new Vector3(0.06f, height, 0.06f), Facing(leg));
                    kit.Sector(r0 + 0.05f, r1 - 0.04f, -a + 2f, a - 2f, 0.20f, 0.225f, 12);
                    MeshPart(node, "counter.base.mesh", "Counter Body", SaveMesh("M7_CounterBase", kit), art.StandWood, true);
                }
                else RemovePart("counter.base.mesh");

                var colliders = ColliderGroup(node, "counter.colliders", "Free Roam Colliders");
                const int segments = 6;
                float step = 2f * a / segments;
                for (int i = 0; i < segments; i++)
                {
                    float mid = -a + step * (i + 0.5f);
                    float chord = 2f * r1 * Mathf.Sin(step * 0.5f * Mathf.Deg2Rad) + 0.02f;
                    BoxCollider(colliders, $"counter.collider.{i}", Polar(mid, (r0 + r1) * 0.5f, design.counter * 0.5f),
                        new Vector3(chord, design.counter, r1 - r0 + 0.02f), Facing(mid));
                }
                return node;
            }

            void BuildCounterTop(Transform counter)
            {
                float r0 = config.counterRadii.x, r1 = config.counterRadii.y, a = config.counterHalfAngle;
                if (!Override(counter, "counter.top", config.counterPrefab, Vector3.zero, Quaternion.identity))
                {
                    var top = new MenuMeshKit().Planar(2.4f);
                    top.Sector(r0, r1 + 0.02f, -a, a, -config.counterThickness, 0f, 20);
                    MeshPart(counter, "counter.top", "Counter Top", SaveMesh("M7_CounterTop", top), art.StandWood, true);
                }

                var goods = new MenuMeshKit();
                BuildCounterGoods(goods);
                MeshPart(counter, "counter.goods", "Counter Goods", SaveMesh("M7_CounterGoods", goods), art.Props, false);

                // Teacup: one procedural mesh, or the provided prefab.
                var cupAt = Polar(40f, 0.82f);
                if (!Override(counter, "counter.teacup", config.teacupPrefab, cupAt, Facing(40f)))
                {
                    var cup = new MenuMeshKit();
                    Teacup(cup, Vector3.zero);
                    MeshPart(counter, "counter.teacup", "Teacup", SaveMesh("M7_Teacup", cup), art.Props, false, cupAt, Facing(40f));
                }

                // "Fresh today": a kraft-paper tag on twine, tied to the front tomato's stalk and lying against the basket's
                // player side (decoration, hidden with the Farm Life plank). Placement is written only when the part is first
                // created (or when the old floating tag is migrated), so a hand-tuned position survives a rebuild.
                float basketAngle = config.farmLifeAngle;
                var basketAt = Polar(basketAngle, config.basketRadius);
                var hangAt = new Vector3(0f, 0.072f, -0.092f);          // top edge of the tag, basket-local (-Z = towards the player)
                var hangTilt = Quaternion.Euler(8f, 0f, 0f);            // the bottom swings out a little
                var toTag = Quaternion.Inverse(hangTilt);
                Vector3 TagLocal(Vector3 basketLocal) => toTag * (basketLocal - hangAt);

                const float wide = 0.052f, narrow = 0.034f, chamfer = 0.014f, bodyHeight = 0.046f;
                var tagKit = new MenuMeshKit();
                tagKit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Burlap));
                tagKit.Panel(new Vector3(-wide, -chamfer - bodyHeight, 0f), new Vector3(-wide, -chamfer, 0f),
                    new Vector3(wide, -chamfer, 0f), new Vector3(wide, -chamfer - bodyHeight, 0f));
                tagKit.Panel(new Vector3(-wide, -chamfer, 0f), new Vector3(-narrow, 0f, 0f),
                    new Vector3(narrow, 0f, 0f), new Vector3(wide, -chamfer, 0f));
                // Twine: a V from the tag's top edge to a knot on the stalk of the front tomato.
                var knot = TagLocal(new Vector3(0f, 0.109f, -0.04f));
                tagKit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.BurlapDark));
                foreach (float side in new[] { -0.014f, 0.014f })
                    TwineSegment(tagKit, new Vector3(side, -0.002f, 0f), knot);
                tagKit.Ellipsoid(knot, new Vector3(0.006f, 0.005f, 0.006f), 4, 6);

                var tagBoard = MeshPart(counter, "counter.tag", "Fresh Tag", SaveMesh("M7_FreshTag", tagKit), art.Props, false,
                    basketAt + Facing(basketAngle) * hangAt, Facing(basketAngle) * hangTilt, keepPlacement: true);

                // The first builds had the text as a direct child of the counter: it is moved onto the tag once.
                bool textKnown = parts.TryGetValue("counter.tag.text", out var oldText) && oldText != null &&
                    oldText.transform.parent == tagBoard.transform;
                var tag = TextPart(tagBoard.transform, "counter.tag.text", "Fresh Tag Text");
                if (!textKnown)
                {
                    SetLocal(tag.transform, new Vector3(0f, -0.036f, -0.002f), Quaternion.identity);
                    StyleText(tag, art.ChalkFont, art.InkText, config.signInk, 0.2f, new Vector2(0.095f, 0.04f), true);
                }
                SetText(tag, "Fresh today");
                freshTag.Clear();
                freshTag.Add(tagBoard.gameObject);
                freshTag.Add(tag.gameObject);
            }

            // A thin twine cylinder between two points (kit-local coordinates).
            static void TwineSegment(MenuMeshKit kit, Vector3 from, Vector3 to)
            {
                var delta = to - from;
                kit.Cylinder(from, 0.0024f, 0.0024f, delta.magnitude, 4, Quaternion.FromToRotation(Vector3.up, delta.normalized),
                    capBottom: false, capTop: false);
            }

            readonly List<GameObject> freshTag = new();

            void BuildCounterGoods(MenuMeshKit kit)
            {
                // Tomato basket at the front-left end of the counter, within reach (the Farm Life plank stands in front of it).
                kit.At(Polar(config.farmLifeAngle, config.basketRadius), Facing(config.farmLifeAngle));
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Wicker)).Cylinder(Vector3.zero, 0.07f, 0.085f, 0.075f, 12, capTop: false);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Soil)).Cylinder(new Vector3(0f, 0.05f, 0f), 0.08f, 0.08f, 0.002f, 12);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Twine)).Cylinder(new Vector3(0f, 0.07f, 0f), 0.088f, 0.088f, 0.012f, 12);
                var ring = new[] { new Vector3(-0.04f, 0.082f, 0.01f), new Vector3(0.04f, 0.082f, 0.012f), new Vector3(0f, 0.082f, -0.04f),
                    new Vector3(-0.018f, 0.082f, 0.042f), new Vector3(0.026f, 0.082f, -0.018f), new Vector3(0f, 0.11f, 0.0f) };
                foreach (var tomato in ring) Tomato(kit, tomato, 0.95f);

                // A bundle of carrots tied with twine.
                kit.At(Polar(-24f, 0.93f), Facing(-24f));
                for (int i = 0; i < 5; i++)
                {
                    var stem = new Vector3(0.06f, 0.018f + (i % 2) * 0.012f, (i - 2) * 0.022f);
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Carrot)).Cylinder(stem, 0.017f, 0f, 0.15f, 6, Quaternion.Euler(0f, 0f, 90f));
                    for (int leaf = -1; leaf <= 1; leaf++)
                        kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Leaf)).Cylinder(stem, 0.006f, 0f, 0.07f, 4,
                            Quaternion.Euler(leaf * 14f, 0f, -90f + leaf * 10f));
                }
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Twine)).Cylinder(new Vector3(0.035f, 0.024f, 0f), 0.034f, 0.034f, 0.012f, 8,
                    Quaternion.Euler(0f, 0f, 90f));

                // Honey jar.
                kit.At(Polar(16f, 0.90f), Facing(16f));
                HoneyJar(kit, Vector3.zero, 0.045f, 0.085f);

                // Wildflowers in a small glass vase.
                kit.At(Polar(-4f, 0.97f), Facing(-4f));
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Glass)).Cylinder(Vector3.zero, 0.030f, 0.022f, 0.10f, 8);
                var blooms = new[] { MenuM7Art.Paint.FlowerPink, MenuM7Art.Paint.FlowerYellow, MenuM7Art.Paint.FlowerBlue,
                    MenuM7Art.Paint.White, MenuM7Art.Paint.FlowerPink };
                for (int i = 0; i < blooms.Length; i++)
                {
                    float spread = (i - 2) * 11f;
                    var tilt = Quaternion.Euler((i % 2 == 0 ? 6f : -6f), 0f, spread);
                    var stemBase = new Vector3(0f, 0.08f, 0f);
                    float length = 0.10f + (i % 3) * 0.02f;
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Stem)).Cylinder(stemBase, 0.003f, 0.003f, length, 4, tilt);
                    kit.Paint(MenuM7Art.Cell(blooms[i])).Ellipsoid(stemBase + tilt * Vector3.up * length, new Vector3(0.018f, 0.012f, 0.018f), 4, 6);
                }
            }

            static void Tomato(MenuMeshKit kit, Vector3 centre, float scale)
            {
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.TomatoRed)).Ellipsoid(centre, new Vector3(0.034f, 0.029f, 0.034f) * scale, 5, 8);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Leaf)).Cylinder(centre + Vector3.up * 0.026f * scale, 0.010f * scale, 0.003f, 0.010f, 5);
            }

            static void HoneyJar(MenuMeshKit kit, Vector3 bottom, float radius, float height)
            {
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Honey)).Cylinder(bottom, radius, radius, height, 10);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Label)).Cylinder(bottom + Vector3.up * height * 0.3f, radius * 1.02f, radius * 1.02f,
                    height * 0.35f, 10, capBottom: false, capTop: false);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.LidRed)).Cylinder(bottom + Vector3.up * height, radius * 1.08f, radius * 1.08f, height * 0.17f, 10);
            }

            internal static void Teacup(MenuMeshKit kit, Vector3 bottom)
            {
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Porcelain)).Cylinder(bottom, 0.055f, 0.068f, 0.008f, 14);
                kit.Cylinder(bottom + Vector3.up * 0.008f, 0.030f, 0.042f, 0.05f, 14, capTop: false);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.PorcelainBlue)).Cylinder(bottom + Vector3.up * 0.052f, 0.0425f, 0.0425f, 0.004f, 14,
                    capBottom: false, capTop: false);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Tea)).Cylinder(bottom + Vector3.up * 0.046f, 0.039f, 0.039f, 0.001f, 14);
                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Porcelain));
                kit.Box(bottom + new Vector3(0.050f, 0.033f, 0f), new Vector3(0.008f, 0.026f, 0.010f));
                kit.Box(bottom + new Vector3(0.044f, 0.046f, 0f), new Vector3(0.014f, 0.006f, 0.010f));
                kit.Box(bottom + new Vector3(0.044f, 0.020f, 0f), new Vector3(0.014f, 0.006f, 0.010f));
            }

            // ---------- Crates ----------

            float CrateRadius => config.crateArcRadius + 0.02f + config.crateSize.z * 0.5f;

            void BuildCrates(Transform crates)
            {
                // The fifth (carrot) crate of the first M7 pass is gone; Farm Life is now the basket plank.
                RemovePart("crates.farmlife");
                var boxes = new MenuMeshKit().Local(3f);
                var goods = new MenuMeshKit();
                var colliders = ColliderGroup(crates, "crates.colliders", "Free Roam Colliders");

                foreach (var spec in M7Buttons)
                {
                    if (spec.place != ButtonPlace.Crate) continue;
                    float angle = SlotAngle(spec.slot, config.crateSlotDegrees);
                    var at = Polar(angle, CrateRadius);
                    string id = "crate." + spec.command;
                    if (!Override(crates, id, config.cratePrefab, at, Facing(angle)))
                    {
                        boxes.At(at, Facing(angle));
                        CrateBox(boxes);
                    }
                    goods.At(at, Facing(angle));
                    CrateContents(goods, spec.goods);
                    BoxCollider(colliders, id + ".collider", at + Vector3.up * config.crateSize.y * 0.5f, config.crateSize, Facing(angle));
                }

                if (config.cratePrefab == null)
                    MeshPart(crates, "crates.boxes", "Crate Boxes", SaveMesh("M7_CrateBoxes", boxes), art.StandWood, false);
                else RemovePart("crates.boxes");
                MeshPart(crates, "crates.goods", "Crate Goods", SaveMesh("M7_CrateGoods", goods), art.Props, false);
            }

            void CrateBox(MenuMeshKit kit)
            {
                var size = config.crateSize;
                float w = size.x, h = size.y, d = size.z, t = 0.012f;
                kit.Box(new Vector3(0f, t * 0.5f, 0f), new Vector3(w, t, d));
                foreach (float y in new[] { h * 0.28f, h * 0.75f })
                {
                    float slat = h * 0.32f;
                    kit.Box(new Vector3(0f, y, -d * 0.5f + t * 0.5f), new Vector3(w, slat, t));
                    kit.Box(new Vector3(0f, y, d * 0.5f - t * 0.5f), new Vector3(w, slat, t));
                    kit.Box(new Vector3(-w * 0.5f + t * 0.5f, y, 0f), new Vector3(t, slat, d - 2f * t));
                    kit.Box(new Vector3(w * 0.5f - t * 0.5f, y, 0f), new Vector3(t, slat, d - 2f * t));
                }
                foreach (float x in new[] { -1f, 1f })
                    foreach (float z in new[] { -1f, 1f })
                        kit.Box(new Vector3(x * (w * 0.5f - 0.008f), h * 0.5f, z * (d * 0.5f - 0.008f)), new Vector3(0.016f, h, 0.016f));
            }

            static void CrateContents(MenuMeshKit kit, CrateGoods goods)
            {
                switch (goods)
                {
                    case CrateGoods.Tomatoes:
                        foreach (float x in new[] { -0.055f, 0f, 0.055f })
                            foreach (float z in new[] { -0.035f, 0.035f })
                                Tomato(kit, new Vector3(x, 0.085f, z), 0.95f);
                        Tomato(kit, new Vector3(0.02f, 0.112f, 0f), 0.9f);
                        break;
                    case CrateGoods.SeedBags:
                        for (int i = 0; i < 3; i++)
                        {
                            var bag = new Vector3((i - 1) * 0.06f, 0.075f, (i % 2 == 0 ? 0.015f : -0.01f));
                            kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Burlap)).Ellipsoid(bag, new Vector3(0.032f, 0.055f, 0.024f), 5, 8);
                            kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.BurlapDark)).Cylinder(bag + Vector3.up * 0.045f, 0.012f, 0.017f, 0.026f, 6);
                            kit.Paint(MenuM7Art.Cell(i == 1 ? MenuM7Art.Paint.FlowerYellow : MenuM7Art.Paint.SeedPrint))
                                .Box(bag + new Vector3(0f, -0.005f, -0.023f), new Vector3(0.036f, 0.032f, 0.003f));
                        }
                        break;
                    case CrateGoods.HoneyJars:
                        for (int i = 0; i < 3; i++) HoneyJar(kit, new Vector3((i - 1) * 0.06f, 0.012f, (i % 2 == 0 ? 0.012f : -0.012f)), 0.024f, 0.065f);
                        break;
                    case CrateGoods.Empty:
                        // Just a little straw: the empty crate is for the player.
                        kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Straw)).Ellipsoid(new Vector3(0f, 0.016f, 0f), new Vector3(0.085f, 0.006f, 0.062f), 3, 8);
                        for (int i = 0; i < 4; i++)
                            kit.Box(new Vector3(-0.04f + i * 0.026f, 0.024f, (i % 2 == 0 ? 0.02f : -0.015f)), new Vector3(0.05f, 0.003f, 0.003f),
                                Quaternion.Euler(0f, 25f + i * 37f, 0f));
                        break;
                    case CrateGoods.Carrots:
                        for (int i = 0; i < 5; i++)
                        {
                            var root = new Vector3(-0.07f + i * 0.035f, 0.03f, (i % 2 == 0 ? 0.02f : -0.02f));
                            // Tip down, shoulders at the crate rim.
                            kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Carrot)).Cylinder(root, 0f, 0.018f, 0.10f, 6);
                            for (int leaf = -1; leaf <= 1; leaf++)
                                kit.Paint(MenuM7Art.Cell(MenuM7Art.Paint.Leaf)).Cylinder(root + Vector3.up * 0.10f, 0.006f, 0f, 0.06f, 4,
                                    Quaternion.Euler(leaf * 12f, 0f, leaf * 14f));
                        }
                        break;
                }
            }

            // ---------- Posts and awning ----------

            float PostTop => boardPosition.y + config.signboardSize.y * 0.5f + PostCap;
            float PostOffset => config.signboardSize.x * 0.5f + 0.035f;

            Transform BuildPosts()
            {
                var node = Part(stand, "posts", "Sign Posts", out _);
                SetLocal(node, Vector3.zero, Quaternion.identity);
                var kit = new MenuMeshKit().Local(2.2f, new Vector2(0.4f, 0f));
                var colliders = ColliderGroup(node, "posts.colliders", "Free Roam Colliders");
                foreach (float side in new[] { -1f, 1f })
                {
                    var foot = boardPosition + boardRotation * new Vector3(side * PostOffset, 0f, 0f);
                    foot.y = 0f;
                    kit.Box(foot + Vector3.up * PostTop * 0.5f, new Vector3(0.07f, PostTop, 0.07f), boardRotation);
                    kit.Box(foot + Vector3.up * (PostTop + 0.01f), new Vector3(0.09f, 0.02f, 0.09f), boardRotation);
                    BoxCollider(colliders, side < 0f ? "posts.collider.left" : "posts.collider.right",
                        foot + Vector3.up * PostTop * 0.5f, new Vector3(0.07f, PostTop, 0.07f), boardRotation);
                }
                MeshPart(node, "posts.mesh", "Posts", SaveMesh("M7_SignPosts", kit), art.StandWood, true);
                return node;
            }

            Transform BuildAwning()
            {
                var node = Part(stand, "awning", "Awning", out _);
                SetLocal(node, Vector3.zero, Quaternion.identity);
                float backZ = boardPosition.z + 0.08f, backY = PostTop + 0.02f;
                float frontZ = 0.42f, frontY = PostTop - 0.16f;
                const float halfWidth = 0.95f, valance = 0.06f, scallop = 0.03f;
                const int panels = 10;

                var cloth = new MenuMeshKit().Stripes(1f / 0.24f);
                for (int i = 0; i < panels; i++)
                {
                    float x0 = Mathf.Lerp(-halfWidth, halfWidth, i / (float)panels);
                    float x1 = Mathf.Lerp(-halfWidth, halfWidth, (i + 1) / (float)panels);
                    cloth.Panel(new Vector3(x0, frontY, frontZ), new Vector3(x0, backY, backZ), new Vector3(x1, backY, backZ), new Vector3(x1, frontY, frontZ));
                    cloth.Panel(new Vector3(x0, frontY - valance, frontZ), new Vector3(x0, frontY, frontZ),
                        new Vector3(x1, frontY, frontZ), new Vector3(x1, frontY - valance, frontZ));
                    var a = new Vector3(x0, frontY - valance, frontZ);
                    var b = new Vector3((x0 + x1) * 0.5f, frontY - valance - scallop, frontZ);
                    var c = new Vector3(x1, frontY - valance, frontZ);
                    cloth.TriangleFace(a, b, c, Vector3.back);
                    cloth.TriangleFace(a, b, c, Vector3.forward);
                }
                MeshPart(node, "awning.cloth", "Cloth", SaveMesh("M7_AwningCloth", cloth), art.Awning, true);

                var braces = new MenuMeshKit().Local(3f);
                foreach (float side in new[] { -1f, 1f })
                {
                    var post = boardPosition + boardRotation * new Vector3(side * PostOffset, 0f, 0f);
                    var from = new Vector3(post.x, PostTop - 0.40f, post.z);
                    var to = new Vector3(post.x, frontY - 0.005f, frontZ + 0.03f);
                    var direction = to - from;
                    braces.Box((from + to) * 0.5f, new Vector3(0.025f, 0.025f, direction.magnitude), Quaternion.LookRotation(direction));
                }
                MeshPart(node, "awning.braces", "Braces", SaveMesh("M7_AwningBraces", braces), art.StandWood, false);
                return node;
            }


            // ---------- Pages ----------

            TextMeshPro TextPart(Transform parent, string id, string name)
            {
                var node = Part(parent, id, name, out _);
                var text = node.GetComponent<TextMeshPro>();
                if (text == null) text = Undo.AddComponent<TextMeshPro>(node.gameObject);
                return text;
            }

            static void StyleText(TMP_Text text, TMP_FontAsset font, Material material, Color color, float size, Vector2 box, bool autoSize)
            {
                Undo.RecordObject(text, M7Undo);
                Undo.RecordObject(text.rectTransform, M7Undo);
                if (font != null) text.font = font;
                if (material != null) text.fontSharedMaterial = material;
                text.color = color;
                text.fontSize = size;
                text.enableAutoSizing = autoSize;
                text.fontSizeMax = size;
                text.fontSizeMin = size * 0.55f;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.rectTransform.sizeDelta = box;
                if (text.TryGetComponent<MeshRenderer>(out var renderer))
                {
                    Undo.RecordObject(renderer, M7Undo);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }

            void ChalkText(TMP_Text text, string id, string name, Transform face, Vector3 position, float size, Vector2 box)
            {
                if (text == null) return;
                Adopt(text.gameObject, id, name, face, out bool firstTime);
                if (!firstTime) return;
                SetLocal(text.transform, position, Quaternion.identity);
                StyleText(text, art.ChalkFont, art.ChalkText, config.chalk, size, box, true);
            }

            void MigrateHome(SerializedObject references, Transform home, Transform face)
            {
                ChalkText(Ref<TMP_Text>(references, "title"), "home.title", "Title", face, HomeTitlePosition, 0.85f, new Vector2(0.58f, 0.11f));
                ChalkText(Ref<TMP_Text>(references, "subtitle"), "home.subtitle", "Subtitle", face, new Vector3(0f, 0.075f, 0f), 0.42f, new Vector2(0.58f, 0.06f));
                ChalkText(Ref<TMP_Text>(references, "projectLabel"), "home.project", "Project", face, new Vector3(0f, 0.012f, 0f), 0.32f, new Vector2(0.5f, 0.05f));
                var status = Ref<TMP_Text>(references, "startStatus");
                ChalkText(status, "home.status", "Start Status", face, HomeStatusPosition, 0.28f, new Vector2(0.6f, 0.05f));
                // Below the Revealed tribute line, above the bottom doodles.
                if (status != null && (status.transform.localPosition - LegacyStatusPosition).sqrMagnitude < 1e-6f)
                    SetLocal(status.transform, HomeStatusPosition, Quaternion.identity);

                MeshPart(face, "home.doodles", "Nursery Rhyme Doodles", SaveDoodles("M7_Doodles", HomeDoodles), art.DoodleMat, false,
                    new Vector3(0f, 0f, 0.001f));
                MoveLeftovers(home, face);
            }

            static Mesh SaveDoodles(string name, (MenuM7Art.Doodle doodle, Vector2 centre, float size)[] items) =>
                SaveDoodles(name, items.Select(item => (item.doodle, item.centre, new Vector2(item.size, item.size), new Rect(0f, 0f, 1f, 1f))).ToArray());

            /// <summary>Quads facing -Z; <c>part</c> selects a sub-rectangle of the doodle cell (0..1).</summary>
            static Mesh SaveDoodles(string name, (MenuM7Art.Doodle doodle, Vector2 centre, Vector2 size, Rect part)[] items)
            {
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                foreach (var (doodle, centre, size, part) in items)
                {
                    var cell = MenuM7Art.DoodleRect(doodle);
                    var rect = new Rect(cell.x + part.x * cell.width, cell.y + part.y * cell.height, part.width * cell.width, part.height * cell.height);
                    int i = vertices.Count;
                    float hx = size.x * 0.5f, hy = size.y * 0.5f;
                    vertices.Add(new Vector3(centre.x - hx, centre.y - hy, 0f));
                    vertices.Add(new Vector3(centre.x - hx, centre.y + hy, 0f));
                    vertices.Add(new Vector3(centre.x + hx, centre.y + hy, 0f));
                    vertices.Add(new Vector3(centre.x + hx, centre.y - hy, 0f));
                    uvs.Add(new Vector2(rect.xMin, rect.yMin));
                    uvs.Add(new Vector2(rect.xMin, rect.yMax));
                    uvs.Add(new Vector2(rect.xMax, rect.yMax));
                    uvs.Add(new Vector2(rect.xMax, rect.yMin));
                    // Faces -Z, towards the player.
                    triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.SetNormals(Enumerable.Repeat(Vector3.back, vertices.Count).ToList());
                mesh.RecalculateBounds();
                string path = $"{MenuM7Art.Root}/Meshes/{name}.asset";
                var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (stored == null)
                {
                    AssetDatabase.CreateAsset(mesh, path);
                    return mesh;
                }
                EditorUtility.CopySerialized(mesh, stored);
                UnityEngine.Object.DestroyImmediate(mesh);
                AssetDatabase.SaveAssetIfDirty(stored);
                return stored;
            }

            // Anything else authored directly on a page (from the chalkboard era) keeps its board-local position.
            void MoveLeftovers(Transform page, Transform face)
            {
                foreach (Transform child in page.Cast<Transform>().ToArray())
                {
                    if (child == face || child.GetComponent<MenuM7Part>() != null || child.GetComponent<MenuButton>() != null) continue;
                    Reparent(child, face);
                }
            }

            Dictionary<MenuButton.Command, MenuButton> MigrateButtons(SerializedObject references, Transform home,
                Transform crateSigns, Transform creditsFace)
            {
                var found = new Dictionary<MenuButton.Command, MenuButton>();
                foreach (var button in home.GetComponentsInChildren<MenuButton>(true))
                    if (!found.ContainsKey(button.ButtonCommand)) found.Add(button.ButtonCommand, button);
                found[MenuButton.Command.ToggleCreditsPause] = Ref<MenuButton>(references, "creditsPause");
                found[MenuButton.Command.Back] = Ref<MenuButton>(references, "creditsBack");

                var crateFace = SaveMesh("M7_CrateSign", SignMesh(config.crateSignSize, SignDepth, true));
                var crateGlow = SaveMesh("M7_CrateSignGlow", GlowMesh(config.crateSignSize, SignDepth));
                var plankFace = SaveMesh("M7_HangingPlank", SignMesh(PlankSize, PlankDepth, false));
                var plankGlow = SaveMesh("M7_HangingPlankGlow", GlowMesh(PlankSize, PlankDepth));

                foreach (var spec in M7Buttons)
                {
                    found.TryGetValue(spec.command, out var button);
                    string id = "button." + spec.command;
                    bool crate = spec.place == ButtonPlace.Crate;
                    bool basket = spec.place == ButtonPlace.Basket;
                    var parent = crate || basket ? crateSigns : creditsFace;
                    bool firstTime;
                    if (button == null && parts.TryGetValue(id, out var marked) && marked != null)
                        button = marked.GetComponent<MenuButton>();
                    if (button == null)
                    {
                        if (spec.command != MenuButton.Command.FarmLife)
                            throw new InvalidOperationException($"The menu has no {spec.command} button to migrate.");
                        button = CreateButton(parent, id, spec.label);
                        firstTime = true;
                    }
                    else Adopt(button.gameObject, id, spec.command + " Button", parent, out firstTime);
                    // The first M7 pass put Farm Life on a fifth crate; move it to the basket once.
                    if (basket && !firstTime && (button.transform.localPosition -
                        Polar(SlotAngle(0, config.crateSlotDegrees), config.crateArcRadius, config.crateSize.y + 0.03f)).sqrMagnitude < 1e-4f)
                        firstTime = true;

                    if (firstTime)
                    {
                        if (basket)
                            SetLocal(button.transform, Polar(config.farmLifeAngle, config.crateArcRadius, FarmLifeSignHeight),
                                Quaternion.Euler(config.crateSignTilt, config.farmLifeAngle, 0f));
                        else if (crate)
                        {
                            float angle = SlotAngle(spec.slot, config.crateSlotDegrees);
                            SetLocal(button.transform, Polar(angle, config.crateArcRadius, config.crateSize.y + 0.03f),
                                Quaternion.Euler(config.crateSignTilt, angle, 0f));
                        }
                        else
                            SetLocal(button.transform, new Vector3(spec.slot * 0.15f, -config.signboardSize.y * 0.5f - 0.065f, -0.008f),
                                Quaternion.identity);
                    }
                    if (basket)
                    {
                        var size = config.farmLifeSignSize;
                        DressButton(button, id, spec, size, SignDepth, SaveMesh("M7_FarmLifePlank", SignMesh(size, SignDepth, true)),
                            SaveMesh("M7_FarmLifePlankGlow", GlowMesh(size, SignDepth)), firstTime);
                        var label = new SerializedObject(button).FindProperty("label").objectReferenceValue as TMP_Text;
                        if (label != null && (firstTime || label.text != FarmLifeLabel))
                        {
                            // Big "Farm Life" with a small line under it.
                            StyleText(label, art.ChalkFont, art.InkText, config.signInk, 0.46f, new Vector2(size.x - 0.014f, size.y - 0.008f), true);
                            SetText(label, FarmLifeLabel);
                        }
                    }
                    else
                    {
                        var size = crate ? config.crateSignSize : PlankSize;
                        float depth = crate ? SignDepth : PlankDepth;
                        DressButton(button, id, spec, size, depth, crate ? crateFace : plankFace, crate ? crateGlow : plankGlow, firstTime);
                    }
                    found[spec.command] = button;
                }
                SetActive(found[MenuButton.Command.FarmLife].gameObject, false);
                return found;
            }

            MenuButton CreateButton(Transform parent, string id, string label)
            {
                var node = Part(parent, id, label.Replace(" ", "") + " Button", out _);
                node.gameObject.AddComponent<BoxCollider>();
                Undo.AddComponent<XRSimpleInteractable>(node.gameObject);
                Undo.AddComponent<XRPokeFilter>(node.gameObject);
                var button = Undo.AddComponent<MenuButton>(node.gameObject);
                var face = new GameObject("Face").transform;
                face.SetParent(node, false);
                Undo.RegisterCreatedObjectUndo(face.gameObject, M7Undo);
                var text = new GameObject("Label").AddComponent<TextMeshPro>();
                text.transform.SetParent(face, false);
                Undo.RegisterCreatedObjectUndo(text.gameObject, M7Undo);
                text.text = label;
                return button;
            }

            void DressButton(MenuButton button, string id, ButtonSpec spec, Vector2 size, float depth, Mesh faceMesh,
                Mesh glowMesh, bool firstTime)
            {
                var root = button.transform;
                var face = root.Find("Face");
                if (face == null)
                {
                    face = new GameObject("Face").transform;
                    face.SetParent(root, false);
                    Undo.RegisterCreatedObjectUndo(face.gameObject, M7Undo);
                }
                SetLocal(face, Vector3.zero, Quaternion.identity);
                var legacySurface = face.Find("Button Surface");
                if (legacySurface != null && IsPlainMesh(legacySurface)) Undo.DestroyObjectImmediate(legacySurface.gameObject);

                var sign = MeshPart(face, id + ".sign", "Sign", faceMesh, art.SignRest, false);
                var glow = MeshPart(face, id + ".glow", "Hover Glow", glowMesh, art.SignHighlight, false);
                SetActive(glow.gameObject, false);

                var label = new SerializedObject(button).FindProperty("label").objectReferenceValue as TMP_Text;
                if (label == null) label = face.GetComponentInChildren<TMP_Text>(true);
                if (label.transform.parent != face) Reparent(label.transform, face);
                SetLocal(label.transform, new Vector3(0f, 0f, -depth * 0.5f - 0.0015f), Quaternion.identity);
                if (firstTime)
                    StyleText(label, art.ChalkFont, art.InkText, config.signInk, 0.62f, new Vector2(size.x - 0.02f, size.y - 0.01f), true);

                var collider = root.GetComponent<BoxCollider>();
                Undo.RecordObject(collider, M7Undo);
                collider.center = Vector3.zero;
                collider.size = new Vector3(size.x, size.y, 0.03f);

                var interactable = root.GetComponent<XRSimpleInteractable>();
                Undo.RecordObject(interactable, M7Undo);
                interactable.colliders.RemoveAll(item => item == null);
                if (!interactable.colliders.Contains(collider)) interactable.colliders.Add(collider);
                var poke = root.GetComponent<XRPokeFilter>();
                if (poke == null) poke = Undo.AddComponent<XRPokeFilter>(root.gameObject);
                Undo.RecordObject(poke, M7Undo);
                poke.pokeInteractable = interactable;
                poke.pokeCollider = collider;
                // The sign faces local -Z, so a hand presses along +Z.
                poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.Z });

                Undo.RecordObject(button, M7Undo);
                button.Configure(spec.command, label, sign, art.SignRest, art.SignHover, art.SignPressed);
                button.ConfigureFeedback(glow.gameObject, config.signHoverOffset, config.signPressedOffset, pressSource, null);
                EditorUtility.SetDirty(button);
            }

            static MenuMeshKit SignMesh(Vector2 size, float depth, bool stake)
            {
                var kit = new MenuMeshKit().Local(3f, new Vector2(0.2f, 0.37f));
                kit.Box(Vector3.zero, new Vector3(size.x, size.y, depth));
                if (stake)
                    kit.Box(new Vector3(0f, -size.y * 0.5f - 0.05f, depth * 0.25f), new Vector3(0.022f, 0.10f, 0.012f));
                else
                    foreach (float side in new[] { -1f, 1f })
                        kit.Box(new Vector3(side * size.x * 0.375f, size.y * 0.5f + 0.0125f, 0f), new Vector3(0.008f, 0.03f, 0.008f));
                return kit;
            }

            // A warm rim just behind the sign, visible around its edges while hovered.
            static MenuMeshKit GlowMesh(Vector2 size, float depth)
            {
                var kit = new MenuMeshKit().Local(1f);
                kit.Box(new Vector3(0f, 0f, depth * 0.5f + 0.002f), new Vector3(size.x + 0.022f, size.y + 0.022f, 0.004f));
                return kit;
            }

            void MigrateSettings(Transform page, Transform face)
            {
                float innerHeight = config.signboardSize.y - 2f * config.signboardFrame;
                float innerWidth = config.signboardSize.x - 2f * config.signboardFrame;
                float top = innerHeight * 0.5f;
                var title = page.GetComponentsInChildren<TextMeshPro>(true).FirstOrDefault(text => text.name == "Title");
                ChalkText(title, "settings.title", "Title", face, new Vector3(0f, top - 0.045f, 0f), 0.50f, new Vector2(0.6f, 0.07f));

                var audio = page.GetComponentInChildren<MenuAudioSettings>(true);
                if (audio != null)
                {
                    var rect = (RectTransform)audio.transform;
                    Adopt(rect.gameObject, "settings.canvas", rect.name, face, out _);
                    // Same 1 mm UI unit and fonts as before, on a larger board.
                    float upper = top - 0.095f, lower = -top + 0.10f;
                    Undo.RecordObject(rect, M7Undo);
                    rect.SetLocalPositionAndRotation(new Vector3(0f, (upper + lower) * 0.5f, -0.002f), Quaternion.identity);
                    rect.localScale = Vector3.one / UiUnitsPerMetre;
                    rect.sizeDelta = new Vector2(innerWidth * 0.91f, upper - lower) * UiUnitsPerMetre;

                    // MenuAudioSettings owns Back (UGUI + UI Press); the dormant physical Back is removed.
                    foreach (var legacy in page.GetComponentsInChildren<MenuButton>(true))
                        if (legacy.ButtonCommand == MenuButton.Command.Back && legacy.GetComponentInParent<MenuAudioSettings>(true) == null)
                            Undo.DestroyObjectImmediate(legacy.gameObject);
                }
                else Debug.LogWarning("[Menu M7] Settings has no MenuAudioSettings; its legacy layout was kept on the signboard.", page);
                MoveLeftovers(page, face);
            }

            void MigrateCredits(SerializedObject references, Transform page, Transform face)
            {
                float innerHeight = config.signboardSize.y - 2f * config.signboardFrame;
                float innerWidth = config.signboardSize.x - 2f * config.signboardFrame;
                float top = innerHeight * 0.5f;
                var title = page.GetComponentsInChildren<TextMeshPro>(true).FirstOrDefault(text => text.name == "Title");
                ChalkText(title, "credits.title", "Title", face, new Vector3(0f, top - 0.045f, 0f), 0.50f, new Vector2(0.6f, 0.07f));

                var player = Ref<CreditsPlayer>(references, "creditsPlayer");
                if (player == null) return;
                var rect = (RectTransform)player.transform;
                Adopt(rect.gameObject, "credits.canvas", rect.name, face, out _);
                float upper = top - 0.095f, lower = -top + 0.02f;
                Undo.RecordObject(rect, M7Undo);
                rect.SetLocalPositionAndRotation(new Vector3(0f, (upper + lower) * 0.5f, -0.002f), Quaternion.identity);
                rect.localScale = Vector3.one / UiUnitsPerMetre;
                rect.sizeDelta = new Vector2(innerWidth * 0.90f, upper - lower) * UiUnitsPerMetre;
                var content = new SerializedObject(player).FindProperty("text").objectReferenceValue as TMP_Text;
                if (content != null)
                {
                    Undo.RecordObject(content.rectTransform, M7Undo);
                    content.rectTransform.sizeDelta = new Vector2(rect.sizeDelta.x - 16f, rect.sizeDelta.y);
                }
                MoveLeftovers(page, face);
            }

            // ---------- Revealed set dressing ----------

            // Everything is saved inactive (Initial); MenuRevealedProps switches it with the title mode.
            MenuRevealedProps BuildRevealedProps(SerializedObject references, Transform homeFace, Transform counter)
            {
                var props = stand.GetComponent<MenuRevealedProps>();
                var title = Ref<TMP_Text>(references, "title");
                var subtitle = Ref<TMP_Text>(references, "subtitle");
                // The Initial layout is the authored one, unless the scene was saved while previewing Revealed.
                var titleInitial = props != null && props.InitialTitle.IsSet && !props.ShowsInitialLayout ? props.InitialTitle : Capture(title);
                var subtitleInitial = props != null && props.InitialSubtitle.IsSet && !props.ShowsInitialLayout ? props.InitialSubtitle : Capture(subtitle);
                titleInitial.color = config.chalk;
                subtitleInitial.color = config.chalk;
                // Initial keeps the chalk look; remembered so Apply can switch back after a Revealed preview.
                titleInitial.font = subtitleInitial.font = art.ChalkFont;
                titleInitial.material = subtitleInitial.material = art.ChalkText;

                // Revealed: FarmSide on the row below the crossed-out title, larger, in the candy-sticker look
                // (Fredoka, pink gradient, white outline, magenta shadow); the tribute one row below that.
                // Without the Fredoka assets (menu "Build Fredoka Title Font" not run yet) it stays warm yellow chalk.
                var candyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MenuFredokaTitleTools.TitleFontPath);
                var candyMaterial = AssetDatabase.LoadAssetAtPath<Material>(MenuFredokaTitleTools.TitleMaterialPath);
                var tributeFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MenuFredokaTitleTools.SubtitleFontPath);
                var tributeMaterial = AssetDatabase.LoadAssetAtPath<Material>(MenuFredokaTitleTools.SubtitleMaterialPath);
                bool candy = candyFont != null && candyMaterial != null;
                bool tribute = tributeFont != null && tributeMaterial != null;
                if (!candy || !tribute)
                    Debug.LogWarning("[Menu M7] The Fredoka title assets are missing: run FarmSide/Tools/Build/Menu/Build Fredoka Title Font, then rebuild. " +
                        "Revealed keeps the chalk title until then.", config);

                float titleSize = titleInitial.size * config.revealedTitleScale;
                var titleFace = candy ? candyFont : art.ChalkFont;
                var tributeFace = tribute ? tributeFont : art.ChalkFont;
                // One row = half of each line's height, so the rows touch like consecutive lines of text (plus room for the outline).
                float titleDrop = candy ? RowPitch(art.ChalkFont, titleInitial.size, titleFace, titleSize) : RevealedTitleDrop;
                float tributeDrop = candy || tribute ? RowPitch(titleFace, titleSize, tributeFace, config.revealedSubtitleSize) : RevealedSubtitleDrop;
                Debug.Log($"[Menu M7] Revealed rows: FarmSide {titleDrop:F3} m below the crossed-out title (the old fixed drop was {RevealedTitleDrop:F3}), " +
                    $"tribute {tributeDrop:F3} m below FarmSide (old {RevealedSubtitleDrop:F3}).", config);

                var titleRevealed = new MenuRevealedProps.TextLayout
                {
                    position = titleInitial.position + Vector3.down * titleDrop,
                    size = titleSize,
                    color = candy ? Color.white : config.revealedTitleColor,
                    box = new Vector2(0.72f, titleInitial.box.y * config.revealedTitleScale),
                    font = titleFace,
                    material = candy ? candyMaterial : art.ChalkText,
                    gradient = candy,
                    gradientTop = config.revealedGradientTop,
                    gradientBottom = config.revealedGradientBottom,
                    candy = candy,
                };
                var subtitleRevealed = new MenuRevealedProps.TextLayout
                {
                    position = titleRevealed.position + Vector3.down * tributeDrop,
                    size = config.revealedSubtitleSize,
                    color = tribute ? Color.white : config.chalk,
                    box = new Vector2(0.60f, 0.05f),
                    font = tributeFace,
                    material = tribute ? tributeMaterial : art.ChalkText,
                };
                // Hand-tuned Revealed rows survive a rebuild: once this builder has written them (the font is set), they are kept.
                if (props != null && props.RevealedTitle.IsSet && props.RevealedTitle.font != null && props.RevealedTitle.candy == candy)
                {
                    titleRevealed = props.RevealedTitle;
                    subtitleRevealed = props.RevealedSubtitle;
                    Debug.Log("[Menu M7] Kept the existing Revealed title rows (edit MenuRevealedProps in the Inspector; clear its Revealed Title font to recompute).", config);
                }

                // The wiped-out "Sunshine Farm" stays in the original title row, pale, with a chalk slash through it.
                var erased = TextPart(homeFace, "home.title.erased", "Erased Title");
                SetLocal(erased.transform, titleInitial.position + new Vector3(0f, 0f, 0.0006f), Quaternion.identity);
                StyleText(erased, art.ChalkFont, art.ChalkText, config.erasedTitleColor, titleInitial.size, titleInitial.box, true);
                SetText(erased, config.initialTitle);
                float erasedWidth = Mathf.Clamp(TextWidth(art.ChalkFont, config.initialTitle, titleInitial.size) * 1.14f, 0.3f, titleInitial.box.x);
                var strike = MeshPart(homeFace, "home.revealed.strike", "Erased Title Slash",
                    SaveQuad("M7_ChalkStrikeQuad", new Vector2(erasedWidth, erasedWidth * 0.25f)), art.StrikeMat, false,
                    titleInitial.position + new Vector3(0f, 0f, 0.0003f), Quaternion.identity, keepPlacement: true);

                var smudgeAt = new Vector2(titleInitial.position.x, titleInitial.position.y);
                var chalk = MeshPart(homeFace, "home.revealed.chalk", "Revealed Chalk", SaveDoodles("M7_RevealedChalk", new[]
                {
                    (MenuM7Art.Doodle.Smudge, smudgeAt + new Vector2(0.005f, -0.005f), new Vector2(0.56f, 0.12f), new Rect(0f, 0.22f, 1f, 0.56f)),
                    (MenuM7Art.Doodle.Flower, new Vector2(0.415f, 0.09f), new Vector2(0.07f, 0.07f), new Rect(0f, 0f, 1f, 1f)),
                    (MenuM7Art.Doodle.Circle, new Vector2(0.30f, -0.205f), new Vector2(0.21f, 0.20f), new Rect(0f, 0f, 1f, 1f)),
                }), art.DoodleMat, false, new Vector3(0f, 0f, 0.0008f));

                // Two or three slowly twinkling stars around FarmSide (Revealed only; hand-tuned ones are kept).
                var stars = new List<GameObject>();
                var starQuad = SaveQuad("M7_TitleStarQuad", Vector2.one);
                var starSpots = new[]
                {
                    (offset: new Vector2(0.335f, 0.035f), size: 0.055f, phase: 0.0f, period: 2.8f),
                    (offset: new Vector2(-0.340f, -0.020f), size: 0.040f, phase: 1.1f, period: 3.3f),
                    (offset: new Vector2(0.290f, -0.050f), size: 0.030f, phase: 2.0f, period: 2.4f),
                };
                for (int i = 0; i < starSpots.Length; i++)
                {
                    var spot = starSpots[i];
                    string starId = $"home.revealed.star.{i}";
                    bool known = parts.TryGetValue(starId, out var oldStar) && oldStar != null;
                    var star = MeshPart(homeFace, starId, $"Title Star {i + 1}", starQuad, art.StarMat, false,
                        titleRevealed.position + new Vector3(spot.offset.x, spot.offset.y, -0.001f), Quaternion.identity, keepPlacement: true);
                    if (!known)
                    {
                        Undo.RecordObject(star.transform, M7Undo);
                        star.transform.localScale = Vector3.one * spot.size;
                    }
                    var sparkle = star.GetComponent<MenuTitleSparkle>();
                    if (sparkle == null)
                    {
                        sparkle = Undo.AddComponent<MenuTitleSparkle>(star.gameObject);
                        Undo.RecordObject(sparkle, M7Undo);
                        sparkle.phase = spot.phase;
                        sparkle.period = spot.period;
                    }
                    stars.Add(star.gameObject);
                }

                // The second teacup: there is always a cup waiting for someone.
                var cupAt = Polar(49f, 0.88f);
                GameObject cup;
                if (Override(counter, "counter.teacup2", config.teacupPrefab, cupAt, Facing(49f)))
                    cup = parts["counter.teacup2.prefab"].gameObject;
                else
                {
                    var kit = new MenuMeshKit();
                    Teacup(kit, Vector3.zero);
                    cup = MeshPart(counter, "counter.teacup2", "Second Teacup", SaveMesh("M7_Teacup", kit), art.Props, false, cupAt, Facing(49f)).gameObject;
                }

                var revealedOnly = new[] { erased.gameObject, chalk.gameObject, strike.gameObject, cup }.Concat(stars).ToArray();
                foreach (var item in revealedOnly) SetActive(item, false);
                if (props == null) props = Undo.AddComponent<MenuRevealedProps>(stand.gameObject);
                Undo.RecordObject(props, M7Undo);
                props.Configure(config, revealedOnly, Array.Empty<GameObject>(), erased);
                props.ConfigureTitles(title, subtitle, titleInitial, titleRevealed, subtitleInitial, subtitleRevealed);
                // Save the scene in its Initial layout.
                foreach (var text in new[] { title, subtitle })
                    if (text != null)
                    {
                        Undo.RecordObject(text, M7Undo);
                        Undo.RecordObject(text.rectTransform, M7Undo);
                    }
                props.Apply(MenuTitleMode.Initial);
                foreach (var item in revealedOnly) SetActive(item, false);
                return props;

                static MenuRevealedProps.TextLayout Capture(TMP_Text text) => text == null ? default : new MenuRevealedProps.TextLayout
                {
                    position = text.rectTransform.localPosition,
                    size = text.enableAutoSizing ? text.fontSizeMax : text.fontSize,
                    color = text.color,
                    box = text.rectTransform.sizeDelta,
                };
            }

            // Height of one line of the font at this size (TextMeshPro: 0.1 world units per point at scale 1).
            static float LineHeight(TMP_FontAsset font, float size) =>
                font == null || font.faceInfo.pointSize <= 0 ? 0f : (font.faceInfo.ascentLine - font.faceInfo.descentLine) * size / font.faceInfo.pointSize * font.faceInfo.scale * 0.1f;

            static float RowPitch(TMP_FontAsset upper, float upperSize, TMP_FontAsset lower, float lowerSize) =>
                0.5f * (LineHeight(upper, upperSize) + LineHeight(lower, lowerSize)) + 0.008f;

            static float TextWidth(TMP_FontAsset font, string text, float size)
            {
                if (font == null || font.faceInfo.pointSize <= 0) return 0.4f;
                float scale = size / font.faceInfo.pointSize * font.faceInfo.scale * 0.1f, width = 0f;
                foreach (char c in text)
                    if (font.characterLookupTable.TryGetValue(c, out var character) && character.glyph != null)
                        width += character.glyph.metrics.horizontalAdvance * character.glyph.scale * scale;
                return width;
            }

            // One camera-facing (-Z) quad centred on the origin, stored as an asset.
            static Mesh SaveQuad(string name, Vector2 size)
            {
                var mesh = new Mesh();
                float hx = size.x * 0.5f, hy = size.y * 0.5f;
                mesh.SetVertices(new List<Vector3> { new(-hx, -hy, 0f), new(-hx, hy, 0f), new(hx, hy, 0f), new(hx, -hy, 0f) });
                mesh.SetUVs(0, new List<Vector2> { new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f) });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
                mesh.RecalculateBounds();
                return StoreMesh(name, mesh);
            }

            void ConfigureKuriNightFill(MenuKuriPresenter kuri)
            {
                var look = kuri.GetComponent<MenuKuriLook>();
                var atmosphere = root.GetComponentInChildren<MenuAtmosphere>(true);
                if (look == null || atmosphere == null) return;
                Undo.RecordObject(look, M7Undo);
                look.ConfigureNightFill(atmosphere, config.kuriNightFill);
            }

            // ---------- Kuri and audio ----------

            void MigrateKuri(MenuKuriPresenter kuri)
            {
                var body = kuri.transform;
                if ((body.localPosition - LegacyKuriPosition).sqrMagnitude < 0.0001f)
                {
                    var position = config.standKuriPosition;
                    var toPlayer = Vector3.ProjectOnPlane(-position, Vector3.up);
                    SetLocal(body, position, (toPlayer.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity) *
                        Quaternion.Euler(0f, config.kuriYawOffset, 0f), body.localScale);
                }

                foreach (var anchor in body.GetComponentsInChildren<NpcSubtitleAnchor>(true))
                {
                    if (!Mathf.Approximately(anchor.height, LegacySubtitleHeight)) continue;
                    Undo.RecordObject(anchor, M7Undo);
                    anchor.height = config.subtitleHeight;
                    Undo.RecordObject(anchor.transform, M7Undo);
                    anchor.transform.localPosition = Vector3.up * config.subtitleHeight;
                }

                if (!body.TryGetComponent<MenuKuriLook>(out var look)) look = Undo.AddComponent<MenuKuriLook>(body.gameObject);
                Undo.RecordObject(look, M7Undo);
                look.Configure(true, true);
            }

            AudioSource BuildPressAudio()
            {
                var node = Part(stand, "stand.sounds", "Button Sounds", out _);
                SetLocal(node, new Vector3(0f, design.counter + 0.12f, config.crateArcRadius + 0.05f), Quaternion.identity);
                var source = node.GetComponent<AudioSource>();
                if (source == null) source = Undo.AddComponent<AudioSource>(node.gameObject);
                Undo.RecordObject(source, M7Undo);
                source.playOnAwake = false;
                source.loop = false;
                source.clip = art.WoodKnock;
                source.spatialBlend = 0.5f;
                source.dopplerLevel = 0f;
                source.minDistance = 0.5f;
                source.maxDistance = 6f;
                source.volume = 0.9f;
                var sfx = config.houseMixer != null ? config.houseMixer.FindMatchingGroups("SFX").FirstOrDefault() : null;
                if (sfx != null) source.outputAudioMixerGroup = sfx;
                else Debug.LogWarning("[Menu M7] HouseMixer/SFX is missing. Button knocks play unrouted.", node);
                return source;
            }
        }
    }
}
