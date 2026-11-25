> R1 已由队友完成，不再要求（归档，2026-11-24）。

# 回传文档（Yunfan，室内）

姓名：Yunfan　日期：2026-11-22　分支 / 提交：`feature/yunfan-house`，尚未提交

说明：下面的内容已通过批处理重新生成（无编译错误，寻路检查全部 PathComplete），预制体里的字段值已核对。**还没有进过 Play**，所以"已自测"一栏都是"否"。路径都相对 `Assets/Yunfan/`。

## 1. 实际发出的信号

新增的信号：

| 信号名（逐字） | 文件:行号 | 触发时机 | 一次还是可重复 | 已自测？ |
|---|---|---|---|---|
| `player_in_bed:<n>` | Scripts/Bedroom/Bed.cs:43 | 每次抓枕头，无任何条件 | 可重复 | 否 |
| `kettle_filled` | Scripts/Kitchen/Kettle.cs:47 | 水壶在水龙头下装满 | 一次 | 否 |
| `stove_on` | Scripts/Kitchen/StoveBurner.cs:33 | 炉灶从熄灭变成点着 | 可重复 | 否 |
| `kettle_boiled` | Scripts/Kitchen/Kettle.cs:64 | 水烧开 | 一次 | 否 |
| `chopped:carrot` / `chopped:tomato` | Scripts/Kitchen/Ingredient.cs:31 | 该食材被切开 | 每个食材一次（场景里各一个） | 否 |
| `washed:plate_1` / `washed:plate_2` | Scripts/Interaction/Cleanable.cs:82 | 该盘子洗净 | 各一次 | 否 |
| `served:dish` | Scripts/Interaction/PlaceSpot.cs:39 | 汤碗放到餐桌的餐垫上并松手 | 每天一次（日更新后可再发） | 否 |
| `radio_on` | Scripts/LivingRoom/Radio.cs:45 | 收音机开机 | 可重复 | 否 |
| `candle_lit:candle_1` / `candle_lit:candle_2` | Scripts/LivingRoom/Flammable.cs:34 | 该蜡烛第一次点燃 | 各一次 | 否 |
| `clue:mirror_card` | Scripts/Core/TaskTracker.cs:94 | 用手镜读到壁炉台上的反写纸条（和 `task_done:clue_mirror_note` 同时） | 一次 | 否 |
| `clue:red_book` | Scripts/LivingRoom/SecretPanel.cs:49 | 扳动红书、挡板滑开（和 `anomaly:secret_opened` 同时） | 一次 | 否 |
| `clue:safe_note` | Scripts/Core/TaskTracker.cs:94 | 用放大镜读到保险箱里地图上的小字（和 `task_done:read_map` 同时） | 一次 | 否 |
| `light_on:bedroom` | Scripts/Interaction/LightSwitch.cs:23 | 卧室任一盏灯被打开 | 可重复 | 否 |
| `item_found:hand_mirror` | Scripts/Interaction/Cleanable.cs:80 | 扫掉沙发旁的灰尘、露出手镜 | 一次 | 否 |
| `item_placed:hand_mirror@fireplace` | Scripts/Interaction/PlaceSpot.cs:39 | 手镜放到壁炉台上并松手 | 一次 | 否 |
| `door_tamper:study_door` | Scripts/Study/KeyLock.cs:63 | 没插钥匙就压书房门把手 | 可重复 | 否 |

原有信号的变化：

| 信号 | 变化 |
|---|---|
| `task_done:sleep_day1`（Bed.cs:46） | 保留。仍然只在"室内任务做完、夜里、第一次"时发一次，现在不再弹提示 |
| `task_done:sweep_dust`、`task_done:water_houseplant`、`task_done:get_dressed` | 名字不变。日更新后可以再发一次 |
| `task_done:tune_radio` | 名字不变，改成**开机**时发（原来是换台时） |
| `task_done:serve_dish` | 新增，和 `served:dish` 同时发 |
| `task_done:kitchen_light` | 不再发（任务单里去掉了这一项） |
| `anomaly:radio_sos` | 收音机现在第一次开机就停在这个台，所以开机时就会发 |
| `task_done:indoor_day1` | 现在表示：拿到清单、换工作服、扫三堆灰、擦窗都完成（开灯和浇花是可选项） |
| `task_done:indoor_day2` | 现在表示：点蜡烛、点壁炉、开收音机都完成 |
| `task_done:kitchen_day1` | 现在表示：泡茶、煮汤、洗盘、上桌都完成 |

## 2. 改动清单

| 类型 | 路径 | 改了什么 / 加了什么组件 |
|---|---|---|
| 脚本 | Scripts/Bedroom/Bed.cs | 每次抓枕头发 `player_in_bed:<n>`；去掉三条提示 |
| 脚本 | Scripts/Core/TaskTracker.cs | 订阅 `day_tick:<n>`；`TaskTracker.Day`、`TaskTracker.NewDay`、`TaskTracker.ResetTask(id)`；任务条目可标为可选、可带一个附加信号 |
| 脚本 | Scripts/Interaction/PlaceSpot.cs（新） | 触发区：指定物体放进来并松手时发信号 |
| 脚本 | Scripts/Interaction/Cleanable.cs、ToolTarget.cs | 单个洗净信号、扫出手镜信号、每天复位 |
| 脚本 | Scripts/Interaction/LightSwitch.cs | 开灯信号 |
| 脚本 | Scripts/Kitchen/Kettle.cs、StoveBurner.cs、Ingredient.cs | 各自的信号 |
| 脚本 | Scripts/Kitchen/TeaCup.cs | 公开方法 `SetFull(bool)` |
| 脚本 | Scripts/Kitchen/SoupPot.cs | 搅拌完成后显示汤碗 |
| 脚本 | Scripts/LivingRoom/Radio.cs | `radio_on`；订阅 `radio:switch` |
| 脚本 | Scripts/LivingRoom/Flammable.cs、Plant.cs、SecretPanel.cs | 蜡烛信号；盆栽每天复位；`clue:red_book` |
| 脚本 | Scripts/Study/KeyLock.cs | `door_tamper` |
| 脚本 | Scripts/Bedroom/GrabReport.cs | 工作服每天放回衣柜 |
| 脚本 | Editor/ 下 Kitchen、Bedroom、LivingRoom、Study、HouseExterior 五个 Builder | 对应的生成改动 |
| Prefab | Prefabs/ 下 House、Kitchen、Bedroom、LivingRoom、Study、Cellar 及 `House_NavMesh.asset` | 全部重新生成 |
| 场景 | Scenes/Yunfan_Indoor.unity、Sandbox/ 下各测试场景 | 重新生成 |

**没做的项和原因：**

- `player_out_of_bed:<n>`：未做。我方没有"躺下"的状态，只有抓枕头这一下。
- 书架暗门（`SecretDoor`）：没挂 `NPCDoorSensor`。决定是她不能开暗门。
- 储藏间盖板（`CellarHatch`）：没挂 `NPCDoorSensor`，原因见第 8 节。
- 灯、门扇、盘子的每日复位：未做，只复位了第 7 节列出的四样。
- 上锁的门里只有书房门有把手，所以 `door_tamper` 只有 `study_door` 一个。

## 3. 道具 prefab

道具都不是独立的 prefab，是房间 prefab 里的物体。

| itemId | prefab 路径 | 场景中实例名 |
|---|---|---|
| `tea_cup` | Prefabs/Kitchen.prefab | `TeaCup` |
| `kettle` | Prefabs/Kitchen.prefab | `Kettle` |
| `hand_mirror` | Prefabs/LivingRoom.prefab | `HandMirror`（扫出来之前是隐藏的） |
| `study_key` | Prefabs/Bedroom.prefab | `StudyKey` |
| `fuse` | Prefabs/Study.prefab | `Fuse` |
| `gate_key` | Prefabs/Cellar.prefab | `GateKey/GateKey_StandIn`（室外的真钥匙被挪过来后隐藏） |
| （新）汤碗 | Prefabs/Kitchen.prefab | `SoupBowl`（煮好汤之前是隐藏的） |

## 4. 场景对象（层级路径 + 命名）

场景 `Yunfan_Indoor.unity`，都在 `Indoor_Root/House/` 下。

| 对象 | 场景层级路径 | 实际命名 |
|---|---|---|
| 床（枕头） | `Bedroom/BedInteraction/PillowSleep` | `PillowSleep`（挂 `Bed`） |
| 正门 | `Exterior/FrontDoor` | `FrontDoor`（已挂 `NPCDoorSensor`） |
| 卧室门 | `Bedroom/BedroomDoor` | `BedroomDoor`（已挂 `NPCDoorSensor`） |
| 书房门 | `Study/StudyDoor` | `StudyDoor`（已挂 `NPCDoorSensor`，上锁时也生效） |
| 暗门 | `Study/SecretDoor` | `SecretDoor`（没挂感应器） |
| 地窖活板门 | `Cellar/StairCover/CellarHatch` | `CellarHatch`（没挂感应器） |
| 保险丝槽 | `Cellar/FuseSlot` | `FuseSlot`（挂 `KeyLock`）；电闸是 `Cellar/Breaker` |
| 通电后亮的灯 | `Cellar/Lighting/LightsOn` | `LightsOn` |
| 餐垫（上桌的触发区） | `Kitchen/PlaceMat` | `PlaceMat` |
| 壁炉台触发区 | `LivingRoom/MirrorSpot` | `MirrorSpot` |
| NPC 锚点 | `NPCPoints/door_in`、`NPCPoints/kitchen_stove` | 同名 |
| 正门（Front Key Gate）、`OldDoorKeyPedestal`、`OldDoorKeySpot` | 不是我的 | — |

三扇门的感应器都用默认值：`doorLeaf` 留空（门的根物体就是会转的门扇，轴心在合页上），`hingeAxis` (0,1,0)，`openAngle` 95，`range` 1.2。

## 5. NavMesh 变更

| 项 | 做了什么 | 连通性自测 |
|---|---|---|
| 烘焙范围改动 | 没有改范围。`NavMeshSurface` 在 `House` 预制体根物体上，数据是 `Prefabs/House_NavMesh.asset`，这次重新烘了 | 批处理里从 `door_in` 到门廊、客厅、厨房、灶台前、走廊、卧室、书房、楼梯平台、储藏间、Finale 门洞，全部 PathComplete |
| 地窖楼梯 / 地窖地板 | 都在网格里 | 同上 |
| 正门洞口（不 Carve） | 所有门都没有 `NavMeshObstacle` | 同上 |
| 农田、迷宫 | 不是我的 | — |

## 6. 床

| 问题 | 回答 |
|---|---|
| 每次点击枕头是否都发 `player_in_bed:<n>`？ | 是，每次抓枕头都发，没有条件 |
| `n` 的值 | 开局是 1；收到 `day_tick:<n>` 且 n 比当前大时更新。取自 `TaskTracker.Day` |
| `player_out_of_bed:<n>` | 不发 |
| `task_done:sleep_day1` 是否原样保留 | 保留，条件和以前一样，只发一次 |

## 7. 日更新

| 问题 | 回答 |
|---|---|
| 是否订阅了 `day_tick:<n>`？ | 是，在 `Scripts/Core/TaskTracker.cs` |
| 收到后调用了什么方法 | 触发静态事件 `TaskTracker.NewDay`，各物体自己订阅并复位 |
| 重置了什么 | 三堆灰尘（`sweep_dust`）；汤碗回到灶台旁、可以再上桌（`served:dish`）；盆栽要重新浇（`water_houseplant`）；工作服回到衣柜（`get_dressed`）。对应的任务条目同时变回未完成，所以完成时会再发一次信号 |
| **没**重置什么 | 保险丝和供电、正门钥匙、所有门锁、保险箱、暗板、线索进度、灯、门扇的开合、盘子、窗户、茶杯、蜡烛和壁炉 |
| 是否幂等 | 是。n 不大于当前天数的 `day_tick` 会被忽略；只有当天做过的东西才会被复位 |
| 你的"天"从几开始 | 1 |

`day_start:2` 我没有订阅，只用 `day_tick`。

## 8. 自测记录

| 信号 / 项目 | 结果 |
|---|---|
| 编译 | 批处理生成通过，无编译错误（`BuildLogs/handoff.log`） |
| 寻路 | 10 条路径全部 PathComplete |
| 预制体字段 | 各信号名已在预制体文件里核对 |
| 所有信号在 Console 的 `[Event]` | **未测**，还没进过 Play |

- 地窖活板门自测：**没有挂感应器，所以没测。** 原因：盖板的合页轴是水平的，感应器按"水平距离"选开门方向（`AwayAngle`），向上翻和向下翻两种情况算出来的水平距离几乎一样，方向不可靠，可能翻进地板。要挂的话需要给感应器加一个"固定开启方向"。现在她是直接穿过盖着的盖板走下去。
- 已知问题：
  - 上锁的书房门挂了感应器。感应器播完动画会恢复刚体原来的运动学状态，所以门不会被解锁；但门开着的那一两秒玩家可以跟进去。这是我方接受的。
  - 汤碗每天复位只是把碗放回灶台旁，不需要重新煮汤。

## 9. 对"待你回答"问题的回答

| 编号 | 回答 |
|---|---|
| Q1 | `clue_mirror_note` 就是"镜子读卡片"，现在同时发 `clue:mirror_card`。扳红书、挡板滑开时发 `clue:red_book`；`clue_diary` 是之后拿起挡板里的日记，仍然保留。`clue_tea_warning` 是卧室床上方墙上的刻字，不在你的顺序里。"三件事"纸条是保险箱里的地图：用放大镜读到上面的小字时发 `clue:safe_note` |
| Q2 | 可以，已改成开机时发 `radio_on`，每次开机都发 |
| Q3 | `DirtyPlate_Table` 是 `plate_1`，`DirtyPlate_Counter` 是 `plate_2`，各发一次。上桌：汤搅拌完成后灶台旁出现一碗汤（`SoupBowl`），端到餐桌的餐垫上松手就发 `served:dish` |
| Q4 | 可以，`candle_lit:candle_1`（`Candle_A`）和 `candle_lit:candle_2`（`Candle_B`） |
| Q5 | 不发 `player_out_of_bed`，请在醒来时自己复位 |
| Q6 | 工作服抓起即消失；日更新时放回衣柜，可以再换一次并再发 `task_done:get_dressed` |
| Q7 | 已加 `TeaCup.SetFull(bool)`。传 true 显示满杯并冒热气；传 false 清空，可以重新倒 |
| Q8 | 能开。书房门上锁时感应器也生效；暗门不行 |
| Q9 | 烘到了，从 `door_in` 到储藏间地板是 PathComplete。储藏间地面 y = -2.8，可走范围大约 x 1.5..7.0、z -5.6..-0.1，南墙边 x 2.5..5.0 有架子，东墙边有桶 |
| Q10 | 卧室两盏灯：门边的吸顶灯开关和床头灯按钮。任一盏打开都发 `light_on:bedroom`，可重复 |
| Q11 | 已加 `TaskTracker.ResetTask(id)`，日更新时我方自己调用，你不用调 |
| G3 | 断电时玩家也能拿到正门钥匙，只是储藏间是黑的；钥匙和供电没有绑定 |

## 10. 给 Shicheng 的接口说明

- `player_in_bed:<n>` 每次抓枕头都发，连抓会连发。
- `stove_on`、`radio_on`、`light_on:bedroom`、`door_tamper:study_door` 都会重复发。
- `radio:switch`：收音机没开时会先开机（这时会多发一次 `radio_on`），再切到下一个台。
- 收音机开机时停在带杂音和求救电码的那个台，当作新闻的占位；你发 `radio:switch` 后换到音乐台。新闻的正式音频还没有。
- `HandMirror` 和 `SoupBowl` 在出现之前是隐藏（未激活）的物体。
- 工作服被拿起后会隐藏，日更新时重新出现。
- 室内任务单按你的流程重排了：卧室抽屉里的清单是第 1 天上午（清单、换衣服、扫地、擦窗，开灯和浇花可选）；冰箱上的清单是泡茶和第 2 天午饭；客厅的清单是第 2 天晚上（蜡烛、壁炉、收音机）。
- 第 1 天的家务没有按天加锁，玩家可以提前做第 2 天的事，信号会照发。
