using System;
using System.Linq;
using FarmSide.Menu;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

static class StoryPointsSetup
{
    const string SetupCommand = "FarmSide/Tools/Build/NPC/Setup Story Points";
    const string ValidateCommand = "FarmSide/Tools/Validation/Story/Validate Story Points";
    const string ConfigureCommand = "FarmSide/Tools/Build/NPC/Confirm Selected Story Points";
    const string Navigation = "NPCNavigation";

    static readonly (string Group, string Id)[] Points =
    {
        ("PlayerSpawns", MenuFarmSpawn.Day1SpawnId),
        ("PlayerSpawns", "FarmLife_PlayerSpawn"),
        ("PlayerSpawns", "Day2_WakeSpawn"),
        ("PlayerSpawns", "Chase1_Checkpoint"),
        ("PlayerSpawns", "ending_return_spawn"),
        (Navigation, MenuFarmSpawn.BedSideId),
        (Navigation, "farmhouse_door"),
        (Navigation, "kitchen_stove"),
        (Navigation, "dining_table"),
        (Navigation, "fireplace"),
        (Navigation, "farm_field"),
        (Navigation, "sheep_pen"),
        (Navigation, "cemetery"),
        (Navigation, "study_room"),
        (Navigation, "basement_entrance"),
        (Navigation, "front_gate"),
        ("StoryAnchors", "mirror_search"),
        ("StoryAnchors", "tea_table"),
        ("StoryAnchors", "grave_memory"),
        ("StoryAnchors", "stargazing"),
        ("StoryAnchors", "front_gate_alarm"),
        ("EndingAnchors", "ending_b_kuri_wait"),
    };

    [MenuItem(SetupCommand, true)]
    [MenuItem(ValidateCommand, true)]
    static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(ConfigureCommand, true)]
    static bool CanConfirm() => CanEdit() && Selection.gameObjects.Any(IsStoryMarker);

    [MenuItem(ConfigureCommand, false, 1020)]
    static void Confirm()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Confirm Story Point Placement");
        foreach (var item in Selection.gameObjects.Where(IsStoryMarker))
        {
            var state = new SerializedObject(item.GetComponent<StoryPointPlacement>());
            state.FindProperty("configured").boolValue = true;
            if (state.ApplyModifiedProperties()) EditorSceneManager.MarkSceneDirty(item.scene);
        }
        Undo.CollapseUndoOperations(group);
        ValidateOpenScene();
    }

    static bool IsStoryMarker(GameObject item) => item.scene.path == MenuFarmSpawn.NpcScenePath &&
        item.GetComponent<StoryPointPlacement>() != null;

    [MenuItem(SetupCommand, false, 1020)]
    static void Setup()
    {
        var previousActive = SceneManager.GetActiveScene();
        int undoGroup = -1;
        try
        {
            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);

            var roots = scene.GetRootGameObjects().Select(root => root.transform).ToArray();
            var all = AllTransforms(scene);
            var story = roots.SingleOrDefault(root => root.name == "StoryPoints");
            var groups = Points.Select(point => point.Group).Distinct().ToDictionary(group => group,
                group => story != null ? story.Cast<Transform>().SingleOrDefault(child => child.name == group) : null);
            var matches = Points.ToDictionary(point => point.Id, point =>
            {
                var candidates = FindCandidates(all, point.Id);
                if (candidates.Length > 1) throw new InvalidOperationException($"'{point.Id}' matches {candidates.Length} scene objects.");
                return candidates.SingleOrDefault();
            });

            foreach (var (group, id) in Points)
            {
                var existing = matches[id];
                if (existing == null) continue;
                if (existing.parent == null || existing.parent != groups[group])
                    throw new InvalidOperationException($"'{id}' is outside StoryPoints/{group}. Move it there in the Editor while preserving its world pose.");
                var navigation = existing.GetComponent<NPCPoint>();
                var state = existing.GetComponent<StoryPointPlacement>();
                if ((navigation != null && (group != Navigation || (!string.IsNullOrWhiteSpace(navigation.id) && navigation.id != id))) ||
                    (state != null && state.PointId != id))
                    throw new InvalidOperationException($"'{id}' has a conflicting marker type or ID.");
            }

            if (!SceneManager.SetActiveScene(scene)) throw new InvalidOperationException("Could not activate Shicheng_NPC.");
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Story Points");
            bool changed = false;
            story ??= Create("StoryPoints", null);
            foreach (var group in groups.Keys.ToArray()) groups[group] ??= Create(group, story);

            foreach (var (group, id) in Points)
            {
                var existing = matches[id];
                var point = existing != null ? existing : Create(id, groups[group], true);
                if (group == Navigation)
                {
                    var navigation = point.GetComponent<NPCPoint>();
                    if (navigation == null)
                    {
                        navigation = Undo.AddComponent<NPCPoint>(point.gameObject);
                        changed = true;
                    }
                    if (navigation.id != id)
                    {
                        Undo.RecordObject(navigation, "Set NPC Point ID");
                        navigation.id = id;
                        changed = true;
                    }
                }

                if (point.GetComponent<StoryPointPlacement>() != null) continue;
                var placement = Undo.AddComponent<StoryPointPlacement>(point.gameObject);
                var state = new SerializedObject(placement);
                state.FindProperty("pointId").stringValue = id;
                // Preserve the two already live spawn positions when migrating the saved NPC scene.
                state.FindProperty("configured").boolValue = existing != null && !MenuFarmSpawn.IsAtOrigin(existing) &&
                    (id == MenuFarmSpawn.Day1SpawnId || id == "FarmLife_PlayerSpawn");
                state.ApplyModifiedProperties();
                changed = true;
            }
            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            undoGroup = -1;
            Validate(scene);
            Debug.Log("[Story Points] Position pending markers, confirm placement, then save Shicheng_NPC.");

            Transform Create(string name, Transform parent, bool point = false)
            {
                var item = new GameObject(name);
                item.transform.SetParent(parent, false);
                if (point) item.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Undo.RegisterCreatedObjectUndo(item, "Create Story Point");
                changed = true;
                return item.transform;
            }
        }
        catch (Exception error)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogWarning($"[Story Points] Setup stopped: {error.Message}");
        }
        finally
        {
            if (previousActive.isLoaded && previousActive != SceneManager.GetActiveScene())
                SceneManager.SetActiveScene(previousActive);
        }
    }

    static Transform[] AllTransforms(Scene scene) => scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();

    static Transform[] FindCandidates(Transform[] objects, string id) => objects.Where(item =>
        item.GetComponent<StoryPointPlacement>()?.PointId == id ||
        item.GetComponent<NPCPoint>()?.id == id || item.name == id).ToArray();

    [MenuItem(ValidateCommand, false, 1020)]
    static void ValidateOpenScene()
    {
        var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
        if (scene.isLoaded) Validate(scene);
        else Debug.LogWarning("[Story Points] Open Shicheng_NPC with the farm scenes before validating.");
    }

    static void Validate(Scene scene)
    {
        var all = AllTransforms(scene);
        var navigationPoints = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
            .Where(open => open.isLoaded).SelectMany(AllTransforms)
            .SelectMany(item => item.GetComponents<NPCPoint>()).Where(point => !string.IsNullOrWhiteSpace(point.id));
        foreach (var duplicate in navigationPoints.GroupBy(point => point.id).Where(group => group.Count() > 1))
            Debug.LogWarning($"[Story Points] Duplicate NPCPoint ID '{duplicate.Key}' in loaded scenes.");
        foreach (var duplicate in all.Select(item => item.GetComponent<StoryPointPlacement>()).Where(item => item != null)
            .GroupBy(item => item.PointId).Where(group => group.Count() > 1))
            Debug.LogWarning($"[Story Points] Duplicate marker ID '{duplicate.Key}' in Shicheng_NPC.");

        var motor = all.Select(item => item.GetComponent<NPCMotor>()).FirstOrDefault(item => item != null);
        var agent = motor != null ? motor.GetComponent<NavMeshAgent>() : null;
        var filter = new NavMeshQueryFilter { agentTypeID = agent != null ? agent.agentTypeID : 0,
            areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas };
        var start = default(NavMeshHit);
        bool hasStart = motor != null && NavMesh.SamplePosition(motor.transform.position, out start, 3f, filter);
        var path = new NavMeshPath();
        var spawns = Points.Where(point => point.Group == "PlayerSpawns")
            .SelectMany(point => FindCandidates(all, point.Id))
            .Where(item => item.TryGetComponent<StoryPointPlacement>(out var placement) && placement.Configured).ToArray();
        foreach (var (group, id) in Points)
        {
            var found = FindCandidates(all, id);
            if (found.Length != 1)
            {
                Debug.LogWarning($"[Story Points] StoryPoints/{group}/{id}: expected one marker, found {found.Length}.");
                continue;
            }
            var item = found[0];
            if (item.parent == null || item.parent.name != group || item.parent.parent == null ||
                item.parent.parent.name != "StoryPoints" || item.parent.parent.parent != null)
                Debug.LogWarning($"[Story Points] '{id}' belongs under StoryPoints/{group}.", item);
            var state = item.GetComponent<StoryPointPlacement>();
            if (state == null || state.PointId != id || !state.Configured || !item.gameObject.activeInHierarchy)
            {
                Debug.LogWarning($"[Story Points] '{id}' is missing its stable ID, inactive, or placement is not confirmed.", item);
                continue;
            }
            if (group == "PlayerSpawns" && Vector3.ProjectOnPlane(item.forward, Vector3.up).sqrMagnitude < 0.0001f)
                Debug.LogWarning($"[Story Points] '{id}' needs a horizontal facing direction.", item);
            if (group != Navigation) continue;
            var navigation = item.GetComponent<NPCPoint>();
            if (navigation == null || navigation.id != id || !navigation.isActiveAndEnabled)
            {
                Debug.LogWarning($"[Story Points] '{id}' requires an enabled NPCPoint with the same ID.", item);
                continue;
            }
            foreach (var spawn in spawns.Where(spawn => Vector3.Distance(spawn.position, item.position) < 0.1f))
                Debug.LogWarning($"[Story Points] '{id}' overlaps player spawn '{spawn.name}'.", item);
            if (!hasStart || !NavMesh.SamplePosition(item.position, out var destination, 0.25f, filter) ||
                !NavMesh.CalculatePath(start.position, destination.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                Debug.LogWarning($"[Story Points] '{id}' has no complete path from the NPC on the loaded farm NavMesh.", item);
        }
    }
}
