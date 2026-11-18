using UnityEngine;

/// <summary>
/// Sits on the GameObject that holds the NPC's Animator (the VRM model child).
/// Unity only calls OnAnimatorMove / OnAnimatorIK there, so this forwards them to the scripts on the parent:
///   root motion -> NPCMotor, IK -> NPCLookAtPlayer (and any other subscriber).
/// Because this script implements OnAnimatorMove, the Animator does not move the model by itself.
/// Added automatically at runtime; no need to add it by hand.
/// </summary>
[RequireComponent(typeof(Animator))]
public class NPCRootMotionRelay : MonoBehaviour
{
    public NPCMotor motor;
    public event System.Action<int> onAnimatorIK;
    Animator animator;

    void Awake() => animator = GetComponent<Animator>();

    void OnAnimatorMove()
    {
        if (motor != null && animator != null) motor.ApplyRootMotion(animator.deltaPosition, animator.deltaRotation);
    }

    void OnAnimatorIK(int layerIndex) => onAnimatorIK?.Invoke(layerIndex);
}
