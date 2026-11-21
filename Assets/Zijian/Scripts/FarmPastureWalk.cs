using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class FarmPastureWalk : MonoBehaviour
{
    [SerializeField] protected Transform paddock;
    const float Speed = .45f;
    const float TurnRate = 100f;
    const float Clearance = .08f;

    readonly Collider[] nearby = new Collider[16];
    BoxCollider body;
    protected Animator animator;
    Vector3 direction;
    float remaining, radius;
    protected float retryDelay;

    protected void ResetWander() => remaining = retryDelay = 0;
    protected void Awake()
    {
        body = GetComponent<BoxCollider>();
        animator = GetComponentInChildren<Animator>();
        // Enclose the whole animal, including its nose as it turns.
        radius = new Vector2(body.size.x, body.size.z).magnitude * .5f + Clearance;
    }

    protected void Update() => Advance(Time.deltaTime);

    protected void Advance(float delta)
    {
        if (retryDelay > 0)
        {
            retryDelay -= delta;
            return;
        }
        Move(delta);
    }

    protected virtual void Move(float delta)
    {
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
        if (Walk(direction, step, delta)) remaining -= step;
    }

    protected bool Walk(Vector3 direction, float step, float delta)
    {
        animator.speed = 1;
        var facing = Quaternion.LookRotation(direction, paddock.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, TurnRate * delta);
        if (Quaternion.Angle(transform.rotation, facing) > .1f) return false;
        transform.position += direction * step;
        return true;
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

    protected bool Clear(Vector3 at) => ClearSegment(at, at);

    protected bool ClearSegment(Vector3 from, Vector3 at)
    {
        var local = paddock.InverseTransformPoint(at);
        var size = paddock.lossyScale;
        if ((.5f - Mathf.Abs(local.x)) * size.x < radius ||
            (.5f - Mathf.Abs(local.z)) * size.z < radius) return false;

        // The ground is flush with the paddock. Start above it and check up to back height.
        var half = new Vector3(radius, body.size.y * .5f - .05f, radius);
        var span = paddock.InverseTransformDirection(at - from);
        half += new Vector3(Mathf.Abs(span.x), 0, Mathf.Abs(span.z)) * .5f;
        var center = (at + from) * .5f + paddock.up * body.center.y;
        int hits = Physics.OverlapBoxNonAlloc(center, half, nearby,
            paddock.rotation, ~0, QueryTriggerInteraction.Ignore);
        if (hits == nearby.Length) return false;
        for (int i = 0; i < hits; i++)
            if (!nearby[i].transform.IsChildOf(transform)) return false;
        return true;
    }
}
