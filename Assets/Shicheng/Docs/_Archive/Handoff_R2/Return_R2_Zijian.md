# Zijian 室外对接回传 R2

2026-11-25 · 分支 `feature/zijian-r2` · 基于 `origin/main@27b96b1`。以下坐标均为当前合并场景的世界坐标（米）。

## 1. 任务板信号

| 信号 | 成功条件 | 自测 |
|---|---|---|
| `collected:wood` | `Assets/Zijian/Scripts/FarmCareSite.cs:116`，首次成功收取该根倒木并增加库存时发一次。再次点击同一根已收倒木不会计数。 | FarmCarePlayValidation 收空草地时精确收到 20 次。 |
| `mined:stone` | `Assets/Zijian/Scripts/FarmCareSite.cs:262`，矿点剩余量减一且获得一块石头时发一次。 | 同一测试采空五处矿点时精确收到 15 次。 |

两个信号都可重复，任务板每条加一。已有动物信号保持 `fed:sheep`、`fed:cow`、`milked:cow`、`sheared:sheep`。

## 2. 场景与道具

以下路径均相对于 `Zijian_Outdoor/Outdoor Structure/`。独立场景文件在 `Assets/Zijian/Scenes/Zijian_Outdoor.unity`。

| 项 | 层级路径 | 接口或玩法 |
|---|---|---|
| 两只羊 | `Animal Area/Sheep_Clover`、`Animal Area/Sheep_Mallow` | 场景序列化命名，每个名字各一只。一个铃召集整群。 |
| 圈门 | `Animal Area/Open Paddock Gate` | 已打开的门扇禁用 BoxCollider，并设 NavMeshModifier.ignoreFromBuild。牛羊保留物理碰撞，移除四个会雕刻导航面的障碍组件。 |
| Sora 主墓 | `Communal burial ground/Grave_Sora` | 独立 prefab 为 `Assets/Zijian/Prefabs/Grave_Sora.prefab`，原位替换主墓，保留铭牌绑定。碑面朝世界 **−Z**。 |
| 花环 | `Communal burial ground/Grave_Sora/Wreath_Sora` | 位于名字上方，淡蓝与白色花瓣、金枝和两侧蓝色下垂花穗。碑脚另有花圈。 |
| 献花站位 | `Communal burial ground/Sora visiting point` | NPCPoint ID 为 `CemeterySora`，世界 **(−17, 0, −1.5)**。面向 **+Z** 看碑。碑面名字中心约 **(−17, 0.82, 1.44)**，可用于相机对焦。 |
| N03 喂养记录 | `Animal Area/N03 Feeding record` | 饲料槽边，两行英文，可近看或拿起。 |
| N08 破旧便条 | `Exterior Maze/N08 Weathered note` | 迷宫西侧岔路旁朝向通道，离地 1.38 m。 |
| N04 园艺签 | `Communal burial ground/N04 Garden tag` | 墓旁花丛下方，可拾起。 |
| A05 木栏 | `Animal Area/Fence Run/A05 Replaced rail` | 靠近饲料槽的一段原木栏换成稍新的木色，无文字或交互。 |

三张纸条均为场景中的固定实例，使用 XR 抓取，无剧情信号、等待条件或阅读存档。原农田汤提示保留。V2 没有新增可登记的剧情 itemId。

## 3. 主墓与旧墓数量

保留现有墓园、前三任位置、二十个动态墓位和溢出纪念碑。主墓新增打磨倒角、浅色石沿与蓝白花饰。V2 提到两块家族墓，当前室外墓园接口及场景可确认的固定墓为 **Sora 加前三任，共四块**。本次按原位升级的要求施工，未增建或移动家族墓。花环参考图存放在 `Docs/Handoff/Reference/`。

## 4. 菜篮与厨房

四个袋格共用原有蔬菜与厨房配料。放下袋子，用空手指向装菜的格子，按一次 trigger 弹出一份。指袋身可取当前选中或首个有菜的格子。握住袋子时，持袋手 trigger 仍可取出。修复位于 `FarmHarvestBag.cs`、`FarmBagSlot.cs` 及 `Harvest bag stand.prefab`；按住 trigger 不会连续倾倒。测试实际把满袋移到厨房锅旁，在那里逐件取出并由汤锅接收。

## 5. 导航、XR 与室内接口

`Paddock Ground` 是可见地面网格，脚下有已烘焙的草地碰撞面。原传送脚本会拒绝整个圈内区域。移除该判断后，仍检查地面、身体净空、房屋禁区及直线是否跨越不可走区域。`Outdoor Humanoid NavMesh.asset` 使用 Outdoor Structure 下的物理碰撞体重烘。采样及到达结果见第 7 节。

移除正式室外场景根对象 `XR Origin (XR Rig)`（含相机、AudioListener 和控制器）。其子对象均属测试 rig，无需迁移农场道具。室外没有独立 EventSystem。编辑器入口 **FarmSide → Outdoor → Open Test Rig Sandbox** 可在单独的 Sandbox 中准备测试 rig。床、室内门、地窖、保险丝由 Yunfan 对接；室外正门、钥匙台和旧钥匙锚点延用 R1 路径。

## 6. 每日结算

`FarmCare` 继续订阅 `day_tick:<n>`。从 Day 1 开始，相同日期或较早日期直接返回。新日保留未收取的木头，缺货时至少补足五根可采木头；耗尽的矿点恢复三块。结算不返还消耗过的农资，也不改钥匙、门锁、床、主线或墓园进度。

## 7. 自测与待实机验收

| Unity 6000.5.6f1 检查 | 结果 |
|---|---|
| `StoryHandoffNavigation.Run` | 通过。Humanoid `SamplePosition`：farm_field **(−13.92, 0.04, −21.31)**、羊侧 **(9.00, 0.04, −18.60)**、牛侧 **(18.00, 0.04, −18.60)**；到两中心均为 PathComplete，原迷宫、墓园和前门路线也通过。 |
| `PaddockWalkValidation.Run` | Play Mode 通过。动物活动时，从 farm_field 分两次出发，代理实际到达 **(9.21, 0.04, −18.72)** 和 **(17.85, 0.04, −18.80)**；行走中持续检查目的地可采样。 |
| `CemeteryPlayValidation.Run` | 通过。固定铭牌、二十个动态墓、溢出、种子重放和墓位间距通过。墓前 1.84 × 1.84 m 九点采样及路径通过，NPC 代理从农舍走到献花位。 |
| `HarvestBagPlayValidation.Run` | 通过。三胡萝卜加一番茄，满袋拒绝第五份，袋子复位保留库存；在厨房验证放下、指向、单次 trigger、持袋取出与汤锅接收。 |
| `FarmCarePlayValidation.Run` | 通过。首日逐件计数，收空后的次日出现五根木头，矿点重新可采。日志合计 21 条 `[Event] collected:wood`（含次日的一根），15 条 `[Event] mined:stone`。 |
| `FarmAchievementPlayValidation.Run` | 通过。改名后两只羊仍可分别照料，动物每日限制、友好成就及农夫增产通过。 |
| `FeedingRingPlayValidation.Run` | 通过。为第二头牛调整集合点，避开棚旁窄口；一次铃声召集两牛两羊，各自抵达并发一次喂食事件。单牛绕障、等待进食及恢复漫步也通过。 |
| `FarmPalettePlayValidation.Run` | 四场景内 XR Origin、AudioListener、EventSystem 各一个，均属于 Main。模拟手柄通过农具抓取、进屋、右摇杆预览、草地与两侧圈内空地落地，并拒绝有障碍的落点。 |

**仍需 Quest 实机确认**：站在墓前 1.5–2 m 看名字与花环，手持纸条 0.4–0.5 m 看两行英文，并实际走过圈门。以上测试使用 Unity 编辑器和模拟输入。编辑器日志另有 XR Device Simulator 示例 UI 初始化时的 `ArgumentOutOfRangeException`（`XRDeviceSimulatorUI.cs:508`）；上述交互断言通过。批处理日志在工作树同级的 `R2-<验证类名>.log`。

## 8. Shicheng 接入

任务板订阅第 1 节两个信号并自行累计；不用读取农场库存。献花站位继续使用 `CemeterySora`。如需新增 `grave_sora_focus`，第 2 节给出了站位、铭牌中心和朝向。R2 的装饰、纸条及替换木栏无需注册事件，无额外问答项。
