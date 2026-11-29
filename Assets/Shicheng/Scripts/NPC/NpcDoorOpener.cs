using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// N1: asks doors to open before she arrives. NPCDoorSensor (_Shared, read-only for us) opens a door when she is within its
/// public <c>range</c> field, so the opener simply raises that field while she walks towards the door (path passes it within
/// 0.8 m, path distance &lt;= D_open) and puts the original value back when she no longer needs it. Nothing in _Shared changes,
/// no scene object is added: it is a plain object owned by <see cref="NpcDoorGate"/>.
/// The sensor still decides when and how the door swings and closes it again by its own rules (range + 0.4 m, closeDelay).
/// </summary>
public sealed class NpcDoorOpener
{
    readonly Dictionary<NPCDoorSensor, float> original = new Dictionary<NPCDoorSensor, float>();
    readonly List<NPCDoorSensor> scratch = new List<NPCDoorSensor>();

    public bool IsRequested(NPCDoorSensor door) => door != null && original.ContainsKey(door);

    /// <summary>The sensor's authored range (the current one when it has not been raised).</summary>
    public float OriginalRange(NPCDoorSensor door) => original.TryGetValue(door, out float r) ? r : door.range;

    /// <summary>Raise the sensor range to at least <paramref name="radius"/>. True the first time (a new request).</summary>
    public bool Request(NPCDoorSensor door, float radius)
    {
        bool isNew = !original.ContainsKey(door);
        if (isNew) original[door] = door.range;
        door.range = Mathf.Max(original[door], radius);
        return isNew;
    }

    /// <summary>Give the authored range back. True when the door had been requested.</summary>
    public bool Release(NPCDoorSensor door)
    {
        if (door == null || !original.TryGetValue(door, out float r)) return false;
        door.range = r;
        original.Remove(door);
        return true;
    }

    public void ReleaseAll()
    {
        if (original.Count == 0) return;
        scratch.Clear();
        scratch.AddRange(original.Keys);
        foreach (var door in scratch)
        {
            if (door != null) door.range = original[door];
            original.Remove(door);
        }
    }
}
