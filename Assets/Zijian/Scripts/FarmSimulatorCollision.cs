using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The simulator writes tracked poses directly, rather than moving the CharacterController.
// Constrain those poses by correcting the origin after tracking, leaving camera/controller bindings intact.
[DefaultExecutionOrder(10000)]
public sealed class FarmSimulatorCollision : MonoBehaviour
{
    [SerializeField] XROrigin rig;
    [SerializeField] float radius=.22f;
    [SerializeField] float bodyHeight=1.6f;
    const float Skin=.015f;
    readonly RaycastHit[] castHits=new RaycastHit[64];
    readonly Collider[] overlaps=new Collider[64];
    Vector3 safeEye;
    bool initialized;
    float nextBind;
    GameObject sensor;
    Rigidbody sensorBody;
    CapsuleCollider probe;
    public XROrigin Rig=>rig;
    public void Configure(XROrigin origin){rig=origin;}
    public void ResetCollisionPose(){if(rig!=null&&rig.Camera!=null){safeEye=rig.Camera.transform.position;initialized=true;}}
    void OnEnable(){Application.onBeforeRender+=BeforeRender;}
    void OnDisable(){Application.onBeforeRender-=BeforeRender;initialized=false;}
    void OnDestroy(){if(sensor!=null)Destroy(sensor);}
    void Start(){Bind();}
    void Bind()
    {
        if(rig==null||!rig.isActiveAndEnabled)rig=FindFirstObjectByType<XROrigin>();
        if(rig==null||rig.Camera==null)return;
        bool hasPlayerSensor=false;
        foreach(var c in rig.Camera.GetComponentsInChildren<Collider>(true))if(c.CompareTag("Player"))hasPlayerSensor=true;
        if(!hasPlayerSensor)
        {
            sensor=new GameObject("Farm Player Head Sensor");sensor.tag="Player";sensor.transform.SetParent(transform,false);sensor.transform.position=rig.Camera.transform.position;
            var sphere=sensor.AddComponent<SphereCollider>();sphere.radius=.15f;sphere.isTrigger=true;
            sensorBody=sensor.AddComponent<Rigidbody>();sensorBody.isKinematic=true;sensorBody.useGravity=false;sensorBody.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
        }
        if(probe==null)
        {
            var shape=new GameObject("Simulator Collision Query Shape");shape.transform.SetParent(transform,false);
            probe=shape.AddComponent<CapsuleCollider>();probe.radius=radius;probe.height=bodyHeight+.1f;probe.center=Vector3.down*(bodyHeight-.1f)*.5f;probe.enabled=false;
        }
        ResetCollisionPose();
    }
    bool Simulating()
    {
        foreach(var device in InputSystem.devices)if(device is XRSimulatedHMD&&device.added)return true;
        return false;
    }
    void LateUpdate()
    {
        if((rig==null||rig.Camera==null||probe==null)&&Time.unscaledTime>=nextBind){nextBind=Time.unscaledTime+.5f;Bind();}
        Constrain();
    }
    void FixedUpdate()
    {
        if(sensorBody==null||rig==null||rig.Camera==null)return;
        bool active=rig.gameObject.activeInHierarchy;sensor.SetActive(active);if(!active)return;
        // Physics gate events use the accepted body pose, never an unclamped tracking sample.
        sensorBody.MovePosition(initialized&&Simulating()?safeEye:rig.Camera.transform.position);
        sensorBody.MoveRotation(rig.Camera.transform.rotation);
    }
    [BeforeRenderOrder(10000)]void BeforeRender(){Constrain();}
    bool Blocks(Collider c)
    {
        if(c==null||!c.enabled||c.isTrigger||c==probe||c.transform.IsChildOf(rig.transform))return false;
        if(Physics.GetIgnoreLayerCollision(rig.gameObject.layer,c.gameObject.layer))return false;
        var held=c.GetComponentInParent<XRGrabInteractable>();
        return held==null||!held.isSelected;
    }
    void Capsule(Vector3 eye,out Vector3 bottom,out Vector3 top)
    {bottom=eye-Vector3.up*(bodyHeight-radius);top=eye+Vector3.up*(.1f-radius);}
    void Constrain()
    {
        if(rig==null||rig.Camera==null||probe==null||!rig.gameObject.activeInHierarchy)return;
        if(!Simulating()){initialized=false;return;} // Do not counteract physical headset movement.
        if(!initialized){ResetCollisionPose();return;}
        Physics.SyncTransforms();
        var requested=rig.Camera.transform.position;var position=safeEye;var remaining=requested-position;
        for(int iteration=0;iteration<4&&remaining.sqrMagnitude>.0000001f;iteration++)
        {
            Capsule(position,out var bottom,out var top);float distance=remaining.magnitude;var direction=remaining/distance;
            int count=Physics.CapsuleCastNonAlloc(bottom,top,radius,direction,castHits,distance+Skin,~0,QueryTriggerInteraction.Ignore);
            var hits=count==castHits.Length?Physics.CapsuleCastAll(bottom,top,radius,direction,distance+Skin,~0,QueryTriggerInteraction.Ignore):castHits;
            if(hits!=castHits)count=hits.Length;
            float nearest=distance+Skin;Vector3 normal=Vector3.zero;bool blocked=false;
            for(int i=0;i<count;i++)
                if(Blocks(hits[i].collider)&&Vector3.Dot(direction,hits[i].normal)<-.001f&&hits[i].distance<nearest)
                {nearest=hits[i].distance;normal=hits[i].normal;blocked=true;}
            if(!blocked){position+=remaining;break;}
            var travel=direction*Mathf.Min(distance,Mathf.Max(0,nearest-Skin));position+=travel;
            remaining=Vector3.ProjectOnPlane(remaining-travel,normal);
        }
        // Recover shallow overlaps, including a door leaf moving toward a stationary simulated player.
        for(int pass=0;pass<4;pass++)
        {
            Capsule(position,out var bottom,out var top);
            int count=Physics.OverlapCapsuleNonAlloc(bottom,top,radius,overlaps,~0,QueryTriggerInteraction.Ignore);bool moved=false;
            var contacts=count==overlaps.Length?Physics.OverlapCapsule(bottom,top,radius,~0,QueryTriggerInteraction.Ignore):overlaps;
            if(contacts!=overlaps)count=contacts.Length;
            for(int i=0;i<count;i++)if(Blocks(contacts[i])&&Physics.ComputePenetration(probe,position,Quaternion.identity,contacts[i],contacts[i].transform.position,contacts[i].transform.rotation,out var direction,out float depth))
            {position+=direction*(depth+Skin);moved=true;}
            if(!moved)break;
        }
        rig.transform.position+=position-requested;
        safeEye=rig.Camera.transform.position;
    }
}
