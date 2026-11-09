using System.Collections.Generic;
using UnityEngine;

public class NPCPoint : MonoBehaviour
{
    public string id;
    public static readonly Dictionary<string, NPCPoint> All = new();

    void OnEnable()  => All[id] = this;
    void OnDisable() { if (All.TryGetValue(id, out var p) && p == this) All.Remove(id); }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.magenta; Gizmos.DrawSphere(transform.position, 0.15f);
        Gizmos.color = Color.blue;    Gizmos.DrawRay(transform.position, transform.forward * 0.5f);
    }
}