using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// P3a: FarmSide/Tools/Validation/Story/Integration Check. Collects what the story needs from the scenes and from teammates
    /// (NPCPoint ids, forbidden_* / exit_* areas, signals to raise) and what it sends out (emit / unlock / hint,
    /// state signals), compares them with every loaded scene, checks the player's tag, and writes
    /// Assets/Shicheng/Docs/Integration_Checklist.md (Chinese, to send to teammates).
    /// </summary>
    public static class StoryIntegrationCheck
    {
        const string OutputPath = "Assets/Shicheng/Docs/Integration_Checklist.md";
        const string DataFolder = "Assets/Shicheng/Story/Data";
        const string ConfigPath = DataFolder + "/NpcStatsConfig.asset";

        /// <summary>Signals the NPC state model listens to (raised by teammates' systems).</summary>
        static readonly (string Pattern, string Meaning, string Owner)[] StateInputs =
        {
            ("enter:<zoneId> / exit:<zoneId>", "玩家进入 / 离开 StoryZone（study、basement 为禁区；bedroom）", "Shicheng（StoryZones，自动发出）"),
            ("enter:<areaId> / exit:<areaId>", "其他区域（exit_* 出口等）", "AreaTrigger（场景作者放置）"),
            ("item_pickup:<itemId> / item_drop:<itemId>", "拿起 / 放下物品（hand_mirror（Day 3 起）/ fuse / study_key / gate_key / old_door_key 为可疑物）", "Shicheng 自动识别 XR 选中物（ItemCatalog）；队友发同名信号会去重"),
            ("door_tamper:<doorId>", "擅自开 / 撬门", "门交互"),
            ("noise", "制造噪音", "交互 / 物理"),
            ("gift:<itemId>", "把物品交给 NPC（react_gift，暂不加分，待手部交互完成）", "交互系统"),
        };

        /// <summary>Signals the NPC sends by itself (not scripts).</summary>
        static readonly (string Signal, string Meaning)[] StateOutputs =
        {
            ("env:flicker", "suspicion ≥ 70，每 20 s 一次：场景实现灯光闪烁"),
            ("story:caught", "detection 到 100：被抓（P1：按行为写入 suspicion）"),
            ("kuri:hm", "P1：detection 到 50：她「嗯？」一声（表现在 P2）"),
            ("story:suspicion_max", "suspicion 到 100"),
            ("task_done:<剧情/反应任务 id>", "剧情 / 反应任务正常结束（Director 自动发出）"),
        };

        sealed class Need
        {
            public string Id;
            public readonly List<string> Sources = new List<string>();
        }

        static void AddNeed(SortedDictionary<string, Need> map, string id, string source)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!map.TryGetValue(id, out var n)) map[id] = n = new Need { Id = id };
            if (!n.Sources.Contains(source)) n.Sources.Add(source);
        }

        [MenuItem("FarmSide/Tools/Validation/Story/Integration Check", false, 1020)]
        public static void Run()
        {
            // ---- what the story uses
            var assetOf = new Dictionary<string, string>();
            var lib = StoryMenus.LoadLibraryFromDisk(true, assetOf, out _);
            var tableIssues = new List<StoryError>();
            var routine = new RoutineData();
            string Read(string file) => File.Exists(file) ? File.ReadAllText(file) : null;
            var scheduleText = Read(DataFolder + "/schedule.csv");
            var routesText = Read(DataFolder + "/routes.csv");
            var rewardsText = Read(StoryMenus.RewardsPath);
            if (scheduleText != null) routine.Schedule = Schedule.Parse(scheduleText, "schedule.csv", tableIssues);
            if (routesText != null) routine.Routes = RouteTable.Parse(routesText, "routes.csv", tableIssues);
            var rewards = rewardsText != null ? RewardTable.Parse(rewardsText, "rewards.csv", tableIssues) : new RewardTable();
            var config = AssetDatabase.LoadAssetAtPath<NpcStatsConfig>(ConfigPath);
            var settings = config != null ? config.settings : new NpcStatsSettings();

            var refs = new StoryRefs();
            foreach (var t in lib.Tasks)
                foreach (var s in t.Steps)
                    s.CollectRefs(refs);

            var points = new SortedDictionary<string, Need>(StringComparer.Ordinal);
            foreach (var r in refs.Points) AddNeed(points, r.Id, $"{r.File}:{r.Line}");
            foreach (var e in routine.Schedule.Entries)
            {
                if (e.IsRoute)
                {
                    if (routine.Routes.TryGet(e.RouteId, out var stops))
                        foreach (var s in stops) AddNeed(points, s.Point, $"routes.csv:{s.Line} ({e.Target})");
                }
                else AddNeed(points, e.Target, $"schedule.csv:{e.Line}");
            }
            AddNeed(points, settings.sleepPoint, "NpcStatsConfig.sleepPoint");
            AddNeed(points, settings.cookPoint, "NpcStatsConfig.cookPoint");
            AddNeed(points, settings.eatPoint, "NpcStatsConfig.eatPoint");

            // Signals: waited for (scripts), triggers (on=), rewards.
            var waited = new SortedDictionary<string, Need>(StringComparer.Ordinal);
            foreach (var r in refs.SignalsWaited) AddNeed(waited, r.Id, $"{r.File}:{r.Line} wait_signal");
            foreach (var t in lib.Tasks)
                if (!string.IsNullOrEmpty(t.OnSignal)) AddNeed(waited, t.OnSignal, $"{t.Location} on=");
            foreach (var rule in rewards.Rules) AddNeed(waited, rule.Pattern, $"rewards.csv:{rule.Line}");

            // Signals the NPC itself produces (so they are not asked from teammates).
            var emitted = new SortedDictionary<string, Need>(StringComparer.Ordinal);
            foreach (var r in refs.SignalsEmitted) AddNeed(emitted, r.Id, $"{r.File}:{r.Line}");
            var internalSignals = new List<string> { "env:flicker", "story:caught", "story:suspicion_max", "kuri:hm" };
            foreach (var t in lib.Tasks)
                if (t.Priority != TaskPriority.Routine) internalSignals.Add("task_done:" + t.Id);
            internalSignals.AddRange(emitted.Keys);
            bool IsInternal(string pattern) => internalSignals.Any(s => SignalPattern.Match(pattern, s)) || pattern.StartsWith("story:", StringComparison.Ordinal);

            // Areas: literal enter:/exit: ids + the forbidden_ / exit_ prefixes.
            var areas = new SortedDictionary<string, Need>(StringComparer.Ordinal);
            foreach (var kv in waited)
            {
                foreach (var prefix in new[] { "enter:", "exit:" })
                {
                    if (!kv.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string area = kv.Key.Substring(prefix.Length);
                    if (!SignalPattern.HasWildcard(area)) foreach (var src in kv.Value.Sources) AddNeed(areas, area, src);
                }
            }

            // ---- what the loaded scenes have
            var scenePoints = new Dictionary<string, string>(StringComparer.Ordinal);
            var sceneAreas = new Dictionary<string, string>(StringComparer.Ordinal);
            var sceneZones = new Dictionary<string, string>(StringComparer.Ordinal);
            var sceneNames = new List<string>();
            var areaProblems = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                sceneNames.Add(scene.name);
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var p in root.GetComponentsInChildren<NPCPoint>(true))
                        if (!string.IsNullOrEmpty(p.id)) scenePoints[p.id] = scene.name;
                    foreach (var z in root.GetComponentsInChildren<StoryZone>(true))
                        if (!string.IsNullOrWhiteSpace(z.ZoneId))
                        {
                            sceneZones[z.ZoneId.Trim()] = scene.name;
                            sceneAreas[z.ZoneId.Trim()] = scene.name + " (StoryZone)";
                        }
                    foreach (var a in root.GetComponentsInChildren<AreaTrigger>(true))
                    {
                        if (string.IsNullOrEmpty(a.areaId)) { areaProblems.Add($"{scene.name}/{a.name}: AreaTrigger 没有 areaId"); continue; }
                        sceneAreas[a.areaId] = scene.name;
                        var col = a.GetComponent<Collider>();
                        if (col == null) areaProblems.Add($"{scene.name}/{a.name} ({a.areaId}): 没有 Collider");
                        else if (!col.isTrigger) areaProblems.Add($"{scene.name}/{a.name} ({a.areaId}): Collider 没勾 Is Trigger");
                    }
                }
            }

            // ---- player tag
            string playerReport;
            bool playerOk = false;
            var cam = Camera.main;
            if (cam == null) playerReport = "没有找到 Camera.main（MainCamera 标签的相机），无法检查玩家。";
            else
            {
                var cc = cam.GetComponentInParent<CharacterController>();
                if (cc == null) playerReport = $"相机 '{cam.name}' 的父级没有 CharacterController（NPC 用它判断玩家脚的位置；AreaTrigger 需要玩家有碰撞体）。";
                else
                {
                    playerOk = cc.CompareTag("Player");
                    playerReport = playerOk
                        ? $"'{cc.name}'（CharacterController）标签为 Player ✔"
                        : $"'{cc.name}'（CharacterController）的标签是 '{cc.tag}'，必须改为 **Player**（AreaTrigger 只认 Player 标签）。";
                }
            }

            // ---- StoryZones (P1-a patch) / exit_ coverage
            var missingZones = StoryZoneCatalog.Defaults.Select(z => z.id).Where(id => !sceneZones.ContainsKey(id)).ToList();
            bool hasForbidden = missingZones.Count == 0;
            bool hasExit = sceneAreas.Keys.Any(a => a.StartsWith(settings.exitPrefix, StringComparison.Ordinal));

            // ---- report
            int missingPoints = points.Keys.Count(p => !scenePoints.ContainsKey(p));
            int missingAreas = areas.Keys.Count(a => !sceneAreas.ContainsKey(a)) + (hasForbidden ? 0 : 1) + (hasExit ? 0 : 1);
            var md = new StringBuilder();
            md.Append("# FarmSide NPC（剧情系统）接入清单\n\n");
            md.Append($"由 `FarmSide/Tools/Validation/Story/Integration Check` 自动生成：{DateTime.Now:yyyy-MM-dd HH:mm}。\n");
            md.Append($"检查的场景：{(sceneNames.Count > 0 ? string.Join("、", sceneNames) : "（无）")}。\n\n");
            md.Append($"**汇总**：点位缺 {missingPoints} 个 · 区域缺 {missingAreas} 项 · 玩家标签 {(playerOk ? "OK" : "需处理")} · 区域设置问题 {areaProblems.Count} 个\n\n");

            md.Append("## 1. 场景点位（NPCPoint，组件 id 字段）\n\n");
            md.Append("NPC 会走到这些点；蓝色箭头 = 到达后面朝的方向。\n\n| 状态 | id | 所在场景 | 用到的地方 |\n|---|---|---|---|\n");
            foreach (var p in points.Values)
            {
                bool ok = scenePoints.TryGetValue(p.Id, out var sc);
                md.Append($"| {(ok ? "✅" : "❌ 缺失")} | `{p.Id}` | {(ok ? sc : "-")} | {Join(p.Sources)} |\n");
            }

            md.Append("\n## 2. 区域（AreaTrigger，areaId；Collider 勾 Is Trigger；只对 Player 标签生效）\n\n");
            md.Append($"| 状态 | 要求 | 说明 |\n|---|---|---|\n");
            md.Append($"| {(hasForbidden ? "✅" : "❌ 缺失 " + string.Join("、", missingZones))} | StoryZones（Shicheng_NPC/StoryZones：{string.Join("、", StoryZoneCatalog.Defaults.Select(z => z.id))}） | 3D 盒子，按头显位置判定；禁区被她看见会累积 detection（study +10、basement +20）。FarmSide/Tools/Build/NPC/Setup Story Zones |\n");
            md.Append($"| {(hasExit ? "✅" : "❌ 缺失")} | 至少一个 `{settings.exitPrefix}*` | 出口附近（例如 exit_gate）：near_exit 标志 |\n");
            foreach (var a in areas.Values)
            {
                bool ok = sceneAreas.ContainsKey(a.Id);
                md.Append($"| {(ok ? "✅" : "❌ 缺失")} | `{a.Id}` | 脚本等待 enter:/exit:{a.Id}（{Join(a.Sources)}） |\n");
            }
            if (sceneAreas.Count > 0)
                md.Append($"\n场景里已有的区域：{string.Join("、", sceneAreas.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => "`" + k + "`"))}\n");
            if (areaProblems.Count > 0)
            {
                md.Append("\n区域设置问题：\n\n");
                foreach (var p in areaProblems) md.Append("- [ ] ").Append(p).Append('\n');
            }

            md.Append("\n## 3. 玩家\n\n- [").Append(playerOk ? "x" : " ").Append("] ").Append(playerReport).Append('\n');
            md.Append("- [ ] 玩家相机带 MainCamera 标签（NPC 用 Camera.main 找玩家头部）。\n");

            md.Append("\n## 4. 需要队友 Raise 的信号（`GameEvents.Raise(\"...\")`）\n\n");
            md.Append("`*` 表示任意 id。id 用小写下划线。\n\n| 完成 | 信号 | 用到的地方 |\n|---|---|---|\n");
            foreach (var w in waited.Values)
            {
                if (IsInternal(w.Id)) continue;
                md.Append($"| [ ] | `{w.Id}` | {Join(w.Sources)} |\n");
            }
            md.Append("\nNPC 状态模型还会监听：\n\n| 完成 | 信号 | 含义 | 谁负责 |\n|---|---|---|---|\n");
            foreach (var s in StateInputs) md.Append($"| [ ] | `{s.Pattern}` | {s.Meaning} | {s.Owner} |\n");

            md.Append("\n## 5. NPC 会发出的信号（队友可以订阅 `GameEvents.OnEvent`）\n\n| 信号 | 来源 / 含义 |\n|---|---|\n");
            foreach (var e in emitted.Values) md.Append($"| `{e.Id}` | 脚本 {Join(e.Sources)} |\n");
            foreach (var s in StateOutputs) md.Append($"| `{s.Signal}` | {s.Meaning} |\n");
            md.Append("\n`unlock:<id>`：门 / 交互方订阅后解锁；`hint:<文本>`：UI 订阅后显示提示。\n");

            if (tableIssues.Count > 0)
            {
                md.Append("\n## 6. 表格解析问题\n\n");
                foreach (var e in tableIssues) md.Append("- ").Append(e).Append('\n');
            }

            File.WriteAllText(OutputPath, md.ToString(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(OutputPath);

            string summary = $"[Story] Integration Check ({string.Join(", ", sceneNames)}): " +
                             $"{points.Count} point(s), {missingPoints} missing · areas: {missingAreas} missing · " +
                             $"player tag {(playerOk ? "OK" : "NOT OK")} · {waited.Values.Count(w => !IsInternal(w.Id))} signal(s) from teammates · " +
                             $"{emitted.Count} script signal(s) out. -> {OutputPath}";
            if (missingPoints > 0) Debug.LogWarning("[Story] missing NPCPoint(s): " + string.Join(", ", points.Keys.Where(p => !scenePoints.ContainsKey(p))));
            if (missingAreas > 0)
                Debug.LogWarning("[Story] missing area(s): " + string.Join(", ", areas.Keys.Where(a => !sceneAreas.ContainsKey(a))
                    .Concat(missingZones.Select(z => "StoryZone " + z))
                    .Concat(hasExit ? new string[0] : new[] { settings.exitPrefix + "*" })));
            if (!playerOk) Debug.LogWarning("[Story] player: " + playerReport);
            foreach (var p in areaProblems) Debug.LogWarning("[Story] area: " + p);
            Debug.Log(summary, AssetDatabase.LoadMainAssetAtPath(OutputPath));
            EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(OutputPath));
        }

        static string Join(List<string> sources)
        {
            const int max = 4;
            string s = string.Join(", ", sources.Take(max));
            return sources.Count > max ? s + $" … (+{sources.Count - max})" : s;
        }
    }
}
