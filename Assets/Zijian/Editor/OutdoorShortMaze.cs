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
    static readonly Vector2Int[] ShortSolution={C(0,2),C(0,1),C(1,1),C(1,0),C(2,0),C(2,1),C(3,1),C(3,2)};
    static Vector3 ShortCell(Vector2Int c)=>new Vector3(c.x*4,0,10+c.y*4);
    static bool HasShortMaze(Transform farm)=>farm.Find("Exterior Maze/Compact Maze Layout")!=null;
    static HashSet<string> ShortEdges()
    {
        var edges=new HashSet<string>();
        var chains=new[]{ShortSolution,new[]{C(0,1),C(0,0)},new[]{C(1,1),C(1,2),C(2,2)},new[]{C(3,1),C(3,0)}};
        foreach(var chain in chains)for(int i=1;i<chain.Length;i++)edges.Add(EdgeKey(chain[i-1],chain[i]));
        return edges;
    }
    static IEnumerable<WallSpan> ShortWallSpans()
    {
        var edges=ShortEdges();
        for(int z=0;z<3;z++)for(int x=0;x<4;x++)
        {
            var p=ShortCell(C(x,z));
            if(x==0)yield return new WallSpan($"Compact west {z}",p.x-2,p.z-2,p.x-2,p.z+2);
            if(z==0)yield return new WallSpan($"Compact south {x}",p.x-2,p.z-2,p.x+2,p.z-2);
            if(x==3?z!=2:!edges.Contains(EdgeKey(C(x,z),C(x+1,z))))yield return new WallSpan($"Compact east {x},{z}",p.x+2,p.z-2,p.x+2,p.z+2);
            if(z==2?x!=0:!edges.Contains(EdgeKey(C(x,z),C(x,z+1))))yield return new WallSpan($"Compact north {x},{z}",p.x-2,p.z+2,p.x+2,p.z+2);
        }
        yield return new WallSpan("Approach west",-2.5f,20,-2.5f,29);
        yield return new WallSpan("Approach east",2.5f,20,2.5f,29);
        yield return new WallSpan("Start west shoulder",-2.5f,20,-2,20);
        yield return new WallSpan("Start east shoulder",2,20,2.5f,20);
        yield return new WallSpan("Approach first screen",-2.5f,26,.5f,26);
        yield return new WallSpan("Approach second screen",-.5f,22,2.5f,22);
        yield return new WallSpan("Return south",14,16,51.5f,16);
        yield return new WallSpan("Return north",14,20,47.5f,20);
        yield return new WallSpan("Return east",51.5f,16,51.5f,74);
        yield return new WallSpan("Return west",47.5f,20,47.5f,70);
        yield return new WallSpan("Side portal north join",48.2f,74,51.5f,74);
        yield return new WallSpan("Side portal south join",47.5f,70,48.2f,70);
    }
    static List<Vector3> ShortRoute()
    {
        var route=new List<Vector3>{new Vector3(0,0,49),new Vector3(0,0,29),new Vector3(1.4f,0,28),new Vector3(1.4f,0,24),
            new Vector3(-1.4f,0,23),new Vector3(-1.4f,0,21),new Vector3(0,0,20)};
        route.AddRange(ShortSolution.Select(ShortCell));
        route.AddRange(new[]{new Vector3(14,0,18),new Vector3(49.5f,0,18),new Vector3(49.5f,0,72),new Vector3(28,0,72)});
        return route;
    }
    // Preserve the visible wall and its corridor face. Give the void-facing side solid
    // backing, and overlap the floor underneath it so glancing contacts stay supported.
    static void BackMazeWall(Transform maze, string name, Vector3 outward)
    {
        var box = maze.Find(name).GetComponent<BoxCollider>();
        var scale = box.transform.localScale;
        var backing = Vector3.Scale(outward, new Vector3(1f / scale.x, 0, 1f / scale.z));
        var depth = 1f / scale.y;
        box.center = (backing - Vector3.up * depth) * .5f;
        box.size = Vector3.one + new Vector3(Mathf.Abs(backing.x), depth, Mathf.Abs(backing.z));
    }

    static void BackCompactMazePerimeter(Transform maze)
    {
        foreach (string name in new[] { "Maze Ground", "Maze Return East Ground", "Maze Return North Ground" })
        {
            var box = maze.Find(name).GetComponent<BoxCollider>();
            var scale = box.transform.localScale;
            // A 55 cm apron and a one-metre-deep foundation. Keep the walking height unchanged.
            box.size = new Vector3(1f + 1.1f / scale.x, 1f / scale.y, 1f + 1.1f / scale.z);
            box.center = Vector3.down * (box.size.y - 1f) * .5f;
        }
        for (int z = 0; z < 3; z++) BackMazeWall(maze, $"Compact west {z}", Vector3.left);
        for (int x = 0; x < 4; x++) BackMazeWall(maze, $"Compact south {x}", Vector3.back);
        for (int x = 1; x < 4; x++) BackMazeWall(maze, $"Compact north {x},2", Vector3.forward);
        for (int z = 0; z < 2; z++) BackMazeWall(maze, $"Compact east 3,{z}", Vector3.right);
        BackMazeWall(maze, "Return south", Vector3.back);
        BackMazeWall(maze, "Return north", Vector3.forward);
        BackMazeWall(maze, "Return west", Vector3.left);
        BackMazeWall(maze, "Return east", Vector3.right);
    }

    public static void ShortenExteriorMaze()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use an isolated backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var before=CaptureTestRoots(scene);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(HasShortMaze(farm))throw new InvalidOperationException("Compact maze already installed.");
        UnityEngine.Object.DestroyImmediate(farm.Find("Exterior Maze").gameObject);
        var maze=Group("Exterior Maze",farm);Group("Compact Maze Layout",maze);
        var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Maze Stone.mat");
        stone=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Path Gravel.mat");
        Box("Maze Ground",new Vector3(6,-.1f,14),new Vector3(16,.2f,12),stone,maze);
        Box("Maze Return East Ground",new Vector3(32.75f,-.1f,18),new Vector3(37.5f,.2f,4),stone,maze);
        Box("Maze Return North Ground",new Vector3(49.5f,-.1f,45),new Vector3(4,.2f,58),stone,maze);
        var screens=Group("Screened Maze Approach",maze);
        int index=0;
        foreach(var span in ShortWallSpans())
        {
            var d=span.b-span.a;float height=7+(index++%3)*.35f;
            var size=Mathf.Abs(d.x)>0?new Vector3(Mathf.Abs(d.x)+.35f,height,.35f):new Vector3(.35f,height,Mathf.Abs(d.z)+.35f);
            bool screen=span.name.StartsWith("Approach first")||span.name.StartsWith("Approach second");
            string name=screen?(span.name.Contains("first")?"First Sightline Screen":"Second Sightline Screen"):span.name;
            Box(name,(span.a+span.b)*.5f+Vector3.up*height*.5f,size,material,screen?screens:maze).isStatic=true;
        }
        BackCompactMazePerimeter(maze);
        Anchor("Maze Start",ShortCell(C(0,2)),maze);Anchor("Maze Exit",new Vector3(14,0,18),maze);
        var entrance=farm.Find("Ground and Paths/Entrance Connection");
        Place(entrance,new Vector3(0,-.098f,37),new Vector3(5,.2f,34));
        var access=farm.Find("Valley Access");
        // The new route approaches the side tunnel from the south, before the existing rock screen.
        UnityEngine.Object.DestroyImmediate(access.Find("Bend Ground").gameObject);
        UnityEngine.Object.DestroyImmediate(access.Find("Beyond Mountain Ground").gameObject);
        Place(access.Find("Pass Ground"),new Vector3(38.25f,-.1f,72),new Vector3(22.5f,.2f,4));
        access.Find("Beyond Mountain Connection").localPosition=new Vector3(49.5f,0,72);
        Physics.SyncTransforms();Validate();ValidateHouseReservation();ValidateExteriorMaze();AuditWallSealing();ValidateTunnelsAndScreens();
        if(CaptureTestRoots(scene)!=before)throw new Exception("Unrelated XR/test roots changed.");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        RenderShortMaze();
        Debug.Log("SHORT_MAZE_SAVED: 12 cells, 3 short dead ends; mountains, tunnels, locks, key and XR setup preserved.");
    }
    static void ValidateShortMaze(Transform farm)
    {
        var doors=farm.GetComponentsInChildren<FarmGateLock>().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).ToArray();
        // The parked cart is an optional boarding stop; its separate audit verifies the walk-around space.
        doors=doors.Concat(farm.GetComponentsInChildren<FarmMinecartRide>().SelectMany(c=>c.GetComponentsInChildren<Collider>(true))).ToArray();
        var edges=ShortEdges();var visited=new HashSet<Vector2Int>{C(0,2)};var queue=new Queue<Vector2Int>();queue.Enqueue(C(0,2));
        while(queue.Count>0)
        {
            var c=queue.Dequeue();
            foreach(var d in new[]{C(1,0),C(-1,0),C(0,1),C(0,-1)})
            {var n=c+d;if(n.x<0||n.x>=4||n.y<0||n.y>=3||!edges.Contains(EdgeKey(c,n))||!visited.Add(n))continue;queue.Enqueue(n);}
        }
        if(visited.Count!=12||edges.Count!=11)throw new Exception("Compact maze is not a connected tree.");
        var paths=new List<List<Vector3>>{ShortRoute()};
        // Also validate every side branch, not only the correct route.
        for(int z=0;z<3;z++)for(int x=0;x<4;x++)foreach(var d in new[]{C(1,0),C(0,1)})
        {var c=C(x,z);var n=c+d;if(n.x<4&&n.y<3&&edges.Contains(EdgeKey(c,n)))paths.Add(new List<Vector3>{ShortCell(c),ShortCell(n)});}
        int samples=0;
        foreach(var path in paths)for(int j=1;j<path.Count;j++)
        {
            int count=Mathf.CeilToInt(Vector3.Distance(path[j-1],path[j])*4);
            for(int i=0;i<=count;i++)
            {
                var p=Vector3.Lerp(path[j-1],path[j],(float)i/count);
                if(Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.5f,.3f,~0,QueryTriggerInteraction.Ignore).Any(c=>c.transform.IsChildOf(farm)&&!doors.Contains(c)))throw new Exception("Short maze blocked at "+p);
                if(!Physics.RaycastAll(p+Vector3.up*.2f,Vector3.down,.4f,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(farm)))throw new Exception("Short maze floor missing at "+p);
                samples++;
            }
        }
        var route=ShortRoute();float length=0;for(int i=1;i<route.Count;i++)length+=Vector3.Distance(route[i-1],route[i]);
        Debug.Log($"SHORT_MAZE_VALIDATED: {samples} capsule/floor samples, all branches; 12 connected cells, unique solution; gate-to-gate route {length:F1}m; maze solution 28m.");
    }
    static void RenderShortMaze()
    {
        ShaderUtil.allowAsyncCompilation=false;
        var cam=new GameObject("Temporary Compact Maze Preview").AddComponent<Camera>();var sun=new GameObject("Temporary Compact Maze Sun").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        cam.transform.position=new Vector3(74,100,-22);cam.transform.LookAt(new Vector3(16,0,46));cam.orthographic=true;cam.orthographicSize=57;cam.farClipPlane=400;
        var rt=new RenderTexture(1400,1100,24);var previous=RenderTexture.active;cam.targetTexture=rt;var tex=new Texture2D(1400,1100,TextureFormat.RGB24,false);
        for(int i=0;i<2;i++)
        {
            if(i==1){cam.transform.position=new Vector3(6,65,14);cam.transform.rotation=Quaternion.Euler(90,0,0);cam.orthographicSize=17;}
            cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1400,1100),0,0);tex.Apply();File.WriteAllBytes("Logs/"+(i==0?"CompactMazeOverview.png":"CompactMazeDetail.png"),tex.EncodeToPNG());
        }
        cam.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(cam.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }
}
