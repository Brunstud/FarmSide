using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class OutsideWoodenLatch : XRSimpleInteractable
{
    [SerializeField] FarmGateLock gate;
    [SerializeField] Transform slidingBar;
    [SerializeField] float travel=.65f;
    Vector3 restPosition;
    float startHandX,startOffset,offset;
    Transform selectedEye;
    Transform pointerOrigin;
    Plane dragPlane;
    Renderer[] barRenderers;
    Color[] restingColors;
    MaterialPropertyBlock highlight;
    public FarmGateLock Gate=>gate;
    public Transform SlidingBar=>slidingBar;
    public float Offset=>offset;
    public void Configure(FarmGateLock owner,Transform bar){gate=owner;slidingBar=bar;}
    protected override void Awake()
    {
        highlight=new MaterialPropertyBlock();
        // Register all of the moving wood, including the bolt collider added by the scene collision pass.
        if(slidingBar!=null){colliders.Clear();colliders.AddRange(slidingBar.GetComponentsInChildren<Collider>());}
        base.Awake();
        if(slidingBar==null)return;
        restPosition=slidingBar.localPosition;barRenderers=slidingBar.GetComponentsInChildren<Renderer>();restingColors=new Color[barRenderers.Length];
        for(int i=0;i<barRenderers.Length;i++)restingColors[i]=barRenderers[i].sharedMaterial.GetColor("_BaseColor");
    }
    bool CanOperate(IXRSelectInteractor interactor,out Transform eye)
    {
        eye=null;
        if(gate==null||gate.IsOpen||gate.Motion==null||gate.Motion.IsMoving)return false;
        var rig=interactor.transform.GetComponentInParent<XROrigin>();
        if(rig==null||rig.Camera==null)return false;
        eye=rig.Camera.transform;
        // Measure reach from the fixed latch mount, not the bolt as it slides away.
        // Otherwise a valid gradual drag can cancel itself just before unlocking.
        var latchMount=slidingBar.parent.TransformPoint(restPosition);
        return gate.transform.InverseTransformPoint(eye.position).z<-.15f
            && gate.transform.InverseTransformPoint(interactor.transform.position).z<-.12f
            && Vector3.Distance(interactor.transform.position,latchMount)<2;
    }
    public override bool IsSelectableBy(IXRSelectInteractor interactor)=>base.IsSelectableBy(interactor)&&CanOperate(interactor,out _);
    public override bool IsHoverableBy(IXRHoverInteractor interactor)=>base.IsHoverableBy(interactor)&&interactor is IXRSelectInteractor hand&&CanOperate(hand,out _);
    protected override void OnHoverEntered(HoverEnterEventArgs args){base.OnHoverEntered(args);RefreshHighlight();}
    protected override void OnHoverExited(HoverExitEventArgs args){base.OnHoverExited(args);RefreshHighlight();}
    protected override void OnSelectExited(SelectExitEventArgs args){base.OnSelectExited(args);pointerOrigin=null;RefreshHighlight();}
    void RefreshHighlight()
    {
        if(barRenderers==null)return;
        for(int i=0;i<barRenderers.Length;i++)
        {barRenderers[i].GetPropertyBlock(highlight);highlight.SetColor("_BaseColor",isHovered||isSelected?Color.Lerp(restingColors[i],new Color(1,.78f,.28f),.6f):restingColors[i]);barRenderers[i].SetPropertyBlock(highlight);}
    }
    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        CanOperate(args.interactorObject,out selectedEye);
        var hand=args.interactorObject;pointerOrigin=null;
        if(hand is IXRRayProvider ray&&!(hand is NearFarInteractor nearFar&&nearFar.selectionRegion.Value==NearFarInteractor.Region.Near))pointerOrigin=ray.GetOrCreateRayOrigin();
        dragPlane=new Plane(gate.transform.forward,slidingBar.position);
        if(!TryDragX(hand,out startHandX)){pointerOrigin=null;startHandX=gate.transform.InverseTransformPoint(hand.transform.position).x;}
        startOffset=offset;RefreshHighlight();
    }
    bool TryDragX(IXRSelectInteractor hand,out float x)
    {
        if(pointerOrigin==null){x=gate.transform.InverseTransformPoint(hand.transform.position).x;return true;}
        var ray=new Ray(pointerOrigin.position,pointerOrigin.forward);
        if(dragPlane.Raycast(ray,out float distance)&&distance<=5){x=gate.transform.InverseTransformPoint(ray.GetPoint(distance)).x;return true;}
        x=0;return false;
    }
    void EndSelection(IXRSelectInteractor hand)
    {
        if(hand is XRBaseInteractor baseHand && baseHand.isPerformingManualInteraction)baseHand.EndManualInteraction();
        else interactionManager.SelectExit(hand,this);
    }
    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
    {
        base.ProcessInteractable(phase);
        if(phase!=XRInteractionUpdateOrder.UpdatePhase.Dynamic||gate==null||slidingBar==null)return;
        if(isSelected)
        {
            var hand=firstInteractorSelecting;
            if(selectedEye==null||!CanOperate(hand,out _))
            {EndSelection(hand);return;}
            if(!TryDragX(hand,out float currentX))return;
            offset=Mathf.Clamp(startOffset+startHandX-currentX,0,travel);
            slidingBar.localPosition=restPosition+Vector3.left*offset;
            if (offset >= travel * .75f && gate.TryReleaseLatch(selectedEye.position))
            {
                FarmActionAudio.Play(FarmActionAudio.Cue.Unbolt, this, slidingBar.position);
                EndSelection(hand);
            }
        }
        else if(!gate.IsOpen&&!gate.Motion.IsMoving)
        {
            // Released partial slides spring back; the bar also resets once the door closes behind the player.
            offset=Mathf.MoveTowards(offset,0,Time.deltaTime*1.5f);
            slidingBar.localPosition=restPosition+Vector3.left*offset;
        }
    }
}
