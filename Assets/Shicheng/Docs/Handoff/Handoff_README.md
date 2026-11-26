# 队友交接总览（给 Shicheng 自己看）

> **R2（2026-11-24）**：R1 的 Handoff / Return 已移入 [../_Archive/Handoff_R1/](../_Archive/Handoff_R1/)（队友已完成，细节去那里查）。现行清单只含本批新增任务：[Handoff_Yunfan.md](Handoff_Yunfan.md)、[Handoff_Zijian.md](Handoff_Zijian.md)。R2 回传请用模板另存为 `Return_R2_Yunfan.md` / `Return_R2_Zijian.md`。下文是 R1 时期的总览（信号总表仍有效）。

2026-11-22（F2b 修订）· 以代码为准（SignalCatalog.cs、SignalAliases.cs、day1/day2/d3_*.story、MainLineCoordinator、ItemCatalog、Yunfan / Zijian 目录，均只读）。队友文档：[Handoff_Yunfan.md](Handoff_Yunfan.md)、[Handoff_Zijian.md](Handoff_Zijian.md)；回传模板：[Handoff_Return_Template.md](Handoff_Return_Template.md)（队友填好后命名 `Return_Yunfan.md` / `Return_Zijian.md`，放本目录）。

> **G（2026-11-22，两人已回传并合入）**：§0–§5 是交接前的记录，其中"面板模拟 / 待回答 / 队友未交付"已过时——**两人的信号现在全部是真实的**（§7）。接入后的逐项验证看 **§6 连接验证**，需要队友做的事看 **§8**。登记表：`Story/Core/TeammateSignals.cs`；导出：`Docs/SignalCatalog.md` §4。

## 0. F2b 之后变了什么

1. **名字已对齐**：我方 .story / 协调器 / SignalCatalog / 面板 / 测试全部改用队友代码**已经在发**的名字，旧名保留为被接受的别名（`Story/Core/SignalAliases.cs` 的 `Renames` 表，数据驱动；入口统一翻译：`StoryBus.OnGameEvent` + `Director.PostSignal`；`SignalPattern.Match` 与 `seen.*` 也认旧名）。共 8 条（旧 → 新）：`task_done:indoor_sweep → task_done:sweep_dust`（Cleanable.cs:55）· `indoor_windows → task_done:clean_window`（Cleanable.cs:55）· `indoor_plants → task_done:water_houseplant`（Plant.cs:39）· `outfit:work → task_done:get_dressed`（GrabReport.cs:37）· `fireplace_lit → task_done:light_fire`（Flammable.cs:29）· `tea_poured → task_done:make_tea`（TeaCup.cs:37）· `cooked:dish → task_done:cook_soup`（SoupPot.cs:31）· `safe_open → task_done:safe_opened`（Keypad.cs:53）。**队友不需要改任何已有信号。**
2. **仍待队友回答（未改，不猜）**：`radio_on`（他发的是换台 `task_done:tune_radio`，Radio.cs:37）· `candle_lit:<id>`（两支蜡烛共用 `task_done:light_candle`，只会发一次）· `washed:plate_1/2`（`task_done:wash_dishes` 两盘都洗净才发一次）· `light_on:bedroom`（`task_done:bedroom_light` 只一盏、只第一次）· `clue:mirror_card / red_book / safe_note`（`clue_mirror_note` / `clue_diary` / `clue_tea_warning` / `anomaly:secret_opened` 的对应关系）= **5 项**；另有 `served:dish`（无交互）、`kettle_*` / `stove_on` / `chopped:*`（队友代码里没有）属于"新增"，不是改名。
3. **床改成 P0、由 Yunfan 改**：玩家**每次**点击床他发 `player_in_bed:<n>`（n = 当天剧情天数），起身发 `player_out_of_bed:<n>`，不加任何时段 / 家务 / "首次"限制；能不能睡由我们判断（Day 3 窗口 **18:00–05:00**，参数只在 `SleepRules.FreeSleepFrom / FreeSleepUntil`）；窗口外或 `SleepBlocked` 只播心声。我方入口已把 `player_in_bed:<n>` 剥成 `player_in_bed`。他的 `task_done:sleep_day1` 保留不动，我们不消费。**没做时面板模拟**：「推进 Advance」区第一排 `player_in_bed` 按钮（带当前天数）+ `跳到 17:59` / `跳到 04:59`。Bed.cs 现状：只在"做完家务 + 18–5 点 + 首次"发一次 `task_done:sleep_day1`（:47–57），**从不发** `player_in_bed`。
4. **旧门钥匙**：Zijian 不再做 `OldDoorKey` prefab，改为在迷宫内靠出口一侧造台子 `OldDoorKeyPedestal`（台面中心空子物体 `OldDoorKeySpot`）；**钥匙由我在 Finale 场景里放**（见 §4）。
5. **日更新**：`day_tick:<n>` 的 n = 剧情天数（Day 1 开局 1，不发 `day_tick:1`；睡过第一晚 `day_tick:2` …）= Zijian 的 `FarmCare.Day`（FarmCare.cs:9 起点 1），不用换算。Zijian 订阅 `day_tick` → 调现成的 `BeginDay(n)`（`day <= Day` 直接忽略，FarmCare.cs:120，幂等）；**`BeginDay` 现在只被手动按钮 FarmDayButton 调用（FarmDayButton.cs:48），作物不会随剧情过夜成熟**。Yunfan 侧代码里没有任何每日重置，重置范围由他定。方案 B（我方加适配器）会对 `FarmCare` 类名产生编译依赖，所以优先 A。待 Zijian 回答：天从几开始、`BeginDay` 幂等、死亡后 08:30 是否算新一天。
6. **仍成立的审计结论**：没有"正门只读观察器"（`gate_open:front` 只有面板兜底，MainLine.cs:170 只处理第一次，要不要补 ~30 行你定）；`LightSwitch.TurnOffAll()`、`fuse_installed` 队友代码里不存在；`NPCDoorSensor` 所有场景 / prefab 里一个都没挂；GateKeySpot 只在 Start 后 30 秒内搬钥匙（GateKeySpot.cs:22、:27）；`TaskTracker` 每个任务只发一次（TaskTracker.cs:59、:65）。
7. **与 Decisions 不一致（只在此点出，未改 Decisions.md）**：D-03 写的是 "22:00 至次日 08:00" 可睡，现在改为 **18:00–05:00**（与 Yunfan 的 `Bed.nightFrom/nightTo` 一致）；D-03 "床点击由 Yunfan 提供" 与现在的约定一致。D-07 "作物 … 持续" 即日更新不清作物进度，与 Zijian 的 `BeginDay` 一致。

## 1. 信号总表（每个信号一行）

模拟：**面板·等** = Story Signal Panel「正在等待」区的 ★ 按钮 / Satisfy all / F11；**面板·主线** =「主线 Main Line」区；**面板·委托** =「Day 3 Social」区。Y = Yunfan，Z = Zijian，S = 我（自动）。名字一律用**我们现在用的名字**（旧名仍被接受）。消费点是我们这边的文件:行。

| 信号 | 发出者 | 何时发 | 谁消费 | 没做时我怎么模拟 | 未做后果 | 优 |
|---|---|---|---|---|---|---|
| `task_done:get_dressed` ✅ 已在发 | Y | 抓起工作服 | day1.story:86、:96–97 | 面板·等 | Day 1 卡换衣服 | P0 |
| `task_done:sweep_dust` ✅ | Y | 灰尘全扫净 | day1:127–128；rewards.csv:3；SocialLogic.cs:209 | 面板·等 | Day 1 卡扫地；扫地委托 | P0 |
| `task_done:clean_window` ✅ | Y | 窗户擦净 | day1:131–132 | 面板·等 | Day 1 卡擦窗 | P0 |
| `kettle_filled` · `stove_on` · `kettle_boiled` | Y（新增） | 水壶装满 / 炉灶点着（↻）/ 烧开 | day1:289–295 | 面板·等 | Day 1 泡茶卡 | P0 |
| `task_done:make_tea` ✅ | Y | 杯子倒满热水 | day1:297–298 | 面板·等 | Day 1 泡茶卡 | P0 |
| `chopped:carrot`、`chopped:tomato` | Y（新增） | 食材被切开（↻） | day2.story:187–189 | 面板·等 | Day 2 卡切菜 | P0 |
| `task_done:cook_soup` ✅ | Y | 汤搅拌完成 | day2:196–199 | 面板·等 | Day 2 卡烹饪 | P0 |
| `washed:plate_1`、`washed:plate_2` ❓ | Y | 每盘洗净 | day2:203–204 | 面板·等 | Day 2 卡洗盘 | P0 |
| `served:dish` ❓ | Y（新增，交互待定） | 菜上桌 | day2:207–208；SocialLogic.cs:212 | 面板·等 | Day 2 卡上桌；做菜委托 | P0 |
| `task_done:light_fire` ✅ | Y | 壁炉点燃 | day2:293–294 | 面板·等 | Day 2 壁炉卡 | P0 |
| `radio_on` ❓ | Y | 收音机开机 | day2:297–298 | 面板·等 | Day 2 收音机卡 | P0 |
| `clue:mirror_card` · `clue:red_book` · `clue:safe_note` ❓ | Y | 手镜卡片 / 红书 / 保险箱纸条 | day2:433–474 | 面板·等 | 夜间调查卡住 | P0 |
| `task_done:safe_opened` ✅ | Y | 保险箱开 | day2:463–467 | 面板·等 | 卡保险箱 | P0 |
| `task_done:restore_power` ✅、`task_done:get_gate_key` ✅ | Y（已发对） | 保险丝入槽 + 拉闸 / 首次抓起正门钥匙 | d3_main.story:28、:33 | 面板·主线 | 已通 | P0 |
| `player_in_bed:<n>` | Y（**P0 新**） | 每次点击 / 躺上床 | SleepController.cs:68；day2:508、549；reactions.story:127、160 | 面板「推进」区 `player_in_bed` 按钮 | Day 3 无法主动睡 / 跨天；Day 1–2 有强制睡兜底 | P0 |
| `player_out_of_bed:<n>` | Y | 起身（Q5） | SignalMemory.cs:50 | 同上区 | 状态不复位（醒来会复位） | P1 |
| `sowed:plot_<n>:<crop>` | Z | 播种成功（↻） | day1:213（卡） | 面板·等 | Day 1 卡播种 | P0 |
| `task_done:harvest` | Z | 收获成功（↻） | day2:156（卡）；SocialLogic.cs:213 | 面板·等 | Day 2 卡收获 | P0 |
| `gate_open:front` | Z | 正门被钥匙打开 | MainLineCoordinator.cs:165 → :279 | 面板·主线 | **追逐战 1 不开始，之后全断** | P0 |
| `item_pickup:old_door_key` | S（自动识别） | 抓起台子上的旧钥匙 | d3_main:38；NpcState.cs:199 | 面板·主线 old_door_key | 无钥匙可捡；**还需我填 ItemCatalog 规则并摆钥匙** | P0 |
| `day_tick:<n>`（Z 订阅，Y 可订阅） | S → Z / Y | 每次越过 08:00 | NpcDirector.cs:543 发出 | 无需模拟 | **作物不随剧情过夜成熟** | P0 |
| `candle_lit:<id>` ❓ | Y | 每支蜡烛点燃 | day2:291（超时继续） | 面板·等 | 她提醒两次后继续 | P1 |
| `radio:switch`（Y 订阅） | S → Y | "不要这个"之后 | 我们发：day2:304 | 无 | 声音不换台 | P1 |
| `tilled:` / `fertilized:` / `watered:plot_<n>` | Z | 翻地 / 施肥 / 浇水（↻） | day1:206、209、215（超时继续）；rewards.csv:2；SocialLogic.cs:208 | 面板·等 | 她提醒后照常继续；浇水委托 | P1 |
| `item_pickup:gate_key` | S（自动识别） | 抓起正门钥匙；Z 改名 | d3_main:33；NpcState.cs:199 | 面板·主线 | 有 `task_done:get_gate_key` 兜底 | P1 |
| `NPCDoorSensor`（场景） | Y | 所有她走过的门 | NpcDoorGate.cs、ChaseWorld.cs:231 | 无 | 她穿门 / 门前不等 | P1 |
| `light_on:bedroom` ❓ | Y | 任一卧室灯打开（↻） | day1:86、104、121 | 面板·等 | 少一句回响 | P2 |
| `task_done:water_houseplant` ✅ | Y | 植物浇好 | day1:136、275 | 面板·等 | 她等 20 s 收尾 | P2 |
| `item_found:hand_mirror` · `item_placed:hand_mirror@fireplace` · `door_tamper:<doorId>` | Y（新增） | 手镜扫出 / 放壁炉台 / 拉锁着的门 | day1:158、164；day2:312、314；NpcState.cs:690 | 面板·等 / Send any | 少回响；怀疑涨得慢 | P2 |
| `fed:<动物>` | Z | 喂食成功（名字待定） | SocialLogic.cs:215（占位 `fed:sheep`）；rewards.csv:5 | 面板·委托 | 喂羊委托 | P2 |
| 可重复委托信号 | Y / Z | 日更新后扫地 / 上桌 / 浇水 / 收获可再做再发 | SocialLogic.cs:208–213 | 面板·委托 | 委托只能完成一次 | P2 |

✅ = 队友已在发、我们已对齐；❓ = 待队友回答（名字 / 语义未定，未改）。**不是队友要发的、已自动的**：`item_pickup:kettle`（day1:287）、`item_pickup:study_key`（day2:451）、`item_pickup:fuse`（NpcState.cs:198）靠 ItemCatalog 名字识别；`finale:gate_unlocked` / `story:finale_enter` 是 Finale 自己发；`npc:click` 入口还没做（面板发）。

## 2. 两人共同约定

- 信号 = `GameEvents.Raise("名字")`，**区分大小写**，没有载荷，参数写在冒号后（`plot_<数字>`、`<crop>`、`<id>`、`player_in_bed:<n>`）；只在动作**成功**时发；"1"一次、"↻"每次。Console 里会自动打印 `[Event] 名字`。
- **我们改名字，队友不改**：队友已有信号（`task_done:<TaskTracker id>`、`Keypad.openEvent`）一律不动；要新增别名，只在 `SignalAliases.Renames` 加一行（旧名 → 他们的名）。
- 物品靠**名字含关键词**识别（物体 + 3 层父物体，大小写不敏感）：关键词不复用、不放进父物体名；根物体要 `XRGrabInteractable` + `Rigidbody`；**场景只放一个 `TeaCup`**。
- `day_tick:<n>`：每次越过 08:00 一次（Day 1–2 仅睡觉那次；Day 3+ 自然 / 睡 / 死亡后 08:30）。日更新只重置普通状态；**保险丝及供电、钥匙、门锁、正门状态不重置，死亡后也保留**（D-07）。
- `_Shared` 对我们只读；要给 `NPCDoorSensor` 加"固定开启方向"需 Yunfan 同意。
- 完工回传：复制模板 → `Return_<名字>.md`（含信号表、改动清单、prefab / 场景路径、NavMesh、日更新、自测记录、问题回答、接口说明）。

## 3. 我这边已做的兜底（均已核对代码）

- **主线链**：`d3_fuse` 认 `fuse_installed|task_done:restore_power`（d3_main.story:28）；`d3_gate_key` 认 `item_pickup:gate_key|task_done:get_gate_key`（:33）。
- **睡眠**：Day 1–2 的 `bedtime_drowsy` 约 60 s + 60 s 后强制 `sleep:request`（reactions.story:158–167），没有 `player_in_bed` 也能跨日；Day 3 时钟自然越过 08:00 发 `day_tick`（NpcDirector.cs:534–544）；重复的 `player_in_bed` 在转场期间是 Busy，不会睡两次。
- **正门警报**：`gate_open:front` 重复只处理第一次（MainLine.cs:170）。⚠ 没有只读观察器。
- **面板**：Day 1–2 每个等待一键满足；「主线」区全链按钮；「委托」区完成信号按钮；`gift:tea_cup|gift:tea` 都认（SocialLogic.cs:211）。
- **危险茶**：看门狗防流程卡死（MainLineCoordinator.cs:120–126）。
- **Main 的 TimeRules** 里五条旧事件名（`task_done:cook_breakfast` 等）和我们的信号都对不上，无副作用（Yunfan 沙盒场景里的 `indoor_day1` / `sleep_day1` 跳时规则不在 Main 里）。

## 4. 我要在 Unity 摆放 / 修的

**必做（P0）**
- **ItemCatalog 资产**：`gate_key` 填 `gatekey`、`old_door_key` 填 `olddoorkey`（Defaults 只对新建目录生效；`Validate Item Catalog` 会警告）。不做 = 旧钥匙永远识别不到。
- **在 Finale 场景里摆旧门钥匙**：名字含 `OldDoorKey`（可用 `Assets/Shicheng/Prefabs/Key.prefab` 做 Variant，`KeyItem keyId=basement` 不能改），放在 Zijian 的 `OldDoorKeySpot` 位置；等 Zijian 回传给出台子的场景路径。
- `maze_entrance`、`maze_return_gate`：`configured=0` → 摆好并 Confirm（巡航会跳过并警告）。

**必做（P1）**
- 先 Confirm `task_board` 点，再跑 **Add Task Board**；跑 **Register Day 3 Scripts**（否则没有 d3_social、没有 Hm?）。
- 核对 **`estate` StoryZone**（Shicheng_NPC.unity:2244、:2278）覆盖整个庄园、不含迷宫内部。
- 核对这些点在 NavMesh 上可达：`basement_entrance`、`ending_b_kuri_wait`（两点之间要连通）、`guard_maze_exit`、`barn`、`knife_rack`、`Chase1_Checkpoint`、`maze_entrance`、`maze_return_gate`、`farm_field`、`sheep_fence`、`farm_junction`。
- 重新导出 `FarmSide → Tools → Story → Export Signal Catalog`（`SignalCatalog.md` 我已离线重导过一次）。旧门旁放手电（Finale 侧）；"Add Day 3 Props" 生成 `D3_Knife`。
- 新增文件 `SignalAliases.cs`、`F2bSignalNameTests.cs` 我手写了 .meta（guid 自拟）；`Handoff_Return_Template.md` 没有 .meta，Unity 打开时会自动生成。三者一并提交；若 Unity 报 guid 冲突就删掉 .meta 让它重新生成。

**可选（P2）**：把 `Chase1_Checkpoint`（正门）加进 `patrolPoints`；手删旧 `tea_dangerous` 条目和 `D3_DangerousTea` prefab。

**已摆且 `configured=1`（无需再动，仅需上面的可达性核对）**：WakeSpawn、Chase1_Checkpoint、ending_return_spawn、ending_b_kuri_wait、guard_maze_exit、barn、knife_rack、basement_entrance、bed_side、bedroom_door、living_room、fireplace、kitchen_stove、kitchen_counter、dining_table、study_room、farmhouse_door、house_back、farm_field、farm_junction、sheep_fence、sheep_pen、stargazing_kuri、stargazing_player、stargaze_return、cemetery、grave_memory、task_board、task_board_kuri。

## 5. 对接验收清单（队友回传后，我逐步做）

**1. 核对回传的信号名。** 打开 `Return_*.md` 第 1 节，逐行对：`SignalCatalog.md`（重导后）· `SignalAliases.Renames` · `.story` 里的 `wait_signal` / `seen.*`。名字逐字相同才算过；不同时先判断"加一行别名"还是"请队友改"，**别改队友代码**。核对"待你回答"的 Q 逐条回答，把答案落到别名表 / .story。

**2. 跑 Validate。** `FarmSide → Tools → Validation → Story → Validate Story Points` · `Validate Story Zones` · `Validate Item Catalog` · `Validate All Scripts` · `Integration Check`，Console 零错误；Story Points / Zones 重点看 §4 的点是否 Confirm。

**3. 把面板模拟的事件换成真实（逐个信号）。** 每个信号：先在面板上看它现在对应哪个按钮，换成真实动作后看三样——Console `[Event] <名字>`、面板「日志 Log」来源是 `scene` 而不是 `panel`、「正在等待」里该条消失且她接着说下一句。

| 信号 | 面板上现在对应的按钮 | 换成真实后怎么验证 |
|---|---|---|
| Day 1：`task_done:get_dressed`、`task_done:sweep_dust`、`task_done:clean_window`、`task_done:water_houseplant`、`kettle_filled`、`stove_on`、`kettle_boiled`、`task_done:make_tea` | 面板·等 的 ★（或 Satisfy all / F11） | 真实做一遍：每步完成后 Console 出现对应 `[Event]`，来源 `scene`，等待条目消失 |
| Day 1 农田：`sowed:plot_<n>:<crop>`、`tilled:` / `fertilized:` / `watered:plot_<n>` | 面板·等 的 ★ | 在田里真播种 / 翻地 / 施肥 / 浇水，看 `plot_<n>` 形式对、成功才发 |
| Day 2：`chopped:*`、`task_done:cook_soup`、`washed:plate_1/2`、`served:dish`、`task_done:light_fire`、`radio_on`、`candle_lit:<id>` | 面板·等 的 ★ | 真实做饭 / 洗盘 / 点壁炉 / 开收音机；`served:dish` 与 `radio_on` 要等队友回答 Q 后才有 |
| Day 2 夜：`clue:mirror_card`、`clue:red_book`、`task_done:safe_opened`、`clue:safe_note` | 面板·等 的 ★ | 按调查顺序真实走一遍，五步各出一次 `[Event]`，保险箱后纸条可读 |
| `task_done:harvest`、`day_tick:<n>` 联动 | 面板·等 ★（收获）；日更新无需模拟 | 睡一晚后 Console 出 `day_tick:2`，Zijian 的作物成熟（`FarmCare.Day` 同步 = 2）；再真实收获 |
| `player_in_bed:<n>`（P0） | 「推进」区 `player_in_bed` 按钮 | 见第 4 步的床验证；Console 每次点枕头都出 `[Event] player_in_bed:<n>` |
| `gate_open:front` | 面板·主线 | 用真钥匙开正门：Console 出 `[Event] gate_open:front`，警报 → 追逐战 1 开始 |
| `task_done:restore_power`、`task_done:get_gate_key`、`item_pickup:old_door_key` | 面板·主线 对应按钮 | 真实装保险丝 / 拿正门钥匙 / 拿台子上的旧钥匙，主线推进到下一节拍 |
| 门感应器、地窖活板门 | 无（纯场景） | 她走近门自动开合、活板门方向对且放手不抖；追逐中她能下地窖 |

**4. 床 / 睡眠。** Day 3：面板「跳到 17:59」→ 点床（或面板 `player_in_bed`）→ 只播心声、不睡；再等到 18:00 之后点床 → 进入睡眠、黑屏、跨天、Console 出 `day_tick:<n>`；「跳到 04:59」同理在窗内能睡、05:00 后只播心声；开着 `Sleep Blocked` 时窗内也只播心声。Day 1 晚：`task_done:sleep_day1`（若 Yunfan 的床仍发）和 `player_in_bed:1` 同时到也只睡一次。

**5. Test Runner。** Window → General → Test Runner → EditMode 全跑。离线基线：改前 521 过 / 8 败（8 败 = 离线无法跑的 JsonUtility / Application 原生调用，在 Unity 里应通过）；本批 551 过 / 8 败；`FlowLintTests`、`F2bSignalNameTests` 必须全过。

**6. 从 Main 菜单进各阶段的快速验证路径。** Main 菜单进 **Story**（正式相位）→ 打开 Story Signal Panel →「推进 Advance」区 **Jump To Task**：选 `d1_dress`（Day 1 起点）/ `d1_field`（农田）/ `d1_tea`（泡茶）/ `d2_wake`（Day 2）/ `d2_investigate`（夜间调查）/ `d3_*`（Day 3 主线）→ Jump；Day 3 的睡眠、日更新、委托需要真实相位（`day >= 3`，Sandbox 的 `mode.free` 不能代替）。Sandbox 只适合单点测试（信号、委托、门感应器）。

**7. 整局走通。** Main → Story，从 Day 1 起床一路真实玩到 Day 3：Day 1 室内 + 农田 → 睡 → Day 2 收获 / 做饭 / 夜间调查 → 睡 → Day 3 警报 → 追逐战 1 → 旧钥匙（台子上）→ 地窖 → 终局。全程面板日志里不应再出现来源 `panel` 的信号；卡住时看「正在等待」。

## 6. 连接验证（G：逐个真实信号，P0 → P2）

先 **FarmSide → Open All Scenes** → **FarmSide → Tools → Validate → Integration Check**（只读，Console 一张表，FAIL 清零）。Play 时开 **FarmSide → Debug → Story Signal Panel** 的 **Signal Log（最近 30 条）**：来源列 `Yunfan` / `Zijian` = 队友真实代码发的，`Shicheng` = 我方，`Panel` = 调试按钮。下表"日志"列就是应看到的行。

| 优 | 信号 | 游戏里怎么触发 | Signal Log 应看到 | 我方应有的反应 |
|---|---|---|---|---|
| P0 | `player_in_bed:<n>` | 抓卧室枕头 PillowSleep | `Yunfan player_in_bed:1`（连抓连发；Day 1 夜里同时有 `task_done:sleep_day1`） | 1 s 去抖；Day 1–2 22:00 后 / Day 3+ 18:00–05:00 闭眼入睡**一次**；窗外或锁床只播心声，且"在床上"状态复位 |
| P0 | `day_tick:<n>` | 睡一晚 / Day 3+ 自然过 08:00 / 危险茶死亡 | `Shicheng day_tick:2` | Zijian 作物过夜、动物刷新；Yunfan 家务复位（灰、汤碗、盆栽、工作服） |
| P0 | `task_done:get_dressed` · `sweep_dust` · `clean_window` | 衣柜工作服 / 扫三堆灰 / 擦窗 | `Yunfan task_done:…` | Day 1 换衣 / 清扫节拍推进；提前做完则直接通过不再提醒 |
| P0 | `tilled:plot_n` → `sowed:plot_n:carrot/tomato` → `fertilized:plot_n` → `watered:plot_n` | Day 1 田间：锄头、种子袋、肥料、水壶 | `Zijian tilled:plot_1` …（地块 plot_1–6） | 她按 翻地 → 播种 → 施肥 → 浇水 口头引导；提前做过的步骤直接通过 |
| P0 | `kettle_filled` · `stove_on` · `kettle_boiled` · `task_done:make_tea` | 接水、开灶、等水开、倒茶 | `Yunfan kettle_filled` … | Day 1 泡茶推进；递杯给她 → `Shicheng gift:tea_cup`，她喝完把杯子放回桌上（空杯） |
| P0 | `task_done:harvest` | Day 2 拔成熟作物（每株一次） | `Zijian task_done:harvest`（可连发） | 收获节拍通过；约 90 s 无收获 → 她说 "…need another night…"，改用厨房食材 |
| P0 | `chopped:carrot/tomato` · `task_done:cook_soup` · `washed:plate_1/2` · `served:dish` | 切菜、煮汤搅拌、洗两盘、汤碗放到餐垫 | `Yunfan chopped:carrot` … `served:dish` | Day 2 午饭逐步推进 |
| P0 | `candle_lit:candle_n` · `task_done:light_fire` · `radio_on` | 点蜡烛、点壁炉、开收音机 | `Yunfan radio_on`（+ `anomaly:radio_sos`） | 约 4 s 后 "Oh, not this one…" → `Shicheng radio:switch` 换台；只响应一次 |
| P0 | `clue:mirror_card` → `clue:red_book` → `item_pickup:study_key` → `task_done:safe_opened` → `clue:safe_note` | Day 2 深夜：手镜读卡片、红书、八音盒钥匙、书房保险箱、放大镜读地图 | `Yunfan clue:…`；钥匙为 `Shicheng item_pickup:study_key` | 每步推进；读完心声三条；之前抓枕头只出心声 "I can't sleep…" |
| P0 | `task_done:restore_power` · `task_done:get_gate_key`（+ `item_pickup:gate_key`） | 地窖装保险丝拉闸、拿 GateKey_Front | `Yunfan task_done:restore_power` | 心声 "…What's behind that door?"；两条同到只处理一次 |
| P0 | `gate_open:front` | 真钥匙开 Front Key Gate | `Zijian gate_open:front` | 警报 → 追逐战 1 |
| P0 | `item_pickup:old_door_key` | 迷宫台子上拿旧钥匙（运行时已放到 OldDoorKeySpot） | `Shicheng item_pickup:old_door_key` | 主线推进到地下室 / Finale |
| P1 | 委托完成：`watered:*` `tilled:*` `fed:sheep` `milked:cow` `sheared:sheep` `task_done:harvest` `task_done:sweep_dust` `task_done:water_houseplant` `served:dish` `gift:tea_cup` | Day 3+ 按板上的委托去做 | 对应 `Zijian` / `Yunfan` 行；连发只第一次有效 | 板上该行打勾一次、她回应一句；`fed:cow` 不算喂羊；"做菜"一天只发布一次 |
| P1 | 活板门 / 门 | 追逐巡航到 basement_entrance、哭诉演出 | 无信号 | 门感应器自动开；活板门她走近时向上翻开、离开后合上（玩家开的不关） |
| P2 | `light_on:bedroom` · `item_found:hand_mirror` · `item_placed:hand_mirror@fireplace` · `door_tamper:study_door` | 开卧室灯、扫出手镜、放壁炉台、没钥匙压书房门把手 | `Yunfan …`（灯 / 门可重复） | 少量回响台词；门把手 → 怀疑上升 |

## 7. 两人信号状态（面板模拟 → 真实）与 Q 答案要点

- **全部真实**，文件:行见 `TeammateSignals.cs` / `SignalCatalog.md` §4。Zijian：`FarmCareSite.cs:312/334/322/342/252`（翻地 / 播种 / 浇水 / 施肥 / 收获）、`FarmGateLock.cs:34`、`FarmFeedingWalk.cs:39`（`fed:sheep|cow`）、`FarmAnimalCare.cs:35`（`milked:cow` / `sheared:sheep`）、`FarmCare.cs:116–125` 订阅 `day_tick`。Yunfan：`Bed.cs:43`（`player_in_bed:<n>`）/ `:46`（`sleep_day1`）、`Kettle.cs:47/64`、`StoveBurner.cs:33`、`Ingredient.cs:31`、`Cleanable.cs:80/82`、`PlaceSpot.cs:39`、`Radio.cs:45/66`、`Flammable.cs:34`、`SecretPanel.cs:48–49`、`LightSwitch.cs:23`、`KeyLock.cs:63`、`TaskTracker.cs:60`（订阅 `day_tick`）/ `:93–94`（`task_done:*` 与 `clue:mirror_card` / `clue:safe_note`）/ `:96`（清单汇总）。
- **已不再发**：`task_done:kitchen_light`、`player_out_of_bed`（我方不等待；校验器会报）。**语义变化**：`indoor_day1` = 清单 + 换衣 + 扫灰 + 擦窗；`indoor_day2` = 蜡烛 + 壁炉 + 收音机；`kitchen_day1` = 泡茶 + 煮汤 + 洗盘 + 上桌——我方一律等单项信号，不等汇总。`task_done:tune_radio` 改为开机时发。
- **Yunfan Q**：Q1 镜子读卡 = `clue:mirror_card`，红书 = `clue:red_book`，"三件事"= 保险箱地图，放大镜读到发 `clue:safe_note`；Q2 `radio_on` 每次开机；Q3 `plate_1` = 桌上、`plate_2` = 台面，汤碗放餐垫发 `served:dish`；Q4 `candle_1` / `candle_2`；Q5 无 `player_out_of_bed`；Q6 工作服日更新后再出现；Q7 `TeaCup.SetFull(bool)`；Q8 书房门上锁也能开、暗门不行；Q9 地窖地面 y = -2.8，从 `door_in` 可达；Q10 卧室两盏灯任一都发 `light_on:bedroom`；Q11 `ResetTask` 他自己调；G3 断电也能拿正门钥匙。
- **Zijian Q**：Q1 地块 ID 固定 plot_1–6；Q2 每株收获一次；Q3 喂食到位 6 s 才算、每只一条，挤奶 / 剪毛每只每天一次；Q4 正门首次开后一直开、重试不再报警；Q5 真钥匙 = `GateKey_Front`，任意加载顺序都搬到地窖；Q6 Day 从 1 开始；Q7 `day_tick` 幂等；Q8 死亡后 08:30 发新日号即正常过夜。

## 8. 需队友处理

目前**没有必须项**（发现的问题都在我方解决了：重名点位运行时用我方点、活板门用它自己的合页马达翻开、茶杯用 SendMessage 调 `SetFull`）。以下两条是**条件项**，在 Unity 里验证后才决定：

1. **Yunfan · 暗门**：若 Integration Check 的"路线不穿暗门"为 FAIL（她的室内路线贴着 / 穿过 `Study/SecretDoor`），请在暗门处把 NavMesh 挖掉（Not Walkable 或 Carve）。证据：回传 §2"暗门没挂感应器，她不能开"，而 House_NavMesh 未说明暗门处是否可走。
2. **Yunfan · 活板门**：若 Play 里活板门被马达翻开时抖动 / 翻不到位，请给 `NPCDoorSensor` 加"固定开启方向"（活板门现路径 `Cellar/CellarHatch`，R2 已挂感应器、方向未实测，见 `_Archive/Handoff_R2/Return_R2_Yunfan.md` §2a）。挂了感应器后 `TeammateBridge` 的运行时开门（第 3 部分）自动不介入，不用再删。
