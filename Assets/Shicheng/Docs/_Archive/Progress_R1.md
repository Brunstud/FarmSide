# 进度：S1 · Day 1 / Day 2 叙事节奏改版（第一轮试玩后）

> 设计：[Pacing_Plan.md](../Design/Pacing_Plan.md)；反馈：[Playtest_R1.md](Playtest_R1.md)；待办：[TODO_Shicheng.md](../TODO_Shicheng.md) R1 一节。
> 规则：只改 `Assets/Shicheng/`；不动 git；不开 Unity；场景改动只用编辑器菜单命令；离线编译 0 错误；day1 + day2 + reactions 联合校验 0 错误 0 警告；离线测试基线 8 个失败以外不新增失败。
> 基线（改动前，2026-11-21）：6 个程序集 0 错误；离线测试 PASS 323 / FAIL 8；联合校验 36 个任务 0 错误 0 警告。

## 阶段

- [x] **阶段 1：运行时代码**（2026-11-21）
  - [x] `free_time`（自由时间块）、`ClockWindow`（故事任务里的流动时间）、`clock flow … until=`
  - [x] `seek player`
  - [x] `lead … via`（途经点）
  - [x] 时钟：`clock jump` 参数确认；跳到"刚刚过去"的时刻不再绕一整天
  - [x] 观星星空：确认已有 `StarField` 按 GameClock 旋转，不需要新脚本
  - [x] 书房心理字幕 + 硬闯（reactions.story）
  - [x] 点位 `sheep_fence`、`farm_junction`（StoryPointsSetup）
  - [x] 调试：WaitInspector 的自由时间按钮（提前结束 / 跳到到点 / npc:click），Signal Panel 的 Free time 行
  - [x] EditMode 测试 `R1PacingTests.cs`（阶段 1：27 个用例，含后来加的「接触要先走开过」）
- [x] **阶段 2：节拍表和剧本**（2026-11-21）：Day1_BeatSheet.md / Day2_BeatSheet.md（含「可选任务回响」行和汇总表）→ day1.story / day2.story；activities.csv 加 `tend_sheep` 标签；`R1ShippedTests`（5 个用例）
- [x] **阶段 3：收尾**（2026-11-21）：SignalCatalog.md 重新导出；Handoff_Teammates.md 第 6 节「第一轮试玩后追加」；StorySystem.md 第 19 节；StoryMasterOutline.md（D1 / D2、时间轴、第 13 节）；StoryPoints.md；TODO_Shicheng.md；Pacing_Plan.md 第 5、7 节；调试面板

## 最终验证（2026-11-21）

- 离线编译：6 个程序集 **0 错误**；Assembly-CSharp 按正式版玩家构建（去掉 UNITY_EDITOR / DEVELOPMENT_BUILD）**0 错误**。
- 联合校验 day1 + day2 + reactions（+ lines.csv、日程表，28 个点位）：**50 个任务，0 错误 0 警告**；day1 / day2 内联台词 195 句，全部带 tone。
- 离线测试 **PASS 355 / FAIL 8**：8 个失败与基线完全相同（SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.FixtureTestScriptValidatesAgainstFixtureLines：JsonUtility / Application 原生调用）。新增 32 个用例全过（`R1PacingTests.cs`：R1FreeTimeTests、R1StudyTests、R1ShippedTests；基线 323 → 355）。
- 为新点位 / 新链条更新的旧测试（意图不变，只是跟着规格改了数据）：P0Day1Tests、P1bDay2Tests、B1PatchTests 的点位清单加 `sheep_fence`、`farm_junction`；P0WrapUpSignalTests 的 Jump To Task 用例改为 D1-06 跟在 `d1_afternoon` 之后（`d1.afternoon_done`）；`StoryPointsSetupTests`（Editor 程序集，离线跑不了）点位数 26 → 28。
- SignalCatalog.md：44 个输入信号、119 处引用，3 个文件；新增信号标「新增」。

## 阶段 1 做了什么

| 文件 | 改动 |
|---|---|
| `Story/Core/FreeTime.cs`（新） | `ClockWindow`、`FreeTime`（黑板键、`npc:click`）、`FreeTimeStep`、`SeekStep` |
| `Story/Core/TaskRunner.cs` | `ClockWindow` 挂在 runner 上：暂停时保留，Start / Finish / Abort 时丢弃（同时清 `free.active`） |
| `Story/Core/Director.cs` | `ClockFreezer`：故事任务的窗口在流动时不冻结时钟；每帧先 `Advance` 窗口再 `Clock.Tick`；`RequestFreeTimeEnd(timeout)`（调试） |
| `Story/Core/StoryClock.cs` | `Tick(time, frozenBy, window)`：窗口流动时保持 GameClock 以窗口速度流动（等跳转的平滑过渡结束后）；`Jump` 跳到落后 ≤ 2 小时的时刻时跳过；`Describe` 显示窗口剩余时间 |
| `Story/Core/Steps.cs` | `clock flow [mps] until=<h>` 开窗口，`clock fixed` 关窗口 |
| `Story/Core/LeadStep.cs` | `via` 选项；`IWaypointActor`（她到点位的水平距离） |
| `Story/Core/StoryParser.cs` | `free_time`、`seek`、`lead … via`、`clock flow … until=` |
| `Story/Core/SignalMemory.cs` | `free.active`、`free.request` 是系统键（只读、不存档） |
| `Story/Core/WaitInspector.cs` | `WaitKind.FreeTime`：What 里显示剩余时间；按钮「end free time early」「jump to 到点」「npc:click」；到点后找人阶段 = 传送玩家 |
| `Story/Core/SignalCatalog.cs` | 新信号的 owner 和「新增」说明：`day_start:2`、`task_done:harvest`、`cooked:dish`、`served:dish`、`npc:click` |
| `Story/Runtime/NpcActor.cs` | 实现 `IWaypointActor.DistanceToPoint` |
| `Story/Runtime/StoryDebugController.cs`、`Story/Editor/StorySignalPanel.cs` | `FreeTimeId` / `FreeTimeWindow` / `EndFreeTime(timeout)`；面板 Advance 区自由时间期间显示剩余时间和两个按钮 |
| `Story/Data/reactions.story` | `react_study_private`、`react_study_resting`、`react_study_intrude`、`study_walk_out` |
| `Scripts/Editor/StoryPointsSetup.cs`（+ 测试） | 新增 `sheep_fence`、`farm_junction`（26 → 28 个点位） |
| `Story/Tests/EditMode/TestSupport.cs` | FakeActor 实现 `IWaypointActor` |
| `Story/Tests/EditMode/R1PacingTests.cs`（新） | 26 个用例 |

## 决策记录

| 问题 | 决定 | 理由 |
|---|---|---|
| `clock jump <h> <fade>` 是否带"渐黑" | 已有的第二个参数是**平滑过渡秒数**（GameClock.JumpTo 在 N 秒内把天空连续推过去），**没有**黑屏。提前结束后的下一个节拍用 `clock jump <名义时刻> 3`。没有新做黑屏 | Pacing_Plan 6.5 允许"短时间的平滑时间过渡"；黑屏要接 VrEyeTransition，超出本任务。需要真黑屏时可以在 StoryClock.Jump 里接 SleepController 的眼睛转场 |
| 自由时间期间故事任务默认 `time=frozen` | 新增 `ClockWindow`：窗口流动时 Director 不冻结时钟，StoryClock 每帧保持 1 分钟/秒；窗口在 runner 上，反应插入（暂停）时时间照走 | 自由时间必须仍是 Story 层的一个阶段（Routine 不接管、不误启动 Day 3），同时时钟要流动 |
| 刚过名义时刻的 `clock jump` | `StoryClock.Jump`：目标在当前时刻之后 22 小时以上（= 落后 ≤ 2 小时）时**跳过** | 到点出口会多走一帧（17:30:01），原来的 `clock jump 17.5` 会绕一整天；观星结束在 23:00，原 D1-09 的 `clock jump 22` 也会绕一天 |
| 接触判定 | 2.5 m 内 + 她的视野（状态系统的 110° / 15 m 无遮挡，`player_out_of_sight = false`）持续 1 s；或信号 `npc:click`；`no_contact_in=<zone>` 时玩家在该区域内不算接触 | 规格；`no_contact_in=study` 让 D2 下午"进书房 = 硬闯"、"在门口 = 找到她"互不冲突 |
| "点击她" | 现在没有点击入口（#005 未做）：约定信号 `npc:click`，自由时间里算接触；调试面板可以发 | #005 是单独的待办，不在本任务里做 |
| `seek` 的移动 | 走路档；`NpcActor.Approach` 每 0.3 s 重新取玩家位置（比规格的 1 s 更勤，未改 NpcActor）；停在 2.5 m（+0.3 m 容差）面向玩家；15 s 不可达则放弃 | 规格；Jog 档等 #010（代码里 `TODO jog`） |
| 非阻塞 `act` | **没做**通用的 `act … nowait`。自由时间块自己在等待期间一直显示头顶标签（相当于非阻塞 act） | 通用版需要改 NpcActor 的 CurrentActivity 生命周期（状态系统读它），成本不低；本任务的需求由自由时间块覆盖 |
| 观星星空旋转 | **不新写 StarfieldRotator**：`_Shared/Scripts/StarField.cs`（Main 场景）已经按 `GameClock.hour × 15°/小时` 绕太阳轴旋转；时钟流动它就转 | 需求已经满足；不改别人的文件 |
| 观星的流动从哪里开始 | `clock jump 21` 不变；**`clock flow 1 until=23` 放在玩家抬头之后、对话开始时**；台词说完后 `clock fixed` + `clock jump 23 3`（已到 23:00 就跳过），然后 "Let's go home." | 领路 + 等玩家躺下 + 等抬头最长可达 4 分钟，从 21:00 开始流会在对话前就用完 2 小时；台词一句不删（"保持现有剧情"），到 23:00 时钟停住，对话说完再 cut |
| 书房字幕的冷却 | 两条心声 `cooldown=60`（不是整局一次）；硬闯后 60 s 内再进去：直接引出（`react_study_intrude`，冷却 10 s） | "once 冷却 60 s"按"每次触发后冷却 60 s"理解，玩家下次再进还会看到 |
| 书房字幕是否打断 | `interrupt=story`（和 `react_bed_refused` 一样）：心声只需要 0.3–1.5 s，她当前的步骤会短暂暂停再继续 | Day 1–2 一直有故事任务在跑，普通反应启动不了 |
| 硬闯的判定 | 进入书房 → 心声；**3 s 后玩家还在书房里**才算硬闯 | 进门那一刻就是"进入"，留 3 s 让玩家看到心声、自己退出 |
| 硬闯的 detection | `reward detection 10`（= 状态系统 3.5 表里"被看见"的最小一档：书房 severity 10）；不加 suspicion | 规格。注意：Day 1–2 状态系统每帧把 detection 归零（KuriStateSystem 第 5 节，Story 阶段），这一笔只出现在调试面板的 recent rewards 里，没有持续效果；没有改状态系统 |
| 书房字幕的时段条件 | `!mode.free and !d2.fireside_done`（D2-05 结束 = D2-06 开始）；Day 2 下午用 `free.active == "d2_afternoon"` | "D2-06 起不再触发"；`d2.left` 在 D2-06 中途才写 |

## 已知问题（阶段 1）

- 自由时间块、seek、via 的身体表现（她在点位上做事、走向玩家、经过岔路口不停）只做了纯逻辑测试，需要在 Unity / Quest 里实测；`via` 的"经过不停"依赖 NavMeshAgent 收到下一个目标时不减速，#009（StopAtPoint）做完后效果会更自然。
- 书房硬闯时如果玩家一直不跟她出来，`lead living_room` 会一直等（自由时间到 18:00 时钟停住，等玩家出来后才结束）。

## 决策记录（阶段 1 补充、阶段 2、阶段 3）

| 问题 | 决定 | 理由 |
|---|---|---|
| 自由时间一开场就算"接触" | 接触只在**她到了自己的位置之后**、且玩家这一块里**至少离开过 contact + 1.5 m 一次**才算；点击（`npc:click`）随时算 | 每块的开场那句都是面对面说的（玩家在 2.5 m 内），不加这条会 1 秒后立刻结束 |
| 三块的开场说明放哪 | 放在各自的 `free_time` 任务（`d1_afternoon`、`d2_afternoon`）开头；D2 上午的说明在 D2-01 里（`L_d2_free_intro_am`，在原来的 "Meet me at the sheep pen…" 前面，保留"you remember where it is"的伏笔） | Jump To Task 跳到块时开场也会播；D2-01 原台词不删 |
| 「提前来找她」的回响 | 接触时说 found 那句 + affection +1（仅本块）+ 写 `did.found_*`；下一节拍开头 `if did.found_*` 再说一句：D1-06 `L_d1_echo_found`、D2-02 `L_d2_echo_found`。**D2 下午不加**（下一节拍是 D2-05，一字不改） | 规格"下一节拍开头"；D2-05 不改的优先级更高 |
| 「自由时间看过小羊」 | **省略** | 没有现成键：StoryZones 只有 study / basement / bedroom，没有羊圈区域；喂羊信号 `fed:sheep_*` 还没做。"提前到羊圈找她"已经由 `did.found_d2_am` 覆盖 |
| 开灯 / 浇植物的回响位置 | 开灯 → D1-03 开头；浇植物 → D1-06 进屋后（当场还有一句夸奖）。都不放 D2-05 | D2-05 一字不改 |
| 浇植物可选后的小伏笔 | `L_d1_plants_talk` / `L_d1_plants_leave`（"…they never leave either"）**浇没浇都说** | 伏笔不应依赖可选任务；台词不改 |
| 删掉的台词 | `L_d1_plants_intro`、`L_d1_plants_nudge`（植物改可选、不提醒）；`L_d2_need_both`（规格要求删）；`L_d2_harvest_how`（"…We'll need both for lunch!"：只种一种时不成立，且和删除"两样都要"矛盾），改为 `L_d2_harvest_water`（建议先浇水再收） | 规格 |
| 改了文字的台词 | `L_d1_dress_light`（只建议开灯，不说开关在哪）、`L_d1_dress_nudge`（只提衣柜）、`L_d1_windows_intro` / `L_d1_windows_nudge`（先喷清洁喷雾再用海绵） | 规格直接要求 |
| D2-04 迟迟不切菜 / 主动问她 | 第一次超时（45 s）提示冰箱 `L_d2_cook_fridge`，第二次提示刀；切菜期间点击她（`npc:click`）→ 反应 `d2_fridge_hint` 也说冰箱那句 | 玩家可能只种了一样或没拿菜，冰箱是最可能的卡点；"主动问她"等 #005 点击入口，现在用调试面板发 |
| D2-04 烹饪的提醒 | 只等 `cooked:dish`，三次提醒依次用原来的 `L_d2_cook_nudge_pot` / `_stove` / `_stir`（台词不改），然后不带超时继续等 | 不新增台词 |
| D2-04 台词顺序 | 放进锅里 → 开火 → 搅拌（规格顺序），三句连着说再等 `cooked:dish`；`L_d2_cook_simmer` 放在菜做好之后、洗盘子之前 | 规格。已知小瑕疵："While it cooks — could you rinse two plates…"（`L_d2_cook_wash`）现在在菜做好之后说，留到 R1-E 台词统一打磨 |
| D1-09 晚安的时间 | `d1_goodnight` 的 `clock jump 22` **不改**：观星结束在 23:00，跳 22:00 落后 1 小时，会被新规则跳过；晚安实际在 23:00 | "D1-09 保持现有设计"；不改脚本也不会绕一整天 |
| D2 节拍的 `clock jump` | 改成新名义时刻并带 3 s 平滑：D2-02 `10.5`、D2-03 `11.5`、D2-04 `13`，午餐结束 `15`；D1-06 `17.5 3` | 规格的时间表 |
| `tend_sheep` 的头顶标签 | activities.csv 新增一行 `tend_sheep,Looking after the sheep…`（动画 tag 借用 feed，不进日常随机：weight / window / point 留空） | `act=tend_sheep` 需要英文标签；不影响日常 |
| D2 下午她坐着 | `free_time … pose=sit`：到书房后坐在 `study_room`（蓝轴 = 坐下时的朝向）；硬闯时她已经坐着，`pose sit at=study_room` 立刻完成 | 规格"她坐在书桌前" |
| `#013` | 本任务**不做**，TODO 原样保留 | 规格"#013 不用做" |
| 新 `.cs` 的 `.meta` | 没有手写，Unity 打开时自动生成 | 不手写 GUID |

## 最终报告

### 用调试面板走新版 Day 1 / Day 2

准备：Main → Start 进入 Day 1；打开 **FarmSide → Debug → Story Signal Panel**（VR 里长按左手菜单键）。下面「按钮」都在面板「正在等待」里；Auto Advance 会自动按 ★ 按钮（自由时间 = 提前结束）。

**Day 1**
1. D1-02：她只说 "It's still dim in here… maybe turn on a light?"（不说开关在哪）。发 `light_on:bedroom`（可选）→ 发 `outfit:work`。
2. D1-03：开过灯的话开头多一句 "You got the lights on first thing…"。发 `task_done:indoor_sweep` → 擦窗那句是"先喷喷雾再用海绵" → 发 `task_done:indoor_windows` → 她顺口提植物，**20 s 内**发 `task_done:indoor_plants` 会夸一句，不发也会直接收尾。手镜照旧（发 `item_found:hand_mirror`）。
3. D1-04：她先到 `sheep_fence` 说 "And these are my sheep! The sheep are so cute!" → 认错 → 经过 `farm_junction` 不停 → `farm_field`。
4. D1-05：播种只发一个 `sowed:plot_1:carrot` 就能继续；两样都发会记 `did.sow_both`。
5. **下午自由时间**（`Jump To Task` 也可以直接选 `d1_afternoon`）：她说完去 `sheep_fence`，Clock rule 显示 `FLOW window d1_afternoon 2:59 left (→ 17:30)`。
   - **接触出口**：按「end free time early (she is found)」，或把玩家走开再走回她 2.5 m 内让她看见 1 s，或发 `npc:click` → "Oh! You came to find me~" → D1-06 平滑跳到 17:30，开头 "I'm glad you came looking for me."。
   - **到点出口**：按「jump to 17:30 (time-out, she comes)」，或等 3 分钟 → 她走来找你 → "There you are! The sheep are all settled…" → D1-06（不再跳时间）。
6. D1-08：玩家抬头（发 `player:look_up`）后时钟开始流动，Clock rule 显示 `FLOW window d1_stars … (→ 23:00)`，星星转动；台词说完平滑跳到 23:00 → "Let's go home."。

**Day 2**
1. D2-01（或 Jump To Task `d2_wake`）：Signal Panel 的最近信号里能看到剧情发出的 `day_start:2`。她说完早安 / 衣服 / 今天教你照顾小羊后自己去羊圈。
2. **上午自由时间** `d2_morning`（08:30 → 10:30，2 分钟）：接触 → "Oh, you came!…" → D2-02 开头 "I hoped you'd come early…"；到点 → 她来找你 "There you are~ The lambs are so sweet…" → D2-02（她回羊圈，原来的等待 / 接人照旧）。
3. D2-03：**测两种**：先发 `task_done:harvest` 再进 D2-03 → 直接 "You've already brought the harvest in?" 然后去厨房；不发 → 她领到田里说先浇水再收，发 `task_done:harvest` 后去厨房。两种情况都**不需要手上拿菜**（#012）。
4. D2-04：发 `chopped:carrot`、`chopped:tomato` → 她连说下锅 / 开火 / 搅拌 → 发 `cooked:dish` → 发 `washed:plate_1`、`washed:plate_2` → 发 `served:dish` → 午餐 → 时钟跳到 15:00。切菜时发 `npc:click` 会听到 "There's carrot and tomato in the fridge too~"。
5. **下午自由时间** `d2_afternoon`（15:00 → 18:00，3 分钟）：她去书房坐下。两个出口同上（到点 → 她从书房出来找你 → 邀请去壁炉 → D2-05）。
6. **书房三种情况**（发信号模拟玩家进书房：面板「Send any signal」发 `enter:study`；离开发 `exit:study`）：
   - **Day 1 / Day 2 上午**（例如在 `d1_afternoon` 或 `d2_morning` 期间）：发 `enter:study` → 心声 "Walking into someone else's room doesn't feel right."，不阻挡。
   - **Day 2 下午**（`d2_afternoon` 期间）：发 `enter:study` → 心声 "She's resting in there…"；3 s 内发 `exit:study` = 只是看一眼；**不发**（= 硬闯）→ 她坐在书桌前 "Hm? Did you need something?" → 领你到客厅（把玩家传送到她面前或发 `exit:study` 后跟上）→ "I'll rest a little longer…" → 回书房，自由时间继续（剩余时间没被打断）。60 s 内再进 = 直接被领出来（无心声）。
   - **D2-06 起**（Jump To Task `d2_leave` / `d2_investigate`）：发 `enter:study` → 什么都不发生（深夜调查照常）。
7. D2-05 之后流程不变；壁炉"胡萝卜"那句现在看 `seen.task_done.harvest`。

### 你在 Unity 里要执行的命令

1. **FarmSide → Open All Scenes**，然后 **FarmSide → Tools → Build → NPC → Setup Story Points**（生成 `sheep_fence`、`farm_junction`，可 Undo）。
2. 摆放两个新点位（见下），选中后 **Confirm Selected Story Points**，再 **FarmSide → Tools → Validation → Story → Validate Story Points**；保存 Shicheng_NPC。
3. **Test Runner → EditMode → Run All**：重点看 `R1PacingTests`（32）、`StoryPointsSetupTests`（Editor，点位数 28）和基线里离线跑不了的 8 个。
4. （可选）**FarmSide → Tools → Story → Export Signal Catalog**：结果应和离线导出的一致（只有时间戳不同）。
5. Play 按上面的步骤走一遍；Quest 上看三段自由时间的站位、`seek`、经过岔路口、观星星空。

### 需要摆放的点位

| 点位 | 位置 | 朝向 |
|---|---|---|
| `sheep_fence` | 羊圈**栅栏外**、从屋子去田里的路边，可以走的 NavMesh 上；旁边留出玩家站的位置 | 蓝轴**面向栅栏里的小羊**（D1-04 她停下看羊、D1 下午她在这里照顾羊） |
| `farm_junction` | 耕地区和小羊 / 小牛照料区之间的**岔路口**，路中间 | 不重要（途经点不转身） |

`farmhouse_door` 不删（D2-06 / D2-08、日常路线仍用），只是 Day 1 不再经过它。

### 已知问题

- 自由时间、`seek`、`via` 的身体表现只做了纯逻辑测试，需要在 Unity / Quest 里实测；`via` 的"经过不停"依赖 NavMeshAgent 换目标时不减速，#009（StopAtPoint）后会更自然。
- 书房硬闯时如果玩家一直不跟她出来，`lead living_room` 会一直等（到 18:00 时钟停住，直到玩家出来）。
- 书房心声、冰箱提示都是 `interrupt=story` 反应：她当前的动作会短暂暂停（0.3–1.5 s）再继续，和 `react_bed_refused` 一样。
- `clock jump` 的"渐黑"是天空平滑过渡（3 s），**没有黑屏**；需要真正的闭眼转场时再接 SleepController 的眼睛转场。
- Day 1–2 状态系统把 detection 每帧归零，硬闯的 detection +10 没有持续效果（只在调试面板 recent rewards 里看到）。
- `npc:click` 还没有真正的点击入口（#005），现在只能用调试面板发。
- 小台词瑕疵留给 R1-E：`L_d2_cook_wash` "While it cooks…" 现在在菜做好之后说。
