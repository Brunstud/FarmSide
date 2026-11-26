# D3 实现摘要

每批 ≤ 8 行：做了什么 · 关键文件 · 已知限制。完整报告（含验证步骤）见 [D3/Handoff.md](../D3/Handoff.md)；全部路径相对 `Assets/Shicheng/`。所有批次均未在 Unity 实机验证，仅离线 Roslyn / Mono 编译与纯逻辑测试。

## M1-lite · NPC 移动手感（+ 到点乒乓补丁）
- 到点逐步转向（≤120°/s，吸附 + 硬上限）；门前站定等门开再进；跟随距离 3 m + 滞回；到达锁存防刹车后反复重启；刹车过晚时 hardStop。
- 文件：`Story/Core/NpcMoveMath.cs`、`Scripts/NPC/NPCMotor.cs`、`NpcDoorGate.cs`、`Story/Runtime/NpcActor.cs`、`M1LiteMoveTests.cs`。
- 限制：停步剪辑 1.76 m 使重新起步距离偏大；终点转向时路径略弯；无转身动画。

## Debug-lite · 调试面板控制
- Sandbox 默认 Routine 关、Follow 关；Jump / 发信号前先中断 Routine 并强制清理身体。
- 文件：`Story/Core/Director.cs`、`Story/Runtime/NpcActor.cs`、`NpcDirector.cs`、`Story/Editor/StorySignalPanel.cs`、`DebugLiteTests.cs`。
- 限制：VR 面板（F12）无这三个控件；Follow 开启会 Abort 当前任务。

## A · 时间 / 状态 / 睡眠 / 死亡
- 全游戏统一 3 min/s；`DayService` 管跨日并发 `day_tick:<n>`；Control 只在发现时 +15；死亡统一入口 `DeathCoordinator`；存档 v2 忽略 floor。
- 文件：`Story/Core/{StoryClock,SleepRules,NpcState,DayService}.cs`、`Identity/DeathCoordinator.cs`、`Runtime/SleepController.cs`、`NpcStatsConfig.asset`、`D3ATimeSleepDeathTests.cs`。
- 限制：灯关闭、手中关键物品释放未做；真床不发 `player_in_bed`（F2b 起约定 Yunfan 改）；睡眠窗口已在 F2b 改为 18–05。

## B · 通用追逐核心
- `chase start cause=Tea|Chase1`；状态机 Prepare / Chase / Lost / Search / Patrol / Guard / Caught；档位按 Anxiety，速度靠播放速率闭环；庄园内外分别巡航 / 守候。
- 文件：`Story/Core/{ChaseLogic,ChaseTask}.cs`、`Runtime/ChaseWorld.cs`、`Scripts/NPC/NPCMotor.cs`、`Scripts/Editor/NPCJogSetup.cs`、`D3BChaseTests.cs`。
- 限制：无伏击 / 重入搜索 / 噪声；Prepare 仅 0.5 s 占位；Jog 动画待导入；`playerRefSpeed` 待校准；需手摆 `estate`、`guard_maze_exit`、`barn`。

## C · 危险茶 + Day 3 主线链
- 茶阶段机（制茶 → 递杯 30 s → 接受 / 逾期追逐）→ 正门警报转 Chase1 → Finale 入口；红眼；追逐喊叫；沙盒自动挂 Director。
- 文件：`Story/Core/MainLine.cs`、`Runtime/{MainLineCoordinator,DangerousTeaCup,ChaseShouts,NpcEyeGlow,SandboxAutoDirector}.cs`、`Data/Scripts/d3_tea.story`、`d3_main.story`、`D3CMainLineTests.cs`。
- 限制：无警报音 / 递杯动画；`gate_open:front`、钥匙拾取暂靠面板；结局 B 屏蔽只看本次会话 Phase。

## D · 找人 / 查看 / "Hm?" / 尾随 / 任务板与委托
- 两个计时器（找人 90–240 s、查看 30–150 s）、尾随概率、`d3_hm` 反应、5 行任务板（同时未完成 ≤3）；完成奖励 affection / trust，`controlReduction` 默认 0。
- 文件：`Story/Core/SocialLogic.cs`、`Runtime/{SocialCoordinator,TaskBoardView}.cs`、`Story/Editor/TaskBoardSetup.cs`、`Data/Scripts/kuri_social.story`、`D3SocialTests.cs`。
- 限制：委托不跨存档；多数完成信号队友未发（暂用面板）；尾随 / 查看无专用动画；Sandbox 08:00 不自动清。

## F1 · 审计（信号账本 + 小修 + FlowLint）
- 信号账本：22 个被消费但无发出方；修 5 处小问题（追逐中 story 反应、茶流程看门狗、两个 `task_done` 备选、`gift:tea_cup`、SignalCatalog 登记）；新增 `FlowLintTests`（6 例）。
- 文件：`Story/Core/{Director,SocialLogic,SignalCatalog}.cs`、`Runtime/MainLineCoordinator.cs`、`d3_main.story`、`Story/Tests/EditMode/FlowLintTests.cs`。
- 限制：8 项大问题未改（正门警报来源、真床、信号名对不上、茶 `seek` 不放弃等），列在 Handoff 的 F1 ③。

## F2 / F2b · 流程调整说明 + 床 / 名字对齐
- 《流程调整说明》[Guide_FlowAdjust.md](Guide_FlowAdjust.md)；新 `SignalAliases` 别名表（8 条旧名 → 队友已发名）；睡眠窗口 18:00–05:00；队友对接文档在 [../Handoff/](../Handoff/)。
- 文件：`Story/Core/SignalAliases.cs`、`StoryBus`、`Director.PostSignal`、`SleepRules`、`F2bSignalNameTests.cs`。
- 限制：`radio_on`、`candle_lit`、`washed:*`、`light_on:bedroom`、`clue:*` 待队友回答；与 Decisions D-03 不一致（只在 Handoff 点出，未改 Decisions）。
