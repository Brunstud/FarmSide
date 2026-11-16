using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

public static class MinecartPlayValidation
{
    const string Key="FarmSide.Minecart.Test";
    static int step;static double next,deadline,rideStart;static FarmMinecartRide cart;static XROrigin rig;static FarmSimulatorCollision guard;
    static XRDirectInteractor hand;static XRSimulatedHMD hmd;static XRInteractionSimulator simulator;static float simulatorSpeed;static Quaternion viewRotation;
    static LocomotionProvider[] providers;static bool[] states;static FarmGateLock side;static OutsideWoodenLatch latch;
    [InitializeOnLoadMethod]static void Register(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    public static void Run(){EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Single);SessionState.SetBool(Key,true);SessionState.SetBool(Key+"Fail",false);EditorApplication.EnterPlaymode();}
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){step=0;next=Time.timeAsDouble+2;deadline=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetBool(Key+"Fail",false)?1:0);}
    }
    static void Require(bool value,string message){if(!value)throw new Exception(message);}
    static void Pose(Vector3 world)
    {
        var local=rig.Camera.transform.parent.InverseTransformPoint(world);var state=new XRSimulatedHMDState();state.Reset();state.isTracked=true;state.trackingState=3;
        state.devicePosition=state.centerEyePosition=state.leftEyePosition=state.rightEyePosition=local;InputSystem.QueueStateEvent(hmd,state);
    }
    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Minecart test timed out.");
            if(Time.timeAsDouble<next)return;next=Time.timeAsDouble+.4;
            switch(step)
            {
                case 0:
                    cart=UnityEngine.Object.FindFirstObjectByType<FarmMinecartRide>();guard=UnityEngine.Object.FindFirstObjectByType<FarmSimulatorCollision>();rig=guard.Rig;
                    simulator=UnityEngine.Object.FindFirstObjectByType<XRInteractionSimulator>();Require(simulator!=null,"Simulator required");simulator.enabled=false;simulatorSpeed=simulator.bodyTranslateMultiplier;
                    hmd=InputSystem.devices.OfType<XRSimulatedHMD>().First();providers=rig.GetComponentsInChildren<LocomotionProvider>(true);states=providers.Select(p=>p.enabled).ToArray();
                    side=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None).Single(g=>g.Rule==FarmGateLock.GateRule.OutsideLatch);latch=side.GetComponentInChildren<OutsideWoodenLatch>();
                    var handObject=new GameObject("Temporary Minecart Test Hand");handObject.transform.SetParent(rig.transform);var collider=handObject.AddComponent<SphereCollider>();collider.radius=.1f;collider.isTrigger=true;
                    hand=handObject.AddComponent<XRDirectInteractor>();hand.interactionManager=UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>();
                    Require(!cart.IsSelectableBy((IXRSelectInteractor)hand),"Must not board remotely from farm");
                    rig.MoveCameraToWorldLocation(new Vector3(15,1.7f,18));guard.ResetCollisionPose();break;
                case 1:
                    hand.transform.position=new Vector3(16.3f,.9f,18);Require(cart.IsSelectableBy((IXRSelectInteractor)hand),"Nearby player must be able to board");viewRotation=rig.Camera.transform.rotation;
                    hand.StartManualInteraction((IXRSelectInteractable)cart);rideStart=Time.timeAsDouble;break;
                case 2:
                    Require(cart.IsRiding,"Selecting cart must begin ride");Require(guard.enabled,"World collision guard must remain enabled during ride");
                    Require(providers.All(p=>!p.enabled)&&Mathf.Approximately(simulator.bodyTranslateMultiplier,0),"Walking should pause during ride");break;
                case 3:
                    Require(Quaternion.Angle(viewRotation,rig.Camera.transform.rotation)<.1f,"Cart must not rotate the player's view");
                    if(!cart.HasArrived)
                    {
                        var offset=rig.Camera.transform.position-cart.transform.position;offset.y=0;Require(offset.magnitude<.35f,$"Player must stay with cart: cart={cart.transform.position}, eye={rig.Camera.transform.position}, delta={offset}, time={Time.timeAsDouble-rideStart:F2}, activeCartColliders={cart.GetComponentsInChildren<Collider>().Count(c=>c.enabled)}");
                        return;
                    }
                    Require(!cart.IsRiding&&Time.timeAsDouble-rideStart<35,"Ride must finish promptly");
                    var eye=rig.Camera.transform.position;Require(Mathf.Abs(eye.x-30.5f)<.25f&&Mathf.Abs(eye.z-72)<.25f,"Player must dismount outside side door");
                    Require(!side.IsOpen&&!cart.IsSelectableBy((IXRSelectInteractor)hand),"Ride must not unlock side door or offer reverse journey");
                    for(int i=0;i<providers.Length;i++)Require(providers[i].enabled==states[i],"Locomotion state was not restored");
                    Require(Mathf.Approximately(simulator.bodyTranslateMultiplier,simulatorSpeed),"Original simulator speed must return");
                    Require(cart.GetComponentsInChildren<Collider>().All(c=>c.enabled),"Parked cart must regain collision");
                    Debug.Log($"MINECART_RIDE_DURATION: {Time.timeAsDouble-rideStart:F1}s over {cart.RouteLength:F1}m.");
                    Pose(new Vector3(29.2f,eye.y,72));break;
                case 4:
                    Require(rig.Camera.transform.position.x<29.5f,"Walking input must work after dismount");Require(!side.IsOpen,"Side remains latched on approach");
                    hand.transform.position=latch.SlidingBar.position+side.transform.right*.1f-side.transform.forward*.22f;
                    Require(latch.IsSelectableBy((IXRSelectInteractor)hand),"Outside latch must remain accessible after ride");hand.StartManualInteraction((IXRSelectInteractable)latch);hand.transform.position-=side.transform.right*.65f;next=Time.timeAsDouble+1.5;break;
                case 5:Require(side.Motion.IsFullyOpen,"Latch must open door after cart ride");Pose(new Vector3(25,rig.Camera.transform.position.y,72));next=Time.timeAsDouble+2;break;
                case 6:
                    Require(rig.Camera.transform.position.x<26&&!side.IsOpen,"Player must enter farm and side door must relatch");
                    Debug.Log("MINECART_PLAYMODE_OK: XRI boarding, full tracked-player ride with collision, no forced view rotation, original controls restored, outside dismount, latch entry and relock.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();return;
            }
            step++;
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key+"Fail",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    }
}
