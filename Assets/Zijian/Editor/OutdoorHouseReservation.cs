using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class OutdoorStructureBuilder
{
    // One-time migration on the expanded scene. All dimensions are metres.
    public static void ReserveHouseAndSetHumanScale()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Yunfan House Reservation")!=null) throw new InvalidOperationException("House reservation already exists.");
        if(farm.Find("Mountain Boundary")==null) throw new InvalidOperationException("Expand the landscape first.");
        grass=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Meadow.mat");
        stone=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Path Gravel.mat");
        wood=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        dirt=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Cultivated Soil.mat");
        cream=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Painted Ivory.mat");
        roof=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Barn Sage.mat");
        var ground=farm.Find("Ground and Paths");

        // Preserve Y=0, but split the ground so the house patch can be removed for a basement.
        var west=ground.Find("Meadow Ground"); west.name="Meadow West";
        Place(west,new Vector3(-33,-.12f,48),new Vector3(54,.24f,126));
        Box("Meadow East",new Vector3(33,-.12f,48),new Vector3(54,.24f,126),grass,ground);
        Box("Meadow South",new Vector3(0,-.12f,29.5f),new Vector3(12,.24f,89),grass,ground);
        Box("Meadow North",new Vector3(0,-.12f,98.5f),new Vector3(12,.24f,25),grass,ground);
        Place(ground.Find("Entrance Connection"),new Vector3(0,-.1f,2.5f),new Vector3(3,.2f,5));
        Place(ground.Find("Main Farm Path"),new Vector3(0,-.009f,39.5f),new Vector3(3,.02f,73));
        Place(ground.Find("Cross Path"),new Vector3(0,-.009f,36),new Vector3(87,.02f,2));
        Place(ground.Find("Garden Access"),new Vector3(-11,-.009f,48),new Vector3(2,.02f,78));
        Place(ground.Find("Shelter Access"),new Vector3(26,-.009f,53.75f),new Vector3(2,.02f,35.5f));

        var reservation=Group("Yunfan House Reservation",farm);
        Box("Removable House Ground Patch - 12x12m",new Vector3(0,-.12f,80),new Vector3(12,.24f,12),
            Mat("House Plot Meadow",new Color(.39f,.49f,.24f)),reservation);
        // No building placeholder or collision volume occupies the reserved plot.
        Anchor("House Prefab Origin - Ground Center",new Vector3(0,0,80),reservation);
        Anchor("Front Door - South Facing",new Vector3(0,0,76),reservation);
        Anchor("Clearance Southwest",new Vector3(-8,0,72),reservation);
        Anchor("Clearance Northeast",new Vector3(8,0,88),reservation);
        Sign("House Plot Sign","HOUSE PLOT",new Vector3(-9,0,72),reservation);

        // Fence caps finish at 1.2 m. Keep horizontal lengths and animal scale unchanged.
        foreach(var run in farm.GetComponentsInChildren<Transform>().Where(t=>t.name=="Fence Run"))
        foreach(Transform part in run)
        {
            var p=part.localPosition; p.y*=1.2f/1.46f; part.localPosition=p;
            var s=part.localScale; s.y*=1.2f/1.46f; part.localScale=s;
        }
        var yard=farm.Find("Animal Area");
        Place(yard.Find("Open Paddock Gate"),new Vector3(12,.65f,38.4f),new Vector3(4,1.1f,.12f));
        Place(yard.Find("Paddock Ground"),new Vector3(27,-.026f,57),new Vector3(34,.05f,56));
        var shelter=yard.Find("Prebuilt Animal Shelter");
        foreach(Transform part in shelter) part.localPosition-=new Vector3(11,0,33);
        shelter.localPosition=new Vector3(29,0,76);
        shelter.localScale=new Vector3(12f/9,5f/4.82f,9f/7);
        // Match house and yard ground level: no step at the shelter slab.
        var slab=shelter.Find("Shelter Slab");
        var slabPosition=slab.localPosition; slabPosition.y=-.07f; slab.localPosition=slabPosition;
        farm.Find("Integration Anchors/Shelter Entrance").localPosition=new Vector3(26,0,71.5f);

        // Each existing 7x9m garden patch gets three reachable 1.2x8m growing strips.
        var plots=farm.Find("Planting Area");
        foreach(var patch in plots.Cast<Transform>().Where(t=>t.name.StartsWith("Planting Bed ")).ToArray())
        {
            ClearChildren(patch); patch.localScale=Vector3.one;
            for(int i=0;i<3;i++)
            {
                float x=-2.1f+i*2.1f;
                var strip=Group($"Growing Strip {i+1} - 1.2x8m",patch);
                strip.localPosition=new Vector3(x,0,0);
                Box("Soil",new Vector3(0,.04f,0),new Vector3(1.2f,.08f,8),dirt,strip);
                foreach(float side in new[]{-.64f,.64f})
                    Box("Long Border",new Vector3(side,.05f,0),new Vector3(.08f,.1f,8.16f),wood,strip);
                foreach(float end in new[]{-4.04f,4.04f})
                    Box("End Border",new Vector3(0,.05f,end),new Vector3(1.2f,.1f,.08f),wood,strip);
                Anchor("Future Planting Anchor",new Vector3(0,.08f,0),strip);
            }
            // Walkway to the existing garden access lane, outside the planting surfaces.
            if(patch.localPosition.x<-25) // One shared spur per row avoids overlapping path surfaces.
            {
                float start=patch.localPosition.x+3.5f;
                Box("Garden Access Spur - "+patch.name,new Vector3((start-11)*.5f,-.009f,patch.localPosition.z-5.5f),
                    new Vector3(-11-start,.02f,1.5f),stone,ground,false);
            }
        }
        Physics.SyncTransforms();
        Validate(); ValidateMountainSightlines(); ValidateHouseReservation();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets(); RenderPreview(); RenderHouseReservationPreview();
        Debug.Log("HOUSE_RESERVATION_OK: 16x16m clearance, 12x12m removable flat plot, 10x8m house anchor, metre-scale outdoors.");
    }

    public static void ValidateHouseReservation()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        Physics.SyncTransforms();
        // The whole clearance must be free above ground for the future 5m-high house.
        var blocked=Physics.OverlapBox(new Vector3(0,3,80),new Vector3(8,2.99f,8))
            .Where(c=>c.gameObject.scene==scene && c.bounds.max.y>.01f).ToArray();
        if(blocked.Length!=0) throw new Exception("Reserved house clearance is obstructed: "+string.Join(", ",blocked.Select(c=>c.name)));
        var patch=farm.Find("Yunfan House Reservation/Removable House Ground Patch - 12x12m").GetComponent<Collider>();
        if(Vector3.Distance(patch.bounds.size,new Vector3(12,.24f,12))>.001f || Mathf.Abs(patch.bounds.max.y)>.001f)
            throw new Exception("House ground patch dimensions or level are wrong.");
        foreach(float x in new[]{-5.9f,0f,5.9f}) foreach(float z in new[]{74.1f,80f,85.9f})
        {
            var hits=Physics.RaycastAll(new Vector3(x,2,z),Vector3.down,10).Where(h=>h.collider.gameObject.scene==scene).ToArray();
            if(hits.Length!=1 || hits[0].collider!=patch || Mathf.Abs(hits[0].point.y)>.001f)
                throw new Exception("House plot has a duplicate floor or obstruction.");
        }
        foreach(var cap in farm.GetComponentsInChildren<Transform>().Where(t=>t.name=="Post Cap"))
            if(Mathf.Abs(cap.GetComponent<Renderer>().bounds.max.y-1.2f)>.001f) throw new Exception("Fence scale mismatch.");
        int stripCount=farm.Find("Compact Activity Areas")!=null?6:18;
        if(farm.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("Growing Strip "))!=stripCount)
            throw new Exception("Unexpected planting strip count.");
        Debug.Log($"HOUSE_SCALE_VALIDATION_OK: unobstructed 16x16m reservation, level single floor, 1.2m fences, {stripCount} planting strips.");
    }

    static void RenderHouseReservationPreview()
    {
        // Temporary wire frame communicates the 10x8x5m house envelope without adding a house to the scene.
        var scene=SceneManager.GetSceneByPath(ScenePath); SceneManager.SetActiveScene(scene);
        var guides=Group("Temporary House Envelope");
        foreach(float x in new[]{-5f,5f}) foreach(float z in new[]{76f,84f})
            Box("Envelope Corner",new Vector3(x,2.5f,z),new Vector3(.06f,5,.06f),cream,guides,false);
        foreach(float y in new[]{.05f,5f})
        {
            foreach(float z in new[]{76f,84f}) Box("Envelope Edge",new Vector3(0,y,z),new Vector3(10,.06f,.06f),cream,guides,false);
            foreach(float x in new[]{-5f,5f}) Box("Envelope Edge",new Vector3(x,y,80),new Vector3(.06f,.06f,8),cream,guides,false);
        }
        var cam=new GameObject("Temporary Plot Camera").AddComponent<Camera>();
        var sun=new GameObject("Temporary Plot Sun").AddComponent<Light>();
        sun.type=LightType.Directional; sun.intensity=2; sun.transform.rotation=Quaternion.Euler(45,-30,0);
        bool compact=scene.GetRootGameObjects().Any(g=>g.transform.Find("Compact Activity Areas")!=null);
        cam.transform.position=compact?new Vector3(35,42,27):new Vector3(24,24,50);
        cam.transform.LookAt(compact?new Vector3(0,0,71):new Vector3(0,0,80));
        cam.fieldOfView=55; cam.farClipPlane=600; cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.66f,.77f,.8f);
        var rt=new RenderTexture(1600,1200,24); var previous=RenderTexture.active;
        cam.targetTexture=rt; cam.Render(); cam.Render(); RenderTexture.active=rt;
        var tex=new Texture2D(1600,1200,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,1600,1200),0,0); tex.Apply();
        File.WriteAllBytes("Logs/HousePlotPreview.png",tex.EncodeToPNG());
        cam.targetTexture=null; RenderTexture.active=previous; rt.Release();
        UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(cam.gameObject); UnityEngine.Object.DestroyImmediate(sun.gameObject);
        UnityEngine.Object.DestroyImmediate(guides.gameObject);
    }
}
