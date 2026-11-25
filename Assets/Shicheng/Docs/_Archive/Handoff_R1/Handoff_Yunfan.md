> R1 已由队友完成，不再要求（归档，2026-11-24）。

# 给 Yunfan 的对接清单（室内）

2026-11-22（F2b 修订）· Shicheng · 信号名**区分大小写**，一律 `GameEvents.Raise("…")`，无载荷（参数写在冒号后）。

## A. 先看这个

栗子靠室内信号推进 Day 1–2 的每一步和 Day 3 的睡眠 / 主线。**我们已经把自己的名字改成和你们现成的一致，你们不需要改任何已有信号**（见 C）。你们要做的只有：**① 床（P0）**；**② 少数新增信号（D）**；**③ 回答 C 里标"待你回答"的几个问题**。没做的步骤我现在靠调试面板手动模拟，**不做 = 剧情停在"等待"**。
**P0** 主线必需 · **P1** 体验必需（缺了会卡顿 / 台词对不上，但不断）· **P2** 加分。发信规则：只在动作**成功**时发；"1"= 一次就够，"↻"= 每次都发。

## B. 床（P0：Day 3 的睡眠和跨天都靠它）

**让不让玩家睡全部由 Shicheng 判断，你只负责"点床就发信号"**：玩家**每次**点击 / 躺上床发 `player_in_bed:<n>`，起身发 `player_out_of_bed:<n>`（n = 当天剧情天数）。`GameEvents.Raise` 只有字符串，所以天数写在冒号后；我们会剥掉 `:<n>`，带不带天数等价。**去掉** Bed.cs 里的三个条件——"做完家务"（`choresDone`，:17、:24、:47）、"18–5 点"（`IsNight()`，:32–37、:49）、"只能睡一次"（`slept`，:17、:42、:53）；Toast 也不用了（我们会播玩家心声）。**`task_done:sleep_day1` 保留不动**（Day 1 照旧，我们不消费它，两个信号都收到也不会睡两次）。

```csharp
public int storyDay = 1;                                   // Bed.cs:12 附近：我们的天数（Day 1 / 2 / 3 = 1 / 2 / 3）
void OnGameEvent(string id)                                // Bed.cs:22：在原有 if 之外加一句
{ if (id.StartsWith("day_tick:") && int.TryParse(id.Substring(9), out var n)) storyDay = n; }
void TrySleep()                                            // Bed.cs:39：整个方法换成
{ TutorialPopup.CompleteFor(this); GameEvents.Raise($"player_in_bed:{storyDay}"); }   // 每次点击都发，无任何条件
```
天数来源：我们每次越过 08:00 发 `day_tick:<n>`（n = 新的一天；Day 1 开局是 1，睡过第一晚后 `day_tick:2`，再睡后 `day_tick:3`）。你场景里若已有"当天计数"就直接用它。n 只用于日志，我们的判断不依赖它。
- **Q5** 现在是"抓枕头"触发，没有"躺下 / 起身"状态。`player_out_of_bed:<n>` 你想怎么判定（松手？离开床？）。做不到也行：醒来时我们自己复位，只发 `player_in_bed` 就够。

## C. 你们已经在发的名字 → 我们现在用的名字

TaskTracker 在每个任务**第一次**完成时发 `task_done:<id>`（TaskTracker.cs:59、:65）。旧名我们继续接受，你们**不用改**。

| 你们发的（文件:行号） | 我们现在用的 | 状态 |
|---|---|---|
| `task_done:sweep_dust`（Cleanable.cs:55；LivingRoom.prefab:14933 / 15396 / 38032） | `task_done:sweep_dust` | 已对齐 |
| `task_done:clean_window`（Cleanable.cs:55；LivingRoom.prefab:279） | `task_done:clean_window` | 已对齐 |
| `task_done:water_houseplant`（Plant.cs:39；:72490） | `task_done:water_houseplant` | 已对齐 |
| `task_done:get_dressed`（GrabReport.cs:37；Bedroom.prefab:8655 WorkClothes） | `task_done:get_dressed` | 已对齐 |
| `task_done:make_tea`（TeaCup.cs:37；Kitchen.prefab:51219，杯子倒满热水） | `task_done:make_tea` | 已对齐 |
| `task_done:cook_soup`（SoupPot.cs:31；:91192，搅拌完成） | `task_done:cook_soup` | 已对齐 |
| `task_done:light_fire`（Flammable.cs:29；LivingRoom.prefab:30665 Fire） | `task_done:light_fire` | 已对齐 |
| `task_done:safe_opened`（Keypad.cs:53；Study.prefab:44798） | `task_done:safe_opened` | 已对齐 |
| `task_done:restore_power`（KeyLock.cs:71）· `task_done:get_gate_key`（GateKeySpot.cs:55） | 同名 | 已对齐 |
| `task_done:tune_radio`（Radio.cs:37，**换台**才发） | `radio_on`（收音机**开机**） | **待你回答 Q2** |
| `task_done:light_candle`（Flammable.cs:29；两支 Wick :22821 / :37869 共用一个 id，只会发一次） | `candle_lit:<id>`（每支各一次） | **待你回答 Q4** |
| `task_done:wash_dishes`（Cleanable.cs:55；DirtyPlate_Table :17785 / DirtyPlate_Counter :18227，两盘都洗净才发一次） | `washed:plate_1` / `washed:plate_2`（每盘各一次） | **待你回答 Q3** |
| `task_done:bedroom_light`（LightSwitch.cs:30；Bedroom.prefab:6974，只一盏、只第一次） | `light_on:bedroom`（任一盏灯打开，↻） | **待你回答 Q10** |
| `task_done:clue_mirror_note`（HandMirror.cs:92）· `task_done:clue_diary`（GrabReport.cs:37，Diary :92987）· `task_done:clue_tea_warning`（ViewpointReveal.cs:34，WallWriting :11644）· `anomaly:secret_opened`（SecretPanel.cs:47） | `clue:mirror_card` / `clue:red_book` / `clue:safe_note` | **待你回答 Q1** |

`task_done:sleep_day1`（Bed.cs:56）、`anomaly:*`、`task_done:read_list` / `read_map` / `kitchen_light` / `get_flashlight`、各 `*_day1` 汇总：我们不用，保留即可。

**请回答：**
- **Q1** 夜间调查顺序是：镜子读卡片 → 红书 → 八音盒弹出钥匙 → 保险箱 → 保险箱里的纸条。`clue_mirror_note` 是"镜子读卡片"吗？翻红书（SecretPanel）该算 `clue:red_book` 还是 `clue_diary`？`clue_tea_warning` 是什么？"三件事"纸条是哪个物体、怎么读到（目前没有该交互）？
- **Q2** `radio_on` 能在**开机**（Radio.cs:23 `power.Pressed`）时发吗？
- **Q3** `DirtyPlate_Table` / `DirtyPlate_Counter` 哪个是 plate_1？每盘洗净能各发一次吗？"盛菜上桌"（`served:dish`）是什么交互（现在 SoupPot 只到搅拌）？
- **Q4** 两支蜡烛能各发一次吗？id 建议 `candle_1` / `candle_2`。
- **Q10** 卧室有几盏灯？我们要"任一盏打开就发、可重复"的 `light_on:bedroom`；能行吗？

## D. 需要你新增的信号（队友代码里现在没有）

| 优 | 信号（复制即用） | 何时发 · 加在哪 · 次数 | 没做的后果 |
|---|---|---|---|
| P0 | `Raise("kettle_filled");` · `Raise("stove_on");` · `Raise("kettle_boiled");` | 水壶首次装满 Kettle.cs:46 · 1；炉灶点着 StoveBurner.cs:31 · ↻；首次烧开 Kettle.cs:62 · 1 | Day 1 泡茶卡住 |
| P0 | `Raise("chopped:" + ingredientId);` → `chopped:carrot`、`chopped:tomato` | 每个食材被切开 Ingredient.cs:24 · ↻ | Day 2 卡在切菜 |
| P0 | `Raise("served:dish");` | 菜盛好摆上餐桌（交互待定，Q3）· 1 | Day 2 卡在上桌 |
| P0 | `Raise("washed:plate_1");` `plate_2` | 每个盘子洗净（Q3）· 各 1 | Day 2 卡在洗盘 |
| P0 | `Raise("radio_on");` | 收音机开机（Q2）· ↻ | Day 2 卡在收音机 |
| P0 | `Raise("clue:mirror_card");` `"clue:red_book"` `"clue:safe_note"` | 见 Q1 · 各 1 | Day 2 夜间调查卡住 |
| P1 | `Raise("candle_lit:" + id);` | 每支蜡烛点燃（Q4）· 每支 1 | 她提醒两次后照常继续 |
| P1 | **你订阅** `radio:switch` | 她说完 "Oh, not this one…" 后我们发，收音机切台 | 台词和声音对不上 |
| P1 | 门感应器 | 见 G | 她穿门 / 卡在门前 |
| P2 | `Raise("light_on:bedroom");`（Q10）· `Raise("item_found:hand_mirror");`（Cleanable.cs:50–53 扫出手镜）· `Raise("item_placed:hand_mirror@fireplace");`（需一个触发区）· `Raise("door_tamper:" + doorId);`（拉 / 推锁着的门，↻） | 各 1（door_tamper ↻） | 少几句回响；怀疑涨得慢 |
| P2 | 日更新后可再发 | Day 3 委托"扫地 / 上桌"每天可再做一次：日更新后灰尘 / 盘子复位，完成时再发 `task_done:sweep_dust` / `served:dish`。TaskTracker 每个任务只发一次（:59）→ 需要 `TaskTracker.ResetTask(id)`（**Q11** 你愿意加吗） | 这两类委托只能完成一次 |

## E. 日更新

我们每次越过 08:00 发一次 `day_tick:<n>`（n = 新的一天：睡过第一晚 = 2，第二晚 = 3；Day 1–2 只在玩家睡觉那次发，Day 3 起自然流逝 / 睡过去 / 死亡后 08:30 都发；Day 2 早上另有 `day_start:2`，用 `day_tick` 即可忽略它）。**你们代码里现在没有任何"每日重置"**（我搜了 `Yunfan/Scripts`：没有 day / reset 相关调用），要不要重置、重置什么由你决定。

**方案 A（推荐）**：你自己订阅，收到后调用你自己的重置方法；用 `lastDay` 防重入（重复 / 乱序的 `day_tick` 安全）：
```csharp
int lastDay = 1;
void OnEnable()  => GameEvents.OnEvent += OnEvent;
void OnDisable() => GameEvents.OnEvent -= OnEvent;
void OnEvent(string id) { if (id.StartsWith("day_tick:") && int.TryParse(id.Substring(9), out var n) && n > lastDay) { lastDay = n; ResetOrdinaryState(); } }
```
**方案 B（备选）**：你告诉我你的公开方法名，我加一个小适配器去调用——会引入对你类名的编译依赖，所以优先方案 A。

| 该重置（你决定做不做） | **不能重置**（主线进度，死亡后也保留） |
|---|---|
| 普通灯关闭（`LightSwitch.Set` 是 private，LightSwitch.cs:23；要的话加个公开方法）· 门扇关回去 · 服装恢复（Q6）· 可重复委托用的灰尘 / 盘子（Cleanable.cs:45 `Done`、静态 `left` :18）· 植物浇水（Plant.cs:23 `watered`） | 保险丝是否已装与供电（KeyLock.cs:27 `inserted`/`open` 及 `switchOn`/`switchOff`，Cellar.prefab:5549 FuseSlot）· 正门钥匙（GateKeySpot.cs:16 `placed`/`found`）· 门锁（解锁永久保留，D-07）· 保险箱 / 暗板 / 线索进度（Keypad.cs:22、SecretPanel.cs:19、Reveal.cs:24） |

- **Q6** "服装恢复"指什么？WorkClothes 现在抓起即消失（`consume`，GrabReport.cs:13）。

## F. 道具 prefab

按**名字含关键词**识别（大小写不敏感，查物体及上 3 层父物体名），关键词不复用、不放进父物体名。已核对 ✅：

| itemId | 名字含 | 现状 | 用在哪 |
|---|---|---|---|
| `tea_cup` | `TeaCup` | ✅ Kitchen/TeaCup | Day 1 递茶；**Day 3 危险茶同一个杯子** |
| `kettle` · `hand_mirror` · `study_key` | `Kettle` · `HandMirror` · `StudyKey` | ✅ | Day 1 拿水壶 · Day 3 起拿着可疑 · Day 2 书房钥匙 |
| `fuse`（别用 FuseBox / FuseSlot）· `gate_key` | `Fuse` · `GateKey` | ✅ Study/Fuse · Cellar/GateKey、GateKey_StandIn | 拿着算可疑 |

根物体挂 `XRGrabInteractable` + `Rigidbody`（栗子拿杯子时会临时设 kinematic、关碰撞体和抓取，放手恢复）；不用 Joint，别每帧强设杯子位置。**场景里只放一个 `TeaCup`**，普通茶和 Day 3 共用。新增 / 改名后把路径写进回传文档。
- **Q7** Day 3 她端出去的杯子要显示为满的，而 `fullVisual` 现在只在倒满水后才亮。能给 TeaCup 加个公开方法（如 `SetFull(bool)`）吗？

## G. 场景改动

**1. 她会走过的门挂 `NPCDoorSensor`**（`_Shared/Scripts/NPCDoorSensor.cs`；现在场景和 prefab 里一个都没有）。候选：`FrontDoor`（House.prefab:4911）、`BedroomDoor`（Bedroom.prefab:11051）、`StudyDoor`（Study.prefab:46912）、`SecretDoor`（Study.prefab:44852）、地窖活板门。选会转的门板（**枢轴在合页**）→ Add Component → `doorLeaf` 填门板 → `hingeAxis` 填合页轴（普通门 `(0,1,0)`）→ `openAngle` 95、`range` 1.2 默认可用 → **门洞不要加 NavMeshObstacle / Carve**。效果：她走近自动朝远离她的一侧开、离开约 1 s 后关；玩家抓着的门她不碰。
- **Q8** `StudyDoor` 上锁时她要不要能开（不影响玩家那把锁）？

**2. 地窖活板门（CellarHatch，向上翻开）：** 水平合页轴 `(0,0,-1)`（Cellar.prefab:1335）→ `hingeAxis` 填它；Sensor 只比"水平距离"选方向（NPCDoorSensor.cs:225–239），横向合页时可能翻进地板，请实测——不对就要给 Sensor 加"固定开启方向"（`_Shared` 对我们只读，**需要你同意**或你来改）；Sensor 动画期间会把刚体设 kinematic（:261–265、:282），请测放手后不抖不弹；**NavMesh**：楼梯可走、洞口不 Carve、地面 ↔ 楼梯 ↔ 地窖地板要连通。她会走到 `basement_entrance`，再到 `ending_b_kuri_wait`（地窖里的点由我摆，请告诉我哪些位置能走）。
- **Q9** 地窖 NavMesh（House_NavMesh.asset）烘到楼梯和地窖地板了吗？

**3. 灯光 / 保险丝**：我们等 `task_done:restore_power`（已对上），不需要另发 `fuse_installed`。请确认：断电时玩家能否提前拿到正门钥匙（GateKeySpot 与供电无关）？

## H. 测试方法

Play 后每个信号都会在 Console 打 `[Event] <信号名>`，看名字对不对即可；完整 Main 场景里还可开 **FarmSide → Debug → Story Signal Panel → 日志 Log**：来源 `scene` = 你们的代码发的，`panel` = 我手动模拟的。床：点枕头应看到 `[Event] player_in_bed:<n>`，**每次点击都出现**。

## I. 完成后请留给我们的回传文档

做完后复制 [Handoff_Return_Template.md](Handoff_Return_Template.md)，填好，命名 **`Return_Yunfan.md`**，放在 `Docs/Handoff/`，然后通知我。重点：实际发出的信号（文件:行号、一次还是可重复）、改动清单、道具 prefab 路径、场景对象路径、地窖活板门自测结果、**床：每次点击是否都发信号、带的天数值**、日更新、对 Q1–Q11 的回答。
