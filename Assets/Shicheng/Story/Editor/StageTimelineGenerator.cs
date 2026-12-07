using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FarmSide.Story.EditorTools
{
    public static class StageTimelineGenerator
    {
        const string Root = "Assets/Shicheng/";
        // Player and Kuri start points, English label, and physical prerequisites that script flags cannot restore.
        static readonly Dictionary<string, (string player, string npc, string label, string deps)> Meta =
            new Dictionary<string, (string, string, string, string)>
            {
                ["intro_wake"] = ("WakeSpawn", "bedroom_door", "Wake up 08:30", ""),
                ["d1_dress"] = ("bed_side", "bedroom_door", "Get dressed", "Wardrobe"),
                ["d1_chores"] = ("living_room", "task_board_kuri", "Indoor chores 09:30", "Duster / window cloth"),
                ["d1_walk"] = ("living_room", "farmhouse_door", "Walk to field 12:30", ""),
                ["d1_field"] = ("farm_field", "farm_field", "Field tutorial 13:00", "Farm plot / seeds"),
                ["d1_afternoon"] = ("farm_field", "sheep_pen", "Afternoon free time 14:30", ""),
                ["d1_tea"] = ("kitchen_counter", "kitchen_stove", "Make tea 17:30", "Teapot / stove / cup"),
                ["d1_graves"] = ("living_room", "study_room", "Visit graves 19:30", ""),
                ["d1_stars"] = ("cemetery", "cemetery", "Stargazing 21:00", ""),
                ["d1_goodnight"] = ("stargazing_player", "stargazing_kuri", "Good night 23:30", ""),
                ["d1_bedtime"] = ("bed_side", "bedroom_door", "Bedtime", ""),
                ["d2_wake"] = ("WakeSpawn", "bedroom_door", "Good morning 08:30", ""),
                ["d2_morning"] = ("bed_side", "sheep_pen", "Morning free time 08:30", ""),
                ["d2_sheep"] = ("sheep_fence", "sheep_pen", "Tend sheep 10:30", "Sheep pen / sheep"),
                ["d2_harvest"] = ("farm_field", "farm_field", "Harvest 11:00", "Ripe crops (timeout fallback)"),
                ["d2_lunch"] = ("kitchen_counter", "kitchen_stove", "Cook and eat lunch 11:30", "Carrots / tomatoes / two plates"),
                ["d2_afternoon"] = ("kitchen_counter", "study_room", "Afternoon free time 12:00", ""),
                ["d2_fireside"] = ("living_room", "fireplace", "Fireside talk 18:00", "Firewood / radio"),
                ["d2_leave"] = ("fireplace", "farmhouse_door", "She leaves 22:00", ""),
                ["d2_investigate"] = ("living_room", "cemetery", "Late-night study 22:30", "Mirror card / red book / study key / safe"),
                ["d2_return"] = ("study_room", "farmhouse_door", "She returns 00:10", ""),
                ["d3_new"] = ("WakeSpawn", "bedroom_door", "New day", ""),
                ["d3_tea"] = ("kitchen_counter", "kitchen_stove", "Danger tea", ""),
                ["d3_gate"] = ("@gate_key", "kitchen_stove", "Front gate -> Chase 1", "Front gate key"),
                ["d3_finale"] = ("@flashlight", "kitchen_stove", "Finale entrance", "Flashlight / finale entrance"),
            };
        sealed class Beat
        {
            internal string id, title, kind, time, task;
            internal int day;
            internal List<string> body = new List<string>();
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("FarmSide/Story/Regenerate stage timeline")]
        public static void Menu() { Generate(); UnityEditor.AssetDatabase.Refresh(); }
#endif
        public static void Generate()
        {
            var beats = new List<Beat>();
            for (int day = 1; day <= 2; day++)
            {
                Beat current = null;
                string title = "", inherited = "08:30";
                foreach (string raw in File.ReadAllLines(Root + "Story/Data/Scripts/day" + day + ".story"))
                {
                    var h = Regex.Match(raw, @"^# -+\s+(?:D\d+-\d+|R1)\s+(.+)");
                    if (h.Success) title = h.Groups[1].Value.Replace(",", ";");
                    string line = raw.Split('#')[0].Trim();
                    if (line.StartsWith("task "))
                    {
                        current = null;
                        if (Regex.IsMatch(line, @"\bonce\b") && !Regex.IsMatch(line, @"priority=(routine|reaction)"))
                        {
                            string id = line.Split(' ')[1];
                            current = new Beat { id = id, task = id, title = title, day = day };
                            current.body.Add(line);
                            beats.Add(current);
                        }
                    }
                    else if (current != null) current.body.Add(line);
                }
                foreach (var b in beats.Where(x => x.day == day))
                {
                    var m = Regex.Match(string.Join("\n", b.body.ToArray()), @"(?m)^clock jump ([\d.]+)");
                    if (!m.Success) m = Regex.Match(string.Join("\n", b.body.ToArray()), @"(?m)^free_time .*\bfrom=([\d.]+)");
                    if (m.Success)
                    {
                        int mins = (int)Math.Round(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60);
                        inherited = string.Format("{0:00}:{1:00}", mins / 60, mins % 60);
                    }
                    b.time = inherited;
                    b.kind = m.Success && b.id != "d2_return" ? "time" : "signal";
                }
            }
            (string id, string task)[] presets =
            {
                ("d3_new", "react_good_morning"),
                ("d3_tea", "d3_tea_run"),
                ("d3_gate", ""),
                ("d3_finale", "")
            };
            foreach (var preset in presets)
                beats.Add(new Beat { id = preset.id, title = Meta[preset.id].label, kind = "preset", day = 3, time = "08:30", task = preset.task });
            var csv = new StringBuilder("stageId,day,nominalTime,taskId,label,kind,playerPoint,npcPoint,order,demoSkip,worldDeps\n");
            foreach (var b in beats)
            {
                var m = Meta[b.id];
                int index = beats.IndexOf(b);
                bool demo = b.kind == "time" || b.id == "d1_dress" || b.id == "d1_bedtime";
                string label = !string.IsNullOrEmpty(m.label) ? m.label : b.title;
                csv.AppendLine(string.Join(",", new[]{b.id,b.day.ToString(),b.time,b.task,label,b.kind,m.player,m.npc,index.ToString(),demo ? "true":"false",m.deps}));
            }
            File.WriteAllText(Root+"Story/Data/StageTimeline.csv",csv.ToString(),new UTF8Encoding(false));
            WriteDependencies(new StageTimeline(csv.ToString()));
        }

        static void WriteDependencies(StageTimeline timeline)
        {
            var library = new StoryLibrary();
            foreach (string path in Directory.GetFiles(Root+"Story/Data/Scripts","*.story").OrderBy(p => p,StringComparer.Ordinal))
                library.AddScript(Path.GetFileName(path), File.ReadAllText(path));
            var deps = new StageDependencies(timeline,library);
            var doc = new StringBuilder("# 阶段依赖清单\n\n");
            doc.AppendLine("每节从指定阶段进入。表中列出之前阶段能写入、而本阶段、后续任务或并行反应会读取的键。脚本变量来自 set；seen / held 来自真实交互、任务完成或实际发出的信号。玩家也可能在自由活动中提前完成交互。定位列给出脚本行号。\n");
            doc.AppendLine("近似跳转重建主线变量。勾选“假设已发生”只在条件读取时采用列出的假设，下一次跳转或载入会清除它们；正式记录和存档仍反映实际交互。有效快照整份载入。\n");
            foreach (var stage in timeline.Rows)
            {
                doc.AppendLine("## "+stage.Id+" · "+stage.Label+"\n");
                if (stage.WorldDeps.Length>0) doc.AppendLine("现场需要 "+stage.WorldDeps+"。\n");
                var assumptions=deps.Assumptions(stage).ToArray();
                doc.AppendLine("可选假设（默认关）　"+(assumptions.Length>0 ? string.Join("、",assumptions) : "无跨阶段布尔记录")+"。\n");
                var uses=deps.From(stage).GroupBy(u => new {u.Task,u.Key}).ToList();
                if (uses.Count==0) { doc.AppendLine("未发现读取被跳过阶段写入键的任务。\n"); continue; }
                doc.AppendLine("| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |");
                doc.AppendLine("|---|---|---|---|");
                foreach (var group in uses)
                {
                    var u=group.OrderByDescending(x=>x.Hard).First();
                    string advice;
                    if (u.Header && u.Task==stage.Task) advice="直接进入，跳过入口条件。";
                    else if (u.Header && library.Find(u.Task).Priority!=TaskPriority.Story) advice="反应或日常分支可能不触发；按需完成对应交互。";
                    else if (u.Hard && !StageDependencies.EventKey(u.Key)) advice="主线推进值按阶段恢复；可核对 when 或等待条件。";
                    else if (u.Hard) advice="条件未满足可能一直等待；执行对应实物交互，或载入快照。";
                    else advice="影响分支、提示或限时等待；可继续流程，按需补做交互。";
                    doc.AppendLine($"| {u.Task}（{u.File} 第 {u.Line} 行） | `{u.Key}` | {string.Join("、",deps.Producers(stage,u.Key))} | {advice} |");
                }
                doc.AppendLine();
            }
            doc.AppendLine("## 现场阻塞与兜底\n\n换衣等衣柜；清扫必须扫尘、擦窗；田间必须播种；泡茶需要壶、炉和交茶。收获缺熟作物约 90 秒后继续。午饭必须切胡萝卜与番茄、做汤、洗两只盘子，冰箱食材可用。壁炉必须点火、开收音机。调查必须读镜卡、红书、取得书房钥匙、进入书房并打开保险箱；纸条未读有超时兜底。优先完成真实交互，缺实物时修复场景布置或直接进入下一阶段。正门与终局分别使用场内现有钥匙和手电。");
            File.WriteAllText(Root+"Docs/V05/StageDependencies.md",doc.ToString(),new UTF8Encoding(false));
        }
    }
}
