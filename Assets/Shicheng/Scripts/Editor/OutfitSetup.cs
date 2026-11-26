using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DeskSide.Avatar;
using FarmSide.Menu;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UniVRM10;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// O1: FarmSide/Tools/Build/NPC/Setup Outfits and Validate Outfits (Docs/Systems/Outfit.md).
/// Setup makes one thin Resources prefab per outfit (an instance of the VRM, nothing copied: the VRM files stay where they are,
/// other tools find them by path) and puts NpcOutfit on the NPC in Shicheng_NPC. Only what is missing is created.
/// </summary>
static class OutfitSetup
{
    const string SetupCommand = "FarmSide/Tools/Build/NPC/Setup Outfits";
    const string ValidateCommand = "FarmSide/Tools/Build/NPC/Validate Outfits";
    const string VrmFolder = "Assets/Shicheng/Characters/";
    const string PrefabFolder = "Assets/Shicheng/Story/Resources/" + NpcOutfit.ResourceFolder;

    static readonly (string Key, string Vrm)[] Models =
    {
        (OutfitKeys.Work, "NPC_Farm.vrm"),
        (OutfitKeys.Stargazing, "NPC_Stargaze.vrm"),
        (OutfitKeys.Kitchen, "NPC_Baker.vrm"),
        (OutfitKeys.Sleepwear, "NPC_Sleepwear.vrm"),
    };

    /// <summary>What ExpressionController, BlinkController and LipSyncDriver write to.</summary>
    static readonly ExpressionPreset[] Presets =
    {
        ExpressionPreset.neutral, ExpressionPreset.happy, ExpressionPreset.relaxed, ExpressionPreset.sad, ExpressionPreset.angry,
        ExpressionPreset.surprised, ExpressionPreset.blink, ExpressionPreset.aa, ExpressionPreset.ih, ExpressionPreset.ou,
        ExpressionPreset.ee, ExpressionPreset.oh,
    };

    static string PrefabPath(string key) => PrefabFolder + "/" + key + ".prefab";

    [MenuItem(SetupCommand, true)]
    [MenuItem(ValidateCommand, true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(SetupCommand, false, 1024)]
    static void Setup()
    {
        var done = new List<string>();
        var previousActive = SceneManager.GetActiveScene();
        int undoGroup = -1;
        try
        {
            CreatePrefabs(done);

            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);
            var motors = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NPCMotor>(true)).ToArray();
            if (motors.Length != 1) throw new InvalidOperationException($"Shicheng_NPC must contain exactly one NPC, found {motors.Length}.");
            var root = motors[0].gameObject;

            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Outfits");
            var outfit = root.GetComponent<NpcOutfit>();
            if (outfit == null)
            {
                outfit = Undo.AddComponent<NpcOutfit>(root);
                done.Add(root.name + " + NpcOutfit");
            }
            Undo.RecordObject(outfit, "Setup Outfits");
            int before = done.Count;
            foreach (var entry in NpcOutfit.DefaultEntries())
                if (!outfit.outfits.Any(e => e != null && e.key == entry.key)) { outfit.outfits.Add(entry); done.Add("entry " + entry.key); }
            if (outfit.avatarLoader == null && root.TryGetComponent<AvatarLoader>(out var loader)) { outfit.avatarLoader = loader; done.Add("AvatarLoader"); }
            if (outfit.motor == null) { outfit.motor = motors[0]; done.Add("NPCMotor"); }
            if (outfit.gaze == null && root.TryGetComponent<NPCGaze>(out var gaze)) { outfit.gaze = gaze; done.Add("NPCGaze"); }
            if (outfit.avatarLoader == null) Debug.LogWarning("[Outfit] the NPC has no AvatarLoader: run FarmSide/Tools/Build/NPC/Add Speech And Subtitles first.", root);
            if (done.Count > before || done.Contains(root.name + " + NpcOutfit"))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(outfit);
                EditorUtility.SetDirty(outfit);
                EditorSceneManager.MarkSceneDirty(scene);
            }
            Undo.CollapseUndoOperations(undoGroup);
            undoGroup = -1;
            Debug.Log(done.Count > 0 ? $"[Outfit] Setup: {string.Join(", ", done)}. Save Shicheng_NPC." : "[Outfit] Everything already exists; nothing changed.", root);
        }
        catch (Exception error)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogError($"[Outfit] Setup Outfits stopped: {error.Message}");
        }
        finally
        {
            if (previousActive.isLoaded && previousActive != SceneManager.GetActiveScene()) SceneManager.SetActiveScene(previousActive);
        }
    }

    static void CreatePrefabs(List<string> done)
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(PrefabFolder).Replace('\\', '/'), Path.GetFileName(PrefabFolder));
        foreach (var (key, file) in Models)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(key)) != null) continue;
            var vrm = AssetDatabase.LoadAssetAtPath<GameObject>(VrmFolder + file);
            if (vrm == null) { Debug.LogError($"[Outfit] {VrmFolder}{file} not found; '{key}' has no model."); continue; }
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(vrm);
            try { PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath(key)); }
            finally { UnityEngine.Object.DestroyImmediate(temp); }
            done.Add(PrefabPath(key));
        }
    }

    [MenuItem(ValidateCommand, false, 1025)]
    static void Validate()
    {
        var sb = new StringBuilder("[Outfit] Validate Outfits\nkey | VRM | Humanoid | bones | head (m) | missing expressions | prefab -> VRM | textures (MB, this Editor)\n");
        int problems = 0;
        foreach (var (key, file) in Models)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(VrmFolder + file);
            if (asset == null)
            {
                problems++;
                sb.Append($"{key} | {file} MISSING\n");
                continue;
            }
            var animator = asset.GetComponentInChildren<Animator>(true);
            bool human = animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;
            int bones = human ? Enumerable.Range(0, (int)HumanBodyBones.LastBone).Count(b => animator.GetBoneTransform((HumanBodyBones)b) != null) : 0;
            var head = human ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

            var vrm = asset.GetComponentInChildren<Vrm10Instance>(true);
            var missing = new List<string>();
            foreach (var preset in Presets)
                if (vrm == null || vrm.Vrm == null || !vrm.Vrm.Expression.Clips.Any(c => c.Preset == preset && c.Clip.MorphTargetBindings.Length > 0))
                    missing.Add(preset.ToString());

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(key));
            bool linked = prefab != null && AssetDatabase.GetDependencies(PrefabPath(key), true).Contains(VrmFolder + file);
            long bytes = AssetDatabase.LoadAllAssetsAtPath(VrmFolder + file).OfType<Texture>()
                .Sum(t => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t));

            if (!human || missing.Count > 0 || !linked) problems++;
            sb.Append($"{key} | {file} | {(human ? "yes" : "NO")} | {bones} | {(head != null ? head.position.y.ToString("0.000") : "-")} | ")
              .Append(missing.Count == 0 ? "none" : string.Join(" ", missing))
              .Append($" | {(prefab == null ? "MISSING (run Setup Outfits)" : linked ? "ok" : "WRONG MODEL")} | {bytes / 1048576f:0}\n");
        }
        if (problems == 0) Debug.Log(sb.ToString());
        else Debug.LogWarning($"{sb}{problems} outfit(s) with problems.");
    }
}
