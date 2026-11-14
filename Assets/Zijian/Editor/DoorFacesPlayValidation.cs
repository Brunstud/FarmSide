using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.XR.CoreUtils;

public static class DoorFacesPlayValidation
{
    const string Key="FarmSide.DoorFaces.Validation";
    static FarmGateLock[] gates;static CharacterController controller;static FarmKeyRespawn key;static int step;static double next;
    [InitializeOnLoadMethod]static void Register(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    public static void Run(){EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Single);SessionState.SetBool(Key,true);SessionState.SetBool(Key+"Fail",false);EditorApplication.EnterPlaymode();}
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            // Disable real tracking only for the test session; never saved back to the scene.
            foreach(var rig in UnityEngine.Object.FindObjectsByType<XROrigin>(FindObjectsSortMode.None))rig.gameObject.SetActive(false);
            gates=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None);key=UnityEngine.Object.FindFirstObjectByType<FarmKeyRespawn>();
            var body=new GameObject("Temporary Door Collision Test");controller=body.AddComponent<CharacterController>();controller.height=1.8f;controller.radius=.25f;controller.center=new Vector3(0,.92f,0);
            step=0;next=EditorApplication.timeSinceStartup+.4;EditorApplication.update+=Tick;
        }
        if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetBool(Key+"Fail",false)?1:0);}
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.4;
        try
        {
            if(step<4)
            {
                var gate=gates[step/2];float side=step%2==0?1:-1;
                if(gate.IsOpen)throw new Exception("Gate must start closed.");
                controller.enabled=false;controller.transform.position=gate.transform.TransformPoint(new Vector3(0,0,side*1.2f));controller.enabled=true;Physics.SyncTransforms();
                controller.Move(-side*gate.transform.forward*2.4f);
                if(gate.transform.InverseTransformPoint(controller.transform.position).z*side<.1f)throw new Exception("CharacterController crossed a closed door: "+gate.name);
            }
            else if(step==4)
            {
                if(key==null || key.Home.position.z<=49)throw new Exception("Key home must be inside farm.");
                key.GetComponent<Rigidbody>().position=new Vector3(0,-10,0);Physics.SyncTransforms();
            }
            else
            {
                if(Vector3.Distance(key.transform.position,key.Home.position)>.3f)throw new Exception("Lost key failed to respawn inside farm.");
                Debug.Log("DOOR_FACES_PLAYMODE_OK: CharacterController blocked from both sides of both doors; lost key respawned inside farm.");
                EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();return;
            }
            step++;
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key+"Fail",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    }
}
