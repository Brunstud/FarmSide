using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

public sealed class FarmMinecartRide : XRSimpleInteractable
{
    [SerializeField] Vector3[] route;
    [SerializeField] float[] routeSpeeds;
    [SerializeField] Collider[] cartColliders;
    [SerializeField] Transform[] wheels;
    [SerializeField] float acceleration=6;
    [SerializeField] float boardingDistance=2.5f;
    readonly List<LocomotionProvider> providers=new List<LocomotionProvider>();
    readonly List<bool> providerStates=new List<bool>();
    readonly List<XRInteractionSimulator> simulators=new List<XRInteractionSimulator>();
    readonly List<float> simulatorSpeeds=new List<float>();
    readonly List<ClassicTranslation> classicTranslations=new List<ClassicTranslation>();
    struct ClassicTranslation
    {
        XRDeviceSimulator simulator;
        Vector3 keyboard,mouse;
        float bodyMultiplier;
        public ClassicTranslation(XRDeviceSimulator value)
        {
            simulator=value;
            keyboard=new Vector3(value.keyboardXTranslateSpeed,value.keyboardYTranslateSpeed,value.keyboardZTranslateSpeed);
            mouse=new Vector3(value.mouseXTranslateSensitivity,value.mouseYTranslateSensitivity,value.mouseScrollTranslateSensitivity);
            bodyMultiplier=value.keyboardBodyTranslateMultiplier;
        }
        public void Pause()
        {
            simulator.keyboardXTranslateSpeed=simulator.keyboardYTranslateSpeed=simulator.keyboardZTranslateSpeed=0;
            simulator.mouseXTranslateSensitivity=simulator.mouseYTranslateSensitivity=simulator.mouseScrollTranslateSensitivity=0;
            simulator.keyboardBodyTranslateMultiplier=0;
        }
        public void Restore()
        {
            if(simulator==null)return;
            simulator.keyboardXTranslateSpeed=keyboard.x;simulator.keyboardYTranslateSpeed=keyboard.y;simulator.keyboardZTranslateSpeed=keyboard.z;
            simulator.mouseXTranslateSensitivity=mouse.x;simulator.mouseYTranslateSensitivity=mouse.y;simulator.mouseScrollTranslateSensitivity=mouse.z;
            simulator.keyboardBodyTranslateMultiplier=bodyMultiplier;
        }
    }
    float[] distances;
    float distance,speed,groundEyeHeight;
    XROrigin rider;
    Transform routeSpace;
    FarmSimulatorCollision collisionGuard;
    IXRSelectInteractor pending;
    bool returning;
    public bool IsRiding {get;private set;}
    public bool HasArrived {get;private set;}
    public float RouteLength=>distances==null?0:distances[distances.Length-1];
    public void Configure(Vector3[] points,float[] speeds,Collider[] solids,Transform[] wheelTransforms)
    {route=points;routeSpeeds=speeds;cartColliders=solids;wheels=wheelTransforms;}
    protected override void Awake()
    {
        base.Awake();
        if(route==null||route.Length<2||routeSpeeds==null||routeSpeeds.Length!=route.Length)
        {Debug.LogError("Minecart requires a route and speed at each point.",this);enabled=false;return;}
        // Route points and rails are authored in the railway parent's space.
        // Moving the farm must move the ride and its dismount destination too.
        routeSpace=transform.parent;
        distances=new float[route.Length];for(int i=1;i<route.Length;i++)distances[i]=distances[i-1]+Vector3.Distance(WorldRoutePoint(i-1),WorldRoutePoint(i));
    }
    public override bool IsSelectableBy(IXRSelectInteractor interactor)
    {
        if(!base.IsSelectableBy(interactor)||IsRiding)return false;
        var origin=interactor.transform.GetComponentInParent<XROrigin>();
        if(origin==null||origin.Camera==null)return false;
        var delta=origin.Camera.transform.position-transform.position;delta.y=0;
        return delta.sqrMagnitude<=boardingDistance*boardingDistance;
    }
    protected override void OnSelectEntered(SelectEnterEventArgs args){base.OnSelectEntered(args);pending=args.interactorObject;}
    void ReleaseSelection(IXRSelectInteractor hand)
    {
        if(!isSelected)return;
        if(hand is XRBaseInteractor b&&b.isPerformingManualInteraction)b.EndManualInteraction();
        else interactionManager.SelectExit(hand,this);
    }
    void Update()
    {
        if(pending!=null)
        {
            var hand=pending;pending=null;
            if(IsSelectableBy(hand)){BeginRide(hand.transform.GetComponentInParent<XROrigin>());ReleaseSelection(hand);}
        }
        if(!IsRiding||rider==null)return;
        int segment=Segment(distance);float fraction=Mathf.InverseLerp(distances[segment],distances[segment+1],distance);
        float target=Mathf.Lerp(routeSpeeds[segment],routeSpeeds[segment+1],fraction);
        float remaining=returning?distance:RouteLength-distance;
        target=Mathf.Min(target,Mathf.Sqrt(2*acceleration*remaining));
        speed=Mathf.MoveTowards(speed,Mathf.Max(.35f,target),acceleration*Time.deltaTime);
        float travel=Mathf.Min(speed*Time.deltaTime,remaining)*(returning?-1:1);
        distance+=travel;
        var previous=transform.position;transform.position=Point(distance);
        int nextSegment=Segment(distance);float turn=Mathf.InverseLerp(distances[nextSegment],distances[nextSegment+1],distance);
        transform.rotation=Quaternion.LookRotation(Vector3.Slerp(Tangent(nextSegment),Tangent(nextSegment+1),turn),Vector3.up);
        rider.Origin.transform.position+=transform.position-previous;
        foreach(var wheel in wheels)if(wheel!=null)wheel.Rotate(Vector3.up,travel/.19f*Mathf.Rad2Deg,UnityEngine.Space.Self);
        if(Mathf.Abs(travel)>=remaining)FinishRide();
    }
    void BeginRide(XROrigin origin)
    {
        rider=origin;collisionGuard=null;
        foreach(var guard in transform.root.GetComponentsInChildren<FarmSimulatorCollision>())
            if(guard.Rig==rider){collisionGuard=guard;break;}
        providers.Clear();providerStates.Clear();simulators.Clear();simulatorSpeeds.Clear();classicTranslations.Clear();
        foreach(var provider in rider.GetComponentsInChildren<LocomotionProvider>(true)){providers.Add(provider);providerStates.Add(provider.enabled);provider.enabled=false;}
        foreach(var simulator in FindObjectsByType<XRInteractionSimulator>(FindObjectsSortMode.None))
        {simulators.Add(simulator);simulatorSpeeds.Add(simulator.bodyTranslateMultiplier);simulator.bodyTranslateMultiplier=0;}
        foreach(var simulator in FindObjectsByType<XRDeviceSimulator>(FindObjectsSortMode.None))
        {
            var translation=new ClassicTranslation(simulator);classicTranslations.Add(translation);translation.Pause();
        }
        foreach(var c in cartColliders)if(c!=null)c.enabled=false;
        // Board above the cart deck, rather than placing the standing capsule partly inside the track floor.
        groundEyeHeight=Mathf.Max(1.7f,rider.Camera.transform.position.y-transform.position.y);
        MoveEye(transform.position,groundEyeHeight+.4f);returning=HasArrived;IsRiding=true;speed=0;
    }
    void MoveEye(Vector3 point,float eyeHeight)
    {
        if(rider==null||rider.Camera==null)return;
        point.y+=eyeHeight;rider.MoveCameraToWorldLocation(point);
        if(collisionGuard!=null)collisionGuard.ResetCollisionPose();
    }
    void FinishRide()
    {
        int end=returning?0:route.Length-1;
        int adjacent=returning?1:end-1;
        distance=distances[end];
        MoveEye(WorldRoutePoint(end)+(WorldRoutePoint(end)-WorldRoutePoint(adjacent)).normalized*2,groundEyeHeight);
        IsRiding=false;HasArrived=!returning;RestoreControls();
    }
    void RestoreControls()
    {
        for(int i=0;i<providers.Count;i++)if(providers[i]!=null)providers[i].enabled=providerStates[i];
        for(int i=0;i<simulators.Count;i++)if(simulators[i]!=null)simulators[i].bodyTranslateMultiplier=simulatorSpeeds[i];
        foreach(var translation in classicTranslations)translation.Restore();
        foreach(var c in cartColliders)if(c!=null)c.enabled=true;
        providers.Clear();providerStates.Clear();simulators.Clear();simulatorSpeeds.Clear();classicTranslations.Clear();
    }
    protected override void OnDisable()
    {
        pending=null;
        if(IsRiding){MoveEye(Point(Mathf.Max(0,distance-2)),groundEyeHeight);IsRiding=false;RestoreControls();}
        base.OnDisable();
    }
    int Segment(float d){int i=0;while(i<distances.Length-2&&d>=distances[i+1])i++;return i;}
    Vector3 WorldRoutePoint(int i)=>routeSpace!=null?routeSpace.TransformPoint(route[i]):route[i];
    Vector3 Tangent(int i)=>(WorldRoutePoint(Mathf.Min(route.Length-1,i+1))-WorldRoutePoint(Mathf.Max(0,i-1))).normalized;
    Vector3 Point(float d){int i=Segment(d);return Vector3.Lerp(WorldRoutePoint(i),WorldRoutePoint(i+1),Mathf.InverseLerp(distances[i],distances[i+1],d));}
}
