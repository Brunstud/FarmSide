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
    // One-time batch migration, intentionally not a destructive editor menu command.
    public static void ExpandLandscape()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Mountain Boundary")!=null) throw new InvalidOperationException("Landscape is already expanded.");
        grass=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Meadow.mat");
        stone=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Path Gravel.mat");
        wood=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        cream=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Painted Ivory.mat");

        var ground=farm.Find("Ground and Paths");
        Place(ground.Find("Meadow Ground"),new Vector3(0,-.12f,48),new Vector3(120,.24f,126));
        Place(ground.Find("Entrance Connection"),new Vector3(0,-.1f,2.5f),new Vector3(5,.2f,5));
        Place(ground.Find("Main Farm Path"),new Vector3(0,.012f,48),new Vector3(5,.025f,90));
        Place(ground.Find("Cross Path"),new Vector3(0,.016f,36),new Vector3(87,.025f,3.5f));
        // Additional walkways join the enlarged bed layout and shelter.
        Box("Garden Access",new Vector3(-11,.018f,48),new Vector3(3,.025f,78),stone,ground,false);
        Box("Shelter Access",new Vector3(29,.018f,54),new Vector3(3,.025f,36),stone,ground,false);
        var boundary=farm.Find("Perimeter Fence - Entry Gap South");
        ClearChildren(boundary);
        Fence(new Vector3(-48,0,5),new Vector3(-2.5f,0,5),boundary);
        Fence(new Vector3(2.5f,0,5),new Vector3(48,0,5),boundary);
        Fence(new Vector3(-48,0,5),new Vector3(-48,0,93),boundary);
        Fence(new Vector3(48,0,5),new Vector3(48,0,93),boundary);
        Fence(new Vector3(-48,0,93),new Vector3(48,0,93),boundary);

        var plots=farm.Find("Planting Area");
        for(int row=0;row<3;row++) for(int col=0;col<2;col++)
        {
            var bed=plots.Find($"Planting Bed {row*2+col+1:00}");
            var oldCenter=new Vector3(-14+col*6,0,14+row*8);
            var center=new Vector3(-35+col*15,0,23+row*23);
            // Recenter existing authored children before scaling the bed footprint.
            foreach(Transform child in bed) child.localPosition-=oldCenter;
            bed.localPosition=center; bed.localScale=new Vector3(1.75f,1,1.8f);
        }
        plots.Find("Planting Sign").localPosition=new Vector3(-12,0,12);

        var yard=farm.Find("Animal Area");
        foreach(var run in yard.Cast<Transform>().Where(t=>t.name=="Fence Run").ToArray())
            UnityEngine.Object.DestroyImmediate(run.gameObject);
        Place(yard.Find("Paddock Ground"),new Vector3(27,.025f,57),new Vector3(34,.05f,56));
        Fence(new Vector3(10,0,29),new Vector3(44,0,29),yard);
        Fence(new Vector3(44,0,29),new Vector3(44,0,85),yard);
        Fence(new Vector3(44,0,85),new Vector3(10,0,85),yard);
        Fence(new Vector3(10,0,29),new Vector3(10,0,33.5f),yard);
        Fence(new Vector3(10,0,38.5f),new Vector3(10,0,85),yard);
        Place(yard.Find("Open Paddock Gate"),new Vector3(12,.7f,38.4f),new Vector3(4,1.1f,.12f));
        yard.Find("Animal Sign").localPosition=new Vector3(12,0,28);
        // Keep animals, shelter and troughs at human scale; enlarge only their spacing.
        yard.Find("Prebuilt Animal Shelter").localPosition=new Vector3(18,0,43);
        yard.Find("Water Trough").localPosition=new Vector3(37,0,62);
        yard.Find("Feed Trough").localPosition=new Vector3(24,0,70);
        int hay=0,sheep=0;
        foreach(Transform child in yard)
        {
            if(child.name=="Hay Bale") child.localPosition=new Vector3(25+(hay++)*1.1f,.45f,77);
            if(child.name=="Cow") child.localPosition=new Vector3(29,0,59);
            if(child.name=="Sheep") child.localPosition=(sheep++==0)?new Vector3(21,0,45):new Vector3(34,0,49);
        }
        var anchors=farm.Find("Integration Anchors");
        anchors.Find("Farm Entrance").localPosition=new Vector3(0,0,5);
        anchors.Find("Fields").localPosition=new Vector3(-11,0,36);
        anchors.Find("Animal Yard Entrance").localPosition=new Vector3(10,0,36);
        anchors.Find("Shelter Entrance").localPosition=new Vector3(29,0,72);
        Mountains(farm);
        Physics.SyncTransforms();
        Validate();
        ValidateMountainSightlines();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        RenderPreview();
        Debug.Log("OUTDOOR_EXPANSION_OK: 96x88 m enclosure, enlarged beds and paddock, continuous mountain boundary.");
    }

    static void Place(Transform t,Vector3 p,Vector3 size) { t.localPosition=p; t.localScale=size; }
    static void ClearChildren(Transform t)
    {
        for(int i=t.childCount-1;i>=0;i--) UnityEngine.Object.DestroyImmediate(t.GetChild(i).gameObject);
    }

    static void Mountains(Transform farm)
    {
        const int segments=128, rings=5;
        var points=new Vector3[rings,segments];
        for(int i=0;i<segments;i++)
        {
            float angle=i*Mathf.PI*2/segments;
            float sx=Mathf.Sin(angle),cz=Mathf.Cos(angle);
            // Rounded rectangle keeps the farm corners inside the valley.
            float shape=Mathf.Pow(Mathf.Pow(Mathf.Abs(sx),6)+Mathf.Pow(Mathf.Abs(cz),6),-1f/6);
            float jagged=2.2f*Mathf.Sin(angle*11+.4f)+1.5f*Mathf.Sin(angle*19);
            float peak=28+5*Mathf.Sin(angle*7+.8f)+2*Mathf.Sin(angle*17);
            float[] rx={57,64,73+jagged,83+jagged,96};
            float[] rz={61,68,77+jagged,87+jagged,99};
            float[] heights={-.18f,7+Mathf.Sin(angle*9)*2,peak,peak*.55f,-1};
            for(int r=0;r<rings;r++) points[r,i]=new Vector3(sx*shape*rx[r],heights[r],48+cz*shape*rz[r]);
        }
        var verts=new List<Vector3>();
        var faces=new[]{new List<int>(),new List<int>(),new List<int>()};
        for(int ring=0;ring<rings-1;ring++) for(int i=0;i<segments;i++)
        {
            int next=(i+1)%segments;
            int material=ring==0?0:(ring==1?1:2);
            Triangle(points[ring,i],points[ring+1,i],points[ring,next],material,verts,faces);
            Triangle(points[ring,next],points[ring+1,i],points[ring+1,next],material,verts,faces);
        }
        var mesh=new Mesh { name="Continuous Faceted Mountain Ridge" };
        mesh.SetVertices(verts); mesh.subMeshCount=3;
        for(int m=0;m<3;m++) mesh.SetTriangles(faces[m],m);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        Directory.CreateDirectory(Root+"/Meshes"); AssetDatabase.Refresh();
        string meshPath=Root+"/Meshes/MountainBoundary.asset";
        var savedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if(savedMesh==null) AssetDatabase.CreateAsset(mesh,meshPath);
        else
        {
            EditorUtility.CopySerialized(mesh,savedMesh);
            UnityEngine.Object.DestroyImmediate(mesh);
            mesh=savedMesh; EditorUtility.SetDirty(mesh);
        }
        var ridge=Group("Mountain Boundary",farm).gameObject;
        ridge.AddComponent<MeshFilter>().sharedMesh=mesh;
        ridge.AddComponent<MeshRenderer>().sharedMaterials=new[]{
            Mat("Mountain Foothills",new Color(.26f,.35f,.18f)),
            Mat("Mountain Moss Rock",new Color(.32f,.36f,.28f)),
            Mat("Mountain Slate",new Color(.36f,.39f,.38f))};
        ridge.AddComponent<MeshCollider>().sharedMesh=mesh;
        ridge.isStatic=true;
    }

    static void Triangle(Vector3 a,Vector3 b,Vector3 c,int mat,List<Vector3> vertices,List<int>[] triangles)
    {
        int start=vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c);
        triangles[mat].Add(start); triangles[mat].Add(start+1); triangles[mat].Add(start+2);
    }

    public static void ValidateMountainSightlines()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);
        if(!scene.isLoaded) scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        var collider=farm.Find("Mountain Boundary").GetComponent<MeshCollider>();
        if(farm.Find("Valley Access")!=null) { ValidateValleyAccess(); return; }
        Physics.SyncTransforms();
        int checkedRays=0;
        foreach(float x in new[]{-44f,-22f,0f,22f,44f})
        foreach(float z in new[]{9f,28f,48f,68f,89f})
        foreach(float pitch in new[]{0f,5f})
        for(int angle=0;angle<360;angle+=5)
        {
            var direction=new Vector3(Mathf.Sin(angle*Mathf.Deg2Rad),Mathf.Tan(pitch*Mathf.Deg2Rad),Mathf.Cos(angle*Mathf.Deg2Rad)).normalized;
            if(!collider.Raycast(new Ray(new Vector3(x,1.7f,z),direction),out _,300))
                throw new Exception($"Mountain sightline gap at {x},{z}, heading {angle}, pitch {pitch}.");
            checkedRays++;
        }
        Debug.Log($"MOUNTAIN_SIGHTLINES_OK: {checkedRays} rays from 25 player-height positions, 360 degrees, horizontal and 5-degree upward views.");
    }
}
