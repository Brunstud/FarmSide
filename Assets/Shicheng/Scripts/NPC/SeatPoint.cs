using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// N2: a place where the NPC sits or lies (NpcSeatController). Created empty by FarmSide/Tools/Build/NPC/Create Seat Points,
/// placed by hand in Shicheng_NPC. While its seat point is still at the world origin it counts as not placed and is ignored
/// (the old "slide onto the story point" pose is used instead).
///   approachPoint: where she stands, back to the seat (its rotation is not used).
///   seatPoint:     her ROOT when seated / lying, at sole height (the floor under her feet); blue axis = the way she faces
///                  (sitting) or where her FEET point (lying). Her hips end up about 0.16 m behind it (cyan gizmo).
/// The natural distance approach -> seat of the Stand To Sit clip is about 0.3 m (root), so her feet slide least there.
/// Lying: put both points (almost) on the same spot.
/// </summary>
[DisallowMultipleComponent]
public class SeatPoint : MonoBehaviour
{
    public enum Kind { Chair, Sofa, LieDown }

    public Kind kind = Kind.Chair;
    public Transform approachPoint;
    public Transform seatPoint;
    [Tooltip("Story points (pose sit|lie at=<id>) that use this seat.")]
    public string[] storyPointIds = new string[0];

    [Header("Chair only")]
    [Tooltip("Optional chair object in the same scene. Empty = found by name (Furniture Name) at run time.")]
    public Transform furniture;
    public string furnitureName = "Chair_Kuri";
    [Min(0f)] public float pullDistance = 0.4f;
    [Tooltip("While she sits the chair is pushed in only to this distance from its home (m), not all the way: there has to be room for her. " +
             "Never more than Pull Distance; 0 = pushed all the way in. When she gets up it is pulled out again and then pushed fully home.")]
    [Min(0f)] public float seatedPullDistance = 0.25f;
    [Tooltip("She also pulls the player's chair out before the lunch (Day 2 on). Untick it if it gets in the way.")]
    public bool pullPlayerChair = true;
    public string playerChairName = "Chair_Player";
    [Tooltip("Use 0.25 if the pulled chair disturbs the player's lunch anchor.")]
    [Min(0f)] public float playerPullDistance = 0.35f;

    static readonly List<SeatPoint> all = new List<SeatPoint>();

    public bool Lying => kind == Kind.LieDown;
    public bool Placed => approachPoint != null && seatPoint != null && seatPoint.position.sqrMagnitude > 1e-4f;
    public Quaternion SeatRotation => Quaternion.Euler(0f, seatPoint.eulerAngles.y, 0f);

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDisable() => all.Remove(this);

    /// <summary>The placed seat bound to this story point (null = none: the plain pose is used).</summary>
    public static SeatPoint Find(string pointId, bool lying)
    {
        if (string.IsNullOrEmpty(pointId)) return null;
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if (s == null || s.Lying != lying || !s.Placed || s.storyPointIds == null) continue;
            foreach (var id in s.storyPointIds)
                if (id == pointId) return s;
        }
        return null;
    }

    /// <summary>Q3 diagnosis: why <see cref="Find"/> returns null for this point (log text).</summary>
    public static string Explain(string pointId, bool lying)
    {
        if (string.IsNullOrEmpty(pointId)) return "no point id";
        var reasons = new List<string>();
        foreach (var s in all)
        {
            if (s == null || s.storyPointIds == null || System.Array.IndexOf(s.storyPointIds, pointId) < 0) continue;
            if (s.Lying != lying) reasons.Add($"'{s.name}' is kind {s.kind}");
            else if (!s.Placed) reasons.Add($"'{s.name}' is not placed (approach / seat missing or seat at the origin)");
        }
        return reasons.Count > 0 ? string.Join("; ", reasons) : $"no enabled SeatPoint lists '{pointId}' ({all.Count} seats loaded)";
    }

    void OnDrawGizmos()
    {
        if (approachPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(approachPoint.position, 0.25f);
        }
        if (seatPoint == null) return;
        Vector3 p = seatPoint.position, f = SeatRotation * Vector3.forward;
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(p, f * (Lying ? 0.9f : 0.5f));
        Gizmos.color = Color.cyan;
        if (Lying) Gizmos.DrawLine(p - f * 0.7f + Vector3.up * 0.1f, p + f * 0.9f + Vector3.up * 0.1f);
        else Gizmos.DrawWireSphere(p - f * 0.16f + Vector3.up * 0.48f, 0.14f);
        if (approachPoint != null) Gizmos.DrawLine(approachPoint.position, p);
    }
}
