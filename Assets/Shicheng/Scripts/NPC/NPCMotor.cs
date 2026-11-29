using System.Collections;
using FarmSide.Story;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Body layer of the NPC. Plans paths with a NavMeshAgent, drives the locomotion Animator
/// (Idle -> StartWalk -> Walk -> StopWalk -> Idle) and turns to face a target when standing still.
/// Behaviour scripts (follow player now, schedules later) only call this public API.
///
/// Root motion mode (default, useRootMotion = true):
///   The agent only plans the path and gives the steering direction. The body is moved by the
///   animation's own root motion (via NPCRootMotionRelay on the Animator object), clamped to the
///   NavMesh. Feet therefore never slide, and start / stop distances are those of the clips.
///   Idle has its root XZ baked into the pose, so standing never drifts.
/// Fallback (useRootMotion = false): the agent moves the body and the Walk playback rate follows its speed.
///
/// Animator parameters (missing ones are skipped):
///   IsMoving  (bool)  start/walk part of the cycle. Goes false inside brakeDistance of a goal that
///                     has stopped moving, or when overrunning a moving goal.
///   WalkSpeed (float) Walk playback rate (slower when close, faster when far behind).
///   Speed     (float) measured horizontal speed in m/s (debug / blend trees).
///   IsRunning (bool)  P0: gait Run and far enough from the goal (Walk &lt;-&gt; Run transitions).
///   RunSpeed  (float) P0: Run playback rate (0.8-1.25). With root motion this alone sets the running speed.
///   Added by FarmSide/Tools/Build/NPC/Add Run To Locomotion Animator; without them SetGait(Run) walks (warned once).
///   IsJogging (bool) / JogSpeed (float) D3-B: gait Jog (chase tiers 1-3). Added by Add Jog To Locomotion Animator;
///                     without them Jog plays the Run state at the jog rate (warned once).
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class NPCMotor : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("Root motion moves the body (no foot sliding). Off = the NavMeshAgent moves it (fallback).")]
    public bool useRootMotion = true;
    [Tooltip("Agent speed (m/s). With root motion it only affects path planning; Build NPC Prefab sets it to the Walk clip speed.")]
    public float walkSpeed = 1.2f;
    [Tooltip("Agent acceleration, only used when root motion is off.")]
    public float acceleration = 2f;
    [Tooltip("Turn speed while walking (degrees per second).")]
    public float turnSpeed = 300f;
    [Tooltip("Turn speed while standing (higher = snappier).")]
    public float faceTurnSpeed = 6f;
    [Tooltip("If the path starts more than this many degrees away from where she faces, turn in place before walking.")]
    public float turnInPlaceAngle = 70f;

    [Header("Turning while standing (TurnLeft / TurnRight clips)")]
    [Tooltip("Start a turn animation when the thing she should face is more than this many degrees away. " +
             "Smaller offsets are covered by the head and eyes (NPCGaze), the body stays still.")]
    public float turnStartAngle = 60f;
    [Tooltip("End the turn early once she faces within this many degrees.")]
    public float turnStopAngle = 10f;
    public string turnParam = "Turn";

    [Header("Stopping")]
    [Tooltip("Distance the StopWalk clip travels. Build NPC Prefab measures it from the clip.")]
    public float brakeDistance = 0.5f;
    [Tooltip("Walk again only if the goal is this much farther than brakeDistance (avoids flicker).")]
    public float restartMargin = 0.3f;
    [Tooltip("A goal moving faster than this (m/s) is 'moving': keep walking instead of braking.")]
    public float movingGoalSpeed = 0.3f;
    [Tooltip("Even for a moving goal, stop when this close to it (prevents walking into the player).")]
    public float overrunGuard = 0.25f;

    [Header("Walk playback rate")]
    [Tooltip("Rate when the goal is close (just outside the brake zone).")]
    public float minWalkRate = 0.85f;
    [Tooltip("Rate when the goal is farDistance or more away. Root motion scales with it, so the feet still match.")]
    public float maxWalkRate = 1.05f;
    public float farDistance = 4f;
    [Tooltip("Natural forward speed of the Walk clip (m/s). Measured by Build NPC Prefab; used only when root motion is off.")]
    public float walkClipSpeed = 1.2f;
    [Tooltip("Seconds for the playback rate to follow its target (smooth, no jumps).")]
    public float rateDamping = 0.3f;

    [Header("Movement feel (M1-lite: stop at point, doors, follow)")]
    [Tooltip("One place for the final turn at a point, the door flow and the follow distance.")]
    public NpcMoveTuning tuning = new NpcMoveTuning();

    [Header("Smoothing")]
    [Tooltip("Time constant (s) smoothing the root-motion speed. Hides speed jumps where the StartWalk / Walk / StopWalk " +
             "clips meet. 0 = off. Larger = smoother but slightly more foot slip during the blend.")]
    public float rootMotionSmoothing = 0.12f;

    [Header("Animation")]
    public Animator animator;
    public string isMovingParam = "IsMoving";
    public string walkSpeedParam = "WalkSpeed";
    public string speedParam = "Speed";

    /// <summary>P0: locomotion gait. Run plays the Run state of the locomotion animator (root motion, no In Place clip).</summary>
    public enum Gait { Walk, Run, Jog }

    [Header("Running (P0)")]
    public string isRunningParam = "IsRunning";
    public string runSpeedParam = "RunSpeed";
    [Tooltip("Run playback multiplier. Root motion scales with it, so it is the running speed relative to the clip.")]
    [Range(0.8f, 1.25f)] public float runSpeed = 1f;
    [Tooltip("Closer to the goal than this (path metres), she drops from Run to Walk so the normal walk stop still lands on the goal.")]
    public float runToWalkDistance = 1.6f;
    [Tooltip("Agent speed while running (m/s). With root motion it only affects path planning; used to move the body when root motion is off.")]
    public float runAgentSpeed = 3.2f;

    public const float MinRunSpeed = 0.8f, MaxRunSpeed = 1.25f;

    /// <summary>Requested gait (Run may still show Walk near the goal, or when the animator has no Run).</summary>
    public Gait CurrentGait { get; private set; } = Gait.Walk;
    /// <summary>True while the Run state is requested from the Animator this frame.</summary>
    public bool IsRunning { get; private set; }
    /// <summary>True when the Animator has the IsRunning / RunSpeed parameters.</summary>
    public bool CanRun => hasIsRunningParam;

    int isRunningHash, runSpeedHash;
    bool hasIsRunningParam, hasRunSpeedParam, warnedNoRun;

    [Header("Jogging (D3-B)")]
    public string isJoggingParam = "IsJogging";
    public string jogSpeedParam = "JogSpeed";
    [Tooltip("Jog playback multiplier (root motion scales with it). Without a Jog state, Jog plays Run at this rate.")]
    public float jogSpeed = 1f;
    [Tooltip("Agent speed while jogging (m/s); only moves the body when root motion is off.")]
    public float jogAgentSpeed = 2.4f;

    /// <summary>D3-B: playback range the chase may use (wider than the story's 0.8-1.25 run range).</summary>
    public const float MinChaseRate = 0.6f, MaxChaseRate = 1.6f;

    /// <summary>True while the Jog state is requested from the Animator this frame.</summary>
    public bool IsJogging { get; private set; }
    /// <summary>True when the Animator has the IsJogging parameter.</summary>
    public bool CanJog => hasIsJoggingParam;

    int isJoggingHash, jogSpeedHash;
    bool hasIsJoggingParam, hasJogSpeedParam, warnedNoJog;
    float turnScale = 1f, fastToWalkOverride = -1f;

    /// <summary>D3-B: current turn speed multiplier (1 = normal).</summary>
    public float TurnSpeedScale => turnScale;

    /// <summary>
    /// D3-B chase tuning: turn speed multiplier (1 = normal) and the distance to the goal under which Run / Jog drop to
    /// Walk (&lt; 0 = <see cref="runToWalkDistance"/>). SetChaseTuning(1, -1) restores the normal values.
    /// </summary>
    public void SetChaseTuning(float turnSpeedScale, float fastToWalkDistance)
    {
        turnScale = Mathf.Clamp(turnSpeedScale, 0.1f, 2f);
        fastToWalkOverride = fastToWalkDistance;
    }

    /// <summary>D3-B: gait with a playback rate in the chase range (0.6-1.6). Walk ignores the rate.</summary>
    public void SetGaitRate(Gait gait, float rate)
    {
        rate = Mathf.Clamp(rate, MinChaseRate, MaxChaseRate);
        if (gait == Gait.Jog) jogSpeed = rate;
        else if (gait == Gait.Run) runSpeed = rate;
        SetGait(gait);
    }

    /// <summary>P0: switch gait. speed &lt;= 0 keeps the current multiplier; otherwise clamped to 0.8-1.25 (Jog: jogSpeed, else runSpeed).</summary>
    public void SetGait(Gait gait, float speed = -1f)
    {
        if (speed > 0f)
        {
            if (gait == Gait.Jog) jogSpeed = Mathf.Clamp(speed, MinRunSpeed, MaxRunSpeed);
            else runSpeed = Mathf.Clamp(speed, MinRunSpeed, MaxRunSpeed);
        }
        if (gait == CurrentGait) return;
        CurrentGait = gait;
        if (gait == Gait.Run && animator != null && parametersRead && !hasIsRunningParam && !warnedNoRun)
        {
            warnedNoRun = true;
            Debug.LogWarning($"[NPCMotor] {name}: Animator has no '{isRunningParam}' bool, so she walks. Run 'FarmSide/Tools/Build/NPC/Add Run To Locomotion Animator'.");
        }
        if (gait == Gait.Jog) WarnNoJog();
    }

    void WarnNoJog()
    {
        if (animator == null || !parametersRead || hasIsJoggingParam || warnedNoJog) return;
        warnedNoJog = true;
        Debug.LogWarning($"[NPCMotor] {name}: Animator has no '{isJoggingParam}' bool, so Jog plays Run at the jog rate. " +
                         "Import Mixamo 'Jog Forward' (not In Place) into Assets/Shicheng/Animations and run 'FarmSide/Tools/Build/NPC/Add Jog To Locomotion Animator'.");
    }

    bool parametersRead;

    public NavMeshAgent Agent { get; private set; }
    /// <summary>True once the NPC has been placed on a NavMesh.</summary>
    public bool IsReady { get; private set; }
    /// <summary>True while the NPC is walking (start / walk part of the cycle).</summary>
    public bool IsMoving => IsReady && AnimMoving;
    /// <summary>The value currently sent to the Animator's IsMoving parameter.</summary>
    public bool AnimMoving { get; private set; }
    /// <summary>Smoothed speed of the current destination (m/s); > 0 while chasing a moving target.</summary>
    public float GoalSpeed { get; private set; }
    /// <summary>Measured horizontal speed of the NPC (m/s).</summary>
    public float CurrentSpeed { get; private set; }

    Transform faceTarget;
    Vector3 faceDirection;
    bool hasFaceDirection;

    // M1-lite #009: arrival at a behaviour point (a via point never arms it).
    readonly FinalTurn finalTurn = new FinalTurn();
    bool arrivalArmed, viaGoal, forceControlledTurn;
    // Arrival latch (anti ping-pong): she braked once for the current behaviour point; count automatic restarts.
    bool brakedOnce, arrivalSettledLogged;
    int arrivalRestarts;
    string goalLabel = "";
    // A static goal (behaviour point): its destination jump on GoTo is not "a moving goal" for this long (s).
    float goalSettleUntil, lastDestinationTime;
    // Braked past the brake point (remaining < brakeDistance at brake start): stop dead, no root motion from the stop clip.
    bool hardStop;
    public const float GoalSettleSeconds = 1f, DestinationJitter = 0.05f;
    float clipTurnTime;
    readonly NpcDoorGate doorGate = new NpcDoorGate();
    float restartMarginOverride = -1f;

    // N1: the active motors; NpcTeleport.Warp without a motor moves the first one.
    static readonly System.Collections.Generic.List<NPCMotor> instances = new System.Collections.Generic.List<NPCMotor>();
    internal static NPCMotor Primary
    {
        get
        {
            for (int i = 0; i < instances.Count; i++) if (instances[i] != null) return instances[i];
            return null;
        }
    }

    void OnEnable() { if (!instances.Contains(this)) instances.Add(this); }

    void OnDisable()
    {
        instances.Remove(this);
        doorGate.Reset();   // N1: give back any raised door range
    }
    int speedHash, isMovingHash, walkSpeedHash, turnHash;
    bool hasSpeedParam, hasIsMovingParam, hasWalkSpeedParam, hasTurnParam;
    int currentTurn;   // -1 turning left, +1 turning right, 0 not turning
    bool turningInPlace;
    float targetRate = 1f, smoothedRootSpeed;
    bool traversingLink;
    Vector3 linkEnd;

    /// <summary>True while walking across a NavMeshLink / OffMeshLink.</summary>
    public bool IsOnLink => traversingLink;

    [Header("NavMesh links")]
    [Tooltip("Minimum speed on a link as a fraction of the walk clip speed (keeps her moving if root motion is tiny).")]
    public float minLinkSpeedFactor = 0.6f;

    [Header("Personal space (player)")]
    [Tooltip("Never move closer than this to the player (horizontal metres). Applies to every behaviour.")]
    public float personalSpace = 0.7f;
    [Tooltip("If the player's capsule still ends up inside hers (e.g. leaning in VR), she steps aside so the " +
             "player can never get stuck. Extra gap left after stepping aside (metres).")]
    public float pushOutMargin = 0.03f;

    [Header("Walking around the player")]
    [Tooltip("While she walks somewhere that is not the player, a standing player is cut out of the NavMesh " +
             "(PlayerNavObstacle), so her path goes around them instead of into them.")]
    public bool avoidPlayer = true;
    [Tooltip("Minimum radius of the hole cut around the player (metres). The NavMesh adds the agent radius; the hole " +
             "is made at least big enough that a path around it keeps personalSpace.")]
    public float playerObstacleRadius = 0.3f;
    [Tooltip("A goal farther than this from the player counts as 'not going to the player' (metres).")]
    public float playerGoalRange = 1.5f;
    [Tooltip("Blocked by the player this long (s): stop the walk cycle (no walking on the spot) until the way is clear.")]
    public float blockedPause = 0.3f;

    /// <summary>True while the player stands in her way and she is waiting (no detour yet, e.g. a blocked doorway).</summary>
    public bool IsBlockedByPlayer { get; private set; }
    float blockedTime, nextBlockedRepath;
    int obstacleVersion;
    Vector3 requestedGoal;
    bool hasRequestedGoal;

    Transform playerHead;
    CharacterController playerBody;
    CapsuleCollider bodyCollider;

    /// <summary>True when the agent can be given commands (enabled and on the NavMesh).</summary>
    bool AgentUsable => IsReady && Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh;
    internal bool CanNavigate => AgentUsable;

    /// <summary>restartMargin, or the override a behaviour set (follow uses tuning.followResumeMargin).</summary>
    public float RestartMargin => restartMarginOverride >= 0f ? restartMarginOverride : restartMargin;

    /// <summary>Behaviour hook: use this restart margin instead of <see cref="restartMargin"/> (negative = back to the default).</summary>
    public void SetRestartMargin(float margin) => restartMarginOverride = margin;
    bool resumedFromPerformance;

    internal bool ResumeAtCurrentPose()
    {
        StopAllCoroutines();
        resumedFromPerformance = true;
        var filter = new NavMeshQueryFilter { agentTypeID = Agent.agentTypeID, areaMask = Agent.areaMask };
        var position = transform.position;
        const float bindingTolerance = 0.015f;
        if (!NavMesh.SamplePosition(position, out var hit, bindingTolerance, filter) ||
            (hit.position - position).sqrMagnitude > bindingTolerance * bindingTolerance)
            return false;

        // Register at the standing pose without letting the agent move the Transform on enable.
        Agent.updatePosition = false;
        Agent.enabled = true;
        if (!Agent.isOnNavMesh)
        {
            Agent.enabled = false;
            return false;
        }
        Agent.isStopped = true;
        Agent.ResetPath();
        traversingLink = turningInPlace = hasLastDestination = hasRequestedGoal = false;
        currentTurn = 0;
        goalVelocity = Vector3.zero;
        GoalSpeed = CurrentSpeed = smoothedRootSpeed = 0f;
        faceDirection = transform.forward;
        hasFaceDirection = false;
        arrivalArmed = viaGoal = false;
        doorGate.Reset();
        ResetArrival();
        lastPosition = position;
        IsReady = true;
        enabled = true;
        return true;
    }

    Vector3 lastDestination, goalVelocity, lastPosition;
    bool hasLastDestination;

    void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        Agent.enabled = false;   // enabled once a NavMesh is found (scenes load additively)
        Agent.speed = walkSpeed;
        Agent.acceleration = acceleration;
        Agent.autoBraking = true;
        Agent.updateRotation = false;            // this script turns the body
        Agent.updatePosition = !useRootMotion;   // root motion moves the body
        // With root motion the agent's own link traversal would teleport the body; we walk links ourselves.
        Agent.autoTraverseOffMeshLink = !useRootMotion;

        if (animator == null) animator = GetComponentInChildren<Animator>();
        BindAnimator();
        speedHash = Animator.StringToHash(speedParam);
        isMovingHash = Animator.StringToHash(isMovingParam);
        walkSpeedHash = Animator.StringToHash(walkSpeedParam);
        turnHash = Animator.StringToHash(turnParam);
        isRunningHash = Animator.StringToHash(isRunningParam);
        runSpeedHash = Animator.StringToHash(runSpeedParam);
        isJoggingHash = Animator.StringToHash(isJoggingParam);
        jogSpeedHash = Animator.StringToHash(jogSpeedParam);
        lastPosition = transform.position;
    }

    void BindAnimator()
    {
        if (animator == null) return;
        if (useRootMotion)
        {
            // OnAnimatorMove is only called on the Animator's own GameObject, so relay it to us.
            var relay = animator.GetComponent<NPCRootMotionRelay>();
            if (relay == null) relay = animator.gameObject.AddComponent<NPCRootMotionRelay>();
            relay.motor = this;
            animator.applyRootMotion = true;   // "Handled by script": the relay applies it
        }
        else
        {
            animator.applyRootMotion = false;
        }
    }

    /// <summary>O1: the model was replaced (NpcOutfit). Same controller, so the parameters found in Start stay valid.</summary>
    public void RebindAnimator(Animator next)
    {
        animator = next;
        smoothedRootSpeed = 0f;
        BindAnimator();
    }

    IEnumerator Start()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == speedHash && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
                if (p.nameHash == isMovingHash && p.type == AnimatorControllerParameterType.Bool) hasIsMovingParam = true;
                if (p.nameHash == walkSpeedHash && p.type == AnimatorControllerParameterType.Float) hasWalkSpeedParam = true;
                if (p.nameHash == turnHash && p.type == AnimatorControllerParameterType.Int) hasTurnParam = true;
                if (p.nameHash == isRunningHash && p.type == AnimatorControllerParameterType.Bool) hasIsRunningParam = true;
                if (p.nameHash == runSpeedHash && p.type == AnimatorControllerParameterType.Float) hasRunSpeedParam = true;
                if (p.nameHash == isJoggingHash && p.type == AnimatorControllerParameterType.Bool) hasIsJoggingParam = true;
                if (p.nameHash == jogSpeedHash && p.type == AnimatorControllerParameterType.Float) hasJogSpeedParam = true;
            }
        parametersRead = true;
        if (CurrentGait == Gait.Jog) WarnNoJog();
        if (CurrentGait == Gait.Run && animator != null && !hasIsRunningParam && !warnedNoRun)
        {
            warnedNoRun = true;
            Debug.LogWarning($"[NPCMotor] {name}: Animator has no '{isRunningParam}' bool, so she walks. Run 'FarmSide/Tools/Build/NPC/Add Run To Locomotion Animator'.");
        }
        if (animator != null && !hasIsMovingParam)
            Debug.LogWarning($"[NPCMotor] {name}: Animator has no '{isMovingParam}' bool. Run 'FarmSide/Tools/Build/NPC/Build NPC Prefab'.");

        if (resumedFromPerformance) yield break;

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
        NpcTeleport.Warp(transform, Agent, hit.position, transform.rotation, WarpReason.Rebind);   // N1: spawn placement
        lastPosition = hit.position;
        IsReady = true;
        Debug.Log($"[NPCMotor] {name}: on NavMesh at {hit.position} (root motion {(useRootMotion ? "on" : "off")}).");
    }

    /// <summary>Walk to a world position (a moving goal such as the player). Returns false if the point is not reachable.</summary>
    public bool GoTo(Vector3 worldPos, float stopDistance = 0.1f) => GoTo(worldPos, stopDistance, false);

    [Header("Chase target (V0.2 B06)")]
    [Tooltip("Chase target only: she keeps running this long inside the overrun / blocked zone before the walk cycle stops, " +
             "so a valid capture (catchHoldSeconds) comes first and Run / Jog goes straight into Stabbing.")]
    public float chaseOverrunGrace = 0.35f;

    // B06: the current goal is the chase target (GoToMoving) — only honoured while NPCDoorSensor.ChaseMode is on
    bool forceMovingGoal;
    float overrunSince = -1f;

    /// <summary>V0.2 B06: true while the goal is the chase target (moving goal, no early brake, Run / Jog kept to the end).</summary>
    public bool ChaseMovingGoal => forceMovingGoal && NPCDoorSensor.ChaseMode;

    /// <summary>
    /// V0.2 B06: the chase target (the player's last-seen position, re-issued often). In chase mode it is always a moving goal:
    /// no brake-to-point (no Walk Stop), Run / Jog is kept up to the player. Other goals keep the normal stopping.
    /// </summary>
    public bool GoToMoving(Vector3 worldPos, float stopDistance)
    {
        bool ok = GoTo(worldPos, stopDistance, false);
        forceMovingGoal = true;
        return ok;
    }

    /// <summary>
    /// V0.2 B06: stop dead for the capture: the goal is dropped like <see cref="Stop"/>, but no stop clip carries her on (root
    /// motion is zeroed until she walks again), so the Animator can cut straight to the stab.
    /// </summary>
    public void HardStop()
    {
        Stop();
        hardStop = true;
        smoothedRootSpeed = 0f;
    }

    /// <summary>
    /// Walk to a world position. <paramref name="behaviourPoint"/> = she stops there for good (final turn, StopAtPoint);
    /// false = a moving goal or a pass-through, no final turn.
    /// </summary>
    public bool GoTo(Vector3 worldPos, float stopDistance, bool behaviourPoint)
    {
        if (behaviourPoint) hasFaceDirection = false;   // no point arrow: face only an explicit Face target
        forceMovingGoal = false;   // B06: GoToMoving sets it again after this call
        goalLabel = worldPos.ToString("F1");
        return GoToCore(worldPos, stopDistance, behaviourPoint, false);
    }

    bool GoToCore(Vector3 worldPos, float stopDistance, bool behaviourPoint, bool via)
    {
        if (!IsReady || !Agent.isActiveAndEnabled) return false;
        if (!NavMesh.SamplePosition(worldPos, out var hit, 2.5f, NavMesh.AllAreas)) return false;
        // P3: the same goal issued again must not cancel a running door_in detour; a different goal forgets the door approach.
        bool sameGoal = hasRequestedGoal && HorizontalDistance(requestedGoal, worldPos) < 0.3f;
        if (sameGoal && doorGate.ApproachActive) { Agent.stoppingDistance = stopDistance; return true; }
        if (!sameGoal) doorGate.ResetApproach();
        if (resumedFromPerformance)
        {
            var path = new NavMeshPath();
            if (!Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                return false;
            Agent.updatePosition = !useRootMotion;
        }
        // Repeating GoTo for the same goal (re-issue, follow re-path) must not restart the arrival turn.
        bool same = hasRequestedGoal && arrivalArmed == behaviourPoint && viaGoal == via && !finalTurn.Done &&
                    HorizontalDistance(requestedGoal, worldPos) < 0.3f;
        requestedGoal = worldPos;
        hasRequestedGoal = true;
        if (!same)
        {
            BeginGoal(behaviourPoint, via);
            goalSettleUntil = behaviourPoint || via ? Time.time + GoalSettleSeconds : 0f;   // never for moving goals (follow / seek)
        }
        Agent.stoppingDistance = stopDistance;
        Agent.isStopped = false;
        return Agent.SetDestination(hit.position);
    }

    /// <summary>
    /// Walk to an NPCPoint by id and, on arrival, stop and turn to its blue arrow (StopAtPoint). <paramref name="via"/> = a
    /// waypoint she passes through: no braking, no stop, no final turn (the next goal replaces it while she walks).
    /// </summary>
    public bool GoTo(string pointId, bool via = false)
    {
        if (!NPCPoint.All.TryGetValue(pointId, out var point))
        {
            Debug.LogWarning($"[NPCMotor] NPCPoint '{pointId}' not found.");
            return false;
        }
        faceTarget = null;
        forceMovingGoal = false;
        faceDirection = point.transform.forward;
        hasFaceDirection = true;
        goalLabel = pointId;
        return GoToCore(point.transform.position, 0.1f, !via, via);
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void BeginGoal(bool behaviourPoint, bool via)
    {
        arrivalArmed = behaviourPoint;
        viaGoal = via;
        ResetArrival();
    }

    /// <summary>True once she braked for the current behaviour point, stands still and counts as arrived (even if she stopped short).</summary>
    public bool ArrivalLatched { get; private set; }

    void ResetArrival()
    {
        brakedOnce = arrivalSettledLogged = ArrivalLatched = hardStop = false;
        arrivalRestarts = 0;
        finalTurn.Reset();
        forceControlledTurn = false;
        clipTurnTime = 0f;
    }

    /// <summary>Drop the current goal. With root motion the stop clip still finishes its natural last step.</summary>
    public void Stop()
    {
        AnimMoving = false;
        hasRequestedGoal = false;
        forceMovingGoal = false;
        overrunSince = -1f;
        arrivalArmed = viaGoal = false;
        ResetArrival();
        doorGate.Reset();
        IsBlockedByPlayer = false;
        blockedTime = 0f;
        if (!AgentUsable) return;   // e.g. called from OnDisable while the scene is unloading
        Agent.isStopped = true;
        Agent.ResetPath();
    }

    /// <summary>Keep facing this transform whenever the NPC is standing still. Pass null to clear.</summary>
    public void SetFaceTarget(Transform target) => faceTarget = target;

    /// <summary>
    /// B2: true while she sits / lies (NpcActor poses). The motor then neither walks, turns nor applies root motion, so the
    /// pose owner can place the body exactly (e.g. on a chair off the NavMesh).
    /// </summary>
    public bool PoseLocked { get; private set; }

    /// <summary>N2: while locked, the pose owner's clip root motion goes here (null = ignored, the body stays where it was put).</summary>
    public System.Action<Vector3, Quaternion> PoseMotion;

    /// <summary>B2: lock / unlock for a pose. Unlocking re-binds the agent to the NavMesh under the body.</summary>
    public void SetPoseLock(bool locked)
    {
        if (locked == PoseLocked) return;
        PoseLocked = locked;
        PoseMotion = null;
        if (locked)
        {
            Stop();
            ResetArrival();
            currentTurn = 0;
            turningInPlace = false;
            IsRunning = false;
            UpdatePosedAnimator();
            return;
        }
        if (Agent != null && Agent.isActiveAndEnabled)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = Agent.agentTypeID, areaMask = Agent.areaMask };
            if (NavMesh.SamplePosition(transform.position, out var hit, 1.5f, filter))
                NpcTeleport.Warp(transform, Agent, hit.position, transform.rotation, WarpReason.Rebind);   // N1: pose ended
            Agent.nextPosition = transform.position;
        }
        lastPosition = transform.position;
        faceDirection = transform.forward;
        smoothedRootSpeed = 0f;
    }

    void UpdatePosedAnimator()
    {
        AnimMoving = false;
        if (animator == null) return;
        if (hasIsMovingParam) animator.SetBool(isMovingHash, false);
        if (hasIsRunningParam) animator.SetBool(isRunningHash, false);
        if (hasTurnParam) animator.SetInteger(turnHash, 0);
        if (hasSpeedParam) animator.SetFloat(speedHash, 0f);
    }

    void Update()
    {
        if (!IsReady || !Agent.isActiveAndEnabled) return;
        if (PoseLocked) { UpdatePosedAnimator(); return; }
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        if (!resumedFromPerformance || hasRequestedGoal) ResolveOverlapWithPlayer();

        Vector3 moved = transform.position - lastPosition;
        moved.y = 0f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // N1: any position jump that did not come through NpcTeleport shows up here (finds the "flash" between rooms).
        if (moved.magnitude > 1f && !NpcTeleport.WarpedRecently)
            Debug.LogWarning($"[NpcTeleport] {name} moved {moved.magnitude:0.00} m in one frame without NpcTeleport: {lastPosition:F1} -> {transform.position:F1} (goal {goalLabel}).", this);
#endif
        CurrentSpeed = Mathf.Lerp(CurrentSpeed, moved.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
        lastPosition = transform.position;

        TrackGoal(dt);

        if (useRootMotion && UpdateLink())
        {
            // On a link: keep the walk cycle going and face along the link; the relay moves the body.
            AnimMoving = true;
            turningInPlace = false;
            Vector3 dir = linkEnd - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * turnScale * dt);
            UpdateAnimator();
            return;
        }

        TrackArrivalLog();
        UpdatePlayerObstacle();
        // C: chase mode — pause in front of a door that is not open yet (NPCDoorSensor waits 0.8 s before opening).
        WaitingAtDoor = hasRequestedGoal && NPCDoorSensor.ChaseMode && NPCDoorSensor.ShouldWait(transform.position, SteerDirection(), out _);
        if (WaitingAtDoor)
        {
            AnimMoving = false;
            UpdateRotation(dt);
            UpdateAnimator();
            return;
        }
        // M1-lite #003: normal mode - stand in front of a closed door until it is open.
        if (UpdateDoorGate())
        {
            UpdateAnimator();
            return;
        }
        UpdateMoveState(dt);
        UpdateRotation(dt);
        UpdateAnimator();
    }

    /// <summary>C: true while she pauses at a door in chase mode (NPCDoorSensor.ShouldWait).</summary>
    public bool WaitingAtDoor { get; private set; }

    /// <summary>M1-lite #003: true while she stands in front of a closed door (normal mode) until it is open.</summary>
    public bool HoldingAtDoor => doorGate.Holding;

    /// <summary>M1-lite #009: the arrival turn at a behaviour point is finished (or there is none).</summary>
    public bool FinalFacingSettled => !arrivalArmed || finalTurn.Done;

    /// <summary>M1-lite #009: horizontal distance (m) left to the goal beyond its stopping distance; 0 without a goal.</summary>
    public float FinalPositionError =>
        hasRequestedGoal ? Mathf.Max(0f, HorizontalDistance(transform.position, requestedGoal) - Agent.stoppingDistance) : 0f;

    /// <summary>M1-lite #009: standing at the point within tuning.positionTolerance and facing within tuning.angleTolerance.</summary>
    public bool AtFinalPoint => FinalFacingSettled && (FinalPositionError <= tuning.positionTolerance || ArrivalLatched);

    /// <summary>P3: she is walking to the door waypoint (door_in) before her real goal.</summary>
    public bool DoorApproachActive => doorGate.ApproachActive;

    // P3: route the way out through the waypoint of the door (door_in), or re-plan once when she is stuck at the door's side.
    void UpdateDoorApproach()
    {
        var action = doorGate.UpdateApproach(Agent, transform.position, AnimMoving && !IsBlockedByPlayer && !doorGate.Holding,
                                             tuning, Time.time, out var target);
        if (action == NpcDoorGate.ApproachAction.None) return;
        if (!NavMesh.SamplePosition(target, out var hit, 1.5f, Agent.areaMask) || !Agent.SetDestination(hit.position))
        {
            Debug.LogWarning($"[NpcDoorGate] door waypoint {target:F1} is not on the NavMesh; old behaviour kept.");
            if (action == NpcDoorGate.ApproachAction.Detour) doorGate.CancelApproach();
            return;
        }
        if (arrivalArmed || viaGoal) goalSettleUntil = Time.time + GoalSettleSeconds;   // the destination jump is not a moving goal
    }

    bool UpdateDoorGate()
    {
        if (!hasRequestedGoal) { doorGate.Reset(); return false; }
        if (Agent.pathPending) return doorGate.Holding;   // re-planning: keep waiting
        if (!Agent.hasPath) { doorGate.Reset(); return false; }
        UpdateDoorApproach();
        if (Agent.pathPending) return doorGate.Holding;
        bool standing = !AnimMoving && CurrentSpeed < FinalTurn.StandingSpeed;
        float gait = CurrentGait == Gait.Run ? runAgentSpeed * runSpeed : CurrentGait == Gait.Jog ? jogAgentSpeed * jogSpeed : 0f;
        float doorSpeed = Mathf.Max(Mathf.Max(CurrentSpeed, walkClipSpeed), gait);
        if (!doorGate.Evaluate(Agent, transform.position, RemainingToStop(), standing, brakeDistance, RestartMargin, tuning, Time.time, doorSpeed))
            return false;
        AnimMoving = false;   // the stop clip carries her to the hold distance
        turningInPlace = false;
        currentTurn = 0;
        return true;
    }

    // ---------------------------------------------------------------- personal space

    /// <summary>The player's body position: centre of the XR rig's CharacterController (not the head, which leans).</summary>
    bool TryGetPlayerPoint(out Vector3 point)
    {
        if (playerHead == null && Camera.main != null)
        {
            playerHead = Camera.main.transform;
            playerBody = playerHead.GetComponentInParent<CharacterController>();
        }
        if (playerBody != null) { point = playerBody.transform.TransformPoint(playerBody.center); return true; }
        if (playerHead != null) { point = playerHead.position; return true; }
        point = default;
        return false;
    }

    float HorizontalDistanceToPlayer(Vector3 pos)
    {
        if (!TryGetPlayerPoint(out var p)) return float.PositiveInfinity;
        Vector3 d = p - pos;
        d.y = 0f;
        return d.magnitude;
    }

    /// <summary>
    /// Personal space, but never larger than the hole around the player while it is cut: a path that goes around
    /// the hole edge must not count as walking into the player.
    /// </summary>
    float EffectivePersonalSpace => PlayerNavObstacle.Active
        ? Mathf.Min(personalSpace, PlayerNavObstacle.Radius + Agent.radius - 0.03f)
        : personalSpace;

    /// <summary>Drop a move that would bring her inside the player's personal space.</summary>
    bool BlockedByPlayer(Vector3 from, Vector3 to)
    {
        float next = HorizontalDistanceToPlayer(to);
        return next < EffectivePersonalSpace && next < HorizontalDistanceToPlayer(from);
    }

    // Her collider always stays on (the player cannot walk through her). If the two capsules overlap anyway
    // (VR lean / teleport into her), she steps aside along the NavMesh until they just touch.
    void ResolveOverlapWithPlayer()
    {
        if (traversingLink || !Agent.isOnNavMesh) return;
        if (!TryGetPlayerPoint(out var p)) return;
        if (bodyCollider == null) bodyCollider = GetComponent<CapsuleCollider>();
        float npcRadius = bodyCollider != null ? bodyCollider.radius : Agent.radius;
        float playerRadius = playerBody != null ? playerBody.radius : 0.1f;
        float contact = npcRadius + playerRadius;

        Vector3 away = transform.position - p;
        away.y = 0f;
        float d = away.magnitude;
        if (d >= contact - 0.01f) return;

        Vector3 dir = d > 0.0001f ? away / d : -transform.forward;
        Vector3 target = transform.position + dir * (contact + pushOutMargin - d);
        if (useRootMotion)
        {
            Vector3 before = transform.position;
            Agent.nextPosition = target;            // clamped onto the NavMesh (never into a wall)
            Vector3 after = Agent.nextPosition;
            // N1: a clamp that throws her far from where she asked to go would be a jump across a wall: keep her where she is.
            if (HorizontalDistance(after, before) > (target - before).magnitude + MaxClampJump) { Agent.nextPosition = before; after = before; }
            transform.position = after;
        }
        else
        {
            Agent.Move(target - transform.position);
        }
    }

    /// <summary>Start / keep / end link traversal. Returns true while on a link.</summary>
    bool UpdateLink()
    {
        if (!traversingLink)
        {
            if (!Agent.isOnOffMeshLink) return false;
            linkEnd = Agent.currentOffMeshLinkData.endPos;
            traversingLink = true;
            return true;
        }
        if (!Agent.isOnOffMeshLink)
        {
            // Path was reset mid-link (Stop / new goal): stop traversing where we are.
            traversingLink = false;
            Agent.nextPosition = transform.position;
            return false;
        }
        return true;
    }

    // Walk straight from here to the link end at root-motion speed, interpolating height.
    void TraverseLink(Vector3 delta)
    {
        float dt = Time.deltaTime;
        float step = Mathf.Max(delta.magnitude, walkClipSpeed * minLinkSpeedFactor * dt);
        Vector3 to = linkEnd - transform.position;
        // Player standing on / near the link end: wait on the link instead of walking into them.
        Vector3 next = to.magnitude <= step ? linkEnd : transform.position + to.normalized * step;
        if (BlockedByPlayer(transform.position, next)) return;

        if (to.magnitude <= step)
        {
            transform.position = linkEnd;
            Agent.CompleteOffMeshLink();
            Agent.nextPosition = linkEnd;
            traversingLink = false;
            return;
        }
        transform.position += to.normalized * step;
    }

    // Smoothed velocity of the destination: tells "chasing a walking player" apart from "going to a fixed spot".
    void TrackGoal(float dt)
    {
        if (!Agent.hasPath && !Agent.pathPending)
        {
            goalVelocity = Vector3.zero;
            GoalSpeed = 0f;
            hasLastDestination = false;
            return;
        }
        Vector3 dest = Agent.destination;
        if (!hasLastDestination || Time.time < goalSettleUntil)
        {
            // New static goal: the destination jump is not movement.
            lastDestination = dest;
            lastDestinationTime = Time.time;
            hasLastDestination = true;
            goalVelocity = Vector3.zero;
            GoalSpeed = 0f;
            return;
        }
        Vector3 delta = dest - lastDestination;
        delta.y = 0f;
        if (delta.magnitude < DestinationJitter)
        {
            // Jitter / slow drift: wait until it adds up; a destination that stays put for 0.5 s is not moving.
            if (Time.time - lastDestinationTime > 0.5f) goalVelocity = Vector3.Lerp(goalVelocity, Vector3.zero, 1f - Mathf.Exp(-4f * dt));
        }
        else
        {
            Vector3 v = delta / Mathf.Max(Time.time - lastDestinationTime, dt);
            goalVelocity = Vector3.Lerp(goalVelocity, v, 1f - Mathf.Exp(-4f * dt));
            lastDestination = dest;
            lastDestinationTime = Time.time;
        }
        GoalSpeed = goalVelocity.magnitude;
    }

    // Ask PlayerNavObstacle to cut the player out of the NavMesh while she walks to a spot that is not the player.
    // The hole is sized so that walking around its edge keeps personal space, but shrunk so her own position
    // always stays outside it (otherwise she would fall off the NavMesh).
    void UpdatePlayerObstacle()
    {
        if (!avoidPlayer || !TryGetPlayerPoint(out var p)) return;
        Vector3 toGoal = requestedGoal - p;
        toGoal.y = 0f;
        bool want = hasRequestedGoal && (Agent.hasPath || Agent.pathPending) && toGoal.magnitude > playerGoalRange;
        float radius = Mathf.Max(playerObstacleRadius, personalSpace - Agent.radius + 0.05f);
        float maxRadius = HorizontalDistanceToPlayer(transform.position) - Agent.radius - 0.08f;
        float floorY = playerBody != null ? playerBody.transform.position.y : p.y - 1.5f;
        PlayerNavObstacle.Vote(new Vector3(p.x, floorY, p.z), radius, maxRadius, want);

        // The hole appeared / changed: plan again so the path goes around it (also retried while blocked,
        // because the hole is only cut after the player has stood still for a moment).
        bool repath = PlayerNavObstacle.Version != obstacleVersion ||
                      (IsBlockedByPlayer && Time.time >= nextBlockedRepath);
        obstacleVersion = PlayerNavObstacle.Version;
        if (repath && hasRequestedGoal && AgentUsable && Agent.hasPath && !Agent.pathPending && !traversingLink)
        {
            nextBlockedRepath = Time.time + 0.5f;
            Agent.SetDestination(Agent.destination);
        }
    }

    void UpdateMoveState(float dt)
    {
        if (Agent.pathPending) return;   // keep the previous state while a new path is computed
        if (!Agent.hasPath || Agent.isStopped)
        {
            AnimMoving = false;
            turningInPlace = false;
            blockedTime = 0f;
            IsBlockedByPlayer = false;
            return;
        }

        // The player stands right in her way (the detour is not there yet, or a doorway is fully blocked):
        // stop the walk cycle instead of walking on the spot; walk on as soon as the path turns away or they move.
        Vector3 ahead = SteerDirection();
        bool blockedAhead = ahead.sqrMagnitude > 0.0001f &&
                            BlockedByPlayer(transform.position, transform.position + ahead.normalized * 0.2f);
        blockedTime = blockedAhead ? blockedTime + dt : 0f;
        bool chaseTarget = ChaseMovingGoal;
        IsBlockedByPlayer = blockedTime > (chaseTarget ? Mathf.Max(blockedPause, chaseOverrunGrace) : blockedPause);
        if (IsBlockedByPlayer)
        {
            if (chaseTarget && AnimMoving) hardStop = true;   // B06: no stop-clip slide into the player
            AnimMoving = false;
            turningInPlace = false;
            return;
        }

        float remaining = RemainingToStop();
        // A via point (waypoint) is passed, not stopped at: treat it like a moving goal (no early brake).
        // A static behaviour point is never a moving goal (its destination may jitter); follow / seek keep the speed test.
        bool detour = doorGate.ApproachActive;   // P3: walking to door_in first: treated like a via point (no braking, no arrival)
        bool staticPoint = arrivalArmed && !viaGoal && !detour;
        // B06: the chase target is always a moving goal (no early brake -> no Walk Stop before the stab)
        bool goalMoving = !staticPoint && (GoalSpeed > movingGoalSpeed || viaGoal || detour || chaseTarget);
        bool latchGoal = arrivalArmed && !viaGoal && !detour && brakedOnce;   // moving goals / via points / chase keep the plain rule
        bool walkNext;
        if (latchGoal && !AnimMoving)
        {
            // Braked for a behaviour point: never restart while the stop clip still moves her; once standing, restart only when
            // far from it and not yet restarted too often. Closer = arrived, however short she stopped.
            bool standing = CurrentSpeed < FinalTurn.StandingSpeed;
            walkNext = standing && NpcMoveMath.ShouldRestartAfterBrake(remaining, brakeDistance, RestartMargin,
                                                                       tuning.arrivalLatchExtra, arrivalRestarts, tuning.maxAutoRestarts);
            ArrivalLatched = standing && !walkNext;
        }
        else
        {
            walkNext = NpcMoveMath.NextWalking(AnimMoving, remaining, brakeDistance, RestartMargin, goalMoving, overrunGuard);
            ArrivalLatched = false;
            // B06: at the chase target, run on for chaseOverrunGrace inside the overrun zone (personal space still stops
            // the body) so the capture can cut Run / Jog straight into the stab; then stop dead (no stop-clip slide).
            if (chaseTarget && AnimMoving && !walkNext)
            {
                if (overrunSince < 0f) overrunSince = Time.time;
                if (Time.time - overrunSince < chaseOverrunGrace) walkNext = true;
                else hardStop = true;
            }
            else overrunSince = -1f;
        }

        if (AnimMoving)
        {
            // Brake early for a fixed goal so the stop clip ends on it; for a moving goal keep walking
            // unless we are about to run into it.
            if (!walkNext)
            {
                AnimMoving = false;
                if (arrivalArmed && !viaGoal && !detour)
                {
                    brakedOnce = true;
                    arrivalSettledLogged = false;
                    // Already past the brake point: the stop clip would carry her over the goal, so stand dead (see ApplyRootMotion).
                    hardStop = remaining < brakeDistance - 0.3f;
                    LogArrival($"brake start remaining={remaining:0.00} restarts={arrivalRestarts} goalMoving={goalMoving} " +
                               $"GoalSpeed={GoalSpeed:0.000} viaGoal={viaGoal} arrivalArmed={arrivalArmed} hardStop={hardStop}");
                }
            }
        }
        else if (walkNext)
        {
            // Face the path first if it starts behind us, then walk.
            turningInPlace = SteerAngle() > turnInPlaceAngle;
            if (!turningInPlace)
            {
                AnimMoving = true;
                hardStop = false;
                if (latchGoal)
                {
                    arrivalRestarts++;
                    LogArrival($"RESTART remaining={remaining:0.00} restarts={arrivalRestarts}");
                }
            }
        }
        else
        {
            turningInPlace = false;
        }
    }

    void UpdateRotation(float dt)
    {
        Vector3 dir;
        if (AnimMoving)
        {
            // Walking: steer along the path (small turns while walking look natural).
            currentTurn = 0;
            forceControlledTurn = false;
            clipTurnTime = 0f;
            dir = SteerDirection();
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * turnScale * dt);
            return;
        }

        // M1-lite #009: arriving at a behaviour point: controlled turn to the final facing (never a clip spin).
        if (TryArrivalTurn(dt)) return;

        // Standing: face the path (before setting off) or the face target / point direction.
        dir = turningInPlace ? SteerDirection()
            : IsBlockedByPlayer && playerHead != null ? playerHead.position - transform.position   // waiting for them to step aside
            : faceTarget != null ? faceTarget.position - transform.position
            : hasFaceDirection && tuning.finalFacing == FinalFacing.PointForward ? faceDirection : Vector3.zero;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) { currentTurn = 0; return; }

        if (forceControlledTurn)
        {
            // A turn clip ran too long: finish with the controlled turn (shortest arc, capped speed).
            float left = Mathf.Abs(Vector3.SignedAngle(transform.forward, dir, Vector3.up));
            if (left <= tuning.angleTolerance) forceControlledTurn = false;
            else
            {
                currentTurn = 0;
                transform.rotation = Quaternion.Euler(0f, NpcMoveMath.YawStep(transform.eulerAngles.y, YawOf(dir), tuning.maxYawSpeed, dt), 0f);
                return;
            }
        }

        if (hasTurnParam && useRootMotion)
        {
            // Turn with the TurnLeft / TurnRight clips; their root rotation turns the body (ApplyRootMotion),
            // so the feet step instead of sliding. Positive angle = target is to the right.
            float angle = Vector3.SignedAngle(transform.forward, dir, Vector3.up);
            if (currentTurn == 0)
            {
                clipTurnTime = 0f;
                if (Mathf.Abs(angle) > turnStartAngle) currentTurn = angle > 0f ? 1 : -1;
            }
            else if (Mathf.Abs(angle) < turnStopAngle || Mathf.Sign(angle) != currentTurn)
            {
                currentTurn = 0;   // facing it now (or overshot): blend back to Idle
            }
            else
            {
                clipTurnTime += dt;
                if (clipTurnTime > tuning.maxClipTurnSeconds) { currentTurn = 0; forceControlledTurn = true; }   // anti-spin guard
            }
            return;
        }

        // Fallback without turn clips: rotate the body directly.
        float speed = turningInPlace ? turnSpeed * 0.75f : faceTurnSpeed;
        transform.rotation = turningInPlace
            ? Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), speed * dt)
            : Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), speed * dt);
    }

    static float YawOf(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

    /// <summary>The direction she should face when she has stopped at a behaviour point (an explicit Face target wins).</summary>
    Vector3 FinalDirection()
    {
        Vector3 d = Vector3.zero;
        if (faceTarget != null) d = faceTarget.position - transform.position;
        else if (tuning.finalFacing == FinalFacing.PointForward) { if (hasFaceDirection) d = faceDirection; }
        else if (tuning.finalFacing == FinalFacing.Player && TryGetPlayerPoint(out var p)) d = p - transform.position;
        d.y = 0f;
        return d;
    }

    /// <summary>
    /// #009 StopAtPoint: from the moment she brakes for a behaviour point (inside the brake radius) turn gradually to the
    /// final facing: shortest arc, capped speed, snap after tuning.snapAfterSeconds standing. Via points never get here.
    /// </summary>
    bool TryArrivalTurn(float dt)
    {
        if (!arrivalArmed || finalTurn.Done || !hasRequestedGoal || turningInPlace || IsBlockedByPlayer || doorGate.ApproachActive) return false;
        // The stop clip starts at brakeDistance, and she never walks again inside brakeDistance + restartMargin: that whole band counts.
        float radius = Mathf.Max(tuning.brakeRadius, brakeDistance + restartMargin + 0.3f);
        float left = Agent.hasPath ? RemainingToStop() : FinalPositionError;
        if (left > radius && !ArrivalLatched) return false;

        Vector3 dir = FinalDirection();
        if (dir.sqrMagnitude < 1e-4f) { finalTurn.Skip(); return false; }
        currentTurn = 0;
        bool standing = !AnimMoving && CurrentSpeed < FinalTurn.StandingSpeed;
        // Not standing = the stop clip still moves her: FinalTurn returns the yaw unchanged, so the path is never bent.
        float yaw = finalTurn.Step(transform.eulerAngles.y, YawOf(dir), standing, dt, tuning);
        if (standing) transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return true;
    }

    void LogArrival(string message)
    {
        if (tuning.logArrival) Debug.Log($"[NPCMotor-arrival] {name} goal={goalLabel} {message}", this);
    }

    // Debug only (tuning.logArrival): one line when she has stood still after braking for a behaviour point.
    void TrackArrivalLog()
    {
        if (!tuning.logArrival || !arrivalArmed || !brakedOnce || arrivalSettledLogged) return;
        if (AnimMoving || CurrentSpeed >= FinalTurn.StandingSpeed) return;
        arrivalSettledLogged = true;
        float remaining = Agent.hasPath ? RemainingToStop() : FinalPositionError;
        LogArrival($"standing remaining={remaining:0.00} restarts={arrivalRestarts} latched={ArrivalLatched}");
    }

    Vector3 SteerDirection()
    {
        Vector3 dir = Agent.steeringTarget - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) { dir = Agent.desiredVelocity; dir.y = 0f; }
        return dir;
    }

    /// <summary>Path distance left until the stop point (destination minus the agent's stopping distance).</summary>
    float RemainingToStop() => Mathf.Max(0f, PathRemaining() - Agent.stoppingDistance);

    readonly Vector3[] cornerBuffer = new Vector3[32];

    /// <summary>
    /// Distance along the path. remainingDistance can report Infinity on multi-corner paths (around
    /// fences / through doors), so fall back to summing the path corners.
    /// </summary>
    float PathRemaining()
    {
        float r = Agent.remainingDistance;
        if (!float.IsInfinity(r) && !float.IsNaN(r)) return r;
        int n = Agent.path.GetCornersNonAlloc(cornerBuffer);
        if (n == 0) return 0f;
        float sum = 0f;
        Vector3 prev = transform.position;
        for (int i = 0; i < n; i++) { sum += Vector3.Distance(prev, cornerBuffer[i]); prev = cornerBuffer[i]; }
        return sum;
    }

    float SteerAngle()
    {
        Vector3 dir = SteerDirection();
        return dir.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(transform.forward, dir);
    }

    void UpdateAnimator()
    {
        // P0: run while the gait asks for it and the goal is not close (the walk stop lands on the goal).
        // D3-B: Jog the same way; the chase may keep running / jogging closer to the goal (fastToWalkOverride).
        float fastToWalk = fastToWalkOverride >= 0f ? fastToWalkOverride : runToWalkDistance;
        // B06: at the chase target Run / Jog is kept to the end (straight into the stab, no Walk in between)
        bool fast = AnimMoving && !traversingLink &&
                    (ChaseMovingGoal || !Agent.hasPath || Agent.pathPending || RemainingToStop() > fastToWalk);
        bool wantRun = CurrentGait == Gait.Run && fast;
        bool wantJog = CurrentGait == Gait.Jog && fast;
        bool jogAsRun = wantJog && !hasIsJoggingParam;   // no Jog state yet: Run at the jog rate
        IsRunning = (wantRun || jogAsRun) && (hasIsRunningParam || !useRootMotion);
        IsJogging = wantJog && !jogAsRun;
        float fastRate = jogAsRun ? jogSpeed : runSpeed;
        if (!useRootMotion) Agent.speed = IsRunning ? runAgentSpeed * fastRate : IsJogging ? jogAgentSpeed * jogSpeed : walkSpeed;

        if (animator == null) return;
        if (hasIsRunningParam) animator.SetBool(isRunningHash, IsRunning);
        if (hasRunSpeedParam) animator.SetFloat(runSpeedHash, fastRate);
        if (hasIsJoggingParam) animator.SetBool(isJoggingHash, IsJogging);
        if (hasJogSpeedParam) animator.SetFloat(jogSpeedHash, jogSpeed);

        // Only update the target rate while walking toward the goal; while braking / standing keep the last
        // value, so the stop clip plays at the same rate the walk had (no slow-down-then-speed-up).
        if (AnimMoving)
        {
            if (useRootMotion)
            {
                float remaining = Agent.hasPath && !Agent.pathPending ? RemainingToStop() : farDistance;
                float t = Mathf.InverseLerp(brakeDistance + RestartMargin, farDistance, remaining);
                targetRate = Mathf.Lerp(minWalkRate, maxWalkRate, t);
            }
            else if (walkClipSpeed > 0.01f)
            {
                targetRate = Mathf.Clamp(CurrentSpeed / walkClipSpeed, 0.6f, 1.4f);
            }
        }

        if (hasIsMovingParam) animator.SetBool(isMovingHash, AnimMoving);
        if (hasSpeedParam) animator.SetFloat(speedHash, CurrentSpeed);
        if (hasWalkSpeedParam) animator.SetFloat(walkSpeedHash, targetRate, rateDamping, Time.deltaTime);
        if (hasTurnParam) animator.SetInteger(turnHash, currentTurn);
    }

    /// <summary>
    /// Called by NPCRootMotionRelay from OnAnimatorMove: move by the clip's root motion, kept on the NavMesh,
    /// and turn by the clip's root rotation (only the Turn clips have it; the others bake rotation into the pose).
    /// </summary>
    public void ApplyRootMotion(Vector3 deltaPosition, Quaternion deltaRotation)
    {
        if (!IsReady || !useRootMotion || !Agent.isActiveAndEnabled) return;
        if (PoseLocked) { PoseMotion?.Invoke(deltaPosition, deltaRotation); return; }   // B2: loops must not slide the body; N2: sit-down clips may

        if (!traversingLink)
        {
            float yaw = Mathf.DeltaAngle(0f, deltaRotation.eulerAngles.y);
            if (Mathf.Abs(yaw) > 0.0001f) transform.rotation = Quaternion.Euler(0f, yaw, 0f) * transform.rotation;
        }

        deltaPosition.y = 0f;
        if (hardStop && !AnimMoving) { deltaPosition = Vector3.zero; smoothedRootSpeed = 0f; }   // stop dead: do not let the stop clip push her past the goal

        // Smooth the speed (not the direction) so clip-to-clip speed jumps become a short ramp.
        float dt = Time.deltaTime;
        if (rootMotionSmoothing > 0.001f && dt > 1e-5f)
        {
            float raw = deltaPosition.magnitude / dt;
            smoothedRootSpeed = Mathf.Lerp(smoothedRootSpeed, raw, 1f - Mathf.Exp(-dt / rootMotionSmoothing));
            Vector3 dir = deltaPosition.sqrMagnitude > 1e-10f ? deltaPosition.normalized : transform.forward;
            deltaPosition = dir * (smoothedRootSpeed * dt);
        }

        if (traversingLink) { TraverseLink(deltaPosition); return; }
        if (BlockedByPlayer(transform.position, transform.position + deltaPosition)) deltaPosition = Vector3.zero;

        Vector3 previous = transform.position;
        Agent.nextPosition = previous + deltaPosition;   // the agent clamps it onto the NavMesh
        Vector3 next = Agent.nextPosition;
        // N1: the clamp must not throw her across a wall into the next room (a "flash"): refuse a result that is far from the step.
        if (HorizontalDistance(next, previous) > deltaPosition.magnitude + MaxClampJump)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.LogWarning($"[NpcTeleport] {name}: NavMesh clamp would move her {HorizontalDistance(next, previous):0.00} m for a {deltaPosition.magnitude:0.00} m step at {previous:F1}; refused.", this);
#endif
            Agent.nextPosition = previous;
            next = previous;
        }
        transform.position = next;
    }

    /// <summary>N1: largest extra distance (m) the NavMesh clamp may add to a step before it counts as a jump.</summary>
    const float MaxClampJump = 0.4f;
}
