using UnityEngine;

public sealed class FarmGateMotion : MonoBehaviour
{
    [SerializeField] Transform hinge;
    [SerializeField] BoxCollider doorwayBlocker;
    [SerializeField] float duration=1.1f;
    float progress;
    bool targetOpen;
    public bool IsMoving=>!Mathf.Approximately(progress,targetOpen?1:0);
    public bool IsFullyOpen=>progress>=1;
    public Transform Hinge=>hinge;
    public BoxCollider DoorwayBlocker=>doorwayBlocker;
    public void Configure(Transform pivot,BoxCollider blocker){hinge=pivot;doorwayBlocker=blocker;}
    void Awake(){progress=0;targetOpen=false;ApplyPose();}
    public void SetOpen(bool open){targetOpen=open;if(!open&&doorwayBlocker!=null)doorwayBlocker.enabled=true;}
    void Update()
    {
        if(hinge==null)return;
        progress=Mathf.MoveTowards(progress,targetOpen?1:0,Time.deltaTime/Mathf.Max(.1f,duration));
        ApplyPose();
    }
    void ApplyPose()
    {
        if(hinge!=null)hinge.localRotation=Quaternion.Euler(0,-90*Mathf.SmoothStep(0,1,progress),0);
        // Keep the doorway blocked until the panel has swung clear. The panel's own collider remains active.
        if(doorwayBlocker!=null)doorwayBlocker.enabled=progress<1;
    }
}
