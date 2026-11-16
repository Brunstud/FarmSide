using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class OutdoorStructureBuilder
{
    public static void CompactActivityAreas()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Compact Activity Areas")!=null) throw new InvalidOperationException("Already compacted.");
        if(farm.Find("Yunfan House Reservation")==null) throw new InvalidOperationException("Reserve the house first.");
        grass=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Meadow.mat");
        stone=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Path Gravel.mat");
        wood=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Warm Cedar.mat");
        dirt=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Cultivated Soil.mat");
        cream=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Painted Ivory.mat");
        var ground=farm.Find("Ground and Paths");
        foreach(var t in ground.Cast<Transform>().Where(t=>t.name.StartsWith("Garden Access Spur")).ToArray())
            UnityEngine.Object.DestroyImmediate(t.gameObject);
        Place(ground.Find("Cross Path"),new Vector3(0,-.009f,59),new Vector3(38,.02f,2));
        Place(ground.Find("Garden Access"),new Vector3(-14,-.009f,60),new Vector3(2,.02f,2));
        Place(ground.Find("Shelter Access"),new Vector3(14,-.009f,60),new Vector3(2,.02f,2));

        var plots=farm.Find("Planting Area");
        Box("Garden Footprint - 10x8m",new Vector3(-14,-.026f,65),new Vector3(10,.05f,8),grass,plots,false);
        for(int row=0;row<2;row++) for(int col=0;col<3;col++)
        {
            var bed=plots.Find($"Planting Bed {row*3+col+1:00}");
            ClearChildren(bed); bed.localPosition=new Vector3(-17+col*3,0,63+row*4); bed.localScale=Vector3.one;
            var strip=Group("Growing Strip - 1.2x2.5m",bed);
            Box("Soil",new Vector3(0,.04f,0),new Vector3(1.2f,.08f,2.5f),dirt,strip);
            foreach(float x in new[]{-.64f,.64f}) Box("Long Border",new Vector3(x,.05f,0),new Vector3(.08f,.1f,2.66f),wood,strip);
            foreach(float z in new[]{-1.29f,1.29f}) Box("End Border",new Vector3(0,.05f,z),new Vector3(1.2f,.1f,.08f),wood,strip);
            Anchor("Future Planting Anchor",new Vector3(0,.08f,0),strip);
        }
        plots.Find("Planting Sign").localPosition=new Vector3(-18,0,60.3f);
        var yard=farm.Find("Animal Area");
        foreach(var run in yard.Cast<Transform>().Where(t=>t.name=="Fence Run").ToArray()) UnityEngine.Object.DestroyImmediate(run.gameObject);
        Place(yard.Find("Paddock Ground"),new Vector3(14,-.026f,65),new Vector3(10,.05f,8));
        Fence(new Vector3(9,0,61),new Vector3(13,0,61),yard);
        Fence(new Vector3(15,0,61),new Vector3(19,0,61),yard);
        Fence(new Vector3(9,0,61),new Vector3(9,0,69),yard);
        Fence(new Vector3(19,0,61),new Vector3(19,0,69),yard);
        Fence(new Vector3(9,0,69),new Vector3(19,0,69),yard);
        foreach(var run in yard.Cast<Transform>().Where(t=>t.name=="Fence Run")) foreach(Transform part in run)
        {
            var p=part.localPosition; p.y*=1.2f/1.46f; part.localPosition=p;
            var s=part.localScale; s.y*=1.2f/1.46f; part.localScale=s;
        }
        Place(yard.Find("Open Paddock Gate"),new Vector3(15,.65f,61.85f),new Vector3(.12f,1.1f,1.7f));
        yard.Find("Animal Sign").localPosition=new Vector3(18,0,60.3f);
        var shelter=yard.Find("Prebuilt Animal Shelter");
        shelter.localPosition=new Vector3(14,0,66.8f); shelter.localScale=new Vector3(5f/9,3.2f/4.82f,3f/7);
        yard.Find("Water Trough").localPosition=new Vector3(17.7f,0,66.2f);
        yard.Find("Feed Trough").localPosition=new Vector3(10.7f,0,66.2f);
        int sheep=0,hay=0;
        foreach(Transform child in yard)
        {
            if(child.name=="Cow") child.localPosition=new Vector3(17.3f,0,63.5f);
            if(child.name=="Sheep") child.localPosition=(sheep++==0)?new Vector3(11,0,63):new Vector3(13,0,63.5f);
            if(child.name=="Hay Bale") child.localPosition=new Vector3(12.6f+(hay++)*1.1f,.45f,67.3f);
        }
        var anchors=farm.Find("Integration Anchors");
        anchors.Find("Fields").localPosition=new Vector3(-14,0,61);
        anchors.Find("Animal Yard Entrance").localPosition=new Vector3(14,0,61);
        anchors.Find("Shelter Entrance").localPosition=new Vector3(12.75f,0,65.3f);
        Group("Compact Activity Areas",farm);
        Physics.SyncTransforms(); Validate(); ValidateHouseReservation(); ValidateMountainSightlines();
        // Ensure every physical animal-yard object stays inside its 10x8 m plot (except the sign).
        foreach(var c in yard.GetComponentsInChildren<Collider>().Where(c=>!c.transform.IsChildOf(yard.Find("Animal Sign"))))
            if(c.bounds.min.x<8.85f || c.bounds.max.x>19.15f || c.bounds.min.z<60.85f || c.bounds.max.z>69.15f)
                throw new Exception("Animal yard object exceeds compact footprint: "+c.name);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        RenderPreview(); RenderHouseReservationPreview();
        Debug.Log("COMPACT_LAYOUT_OK: garden and animal yard each 10x8m; house reservation preserved; animal scale unchanged.");
    }
}
