using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class OutdoorStructureBuilder
{
    public static void SealMazeWallConnections()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        var maze=farm.Find("Exterior Maze");
        if(maze.Find("Sealed Return Connections")!=null)throw new InvalidOperationException("Wall connections already repaired.");
        try { AuditWallSealing(); }
        catch(Exception e) when(e.Message.StartsWith("WALL_AUDIT_FAILED:"))
        {
            // Preserve the failing reproduction before changing the scene.
            File.Copy("Logs/WallSealingAudit.txt","Logs/WallSealingAudit_Before.txt",true);
            Debug.Log("WALL_BASELINE_REPRODUCED: "+e.Message);
        }
        var south=maze.Cast<Transform>().Single(t=>t.name=="Maze Wall" && Mathf.Abs(t.localPosition.x-47.5f)<.01f && Mathf.Abs(t.localPosition.z+9)<.01f);
        var p=south.localPosition;p.x=48.5f;south.localPosition=p;
        var s=south.localScale;s.x=31.35f;south.localScale=s;
        var north=maze.Cast<Transform>().Single(t=>t.name=="Maze Wall" && Mathf.Abs(t.localPosition.x-62)<.01f && Mathf.Abs(t.localPosition.z-86)<.01f);
        p=north.localPosition;p.x=55.75f;north.localPosition=p;
        s=north.localScale;s.x=16.85f;north.localScale=s;
        var group=Group("Sealed Return Connections",maze);
        var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Maze Stone.mat");
        var needed=new[]{"Return inner north","Side bend outer west","Side bend inner east","Side bend south cap","Side portal north join"};
        foreach(var span in RequiredWallSpans().Where(w=>needed.Contains(w.name)))
        {
            var delta=span.b-span.a;var centre=(span.a+span.b)*.5f+Vector3.up*3.85f;
            var size=Mathf.Abs(delta.x)>0?new Vector3(Mathf.Abs(delta.x)+.35f,7.7f,.35f):new Vector3(.35f,7.7f,Mathf.Abs(delta.z)+.35f);
            Box(span.name,centre,size,material,group).isStatic=true;
        }
        Physics.SyncTransforms();AuditWallSealing();Validate();ValidateHouseReservation();ValidateExteriorMaze();ValidateTunnelsAndScreens();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        RenderMazePreview();RenderWallRepairViews();
        Debug.Log("WALL_REPAIR_OK: two boundary extensions, five missing wall sections added, route preserved.");
    }

    static void RenderWallRepairViews()
    {
        ShaderUtil.allowAsyncCompilation=false;
        var cam=new GameObject("Temporary Wall Audit Camera").AddComponent<Camera>();
        var sun=new GameObject("Temporary Wall Audit Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        cam.fieldOfView=60;cam.farClipPlane=300;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.66f,.77f,.8f);
        var rt=new RenderTexture(1600,1200,24);var previous=RenderTexture.active;cam.targetTexture=rt;
        var tex=new Texture2D(1600,1200,TextureFormat.RGB24,false);
        var positions=new[]{new Vector3(73,15,-22),new Vector3(76,24,97)};
        var targets=new[]{new Vector3(61,3,-5),new Vector3(54,2,79)};
        var names=new[]{"SealedMazeCorner.png","SealedSideReturn.png"};
        for(int i=0;i<positions.Length;i++)
        {
            cam.transform.position=positions[i];cam.transform.LookAt(targets[i]);cam.Render();cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();File.WriteAllBytes("Logs/"+names[i],tex.EncodeToPNG());
        }
        cam.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(cam.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }

    struct WallSpan
    {
        public string name;public Vector3 a,b;
        public WallSpan(string name,float ax,float az,float bx,float bz)
        {this.name=name;a=new Vector3(ax,0,az);b=new Vector3(bx,0,bz);}
    }
    static IEnumerable<WallSpan> RequiredWallSpans()
    {
        var edges=MazeEdges();
        for(int z=0;z<4;z++)for(int x=0;x<6;x++)
        {
            float px=x*6,pz=-25+z*6;
            if(x==0)yield return new WallSpan($"Maze west {z}",px-3,pz-3,px-3,pz+3);
            if(z==0)yield return new WallSpan($"Maze south {x}",px-3,pz-3,px+3,pz-3);
            if(x==5?z!=3:!edges.Contains(EdgeKey(C(x,z),C(x+1,z))))yield return new WallSpan($"Maze east {x},{z}",px+3,pz-3,px+3,pz+3);
            if(z==3?x!=0:!edges.Contains(EdgeKey(C(x,z),C(x,z+1))))yield return new WallSpan($"Maze north {x},{z}",px-3,pz+3,px+3,pz+3);
        }
        yield return new WallSpan("Approach west",-2.5f,-4,-2.5f,29);
        yield return new WallSpan("Approach east",2.5f,-4,2.5f,29);
        yield return new WallSpan("Maze start west shoulder",-3,-4,-2.5f,-4);
        yield return new WallSpan("Maze start east shoulder",2.5f,-4,3,-4);
        yield return new WallSpan("Maze exit south shoulder",33,-10,33,-9);
        yield return new WallSpan("Maze exit north shoulder",33,-5,33,-4);
        yield return new WallSpan("Return outer south corner",33,-9,64,-9);
        yield return new WallSpan("Return inner south",33,-5,60,-5);
        yield return new WallSpan("Return outer east",64,-9,64,86);
        yield return new WallSpan("Return inner east",60,-5,60,82);
        yield return new WallSpan("Return outer north",47.5f,86,64,86);
        yield return new WallSpan("Return inner north",51.5f,82,60,82);
        yield return new WallSpan("Side bend outer west",47.5f,74,47.5f,86);
        yield return new WallSpan("Side bend inner east",51.5f,70,51.5f,82);
        yield return new WallSpan("Side bend south cap",48.2f,70,51.5f,70);
        yield return new WallSpan("Side portal north join",47.5f,74,48.2f,74);
        yield return new WallSpan("Approach first screen",-2.5f,14,.5f,14);
        yield return new WallSpan("Approach second screen",-.5f,6,2.5f,6);
    }

    public static void AuditWallSealing()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);
        if(!scene.isLoaded)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        Physics.SyncTransforms();var failures=new List<string>();int checkedRays=0;
        foreach(var span in HasShortMaze(farm)?ShortWallSpans():RequiredWallSpans())
        {
            int steps=Mathf.CeilToInt(Vector3.Distance(span.a,span.b)/.1f);
            var direction=span.b-span.a;var normal=new Vector3(-direction.z,0,direction.x).normalized;
            int missing=0;Vector3 first=Vector3.zero,last=Vector3.zero;
            foreach(float height in new[]{.2f,1.7f,3.2f,6.5f})for(int i=0;i<=steps;i++)foreach(float side in new[]{-1f,1f})
            {
                var p=Vector3.Lerp(span.a,span.b,(float)i/steps)+Vector3.up*height;
                var hits=Physics.RaycastAll(p+normal*side*.65f,-normal*side,1.3f,~0,QueryTriggerInteraction.Ignore);
                if(!hits.Any(h=>h.collider.transform.IsChildOf(farm)))
                {if(missing==0)first=p;last=p;missing++;}
                checkedRays++;
            }
            if(missing>0)failures.Add($"{span.name}: {missing} missing rays; first {first}; last {last}");
        }
        var mountain=farm.Find("Mountain Boundary").GetComponent<MeshCollider>();
        foreach(float height in new[]{.2f,1.7f,3.2f})for(int i=0;i<=36;i++)foreach(float side in new[]{-1f,1f})
        {
            float d=29.5f+i*.5f;
            foreach(var ray in new[]{new Ray(new Vector3(0,height,d),Vector3.right*side),new Ray(new Vector3(d,height,72),Vector3.forward*side)})
            {
                if(!mountain.Raycast(ray,out _,8))failures.Add("Tunnel side opening at "+ray.origin+" direction "+ray.direction);
                checkedRays++;
            }
        }
        Directory.CreateDirectory("Logs");File.WriteAllLines("Logs/WallSealingAudit.txt",new[]{$"Checked {checkedRays} rays; failing spans/probes {failures.Count}"}.Concat(failures));
        foreach(var failure in failures)Debug.LogWarning("WALL_GAP: "+failure);
        if(failures.Count>0)throw new Exception($"WALL_AUDIT_FAILED: {failures.Count} failing spans/probes; see Logs/WallSealingAudit.txt");
        Debug.Log($"WALL_SEALING_OK: {checkedRays} two-sided boundary and tunnel-wall rays, sampled at 0.1m across four wall heights.");
    }
}
