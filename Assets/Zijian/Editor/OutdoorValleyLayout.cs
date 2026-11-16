using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class OutdoorStructureBuilder
{
    public static void TrimValleyAndAddAccess()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Valley Access")!=null) throw new InvalidOperationException("Valley already trimmed.");
        grass=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Meadow.mat");
        stone=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Path Gravel.mat");
        wood=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        cream=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Painted Ivory.mat");
        foreach(string path in new[]{"Planting Area/Planting Sign","Animal Area/Animal Sign","Yunfan House Reservation/House Plot Sign"})
        {
            var sign=farm.Find(path); if(sign!=null) UnityEngine.Object.DestroyImmediate(sign.gameObject);
        }
        var ground=farm.Find("Ground and Paths");
        Place(ground.Find("Meadow West"),new Vector3(-18,-.12f,72),new Vector3(24,.24f,52));
        Place(ground.Find("Meadow East"),new Vector3(18,-.12f,72),new Vector3(24,.24f,52));
        Place(ground.Find("Meadow South"),new Vector3(0,-.12f,60),new Vector3(12,.24f,28));
        Place(ground.Find("Meadow North"),new Vector3(0,-.12f,92),new Vector3(12,.24f,12));
        Place(ground.Find("Entrance Connection"),new Vector3(0,-.1f,27),new Vector3(5,.2f,54));
        Place(ground.Find("Main Farm Path"),new Vector3(0,-.009f,65),new Vector3(3,.02f,22));
        var perimeter=farm.Find("Perimeter Fence - Entry Gap South"); ClearChildren(perimeter);
        Fence(new Vector3(-24,0,54),new Vector3(-2,0,54),perimeter);
        Fence(new Vector3(2,0,54),new Vector3(24,0,54),perimeter);
        Fence(new Vector3(-24,0,54),new Vector3(-24,0,91),perimeter);
        Fence(new Vector3(-24,0,91),new Vector3(24,0,91),perimeter);
        Fence(new Vector3(24,0,54),new Vector3(24,0,70),perimeter);
        Fence(new Vector3(24,0,74),new Vector3(24,0,91),perimeter);
        foreach(var run in perimeter.Cast<Transform>()) foreach(Transform part in run)
        {
            var p=part.localPosition;p.y*=1.2f/1.46f;part.localPosition=p;
            var s=part.localScale;s.y*=1.2f/1.46f;part.localScale=s;
        }
        var access=Group("Valley Access",farm);
        foreach(float x in new[]{-2.25f,2.25f}) Box("Entrance Timber Post",new Vector3(x,1.5f,54),new Vector3(.3f,3,.3f),wood,access);
        Box("Entrance Lintel",new Vector3(0,3.05f,54),new Vector3(4.8f,.25f,.35f),wood,access);
        // East route passes through a real opening, then turns behind a rock screen.
        Box("East Exit Trail",new Vector3(24.75f,-.009f,72),new Vector3(49.5f,.02f,3),stone,access,false);
        Box("Pass Ground",new Vector3(39.75f,-.1f,72),new Vector3(25.5f,.2f,4),stone,access);
        Box("Bend Ground",new Vector3(49.5f,-.1f,78),new Vector3(4,.2f,16),stone,access);
        Box("Beyond Mountain Ground",new Vector3(56,-.1f,84),new Vector3(17,.2f,4),stone,access);
        Anchor("Mountain Pass Entry",new Vector3(24,0,72),access);
        Anchor("Beyond Mountain Connection",new Vector3(62,0,84),access);
        farm.Find("Integration Anchors/Farm Entrance").localPosition=new Vector3(0,0,54);
        RebuildSmallMountains(farm,access);
        Physics.SyncTransforms(); Validate(); ValidateHouseReservation(); ValidateValleyAccess();
        if(farm.GetComponentsInChildren<TextMesh>().Length!=0) throw new Exception("Unexpected remaining sign text.");
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        RenderPreview(); RenderHouseReservationPreview();
        Debug.Log("TRIMMED_VALLEY_OK: 48x37m enclosure, no signs, southern entrance and eastern mountain exit.");
    }

    static void RebuildSmallMountains(Transform farm,Transform access,bool tunnels=false)
    {
        const int count=128,rings=5;
        var points=new Vector3[rings,count];
        for(int i=0;i<count;i++)
        {
            float a=i*Mathf.PI*2/count,s=Mathf.Sin(a),c=Mathf.Cos(a);
            float shape=Mathf.Pow(Mathf.Pow(Mathf.Abs(s),6)+Mathf.Pow(Mathf.Abs(c),6),-1f/6);
            float noise=Mathf.Sin(a*11)*1.1f;
            float peak=18+3*Mathf.Sin(a*7+.8f)+Mathf.Sin(a*17);
            float[] rx={28,32,37+noise,43+noise,48};
            float[] rz={23,27,32+noise,38+noise,43};
            float[] h={-.18f,5,peak,peak*.5f,-1};
            if(tunnels)
            {
                float degrees=i*360f/count;
                float distance=Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(degrees,90)),Mathf.Abs(Mathf.DeltaAngle(degrees,180)));
                float blend=Mathf.Clamp01((12-distance)/6.375f);
                h[0]=Mathf.Lerp(-.18f,4.7f,blend);h[4]=Mathf.Lerp(-1,4.7f,blend);
            }
            for(int r=0;r<rings;r++) points[r,i]=new Vector3(s*shape*rx[r],h[r],72+c*shape*rz[r]);
        }
        var verts=new List<Vector3>();var faces=new[]{new List<int>(),new List<int>(),new List<int>()};
        for(int r=0;r<rings-1;r++) for(int i=0;i<count;i++)
        {
            if(!tunnels && ((i>=30 && i<34)||(i>=62 && i<66))) continue;
            int n=(i+1)%count,m=r==0?0:r==1?1:2;
            Triangle(points[r,i],points[r+1,i],points[r,n],m,verts,faces);
            Triangle(points[r,n],points[r+1,i],points[r+1,n],m,verts,faces);
        }
        if(tunnels)
        {
            // Restore the rock surface above each former cut, with a downward-facing ceiling.
            foreach(int start in new[]{30,62})
            {
                for(int r=0;r<rings-1;r++) for(int i=start;i<start+4;i++)
                {
                    var a=points[r,i];a.y=3.5f;var b=points[r+1,i];b.y=3.5f;
                    var c=points[r,i+1];c.y=3.5f;var d=points[r+1,i+1];d.y=3.5f;
                    Triangle(a,c,b,1,verts,faces);Triangle(c,d,b,1,verts,faces);
                }
                foreach(int r in new[]{0,rings-1}) for(int i=start;i<start+4;i++)
                {
                    var a=points[r,i];var b=points[r,i+1];var lowA=new Vector3(a.x,3.5f,a.z);var lowB=new Vector3(b.x,3.5f,b.z);
                    if(r==0) { Triangle(a,b,lowA,1,verts,faces);Triangle(b,lowB,lowA,1,verts,faces); }
                    else { Triangle(a,lowA,b,1,verts,faces);Triangle(b,lowA,lowB,1,verts,faces); }
                }
            }
            // Raised portal shoulders need rock down to ground beside the openings.
            foreach(int r in new[]{0,rings-1}) for(int i=0;i<count;i++)
            {
                if((i>=30&&i<34)||(i>=62&&i<66))continue;
                int n=(i+1)%count;
                if(points[r,i].y<=0 && points[r,n].y<=0)continue;
                var a=points[r,i];var b=points[r,n];var lowA=new Vector3(a.x,-1,a.z);var lowB=new Vector3(b.x,-1,b.z);
                if(r==0) { Triangle(a,b,lowA,1,verts,faces);Triangle(b,lowB,lowA,1,verts,faces); }
                else { Triangle(a,lowA,b,1,verts,faces);Triangle(b,lowA,lowB,1,verts,faces); }
            }
        }
        // Close the exposed cut edges down to the floor so mountain sides are solid.
        foreach(int edge in new[]{30,34,62,66}) for(int r=0;r<rings-1;r++)
        {
            var a=points[r,edge];var b=points[r+1,edge];var lowA=new Vector3(a.x,-1,a.z);var lowB=new Vector3(b.x,-1,b.z);
            if(edge==30 || edge==62) { Triangle(a,b,lowA,1,verts,faces);Triangle(b,lowB,lowA,1,verts,faces); }
            else { Triangle(a,lowA,b,1,verts,faces);Triangle(b,lowA,lowB,1,verts,faces); }
        }
        var ridge=farm.Find("Mountain Boundary");
        var mesh=SaveLandscapeMesh("MountainBoundary",verts,faces);
        ridge.GetComponent<MeshFilter>().sharedMesh=mesh;
        ridge.GetComponent<MeshCollider>().sharedMesh=null;ridge.GetComponent<MeshCollider>().sharedMesh=mesh;

        if(tunnels)
        {
            // Match the widening tunnel footprint, including the space beside the existing paths.
            var floorVerts=new List<Vector3>();var floorFaces=new[]{new List<int>()};
            foreach(int start in new[]{30,62}) for(int r=0;r<rings-1;r++) for(int i=start;i<start+4;i++)
            {
                var a=points[r,i];a.y=-.002f;var b=points[r+1,i];b.y=-.002f;
                var c=points[r,i+1];c.y=-.002f;var d=points[r+1,i+1];d.y=-.002f;
                Triangle(a,b,c,0,floorVerts,floorFaces);Triangle(c,b,d,0,floorVerts,floorFaces);
            }
            var floor=Group("Full Width Tunnel Floors",farm.Find("Mountain Tunnels")).gameObject;
            var floorMesh=SaveLandscapeMesh("TunnelFloors",floorVerts,floorFaces);
            floor.AddComponent<MeshFilter>().sharedMesh=floorMesh;
            floor.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Path Gravel.mat");
            floor.AddComponent<MeshCollider>().sharedMesh=floorMesh;floor.isStatic=true;
        }

        if(access.Find("Mountain Exit Rock Screen")!=null) return;
        // A faceted buttress blocks the direct view past the east opening. The trail goes north around it.
        verts=new List<Vector3>();faces=new[]{new List<int>()};
        var bottom=new Vector3[8];var top=new Vector3[8];
        for(int i=0;i<8;i++)
        {
            float a=i*Mathf.PI/4;
            bottom[i]=new Vector3(54+3*Mathf.Sin(a),-.3f,72+8*Mathf.Cos(a));
            top[i]=new Vector3(54+2.4f*Mathf.Sin(a),12+(i%3),72+6*Mathf.Cos(a));
        }
        for(int i=0;i<8;i++)
        {
            int n=(i+1)%8;
            Triangle(bottom[i],bottom[n],top[i],0,verts,faces);Triangle(bottom[n],top[n],top[i],0,verts,faces);
            Triangle(top[i],top[n],new Vector3(54,15,72),0,verts,faces);
        }
        var screen=Group("Mountain Exit Rock Screen",access).gameObject;
        var rock=SaveLandscapeMesh("MountainExitScreen",verts,faces);
        screen.AddComponent<MeshFilter>().sharedMesh=rock;
        screen.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Mountain Moss Rock.mat");
        screen.AddComponent<MeshCollider>().sharedMesh=rock;screen.isStatic=true;
    }

    static Mesh SaveLandscapeMesh(string name,List<Vector3> verts,List<int>[] triangles)
    {
        string path=Root+"/Meshes/"+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew=mesh==null;
        if(isNew) mesh=new Mesh();
        // Use Mesh setters so both serialized data and live renderer buffers update.
        mesh.Clear();mesh.name=name;mesh.SetVertices(verts);mesh.subMeshCount=triangles.Length;
        for(int i=0;i<triangles.Length;i++) mesh.SetTriangles(triangles[i],i);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        if(isNew) AssetDatabase.CreateAsset(mesh,path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    public static void ValidateValleyAccess()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Exterior Maze")!=null) { ValidateExteriorMaze();return; }
        Physics.SyncTransforms();int samples=0;
        Vector3[][] routes={new[]{new Vector3(0,0,0),new Vector3(0,0,59)},
            new[]{new Vector3(0,0,72),new Vector3(49.5f,0,72),new Vector3(49.5f,0,84),new Vector3(62,0,84)}};
        foreach(var route in routes) for(int segment=0;segment<route.Length-1;segment++)
        {
            int steps=Mathf.CeilToInt(Vector3.Distance(route[segment],route[segment+1])*2);
            for(int i=0;i<=steps;i++)
            {
                var p=Vector3.Lerp(route[segment],route[segment+1],(float)i/steps);
                var blockers=Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.5f,.3f)
                    .Where(c=>c.gameObject.scene==scene).ToArray();
                if(blockers.Length>0) throw new Exception($"Access blocked at {p}: {blockers[0].name}");
                if(!Physics.RaycastAll(p+Vector3.up*.2f,Vector3.down,.4f).Any(h=>h.collider.gameObject.scene==scene))
                    throw new Exception("Missing walkable ground at "+p);
                samples++;
            }
        }
        var screen=farm.Find("Valley Access/Mountain Exit Rock Screen").GetComponent<Collider>();
        if(!screen.Raycast(new Ray(new Vector3(0,1.7f,72),Vector3.right),out _,100)) throw new Exception("East rock screen does not block the direct sightline.");
        Debug.Log($"VALLEY_ACCESS_OK: {samples} grounded capsule samples through both passes; east direct sightline screened.");
    }
}
