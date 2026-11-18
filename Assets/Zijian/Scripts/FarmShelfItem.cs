using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class FarmShelfItem : MonoBehaviour
{
    public enum Use { Hoe, CarrotSeeds, Fertilizer, WateringCan, TomatoSeeds }
    [SerializeField] Use use;
    [SerializeField] Transform slot;
    FarmCare farm;
    XRGrabInteractable grab;
    Vector3 homePosition;
    Quaternion homeRotation;
    Rigidbody body;

    void Awake()
    {
        if (!slot) slot = transform.parent;
        homePosition = transform.localPosition;
        homeRotation = transform.localRotation;
        farm = slot.GetComponentInParent<FarmCare>();
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        grab.lastSelectExited.AddListener(_ =>
        {
            body.isKinematic = false;
            body.useGravity = true;
            body.WakeUp();
        });
    }

    // Only the working collider is a trigger. The grip collider remains selectable by XR.
    void OnTriggerEnter(Collider other)
    {
        if (!grab.isSelected) return;
        var bed = farm.BedFor(other);
        if (!bed || !bed.TryApply(use)) return;
        if (use == Use.CarrotSeeds || use == Use.TomatoSeeds || use == Use.Fertilizer) PutAway();
        farm.Refresh();
    }

    internal void PutAway()
    {
        if (grab && grab.isSelected)
            grab.interactionManager.SelectExit(grab.firstInteractorSelecting, grab);
        // Only consumed inventory is pooled for a future restock.
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.isKinematic = true;
        body.useGravity = false;
        gameObject.SetActive(false);
        transform.SetParent(slot, false);
        transform.SetLocalPositionAndRotation(homePosition, homeRotation);
    }
}
