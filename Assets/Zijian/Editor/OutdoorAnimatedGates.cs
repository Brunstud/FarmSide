using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static partial class OutdoorStructureBuilder
{
    public static void BuildAnimatedGatesAndLatch()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run against a backed-up scene in isolated batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);var before=CaptureTestRoots(scene);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        var gates=farm.GetComponentsInChildren<FarmGateLock>();
        if(gates.Any(g=>g.Motion!=null))throw new InvalidOperationException("Animated gates already installed.");
        var timber=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        var iron=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Gate Iron.mat");
        foreach(var gate in gates)
        {
            var panel=gate.Barrier.transform;float width=panel.localScale.x;
            var hinge=Group("Door Hinge",gate.transform);hinge.localPosition=new Vector3(-width*.5f,0,0);
            panel.SetParent(hinge,true);panel.gameObject.SetActive(true);
            var guard=Group("Doorway Safety Collider",gate.transform).gameObject.AddComponent<BoxCollider>();guard.center=new Vector3(0,1.75f,0);guard.size=new Vector3(width,3.5f,.22f);
            var motion=gate.gameObject.AddComponent<FarmGateMotion>();motion.Configure(hinge,guard);gate.ConfigureMotion(motion);
            foreach(float height in new[]{.55f,2.6f})
            {
                var strap=Box("Door Hinge Strap",new Vector3(-width*.5f+.25f,height,-.15f),new Vector3(.6f,.12f,.08f),iron,gate.transform,false);
                strap.transform.SetParent(hinge,true);
            }
            if(gate.Rule==FarmGateLock.GateRule.FrontKey)continue;
            foreach(var decoration in panel.Cast<Transform>().Where(t=>t.name=="Padlock"||t.name.StartsWith("Lock Shackle")||t.name=="Keyhole").ToArray())UnityEngine.Object.DestroyImmediate(decoration.gameObject);
            gate.Configure(FarmGateLock.GateRule.OutsideLatch,panel.gameObject);
            var latchRoot=Group("Outside Wooden Sliding Latch",gate.transform);
            latchRoot.localPosition=new Vector3(1.3f,0,0);
            foreach(float x in new[]{-.4f,.4f})
            {
                Box("Latch Guide Backplate",new Vector3(x,1.15f,-.15f),new Vector3(.18f,.4f,.06f),iron,latchRoot,false);
                Box("Latch Guide Front",new Vector3(x,1.15f,-.39f),new Vector3(.12f,.32f,.06f),iron,latchRoot,false);
                foreach(float y in new[]{1.01f,1.29f})Box("Latch Guide Bridge",new Vector3(x,y,-.27f),new Vector3(.12f,.045f,.26f),iron,latchRoot,false);
            }
            var bar=Group("Sliding Wooden Bar",latchRoot);bar.localPosition=new Vector3(0,1.15f,-.28f);
            Box("Timber Bolt",Vector3.zero,new Vector3(2.5f,.18f,.15f),timber,bar,false);
            var handle=Box("Latch Grip",new Vector3(.1f,0,-.13f),new Vector3(.12f,.32f,.16f),timber,bar);
            var latch=latchRoot.gameObject.AddComponent<OutsideWoodenLatch>();latch.Configure(gate,bar);latch.selectMode=InteractableSelectMode.Single;latch.colliders.Clear();latch.colliders.Add(handle.GetComponent<Collider>());
            latchRoot.SetParent(hinge,true);
            // The bolt projects into a fixed jamb keeper; sliding left withdraws it before the panel swings.
            var keeper=Group("Fixed Frame Latch Keeper",gate.transform);keeper.localPosition=new Vector3(width*.5f,1.15f,-.28f);
            Box("Keeper Face",new Vector3(0,0,-.11f),new Vector3(.18f,.32f,.06f),iron,keeper,false);
            foreach(float y in new[]{-.14f,.14f})Box("Keeper Bridge",new Vector3(0,y,0),new Vector3(.18f,.045f,.26f),iron,keeper,false);
        }
        ClearKeyFromDoorSwing(farm);
        Physics.SyncTransforms();Validate();ValidateHouseReservation();ValidateExteriorMaze();AuditWallSealing();ValidateTunnelsAndScreens();
        var side=gates.Single(g=>g.Rule==FarmGateLock.GateRule.OutsideLatch);
        if(side.RequiredKey!=null||side.GetComponentsInChildren<Transform>().Any(t=>t.name=="Padlock"||t.name=="Keyhole"))throw new Exception("Side gate still has key-lock parts.");
        if(CaptureTestRoots(scene)!=before)throw new Exception("Unrelated testing roots changed.");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        RenderLatchPreview(side);
        Debug.Log("ANIMATED_GATES_SAVED: both doors have inward hinges and solid moving panels; side has outside-only wooden sliding latch, no key lock; XR roots preserved.");
    }
    static void ClearKeyFromDoorSwing(Transform farm)
    {
        var group=farm.Find("Locked Tunnel Gates");
        foreach(string name in new[]{"Test Key Pedestal","Farm Key Spawn","Front Door Test Key"})
        {var t=group.Find(name);var p=t.localPosition;p.x=2.8f;t.localPosition=p;}
        var front=group.GetComponentsInChildren<FarmGateLock>().Single(g=>g.Rule==FarmGateLock.GateRule.FrontKey);
        var door=front.Barrier.GetComponent<BoxCollider>();var pedestal=group.Find("Test Key Pedestal").GetComponent<BoxCollider>();
        for(int angle=0;angle<=90;angle+=3)
        {
            front.Motion.Hinge.localRotation=Quaternion.Euler(0,-angle,0);
            if(Physics.ComputePenetration(door,door.transform.position,door.transform.rotation,pedestal,pedestal.transform.position,pedestal.transform.rotation,out _,out _))throw new Exception("Door swing intersects key pedestal.");
        }
        front.Motion.Hinge.localRotation=Quaternion.identity;
        Debug.Log("DOOR_SWING_CLEARANCE_OK: key pedestal clear of front panel throughout 90-degree swing.");
    }
    public static void FinishAnimatedDoorClearance()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use isolated batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);var before=CaptureTestRoots(scene);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        ClearKeyFromDoorSwing(farm);Physics.SyncTransforms();Validate();ValidateExteriorMaze();
        if(CaptureTestRoots(scene)!=before)throw new Exception("Unrelated XR roots changed.");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        RenderLatchPreview(farm.GetComponentsInChildren<FarmGateLock>().Single(g=>g.Rule==FarmGateLock.GateRule.OutsideLatch));
        Debug.Log("ANIMATED_DOOR_CLEARANCE_SAVED");
    }
    static void RenderLatchPreview(FarmGateLock side)
    {
        ShaderUtil.allowAsyncCompilation=false;
        var cam=new GameObject("Temporary Latch Preview").AddComponent<Camera>();var sun=new GameObject("Temporary Latch Sun").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        cam.transform.position=side.transform.TransformPoint(new Vector3(1,1.6f,-3.8f));cam.transform.LookAt(side.transform.TransformPoint(new Vector3(1,1.2f,0)));cam.fieldOfView=65;
        var rt=new RenderTexture(1200,1000,24);var previous=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1200,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,1000),0,0);tex.Apply();File.WriteAllBytes("Logs/SideWoodenLatch.png",tex.EncodeToPNG());
        cam.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(cam.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }
}
