# Docs 审计 · S0 文档先行（2026-11-25）

范围：Design/*、StoryMasterOutline、StoryPoints、Systems/{Menu,Finale,EndingProgress}。依据缩写：**H**=D3/Handoff.md（A/B/C/D、V0.2 L1/L2、M、E 段）、**Dec**=D3/Decisions.md、**V03**=Imports/V03_Routine_BGM.md §0–§2、**UP**=D3/V03_UnifiedPlan.md §0–§1、**代码**=`.story` / `.cs` / `Shicheng_NPC.unity`。未实现的计划项一律标【计划 V0.2/V0.3】。

| 文档 | 位置 | 原写法 | 改为 | 依据 |
|---|---|---|---|---|
| Day1_BeatSheet | 头部 / §0 时间 | 观星 2 分钟/秒、上限 01:00；下午自由 1 分钟/秒 | 全游戏 3 分钟/秒；观星 21:00→03:00 ≈120 真实秒（First Step 107.77 s） | Dec D-02、UP §0-1、代码 `clock flow until=3` |
| Day1_BeatSheet | D1-08 时间行 | 停顿 8/14/14/12/14/12 s，估算 90 s，到 23:59 | 现稿停顿 2.4/2.1/2.1/3.6/4.2/3.6 s，≈45 s，到约 23:15；加【计划 V0.2 S5】重写 | day1.story、H-A/I-A |
| Day1_BeatSheet | 下午自由时间标题 | 现实 3 分钟 | 约 1 现实分钟 | day1.story 注释、H-A |
| Day1_BeatSheet | D1-09 触发行 | 晚安不跳时间 | 仅 12:00–23:30 之间才 `clock jump 23.5` | day1.story `d1_goodnight` |
| Day1_BeatSheet | D1-07 台词 | `L_d1_graves_glad` | 删除（不存在）；改记 I-A 的 3 句 + 无声回应；加【计划 V0.2 S5】 | day1.story |
| Day1_BeatSheet | §0 占位 / §2 | `bgm:*` 由 BGM_Player 订阅（P4）；`npc:click` 待实现 | 由 `StoryBgmController` cue 订阅（clip 待接【计划 V0.3 S4】）；`KuriClickTarget` 已实现；补「庄园栗子默认左手」 | H-B04、StoryBgmController |
| Day1_BeatSheet | D1-09 队友栏 | Day 2「尚未编写」 | 链到 Day2_BeatSheet | day2.story |
| Day2_BeatSheet | D2-01 / D2-04 台词 | `L_d2_wake_pen`、`L_d2_cook_serve`、`L_d2_lunch_while` | 改为 `L_d2_free_list`、`L_d2_cook_table(_skip)`；`lunch_two` 现稿 "in a while"，`lunch_while` 已并入 | day2.story |
| Day2_BeatSheet | §2 信号表 | `npc:click`「待实现」；`bgm:fireside` 由 BGM_Player（P4） | 已实现；改为 StoryBgmController cue【计划 V0.3 S4】 | H-B04-5 |
| Day3_Design | 危险茶段 | 30 真实秒；借口加糖；回厨房放杯换刀 | 现为 10 s（V03-R 起；S0 曾记「定稿 30 s」，已作废）；点击栗子或杯子；杯子就地放下→刀架取刀（左手）；honey 版已落地 | H-B07、H-V03-R、代码 |
| Day3_Design | 旧门段 | 无 Ending B 现状 | 补会话 E 流程 + 【计划 V0.3 S2】（晨起两句即 `farm_life_begin`、《夢灯籠》不断） | H-E、UP §0-6、V03 S03/S10 |
| Day3_Design | 追逐段 | 无 Patrol 步态 | 补「Patrol 同为 Jogging」 | H-B09 |
| FarmSideNarrative | §4 结局 2 | Credits 后即和平模式 | 补会话 E 现状 + 【计划 V0.3 S2】两句晨起 | H-E、V03 §2.4 |
| FarmSideNarrative | §5 手表 / 菜单 | 只有时针、表下刻名字；标题 Sunshine Farm … CS 417 project | 手表并入手环 WristTag（左手腕，名字在表盘下）；Initial / Revealed 标题分写 | H-R2P1、WristDial、MenuSceneBuilder.M7 |
| Pacing_Plan | 头部 / §1 | 「尚未改代码」；自由时间 1 分钟/秒、观星 2 分钟/秒 | 已实现；统一 3 分钟/秒；观星上限 03:00 | Dec D-02、代码 |
| Pacing_Plan | D1/D2 自由时间行 | D1 下午现实 3 分钟；D2 上午 2 分钟；D2 下午 15:00→18:00、3 分钟 | 约 1 分钟；约 40 秒；12:00→18:00、2 分钟 | day1/day2.story、本文 §9 表 |
| Pacing_Plan | 第 136 / 141 行 | R2「会改成」2 分钟/秒、躺下视角、锁移动 | 标已退役；躺下 / 锁移动标【计划 V0.3 S6】 | UP §2 |
| KuriStateSystem | 头部 / 3.x / 6 / 10 | 「现有工程仍运行 P1-a」；饥饿 +0.03/真实秒；Trust 递减、Control 下限 | D3-A 已迁移：饥饿按游戏小时 6/h、Control +15/次发现、死亡取 min(死前,80)、无下限；§9–10 标历史 | H-A 第 2/4 条 |
| KuriCharacterBible | §22.2 / §32.3 | Ending B 暖门→重逢→Credits；表下刻名 | 加现状 + 【计划 V0.3 S2】；手表并入手环 | H-E、H-R2P1 |
| StoryMasterOutline | §2 标题 / D1-05 / R2-P1 段 / 日程表 | 观星 2 分钟/秒、上限 01:00、约 00:00；下午 1 分钟/秒 | 3 分钟/秒、上限 03:00、现稿约 23:15；晚安跳转条件 | 同 Day1 |
| StoryMasterOutline | §3 Day 2 | 下午自由 15:00→18:00；D2-03 11:30；D2-04 13:00→15:00；午餐后跳 15:00 | 12:00→18:00；11:00；11:30→12:00；跳 12:00；上午自由约 40 秒、下午 2 分钟 | day2.story `clock jump` |
| StoryMasterOutline | §3 D2-04 台词 | "…in a long time." / "…Well. Not in a while." | 现稿 "in a while"，之后迅速重新微笑 | day2.story |
| StoryMasterOutline | D3-04 危险茶 | 30 真实秒；超时借口加糖，回厨放杯取刀 | 10 s；点击栗子或杯；杯子就地放下、刀架取刀；honey 版已落地 | H-B07、H-V03-R |
| StoryMasterOutline | D3-00 / §5 台词 | "From today, I'll leave little notes…"；"This key… the old door in the cellar." | 标【计划】——`.story` 里均无此句 | grep `Story/Data` |
| StoryMasterOutline | §7 结局 B | 封门→Credits→自由生活 | 补会话 E 流程 + 【计划 V0.3 S2】 | H-E |
| StoryPoints | 状态说明 / 各表状态列 | 2026-11-21：多个 configured=0，sheep_fence 等「场景未见」 | 复核场景：33 个点位全部 configured=1（含 4 个追逐 / 路线点） | Shicheng_NPC.unity |
| StoryPoints | 「谁在用」列 | knife_rack / Chase1_Checkpoint / basement_entrance / maze_return_gate / task_board「暂无（P2/P3）」 | 补实际使用方；maze_entrance 仍无引用 | grep 代码 / .story |
| StoryPoints | 操作流程 §1 | 场景里仍有 configured=1 的 front_gate | 保存场景已无 front_gate | Shicheng_NPC.unity |
| EndingProgress | 「何时记录」 | Credits 结束后调用 CompleteEnding | Ending B 在黑场回家时才调用，`story:ending_b_complete` 此刻发出 | H-E E-3 |
| EndingProgress | EndingBFreeRoam 行 | 「从当前站位恢复」 | 写会话 E 全流程 + 【计划 V0.3 S2】 | H-E |
| Menu | 结局 A 自由游玩段 | Ending A 后进庭院、5×5 隐形墙 | 直接回 Menu 模式完整 Revealed Home，`MenuMoveBounds` 管边界 | H-B03 |
| Menu | 暖门 Credits 段 | 地下室 CreditsPlayer 展示板 | 全屏 `EndingBCreditsRig`；之后地窖 / 回家 | H-E-1 |
| Menu | 价签 / Revealed 标题 | 纸质价签；FarmSide 暖黄、固定行距 | 牛皮纸吊牌（需重建场景并保存）；糖果风 + 划线 + 星光，行距按字体算 | H-M-1/M-2 |
| Finale | M5 Ending B / 测试步骤 / M6 | 六秒观察 + 展示板 Credits、原地恢复；A 后庭院 | 会话 E 流程（封门 1 s→全屏 Credits→地窖→黑场回家）；A 回 Home；腕带 B11 高亮 | H-E、H-B03、H-B11 |

## 作者已确认 / 需作者确认
1. 危险茶超时**现为 10 s**（V03-R 起）；S0 早先的「定稿 30 s」作废。**需确认**：Decisions.md D-11、D-11/17 仍写 30 s（本次未改 Decisions），是否改成 10 s？
2. `L_d3_tea_sugar` 已是 honey 版（代码已落地）；台词 ID 是否改名（现名含 sugar）？
3. Menu 栗子右手、庄园栗子左手：已写入 Menu.md「惯用手」。
4. Outline 的任务板首次领路句、"This key…" 心声：砍掉，已从 Outline 删除。
5. barn、guard_maze_exit 等新点位是否在 NavMesh 上：作者自行 Validate。
6. 观星 `until=3` 正确；Handoff A 段 `until=23.99` 为过期记录。
7. 本次任务提到的「本页 §0 §1 决策」未随任务提供，已用 Decisions / V03 §0–§2 / V03_UnifiedPlan §0–§1 代替；若该页另有条目请补发。

## 仍待办
- S2 完成后，所有「Ending B 现状」行在 S8 回写。
- Day 2 养殖区 / 喂羊信号：设计文档仍写「待补」，未能核实队友场景。
- Bible §16.3 示例 "Let's have some tea." 与代码不同，视为示例。
