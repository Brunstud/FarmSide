using System.Linq;
using FarmSide.Menu;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

static class FaceLightGuardMenu
{
    const string SetupCommand = "FarmSide/Tools/Build/NPC/Setup Face Light Guard";
    const string LogCommand = "FarmSide/Tools/Debug/Log Face Light";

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
        var guard = Object.FindObjectsByType<NpcFaceLightGuard>().FirstOrDefault(g => g.isActiveAndEnabled &&
            g.gameObject.scene.path == MenuFarmSpawn.NpcScenePath);
        if (guard == null) { Debug.LogWarning("[FaceLight] Start Play mode with an enabled guard in Shicheng_NPC."); return; }
        guard.LogForTenSeconds();
    }
}
