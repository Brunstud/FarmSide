# 给 Yunfan / Zijian 的对接需求（Day 1–2）

> D3-00 已核对当前 Indoor/Outdoor 资源。本文保留 Day 1–2 的对接请求；D3 的实际事件名、Prefab/实例、缺口和负责人见 [IntegrationContracts](../D3/IntegrationContracts.md)。

> 需求方：Shicheng（NPC / 剧情）。和 [SignalCatalog.md](../SignalCatalog.md) 一起发。SignalCatalog 是自动生成的信号表，本页补充**物品 prefab** 和**需要你订阅的信号**。
> 发出信号统一用 `GameEvents.Raise("信号名")`，区分大小写。

## 1. 你需要发的信号

见 SignalCatalog.md：
- **Yunfan**：第 1.1 节（室内）
- **Zijian**：第 1.2 节（室外）

第 1.3 节由 Shicheng 自己发，你**不用管**：
- 拿起 / 放下物品（`item_pickup`、`item_drop`）
- 进出房间（`enter:study` 等）
- 递给她东西（`gift:*`）
- 睡眠转场通知（床原始点击/离床仍由 Yunfan 提供，见第 4 节）

## 2. 需要做成 prefab 的物品（栗子要认得、或者要拿在手上）

栗子通过名字识别玩家手里拿的东西，所以这些物品需要你们做成 prefab，按下面的约定命名。

| itemId | 物品 | 负责人 | 用在哪 | prefab 名字里必须包含 |
|---|---|---|---|---|
| `tea_cup` | 茶杯 | Yunfan | D1-06 递给她，**她会拿在手上** | `TeaCup` |
| `kettle` | 水壶 | Yunfan | D1-06 拿起水壶 | `Kettle` |
| `hand_mirror` | 手镜 | Yunfan | D1-03 扫出来；Day 3 起拿着算可疑 | `HandMirror` |
| `study_key` | 书房钥匙 | Yunfan | D2-07 从八音盒里拿到 | `StudyKey` |
| `fuse` | 保险丝 | Yunfan | Day 3 拿着算可疑 | `Fuse` |
| `gate_key` | 正门钥匙 | Yunfan | Day 3 拿着算可疑 | `GateKey` |
| `carrot` | 胡萝卜（收获后） | Zijian | D2-03 收获后拿去厨房（第一轮试玩后：不再要求两样都拿在手上） | `Carrot` |
| `tomato` | 番茄（收获后） | Zijian | 同上 | `Tomato` |
| `old_door_key` | 地下室旧门钥匙 | Zijian | 追逐战 1，在迷宫里捡到 | `OldDoorKey` |

**每个 prefab 的要求**
1. 根物体上挂 `XRGrabInteractable`，玩家能直接抓起来；场景里的实例名字也保留上面的关键词。不要改成 `Item (1)` 之类的名字。
2. 同一个关键词不要用在别的物体上。比如别把盘子命名成 `TeaCupPlate`。
3. `tea_cup` 额外要求：她会接过茶杯拿在手里，所以杯子要能被直接挂到别的物体下面。用普通 Rigidbody 就行，不要用 Joint，也不要在脚本里每帧强行设置杯子的位置。
4. `carrot`、`tomato`：收获后生成的那个可抓取物体，名字里要有关键词。
5. 做好后告诉 Shicheng 每个 prefab 的路径。

## 3. 剧情会发出、需要你订阅的信号

| 信号 | 谁订阅 | 收到后做什么 |
|---|---|---|
| `radio:switch` | Yunfan（收音机） | 换一个台（从新闻切到音乐） |
| `bed:locked` / `bed:unlocked` | Yunfan（床） | 锁住时躺上去不进入睡眠，不用做其他事，提示由 Shicheng 处理 |

## 4. 床
- 玩家躺上床时发 `player_in_bed`，起身时发 `player_out_of_bed`。
- 睡眠转场、早安、晚安由 Shicheng 负责。D3 需要每次点击均可传达睡眠意图，包括白天和危险茶等待期间。现有 Bedroom/Bed 只在自己的条件通过后一次性发 `task_done:sleep_day1`，新契约待双方确认。

## 5. 约定
- `plot_<n>` 是地块编号（`plot_1`、`plot_2`…）。
- 两个盘子是 `plate_1`、`plate_2`。
- 收音机打开就播新闻；栗子会在开机约 4 秒后说话，然后发出 `radio:switch`。

## 6. 第一轮试玩后追加（2026-11-21）

第一轮 VR 试玩后，Day 1 / Day 2 的剧情改为**少等信号、多用汇总信号**，并加入了自由时间（设计见 [Pacing_Plan.md](../Design/Pacing_Plan.md)）。下面是需要你们补的信号；完整清单见重新导出的 [SignalCatalog.md](../SignalCatalog.md)（标「新增」的就是这次加的）。

### 6.1 新信号

| 信号 | 谁发 / 谁订阅 | 什么时候 | 说明 |
|---|---|---|---|
| `day_start:2` | **剧情发出**，Yunfan 订阅 | Day 2 早上，她进门说早安之前 | 用来做 Day 2 早晨的物品重置（试玩 #008）。**重置哪些物品、恢复到什么位置和状态，由 Yunfan 决定**；剧情这边不重置任何物品，也不清任何剧情状态。注意不要在玩家之后再次进房间时重复重置 |
| `task_done:harvest` | Zijian 发 | Day 2 收获完成时（收获完一次就发） | 收获的**汇总信号**。剧情只等这一个；玩家在上午自由时间里提前收完也要发（剧情会记住，正式收获时直接跳过教学） |
| `task_done:cook_soup` | Yunfan 发 | Day 2 午饭的菜做好时 | 烹饪的**汇总信号**。下锅、开火、搅拌这些真实互动照旧由厨房提供，只是剧情不再一步一步等 |
| `served:dish` | Yunfan 发 | 菜盛好放上餐桌时 | 上桌的**汇总信号**（不再分别等两个盘子） |
| `light_on:bedroom` | Yunfan 发 | 打开卧室的**任意一盏**灯 | 卧室有两盏灯（床头灯、门边灯），**两盏都发这个信号**（试玩 #004）。开灯现在是可选的 |

### 6.2 不再需要的旧信号

剧情**不再等待**下面这些信号。已经做了的不用删：剧情仍然接受、照常记录，只是不会因为缺了它们而卡住。

| 旧信号 | 原来的用途 | 现在 |
|---|---|---|
| `harvested:*`（`harvested:carrot`、`harvested:tomato`、`harvested:plot_<n>:<crop>`） | Day 2 收获两样 | 改等 `task_done:harvest` |
| `pot_added:*` | Day 2 下锅 | 改等 `task_done:cook_soup` |
| `stove_on`（Day 2 做饭那次） | Day 2 开火 | 改等 `task_done:cook_soup`；**Day 1 泡茶仍然等 `stove_on`**，信号本身保留 |
| `stirred:pot` | Day 2 搅拌 | 改等 `task_done:cook_soup` |
| `served:plate_1` / `served:plate_2` | Day 2 盛两盘 | 改等 `served:dish` |

另外：Day 2 去厨房时不再要求玩家两手各拿一样菜，玩家可以用冰箱里的胡萝卜和番茄（她会提示 "There's carrot and tomato in the fridge too~"），这句台词假设冰箱里有这两样；如果厨房没有冰箱里的胡萝卜 / 番茄，请告诉 Shicheng，我们改台词。
