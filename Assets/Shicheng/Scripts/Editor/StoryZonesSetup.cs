using System;
using System.Collections.Generic;
using System.Linq;
using FarmSide.Menu;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// P1-a patch: story zones under Shicheng_NPC/StoryZones (StoryPoints.md "StoryZones", StoryMasterOutline section 13).
///   Setup Story Zones           - creates the missing zones of <see cref="StoryZoneCatalog.Defaults"/> at the origin with a
///                                 1x1x1 m box (BoxCollider child, Is Trigger, layer Ignore Raycast). Existing zones keep
///                                 their values and boxes; missing boxes are added, box settings are corrected. Undo-able.
///   Add Box To Selected Story Zone - one more box (L-shaped rooms), next to the selected box.
///   Confirm Selected Story Zones - marks the selected zones (or their boxes) as placed.
///   Validate Story Zones         - missing / duplicate / unknown ids, unconfirmed zones, boxes left at the default
///                                 1x1x1 m at the origin, boxes lower than a room, wrong trigger / layer, overlapping zones.
/// Saving the scene is up to you.
/// </summary>
static class StoryZonesSetup
{
    const string SetupCommand = "FarmSide/Tools/Build/NPC/Setup Story Zones";
    const string AddBoxCommand = "FarmSide/Tools/Build/NPC/Add Box To Selected Story Zone";
    const string ConfirmCommand = "FarmSide/Tools/Build/NPC/Confirm Selected Story Zones";
    const string ValidateCommand = "FarmSide/Tools/Validation/Story/Validate Story Zones";
    const string EstateCommand = "FarmSide/Tools/Build/NPC/Add Estate Zone (Chase)";
    const string FarmhouseCommand = "FarmSide/Tools/Build/NPC/Add Farmhouse Zone (Indoor BGM)";
    /// <summary>
    /// D3-B (D-09): the chase only asks "is the player inside the estate". Kept out of StoryZoneCatalog.Defaults (that list
    /// mirrors the outline's ZONES table); it overlaps every room on purpose, so overlap / "not in the list" checks skip it.
    /// </summary>
    internal const string EstateZoneId = "estate";
    static readonly Vector3 EstatePlaceholderSize = new Vector3(200f, 30f, 200f);
    /// <summary>V1.0 (music): the whole farmhouse; like the estate it is kept out of StoryZoneCatalog.Defaults and overlaps the rooms on purpose.</summary>
    internal const string FarmhouseZoneId = "farmhouse";
    static readonly Vector3 FarmhousePlaceholderSize = new Vector3(20f, 8f, 20f);
    static bool IsExtraZone(string id) => id == EstateZoneId || id == FarmhouseZoneId;
    internal const string RootName = "StoryZones";
    const string BoxName = "Box";
    const int IgnoreRaycastLayer = 2;
    /// <summary>A box lower than this probably does not reach from floor to ceiling.</summary>
    const float MinRoomHeight = 2f;

    [MenuItem(SetupCommand, true)]
    [MenuItem(ValidateCommand, true)]
    [MenuItem(EstateCommand, true)]
    [MenuItem(FarmhouseCommand, true)]
    static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode;

    /// <summary>
    /// D3-B: create the 'estate' zone only when it is missing: one 200 x 30 x 200 m placeholder box at the origin (not
    /// confirmed, no enter / exit signals). Size it over the whole estate, leave the maze outside, then confirm.
    /// Undo-able; an existing estate zone is never touched.
    /// </summary>
    [MenuItem(EstateCommand, false, 1021)]
    static void AddEstateZone() => AddExtraZone(EstateZoneId, EstatePlaceholderSize, EstatePlaceholderSize.y * 0.5f - 5f, "Estate",
        "Size / move its box(es) over the whole estate, keep the maze outside, Confirm Selected Story Zones, then save Shicheng_NPC.", false);

    /// <summary>
    /// V1.0 (music): the 'farmhouse' zone = every room of the farmhouse, floor to ceiling. StoryBgmController plays the indoor daytime song while the
    /// head is inside it (or in bedroom / study / basement) and the farm-guide song outside. One placeholder box at the origin, NOT confirmed (the
    /// music ignores an unconfirmed zone, so nothing changes until you size it). Like the estate it overlaps the rooms on purpose.
    /// </summary>
    [MenuItem(FarmhouseCommand, false, 1021)]
    static void AddFarmhouseZone() => AddExtraZone(FarmhouseZoneId, FarmhousePlaceholderSize, FarmhousePlaceholderSize.y * 0.5f - 1f, "Farmhouse",
        "Add one box per wing (Add Box To Selected Story Zone) so that together they cover EVERY room incl. porch-less doorways, floor to ceiling; " +
        "leave the yard and the basement stairs' lower half to the other zones; then Confirm Selected Story Zones and save Shicheng_NPC.", true);

    static void AddExtraZone(string id, Vector3 placeholderSize, float centerY, string label, string hint, bool raiseSignals)
    {
        var previousActive = SceneManager.GetActiveScene();
        int undoGroup = -1;
        try
        {
            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);
            if (AllZones(scene).Any(z => z.ZoneId == id))
            {
                Debug.Log($"[Story Zones] '{id}' already exists; nothing changed.");
                Validate(scene);
                return;
            }
            if (!SceneManager.SetActiveScene(scene)) throw new InvalidOperationException("Could not activate Shicheng_NPC.");

            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add " + label + " Zone");
            var root = scene.GetRootGameObjects().Select(r => r.transform).SingleOrDefault(r => r.name == RootName);
            if (root == null)
            {
                var rootObject = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(rootObject, "Create Story Zones Root");
                root = rootObject.transform;
            }
            var go = new GameObject(id);
            Undo.RegisterCreatedObjectUndo(go, "Create " + label + " Zone");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var zone = Undo.AddComponent<StoryZone>(go);
            var data = new SerializedObject(zone);
            data.FindProperty("zoneId").stringValue = id;
            data.FindProperty("severity").floatValue = 0f;
            data.FindProperty("forbidden").boolValue = false;
            data.FindProperty("raiseEnterSignal").boolValue = raiseSignals;
            data.FindProperty("raiseExitSignal").boolValue = raiseSignals;
            data.FindProperty("configured").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            var box = AddBox(go.transform, null);
            box.size = placeholderSize;
            box.center = new Vector3(0f, centerY, 0f);
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            undoGroup = -1;
            Selection.activeGameObject = go;      // select + ping it so it is easy to find in the Hierarchy
            EditorGUIUtility.PingObject(go);
            Debug.Log($"[Story Zones] Created '{id}' ({placeholderSize.x:0} x {placeholderSize.y:0} x {placeholderSize.z:0} m placeholder at the origin). {hint}", go);
            Validate(scene);
        }
        catch (Exception error)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogWarning($"[Story Zones] Add {label} Zone stopped: {error.Message}");
        }
        finally
        {
            if (previousActive.isLoaded && previousActive != SceneManager.GetActiveScene())
                SceneManager.SetActiveScene(previousActive);
        }
    }

    [MenuItem(ConfirmCommand, true)]
    static bool CanConfirm() => CanEdit() && SelectedZones().Any();

    [MenuItem(AddBoxCommand, true)]
    static bool CanAddBox() => CanEdit() && SelectedZones().Count() == 1;

    static IEnumerable<StoryZone> SelectedZones() => Selection.gameObjects
        .Select(go => go.GetComponentInParent<StoryZone>(true)).Where(z => z != null).Distinct();

    [MenuItem(SetupCommand, false, 1021)]
    static void Setup()
    {
        var previousActive = SceneManager.GetActiveScene();
        int undoGroup = -1;
        try
        {
            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);
            if (!SceneManager.SetActiveScene(scene)) throw new InvalidOperationException("Could not activate Shicheng_NPC.");

            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Story Zones");
            bool changed = false;

            var root = scene.GetRootGameObjects().Select(r => r.transform).SingleOrDefault(r => r.name == RootName);
            if (root == null)
            {
                var go = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(go, "Create Story Zones Root");
                root = go.transform;
                changed = true;
            }

            var zones = AllZones(scene);
            var created = new List<string>();
            foreach (var def in StoryZoneCatalog.Defaults)
            {
                var found = zones.Where(z => z.ZoneId == def.id).ToArray();
                if (found.Length > 1)
                {
                    Debug.LogWarning($"[Story Zones] '{def.id}' exists {found.Length} times; keep one (Validate lists them).", found[0]);
                    continue;
                }
                StoryZone zone = found.SingleOrDefault();
                if (zone == null)
                {
                    var go = new GameObject(def.id);
                    Undo.RegisterCreatedObjectUndo(go, "Create Story Zone");
                    go.transform.SetParent(root, false);
                    go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    zone = Undo.AddComponent<StoryZone>(go);
                    var data = new SerializedObject(zone);
                    data.FindProperty("zoneId").stringValue = def.id;
                    data.FindProperty("severity").floatValue = def.severity;
                    data.FindProperty("forbidden").boolValue = def.forbidden;
                    data.FindProperty("raiseEnterSignal").boolValue = def.raiseEnter;
                    data.FindProperty("raiseExitSignal").boolValue = def.raiseExit;
                    data.FindProperty("configured").boolValue = false;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    created.Add(def.id);
                    changed = true;
                }
                else if (zone.transform.parent != root)
                {
                    Debug.LogWarning($"[Story Zones] '{def.id}' is outside {RootName}; move it under {RootName} (keep its world pose).", zone);
                }

                if (zone.GetComponentsInChildren<BoxCollider>(true).Length == 0)
                {
                    AddBox(zone.transform, null);
                    changed = true;
                }
                foreach (var box in zone.GetComponentsInChildren<BoxCollider>(true))
                    changed |= FixBox(box);
            }

            foreach (var zone in zones.Where(z => StoryZoneCatalog.DefaultOf(z.ZoneId) == null && !IsExtraZone(z.ZoneId)))
                Debug.LogWarning($"[Story Zones] '{zone.ZoneId}' is not in the zone list (StoryPoints.md \"StoryZones\"). " +
                                 "Add it to StoryMasterOutline section 13 + StoryPoints.md + StoryZoneCatalog.Defaults, or delete it.", zone);

            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            undoGroup = -1;
            if (created.Count > 0)
                Debug.Log($"[Story Zones] Created {string.Join(", ", created)} at the origin (1x1x1 m). Move and size each Box to cover " +
                          "its room from floor to ceiling (add boxes for L-shaped rooms), select the zones, run Confirm Selected Story Zones, then save Shicheng_NPC.");
            Validate(scene);
        }
        catch (Exception error)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogWarning($"[Story Zones] Setup stopped: {error.Message}");
        }
        finally
        {
            if (previousActive.isLoaded && previousActive != SceneManager.GetActiveScene())
                SceneManager.SetActiveScene(previousActive);
        }
    }

    [MenuItem(AddBoxCommand, false, 1021)]
    static void AddBoxToSelected()
    {
        var zone = SelectedZones().Single();
        var selectedBox = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<BoxCollider>() : null;
        Undo.IncrementCurrentGroup();
        var box = AddBox(zone.transform, selectedBox != null ? selectedBox : zone.GetComponentsInChildren<BoxCollider>(true).LastOrDefault());
        EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
        Selection.activeGameObject = box.gameObject;
        Debug.Log($"[Story Zones] Added a box to '{zone.ZoneId}'. Size and place it, then Validate Story Zones.", box);
    }

    /// <summary>A new Box child (1x1x1 m at the zone, or a copy of <paramref name="like"/> shifted along +X).</summary>
    static BoxCollider AddBox(Transform zone, BoxCollider like)
    {
        int n = zone.GetComponentsInChildren<BoxCollider>(true).Length;
        var go = new GameObject(n == 0 ? BoxName : $"{BoxName} {n + 1}");
        Undo.RegisterCreatedObjectUndo(go, "Add Story Zone Box");
        go.transform.SetParent(zone, false);
        go.layer = IgnoreRaycastLayer;
        var box = Undo.AddComponent<BoxCollider>(go);
        box.isTrigger = true;
        box.center = Vector3.zero;
        box.size = Vector3.one;
        if (like != null)
        {
            go.transform.SetPositionAndRotation(like.transform.position + like.transform.right * like.size.x * like.transform.lossyScale.x,
                like.transform.rotation);
            go.transform.localScale = like.transform.localScale;
            box.center = like.center;
            box.size = like.size;
        }
        return box;
    }

    /// <summary>Is Trigger + Ignore Raycast. Returns true when something changed.</summary>
    static bool FixBox(BoxCollider box)
    {
        bool changed = false;
        if (!box.isTrigger)
        {
            Undo.RecordObject(box, "Story Zone Box Trigger");
            box.isTrigger = true;
            changed = true;
        }
        if (box.gameObject.layer != IgnoreRaycastLayer)
        {
            Undo.RecordObject(box.gameObject, "Story Zone Box Layer");
            box.gameObject.layer = IgnoreRaycastLayer;
            changed = true;
        }
        return changed;
    }

    [MenuItem(ConfirmCommand, false, 1021)]
    static void Confirm()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Confirm Story Zone Placement");
        foreach (var zone in SelectedZones())
        {
            var data = new SerializedObject(zone);
            data.FindProperty("configured").boolValue = true;
            if (data.ApplyModifiedProperties()) EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
        }
        Undo.CollapseUndoOperations(group);
        ValidateOpenScene();
    }

    [MenuItem(ValidateCommand, false, 1021)]
    static void ValidateOpenScene()
    {
        var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
        if (scene.isLoaded) Validate(scene);
        else Debug.LogWarning("[Story Zones] Open Shicheng_NPC (FarmSide/Open All Scenes) before validating.");
    }

    static List<StoryZone> AllZones(Scene scene) => scene.GetRootGameObjects()
        .SelectMany(r => r.GetComponentsInChildren<StoryZone>(true)).ToList();

    static void Validate(Scene scene)
    {
        int problems = 0;
        void Warn(string message, UnityEngine.Object context)
        {
            problems++;
            Debug.LogWarning("[Story Zones] " + message, context);
        }

        var zones = AllZones(scene);
        var root = scene.GetRootGameObjects().Select(r => r.transform).SingleOrDefault(r => r.name == RootName);
        if (root == null) Warn($"no {RootName} root in Shicheng_NPC. Run {SetupCommand}.", null);

        foreach (var group in zones.GroupBy(z => z.ZoneId).Where(g => g.Count() > 1))
            Warn($"duplicate zone id '{group.Key}' ({group.Count()} objects).", group.First());

        foreach (var def in StoryZoneCatalog.Defaults)
        {
            var zone = zones.FirstOrDefault(z => z.ZoneId == def.id);
            if (zone == null)
            {
                Warn($"'{def.id}' is missing ({def.purpose}). Run {SetupCommand}.", null);
                continue;
            }
            if (root != null && zone.transform.parent != root) Warn($"'{def.id}' belongs directly under {RootName}.", zone);
            if (!zone.gameObject.activeInHierarchy || !zone.enabled) Warn($"'{def.id}' is inactive.", zone);
            if (!zone.Configured) Warn($"'{def.id}' is not confirmed. Size its boxes, select it and run Confirm Selected Story Zones.", zone);
            if (zone.Forbidden != def.forbidden)
                Warn($"'{def.id}': forbidden = {zone.Forbidden}, the zone list says {def.forbidden}.", zone);
            if (def.forbidden && zone.Severity <= 0f) Warn($"'{def.id}' is forbidden but its severity is {zone.Severity}.", zone);
        }
        foreach (var zone in zones)
        {
            if (string.IsNullOrWhiteSpace(zone.ZoneId)) { Warn($"'{zone.name}' has no zone id.", zone); continue; }
            if (StoryZoneCatalog.DefaultOf(zone.ZoneId) == null && !IsExtraZone(zone.ZoneId))
                Warn($"'{zone.ZoneId}' is not in the zone list (StoryPoints.md \"StoryZones\" / StoryZoneCatalog.Defaults).", zone);
            var boxes = zone.GetComponentsInChildren<BoxCollider>(true);
            if (boxes.Length == 0) Warn($"'{zone.ZoneId}' has no box. Run {SetupCommand} or {AddBoxCommand}.", zone);
            foreach (var box in boxes)
            {
                if (!box.isTrigger) Warn($"'{zone.ZoneId}/{box.name}': tick Is Trigger.", box);
                if (box.gameObject.layer != IgnoreRaycastLayer) Warn($"'{zone.ZoneId}/{box.name}': layer should be Ignore Raycast.", box);
                Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
                bool atDefault = box.transform.position.sqrMagnitude < 1e-4f && Mathf.Abs(size.x - 1f) < 1e-3f &&
                                 Mathf.Abs(size.y - 1f) < 1e-3f && Mathf.Abs(size.z - 1f) < 1e-3f;
                if (atDefault) Warn($"'{zone.ZoneId}/{box.name}' is still the 1x1x1 m box at the origin. Move and size it over the room.", box);
                else if (Mathf.Abs(size.y) < MinRoomHeight)
                    Warn($"'{zone.ZoneId}/{box.name}' is only {Mathf.Abs(size.y):0.00} m high; cover the room from floor to ceiling " +
                         "(the player's head is tested in 3D).", box);
                if (size.x < 0f || size.y < 0f || size.z < 0f) Warn($"'{zone.ZoneId}/{box.name}' has a negative size / scale.", box);
            }
        }

        // D3-B: the chase's estate zone (missing / unconfirmed / still the placeholder box).
        var estate = zones.FirstOrDefault(z => z.ZoneId == EstateZoneId);
        if (estate == null) Warn($"'{EstateZoneId}' (chase: player inside / outside the estate) is missing. Run {EstateCommand}.", null);
        else
        {
            if (!estate.Configured) Warn($"'{EstateZoneId}' is not confirmed. Size it over the estate (maze outside), then Confirm Selected Story Zones.", estate);
            foreach (var box in estate.GetComponentsInChildren<BoxCollider>(true))
                if (box.transform.position.sqrMagnitude < 1e-4f && Vector3.Scale(box.size, box.transform.lossyScale) == EstatePlaceholderSize)
                    Warn($"'{EstateZoneId}/{box.name}' is still the 200 x 30 x 200 m placeholder at the origin.", box);
        }

        // V1.0 (music): the farmhouse zone (indoor / outdoor daytime music): missing / unconfirmed / still the placeholder box.
        var house = zones.FirstOrDefault(z => z.ZoneId == FarmhouseZoneId);
        if (house == null) Warn($"'{FarmhouseZoneId}' (music: indoors vs outdoors in the daytime) is missing; the indoor song plays everywhere until it exists. Run {FarmhouseCommand}.", null);
        else
        {
            if (!house.Configured) Warn($"'{FarmhouseZoneId}' is not confirmed (the music ignores it). Cover every room of the house, then Confirm Selected Story Zones.", house);
            foreach (var box in house.GetComponentsInChildren<BoxCollider>(true))
                if (box.transform.position.sqrMagnitude < 1e-4f && Vector3.Scale(box.size, box.transform.lossyScale) == FarmhousePlaceholderSize)
                    Warn($"'{FarmhouseZoneId}/{box.name}' is still the placeholder at the origin.", box);
        }

        // Overlapping zones: the head can be in both at once (allowed, but usually a box that went too far).
        // D3-B / V1.0: the estate and the farmhouse cover the rooms on purpose and are left out.
        var bounds = zones.Where(z => !string.IsNullOrWhiteSpace(z.ZoneId) && !IsExtraZone(z.ZoneId))
            .Select(z => (z, b: z.GetComponentsInChildren<BoxCollider>(true).Select(WorldBounds).ToArray())).ToArray();
        for (int i = 0; i < bounds.Length; i++)
            for (int j = i + 1; j < bounds.Length; j++)
                if (bounds[i].z.ZoneId != bounds[j].z.ZoneId && bounds[i].b.Any(a => bounds[j].b.Any(b => Overlap(a, b) > 0.05f)))
                    Warn($"'{bounds[i].z.ZoneId}' and '{bounds[j].z.ZoneId}' overlap (more than 5 cm). Check the boxes.", bounds[i].z);

        if (problems == 0) Debug.Log($"[Story Zones] OK: {zones.Count} zone(s) ({string.Join(", ", zones.Select(z => z.ZoneId))}).");
        else Debug.LogWarning($"[Story Zones] {problems} problem(s) (see above).");
    }

    static Bounds WorldBounds(BoxCollider box)
    {
        var t = box.transform;
        Vector3 h = box.size * 0.5f;
        var b = new Bounds(t.TransformPoint(box.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(t.TransformPoint(box.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z)));
        return b;
    }

    /// <summary>Smallest penetration depth of two AABBs (0 or less = apart).</summary>
    static float Overlap(Bounds a, Bounds b) => Mathf.Min(
        Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x),
        Mathf.Min(Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y),
            Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z)));
}
