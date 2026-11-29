using System.Collections.Generic;
using System.Linq;
using System.Text;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// G: FarmSide/Tools/Validate/Integration Check — read-only check of the hook-up with Yunfan's Indoor and Zijian's Outdoor
    /// scenes. Open all scenes first (FarmSide/Open All Scenes). Nothing in any scene is changed. Prints one table to the
    /// Console (OK / WARN / FAIL + a fix hint per failure):
    ///   1. every story point (StoryPointPlacement / our NPCPoints) is on the NavMesh (SamplePosition within 0.5 m);
    ///   2. basement_entrance / ending_b_kuri_wait are on the cellar floor (y about -2.8) and reachable from door_in;
    ///   3. farm_field is on walkable ground (the field beds themselves are Not Walkable now);
    ///   4. guard_maze_exit -> OldDoorKeyPedestal (warn over 15 m); cemetery / grave_memory -> CemeterySora;
    ///   5. the teammates' key scene objects exist at their returned paths (bed, doors + sensors, cellar, kitchen, gate, pedestal);
    ///   6. NPCPoint ids that exist more than once (which one the story uses: ours, see TeammateBridge);
    ///   7. no indoor route of hers crosses the SecretDoor (she cannot open it);
    ///   8. the old door key exists (ours) and the cellar hatch has the HingeJoint the runtime opener drives.
    /// </summary>
    public static class TeammateIntegrationCheck
    {
        const float OnMesh = 0.5f;
        const float CellarFloorY = -2.8f;

        static readonly (string Label, string Path, bool DoorSensor)[] SceneObjects =
        {
            ("床 / 枕头", "Indoor_Root/House/Bedroom/Bed_Player/PillowSleep", false),
            ("正门（室内）", "Indoor_Root/House/Exterior/FrontDoor", true),
            ("卧室门", "Indoor_Root/House/Bedroom/BedroomDoor", true),
            ("书房门", "Indoor_Root/House/Study/StudyDoor", true),
            ("暗门（她不能开）", "Indoor_Root/House/Study/SecretDoor", false),
            ("地窖活板门", TeammateBridge.CellarHatchPath, false),
            ("保险丝槽", "Indoor_Root/House/Cellar/FuseSlot", false),
            ("电闸", "Indoor_Root/House/Cellar/Breaker", false),
            ("通电灯", "Indoor_Root/House/Cellar/Lighting/LightsOn", false),
            ("餐垫（上桌）", "Indoor_Root/House/Kitchen/PlaceMat", false),
            ("壁炉台（放手镜）", "Indoor_Root/House/LivingRoom/MirrorSpot", false),
            ("茶杯（场景唯一）", "TeaCup", false),
            ("正门（室外 Front Key Gate）", "Outdoor Structure/Locked Tunnel Gates/Front Key Gate", false),
            ("正门真钥匙", "GateKey_Front", false),
            ("旧钥匙台", "Outdoor Structure/Exterior Maze/OldDoorKeyPedestal", false),
            ("旧钥匙锚点", "Outdoor Structure/Exterior Maze/OldDoorKeyPedestal/OldDoorKeySpot", false),
            ("墓园", "Outdoor Structure/Communal burial ground", false),
            ("墓园 NPC 访问点", "CemeterySora", false),
        };

        sealed class Row
        {
            public string Status, Item, Detail, Fix;
        }

        [MenuItem("FarmSide/Tools/Validate/Integration Check", false, 1000)]
        public static void Run()
        {
            var rows = new List<Row>();
            void Add(string status, string item, string detail, string fix = "") => rows.Add(new Row { Status = status, Item = item, Detail = detail, Fix = fix });

            var all = AllTransforms();
            var points = OurPoints();
            var npcPoints = Object.FindObjectsByType<NPCPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            bool indoor = all.Any(t => t.name == "Indoor_Root"), outdoor = all.Any(t => t.name == "Outdoor Structure");
            if (!indoor) Add("WARN", "场景", "Yunfan_Indoor 没有打开（Indoor_Root 不在）", "FarmSide/Open All Scenes");
            if (!outdoor) Add("WARN", "场景", "Zijian_Outdoor 没有打开（Outdoor Structure 不在）", "FarmSide/Open All Scenes");

            // 1. story points on the NavMesh
            int onMesh = 0;
            foreach (var kv in points.OrderBy(k => k.Key))
            {
                var placement = kv.Value.GetComponent<StoryPointPlacement>();
                if (placement != null && !placement.Configured) { Add("WARN", "点位 " + kv.Key, "未确认（configured=0）", "在 Shicheng_NPC 摆好并 Confirm"); continue; }
                if (NavMesh.SamplePosition(kv.Value.position, out var hit, OnMesh, NavMesh.AllAreas)) { onMesh++; continue; }
                Add("FAIL", "点位 " + kv.Key, $"不在 NavMesh 上（{Fmt(kv.Value.position)}，0.5 m 内无网格）", "把点挪到可走的地面上（或请对应队友重烘 NavMesh）");
            }
            Add("OK", "点位在 NavMesh 上", $"{onMesh}/{points.Count}");

            // 2. cellar points: floor height and a path from door_in
            var doorIn = npcPoints.FirstOrDefault(p => p != null && p.id == "door_in")?.transform;
            foreach (var id in new[] { "basement_entrance", "ending_b_kuri_wait" })
            {
                if (!points.TryGetValue(id, out var p)) { Add("FAIL", id, "场景里没有这个点", "Shicheng_NPC 里摆好并 Confirm"); continue; }
                float dy = p.position.y - CellarFloorY;
                if (Mathf.Abs(dy) > 0.4f) Add("FAIL", id, $"y = {p.position.y:0.00}，不在地窖地面（约 {CellarFloorY}）", "把点放到地窖地面上");
                if (doorIn == null) { Add("WARN", id, "没有 door_in（Yunfan 的 NPCPoints），无法测可达", "打开 Yunfan_Indoor"); continue; }
                string path = PathStatus(doorIn.position, p.position);
                Add(path == "PathComplete" ? "OK" : "FAIL", id + " ← door_in", path, path == "PathComplete" ? "" : "检查地窖楼梯 NavMesh（Yunfan 的 House_NavMesh）");
            }

            // 3. farm_field on walkable ground
            if (points.TryGetValue("farm_field", out var field))
            {
                bool ok = NavMesh.SamplePosition(field.position, out var fh, OnMesh, NavMesh.AllAreas);
                Add(ok ? "OK" : "FAIL", "farm_field", ok ? $"在步道上（离网格 {Vector3.Distance(fh.position, field.position):0.00} m）" : "不在可走地面（田面已 Not Walkable）",
                    ok ? "" : "把 farm_field 挪到田边步道");
            }

            // 4. distances
            var pedestal = Find(all, "Exterior Maze/OldDoorKeyPedestal");
            if (points.TryGetValue("guard_maze_exit", out var guard) && pedestal != null)
            {
                float d = Vector3.Distance(guard.position, pedestal.position);
                Add(d > 15f ? "WARN" : "OK", "guard_maze_exit → OldDoorKeyPedestal", $"{d:0.0} m", d > 15f ? "守出口的点离钥匙台太远（> 15 m），考虑挪近" : "");
            }
            var sora = Find(all, "CemeterySora");
            foreach (var id in new[] { "cemetery", "grave_memory" })
                if (points.TryGetValue(id, out var c) && sora != null)
                {
                    float d = Vector3.Distance(c.position, sora.position);
                    Add(d > 10f ? "WARN" : "OK", id + " → CemeterySora", $"{d:0.0} m", d > 10f ? "墓地点离 Zijian 的墓园访问点较远，核对是否同一处" : "");
                }

            // 5. teammates' scene objects
            foreach (var (label, path, sensor) in SceneObjects)
            {
                var t = Find(all, path);
                if (t == null) { Add((path.StartsWith("Indoor") && !indoor) || (!path.StartsWith("Indoor") && !outdoor) ? "WARN" : "FAIL", label, "找不到 " + path, "核对回传里的层级路径 / 打开对应场景"); continue; }
                if (sensor && t.GetComponent("NPCDoorSensor") == null) { Add("FAIL", label, "没有 NPCDoorSensor", "需 Yunfan 挂感应器"); continue; }
                Add("OK", label, TeammateBridge.PathOf(t));
            }

            // 6. duplicate NPCPoint ids
            foreach (var g in npcPoints.Where(p => p != null && !string.IsNullOrEmpty(p.id)).GroupBy(p => p.id).Where(g => g.Count() > 1))
            {
                var ours = g.FirstOrDefault(TeammateBridge.IsOurPoint);
                string list = string.Join("；", g.Select(p => p.gameObject.scene.name + ":" + TeammateBridge.PathOf(p.transform)));
                Add(ours != null ? "WARN" : "FAIL", "NPCPoint 重名 " + g.Key, list,
                    ours != null ? "剧情用我方点（TeammateBridge 运行时优先 Shicheng_NPC 的同名点）" : "没有我方同名点：用的是最后启用的那个");
            }

            // 7. SecretDoor on her indoor routes
            var secret = Find(all, "Indoor_Root/House/Study/SecretDoor");
            if (secret != null)
            {
                var bounds = BoundsOf(secret);
                bounds.Expand(new Vector3(0.3f, 4f, 0.3f));
                var crossing = new List<string>();
                foreach (var (a, b) in new[] { ("living_room", "study_room"), ("kitchen_stove", "study_room"), ("bed_side", "study_room"), ("bedroom_door", "study_room"),
                                               ("study_room", "basement_entrance"), ("living_room", "basement_entrance"), ("fireplace", "study_room") })
                {
                    if (!points.TryGetValue(a, out var pa) || !points.TryGetValue(b, out var pb)) continue;
                    if (Crosses(pa.position, pb.position, bounds)) crossing.Add(a + " → " + b);
                }
                Add(crossing.Count == 0 ? "OK" : "FAIL", "路线不穿暗门 SecretDoor", crossing.Count == 0 ? "室内路线都不经过暗门" : string.Join("，", crossing),
                    crossing.Count == 0 ? "" : "她不能开暗门：这些路线会贴着 / 穿过暗门；需 Yunfan 在暗门处挖掉 NavMesh（Not Walkable / Carve）");
            }

            // 8. old door key + cellar hatch
            var oldKey = all.FirstOrDefault(t => { string n = ItemRules.Normalize(t.name); return n.Contains("olddoorkey") && !n.Contains("pedestal") && !n.Contains("spot"); });
            Add(oldKey != null ? "OK" : "FAIL", "旧门钥匙（我方）", oldKey != null ? TeammateBridge.PathOf(oldKey) : "场景里没有名字含 OldDoorKey 的钥匙",
                oldKey != null ? "运行时放到 OldDoorKeySpot" : "FarmSide/Tools/Build/Story/Add Old Door Key");
            var hatch = Find(all, TeammateBridge.CellarHatchPath);
            if (hatch != null && hatch.GetComponent<NPCDoorSensor>() != null)
                Add("OK", "活板门开合（运行时）", "活板门挂了 NPCDoorSensor：由感应器开合，TeammateBridge 不介入", "Play 里确认翻开方向（R2 回传：未实测）");
            else if (hatch != null)
                Add(hatch.GetComponent<HingeJoint>() != null ? "OK" : "WARN", "活板门开合（运行时）", hatch.GetComponent<HingeJoint>() != null
                    ? "HingeJoint 在：她下 / 上地窖时由 TeammateBridge 用合页马达向上翻开、离开后合上" : "没有 HingeJoint：她会直接穿过盖板", "需 Yunfan：感应器加固定开启方向");

            Print(rows);
        }

        // ------------------------------------------------------------------ helpers

        static List<Transform> AllTransforms()
        {
            var list = new List<Transform>();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<Transform>(true));
            }
            return list;
        }

        /// <summary>Our story points by id: StoryPointPlacement ids, then NPCPoints living in Shicheng_* scenes.</summary>
        static Dictionary<string, Transform> OurPoints()
        {
            var map = new Dictionary<string, Transform>();
            foreach (var p in Object.FindObjectsByType<StoryPointPlacement>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p != null && !string.IsNullOrEmpty(p.PointId) && !map.ContainsKey(p.PointId)) map[p.PointId] = p.transform;
            foreach (var p in Object.FindObjectsByType<NPCPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p != null && !string.IsNullOrEmpty(p.id) && TeammateBridge.IsOurPoint(p) && !map.ContainsKey(p.id)) map[p.id] = p.transform;
            return map;
        }

        /// <summary>The transform whose hierarchy path ends with <paramref name="pathSuffix"/> (a bare name matches by name).</summary>
        static Transform Find(List<Transform> all, string pathSuffix)
        {
            foreach (var t in all)
            {
                string path = TeammateBridge.PathOf(t);
                if (path == pathSuffix || path.EndsWith("/" + pathSuffix)) return t;
            }
            return null;
        }

        static string PathStatus(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var a, 1f, NavMesh.AllAreas)) return "起点不在 NavMesh";
            if (!NavMesh.SamplePosition(to, out var b, 1f, NavMesh.AllAreas)) return "终点不在 NavMesh";
            var path = new NavMeshPath();
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
            return path.status.ToString();
        }

        static bool Crosses(Vector3 from, Vector3 to, Bounds bounds)
        {
            if (!NavMesh.SamplePosition(from, out var a, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 1f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)) return false;
            for (int i = 1; i < path.corners.Length; i++)
            {
                Vector3 p0 = path.corners[i - 1], p1 = path.corners[i];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p0, p1) / 0.25f));
                for (int k = 0; k <= steps; k++)
                    if (bounds.Contains(Vector3.Lerp(p0, p1, k / (float)steps))) return true;
            }
            return false;
        }

        static Bounds BoundsOf(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(t.position, Vector3.one);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        static string Fmt(Vector3 v) => $"{v.x:0.0}, {v.y:0.0}, {v.z:0.0}";

        static void Print(List<Row> rows)
        {
            int fail = rows.Count(r => r.Status == "FAIL"), warn = rows.Count(r => r.Status == "WARN");
            var sb = new StringBuilder();
            sb.Append($"[Integration Check] {fail} FAIL, {warn} WARN, {rows.Count - fail - warn} OK\n");
            sb.Append("| 状态 | 项目 | 结果 | 修复提示 |\n|---|---|---|---|\n");
            foreach (var r in rows.OrderBy(r => r.Status == "FAIL" ? 0 : r.Status == "WARN" ? 1 : 2))
                sb.Append("| ").Append(r.Status).Append(" | ").Append(r.Item).Append(" | ").Append(r.Detail).Append(" | ").Append(r.Fix).Append(" |\n");
            if (fail > 0) Debug.LogError(sb.ToString());
            else if (warn > 0) Debug.LogWarning(sb.ToString());
            else Debug.Log(sb.ToString());
        }
    }
}
