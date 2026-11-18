using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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
    static Transform farm;static float maxRiderOffset;
    static XRDeviceSimulator classic;static float[] classicSpeeds;static Vector3 classicRotation;static bool heldWalkingInput;
    static Keyboard testKeyboard;static Mouse testMouse;
    static bool releaseWalkingInput,receivedWalkingInput;
    [InitializeOnLoadMethod]static void Register(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    public static void Run()=>StartTest(false);
    public static void RunTransformed()=>StartTest(true);
    static void StartTest(bool transformFarm)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity",OpenSceneMode.Single);
        EditorSceneManager.OpenScene("Assets/Yunfan/Scenes/Yunfan_Indoor.unity",OpenSceneMode.Additive);
        EditorSceneManager.OpenScene("Assets/Shicheng/Scenes/Shicheng_NPC.unity",OpenSceneMode.Additive);
        var scene=EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Additive);
        if(transformFarm)
        {
            var environment=scene.GetRootGameObjects().Single(g=>g.name=="Outdoor Structure").transform;
            environment.position+=new Vector3(12,0,-7);environment.rotation=Quaternion.Euler(0,30,0)*environment.rotation;
        }
        SessionState.SetBool(Key,true);SessionState.SetBool(Key+"Fail",false);EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){step=0;next=Time.timeAsDouble+2;deadline=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetBool(Key+"Fail",false)?1:0);}
    }
    static void Require(bool value,string message){if(!value)throw new Exception(message);}
    static Vector3 World(float x,float y,float z)=>farm.TransformPoint(new Vector3(x,y,z));
    static bool Supported(Vector3 eye)=>Physics.RaycastAll(eye,Vector3.down,3,~0,QueryTriggerInteraction.Ignore)
        .Any(h=>h.normal.y>.7f&&!h.collider.transform.IsChildOf(rig.transform)&&!h.collider.transform.IsChildOf(cart.transform));
    static float[] ClassicSpeeds()=>new[]{classic.keyboardXTranslateSpeed,classic.keyboardYTranslateSpeed,classic.keyboardZTranslateSpeed,classic.keyboardBodyTranslateMultiplier,classic.mouseXTranslateSensitivity,classic.mouseYTranslateSensitivity,classic.mouseScrollTranslateSensitivity};
    static Vector3 ClassicRotation()=>new Vector3(classic.mouseXRotateSensitivity,classic.mouseYRotateSensitivity,classic.mouseScrollRotateSensitivity);
    static void WalkingInput(bool pressed)
    {
        if(testKeyboard==null)testKeyboard=InputSystem.AddDevice<Keyboard>("Minecart Test Keyboard");
        if(testMouse==null)testMouse=InputSystem.AddDevice<Mouse>("Minecart Test Mouse");
        heldWalkingInput=pressed;releaseWalkingInput=!pressed;
    }
    static void FeedWalkingInput()
    {
        if(InputState.currentUpdateType!=InputUpdateType.Dynamic||(!heldWalkingInput&&!releaseWalkingInput))return;
        InputSystem.QueueStateEvent(testKeyboard,heldWalkingInput?new KeyboardState(UnityEngine.InputSystem.Key.W,UnityEngine.InputSystem.Key.A):new KeyboardState());
        InputSystem.QueueStateEvent(testMouse,new MouseState().WithButton(MouseButton.Right,heldWalkingInput));releaseWalkingInput=false;
    }
    static void ObserveWalkingInput()
    {
        if(InputState.currentUpdateType==InputUpdateType.Dynamic&&heldWalkingInput&&classic!=null)
            receivedWalkingInput|=classic.keyboardZTranslateAction.action.ReadValue<float>()>.5f&&classic.manipulateHeadAction.action.IsPressed();
    }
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
                    // Batch mode has no focused Game view; keep test input in the player loop.
                    InputSystem.settings=UnityEngine.Object.Instantiate(InputSystem.settings);
                    InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    receivedWalkingInput=false;releaseWalkingInput=false;
                    InputSystem.onBeforeUpdate+=FeedWalkingInput;InputSystem.onAfterUpdate+=ObserveWalkingInput;
                    cart=UnityEngine.Object.FindFirstObjectByType<FarmMinecartRide>();guard=UnityEngine.Object.FindFirstObjectByType<FarmSimulatorCollision>();rig=guard.Rig;farm=cart.transform.root;maxRiderOffset=0;
                    simulator=UnityEngine.Object.FindFirstObjectByType<XRInteractionSimulator>();classic=UnityEngine.Object.FindFirstObjectByType<XRDeviceSimulator>();Require(simulator!=null||classic!=null,"Simulator required");
                    if(simulator!=null){simulator.enabled=false;simulatorSpeed=simulator.bodyTranslateMultiplier;}
                    if(classic!=null){classicSpeeds=ClassicSpeeds();classicRotation=ClassicRotation();classic.enabled=true;}
                    heldWalkingInput=false;
                    hmd=InputSystem.devices.OfType<XRSimulatedHMD>().First();providers=rig.GetComponentsInChildren<LocomotionProvider>(true);states=providers.Select(p=>p.enabled).ToArray();
                    side=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None).Single(g=>g.Rule==FarmGateLock.GateRule.OutsideLatch);latch=side.GetComponentInChildren<OutsideWoodenLatch>();
                    var handObject=new GameObject("Temporary Minecart Test Hand");handObject.transform.SetParent(rig.transform);var collider=handObject.AddComponent<SphereCollider>();collider.radius=.1f;collider.isTrigger=true;
                    hand=handObject.AddComponent<XRDirectInteractor>();hand.interactionManager=UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>();
                    Require(!cart.IsSelectableBy((IXRSelectInteractor)hand),"Must not board remotely from farm");
                    rig.MoveCameraToWorldLocation(World(15,1.7f,18));guard.ResetCollisionPose();break;
                case 1:
                    hand.transform.position=World(16.3f,.9f,18);Require(cart.IsSelectableBy((IXRSelectInteractor)hand),"Nearby player must be able to board");viewRotation=rig.Camera.transform.rotation;
                    hand.StartManualInteraction((IXRSelectInteractable)cart);rideStart=Time.timeAsDouble;break;
                case 2:
                    Require(cart.IsRiding,"Selecting cart must begin ride");Require(guard.enabled,"World collision guard must remain enabled during ride");
                    Require(providers.All(p=>!p.enabled),"Locomotion should pause during ride");
                    if(simulator!=null)Require(Mathf.Approximately(simulator.bodyTranslateMultiplier,0),"Modern simulator movement should pause");
                    if(classic!=null){Require(ClassicSpeeds().All(s=>Mathf.Approximately(s,0))&&ClassicRotation()==classicRotation,"Classic translation must pause while look settings stay unchanged");WalkingInput(true);}
                    break;
                case 3:
                    if(heldWalkingInput)
                    {
                        if(Time.timeAsDouble-rideStart>3)
                        {
                            Require(receivedWalkingInput,"Classic simulator must receive held walking and head-manipulation input in the player loop");
                            WalkingInput(false);Debug.Log("MINECART_CLASSIC_INPUT_OK: live classic simulator received W+A and head manipulation while rider stayed aboard.");
                        }
                    }
                    Require(Quaternion.Angle(viewRotation,rig.Camera.transform.rotation)<.1f,"Cart must not rotate the player's view");
                    if(!cart.HasArrived)
                    {
                        var offset=rig.Camera.transform.position-cart.transform.position;offset.y=0;maxRiderOffset=Mathf.Max(maxRiderOffset,offset.magnitude);Require(offset.magnitude<.35f,$"Player must stay with cart: cart={cart.transform.position}, eye={rig.Camera.transform.position}, delta={offset}, time={Time.timeAsDouble-rideStart:F2}, activeCartColliders={cart.GetComponentsInChildren<Collider>().Count(c=>c.enabled)}");
                        Require(Supported(rig.Camera.transform.position),"Ride must remain above the railway ground");
                        return;
                    }
                    Require(!cart.IsRiding&&Time.timeAsDouble-rideStart<35,"Ride must finish promptly");
                    var eye=rig.Camera.transform.position;var localEye=farm.InverseTransformPoint(eye);Require(Mathf.Abs(localEye.x-30.5f)<.25f&&Mathf.Abs(localEye.z-72)<.25f&&Supported(eye),"Player must dismount on solid ground outside the relocated side door");
                    Require(!side.IsOpen&&!cart.IsSelectableBy((IXRSelectInteractor)hand),"Ride must not unlock side door or offer reverse journey");
                    for(int i=0;i<providers.Length;i++)Require(providers[i].enabled==states[i],"Locomotion state was not restored");
                    if(simulator!=null)Require(Mathf.Approximately(simulator.bodyTranslateMultiplier,simulatorSpeed),"Original simulator speed must return");
                    if(classic!=null){Require(ClassicSpeeds().SequenceEqual(classicSpeeds)&&ClassicRotation()==classicRotation,"Original classic simulator controls must return");classic.enabled=false;}
                    Require(cart.GetComponentsInChildren<Collider>().All(c=>c.enabled),"Parked cart must regain collision");
                    Debug.Log($"MINECART_RIDE_DURATION: {Time.timeAsDouble-rideStart:F1}s over {cart.RouteLength:F1}m; max rider offset={maxRiderOffset:F3}m; farm={farm.position}, rotation={farm.eulerAngles}; dismount={eye}.");
                    Pose(World(29.2f,localEye.y,72));next=Time.timeAsDouble+2;break;
                case 4:
                    var landed=farm.InverseTransformPoint(rig.Camera.transform.position);Require(landed.x<29.5f&&landed.y>1.5f&&Supported(rig.Camera.transform.position),"Walking and grounded standing must work after dismount");Require(!side.IsOpen,"Side remains latched on approach");
                    hand.transform.position=latch.SlidingBar.position+side.transform.right*.1f-side.transform.forward*.22f;
                    Require(latch.IsSelectableBy((IXRSelectInteractor)hand),"Outside latch must remain accessible after ride");hand.StartManualInteraction((IXRSelectInteractable)latch);hand.transform.position-=side.transform.right*.65f;next=Time.timeAsDouble+1.5;break;
                case 5:Require(side.Motion.IsFullyOpen,"Latch must open door after cart ride");Pose(World(25,farm.InverseTransformPoint(rig.Camera.transform.position).y,72));next=Time.timeAsDouble+2;break;
                case 6:
                    Require(farm.InverseTransformPoint(rig.Camera.transform.position).x<26&&!side.IsOpen,"Player must enter farm and side door must relatch");
                    Debug.Log("MINECART_PLAYMODE_OK: XRI boarding, full tracked-player ride with collision, no forced view rotation, original controls restored, outside dismount, latch entry and relock.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();return;
            }
            step++;
        }
        catch(Exception e){if(heldWalkingInput)WalkingInput(false);Debug.LogException(e);SessionState.SetBool(Key+"Fail",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    }
}
