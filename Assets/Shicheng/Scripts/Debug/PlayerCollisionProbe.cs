#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Editor-only debug helper. Attaches itself to the player's CharacterController when Play starts
/// and logs every collider that blocks the player (walls, door frames, lintels above the head ...),
/// with its full hierarchy path, the scene it belongs to, and the player capsule size at that moment.
/// No scene setup needed. Logs at most once every 2 s per collider. Excluded from builds.
/// </summary>
[DisallowMultipleComponent]
public class PlayerCollisionProbe : MonoBehaviour
{
    CharacterController controller;
    readonly Dictionary<Collider, float> lastLog = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Attach()
    {
        var cc = Object.FindAnyObjectByType<CharacterController>();
        if (cc == null)
        {
            Debug.Log("[PlayerProbe] No CharacterController found: the player has no collision body (teleport-only rig?).");
            return;
        }
        if (cc.GetComponent<PlayerCollisionProbe>() == null) cc.gameObject.AddComponent<PlayerCollisionProbe>();
    }

    void Start()
    {
        controller = GetComponent<CharacterController>();
        var cam = Camera.main;
        Debug.Log($"[PlayerProbe] Attached to '{name}'. Capsule height {controller.height:0.00} m, radius {controller.radius:0.00} m, " +
                  $"center y {controller.center.y:0.00}, step offset {controller.stepOffset:0.00}, skin {controller.skinWidth:0.00}. " +
                  $"Head height above rig: {(cam != null ? cam.transform.position.y - transform.position.y : -1f):0.00} m.");
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.7f) return;   // standing on the floor / ramp, not a blocker
        var col = hit.collider;
        if (col == null) return;
        if (lastLog.TryGetValue(col, out float t) && Time.time - t < 2f) return;
        lastLog[col] = Time.time;

        string where = hit.normal.y < -0.5f ? "ABOVE THE HEAD (ceiling / door lintel)" : "on the side";
        float top = transform.position.y + controller.center.y + controller.height * 0.5f;
        Debug.LogWarning($"[PlayerProbe] Blocked {where} by '{PathOf(col.transform)}' (scene '{col.gameObject.scene.name}', " +
                         $"{col.GetType().Name}{(col.isTrigger ? ", TRIGGER" : "")}) at {hit.point:F2}, normal {hit.normal:F2}. " +
                         $"Player capsule: height {controller.height:0.00} m, top at y={top:0.00}, radius {controller.radius:0.00}.",
                         col.gameObject);
    }

    static string PathOf(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
#endif
