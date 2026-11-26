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

    [Header("Pitch (tilt toward the player's head)")]
    [Tooltip("Tip the canvas up / down by the elevation of the player's head above / below the text, so it stays readable from above or below. " +
             "The horizontal facing is unchanged. Off = always upright. Not used while the caption is in the sky (it already faces the eyes).")]
    public bool tiltToHead = true;
    [Tooltip("Largest upward lean (degrees): the head is above the text and the canvas turns its face up.")]
    [Range(0f, 80f)] public float maxPitchUp = FarmSide.Story.SubtitleTilt.DefaultMaxUp;
    [Tooltip("Largest downward lean (degrees): the head is below the text.")]
    [Range(0f, 80f)] public float maxPitchDown = FarmSide.Story.SubtitleTilt.DefaultMaxDown;
    [Tooltip("How quickly the pitch follows the head (higher = faster, 0 = no smoothing).")]
    public float pitchFollowSpeed = FarmSide.Story.SubtitleTilt.DefaultFollowSpeed;

    [Header("Q3: sky (stargazing)")]
    [Tooltip("While the player lies on PlayerAnchor_Stargaze (or after 'subtitle sky') each sentence appears up where they look: " +
             "the head's heading raised by this angle (degrees, 0-80), fixed in the world. Same canvas = same colour / font / size.")]
    [Range(0f, 80f)] public float skyPitch = FarmSide.Story.SubtitleSpotRules.DefaultPitch;
    [Tooltip("Metres from the eyes (the inner voice uses 1.4).")]
    [Min(0.3f)] public float skyDistance = 1.4f;
    [Tooltip("Metres up along the caption from the sky point (the inner voice sits 0.15 m below the view centre).")]
    public float skyLift = 0.1f;
    [Tooltip("Extra metres up while the player's inner voice is on screen, so the two never overlap.")]
    public float skyStagger = 0.3f;

    Transform cam;
    bool detached, inSky;
    FarmSide.Story.ISubtitleSpotActor spotActor;
    Vector3 baseScale;
    float scaleFactor = 1f;
    float pitch;   // current smoothed pitch (degrees, + = canvas face turned up)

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
        inSky = TrySky(out var pos, out var rot);
        if (inSky)
        {
            transform.SetPositionAndRotation(pos, rot);
            UpdateScale(true);
            ApplyPitch(true);
            UpdateFloor();
            return;
        }
        if (!TryGetTarget(out pos, out rot)) return;
        transform.SetPositionAndRotation(pos, rot);
        UpdateScale(true);
        ApplyPitch(true);
        UpdateFloor();
    }

    void LateUpdate()
    {
        if (owner == null) { Destroy(gameObject); return; }   // the NPC was destroyed
        if (mode == Mode.FollowAround && !inSky && TryGetTarget(out var pos, out var rot))
        {
            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, pos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, k);
        }
        UpdateScale(false);
        ApplyPitch(false);
        UpdateFloor();
    }

    void Detach()
    {
        if (detached) return;
        transform.SetParent(null, true);   // keep world scale; moved only by this script from now on
        detached = true;
    }

    /// <summary>
    /// Q3: the sky spot, when her subtitles go there (SubtitleSpotRules.Resolve: script override, else the stargaze anchor).
    /// Fixed for the whole sentence like the inner voice; faces the eyes.
    /// </summary>
    bool TrySky(out Vector3 pos, out Quaternion rot)
    {
        pos = default;
        rot = Quaternion.identity;
        if (owner == null) return false;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        if (spotActor == null) spotActor = owner.GetComponentInParent<FarmSide.Story.ISubtitleSpotActor>();
        var wanted = spotActor != null ? spotActor.SubtitleMode : FarmSide.Story.SubtitleMode.Auto;
        if (FarmSide.Story.SubtitleSpotRules.Resolve(wanted, FarmSide.Story.Runtime.PlayerAnchorController.ActiveName, cam != null)
            != FarmSide.Story.SubtitleSpot.Sky) return false;

        Vector3 dir = FarmSide.Story.SubtitleSpotRules.SkyDirection(cam.forward, cam.up, skyPitch);
        rot = Quaternion.LookRotation(dir, Vector3.up);   // faces away from the eyes = reads correctly
        bool voice = PlayerVoiceSubtitle.Exists && PlayerVoiceSubtitle.Instance.Showing;
        pos = cam.position + dir * skyDistance + rot * Vector3.up * FarmSide.Story.SubtitleSpotRules.Lift(skyLift, skyStagger, voice);
        return true;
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

    // U-A: keep the heading (yaw) the canvas already has and only change its pitch toward the head (SubtitleTilt, tested).
    void ApplyPitch(bool snap)
    {
        if (!detached) return;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        float target = 0f;
        if (tiltToHead && !inSky && cam != null)
            target = FarmSide.Story.SubtitleTilt.Elevation(transform.position, cam.position, maxPitchDown, maxPitchUp);
        pitch = FarmSide.Story.SubtitleTilt.Smooth(pitch, target, pitchFollowSpeed, Time.deltaTime, snap);
        if (Mathf.Abs(pitch) < 0.01f && Mathf.Abs(target) < 0.01f) pitch = 0f;
        if (inSky) return;   // the sky caption is oriented by TrySky
        transform.rotation = FarmSide.Story.SubtitleTilt.Rotation(transform.eulerAngles.y, pitch);
    }

    // FloorOverride is in canvas pixels below the text's bottom edge.
    void UpdateFloor()
    {
        if (player == null || owner == null) return;
        if (!lettersFallToGround || inSky) { player.FloorOverride = null; return; }   // Q3: in the sky the style's own short drop
        float scale = transform.lossyScale.y;
        if (scale < 1e-6f) return;
        // U-A: the letters fall along the tilted canvas, so the fall is longer by 1 / cos(pitch) to still reach the ground
        player.FloorOverride = -(transform.position.y - owner.position.y) / scale * FarmSide.Story.SubtitleTilt.FallCompensation(pitch);
    }
}
