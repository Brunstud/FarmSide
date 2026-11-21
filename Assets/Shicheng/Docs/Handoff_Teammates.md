# 给 Yunfan / Zijian 的对接需求（Day 1–2）

> 需求方：Shicheng（NPC / 剧情）。和 [SignalCatalog.md](SignalCatalog.md) 一起发。SignalCatalog 是自动生成的信号表，本页补充**物品 prefab** 和**需要你订阅的信号**。
> 发出信号统一用 `GameEvents.Raise("信号名")`，区分大小写。

## 1. 你需要发的信号

见 SignalCatalog.md：
- **Yunfan**：第 1.1 节（室内）
- **Zijian**：第 1.2 节（室外）

第 1.3 节由 Shicheng 自己发，你**不用管**：
- 拿起 / 放下物品（`item_pickup`、`item_drop`）
- 进出房间（`enter:study` 等）
- 递给她东西（`gift:*`）
- 睡眠相关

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
| `carrot` | 胡萝卜（收获后） | Zijian | D2-03 两样都拿着她才领路去厨房 | `Carrot` |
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
- 睡眠转场、早安、晚安都由 Shicheng 负责，床只需要发这两个信号。

## 5. 约定
- `plot_<n>` 是地块编号（`plot_1`、`plot_2`…）。
- 两个盘子是 `plate_1`、`plate_2`。
- 收音机打开就播新闻；栗子会在开机约 4 秒后说话，然后发出 `radio:switch`。
