using FarmSide.Story;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Doors on her way (normal mode, not chase). Owned by NPCMotor, which pauses its walk while <see cref="Evaluate"/> returns true.
/// Reads NPCDoorSensor only through its public members; never changes _Shared.
///
/// N1 flow (replaces "brake in front of every door"):
///   1. Pre-open, no braking: while the path passes a door (within 0.8 m) and the path distance to it is &lt;= D_open (about 2 m,
///      <see cref="NpcDoorMath.PreOpenDistance"/>), <see cref="NpcDoorOpener"/> raises the sensor's range to D_open, so the sensor
///      opens the door early. She keeps walking. When the door is behind her (or the path changed) the range is given back.
///   2. Start gate: about to set off and the first door on the path (&lt;= tuning.doorStartGateDistance) is not opening yet:
///      stand and wait for it, at most tuning.doorStartGateSeconds (1 s), then walk anyway. Never blocks for good.
///   3. Fallback = the old hold (brake ~doorHoldDistance in front, pause, wait for the door, nudge, time-out), only for doors
///      that cannot be pre-opened: locked ones (kinematic leaf), ones the player holds (IsGrabbed). Chase mode keeps its own wait
///      (NPCDoorSensor.ShouldWait) and resets everything here.
/// A door she has passed is ignored; a door the path does not go through (0.8 m) never triggers anything.
/// </summary>
public sealed class NpcDoorGate
{
    NPCDoorSensor door;     // fallback hold: the door she waits for
    NPCDoorSensor passed;   // released fallback door: ignored until she is clear of it
    float engagedAt, standingSince = -1f, openSeenAt = -1f;
    readonly Vector3[] corners = new Vector3[32];
    int cornerCount;
    float nextCornerRefresh;

    readonly NpcDoorOpener opener = new NpcDoorOpener();
    readonly StartGateTimer startGate = new StartGateTimer();
    NPCDoorSensor startDoor, startWaived;
    bool startHolding;
    readonly System.Collections.Generic.Dictionary<NPCDoorSensor, Rigidbody> leafBodies = new System.Collections.Generic.Dictionary<NPCDoorSensor, Rigidbody>();

    /// <summary>True while she waits in front of a door (fallback hold or start gate).</summary>
    public bool Holding => door != null || startHolding;

    /// <summary>The door she waits for in the fallback hold (null when not holding).</summary>
    public NPCDoorSensor Door => door;

    public void Reset()
    {
        ResetApproach();
        door = null;
        passed = null;
        standingSince = openSeenAt = -1f;
        startDoor = startWaived = null;
        startHolding = false;
        startGate.Reset();
        cornerCount = 0;
        nextCornerRefresh = 0f;
        opener.ReleaseAll();
    }

    // ------------------------------------------------------------------ P3: door approach (via door_in)

    public enum ApproachAction { None, Detour, Resume }

    NPCDoorSensor approachDoor;          // detour in progress: walking to approachPoint
    NPCDoorSensor pathDone, stuckDone;   // doors that already got their one path detour / one stuck re-plan on this way out
    Vector3 approachPoint, savedGoal;
    float detourSince;
    readonly DoorStuckWatch stuckWatch = new DoorStuckWatch();
    readonly System.Collections.Generic.HashSet<string> warnedPoints = new System.Collections.Generic.HashSet<string>();

    /// <summary>True while she walks to the door waypoint before the real goal (the goal is not reached by being close to it).</summary>
    public bool ApproachActive => approachDoor != null;

    /// <summary>Forget the detour and the "already done" flags (new goal, stop, chase).</summary>
    public void ResetApproach()
    {
        approachDoor = pathDone = stuckDone = null;
        stuckWatch.Reset();
    }

    /// <summary>The caller could not use the waypoint (not on the NavMesh): give up this detour only.</summary>
    public void CancelApproach() => approachDoor = null;

    static DoorApproachEntry EntryFor(NpcMoveTuning t, string doorName)
    {
        var list = t.doorApproachWaypoints;
        if (list == null) return null;
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null && list[i].doorName == doorName && !string.IsNullOrEmpty(list[i].pointId)) return list[i];
        return null;
    }

    bool TryWaypoint(DoorApproachEntry entry, out Vector3 position)
    {
        position = default;
        if (NPCPoint.All.TryGetValue(entry.pointId, out var point) && point != null) { position = point.transform.position; return true; }
        if (warnedPoints.Add(entry.pointId))
            Debug.LogWarning($"[NpcDoorGate] {entry.doorName}: waypoint NPCPoint '{entry.pointId}' not found; the door is approached the old way.");
        return false;
    }

    /// <summary>
    /// P3: call every frame while she walks (after the path exists). Detour = send the agent to the waypoint first
    /// (<paramref name="target"/>); Resume = she is inside the accept radius, send it on to the original goal (<paramref name="target"/>).
    /// <paramref name="wantsToWalk"/>: the walk cycle runs and nothing holds her on purpose (door hold, player in the way).
    /// </summary>
    public ApproachAction UpdateApproach(NavMeshAgent agent, Vector3 position, bool wantsToWalk, NpcMoveTuning t, float now, out Vector3 target)
    {
        target = default;
        if (NPCDoorSensor.ChaseMode || agent == null) { ResetApproach(); return ApproachAction.None; }
        RefreshCorners(agent, now);

        if (approachDoor != null)
        {
            // Somebody re-issued a different destination: the detour is over.
            if (FlatDistance(agent.destination, approachPoint) > 0.8f) { approachDoor = null; return ApproachAction.None; }
            if (!DoorApproachMath.Reached(position, approachPoint) && now - detourSince < DoorApproachMath.DetourMaxSeconds)
                return ApproachAction.None;
            LogApproach($"{approachDoor.name}: waypoint reached (or given up), on to the goal");
            approachDoor = null;
            target = savedGoal;
            return ApproachAction.Resume;
        }

        var doors = NPCDoorSensor.All;
        NPCDoorSensor nearest = null;
        DoorApproachEntry nearestEntry = null;
        Vector3 nearestPoint = default;
        for (int i = 0; i < doors.Count; i++)
        {
            var d = doors[i];
            if (d == null || !d.isActiveAndEnabled) continue;
            var entry = EntryFor(t, d.name);
            if (entry == null) continue;
            d.Prepare();
            float away = FlatDistance(position, d.Center);
            if (pathDone == d && away > 3f) pathDone = null;     // left the door behind: the next crossing may use it again
            if (stuckDone == d && away > 3f) stuckDone = null;
            if (!TryWaypoint(entry, out var waypoint)) continue;

            // 1. By the path: she is inside and the path goes out through this door.
            float pathDistance = 0f;
            if (pathDone != d && cornerCount > 0 &&
                NpcDoorMath.PathDistanceTo(position, corners, cornerCount, d.Center, 0.8f, 30f, out pathDistance) &&
                DoorApproachMath.ShouldInsert(position, corners[cornerCount - 1], d.Center, waypoint, entry.applyWhenEntering))
            {
                pathDone = d;
                return StartDetour(d, entry, waypoint, agent, now, "path", out target);
            }
            if (away <= DoorApproachMath.StuckRadius && (nearest == null || away < FlatDistance(position, nearest.Center)))
            {
                nearest = d; nearestEntry = entry; nearestPoint = waypoint;
            }
        }

        // 2. Fallback: pressed against a door, not moving, still wants to walk -> once per way out: waypoint first, then the goal.
        bool watch = nearest != null && stuckDone != nearest && Holding == false;
        if (stuckWatch.Update(position, watch, wantsToWalk && cornerCount > 0, now))
        {
            stuckDone = nearest;
            stuckWatch.Reset();
            return StartDetour(nearest, nearestEntry, nearestPoint, agent, now, "stuck", out target);
        }
        return ApproachAction.None;
    }

    ApproachAction StartDetour(NPCDoorSensor d, DoorApproachEntry entry, Vector3 waypoint, NavMeshAgent agent, float now, string reason, out Vector3 target)
    {
        approachDoor = d;
        approachPoint = waypoint;
        savedGoal = agent.destination;
        detourSince = now;
        target = waypoint;
        LogApproach($"{d.name}: via {entry.pointId} (reason: {reason})");
        return ApproachAction.Detour;
    }

    // Development builds only. Format: [NpcDoorGate] FrontDoor: via door_in (reason: path|stuck)
    static void LogApproach(string message)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[NpcDoorGate] " + message);
#endif
    }

    /// <summary>A door that needs no waiting: fully open and not held by the player.</summary>
    static bool IsReady(NPCDoorSensor d) => d.State == NPCDoorSensor.DoorState.Open && !d.IsGrabbed;

    /// <summary>The door is already swinging / open: it will be open by the time she arrives.</summary>
    static bool IsOnItsWay(NPCDoorSensor d) =>
        d.State == NPCDoorSensor.DoorState.Opening || d.State == NPCDoorSensor.DoorState.Open;

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    /// <summary>Held by the player, or locked (a kinematic leaf that is not being animated: Yunfan's locked hinged doors).</summary>
    bool IsFallback(NPCDoorSensor d)
    {
        if (d.IsGrabbed) return true;
        if (d.State != NPCDoorSensor.DoorState.Closed) return false;
        if (!leafBodies.TryGetValue(d, out var body))
        {
            var leaf = d.doorLeaf != null ? d.doorLeaf : d.transform;
            body = leaf.GetComponent<Rigidbody>();
            leafBodies[d] = body;
        }
        return body != null && body.isKinematic;
    }

    void RefreshCorners(NavMeshAgent agent, float now)
    {
        if (now < nextCornerRefresh) return;
        nextCornerRefresh = now + 0.1f;
        cornerCount = agent != null && agent.hasPath ? agent.path.GetCornersNonAlloc(corners) : 0;
    }

    /// <summary>
    /// Call every frame while she walks to a goal. Returns true while she should stand and wait.
    /// <paramref name="remainingToStop"/> is the path distance left to the goal; <paramref name="standing"/> true once she no longer moves;
    /// <paramref name="speed"/> is her walking speed (m/s) for the pre-open distance.
    /// </summary>
    public bool Evaluate(NavMeshAgent agent, Vector3 position, float remainingToStop, bool standing,
                         float brakeDistance, float restartMargin, NpcMoveTuning t, float now, float speed)
    {
        if (NPCDoorSensor.ChaseMode) { Reset(); return false; }   // chase mode has its own wait (NPCDoorSensor.ShouldWait)

        if (passed != null && FlatDistance(position, passed.Center) > passed.range + 1f) passed = null;
        if (startWaived != null && FlatDistance(position, startWaived.Center) > t.doorStartGateDistance + 1f) startWaived = null;

        if (door != null) return UpdateHold(position, standing, t, now);

        RefreshCorners(agent, now);
        NPCDoorSensor startCandidate = null;
        float startPathDistance = 0f;

        var doors = NPCDoorSensor.All;
        for (int i = 0; i < doors.Count; i++)
        {
            var d = doors[i];
            if (d == null || !d.isActiveAndEnabled || d == passed) continue;
            d.Prepare();
            bool fallback = IsFallback(d);
            if (fallback && opener.Release(d)) Log(d, position, "preopen cancelled: door is locked / held");

            float openDistance = NpcDoorMath.PreOpenDistance(speed, d.openSeconds, t.doorPreOpenDistance);
            float hold = Mathf.Min(t.doorHoldDistance, d.range - 0.1f);
            float reach = Mathf.Max(Mathf.Max(openDistance, t.doorStartGateDistance), hold + brakeDistance + 0.1f) + 0.5f;

            // She must really walk through it: the path passes the door within 0.8 m, ahead of her.
            float pathDistance = 0f;
            bool onPath = cornerCount > 0 && NpcDoorMath.PathDistanceTo(position, corners, cornerCount, d.Center, 0.8f, reach, out pathDistance);
            if (!onPath)
            {
                if (opener.Release(d)) Log(d, position, "preopen released: door is behind her / not on the path");
                continue;
            }

            if (fallback)
            {
                // Old hold, kept as the fallback for doors that cannot be pre-opened.
                float dist = FlatDistance(position, d.Center);
                if (dist > hold + brakeDistance + 0.1f) continue;   // start braking now so the stop clip ends at the hold distance
                if (IsReady(d)) continue;

                // After the wait she must be able to start again: the goal has to be far enough behind the hold point,
                // otherwise she would stay in front of the door (or be reported as arrived there).
                float remainingAtHold = remainingToStop - Mathf.Max(0f, dist - hold);
                if (remainingAtHold <= brakeDistance + restartMargin + 0.3f) continue;

                door = d;
                engagedAt = now;
                standingSince = -1f;
                openSeenAt = -1f;
                Log(d, position, $"hold engaged (fallback: {(d.IsGrabbed ? "grabbed" : "locked")}) dist={dist:0.00} range={d.range:0.00} state={d.State}");
                return UpdateHold(position, standing, t, now);
            }

            // About to set off with this door right in front: the start gate asks it to open from where she stands.
            if (startCandidate == null && standing && pathDistance <= t.doorStartGateDistance && d != startWaived &&
                remainingToStop > pathDistance + 0.3f && !IsReady(d))
            {
                startCandidate = d;
                startPathDistance = pathDistance;
            }
            else if (pathDistance <= openDistance)
            {
                if (opener.Request(d, openDistance))
                    Log(d, position, $"preopen requested pathDist={pathDistance:0.00} dOpen={openDistance:0.00} range={opener.OriginalRange(d):0.00}->{d.range:0.00} state={d.State}");
            }
            else if (opener.Release(d)) Log(d, position, "preopen released: still far");
        }
        return UpdateStartGate(startCandidate, startPathDistance, position, t, now);
    }

    // Start gate: standing in front of the first door of the path, which is not opening yet. Waits at most t.doorStartGateSeconds.
    bool UpdateStartGate(NPCDoorSensor candidate, float pathDistance, Vector3 position, NpcMoveTuning t, float now)
    {
        if (candidate == null)
        {
            if (startHolding) Log(startDoor, position, $"start gate released: skipped (no door in the way any more) waited={startGate.Waited(now):0.00}s");
            startHolding = false;
            startDoor = null;
            startGate.Reset();
            return false;
        }

        if (startDoor != candidate) { startDoor = candidate; startGate.Reset(); }
        // From where she stands the door must open now: the sensor measures flat distance to the leaf centre.
        opener.Request(candidate, Mathf.Max(candidate.range, pathDistance + 0.3f));

        bool wasHolding = startHolding;
        float waitedBefore = startGate.Waited(now);
        bool needsWait = !IsOnItsWay(candidate);
        startHolding = startGate.Hold(needsWait, now, t.doorStartGateSeconds, out bool timedOut);
        if (startHolding)
        {
            if (!wasHolding) Log(candidate, position, $"start gate hold dist={FlatDistance(position, candidate.Center):0.00} range={candidate.range:0.00} state={candidate.State}");
            return true;
        }

        if (wasHolding || timedOut)
        {
            if (timedOut) startWaived = candidate;   // walk anyway, and do not wait for this door again
            Log(candidate, position, $"start gate released: {(timedOut ? "timedOut" : "opened")} waited={(timedOut ? t.doorStartGateSeconds : waitedBefore):0.00}s state={candidate.State}");
        }
        startDoor = null;
        return false;
    }

    bool UpdateHold(Vector3 position, bool standing, NpcMoveTuning t, float now)
    {
        if (door == null || !door.isActiveAndEnabled) { Release(position, "skipped (door gone)", now); return false; }

        if (standing && standingSince < 0f) standingSince = now;
        if (openSeenAt < 0f && (door.State == NPCDoorSensor.DoorState.Opening || door.State == NPCDoorSensor.DoorState.Open))
            openSeenAt = now;

        bool paused = standingSince >= 0f && now - standingSince >= t.doorPauseSeconds;
        bool openWaited = openSeenAt >= 0f && now - openSeenAt >= t.doorOpenWaitSeconds && IsReady(door);
        // Nudge: still standing, the door never started to open (she stopped outside its range): walk on, the sensor opens it.
        bool nudge = standingSince >= 0f && openSeenAt < 0f && now - standingSince >= t.doorPauseSeconds + 1f;
        bool timedOut = now - engagedAt >= t.doorMaxHoldSeconds;

        if (paused && openWaited) { Release(position, "opened", now); return false; }
        if (nudge) { Release(position, "skipped (nudge: door never started to open, standing outside its range?)", now); return false; }
        if (timedOut) { Release(position, "timedOut", now); return false; }
        return true;
    }

    void Release(Vector3 position, string reason, float now)
    {
        if (door != null) Log(door, position, $"hold released: {reason} waited={now - engagedAt:0.00}s dist={FlatDistance(position, door.Center):0.00} range={door.range:0.00} state={door.State}");
        passed = door;
        door = null;
        standingSince = openSeenAt = -1f;
    }

    // Development builds only: one line per event, with the door's name.
    static void Log(NPCDoorSensor d, Vector3 position, string message)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[NpcDoorGate] {(d != null ? d.name : "?")}: {message} (her distance to leaf centre {(d != null ? FlatDistance(position, d.Center) : 0f):0.00} m)");
#endif
    }
}
