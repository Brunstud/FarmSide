using UnityEngine;

// A lease belongs to one motor. Switching door, stopping or warping releases only that lease.
public sealed class NpcDoorOpener
{
    NPCDoorSensor held;
    Transform requester;

    public bool Request(NPCDoorSensor door, Transform who)
    {
        if (held == door && held && requester == who && door.allowNpcOpening) return true;
        ReleaseAll();
        if (!door || !door.RequestOpen(who)) return false;
        held = door;
        requester = who;
        return true;
    }

    public void ReleaseAll()
    {
        if (held != null) held.ReleaseOpen(requester);
        held = null;
        requester = null;
    }
}
