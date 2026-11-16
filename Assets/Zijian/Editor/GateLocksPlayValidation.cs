using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static class GateLocksPlayValidation
{
    const string Key="FarmSide.GateLocks.Validation";
    static FarmGateLock front,side;static GameObject head;static int step;static double next;
    [InitializeOnLoadMethod]
    static void Register(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    public static void Run()
    {EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Single);SessionState.SetBool(Key,true);SessionState.SetBool(Key+".Failed",false);EditorApplication.EnterPlaymode();}
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            var gates=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None);
            front=gates.Single(g=>g.Rule==FarmGateLock.GateRule.FrontKey);side=gates.Single(g=>g.Rule==FarmGateLock.GateRule.OutsideOnly);
            head=new GameObject("Temporary Gate Test Player");head.tag="Player";head.transform.position=new Vector3(0,1.7f,52);
            var sphere=head.AddComponent<SphereCollider>();sphere.radius=.15f;sphere.isTrigger=true;
            var rb=head.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            step=0;next=EditorApplication.timeSinceStartup+.5;EditorApplication.update+=Tick;
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetBool(Key+".Failed",false)?1:0);}
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.4;
        try
        {
            switch(step++)
            {
                case 0:
                    Require(!front.IsOpen && !side.IsOpen,"Both doors must start locked");
                    Require(front.RequiredKey.GetComponent<XRGrabInteractable>().isActiveAndEnabled,"Test key must be XR grabbable");
                    Require(!front.TryUseKey(head.GetComponent<Rigidbody>()),"Wrong object must not unlock front");
                    front.RequiredKey.isKinematic=true;front.RequiredKey.position=front.GetComponentsInChildren<GateKeySocket>().First().transform.position;Physics.SyncTransforms();break;
                case 1:Require(front.IsOpen,"Physical key touching socket must open front");Move(0,50);break;
                case 2:Move(0,52);break;
                case 3:Require(front.IsOpen,"Retreat inside must leave unlocked gate open");Move(0,50);break;
                case 4:Move(0,46);break;
                case 5:
                    Require(!front.IsOpen && front.HasExited,"Outward crossing must relock front");
                    Require(!front.TryUseKey(front.RequiredKey),"Front must not reopen after outward departure");
                    Require(!side.TryUseKey(front.RequiredKey),"Front key must not bypass side rule");Move(25,72);break;
                case 6:Move(27,72);break;
                case 7:Require(!side.IsOpen,"Side must not open from farm side");Move(25,72);break;
                case 8:Move(31,72);break;
                case 9:Move(29,72);break;
                case 10:Require(side.IsOpen,"Side must open on outside approach");Move(25,72);break;
                case 11:
                    Require(!side.IsOpen,"Side must close after player returns inside");
                    Require(side.Barrier.GetComponent<Collider>().Raycast(new Ray(new Vector3(25,1.5f,72),Vector3.right),out _,6),"Side closed panel must block movement");
                    Require(front.Barrier.GetComponent<Collider>().Raycast(new Ray(new Vector3(0,1.5f,46),Vector3.forward),out _,6),"Front closed panel must block return");
                    Debug.Log("GATE_LOCK_PLAYMODE_OK: key socket opens front; wrong key rejected; front relocks after exit; side rejects inside approach and opens only from outside, then recloses.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();break;
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key+".Failed",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    }
    static void Move(float x,float z){head.transform.position=new Vector3(x,1.7f,z);Physics.SyncTransforms();}
    static void Require(bool c,string message){if(!c)throw new Exception(message);}
}
