using System.Collections.Generic;
using FarmSide.Story;
using Unity.AI.Navigation;
using UnityEngine;

// Authored on the NPC scene, independent of NPCPoint and all story arrival events.
// Local +Z points towards side A. Origin is at foot height on the centre of the crossing.
public sealed class DoorTraversalPortal : MonoBehaviour
{
    public string sensorPath;
    public Transform sideA, sideB;
    public bool confirmed;
    public NavMeshLink link;
    public float halfWidth = 0.6f;
    public float swingDepth = 1.12f;
    // Hatch profile: dz and rise from the centre plane to the upper ramp lip.
    public float rampHalfRun, rampHalfRise;
    public bool IsHatch => rampHalfRun > 0f;
    public Vector3 Normal => transform.forward;
    public Vector3 Center => transform.position;
    public float Depth(Vector3 p) => Vector3.Dot(p - Center, Normal);
    public float Lateral(Vector3 p) => Vector3.Dot(p - Center, transform.right);
    public float Floor(float depth) => !IsHatch ? Center.y :
        Center.y + Mathf.Clamp(depth / rampHalfRun, -1f, 1f) * rampHalfRise;

    static readonly List<DoorTraversalPortal> portals = new List<DoorTraversalPortal>();
    public static IReadOnlyList<DoorTraversalPortal> All => portals;
    void OnEnable() { if (!portals.Contains(this)) portals.Add(this); }
    void OnDisable() => portals.Remove(this);
    NPCDoorSensor sensor;
    public NPCDoorSensor Sensor
    {
        get
        {
            if (sensor != null && sensor.isActiveAndEnabled) return sensor;
            foreach (var candidate in NPCDoorSensor.All)
                if (candidate && Matches(candidate.transform)) return sensor = candidate;
            return null;
        }
    }

    public bool Matches(Transform candidate)
    {
        if (candidate == null || candidate.name != name) return false;
        return FarmSide.Story.Runtime.TeammateBridge.PathOf(candidate) == sensorPath;
    }

    public Vector3 Centerline(float depth)
    {
        var p = Center + Normal * depth;
        p.y = Floor(depth);
        return p;
    }

    public bool Crosses(Vector3 start, Vector3[] corners, int count, out float distance, out int side) =>
        NpcDoorMath.Crossing(start, corners, count, Center, Normal, halfWidth, IsHatch ? 0.38f : 0.32f,
                             out distance, out side);

    public bool ContainsBody(Vector3 feet, float radius)
    {
        float depth = Depth(feet);
        return Mathf.Abs(depth) <= swingDepth + radius && Mathf.Abs(Lateral(feet)) <= halfWidth + radius &&
               Mathf.Abs(feet.y - Floor(depth)) < 0.45f;
    }
}
