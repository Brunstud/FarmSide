using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.XR.CoreUtils;

public static partial class OutdoorStructureBuilder
{
    static bool SupportedGroundOverlay(Renderer renderer,Transform farm)
    {
        var b=renderer.bounds;
        if(b.size.y>.061f||b.max.y>.05f)return false;
        foreach(var offset in new[]{Vector3.zero,new Vector3(b.extents.x*.9f,0,b.extents.z*.9f),new Vector3(-b.extents.x*.9f,0,-b.extents.z*.9f)})
            if(!Physics.RaycastAll(b.center+offset+Vector3.up*.2f,Vector3.down,.4f,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(farm)))return false;
        return true;
    }
    public static void BuildSceneCollision()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use isolated batch mode with a current scene backup.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);var before=CaptureTestRoots(scene);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.GetComponentInChildren<FarmSimulatorCollision>()!=null)throw new InvalidOperationException("Collision fix already installed.");
        Physics.SyncTransforms();var report=new List<string>();int added=0,covered=0,grounded=0;
        foreach(var r in farm.GetComponentsInChildren<Renderer>(true))
        {
            if(!r.enabled)continue;
            if(r.GetComponentsInParent<Collider>(true).Any(c=>c.enabled&&!c.isTrigger)){covered++;continue;}
            if(SupportedGroundOverlay(r,farm)){grounded++;continue;}
            var filter=r.GetComponent<MeshFilter>();
            if(filter==null||filter.sharedMesh==null)throw new Exception("No collider shape for "+OutdoorCollisionAudit.PathOf(r.transform));
            var collider=r.gameObject.AddComponent<BoxCollider>();collider.center=filter.sharedMesh.bounds.center;collider.size=filter.sharedMesh.bounds.size;
            report.Add("ADDED "+OutdoorCollisionAudit.PathOf(r.transform));added++;
        }
        var rig=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<XROrigin>()).Single();
        Group("Simulator Body Collision",farm).gameObject.AddComponent<FarmSimulatorCollision>().Configure(rig);
        Physics.SyncTransforms();Validate();ValidateHouseReservation();ValidateExteriorMaze();AuditWallSealing();ValidateTunnelsAndScreens();
        if(CaptureTestRoots(scene)!=before)throw new Exception("Saved XR/test roots changed.");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        report.Insert(0,$"Added {added} solid detail colliders; {covered} rendered objects already covered; {grounded} flat overlays backed by existing ground.");
        File.WriteAllLines("Logs/SceneCollisionCoverage.txt",report);
        Debug.Log("SCENE_COLLISION_SAVED: "+report[0]+" Simulator tracked-pose constraint added; existing XR prefab and bindings preserved.");
    }
}
