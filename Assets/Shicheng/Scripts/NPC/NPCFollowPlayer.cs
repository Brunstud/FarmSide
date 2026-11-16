using UnityEngine;

/// <summary>
/// Test behaviour: walk towards the player, stop at a comfortable distance and face them.
/// Will be replaced by the schedule-driven brain later; it only talks to NPCMotor.
/// </summary>
[RequireComponent(typeof(NPCMotor))]
public class NPCFollowPlayer : MonoBehaviour
{
    [Tooltip("Stop this far from the player (horizontal metres).")]
    public float stopDistance = 1.5f;
    [Tooltip("Start walking again once the player is farther than this (hysteresis, avoids jitter).")]
    public float resumeDistance = 2.2f;
    public float repathInterval = 0.25f;

    NPCMotor motor;
    Transform player;
    float nextRepath;
    bool chasing;

    void Awake() => motor = GetComponent<NPCMotor>();

    void Update()
    {
        if (!motor.IsReady) return;
        if (player == null)
        {
            player = FindPlayer();
            if (player == null) return;
            motor.SetFaceTarget(player);
        }

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;

        if (!chasing && dist > resumeDistance) chasing = true;
        if (chasing && dist <= stopDistance + 0.15f) { chasing = false; motor.Stop(); }
        if (!chasing || Time.time < nextRepath || dist < 0.01f) return;
        nextRepath = Time.time + repathInterval;

        // Aim for a point stopDistance short of the player so the agent never pushes into them.
        Vector3 goal = player.position - toPlayer / dist * stopDistance;
        motor.GoTo(goal, 0.1f);
    }

    // The VR player is the head camera of the XR Origin.
    static Transform FindPlayer()
    {
        if (Camera.main != null) return Camera.main.transform;
        var tagged = GameObject.FindWithTag("Player");
        return tagged != null ? tagged.transform : null;
    }
}
