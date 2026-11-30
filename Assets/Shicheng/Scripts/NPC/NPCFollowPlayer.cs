using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Behaviour: follow the player and keep a distance (NPCMotor.tuning.followDistance, 3 m), facing and looking at them.
/// Distance is measured along the walking path (goes around fences / through doors).
/// M1-lite #011: the follow distance no longer comes from the talk distance (affection / control); she starts walking
/// again only followResumeMargin beyond the stop clip (hysteresis), so small player moves do not make her start and stop.
///
/// Behaviour rules (same for future behaviours such as "cook", "farm"):
///   - Only one behaviour is enabled at a time; enable/disable the component to switch.
///   - The enabled behaviour owns the motor goal, the face target and the gaze target,
///     and clears them in OnDisable.
/// NPCMotor decides when to start / stop walking (with hysteresis); NPCGaze only looks while standing.
/// </summary>
[RequireComponent(typeof(NPCMotor))]
public class NPCFollowPlayer : MonoBehaviour
{
    [Tooltip("Not used for stopping any more (M1-lite): the follow distance is NPCMotor.tuning.followDistance. " +
             "NpcDirector still writes the current talk distance here.")]
    public float talkDistance = 2.8f;
    public float repathInterval = 0.25f;

    NPCMotor motor;
    NPCGaze gaze;
    Transform player;
    CharacterController rig;
    float nextRepath;
    bool warnedPartial;

    void Awake()
    {
        motor = GetComponent<NPCMotor>();
        gaze = GetComponent<NPCGaze>();
    }

    void OnEnable()
    {
        if (motor == null) motor = GetComponent<NPCMotor>();
        motor.SetRestartMargin(motor.tuning.followResumeMargin);
    }

    void OnDisable()
    {
        motor.SetRestartMargin(-1f);
        motor.SetFaceTarget(null);
        if (gaze != null) gaze.Clear();
        motor.Stop();
        player = null;
    }

    void Update()
    {
        if (!motor.IsReady) return;
        if (player == null)
        {
            player = FindPlayer();
            if (player == null) return;
            rig = player.GetComponentInParent<CharacterController>();
            motor.SetFaceTarget(player);   // turn the body to the player when standing
            if (gaze != null) gaze.LookAt(player);   // look at the player's eyes when standing
        }

        if (Time.time < nextRepath) return;
        nextRepath = Time.time + repathInterval;

        float stopDist = Mathf.Max(motor.tuning.followDistance, motor.tuning.leadMinPersonalSpace);
        if (!motor.GoTo(FeetPosition(), stopDist))
            return;   // player not above any NavMesh within 2.5 m (e.g. on a roof); keep the previous goal

        var agent = motor.Agent;
        if (!agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathPartial)
        {
            if (!warnedPartial)
            {
                Debug.LogWarning($"[NPCFollowPlayer] Player at {FeetPosition():F1} is not reachable on the NavMesh; " +
                                 "walking to the closest point instead. Check that the gate / door opening is baked (blue) in the NavMesh.", this);
                warnedPartial = true;
            }
        }
        else warnedPartial = false;
    }

    /// <summary>
    /// Where the player stands. The head is ~1.4 m above the floor, which can be closer to the floor of
    /// the storey above (e.g. standing in the cellar) and would snap the goal to the wrong floor.
    /// Use the XR Origin height (the rig root sits on the floor), else a raycast down from the head.
    /// </summary>
    Vector3 FeetPosition()
    {
        Vector3 head = player.position;
        if (rig != null) return new Vector3(head.x, rig.transform.position.y, head.z);
        if (Physics.Raycast(head, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return head + Vector3.down * 1.5f;
    }

    // The VR player is the head camera of the XR Origin.
    static Transform FindPlayer()
    {
        if (Camera.main != null) return Camera.main.transform;
        var tagged = GameObject.FindWithTag("Player");
        return tagged != null ? tagged.transform : null;
    }
}
