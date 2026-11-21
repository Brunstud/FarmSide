# P0 无人值守任务进度

> 开始：2026-11-21 · 执行者：Claude（无人值守）· 规则：只改 Assets/Shicheng/，不动 git 状态，不开 Unity

## 1. 状态总览

- [x] ① 点位代码同步 — 完成（文档同步放在 ⑥）
- [x] ② DSL 扩展 — 完成（P0DslTests 离线全过）
- [x] ③ 跑步（根运动） — 完成（代码 + 编辑器命令；Animator 需要你在 Unity 里执行菜单）
- [x] ④ 领路 lead — 完成（P0MoveTests 16 个用例离线全过）
- [x] ⑤ Day 1 节拍表 + day1.story — 完成（离线校验 0 错误 0 警告；P0Day1Tests 3 个用例）
- [x] ⑥ 测试与收尾 — 完成（最终离线 PASS 166 / FAIL 8，8 个均为基线环境限制）
- [x] ⑦ 玩家心声字幕（Stretch） — 完成（think 指令 + PlayerVoiceSubtitle；Finale 只加了适配方法）
- [x] ⑧ 早安/晚安 Reaction 与犯困（Stretch） — 完成（reactions.story 新增 4 个任务；P0DailyTests 7 个用例）

## 2. 当前进行中

全部完成（①–⑧）。最后一步：最终总结已写在第 8 节。没有进行中的子任务。

## 3. 已修改/新增文件清单

- `Scripts/Editor/StoryPointsSetup.cs`：Points 清单改为 26 个（与 StoryPoints.md 一致）；Setup 时把唯一的 Day1_PlayerSpawn 迁移为 WakeSpawn（保留姿态与 configured）；Day2_WakeSpawn/FarmLife_PlayerSpawn 与 WakeSpawn 同位置（<1 cm）才自动删除，否则报告；Validate 报告已合并/已删除的旧 ID；Setup 时 NpcStatsConfig 的 cook/eat/sleep 点为空才填。
- `Menu/Runtime/MenuFarmSpawn.cs`：新增 `WakeSpawnId`、`Legacy*` 常量；`Day1SpawnId`/`FarmLifeSpawnId` 保留但值改为 WakeSpawn；默认路径改为 WakeSpawn，找不到时回退 Day1_PlayerSpawn 并警告。
- `Menu/Runtime/MenuSceneFlow.cs`：Farm Life 出生点改为 WakeSpawn，缺失时依次回退 FarmLife_PlayerSpawn、Day1_PlayerSpawn 并警告。
- `Menu/Runtime/MenuConfig.cs`：day1SpawnPath 的 Tooltip 改为 WakeSpawn（字段与默认值不变，留空 = 默认路径）。
- `Story/Core/NpcState.cs`：`sleepPoint` 默认值 `study_room`。
- `Story/Data/NpcStatsConfig.asset`：sleepPoint 原为空 → `study_room`（cook/eat 本来就对）。
- `Story/Core/Routine.cs`：schedule.csv 新增可选列 `weight`（ScheduleEntry.Weight，默认 1，P1 用）；RoutineCsv 支持可选列（列名后缀 `?`）。
- `Story/Core/SignalPattern.cs`：`|` 多选一（全局生效：wait_signal、on=、rewards.csv 都可用）；`Alternatives()`；F11 的 Example 取第一个分支。
- `Story/Core/SignalMemory.cs`（新）：seen.* / held.* / wait.matched 的键转换与记录；`IsSystemKey`、`IsSaved`。
- `Story/Core/Steps.cs`：WaitSignalStep 命中时写 `wait.matched`；新增 `WaitUntilStep`；SayStep 新增 `Tone`。
- `Story/Core/StoryParser.cs`：`wait_until <条件> [timeout=] [else=] [nudges=]`（条件为自由文本，只剥离末尾选项）；`say/line/intro/praise/fail_soft` 支持 `tone="..."`（只能用于本处定义文本的台词）。
- `Story/Core/LineTable.cs`：LineEntry.Tone；lines.csv 可选 `tone` 列。
- `Story/Core/StoryLibrary.cs`：内联与 CSV 文本相同但 tone 不同 → 警告（CSV 为准）。
- `Story/Core/Voice.cs`：TTS 导出 Fish Audio S2 格式 `[tone] 文本`（先去内部标签；有 tone 时不再加 S1 情绪前缀）；Hash 含 tone（tone 为空时与旧哈希相同）；VoiceCheck 警告 tone 含方括号。
- `Story/Core/Blackboard.cs`：`Set` 拒绝 seen.*/held.*（只读，警告一次）；LoadFromDictionary 对系统键走 SetSystem。
- `Story/Core/Director.cs`：`RecordSignals`（默认 true），PostSignal 先写 seen/held 再分发给各层。
- `Story/Core/StorySave.cs`：存档不含 held.*；读档 seen.* 走 SetSystem。
- `Story/Core/StoryValidator.cs`：seen./held./wait.matched 视为已知键；脚本写 seen./held. 或 var 声明 → 只读警告。
- `Story/Core/StoryModel.cs`：StoryRefs.WaitSignal 按 `|` 拆开（Integration Check 分别列出）。
- `Story/Editor/StoryVoiceTools.cs`：Export Inline Lines 带出 tone；表头没有 tone 列时自动在表头追加。
- `Story/Data/lines.csv`：表头追加 `tone` 列（旧行不变）。
- `Story/Tests/EditMode/P0DslTests.cs`（新）：② 的 21 个用例。
- `Story/Core/Gait.cs`（新）：`NpcGait`、可选接口 `IGaitActor`、`GaitLimits`（0.8–1.25）。
- `Story/Core/Steps.cs`：`GaitStep`（gait run|walk [speed]）；GotoStep/ApproachStep 的 `Run`（本步跑、结束或被打断时恢复原步态）。
- `Story/Core/StoryParser.cs`：`gait`、`goto <id> [run]`、`approach player [距离] [run]`、`lead ...`。
- `Story/Core/LeadStep.cs`（新）：`lead` 状态机（前进/等待/回追/回追后说话/到达）+ 可选接口 `ILeadActor`（玩家到目标点的路径距离）。
- `Story/Core/StoryValidator.cs`：lead 的 chat=<前缀> 找不到台词 → 警告。
- `Scripts/NPC/NPCMotor.cs`：`enum Gait`、`SetGait(Gait, speed)`、`runSpeed`（0.8–1.25）、`runToWalkDistance`（离目标 1.6 m 内跑改走，由走路的停步落点）、Animator 参数 `IsRunning`/`RunSpeed`（缺失时警告一次并走路）；跑速完全来自 Run 片段根运动 × RunSpeed。
- `Scripts/Editor/NPCRunSetup.cs`（新）：菜单 **FarmSide/Tools/Build/NPC/Add Run To Locomotion Animator**（幂等、Undo 一步）。
- `Scripts/Editor/NPCSetup.cs`：几个辅助方法改为 internal；Build Locomotion Animator 末尾自动调用 NPCRunSetup（重建后不丢 Run）。
- `Story/Runtime/NpcActor.cs`：实现 `IGaitActor`、`ILeadActor`；身体快照包含步态；ResetBody 回到走路。
- `Story/Runtime/NpcDirector.cs`：F11 对 lead 把测试玩家传送到她面前；对 wait_until 打印提示。
- `Story/Tests/EditMode/TestSupport.cs`：FakeActor 实现 IGaitActor、ILeadActor（日志 `gait run 1.1`；`PlayerToTarget` 可设）。
- `Story/Tests/EditMode/P0MoveTests.cs`（新）：③④ 的 16 个用例。
- `Story/Core/SignalMemory.cs`：三段及以上的信号额外记一个「首段.末段」键（`sowed:plot_1:carrot` → `seen.sowed.carrot`），用于「任意地块」。
- `Story/Data/Scripts/day1.story`：替换空占位，D1-01 ~ D1-09 共 11 个任务（含 2 个 interrupt=story 反应、睡前约束），77 句内联英文台词，全部带 tone 和中文注释。
- `Docs/Day1_BeatSheet.md`（新）：逐节拍的触发/点位/行为/信号/提示/台词 id/affection/队友信号/待 B2。
- `Story/Tests/EditMode/P0Day1Tests.cs`（新）：day1.story + lines.csv + reactions.story 校验 0 错误、台词都有稳定 id 和 tone 且为英文、日程表与点位一致（用相对路径 `Assets/Shicheng/Story/Data`，Editor 的工作目录是项目根）。
- `Docs/StorySystem.md`：DSL 表补 gait/lead/wait_until/tone/A|B；日程说明更新；信号表补 sowed/player_in_bed/占位信号；第 11 节改指向 Day1 草稿；新增第 16 节「P0 扩展」。
- `Docs/StoryPoints.md`：代码同步改为「已完成」并写明迁移/回退规则。
- `Docs/EndingProgress.md`、`Docs/Menu.md`：Farm Life / Day 1 出生点改为 WakeSpawn（含回退说明）；Day 1 开场草稿说明。
- `Docs/TODO_Shicheng.md`：删除已完成项（点位同步、DSL 扩展、跑步、领路、tone、FarmLife 出生点同步），新增遗留项。
- `KuriSubtitle/Runtime/PlayerVoiceSubtitle.cs`（新）：玩家心声字幕（共享实例、淡蓝 #BFD8FF、视线前 1.4 m 低 0.15 m、出现后固定）；Finale 适配方法 ConfigureLayout/Speak(view, distance)。
- `KuriSubtitle/Runtime/SubtitlePlayer.cs`：新增只读属性 `FontSet`。
- `KuriSubtitle/Runtime/SubtitleStyle.cs`、`KuriSubtitle/Styles/Style_En.asset`、`Style_Zh.asset`：说话人表新增 `player_voice`（#BFD8FF）。
- `Story/Core/Steps.cs`：`ThinkStep`；`Story/Core/Gait.cs`：可选接口 `IInnerVoice`；`StoryParser.cs`：`think` 指令（内联台词 speaker = player_voice）。
- `Story/Core/LineTable.cs`：`PlayerVoiceSpeaker`、`IsVoiced()`；`Voice.cs`：心声台词不导出 TTS、不报缺语音。
- `Story/Runtime/NpcActor.cs`：实现 `IInnerVoice`（首次使用时复制 NPC 字幕的英文样式与字体）。
- `Story/Data/Scripts/day1.story`：两处心声从 `emit voice:` 占位改为 `think`。
- `Story/Core/SignalMemory.cs`：睡眠状态信号 → 只读、不存档的 `player_in_bed`、`player_asleep`。
- `Story/Data/reactions.story`：新增 `react_good_morning`、`react_good_night`、`react_bed_refused`、`bedtime_drowsy`（可 call）及键 `bed_locked`、`wake.after_death`、`night.greeted`。
- `Story/Data/Scripts/day1.story`：`var day 1`；`d1_bedtime` 改为 `call bedtime_drowsy` 后 `set day 2`。
- `Story/Tests/EditMode/P0DailyTests.cs`（新）：⑧ 的 7 个用例。
- `Story/Data/schedule.csv`、`routes.csv`、`activities.csv`：按总脉络第 8 节改写，英文标签，点位改对（night_return 终点改 study_room），activities 增加 window/weight/game_minutes/energy_per_game_hour 说明列（解析器按表头取列，忽略这些列）。

## 4. 决策记录

| 时间 | 问题 | 选择 | 理由 |
|---|---|---|---|
| ① | 现有 RoutinePlanner 是「第一个覆盖当前时刻的时段」，第 8 节的时段窗口互相重叠 | schedule.csv 写成**不重叠**的一天安排（每行活动都落在第 8 节允许的窗口内），并加 `weight` 列；窗口/时长/体力写进 activities.csv 的说明列 | 现在的日程能正常跑；P1 做权重随机时直接读这些列，不需要再查文档 |
| ① | 公开常量 `MenuFarmSpawn.Day1SpawnId`/`FarmLifeSpawnId` 要不要删 | 保留，值改为 `WakeSpawn`；新增 `WakeSpawnId` 与 `Legacy*` | 保持公开 API 兼容 |
| ① | Day1_PlayerSpawn 在 WakeSpawn 已存在时 | 只报告，不自动删 | 它是迁移源，最保守 |
| ② | `|` 只给 wait_signal 还是全局 | 全局（SignalPattern.Match） | 改动最小、行为一致；以前 `|` 不会出现在信号里，兼容 |
| ② | wait.matched 写什么 | 写**实际收到的信号**，每个 wait_signal 命中都写 | 有通配符时比写分支模式更有用 |
| ② | seen/held 的只读怎么实现 | Blackboard.Set 拒绝这两个前缀（系统走 SetSystem）；NpcKeys 不动 | 原 IsOwned 会让存档跳过 seen.*，与「存档包含 seen.*」冲突 |
| ② | hint:<文本> 是否记 seen | 不记 | 自由文本会生成大量无意义的键 |
| ② | tone 在 tts_export.csv 里加列吗 | 不加列，直接写进 text 列（`[tone] 文本`） | 现有测试锁定了 CSV 表头；S2 本来就要求提示写在文本里 |
| ② | `say <csv里的id> tone=...` | 报错 | tone 属于台词定义，引用处改 tone 会和 CSV 冲突 |
| ③ | X Bot@Running.fbx 现在是 Generic | 命令按 NPCSetup 现有流程把它改成 Humanoid（循环、旋转/高度烘焙、XZ 作根运动）再用 | 与 Walk 片段同一管线；重新导入不在 Undo 内（已写进报告） |
| ③ | 跑到目标附近怎么停 | 离目标 < runToWalkDistance(1.6 m) 时 IsRunning=false，先切回 Walk，再用原来的走路停步 | 不需要跑步停步片段，落点精度与走路一致 |
| ③ | Run 的过渡优先级 | 把进入 Run 的过渡放到各状态过渡列表最前 | 否则 Idle→StartWalk（只看 IsMoving）总会先命中；不用改原有过渡条件 |
| ③ | 步态接口 | 新的可选接口 IGaitActor/ILeadActor，不改 INpcActor | INpcActor 的其他实现不受影响，向后兼容 |
| ④ | 回追后说哪句 | 新增可选 `catchup=`，没写就用 `else=` | 规格只说「说一句」，没给参数；不写时行为与规格一致 |
| ④ | near~wait 之间 | 迟滞：前进中保持前进，等待中保持等待（回到 ≤ near 才继续） | 避免在阈值附近来回切换 |
| ④ | require 不满足时的提示延迟 | 0.5 s（落后等待是 3 s） | 掉了东西要立刻提醒；落后的提示按规格 3 s |
| ④ | 到达后玩家走远 | 只等待，不回追 | 规格的到达状态只有 wait_player |
| ④ | chat= 的写法 | 含逗号 = 台词 id 列表；否则 = id 前缀 | 两种都在规格里（「lineId前缀或line组」） |
| ⑤ | Day 1 从 08:30 开始，但 Menu 的 `Day1StartHour` 是 06:00 | 不改 Menu 常量；`intro_wake` 第一步 `clock jump 8.5 0`（黑屏中瞬间跳） | 不动 Menu 流程，回退只需改脚本 |
| ⑤ | 播种「两样都种」需要「任意地块」 | 约定队友信号 `sowed:plot_<n>:<crop>`（总脉络例子 seen.sowed.plot_1.carrot 的格式），SignalMemory 额外记 `seen.sowed.<crop>` | 总脉络没写播种信号名；这是与例子一致、最少新增的做法 |
| ⑤ | 看星星「抬头 > 45° 保持 3 s」没有信号 | 用「玩家走到她 2.5 m 内后再等 3 s」代替，节拍表标「待 B2」 | 不新增信号；之后有了抬头信号只需把 `wait 3` 换成 `wait_signal` |
| ⑤ | 墓地「看向某块墓」的台词 | 用 `line` 定义但不播放 | 需要墓碑和注视信号（未定义）；先保证台词 id 稳定 |
| ⑤ | 睡前约束需要「上床」信号 | 使用 ⑧ 规格里的 `player_in_bed` | ⑧ 本来就要定义它；属于新增信号，已在节拍表列出 |
| ⑤ | 翻地/施肥/浇水是否必须 | 两次提醒后继续（不卡关）；换衣服、清扫三项、播种两样、泡茶各步为必须 | 总脉络只对换衣服、播种明确「必须」；家务和泡茶是逐步教学 |
| ⑤ | 开场她在哪里 | `goto bedroom_door` 后再进门 | 没有瞬移指令；节拍表标「待 B2：开场前瞬移到门外」 |
| ⑤ | 「之后再开灯说 Thanks!」与手镜事件 | 写成 `priority=reaction interrupt=story once` | Day 1 剧情任务首尾相接，普通反应没有机会启动 |
| ⑦ | 心声台词要不要配音 | 不配音：speaker = player_voice，TTS 导出与缺语音检查都跳过 | 玩家没有声音；避免把玩家台词当成栗子的语音导出 |
| ⑦ | 心声字幕放哪个程序集 | KuriSubtitle（与 SubtitlePlayer 同一处），Story 通过可选接口 IInnerVoice 调用 | Core 不能引用 KuriSubtitle；Finale 也能直接用 |
| ⑦ | Finale 的 InnerVoice | 只加适配方法，EntryGate 不改 | 规格要求不改 Finale 行为 |
| ⑧ | 规格里的 player_awake / player_in_bed 是信号还是键 | 两者都是 B2 的**信号**；黑板用 `player_in_bed`、`player_asleep`（系统写、只读、不存档） | 用「醒着」做键需要默认 true，读档/清空黑板后会变成 false；用 asleep 默认 false 更安全 |
| ⑧ | 早安从哪天开始由反应负责 | `day >= 3`；Day 1、2 的早晨由剧情节拍自己说 | 避免与 D1-01 / D2-01 重复问候；`day` 由每天的脚本写 |
| ⑧ | 晚安怎么知道「她要去睡」 | 用镜像键 `activity == "sleep"` | 体力/作息的新规则是 P1；现在的日程 0–8 点 sleep |
| ⑧ | 睡前犯困放哪 | reactions.story 的 `bedtime_drowsy`（priority=routine，只能 call），Day 1/2 剧情调用 | 一处实现，两天共用；计时在剧情里，画面只发请求 |
| ① | 晨间 `wake` 时段（6–7 点 bed_side） | 从 schedule.csv 去掉（活动定义保留） | 早安改由 Reaction 负责（⑧），她 08:00 前在书房睡 |

## 5. 编译结果

- 工具：scratchpad 下 `cc.py`（Unity 自带 Roslyn 4.10：`Editor/Data/NetCoreRuntime/dotnet.exe` + `DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll`，按 csproj 的引用与宏，Assets/Shicheng 下文件按目录归属程序集重新收集，顺序 Core → KuriSubtitle → Assembly-CSharp → Story.Tests → KuriSubtitle.Editor → Assembly-CSharp-Editor）。
  注意：Mono 自带 csc 只支持到 C# 8，会把 NpcDirector 的 C# 9 目标类型条件表达式误报为错误，不要用它。
- 离线测试：scratchpad 下 `runner/Runner.exe`（反射跑 NUnit [Test]/[TestCase]，Mono 运行，工作目录 = 项目根）+ `rt.sh`；`runner/Validate.exe` 离线校验 day1.story + reactions.story + 日程表。
- **基线（改动前）**：PASS 115 / FAIL 8。8 个失败全部是离线环境限制（JsonUtility 原生调用 ×7、Application.dataPath ×1），在 Unity 里应通过：SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.ShippedTestScriptValidatesAgainstShippedLines。
- **最近一次（2026-11-21，全部改动完成后）**：6 个程序集（Story.Core、KuriSubtitle、Assembly-CSharp、Story.Tests、KuriSubtitle.Editor、Assembly-CSharp-Editor（含 Menu M7 测试））**0 错误**；离线测试 **PASS 166 / FAIL 8**（失败的 8 个与基线完全相同）。新增 51 个用例：P0DslTests 25、P0MoveTests 16、P0Day1Tests 3、P0DailyTests 7，全部通过。day1.story + reactions.story 校验：24 个任务，0 错误 0 警告。

## 6. 需要在 Unity 里执行的菜单命令与测试清单（累计，按顺序）

1. 等 Unity 重新编译完成，看 Console 没有编译错误。
2. **Test Runner → EditMode → Run All**：原有 122 个 + Menu M7 + 新增 51 个（P0DslTests、P0MoveTests、P0Day1Tests、P0DailyTests）。离线跑不了、请重点看的 8 个：SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.ShippedTestScriptValidatesAgainstShippedLines。P0Day1Tests / P0DailyTests 用相对路径读 `Assets/Shicheng/Story/Data`（Editor 工作目录 = 项目根）。
3. **FarmSide → Open All Scenes**，然后 **FarmSide → Tools → Build → NPC → Setup Story Points**：
   - `Day1_PlayerSpawn` 会被改名为 `WakeSpawn`（位置、朝向、Confirm 状态不变，可 Ctrl+Z）；
   - Console 会报告旧 ID（Day2_WakeSpawn、FarmLife_PlayerSpawn、mirror_search、tea_table、stargazing、front_gate、front_gate_alarm、midnight_cemetery），确认后手动删除；
   - 新点位生成在 (0,0,0)，摆放见下面第 8 节；摆好后选中 → **Confirm Selected Story Points** → **Validate Story Points** → 保存 Shicheng_NPC。
4. **FarmSide → Tools → Build → NPC → Add Run To Locomotion Animator**：`X Bot@Running.fbx` 会被改成 Humanoid（循环、XZ 根运动）并加 Run 状态、IsRunning/RunSpeed 参数。打开 `Animations/NPC_Locomotion.controller` 检查 Run 与过渡（进入 Run 的过渡排在各状态第一位）。
5. **FarmSide → Tools → Validation → Story → Validate All Scripts**：应 0 错误（日程表新格式、lines.csv 新表头 tone、day1.story、reactions.story）。会有"缺语音"的汇总警告（正常）。
6. （可选）**FarmSide → Tools → Build → Story → Export TTS Script**：检查 `Story/Data/Export/tts_export.txt` 中 Day 1 台词为 `[tone] text` 格式、没有 `L_d1_think_*` / `L_r_think_*`（心声不配音）。
7. 进 Play（Main + Start）走一遍 Day 1：点位没摆好时她会在 goto/lead 上卡 15 s 后跳过并警告。没有队友信号时，用 StoryDebugOverlay 的 1–6 / Ctrl+1–6（Inspector 可改成 Day 1 的信号）或 F11（lead：传送测试玩家；wait_signal：发匹配信号）推进。**注意**：`wait_until seen.*` 只能靠真的发信号来满足（seen.* 只读）。
8. 跑步检查：在 Sandbox 的 NpcDirector 右键 Start Task 跑一个含 `goto <点> run` 的任务（或 day1 的回追），看脚步是否打滑、靠近目标是否先切回走路再停。

## 7. 交接说明

- 新会话：先读本文件第 1、2 节。①–⑧ 全部完成，没有进行中的子任务。
- 改代码后的验证：scratchpad 的 `python cc.py all`（编译 6 个程序集）→ `sh rt.sh [过滤词]`（离线测试）→ `runner/Validate.exe <Story/Data 路径>`（校验 day1 + reactions + 日程）。scratchpad 可能被清理；脚本思路见第 5 节，可按需重建。
- 不要用 Git Bash 的 `sed -i` 改文件（会把 CRLF 改成 LF）；用 Edit 工具或保留换行的 Python。

## 8. 最终总结

### 完成了什么

1. **点位同步**：StoryPointsSetup 改为 26 个点位；Setup 自动把 `Day1_PlayerSpawn` 迁移为 `WakeSpawn`；Day 1 / Farm Life 都从 `WakeSpawn` 出生（旧 ID 回退一个版本并警告）；NpcStatsConfig 的 sleepPoint = study_room；日程三张表按第 8 节改成英文标签和正式点位，schedule.csv 加 `weight` 列。
2. **DSL**：`wait_signal A|B`（+ `wait.matched`）、`wait_until <条件>`、自动记录 `seen.*` / `held.*`（只读，存档含 seen 不含 held）、`tone="..."` + lines.csv tone 列 + Fish Audio S2 导出 `[tone] text`。
3. **跑步**：`NPCMotor.SetGait` / `runSpeed`（0.8–1.25），纯根运动；编辑器命令 Add Run To Locomotion Animator；DSL `gait`、`goto … run`、`approach … run`。
4. **领路**：`lead` 前进 / 等待 / 回追 / 到达，闲聊、require、else、catchup，可暂停恢复。
5. **Day 1**：`Docs/Day1_BeatSheet.md` + `day1.story`（D1-01 ~ D1-09，77 句英文台词带 tone 与中文对照，affection 30 → 81）。
6. **测试与文档**：新增 51 个 EditMode 用例；StorySystem.md 第 16 节、StoryPoints.md、TODO、EndingProgress.md、Menu.md 已更新。
7. **心声**：`think` 指令 + `PlayerVoiceSubtitle`（淡蓝 #BFD8FF，视线前 1.4 m、低 0.15 m、出现后固定，不配音）；Finale 只加了适配方法。
8. **早安 / 晚安 / 犯困**：reactions.story 的 `react_good_morning`（Day 3 起）、`react_good_night`、`react_bed_refused`、`bedtime_drowsy`（Day 1 已调用）；睡眠状态键 `player_in_bed`、`player_asleep`。

### 需要你摆放 / 确认的点位

- 确认：`WakeSpawn`（由 Day1_PlayerSpawn 迁移）、`bed_side`、`ending_return_spawn`。
- 摆放（Day 1 用到的优先）：`bedroom_door`、`living_room`、`farmhouse_door`、`sheep_pen`（蓝轴面向羊圈）、`farm_field`、`kitchen_stove`、`dining_table`（蓝轴 = 坐下朝向）、`cemetery`（**蓝轴朝向要讲的墓碑 grave_memory**，因为 face 只支持 NPCPoint）、`house_back`、`stargazing_kuri`（蓝轴 = 躺下后头部朝向）、`study_room`（她晚上睡在这里，日程 0–8 点）。
- 其余：`fireplace`、`kitchen_counter`、`knife_rack`、`task_board_kuri`、`basement_entrance`、`maze_entrance`、`maze_return_gate`、`Chase1_Checkpoint`、`grave_memory`、`stargazing_player`、`task_board`。

### 已知问题 / 遗留

- Day 1 依赖的队友信号（Day1_BeatSheet.md 第 2 节）都还没有；新约定 `sowed:<plotId>:<crop>`、`player_in_bed` 等需要发给 Yunfan / Zijian / B2。
- 占位：坐 / 躺 / 跪 / 接物 / 歪头 / 看手表的 `anim`、`bgm:stargazing`、`vision:drowsy`、`sleep:request` 都没有订阅方，运行时什么也不发生（不会报错）。
- ~~开场她从当前位置走到 `bedroom_door`；死后早晨"已经在床边"同理~~ → B1 补丁已用 `warp` 解决。
- ~~看星星的抬头检测用 3 秒等待代替~~ → B1 补丁已改为 `player:look_up`；墓地两句注视台词已定义未播放；"对没耕过的地施肥"没有信号。
- `act` 是阻塞的：清扫时她先扫 8 秒再等玩家，不能边扫边等。
- 日程仍是"第一个覆盖当前时刻的时段"，`weight` 只解析未使用（P1）；头顶标签显示为 "[Cooking…]"（带方括号）。
- ~~Farm Life / Sandbox 下早安 / 晚安不触发~~ → B1 补丁改用 `mode.free`。
- Run 片段的脚步相位没有与 Walk 对齐（过渡 0.25–0.3 s 混合）；Run → 停止走的是 StopWalk 片段。需要在真机上看效果，必要时调 `runToWalkDistance`。
- 状态系统仍是旧的（longing / mask_crack）；affection 只是脚本变量，等 P1 迁移。

## 9. B1 补丁（2026-11-21）

规则同前：只改 `Assets/Shicheng/`，不动 git，场景改动都是编辑器菜单命令。离线编译 0 错误；离线测试 **PASS 186 / FAIL 8**（失败的 8 个与基线相同，都是离线环境限制；新增 20 个用例全过）。

### 9.1 完成了什么

1. **warp 瞬移指令**：`warp <pointId> [face=player|point] [onlyUnseen=true|false]`。默认只在她和目标点都不在玩家视野（±55°、无遮挡）时瞬移；每 0.25 s 重试，最长 5 s，超时 warning 并改为走过去。用在 `day1.story` 开场（`warp bedroom_door` → `goto bed_side`）和死后早晨（`warp bed_side face=player onlyUnseen=false`）。
2. **抬头检测**：新组件 `PlayerGazeProbe`（NpcDirector 自动挂到 XR 主相机）：俯仰角 ≥ 45° 持续 3 s 发 `player:look_up`，低于 30° 后可再触发；阈值在 NpcStatsConfig 的 Look up 一栏。`d1_stars` 用 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2` 替换了 `wait 3`。
3. **自由模式早晚安**：新只读黑板键 `mode.free`（Day 3 起、Farm Life、Sandbox）；`react_good_morning`、`react_good_night` 改用它。Day 1–2 的早晚安仍在剧情节拍里。
4. **点位清理**：审计 26 个点位 + 场景残留，结果见下；`Setup Story Points` 现在会**删除**场景里残留的废弃点位（Undo 可撤销，Console 列出）；`Validate Story Points` 对"不在清单也不在废弃列表"的点位警告；StoryMasterOutline 第 13 节与 StoryPoints.md 的两张表逐字一致（`StoryPointsSetupTests` 检查）。
5. **TODO**：P2 加了"任务板 prefab"。

### 9.2 修改 / 新增文件

- `Story/Core/Warp.cs`（新）：`IWarpActor`、`ViewCone`（±55°）、`LookUpDetector`、`WarpStep`。
- `Story/Core/StoryParser.cs`：`warp` 指令（选项检查、错误提示）。
- `Story/Core/SignalMemory.cs`：新增 `StoryMode`（`mode.free`）；`mode.free` 加入只读系统键（不存档，校验器当已知键）。
- `Story/Core/Director.cs`：`FreeSession` 属性；每次 Tick 先刷新 `mode.free`。
- `Story/Core/NpcState.cs`（`NpcStatsSettings`）：`lookUpAngle`（45）、`lookUpHoldSeconds`（3）、`lookUpResetAngle`（30）。
- `Story/Runtime/PlayerGazeProbe.cs`（新）；`Story/Runtime/NpcActor.cs`：实现 `IWarpActor`（视锥 + 射线遮挡判断，`WarpTo` + 点位朝向）；`Story/Runtime/NpcDirector.cs`：`SetFreeSession`（`ConfigureFarmSession(sandbox)` 调用；Sandbox / Farm Life = 自由会话）、找到玩家时挂 `PlayerGazeProbe`。
- `Story/Data/Scripts/day1.story`：开场 `warp bedroom_door`；看星星 `wait_signal player:look_up`；新增台词 `L_d1_stars_look`（带 tone）。
- `Story/Data/reactions.story`：早安 / 晚安条件 `mode.free`；死后分支 `warp bed_side face=player onlyUnseen=false`。
- `Scripts/Editor/StoryPointsSetup.cs`：`DeprecatedPoints`（替代 `RemovedIds`）、`Classify`、Setup 删除废弃点位、Validate 的"未知点位"警告。
- `Story/Tests/EditMode/B1PatchTests.cs`（新，20 个用例）、`Story/Tests/EditMode/TestSupport.cs`（FakeActor 实现 `IWarpActor`）、`Story/Tests/EditMode/P0DailyTests.cs`（死后早晨改为断言 `warp`）、`Scripts/Editor/Tests/StoryPointsSetupTests.cs`（新，6 个用例，需在 Unity 里跑）。
- 文档：`StorySystem.md`（DSL 表、信号表、16.7、新增 16.9）、`StoryPoints.md`、`StoryMasterOutline.md`（0.3、第 11、13 节）、`Day1_BeatSheet.md`、`TODO_Shicheng.md`、本文件。

### 9.3 决策记录

| 问题 | 选择 | 理由 |
|---|---|---|
| `mode.free` 由谁设置 | 入口（`ConfigureFarmSession`）设会话标志；Director 每帧 `= 会话标志 or day >= 3` | Day 3 起的"自由模式"没有单独的入口，`day` 本来就由各天脚本写；Farm Life / Sandbox 在入口设 |
| `warp` 的"看得见" | 头部前向 ±55° 且射线无遮挡；她（胸口）和目标点（胸口高度）都要不可见 | 与总脉络里 stalk / blink 的 ±55° 视锥一致 |
| 5 s 超时 | warning + `goto`（face=player 时再 face player） | 任务不能卡在瞬移上；与 goto 同样的不可达超时规则 |
| 抬头计时 | 低于 45° 就重新计时；触发后必须低于 30° 才重新武装 | 规格"≥45° 持续 3 s、低于 30° 后重新计时" |
| 抬头信号错过 | `wait_signal` 只认等待开始之后的信号 | 与现有信号语义一致；超时 else 兜底 |
| 删除废弃点位的范围 | 只删 `StoryPoints` 根节点下、带 `StoryPointPlacement` / `NPCPoint` 的点位；有子物体的跳过并警告 | 不会误删场景里其他同名物体 |
| `Day2_WakeSpawn` / `FarmLife_PlayerSpawn` | 仍走原来的迁移规则（同位置才删），不并入"直接删除" | 要求 WakeSpawn 迁移逻辑不变 |
| 点位审计结论 | 26 个全部保留；没有"无使用方且无节拍"的点位 | 有 10 个点位暂时没有代码 / 脚本使用，但总脉络 v0.3 都有明确节拍（D1-07/08、D2-04、D3-00/01/04、第 5 节） |

### 9.4 点位审计表

保留（26，使用方和节拍见 StoryPoints.md「点位审计与已废弃 ID」）：

| 有代码 / 脚本 / 配置在用（16） | 暂无使用方，总脉络有明确节拍（10） |
|---|---|
| WakeSpawn、ending_return_spawn、ending_b_kuri_wait、bedroom_door、bed_side、living_room、fireplace、farmhouse_door、sheep_pen、farm_field、kitchen_stove、dining_table、house_back、stargazing_kuri、cemetery、study_room | Chase1_Checkpoint（第 5 节）、kitchen_counter（D2-04）、knife_rack（D3-04 / 第 5 节）、task_board_kuri、task_board（D3-00/01）、basement_entrance、maze_entrance、maze_return_gate（5.1）、grave_memory（D1-07）、stargazing_player（D1-08） |

删除（废弃 ID，Setup 时从场景里删）：

| ID | 场景里现状 | 原因 |
|---|---|---|
| `mirror_search` | 在（有标记） | 手镜在扫地时被找到（`item_found:hand_mirror`），不需要点位 |
| `tea_table` | 在 | 合并进 `dining_table` |
| `stargazing` | 在 | 拆成 `stargazing_kuri` + `stargazing_player` |
| `front_gate` | 在（标记 + NPCPoint） | 正门复用 `Zijian_Outdoor/Front Key Gate`；追逐入口是 `maze_entrance` |
| `front_gate_alarm` | 在 | 警报是信号；追逐重生用 `Chase1_Checkpoint` |
| `midnight_cemetery` | 场景里没有 | 合并进 `cemetery`（只留在废弃列表里防止以后又出现） |

迁移 / 合并（逻辑不变）：`Day1_PlayerSpawn` → 改名 `WakeSpawn`；`Day2_WakeSpawn`、`FarmLife_PlayerSpawn` 与 WakeSpawn 同位置才自动删。

### 9.5 需要在 Unity 里执行的命令与测试（按顺序）

1. 等 Unity 重新编译，确认 Console 没有编译错误。
2. **Test Runner → EditMode → Run All**：重点看新增的 `B1PatchTests`（20）、`StoryPointsSetupTests`（6，Editor 程序集）、`P0DailyTests.AfterADeathSheIsAlreadyByTheBed`（已改）；以及基线里离线跑不了的 8 个（SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.ShippedTestScriptValidatesAgainstShippedLines）。
3. **FarmSide → Open All Scenes**，然后 **FarmSide → Tools → Build → NPC → Setup Story Points**：Console 会列出被删除的废弃点位（`mirror_search`、`tea_table`、`stargazing`、`front_gate`、`front_gate_alarm`）；不对可以 Ctrl+Z 撤销；确认后保存 Shicheng_NPC。
4. **FarmSide → Tools → Validation → Story → Validate Story Points**：不应再出现废弃 ID 或"不在清单"的警告（其余未摆放 / 未确认的点位警告是原有的）。
5. **FarmSide → Tools → Validation → Story → Validate All Scripts**：day1.story、reactions.story 0 错误。
6. 进 Play 走 Day 1 开场：她应该在你睁眼前出现在 `bedroom_door`（若 5 s 内一直被看到会警告并走过去）；到看星星时抬头 3 s 触发 `player:look_up`（StoryDebugOverlay 的信号列表能看到）。Quest 上实测 45° / 3 s 的手感，必要时改 NpcStatsConfig 的 Look up。
7. 自由模式：Farm Life / Sandbox 里发 `player_awake` 信号（debug overlay）应触发早安；Day 1–2 不应触发。

