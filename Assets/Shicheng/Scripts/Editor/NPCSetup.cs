using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor menus that build the NPC prefab, place it in a scene and create a sandbox test scene.
/// Nothing here edits files outside Assets/Shicheng/ and nothing is saved implicitly
/// except the assets the menus are explicitly meant to create.
/// </summary>
public static class NPCSetup
{
    const string ModelPath = "Assets/Shicheng/Characters/NPC_Farm.vrm";
    const string ControllerPath = "Assets/Shicheng/Animations/NPC_Locomotion.controller";
    const string PrefabPath = "Assets/Shicheng/Prefabs/NPC.prefab";
    const string SandboxFolder = "Assets/Shicheng/Sandbox";
    const string SandboxScenePath = SandboxFolder + "/NPC_Test.unity";
    const string XROriginPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    const string XRSimulatorPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator.prefab";
    const string AllowedSceneName = "Shicheng_NPC";

    // Locomotion clips (Mixamo, Humanoid). Played in place: root motion is off, the NavMeshAgent moves the NPC.
    const string AnimFolder = "Assets/Shicheng/Animations/";
    const string IdleFbx = AnimFolder + "X Bot@Idle.fbx";
    const string StartWalkFbx = AnimFolder + "X Bot@Female Start Walking.fbx";
    const string WalkFbx = AnimFolder + "X Bot@Female Walk.fbx";
    const string StopWalkFbx = AnimFolder + "X Bot@Female Stop Walking.fbx";

    // ------------------------------------------------------------------
    // Menu 1: Build NPC Prefab
    // ------------------------------------------------------------------
    [MenuItem("FarmSide/NPC/Build NPC Prefab")]
    public static void BuildNpcPrefabMenu() => BuildNpcPrefab(true);

    static bool BuildNpcPrefab(bool showDoneDialog)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            EditorUtility.DisplayDialog("NPC", "请先在 Unity 里导入 VRM（必要时在 Inspector 勾选 Migrate VRM0 并 Apply）", "OK");
            return false;
        }

        var controller = BuildLocomotionController();
        if (controller == null) return false;

        EnsureFolder("Assets/Shicheng/Prefabs");
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;

        GameObject root;
        if (exists)
        {
            // Update in place: keep the prefab asset (and its GUID), rebuild the model child.
            root = PrefabUtility.LoadPrefabContents(PrefabPath);
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        }
        else
        {
            root = new GameObject("NPC");
        }

        try
        {
            root.name = "NPC";

            // --- Agent ---
            var agent = GetOrAdd<NavMeshAgent>(root);
            agent.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;   // Humanoid
            agent.radius = 0.25f;
            agent.height = 1.6f;
            agent.speed = 1.4f;
            agent.angularSpeed = 360f;
            agent.acceleration = 2f;   // matches the StartWalk / StopWalk clips (NPCMotor overrides from its field)
            agent.stoppingDistance = 0.1f;
            agent.baseOffset = 0f;

            var motor = GetOrAdd<NPCMotor>(root);
            GetOrAdd<NPCFollowPlayer>(root);

            // --- Model child, feet at the root origin ---
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            // --- Animator: reuse the one on the model, otherwise add one with the VRM Humanoid avatar ---
            var animator = instance.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = instance.AddComponent<Animator>();
            if (animator.avatar == null)
            {
                var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
                if (avatar != null) animator.avatar = avatar;
                else Debug.LogWarning("[NPCSetup] No Humanoid Avatar found in the VRM import. Check the VRM importer settings.");
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            motor.animator = animator;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            if (exists) PrefabUtility.UnloadPrefabContents(root);
            else Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[NPCSetup] NPC prefab {(exists ? "updated" : "created")}: {PrefabPath}");
        if (showDoneDialog)
            EditorUtility.DisplayDialog("NPC", $"NPC prefab {(exists ? "updated" : "created")}.\n{PrefabPath}", "OK");
        return true;
    }

    // ------------------------------------------------------------------
    // Menu: Build Locomotion Animator
    //   Idle --IsMoving--> StartWalk --(clip ends)--> Walk (loop, speed = WalkSpeed)
    //   StartWalk / Walk --!IsMoving--> StopWalk --(clip ends)--> Idle
    //   StopWalk --IsMoving--> StartWalk
    // Rebuilds the BASE layer in place every time (asset GUID kept, so prefab/scene references
    // stay valid). Other layers, if added later by hand, are left untouched.
    // ------------------------------------------------------------------
    [MenuItem("FarmSide/NPC/Build Locomotion Animator")]
    public static void BuildLocomotionAnimatorMenu()
    {
        if (BuildLocomotionController() != null)
            EditorUtility.DisplayDialog("NPC", "Locomotion animator rebuilt:\n" + ControllerPath, "OK");
    }

    static AnimatorController BuildLocomotionController()
    {
        if (!ConfigureClip(IdleFbx, true) | !ConfigureClip(StartWalkFbx, false) |
            !ConfigureClip(WalkFbx, true) | !ConfigureClip(StopWalkFbx, false))
        {
            EditorUtility.DisplayDialog("NPC", "Locomotion FBX files missing or not models. See Console.", "OK");
            return null;
        }

        var idle = LoadClip(IdleFbx);
        var startWalk = LoadClip(StartWalkFbx);
        var walk = LoadClip(WalkFbx);
        var stopWalk = LoadClip(StopWalkFbx);
        if (idle == null || startWalk == null || walk == null || stopWalk == null)
        {
            EditorUtility.DisplayDialog("NPC", "Could not find an AnimationClip inside one of the locomotion FBX files.", "OK");
            return null;
        }

        EnsureFolder("Assets/Shicheng/Animations");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        // --- Clear the base layer and the parameters ---
        var sm = controller.layers[0].stateMachine;
        foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
        foreach (var t in sm.entryTransitions) sm.RemoveEntryTransition(t);
        foreach (var s in sm.states) sm.RemoveState(s.state);
        foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            if (sub is BlendTree) Object.DestroyImmediate(sub, true);   // leftover from the old empty blend tree
        foreach (var p in controller.parameters) controller.RemoveParameter(p);

        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter(new AnimatorControllerParameter
            { name = "WalkSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

        // --- States ---
        var sIdle = sm.AddState("Idle", new Vector3(300f, 0f));
        sIdle.motion = idle;
        var sStart = sm.AddState("StartWalk", new Vector3(550f, -100f));
        sStart.motion = startWalk;
        var sWalk = sm.AddState("Walk", new Vector3(800f, 0f));
        sWalk.motion = walk;
        sWalk.speedParameterActive = true;
        sWalk.speedParameter = "WalkSpeed";
        var sStop = sm.AddState("StopWalk", new Vector3(550f, 100f));
        sStop.motion = stopWalk;
        sm.defaultState = sIdle;

        // --- Transitions (durations in seconds) ---
        Link(sIdle, sStart, 0.15f, null, true);
        Link(sStart, sWalk, 0.20f, 0.85f, null);
        Link(sStart, sStop, 0.20f, null, false);
        Link(sWalk, sStop, 0.20f, null, false);
        Link(sStop, sIdle, 0.25f, 0.85f, null);
        Link(sStop, sStart, 0.20f, null, true);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log($"[NPCSetup] Locomotion animator rebuilt: {ControllerPath} (Idle / StartWalk / Walk / StopWalk).");
        return controller;
    }

    static void Link(AnimatorState from, AnimatorState to, float duration, float? exitTime, bool? isMoving)
    {
        var t = from.AddTransition(to);
        t.hasFixedDuration = true;
        t.duration = duration;
        t.offset = 0f;
        t.hasExitTime = exitTime.HasValue;
        if (exitTime.HasValue) t.exitTime = exitTime.Value;
        t.interruptionSource = TransitionInterruptionSource.None;
        if (isMoving.HasValue)
            t.AddCondition(isMoving.Value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "IsMoving");
    }

    static AnimationClip LoadClip(string fbxPath) =>
        AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

    // Humanoid + "in place": rotation and height baked into the pose, XZ left as root motion.
    // Root motion is disabled on the Animator, so the XZ drift is discarded and the agent moves the body.
    // (Baking XZ into the pose would make the body drift forward and snap back each loop.)
    static bool ConfigureClip(string fbxPath, bool loop)
    {
        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError($"[NPCSetup] Missing model: {fbxPath}");
            return false;
        }

        bool dirty = false;
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            dirty = true;
        }

        var clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) { clips = importer.defaultClipAnimations; dirty = true; }

        foreach (var c in clips)
        {
            if (c.loopTime != loop) { c.loopTime = loop; dirty = true; }
            if (!c.lockRootRotation) { c.lockRootRotation = true; dirty = true; }
            if (!c.keepOriginalOrientation) { c.keepOriginalOrientation = true; dirty = true; }
            if (!c.lockRootHeightY) { c.lockRootHeightY = true; dirty = true; }
            if (!c.heightFromFeet) { c.heightFromFeet = true; dirty = true; }
            if (c.keepOriginalPositionY) { c.keepOriginalPositionY = false; dirty = true; }
            if (c.lockRootPositionXZ) { c.lockRootPositionXZ = false; dirty = true; }
            if (c.keepOriginalPositionXZ) { c.keepOriginalPositionXZ = false; dirty = true; }
        }

        if (dirty)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            Debug.Log($"[NPCSetup] Import settings updated: {fbxPath} (loop={loop}).");
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Menu 2: Place NPC In Active Scene
    // ------------------------------------------------------------------
    [MenuItem("FarmSide/NPC/Place NPC In Active Scene")]
    public static void PlaceNpcInActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        bool allowed = scene.name == AllowedSceneName || scene.path.StartsWith(SandboxFolder + "/");
        if (!allowed)
        {
            EditorUtility.DisplayDialog("NPC",
                $"Active scene is '{scene.name}'.\nThis menu only works in '{AllowedSceneName}' or scenes under {SandboxFolder}/.", "OK");
            return;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("NPC", "NPC.prefab not found. Run 'FarmSide/NPC/Build NPC Prefab' first.", "OK");
            return;
        }

        // Warn about a hand-dragged model that is not wrapped in the NPC prefab (never deleted automatically).
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponentInParent<NPCMotor>(true) != null) continue;
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue;
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == ModelPath)
                    Debug.LogWarning($"[NPCSetup] '{t.name}' is a bare NPC_Farm model instance, not the NPC prefab. Please delete it manually.", t.gameObject);
            }

        // Skip if the prefab is already in the scene.
        foreach (var motor in Object.FindObjectsByType<NPCMotor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (motor.gameObject.scene != scene) continue;
            var src = PrefabUtility.GetCorrespondingObjectFromSource(motor.gameObject);
            if (src == prefab)
            {
                Debug.Log("[NPCSetup] NPC prefab instance already in the scene, skipped.", motor.gameObject);
                return;
            }
        }

        Vector3 pos = Vector3.zero;   // world origin unless an NPCPoint "npc_spawn" exists
        Quaternion rot = Quaternion.identity;
        foreach (var p in Object.FindObjectsByType<NPCPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (p.gameObject.scene != scene || p.id != "npc_spawn") continue;
            pos = p.transform.position;
            rot = Quaternion.Euler(0f, p.transform.eulerAngles.y, 0f);
            break;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetPositionAndRotation(pos, rot);
        Undo.RegisterCreatedObjectUndo(go, "Place NPC");
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[NPCSetup] NPC placed at {pos}. Remember to save the scene.", go);
    }

    // ------------------------------------------------------------------
    // Menu 3: Create Sandbox Scene
    // ------------------------------------------------------------------
    [MenuItem("FarmSide/NPC/Create Sandbox Scene")]
    public static void CreateSandboxScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // Never overwrite an existing sandbox scene.
        if (System.IO.File.Exists(SandboxScenePath))
        {
            EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            Debug.Log("[NPCSetup] Sandbox scene already exists, opened it.");
            return;
        }

        var xrOrigin = AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPath);
        var xrSim = AssetDatabase.LoadAssetAtPath<GameObject>(XRSimulatorPath);
        if (xrOrigin == null || xrSim == null)
        {
            EditorUtility.DisplayDialog("NPC", "XRI Starter Assets / XR Device Simulator samples not found.\nCheck the paths in NPCSetup.cs.", "OK");
            return;
        }

        // The NPC prefab must exist before the scene is created, otherwise we would leave a half-built scene.
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null && !BuildNpcPrefab(false)) return;
        var npcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        EnsureFolder(SandboxFolder);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Light
        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // Ground + obstacles, all under Ground_Root so the NavMeshSurface collects them.
        var groundRoot = new GameObject("Ground_Root");
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(groundRoot.transform, false);
        ground.transform.localScale = new Vector3(3f, 1f, 3f);   // 30 x 30 m

        MakeBlock(groundRoot.transform, "Wall_A", new Vector3(0f, 1f, 4f), new Vector3(8f, 2f, 0.5f));
        MakeBlock(groundRoot.transform, "Wall_B", new Vector3(-5f, 1f, -3f), new Vector3(0.5f, 2f, 8f));
        MakeBlock(groundRoot.transform, "Box_A", new Vector3(4f, 0.75f, -2f), new Vector3(2f, 1.5f, 2f));
        MakeBlock(groundRoot.transform, "Box_B", new Vector3(8f, 0.75f, 2f), new Vector3(1.5f, 1.5f, 5f));

        var surface = groundRoot.AddComponent<NavMeshSurface>();
        surface.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;   // Humanoid
        surface.collectObjects = CollectObjects.Children;                  // Current Object Hierarchy
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        // Not baked here on purpose: bake manually via the NavMeshSurface component.

        // XR
        var origin = (GameObject)PrefabUtility.InstantiatePrefab(xrOrigin, scene);
        origin.transform.position = Vector3.zero;
        PrefabUtility.InstantiatePrefab(xrSim, scene);

        // NPC
        var npc = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab, scene);
        npc.transform.position = new Vector3(6f, 0f, 6f);

        EditorSceneManager.SaveScene(scene, SandboxScenePath);
        Debug.Log($"[NPCSetup] Sandbox scene created: {SandboxScenePath}. Select Ground_Root and click Bake on its NavMeshSurface.");
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    static void MakeBlock(Transform parent, string name, Vector3 pos, Vector3 scale)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.position = pos;
        cube.transform.localScale = scale;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
