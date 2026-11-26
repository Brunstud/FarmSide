using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Yunfan;

public sealed class FarmBagSlot : XRSimpleInteractable
{
    internal struct Crop
    {
        public bool tomato;
        public Ingredient original;
    }

    [SerializeField] GameObject carrotIcon, tomatoIcon, selection;
    Crop? contents;
    internal Crop? Contents
    {
        get => contents;
        set
        {
            contents = value;
            carrotIcon.SetActive(value.HasValue && !value.Value.tomato);
            tomatoIcon.SetActive(value.HasValue && value.Value.tomato);
        }
    }

    internal void Highlight(bool on) => selection.SetActive(on);

    protected override void OnActivated(ActivateEventArgs args)
    {
        base.OnActivated(args);
        if (isSelected) GetComponentInParent<FarmHarvestBag>().Unpack(this);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        GetComponentInParent<FarmHarvestBag>().SelectSpace(this);
    }
}
