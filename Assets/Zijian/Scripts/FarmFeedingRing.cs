using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(AudioSource))]
public sealed class FarmFeedingRing : XRSimpleInteractable
{
    [SerializeField] FarmFeedingWalk[] herd;

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        GetComponent<AudioSource>().Play();
        foreach (var animal in herd) animal.CallToFeed();
    }
}
