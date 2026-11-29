using System;
using System.IO;
using System.Linq;
using DeskSide.Avatar;
using DeskSide.Voice;
using KuriSubtitle;
using TMPro;
using UniVRM10;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Menu
{
    static partial class MenuSceneBuilder
    {
        const string ScenePath = "Assets/Shicheng/Scenes/Shicheng_Menu.unity";
        const string MenuFolder = "Assets/Shicheng/Menu";
        const string ConfigPath = MenuFolder + "/MenuConfig.asset";
        const string MaterialsFolder = MenuFolder + "/Materials";
        const string GeneratedAssets = MenuFolder + "/Generated";
        const string AnimationFolder = "Assets/Shicheng/Animations/";
        const string RootName = "Menu_root";
        const string LegacyRootName = "Menu_Generated";
        const string ModelPath = "Assets/Shicheng/Characters/NPC_Farm.vrm";
        const string UndoName = "Build Menu Scene";

        [MenuItem("FarmSide/Tools/Build/Menu Scene", true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("FarmSide/Tools/Build/Menu Scene", false, 1020)]
        static void Build()
        {
            var previousActive = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedByBuilder = !scene.IsValid() || !scene.isLoaded;
            GameObject generated = null;
            MenuConfig config = null;
            bool saveSucceeded = false;
            bool keepSceneOpen = false;
            int undoGroup = -1;

            try
            {
                if (openedByBuilder)
                {
                    var existingScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
                    if (existingScene == null) RequireUnusedPath(ScenePath);
                    scene = existingScene != null
                        ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive)
                        : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                }

                var menuRoots = scene.GetRootGameObjects().Where(root => root.name == RootName ||
                    root.name == LegacyRootName || root.GetComponentInChildren<MenuController>(true) != null).ToArray();
                if (menuRoots.Length > 1 || (menuRoots.Length == 1 && (menuRoots[0].GetComponent<MenuController>() == null ||
                    menuRoots[0].GetComponentsInChildren<MenuController>(true).Length != 1)))
                    throw new InvalidOperationException("Resolve the ambiguous menu roots before running Build Menu Scene.");
                if (menuRoots.Length == 1)
                {
                    MigrateMenuRoot(scene, menuRoots[0]);
                    keepSceneOpen = true;
                    return;
                }
                if (scene.isDirty)
                    throw new InvalidOperationException("Save Shicheng_Menu before generating a new menu hierarchy.");

                config = AssetDatabase.LoadAssetAtPath<MenuConfig>(ConfigPath);
                if (config == null)
                {
                    RequireUnusedPath(ConfigPath);
                    config = CreateDefaultConfig();
                }
                Validate(config);
                if (!AssetDatabase.Contains(config)) AssetDatabase.CreateAsset(config, ConfigPath);
                EnsureM3Assets(config);

                var lit = RequireShader("Universal Render Pipeline/Lit");
                var unlit = RequireShader("Universal Render Pipeline/Unlit");
                var grass = MaterialAsset("Menu_Grass", lit, config.grass);
                var wood = MaterialAsset("Menu_Wood", lit, config.wood);
                var slate = MaterialAsset("Menu_Slate", unlit, config.slate);
                var rest = MaterialAsset("Menu_Button", unlit, config.buttonRest);
                var hover = MaterialAsset("Menu_Button_Hover", unlit, config.buttonHover);
                var pressed = MaterialAsset("Menu_Button_Pressed", unlit, config.buttonPressed);

                // Give a new additive scene an asset path before making it active in Edit Mode.
                if (openedByBuilder && string.IsNullOrEmpty(scene.path))
                {
                    if (!EditorSceneManager.SaveScene(scene, ScenePath))
                        throw new InvalidOperationException($"Could not create the menu scene asset at {ScenePath}.");
                    EditorSceneManager.CloseScene(scene, true);
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                }

                if (SceneManager.GetActiveScene() != scene && !SceneManager.SetActiveScene(scene))
                    throw new InvalidOperationException($"Could not activate {scene.path} for generation. Loaded: {scene.isLoaded}.");

                generated = new GameObject(RootName);
                var environment = Child(generated.transform, "Environment");
                BuildCourtyard(environment, config, grass, wood);
                var localSky = environment.gameObject.AddComponent<MenuLocalSky>();
                localSky.Configure(config);
                var kuri = BuildKuri(generated.transform, config);
                var board = BuildBoard(generated.transform, config, wood, slate);
                BuildPages(generated, board, config, kuri, rest, hover, pressed);
                generated.AddComponent<MenuRig>().Configure(kuri, localSky);
                BuildEyeTransition(generated, config);

                var previousSky = RenderSettings.skybox;
                var previousSun = RenderSettings.sun;
                var previousAmbient = RenderSettings.ambientMode;
                var previousAmbientColor = RenderSettings.ambientLight;

                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(UndoName);
                Undo.RegisterCreatedObjectUndo(generated, UndoName);
                try
                {
                    RenderSettings.skybox = config.skybox;
                    RenderSettings.sun = null;
                    RenderSettings.ambientMode = AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(0.67f, 0.65f, 0.60f);
                    if (!EditorSceneManager.SaveScene(scene, ScenePath))
                        throw new InvalidOperationException($"Unity could not save {ScenePath}.");
                    saveSucceeded = true;
                }
                finally
                {
                    if (!saveSucceeded)
                    {
                        Undo.RevertAllDownToGroup(undoGroup);
                        undoGroup = -1;
                        RenderSettings.skybox = previousSky;
                        RenderSettings.sun = previousSun;
                        RenderSettings.ambientMode = previousAmbient;
                        RenderSettings.ambientLight = previousAmbientColor;
                    }
                }

                Undo.CollapseUndoOperations(undoGroup);
                Debug.Log($"[Menu] Saved {ScenePath}. Use FarmSide/Open Menu Scenes to test with Main.");
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath));
            }
            catch (Exception error)
            {
                Debug.LogError($"[Menu] Build Menu Scene failed. {error}");
            }
            finally
            {
                if (!saveSucceeded)
                {
                    if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
                    if (generated != null) UnityEngine.Object.DestroyImmediate(generated);
                    if (config != null && !AssetDatabase.Contains(config)) UnityEngine.Object.DestroyImmediate(config);
                }
                if (previousActive.IsValid() && previousActive.isLoaded && SceneManager.GetActiveScene() != previousActive)
                    SceneManager.SetActiveScene(previousActive);
                if (openedByBuilder && !keepSceneOpen && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void MigrateMenuRoot(Scene scene, GameObject root)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            try
            {
                bool changed = false;
                if (root.name != RootName)
                {
                    Undo.RecordObject(root, UndoName);
                    root.name = RootName;
                    changed = true;
                }
                var adapter = root.GetComponentInChildren<MenuLocalSky>(true);
                if (adapter != null) changed |= RemoveLegacySkyObjects(adapter);
                if (changed) EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject = root;
                Debug.Log(changed ? "[Menu] Menu_root migrated in place. Save Shicheng_Menu to keep the changes."
                    : "[Menu] Menu_root already exists. Its authored hierarchy was preserved.", root);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static bool RemoveLegacySkyObjects(MenuLocalSky adapter)
        {
            var references = new SerializedObject(adapter);
            var legacy = new[] { ("curves", "Shared Sky Profile (Inactive)"), ("sun", "Sun"),
                ("moon", "Moon"), ("moonDisc", "Moon Disc") };
            var remove = new System.Collections.Generic.List<GameObject>(legacy.Length);
            foreach (var (field, expectedName) in legacy)
            {
                var property = references.FindProperty(field);
                if (property?.objectReferenceValue is not Component item) continue;
                bool hasCustomComponent = item.GetComponents<Component>().Any(component => component != item &&
                    component != item.transform && !(field == "moonDisc" && component is MeshFilter));
                if (item.transform.parent != adapter.transform || item.name != expectedName || item.transform.childCount != 0 || hasCustomComponent)
                {
                    Debug.LogWarning($"[Menu] Kept customized legacy sky object '{item.name}'. Review it before removing the duplicate.", item);
                    continue;
                }
                property.objectReferenceValue = null;
                remove.Add(item.gameObject);
            }
            if (remove.Count == 0) return false;
            references.ApplyModifiedProperties();
            foreach (var item in remove) Undo.DestroyObjectImmediate(item);
            return true;
        }

        static MenuConfig CreateDefaultConfig()
        {
            var config = ScriptableObject.CreateInstance<MenuConfig>();
            config.kuriModel = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            config.kuriAnimator = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/Shicheng/Animations/NPC_Locomotion.controller");
            config.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Shared/Art/Sky/Sky_Procedural.mat");
            config.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            return config;
        }

        static void Validate(MenuConfig config)
        {
            if (config.skybox == null || config.font == null)
                throw new InvalidOperationException("MenuConfig needs a Skybox material and a TextMesh Pro font.");

            var model = config.kuriModel;
            var vrm = model != null ? model.GetComponentInChildren<Vrm10Instance>(true) : null;
            if (vrm == null || vrm.Vrm == null || vrm.Vrm.Expression == null)
                throw new InvalidOperationException($"MenuConfig needs an imported VRM 1.0 model. The default is {ModelPath}.");
            if (vrm.Vrm.Expression.Happy == null || vrm.Vrm.Expression.Sad == null)
                Debug.LogWarning("[Menu] The model is missing Happy or Sad. Affected reactions use neutral while the presenter event still fires.", config);
            if (vrm.Vrm.Expression.Blink == null)
                Debug.LogWarning("[Menu] The model is missing the Blink expression. Automatic blinking is unavailable.", config);
            if (config.kuriAnimator == null)
                Debug.LogWarning("[Menu] No Kuri Idle controller assigned. The model will use its imported controller or pose.", config);

            if (config.frameWidth < 0.015f || config.buttonSize.x <= 0.04f || config.buttonSize.y <= 0f ||
                config.buttonGap < 0f || config.groundSize.x <= 0f || config.groundSize.y <= 0f ||
                config.boardDepth < 0.01f || config.frameDepth < 0.01f || config.buttonDepth < 0.01f ||
                config.groundDepth < 0.01f ||
                config.kuriScale <= 0f || config.boardSize.x <= config.frameWidth * 2f + config.buttonSize.x ||
                config.boardSize.y < config.frameWidth * 2f + 0.17f + 4f * config.buttonSize.y + 3f * config.buttonGap)
                throw new InvalidOperationException("MenuConfig layout needs positive sizes and enough board space for the frame, title and four buttons.");
        }

        static MenuKuriPresenter BuildKuri(Transform root, MenuConfig config)
        {
            var stand = Child(root, "Kuri");
            stand.localPosition = config.kuriPosition;
            var direction = Vector3.ProjectOnPlane(-stand.localPosition, Vector3.up);
            if (direction.sqrMagnitude > 0.0001f)
                stand.localRotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, config.kuriYawOffset, 0f);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(config.kuriModel, stand);
            model.name = "Farm Outfit (VRM)";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale *= config.kuriScale;

            var vrm = model.GetComponentInChildren<Vrm10Instance>(true);
            vrm.UpdateType = Vrm10Instance.UpdateTypes.LateUpdate;
            var animator = model.GetComponentInChildren<Animator>(true);
            AnimationClip shift = null;
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                Debug.LogWarning("[Menu] The Kuri VRM has no humanoid Animator. Idle and head IK are unavailable.", model);
            else
            {
                var standing = config.standingIdle != null ? config.standingIdle : ImportMenuIdle("X Bot@Stranding Idle.fbx", true);
                if (!UsableIdle(standing, true))
                    standing = FindClip(AnimationFolder + "X Bot@Idle.fbx");
                if (UsableIdle(standing, true))
                {
                    shift = config.weightShiftIdle != null ? config.weightShiftIdle : ImportMenuIdle("X Bot@Weight Shift Idle.fbx", false);
                    if (!UsableIdle(shift, false))
                    {
                        Debug.LogWarning("[Menu] Weight Shift has no compatible Humanoid clip. Standing Idle will continue.", model);
                        shift = null;
                    }
                    var idleController = BuildIdleController(standing, shift);
                    EnsureWaveState(idleController);   // S6: M01 / M04 / M14 right-hand wave
                    animator.runtimeAnimatorController = idleController;
                }
                else if (config.kuriAnimator != null)
                    animator.runtimeAnimatorController = config.kuriAnimator;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            var gaze = stand.gameObject.AddComponent<NPCGaze>();
            gaze.animator = animator;
            gaze.onlyWhenStanding = false;
            var face = stand.gameObject.AddComponent<ExpressionController>();
            BlinkController blink = null;
            if (vrm.Vrm.Expression.Blink != null)
            {
                blink = stand.gameObject.AddComponent<BlinkController>();
                var serializedBlink = new SerializedObject(blink);
                serializedBlink.FindProperty("expressionController").objectReferenceValue = face;
                serializedBlink.ApplyModifiedPropertiesWithoutUndo();
            }
            var presenter = stand.gameObject.AddComponent<MenuKuriPresenter>();
            var aimPoint = Child(stand, "Gaze Target");
            var linePlayer = BuildDialogue(stand, config, animator, face);
            presenter.Configure(config, vrm, face, blink, gaze, aimPoint, linePlayer, animator, shift);
            return presenter;
        }

        static bool UsableIdle(AnimationClip clip, bool loop) =>
            clip != null && clip.humanMotion && clip.length > 0.1f && clip.isLooping == loop;

        static AnimationClip FindClip(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>().FirstOrDefault(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal));

        static void EnsureGeneratedAssets()
        {
            if (!AssetDatabase.IsValidFolder(GeneratedAssets)) AssetDatabase.CreateFolder(MenuFolder, "Generated");
        }

        static AnimationClip ImportMenuIdle(string fileName, bool loop)
        {
            string source = AnimationFolder + fileName;
            if (AssetImporter.GetAtPath(source) is not ModelImporter)
            {
                Debug.LogWarning($"[Menu] Missing animation source at {source}.");
                return null;
            }

            EnsureGeneratedAssets();
            string path = $"{GeneratedAssets}/{fileName}";
            try
            {
                if (AssetImporter.GetAtPath(path) is not ModelImporter)
                {
                    RequireUnusedPath(path);
                    if (!AssetDatabase.CopyAsset(source, path))
                        throw new InvalidOperationException($"Could not copy {source}.");
                }

                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var existing = importer.clipAnimations;
                if (importer.animationType != ModelImporterAnimationType.Human || existing.Length == 0 ||
                    existing.Any(clip => clip.loopTime != loop))
                {
                    var template = (ModelImporter)AssetImporter.GetAtPath(AnimationFolder + "X Bot@Idle.fbx");
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    if (template != null) importer.humanDescription = template.humanDescription;
                    var clips = importer.defaultClipAnimations;
                    foreach (var clip in clips)
                    {
                        clip.loopTime = loop;
                        clip.loopPose = loop;
                        clip.lockRootRotation = true;
                        clip.lockRootHeightY = true;
                        clip.lockRootPositionXZ = true;
                    }
                    importer.clipAnimations = clips;
                    importer.SaveAndReimport();
                }

                var result = FindClip(path);
                if (UsableIdle(result, loop))
                    Debug.Log($"[Menu] {result.name}: Humanoid, {result.length:F2} seconds, loop {result.isLooping}.", result);
                else
                    Debug.LogWarning($"[Menu] {path} did not import as a usable Humanoid idle.");
                return result;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[Menu] Could not prepare {fileName}. {error.Message}");
                return null;
            }
        }

        static AnimatorController BuildIdleController(AnimationClip standing, AnimationClip shift)
        {
            EnsureGeneratedAssets();
            string path = GeneratedAssets + "/MenuKuriIdle.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                RequireUnusedPath(path);
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            var machine = layers[0].stateMachine;
            machine.defaultState = SetMotion("Standing", standing);
            SetMotion("Weight Shift", shift != null ? shift : standing);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;

            AnimatorState SetMotion(string name, AnimationClip clip)
            {
                var state = machine.states.FirstOrDefault(entry => entry.state.name == name).state;
                if (state == null) state = machine.AddState(name);
                state.motion = clip;
                EditorUtility.SetDirty(state);
                return state;
            }
        }

        static NpcLinePlayer BuildDialogue(Transform stand, MenuConfig config, Animator animator,
            ExpressionController face)
        {
            var style = AssetDatabase.LoadAssetAtPath<SubtitleStyle>("Assets/Shicheng/KuriSubtitle/Styles/Style_En.asset");
            if (style == null) Debug.LogWarning("[Menu] Missing Kuri Subtitle Style_En. Using the subtitle player's defaults.", stand);
            var fonts = GetSubtitleFonts(config.font);

            var player = stand.gameObject.AddComponent<NpcLinePlayer>();
            player.subtitles = BuildKuriSubtitle(stand, "SubtitleCanvas", config, style, fonts);
            player.subtitlesAlt = BuildKuriSubtitle(stand, "SubtitleCanvasB", config, style, fonts);
            player.testText = config.initialWelcome?.text ?? "";
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var voice = Child(head != null ? head : stand, "Menu Voice");
            player.speech = voice.gameObject.AddComponent<SpeechPlayer>();
            player.speech.Source.playOnAwake = false;
            player.speech.Source.spatialBlend = 1f;

            var lines = new[] { config.initialWelcome, config.revealedWelcome }
                .Concat(config.endingAWelcome)
                .Concat(config.ScriptedLines())
                .Concat(new[] { config.initial.start, config.initial.settings, config.initial.credits, config.initial.quit,
                    config.revealed.start, config.revealed.settings, config.revealed.credits, config.revealed.quit,
                    config.initial.farmLife, config.revealed.farmLife }
                    .Select(performance => performance?.line));
            // P2: a generated voice file under StoryAudio/<menu id> also counts (the line's own clip is empty until Assign Menu Voices)
            if (lines.Any(line => line != null && line.voice != null) || MenuAudioTools.AnyMenuVoiceFile())
            {
                var profile = AssetDatabase.LoadAssetAtPath<uLipSync.Profile>(
                    "Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample-Female.asset");
                if (profile != null)
                {
                    var lip = voice.gameObject.AddComponent<uLipSync.uLipSync>();
                    lip.profile = profile;
                    var driver = new SerializedObject(voice.gameObject.AddComponent<LipSyncDriver>());
                    driver.FindProperty("expressionController").objectReferenceValue = face;
                    driver.FindProperty("speechPlayer").objectReferenceValue = player.speech;
                    driver.FindProperty("lipSync").objectReferenceValue = lip;
                    driver.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                    Debug.LogWarning("[Menu] The NPC lip-sync profile is missing. Voice and subtitles will still play.", voice);
            }
            return player;
        }

        static SubtitleFontSet GetSubtitleFonts(TMP_FontAsset font)
        {
            EnsureGeneratedAssets();
            string path = GeneratedAssets + "/MenuSubtitleFonts.asset";
            var fonts = AssetDatabase.LoadAssetAtPath<SubtitleFontSet>(path);
            if (fonts == null)
            {
                RequireUnusedPath(path);
                fonts = ScriptableObject.CreateInstance<SubtitleFontSet>();
                AssetDatabase.CreateAsset(fonts, path);
            }
            fonts.latinFont = fonts.cjkFont = font;
            EditorUtility.SetDirty(fonts);
            AssetDatabase.SaveAssetIfDirty(fonts);
            return fonts;
        }

        static Transform BuildBoard(Transform root, MenuConfig config, Material wood, Material slate)
        {
            var board = Child(root, "Chalkboard");
            board.localPosition = config.boardPosition;
            float w = config.boardSize.x;
            float h = config.boardSize.y;
            float frame = config.frameWidth;
            float frameDepth = config.frameDepth;
            float edgeX = (w - frame) * 0.5f;
            float edgeY = (h - frame) * 0.5f;
            Box(board, "Slate", Vector3.zero, new Vector3(w - frame, h - frame, config.boardDepth), slate);
            Box(board, "Top Rail", new Vector3(0f, edgeY, 0f), new Vector3(w, frame, frameDepth), wood);
            Box(board, "Bottom Rail", new Vector3(0f, -edgeY, 0f), new Vector3(w, frame, frameDepth), wood);
            Box(board, "Left Rail", new Vector3(-edgeX, 0f, 0f), new Vector3(frame, h - frame * 2f, frameDepth), wood);
            Box(board, "Right Rail", new Vector3(edgeX, 0f, 0f), new Vector3(frame, h - frame * 2f, frameDepth), wood);

            float legHeight = Mathf.Max(0.1f, config.boardPosition.y - h * 0.5f + frame);
            float legY = legHeight * 0.5f - config.boardPosition.y;
            var legSize = new Vector3(frame * 1.3f, legHeight, frameDepth);
            Box(board, "Left Leg", new Vector3(-w * 0.36f, legY, 0.01f), legSize, wood);
            Box(board, "Right Leg", new Vector3(w * 0.36f, legY, 0.01f), legSize, wood);
            return board;
        }

        static void BuildPages(GameObject root, Transform board, MenuConfig config, MenuKuriPresenter kuri,
            Material rest, Material hover, Material pressed)
        {
            var pages = Child(board, "Pages");
            var home = Child(pages, "Home");
            float innerWidth = config.boardSize.x - 2f * config.frameWidth;
            float top = config.boardSize.y * 0.5f - config.frameWidth;
            float bottomButtonY = -top + config.buttonSize.y * 0.5f + 0.006f;
            float row = config.buttonSize.y + config.buttonGap;
            float textZ = -config.boardDepth * 0.5f - 0.003f;

            var title = Text(home, "Title", config, "", new Vector3(0f, top - 0.041f, textZ), innerWidth, 0.07f, 0.48f);
            var subtitle = Text(home, "Subtitle", config, "", new Vector3(0f, top - 0.098f, textZ), innerWidth, 0.043f, 0.27f);
            var project = Text(home, "Project", config, "", new Vector3(0f, top - 0.134f, textZ), innerWidth, 0.033f, 0.23f);
            var startStatus = Text(home, "Start Status", config, "",
                new Vector3(0f, -config.boardSize.y * 0.5f - 0.043f, textZ), innerWidth, 0.06f, 0.25f);

            var start = Button(home, config, MenuButton.Command.Start, bottomButtonY + row * 3f, rest, hover, pressed);
            Button(home, config, MenuButton.Command.Settings, bottomButtonY + row * 2f, rest, hover, pressed);
            Button(home, config, MenuButton.Command.Credits, bottomButtonY + row, rest, hover, pressed);
            Button(home, config, MenuButton.Command.Quit, bottomButtonY, rest, hover, pressed);

            var settings = Child(pages, "Settings");
            Text(settings, "Title", config, "Settings", new Vector3(0f, top - 0.042f, textZ), innerWidth, 0.07f, 0.48f);
            BuildAudioSettings(settings, config, innerWidth, top, bottomButtonY);
            Button(settings, config, MenuButton.Command.Back, bottomButtonY, rest, hover, pressed);
            settings.gameObject.SetActive(false);

            var credits = Child(pages, "Credits");
            Text(credits, "Title", config, "Credits", new Vector3(0f, top - 0.042f, textZ), innerWidth, 0.07f, 0.48f);
            var creditsPlayer = BuildCredits(credits, config, innerWidth, top, bottomButtonY);
            var pause = Button(credits, config, MenuButton.Command.ToggleCreditsPause, bottomButtonY,
                rest, hover, pressed, -innerWidth * 0.23f, innerWidth * 0.41f);
            pause.SetLabel("Pause");
            var creditsBack = Button(credits, config, MenuButton.Command.Back, bottomButtonY,
                rest, hover, pressed, innerWidth * 0.23f, innerWidth * 0.41f);
            credits.gameObject.SetActive(false);

            root.AddComponent<MenuController>().Configure(config, home.gameObject, settings.gameObject, credits.gameObject,
                title, subtitle, project, startStatus, start, kuri, creditsPlayer, pause, creditsBack);
        }

        static MenuButton Button(Transform page, MenuConfig config, MenuButton.Command action, float y,
            Material rest, Material hover, Material pressed, float x = 0f, float width = 0f)
        {
            var root = Child(page, action + " Button");
            float z = -(config.boardDepth + config.buttonDepth) * 0.5f - 0.015f;
            root.localPosition = new Vector3(x, y, z);
            var size = new Vector3(width > 0f ? width : config.buttonSize.x, config.buttonSize.y, config.buttonDepth);
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.size = size;
            var interactable = root.gameObject.AddComponent<XRSimpleInteractable>();
            interactable.colliders.Add(collider);
            var poke = root.gameObject.AddComponent<XRPokeFilter>();
            poke.pokeInteractable = interactable;
            poke.pokeCollider = collider;
            // The button face is on local -Z, so a hand presses along +Z.
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData
            {
                pokeDirection = PokeAxis.Z,
            });

            var face = Child(root, "Face");
            var mesh = Box(face, "Button Surface", Vector3.zero, size, rest);
            var label = Text(face, "Label", config, action.ToString(), new Vector3(0f, 0f, -size.z * 0.5f - 0.002f),
                size.x - 0.04f, size.y, 0.39f);
            var button = root.gameObject.AddComponent<MenuButton>();
            button.Configure(action, label, mesh, rest, hover, pressed);
            return button;
        }

        static TextMeshPro Text(Transform parent, string name, MenuConfig config, string value,
            Vector3 position, float width, float height, float fontSize)
        {
            var node = Child(parent, name);
            node.localPosition = position;
            var text = node.gameObject.AddComponent<TextMeshPro>();
            text.font = config.font;
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = config.chalk;
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return text;
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static MeshRenderer Box(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            bool keepCollider = false)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(box.GetComponent<BoxCollider>());
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        static Shader RequireShader(string name)
        {
            var shader = Shader.Find(name);
            if (shader == null) throw new InvalidOperationException($"Missing project shader '{name}'.");
            return shader;
        }

        static Material MaterialAsset(string name, Shader shader, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder(MenuFolder, "Materials");
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                RequireUnusedPath(path);
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        static void RequireUnusedPath(string path)
        {
            if (File.Exists(path) || Directory.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException($"Refusing to overwrite unrecognized asset at {path}.");
        }
    }
}
