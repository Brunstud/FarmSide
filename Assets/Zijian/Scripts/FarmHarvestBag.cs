using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Yunfan;

public sealed class FarmHarvestBag : XRGrabInteractable
{
    [SerializeField] BoxCollider mouth;
    [SerializeField] TMP_Text label;
    [SerializeField] FarmBagSlot[] spaces;
    FarmBagSlot selected;
    FarmHarvestShelf shelf;
    Transform stand;
    Vector3 standPosition;
    Quaternion standRotation;

    internal void Initialize(FarmHarvestShelf owner)
    {
        shelf = owner;
        stand = transform.parent;
        standPosition = transform.localPosition;
        standRotation = transform.localRotation;
        UpdateLabel();
    }

    internal void ReturnToStand()
    {
        if (isSelected) return;
        FarmCare.ReturnBody(GetComponent<Rigidbody>(), stand.TransformPoint(standPosition), stand.rotation * standRotation);
    }

    internal int PackHarvest(bool tomato, int amount)
    {
        foreach (var space in spaces)
        {
            if (amount == 0) break;
            if (space.Contents.HasValue) continue;
            space.Contents = new FarmBagSlot.Crop { tomato = tomato };
            amount--;
        }
        UpdateLabel();
        return amount;
    }

    void OnTriggerStay(Collider other)
    {
        if (!shelf || other.isTrigger || !other.attachedRigidbody) return;
        var food = other.attachedRigidbody.GetComponent<Ingredient>();
        if (!food || !food.gameObject.activeInHierarchy || food.chopped ||
            !food.transform.IsChildOf(shelf.transform) ||
            (food.ingredientId != "carrot" && food.ingredientId != "tomato")) return;
        if (!mouth.bounds.Intersects(other.bounds) ||
            !Physics.ComputePenetration(mouth, mouth.transform.position, mouth.transform.rotation,
                other, other.transform.position, other.transform.rotation, out _, out _)) return;
        if (!food.TryGetComponent<XRGrabInteractable>(out var grab) || grab.isSelected) return;

        FarmBagSlot closest = null;
        float best = float.PositiveInfinity;
        foreach (var space in spaces)
        {
            float distance = (space.transform.position - other.bounds.center).sqrMagnitude;
            if (space.Contents.HasValue || distance >= best) continue;
            closest = space;
            best = distance;
        }
        if (!closest) return;
        food.gameObject.SetActive(false);
        closest.Contents = new FarmBagSlot.Crop { tomato = food.ingredientId == "tomato", original = food };
        UpdateLabel();
    }

    internal void SelectSpace(FarmBagSlot space)
    {
        if (selected)
        {
            if (space != selected)
                (selected.Contents, space.Contents) = (space.Contents, selected.Contents);
            selected.Highlight(false);
            selected = null;
        }
        else if (space.Contents.HasValue)
        {
            selected = space;
            selected.Highlight(true);
        }
        UpdateLabel();
    }

    protected override void OnActivated(ActivateEventArgs args)
    {
        base.OnActivated(args);
        if (isSelected) Unpack(selected);
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
    {
        base.ProcessInteractable(phase);
        if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || !shelf) return;

        // The stock rig sends Activate to held objects only. Read the pointing
        // hand's trigger over this bag without changing other interactables.
        foreach (var pocket in spaces)
            if (TryPointedTrigger(pocket, pocket)) return;
        TryPointedTrigger(this, selected);
    }

    bool TryPointedTrigger(XRBaseInteractable target, FarmBagSlot pocket)
    {
        foreach (var hover in target.interactorsHovering)
        {
            if (hover is XRBaseInputInteractor hand && !hand.hasSelection && hand.allowActivate &&
                hand.activateInput.ReadWasPerformedThisFrame())
            {
                Unpack(pocket);
                return true;
            }
        }
        return false;
    }

    internal void Unpack(FarmBagSlot space)
    {
        if (!shelf) return;
        if (!space)
            foreach (var candidate in spaces)
                if (candidate.Contents.HasValue) { space = candidate; break; }
        if (!space || !space.Contents.HasValue) return;

        var crop = space.Contents.Value;
        var position = transform.TransformPoint(new Vector3(0, .22f, .36f));
        if (crop.original)
        {
            crop.original.gameObject.SetActive(true);
            FarmCare.ReturnBody(crop.original.GetComponent<Rigidbody>(), position, transform.rotation);
        }
        else shelf.UnpackVegetable(crop.tomato, position, transform.rotation);
        space.Contents = null;
        if (selected) selected.Highlight(false);
        selected = null;
        UpdateLabel();
    }

    void UpdateLabel()
    {
        int count = 0;
        foreach (var space in spaces)
            if (space.Contents.HasValue) count++;
        string status = count == spaces.Length ? "FULL" : "HARVEST BAG";
        string hint = selected ? "Grip to swap / Trigger to unpack" : "Point + trigger to unpack";
        label.text = $"{status}   {count}/{spaces.Length}\n{hint}";
    }
}
