# 剧情点位审计（P3，2026-11-25）

范围：`StoryPointsSetup` 里定义的全部点位（Points 30 + ChasePoints 4 + AnchorPoints 3 = 37 个，审计时 `house_back` 仍在列）。**排除**自引用：`StoryPointsSetup.cs` 的定义表、`Docs/StoryPoints.md`（以及本文件）；`_Archive/` 不计。

**"引用"的算法**：在 `Assets/Shicheng`（.story、.csv、.asset、.json、.cs、.prefab）里按整词匹配 id，另扫 Yunfan / Zijian / `_Shared` 的代码（只读，不当作"在用"依据）。**行为引用** = 非注释行里的 `.story`（goto / lead / via / face / look / warp 等所有写法）、schedule / routes / activities 表、`NpcStatsConfig.asset` 等数据、运行时代码、Editor 工具。**不算行为引用**：注释行、`Story/Tests` 里的"全部点位"名单（只是给校验器当点位全集）、文档。C# 里没有动态拼接点位 id 的写法（grep 过 `$"…{x}…"` / `"…" + x`），所以没有"整个家族算在用"的情况。

结论含义：**在用** = 有行为引用；**仅文档** = 只有文档提到；**无引用** = 没有行为引用（只有注释 / 测试名单 / 文档）；**备用** = 暂无引用，但待办里明确还要做。仓库里没有单独的 Backlog 文件，"备用"按 `TODO_Shicheng.md` / `IntegrationContracts.md` 的明确待办判定。Yunfan / Zijian 场景里的 NPCPoint（door_in、kitchen_stove 等）不是我们的点，不在本表。

| id | 类别 | 行为引用数 | 其他（测试 / 文档） | 来源 | 结论 |
|---|---|---|---|---|---|
| `WakeSpawn` | PlayerSpawns | 6 | 测试 0 / 文档 23 / 注释 8 | MenuConfig.cs、MenuFarmSpawn.cs、NpcDirector.cs、SleepController.cs | 在用 |
| `Chase1_Checkpoint` | PlayerSpawns | 2 | 测试 3 / 文档 19 / 注释 7 | d3_main.story、NpcDirector.cs | 在用 |
| `ending_return_spawn` | PlayerSpawns | 2 | 测试 0 / 文档 8 / 注释 1 | FinaleConfig.asset、FinaleConfig.cs | 在用 |
| `bedroom_door` | NPCNavigation | 4 | 测试 9 / 文档 16 / 注释 1 | reactions.story、day1.story、day2.story、TeammateIntegrationCheck.cs | 在用 |
| `bed_side` | NPCNavigation | 21 | 测试 36 / 文档 39 / 注释 12 | MenuFarmSpawn.cs、MenuSceneFlow.Endings.cs、ChaseLogic.cs、NpcStatsConfig.asset、reactions.story 等 11 个文件 | 在用 |
| `living_room` | NPCNavigation | 9 | 测试 10 / 文档 16 / 注释 0 | ChaseLogic.cs、activities.csv、NpcStatsConfig.asset、reactions.story、schedule.csv 等 7 个文件 | 在用 |
| `fireplace` | NPCNavigation | 30 | 测试 18 / 文档 25 / 注释 2 | Shicheng_NPC.unity、SeatPointsSetup.cs、TeammateSignals.cs、activities.csv、lines.csv 等 12 个文件 | 在用 |
| `farmhouse_door` | NPCNavigation | 7 | 测试 13 / 文档 21 / 注释 4 | ChaseLogic.cs、NpcStatsConfig.asset、routes.csv、day1.story、day2.story | 在用 |
| `sheep_pen` | NPCNavigation | 8 | 测试 10 / 文档 21 / 注释 0 | ChaseLogic.cs、activities.csv、NpcStatsConfig.asset、schedule.csv、day2.story | 在用 |
| `sheep_fence` | NPCNavigation | 3 | 测试 12 / 文档 26 / 注释 3 | day1.story | 在用 |
| `farm_junction` | NPCNavigation | 1 | 测试 11 / 文档 15 / 注释 2 | day1.story | 在用 |
| `farm_field` | NPCNavigation | 11 | 测试 28 / 文档 21 / 注释 4 | ChaseLogic.cs、activities.csv、NpcStatsConfig.asset、routes.csv、day1.story 等 7 个文件 | 在用 |
| `kitchen_stove` | NPCNavigation | 12 | 测试 12 / 文档 23 / 注释 1 | ChaseLogic.cs、NpcState.cs、activities.csv、NpcStatsConfig.asset、schedule.csv 等 10 个文件 | 在用 |
| `kitchen_counter` | NPCNavigation | 2 | 测试 9 / 文档 10 / 注释 0 | day2.story | 在用 |
| `dining_table` | NPCNavigation | 12 | 测试 17 / 文档 19 / 注释 1 | Shicheng_NPC.unity、SeatPointsSetup.cs、NpcState.cs、activities.csv、NpcStatsConfig.asset 等 8 个文件 | 在用 |
| `house_back` | NPCNavigation | 0 | 测试 0 / 文档 8 / 注释 1 | day1.story 只剩一行注释（P1-06 起观星路线走 house_rear_right / left）；5 个测试文件只是把它列进"全部点位"名单；清单 / 文档 / 场景里仍有它 | 无引用（已移除） |
| `stargazing_kuri` | NPCNavigation | 11 | 测试 10 / 文档 18 / 注释 2 | Shicheng_NPC.unity、SeatPointsSetup.cs、ChaseLogic.cs、activities.csv、NpcStatsConfig.asset 等 7 个文件 | 在用 |
| `stargaze_return` | NPCNavigation | 1 | 测试 11 / 文档 11 / 注释 2 | day1.story | 在用 |
| `cemetery` | NPCNavigation | 11 | 测试 20 / 文档 37 / 注释 6 | ChaseLogic.cs、SignalCatalog.cs、activities.csv、NpcStatsConfig.asset、schedule.csv 等 8 个文件 | 在用 |
| `study_room` | NPCNavigation | 18 | 测试 22 / 文档 45 / 注释 2 | ChaseLogic.cs、NpcState.cs、activities.csv、NpcStatsConfig.asset、reactions.story 等 10 个文件 | 在用 |
| `knife_rack` | NPCNavigation | 2 | 测试 4 / 文档 10 / 注释 1 | d3_main.story、d3_tea.story | 在用 |
| `task_board_kuri` | NPCNavigation | 1 | 测试 10 / 文档 8 / 注释 3 | day1.story | 在用 |
| `basement_entrance` | NPCNavigation | 6 | 测试 5 / 文档 15 / 注释 1 | ChaseLogic.cs、NpcDoorMath.cs、NpcStatsConfig.asset、d3_main.story、TeammateIntegrationCheck.cs | 在用 |
| `maze_entrance` | NPCNavigation | 0 | 测试 4 / 文档 10 / 注释 0 | 代码 / 脚本 / 配置都没引用（测试名单除外）；TODO_Shicheng.md「点位摆放」还要摆它，IntegrationContracts 评估作"正门可走落点"，按 TODO 算备用，默认保留 | 备用 |
| `maze_return_gate` | NPCNavigation | 2 | 测试 6 / 文档 10 / 注释 0 | ChaseLogic.cs、NpcStatsConfig.asset | 在用 |
| `grave_memory` | StoryAnchors | 1 | 测试 0 / 文档 7 / 注释 2 | TeammateIntegrationCheck.cs；只被 Editor 校验（TeammateIntegrationCheck）用，story 里只剩注释；墓碑做好后接入，保留 | 在用 |
| `grave_sora_focus` | StoryAnchors | 1 | 测试 2 / 文档 10 / 注释 2 | day1.story；day1.story look obj:grave_sora_focus | 在用 |
| `stargazing_player` | StoryAnchors | 0 | 测试 0 / 文档 7 / 注释 0 | 只有文档提到（"暂无，只作摆放提示"）；S6 的 PlayerAnchor_Stargaze 已取代它的作用。按"只处理无引用"规则不删，建议你确认后加进 RemovedPointIds | 仅文档 |
| `task_board` | StoryAnchors | 1 | 测试 1 / 文档 10 / 注释 2 | TaskBoardSetup.cs；TaskBoardSetup（Editor 工具，TODO「Add Task Board」待跑）+ TaskBoardView | 在用 |
| `ending_b_kuri_wait` | EndingAnchors | 3 | 测试 2 / 文档 14 / 注释 2 | MenuSceneFlow.Endings.cs、d3_main.story、TeammateIntegrationCheck.cs | 在用 |
| `guard_maze_exit` | NPCNavigation（追逐 / 路线） | 4 | 测试 0 / 文档 11 / 注释 1 | ChaseLogic.cs、NpcStatsConfig.asset、TeammateIntegrationCheck.cs | 在用 |
| `barn` | NPCNavigation（追逐 / 路线） | 2 | 测试 0 / 文档 7 / 注释 0 | ChaseLogic.cs、NpcStatsConfig.asset | 在用 |
| `house_rear_right` | NPCNavigation（追逐 / 路线） | 1 | 测试 3 / 文档 8 / 注释 0 | day1.story | 在用 |
| `house_rear_left` | NPCNavigation（追逐 / 路线） | 1 | 测试 3 / 文档 5 / 注释 0 | day1.story | 在用 |
| `PlayerAnchor_Stargaze` | PlayerAnchors（PlayerAnchor） | 1 | 测试 0 / 文档 4 / 注释 2 | AnchorLogic.cs | 在用 |
| `PlayerAnchor_Lunch` | PlayerAnchors（PlayerAnchor） | 1 | 测试 0 / 文档 4 / 注释 1 | AnchorLogic.cs | 在用 |
| `PlayerAnchor_Fireside` | PlayerAnchors（PlayerAnchor） | 1 | 测试 0 / 文档 3 / 注释 1 | AnchorLogic.cs | 在用 |

## 疑似重复（只列出，不合并）

判据：同一类别（NPCNavigation）、保存的 Shicheng_NPC 里水平距离 < 1 m（坐标取自场景文件，世界坐标；你之后挪过点位的话以现场为准）。**语义不同的点即使靠得近也只是"疑似"**：

| 组 | 点位 | 两两水平距离 | 看法 |
|---|---|---|---|
| 1 | `living_room`、`task_board_kuri` | living_room↔task_board_kuri 0.79 m | `living_room` 是客厅中间（扫地），`task_board_kuri` 是任务板前站位（R2-P1），语义不同；两者只差 0.8 m，任务板旁那一段正是"出门卡门侧"的起点，见任务 3 |
| 2 | `kitchen_stove`、`kitchen_counter`、`knife_rack` | kitchen_stove↔kitchen_counter 0.61 m；kitchen_stove↔knife_rack 0.64 m；kitchen_counter↔knife_rack 0.13 m | 都是厨房台面前的站位，语义不同（切菜 / 刀 / 灶），脚本各自引用；靠得近只是摆放集中。**不建议合并**，除非你想让取刀和切菜站同一个位置 |

另有两处**跨类别**的近邻（不算"同类别重复"）：`stargazing_kuri`（NPCNavigation）与 `stargazing_player`（StoryAnchors）相距 0.20 m；`fireplace` 与 `PlayerAnchor_Fireside` 相距约 0.8 m（水平）。前者正是 `stargazing_player` 被判"仅文档"的原因之一。

## 汇总

- 审计 37 个：在用 34，仅文档 1（`stargazing_player`），无引用 1（`house_back`，已处理），备用 1（`maze_entrance`）。
- **删除**：只有 `house_back`（1 个）。`Points` 里移除、加进 `StoryPointsSetup.RemovedPointIds`、测试名单里同步去掉；场景里的物体由菜单 `FarmSide/Tools/Build/Story/Remove Unused Story Points` 删（列清单、确认框、Undo；删前再扫一遍引用，仍有引用就跳过）。
- **疑似重复**：2 组（见上表），都没有合并。
- **等你决定**：`stargazing_player`（仅文档，建议删，把它加进 `RemovedPointIds` 再跑一次菜单即可）；`maze_entrance`（备用，TODO 里还要摆，摆不摆随你）。
