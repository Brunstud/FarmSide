using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(Rigidbody),typeof(XRGrabInteractable))]
public sealed class FarmKeyRespawn : MonoBehaviour
{
    [SerializeField] Transform home;
    [SerializeField] float lostBelowY=-3;
    Rigidbody body;XRGrabInteractable grab;
    public Transform Home=>home;
    public void Configure(Transform spawn){home=spawn;}
    void Awake(){body=GetComponent<Rigidbody>();grab=GetComponent<XRGrabInteractable>();}
    void FixedUpdate()
    {
        if(home!=null && !grab.isSelected && body.position.y<lostBelowY)ReturnHome();
    }
    public void ReturnHome()
    {
        if(home==null || body==null || grab.isSelected)return;
        if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
        body.position=home.position;body.rotation=home.rotation;
    }
}
