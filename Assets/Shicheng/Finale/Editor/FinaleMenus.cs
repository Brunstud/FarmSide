#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KuriSubtitle;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UniVRM10;

namespace FarmSide.Finale.EditorTools
{
    /// <summary>
    /// Finale tools under FarmSide/Tools/Build and FarmSide/Tools/Validation:
    ///   Build Flashlight Prefab, Build Chaser Prefab, Build Finale Scene
    ///   (+ Rebuild Prop Prefabs in FinaleProps, Validate Finale Layout in FinaleSceneBuilder).
    /// Only writes under Assets/Shicheng/. Never touches Build Settings and never bakes the NavMesh (do it by hand on
    /// Finale_Root). Rebuilding the scene only replaces Finale_Root/Generated; everything else is created when missing
    /// and otherwise retained. Trigger volumes are refreshed from the config.
    /// </summary>
    public static class FinaleMenus
    {
        internal const string FinaleFolder = "Assets/Shicheng/Finale";
        const string DataFolder = FinaleFolder + "/Data";
        const string MaterialsFolder = FinaleFolder + "/Materials";
        const string AnimFolder = FinaleFolder + "/Animations";
        const string ConfigPath = DataFolder + "/FinaleConfig.asset";
        const string ControllerPath = AnimFolder + "/Chaser.controller";
        const string PrefabFolder = "Assets/Shicheng/Prefabs";
        const string FlashlightPrefabPath = PrefabFolder + "/Flashlight.prefab";
        const string ChaserPrefabPath = PrefabFolder + "/Chaser.prefab";
        const string ChaserFemalePrefabPath = PrefabFolder + "/Chaser_Female.prefab";
        const string SceneFolder = "Assets/Shicheng/Scenes";
        internal const string ScenePath = SceneFolder + "/Shicheng_Finale.unity";
        const string PlayerVrmPath = FarmSide.Story.Identity.SunshineAvatar.MaleVrmPath;
        const string PlaxerVrmPath = FarmSide.Story.Identity.SunshineAvatar.FemaleVrmPath;
        const string WalkFbx = "Assets/Shicheng/Animations/X Bot@Female Walk.fbx";
        const string AnimationsFolder = "Assets/Shicheng/Animations";
        const string SubtitleFontSetPath = "Assets/Shicheng/KuriSubtitle/Styles/SubtitleFontSet.asset";
        const string SubtitleEnglishStylePath = "Assets/Shicheng/KuriSubtitle/Styles/Style_En.asset";
        const string VignettePath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/TunnelingVignette/TunnelingVignette.prefab";

        internal const string LitShader = "Universal Render Pipeline/Lit";
        internal const string UnlitShader = "Universal Render Pipeline/Unlit";

        // ================================================================== config / assets

        /// <summary>The FinaleConfig asset (created with defaults when missing).</summary>
        public static FinaleConfig GetOrCreateConfig()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FinaleConfig>(ConfigPath);
            if (cfg != null)
            {
                UpgradeSessionAConfig(cfg);
                return cfg;
            }
            EnsureFolder(DataFolder);
            cfg = ScriptableObject.CreateInstance<FinaleConfig>();
            cfg.sessionAConfigVersion = 1;
            cfg.subtitleFontSet = AssetDatabase.LoadAssetAtPath<SubtitleFontSet>(SubtitleFontSetPath);
            AssetDatabase.CreateAsset(cfg, ConfigPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Finale] created {ConfigPath} with default values.");
            return cfg;
        }

        static void UpgradeSessionAConfig(FinaleConfig cfg)
        {
            if (cfg.sessionAConfigVersion >= 1) return;
            cfg.messages.RemoveAll(message =>
                (message.signer == "Aoi" && message.text == "\u5149\u7167\u7740\u5b83\u4eec\u7684\u65f6\u5019\uff0c\u5b83\u4eec\u4e0d\u4f1a\u52a8\u3002")
                || (message.signer == "Yuu" && message.text == "\u522b\u5728\u4e00\u4e2a\u65b9\u5411\u4e0a\u7167\u592a\u4e45\u3002"));
            for (int i = 0; i < cfg.messages.Count; i++)
            {
                var message = cfg.messages[i];
                if (message.signer != "Sora" || message.text != "\u6211\u4e0d\u8dd1\u4e86\u3002") continue;
                message.text = "I'm not running anymore.";
                cfg.messages[i] = message;
            }
            if (cfg.keyboardPrimary == "<Keyboard>/q") cfg.keyboardPrimary = "<Keyboard>/rightBracket";
            if (cfg.keyboardSecondary == "<Keyboard>/e") cfg.keyboardSecondary = "<Keyboard>/leftBracket";
            if (cfg.keyboardToggle == "<Keyboard>/t") cfg.keyboardToggle = "<Keyboard>/backquote";
            cfg.sessionAConfigVersion = 1;
            EditorUtility.SetDirty(cfg);
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Load or create a material asset under Finale/Materials, then (re)apply the settings.</summary>
        internal static Material GetMaterial(string name, string shaderName, System.Action<Material> setup)
        {
            EnsureFolder(MaterialsFolder);
            string path = $"{MaterialsFolder}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) Debug.LogError($"[Finale] shader '{shaderName}' not found (is URP installed?).");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            setup?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        internal static void SetColor(Material m, string prop, Color c)
        {
            if (m.HasProperty(prop)) m.SetColor(prop, c);
        }

        internal static void SetFloat(Material m, string prop, float v)
        {
            if (m.HasProperty(prop)) m.SetFloat(prop, v);
        }

        static Material FadeMaterial() => GetMaterial("Finale_Fade", UnlitShader, ScreenFader.MakeTransparent);

        static Material FlashlightBodyMaterial() => GetMaterial("Finale_FlashlightBody", LitShader, m =>
        {
            SetColor(m, "_BaseColor", new Color(0.12f, 0.12f, 0.14f));
            SetFloat(m, "_Metallic", 0.6f);
            SetFloat(m, "_Smoothness", 0.5f);
        });

        /// <summary>F1.5: the lens is Lit (not Unlit) - nothing but the doors, the wrist tag and the LEDs may glow in the dark.</summary>
        static Material FlashlightLensMaterial() => GetMaterial("Finale_FlashlightLens", LitShader, m =>
        {
            SetColor(m, "_BaseColor", new Color(0.85f, 0.85f, 0.8f));
            SetFloat(m, "_Smoothness", 0.9f);
            SetFloat(m, "_Metallic", 0f);
        });

        /// <summary>Spot shadows: hard, URP tier from the config, near plane from the config (editor-safe: serialized field).</summary>
        static void SetupBeamShadows(Light spot, FinaleConfig cfg)
        {
            spot.shadows = cfg.beamShadows;
            spot.shadowNearPlane = cfg.beamShadowNearPlane;
            var data = spot.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            if (data == null) data = spot.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            var so = new SerializedObject(data);
            var tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (tier != null)
            {
                tier.intValue = cfg.beamShadowTier;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[Finale] UniversalAdditionalLightData has no m_AdditionalLightsShadowResolutionTier; the tier is set at runtime instead.");
            }
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static GameObject Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t.gameObject;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        // ================================================================== Build Flashlight Prefab

        [MenuItem("FarmSide/Tools/Build/Finale/Build Flashlight Prefab", false, 1020)]
        public static void BuildFlashlightPrefab()
        {
            var cfg = GetOrCreateConfig();
            EnsureFolder(PrefabFolder);
            var bodyMat = FlashlightBodyMaterial();
            var lensMat = FlashlightLensMaterial();

            var root = new GameObject("Flashlight");
            try
            {
                var body = root.AddComponent<Rigidbody>();
                body.mass = 0.3f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                // Total length 0.22 m along +Z: body 0.16 m (z -0.11..0.05) + head 0.06 m (z 0.05..0.11).
                var col = root.AddComponent<CapsuleCollider>();
                col.direction = 2;
                col.radius = 0.028f;
                col.height = 0.22f;
                col.center = Vector3.zero;

                Visual(root.transform, "Body", new Vector3(0f, 0f, -0.03f), new Vector3(0.04f, 0.08f, 0.04f), bodyMat);
                Visual(root.transform, "Head", new Vector3(0f, 0f, 0.08f), new Vector3(0.056f, 0.03f, 0.056f), bodyMat);
                Visual(root.transform, "Lens", new Vector3(0f, 0f, 0.111f), new Vector3(0.046f, 0.002f, 0.046f), lensMat);

                var beamGo = new GameObject("Beam");
                beamGo.transform.SetParent(root.transform, false);
                beamGo.transform.localPosition = new Vector3(0f, 0f, 0.115f);
                beamGo.transform.localRotation = Quaternion.identity;
                var spot = beamGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = cfg.DefaultBeamRange;
                spot.spotAngle = cfg.DefaultBeamAngle;
                spot.innerSpotAngle = cfg.DefaultBeamAngle * 0.6f;
                spot.intensity = cfg.beamIntensity;
                spot.color = cfg.beamWhiteColor;
                SetupBeamShadows(spot, cfg);
                spot.enabled = false;

                // Held like a torch: the grip (back half) in the hand, the beam along the controller's forward.
                var attach = new GameObject("Attach");
                attach.transform.SetParent(root.transform, false);
                attach.transform.localPosition = new Vector3(0f, 0f, -0.05f);
                attach.transform.localRotation = Quaternion.identity;

                var grab = root.AddComponent<XRGrabInteractable>();
                grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                grab.throwOnDetach = false;
                grab.useDynamicAttach = false;
                grab.attachTransform = attach.transform;

                var beam = root.AddComponent<FlashlightBeam>();
                beam.config = cfg;
                beam.spot = spot;
                beam.startOn = false;

                PrefabUtility.SaveAsPrefabAsset(root, FlashlightPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Finale] flashlight prefab saved: {FlashlightPrefabPath}");
            EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(FlashlightPrefabPath));
        }

        /// <summary>A cylinder visual (no collider) lying along +Z.</summary>
        static void Visual(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ================================================================== Build Chaser Prefab

        [MenuItem("FarmSide/Tools/Build/Finale/Build Chaser Prefab", false, 1020)]
        public static void BuildChaserPrefab()
        {
            var cfg = GetOrCreateConfig();
            var maleModel = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerVrmPath);
            if (maleModel == null)
            {
                EditorUtility.DisplayDialog("Finale",
                    $"找不到 {PlayerVrmPath} 的导入模型。\n请先在 Unity 里导入 VRM（必要时在 Inspector 勾选 Migrate VRM0 并 Apply），再执行本菜单。", "OK");
                return;
            }
            EnsureFolder(PrefabFolder);
            var controller = BuildChaserController(out string clipInfo);
            var porcelain = FinaleAssets.PorcelainMaterial();   // no skybox reflections

            SaveChaserVariant(cfg, controller, porcelain, maleModel, PlayerVrmPath, ChaserPrefabPath,
                FarmSide.Story.Identity.SunshineSex.Male, "Chaser", out string maleInfo);

            var femaleModel = AssetDatabase.LoadAssetAtPath<GameObject>(PlaxerVrmPath);
            string femaleSummary;
            if (femaleModel != null)
            {
                SaveChaserVariant(cfg, controller, porcelain, femaleModel, PlaxerVrmPath, ChaserFemalePrefabPath,
                    FarmSide.Story.Identity.SunshineSex.Female, "Chaser_Female", out string femaleInfo);
                femaleSummary = $"{ChaserFemalePrefabPath} ({femaleInfo})";
            }
            else
            {
                femaleSummary = $"skipped {ChaserFemalePrefabPath} (import {PlaxerVrmPath} with Migrate VRM0 first)";
                Debug.LogWarning($"[Finale] {PlaxerVrmPath} is not imported as a GameObject yet; select it in Unity, tick Migrate VRM0 (MigrateToVrm1) and Apply, then re-run Build Chaser Prefab.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Finale] chaser prefabs saved: {ChaserPrefabPath} ({clipInfo}; {maleInfo}); {femaleSummary}.");
            EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(ChaserPrefabPath));
        }

        static void SaveChaserVariant(FinaleConfig cfg, RuntimeAnimatorController controller, Material porcelain,
            GameObject model, string vrmPath, string prefabPath, FarmSide.Story.Identity.SunshineSex sex,
            string rootName, out string vrmInfo)
        {
            var root = new GameObject(rootName);
            try
            {
                var agent = root.AddComponent<NavMeshAgent>();
                agent.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;   // Humanoid
                agent.radius = 0.3f;
                agent.height = 1.7f;
                agent.angularSpeed = 240f;
                agent.acceleration = 6f;
                agent.stoppingDistance = 0f;
                agent.speed = cfg.LayerSpeed(FarmSide.Story.Identity.RobotLayer.C);   // set per robot at spawn
                agent.autoBraking = false;

                var chaser = root.AddComponent<Chaser>();
                chaser.config = cfg;
                chaser.Sex = sex;

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.transform.SetParent(root.transform, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;

                // Feet on the root origin.
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    var b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                    float minY = b.min.y - root.transform.position.y;
                    if (Mathf.Abs(minY) > 0.02f) instance.transform.localPosition = new Vector3(0f, -minY, 0f);
                }

                // Porcelain look: one material on every slot (outline and hair shapes stay).
                foreach (var r in renderers)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = porcelain;
                    r.sharedMaterials = mats;
                }

                // VRM 1.0 runtime (spring bones, expressions, look-at) stays off: statues do not sway or blink.
                var vrms = instance.GetComponentsInChildren<Vrm10Instance>(true);
                foreach (var vrm in vrms)
                {
                    vrm.UpdateType = Vrm10Instance.UpdateTypes.None;   // Runtime.Process() never runs
                    vrm.enabled = false;                               // and no Vrm10Runtime is created in Start
                }
                vrmInfo = vrms.Length > 0 ? $"{vrms.Length} Vrm10Instance disabled (UpdateType None)" : "no Vrm10Instance found";

                var animator = instance.GetComponentInChildren<Animator>(true);
                if (animator == null) animator = instance.AddComponent<Animator>();
                if (animator.avatar == null)
                {
                    var avatar = AssetDatabase.LoadAllAssetsAtPath(vrmPath).OfType<Avatar>().FirstOrDefault();
                    if (avatar != null) animator.avatar = avatar;
                    else Debug.LogWarning($"[Finale] no Humanoid Avatar in the {vrmPath} import; head / chest light points fall back to fixed heights.");
                }
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                chaser.animator = animator;

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Chaser.controller: looping "Walk" state plus optional "Reach" (loop) and "Grab" (one-shot) states with IK Pass.</summary>
        static AnimatorController BuildChaserController(out string info)
        {
            EnsureFolder(AnimFolder);
            var walkClip = LoadWalkClip(out info);
            var reachClip = FindOptionalChaserClip(new[] { "reach" }, loopTime: true, out string reachInfo);
            var grabClip = FindOptionalChaserClip(new[] { "grab", "zombie attack" }, loopTime: false, out string grabInfo);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            var layers = controller.layers;
            if (layers != null && layers.Length > 0)
            {
                layers[0].iKPass = true;
                controller.layers = layers;
            }

            foreach (var p in controller.parameters.ToArray()) controller.RemoveParameter(p);
            controller.AddParameter("Reach", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Grab", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            foreach (var t in sm.anyStateTransitions.ToArray()) sm.RemoveAnyStateTransition(t);
            foreach (var s in sm.states.ToArray()) sm.RemoveState(s.state);

            var walk = sm.AddState("Walk");
            walk.motion = walkClip;
            walk.writeDefaultValues = true;
            sm.defaultState = walk;

            if (reachClip != null)
            {
                var reach = sm.AddState("Reach");
                reach.motion = reachClip;
                reach.writeDefaultValues = true;
                var toReach = sm.AddAnyStateTransition(reach);
                toReach.AddCondition(AnimatorConditionMode.If, 0f, "Reach");
                toReach.hasExitTime = false;
                toReach.duration = 0.1f;
                toReach.canTransitionToSelf = false;
            }

            if (grabClip != null)
            {
                var grab = sm.AddState("Grab");
                grab.motion = grabClip;
                grab.writeDefaultValues = true;
                var toGrab = sm.AddAnyStateTransition(grab);
                toGrab.AddCondition(AnimatorConditionMode.If, 0f, "Grab");
                toGrab.hasExitTime = false;
                toGrab.duration = 0.08f;
                toGrab.canTransitionToSelf = false;
            }

            info = $"{info}; {reachInfo}; {grabInfo}; IK Pass on";
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        static AnimationClip FindOptionalChaserClip(string[] keywords, bool loopTime, out string info)
        {
            if (!AssetDatabase.IsValidFolder(AnimationsFolder))
            {
                info = $"no {AnimationsFolder}";
                return null;
            }
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { AnimationsFolder });
            string matchedPath = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                foreach (string kw in keywords)
                {
                    if (file.Contains(kw)) { matchedPath = path; break; }
                }
                if (matchedPath != null) break;
            }
            if (matchedPath == null)
            {
                info = $"optional '{string.Join("/", keywords)}' clip not found (IK fallback)";
                return null;
            }

            var importer = AssetImporter.GetAtPath(matchedPath) as ModelImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    dirty = true;
                }
                var clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
                foreach (var c in clips)
                    if (c.loopTime != loopTime) { c.loopTime = loopTime; dirty = true; }
                if (dirty)
                {
                    importer.clipAnimations = clips;
                    importer.SaveAndReimport();
                }
            }

            var clip = AssetDatabase.LoadAllAssetsAtPath(matchedPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            info = clip != null ? $"clip '{clip.name}' ({(loopTime ? "loop" : "once")})" : $"no clip inside {matchedPath}";
            return clip;
        }

        static AnimationClip LoadWalkClip(out string info)
        {
            var importer = AssetImporter.GetAtPath(WalkFbx) as ModelImporter;
            if (importer == null)
            {
                info = "Walk clip NOT found (" + WalkFbx + "), Walk state left empty";
                Debug.LogWarning("[Finale] " + info);
                return null;
            }

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }
            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            foreach (var c in clips)
                if (!c.loopTime)
                {
                    c.loopTime = true;
                    dirty = true;
                }
            if (dirty)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }

            var clip = AssetDatabase.LoadAllAssetsAtPath(WalkFbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            info = clip != null ? $"Walk clip '{clip.name}' (loop)" : "Walk clip NOT found inside " + WalkFbx + ", Walk state left empty";
            if (clip == null) Debug.LogWarning("[Finale] " + info);
            return clip;
        }

        // ================================================================== Build Finale Scene

        [MenuItem("FarmSide/Tools/Build/Finale Scene", true)]
        static bool CanEditFinaleAssets() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("FarmSide/Tools/Build/Finale Scene", false, 1020)]
        public static void BuildFinaleScene()
        {
            if (!CanEditFinaleAssets()) return;
            var cfg = GetOrCreateConfig();
            var audioConfig = GetOrCreateFinaleAudioConfig(cfg);
            if (audioConfig == null) return;
            cfg.finaleAudio = audioConfig;
            var warnings = ValidateConfig(cfg);
            if (!FinaleHiddenClues.ValidPlacements(cfg))
            {
                Debug.LogError("[Finale] Configure six UV notes covering all four initial signers and one valid floor inscription.");
                return;
            }
            if (!FinaleHiddenClues.BuildAssets(cfg, out var notePrefab, out var floorMaterial))
                return;

            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
            {
                if (File.Exists(ScenePath)) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                else
                {
                    EnsureFolder(SceneFolder);
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                }
            }

            // ---- assets: textures, materials, prop prefabs (missing ones only), runtime references in the config ----
            var mats = FinaleAssets.Materials(cfg);
            FinaleProps.BuildAll(cfg, false);
            var (gatePrefab, keyPrefab) = FinaleGatePrefabs.Build(cfg, mats.Rust, false);
            if (gatePrefab == null || keyPrefab == null)
            {
                Debug.LogError("[Finale] Could not generate the entry gate and key prefabs.");
                return;
            }
            AssignRuntimeAssets(cfg, mats);
            AssignFinaleAudioClips(cfg, audioConfig);
            FlashlightBodyMaterial();
            FlashlightLensMaterial();
            var fadeMat = FadeMaterial();
            var chaserPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChaserPrefabPath);
            var chaserFemalePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChaserFemalePrefabPath);
            var flashlightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlashlightPrefabPath);

            // ---- Finale_Root ----
            var rootGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Finale_Root");
            bool existingRoot = rootGo != null;
            if (rootGo == null)
            {
                rootGo = new GameObject("Finale_Root");
                SceneManager.MoveGameObjectToScene(rootGo, scene);
            }
            var root = rootGo.transform;

            // ---- Generated (always rebuilt; nothing else is deleted) ----
            var generated = Child(root, "Generated");
            var layoutOffset = Vector3.left * cfg.entryDoorCenterX;
            if (existingRoot)
            {
                float pivotShift = generated.transform.localPosition.x + cfg.entryDoorCenterX;
                RebaseAtDoor(root, pivotShift);
            }
            for (int i = generated.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(generated.transform.GetChild(i).gameObject);
            generated.transform.localPosition = layoutOffset;
            generated.transform.localRotation = Quaternion.identity;
            generated.transform.localScale = Vector3.one;
            var built = FinaleSceneBuilder.Build(generated.transform, cfg, mats, gatePrefab);
            var notes = FinaleHiddenClues.Place(generated.transform.Find("Details"), cfg, notePrefab, floorMaterial);

            // ---- NavMeshSurface (bake by hand) ----
            var surface = GetOrAdd<NavMeshSurface>(rootGo);
            surface.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;   // Humanoid
            surface.collectObjects = CollectObjects.Children;                 // "Current Object Hierarchy"
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            // ---- Points (created when missing, otherwise left where they are) ----
            var points = Child(root, "Points").transform;
            var entrance = Point(points, "EntrancePoint", cfg.entrancePoint + layoutOffset - points.localPosition);
            var exitPoint = Point(points, "ExitPoint", cfg.exitPoint + layoutOffset - points.localPosition);
            var oldDrop = points.Find("FlashlightDropPoint");   // F1: the flashlight no longer drops at the entrance
            if (oldDrop != null) Object.DestroyImmediate(oldDrop.gameObject);

            // ---- Triggers (created when missing) ----
            var triggersGo = Child(root, "Triggers");
            GetOrAdd<NavMeshModifier>(triggersGo).ignoreFromBuild = true;   // trigger volumes are not walkable geometry
            float ew = cfg.ExitDoorWidth;
            Vector3 triggerOffset = layoutOffset - triggersGo.transform.localPosition;
            var entryTrigger = Trigger(triggersGo.transform, "EntryTrigger",
                triggerOffset + new Vector3(cfg.entryDoorCenterX, 0f, cfg.entryTriggerDepth * 0.5f),
                new Vector3(cfg.entryDoorWidth + 0.8f, cfg.ceilingHeight, cfg.entryTriggerDepth));
            var exitTrigger = Trigger(triggersGo.transform, "ExitTrigger",
                triggerOffset + new Vector3(0f, 0f, cfg.roomLength - cfg.exitTriggerDepth * 0.5f),
                new Vector3(ew + 0.6f, cfg.ceilingHeight, cfg.exitTriggerDepth));
            var returnTrigger = Trigger(triggersGo.transform, "ReturnTrigger",
                triggerOffset + new Vector3(cfg.entryDoorCenterX, 0f, cfg.returnTriggerDepth * 0.5f),
                new Vector3(cfg.entryDoorWidth + 0.8f, cfg.ceilingHeight, cfg.returnTriggerDepth));
            SetTriggerHeadroom(entryTrigger, 0f, cfg.ceilingHeight);
            SetTriggerHeadroom(exitTrigger, 0f, cfg.ceilingHeight);
            SetTriggerHeadroom(returnTrigger, 0f, cfg.ceilingHeight);
            // Safe zone: in front of the entrance, the whole room width; NOT walkable for the robots.
            var safeZone = Trigger(triggersGo.transform, "SafeZone",
                triggerOffset + new Vector3(0f, 0f, (cfg.safeZoneDepth - 0.5f) * 0.5f),
                new Vector3(cfg.roomWidth + 1f, cfg.ceilingHeight, cfg.safeZoneDepth + 0.5f));
            SetSafeZoneHeadroom(safeZone, cfg.ceilingHeight);

            // ---- Chasers container ----
            var chasers = Child(root, "Chasers").transform;

            // ---- FinaleController (the F1 CopyCard component is gone: remove the missing script) ----
            var controllerGo = Child(root, "FinaleController");
            int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(controllerGo);
            if (removed > 0) Debug.Log($"[Finale] removed {removed} missing script(s) (F1 CopyCard) from FinaleController.");
            var director = GetOrAdd<ChaserDirector>(controllerGo);
            var controller = GetOrAdd<FinaleController>(controllerGo);
            var audioHub = GetOrAdd<FinaleAudio>(controllerGo);
            audioHub.config = audioConfig;
            audioHub.controller = controller;
            audioHub.director = director;
            audioHub.exitDoor = built.ExitDoor;
            var registry = GetOrAdd<CopyRegistry>(controllerGo);
            var atmosphere = GetOrAdd<FinaleAtmosphere>(controllerGo);
            var fader = GetOrAdd<ScreenFader>(controllerGo);
            var wristTag = GetOrAdd<WristTag>(controllerGo);
            var bootstrap = GetOrAdd<FinaleDevBootstrap>(controllerGo);
            var overlay = GetOrAdd<FinaleDebugOverlay>(controllerGo);
            var vignette = GetOrAdd<FinaleVignette>(controllerGo);
            vignette.config = cfg;
            vignette.atmosphere = atmosphere;

            director.config = cfg;
            director.audioHub = audioHub;
            director.chaserPrefab = chaserPrefab != null ? chaserPrefab.GetComponent<Chaser>() : null;
            director.chaserFemalePrefab = chaserFemalePrefab != null ? chaserFemalePrefab.GetComponent<Chaser>() : null;
            director.registry = registry;
            director.roomRoot = generated.transform;
            director.container = chasers;
            director.entrancePoint = entrance;
            director.exitPoint = exitPoint;
            director.safeZone = safeZone;
            director.anchorRoot = generated.transform;
            registry.config = cfg;
            atmosphere.config = cfg;
            atmosphere.roomRoot = generated.transform;
            fader.config = cfg;
            fader.fadeMaterial = fadeMat;
            wristTag.config = cfg;
            wristTag.registry = registry;
            wristTag.audioSource = FinaleSceneBuilder.Audio(controllerGo);
            controller.config = cfg;
            controller.director = director;
            controller.registry = registry;
            controller.atmosphere = atmosphere;
            controller.fader = fader;
            controller.nameWall = built.NameWall;
            controller.uvNotes = notes;
            controller.wristTag = wristTag;
            controller.roomRoot = root;
            controller.entryTrigger = entryTrigger;
            controller.exitTrigger = exitTrigger;
            controller.returnTrigger = returnTrigger;
            controller.safeZone = safeZone;
            controller.returnDoor = built.ReturnDoor;
            controller.entryGate = built.Gate;
            controller.darknessThreshold = FinaleSceneBuilder.EnsureDarknessThreshold(built.Gate);
            controller.vignette = vignette;
            controller.entrancePoint = entrance;
            if (built.NameWall != null) built.NameWall.registry = registry;
            bootstrap.config = cfg;
            bootstrap.roomRoot = root;
            bootstrap.entrancePoint = entrance;
            bootstrap.atmosphere = atmosphere;
            bootstrap.flashlightPrefab = flashlightPrefab;
            bootstrap.keyPrefab = keyPrefab;
            bootstrap.gate = built.Gate;
            overlay.controller = controller;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) return;
            Selection.activeGameObject = rootGo;

            string stats = FinaleSceneBuilder.Stats(scene, generated.transform, out int objects, out int triangles);
            var missing = new List<string>();
            if (chaserPrefab == null) missing.Add("Chaser.prefab（先执行 Build Chaser Prefab，再重新执行本菜单）");
            if (chaserFemalePrefab == null) missing.Add("Chaser_Female.prefab（先确认 Plaxer.vrm 勾选 Migrate VRM0 导入并执行 Build Chaser Prefab，再重新执行本菜单）");
            if (flashlightPrefab == null) missing.Add("Flashlight.prefab（先执行 Build Flashlight Prefab，再重新执行本菜单）");
            foreach (var p in built.Missing) missing.Add($"Props/{p}.prefab");
            if (objects >= 500) warnings.Add($"物体数 {objects} ≥ 500");
            if (triangles >= 150000) warnings.Add($"三角形 {triangles:N0} ≥ 150k");
            Vector2 frame = cfg.GateFrameOuterSize, opening = cfg.BasementOpeningSize;
            string dimensions = $"入口门框外宽 {frame.x:0.00} m、外高 {frame.y:0.00} m。墙洞 {opening.x:0.00} × {opening.y:0.00} m，洞底齐地。";
            string msg = $"已保存 {ScenePath}。\n{stats}\n{dimensions}\n\n下一步：选中 Finale_Root，在 NavMeshSurface 上点 Bake，然后执行 FarmSide/Tools/Validation/Finale/Validate Finale Layout (after Bake)。\n" +
                         "场景没有加入 Build Settings（需要时手动加）。" +
                         (missing.Count > 0 ? "\n\n缺少：\n" + string.Join("\n", missing) : "") +
                         (warnings.Count > 0 ? "\n\n注意：\n" + string.Join("\n", warnings) : "");
            Debug.Log("[Finale] " + msg.Replace("\n", " "));
            EditorUtility.DisplayDialog("Build Finale Scene", msg, "OK");
        }

        static FinaleAudioConfig GetOrCreateFinaleAudioConfig(FinaleConfig finale)
        {
            if (finale.finaleAudio != null) return finale.finaleAudio;
            const string path = "Assets/Shicheng/Finale/Data/FinaleAudioConfig.asset";
            var config = AssetDatabase.LoadAssetAtPath<FinaleAudioConfig>(path);
            if (config != null) return config;
            if (File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                Debug.LogError($"[Finale] Cannot create the audio config because {path} is already occupied.");
                return null;
            }
            config = ScriptableObject.CreateInstance<FinaleAudioConfig>();
            EnsureFolder(DataFolder);
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssetIfDirty(config);
            return config;
        }

        static void AssignFinaleAudioClips(FinaleConfig finale, FinaleAudioConfig audio)
        {
            EditorUtility.SetDirty(finale);
            AssetDatabase.SaveAssetIfDirty(finale);
            if (!IsShichengAudioConfig(audio)) return;
            if (audio.keyClick.clip == null) audio.keyClick.clip = finale.lockClickClip;
            if (audio.gateCreak.clip == null) audio.gateCreak.clip = finale.gateCreakClip;
            if (audio.wallScrape.clip == null) audio.wallScrape.clip = finale.scrapeClip;
            if (audio.wallWrite.clip == null) audio.wallWrite.clip = finale.writeClip;
            if (audio.returnDoor.clip == null) audio.returnDoor.clip = finale.returnHumClip;
            if (audio.tagClick.clip == null) audio.tagClick.clip = finale.tagClickClip;
            if (audio.coldDoorHum.clip == null) audio.coldDoorHum.clip = audio.exitHum.clip;
            EditorUtility.SetDirty(audio);
            AssetDatabase.SaveAssetIfDirty(audio);
        }

        static bool IsShichengAudioConfig(FinaleAudioConfig config) =>
            AssetDatabase.GetAssetPath(config).StartsWith("Assets/Shicheng/", System.StringComparison.Ordinal);

        [MenuItem("FarmSide/Tools/Build/Finale/Generate Placeholder Sounds", true)]
        static bool CanGeneratePlaceholderSounds() => CanEditFinaleAssets();

        [MenuItem("FarmSide/Tools/Build/Finale/Generate Placeholder Sounds", false, 1020)]
        public static void GeneratePlaceholderSounds()
        {
            if (!CanGeneratePlaceholderSounds()) return;
            var finale = GetOrCreateConfig();
            var config = GetOrCreateFinaleAudioConfig(finale);
            if (config == null) return;
            if (!IsShichengAudioConfig(config))
            {
                Debug.LogError("[Finale] Assign an audio config under Assets/Shicheng before generating placeholder sounds.");
                return;
            }
            finale.finaleAudio = config;
            AssignFinaleAudioClips(finale, config);
            const string folder = FinaleFolder + "/Audio/Placeholder";
            EnsureFolder(folder);
            int missing = 0;
            void Fill(ref AudioClip clip, string name, float seconds, float start, float end, float texture, bool loop = false)
            {
                if (clip != null) return;
                string path = $"{folder}/{name}.wav";
                try
                {
                    if (!File.Exists(path)) WriteWav(path, seconds, start, end, texture, loop);
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip == null)
                    {
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    }
                    if (clip == null) throw new System.IO.IOException("Unity did not import an AudioClip.");
                }
                catch (System.Exception error)
                {
                    missing++;
                    Debug.LogError($"[Finale] Placeholder {path}: {error.Message}");
                }
            }

            Fill(ref config.servo.clip, "ServoLoop", 1f, 95f, 95f, 0.2f, true);
            Fill(ref config.footsteps.clip, "MetalFootstep", 0.20f, 155f, 68f, 0.65f);
            Fill(ref config.wake.clip, "RobotWake", 0.85f, 135f, 490f, 0.25f);
            Fill(ref config.freeze.clip, "FreezeClick", 0.12f, 780f, 260f, 0.48f);
            Fill(ref config.stun.clip, "FlashStun", 0.45f, 550f, 105f, 0.45f);
            Fill(ref config.landing.clip, "MetalLanding", 0.7f, 112f, 47f, 0.63f);
            Fill(ref config.whisper.clip, "WhisperPlaceholder", 0.95f, 560f, 280f, 0.92f);
            Fill(ref config.keyClick.clip, "KeyClick", 0.13f, 980f, 445f, 0.42f);
            Fill(ref config.gateCreak.clip, "GateCreak", 1.2f, 72f, 180f, 0.48f);
            Fill(ref config.flashlightToggle.clip, "LightToggle", 0.10f, 285f, 160f, 0.48f);
            Fill(ref config.flashlightMode.clip, "ModeHum", 0.27f, 190f, 310f, 0.18f);
            Fill(ref config.flash.clip, "Flash", 0.22f, 970f, 690f, 0.49f);
            Fill(ref config.flashReady.clip, "FlashReady", 0.22f, 610f, 860f, 0.04f);
            Fill(ref config.returnDoor.clip, "WarmDoor", 1.5f, 50f, 90f, 0.15f);
            Fill(ref config.coldDoorHum.clip, "ColdDoor", 2f, 108f, 108f, 0.08f, true);
            Fill(ref config.lockHum.clip, "WarmDoorLoop", 2f, 57f, 57f, 0.10f, true);
            Fill(ref config.wallScrape.clip, "WallScrape", 0.8f, 158f, 158f, 0.90f, true);
            Fill(ref config.wallWrite.clip, "WallWrite", 1f, 210f, 210f, 0.93f, true);
            Fill(ref config.caught.clip, "Caught", 0.6f, 440f, 1320f, 0.64f);
            Fill(ref config.restart.clip, "Restart", 0.6f, 120f, 210f, 0.09f);
            Fill(ref config.tagClick.clip, "WristTagClick", 0.13f, 490f, 310f, 0.52f);
            Fill(ref config.darkRoomAmbience.clip, "RoomAmbience", 4f, 43f, 43f, 0.18f, true);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            if (missing == 0) Debug.Log("[Finale] Placeholder sounds are ready. Existing clip assignments were preserved.");
            else Debug.LogWarning($"[Finale] {missing} placeholder clip(s) could not be bound. See the errors above.");
        }

        static void WriteWav(string path, float seconds, float startFrequency, float endFrequency, float texture, bool loop)
        {
            const int rate = 22050;
            int count = Mathf.RoundToInt(rate * seconds);
            var noise = new System.Random(731);
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes, System.Text.Encoding.ASCII, true);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + count * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(count * 2);

            float cycles = Mathf.Round(startFrequency * seconds);
            float filteredNoise = 0f;
            for (int i = 0; i < count; i++)
            {
                float fraction = i / (float)count;
                float t = i / (float)rate;
                float phase = 2f * Mathf.PI * (loop ? cycles * fraction :
                    startFrequency * t + 0.5f * (endFrequency - startFrequency) * t * fraction);
                filteredNoise = Mathf.Lerp(filteredNoise, (float)(noise.NextDouble() * 2d - 1d), 0.27f);
                float seam = Mathf.Clamp01(Mathf.Min(t, seconds - t) / 0.035f);
                float envelope = loop ? 0.85f + 0.15f * Mathf.Cos(2f * Mathf.PI * fraction) :
                    Mathf.Clamp01(t / 0.012f) * (1f - fraction) * (1f - fraction);
                float tone = 0.75f * Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 3f);
                float signal = Mathf.Lerp(tone, filteredNoise * seam, texture) * envelope * 0.55f;
                writer.Write((short)(Mathf.Clamp(signal, -1f, 1f) * short.MaxValue));
            }
            writer.Flush();
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            bytes.Position = 0;
            bytes.CopyTo(file);
        }

        static void RebaseAtDoor(Transform root, float offset)
        {
            if (Mathf.Approximately(offset, 0f)) return;
            Vector3 shift = root.TransformVector(Vector3.right * offset);
            root.position += shift;
            foreach (Transform child in root) child.position -= shift;
        }

        /// <summary>Shaders / materials the runtime builds tags and carvings from (referenced so builds include them).</summary>
        static void AssignRuntimeAssets(FinaleConfig cfg, FinaleAssets.Set mats)
        {
            var litText = AssetDatabase.LoadAssetAtPath<Shader>(FinaleAssets.TmpLitShaderPath);
            if (litText == null) litText = Shader.Find(FinaleText.LitShaderName);
            if (litText == null) Debug.LogWarning($"[Finale] TMP URP Lit shader not found at {FinaleAssets.TmpLitShaderPath}: carved text will glow.");
            cfg.litTextShader = litText;
            cfg.tagRibbonMaterial = mats.Ribbon;
            cfg.tagPlateMaterial = mats.TagPlate;
            cfg.tagGlowMaterial = mats.TagGlow;
            cfg.carveMaterial = mats.Carve;
            if (cfg.innerVoiceSubtitleStyle == null)
                cfg.innerVoiceSubtitleStyle = AssetDatabase.LoadAssetAtPath<SubtitleStyle>(SubtitleEnglishStylePath);
            if (cfg.tunnelingVignettePrefab == null)
                cfg.tunnelingVignettePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VignettePath);
            if (cfg.tunnelingVignettePrefab == null)
                Debug.LogWarning("[Finale] Missing the XRI Starter Assets tunneling vignette prefab at " + VignettePath);
            if (cfg.subtitleFontSet == null) cfg.subtitleFontSet = AssetDatabase.LoadAssetAtPath<SubtitleFontSet>(SubtitleFontSetPath);
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Warn about edited names or counts that do not match the finale clues.</summary>
        static List<string> ValidateConfig(FinaleConfig cfg)
        {
            var warnings = new List<string>();
            if (cfg.characterNames.Any(n => CopyRegistry.IsReservedName(n?.Trim())))
                warnings.Add($"{FinaleConfig.ReturnedName} 是保留名字，运行时会从名字池排除");
            if (cfg.characterNames.Any(n => !string.IsNullOrEmpty(n) && n.Any(c => !NameWall.SupportsCharacter(c))) ||
                cfg.lastWords.Select(words => string.Format(cfg.messageFormat, words, FinaleConfig.ReturnedName))
                    .Any(line => line.Any(c => !NameWall.SupportsCharacter(c))))
                warnings.Add("名字池或遗言有名字墙笔画字库未覆盖的字符");
            if (cfg.layerACap != 3 || cfg.teaExtraCap != 1 || cfg.entryCap != 6 || cfg.totalCap != FinaleConfig.RobotLimit ||
                cfg.maxActive < cfg.totalCap)
                warnings.Add($"机器人上限与 Finale.md M7.3 不同（A ≤ 3、茶死亡最多 +1、进门 A+B ≤ 6、总数 ≤ 12；现在 A {cfg.layerACap}、" +
                             $"茶 +{cfg.teaExtraCap}、进门 {cfg.entryCap}、总数 {cfg.totalCap}、maxActive {cfg.maxActive}）");
            if (!(cfg.layerASpeed > cfg.layerBSpeed && cfg.layerBSpeed > cfg.layerCSpeed))
                warnings.Add("三层速度应为 A > B > C（外观 = 死因 = 速度）");
            foreach (var w in warnings) Debug.LogWarning("[Finale] config: " + w);
            return warnings;
        }

        static Transform Point(Transform parent, string name, Vector3 localPos)
        {
            var t = parent.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;   // facing +Z
            return go.transform;
        }

        static BoxCollider Trigger(Transform parent, string name, Vector3 localCenter, Vector3 size)
        {
            var go = Child(parent, name);
            go.transform.SetLocalPositionAndRotation(localCenter, Quaternion.identity);
            var box = GetOrAdd<BoxCollider>(go);
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = size;
            return box;
        }

        static void SetTriggerHeadroom(BoxCollider box, float bottom, float top)
        {
            var position = box.transform.localPosition;
            // Trigger transforms are relative to the Triggers container, whose origin may be offset.
            position.y = (bottom + top) * 0.5f - box.transform.parent.localPosition.y;
            box.transform.localPosition = position;
            var center = box.center;
            center.y = 0f;
            box.center = center;
            var size = box.size;
            size.y = top - bottom;
            box.size = size;
        }

        static void SetSafeZoneHeadroom(BoxCollider safeZone, float ceilingHeight)
        {
            SetTriggerHeadroom(safeZone, -0.5f, ceilingHeight);
            var volume = GetOrAdd<NavMeshModifierVolume>(safeZone.gameObject);
            volume.center = safeZone.center;
            volume.size = safeZone.size;
            volume.area = 1;
        }

    }
}
#endif
