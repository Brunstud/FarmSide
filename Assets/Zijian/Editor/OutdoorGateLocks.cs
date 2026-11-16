using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static partial class OutdoorStructureBuilder
{
    public static void BuildGateLocks()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Locked Tunnel Gates")!=null)throw new InvalidOperationException("Gates already installed.");
        var fence=farm.Find("Perimeter Fence - Entry Gap South");if(fence!=null)UnityEngine.Object.DestroyImmediate(fence.gameObject);
        var access=farm.Find("Valley Access");
        foreach(var t in access.Cast<Transform>().Where(t=>t.name=="Front Exit Latch" || t.name=="Entrance Timber Post" || t.name=="Entrance Lintel").ToArray())
            UnityEngine.Object.DestroyImmediate(t.gameObject);
        var group=Group("Locked Tunnel Gates",farm);
        var approach=farm.Find("Ground and Paths/Entrance Connection");
        var approachPosition=approach.localPosition;approachPosition.y=-.098f;approach.localPosition=approachPosition; // Avoid coplanar grass/path flicker.
        wood=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        var metal=Mat("Gate Iron",new Color(.12f,.14f,.15f));
        var brass=Mat("Key Brass",new Color(.85f,.58f,.12f));
        var lockColor=Mat("Gate Lock Red",new Color(.55f,.1f,.08f));
        // The test key is reachable from Main's current outside spawn.
        Box("Test Key Pedestal",new Vector3(1.8f,.45f,46.8f),new Vector3(.65f,.9f,.65f),wood,group);
        var key=Group("Front Door Test Key",group);key.localPosition=new Vector3(1.8f,1.13f,46.8f);
        Box("Key Stem",new Vector3(0,-.1f,0),new Vector3(.025f,.23f,.025f),brass,key,false);
        for(int i=0;i<12;i++)
        {
            float angle=i*Mathf.PI/6;
            var ring=Box("Key Ring",new Vector3(Mathf.Sin(angle)*.075f,Mathf.Cos(angle)*.075f+.06f,0),new Vector3(.045f,.025f,.025f),brass,key,false);
            ring.transform.localRotation=Quaternion.Euler(0,0,-angle*Mathf.Rad2Deg);
        }
        foreach(float y in new[]{-.13f,-.19f})Box("Key Tooth",new Vector3(.025f,y,0),new Vector3(.06f,.025f,.025f),brass,key,false);
        var keyCollider=key.gameObject.AddComponent<BoxCollider>();keyCollider.center=new Vector3(0,-.04f,0);keyCollider.size=new Vector3(.19f,.36f,.07f);
        var rb=key.gameObject.AddComponent<Rigidbody>();rb.mass=.15f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        var grab=key.gameObject.AddComponent<XRGrabInteractable>();grab.colliders.Clear();grab.colliders.Add(keyCollider);grab.throwOnDetach=false;
        var front=CreateLockedGate("Front Key Gate",new Vector3(0,0,49),0,5.8f,FarmGateLock.GateRule.FrontKey,group,metal,lockColor,rb);
        CreateLockedGate("Side Outside-Only Gate",new Vector3(28,0,72),-90,4.8f,FarmGateLock.GateRule.OutsideOnly,group,metal,lockColor);
        foreach(float side in new[]{-1f,1f})
        {
            var socket=Group("Key Socket",front.transform);socket.localPosition=new Vector3(1.4f,1.1f,side*.32f);
            var trigger=socket.gameObject.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(.4f,.45f,.3f);
            socket.gameObject.AddComponent<GateKeySocket>().Configure(front);
        }
        farm.Find("Integration Anchors/Farm Entrance").localPosition=new Vector3(0,0,49);
        Physics.SyncTransforms();Validate();ValidateHouseReservation();ValidateExteriorMaze();AuditWallSealing();ValidateTunnelsAndScreens();
        if(farm.GetComponentsInChildren<FarmGateLock>().Length!=2 || farm.Find("Perimeter Fence - Entry Gap South")!=null)
            throw new Exception("Gate/fence migration incomplete.");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        RenderMazePreview();RenderGatePreview();
        Debug.Log("GATE_LOCKS_BUILT: perimeter fence removed; keyed front tunnel gate, grab key, outside-only side gate.");
    }
    static FarmGateLock CreateLockedGate(string name,Vector3 p,float yaw,float width,FarmGateLock.GateRule rule,Transform parent,Material metal,Material lockColor,Rigidbody key=null)
    {
        var t=Group(name,parent);t.localPosition=p;t.localRotation=Quaternion.Euler(0,yaw,0);
        var panel=Box("Locked Door Panel",new Vector3(0,1.75f,0),new Vector3(width,3.5f,.22f),wood,t);
        // Visual lock lives on the barrier, so it disappears with the opened prototype door.
        foreach(float side in new[]{-1f,1f})
        {
            float lockX=rule==FarmGateLock.GateRule.FrontKey?1.4f:0;
            var padlock=Box("Padlock",Vector3.zero,new Vector3(.23f,.29f,.12f),lockColor,t,false);
            padlock.transform.localPosition=new Vector3(lockX,1.1f,side*.2f);
            padlock.transform.SetParent(panel.transform,true);
            foreach(float offset in new[]{-.075f,.075f})
            {
                var leg=Box("Lock Shackle",new Vector3(lockX+offset,1.29f,side*.2f),new Vector3(.035f,.13f,.035f),metal,t,false);
                leg.transform.SetParent(panel.transform,true);
            }
            var top=Box("Lock Shackle Top",new Vector3(lockX,1.355f,side*.2f),new Vector3(.185f,.035f,.035f),metal,t,false);top.transform.SetParent(panel.transform,true);
            var hole=Box("Keyhole",new Vector3(lockX,1.1f,side*.265f),new Vector3(.035f,.085f,.015f),metal,t,false);hole.transform.SetParent(panel.transform,true);
        }
        foreach(float x in new[]{-width*.5f,width*.5f})Box("Iron Door Jamb",new Vector3(x,1.75f,0),new Vector3(.15f,3.5f,.3f),metal,t);
        var trigger=t.gameObject.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=new Vector3(0,1.5f,0);trigger.size=new Vector3(width,3,4);
        var gate=t.gameObject.AddComponent<FarmGateLock>();gate.Configure(rule,panel,key);return gate;
    }
    static void RenderGatePreview()
    {
        ShaderUtil.allowAsyncCompilation=false;
        var cam=new GameObject("Temporary Gate Camera").AddComponent<Camera>();var sun=new GameObject("Temporary Gate Sun").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        cam.transform.position=new Vector3(-1,1.7f,44);cam.transform.LookAt(new Vector3(.8f,1.2f,49));cam.fieldOfView=65;cam.farClipPlane=200;
        var rt=new RenderTexture(1200,1000,24);var previous=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1200,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,1000),0,0);tex.Apply();File.WriteAllBytes("Logs/FrontKeyGate.png",tex.EncodeToPNG());
        cam.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(cam.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }
}
