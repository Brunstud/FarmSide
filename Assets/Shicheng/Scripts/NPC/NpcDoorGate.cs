using FarmSide.Story;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// #003 (normal mode, not chase): stop in front of a door she is about to walk through, wait for it to open, then go on.
/// Owned by NPCMotor, which pauses its walk while <see cref="Evaluate"/> returns true. Reads NPCDoorSensor only through its
/// public members; never changes it. The sensor itself still opens the door when she is within its range and closes it
/// again only after she has been farther than range + 0.4 m from the leaf centre for closeDelay seconds (so never while she
/// is in the doorway or has not yet gone through).
///
/// Timeline: she brakes so that she stands ~doorHoldDistance in front of the door -> pauses doorPauseSeconds -> the sensor
/// opens the door (it starts when she comes within its range) -> she waits doorOpenWaitSeconds after it started opening
/// (and until it is fully open) -> walks on. A door that is already open (e.g. the player opened it) is not waited for.
/// </summary>
public sealed class NpcDoorGate
{
    NPCDoorSensor door;
    NPCDoorSensor passed;   // released door: ignored until she is clear of it
    float engagedAt, standingSince = -1f, openSeenAt = -1f;
    readonly Vector3[] corners = new Vector3[32];

    /// <summary>True while she waits in front of a door.</summary>
    public bool Holding => door != null;

    /// <summary>The door she waits for (null when not holding).</summary>
    public NPCDoorSensor Door => door;

    public void Reset()
    {
        door = null;
        passed = null;
        standingSince = openSeenAt = -1f;
    }

    /// <summary>A door that needs no waiting: fully open and not held by the player.</summary>
    static bool IsReady(NPCDoorSensor d) => d.State == NPCDoorSensor.DoorState.Open && !d.IsGrabbed;

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    /// <summary>
    /// Call every frame while she walks to a goal. Returns true while she should stand and wait.
    /// <paramref name="remainingToStop"/> is the path distance left to the goal; <paramref name="standing"/> true once she no longer moves.
    /// </summary>
    public bool Evaluate(NavMeshAgent agent, Vector3 position, float remainingToStop, bool standing,
                         float brakeDistance, float restartMargin, NpcMoveTuning t, float now)
    {
        if (NPCDoorSensor.ChaseMode) { Reset(); return false; }   // chase mode has its own wait (NPCDoorSensor.ShouldWait)

        if (passed != null && FlatDistance(position, passed.Center) > passed.range + 1f) passed = null;

        if (door != null) return UpdateHold(position, standing, t, now);

        var doors = NPCDoorSensor.All;
        for (int i = 0; i < doors.Count; i++)
        {
            var d = doors[i];
            if (d == null || !d.isActiveAndEnabled || d == passed) continue;
            d.Prepare();
            float hold = Mathf.Min(t.doorHoldDistance, d.range - 0.1f);
            float dist = FlatDistance(position, d.Center);
            if (dist > hold + brakeDistance + 0.1f) continue;   // start braking now so the stop clip ends at the hold distance
            if (IsReady(d)) continue;

            // She must really walk through it: the path passes the door within 0.8 m.
            int n = agent != null && agent.hasPath ? agent.path.GetCornersNonAlloc(corners) : 0;
            if (!NpcMoveMath.PathPassesNear(position, corners, n, d.Center, 0.8f, dist + 3f)) continue;

            // After the wait she must be able to start again: the goal has to be far enough behind the hold point,
            // otherwise she would stay in front of the door (or be reported as arrived there).
            float remainingAtHold = remainingToStop - Mathf.Max(0f, dist - hold);
            if (remainingAtHold <= brakeDistance + restartMargin + 0.3f) continue;

            door = d;
            engagedAt = now;
            standingSince = -1f;
            openSeenAt = -1f;
            return UpdateHold(position, standing, t, now);
        }
        return false;
    }

    bool UpdateHold(Vector3 position, bool standing, NpcMoveTuning t, float now)
    {
        if (door == null || !door.isActiveAndEnabled) { Release(); return false; }

        if (standing && standingSince < 0f) standingSince = now;
        if (openSeenAt < 0f && (door.State == NPCDoorSensor.DoorState.Opening || door.State == NPCDoorSensor.DoorState.Open))
            openSeenAt = now;

        bool paused = standingSince >= 0f && now - standingSince >= t.doorPauseSeconds;
        bool openWaited = openSeenAt >= 0f && now - openSeenAt >= t.doorOpenWaitSeconds && IsReady(door);
        // Nudge: still standing, the door never started to open (she stopped outside its range): walk on, the sensor opens it.
        bool nudge = standingSince >= 0f && openSeenAt < 0f && now - standingSince >= t.doorPauseSeconds + 1f;
        bool timedOut = now - engagedAt >= t.doorMaxHoldSeconds;

        if ((paused && openWaited) || nudge || timedOut) { Release(); return false; }
        return true;
    }

    void Release()
    {
        passed = door;
        door = null;
        standingSince = openSeenAt = -1f;
    }
}
