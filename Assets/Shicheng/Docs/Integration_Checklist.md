# FarmSide NPC（剧情系统）接入清单

由 `FarmSide/Tools/Validation/Story/Integration Check` 自动生成：2026-11-21 10:20。
检查的场景：Main、Shicheng_Menu。

**汇总**：点位缺 13 个 · 区域缺 2 项 · 玩家标签 需处理 · 区域设置问题 0 个

## 1. 场景点位（NPCPoint，组件 id 字段）

NPC 会走到这些点；蓝色箭头 = 到达后面朝的方向。

| 状态 | id | 所在场景 | 用到的地方 |
|---|---|---|---|
| ❌ 缺失 | `bed_side` | - | reactions.story:97, reactions.story:105, day1.story:46, day1.story:308 |
| ❌ 缺失 | `bedroom_door` | - | reactions.story:104, day1.story:43 |
| ❌ 缺失 | `cemetery` | - | day1.story:245, day1.story:247, schedule.csv:10 |
| ❌ 缺失 | `dining_table` | - | day1.story:201, schedule.csv:7, schedule.csv:13, NpcStatsConfig.eatPoint |
| ❌ 缺失 | `farm_field` | - | day1.story:154, day1.story:168, routes.csv:3 (route:field_round) |
| ❌ 缺失 | `farmhouse_door` | - | day1.story:147, routes.csv:2 (route:field_round), routes.csv:4 (route:night_return) |
| ❌ 缺失 | `fireplace` | - | schedule.csv:9 |
| ❌ 缺失 | `house_back` | - | day1.story:274 |
| ❌ 缺失 | `kitchen_stove` | - | day1.story:200, schedule.csv:6, schedule.csv:12, NpcStatsConfig.cookPoint |
| ❌ 缺失 | `living_room` | - | day1.story:84, day1.story:102, schedule.csv:8 |
| ❌ 缺失 | `sheep_pen` | - | day1.story:148, day1.story:149, schedule.csv:5 |
| ❌ 缺失 | `stargazing_kuri` | - | day1.story:275, day1.story:277, schedule.csv:15 |
| ❌ 缺失 | `study_room` | - | day1.story:315, routes.csv:5 (route:night_return), schedule.csv:14, schedule.csv:16 … (+2) |

## 2. 区域（AreaTrigger，areaId；Collider 勾 Is Trigger；只对 Player 标签生效）

| 状态 | 要求 | 说明 |
|---|---|---|
| ❌ 缺失 | 至少一个 `forbidden_*` | 禁区（例如 forbidden_cellar）：进入 suspicion +15，被她看见会累积 detection |
| ❌ 缺失 | 至少一个 `exit_*` | 出口附近（例如 exit_gate）：near_exit 标志 |

## 3. 玩家

- [ ] 'XR Origin (XR Rig)'（CharacterController）的标签是 'Untagged'，必须改为 **Player**（AreaTrigger 只认 Player 标签）。
- [ ] 玩家相机带 MainCamera 标签（NPC 用 Camera.main 找玩家头部）。

## 4. 需要队友 Raise 的信号（`GameEvents.Raise("...")`）

`*` 表示任意 id。id 用小写下划线。

| 完成 | 信号 | 用到的地方 |
|---|---|---|
| [ ] | `bed_refused` | reactions.story:124 on= |
| [ ] | `fed:*` | rewards.csv:6 |
| [ ] | `fertilized:plot_*` | day1.story:175 wait_signal |
| [ ] | `gift:*` | reactions.story:48 on= |
| [ ] | `lesson_done:*` | rewards.csv:2 |
| [ ] | `light_on:bedroom` | day1.story:70 wait_signal, day1.story:88 on= |
| [ ] | `task_done:get_dressed` | day1.story:70 wait_signal |
| [ ] | `player_awake` | reactions.story:93 on= |
| [ ] | `task_done:indoor_*` | rewards.csv:3 |
| [ ] | `task_done:outdoor_*` | rewards.csv:4 |
| [ ] | `tilled:plot_*` | day1.story:172 wait_signal |
| [ ] | `watered:*` | rewards.csv:5 |
| [ ] | `watered:plot_*` | day1.story:181 wait_signal |

NPC 状态模型还会监听：

| 完成 | 信号 | 含义 | 谁负责 |
|---|---|---|---|
| [ ] | `enter:<areaId> / exit:<areaId>` | 玩家进入 / 离开区域（forbidden_* 禁区、exit_* 出口） | AreaTrigger（场景作者放置） |
| [ ] | `item_pickup:<itemId> / item_drop:<itemId>` | 拿起 / 放下物品（knife / cellar_key / matches / lockpick 为可疑物） | 交互 / 物品系统 |
| [ ] | `door_tamper:<doorId>` | 擅自开 / 撬门 | 门交互 |
| [ ] | `noise` | 制造噪音 | 交互 / 物理 |
| [ ] | `gift:<itemId>` | 把物品交给 NPC（react_gift，暂不加分，待手部交互完成） | 交互系统 |

## 5. NPC 会发出的信号（队友可以订阅 `GameEvents.OnEvent`）

| 信号 | 来源 / 含义 |
|---|---|
| `bgm:stargazing` | 脚本 day1.story:284 |
| `sleep:request` | 脚本 reactions.story:138 |
| `vision:drowsy` | 脚本 reactions.story:135 |
| `env:flicker` | suspicion ≥ 70，每 20 s 一次：场景实现灯光闪烁 |
| `story:caught` | detection 到 100：被抓 |
| `story:suspicion_max` | suspicion 到 100 |
| `task_done:<剧情/反应任务 id>` | 剧情 / 反应任务正常结束（Director 自动发出） |

`unlock:<id>`：门 / 交互方订阅后解锁；`hint:<文本>`：UI 订阅后显示提示。
