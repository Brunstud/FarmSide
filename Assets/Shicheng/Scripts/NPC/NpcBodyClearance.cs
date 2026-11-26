using UnityEngine;

// Y-up body queries in foot coordinates. Use the real body collider for collision-pair exclusions
// (notably StudyEntryBlocker) and for initial-overlap penetration normals.
public sealed class NpcBodyClearance
{
    readonly Collider[] overlaps = new Collider[32];
    readonly RaycastHit[] hits = new RaycastHit[32];
    public Collider Blocker { get; private set; }
    public bool Saturated { get; private set; }

    public bool Clear(CapsuleCollider body, Vector3 from, Vector3 to, float skin, Collider ignore = null)
    {
        Blocker = null;
        Saturated = false;
        if (!body) return false;
        Transform tr = body.transform;
        Vector3 scale = tr.lossyScale;
        float r = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float h = Mathf.Max(2f * r, body.height * Mathf.Abs(scale.y));
        Vector3 c = from + tr.TransformVector(body.center);
        float radius = r + skin;
        // Lift the lower sphere just enough to clear a 35 degree supporting ramp.
        Vector3 low = c + Vector3.up * (-h * 0.5f + radius * 1.24f + 0.015f);
        Vector3 high = c + Vector3.up * (h * 0.5f - radius + skin);
        int n = Physics.OverlapCapsuleNonAlloc(low, high, radius, overlaps, ~0, QueryTriggerInteraction.Ignore);
        if (n == overlaps.Length) { Saturated = true; return false; }
        for (int i = 0; i < n; i++)
        {
            var other = overlaps[i];
            if (Excluded(body, other, ignore)) continue;
            // A small skin overlap with a vertical frame still blocks. A supporting contact below
            // the ankle can be ignored only if it has an upward separation direction.
            if (Physics.ComputePenetration(body, from, tr.rotation, other, other.transform.position,
                    other.transform.rotation, out var direction, out _) && direction.y >= 0.81f &&
                    other.ClosestPoint(low).y <= from.y + 0.12f) continue;
            Blocker = other;
            return false;
        }
        Vector3 step = to - from;
        if (step.sqrMagnitude < 1e-10f) return true;
        n = Physics.CapsuleCastNonAlloc(low, high, radius, step.normalized, hits, step.magnitude, ~0,
                                        QueryTriggerInteraction.Ignore);
        if (n == hits.Length) { Saturated = true; return false; }
        for (int i = 0; i < n; i++)
        {
            var hit = hits[i];
            if (Excluded(body, hit.collider, ignore)) continue;
            if (hit.normal.y >= 0.81f && hit.point.y <= Mathf.Max(from.y, to.y) + 0.12f) continue;
            Blocker = hit.collider;
            return false;
        }
        return true;
    }

    static bool Excluded(CapsuleCollider body, Collider other, Collider ignore) =>
        other == null || other == ignore || other.transform.IsChildOf(body.transform) ||
        Physics.GetIgnoreLayerCollision(body.gameObject.layer, other.gameObject.layer) ||
        Physics.GetIgnoreCollision(body, other);
}
