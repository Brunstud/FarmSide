using System;
using System.Collections.Generic;
using System.Text;

namespace FarmSide.Story
{
    /// <summary>
    /// P0 wrap-up: renders a <see cref="SignalCatalog"/> as Docs/SignalCatalog.md (Chinese headings, for teammates).
    /// Incoming signals are grouped by suggested owner (Yunfan / Zijian / Shicheng / other); every row lists the places
    /// that wait for the signal as ".story · task · L&lt;line&gt; `step`". Outgoing (emit) signals get their own table.
    /// </summary>
    public static class SignalCatalogMarkdown
    {
        static readonly string[] OwnerOrder = { "Yunfan", "Zijian", "Shicheng" };

        public static string Build(SignalCatalog catalog, DateTime now)
        {
            var sb = new StringBuilder();
            sb.Append("# 信号清单（Signal Catalog）\n\n");
            sb.Append("> 自动生成：**FarmSide → Tools → Story → Export Signal Catalog**（").Append(now.ToString("yyyy-MM-dd HH:mm")).Append("）。不要手改；改了 .story 以后重新导出。\n");
            sb.Append("> 扫描：").Append(string.Join("、", catalog.Files)).Append("。信号一律通过 `GameEvents.Raise(\"…\")` 发出（区分大小写）。\n");
            sb.Append("> 「怎么等」：`wait_signal` 只认**开始等待之后**发出的信号（G：写了 `seen` 的 `wait_signal … seen` 也认之前发过的）；`条件读 seen/held` 表示剧情读黑板键 `seen.<信号>` / `held.<物品>`，信号早发晚发都算。\n");
            sb.Append("> 调试：Play 模式下 **FarmSide → Debug → Story Signal Panel** 可以一键发出这里的每一个信号。\n\n");

            var incoming = new Dictionary<string, List<SignalUse>>(StringComparer.Ordinal);
            var order = new List<string>();
            var outgoing = new Dictionary<string, List<SignalUse>>(StringComparer.Ordinal);
            var outOrder = new List<string>();
            foreach (var u in catalog.Uses)
            {
                var map = u.Incoming ? incoming : outgoing;
                var list = u.Incoming ? order : outOrder;
                if (!map.TryGetValue(u.Signal, out var uses)) { map[u.Signal] = uses = new List<SignalUse>(); list.Add(u.Signal); }
                uses.Add(u);
            }

            // ---- incoming, by owner
            var byOwner = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var ownerOf = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var signal in order)
            {
                string owner = catalog.SuggestOwner(signal, incoming[signal][0].Kind);
                ownerOf[signal] = owner;
                string group = Group(owner);
                if (!byOwner.TryGetValue(group, out var l)) byOwner[group] = l = new List<string>();
                l.Add(signal);
            }

            sb.Append("## 1. 需要发给剧情的信号（按建议负责人）\n\n");
            int section = 0;
            var groups = new List<string>(OwnerOrder);
            foreach (var g in byOwner.Keys) if (!groups.Contains(g)) groups.Add(g);
            foreach (var g in groups)
            {
                if (!byOwner.TryGetValue(g, out var signals)) continue;
                section++;
                sb.Append("### 1.").Append(section).Append(' ').Append(GroupTitle(g)).Append("\n\n");
                sb.Append("| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |\n");
                sb.Append("|---|---|---|---|---|---|\n");
                foreach (var signal in signals)
                {
                    var uses = incoming[signal];
                    sb.Append("| `").Append(Cell(signal)).Append('`').Append(Added(signal)).Append(" | ").Append(Cell(SignalCatalog.ParameterFormat(signal)));
                    sb.Append(" | ").Append(Places(uses));
                    sb.Append(" | ").Append(Cell(Beats(uses)));
                    sb.Append(" | ").Append(Cell(Kinds(uses)));
                    sb.Append(" | ").Append(Cell(ownerOf[signal])).Append(" |\n");
                }
                sb.Append('\n');
            }

            // ---- outgoing
            sb.Append("## 2. 剧情发出、需要有人订阅的信号\n\n");
            if (outOrder.Count == 0) sb.Append("（无）\n\n");
            else
            {
                sb.Append("| 信号 | 在哪里发出（.story · task · 行） | 节拍 | 怎么发 | 建议订阅方 |\n|---|---|---|---|---|\n");
                foreach (var signal in outOrder)
                {
                    var uses = outgoing[signal];
                    sb.Append("| `").Append(Cell(signal)).Append('`').Append(Added(signal)).Append(" | ").Append(Places(uses)).Append(" | ").Append(Cell(Beats(uses)));
                    sb.Append(" | ").Append(Cell(Kinds(uses))).Append(" | ").Append(Cell(catalog.SuggestOwner(signal, uses[0].Kind))).Append(" |\n");
                }
                sb.Append('\n');
            }

            sb.Append("## 3. 约定\n\n");
            sb.Append("- 参数里的 `<n>` 是地块编号（`plot_1`、`plot_2`…），`<crop>` 是 `carrot` / `tomato`，`<itemId>` 用小写加下划线（`tea_cup`、`hand_mirror`）。\n");
            sb.Append("- `item_pickup:<itemId>` / `item_drop:<itemId>`：拿起 / 放下时各发一次（剧情据此维护 `held.<itemId>`）。\n");
            sb.Append("- `gift:<itemId>` 由栗子的接物（`receive`）自动发出，队友不需要发。\n");
            sb.Append("- `outfit:changed:<key>`（key = work / stargazing / kitchen / sleepwear）：O1，NpcOutfit 真的换了栗子的衣服之后发一次（`outfit <key>`、`free_time … outfit=<key>`（O2，她到达书房后请求）或黑屏阶段换装）；超时 / 已经穿着不发，不记入 `seen.*`，队友不需要发。和旧名 `outfit:work`（玩家穿衣，= `task_done:get_dressed`）无关。\n");
            sb.Append("- 床：玩家**每次**抓枕头 Yunfan 发 `player_in_bed:<n>`（n = 当天剧情天数；不带天数的写法也认；连抓连发，Shicheng 1 s 去抖；**没有** `player_out_of_bed`，被拒绝的一次和醒来时由 Shicheng 复位）；能不能睡由 Shicheng 判断；`bed_refused` / `bed_too_early` 由 Shicheng 的 SleepController 发出。\n");
            sb.Append("- `task_done:<剧情任务 id>`、`lesson_done:*` 由剧情系统自己发出；室内家务完成用 Yunfan 已在发的名字（`task_done:sweep_dust` 等，见 SignalAliases；我们旧用的 `task_done:indoor_*` 等仍被接受）。\n");
            // P1-b: signals the outline does not define yet.
            var added = new List<string>();
            foreach (var kv in SignalCatalog.AddedSignals)
                if (incoming.ContainsKey(kv.Key) || outgoing.ContainsKey(kv.Key)) added.Add("`" + kv.Key + "`: " + kv.Value);
            if (added.Count > 0)
                sb.Append("- **新增**（总脉络里还没有的信号，见进度文件的决策记录）：").Append(string.Join("; ", added)).Append("\n");

            // G: what the teammates' code really raises (TeammateSignals), with the raising file:line
            sb.Append("\n## 4. 队友真实发出的信号（G，发出者 · 真实）\n\n");
            sb.Append("| 信号 | 发出者 · 真实 | 代码位置（Assets/<发出者>/Scripts/） | 频率 |\n|---|---|---|---|\n");
            foreach (var r in TeammateSignals.All)
                sb.Append("| `").Append(Cell(r.Pattern.Replace("|", " / "))).Append("` | ").Append(r.Owner).Append(" · 真实 | ").Append(Cell(r.Source))
                  .Append(" | ").Append(Cell(r.Repeat)).Append(" |\n");
            sb.Append("\n已不再发出（剧本不得等待）：").Append(string.Join("、", Array.ConvertAll(TeammateSignals.Retired, x => "`" + x + "`"))).Append("。\n");
            return sb.ToString();
        }

        static string Added(string signal) => SignalCatalog.AddedSignals.ContainsKey(signal) ? " **新增**" : "";

        static string Group(string owner)
        {
            foreach (var o in OwnerOrder)
                if (owner.StartsWith(o, StringComparison.Ordinal)) return o;
            return "其他";
        }

        static string GroupTitle(string g)
        {
            switch (g)
            {
                case "Yunfan": return "Yunfan（室内交互）";
                case "Zijian": return "Zijian（室外 / 农田 / 墓地）";
                case "Shicheng": return "Shicheng（剧情、NPC、睡眠系统自己发；列出来方便核对）";
                default: return "其他 / 待定";
            }
        }

        static string Places(List<SignalUse> uses)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (var u in uses)
            {
                string p = $"{u.File} · {u.TaskId} · L{u.Line} `{Cell(Short(u.Step))}`";
                if (seen.Add(p)) parts.Add(p);
            }
            return string.Join("<br>", parts);
        }

        static string Beats(List<SignalUse> uses)
        {
            var list = new List<string>();
            foreach (var u in uses)
            {
                string b = string.IsNullOrEmpty(u.Beat) ? (u.File.StartsWith("reactions", StringComparison.Ordinal) ? "反应（日常）" : "—") : u.Beat;
                if (!list.Contains(b)) list.Add(b);
            }
            return string.Join("、", list);
        }

        static string Kinds(List<SignalUse> uses)
        {
            var list = new List<string>();
            foreach (var u in uses)
            {
                string k = SignalCatalog.Describe(u.Kind);
                if (!list.Contains(k)) list.Add(k);
            }
            return string.Join("、", list);
        }

        static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            return s.Length <= 70 ? s : s.Substring(0, 69) + "…";
        }

        static string Cell(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("|", "\\|").Replace("\n", " ");
    }
}
