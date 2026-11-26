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
        var door=Local(0,75);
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
        Debug.Log("HANDOFF_NAV_PASS: six locations, six excluded beds, twelve maze cells, clear front doorway, key approach and direct exit.");
    }
}

