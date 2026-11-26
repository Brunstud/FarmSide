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
    public string WaitReason { get; private set; }
    Vector3 Direction => -Portal.Normal * side;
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
            return !Guided || owner.InternalLeg(Exit.position);
        crossing = false;
        return Guided && owner.InternalLeg(Entry.position, Portal);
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
                if (!owner.InternalLeg(Entry.position, Portal)) { owner.FailNavigation("entry path"); return; }
            }
            else crossing = true;
            if (Guided && crossing && !onLink && !owner.InternalLeg(Exit.position)) { owner.FailNavigation("exit path"); return; }
        }
        if (!sensor || !opener.Request(sensor, owner.transform)) { Hold("门绑定或 NPC 权限"); return; }

        if (!crossing)
        {
            if (!Guided) crossing = true;
            else
            {
                Vector3 offset = pos - Entry.position;
                if (Mathf.Abs(Vector3.Dot(offset, Portal.Normal)) > 0.32f ||
                    Mathf.Abs(Portal.Lateral(pos)) > t.doorLateralTolerance || Mathf.Abs(offset.y) > 0.22f) return;
                crossing = true;
                if (!owner.InternalLeg(Exit.position)) { owner.FailNavigation("exit path"); return; }
            }
        }

        if (depth < -0.02f && !exited) { exited = true; Log("ExitedDoorway"); }
        if (exited && !Portal.ContainsBody(pos, radius) && !onLink)
        {
            Log("BodyCleared");
            Reset();
            owner.ResumeDestination();
            return;
        }
        // Check before entering the swept volume and again on every actual step. Hatch floor follows the ramp.
        if (depth > Portal.swingDepth + radius + 0.12f && !onLink) return;
        if (!sensor.StableForPassage) { Hold(sensor.IsGrabbed ? "玩家抓门" : "等待开度"); return; }
        if (!exited && Mathf.Abs(Portal.Lateral(pos)) <= t.doorLateralTolerance &&
            Vector3.Angle(owner.transform.forward, Direction) > t.doorHeadingTolerance &&
            depth <= radius + 0.22f) { Hold("对正"); return; }
        float ahead = Mathf.Min(0.5f, Mathf.Max(0f, depth + Portal.swingDepth + radius));
        Vector3 check = pos + Direction * ahead;
        check.y += Portal.Floor(Portal.Depth(check)) - Portal.Floor(Portal.Depth(pos));
        if (!owner.ClearStep(pos, check)) { Hold("实体净空"); return; }
        if (!granted) { granted = true; Log("ClearanceGranted"); }
    }

    public Vector3 Steer(Vector3 position, Vector3 planned)
    {
        if (!ApproachActive || !crossing) return planned;
        float depth = Portal.Depth(position) * side;
        if (depth > Portal.swingDepth + 0.25f || Mathf.Abs(Portal.Lateral(position)) > Portal.halfWidth) return planned;
        float lateral = Portal.Lateral(position);
        return Direction * 0.42f - Portal.transform.right * Mathf.Clamp(lateral, -0.35f, 0.35f);
    }

    public bool AllowsStep(Vector3 from, Vector3 to)
    {
        if (!Portal || !engaged) return true;
        if (Holding) return false;
        float before = Portal.Depth(from) * side;
        float after = Portal.Depth(to) * side;
        if (after >= before || after > owner.TransitRadius + 0.05f) return true;
        if (!Portal.Sensor || !Portal.Sensor.StableForPassage) return false;
        if (before >= 0 && (Mathf.Abs(Portal.Lateral(to)) > owner.tuning.doorLateralTolerance ||
            Vector3.Angle(owner.transform.forward, Direction) > owner.tuning.doorHeadingTolerance)) return false;
        return true;
    }

    public void Moved(Vector3 pos)
    {
        if (ApproachActive && !entered && Portal.Depth(pos) * side <= owner.TransitRadius)
        { entered = true; Log("EnteredDoorway"); }
    }

    void Hold(string reason) { Holding = true; WaitReason = reason; }
    public void Log(string message)
    {
        if (owner && owner.tuning.logDoorTraversal && Portal)
            Debug.Log($"[Door] {Time.time:F2} {message} {Portal.sensorPath} side={side} d={Portal.Depth(owner.transform.position):F2} lateral={Portal.Lateral(owner.transform.position):F2} angle={Portal.Sensor?.ActualAngle:F1} grabbed={Portal.Sensor?.IsGrabbed} allowed={Portal.Sensor?.allowNpcOpening} {owner.DoorDiagnostics}", owner);
    }
}
