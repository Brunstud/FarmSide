using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class OutdoorStructureBuilder
{
    static string CaptureTestRoots(Scene scene)
    {
        var snapshot=new StringBuilder();
        foreach(var root in scene.GetRootGameObjects().Where(g=>g.name!="Outdoor Structure"))
        foreach(var t in root.GetComponentsInChildren<Transform>(true))
        {
            snapshot.Append(EditorJsonUtility.ToJson(t.gameObject));
            foreach(var component in t.GetComponents<Component>())if(component!=null)snapshot.Append(EditorJsonUtility.ToJson(component));
        }
        return snapshot.ToString();
    }
    public static void BuildDoorFacesAndInsideKey()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var rigBefore=CaptureTestRoots(scene);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        var gates=farm.Find("Locked Tunnel Gates");
        if(gates.Find("Farm Key Spawn")!=null)throw new InvalidOperationException("Door faces/key spawn already updated.");
        foreach(var gate in gates.GetComponentsInChildren<FarmGateLock>())
        {
            var panel=gate.Barrier;
            var render=panel.GetComponent<MeshRenderer>();var material=render.sharedMaterial;render.enabled=false;
            // Two opposing visible faces, backed by one solid volume that blocks either direction.
            foreach(float side in new[]{-1f,1f})
            {
                var face=GameObject.CreatePrimitive(PrimitiveType.Quad);face.name=side>0?"Door Plane - Farm Face":"Door Plane - Outside Face";
                face.transform.SetParent(panel.transform,false);face.transform.localPosition=new Vector3(0,0,side*.51f);
                float normal=face.GetComponent<MeshFilter>().sharedMesh.normals[0].z;
                face.transform.localRotation=Quaternion.Euler(0,normal*side<0?180:0,0);
                face.GetComponent<MeshRenderer>().sharedMaterial=material;
                UnityEngine.Object.DestroyImmediate(face.GetComponent<Collider>());
            }
            var solid=panel.GetComponent<BoxCollider>();solid.enabled=true;solid.isTrigger=false;
        }
        var pedestal=gates.Find("Test Key Pedestal");pedestal.localPosition=new Vector3(1.8f,.45f,52.5f);
        var home=Group("Farm Key Spawn",gates);home.localPosition=new Vector3(1.8f,1.13f,52.5f);
        var key=gates.Find("Front Door Test Key");key.SetPositionAndRotation(home.position,home.rotation);
        key.gameObject.AddComponent<FarmKeyRespawn>().Configure(home);
        Physics.SyncTransforms();Validate();ValidateHouseReservation();ValidateExteriorMaze();AuditWallSealing();ValidateTunnelsAndScreens();
        foreach(var gate in gates.GetComponentsInChildren<FarmGateLock>())
        {
            var collider=gate.Barrier.GetComponent<BoxCollider>();
            foreach(float side in new[]{-1f,1f})foreach(float height in new[]{.4f,1.7f,3.1f})
            {
                var start=gate.transform.TransformPoint(new Vector3(0,height,side));
                if(!collider.Raycast(new Ray(start,-side*gate.transform.forward),out _,2))throw new Exception("Door not solid from both sides: "+gate.name);
            }
            if(gate.Barrier.GetComponentsInChildren<MeshRenderer>().Count(r=>r.name.StartsWith("Door Plane -"))!=2)throw new Exception("Expected two door faces.");
        }
        if(CaptureTestRoots(scene)!=rigBefore)throw new Exception("Unrelated testing roots changed.");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        RenderInsideKeyPreview();
        Debug.Log("DOOR_FACES_OK: opposing planes, solid two-direction colliders, key home inside farm; all unrelated test roots preserved.");
    }
    static void RenderInsideKeyPreview()
    {
        ShaderUtil.allowAsyncCompilation=false;
        var cam=new GameObject("Temporary Inside Key Camera").AddComponent<Camera>();var sun=new GameObject("Temporary Inside Key Sun").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        cam.transform.position=new Vector3(-1,1.7f,55);cam.transform.LookAt(new Vector3(.8f,1.2f,49));cam.fieldOfView=65;
        var rt=new RenderTexture(1200,1000,24);var previous=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1200,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,1000),0,0);tex.Apply();
        System.IO.File.WriteAllBytes("Logs/InsideFarmKey.png",tex.EncodeToPNG());cam.targetTexture=null;RenderTexture.active=previous;rt.Release();
        UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(cam.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }
}
