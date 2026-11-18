using UniVRM10;
using UnityEngine;

/// <summary>
/// Where the NPC looks. Behaviours decide WHAT to look at (LookAt / Clear); this only does the HOW:
///   Eyes: VRM 1.0 LookAt (Vrm10Instance), limited by the model's own eye range.
///   Head / upper body: Animator IK look-at (needs "IK Pass" on the base layer; Build NPC Prefab sets it).
/// By default she only looks while standing (onlyWhenStanding): the look fades out when she starts
/// walking and fades back in as she stops. It also fades out when the target is behind her or far away,
/// so the neck never twists backwards.
///
/// Usage from a behaviour:  gaze.LookAt(player);  ...  gaze.Clear();
/// </summary>
public class NPCGaze : MonoBehaviour
{
    [Tooltip("Animator of the VRM model. Found automatically if empty.")]
    public Animator animator;
    [Tooltip("Optional. Used by 'Only When Standing'. Found automatically if empty.")]
    public NPCMotor motor;

    [Header("When to look")]
    [Tooltip("Look only while standing / stopping, not while walking.")]
    public bool onlyWhenStanding = true;
    [Tooltip("Stop looking when the target is more than this many degrees away from where her body faces.")]
    public float maxAngle = 110f;
    [Tooltip("Stop looking when the target is farther than this (metres).")]
    public float maxDistance = 10f;
    [Tooltip("How fast the look fades in / out (per second).")]
    public float blendSpeed = 2.5f;

    [Header("Head IK")]
    [Range(0f, 1f)] public float headWeight = 0.8f;
    [Range(0f, 1f)] public float bodyWeight = 0.1f;
    [Range(0f, 1f), Tooltip("0 = unlimited, 1 = no motion. 0.5 limits the head to about ±90°.")]
    public float clampWeight = 0.5f;

    /// <summary>What she is currently told to look at (null = nothing).</summary>
    public Transform Target { get; private set; }

    Vrm10Instance vrm;
    float weight;

    /// <summary>Look at this transform (e.g. the player's camera, a stove, another character).</summary>
    public void LookAt(Transform target) => Target = target;

    /// <summary>Stop looking at anything; head and eyes return to neutral smoothly.</summary>
    public void Clear() => Target = null;

    void Start()
    {
        if (motor == null) motor = GetComponent<NPCMotor>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null) { enabled = false; return; }

        // OnAnimatorIK is only called on the Animator's own GameObject: hook into the relay there.
        var relay = animator.GetComponent<NPCRootMotionRelay>();
        if (relay == null) relay = animator.gameObject.AddComponent<NPCRootMotionRelay>();
        relay.onAnimatorIK += OnIK;

        vrm = GetComponentInChildren<Vrm10Instance>();
    }

    void Update()
    {
        weight = Mathf.MoveTowards(weight, ShouldLook() ? 1f : 0f, blendSpeed * Time.deltaTime);

        // Eyes follow the target while looking; otherwise yaw/pitch mode (eyes rest straight ahead).
        if (vrm == null) return;
        bool eyesOn = weight > 0.05f && Target != null;
        if (eyesOn) vrm.LookAtTarget = Target;
        vrm.LookAtTargetType = eyesOn
            ? VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform
            : VRM10ObjectLookAt.LookAtTargetTypes.YawPitchValue;
    }

    bool ShouldLook()
    {
        if (Target == null) return false;
        if (onlyWhenStanding && motor != null && motor.IsMoving) return false;

        Vector3 to = Target.position - transform.position;
        if (to.magnitude > maxDistance) return false;
        to.y = 0f;
        return to.sqrMagnitude < 0.0001f || Vector3.Angle(transform.forward, to) <= maxAngle;
    }

    void OnIK(int layer)
    {
        if (animator == null) return;
        if (weight <= 0f || Target == null) { animator.SetLookAtWeight(0f); return; }
        animator.SetLookAtWeight(weight, bodyWeight, headWeight, 0f, clampWeight);
        animator.SetLookAtPosition(Target.position);
    }

    void OnDestroy()
    {
        if (animator == null) return;
        var relay = animator.GetComponent<NPCRootMotionRelay>();
        if (relay != null) relay.onAnimatorIK -= OnIK;
    }
}
