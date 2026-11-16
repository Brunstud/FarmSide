using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Body layer of the NPC. Moves with a NavMeshAgent, feeds walk speed to the Animator
/// and turns to face a target when standing still.
/// Behaviour scripts (follow player now, schedules later) only call this public API.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class NPCMotor : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 1.4f;
    [Tooltip("How fast the NPC turns to face its target while standing (higher = snappier).")]
    public float faceTurnSpeed = 6f;

    [Header("Animation")]
    public Animator animator;
    public string speedParam = "Speed";

    public NavMeshAgent Agent { get; private set; }
    /// <summary>True once the NPC has been placed on a NavMesh.</summary>
    public bool IsReady { get; private set; }
    public bool IsMoving => IsReady && Agent.hasPath && !Arrived;
    bool Arrived => !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance + 0.05f;

    Transform faceTarget;
    Vector3 faceDirection;
    int speedHash;
    bool hasSpeedParam;

    void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        Agent.enabled = false;   // enabled once a NavMesh is found (scenes load additively)
        Agent.speed = walkSpeed;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        speedHash = Animator.StringToHash(speedParam);
    }

    IEnumerator Start()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (var p in animator.parameters)
                if (p.nameHash == speedHash && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;

        // Wait until a NavMesh exists under the NPC, then snap onto it.
        bool warned = false;
        float waited = 0f;
        NavMeshHit hit;
        while (!NavMesh.SamplePosition(transform.position, out hit, 3f, NavMesh.AllAreas))
        {
            waited += 0.2f;
            if (!warned && waited > 10f)
            {
                Debug.LogWarning($"[NPCMotor] {name}: no NavMesh within 3 m after 10 s. Is the floor baked?");
                warned = true;
            }
            yield return new WaitForSeconds(0.2f);
        }
        Agent.enabled = true;
        Agent.Warp(hit.position);
        IsReady = true;
    }

    /// <summary>Walk to a world position. Returns false if the point is not reachable.</summary>
    public bool GoTo(Vector3 worldPos, float stopDistance = 0.1f)
    {
        if (!IsReady) return false;
        if (!NavMesh.SamplePosition(worldPos, out var hit, 2.5f, NavMesh.AllAreas)) return false;
        Agent.stoppingDistance = stopDistance;
        Agent.isStopped = false;
        return Agent.SetDestination(hit.position);
    }

    /// <summary>Walk to an NPCPoint by id and face its blue arrow on arrival.</summary>
    public bool GoTo(string pointId)
    {
        if (!NPCPoint.All.TryGetValue(pointId, out var point))
        {
            Debug.LogWarning($"[NPCMotor] NPCPoint '{pointId}' not found.");
            return false;
        }
        faceTarget = null;
        faceDirection = point.transform.forward;
        return GoTo(point.transform.position);
    }

    public void Stop()
    {
        if (!IsReady) return;
        Agent.isStopped = true;
        Agent.ResetPath();
    }

    /// <summary>Keep facing this transform whenever the NPC is standing still. Pass null to clear.</summary>
    public void SetFaceTarget(Transform target) => faceTarget = target;

    void Update()
    {
        if (!IsReady) return;

        if (hasSpeedParam) animator.SetFloat(speedHash, Agent.velocity.magnitude);

        // While walking the agent steers the body; while standing we turn manually.
        bool moving = IsMoving;
        Agent.updateRotation = moving;
        if (moving) return;

        Vector3 dir = faceTarget != null ? faceTarget.position - transform.position : faceDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), faceTurnSpeed * Time.deltaTime);
    }
}
