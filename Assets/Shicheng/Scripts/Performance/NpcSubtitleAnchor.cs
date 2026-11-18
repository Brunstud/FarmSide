using KuriSubtitle;
using UnityEngine;

/// <summary>
/// Places one world-space subtitle canvas at the NPC's chest, between her and the player, facing the player,
/// so her body never hides it. The canvas is detached from the NPC at start (it is positioned by this script).
///
/// Modes:
///   LockPerSentence (default): Place() is called when a sentence starts; the sentence then stays fixed in the
///     world (its letters fall to the ground there). The next sentence is placed toward the player again.
///   FollowAround: the canvas keeps sliding around her on a cylinder (radius around her centre), always facing you.
/// NpcLinePlayer uses two of these canvases in turn, so a falling sentence never jumps when the next one appears.
/// </summary>
public class NpcSubtitleAnchor : MonoBehaviour
{
    public enum Mode { LockPerSentence, FollowAround }

    [Tooltip("LockPerSentence: each sentence stays where it appeared. FollowAround: keeps circling to face you.")]
    public Mode mode = Mode.LockPerSentence;
    [Tooltip("The NPC root (her feet). Set by the setup menu; defaults to the original parent.")]
    public Transform owner;
    [Tooltip("The SubtitlePlayer on this canvas (used to make letters fall to the real ground).")]
    public SubtitlePlayer player;

    [Tooltip("Height of the text's bottom edge above her feet (chest ≈ 1.05 m).")]
    public float height = 1.05f;
    [Tooltip("Distance from her centre toward the player, on a horizontal circle (metres).")]
    public float radius = 0.45f;
    [Tooltip("FollowAround only: how quickly it slides around her.")]
    public float followSpeed = 6f;
    [Tooltip("Letters fall all the way to the ground under her instead of the style's fixed drop.")]
    public bool lettersFallToGround = true;

    [Header("Size by distance")]
    [Tooltip("Grow the text when the player is far away, so it stays about as readable as at referenceDistance.")]
    public bool scaleWithDistance = true;
    [Tooltip("Up to this distance (metres, player eyes to text) the text keeps its built size.")]
    public float referenceDistance = 1.6f;
    [Tooltip("Never grow more than this many times the built size.")]
    public float maxScaleFactor = 2.5f;
    [Tooltip("How quickly the size follows the distance (higher = faster).")]
    public float scaleFollowSpeed = 4f;

    Transform cam;
    bool detached;
    Vector3 baseScale;
    float scaleFactor = 1f;

    void Start()
    {
        if (owner == null) owner = transform.parent;
        Detach();
        baseScale = transform.localScale;   // world scale after detaching (built size)
        Place();
    }

    /// <summary>Snap to the spot between her and the player, facing the player. Called at each sentence start.</summary>
    public void Place()
    {
        if (!TryGetTarget(out var pos, out var rot)) return;
        transform.SetPositionAndRotation(pos, rot);
        UpdateScale(true);
        UpdateFloor();
    }

    void LateUpdate()
    {
        if (owner == null) { Destroy(gameObject); return; }   // the NPC was destroyed
        if (mode == Mode.FollowAround && TryGetTarget(out var pos, out var rot))
        {
            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, pos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, k);
        }
        UpdateScale(false);
        UpdateFloor();
    }

    void Detach()
    {
        if (detached) return;
        transform.SetParent(null, true);   // keep world scale; moved only by this script from now on
        detached = true;
    }

    bool TryGetTarget(out Vector3 pos, out Quaternion rot)
    {
        pos = default;
        rot = Quaternion.identity;
        if (owner == null) return false;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;

        Vector3 toPlayer = cam != null ? cam.position - owner.position : owner.forward;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.0001f) toPlayer = owner.forward;
        toPlayer.Normalize();

        pos = owner.position + Vector3.up * height + toPlayer * radius;
        rot = Quaternion.LookRotation(-toPlayer, Vector3.up);   // a world-space canvas reads correctly when it faces away from the viewer
        return true;
    }

    // Constant angular size beyond referenceDistance: scale = distance / referenceDistance, clamped to [1, max].
    // The canvas pivot is the text's bottom edge, so the text grows upward and never sinks into her.
    void UpdateScale(bool snap)
    {
        if (!detached || baseScale == Vector3.zero) return;
        float target = 1f;
        if (scaleWithDistance && cam != null && referenceDistance > 0.01f)
            target = Mathf.Clamp(Vector3.Distance(cam.position, transform.position) / referenceDistance, 1f, Mathf.Max(1f, maxScaleFactor));
        scaleFactor = snap ? target : Mathf.Lerp(scaleFactor, target, 1f - Mathf.Exp(-scaleFollowSpeed * Time.deltaTime));
        transform.localScale = baseScale * scaleFactor;
    }

    // FloorOverride is in canvas pixels below the text's bottom edge.
    void UpdateFloor()
    {
        if (player == null || owner == null) return;
        if (!lettersFallToGround) { player.FloorOverride = null; return; }
        float scale = transform.lossyScale.y;
        if (scale < 1e-6f) return;
        player.FloorOverride = -(transform.position.y - owner.position.y) / scale;
    }
}
