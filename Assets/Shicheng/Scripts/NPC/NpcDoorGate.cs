using FarmSide.Story;
using UnityEngine;
using UnityEngine.AI;

// One crossing at a time. The story destination lives on the motor throughout both internal legs.
public sealed class NpcDoorGate
{
    readonly NpcDoorOpener opener = new NpcDoorOpener();
    public DoorTraversalPortal Portal { get; private set; }
    public bool Holding { get; private set; }
    public bool ApproachActive => Portal != null && engaged;
    public bool Pending => Portal != null;
    bool engaged, crossing, entered, exited, granted;
    int side;
    float tail;
    Vector3 entryEnd;
    public string WaitReason { get; private set; }
    Transform Entry => side > 0 ? Portal.sideA : Portal.sideB;
    Transform Exit => side > 0 ? Portal.sideB : Portal.sideA;
    bool Guided => Portal.confirmed && Entry && Exit;
    NPCMotor owner;

    public void Reset()
    {
        if (engaged) Log("OpenRequestReleased");
        opener.ReleaseAll();
        Portal = null;
        engaged = crossing = entered = exited = granted = Holding = false;
        WaitReason = null;
    }

    public void Inspect(NPCMotor motor, Vector3[] corners, int n)
    {
        owner = motor;
        if (engaged) return;
        Vector3 start = motor.transform.position;
        float length = 0f;
        for (int i = 0; i < n; i++) length += Vector3.Distance(i == 0 ? start : corners[i - 1], corners[i]);
        float nearest = float.PositiveInfinity;
        Portal = null;
        foreach (var p in DoorTraversalPortal.All)
        {
            if (!p.Crosses(start, corners, n, out float distance, out int from) || distance >= nearest) continue;
            Portal = p;
            side = from;
            nearest = distance;
            tail = length - distance;
        }
        if (Portal) Log("PathDetected");
    }

    // An active NavMeshLink owner is authoritative even if the current path no longer contains its start.
    public bool BindLink(NPCMotor motor, OffMeshLinkData data)
    {
        owner = motor;
        foreach (var p in DoorTraversalPortal.All)
        {
            if (!p.link || data.owner != p.link) continue;
            if (Portal != p || !engaged)
            {
                Reset();
                Portal = p;
                side = p.Depth(data.endPos) < 0f ? 1 : -1;
                Log("PathDetected");
                Engage();
            }
            crossing = true;
            return true;
        }
        return false;
    }

    void Engage()
    {
        engaged = true;
        if (opener.Request(Portal.Sensor, owner.transform)) Log("OpenRequested");
    }

    public bool Retry()
    {
        if (!Portal || !engaged || owner.Agent.isOnOffMeshLink) return false;
        // Inside the throat, keep the exit leg and lease; reversing through a moving leaf is unsafe.
        if (entered || Portal.Depth(owner.transform.position) * side <= owner.Agent.radius)
        {
            crossing = true;
            return !Guided || owner.InternalLeg(Exit.position, out _);
        }
        crossing = false;
        return Guided && owner.InternalLeg(Entry.position, out entryEnd, Portal);
    }

    public void Tick(float remaining, float speed, bool onLink)
    {
        Holding = false;
        WaitReason = null;
        if (!Portal) return;
        Vector3 pos = owner.transform.position;
        var t = owner.tuning;
        var sensor = Portal.Sensor;
        float depth = Portal.Depth(pos) * side;
        float radius = owner.TransitRadius;
        if (!engaged)
        {
            float delay = sensor && NPCDoorSensor.ChaseMode ? NPCDoorSensor.ChaseOpenDelay : 0f;
            float reach = NpcDoorMath.PreOpenDistance(speed, (sensor ? sensor.openSeconds : 0.7f) + delay,
                                                      t.doorPreOpenDistance, radius + Mathf.Min(1f, owner.brakeDistance));
            if (remaining - tail > reach && !onLink) return;
            Engage();
            if (Guided && !onLink && depth > 0.02f &&
                (depth > Portal.Depth(Entry.position) * side + 0.12f ||
                 Mathf.Abs(Portal.Lateral(pos)) > t.doorLateralTolerance))
            {
                if (!owner.InternalLeg(Entry.position, out entryEnd, Portal))
                {
                    Hold("入口路径暂不可达");
                    return;
                }
                Log($"Approach target={entryEnd:F2}");
            }
            else
            {
                crossing = true;
                if (Guided && !onLink && !owner.InternalLeg(Exit.position, out _))
                {
                    Hold("出口路径暂不可达");
                    return;
                }
            }
        }
        if (!sensor || !opener.Request(sensor, owner.transform)) { Hold("门绑定或 NPC 权限"); return; }

        if (!crossing)
        {
            if (Guided)
            {
                // The agent ends this leg at the sampled position, which can be off the authored centreline.
                if (remaining > 0.32f || (pos - entryEnd).sqrMagnitude > 0.32f * 0.32f) return;
                Log("ApproachReached");
                if (!owner.InternalLeg(Exit.position, out _))
                {
                    Hold("出口路径暂不可达");
                    return;
                }
            }
            crossing = true;
        }

        if (depth < -0.02f && !exited) { exited = true; Log("ExitedDoorway"); }
        if (exited && !Portal.ContainsBody(pos, radius) && !onLink)
        {
            Log("BodyCleared");
            Reset();
            owner.ResumeDestination();
            return;
        }
        // Player standing inside the doorway ahead of her: wait outside without pushing.
        if (!exited && owner.IsPlayerBlockingPortal(Portal, side))
        {
            Hold("玩家在门口");
            return;
        }
        // Wait for the leaf before entering its sweep. The motor checks clearance along each actual step.
        if (depth > Portal.swingDepth + radius + 0.12f && !onLink) return;
        if (!sensor.StableForPassage) { Hold(sensor.IsGrabbed ? "玩家抓门" : "等待开度"); return; }
    }

    public bool AllowsStep(Vector3 from, Vector3 to)
    {
        if (!Portal || !engaged) return true;
        if (Holding) return false;
        float before = Portal.Depth(from) * side;
        float after = Portal.Depth(to) * side;
        if (after >= before || after > owner.TransitRadius + 0.05f) return true;
        return Portal.Sensor && Portal.Sensor.StableForPassage;
    }

    public void Moved(Vector3 pos)
    {
        if (!ApproachActive || !crossing) return;
        float depth = Portal.Depth(pos) * side;
        if (!granted && Portal.ContainsBody(pos, owner.TransitRadius) && Portal.Sensor && Portal.Sensor.StableForPassage)
        { granted = true; Log("ClearanceGranted"); }
        if (!entered && depth <= owner.TransitRadius)
        { entered = true; Log("EnteredDoorway"); }
    }

    void Hold(string reason) { Holding = true; WaitReason = reason; }
    public void Log(string message)
    {
        if (owner && owner.tuning.logDoorTraversal && Portal)
            Debug.Log($"[Door] {Time.time:F2} {message} {Portal.sensorPath} phase={(crossing ? "Traversing" : engaged ? "Approach" : "Detected")} side={side} d={Portal.Depth(owner.transform.position):F2} lateral={Portal.Lateral(owner.transform.position):F2} angle={Portal.Sensor?.ActualAngle:F1} grabbed={Portal.Sensor?.IsGrabbed} allowed={Portal.Sensor?.allowNpcOpening} {owner.DoorDiagnostics}", owner);
    }
}
