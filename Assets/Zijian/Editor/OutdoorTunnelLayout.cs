using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class OutdoorStructureBuilder
{
    public static void CoverPassesAndScreenMaze()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run on a backed-up scene in batch mode.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        if(farm.Find("Mountain Tunnels")!=null)throw new InvalidOperationException("Tunnels already built.");
        var maze=farm.Find("Exterior Maze");
        if(maze==null)throw new InvalidOperationException("Build the maze first.");
        var walls=maze.GetComponentsInChildren<Transform>().Where(t=>t.name=="Maze Wall").ToArray();
        for(int i=0;i<walls.Length;i++)
        {
            float height=7+(i%3)*.35f;
            var p=walls[i].localPosition;p.y=height*.5f;walls[i].localPosition=p;
            var s=walls[i].localScale;s.y=height;walls[i].localScale=s;
        }
        var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Maze Stone.mat");
        var screens=Group("Screened Maze Approach",maze);
        Box("First Sightline Screen",new Vector3(-1,3.6f,14),new Vector3(3,7.2f,.5f),material,screens);
        Box("Second Sightline Screen",new Vector3(1,3.6f,6),new Vector3(3,7.2f,.5f),material,screens);
        var tunnels=Group("Mountain Tunnels",farm);
        // Close the shoulders where wide rock portals meet narrower exterior corridors.
        foreach(float side in new[]{-1f,1f})
        {
            Box("Front Portal Shoulder",new Vector3(side*3.7f,3.5f,28.8f),new Vector3(2.4f,7,.4f),material,tunnels);
            Box("Side Portal Shoulder",new Vector3(48.2f,3.5f,72+side*3.25f),new Vector3(.4f,7,2.5f),material,tunnels);
        }
        Anchor("Front Tunnel Inner Portal",new Vector3(0,0,49),tunnels);
        Anchor("Front Tunnel Outer Portal",new Vector3(0,0,29),tunnels);
        Anchor("Side Tunnel Inner Portal",new Vector3(28,0,72),tunnels);
        Anchor("Side Tunnel Outer Portal",new Vector3(48,0,72),tunnels);
        RebuildSmallMountains(farm,farm.Find("Valley Access"),true);
        Physics.SyncTransforms();Validate();ValidateHouseReservation();ValidateExteriorMaze();ValidateTunnelsAndScreens();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        RenderMazePreview();RenderTunnelViews();
        Debug.Log("COVERED_MAZE_OK: 7-7.7m walls, staggered approach screens, continuous mountain surfaces over 3.5m tunnels.");
    }

    public static void ValidateTunnelsAndScreens()
    {
        var scene=SceneManager.GetSceneByPath(ScenePath);
        var farm=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
        var mountain=farm.Find("Mountain Boundary").GetComponent<MeshCollider>();
        Physics.SyncTransforms();int checkedCeilings=0;
        foreach(float distance in new[]{30f,34f,38f,42f,46f,47f})
        {
            foreach(var p in new[]{new Vector3(0,1.7f,distance),new Vector3(distance,1.7f,72)})
            {
                if(!mountain.Raycast(new Ray(p,Vector3.up),out var hit,4) || Mathf.Abs(hit.point.y-3.5f)>.02f)
                    throw new Exception("Tunnel roof missing or wrong clearance at "+p);
                if(!mountain.Raycast(new Ray(p+Vector3.up*40,Vector3.down),out var surface,40) || surface.point.y<4.5f)
                    throw new Exception("Mountain surface missing above tunnel at "+p);
                checkedCeilings++;
            }
        }
        var first=farm.Find("Exterior Maze/Screened Maze Approach/First Sightline Screen").GetComponent<Collider>();
        var second=farm.Find("Exterior Maze/Screened Maze Approach/Second Sightline Screen").GetComponent<Collider>();
        if(!first.Raycast(new Ray(new Vector3(0,1.7f,30),Vector3.back),out _,35))throw new Exception("Maze visible straight from tunnel.");
        if(!second.Raycast(new Ray(new Vector3(1.4f,1.7f,HasShortMaze(farm)?24:11),Vector3.back),out _,10))throw new Exception("Second approach bend is not screened.");
        Debug.Log($"TUNNEL_SCREEN_VALIDATION_OK: {checkedCeilings} roof/surface probes; both player-height approach sightlines blocked.");
    }

    static void RenderTunnelViews()
    {
        ShaderUtil.allowAsyncCompilation=false;
        var cam=new GameObject("Temporary Tunnel Camera").AddComponent<Camera>();
        var sun=new GameObject("Temporary Tunnel Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(45,-30,0);
        cam.fieldOfView=75;cam.farClipPlane=400;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.66f,.77f,.8f);
        var rt=new RenderTexture(1600,1200,24);var previous=RenderTexture.active;cam.targetTexture=rt;
        var tex=new Texture2D(1600,1200,TextureFormat.RGB24,false);
        var positions=new[]{new Vector3(0,1.7f,52),new Vector3(0,1.7f,40),new Vector3(1.4f,1.7f,11),new Vector3(0,1.7f,-7)};
        var names=new[]{"TunnelEntrance.png","TunnelInterior.png","ScreenedApproach.png","MazePlayerView.png"};
        for(int i=0;i<positions.Length;i++)
        {
            cam.transform.position=positions[i];cam.transform.rotation=Quaternion.Euler(0,180,0);
            cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();
            File.WriteAllBytes("Logs/"+names[i],tex.EncodeToPNG());
        }
        cam.targetTexture=null;RenderTexture.active=previous;rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(cam.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
    }
}
