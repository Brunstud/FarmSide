using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FarmSide.Menu;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UniVRM10;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

static class FaceLightGuardMenu
{
    const string SetupCommand = "FarmSide/Tools/Build/NPC/Setup Face Light Guard";
    const string LogCommand = "FarmSide/Tools/Debug/Log Face Light";
    const string VerifyCommand = "FarmSide/Tools/NPC/Verify Face Light";

    static readonly string[] GuardProperties =
    {
        FaceLightMath.ColorProperty,
        FaceLightMath.ShadeColorProperty,
        FaceLightMath.EmissionColorProperty,
        FaceLightMath.EmissionMapProperty,
        FaceLightMath.BaseMapProperty,
    };

    [MenuItem(SetupCommand, true)]
    static bool CanSetUp() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(SetupCommand)]
    static void SetUp()
    {
        var config = AssetDatabase.LoadAssetAtPath<FaceLightConfig>(FaceLightConfig.AssetPath);
        if (config == null) { Debug.LogWarning("[FaceLight] Config asset missing: " + FaceLightConfig.AssetPath); return; }

        var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);
        // The farm binds NpcActor at runtime. NPCMotor is the scene's persistent NPC root.
        var motors = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<NPCMotor>(true)).ToArray();
        if (motors.Length != 1)
        {
            Debug.LogWarning($"[FaceLight] Expected one NPC motor in {scene.name}, found {motors.Length}.");
            return;
        }

        var motor = motors[0];
        var guard = motor.GetComponent<NpcFaceLightGuard>();
        using var existing = guard != null ? new SerializedObject(guard) : null;
        if (existing != null && existing.FindProperty("config").objectReferenceValue != null)
        {
            Debug.Log("[FaceLight] Guard already configured.", guard);
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Setup Face Light Guard");
        if (guard == null) guard = Undo.AddComponent<NpcFaceLightGuard>(motor.gameObject);
        using (var serialized = new SerializedObject(guard))
        {
            serialized.FindProperty("config").objectReferenceValue = config;
            serialized.ApplyModifiedProperties();
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(guard);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(group);
        Debug.Log($"[FaceLight] Guard configured. Save {scene.name} to keep it.", guard);
    }

    [MenuItem(LogCommand, true)]
    static bool CanLog() => EditorApplication.isPlaying;

    [MenuItem(LogCommand)]
    static void Log()
    {
        var guard = UnityEngine.Object.FindObjectsByType<NpcFaceLightGuard>().FirstOrDefault(g => g.isActiveAndEnabled &&
            g.gameObject.scene.path == MenuFarmSpawn.NpcScenePath);
        if (guard == null) { Debug.LogWarning("[FaceLight] Start Play mode with an enabled guard in Shicheng_NPC."); return; }
        guard.LogForTenSeconds();
    }

    [MenuItem(VerifyCommand)]
    static void VerifyFaceLight()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("[VerifyFaceLight] Enter Play mode first so live MaterialPropertyBlock, lights, and Volume stack values can be inspected.");
            return;
        }

        var sb = new StringBuilder(2048);
        sb.AppendLine("=== Verify Face Light (Play Mode) ===");

        // 1. Locate active Kuri instance(s) and check NpcFaceLightGuard presence / enabled state.
        var motors = UnityEngine.Object.FindObjectsByType<NPCMotor>(FindObjectsInactive.Include);
        var menuKuri = UnityEngine.Object.FindObjectsByType<MenuKuriPresenter>(FindObjectsInactive.Include);
        var guards = UnityEngine.Object.FindObjectsByType<NpcFaceLightGuard>(FindObjectsInactive.Include);

        GameObject kuriRoot = null;
        if (motors.Length > 0)
        {
            var farmMotor = motors.FirstOrDefault(m => m.gameObject.scene.path == MenuFarmSpawn.NpcScenePath) ?? motors[0];
            kuriRoot = farmMotor.gameObject;
        }
        else if (menuKuri.Length > 0)
        {
            kuriRoot = menuKuri[0].gameObject;
        }
        else
        {
            var vrm = UnityEngine.Object.FindAnyObjectByType<Vrm10Instance>(FindObjectsInactive.Include);
            if (vrm != null) kuriRoot = vrm.gameObject;
        }

        sb.AppendLine($"Guards in loaded scenes: {guards.Length}");
        foreach (var g in guards)
            sb.AppendLine($"  - {HierarchyPath(g.transform)} (scene={g.gameObject.scene.name}, enabled={g.enabled}, activeAndEnabled={g.isActiveAndEnabled}, status=\"{g.DebugStatus}\")");

        if (kuriRoot == null)
        {
            sb.AppendLine("Active Kuri instance: NOT FOUND in loaded scenes.");
            Debug.LogWarning(sb.ToString());
            return;
        }

        var targetGuard = kuriRoot.GetComponent<NpcFaceLightGuard>();
        sb.AppendLine($"Active Kuri instance: {HierarchyPath(kuriRoot.transform)} (scene={kuriRoot.scene.name}, activeInHierarchy={kuriRoot.activeInHierarchy})");
        sb.AppendLine($"NpcFaceLightGuard on Kuri: {(targetGuard != null ? $"YES (enabled={targetGuard.enabled}, activeAndEnabled={targetGuard.isActiveAndEnabled}, {targetGuard.DebugStatus})" : "NO")}");
        if (targetGuard != null)
        {
            using var so = new SerializedObject(targetGuard);
            var cfg = so.FindProperty("config")?.objectReferenceValue as FaceLightConfig;
            if (cfg != null)
                sb.AppendLine($"  Config: {cfg.name} (lower={cfg.lowerLuminance}, upper={cfg.upperLuminance}, kMin={cfg.kMin}, kMax={cfg.kMax}, lift={cfg.liftStrength}, maxFaceLuminance={cfg.maxFaceLuminance})");
            else
                sb.AppendLine("  Config: MISSING");
        }

        // 2. Inspect every face renderer, shader name, property existence, and current values.
        var vrmInstance = kuriRoot.GetComponentInChildren<Vrm10Instance>(true);
        var modelRoot = vrmInstance != null ? vrmInstance.transform : kuriRoot.transform;
        var renderers = modelRoot.GetComponentsInChildren<Renderer>(true)
            .Where(IsFaceOrSkinRenderer)
            .ToArray();

        Renderer primaryFaceRenderer = null;
        var slotBlock = new MaterialPropertyBlock();
        var rendererBlock = new MaterialPropertyBlock();
        sb.AppendLine($"Face/Skin Renderers ({renderers.Length}):");
        foreach (var renderer in renderers)
        {
            bool isFaceMesh = renderer.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              renderer.sharedMaterials.Any(m => m != null && m.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0);
            if (primaryFaceRenderer == null && isFaceMesh) primaryFaceRenderer = renderer;

            renderer.GetPropertyBlock(rendererBlock);
            sb.AppendLine($"  Renderer: {HierarchyPath(renderer.transform)} (type={renderer.GetType().Name}, enabled={renderer.enabled}, layer={LayerMask.LayerToName(renderer.gameObject.layer)}, hasMPB={renderer.HasPropertyBlock()}, rendererMPBEmpty={rendererBlock.isEmpty})");
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var mat = materials[i];
                if (mat == null)
                {
                    sb.AppendLine($"    [{i}] <null material>");
                    continue;
                }
                string shaderName = mat.shader != null ? mat.shader.name : "<null shader>";
                string keywords = mat.shaderKeywords != null && mat.shaderKeywords.Length > 0 ? string.Join(",", mat.shaderKeywords) : "<none>";
                sb.AppendLine($"    [{i}] Material='{mat.name}', Shader='{shaderName}', Keywords=[{keywords}]");

                renderer.GetPropertyBlock(slotBlock, i);
                foreach (var prop in GuardProperties)
                {
                    int id = Shader.PropertyToID(prop);
                    bool hasOnMat = mat.HasProperty(id);
                    bool inShader = mat.shader != null && mat.shader.FindPropertyIndex(prop) >= 0;
                    string matVal = ReadMaterialValue(mat, prop, id, hasOnMat);
                    string slotMpbVal = ReadBlockValue(slotBlock, prop, id);
                    string renMpbVal = ReadBlockValue(rendererBlock, prop, id);
                    sb.AppendLine($"      {prop}: existsOnShader={inShader} (mat.HasProperty={hasOnMat}) | mat={matVal} | slotMPB={slotMpbVal} | rendererMPB={renMpbVal}");
                }
            }
        }

        // 3. List lights that can reach the face (Directional + Additional) and report intensities.
        var animator = vrmInstance != null ? vrmInstance.GetComponentInChildren<Animator>(true) : kuriRoot.GetComponentInChildren<Animator>(true);
        Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        Vector3 faceNormal = head != null ? head.forward : kuriRoot.transform.forward;
        Vector3 facePos = head != null ? head.position + 0.08f * faceNormal :
            (primaryFaceRenderer != null ? primaryFaceRenderer.bounds.center : kuriRoot.transform.position + Vector3.up * 1.5f);
        int faceLayerMask = primaryFaceRenderer != null ? (1 << primaryFaceRenderer.gameObject.layer) : (1 << kuriRoot.layer);

        var allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
        sb.AppendLine($"Ambient: mode={RenderSettings.ambientMode}, intensity={RenderSettings.ambientIntensity:0.###}, ambientLight={RenderSettings.ambientLight}, sun={(RenderSettings.sun != null ? RenderSettings.sun.name : "<none>")}");
        sb.AppendLine("Lights affecting face:");
        int hitCount = 0;
        foreach (var light in allLights)
        {
            if (!light.isActiveAndEnabled) continue;
            bool layerMatch = (light.cullingMask & faceLayerMask) != 0;
            if (light.type == LightType.Directional)
            {
                float dot = Vector3.Dot(faceNormal, -light.transform.forward);
                sb.AppendLine($"  [Directional] '{light.name}' (scene={light.gameObject.scene.name}): intensity={light.intensity:0.###}, color={light.color}, bake={light.bakingOutput.lightmapBakeType}, layerMatch={layerMatch}, dot={dot:0.###}");
                hitCount++;
                continue;
            }
            if (!layerMatch) continue;
            float dist = Vector3.Distance(light.transform.position, facePos);
            if (dist > light.range) continue;
            Vector3 dir = dist > 0.0001f ? (light.transform.position - facePos) / dist : faceNormal;
            float addDot = Vector3.Dot(faceNormal, dir);
            sb.AppendLine($"  [Additional/{light.type}] '{light.name}' (scene={light.gameObject.scene.name}): intensity={light.intensity:0.###}, color={light.color}, range={light.range:0.##}, dist={dist:0.##}, bake={light.bakingOutput.lightmapBakeType}, dot={addDot:0.###}");
            hitCount++;
        }
        if (hitCount == 0) sb.AppendLine("  <none>");

        // 4. Report URP, Camera PostProcessing, and Volume Bloom & Tonemapping settings.
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
            sb.AppendLine($"URP Asset: '{urp.name}', supportsHDR={urp.supportsHDR}, useSRPBatcher={urp.useSRPBatcher}, mainLight={urp.mainLightRenderingMode}, addLights={urp.additionalLightsRenderingMode} (limit={urp.maxAdditionalLightsCount})");
        else
            sb.AppendLine($"Active RenderPipeline: {(GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "<Built-in>")}");

        var cam = Camera.main;
        if (cam != null)
        {
            var camData = cam.GetUniversalAdditionalCameraData();
            sb.AppendLine($"Main Camera '{cam.name}': allowHDR={cam.allowHDR}, renderPostProcessing={(camData != null ? camData.renderPostProcessing.ToString() : "N/A")}, volumeLayerMask={(camData != null ? camData.volumeLayerMask.value.ToString() : "N/A")}");
        }

        var stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
        if (stack != null)
        {
            var bloom = stack.GetComponent<Bloom>();
            var tonemapping = stack.GetComponent<Tonemapping>();
            sb.AppendLine(bloom != null
                ? $"Volume Stack Bloom: active={bloom.active}, IsActive={bloom.IsActive()}, threshold={bloom.threshold.value} (override={bloom.threshold.overrideState}), intensity={bloom.intensity.value} (override={bloom.intensity.overrideState}), scatter={bloom.scatter.value}, clamp={bloom.clamp.value}, highQuality={bloom.highQualityFiltering.value}"
                : "Volume Stack Bloom: <null>");
            sb.AppendLine(tonemapping != null
                ? $"Volume Stack Tonemapping: active={tonemapping.active}, IsActive={tonemapping.IsActive()}, mode={tonemapping.mode.value} (override={tonemapping.mode.overrideState})"
                : "Volume Stack Tonemapping: <null>");
        }
        else
        {
            sb.AppendLine("VolumeManager stack: <null>");
        }

        var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude);
        sb.AppendLine($"Active Volumes in scenes ({volumes.Length}):");
        foreach (var v in volumes)
            sb.AppendLine($"  - '{v.name}' (scene={v.gameObject.scene.name}, isGlobal={v.isGlobal}, priority={v.priority}, weight={v.weight}, profile={(v.sharedProfile != null ? v.sharedProfile.name : "<null>")})");

        Debug.Log(sb.ToString(), targetGuard != null ? targetGuard : kuriRoot);
    }

    static bool IsFaceOrSkinRenderer(Renderer r)
    {
        if (r == null) return false;
        if (r.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0 ||
            r.name.IndexOf("body", StringComparison.OrdinalIgnoreCase) >= 0 ||
            r.name.IndexOf("skin", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        foreach (var m in r.sharedMaterials)
            if (m != null && (m.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.name.IndexOf("skin", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;
        return false;
    }

    static string ReadMaterialValue(Material mat, string prop, int id, bool exists)
    {
        if (!exists) return "<missing>";
        if (prop.EndsWith("Map", StringComparison.Ordinal) || prop == FaceLightMath.BaseMapProperty)
        {
            var tex = mat.GetTexture(id);
            return tex != null ? tex.name : "<null>";
        }
        Color c = mat.GetColor(id);
        return $"sRGB({c.r:0.###},{c.g:0.###},{c.b:0.###},{c.a:0.###})";
    }

    static string ReadBlockValue(MaterialPropertyBlock block, string prop, int id)
    {
        if (block == null || block.isEmpty) return "<empty>";
        if (prop.EndsWith("Map", StringComparison.Ordinal) || prop == FaceLightMath.BaseMapProperty)
            return block.HasTexture(id) ? (block.GetTexture(id)?.name ?? "<null>") : "<unset>";
        if (!block.HasColor(id)) return "<unset>";
        Color c = block.GetColor(id);
        return $"sRGB({c.r:0.###},{c.g:0.###},{c.b:0.###},{c.a:0.###})";
    }

    static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent) + "/" + t.name;
}
