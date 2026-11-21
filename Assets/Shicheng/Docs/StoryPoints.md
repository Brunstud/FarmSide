# FarmSide 正式剧情点位（M4.9，对应总脉络 v0.3）

**本页以 [StoryMasterOutline.md](StoryMasterOutline.md) 第 13 节为准，两者必须完全一致。** 增删点位时，先改总脉络，再同步本页，最后更新 `StoryPointsSetup.Points` 清单。

所有 FarmSide 剧情点位统一放在 `Assets/Shicheng/Scenes/Shicheng_NPC.unity` 的 `StoryPoints` 根节点下。已有的交互物、Finale 和 Menu 的锚点继续由各自的系统持有，本页只记录它们的复用约定。

- **`PlayerSpawns`**：玩家脚底的位置和水平朝向。
- **`NPCNavigation`**：挂同 ID 的 `NPCPoint`，必须在可达的 NavMesh 上。
- **`StoryAnchors` / `EndingAnchors`**：提示或演出用的参照点。

只有 `NPCNavigation` 挂 `NPCPoint`。所有点位都用 `StoryPointPlacement.PointId` 标识。

**状态说明**
- **已摆放**：保存的场景里已经有非零的位置。
- **待生成及摆放**：执行 Setup Story Points 后生成在 `(0,0,0)`，需要手动移动，然后执行 Confirm。
- **改名 / 合并**：代码已同步（P0）；执行 Setup Story Points 时自动迁移（见本页末尾的"代码同步"）。
- **删除**：总脉络里已经不用了，代码同步时从清单里移除，场景里的旧物体可以手动删掉。

---

## PlayerSpawns

| Point ID | 状态 | 用在哪 | 摆放约定 |
| --- | --- | --- | --- |
| `WakeSpawn` | **合并**：Setup 时由 `Day1_PlayerSpawn` 自动改名，沿用已有的位置和确认状态，待确认 | 每天早上醒来、Start / Restart、死亡后重生（危险茶）、Farm Life 开局 | 床边，脚底着地；蓝轴是起床后的朝向。别和 `bed_side` 重叠 |
| `Chase1_Checkpoint` | 待生成及摆放 | 追逐战 1 被抓后重生 | 正门警报附近，避开门扇、碰撞体和重新触发警报的区域 |
| `ending_return_spawn` | 已摆放，待确认 | 结局 B 回到地下室 | 地下室地面，旧门在玩家身后，玩家面向 `ending_b_kuri_wait` |

## NPCNavigation

| Point ID | 状态 | 剧情 / 日常用途 | 摆放约定 |
| --- | --- | --- | --- |
| `bedroom_door` | 待生成及摆放 | 早安时她从这里走进来 | 卧室**门外**，避开门扇扫过的范围，蓝轴朝向门 |
| `bed_side` | 已摆放，待确认 | 早安、晚安、D1 开灯换衣 | 床边留出玩家的位置，蓝轴朝向床或玩家醒来的位置 |
| `living_room` | 待生成及摆放 | D1 室内清扫；日常 sweep | 客厅中间可以走的地方，能看到扫帚、窗户和植物 |
| `fireplace` | 待生成及摆放 | 手镜、D2 壁炉长谈（坐）；日常 tea | 壁炉旁的座位前，避开炉体和蜡烛；蓝轴是**坐下时的朝向** |
| `farmhouse_door` | 待生成及摆放 | 领路、D2 离场 / 回场；路线 `field_round`、`night_return` | 门外，避开门扇扫过的范围 |
| `sheep_pen` | 待生成及摆放 | D1 故意走错路、D2 小羊；日常 feed | 羊圈外的通道，蓝轴**面向羊圈** |
| `farm_field` | 待生成及摆放 | D1 田间教学、D2 收获；日常 till | 种子台旁边可以走的地面，蓝轴面向田地 |
| `kitchen_stove` | 待生成及摆放 | D1 泡茶、危险茶；日常 cook；`NpcStatsConfig.cookPoint` | 对着 `Kitchen/Stove`，留出玩家操作的空间 |
| `kitchen_counter` | 待生成及摆放 | D2 做饭教学 | 切菜板旁边，**和 `kitchen_stove` 分开** |
| `dining_table` | 待生成及摆放 | D1 泡茶（坐）、D2 吃饭（坐）；日常 eat；`NpcStatsConfig.eatPoint` | 她的椅子位置，蓝轴是坐下时的朝向；餐具交给交互系统处理 |
| `house_back` | 待生成及摆放 | D1 去看星星时绕屋后的路线点 | 屋后可以走的空地 |
| `stargazing_kuri` | 待生成及摆放 | D1 看星星（躺）；日常 stargaze | 草地上的平地，**蓝轴是她躺下后头部的朝向**；留出 2 m 让玩家站在旁边 |
| `cemetery` | 待生成及摆放【墓地待补充】 | 扫墓、D2 离场的目的地；日常 tend_graves | 墓地中间可以走的空地 |
| `study_room` | 待生成及摆放 | **她的夜间住处**（睡觉、阅读）、D2 回场的终点；`NpcStatsConfig.sleepPoint` | 书房里，避开门扇；蓝轴是她躺下或坐下时的朝向 |
| `knife_rack` | 待生成及摆放 | 危险茶和追逐战 1 拿刀 | 厨房刀架前 |
| `task_board_kuri` | 待生成及摆放 | D3 介绍任务板时她站的位置 | `task_board` 旁边，和玩家站的位置隔开约 1 m |
| `basement_entrance` | 待生成及摆放 | 追逐时的巡航咽喉点 | 地下室入口外可以走的地方，避开门扇 |
| `maze_entrance` | 待生成及摆放 | 追逐时的巡航咽喉点 | 正门外、迷宫入口处（Zijian 的室外 NavMesh 上） |
| `maze_return_gate` | 待生成及摆放 | 追逐时的巡航咽喉点 | 迷宫绕回庄园的那扇门的内侧 |

## StoryAnchors

| Point ID | 状态 | 用途 | 摆放约定 |
| --- | --- | --- | --- |
| `grave_memory` | 待生成及摆放【墓地待补充】 | 扫墓时她面向的墓碑 | 放在要讲的那块墓碑前 |
| `stargazing_player` | 待生成及摆放 | 看星星时玩家的站位提示 | `stargazing_kuri` 旁 1–2 m，视野开阔 |
| `task_board` | 待生成及摆放 | 任务板放置的位置和朝向 | 室内墙边，蓝轴是板面朝外的方向，中心高度约 1.4 m |

## EndingAnchors

| Point ID | 状态 | 用途 | 摆放约定 |
| --- | --- | --- | --- |
| `ending_b_kuri_wait` | 已摆放并确认 | 终局入口的哭戏、结局 B 重逢 | 和玩家至少隔 0.65 m；玩家面向她时，旧门在玩家身后 |

## 复用、不生成点位

| 用途 | 对象 |
| --- | --- |
| 手镜 / 壁炉卡片 / 红书 | `LivingRoom/HandMirror`、`LivingRoom/MirrorNote`、`LivingRoom/RedBook` |
| 八音盒、书房钥匙 | `Bedroom/MusicBox` 及其钥匙交互 |
| 照片、合同、保险箱 | `Study` 里的对应道具 |
| 保险丝 | `Cellar/FuseBox`、`FuseSlot`；保险丝本身在 `Study` |
| 正门 | `Zijian_Outdoor/Front Key Gate` |
| 旧门 | `Shicheng_Finale` 的 `EntryGate` |
| 终局重生 | `Shicheng_Finale/…/EntrancePoint`（`Finale_Checkpoint`） |
| 结局 A | Main 的菜单姿态 |

## 相对 M4.8 的变化

| 旧 ID | 处理 |
| --- | --- |
| `Day1_PlayerSpawn`、`Day2_WakeSpawn`、`FarmLife_PlayerSpawn` | **合并为 `WakeSpawn`**，沿用 Day1 的位置 |
| `study_room` | 保留，用途改成她的夜间住处 |
| `mirror_search`、`tea_table`、`stargazing`、`front_gate`、`front_gate_alarm`、`midnight_cemetery` | **删除**。`stargazing` 改为 `stargazing_kuri` + `stargazing_player` |
| `basement_entrance` | 保留，用途改成追逐巡航的咽喉点 |
| — | **新增** `bedroom_door`、`kitchen_counter`、`house_back`、`stargazing_kuri`、`knife_rack`、`task_board_kuri`、`maze_entrance`、`maze_return_gate`、`stargazing_player`、`task_board` |

## 追逐巡航点图

巡航点包括：`farmhouse_door`、`living_room`、`kitchen_stove`、`study_room`、`house_back`、`farm_field`、`sheep_pen`、`cemetery`、`basement_entrance`、`maze_entrance`、`maze_return_gate`。规则见 StoryMasterOutline 5.1。

## 日程路线（routes.csv 需要同步）

| route_id | 路线 |
| --- | --- |
| `field_round` | `farmhouse_door` → `farm_field` |
| `night_return` | `farmhouse_door` → `study_room` |

## 操作流程

1. 用 **FarmSide → Open All Scenes** 加载农场，然后执行 **Tools → Build → NPC → Setup Story Points**（支持 Undo，保存由你操作）。
2. 手动摆放后，选中这些点执行 **Confirm Selected Story Points**，再执行 **Validate Story Points**，检查缺失、重复的 ID、没有确认的点、玩家出生点重叠，以及 NavMesh 路径是否完整。
3. 需要新的点位时，先改 StoryMasterOutline.md 第 13 节，再改本页，最后改 `StoryPointsSetup.Points`。

## 代码同步（P0 已完成，2026-11-21）

- `StoryPointsSetup.Points`：26 个点位，与本页一致。
- **WakeSpawn 迁移**：Setup 时如果场景里没有 `WakeSpawn`、只有一个 `Day1_PlayerSpawn`，就把它改名为 `WakeSpawn`（GameObject 名和 `StoryPointPlacement.PointId`），世界姿态和 configured 状态不变（可 Undo）。`Day2_WakeSpawn`、`FarmLife_PlayerSpawn` 如果和 `WakeSpawn` 在同一位置（1 cm 内）会被删除，否则只在 Console 报告，由你决定。
- **删除的 ID**：Validate Story Points 发现场景里还有 `mirror_search`、`tea_table`、`stargazing`、`front_gate`、`front_gate_alarm`、`midnight_cemetery` 或三个旧出生点时会提示，可以手动删除。
- `MenuFarmSpawn.WakeSpawnId = "WakeSpawn"`；`Day1SpawnId`、`FarmLifeSpawnId` 保留（值也是 WakeSpawn）。Day 1 和 Farm Life 都从 `WakeSpawn` 出生；找不到时**回退一个版本**：Day 1 用 `Day1_PlayerSpawn`，Farm Life 依次用 `FarmLife_PlayerSpawn`、`Day1_PlayerSpawn`，并在 Console 警告。`MenuConfig.day1SpawnPath` 留空 = `StoryPoints/PlayerSpawns/WakeSpawn`。
- `NpcStatsConfig`：`cookPoint = kitchen_stove`、`eatPoint = dining_table`、`sleepPoint = study_room`（代码默认值已改；Setup 时只填空值，不覆盖）。
- `schedule.csv`、`routes.csv`、`activities.csv`：按 StoryMasterOutline 第 8 节更新（英文标签；`night_return` 终点改为 `study_room`）。
