using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using Unity.XR.CoreUtils;

public static class LatchPointerPlayValidation
{
    const string Key="FarmSide.LatchPointer.Test";
    static int step;static double next,deadline;static XROrigin rig;static FarmSimulatorCollision guard;static FarmGateLock gate;static OutsideWoodenLatch latch;
    static float dragDistance; static NearFarInteractor hand;static Transform controllerTransform;static XRSimulatedController device;static XRSimulatedHMD hmd;static Vector3 handPosition,aimPoint;
    [InitializeOnLoadMethod]static void Register(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    public static void Run()=>StartTest(false);
    public static void RunMain()=>StartTest(true);
    static void StartTest(bool mainRig)
    {
        SessionState.SetBool(Key+"Main",mainRig);
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity",OpenSceneMode.Single);
        EditorSceneManager.OpenScene("Assets/Yunfan/Scenes/Yunfan_Indoor.unity",OpenSceneMode.Additive);
        EditorSceneManager.OpenScene("Assets/Shicheng/Scenes/Shicheng_NPC.unity",OpenSceneMode.Additive);
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Additive);
        SessionState.SetBool(Key,true);SessionState.SetBool(Key+"Fail",false);EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){step=0;next=Time.timeAsDouble+2;deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetBool(Key+"Fail",false)?1:0);}
    }
    static void Require(bool c,string message){if(!c)throw new Exception(message);}
    static void Aim(float slide,bool grip)
    {
        var target=aimPoint-gate.transform.right*slide;var parent=controllerTransform.parent;
        var state=new XRSimulatedControllerState();state.Reset();state.isTracked=true;state.trackingState=3;
        state.devicePosition=parent.InverseTransformPoint(handPosition);state.deviceRotation=Quaternion.Inverse(parent.rotation)*Quaternion.LookRotation(target-handPosition);
        state.grip=grip?1:0;state=state.WithButton(ControllerButton.GripButton,grip);InputSystem.QueueStateEvent(device,state);
    }
    static void Head(Vector3 point)
    {
        var p=rig.Camera.transform.parent.InverseTransformPoint(point);var state=new XRSimulatedHMDState();state.Reset();state.isTracked=true;state.trackingState=3;
        state.devicePosition=state.centerEyePosition=state.leftEyePosition=state.rightEyePosition=p;InputSystem.QueueStateEvent(hmd,state);
    }
    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Pointer test timed out.");
            if(Time.timeAsDouble<next)return;next=Time.timeAsDouble+.45;
            switch(step++)
            {
                case 0:
                    guard=UnityEngine.Object.FindFirstObjectByType<FarmSimulatorCollision>();
                    rig=SessionState.GetBool(Key+"Main",false)
                        ?UnityEngine.Object.FindObjectsByType<XROrigin>(FindObjectsSortMode.None).Single(r=>r.gameObject.scene.name=="Main"):guard.Rig;
                    foreach(var listener in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))listener.enabled=false;
                    Debug.Log("LATCH_TEST_RIG: "+rig.gameObject.scene.name);
                    foreach(var simulator in UnityEngine.Object.FindObjectsByType<XRInteractionSimulator>(FindObjectsSortMode.None))simulator.enabled=false;
                    foreach(var classic in UnityEngine.Object.FindObjectsByType<XRDeviceSimulator>(FindObjectsSortMode.None))classic.enabled=false;
                    foreach(var provider in rig.GetComponentsInChildren<LocomotionProvider>())provider.enabled=false;
                    gate=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None).Single(g=>g.Rule==FarmGateLock.GateRule.OutsideLatch);latch=gate.GetComponentInChildren<OutsideWoodenLatch>();
                    hand=rig.GetComponentsInChildren<NearFarInteractor>(true).Single(h=>OutdoorCollisionAudit.PathOf(h.transform).Contains("Right Controller"));
                    controllerTransform=rig.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Right Controller");
                    device=InputSystem.devices.OfType<XRSimulatedController>().Single(d=>d.usages.Contains(CommonUsages.RightHand));hmd=InputSystem.devices.OfType<XRSimulatedHMD>().First();
                    rig.MoveCameraToWorldLocation(gate.transform.TransformPoint(new Vector3(1.4f,1.7f,-1.9f)));guard.ResetCollisionPose();
                    handPosition=gate.transform.TransformPoint(new Vector3(1.95f,1.15f,-1.9f));aimPoint=gate.transform.TransformPoint(new Vector3(1.4f,1.15f,-.49f));Aim(0,false);break;
                case 1:
                    var targets=new List<IXRInteractable>();hand.GetValidTargets(targets);
                    Require(latch.colliders.Any(c=>c.name=="Timber Bolt"),"Whole wooden bar must be registered, not only grip");
                    Require(targets.Contains(latch),$"Actual near-far ray must target the wood: hand={hand.transform.position}, targets={string.Join(",",targets.Select(t=>t.transform.name))}");
                    Aim(0,true);break;
                case 2:Require(latch.isSelected,"Actual simulated Grip button must select latch");Aim(.25f,true);break;
                case 3:
                    Require(Vector3.Distance(controllerTransform.position,handPosition)<.02f,"Controller translation must stay fixed during pointer test");
                    Require(latch.Offset>.15f&&latch.Offset<.4f&&!gate.IsOpen,$"Pointer rotation must partially slide bar: offset={latch.Offset}");Aim(.25f,false);next=Time.timeAsDouble+.8;break;
                case 4:Require(latch.Offset<.01f,"Partial pointer drag release must reset");Aim(0,false);break;
                case 5:Aim(0,true);break;
                case 6:Require(latch.isSelected,"Second grip must select again");dragDistance=0;next=Time.timeAsDouble+.05;break;
                case 7:
                    // Small pointer movements reproduce cancellation that an instant full slide misses.
                    if(!gate.IsOpen&&dragDistance<.75f)
                    {
                        Require(latch.isSelected,$"Gradual drag cancelled: slide={dragDistance}, offset={latch.Offset}, distance={Vector3.Distance(hand.transform.position,latch.SlidingBar.position)}");
                        dragDistance+=.04f;Aim(dragDistance,true);step--;next=Time.timeAsDouble+.05;break;
                    }
                    Require(gate.IsOpen,$"Full pointer drag must unlatch door: selected={latch.isSelected}, offset={latch.Offset}, eye={gate.transform.InverseTransformPoint(rig.Camera.transform.position)}");
                    Require(latch.Offset>=.4874f&&latch.Offset<.55f,$"Latch should open at 75% travel, before the end stop: {latch.Offset}");
                    Debug.Log($"LATCH_RELEASE_OFFSET: {latch.Offset:F3}m of 0.65m travel.");
                    Aim(.75f,false);next=Time.timeAsDouble+1.5;break;
                case 8:Require(gate.Motion.IsFullyOpen,"Door must animate open");Head(gate.transform.TransformPoint(new Vector3(0,1.7f,3)));next=Time.timeAsDouble+2;break;
                case 9:
                    Require(gate.IsOpen && gate.Motion.IsFullyOpen,"Side gate must stay open three metres inside");
                    rig.MoveCameraToWorldLocation(gate.transform.TransformPoint(new Vector3(0,1.7f,9)));
                    guard.ResetCollisionPose();next=Time.timeAsDouble+2;break;
                case 10:
                    Require(!gate.IsOpen&&latch.Offset<.01f,"Side door must close and relatch after entry");
                    Require(!latch.IsSelectableBy((IXRSelectInteractor)hand),"Farm-side camera must still be rejected even with controller outside");
                    Debug.Log("LATCH_POINTER_PLAYMODE_OK: saved NearFarInteractor, actual simulated Grip input, full-bar ray target, rotation-only partial/gradual full drag near reach limit, release reset, animated opening, return relatch and farm-side rejection.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();break;
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key+"Fail",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    }
}
