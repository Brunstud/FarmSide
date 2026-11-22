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
    internal const string ControllerPath = "Assets/Shicheng/Animations/NPC_Locomotion.controller";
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
    // Optional: turn-in-place clips. If both exist the NPC steps around instead of sliding when turning.
    const string TurnLeftFbx = AnimFolder + "X Bot@Left Turn.fbx";
    const string TurnRightFbx = AnimFolder + "X Bot@Right Turn.fbx";

    // ------------------------------------------------------------------
    // Menu 1: Build NPC Prefab
    // ------------------------------------------------------------------
    [MenuItem("FarmSide/Tools/Build/NPC/Build NPC Prefab", false, 1020)]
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
            GetOrAdd<NPCGaze>(root);
            // NPCLookAtPlayer was replaced by NPCGaze: drop the old (now empty / missing) script from the prefab.
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);

            // --- Body collider: the player's CharacterController cannot walk through her ---
            // One capsule from feet to just above the head (a head-only sphere would miss the player's body capsule).
            var capsule = GetOrAdd<CapsuleCollider>(root);
            capsule.isTrigger = false;
            capsule.direction = 1;                         // Y axis
            capsule.radius = 0.25f;                        // same as the agent
            capsule.height = 1.7f;
            capsule.center = new Vector3(0f, 0.85f, 0f);
            // Kinematic body: she is moved by script every frame, physics must not push her around.
            var body = GetOrAdd<Rigidbody>(root);
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;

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
            animator.applyRootMotion = true;   // NPCMotor (root motion mode) moves the body with the clips
            motor.animator = animator;

            // --- Measure the clips so walking speed and stopping distance match the animation ---
            float walkClipSpeed = HorizontalSpeed(LoadClip(WalkFbx));
            var stopClip = LoadClip(StopWalkFbx);
            float stopTravel = stopClip != null ? HorizontalSpeed(stopClip) * stopClip.length : 0f;
            if (walkClipSpeed > 0.2f)
            {
                motor.walkClipSpeed = walkClipSpeed;
                motor.walkSpeed = walkClipSpeed;
                agent.speed = walkClipSpeed;
            }
            else Debug.LogWarning("[NPCSetup] Walk clip has no root motion to measure; keeping default speeds.");
            // Phase-matched stops wait on average a quarter of a walk cycle for the right step: brake that much earlier.
            var walkClip = LoadClip(WalkFbx);
            float phaseWait = walkClip != null && FootPhase.From(walkClip, true) != null
                ? walkClipSpeed * walkClip.length * 0.25f : 0f;
            if (stopTravel > 0.05f) motor.brakeDistance = Mathf.Clamp(stopTravel + phaseWait, 0.2f, 2f);
            Debug.Log($"[NPCSetup] Measured: walk clip speed {walkClipSpeed:0.00} m/s, stop clip travel {stopTravel:0.00} m " +
                      $"-> walkSpeed {motor.walkSpeed:0.00}, brakeDistance {motor.brakeDistance:0.00}.");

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
    [MenuItem("FarmSide/Tools/Build/NPC/Build Locomotion Animator", false, 1020)]
    public static void BuildLocomotionAnimatorMenu()
    {
        if (BuildLocomotionController() != null)
            EditorUtility.DisplayDialog("NPC", "Locomotion animator rebuilt:\n" + ControllerPath, "OK");
    }

    static AnimatorController BuildLocomotionController()
    {
        if (!ConfigureClip(IdleFbx, true, true) | !ConfigureClip(StartWalkFbx, false, false) |
            !ConfigureClip(WalkFbx, true, false) | !ConfigureClip(StopWalkFbx, false, false))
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
        controller.AddParameter("Turn", AnimatorControllerParameterType.Int);   // -1 left, +1 right, 0 none

        // IK Pass on the base layer: NPCGaze turns the head toward its target in OnAnimatorIK.
        var layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;

        // --- Foot phase: which foot is forward, read from the Humanoid IK-goal curves of each clip ---
        // Used so clips are joined on the same step (no quick left/right foot swap during a blend).
        const float startExit = 0.75f;
        var walkFeet = FootPhase.From(walk, true);
        var startFeet = FootPhase.From(startWalk, false);
        var stopFeet = FootPhase.From(stopWalk, false);
        bool phased = walkFeet != null && startFeet != null && stopFeet != null;
        float walkOffset = 0f, stopExit = 0f, stopMirrorExit = 0f;
        if (phased)
        {
            // StartWalk -> Walk: start the walk cycle on the step StartWalk is on when the blend begins.
            walkOffset = walkFeet.Find(startFeet.Value(startExit), startFeet.Slope(startExit));
            // Walk -> StopWalk: leave the walk cycle only on the step the stop clip begins with.
            // The mirrored stop clip begins on the other foot, so she never waits more than half a cycle.
            float s0 = stopFeet.Value(0f), sl0 = stopFeet.Slope(0f);
            stopExit = walkFeet.Find(s0, sl0);
            stopMirrorExit = walkFeet.Find(-s0, -sl0);
        }
        else
        {
            Debug.LogWarning("[NPCSetup] Foot curves not found in the clips; transitions are not phase-matched.");
        }

        // --- States ---
        var sIdle = sm.AddState("Idle", new Vector3(300f, 0f));
        sIdle.motion = idle;
        // All locomotion states share the same playback rate, so switching between them never
        // changes the rate (a rate jump = a root-motion speed jump).
        var sStart = sm.AddState("StartWalk", new Vector3(550f, -100f));
        sStart.motion = startWalk;
        UseRate(sStart);
        var sWalk = sm.AddState("Walk", new Vector3(800f, 0f));
        sWalk.motion = walk;
        UseRate(sWalk);
        var sStop = sm.AddState("StopWalk", new Vector3(550f, 100f));
        sStop.motion = stopWalk;
        UseRate(sStop);
        AnimatorState sStopMirror = null;
        if (phased)
        {
            sStopMirror = sm.AddState("StopWalkMirror", new Vector3(550f, 200f));
            sStopMirror.motion = stopWalk;
            sStopMirror.mirror = true;   // same clip, other foot first
            UseRate(sStopMirror);
        }
        sm.defaultState = sIdle;

        // --- Transitions (durations in seconds; longer blends hide the speed difference between clips) ---
        Link(sIdle, sStart, 0.15f, null, true);
        Link(sStart, sWalk, 0.30f, startExit, null).offset = walkOffset;
        Link(sStart, sStop, 0.30f, null, false);
        if (phased)
        {
            // Exit time < 1 on a looping state = checked once per walk cycle at that phase.
            Link(sWalk, sStop, 0.25f, stopExit, false);
            Link(sWalk, sStopMirror, 0.25f, stopMirrorExit, false);
        }
        else
        {
            Link(sWalk, sStop, 0.30f, null, false);
        }
        foreach (var s in new[] { sStop, sStopMirror })
        {
            if (s == null) continue;
            Link(s, sIdle, 0.30f, 0.80f, null);
            Link(s, sStart, 0.25f, null, true);
        }

        // --- Optional turn-in-place states (root rotation drives the body; see NPCMotor.ApplyRootMotion) ---
        string turnInfo = "no turn clips";
        if (System.IO.File.Exists(TurnLeftFbx) && System.IO.File.Exists(TurnRightFbx) &&
            ConfigureClip(TurnLeftFbx, false, true, false) & ConfigureClip(TurnRightFbx, false, true, false))
        {
            var left = LoadClip(TurnLeftFbx);
            var right = LoadClip(TurnRightFbx);
            float leftYaw = TurnAngle(left), rightYaw = TurnAngle(right);
            // Unity yaw: positive = clockwise = to the right. Swap if the files are named the other way round.
            if (!float.IsNaN(leftYaw) && !float.IsNaN(rightYaw) && leftYaw > 0f && rightYaw < 0f)
            {
                (left, right) = (right, left);
                (leftYaw, rightYaw) = (rightYaw, leftYaw);
                Debug.LogWarning("[NPCSetup] 'Left Turn' actually turns right (and vice versa); swapped them.");
            }

            var sTurnL = sm.AddState("TurnLeft", new Vector3(300f, -200f));
            sTurnL.motion = left;
            sTurnL.tag = "Turn";
            var sTurnR = sm.AddState("TurnRight", new Vector3(300f, 200f));
            sTurnR.motion = right;
            sTurnR.tag = "Turn";

            Link(sIdle, sTurnL, 0.15f, null, null).AddCondition(AnimatorConditionMode.Less, -0.5f, "Turn");
            Link(sIdle, sTurnR, 0.15f, null, null).AddCondition(AnimatorConditionMode.Greater, 0.5f, "Turn");
            foreach (var s in new[] { sTurnL, sTurnR })
            {
                Link(s, sIdle, 0.25f, null, null).AddCondition(AnimatorConditionMode.Equals, 0f, "Turn");   // facing it: stop early
                Link(s, sIdle, 0.15f, 0.92f, null);                                                          // clip finished
                Link(s, sStart, 0.20f, null, true);                                                          // set off walking
            }
            turnInfo = $"turn clips: left {leftYaw:0}°, right {rightYaw:0}°";
        }

        // P0: the rebuild clears the base layer, so put the Run state back (no-op without a Run clip).
        string runInfo = NPCRunSetup.Apply(controller, false);
        // D3-B: and the Jog state (parameters only without a Jog clip).
        runInfo += " " + NPCJogSetup.Apply(controller, false);
        // B2: and the pose states (Sit / Lie / Stab / Crying).
        runInfo += " " + NPCPoseSetup.Apply(controller, false);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log($"[NPCSetup] {runInfo}");
        Debug.Log($"[NPCSetup] Locomotion animator rebuilt: {ControllerPath}. " +
                  (phased ? $"Phase-matched: walk offset {walkOffset:0.00}, stop at {stopExit:0.00} / mirrored stop at {stopMirrorExit:0.00}."
                          : "Not phase-matched.") + $" {turnInfo}.");
        return controller;
    }

    /// <summary>
    /// "Which foot is forward" over a Humanoid clip: LeftFootT.z - RightFootT.z (body space, z = forward).
    /// Positive = left foot ahead. Times are normalized (0..1).
    /// </summary>
    class FootPhase
    {
        AnimationCurve left, right;
        float length;
        bool loop;

        public static FootPhase From(AnimationClip clip, bool loop)
        {
            if (clip == null) return null;
            AnimationCurve l = null, r = null;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.propertyName == "LeftFootT.z") l = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "RightFootT.z") r = AnimationUtility.GetEditorCurve(clip, b);
            }
            if (l == null || r == null) return null;
            return new FootPhase { left = l, right = r, length = clip.length, loop = loop };
        }

        public float Value(float n)
        {
            n = loop ? Mathf.Repeat(n, 1f) : Mathf.Clamp01(n);
            float t = n * length;
            return left.Evaluate(t) - right.Evaluate(t);
        }

        public float Slope(float n)
        {
            const float h = 0.02f;
            float a = loop ? n - h : Mathf.Max(0f, n - h);
            float b = loop ? n + h : Mathf.Min(1f, n + h);
            return Value(b) - Value(a);
        }

        /// <summary>Normalized time in this (looping) clip whose foot position matches, moving the same way.</summary>
        public float Find(float target, float targetSlope)
        {
            float best = 0f, bestScore = float.MaxValue;
            for (int i = 0; i < 200; i++)
            {
                float n = i / 200f;
                float score = Mathf.Abs(Value(n) - target);
                if (Mathf.Sign(Slope(n)) != Mathf.Sign(targetSlope)) score += 1000f;   // same foot, same direction
                if (score < bestScore) { bestScore = score; best = n; }
            }
            return best;
        }
    }

    static void UseRate(AnimatorState state)
    {
        state.speedParameterActive = true;
        state.speedParameter = "WalkSpeed";
    }

    internal static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float duration, float? exitTime, bool? isMoving)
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
        return t;
    }

    internal static AnimationClip LoadClip(string fbxPath) =>
        AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

    /// <summary>Signed yaw (degrees) the clip's root turns from start to end; NaN if it has no root curves.</summary>
    static float TurnAngle(AnimationClip clip)
    {
        if (clip == null) return float.NaN;
        AnimationCurve qx = null, qy = null, qz = null, qw = null;
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            switch (b.propertyName)
            {
                case "RootQ.x": qx = AnimationUtility.GetEditorCurve(clip, b); break;
                case "RootQ.y": qy = AnimationUtility.GetEditorCurve(clip, b); break;
                case "RootQ.z": qz = AnimationUtility.GetEditorCurve(clip, b); break;
                case "RootQ.w": qw = AnimationUtility.GetEditorCurve(clip, b); break;
            }
        }
        if (qx == null || qy == null || qz == null || qw == null) return float.NaN;
        float Yaw(float t) => new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t)).eulerAngles.y;
        return Mathf.DeltaAngle(Yaw(0f), Yaw(clip.length));
    }

    internal static float HorizontalSpeed(AnimationClip clip)
    {
        if (clip == null) return 0f;
        Vector3 v = clip.averageSpeed;
        return new Vector2(v.x, v.z).magnitude;
    }

    // Humanoid: rotation and height baked into the pose (no turning / bobbing of the root).
    // Locomotion clips keep XZ as root motion, which NPCMotor uses to move the body (feet never slide).
    // Idle bakes XZ into the pose too, so standing never drifts.
    // Turn clips: bakeRotation = false, so their root rotation becomes root motion that NPCMotor applies.
    internal static bool ConfigureClip(string fbxPath, bool loop, bool bakeXZ, bool bakeRotation = true)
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
            if (c.lockRootRotation != bakeRotation) { c.lockRootRotation = bakeRotation; dirty = true; }
            // Baked: keep the original orientation. Turn clips: body orientation, the usual base for root rotation.
            if (c.keepOriginalOrientation != bakeRotation) { c.keepOriginalOrientation = bakeRotation; dirty = true; }
            if (!c.lockRootHeightY) { c.lockRootHeightY = true; dirty = true; }
            if (!c.heightFromFeet) { c.heightFromFeet = true; dirty = true; }
            if (c.keepOriginalPositionY) { c.keepOriginalPositionY = false; dirty = true; }
            if (c.lockRootPositionXZ != bakeXZ) { c.lockRootPositionXZ = bakeXZ; dirty = true; }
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
    [MenuItem("FarmSide/Tools/Build/NPC/Place NPC In Active Scene", false, 1020)]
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
            EditorUtility.DisplayDialog("NPC", "NPC.prefab not found. Run 'FarmSide/Tools/Build/NPC/Build NPC Prefab' first.", "OK");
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
    [MenuItem("FarmSide/Tools/Debug/NPC/Create Sandbox Scene", false, 1020)]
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
