using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

public static class SimulatorCollisionPlayValidation
{
    const string Key="FarmSide.SimulatorCollision.Test";
    static FarmSimulatorCollision guard;static XROrigin rig;static XRSimulatedHMD hmd;static FarmGateLock front,side;
    static int step;static double next,deadline;
    [InitializeOnLoadMethod]static void Register(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    public static void Run(){EditorSceneManager.OpenScene("Assets/Scenes/Main.unity",OpenSceneMode.Single);EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Additive);SessionState.SetBool(Key,true);SessionState.SetBool(Key+"Fail",false);EditorApplication.EnterPlaymode();}
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){step=0;next=Time.timeAsDouble+2;deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetBool(Key+"Fail",false)?1:0);}
    }
    static Vector3 Eye=>rig.Camera.transform.position;
    static void Require(bool c,string message){if(!c)throw new Exception(message+" eye="+(rig!=null?Eye:Vector3.zero));}
    static void Place(Vector3 eye){rig.MoveCameraToWorldLocation(eye);guard.ResetCollisionPose();Physics.SyncTransforms();}
    static void Pose(Vector3 world)
    {
        var local=rig.Camera.transform.parent.InverseTransformPoint(world);
        var state=new XRSimulatedHMDState();state.Reset();state.isTracked=true;state.trackingState=3;state.devicePosition=state.centerEyePosition=state.leftEyePosition=state.rightEyePosition=local;
        InputSystem.QueueStateEvent(hmd,state);
    }
    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Simulator collision test timed out.");
            if(Time.timeAsDouble<next)return;next=Time.timeAsDouble+.4;
            switch(step++)
            {
                case 0:
                    guard=UnityEngine.Object.FindFirstObjectByType<FarmSimulatorCollision>();rig=guard.Rig;
                    Require(rig!=null,"Actual saved XR rig missing");
                    foreach(var s in UnityEngine.Object.FindObjectsByType<XRInteractionSimulator>(FindObjectsSortMode.None))s.enabled=false;
                    foreach(var provider in rig.GetComponentsInChildren<LocomotionProvider>())provider.enabled=false;
                    hmd=InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();Require(hmd!=null,"Actual simulator HMD missing");
                    front=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None).Single(g=>g.Rule==FarmGateLock.GateRule.FrontKey);
                    side=UnityEngine.Object.FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None).Single(g=>g.Rule==FarmGateLock.GateRule.OutsideLatch);
                    guard.enabled=false;Place(new Vector3(0,1.7f,51));Pose(new Vector3(0,1.7f,47));break;
                case 1:
                    Require(Eye.z<48&&!front.IsOpen,"Baseline must reproduce tracked camera passing through a closed door despite its collider");
                    Debug.Log("SIMULATOR_COLLISION_BASELINE_REPRODUCED: actual XR simulated HMD pose crossed closed front door with guard disabled.");
                    guard.enabled=true;Place(new Vector3(0,1.7f,51));Pose(new Vector3(0,1.7f,47));break;
                case 2:Require(Eye.z>49.2f,"Front must block tracked movement from farm side");Place(new Vector3(0,1.7f,47));Pose(new Vector3(0,1.7f,51));break;
                case 3:Require(Eye.z<48.8f,"Front must block from outside");Place(new Vector3(26,1.7f,72));Pose(new Vector3(30,1.7f,72));break;
                case 4:Require(Eye.x<27.8f&&!side.IsOpen,"Side must block from farm");Place(new Vector3(30,1.7f,72));Pose(new Vector3(26,1.7f,72));break;
                case 5:Require(Eye.x>28.2f&&!side.IsOpen,"Side must block from maze side until unlatched");Place(new Vector3(0,1.7f,14));Pose(new Vector3(-4,1.7f,14));break;
                case 6:Require(Eye.x>-2,"Maze wall must block tracked movement");Place(new Vector3(8,1.7f,65));Pose(new Vector3(10,1.7f,65));break;
                case 7:Require(Eye.x<9,"Animal fence must block body below eye level");Place(new Vector3(0,1.7f,60));Pose(new Vector3(0,-3,60));break;
                case 8:Require(Eye.y>=1.59f,"Ground must block downward simulated movement");Place(new Vector3(0,1.7f,40));Pose(new Vector3(0,8,40));break;
                case 9:Require(Eye.y<3.5f,"Tunnel roof must block upward simulated movement");Place(new Vector3(0,1.7f,51));Pose(new Vector3(1,1.7f,47));break;
                case 10:
                    Require(Eye.z>49.2f&&Eye.x>.5f,"Oblique movement should slide along a closed door");
                    Place(new Vector3(0,1.7f,51));Require(front.TryUseKey(front.RequiredKey),"Front key must still unlock");next=Time.timeAsDouble+1.5;break;
                case 11:Require(front.Motion.IsFullyOpen,"Opening animation must finish");Pose(new Vector3(0,1.7f,46));break;
                case 12:Require(Eye.z<49,"Open door must allow passage");next=Time.timeAsDouble+1.5;break;
                case 13:
                    Require(front.HasExited&&front.IsOpen,$"Runtime player sensor must preserve front unlock after departure: exited={front.HasExited}, open={front.IsOpen}");
                    Require(guard.GetComponentsInChildren<Collider>().Any(c=>c.CompareTag("Player")&&c.isTrigger),"Default XR rig needs its runtime gate sensor");
                    Debug.Log("SIMULATOR_COLLISION_PLAYMODE_OK: actual simulated HMD input and saved XR rig; reproduced baseline; blocked both doors both ways, maze, low fence, ground and roof; wall sliding; open passage and gate sensor exit tracking.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();break;
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key+"Fail",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    }
}
