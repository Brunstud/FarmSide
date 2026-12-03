using System;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static class OutdoorNavMeshSetup
{
    const string ScenePath = "Assets/Zijian/Scenes/Zijian_Outdoor.unity";
    const string DataFolder = "Assets/Zijian/Navigation";
    const string DataPath = DataFolder + "/Outdoor Humanoid NavMesh.asset";

    [MenuItem("FarmSide/Zijian/Bake Outdoor NavMesh")]
    public static void Bake()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Bake outside Play Mode.");
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
            throw new InvalidOperationException("Open Zijian_Outdoor, alone or with the other scenes, before baking.");
        var root = scene.GetRootGameObjects().Single(g => g.name == "Outdoor Structure");
        if (Vector3.Distance(root.transform.lossyScale, Vector3.one) > .001f)
            throw new InvalidOperationException("NavMesh requires the outdoor root to retain unit scale.");
        int humanoid = -1;
        for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
        {
            int id = NavMesh.GetSettingsByIndex(i).agentTypeID;
            if (NavMesh.GetSettingsNameFromID(id) == "Humanoid") humanoid = id;
        }
        if (humanoid < 0) throw new InvalidOperationException("The shared Humanoid agent type is missing.");

        var surface = root.GetComponent<NavMeshSurface>();
        if (surface == null) surface = Undo.AddComponent<NavMeshSurface>(root);
        Undo.RecordObject(surface, "Configure outdoor NavMesh");
        surface.agentTypeID = humanoid;
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        int interactableLayer = LayerMask.NameToLayer("Interactable");
        surface.layerMask = interactableLayer >= 0 ? ~(1 << interactableLayer) : ~0;

        // XRI interaction layers are not physics layers. Ignore movable interactables
        // explicitly without changing the team's shared TagManager or XR bindings.
        foreach (var item in root.GetComponentsInChildren<XRBaseInteractable>(true))
        {
            // The teleport area registers the static meadow floor colliders.
            if (item is OutdoorTeleportArea) continue;
            var modifier = item.GetComponent<NavMeshModifier>();
            if (modifier == null) modifier = Undo.AddComponent<NavMeshModifier>(item.gameObject);
            Undo.RecordObject(modifier, "Exclude interactable from outdoor bake");
            modifier.ignoreFromBuild = true;
            modifier.applyToChildren = true;
            EditorUtility.SetDirty(modifier);
        }

        // The moving leaf has its own modifier, which takes precedence over the hinge.
        // Exclude its physical colliders individually so a closed editor pose cannot seal the bake.
        var front = root.GetComponentsInChildren<FarmGateLock>().Single(g => g.Rule == FarmGateLock.GateRule.FrontKey);
        foreach (var collider in front.Motion.Hinge.GetComponentsInChildren<Collider>(true).Append(front.Motion.DoorwayBlocker))
        {
            var modifier = collider.GetComponent<NavMeshModifier>() ?? Undo.AddComponent<NavMeshModifier>(collider.gameObject);
            Undo.RecordObject(modifier, "Exclude movable front door from navigation bake");
            modifier.ignoreFromBuild = true;
            EditorUtility.SetDirty(modifier);
        }
        ConfigureGroundOnlyNavigation(root.transform);
        var reservation = root.transform.Find("Yunfan House Reservation");
        // Stop at the porch's navigable edge. The narrow outer lip receives
        // the existing NPC DoorLink; the indoor surface owns the deck beyond it.
        SetExclusion(reservation, new Vector3(0, 0, 75.4f), new Vector3(3.4f, 2, 1.2f));
        foreach (string name in new[] { "Day control", "Outdoor item return" })
        {
            var sign = root.GetComponentsInChildren<Transform>().Single(t => t.name == name);
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var collider in sign.GetComponentsInChildren<BoxCollider>(true))
            {
                for (int i = 0; i < 8; i++)
                {
                    var corner = Vector3.Scale(collider.size * .5f,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    bounds.Encapsulate(sign.InverseTransformPoint(collider.transform.TransformPoint(collider.center + corner)));
                }
            }
            SetExclusion(sign, new Vector3(bounds.center.x, 0, bounds.center.z),
                new Vector3(bounds.size.x + 1.5f, 2, bounds.size.z + 1.5f));
        }

        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/Zijian", "Navigation");
        var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(DataPath);
        Physics.SyncTransforms();
        surface.BuildNavMesh();
        var built = surface.navMeshData;
        if (built == null) throw new InvalidOperationException("Outdoor NavMesh bake returned no data.");
        if (existing == null) AssetDatabase.CreateAsset(built, DataPath);
        else
        {
            surface.RemoveData();
            EditorUtility.CopySerialized(built, existing);
            surface.navMeshData = existing;
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(built);
            surface.AddData();
        }
        EditorUtility.SetDirty(surface);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save outdoor scene.");
        Debug.Log("OUTDOOR_NAVMESH_BAKED: Humanoid, Current Object Hierarchy, Physics Colliders; "
            + (interactableLayer >= 0 ? "Interactable physics layer excluded. " : "No Interactable physics layer; using per-object exclusions. ")
            + "Data: " + DataPath);
    }

    static void SetExclusion(Transform owner, Vector3 center, Vector3 size)
    {
        var volume = owner.GetComponent<NavMeshModifierVolume>() ?? Undo.AddComponent<NavMeshModifierVolume>(owner.gameObject);
        volume.center = center;
        volume.size = size;
        volume.area = NavMesh.GetAreaFromName("Not Walkable");
        EditorUtility.SetDirty(volume);
    }

    public static void BakeOutdoorScene()
    {
        EditorSceneManager.OpenScene(ScenePath);
        Bake();
    }

    static void ConfigureGroundOnlyNavigation(Transform root)
    {
        int notWalkable = NavMesh.GetAreaFromName("Not Walkable");
        if (notWalkable < 0) throw new InvalidOperationException("Not Walkable navigation area is missing.");
        Physics.SyncTransforms();
        // Explicitly authored walkable terrain can rise above the meadow.
        foreach (var solid in root.GetComponentsInChildren<Collider>(true))
        {
            if (!solid.enabled || solid.isTrigger || !solid.gameObject.activeInHierarchy
                || solid.bounds.max.y <= root.position.y + .5f
                || solid.GetComponentInParent<XRBaseInteractable>() != null) continue;
            var modifier = solid.GetComponent<NavMeshModifier>();
            if (modifier != null && modifier.ignoreFromBuild) continue;
            if (modifier != null && modifier.overrideArea && modifier.area == NavMesh.GetAreaFromName("Walkable")) continue;
            if (modifier == null) modifier = Undo.AddComponent<NavMeshModifier>(solid.gameObject);
            Undo.RecordObject(modifier, "Mark elevated outdoor geometry not walkable");
            modifier.overrideArea = true;
            modifier.area = notWalkable;
            modifier.ignoreFromBuild = false;
            modifier.applyToChildren = false;
            EditorUtility.SetDirty(modifier);
        }
    }
}
