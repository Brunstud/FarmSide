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

        ConfigureGroundOnlyNavigation(root.transform);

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

    static void ConfigureGroundOnlyNavigation(Transform root)
    {
        int notWalkable = NavMesh.GetAreaFromName("Not Walkable");
        if (notWalkable < 0) throw new InvalidOperationException("Not Walkable navigation area is missing.");
        Physics.SyncTransforms();
        // The outdoor level is flat. Elevated solid geometry must still obstruct
        // paths, but its tops (mountains, roofs, walls, props) must not become paths.
        foreach (var solid in root.GetComponentsInChildren<Collider>(true))
        {
            if (!solid.enabled || solid.isTrigger || !solid.gameObject.activeInHierarchy
                || solid.bounds.max.y <= root.position.y + .5f
                || solid.GetComponentInParent<XRBaseInteractable>() != null) continue;
            var modifier = solid.GetComponent<NavMeshModifier>();
            if (modifier == null) modifier = Undo.AddComponent<NavMeshModifier>(solid.gameObject);
            Undo.RecordObject(modifier, "Mark elevated outdoor geometry not walkable");
            modifier.overrideArea = true;
            modifier.area = notWalkable;
            modifier.ignoreFromBuild = false;
            modifier.applyToChildren = false;
            EditorUtility.SetDirty(modifier);
        }

        // Exclude the whole fenced yard, including the meadow underneath its
        // paddock overlay. A volume prevents a lower overlapping floor leaking in.
        var yard = root.Find("Animal Area");
        var ground = yard != null ? yard.Find("Paddock Ground") : null;
        if (ground == null || ground.GetComponent<Renderer>() == null)
            throw new InvalidOperationException("Animal yard ground is required to size its navigation exclusion.");
        var exclusion = yard.Find("Animal Yard Navigation Exclusion");
        if (exclusion == null)
        {
            var go = new GameObject("Animal Yard Navigation Exclusion");
            Undo.RegisterCreatedObjectUndo(go, "Exclude animal yard navigation");
            go.transform.SetParent(yard, false);
            exclusion = go.transform;
        }
        Undo.RecordObject(exclusion, "Fit animal yard navigation exclusion");
        var bounds = ground.GetComponent<Renderer>().bounds;
        exclusion.SetPositionAndRotation(new Vector3(bounds.center.x, root.position.y + 2.5f, bounds.center.z), Quaternion.identity);
        exclusion.localScale = Vector3.one;
        var volume = exclusion.GetComponent<NavMeshModifierVolume>();
        if (volume == null) volume = Undo.AddComponent<NavMeshModifierVolume>(exclusion.gameObject);
        Undo.RecordObject(volume, "Configure animal yard navigation exclusion");
        volume.center = Vector3.zero;
        volume.size = new Vector3(bounds.size.x, 6, bounds.size.z);
        volume.area = notWalkable;
        EditorUtility.SetDirty(volume);
    }
}
