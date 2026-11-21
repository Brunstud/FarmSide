using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Only the meadow floor colliders are registered with the teleport interaction layer.
public sealed class OutdoorTeleportArea : TeleportationArea
{
    [SerializeField] Transform paddockGround;
    const float BodyRadius = .32f;
    static readonly Rect Meadow = new Rect(-24, 51, 48, 40);
    static readonly Rect House = new Rect(-8, 75.15f, 16, 13.5f);

    public override bool IsSelectableBy(IXRSelectInteractor interactor)
    {
        return base.IsSelectableBy(interactor) && interactor is XRRayInteractor ray &&
            ray.TryGetCurrent3DRaycastHit(out var hit) && ValidLanding(ray, hit);
    }

    protected override bool GenerateTeleportRequest(IXRInteractor interactor, RaycastHit hit, ref TeleportRequest request)
    {
        if (!(interactor is XRRayInteractor ray) || !ValidLanding(ray, hit)) return false;
        // In additive Editor play both rigs can have providers. Move the rig that aimed the ray.
        teleportationProvider = ray.GetComponentInParent<XROrigin>().GetComponentInChildren<TeleportationProvider>();
        return teleportationProvider && teleportationProvider.isActiveAndEnabled &&
            base.GenerateTeleportRequest(interactor, hit, ref request);
    }

    bool InMeadow(Vector3 worldPoint)
    {
        var p = transform.InverseTransformPoint(worldPoint);
        var xz = new Vector2(p.x, p.z);
        if (paddockGround)
        {
            var pen = paddockGround.InverseTransformPoint(worldPoint);
            if (Mathf.Abs(pen.x) <= .5f && Mathf.Abs(pen.z) <= .5f) return false;
        }
        return Meadow.Contains(xz) && !House.Contains(xz);
    }

    bool ValidLanding(XRRayInteractor ray, RaycastHit hit)
    {
        if (!colliders.Contains(hit.collider) || hit.normal.y < .95f || !InMeadow(hit.point)) return false;
        var rig = ray.GetComponentInParent<XROrigin>();
        if (!rig || !rig.Camera) return false;
        var head = rig.Camera.transform.position;
        float height = head.y - hit.point.y;
        if (height < .25f || height > 3 || !InMeadow(head)) return false;
        var feet = new Vector3(head.x, hit.point.y, head.z);
        // A direct walkable segment prevents jumping across excluded yards or walls.
        if (!NavMesh.SamplePosition(feet, out var start, .25f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(hit.point, out var end, .15f, NavMesh.AllAreas) ||
            NavMesh.Raycast(start.position, end.position, out _, NavMesh.AllAreas)) return false;

        var bottom = hit.point + Vector3.up * (BodyRadius + .025f);
        var top = hit.point + Vector3.up * (Mathf.Max(height, 1.85f) - BodyRadius);
        return !Physics.CheckCapsule(bottom, top, BodyRadius, Physics.AllLayers, QueryTriggerInteraction.Ignore);
    }
}
