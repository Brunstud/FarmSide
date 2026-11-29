using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    /// <summary>P0 wrap-up: how a script refers to a signal.</summary>
    public enum SignalUseKind
    {
        /// <summary>wait_signal &lt;pattern&gt; (each "a|b" alternative separately).</summary>
        Wait,
        /// <summary>lesson expect &lt;pattern&gt;.</summary>
        Expect,
        /// <summary>lesson on_wrong &lt;pattern&gt;.</summary>
        OnWrong,
        /// <summary>task header on=&lt;pattern&gt;.</summary>
        Trigger,
        /// <summary>A condition (when / if / wait_until / lead require=) reads a key the Director records from signals (seen.*, held.*, sleep state).</summary>
        Condition,
        /// <summary>emit / unlock (the script sends it; somebody else subscribes).</summary>
        Emit,
        /// <summary>receive &lt;item&gt; (B2): finished by the hand-over, which raises gift:&lt;item&gt;.</summary>
        Receive,
    }

    /// <summary>One place where a script uses a signal.</summary>
    public sealed class SignalUse
    {
        /// <summary>Pattern as written (may contain '*' / '?'), or the signal a condition key stands for.</summary>
        public string Signal;
        /// <summary>A concrete signal to send (wildcards filled with <see cref="SignalCatalog.Example"/>).</summary>
        public string Example;
        public SignalUseKind Kind;
        public string File;
        public string TaskId;
        public int Line;
        /// <summary>Source text of the step (or "when ..." / "on=...").</summary>
        public string Step;
        /// <summary>Outline beat from the nearest "# ---- D1-03 ..." heading above the task (or the heading text).</summary>
        public string Beat;
        /// <summary>Condition uses: the blackboard key that is read (seen.x / held.x / player_in_bed ...).</summary>
        public string Key;

        public bool Incoming => Kind != SignalUseKind.Emit && Kind != SignalUseKind.Receive;
        public override string ToString() => $"{Kind} {Signal} ({File}:{Line} {TaskId})";
    }

    /// <summary>
    /// P0 wrap-up: every signal the .story files wait for, react to, read through seen.* / held.* keys, or emit
    /// (debug panel "All signals" and Tools/Story/Export Signal Catalog). Pure: the caller passes file names and texts.
    /// </summary>
    public sealed class SignalCatalog
    {
        public readonly List<SignalUse> Uses = new List<SignalUse>();
        /// <summary>Ids of every task (used to tell task_done:&lt;story task&gt; from teammates' task_done:indoor_*).</summary>
        public readonly HashSet<string> TaskIds = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Files in scan order.</summary>
        public readonly List<string> Files = new List<string>();

        // ------------------------------------------------------------------ scanning

        /// <summary>Parse every file (name, text) and collect its signal uses. Parse errors are ignored (Validate reports them).</summary>
        public static SignalCatalog Scan(IEnumerable<KeyValuePair<string, string>> files)
        {
            var parsed = new List<(string File, List<StoryTask> Tasks, Dictionary<int, string> Beats)>();
            foreach (var f in files)
            {
                if (f.Value == null) continue;
                var result = StoryParser.Parse(f.Value, f.Key);
                parsed.Add((f.Key, result.Tasks, BeatHeadings(f.Value)));
            }
            return Build(parsed);
        }

        /// <summary>Catalog of an already loaded library (runtime; no beat headings).</summary>
        public static SignalCatalog FromLibrary(StoryLibrary library)
        {
            var byFile = new List<(string File, List<StoryTask> Tasks, Dictionary<int, string> Beats)>();
            if (library != null)
                foreach (var t in library.Tasks)
                {
                    int i = byFile.FindIndex(x => x.File == t.File);
                    if (i < 0) { byFile.Add((t.File, new List<StoryTask>(), new Dictionary<int, string>())); i = byFile.Count - 1; }
                    byFile[i].Tasks.Add(t);
                }
            return Build(byFile);
        }

        static SignalCatalog Build(List<(string File, List<StoryTask> Tasks, Dictionary<int, string> Beats)> parsed)
        {
            var catalog = new SignalCatalog();
            foreach (var (file, tasks, _) in parsed)
            {
                catalog.Files.Add(file);
                foreach (var t in tasks) catalog.TaskIds.Add(t.Id);
            }

            // Pass 1: patterns written in the scripts (they name the real signals, used to map seen.* keys back).
            foreach (var (file, tasks, beats) in parsed)
                foreach (var task in tasks)
                {
                    string beat = BeatAt(beats, task.Line);
                    if (task.OnSignal != null)
                        foreach (var alt in SignalPattern.Alternatives(task.OnSignal))
                            catalog.Add(SignalUseKind.Trigger, alt, file, task, task.Line, "on=" + task.OnSignal, beat);
                    foreach (var step in task.Steps) catalog.CollectPatterns(step, file, task, beat);
                }

            // Pass 2: condition keys, mapped back to the signals that record them.
            var known = catalog.ConcreteSignals();
            foreach (var (file, tasks, beats) in parsed)
                foreach (var task in tasks)
                {
                    string beat = BeatAt(beats, task.Line);
                    if (task.When != null) catalog.CollectKeys(task.When, known, file, task, task.WhenLine > 0 ? task.WhenLine : task.Line, "when " + task.When, beat);
                    foreach (var step in task.Steps)
                    {
                        Condition c = step is WaitUntilStep wu ? wu.Condition
                            : step is IfStep ifs ? ifs.Condition
                            : step is LeadStep lead ? lead.Require
                            : null;
                        if (c != null) catalog.CollectKeys(c, known, file, task, step.Line, step.Source, beat);
                    }
                }
            return catalog;
        }

        void CollectPatterns(Step step, string file, StoryTask task, string beat)
        {
            switch (step)
            {
                case WaitSignalStep ws:
                    foreach (var alt in SignalPattern.Alternatives(ws.Pattern)) Add(SignalUseKind.Wait, alt, file, task, step.Line, step.Source, beat);
                    break;
                case LessonExpectStep ex:
                    foreach (var alt in SignalPattern.Alternatives(ex.Pattern)) Add(SignalUseKind.Expect, alt, file, task, step.Line, step.Source, beat);
                    foreach (var w in ex.Wrongs)
                        foreach (var alt in SignalPattern.Alternatives(w.Pattern)) Add(SignalUseKind.OnWrong, alt, file, task, w.Line, "on_wrong " + w.Pattern, beat);
                    break;
                case ISignalWait other:   // receive (B2) and any later signal wait
                    foreach (var alt in SignalPattern.Alternatives(other.WaitPattern))
                        Add(step.GetType().Name == "ReceiveStep" ? SignalUseKind.Receive : SignalUseKind.Wait, alt, file, task, step.Line, step.Source, beat);
                    break;
                case EmitStep emit:
                    if (!emit.Signal.StartsWith("hint:", StringComparison.Ordinal)) Add(SignalUseKind.Emit, emit.Signal, file, task, step.Line, step.Source, beat);
                    break;
            }
        }

        void CollectKeys(Condition c, ICollection<string> known, string file, StoryTask task, int line, string source, string beat)
        {
            foreach (var key in c.Keys)
            {
                string signal = SignalForKey(key, true, known);
                if (signal == null) continue;
                var use = Add(SignalUseKind.Condition, signal, file, task, line, source, beat);
                use.Key = key;
            }
        }

        SignalUse Add(SignalUseKind kind, string signal, string file, StoryTask task, int line, string source, string beat)
        {
            var use = new SignalUse
            {
                Kind = kind, Signal = signal, Example = Example(signal), File = file, TaskId = task.Id, Line = line,
                Step = source, Beat = beat,
            };
            Uses.Add(use);
            return use;
        }

        /// <summary>Concrete (wildcard-free) incoming signals and examples of the patterns.</summary>
        public List<string> ConcreteSignals()
        {
            var list = new List<string>();
            foreach (var u in Uses)
                if (u.Incoming && !list.Contains(u.Example)) list.Add(u.Example);
            return list;
        }

        /// <summary>Distinct signal names (patterns) in first-seen order.</summary>
        public List<string> DistinctSignals(bool incomingOnly)
        {
            var list = new List<string>();
            foreach (var u in Uses)
                if ((!incomingOnly || u.Incoming) && !list.Contains(u.Signal)) list.Add(u.Signal);
            return list;
        }

        // ------------------------------------------------------------------ beat headings

        /// <summary>"# ---- D1-03 室内清扫 ..." headings: line number -&gt; beat ("D1-03") or the heading text.</summary>
        static Dictionary<int, string> BeatHeadings(string text)
        {
            var map = new Dictionary<int, string>();
            var lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (!l.StartsWith("#", StringComparison.Ordinal)) continue;
                string body = l.TrimStart('#').Trim();
                if (!body.StartsWith("----", StringComparison.Ordinal)) continue;
                body = body.TrimStart('-').Trim();
                if (body.Length == 0) continue;
                map[i + 1] = BeatId(body) ?? body;
            }
            return map;
        }

        /// <summary>"D1-03 室内清扫 09:30" -&gt; "D1-03" (null when there is no Dn-nn).</summary>
        public static string BeatId(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            for (int i = 0; i + 4 < text.Length; i++)
            {
                if (text[i] != 'D' || !char.IsDigit(text[i + 1]) || text[i + 2] != '-' || !char.IsDigit(text[i + 3]) || !char.IsDigit(text[i + 4])) continue;
                if (i > 0 && char.IsLetterOrDigit(text[i - 1])) continue;
                return text.Substring(i, 5);
            }
            return null;
        }

        static string BeatAt(Dictionary<int, string> beats, int line)
        {
            string best = null;
            int bestLine = -1;
            foreach (var kv in beats)
                if (kv.Key < line && kv.Key > bestLine) { bestLine = kv.Key; best = kv.Value; }
            return best ?? "";
        }

        // ------------------------------------------------------------------ keys <-> signals

        /// <summary>
        /// The signal that writes a recorded key so it becomes <paramref name="value"/>:
        ///   seen.x (true)        -&gt; the known signal whose seen / summary key is seen.x, else x with '.' -&gt; ':'
        ///                            (shapes: item_placed.a.b -&gt; item_placed:a@b, sowed.crop -&gt; sowed:plot_1:crop);
        ///   held.x               -&gt; item_pickup:x / item_drop:x;
        ///   player_in_bed        -&gt; player_in_bed / player_out_of_bed;  player_asleep -&gt; sleep:start / player_awake.
        /// Null when no signal can do it (seen.x = false, script keys, mode.free).
        /// </summary>
        public static string SignalForKey(string key, bool value, ICollection<string> knownSignals = null)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key == SignalMemory.PlayerInBedKey) return value ? SignalMemory.SignalInBed : SignalMemory.SignalOutOfBed;
            if (key == SignalMemory.PlayerAsleepKey) return value ? SignalMemory.SignalSleepStart : SignalMemory.SignalAwake;
            if (key.StartsWith(SignalMemory.HeldPrefix, StringComparison.Ordinal))
            {
                string item = key.Substring(SignalMemory.HeldPrefix.Length);
                return item.Length == 0 ? null : (value ? SignalMemory.PickupPrefix : SignalMemory.DropPrefix) + item;
            }
            // P1-b: player.in.<zone> is kept by the StoryZones; enter:/exit:<zone> move it (NPC state OnSignal).
            if (key.StartsWith(StoryZoneCatalog.PlayerInPrefix, StringComparison.Ordinal))
            {
                string zone = key.Substring(StoryZoneCatalog.PlayerInPrefix.Length);
                return zone.Length == 0 ? null : (value ? "enter:" : "exit:") + zone;
            }
            if (!key.StartsWith(SignalMemory.SeenPrefix, StringComparison.Ordinal) || !value) return null;

            if (knownSignals != null)
            {
                foreach (var s in knownSignals)
                    if (SignalMemory.SeenKey(s) == key) return s;
                foreach (var s in knownSignals)
                    if (SignalMemory.SummaryKey(s) == key) return s;
            }
            return GuessSignal(key.Substring(SignalMemory.SeenPrefix.Length));
        }

        /// <summary>Key part of a seen key ("task_done.indoor_sweep") -&gt; a signal that records it ("task_done:indoor_sweep").</summary>
        public static string GuessSignal(string part)
        {
            if (string.IsNullOrEmpty(part)) return null;
            var parts = part.Split('.');
            if (parts[0] == "item_placed" && parts.Length >= 3)
                return "item_placed:" + string.Join(".", parts, 1, parts.Length - 2) + "@" + parts[parts.Length - 1];
            if (parts[0] == "sowed" && parts.Length == 2 && !parts[1].StartsWith("plot", StringComparison.Ordinal))
                return "sowed:plot_1:" + parts[1];
            return part.Replace('.', ':');
        }

        // ------------------------------------------------------------------ examples

        /// <summary>
        /// A concrete signal for a pattern: the first alternative, with wildcards filled by sensible defaults
        /// ("tilled:plot_*" -&gt; tilled:plot_1, "sowed:plot_*:*" -&gt; sowed:plot_1:carrot, "gift:*" -&gt; gift:tea_cup,
        /// otherwise "*" -&gt; test, "?" -&gt; x).
        /// </summary>
        public static string Example(string pattern)
        {
            var alternatives = SignalPattern.Alternatives(pattern);
            string p = alternatives.Length > 0 ? alternatives[0] : "";
            if (!SignalPattern.HasWildcard(p)) return p;
            var parts = p.Split(':');
            string head = parts[0];
            for (int i = 0; i < parts.Length; i++)
            {
                string seg = parts[i];
                if (!SignalPattern.HasWildcard(seg)) continue;
                if (seg == "plot_*" || seg == "plot*") seg = "plot_1";
                else if (seg == "*") seg = DefaultArgument(head, i, parts.Length);
                parts[i] = seg.Replace("*", "1").Replace("?", "x");
            }
            return string.Join(":", parts);
        }

        static string DefaultArgument(string head, int index, int count)
        {
            switch (head)
            {
                case "tilled":
                case "fertilized":
                case "watered":
                case "harvested":
                    return "plot_1";
                case "sowed":
                    return index == 1 && count > 2 ? "plot_1" : "carrot";
                case "gift":
                case "item_pickup":
                case "item_drop":
                case "item_found":
                    return "tea_cup";
                case "enter":
                case "exit":
                    return "kitchen";
                case "player":
                    return "look_up";
                // G: the teammates' real arguments, so panel buttons send what the scene sends
                case "candle_lit": return "candle_1";
                case "chopped": return "carrot";
                case "washed": return "plate_1";
                case "fed": return "sheep";
                case "milked": return "cow";
                case "sheared": return "sheep";
                case "door_tamper": return "study_door";
                case "light_on": return "bedroom";
                default:
                    return "test";
            }
        }

        // ------------------------------------------------------------------ owners

        /// <summary>Suggested owner of a signal: "Yunfan" (indoor), "Zijian" (outdoor) or "Shicheng" (story / NPC / sleep).</summary>
        public string SuggestOwner(string signal, SignalUseKind kind) => SuggestOwner(signal, kind, TaskIds);

        public static string SuggestOwner(string signal, SignalUseKind kind, ICollection<string> storyTaskIds)
        {
            if (string.IsNullOrEmpty(signal)) return "?";
            if (kind == SignalUseKind.Emit)
            {
                if (signal.StartsWith("bgm:", StringComparison.Ordinal)) return "Shicheng（Main 的 BGM_Player 订阅）";
                if (signal.StartsWith("radio:", StringComparison.Ordinal)) return "Yunfan（收音机订阅）";
                if (signal.StartsWith("bed:", StringComparison.Ordinal)) return "Yunfan（床订阅）";
                if (signal.StartsWith("sfx:", StringComparison.Ordinal)) return "待定（音效播放方）";
                // R1 #008: Yunfan subscribes and decides which room items are reset (we reset nothing ourselves).
                if (signal.StartsWith("day_start:", StringComparison.Ordinal)) return "Yunfan（订阅；由 Yunfan 决定重置范围）";
                return "Shicheng";
            }
            // F2b: the names Yunfan's code already raises (SignalAliases.Renames; the old names we used are translated at the entry)
            string renamedOwner = SignalAliases.OwnerOf(SignalAliases.Canonical(signal));
            if (renamedOwner != null) return renamedOwner;
            if (signal.StartsWith("task_done:", StringComparison.Ordinal))
            {
                string id = signal.Substring("task_done:".Length);
                if (storyTaskIds != null && storyTaskIds.Contains(id)) return "Shicheng";
                if (id.StartsWith("indoor_", StringComparison.Ordinal)) return "Yunfan";
                if (id.StartsWith("outdoor_", StringComparison.Ordinal) || id.StartsWith("field_", StringComparison.Ordinal)) return "Zijian";
                if (id == "harvest") return "Zijian";   // R1: harvest summary of the field
                // F1: Yunfan's TaskTracker ids the Day 3 main line listens to (real sources of the fuse / gate key)
                if (id == "restore_power" || id == "get_gate_key") return "Yunfan（TaskTracker escape 组）";
            }
            // P1-a patch: StoryZones raise their own enter:/exit: (D2-07 enter:study no longer comes from Yunfan).
            foreach (var zonePrefix in new[] { "enter:", "exit:" })
                if (signal.StartsWith(zonePrefix, StringComparison.Ordinal) &&
                    StoryZoneCatalog.DefaultOf(signal.Substring(zonePrefix.Length)) != null)
                    return "Shicheng（StoryZone 自动发出）";
            foreach (var (prefix, owner) in OwnerRules)
                if (signal.StartsWith(prefix, StringComparison.Ordinal)) return owner;
            // G: anything else a teammate really raises (TeammateSignals: milked:cow, sheared:sheep, anomaly:*, ...)
            string real = TeammateSignals.OwnerOf(signal);
            if (real != null) return real;
            return "?（待定）";
        }

        static readonly (string Prefix, string Owner)[] OwnerRules =
        {
            // story / NPC / sleep systems (Shicheng)
            ("player:look_up", "Shicheng"), ("player_awake", "Shicheng"), ("sleep:", "Shicheng"), ("vision:", "Shicheng"),
            ("bed_refused", "Shicheng"), ("bed_too_early", "Shicheng"), ("gift:", "Shicheng（receive 接物）"), ("lesson_done:", "Shicheng"), ("story:", "Shicheng"),
            ("wrist_tag:", "Shicheng"), ("finale:", "Shicheng"), ("bedtime:", "Shicheng（剧情内部，BedtimeCurfew）"),
            // D3-B: the chase core (Director.Chase) sends these itself
            ("chase:", "Shicheng（追逐核心 ChaseTask）"),
            // D3-C: Day 3 main line (MainLineCoordinator). The real sources of the rest are still the panel (see Handoff).
            ("tea:", "Shicheng（危险茶 D3-C；tea:accepted 的真实来源 = 玩家抓杯子）"), ("drank:", "Shicheng（危险茶 D3-C）"), ("d3:", "Shicheng（D3-C 内部）"),
            ("social:", "Shicheng（找人 / 查看 / 尾随 D3-D 内部）"),
            // S6: VR player anchors (PlayerAnchorController)
            ("anchor:", "Shicheng（S6 PlayerAnchorController：anchor:enter:<名> 请求，anchor:ready:<名> 回答）"),
            // F1: registered so the flow lint finds an owner (NpcState emits kuri:hm; NpcDirector.ObserveDay emits day_tick:<n>)
            ("kuri:", "Shicheng（NpcState：detection 到 50）"), ("day_tick:", "Shicheng（A：每天经过 08:00 一次）"),
            // I-B: day1 d1_stars emits stargaze:start / stargaze:end; StargazeTwinkle (stronger star twinkle) subscribes
            ("stargaze:", "Shicheng（StargazeTwinkle 订阅）"),
            // I-C: day2 d2_fireside emits fireside:start / fireside:end (StoryBgmController cue "fireside")
            ("fireside:", "Shicheng（StoryBgmController 订阅）"),
            // P1: wake:start (day1 intro_wake) / ending_a:start|end (MenuSceneFlow) are read by StoryBgmController cues wake_box / ending_a
            ("wake:", "Shicheng（StoryBgmController 订阅）"), ("ending_a:", "Shicheng（StoryBgmController 订阅）"),
            // V0.2 B21: Yunfan has not returned it yet (Handoff_Yunfan R2 g); free_time d2_afternoon contact_on=
            ("knock:", "待队友（Yunfan R2 g：knock:study，16:00–18:00 敲书房门）"),
            // I-C: Day 1-2 task board counters; Zijian has not sent these two yet (Handoff_Zijian "木头与石头")
            ("collected:", "Zijian（待实现：collected:wood，见 Handoff_Zijian）"), ("mined:", "Zijian（待实现：mined:stone，见 Handoff_Zijian）"),
            ("board_done:", "Shicheng（I-C：任务板固定清单完成，只喂奖励表）"),
            ("alarm:", "Shicheng（警报占位；音频待补）"), ("chase1:", "Shicheng（A：追逐战 1 被抓后复位）"),
            ("gate_open:", "Zijian（FarmGateLock.cs:34，真实）"), ("fuse_installed", "待定（保险丝，队友未交付；暂用面板）"), ("control_max", "Shicheng（A：Control 达到 100）"),
            // R1: clicking her; V0.2 B04: KuriClickTarget (XR select on her body capsule) raises it; during the tea offer a click is tea:accepted instead
            ("npc:click", "Shicheng（KuriClickTarget：XR 点击栗子；递茶时点击 = 接茶喝下）"),
            // indoor interactions (Yunfan)
            // O1: NpcOutfit, after a swap that really happened (before the old "outfit:" rule)
            (OutfitKeys.SignalChangedPrefix, "Shicheng（NpcOutfit 换装完成）"),
            ("light_on:", "Yunfan"), ("light_off:", "Yunfan"), ("outfit:", "Yunfan（旧名，已改认 task_done:get_dressed）"), ("item_found:", "Yunfan"),
            ("item_placed:", "Yunfan"),
            // P1-a patch: the NPC director reads the XR selection itself (ItemCatalog); a teammate's signal is de-duplicated.
            ("item_pickup:", "Shicheng（XR 选中物自动识别）"), ("item_drop:", "Shicheng（XR 选中物自动识别）"), ("kettle_", "Yunfan"),
            ("stove_", "Yunfan"), ("tea_", "Yunfan"), ("player_in_bed", "Yunfan（床）"), ("player_out_of_bed", "Yunfan（床）"),
            ("door_tamper:", "Yunfan"), ("radio:", "Yunfan"), ("safe:", "Yunfan"), ("note_read:", "Yunfan"),
            // P1-b: Day 2 indoor (fireside, kitchen, night investigation)
            ("candle_lit:", "Yunfan"), ("fireplace_lit", "Yunfan"), ("radio_on", "Yunfan"), ("chopped:", "Yunfan"),
            ("pot_added:", "Yunfan"), ("stirred:", "Yunfan"), ("washed:", "Yunfan"), ("served:", "Yunfan"), ("cooked:", "Yunfan"),
            ("clue:", "Yunfan"), ("safe_open", "Yunfan"),
            // outdoor (Zijian)
            ("tilled:", "Zijian"), ("fertilized:", "Zijian"), ("sowed:", "Zijian"), ("watered:", "Zijian"),
            ("harvested:", "Zijian"), ("fed:", "Zijian"), ("milked:", "Zijian"), ("sheared:", "Zijian"), ("grave:", "Zijian"), ("enter:cemetery", "Zijian"),
            ("gate:", "Zijian"), ("enter:", "场景作者（AreaTrigger）"), ("exit:", "场景作者（AreaTrigger）"),
            ("noise", "交互 / 物理"),
        };

        /// <summary>
        /// P1-b: signals added by the scripts that StoryMasterOutline does not define yet (marked 新增 in the catalog, listed
        /// in the progress decision log). Key = signal, value = why.
        /// </summary>
        public static readonly Dictionary<string, string> AddedSignals = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["sfx:front_door"] = "P1-b：D2-08 远处的开门声（占位音效；总脉络只写了「一个音效」，没有信号名）",
            ["day_start:2"] = "R1 #008：Day 2 早上剧情发出；由 Yunfan 决定重置哪些环境物品（剧情自己不重置任何物品）",
            ["task_done:harvest"] = "R1：D2-03 收获的汇总信号（Zijian 的农田，收完即发；可以在自由时间里提前发）",
            ["task_done:cook_soup"] = "R1 / F2b：D2-04 菜做好了（Yunfan 的 SoupPot 搅拌完成时 TaskTracker 自己发；旧名 cooked:dish 仍被接受）",
            ["served:dish"] = "R1：D2-04 菜盛好上桌的汇总信号（Yunfan 的厨房；替代 served:plate_1 / plate_2）",
            [FreeTime.ClickSignal] = "R1 / V0.2 B04：玩家点击栗子（KuriClickTarget；面板也可发），自由时间里算「找到她」，其余时候 react_click 转身看玩家；递茶时点击改发 tea:accepted",
            [BedtimeCurfew.SignalStart] = "R2-P1：Day 1–2 晚安后开始睡前计时（剧情内部，Director 的 BedtimeCurfew 订阅；不需要队友）",
            [ChaseTask.SignalStart] = "D3-B：追逐开始（chase start；危险茶 / 追逐战 1 共用）",
            [ChaseTask.SignalLost] = "D3-B：连续 6 s 看不见玩家，转入局部搜索",
            [ChaseTask.SignalCaught] = "D3-B：抓到玩家（1 m 内连续 0.4 s 且无遮挡），之后调 DeathCoordinator.Die(cause)",
            [ChaseTask.SignalEnd] = "D3-B：追逐结束（抓到、chase stop 或导演中止）",
            ["tea:offer"] = "D3-C：她左手把杯子递出且邀请台词说完（reaching out；V03-R 起 10 s 计时从这里开始，点击栗子或杯子 = 接茶）",
            ["tea:accepted"] = "D3-C / V0.2 B04：玩家点击栗子或杯子 = 接茶喝下（面板也可发）；杯子 0.8 s 缩小消失后 drank:tea 与 DeathCoordinator.Die(Tea)",
            ["tea:expired"] = "D3-C：递杯 10 s 未接（面板发也按同一次结算）；之后加糖台词、杯子放在原地、取刀、Tea 追逐",
            ["story:farm_life_begin"] = "会话 E / S2：结局 B 晨起两句说完（ending_b_house 最后一步；任务没跑成时由 MenuSceneFlow 补发），Farm Life 开始；目前无人订阅；不会停《夢灯籠》",
            ["farm_work:start"] = "V03-B：B03 农场劳动音乐开始（day1 d1_field 到达农田后发；StoryBgmController cue farm_work 订阅，Q1：Day 1 起这首稻香一直续播到 stargaze:start（不吃 task_done:d1_field / 迟滞，睡觉丢掉）；Day 2/3 另认任何 tilled/sowed/fertilized/watered/harvested:plot_*，迟滞 45 s，锄一下不重播）",
            ["farm_work:end"] = "V03-B：B03 农场劳动音乐结束（预留，目前无人发；Day 2/3 的 cue 在 45 s 无农活后自己结束；Day 1 续播中忽略它）",
            ["cemetery_talk:start"] = "V03-B：B05 墓地谈话音乐开始（day1 d1_graves 到墓地后发；cue graves，task_done:d1_graves 结束）",
            ["lunch:seated"] = "V03-B：B07 午餐音乐开始（day2 d2_lunch 玩家坐定后发；cue lunch，task_done:d2_lunch 结束）",
            ["wake:start"] = "P1：起床八音盒开始（day1 intro_wake 开头发；之后每次起床用 player_awake，死亡后的新复制体醒来也一样；cue wake_box，player_out_of_bed / task_done:intro_wake 淡出，40 s 迟滞兜底）",
            ["ending_a:start"] = "P1：Ending A 歌曲开始（MenuSceneFlow：进入菜单场景后；cue ending_a）",
            ["ending_a:end"] = "P1：Ending A 歌曲结束，交给菜单曲（MenuSceneFlow：名单后回到 Revealed 菜单，或结局失败 / 跳过时）",
            ["ending_b:welcome"] = "V03-B：B12 重逢短 cue 开始（MenuSceneFlow.Endings，Kuri 说第一句重逢前；cue reunion）",
            ["ending_b:blackout"] = "V03-B：B12 重逢 cue 结束（MenuSceneFlow.Endings，黑幕与《夢灯籠》启动前一刻）",
            ["study_gramophone:play"] = "V03-B：B09-S 书房留声机开始播放（Yunfan 的留声机 AudioSource 发；这里只有 cue gramophone 的接口，目前没有人发）",
            ["study_gramophone:stop"] = "V03-B：B09-S 书房留声机停止 / 玩家离开（Yunfan 发；目前没有人发）",
            ["alarm:on"] ="B01：正门警报开始（AlarmPlayer 循环播放，旧门解锁后停止）",
            ["alarm:loop_on"] = "V1.0：警报状态开始（AlarmPlayer 状态边沿，读档回来也会发；StoryBgmController cue chase1 订阅，延迟 1.2 s 后 Chase Pulse 淡入，警报自己在 solo 之后淡出）",
            ["alarm:loop_off"] = "V1.0：警报状态结束（旧门解锁 / Finale / 结局 B；cue chase1 结束）。追逐 1 死亡重试不发（状态没变）",
            ["finale:deep"] = "V1.0：Finale 入口已在身后关闭（玩家首次越过 returnDoorLightZ，返回门亮起；每次死亡 / 放弃重来后再发一次）；cue basement_explore（Double Back）结束，cue finale（Nightmare Assembly Line）开始",
            ["tea_evening:start"] = "V1.0：Day 1 傍晚沏茶音乐开始（day1 d1_tea 开头发；cue tea_evening，task_done:d1_tea 结束）",
            ["sheep_care:start"] = "V1.0：Day 2 打理羊圈音乐开始（day2 d2_sheep 开头发；cue sheep_care，task_done:d2_sheep 结束）",
            ["d3:face_angry"] = "D3-C：凶狠表情（NpcFaceDriver.Override；红光暂缺）",
            ["d3:plea_start"] = "V03-R：旧门核心句说完（d3_basement 发出），MainLineCoordinator 开始看玩家是否停留：停留则按 Affection / Anxiety 各补一句（玩家离开即停）",
            ["social:arrived"] = "D3-D：找人 / 查看走到位（d3_social_find / d3_social_check 发出，SocialCoordinator 接着说话）",
            ["kuri:hm"] = "D3-D：detection 到 50，她「Hm?」（d3_hm 反应；只在 Day 3+ 正式自由模式由 NpcState 发出）",
            ["day_tick:*"] = "D3-A：每天经过 08:00 一次（睡眠跳时 / 自然流逝 / 死亡后 08:30 共用；同时写黑板 day）",
            ["anchor:enter:*"] = "S6：剧情请求把玩家吸附到 PlayerAnchor_<Stargaze|Lunch|Fireside>（stargaze / lunch / fireside；day1 d1_stars、day2 d2_lunch / d2_fireside 发出）。点位缺失 / 未确认 / 玩家太远 / 无 XR rig 时跳过，但照样回 anchor:ready",
            ["anchor:ready:*"] = "S6：吸附完成（或被跳过）：PlayerAnchorController 回答 anchor:enter；脚本 wait_signal 它再开音乐 / 对话",
            ["anchor:release"] = "S6：剧情结束这一幕，让玩家站回原位并解锁移动 / 传送（也由结束信号、追逐、睡眠、死亡、场景卸载、看门狗触发）",
            ["anchor:released"] = "S6：解锁完成（PlayerAnchorController 发出，目前无人订阅）",
            ["social:done"] = "D3-D：这次找人 / 查看 / 尾随结束（SocialCoordinator 发出，d3_social_* 任务随之结束）",
            ["keywatch:done"] = "U-B：她看到玩家拿着钥匙的这一次结束（放下 / 被别的事接管；KeyWatchCoordinator 发出，d3_key_hold 任务随之结束）",
            [ChaseTask.SignalStatePrefix + "*"] = "D3-B：追逐状态切换 chase:state:<prepare|chase|lost|search|patrol|guard|caught|exit>",
        };

        /// <summary>Parameter shape of a signal for the catalog ("tilled:plot_&lt;n&gt;", "sowed:plot_&lt;n&gt;:&lt;crop&gt;").</summary>
        public static string ParameterFormat(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return "";
            if (signal.StartsWith("sowed:", StringComparison.Ordinal)) return "sowed:plot_<n>:<crop>（crop = carrot / tomato）";
            if (signal.StartsWith("item_placed:", StringComparison.Ordinal)) return "item_placed:<itemId>@<placeId>";
            // F2b: the bed appends the current story day; the plain form is accepted as well (SignalAliases.TryStripDay)
            if (signal == SignalMemory.SignalInBed || signal == SignalMemory.SignalOutOfBed) return signal + ":<n>（n = 当天剧情天数；无天数的写法也认）";
            var parts = signal.Split(':');
            if (parts.Length == 1) return "（无参数）";
            var sb = new StringBuilder(parts[0]);
            for (int i = 1; i < parts.Length; i++)
            {
                string seg = parts[i];
                if (seg.StartsWith("plot_", StringComparison.Ordinal)) seg = "plot_<n>";
                else if (seg.StartsWith("plate_", StringComparison.Ordinal)) seg = "plate_<n>（两个盘子：plate_1、plate_2）";
                else if (seg == "*" ) seg = "<id>";
                sb.Append(':').Append(seg);
            }
            return sb.ToString();
        }

        public static string Describe(SignalUseKind kind)
        {
            switch (kind)
            {
                case SignalUseKind.Wait: return "wait_signal";
                case SignalUseKind.Expect: return "lesson expect";
                case SignalUseKind.OnWrong: return "lesson on_wrong";
                case SignalUseKind.Trigger: return "on= 触发";
                case SignalUseKind.Condition: return "条件读 seen/held";
                case SignalUseKind.Emit: return "emit（剧情发出）";
                case SignalUseKind.Receive: return "receive（接物后自动发出）";
                default: return kind.ToString();
            }
        }

        internal static string Format(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
