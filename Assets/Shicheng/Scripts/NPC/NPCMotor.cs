using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Body layer of the NPC. Moves with a NavMeshAgent, drives the locomotion Animator
/// (Idle -> StartWalk -> Walk -> StopWalk -> Idle) and turns to face a target when standing still.
/// Behaviour scripts (follow player now, schedules later) only call this public API.
///
/// Animator parameters (all optional, missing ones are skipped):
///   IsMoving  (bool)  true while the NPC should be in the start/walk part of the cycle.
///                     Goes false a little before arrival (brakeDistance) so the stop clip
///                     plays while the agent decelerates.
///   WalkSpeed (float) playback multiplier of the Walk state = actual speed / walkClipSpeed.
///   Speed     (float) raw agent speed in m/s (kept for blend trees / debugging).
/// Clips are played in place (root motion off); the agent moves the body.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class NPCMotor : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 1.4f;
    [Tooltip("Agent acceleration (m/s²). Low values let the StartWalk / StopWalk clips match the speed ramp. " +
             "Stopping distance ≈ walkSpeed² / (2 × acceleration).")]
    public float acceleration = 2f;
    [Tooltip("How fast the NPC turns to face its target while standing (higher = snappier).")]
    public float faceTurnSpeed = 6f;

    [Header("Animation")]
    public Animator animator;
    [Tooltip("Start the stop clip when this close to the destination (metres). Roughly walkSpeed² / (2 × acceleration).")]
    public float brakeDistance = 0.5f;
    [Tooltip("Walk again only if the destination is this much farther than brakeDistance (avoids flicker).")]
    public float restartMargin = 0.3f;
    [Tooltip("Natural forward speed of the Walk clip (m/s). Tune until the feet stop sliding.")]
    public float walkClipSpeed = 1.4f;
    public string isMovingParam = "IsMoving";
    public string walkSpeedParam = "WalkSpeed";
    public string speedParam = "Speed";

    public NavMeshAgent Agent { get; private set; }
    /// <summary>True once the NPC has been placed on a NavMesh.</summary>
    public bool IsReady { get; private set; }
    public bool IsMoving => IsReady && Agent.hasPath && !Arrived;
    /// <summary>The value currently sent to the Animator's IsMoving parameter.</summary>
    public bool AnimMoving { get; private set; }
    bool Arrived => !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance + 0.05f;

    Transform faceTarget;
    Vector3 faceDirection;
    int speedHash, isMovingHash, walkSpeedHash;
    bool hasSpeedParam, hasIsMovingParam, hasWalkSpeedParam;

    void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        Agent.enabled = false;   // enabled once a NavMesh is found (scenes load additively)
        Agent.speed = walkSpeed;
        Agent.acceleration = acceleration;
        Agent.autoBraking = true;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        speedHash = Animator.StringToHash(speedParam);
        isMovingHash = Animator.StringToHash(isMovingParam);
        walkSpeedHash = Animator.StringToHash(walkSpeedParam);
    }

    IEnumerator Start()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == speedHash && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
                if (p.nameHash == isMovingHash && p.type == AnimatorControllerParameterType.Bool) hasIsMovingParam = true;
                if (p.nameHash == walkSpeedHash && p.type == AnimatorControllerParameterType.Float) hasWalkSpeedParam = true;
            }
        if (animator != null && !hasIsMovingParam)
            Debug.LogWarning($"[NPCMotor] {name}: Animator has no '{isMovingParam}' bool. Run 'FarmSide/NPC/Build NPC Prefab'.");

        // Wait until a NavMesh exists under the NPC, then snap onto it.
        bool warned = false;
        float waited = 0f;
        NavMeshHit hit;
        while (!NavMesh.SamplePosition(transform.position, out hit, 3f, NavMesh.AllAreas))
        {
            waited += 0.2f;
            if (!warned && waited > 10f)
            {
                Debug.LogWarning($"[NPCMotor] {name}: no NavMesh within 3 m of {transform.position} after 10 s. Is the floor baked?");
                warned = true;
            }
            yield return new WaitForSeconds(0.2f);
        }
        Agent.enabled = true;
        Agent.Warp(hit.position);
        IsReady = true;
        Debug.Log($"[NPCMotor] {name}: on NavMesh at {hit.position}.");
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

        UpdateAnimator();

        // While walking the agent steers the body; while standing we turn manually.
        bool moving = IsMoving;
        Agent.updateRotation = moving;
        if (moving) return;

        Vector3 dir = faceTarget != null ? faceTarget.position - transform.position : faceDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), faceTurnSpeed * Time.deltaTime);
    }

    void UpdateAnimator()
    {
        if (animator == null) return;
        float speed = Agent.velocity.magnitude;

        // IsMoving with hysteresis: on when the goal is clearly ahead, off inside brakeDistance.
        if (Agent.pathPending)
        {
            // keep the previous value while a new path is being computed (repaths every 0.25 s)
        }
        else if (!Agent.hasPath || Agent.isStopped)
        {
            AnimMoving = false;
        }
        else
        {
            float remaining = Agent.remainingDistance;
            if (AnimMoving && remaining <= brakeDistance) AnimMoving = false;
            else if (!AnimMoving && remaining > brakeDistance + restartMargin) AnimMoving = true;
        }

        if (hasIsMovingParam) animator.SetBool(isMovingHash, AnimMoving);
        if (hasSpeedParam) animator.SetFloat(speedHash, speed);
        if (hasWalkSpeedParam)
            animator.SetFloat(walkSpeedHash, walkClipSpeed > 0.01f ? Mathf.Clamp(speed / walkClipSpeed, 0.6f, 1.4f) : 1f);
    }
}
