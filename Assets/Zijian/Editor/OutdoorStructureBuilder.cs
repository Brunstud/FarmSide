using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only authoring: the saved scene contains ordinary editable objects, not a runtime generator.
public static partial class OutdoorStructureBuilder
{
    const string Root = "Assets/Zijian";
    const string ScenePath = Root + "/Scenes/Zijian_Outdoor.unity";
    static Material grass, dirt, wood, cream, roof, stone, water, straw;

    [MenuItem("FarmSide/Outdoor/Create Initial Structure")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        if (scene.GetRootGameObjects().Length != 0)
            throw new InvalidOperationException("Outdoor scene is not empty. Existing work is preserved; edit its objects directly.");
        SceneManager.SetActiveScene(scene);
        Directory.CreateDirectory(Root + "/Materials");
        Directory.CreateDirectory(Root + "/Prefabs");
        AssetDatabase.Refresh();
        grass = Mat("Meadow", new Color(.35f,.47f,.20f));
        dirt = Mat("Cultivated Soil", new Color(.20f,.115f,.065f));
        wood = Mat("Warm Cedar", new Color(.38f,.22f,.115f));
        cream = Mat("Painted Ivory", new Color(.83f,.78f,.60f));
        roof = Mat("Barn Sage", new Color(.17f,.29f,.23f));
        stone = Mat("Path Gravel", new Color(.62f,.56f,.41f));
        water = Mat("Trough Water", new Color(.18f,.43f,.48f));
        straw = Mat("Dry Hay", new Color(.68f,.50f,.19f));
        var farm = Group("Outdoor Structure");
        var ground = Group("Ground and Paths", farm);
        Box("Meadow Ground", new Vector3(0,-.12f,24), new Vector3(40,.24f,34), grass, ground);
        Box("Entrance Connection", new Vector3(0,-.1f,4), new Vector3(4,.2f,8), stone, ground);
        Box("Main Farm Path", new Vector3(0,.012f,23), new Vector3(3,.025f,32), stone, ground, false);
        Box("Cross Path", new Vector3(0,.016f,22), new Vector3(32,.025f,2), stone, ground, false);
        var boundary = Group("Perimeter Fence - Entry Gap South", farm);
        Fence(new Vector3(-19,0,8),new Vector3(-2,0,8),boundary);
        Fence(new Vector3(2,0,8),new Vector3(19,0,8),boundary);
        Fence(new Vector3(-19,0,8),new Vector3(-19,0,40),boundary);
        Fence(new Vector3(19,0,8),new Vector3(19,0,40),boundary);
        Fence(new Vector3(-19,0,40),new Vector3(19,0,40),boundary);
        var plots = Group("Planting Area", farm);
        for (int row=0;row<3;row++) for(int col=0;col<2;col++)
        {
            float x=-14+col*6, z=14+row*8;
            var bed=Group($"Planting Bed {row*2+col+1:00}",plots);
            Box("Soil",new Vector3(x,.12f,z),new Vector3(4,.24f,5),dirt,bed);
            Box("Border West",new Vector3(x-2,.17f,z),new Vector3(.14f,.34f,5.2f),wood,bed);
            Box("Border East",new Vector3(x+2,.17f,z),new Vector3(.14f,.34f,5.2f),wood,bed);
            Box("Border North",new Vector3(x,.17f,z+2.55f),new Vector3(4,.34f,.14f),wood,bed);
            Box("Border South",new Vector3(x,.17f,z-2.55f),new Vector3(4,.34f,.14f),wood,bed);
            for(int furrow=0;furrow<4;furrow++)
                Box("Soil Ridge",new Vector3(x-1.5f+furrow,.26f,z),new Vector3(.22f,.08f,4.6f),dirt,bed,false);
            var anchor=Group("Future Planting Anchor",bed); anchor.localPosition=new Vector3(x,.3f,z);
        }
        Sign("Planting Sign","GARDEN",new Vector3(-8,0,10),plots);
        var yard=Group("Animal Area",farm);
        Box("Paddock Ground",new Vector3(10,.025f,25),new Vector3(15,.05f,24),grass,yard,false);
        Fence(new Vector3(3,0,13),new Vector3(18,0,13),yard);
        Fence(new Vector3(18,0,13),new Vector3(18,0,37),yard);
        Fence(new Vector3(18,0,37),new Vector3(3,0,37),yard);
        Fence(new Vector3(3,0,13),new Vector3(3,0,20.5f),yard);
        Fence(new Vector3(3,0,23.5f),new Vector3(3,0,37),yard);
        // A fixed open gate provides access during this structure-only pass.
        Box("Open Paddock Gate",new Vector3(4.2f,.7f,23.4f),new Vector3(2.4f,1.1f,.12f),cream,yard);
        Sign("Animal Sign","PASTURE",new Vector3(5,0,12),yard);
        Shelter(yard);
        Trough("Water Trough",new Vector3(16,0,26),water,yard);
        Trough("Feed Trough",new Vector3(7,0,28),straw,yard);
        for(int i=0;i<3;i++) Box("Hay Bale",new Vector3(6+i*1.1f,.45f,34),new Vector3(.9f,.9f,1.4f),straw,yard);
        Animal("Cow",1.5f,new Vector3(11,0,24),-35,yard);
        Animal("Sheep",.85f,new Vector3(7,0,18),70,yard);
        Animal("Sheep",.8f,new Vector3(13,0,19),-50,yard);
        var anchors=Group("Integration Anchors",farm);
        Anchor("Farm Entrance",new Vector3(0,0,8),anchors);
        Anchor("Fields",new Vector3(-4,0,22),anchors);
        Anchor("Animal Yard Entrance",new Vector3(3,0,22),anchors);
        Anchor("Shelter Entrance",new Vector3(11,0,29),anchors);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Validate();
        RenderPreview();
        Debug.Log("OUTDOOR_BUILD_OK: scene saved, 6 beds, perimeter, prebuilt shelter, 1 cow and 2 sheep.");
    }

    static Transform Group(string name, Transform parent=null)
    { var t=new GameObject(name).transform; t.SetParent(parent,false); return t; }
    static void Anchor(string name, Vector3 p, Transform parent) { Group(name,parent).localPosition=p; }
    static Material Mat(string name, Color color)
    {
        string path=Root+"/Materials/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null) { m=new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m,path); }
        m.SetColor("_BaseColor",color); m.SetFloat("_Smoothness",.15f); return m;
    }
    static GameObject Box(string name,Vector3 pos,Vector3 size,Material mat,Transform parent,bool collision=true)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=name; g.transform.SetParent(parent,false);
        g.transform.localPosition=pos; g.transform.localScale=size; g.GetComponent<Renderer>().sharedMaterial=mat;
        if(!collision) UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }
    static void Fence(Vector3 a,Vector3 b,Transform parent)
    {
        var segment=Group("Fence Run",parent); float length=Vector3.Distance(a,b);
        int count=Mathf.CeilToInt(length/2.5f); var direction=(b-a).normalized;
        for(int i=0;i<=count;i++)
        {
            var p=Vector3.Lerp(a,b,(float)i/count);
            Box("Post",p+Vector3.up*.7f,new Vector3(.16f,1.4f,.16f),wood,segment);
            Box("Post Cap",p+Vector3.up*1.42f,new Vector3(.21f,.08f,.21f),cream,segment,false);
        }
        for(int i=0;i<count;i++) for(int rail=0;rail<2;rail++)
        {
            var p=Vector3.Lerp(a,b,(i+.5f)/count)+Vector3.up*(.45f+rail*.55f);
            var g=Box("Rail",p,new Vector3(.1f,.15f,length/count),cream,segment);
            g.transform.rotation=Quaternion.LookRotation(direction);
        }
    }
    static void Shelter(Transform yard)
    {
        var barn=Group("Prebuilt Animal Shelter",yard);
        Box("Shelter Slab",new Vector3(11,.07f,33),new Vector3(9,.14f,7),stone,barn);
        Box("Back Wall",new Vector3(11,1.6f,36.4f),new Vector3(9,3.2f,.2f),wood,barn);
        Box("West Wall",new Vector3(6.6f,1.6f,33),new Vector3(.2f,3.2f,6.8f),wood,barn);
        Box("East Wall",new Vector3(15.4f,1.6f,33),new Vector3(.2f,3.2f,6.8f),wood,barn);
        foreach(float x in new[]{6.6f,11f,15.4f})
            Box("Front Support",new Vector3(x,1.65f,29.6f),new Vector3(.22f,3.3f,.22f),cream,barn);
        Box("Front Header",new Vector3(11,3.2f,29.6f),new Vector3(9,.25f,.3f),cream,barn);
        for(int side=-1;side<=1;side+=2)
        {
            var g=Box("Pitched Roof",new Vector3(11+side*2.35f,3.95f,33),new Vector3(5,.18f,7.7f),roof,barn);
            g.transform.localRotation=Quaternion.Euler(0,0,-side*18);
        }
        Box("Roof Ridge",new Vector3(11,4.73f,33),new Vector3(.18f,.18f,7.8f),cream,barn);
    }
    static void Trough(string name,Vector3 p,Material fill,Transform parent)
    {
        var t=Group(name,parent); t.localPosition=p;
        Box("Base",new Vector3(0,.15f,0),new Vector3(.85f,.3f,2.2f),wood,t);
        Box("Contents",new Vector3(0,.38f,0),new Vector3(.65f,.08f,2),fill,t,false);
        foreach(float x in new[]{-.42f,.42f}) Box("Side",new Vector3(x,.32f,0),new Vector3(.1f,.5f,2.2f),cream,t);
        foreach(float z in new[]{-1.05f,1.05f}) Box("End",new Vector3(0,.32f,z),new Vector3(.85f,.5f,.1f),cream,t);
    }
    static void Sign(string name,string text,Vector3 p,Transform parent)
    {
        var t=Group(name,parent); t.localPosition=p;
        Box("Post",new Vector3(0,.65f,0),new Vector3(.12f,1.3f,.12f),wood,t);
        Box("Board",new Vector3(0,1.3f,0),new Vector3(1.8f,.55f,.12f),roof,t);
        var label=Group("Label",t); label.localPosition=new Vector3(0,1.3f,-.07f);
        var tm=label.gameObject.AddComponent<TextMesh>(); tm.text=text; tm.anchor=TextAnchor.MiddleCenter;
        tm.alignment=TextAlignment.Center; tm.fontSize=48; tm.characterSize=.08f; tm.color=new Color(.95f,.88f,.67f);
    }
    static void Animal(string species,float height,Vector3 p,float yaw,Transform parent)
    {
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/ThirdParty/QuaterniusFarmAnimals/"+species+".fbx");
        if(model==null) throw new InvalidOperationException("Missing dedicated model: "+species);
        var wrapper=Group(species,parent);
        var g=(GameObject)PrefabUtility.InstantiatePrefab(model); g.transform.SetParent(wrapper,false);
        var renderers=g.GetComponentsInChildren<Renderer>();
        var bounds=renderers[0].bounds; foreach(var r in renderers) bounds.Encapsulate(r.bounds);
        float scale=height/bounds.size.y; g.transform.localScale*=scale;
        g.transform.localPosition=new Vector3(-bounds.center.x*scale,-bounds.min.y*scale,-bounds.center.z*scale);
        foreach(var r in renderers)
        {
            r.sharedMaterials=r.sharedMaterials.Select(m=>Mat("Animal "+m.name,
                m.name.ToLower().Contains("black")?new Color(.035f,.03f,.025f):
                m.name.ToLower().Contains("pink")?new Color(.75f,.39f,.40f):new Color(.90f,.86f,.74f))).ToArray();
        }
        foreach(var a in g.GetComponentsInChildren<Animator>()) a.enabled=false;
        foreach(var a in g.GetComponentsInChildren<Animation>()) a.enabled=false;
        var collider=wrapper.gameObject.AddComponent<BoxCollider>(); collider.center=new Vector3(0,height*.5f,0);
        collider.size=new Vector3(bounds.size.x*scale,height,bounds.size.z*scale);
        string prefab=Root+"/Prefabs/"+species+"_Outdoor.prefab";
        if(!File.Exists(prefab)) PrefabUtility.SaveAsPrefabAsset(wrapper.gameObject,prefab);
        wrapper.localPosition=p; wrapper.localRotation=Quaternion.Euler(0,yaw,0);
    }

    [MenuItem("FarmSide/Outdoor/Validate Structure")]
    public static void Validate()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);
        if(!scene.isLoaded) scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        var root=scene.GetRootGameObjects().Single(x=>x.name=="Outdoor Structure");
        if(root.GetComponentsInChildren<Camera>().Length>0 || root.GetComponentsInChildren<Light>().Length>0)
            throw new Exception("Outdoor must not duplicate Main cameras/lights.");
        foreach(var t in root.GetComponentsInChildren<Transform>())
            if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0) throw new Exception("Missing script: "+t.name);
        foreach(var r in root.GetComponentsInChildren<Renderer>())
            if(r.sharedMaterials.Any(m=>m==null || m.shader==null || m.shader.name.Contains("InternalError"))) throw new Exception("Invalid material: "+r.name);
        if(root.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("Planting Bed "))!=6) throw new Exception("Expected 6 beds.");
        if(root.GetComponentsInChildren<SkinnedMeshRenderer>().Length<3) throw new Exception("Missing animal meshes.");
        Debug.Log("OUTDOOR_VALIDATION_OK: beds, animal meshes, materials, no missing scripts or duplicate lights/cameras.");
    }

    public static void RenderPreview()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var scene=SceneManager.GetSceneByPath(ScenePath);
        if(!scene.isLoaded) scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        SceneManager.SetActiveScene(scene);
        var cam=new GameObject("Temporary Preview Camera").AddComponent<Camera>();
        var light=new GameObject("Temporary Preview Sun").AddComponent<Light>();
        light.type=LightType.Directional; light.intensity=2; light.transform.rotation=Quaternion.Euler(45,-30,0);
        bool expanded=scene.GetRootGameObjects().Any(g=>g.GetComponentsInChildren<Transform>().Any(t=>t.name=="Mountain Boundary"));
        bool trimmed=scene.GetRootGameObjects().Any(g=>g.transform.Find("Valley Access")!=null);
        cam.transform.position=trimmed?new Vector3(90,120,-20):expanded?new Vector3(125,180,-110):new Vector3(40,40,-20);
        cam.transform.LookAt(trimmed?new Vector3(5,0,66):expanded?new Vector3(0,0,48):new Vector3(0,0,24));
        cam.orthographic=true; cam.orthographicSize=trimmed?65:expanded?115:30; cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.66f,.77f,.80f); cam.farClipPlane=600;
        var rt=new RenderTexture(1600,1200,24); var previous=RenderTexture.active;
        cam.targetTexture=rt; cam.Render(); cam.Render(); RenderTexture.active=rt;
        var tex=new Texture2D(1600,1200,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,1600,1200),0,0); tex.Apply();
        Directory.CreateDirectory("Logs"); File.WriteAllBytes("Logs/OutdoorPreview.png",tex.EncodeToPNG());
        cam.orthographic=false; cam.fieldOfView=55;
        bool compact=scene.GetRootGameObjects().Any(g=>g.transform.Find("Compact Activity Areas")!=null);
        cam.transform.position=compact?new Vector3(23,7,56):expanded?new Vector3(45,9,42):new Vector3(23,7,13);
        cam.transform.LookAt(compact?new Vector3(14,1,65):expanded?new Vector3(28,1,65):new Vector3(10,1,27));
        cam.Render(); tex.ReadPixels(new Rect(0,0,1600,1200),0,0); tex.Apply();
        File.WriteAllBytes("Logs/AnimalAreaPreview.png",tex.EncodeToPNG());
        if(expanded)
        {
            cam.transform.position=new Vector3(0,1.7f,trimmed?51:18); cam.transform.LookAt(new Vector3(0,1.7f,90));
            cam.fieldOfView=85; cam.Render(); tex.ReadPixels(new Rect(0,0,1600,1200),0,0); tex.Apply();
            File.WriteAllBytes("Logs/PlayerHeightPreview.png",tex.EncodeToPNG());
        }
        RenderTexture.active=previous; cam.targetTexture=null; rt.Release();
        UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(cam.gameObject); UnityEngine.Object.DestroyImmediate(light.gameObject);
        // Preview objects are never saved to the outdoor scene.
    }
}
