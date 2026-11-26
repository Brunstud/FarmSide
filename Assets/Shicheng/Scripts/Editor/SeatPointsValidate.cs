using System.Collections.Generic;
using System.Linq;
using System.Text;
using FarmSide.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// S-A: FarmSide/Tools/Validate/Validate Seat Points. Report only: nothing in the scene is moved, added or saved.
/// One row per SeatPoint in Shicheng_NPC:
///   - approach -> NavMesh: distance from the approach point to the nearest NavMesh point (the seat sequence takes it within
///     0.35 m, accepts up to 2.5 m with a warning and gives up beyond);
///   - path: NavMesh.CalculatePath from kitchen_stove and from WakeSpawn to that standing spot (Complete / Partial / Invalid);
///   - chair: for a Chair seat, whether the standing spot lies inside the box the chair's runtime NavMeshObstacle would carve
///     once the chair is pulled out by pullDistance (NpcChair adds that obstacle at run time from the renderers' bounds).
/// Uses the NavMesh that is loaded now (open Shicheng_NPC together with the scenes that hold the baked NavMesh, e.g. Open All Scenes).
/// </summary>
static class SeatPointsValidate
{
    const string Command = "FarmSide/Tools/Validate/Validate Seat Points";
    const float Near = 0.35f, Wide = 2.5f;
    static readonly string[] From = { "kitchen_stove", MenuFarmSpawn.WakeSpawnId };

    [MenuItem(Command, true)]
    static bool CanRun() => true;

    [MenuItem(Command, false, 1010)]
    static void Run()
    {
        var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
        if (!scene.isLoaded)
        {
            Debug.LogWarning("[Seat Validate] Shicheng_NPC is not open. Open it (with the scenes that hold the NavMesh) and run again.");
            return;
        }
        var seats = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SeatPoint>(true)).ToList();
        var origins = new Dictionary<string, Vector3?>();
        foreach (var id in From) origins[id] = FindMarker(id);

        var sb = new StringBuilder();
        sb.AppendLine($"[Seat Validate] {seats.Count} SeatPoint(s) in Shicheng_NPC (report only, nothing changed).");
        sb.AppendLine("seat | kind | story points | approach->NavMesh | " + string.Join(" | ", From.Select(f => "path from " + f)) + " | in pulled-chair obstacle");
        foreach (var seat in seats) sb.AppendLine(Row(seat, origins));
        foreach (var kv in origins)
            if (kv.Value == null) sb.AppendLine($"note: marker '{kv.Key}' not found in the open scenes; its path column is '-'.");
        Debug.Log(sb.ToString());
    }

    static string Row(SeatPoint seat, Dictionary<string, Vector3?> origins)
    {
        var cells = new List<string> { seat.name, seat.kind.ToString(), string.Join("/", seat.storyPointIds ?? new string[0]) };
        if (seat.approachPoint == null || seat.seatPoint == null)
        {
            cells.Add("NOT PLACED (approach / seat missing)");
            return string.Join(" | ", cells);
        }
        Vector3 approach = seat.approachPoint.position;
        Vector3 stand;
        string mesh;
        if (NavMesh.SamplePosition(approach, out var hit, Near, NavMesh.AllAreas)) { stand = hit.position; mesh = $"{Flat(stand - approach):0.00} m (ok)"; }
        else if (NavMesh.SamplePosition(approach, out hit, Wide, NavMesh.AllAreas)) { stand = hit.position; mesh = $"{Flat(stand - approach):0.00} m (OFF the mesh: she stands at the nearest point)"; }
        else { stand = approach; mesh = $"no NavMesh within {Wide:0.0} m (she never sits here)"; }
        cells.Add(mesh);

        foreach (var kv in origins)
        {
            if (kv.Value == null) { cells.Add("-"); continue; }
            if (!NavMesh.SamplePosition(kv.Value.Value, out var start, 2.5f, NavMesh.AllAreas)) { cells.Add($"'{kv.Key}' off the NavMesh"); continue; }
            var path = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(start.position, stand, NavMesh.AllAreas, path);
            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            cells.Add(ok ? $"{path.status} ({length:0.0} m)" : "no path");
        }

        cells.Add(ChairCell(seat, stand));
        return string.Join(" | ", cells);
    }

    /// <summary>Same box NpcChair.BindOnce builds (renderer bounds, chair local space), shifted by the pull distance along -forward.</summary>
    static string ChairCell(SeatPoint seat, Vector3 stand)
    {
        if (seat.kind != SeatPoint.Kind.Chair) return "- (not a chair)";
        var chair = seat.furniture != null ? seat.furniture : FindByName(seat.furnitureName);
        if (chair == null) return $"chair '{seat.furnitureName}' not found";
        var renderers = chair.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return $"chair '{chair.name}' has no renderer (no obstacle is built)";
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        Vector3 back = -chair.forward;
        back.y = 0f;
        back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
        Vector3 shift = back * seat.pullDistance;
        Vector3 local = chair.InverseTransformPoint(stand - shift);
        Vector3 center = chair.InverseTransformPoint(b.center);
        Vector3 size = chair.InverseTransformVector(b.size);
        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        Vector3 d = local - center;
        // NavMesh carving also grows the box by the agent radius; 0.25 m is the usual humanoid radius here
        Vector3 half = size * 0.5f + new Vector3(0.25f, 0f, 0.25f);
        bool inside = Mathf.Abs(d.x) <= half.x && Mathf.Abs(d.z) <= half.z;
        return inside ? $"YES: the standing spot is inside '{chair.name}' pulled out {seat.pullDistance:0.00} m (carved away)"
                      : $"no ({Mathf.Max(0f, Mathf.Max(Mathf.Abs(d.x) - half.x, Mathf.Abs(d.z) - half.z)):0.00} m outside '{chair.name}')";
    }

    static Vector3? FindMarker(string id)
    {
        if (NPCPoint.All.TryGetValue(id, out var p) && p != null) return p.transform.position;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (var root in s.GetRootGameObjects())
            {
                foreach (var point in root.GetComponentsInChildren<NPCPoint>(true))
                    if (point != null && (point.name == id || point.id == id)) return point.transform.position;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == id) return t.position;
            }
        }
        return null;
    }

    static Transform FindByName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (var root in s.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
        }
        return null;
    }

    static float Flat(Vector3 v)
    {
        v.y = 0f;
        return v.magnitude;
    }
}
