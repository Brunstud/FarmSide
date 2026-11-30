using System;
using System.Collections.Generic;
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
    const string ChaseCommand = "FarmSide/Tools/Build/NPC/Add Chase Story Points (fill missing)";
    const string AnchorCommand = "FarmSide/Tools/Build/NPC/Add Player Anchors (fill missing)";
    const string RemoveCommand = "FarmSide/Tools/Build/Story/Remove Unused Story Points";
    const string Navigation = "NPCNavigation";

    // Mirrors StoryPoints.md and StoryMasterOutline section 13 (29 points). Change the docs first.
    // P3: house_back was removed (no reference left; see RemovedPointIds and Docs/D3/StoryPoints_Audit.md).
    // O2: grave_sora_focus (StoryAnchors: where her eyes go while she speaks about Sora; created at (0,0,0), placed by hand, no NPCPoint).
    // R2-P1 (Playtest_R2 #3): stargaze_return (waypoint on the way home from the stargazing spot, so she does not hug the
    // house corner) was added; created at (0,0,0) like every new point, placed by hand; existing points are never moved.
    // R1 (Playtest #006): sheep_fence (action point: she stops at the fence) and farm_junction (waypoint, passed without
    // stopping) were added; farmhouse_door is no longer on the Day 1 route but stays for D2-06 / D2-08 and the routes.
    internal static readonly (string Group, string Id)[] Points =
    {
        ("PlayerSpawns", MenuFarmSpawn.WakeSpawnId),
        ("PlayerSpawns", "Chase1_Checkpoint"),
        ("PlayerSpawns", "ending_return_spawn"),
        (Navigation, "bedroom_door"),
        (Navigation, MenuFarmSpawn.BedSideId),
        (Navigation, "living_room"),
        (Navigation, "fireplace"),
        (Navigation, "farmhouse_door"),
        (Navigation, "sheep_pen"),
        (Navigation, "sheep_fence"),
        (Navigation, "farm_junction"),
        (Navigation, "farm_field"),
        (Navigation, "kitchen_stove"),
        (Navigation, "kitchen_counter"),
        (Navigation, "dining_table"),
        (Navigation, "stargazing_kuri"),
        (Navigation, "stargaze_return"),
        (Navigation, "cemetery"),
        (Navigation, "study_room"),
        (Navigation, "knife_rack"),
        (Navigation, "task_board_kuri"),
        (Navigation, "basement_entrance"),
        (Navigation, "maze_entrance"),
        (Navigation, "maze_return_gate"),
        ("StoryAnchors", "grave_memory"),
        ("StoryAnchors", GraveFocusId),
        ("StoryAnchors", "stargazing_player"),
        ("StoryAnchors", "task_board"),
        ("StoryAnchors", "sky"),
        ("StoryAnchors", "radio"),
        ("StoryAnchors", "bookshelf"),
        ("StoryAnchors", "fireplace_focus"),
        ("EndingAnchors", "ending_b_kuri_wait"),
    };

    /// <summary>
    /// D3-B (D-09 / D-10): chase-only points, kept out of <see cref="Points"/> (that list mirrors the outline's 29 points).
    /// "Add Chase Story Points (fill missing)" creates the missing ones at (0,0,0) under StoryPoints/&lt;group&gt;; it never
    /// moves, renames or deletes anything (unlike Setup Story Points, which also deletes retired IDs). Placed by hand.
    /// </summary>
    internal static readonly (string Group, string Id, string Purpose)[] ChasePoints =
    {
        (Navigation, "guard_maze_exit", "chase guard: outside the maze exit, with room for the player to run"),
        (Navigation, "barn", "chase patrol: the barn (cow shed)"),
        // P1-06: waypoints (lead ... via) for cemetery -> stargazing, so she walks round the back of the house, not along the wall.
        (Navigation, "house_rear_right", "waypoint, back-right of the house; passed without stopping (cemetery -> stargazing)"),
        (Navigation, "house_rear_left", "waypoint, back-left of the house; passed without stopping (cemetery -> stargazing)"),
    };

    /// <summary>
    /// S6: VR player anchors (PlayerAnchorController). "Add Player Anchors (fill missing)" creates the missing ones at (0,0,0)
    /// under StoryPoints/PlayerAnchors; existing ones are never touched. The position is where the player's HEAD goes (eye level):
    /// lying on the grass looking up (Stargaze), seated opposite her at the table (Lunch), seated beside her on the sofa (Fireside).
    /// Rotation is not used (the HMD is never turned). Until a point is placed and confirmed the story skips it.
    /// </summary>
    internal static readonly (string Group, string Id, string Purpose)[] AnchorPoints =
    {
        ("PlayerAnchors", "PlayerAnchor_Stargaze", "head position lying on the grass next to stargazing_kuri (about 0.3 m above the ground)"),
        ("PlayerAnchors", "PlayerAnchor_Lunch", "head position seated on the chair opposite her at the dining table (Yunfan's seat; placeholder until it exists)"),
        ("PlayerAnchors", "PlayerAnchor_Fireside", "head position seated beside her on the fireplace sofa (Yunfan's seat; placeholder until it exists)"),
    };

    /// <summary>R2-P1: new points whose (0,0,0) position only warns "place it" (no NavMesh check until placed).</summary>
    internal static readonly string[] Unplaced = { "stargaze_return", GraveFocusId, "sky", "radio", "bookshelf", "fireplace_focus" };

    /// <summary>O2: look target for the Sora lines; Validate warns when it is not within <see cref="GraveFocusMaxDistance"/> m of 'cemetery'.</summary>
    internal const string GraveFocusId = "grave_sora_focus";
    internal const float GraveFocusMaxDistance = 6f;

    /// <summary>Player spawns merged into WakeSpawn (StoryPoints.md, "相对 M4.8 的变化").</summary>
    internal static readonly string[] MergedSpawnIds =
        { MenuFarmSpawn.LegacyDay1SpawnId, MenuFarmSpawn.LegacyDay2WakeSpawnId, MenuFarmSpawn.LegacyFarmLifeSpawnId };

    /// <summary>
    /// Retired IDs (StoryPoints.md "已废弃 ID"): removed from the outline, no code or script uses them.
    /// Setup Story Points DELETES leftovers of these under the StoryPoints root (Undo-able); Validate warns about them.
    /// Add an ID here when it is deleted from the docs. Never list an ID that is in <see cref="Points"/>.
    /// </summary>
    internal static readonly (string Id, string Reason)[] DeprecatedPoints =
    {
        ("mirror_search", "the hand mirror is found by sweeping (item_found:hand_mirror), no point needed"),
        ("tea_table", "merged into dining_table"),
        ("stargazing", "split into stargazing_kuri + stargazing_player"),
        ("front_gate", "the front gate reuses Zijian_Outdoor/Front Key Gate; the chase uses maze_entrance"),
        ("front_gate_alarm", "the alarm is a signal, not a point; the chase respawns at Chase1_Checkpoint"),
        ("midnight_cemetery", "merged into cemetery"),
    };

    internal static IEnumerable<string> DeprecatedIds => DeprecatedPoints.Select(item => item.Id);

    /// <summary>
    /// P3 cleanup: points taken out of <see cref="Points"/> because nothing references them (audit: Docs/D3/StoryPoints_Audit.md).
    /// Setup never recreates them. "Remove Unused Story Points" deletes the leftover markers from Shicheng_NPC, but only after a
    /// fresh text scan still finds no story / table / code / data reference. Never list an ID that is in <see cref="Points"/>.
    /// </summary>
    internal static readonly string[] RemovedPointIds = { "house_back" };

    /// <summary>How an ID found under StoryPoints is treated.</summary>
    internal enum PointStatus { Listed, Merged, Deprecated, Unknown }

    internal static PointStatus Classify(string id)
    {
        if (Points.Any(point => point.Id == id) || ChasePoints.Any(point => point.Id == id) ||
            AnchorPoints.Any(point => point.Id == id)) return PointStatus.Listed;
        if (MergedSpawnIds.Contains(id)) return PointStatus.Merged;
        if (DeprecatedPoints.Any(item => item.Id == id) || RemovedPointIds.Contains(id)) return PointStatus.Deprecated;
        return PointStatus.Unknown;
    }

    const float SamePositionTolerance = 0.01f;

    [MenuItem(SetupCommand, true)]
    [MenuItem(ValidateCommand, true)]
    [MenuItem(ChaseCommand, true)]
    [MenuItem(AnchorCommand, true)]
    [MenuItem(RemoveCommand, true)]
    static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode;

    /// <summary>D3-B: create only the missing chase points (empty markers at the origin). Undo-able; existing objects are never touched.</summary>
    [MenuItem(ChaseCommand, false, 1020)]
    static void AddChasePoints() => AddMissingPoints("Chase", ChasePoints);

    /// <summary>S6: create only the missing player anchors (empty markers at the origin). Undo-able; existing objects are never touched.</summary>
    [MenuItem(AnchorCommand, false, 1021)]
    static void AddPlayerAnchors() => AddMissingPoints("Anchor", AnchorPoints);

    static void AddMissingPoints(string kind, (string Group, string Id, string Purpose)[] list)
    {
        var previousActive = SceneManager.GetActiveScene();
        int undoGroup = -1;
        try
        {
            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);
            var all = AllTransforms(scene);
            foreach (var (_, id, _) in list)
                if (FindCandidates(all, id).Length > 1) throw new InvalidOperationException($"'{id}' matches more than one scene object; keep one.");
            if (!SceneManager.SetActiveScene(scene)) throw new InvalidOperationException("Could not activate Shicheng_NPC.");

            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Add {kind} Story Points");
            var created = new List<string>();
            var story = scene.GetRootGameObjects().Select(root => root.transform).SingleOrDefault(root => root.name == "StoryPoints");
            foreach (var (group, id, purpose) in list)
            {
                if (FindCandidates(all, id).Length == 1) continue;   // already there: left exactly as it is
                story ??= NewObject("StoryPoints", null);
                var node = story.Cast<Transform>().SingleOrDefault(child => child.name == group) ?? NewObject(group, story);
                var point = NewObject(id, node);
                point.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (group == Navigation) Undo.AddComponent<NPCPoint>(point.gameObject).id = id;
                var state = new SerializedObject(Undo.AddComponent<StoryPointPlacement>(point.gameObject));
                state.FindProperty("pointId").stringValue = id;
                state.FindProperty("configured").boolValue = false;
                state.ApplyModifiedPropertiesWithoutUndo();
                created.Add($"{id} ({purpose})");
            }
            if (created.Count > 0) EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            undoGroup = -1;
            Debug.Log(created.Count > 0
                ? $"[Story Points] Added {created.Count} {kind.ToLowerInvariant()} point(s) at (0,0,0): {string.Join("; ", created)}. Place them (StoryPoints.md), Confirm Selected Story Points, then save Shicheng_NPC."
                : $"[Story Points] {kind} points already exist; nothing changed.");
            Validate(scene);

            Transform NewObject(string name, Transform parent)
            {
                var item = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(item, "Create Story Point");
                item.transform.SetParent(parent, false);
                return item.transform;
            }
        }
        catch (Exception error)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogWarning($"[Story Points] Add {kind} Story Points stopped: {error.Message}");
        }
        finally
        {
            if (previousActive.isLoaded && previousActive != SceneManager.GetActiveScene())
                SceneManager.SetActiveScene(previousActive);
        }
    }

    /// <summary>
    /// P3: deletes the scene markers of <see cref="RemovedPointIds"/> (Undo-able, with a confirmation box). A point is skipped when a fresh
    /// scan still finds a non-comment reference to it, or when the marker has children.
    /// </summary>
    [MenuItem(RemoveCommand, false, 1030)]
    static void RemoveUnused()
    {
        var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);
        var story = scene.GetRootGameObjects().Select(root => root.transform).SingleOrDefault(root => root.name == "StoryPoints");
        var doomed = new List<Transform>();
        foreach (var id in RemovedPointIds)
        {
            if (Classify(id) == PointStatus.Listed) { Debug.LogWarning($"[Story Points] '{id}' is in the point lists; not removed."); continue; }
            var references = FindReferences(id);
            foreach (var marker in MarkersUnder(story, id))
            {
                if (references.Count > 0) Debug.LogWarning($"[Story Points] '{id}' is still referenced ({references[0]}); not removed.", marker);
                else if (marker.childCount > 0) Debug.LogWarning($"[Story Points] '{id}' has {marker.childCount} child object(s); not removed. Check it by hand.", marker);
                else doomed.Add(marker);
            }
        }
        if (doomed.Count == 0) { Debug.Log("[Story Points] No unused story point markers to remove."); return; }
        string list = string.Join("\n", doomed.Select(HierarchyPath));
        if (!EditorUtility.DisplayDialog("Remove Unused Story Points",
                $"Delete {doomed.Count} object(s) from Shicheng_NPC?\n\n{list}\n\nCtrl+Z undoes it. Save the scene afterwards.", "Delete", "Cancel")) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remove Unused Story Points");
        foreach (var marker in doomed) Undo.DestroyObjectImmediate(marker.gameObject);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[Story Points] Removed {doomed.Count} unused point(s): {string.Join(", ", doomed.Select(item => item.name))}. Save Shicheng_NPC.");
    }

    static string HierarchyPath(Transform item) => item.parent == null ? item.name : HierarchyPath(item.parent) + "/" + item.name;

    static readonly string[] ScanExtensions = { ".story", ".csv", ".asset", ".json", ".cs" };

    /// <summary>
    /// Non-comment lines under Assets/Shicheng that name this ID as a whole word (story, tables, data assets, runtime / Editor code).
    /// Tests, docs and StoryPointsSetup itself do not count: they only list or describe the point.
    /// </summary>
    static List<string> FindReferences(string id)
    {
        var found = new List<string>();
        var word = new System.Text.RegularExpressions.Regex(@"(?<![A-Za-z0-9_])" + System.Text.RegularExpressions.Regex.Escape(id) + @"(?![A-Za-z0-9_])");
        string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "Shicheng"));
        foreach (var file in System.IO.Directory.EnumerateFiles(root, "*", System.IO.SearchOption.AllDirectories))
        {
            string normal = file.Replace('\\', '/');
            if (!ScanExtensions.Contains(System.IO.Path.GetExtension(file)) || normal.Contains("/Tests/") || normal.Contains("/Docs/") ||
                normal.EndsWith("/StoryPointsSetup.cs") || new System.IO.FileInfo(file).Length > 2_000_000) continue;
            int number = 0;
            foreach (var line in System.IO.File.ReadLines(file))
            {
                number++;
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("#") || trimmed.StartsWith("//") || !word.IsMatch(line)) continue;
                found.Add($"{normal.Substring(root.Length + 1)}:{number}");
            }
        }
        return found;
    }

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

            // WakeSpawn migration: reuse the single legacy Day1_PlayerSpawn (pose and configured state) when WakeSpawn is absent.
            Transform migrateWake = null;
            if (FindCandidates(all, MenuFarmSpawn.WakeSpawnId).Length == 0)
            {
                var legacy = FindCandidates(all, MenuFarmSpawn.LegacyDay1SpawnId);
                if (legacy.Length > 1)
                    throw new InvalidOperationException($"'{MenuFarmSpawn.LegacyDay1SpawnId}' matches {legacy.Length} scene objects; keep one before migrating to {MenuFarmSpawn.WakeSpawnId}.");
                if (legacy.Length == 1) migrateWake = legacy[0];
            }

            var matches = Points.ToDictionary(point => point.Id, point =>
            {
                if (point.Id == MenuFarmSpawn.WakeSpawnId && migrateWake != null) return migrateWake;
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
                string expected = existing == migrateWake ? MenuFarmSpawn.LegacyDay1SpawnId : id;
                if ((navigation != null && (group != Navigation || (!string.IsNullOrWhiteSpace(navigation.id) && navigation.id != id))) ||
                    (state != null && state.PointId != expected))
                    throw new InvalidOperationException($"'{id}' has a conflicting marker type or ID.");
            }

            if (!SceneManager.SetActiveScene(scene)) throw new InvalidOperationException("Could not activate Shicheng_NPC.");
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Story Points");
            bool changed = false;
            story ??= Create("StoryPoints", null);
            foreach (var group in groups.Keys.ToArray()) groups[group] ??= Create(group, story);

            if (migrateWake != null)
            {
                Undo.RecordObject(migrateWake.gameObject, "Rename Day1_PlayerSpawn To WakeSpawn");
                migrateWake.gameObject.name = MenuFarmSpawn.WakeSpawnId;
                if (migrateWake.TryGetComponent<StoryPointPlacement>(out var legacyState))
                {
                    var legacyData = new SerializedObject(legacyState);
                    legacyData.FindProperty("pointId").stringValue = MenuFarmSpawn.WakeSpawnId;
                    legacyData.ApplyModifiedProperties();   // keeps "configured" as it was
                }
                changed = true;
                Debug.Log($"[Story Points] Migrated {MenuFarmSpawn.LegacyDay1SpawnId} to {MenuFarmSpawn.WakeSpawnId}; world pose and placement state kept.", migrateWake);
            }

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
                // Preserve the already live wake spawn position when migrating the saved NPC scene.
                state.FindProperty("configured").boolValue = existing != null && !MenuFarmSpawn.IsAtOrigin(existing) &&
                    id == MenuFarmSpawn.WakeSpawnId;
                state.ApplyModifiedProperties();
                changed = true;
            }

            // Leftover merged spawns: delete only exact duplicates of WakeSpawn's position; report the rest.
            var wake = matches[MenuFarmSpawn.WakeSpawnId];
            foreach (var legacyId in MergedSpawnIds)
                foreach (var leftover in FindCandidates(AllTransforms(scene), legacyId))
                {
                    if (leftover == wake) continue;
                    bool duplicate = legacyId != MenuFarmSpawn.LegacyDay1SpawnId && wake != null && !MenuFarmSpawn.IsAtOrigin(wake) &&
                        Vector3.Distance(leftover.position, wake.position) < SamePositionTolerance;
                    if (duplicate)
                    {
                        Debug.Log($"[Story Points] Deleted '{legacyId}': it sits on {MenuFarmSpawn.WakeSpawnId}.");
                        Undo.DestroyObjectImmediate(leftover.gameObject);
                        changed = true;
                    }
                    else
                        Debug.LogWarning($"[Story Points] '{legacyId}' was merged into {MenuFarmSpawn.WakeSpawnId}. It differs from {MenuFarmSpawn.WakeSpawnId}; check it and delete it by hand.", leftover);
                }

            // Retired IDs: delete them (only objects under the StoryPoints root, so a same-named object elsewhere is safe).
            var deleted = new List<string>();
            foreach (var (retiredId, reason) in DeprecatedPoints)
                foreach (var leftover in MarkersUnder(story, retiredId))
                {
                    if (leftover.childCount > 0)
                    {
                        Debug.LogWarning($"[Story Points] '{retiredId}' is retired ({reason}) but has {leftover.childCount} child object(s); not deleted. Check it by hand.", leftover);
                        continue;
                    }
                    deleted.Add($"{retiredId} ({reason})");
                    Undo.DestroyObjectImmediate(leftover.gameObject);
                    changed = true;
                }
            if (deleted.Count > 0)
                Debug.Log($"[Story Points] Deleted {deleted.Count} retired point(s) (Ctrl+Z undoes Setup): {string.Join("; ", deleted)}.");

            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            FillNpcStatsPoints();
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

    /// <summary>Fills empty NpcStatsConfig routine points (cook / eat / sleep). Never overwrites a value.</summary>
    static void FillNpcStatsPoints()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:NpcStatsConfig", new[] { "Assets/Shicheng" }))
        {
            var config = AssetDatabase.LoadAssetAtPath<NpcStatsConfig>(AssetDatabase.GUIDToAssetPath(guid));
            if (config == null || config.settings == null) continue;
            var s = config.settings;
            if (!string.IsNullOrWhiteSpace(s.cookPoint) && !string.IsNullOrWhiteSpace(s.eatPoint) &&
                !string.IsNullOrWhiteSpace(s.sleepPoint)) continue;
            Undo.RecordObject(config, "Fill NPC Routine Points");
            if (string.IsNullOrWhiteSpace(s.cookPoint)) s.cookPoint = "kitchen_stove";
            if (string.IsNullOrWhiteSpace(s.eatPoint)) s.eatPoint = "dining_table";
            if (string.IsNullOrWhiteSpace(s.sleepPoint)) s.sleepPoint = "study_room";
            EditorUtility.SetDirty(config);
            Debug.Log($"[Story Points] Filled empty routine points in {AssetDatabase.GetAssetPath(config)} (cook {s.cookPoint}, eat {s.eatPoint}, sleep {s.sleepPoint}).", config);
        }
    }

    static Transform[] AllTransforms(Scene scene) => scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();

    /// <summary>The point markers of an ID below the StoryPoints root (never the root or a group node).</summary>
    static Transform[] MarkersUnder(Transform story, string id) => story == null ? new Transform[0] :
        story.GetComponentsInChildren<Transform>(true)
            .Where(item => item != story && item.parent != story && MarkerId(item) == id).ToArray();

    /// <summary>The ID a marker carries: StoryPointPlacement.PointId, else NPCPoint.id, else null (plain objects are not markers).</summary>
    static string MarkerId(Transform item)
    {
        string id = item.GetComponent<StoryPointPlacement>()?.PointId;
        if (string.IsNullOrWhiteSpace(id)) id = item.GetComponent<NPCPoint>()?.id;
        if (string.IsNullOrWhiteSpace(id) && (item.GetComponent<StoryPointPlacement>() != null || item.GetComponent<NPCPoint>() != null))
            id = item.name;
        return string.IsNullOrWhiteSpace(id) ? null : id;
    }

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
        foreach (var legacyId in MergedSpawnIds)
            foreach (var leftover in FindCandidates(all, legacyId))
                Debug.LogWarning($"[Story Points] '{legacyId}' was merged into {MenuFarmSpawn.WakeSpawnId}. Run Setup Story Points to migrate, or delete it by hand.", leftover);
        var storyRoot = scene.GetRootGameObjects().Select(root => root.transform).SingleOrDefault(root => root.name == "StoryPoints");
        foreach (var (retiredId, reason) in DeprecatedPoints)
            foreach (var leftover in MarkersUnder(storyRoot, retiredId))
                Debug.LogWarning($"[Story Points] '{retiredId}' is retired ({reason}). Run Setup Story Points to delete it.", leftover);
        foreach (var removedId in RemovedPointIds)
            foreach (var leftover in MarkersUnder(storyRoot, removedId))
                Debug.LogWarning($"[Story Points] '{removedId}' was removed from the point list (no references). Run {RemoveCommand} to delete it.", leftover);
        if (storyRoot != null)
            foreach (var item in storyRoot.GetComponentsInChildren<Transform>(true))
            {
                string markerId = item == storyRoot ? null : MarkerId(item);
                if (markerId != null && Classify(markerId) == PointStatus.Unknown)
                    Debug.LogWarning($"[Story Points] '{markerId}' is not in the point list (StoryPoints.md) and not in the retired list. Add it to StoryMasterOutline section 13 + StoryPoints.md + StoryPointsSetup.Points, or delete it.", item);
            }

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
            if (Unplaced.Contains(id) && item.position == Vector3.zero)
            {
                // R2-P1: a new point still at the origin is a reminder, not an error.
                Debug.LogWarning($"[Story Points] '{id}' is still at (0,0,0): place it (see StoryPoints.md), then Confirm Selected Story Points.", item);
                continue;
            }
            if (id == GraveFocusId)
            {
                var cemetery = FindCandidates(all, "cemetery").FirstOrDefault();
                if (cemetery != null && Vector3.Distance(cemetery.position, item.position) > GraveFocusMaxDistance)
                    Debug.LogWarning($"[Story Points] '{id}' is {Vector3.Distance(cemetery.position, item.position):0.#} m from 'cemetery' (expected within {GraveFocusMaxDistance:0} m): put it on Sora's main grave.", item);
            }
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

        // D3-B: chase points (missing / unplaced / unconfirmed / off the NavMesh are warnings; the chase skips them).
        foreach (var (group, id, purpose) in ChasePoints.Concat(AnchorPoints))
        {
            var found = FindCandidates(all, id);
            if (found.Length != 1)
            {
                Debug.LogWarning($"[Story Points] chase / anchor point '{id}' ({purpose}): expected one marker, found {found.Length}. Run {ChaseCommand} or {AnchorCommand}.");
                continue;
            }
            var item = found[0];
            if (item.parent == null || item.parent.name != group || item.parent.parent == null || item.parent.parent.name != "StoryPoints")
                Debug.LogWarning($"[Story Points] '{id}' belongs under StoryPoints/{group}.", item);
            if (item.position == Vector3.zero)
            {
                Debug.LogWarning($"[Story Points] chase point '{id}' is still at (0,0,0): place it ({purpose}), then Confirm Selected Story Points.", item);
                continue;
            }
            var state = item.GetComponent<StoryPointPlacement>();
            if (state == null || state.PointId != id || !state.Configured)
                Debug.LogWarning($"[Story Points] chase point '{id}' placement is not confirmed (Confirm Selected Story Points).", item);
            if (group != Navigation) continue;   // S6: player anchors are head positions, not NavMesh points
            if (!hasStart || !NavMesh.SamplePosition(item.position, out var destination, 0.5f, filter) ||
                !NavMesh.CalculatePath(start.position, destination.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                Debug.LogWarning($"[Story Points] chase point '{id}' has no complete path from the NPC on the loaded farm NavMesh.", item);
        }
    }
}
