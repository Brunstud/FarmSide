using System.Collections.Generic;
using UnityEngine;

public sealed class FarmFeedingWalk : FarmPastureWalk
{
    [SerializeField] Transform feedingSpot;
    public bool CalledToGate { get; private set; }
    readonly Stack<Vector3> route = new();
    float feedingTime;

    public void CallToFeed()
    {
        if (CalledToGate || !feedingSpot) return;
        CalledToGate = true;
        FarmActionAudio.Play(GetComponent<FarmAnimalCare>().CallSound, this, transform.position + transform.up);
        feedingTime = 0;
        ResetWander();
        route.Clear();
    }

    protected override void Move(float delta)
    {
        if (CalledToGate) ApproachFeed(delta);
        else base.Move(delta);
    }

    void ApproachFeed(float delta)
    {
        var goal = transform.position + Vector3.ProjectOnPlane(feedingSpot.position - transform.position, paddock.up);
        float distance = Vector3.Distance(transform.position, goal);
        // Another animal can occupy the last step while the herd gathers at the gate.
        if (distance < .03f || (distance <= .65f && !ClearSegment(transform.position, goal)))
        {
            animator.speed = 0;
            feedingTime += delta;
            if (feedingTime >= 6f)
            {
                CalledToGate = false;
                GameEvents.Raise(GetComponent<FarmAnimalCare>().FeedingSignal);
            }
            return;
        }
        if (route.Count == 0 && !PlanRoute(goal))
        {
            animator.speed = 0;
            retryDelay = .6f;
            return;
        }
        var offset = route.Peek() - transform.position;
        if (!ClearSegment(transform.position, route.Peek()))
        {
            route.Clear();
            animator.speed = 0;
            return;
        }
        float step = Mathf.Min(.95f * Mathf.Min(delta, .1f), offset.magnitude);
        if (Walk(offset.normalized, step, delta) && offset.magnitude <= step + .001f)
            route.Pop();
    }

    // Search outward from the exact feeding spot. Each edge clears the cow's
    // full turning footprint, including between cells and at the starting pose.
    bool PlanRoute(Vector3 goal)
    {
        if (!Clear(goal)) return false;
        const float spacing = .5f;
        Vector3 World(Vector2Int cell) => goal + spacing * (paddock.right * cell.x + paddock.forward * cell.y);
        var open = new Queue<Vector2Int>();
        var parent = new Dictionary<Vector2Int, Vector2Int>();
        open.Enqueue(Vector2Int.zero);
        parent.Add(Vector2Int.zero, Vector2Int.zero);
        while (open.Count > 0)
        {
            var cell = open.Dequeue();
            var point = World(cell);
            if (ClearSegment(transform.position, point))
            {
                var path = new List<Vector3> { point };
                while (cell != Vector2Int.zero)
                {
                    cell = parent[cell];
                    path.Add(World(cell));
                }
                for (int i = path.Count - 1; i >= 0; i--)
                    if (Vector3.Distance(transform.position, path[i]) > .001f) route.Push(path[i]);
                return route.Count > 0;
            }
            foreach (var direction in Neighbours)
            {
                var next = cell + direction;
                if (parent.ContainsKey(next) || !ClearSegment(point, World(next))) continue;
                parent.Add(next, cell);
                open.Enqueue(next);
            }
        }
        return false;
    }

    static readonly Vector2Int[] Neighbours = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

}
