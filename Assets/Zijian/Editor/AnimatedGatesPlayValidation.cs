using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static class AnimatedGatesPlayValidation
{
    const string Key="FarmSide.AnimatedGates.Validation";
    static FarmGateLock front,side;static OutsideWoodenLatch latch;static GameObject head;static XRDirectInteractor hand;static int step;static double next;
    [InitializeOnLoadMethod]static void Register(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    public static void Run(){EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Single);SessionState.SetBool(Key,true);SessionState.SetBool(Key+"Fail",false);EditorApplication.EnterPlaymode();}
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            // This fixture teleports a synthetic head to exercise gate events; tracked-pose movement is tested separately.
            foreach(var guard in UnityEngine.Object.FindObjectsByType<FarmSimulatorCollision>(FindObjectsSortMode.None))guard.enabled=false;
            foreach(var rig in UnityEngine.Object.FindObjectsByType<XROrigin>(FindObjectsSortMode.None))rig.gameObject.SetActive(false);
            var gates=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None);front=gates.Single(g=>g.Rule==FarmGateLock.GateRule.FrontKey);side=gates.Single(g=>g.Rule==FarmGateLock.GateRule.OutsideLatch);
            latch=side.GetComponentInChildren<OutsideWoodenLatch>();
            var actor=new GameObject("Temporary Latch Test XR Origin");actor.SetActive(false);
            head=new GameObject("Temporary Player Head");head.transform.SetParent(actor.transform);head.tag="Player";head.transform.position=front.transform.root.TransformPoint(new Vector3(0,1.7f,53));
            var camera=head.AddComponent<Camera>();camera.enabled=false;
            var sphere=head.AddComponent<SphereCollider>();sphere.radius=.15f;sphere.isTrigger=true;var rb=head.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var origin=actor.AddComponent<XROrigin>();origin.Camera=camera;origin.enabled=false;
            var handObject=new GameObject("Temporary Latch Hand");handObject.transform.SetParent(actor.transform);var handCollider=handObject.AddComponent<SphereCollider>();handCollider.isTrigger=true;handCollider.radius=.1f;
            hand=handObject.AddComponent<XRDirectInteractor>();hand.interactionManager=UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>();
            if(hand.interactionManager==null)hand.interactionManager=new GameObject("Temporary Interaction Manager").AddComponent<XRInteractionManager>();
            actor.SetActive(true);step=0;next=Time.timeAsDouble+.5;EditorApplication.update+=Tick;
        }
        if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetBool(Key+"Fail",false)?1:0);}
    }
    static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
    static void MoveHead(float x,float z){head.transform.position=side.transform.root.TransformPoint(new Vector3(x,1.7f,z));Physics.SyncTransforms();}
    static bool PassageBlocked(FarmGateLock gate)=>Physics.RaycastAll(new Ray(gate.transform.TransformPoint(new Vector3(0,1.5f,-1)),gate.transform.forward),2,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(gate.transform));
    static void StartSlide(){hand.transform.position=latch.SlidingBar.position+side.transform.right*.1f-side.transform.forward*.22f;Physics.SyncTransforms();Require(latch.IsSelectableBy((IXRSelectInteractor)hand),"Outside hand must be able to select latch");hand.StartManualInteraction((IXRSelectInteractable)latch);}
    static void EndSlide(){if(hand.isPerformingManualInteraction)hand.EndManualInteraction();}
    static void Tick()
    {
        if(Time.timeAsDouble<next)return;next=Time.timeAsDouble+.4;
        try
        {
            switch(step++)
            {
                case 0:
                    Require(PassageBlocked(front)&&PassageBlocked(side),"Closed doors must block passage");
                    Require(!front.TryUseKey(head.GetComponent<Rigidbody>()),"Wrong key accepted");
                    front.RequiredKey.isKinematic=true;front.RequiredKey.position=front.GetComponentsInChildren<GateKeySocket>().First().transform.position;Physics.SyncTransforms();next=Time.timeAsDouble+.25;break;
                case 1:
                    Require(front.IsOpen&&front.Motion.IsMoving&&!front.Motion.IsFullyOpen,"Front must animate rather than snap open");
                    Require(front.Barrier.activeInHierarchy&&PassageBlocked(front),"Opening front must stay visible and blocked until clear");next=Time.timeAsDouble+1.3;break;
                case 2:Require(front.Motion.IsFullyOpen&&!PassageBlocked(front)&&front.Barrier.activeInHierarchy,"Front swing must reveal passage without disappearing");MoveHead(0,50);break;
                case 3:MoveHead(0,46);next=Time.timeAsDouble+.25;break;
                case 4:Require(front.HasExited&&front.IsOpen&&front.Motion.IsFullyOpen,"Front must remain open after exit");next=Time.timeAsDouble+1.3;break;
                case 5:
                    Require(!PassageBlocked(front)&&front.Motion.IsFullyOpen&&front.TryUseKey(front.RequiredKey),"Front must allow checkpoint retry");MoveHead(25,72);break;
                case 6:MoveHead(27,72);hand.transform.position=latch.SlidingBar.position+side.transform.right*.1f-side.transform.forward*.22f;break;
                case 7:
                    Require(!latch.IsSelectableBy((IXRSelectInteractor)hand)&&!side.TryReleaseLatch(head.transform.position),"Farm-side player must not reach through and unlatch");
                    Require(!side.TryUseKey(front.RequiredKey),"Side door must not accept a key");MoveHead(31,72);break;
                case 8:MoveHead(29,72);break;
                case 9:Require(!side.IsOpen&&PassageBlocked(side),"Outside approach alone must not open side");StartSlide();hand.transform.position-=side.transform.right*.25f;break;
                case 10:Require(!side.IsOpen&&latch.Offset>.1f,"Partial slide should move the bar but keep door shut");EndSlide();next=Time.timeAsDouble+.7;break;
                case 11:Require(latch.Offset<.01f,"Released partial slide must return to locked position");StartSlide();hand.transform.position-=side.transform.right*.65f;next=Time.timeAsDouble+.25;break;
                case 12:Require(side.IsOpen&&side.Motion.IsMoving&&side.Barrier.activeInHierarchy,"Full outside slide must start visible swing animation");EndSlide();next=Time.timeAsDouble+1.3;break;
                case 13:Require(side.Motion.IsFullyOpen&&!PassageBlocked(side),"Open side door must clear passage");MoveHead(38,72);next=Time.timeAsDouble+1.8;break;
                case 14:Require(!side.IsOpen&&PassageBlocked(side)&&latch.Offset<.01f,$"Retreat outside must close and relatch: open={side.IsOpen}, moving={side.Motion.IsMoving}, blocked={PassageBlocked(side)}, offset={latch.Offset}");MoveHead(29,72);break;
                case 15:StartSlide();hand.transform.position-=side.transform.right*.65f;next=Time.timeAsDouble+1.5;break;
                case 16:Require(side.Motion.IsFullyOpen,"Latch must operate again after retreat");EndSlide();MoveHead(18,72);next=Time.timeAsDouble+1.8;break;
                case 17:
                    Require(!side.IsOpen&&!side.Motion.IsMoving&&PassageBlocked(side)&&latch.Offset<.01f,"Returning into farm must close and relatch side");
                    Require(!latch.IsSelectableBy((IXRSelectInteractor)hand)&&side.RequiredKey==null,"Side must remain outside-only and keyless");
                    Require(front.Barrier.activeInHierarchy&&side.Barrier.activeInHierarchy,"Both door panels must remain visible");
                    Debug.Log("ANIMATED_GATES_PLAYMODE_OK: physical front key, visible opening/closing, passage collision, front checkpoint retry; real XRI latch selection/drag, inside rejection, no key/automatic opening, partial-slide reset, outside retreat and inside return relatching.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();break;
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key+"Fail",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    }
}
