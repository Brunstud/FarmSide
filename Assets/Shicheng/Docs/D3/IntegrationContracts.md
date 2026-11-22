# D3 接口与资产清单

2026-11-21 静态快照。下表的「场景」只指保存的引用/运行时绑定路径，尚未在 Play 或 Quest 观测。后续填写场景、发出次数、日志来源与验收批次。D1–2 的逐条 DSL 读写、通配与节拍见[导出清单](../SignalCatalog.md)，该表是消费需求，不能作为队友已接通的证明。

以下路径相对 `Assets/`。S = `Shicheng/Story/`，F = `Shicheng/Finale/Runtime/`，M = `Shicheng/Menu/Runtime/`，Y = `Yunfan/Scripts/`，Z = `Zijian/Scripts/`。表内省略脚本扩展名 .cs。所有 GameEvents 信号均为区分大小写的单个字符串，冒号后的文本编码在 ID 中，无独立对象载荷。没有定名的事件以中文描述，等待所有者确认。

## 传输和判读

- `_Shared/Scripts/GameEvents.Raise(string)` → `S/Runtime/StoryBus.Signal` → `NpcDirector.OnSignal` → State、非 Story 阶段的 RewardBook、Director.PostSignal → runner。消费方必须区分剧情阶段；`mode.free` 也可出现在和平模式。
- `S/Core/SignalMemory` 的 `seen.*` 是历史，`held.*` 是当下，`wait_signal` 只认等待开始后的匹配。重复委托需要发布实例、当次有效行为和结算标记；奖励表订阅同一信号时检查重复入账。
- Debug 栏「发」表示在 Play 的 **FarmSide → Debug → Story Signal Panel → Send any signal** 可注入字符串，仅测试订阅者。F1 查看状态、等待及最近信号，开发 VR 面板可推进等待。发一个物理事件的同名字符串不会插钥匙、解锁、移动角色或完成终局。调试日志 `S/Runtime/StorySignalLog` 区分 Panel / Scene / System。正式构建检查 `UNITY_EDITOR || DEVELOPMENT_BUILD` 边界。

## 时间、感知和身份

| Signal / 参数 | 发送 → 接收；代码位置 | 代码 / 场景 | Debug | 外部 / 批次 |
|---|---|---|---|---|
| `GameClock.OnHourPassed(int hour)`（C# 回调） | Main 的 `_Shared/Scripts/GameClock.Advance` → `S/Runtime/NpcDirector.OnHourPassed`；`GameClockDevice` 供 StoryClock 使用；SkyController、WristTag 读同一时刻 | 已绑 Main；只有 0–23 时，瞬跳可略过中间小时 | 调时观测，不等价于逐小时事件 | 我方 01、11 |
| 每个日期经过 08:00（接口待建；逻辑日/越过区间/上次刷新日） | 时钟与睡眠适配 → 委托板 | 无每日一次契约；`S/Core/SleepRules.NextDay` 仅在睡眠路径加一 | 01 测自然、瞬跳、读档与重入，11 消费 | 我方 01/11 |
| `player_in_bed` / `player_out_of_bed`（无参）；D3 点击意图 | 床 → `S/Runtime/SleepController`（in）、`S/Core/SignalMemory`（进出）；Y/Bedroom/Bed.selectEntered | 接收已有。Bedroom.prefab 实发 `task_done:sleep_day1`，有 choresDone、18–05 和一次性 slept 限制。不能用为可重复的全天点击 | 发 in/out；非法时段也须交给 Story 判定 | Yunfan 提供原始意图和离床语义，01/13 |
| `bedtime:start` / `bedtime:cancel`、`vision:drowsy`、`sleep:request` | day1/day2、reactions.story、`S/Core/Bedtime` / Director → SleepController | 已有 D1–2 定时、锁床/hold 豁免；forced 请求绕过普通锁 | 发；D3 不能借 forced 入口普通睡 | 我方 01 回归 |
| `bed_refused` / `bed_too_early`、`sleep:start` / `player_awake` | SleepController → SignalMemory、reactions.story；`M/VrEyeTransition` 遮挡期间跳时、挪玩家 | 运行绑定；旧窗口 22–06，普通早安/死亡早安脚本已有，茶事务未接 | 发可查反应；实际转场用 Request 路径 | 我方 01/02/05 |
| `enter:<zoneId>` / `exit:<zoneId>`；`player.in.<id>` | `S/Runtime/StoryZone` + NpcDirector → `S/Core/StoryZones.ZoneTracker`、状态/黑板与 DSL | 三个区域有场景盒；头显三维包含、合并同 ID、进出防抖；字符串不带边界坐标 | 发可测订阅；盒内外和边界坐标须走真实采样 | 我方 04，负责人摆 Estate |
| Estate 内外、入界位置（定位快照待建） | 头显首次越界/稳定确认 → 共用追逐；已有 ZoneTracker 可沿用 | 尚无 Estate，迟滞确认位置可能深入边界；不能连续供给追逐坐标 | 04 构造进出样本，Quest 实走 | 负责人/我方 04 |
| `player:look_up`、`kuri:hm`、`story:caught` | `S/Runtime/PlayerGazeProbe` → day1；`S/Core/NpcState.Tick` Detection 越阈值 → StoryBus、react_caught | 抬头/察觉链有代码；`story:caught` 表示发现可疑行为，绝非追逐死亡；Hm? 完整表现待做 | 发 / F1 观察；目击走实际视锥+遮挡 | 我方 01/09 |
| `item_pickup:<id>` / `item_drop:<id>` | `S/Runtime/NpcDirector` 采样 XR 非 socket 已选物 + ItemCatalog → SignalMemory/状态 | 通用生产/消费已有；按 id 当前有无去重，丢放事件不负责物理释放；两把门钥匙匹配缺失 | 发 / 面板 Set Held；正式须查实例 | Yunfan/Zijian 对齐 ID，02/06/13 |
| `SunshineRegistry.RecordDeath(DeathCause)`、`OnDeathRecorded(record)` / `OnIdentityChanged(run)`（C#） | 三种死因 → `S/Identity/SunshineRegistry`、`S/Runtime/IdentityBindings`、GraveyardSync、NpcDirector、PlayerIdentity/WristTag | 类型 Tea/Chase1/Finale 已有；Finale 实调，另两种只查到调试入口。墓园 `Z/FarmGraveyard` 已在 Outdoor。入口本身无死亡事务去重 | 现有死亡模拟会记身份，不能同时再注入真实死亡 | 我方 01/02/05/06/07 |
| 日常恢复、世界持久与手持释放（契约待接） | 死亡时实际选择列表/实例/死亡位置 → XRI 释放；日常恢复 → 灯、门扇、服装；供电/开锁/谜题/农作/委托/主线保持 | StorySave v2 存黑板、状态、身份、时刻等，排除 held；无通用场景快照。Z/FarmCare.BeginDay 推作物，本地日另计；FarmKeyRespawn 有掉出高度防护 | 模型/替身测恢复；实物与门锁须场景 | Yunfan/Zijian 提供可安全调用范围，02/13 |

## 危险茶、正式主线与 Finale

| Signal / 参数 | 发送 → 接收；代码位置 | 代码 / 场景 | Debug | 外部 / 批次 |
|---|---|---|---|---|
| Control 达 100、自然醒、危险杯点击（事件名待定；本次杯/递茶实例） | 状态/睡眠、危险杯 XR → 危险茶 Story | `NpcStateModel.TierOf` 有 DangerTea；`Y/Kitchen/TeaCup` 仅装热水后 Report。挂起、邀请、30 s、专属点击均待做 | F1 调 Control；05 增挂起/点击测试入口 | 道具可用性与 Yunfan 对齐，05/13 |
| `gift:tea_cup` / `gift:<id>` | `S/Runtime/NpcActor.Body.TakeFromPlayer` → DSL / RewardBook | 玩家递物给 NPC 的方向，D1 receive 已有；非玩家点击 NPC 持有的危险杯 | 发，仅测接收者 | 我方 05 回归 |
| `item_pickup:fuse`；`task_done:restore_power` | XR 识别 Study/Fuse；`Y/Study/KeyLock.TryOpen` 切灯/假墙、向 TaskTracker.Report → GameEvents | Indoor → House → Study/Cellar；FuseSlot 的 requiredTool=fuse，插入后扳动才恢复供电，openEvent 空。D3 主线订阅待接；草案 `fuse_installed` 未证实 | 发供电只验证逻辑 | Yunfan 对齐永久供电和已安装状态，06/13 |
| `task_done:get_gate_key` / `item_pickup:gate_key` | `Y/Study/GateKeySpot` 对 Outdoor.RequiredKey 或 stand-in 的首次抓取 → TaskTracker；后一信号由 XR 识别 | 实有任务 ID；gate_key 匹配规则为空。GateKeySpot 尝试搬运正门真实钥匙到地下室置藏处，替身不能假作能开锁的钥匙 | 发，需实测断电时可否提前取到钥匙 | Yunfan/Zijian 核实例与供电顺序，06/13 |
| 正门首次有效开锁/警报（旧提案 `gate_open:front`） | `Z/GateKeySocket` → `Z/FarmGateLock.TryUseKey` → 待接正式 Story | Outdoor 的 Front Key Gate 已绑，匹配指定 Rigidbody；未发故事警报，出门会置 HasExited 并关扇。需区分持久解锁与临时门扇 | 可发商定 ID，06 实现订阅后验证升级 | Zijian，06/13 |
| Chase1 升级/抓获/退出（内部入口待建；原因、当前追逐状态） | 警报/共用追逐/开旧锁 → Story/死亡处理 | 无正式实现；复用 NpcActor/NPCMotor，而非 Finale 的机器人导演 | 03–08 建立可观测阶段/抓获模拟 | 我方 03–08 |
| `item_pickup:old_door_key`；`KeyItem.keyId=basement` | 迷宫实际 XR 钥匙 → ItemCatalog / `F/KeyLock.Accepts` | 前者是剧情物品 ID，catalog 空规则；后者为 FinaleConfig.gateKeyId 和 Key.prefab 已绑定的锁 ID。迷宫正式实例未证实 | 发只改内存；物理插槽另验 | Zijian 放迷宫物品，我方对齐组件，06/07/13 |
| `finale:gate_unlocked` | `F/KeyLock.Seat` → `F/EntryGate.Unlock` → 待接停抓/入口演出 | 已有码、EntryGate.prefab 和 Finale 场景实例；演出订阅缺 | 发测停抓，物理路测正确/错误钥匙 | 我方 07 |
| `finale:gate_open` | 玩家推开已解锁门，EntryGate 开门动画完成 → 现有系统 | 物理门扇打开，与钥匙入锁、进入房间各自独立 | 发不会开门 | 我方 07 |
| `story:finale_enter` | `F/FinaleController` 检测门开 + 头显进 entryTrigger + DarknessThreshold.AllowsEntry → Enter 后广播 | 原终局已绑，正常需要持亮灯越过门槛；普通发信号不会启动原控制器 | 发测外层收尾；终局实测要过门 | 我方 07/08/13 |
| `finale:give_up` / `finale:caught` / `finale:restart` / `finale:liquidation_done` | `F/FinaleController`、CopyRegistry 处理终局死亡/重试并广播 | 终局运行/清算已有；身份记录已在 CopyRegistry，广播监听方不得再记 | 用终局捕获/放弃入口；发仅测通知 | 我方 02/07/08 |
| `story:finale_escaped` / `story:finale_returned`；`story:ending_a_complete` / `story:ending_b_complete` | Finale 冷门/暖门 → `M/MenuSceneFlow.Endings` → Credits → `M/MenuSceneFlow.FreeRoam.CompleteEnding` / EndingProgress | 两条路径已有，正式穿门才写永久记录，Preview/DebugDoor 区分；D3 禁触发需挂运行模式 | 可预览演出，验收永久记录走正式穿门 | 我方 07/08/13 |

## Reaction、委托与活动

| Signal / 参数 | 发送 → 接收；代码位置 | 代码 / 场景 | Debug | 外部 / 批次 |
|---|---|---|---|---|
| `npc:click` | NPC XR 点击 → `S/Core/FreeTime.FreeTimeStep` / 情境对白 | 自由时间已监听，缺真实点击发送方/自由模式对白分派 | 发；09 验证选择和禁用 | 我方 09 |
| 找人/查看到期、尾随暴露（内部契约待建；真实秒、当前活动/目击） | 计时、感知 → Reaction、SeekRun、对白 | `S/Core/FreeTime` 有接近/呼喊/停等；无这两个定时器和尾随执行器 | 10 控时模拟，真实目击另验 | 我方 10 |
| `task_done:sweep_dust`；旧 DSL 请求 `task_done:indoor_sweep` | `Y/Interaction/Cleanable` / LivingRoom.prefab → `Y/Core/TaskTracker` → 本次打扫委托 | 室内实有清扫；TaskTracker 只对尚未完成条目发一次。真实可重复事件、别名和计量待接 | 发本次事件并重放旧事件，测仅记一次 | Yunfan，11/13 |
| `task_done:make_tea`、`task_done:cook_soup`、`task_done:wash_dishes` 等室内候选 | Kitchen.prefab / TeaCup、SoupPot 或清洁交互 → TaskTracker | 有一次性清单；与 DSL 的 `tea_poured` / `cooked:dish` / `served:dish` 不可直接互换。先确认可重复后入池 | 发，逻辑验收 | Yunfan，11/13 |
| `tilled:plot_*` / `watered:plot_*` / `task_done:harvest`（DSL 口径） | `Z/FarmCareSite` / FarmCare → DSL、RewardBook、委托 | 农田实际操作和生长存在；未找到同名 GameEvents 发送。按成功操作及地块/数量对齐 | 例 `watered:plot_1`；通配符不是 payload | Zijian，11/13 |
| 喂羊、挤奶成功（`fed:*` 为奖励匹配模式；挤奶事件名待定） | `Z/FarmAnimalCare`（挤奶/剪毛）、FarmFeedingRing/Walk（召集到喂食点）→ 委托 | Outdoor 有动物交互；召集、剪毛不能等同成功喂羊，未查到可计数剧情发送 | 发协定示例；真动作另验 | Zijian 确认对象、成功点和数量，11/13 |
| 委托发布、进度、结算（待建；委托实例、任务类型、目标/数量、接单时刻） | Reaction/有效动作 → 委托状态、板面、对白/奖励 | `S/Core/Rewards.RewardBook` 已处理信号表，缺委托账本与按日清理。无板时可口述 | 11 模拟同类再发/跨日/五条完成 | 我方 11，队友提供动作 |
| 活动开始/结束/中断（内部任务） | `S/Core/DailyRoutine.DailyPlanner` → Director/TaskRunner → NpcActor/ActivityLabel | activities.csv 窗口/权重/固定时长存在；三路联络、到达时随机时长与饥饿抢占待做 | F1 看层、活动、需求；12 验可复现选取 | 我方 12 |

## StoryPoints 和 StoryZone

`Shicheng/Scripts/Editor/StoryPointsSetup.Points` 声明 29 项。下表为 `Shicheng/Scenes/Shicheng_NPC.unity` 的 pointId/configured；确认标记不证明路径完整。分组与蓝轴规范见 [StoryPoints](../StoryPoints.md)。

| 场景证据 | 正式 ID |
|---|---|
| 已序列化，configured=1（19） | WakeSpawn、Chase1_Checkpoint、ending_return_spawn、bed_side、bedroom_door、living_room、fireplace、farmhouse_door、sheep_pen、farm_field、kitchen_stove、dining_table、house_back、stargazing_kuri、cemetery、study_room、task_board_kuri、basement_entrance、ending_b_kuri_wait |
| 已序列化，configured=0（7） | kitchen_counter、knife_rack、maze_entrance、maze_return_gate、grave_memory、stargazing_player、task_board |
| 工具已声明，当前保存场景未见 pointId（3） | sheep_fence、farm_junction、stargaze_return。与负责人现场版本对照，不覆盖手摆修改。 |
| 已退役、场景仍有残留 | front_gate（configured=1）、front_gate_alarm、tea_table、mirror_search、stargazing。旧 Setup 会删除这些残留；D3 增点需幂等保留既有对象和坐标。 |

| 巡航/剧情用途 | 复用或待确认落点 |
|---|---|
| 正门、迷宫出口、牛棚 | Front Key Gate 是交互对象；maze_entrance 可评估作正门可走落点；maze_return_gate 与 Outdoor 的 Maze Exit 核对。守候位置负责人单独确认逃跑净空；牛棚缺正式点。 |
| 观星、墓园、农田、羊圈 | stargazing_kuri、cemetery、farm_field、sheep_pen；验证路径、非连续重复。 |
| 玩家卧室、客厅、灶台、书房、地下室 | bed_side / bedroom_door、living_room、kitchen_stove、study_room、basement_entrance。卧室和地下室候选须确认确实落在房内且可达。 |
| 茶、复活、入口演出 | kitchen_stove、knife_rack、WakeSpawn / bed_side、Chase1_Checkpoint（玩家）、厨房取刀点（NPC）；地下室闪现起点与步行终点分开核，优先检查 basement_entrance / ending_b_kuri_wait；后者属 EndingAnchors，不能直接假定为可导航 NPCPoint。Finale 原检查点为自身 entrancePoint。 |

| StoryZone ID | 默认 / 保存状态 | 消费 |
|---|---|---|
| study / basement | 禁区，severity 10 / 20，均 configured=1 | 察觉、D2 房间与主线 |
| bedroom | 普通，0，configured=1 | 床与 D2 回场 |
| Estate（设计用途，最终 ID 待对齐） | 缺盒、缺跨界位置接口。负责人按庄园范围摆，别把迷宫内部纳入庄园巡航池 | D3-04 只暴露归属和重入快照 |

## 道具、Prefab 与 Animator

| 资产/组件 | 已见内容 | 接口缺口 / 验收 |
|---|---|---|
| Yunfan_Indoor → House.prefab → Bedroom、LivingRoom、Kitchen、Study、Cellar.prefab | Study 子物体 Checklist，Bedroom/DayList 与若干 TaskTracker，TMP 已有绿色/划线及高对比呈现；未见独立 Checklist.prefab | 11 优先复用外观。固定任务数组、一次性 done、显示文字 done 与五条动态列表、勾选标记/跨日回收分别验。 |
| Study/Fuse、Cellar/FuseSlot、GateKeySpot、Bedroom 的床、Kitchen/TeaCup 与 Knife | 真实模型/交互在房间 Prefab 中；室内 KeyLock 会隐藏已插入原物、显示槽内模型，插入/供电须分别持久化。 | 01/02/05/06/13 与外部核可携实例、已安装物与地面掉落，禁止用普通过夜还原整屋。 |
| `S/Resources/FarmSideItemCatalog.asset`、`S/Runtime/NpcActor.Body` | 茶杯、刀、保险丝等有匹配，目录中 prefab 引用为空；gate_key/old_door_key 无匹配。Hold 可生成/查找实物，Attach 会禁交互，Release 会销毁生成物或恢复原物组件。 | 05 手中危险杯必须仍有专属可点击入口，递杯表演待配；玩家关键物原地释放需走真实 XR 选择，不能用 NPC 呈现副本。 |
| `Shicheng/Prefabs/{EntryGate,Key,Flashlight,Chaser,EndingBSet}.prefab` | 门锁接受 XRGrabInteractable + KeyItem 且 keyId 与 config 一致。Finale 场景引用门实例及调试拾取物资源；Sandbox 按需放钥匙/灯 | 06/07 正式迷宫钥匙与旧门旁灯须实际放置；Sandbox 引用不能证明正式路线有实物。 |
| `Shicheng/Animations/NPC_Locomotion.controller`、`Shicheng/Prefabs/NPC.prefab` | 状态 Idle、StartWalk、Walk、StopWalk/StopWalkMirror、TurnLeft/Right、Run、Sit、Lie、Stab、Crying。参数 IsMoving/IsRunning（bool），WalkSpeed/Speed/RunSpeed（float），Turn（int），Sit/Lie/Stab/Cry/Stand（trigger）。Walk、Run 的 Motion 指向 Female Walk、Running FBX。 | `S/Core/Gait` 和 NPCMotor 只有 Walk/Run。Jogging.fbx 在目录中，未见配套 .meta 或独立状态。Looking Around 有资源、无同名控制器状态。递杯动作/刀具挂点与悲伤语音待验。D3-03/05/07。 |
| `Shicheng/Scripts/NPC/{NPCMotor,NPCRootMotionRelay,NPCGaze}`、`_Shared/Scripts/NPCDoorSensor` | NavMesh 导向、Root Motion 位移、转身/注视、ChaseMode 门前等候已有；NPCGaze 用于表现，NPC 看人用 NpcDirector.CanSeePlayer。队友正式场景/Prefab 未查到 NPCDoorSensor 脚本引用 | 03/04/13 核门扇所有权、遮挡、楼梯与出口路径。Animator 速率不能替代 m/s。 |

## 交付责任

- **Yunfan** 提供可重复的原始床点击；确认灯/服装/门扇的普通恢复与门锁持久分离；确认保险丝、供电、真实钥匙、清单外观和重复清扫/厨房动作。D3-01/02/05/06/11 定协议，13 在 Indoor 验收。
- **Zijian** 提供首次正门成功事件、旧钥匙正式点与开锁后的通路语义；确认农田/挤奶/喂羊的有效动作单位、作物日期接口和 Outdoor NavMesh。D3-04/06/11 对齐，13 在 Outdoor 验收。
- **负责人 / Shicheng** 摆 Estate 边界、守候空间和缺少的定位点，确认两段地下室演出走位、门旁手电、持杯/持刀外观、XR 速度与瞬移体验。负责适配、来源日志、模拟驱动与正式数据隔离。未获确认的字段保留待交付。
