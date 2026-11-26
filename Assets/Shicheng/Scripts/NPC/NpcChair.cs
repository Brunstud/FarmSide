using System.Collections.Generic;
using FarmSide.Story;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// N2: added at run time to a chair (found by name) the first time it is used. Slides it along its local -forward by plain
/// Transform interpolation and always back to exactly the saved home position. While it is away from home it carries a carving
/// NavMeshObstacle (carves only while stationary) and ignores collisions with the player, so it can never block or push them.
/// </summary>
[DisallowMultipleComponent]
public sealed class NpcChair : MonoBehaviour
{
    readonly ChairSlide slide = new ChairSlide();
    Vector3 home, back;
    NavMeshObstacle obstacle;
    bool bound, returning, seatedHold;
    float returnAt, returnSeconds, returnClear;
    Transform returnBody;
    CharacterController ignored;
    readonly List<Collider> colliders = new List<Collider>();
    static readonly HashSet<string> warned = new HashSet<string>();

    public Vector3 Home => home;
    public bool Moving => slide.Moving;
    public bool AtHome => slide.AtHome;

    /// <summary>The chair (component added when needed); null with one warning when it is not in the scene.</summary>
    public static NpcChair Find(Transform direct, string chairName)
    {
        var t = direct;
        if (t == null && !string.IsNullOrEmpty(chairName))
        {
            var go = GameObject.Find(chairName);
            if (go != null) t = go.transform;
        }
        if (t == null)
        {
            if (warned.Add(chairName ?? ""))
                Debug.LogWarning($"[Seat] chair '{chairName}' not found: no chair is pulled, she just sits (SeatPoint > Furniture Name / Player Chair Name).");
            return null;
        }
        if (!t.TryGetComponent<NpcChair>(out var chair)) chair = t.gameObject.AddComponent<NpcChair>();
        chair.BindOnce();
        return chair;
    }

    void BindOnce()
    {
        if (bound) return;
        bound = true;
        home = transform.position;
        back = -transform.forward;
        back.y = 0f;
        back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
        GetComponentsInChildren(colliders);
        if (gameObject.isStatic) Debug.LogWarning($"[Seat] chair '{name}' is static; untick Static or it cannot be moved visibly.", this);
        if (GetComponent<NavMeshObstacle>() != null) return;   // the scene brought its own
        obstacle = gameObject.AddComponent<NavMeshObstacle>();
        obstacle.enabled = false;
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.carving = true;
        obstacle.carveOnlyStationary = true;
        bool any = false;
        Bounds b = default;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any) return;
        obstacle.center = transform.InverseTransformPoint(b.center);
        Vector3 size = transform.InverseTransformVector(b.size);
        obstacle.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
    }

    /// <summary>The floor behind the chair has NavMesh (room to slide out).</summary>
    public bool HasRoomBehind(float distance, NavMeshQueryFilter filter)
    {
        Vector3 p = home + back * (distance + 0.4f);
        if (!NavMesh.SamplePosition(p, out var hit, 1.2f, filter)) return false;   // the radius also covers the pivot's height
        Vector3 d = hit.position - p;
        d.y = 0f;
        return d.magnitude <= 0.4f;
    }

    /// <summary>A standing spot behind the pulled-out chair (for "she pulls it").</summary>
    public Vector3 SpotBehind(float distance) => home + back * (distance + 0.65f);

    public void SlideOut(float distance, float seconds)
    {
        returning = false;
        seatedHold = false;
        slide.Begin(distance, seconds);
        BeginAway();
    }

    public void SlideHome(float seconds)
    {
        returning = false;
        seatedHold = false;
        if (!AtHome) slide.Begin(0f, seconds);
    }

    /// <summary>
    /// She sits: the chair is pushed in only this far (metres from its home), NOT all the way, so there is room for her. It stays there while she
    /// sits (its carving obstacle is off, it still ignores the player). Getting up pulls it out again (<see cref="SlideOut"/>) and
    /// <see cref="ReturnWhenClear"/> then pushes it fully home. distance &lt;= 0 = all the way home (the old behaviour).
    /// </summary>
    public void SlideSeated(float distance, float seconds)
    {
        if (distance <= 0f) { SlideHome(seconds); return; }
        returning = false;
        seatedHold = true;
        slide.Begin(distance, seconds);
        BeginAway();
    }

    /// <summary>Slide home once neither she nor the player is in the way (or after <paramref name="timeout"/> seconds).</summary>
    public void ReturnWhenClear(Transform body, float clear, float seconds, float timeout)
    {
        if (AtHome) return;
        returning = true;
        returnBody = body;
        returnClear = clear;
        returnSeconds = seconds;
        returnAt = Time.time + timeout;
    }

    void Update()
    {
        if (!bound) return;
        if (returning && !slide.Moving && (Time.time >= returnAt || WayIsClear())) SlideHome(returnSeconds);
        if (!slide.Moving) return;
        slide.Step(Time.deltaTime);
        transform.position = slide.Position(home, back);
        if (slide.AtHome) EndAway();
        else if (!slide.Moving && seatedHold && obstacle != null) obstacle.enabled = false;   // resting beside her: a plain prop, nothing carved under her
    }

    bool WayIsClear()
    {
        Vector3 far = home + back * slide.Offset;
        if (returnBody != null && SeatMath.FlatDistanceToSegment(returnBody.position, home, far) < returnClear) return false;
        return Camera.main == null || SeatMath.FlatDistanceToSegment(Camera.main.transform.position, home, far) >= returnClear;
    }

    void BeginAway()
    {
        if (obstacle != null) obstacle.enabled = true;
        if (ignored != null || Camera.main == null) return;
        ignored = Camera.main.GetComponentInParent<CharacterController>();
        SetIgnore(true);
    }

    void EndAway()
    {
        if (obstacle != null) obstacle.enabled = false;
        SetIgnore(false);
        ignored = null;
    }

    void SetIgnore(bool on)
    {
        if (ignored == null) return;
        foreach (var c in colliders)
            if (c != null && !c.isTrigger) Physics.IgnoreCollision(ignored, c, on);
    }

    void OnDisable()
    {
        if (!bound || AtHome) return;
        returning = false;
        slide.Begin(0f, 0f);
        transform.position = home;
        EndAway();
    }
}
