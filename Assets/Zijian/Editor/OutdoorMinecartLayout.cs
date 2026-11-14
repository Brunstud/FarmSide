using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static partial class OutdoorStructureBuilder
{
    static void MinecartRoute(out Vector3[] points,out float[] speeds)
    {
        var p=new List<Vector3>();var s=new List<float>();
        void Add(float x,float z,float speed){p.Add(new Vector3(x,0,z));s.Add(speed);}
        Add(17,18,10);Add(40,18,10);Add(46,18,2);Add(48.3f,18,2);
        for(int i=1;i<=8;i++){float a=(-90+i*90f/8)*Mathf.Deg2Rad;Add(48.3f+1.2f*Mathf.Cos(a),19.2f+1.2f*Mathf.Sin(a),2);}
        Add(49.5f,24,2);Add(49.5f,30,10);Add(49.5f,62,10);Add(49.5f,68,2);Add(49.5f,70.8f,2);
        for(int i=1;i<=8;i++){float a=i*90f/8*Mathf.Deg2Rad;Add(48.3f+1.2f*Mathf.Cos(a),70.8f+1.2f*Mathf.Sin(a),2);}
        Add(44,72,2);Add(39,72,8);Add(36,72,8);Add(32.5f,72,3);
        points=p.ToArray();speeds=s.ToArray();
    }
    public static void BuildReturnMinecart()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use a current backed-up scene in isolated batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);var before=CaptureTestRoots(scene);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Return Minecart Railway")!=null)throw new InvalidOperationException("Return cart already exists.");
        var railway=Group("Return Minecart Railway",farm);
        var steel=Mat("Minecart Steel",new Color(.38f,.41f,.43f));
        var iron=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Gate Iron.mat");
        var timber=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        MinecartRoute(out var points,out var speeds);
        var track=Group("Flush Track and Sleepers",railway);
        for(int i=1;i<points.Length;i++)
        {
            var d=points[i]-points[i-1];var right=Vector3.Cross(Vector3.up,d.normalized);var rotation=Quaternion.LookRotation(d);
            foreach(float side in new[]{-1f,1f})
            {
                var rail=Box("Rail",(points[i]+points[i-1])*.5f+right*side*.46f+Vector3.up*.005f,new Vector3(.055f,.02f,d.magnitude+.025f),steel,track);
                rail.transform.rotation=rotation;rail.isStatic=true;
            }
        }
        float carry=0;
        for(int i=1;i<points.Length;i++)
        {
            var d=points[i]-points[i-1];
            while(carry<d.magnitude)
            {
                var sleeper=Box("Sleeper",points[i-1]+d.normalized*carry+Vector3.down*.01f,new Vector3(1.18f,.025f,.18f),timber,track);
                sleeper.transform.rotation=Quaternion.LookRotation(d);sleeper.isStatic=true;carry+=1.5f;
            }
            carry-=d.magnitude;
        }
        var cart=Group("Return Minecart",railway);cart.position=points[0];cart.rotation=Quaternion.LookRotation(points[1]-points[0]);
        Box("Cart Floor",new Vector3(0,.4f,0),new Vector3(1.28f,.16f,1.75f),steel,cart);
        foreach(float side in new[]{-1f,1f})
        {
            Box("Cart Side",new Vector3(side*.59f,.73f,0),new Vector3(.1f,.5f,1.75f),steel,cart);
            Box("Cart End",new Vector3(0,.73f,side*.825f),new Vector3(1.28f,.5f,.1f),steel,cart);
            Box("Side Rim",new Vector3(side*.61f,1,0),new Vector3(.13f,.08f,1.8f),iron,cart);
            Box("End Rim",new Vector3(0,1,side*.85f),new Vector3(1.35f,.08f,.12f),iron,cart);
            Box("Wooden Grip",new Vector3(side*.7f,.8f,0),new Vector3(.12f,.12f,.45f),timber,cart);
        }
        Box("Seat",new Vector3(0,.55f,.1f),new Vector3(1.07f,.12f,.45f),timber,cart);
        var wheels=new List<Transform>();
        foreach(float x in new[]{-.61f,.61f})foreach(float z in new[]{-.53f,.53f})
        {
            var wheel=GameObject.CreatePrimitive(PrimitiveType.Cylinder);wheel.name="Wheel";wheel.transform.SetParent(cart,false);
            wheel.transform.localPosition=new Vector3(x,.25f,z);wheel.transform.localRotation=Quaternion.Euler(0,0,90);wheel.transform.localScale=new Vector3(.38f,.1f,.38f);
            wheel.GetComponent<Renderer>().sharedMaterial=iron;wheels.Add(wheel.transform);
        }
        var body=cart.gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
        var solids=cart.GetComponentsInChildren<Collider>();var ride=cart.gameObject.AddComponent<FarmMinecartRide>();ride.selectMode=InteractableSelectMode.Single;
        ride.colliders.Clear();ride.colliders.AddRange(solids);ride.Configure(points,speeds,solids,wheels.ToArray());
        Anchor("Boarding Approach",new Vector3(15,0,18),railway);Anchor("Side Door Dismount",new Vector3(30.5f,0,72),railway);
        Physics.SyncTransforms();Validate();ValidateHouseReservation();ValidateExteriorMaze();AuditWallSealing();ValidateTunnelsAndScreens();ValidateMinecartRoute(farm,ride,points);
        if(CaptureTestRoots(scene)!=before)throw new Exception("Existing XR/test roots changed.");
        PrefabUtility.SaveAsPrefabAssetAndConnect(cart.gameObject,Root+"/Prefabs/Return Minecart.prefab",InteractionMode.AutomatedAction);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();RenderMinecartPreview();
        Debug.Log("MINECART_BUILT: interactable cart, rails, rounded corners, side-door dismount; existing XR roots preserved.");
    }
    static void ValidateMinecartRoute(Transform farm,FarmMinecartRide ride,Vector3[] points)
    {
        int count=0;float length=0;
        foreach(var c in ride.GetComponentsInChildren<Collider>())c.enabled=false;
        for(int i=1;i<points.Length;i++)
        {
            var d=points[i]-points[i-1];length+=d.magnitude;int samples=Mathf.CeilToInt(d.magnitude*4);
            for(int n=0;n<=samples;n++)
            {
                var p=Vector3.Lerp(points[i-1],points[i],(float)n/samples);
                if(Physics.OverlapBox(p+Vector3.up*.65f,new Vector3(.76f,.55f,.93f),Quaternion.LookRotation(d),~0,QueryTriggerInteraction.Ignore).Any(c=>c.transform.IsChildOf(farm)))throw new Exception("Minecart body obstructed at "+p);
                if(Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*2.1f,.3f,~0,QueryTriggerInteraction.Ignore).Any(c=>c.transform.IsChildOf(farm)))throw new Exception("Minecart passenger obstructed at "+p);
                if(!Physics.RaycastAll(p+Vector3.up*.2f,Vector3.down,.4f,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(farm)))throw new Exception("Rail route has no ground at "+p);
                count++;
            }
        }
        foreach(var c in ride.GetComponentsInChildren<Collider>())c.enabled=true;
        Physics.SyncTransforms();
        var walk=new[]{new Vector3(14,0,18),new Vector3(15,0,19.15f),new Vector3(19,0,19.15f),new Vector3(20,0,18)};
        for(int i=1;i<walk.Length;i++)for(int n=0;n<=20;n++)
        {var p=Vector3.Lerp(walk[i-1],walk[i],n/20f);if(Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.5f,.3f,~0,QueryTriggerInteraction.Ignore).Any(c=>c.transform.IsChildOf(farm)))throw new Exception("Pedestrian bypass obstructed at "+p);}
        Debug.Log($"MINECART_ROUTE_OK: {length:F1}m, {count} cart/passenger/floor samples, parked-cart pedestrian bypass clear.");
    }
    static void RenderMinecartPreview()
    {
        ShaderUtil.allowAsyncCompilation=false;var cam=new GameObject("Temporary Minecart Camera").AddComponent<Camera>();var sun=new GameObject("Temporary Minecart Sun").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        cam.transform.position=new Vector3(14.8f,2.1f,19.4f);cam.transform.LookAt(new Vector3(17,.6f,18));cam.fieldOfView=65;
        var rt=new RenderTexture(1200,900,24);var previous=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1200,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,900),0,0);tex.Apply();File.WriteAllBytes("Logs/ReturnMinecart.png",tex.EncodeToPNG());
        cam.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(cam.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }
}
