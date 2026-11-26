using FarmSide.Story;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// N1: the only place where an NPC body is moved by a teleport. Every Warp / SetPositionAndRotation that is not walking goes
/// through here with a <see cref="WarpReason"/>. A reason outside the whitelist (see <see cref="WarpRules"/>) logs an error in
/// development builds and is still executed (the game must not crash); release builds execute silently.
/// Normal walking (root motion, personal-space push-out, link end) is not a teleport and does not come here.
/// </summary>
public static class NpcTeleport
{
    /// <summary>Frame of the last teleport (NPCMotor's jump detector ignores that frame).</summary>
    public static int LastWarpFrame { get; private set; } = -100;

    public static bool WarpedRecently => Time.frameCount - LastWarpFrame <= 1;

    /// <summary>Teleport the (first) NPC.</summary>
    public static bool Warp(Vector3 pos, Quaternion rot, WarpReason reason)
    {
        var motor = NPCMotor.Primary;
        if (motor == null)
        {
            Report(null, pos, reason, "no NPCMotor");
            return false;
        }
        return Warp(motor.transform, motor.Agent, pos, rot, reason);
    }

    /// <summary>Teleport the body of this motor.</summary>
    public static bool Warp(NPCMotor motor, Vector3 pos, Quaternion rot, WarpReason reason) =>
        Warp(motor.transform, motor.Agent, pos, rot, reason);

    /// <summary>
    /// Teleport any NPC body. The agent (may be null / disabled) is warped first so it does not drag the transform back.
    /// </summary>
    public static bool Warp(Transform body, NavMeshAgent agent, Vector3 pos, Quaternion rot, WarpReason reason)
    {
        if (body == null) return false;
        if (body.TryGetComponent<NPCMotor>(out var motor)) motor.ResetTraversalForWarp();
        Report(body, pos, reason, null);
        if (agent != null && agent.isActiveAndEnabled) agent.Warp(pos);
        body.SetPositionAndRotation(pos, rot);
        LastWarpFrame = Time.frameCount;
        return true;
    }

    static void Report(Transform body, Vector3 pos, WarpReason reason, string problem)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        string from = body != null ? body.position.ToString("F1") : "?";
        string dist = body != null ? Vector3.Distance(body.position, pos).ToString("0.0") : "?";
        string name = body != null ? body.name : "NPC";
        if (WarpRules.IsViolation(reason))
            Debug.LogError($"[NpcTeleport] {name}: warp with reason '{reason}' is not on the whitelist ({from} -> {pos:F1}, {dist} m). Pass a WarpReason from the whitelist.", body);
        else
            Debug.Log($"[NpcTeleport] {name}: {reason} {from} -> {pos:F1} ({dist} m){(problem != null ? " " + problem : "")}", body);
#endif
    }
}
