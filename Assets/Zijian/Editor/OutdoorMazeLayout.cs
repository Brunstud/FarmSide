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
    // Six columns, four rows. Cell centres are (6*x, 0, -25+6*z).
    static readonly Vector2Int[] MazeSolution={C(0,3),C(0,2),C(1,2),C(1,1),C(2,1),C(2,2),C(3,2),C(3,3),C(4,3),C(4,2),C(5,2),C(5,3)};
    static Vector2Int C(int x,int z)=>new Vector2Int(x,z);
    static Vector3 CellPosition(Vector2Int c)=>new Vector3(c.x*6,0,-25+c.y*6);
    static string EdgeKey(Vector2Int a,Vector2Int b)
    {
        int first=a.y*6+a.x,second=b.y*6+b.x;
        return Mathf.Min(first,second)+":"+Mathf.Max(first,second);
    }
    static HashSet<string> MazeEdges()
    {
        var edges=new HashSet<string>();
        Vector2Int[][] chains={MazeSolution,
            new[]{C(0,2),C(0,1),C(0,0),C(1,0)},new[]{C(1,2),C(1,3)},new[]{C(2,2),C(2,3)},
            new[]{C(2,1),C(2,0),C(3,0),C(3,1)},new[]{C(4,2),C(4,1),C(4,0),C(5,0),C(5,1)}};
        foreach(var chain in chains) for(int i=1;i<chain.Length;i++) edges.Add(EdgeKey(chain[i-1],chain[i]));
        return edges;
    }
    public static void BuildExteriorMaze()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Exterior Maze")!=null) throw new InvalidOperationException("Maze already exists.");
        stone=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Path Gravel.mat");
        wood=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        cream=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Painted Ivory.mat");
        var wallMaterial=Mat("Maze Stone",new Color(.29f,.33f,.27f));
        var maze=Group("Exterior Maze",farm);
        Box("Maze Ground",new Vector3(15,-.1f,-16),new Vector3(36,.2f,24),stone,maze);
        var edges=MazeEdges();
        for(int z=0;z<4;z++) for(int x=0;x<6;x++)
        {
            var p=CellPosition(C(x,z));
            if(x==0) MazeWall(p+new Vector3(-3,0,0),new Vector3(.35f,2.6f,6.35f),wallMaterial,maze);
            if(z==0) MazeWall(p+new Vector3(0,0,-3),new Vector3(6.35f,2.6f,.35f),wallMaterial,maze);
            if(x==5 ? z!=3 : !edges.Contains(EdgeKey(C(x,z),C(x+1,z))))
                MazeWall(p+new Vector3(3,0,0),new Vector3(.35f,2.6f,6.35f),wallMaterial,maze);
            if(z==3 ? x!=0 : !edges.Contains(EdgeKey(C(x,z),C(x,z+1))))
                MazeWall(p+new Vector3(0,0,3),new Vector3(6.35f,2.6f,.35f),wallMaterial,maze);
        }
        Place(farm.Find("Ground and Paths/Entrance Connection"),new Vector3(0,-.1f,25),new Vector3(5,.2f,58));
        foreach(float x in new[]{-2.5f,2.5f}) MazeWall(new Vector3(x,0,12.5f),new Vector3(.35f,2.6f,33),wallMaterial,maze);
        // Walled return passage lies east of the mountain and joins its existing side opening.
        Box("Maze Return East Ground",new Vector3(47.5f,-.1f,-7),new Vector3(29,.2f,4),stone,maze);
        Box("Maze Return North Ground",new Vector3(62,-.1f,38.5f),new Vector3(4,.2f,95),stone,maze);
        MazeWall(new Vector3(47.5f,0,-9),new Vector3(29,2.6f,.35f),wallMaterial,maze);
        MazeWall(new Vector3(46.5f,0,-5),new Vector3(27,2.6f,.35f),wallMaterial,maze);
        MazeWall(new Vector3(64,0,38.5f),new Vector3(.35f,2.6f,95),wallMaterial,maze);
        MazeWall(new Vector3(60,0,38.5f),new Vector3(.35f,2.6f,87),wallMaterial,maze);
        MazeWall(new Vector3(62,0,86),new Vector3(4.35f,2.6f,.35f),wallMaterial,maze);
        // Funnel the 6m maze openings into narrower connecting paths without gaps at corners.
        MazeWall(new Vector3(-2.75f,0,-4),new Vector3(.5f,2.6f,.35f),wallMaterial,maze);
        MazeWall(new Vector3(2.75f,0,-4),new Vector3(.5f,2.6f,.35f),wallMaterial,maze);
        MazeWall(new Vector3(33,0,-9.5f),new Vector3(.35f,2.6f,1),wallMaterial,maze);
        MazeWall(new Vector3(33,0,-4.5f),new Vector3(.35f,2.6f,1),wallMaterial,maze);

        var latch=Group("Front Exit Latch",farm.Find("Valley Access"));latch.localPosition=new Vector3(0,0,54);
        var trigger=latch.gameObject.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=new Vector3(0,1.5f,0);trigger.size=new Vector3(4.2f,3,4);
        var barrier=Box("Closed Front Gate",new Vector3(0,1.4f,0),new Vector3(4.2f,2.8f,.3f),wood,latch);
        barrier.SetActive(false);latch.gameObject.AddComponent<FrontExitLatch>().Configure(barrier);
        Anchor("Maze Start",new Vector3(0,0,-7),maze);Anchor("Maze Exit",new Vector3(33,0,-7),maze);
        Validate();ValidateHouseReservation();ValidateExteriorMaze();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        RenderMazePreview();
        Debug.Log("EXTERIOR_MAZE_OK: 6x4 maze, five dead-end branches, front exit latch, walled route to side entrance.");
    }
    static void MazeWall(Vector3 p,Vector3 size,Material material,Transform parent)
    { p.y=size.y*.5f;Box("Maze Wall",p,size,material,parent).isStatic=true; }

    public static void ValidateExteriorMaze()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);Physics.SyncTransforms();
        var environment=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(HasShortMaze(environment)){ValidateShortMaze(environment);return;}
        // Route clearance is checked with the two intended door panels conceptually open.
        // Lock-state behavior is exercised separately in Play Mode.
        var doorColliders=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FarmGateLock>())
            .SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).ToArray();
        bool screened=scene.GetRootGameObjects().Any(g=>g.transform.Find("Mountain Tunnels")!=null);
        var route=new List<Vector3>{new Vector3(0,0,59)};
        if(screened) route.AddRange(new[]{new Vector3(0,0,20),new Vector3(1.4f,0,18),new Vector3(1.4f,0,11),
            new Vector3(-1.4f,0,9),new Vector3(-1.4f,0,3),new Vector3(0,0,1)});
        route.Add(new Vector3(0,0,-4));
        route.AddRange(MazeSolution.Select(CellPosition));
        route.AddRange(new[]{new Vector3(33,0,-7),new Vector3(62,0,-7),new Vector3(62,0,84),
            new Vector3(49.5f,0,84),new Vector3(49.5f,0,72),new Vector3(0,0,72)});
        int checkedSamples=0;
        for(int segment=1;segment<route.Count;segment++)
        {
            int count=Mathf.CeilToInt(Vector3.Distance(route[segment-1],route[segment])*2);
            for(int i=0;i<=count;i++)
            {
                var p=Vector3.Lerp(route[segment-1],route[segment],(float)i/count);
                if(Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.5f,.3f,~0,QueryTriggerInteraction.Ignore).Any(c=>c.transform.IsChildOf(environment) && !doorColliders.Contains(c)))
                    throw new Exception("Maze solution obstructed at "+p);
                if(!Physics.RaycastAll(p+Vector3.up*.2f,Vector3.down,.4f,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(environment)))
                    throw new Exception("Maze floor missing at "+p);
                checkedSamples++;
            }
        }
        var edges=MazeEdges();var visited=new HashSet<Vector2Int>{C(0,3)};var queue=new Queue<Vector2Int>();queue.Enqueue(C(0,3));
        while(queue.Count>0)
        {
            var c=queue.Dequeue();
            foreach(var d in new[]{C(1,0),C(-1,0),C(0,1),C(0,-1)})
            { var n=c+d;if(n.x<0||n.x>=6||n.y<0||n.y>=4||!edges.Contains(EdgeKey(c,n))||!visited.Add(n))continue;queue.Enqueue(n); }
        }
        if(visited.Count!=24||edges.Count!=23) throw new Exception("Maze must be connected with a unique route.");
        Debug.Log($"MAZE_ROUTE_VALIDATED: {checkedSamples} grounded capsule samples; 24 connected cells, unique solution.");
    }
    static void RenderMazePreview()
    {
        ShaderUtil.allowAsyncCompilation=false;
        var camera=new GameObject("Temporary Maze Camera").AddComponent<Camera>();
        var sun=new GameObject("Temporary Maze Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        camera.transform.position=new Vector3(100,180,-85);camera.transform.LookAt(new Vector3(15,0,40));
        camera.orthographic=true;camera.orthographicSize=95;camera.farClipPlane=600;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.66f,.77f,.80f);
        var rt=new RenderTexture(1600,1200,24);var previous=RenderTexture.active;camera.targetTexture=rt;
        camera.Render();camera.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1600,1200,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();
        File.WriteAllBytes("Logs/MazeOverview.png",tex.EncodeToPNG());
        camera.transform.position=new Vector3(48,48,-56);camera.transform.LookAt(new Vector3(15,0,-16));camera.orthographicSize=28;
        camera.Render();tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();File.WriteAllBytes("Logs/MazeDetail.png",tex.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(camera.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }
}
