using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Cuts a hole around the standing player in the NavMesh (NavMeshObstacle carving), so NPCs walking to
/// somewhere else plan their path around the player instead of walking into them.
/// Created at runtime by NPCMotor (no setup, nothing added to the player rig).
///
/// Every NPCMotor votes each frame:
///   want      = she is walking to a goal that is not the player
///   maxRadius = largest hole that still leaves her own position outside it (hole edge = radius + agent radius)
/// The hole is on when at least one NPC wants it; its radius is the wanted radius, shrunk so no NPC ends up
/// inside it. carveOnlyStationary: the hole is only cut while the player stands still.
/// </summary>
[DefaultExecutionOrder(1000)]
public class PlayerNavObstacle : MonoBehaviour
{
    const float MinRadius = 0.15f;

    static PlayerNavObstacle instance;

    /// <summary>True while the hole is switched on.</summary>
    public static bool Active => instance != null && instance.obstacle.enabled;
    /// <summary>Current hole radius (without the agent radius the NavMesh adds).</summary>
    public static float Radius => instance != null ? instance.obstacle.radius : 0f;
    /// <summary>Changes whenever the hole switches on / off or resizes (motors re-plan their path).</summary>
    public static int Version => instance != null ? instance.version : 0;

    NavMeshObstacle obstacle;
    int wantVotes, version;
    float wantedRadius, maxRadius = float.PositiveInfinity;

    /// <summary>Called by NPCMotor every frame. feet = the player's position on the floor.</summary>
    public static void Vote(Vector3 feet, float radius, float maxRadius, bool want)
    {
        if (instance == null)
        {
            var go = new GameObject("PlayerNavObstacle (runtime)");
            instance = go.AddComponent<PlayerNavObstacle>();
        }
        instance.transform.position = feet;
        if (want)
        {
            instance.wantVotes++;
            instance.wantedRadius = Mathf.Max(instance.wantedRadius, radius);
        }
        instance.maxRadius = Mathf.Min(instance.maxRadius, maxRadius);
    }

    void Awake()
    {
        obstacle = gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Capsule;
        obstacle.height = 1.8f;
        obstacle.center = new Vector3(0f, 0.9f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = true;
        obstacle.carvingMoveThreshold = 0.1f;
        obstacle.carvingTimeToStationary = 0.3f;
        obstacle.enabled = false;
    }

    // Runs after all NPCMotor.Update calls of this frame.
    void LateUpdate()
    {
        float r = Mathf.Min(wantedRadius, maxRadius);
        bool on = wantVotes > 0 && r >= MinRadius;

        if (on != obstacle.enabled)
        {
            if (on) obstacle.radius = r;
            obstacle.enabled = on;
            version++;
        }
        else if (on && (r < obstacle.radius - 0.02f || r > obstacle.radius + 0.1f))
        {
            obstacle.radius = r;   // an NPC came closer (shrink) or there is room again (grow)
            version++;
        }

        wantVotes = 0;
        wantedRadius = 0f;
        maxRadius = float.PositiveInfinity;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
