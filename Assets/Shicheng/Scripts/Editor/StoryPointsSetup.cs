using System;
using System.Linq;
using FarmSide.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

static class StoryPointsSetup
{
    const string Command = "FarmSide/Tools/Build/NPC/Setup Story Points";
    const string UndoName = "Setup Story Points";
    const string FarmLifeId = "FarmLife_PlayerSpawn";

    [MenuItem(Command, true)]
    static bool CanSetup() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Command)]
    static void Setup()
    {
        var previousActive = SceneManager.GetActiveScene();
        int undoGroup = -1;
        try
        {
            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded)
                scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);

            var roots = scene.GetRootGameObjects().Select(root => root.transform).ToArray();
            var transforms = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            var story = UniqueNamed(roots, "StoryPoints");
            var spawns = UniqueNamed(ChildrenOf(story), "PlayerSpawns");
            var navigation = UniqueNamed(ChildrenOf(story), "NPCNavigation");
            var anchors = UniqueNamed(ChildrenOf(story), "StoryAnchors");
            var day1 = UniqueNamed(transforms, MenuFarmSpawn.Day1SpawnId);
            var farmLife = UniqueNamed(transforms, FarmLifeId);
            var namedBed = UniqueNamed(transforms, MenuFarmSpawn.BedSideId);
            var unconfiguredBed = namedBed != null ? namedBed.GetComponent<NPCPoint>() : null;
            var bed = SingleBedPoint(scene);
            if (bed != null && namedBed != null && namedBed != bed.transform)
                throw new InvalidOperationException("Resolve the separate bed_side object and NPCPoint before setup.");
            if (bed == null && unconfiguredBed != null && !string.IsNullOrWhiteSpace(unconfiguredBed.id))
                throw new InvalidOperationException("The existing bed_side object has a different NPCPoint ID.");

            if (!SceneManager.SetActiveScene(scene))
                throw new InvalidOperationException("Could not activate Shicheng_NPC for point setup.");
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            bool changed = false;
            story ??= Create("StoryPoints", null);
            spawns ??= Create("PlayerSpawns", story);
            navigation ??= Create("NPCNavigation", story);
            if (anchors == null) Create("StoryAnchors", story);
            day1 ??= Create(MenuFarmSpawn.Day1SpawnId, spawns, true);
            farmLife ??= Create(FarmLifeId, spawns, true);
            if (bed == null)
            {
                namedBed ??= Create(MenuFarmSpawn.BedSideId, navigation, true);
                bed = unconfiguredBed != null ? unconfiguredBed : Undo.AddComponent<NPCPoint>(namedBed.gameObject);
                Undo.RecordObject(bed, UndoName);
                bed.id = MenuFarmSpawn.BedSideId;
                changed = true;
            }

            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            undoGroup = -1;
            Selection.activeGameObject = day1.gameObject;
            Validate(day1, farmLife, bed);

            Transform Create(string name, Transform parent, bool worldOrigin = false)
            {
                var item = new GameObject(name);
                item.transform.SetParent(parent, false);
                if (worldOrigin) item.transform.position = Vector3.zero;
                Undo.RegisterCreatedObjectUndo(item, UndoName);
                changed = true;
                return item.transform;
            }
        }
        catch (Exception error)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogWarning($"[Story Points] {error.Message}");
        }
        finally
        {
            if (previousActive.isLoaded && previousActive != SceneManager.GetActiveScene())
                SceneManager.SetActiveScene(previousActive);
        }
    }

    static Transform[] ChildrenOf(Transform parent) => parent != null ? parent.Cast<Transform>().ToArray() : Array.Empty<Transform>();

    static Transform UniqueNamed(Transform[] items, string name)
    {
        var matches = items.Where(item => item.name == name).ToArray();
        if (matches.Length > 1) throw new InvalidOperationException($"Resolve duplicate objects named '{name}' before setup.");
        return matches.SingleOrDefault();
    }

    static NPCPoint SingleBedPoint(Scene target)
    {
        NPCPoint bed = null;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || (scene != target && scene.path != MenuSceneFlow.MainPath &&
                scene.name != "Shicheng_Finale" && !SceneBootstrap.Scenes.Contains(scene.name))) continue;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var point in root.GetComponentsInChildren<NPCPoint>(true))
                {
                    if (point.id != MenuFarmSpawn.BedSideId) continue;
                    if (scene != target || bed != null)
                        throw new InvalidOperationException($"Resolve the existing NPCPoint 'bed_side' in {scene.name} before setup.");
                    bed = point;
                }
        }
        return bed;
    }

    static void Validate(Transform day1, Transform farmLife, NPCPoint bed)
    {
        if (MenuFarmSpawn.FindDay1Marker(null) != day1)
            Debug.LogWarning("[Story Points] The default Day 1 path or ID does not resolve to this marker.", day1);
        var config = AssetDatabase.LoadAssetAtPath<MenuConfig>("Assets/Shicheng/Menu/MenuConfig.asset");
        if (config != null && MenuFarmSpawn.FindDay1Marker(config.day1SpawnPath) != day1)
            Debug.LogWarning("[Story Points] MenuConfig.day1SpawnPath selects another marker or does not resolve. Clear it to use this Day 1 marker.", config);
        foreach (var issue in MenuFarmSpawn.PlacementIssues(day1, bed))
            Debug.LogWarning($"[Story Points] {issue}", bed);
        if (MenuFarmSpawn.IsAtOrigin(farmLife))
            Debug.LogWarning("[Story Points] FarmLife_PlayerSpawn is still at the world origin. It is reserved for a future mode.", farmLife);
        Debug.Log("[Story Points] Shicheng_NPC is open. Position the markers, then save the scene. Re-run setup with the farm scenes open to validate the baked NavMesh.", day1);
    }
}
