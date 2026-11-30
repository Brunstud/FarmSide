using FarmSide.Story;
using UnityEngine;

// Fixed wall apertures in the formal additive farm layout. They stay fixed when a leaf swings.
// Positions are foot heights, matching HouseGreyboxBuilder and the serialized Outdoor/Finale roots.
public static class NpcRoutePolicy
{
    static FarmGateLock front;
    public static bool SecretCrossing(Vector3 start, Vector3[] corners, int count) =>
        Cross(start, corners, count, new Vector3(6.7f, 0, 0), Vector3.forward, 0.65f);

    static bool Cross(Vector3 from, Vector3[] corners, int count, Vector3 center, Vector3 normal, float halfWidth) =>
        NpcDoorMath.Crossing(from, corners, count, center, normal, halfWidth, 0.5f, out _, out _);

    public static string Denied(Vector3 start, Vector3[] corners, int count)
    {
        if (DoorTraversalPortal.All.Count == 0) return null;
        if (SecretCrossing(start, corners, count)) return "SecretDoor";
        if (Cross(start, corners, count, new Vector3(5.97f,-2.8f,-5.7f), Vector3.forward, 0.85f)) return "Finale";
        if (Cross(start, corners, count, new Vector3(28,0,-10), Vector3.left, 2.45f)) return "Side Outside-Only Gate";
        if (Cross(start, corners, count, new Vector3(0,0,-33), Vector3.forward, 2.95f))
        {
            if (!front)
            {
                var obj = GameObject.Find("Outdoor Structure/Locked Tunnel Gates/Front Key Gate");
                if (obj) front = obj.GetComponent<FarmGateLock>();
            }
            if (!front || !front.IsOpen || !front.Motion || !front.Motion.IsFullyOpen) return "Front Key Gate";
        }
        return null;
    }
}
