using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class FarmCowWalk : MonoBehaviour
{
    [SerializeField] Transform paddock;
    const float Speed = .45f;
    const float TurnRate = 100f;
    const float Clearance = .08f;

    readonly Collider[] nearby = new Collider[16];
    BoxCollider body;
    Animator animator;
    Vector3 direction;
    float remaining, retryDelay, radius;

    void Awake()
    {
        body = GetComponent<BoxCollider>();
        animator = GetComponentInChildren<Animator>();
        // Enclose the cow's whole footprint, including its nose as it turns.
        radius = new Vector2(body.size.x, body.size.z).magnitude * .5f + Clearance;
    }

    void Update() => Advance(Time.deltaTime);

    void Advance(float delta)
    {
        if (retryDelay > 0)
        {
            retryDelay -= delta;
            return;
        }
        if (remaining <= 0 && !ChooseHeading())
        {
            animator.speed = 0;
            retryDelay = .5f;
            return;
        }

        float step = Mathf.Min(Speed * Mathf.Min(delta, .1f), remaining);
        if (!Clear(transform.position + direction * step))
        {
            remaining = 0;
            return;
        }
        animator.speed = 1;
        var facing = Quaternion.LookRotation(direction, paddock.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, TurnRate * delta);
        if (Quaternion.Angle(transform.rotation, facing) > .1f) return;
        transform.position += direction * step;
        remaining -= step;
    }

    bool ChooseHeading()
    {
        int first = Random.Range(0, 8);
        int stride = 2 * Random.Range(0, 4) + 1; // visits every heading exactly once
        for (int i = 0; i < 8; i++)
        {
            int heading = (first + i * stride) % 8;
            var candidate = paddock.rotation * Quaternion.Euler(0, heading * 45f, 0) * Vector3.forward;
            if (!Clear(transform.position + candidate * .4f)) continue;
            direction = candidate;
            remaining = Random.Range(1.2f, 3.8f);
            return true;
        }
        return false;
    }

    bool Clear(Vector3 at)
    {
        var local = paddock.InverseTransformPoint(at);
        var size = paddock.lossyScale;
        if ((.5f - Mathf.Abs(local.x)) * size.x < radius ||
            (.5f - Mathf.Abs(local.z)) * size.z < radius) return false;

        // The ground is flush with the paddock. Start above it and check up to back height.
        var half = new Vector3(radius, body.size.y * .5f - .05f, radius);
        int hits = Physics.OverlapBoxNonAlloc(at + paddock.up * body.center.y, half, nearby,
            paddock.rotation, ~0, QueryTriggerInteraction.Ignore);
        if (hits == nearby.Length) return false;
        for (int i = 0; i < hits; i++)
            if (!nearby[i].transform.IsChildOf(transform)) return false;
        return true;
    }
}
