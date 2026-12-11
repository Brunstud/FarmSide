using System;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class StoryHandoffNavigation
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity");
        EditorSceneManager.OpenScene("Assets/Shicheng/Scenes/Shicheng_NPC.unity", OpenSceneMode.Additive);
        var farm = scene.GetRootGameObjects().Single(g => g.name == "Outdoor Structure").transform;
        var field = UnityEngine.Object.FindObjectsByType<NPCPoint>().Single(p => p.id == "farm_field");
        Vector3 Snap(Vector3 world)
        {
            if (!NavMesh.SamplePosition(world, out var hit, .4f, NavMesh.AllAreas))
                throw new InvalidOperationException("No walkable point near " + world);
            return hit.position;
        }
        Vector3 Local(float x,float z) => farm.TransformPoint(new Vector3(x,0,z));
        void Path(string name,Vector3 a,Vector3 b)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(Snap(a),Snap(b),NavMesh.AllAreas,path) || path.status != NavMeshPathStatus.PathComplete)
                throw new InvalidOperationException("Incomplete route " + name);
            Debug.Log("HANDOFF_PATH " + name);
        }
        // Sample the outdoor surface alone before adding the indoor porch.
        void RequireClear(Vector3 point)
        {
            if(NavMesh.SamplePosition(point,out _, .12f,NavMesh.AllAreas))
                throw new InvalidOperationException("Unexpected outdoor navigation at "+point);
        }
        // Check all four exterior walls, including the clear band between each wall and the meadow.
        void CheckPerimeter()
        {
            for(float x=-8.5f;x<=8.5f;x+=.25f)
            {
                for(float buffer=.25f;buffer<=1;buffer+=.25f)
                {
                    if(Mathf.Abs(x)>=.9f)RequireClear(new Vector3(x,0,-6.08f-buffer));
                    RequireClear(new Vector3(x,0,6.08f+buffer));
                }
            }
            for(float z=-6;z<=6;z+=.25f)
                for(float buffer=.25f;buffer<=1;buffer+=.25f)
                    foreach(int side in new[]{-1,1})RequireClear(new Vector3(side*(7.58f+buffer),0,z));

        }
        var patch=farm.Find("Yunfan House Reservation/Removable House Ground Patch - 12x12m").GetComponent<BoxCollider>().bounds;
        void CheckGroundPatch()
        {
            int nx=Mathf.CeilToInt(patch.size.x/.08f), nz=Mathf.CeilToInt(patch.size.z/.08f);
            for(int x=0;x<=nx;x++)
            for(int z=0;z<=nz;z++)
            {
                var point=new Vector3(Mathf.Lerp(patch.min.x,patch.max.x,(float)x/nx),patch.max.y,
                    Mathf.Lerp(patch.min.z,patch.max.z,(float)z/nz));
                if(NavMesh.SamplePosition(point,out var hit,.12f,NavMesh.AllAreas) &&
                    hit.position.x>patch.min.x && hit.position.x<patch.max.x &&
                    hit.position.z>patch.min.z && hit.position.z<patch.max.z)
                    throw new InvalidOperationException("Walkable ground patch at "+hit.position);
            }
            Debug.Log("HOUSE_GROUND_PATCH_CLEAR "+patch);
        }
        CheckGroundPatch();
        CheckPerimeter();
        var signs=farm.GetComponentsInChildren<Unity.AI.Navigation.NavMeshModifierVolume>()
            .Where(v=>v.name=="Day control" || v.name=="Outdoor item return").ToArray();
        if(signs.Length!=2)throw new InvalidOperationException("Missing sign clearance volumes");
        foreach(var volume in signs)
        {
            foreach(float side in new[]{-1f,1f})
                RequireClear(volume.transform.TransformPoint(volume.center + Vector3.forward*(side*(volume.size.z*.5f-.2f))));
        }
        var door=Local(0,70.8f);
        var entrance=farm.Find("Exterior Maze/Maze Start").position;
        var exit=farm.Find("Exterior Maze/Maze Exit").position;
        var hill=farm.Find("Stargazing hill").TransformPoint(Vector3.up*1.05f);
        Path("house-field",door,field.transform.position);
        var yard = farm.Find("Animal Area");
        foreach (var center in new[] { new Vector3(9,0,65), new Vector3(18,0,65) })
        {
            var target = yard.TransformPoint(center);
            Path("farm_field to paddock " + center.x,field.transform.position,target);
            Debug.Log("R2_NAV_SAMPLE field=" + Snap(field.transform.position).ToString("F2")
                + " pen=" + Snap(target).ToString("F2"));
        }
        if (yard.GetComponentsInChildren<NavMeshObstacle>(true).Any())
            throw new InvalidOperationException("Moving paddock obstacle");
        Path("pen-maze",Local(14,63),entrance);
        Path("maze-cemetery",entrance,farm.Find("Communal burial ground/Sora visiting point").position);
        Path("cemetery-lookout",farm.Find("Communal burial ground/Sora visiting point").position,hill);
        foreach(var bed in farm.GetComponentsInChildren<FarmCareSite>().Where(s=>s.transform.parent.name.StartsWith("Planting Bed")))
            if(NavMesh.SamplePosition(bed.transform.position,out _,.25f,NavMesh.AllAreas))
                throw new InvalidOperationException("Walkable bed: "+bed.name);
        for(int z=0;z<3;z++)
        for(int x=0;x<4;x++) Path("maze cell "+x+","+z,entrance,Local(x*4,10+z*4));
        var front=farm.GetComponentsInChildren<FarmGateLock>().Single(g=>g.Rule==FarmGateLock.GateRule.FrontKey);
        var a=Snap(front.transform.TransformPoint(Vector3.back*1.7f));
        var b=Snap(front.transform.TransformPoint(Vector3.forward*1.7f));
        if(NavMesh.Raycast(a,b,out _,NavMesh.AllAreas) || front.GetComponentsInChildren<NavMeshObstacle>().Any(o=>o.carving))
            throw new InvalidOperationException("Front doorway obstructed");
        var anchor=farm.Find("Exterior Maze/OldDoorKeyPedestal/OldDoorKeySpot");
        var reach=Snap(anchor.position-anchor.up+Vector3.back*.76f);
        Path("maze-key approach",entrance,reach);
        if(Vector3.Distance(reach,exit)>2 || NavMesh.Raycast(reach,Snap(exit),out _,NavMesh.AllAreas))
            throw new InvalidOperationException("Pedestal approach cannot go directly to exit");
        if(!Physics.Linecast(reach+Vector3.up*1.05f,anchor.position-Vector3.up*.02f,out var hit)
            ||hit.transform.name!="Tabletop")throw new InvalidOperationException("Pedestal top inaccessible");
        // Reopen the saved surfaces and the gated link in SceneBootstrap order.
        EditorSceneManager.OpenScene("Assets/Yunfan/Scenes/Yunfan_Indoor.unity");
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Additive);
        EditorSceneManager.OpenScene("Assets/Shicheng/Scenes/Shicheng_NPC.unity",OpenSceneMode.Additive);
        CheckPerimeter();
        CheckGroundPatch();
        var houseScene=UnityEngine.SceneManagement.SceneManager.GetSceneByName("Yunfan_Indoor");
        var posts=houseScene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BoxCollider>())
            .Where(collider=>collider.name=="Porch_Post").ToArray();
        if(posts.Length!=2)throw new InvalidOperationException("Expected two farmhouse porch posts");
        foreach(var post in posts)
        {
            var bounds=post.bounds;
            // Probe both faces and all four corners, from ground to column top.
            float halfX=bounds.extents.x+1.10f;
            float halfZ=bounds.extents.z+.65f; // Inside the shorter farm-facing cut, including probe tolerance.
            for(int x=-5;x<=5;x++)
            for(int z=-5;z<=5;z++)
            for(float y=0;y<bounds.max.y+.15f;y+=.15f)
                RequireClear(new Vector3(bounds.center.x+x*halfX/5,y,bounds.center.z+z*halfZ/5));
            Debug.Log("PORCH_POST_CLEAR "+bounds.center);
        }
        Debug.Log("HOUSE_PERIMETER_AND_COLUMNS_CLEAR");
        Path("farm to house",door,new Vector3(0,0,-4));
        Path("house to farm",new Vector3(0,0,-4),door);
        var doorway=UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshLink>(FindObjectsSortMode.None)
            .Single(link=>link.name=="DoorLink");
        doorway.activated=false;
        try
        {
            var closedPath=new NavMeshPath();
            NavMesh.CalculatePath(Snap(door),Snap(new Vector3(0,0,-4)),NavMesh.AllAreas,closedPath);
            if(closedPath.status==NavMeshPathStatus.PathComplete)throw new InvalidOperationException("Route bypasses NPC doorway link");
            Debug.Log("PORCH_GATED_PATH_OK");
        }
        finally { doorway.activated=true; }
        Debug.Log("HANDOFF_NAV_PASS: six locations, six excluded beds, twelve maze cells, clear front doorway, key approach and direct exit.");
    }
}

