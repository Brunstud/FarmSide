# FarmSide · Shicheng 待办清单

> 相关文档：[StoryMasterOutline.md](StoryMasterOutline.md)、[StoryPoints.md](StoryPoints.md)、[KuriStateSystem.md](KuriStateSystem.md)、[Finale.md](Finale.md) 的 M7 节。
> 规则：每完成一项就删掉它；没完成的继续保留。每次开始新任务前先看一遍。按轻重缓急排序。
> 最后更新：2026-11-21（S1 节奏改版完成：R1-B #004 #006 #012、#008 的信号部分、R1-C 全部、R1-D #007 已划掉，见 [Progress_R1.md](Progress_R1.md)；第一轮 VR 试玩新增 R1 一节；节奏优化方案见 [Pacing_Plan.md](Pacing_Plan.md)）

## R1：第一轮 VR 试玩（2026-11-21，14 项 + 手表 + 跑步）
> 原文见 [Playtest_R1.md](Playtest_R1.md)，节奏方案见 [Pacing_Plan.md](Pacing_Plan.md)。原则：功能优先，文本后期；不擅自给队友分配任务。
> 说明：反馈里的 "Quli" 按"栗子（Kuri）"处理。

### R1-A（最先做，影响所有剧情的移动系统，一个批次）
- [ ] **#009 到点停稳（StopAtPoint）**：到达前提前减速、提前转向、提前播 Stop；到点自然停住并面向指定方向，不再原地转圈。Waypoint 经过不停，Action Point 才停并执行行为；点位可配置是否停、最终朝向、停止参数
- [ ] **#003 开门流程**：到门口短停 → 开门动作 → 门开后等 1–2 秒 → 进入 → 身体完全通过（用 NPCDoorSensor 判定）后才关门，不提前关
- [ ] **#011 跟随距离**：1.5 m → 3 m，并加滞回（超过 3 m 才启动跟随，靠近到约 2 m 才停），避免临界反复启停
- [ ] **#010 跑步改成两档**：平时用 **Jogging（慢跑）**，只有追逐才用 **Running**。`SetGait` 增加 Jog 档（Walk / Jog / Run），`lead` 的默认追赶、回追、小跑一律 Jog，追逐战 Run。另查：速度和动画播放倍速是否匹配、转向、与 Idle / Stop 的过渡。→ **需要你找一个 Jogging 动画**（Mixamo 搜 "Jog Forward"，勾 **In Place 不勾**，沿用 root motion）
- [ ] **手表 → 手环**（PlayerWristWatch）：
  - bug：**表盘出现超大**。推测手柄或 XR Origin 的缩放不是 1（高度适配可能缩放了 rig），表盘直接继承了；改成运行时按 `lossyScale` 反向补偿，并在日志里打印手柄 lossyScale
  - 造型：一条**表带**绕在手腕上，**表盘在表带上**，**名字在表盘下方**（靠肘的一侧）；仍只有时针；仍是运行时生成、不用贴图
  - 验收：Quest 上抬手大小合适（表盘半径约 2 cm），名字随复制体名切换，不遮挡手柄模型

### R1-B（流程修复，A 之后）
- [x] ~~**#006 Day 1 路线**：行为点 `sheep_fence`、途经点 `farm_junction`（`lead … via`）、删除 `farmhouse_door` 途经点；文档和 day1.story 已同步~~ ✅ S1。**还剩：你在 Unity 里摆放 `sheep_fence`、`farm_junction`**（见本页末尾）
- [x] ~~**#004 开灯**：任一盏即完成（`light_on:bedroom`），开灯改为可选~~ ✅ S1。转达 Yunfan 两盏灯都发这个信号：已写进 Handoff_Teammates.md 第 6 节，由你发送
- [x] ~~**#012 Day 2 做饭她没去厨房**~~ ✅ S1：很可能是旧的 `lead kitchen_counter require="held.carrot and held.tomato"`（手上没有同时被识别的胡萝卜和番茄时，她一直停在原地说 "We'll need both!"），已删除 require。**Unity 里按正常流程复测一次**；还出现再查点位和 NavMesh
- [ ] **#005 点击栗子互动**：Day 1、Day 2、自由模式都能点；任务模式下按当前节拍给对应提醒（每个节拍配一句 `hint`，不同任务不同台词）；自由模式保留普通互动。需要新增点击入口和 `.story` 的 `hint` 语法
- [ ] **#008 Day 2 早晨物品重置**：**交给队友决定**（Yunfan 管室内）。~~我们在 Day 2 醒来时发出一个触发信号（`day_start:2`）~~ ✅ S1 已发出（D2-01 开头）。还剩：给 Yunfan 说一句话（Handoff_Teammates.md 第 6 节），由他订阅并决定重置哪些

### R1-C（节奏优化，设计见 [Pacing_Plan.md](Pacing_Plan.md)，B 之后）
- [x] ~~**自由时间块**（`free_time`、`seek`、`clock flow … until=`；Fixed/Flow 切换、接触 / 到点两个出口、平滑过渡、不误启动 Day 3、提前完成会被记住）~~ ✅ S1（StorySystem.md 第 19 节）
- [x] ~~Day 1：灯可选、扫地擦窗必须、浇植物可选、播种一种即可、**14:30→17:30 自由时间**~~ ✅ S1
- [x] ~~Day 2：**08:30→10:30**、**15:00→18:00**（书房）两段自由时间；收获只看 `task_done:harvest`；做饭只看 `cooked:dish` / `served:dish`；午餐 13:00→15:00~~ ✅ S1
- [x] ~~**书房心理字幕** + 硬闯~~ ✅ S1（reactions.story）
- [x] ~~**可选任务回响**~~ ✅ S1（「看过小羊」没有判定键，省略；见 Progress_R1.md）
- [x] ~~汇总信号写进 SignalCatalog / Handoff~~ ✅ S1（Handoff_Teammates.md 第 6 节）。**发给队友由你来**

### R1-D（氛围与音频）
- [x] ~~**#007 观星时间流逝**：21:00 → 23:00 Flow，星空随时钟旋转，到 23:00 cut~~ ✅ S1（Main 的 StarField 已按时钟旋转，不需要新脚本；流动从对话开始，见 Progress_R1.md）
- [ ] **#013 收音机新闻**：每次打开**从头播**，关掉就停；只有 D2-05 那次会触发她的对话和推进，其余时候只是普通收音机，不影响任务。**AudioSource 由 Yunfan 挂，他的收音机已有，我们不用管**；我们只负责 D2-05 那次的剧情推进。只需确认他的收音机"关掉就停"（`radio_off` 若他没有就不用，剧情不依赖）

### R1-E（台词，最后统一改）
- [ ] **#014 午夜交谈（D2-05 壁炉）**：增加男主的简短回应（不限一个词，自然简洁），让对话有来有回，整段偏长也一并压缩。文字不急着定稿，等功能做完后你来监督节奏

### R1 待你确认的问题
- [x] ~~**自由时间时长**~~ 已定（Pacing_Plan.md 第 9 节）；以后只改 `.story` 里 `free_time` 的 `from=` / `to=`
- [ ] 🆕 **#005 点击入口**做好后发 `npc:click`：自由时间里算「找到她」，D2-04 切菜时她提示冰箱（现在用调试面板发）
- [ ] 🆕 **Quest 实测 S1**：三段自由时间的两个出口、她在栅栏 / 羊圈 / 书房的站位、`seek` 找人、`farm_junction` 经过不停、观星星空旋转、书房心声和硬闯（步骤见 Progress_R1.md 最终报告）
- [ ] 找一个 **Jogging** 动画

## 对接队友（Day 1–2 走通后发送）
- [ ] 发送 [Handoff_Teammates.md](Handoff_Teammates.md) + [SignalCatalog.md](SignalCatalog.md) 给 Yunfan / Zijian（信号、物品 prefab、需订阅的信号）
- [ ] ItemCatalog 的匹配规则按 Handoff 第 2 节的关键词统一（TeaCup、Kettle、HandMirror、StudyKey、Fuse、GateKey、Carrot、Tomato、OldDoorKey），确认包含 `kettle` 条目；队友交付 prefab 后执行 Validate Item Catalog
- [ ] 🆕 第一轮试玩后追加的信号：**已写进 [Handoff_Teammates.md](Handoff_Teammates.md) 第 6 节**（`day_start:2`、`task_done:harvest`、`cooked:dish`、`served:dish`、两盏灯都发 `light_on:bedroom`，以及不再等待的旧信号）；由你确认后发给队友。`radio_off`（收音机关掉）剧情不依赖
- [ ] （低优先级）Export Signal Catalog 自动附上 ItemCatalog 的物品表，以后只发一个文件

## P0：Day 1 能跑起来的前提
- [ ] 用 **FarmSide → Debug → Story Signal Panel**（VR 里长按左手菜单键 / F12）走通 Day 1（步骤见 Progress_P0.md 第 10 节最终报告），同时审阅 [Day1_BeatSheet.md](Day1_BeatSheet.md) 和 `day1.story` 的英文台词
- [ ] 在 Unity 里执行 **Setup Story Points**（WakeSpawn 迁移）并摆放新点位（见本页末尾）；执行 **Add Run To Locomotion Animator**、**Add Poses To Locomotion Animator**，检查 Run / Sit / Lie / Stab / Crying 状态和过渡
- [ ] Day 1–2 走通后，把 [SignalCatalog.md](SignalCatalog.md)（**Export Signal Catalog** 重新导出）发给 Yunfan 和 Zijian
- [ ] 转达 Yunfan：给门挂 `NPCDoorSensor`（三步说明见本页末尾「门感应」）；床发 `player_in_bed` / `player_out_of_bed`；茶杯要是 XRGrabInteractable，名字含 cup / mug / teacup（或在 ItemCatalog 里加规则）
- [ ] Day 1 待补的信号（总脉络未定义）：扫墓时"看向某块墓"、"对没耕过的地施肥"（看星星的"抬头 45° / 3 秒"已由 PlayerGazeProbe 实现，在 Quest 上实测阈值）
- [ ] DSL：非阻塞的 `act`（边做边等）
- [ ] 🆕 **Quest 确认（P0 收尾）**：坐 / 躺的位置和朝向（躺反了把 NpcActor 的 `lieYawOffset` 改成 180，坐偏了调 `sitOffset`）；接茶的接收区大小（`receiveRadius` 0.4 m、`receiveReach` 0.3 m）；手表（R1-A 已改手环，位置 / 角度 / 字号以新版为准）；睡前视野变暗的强度（SleepController 的 `drowsyStrength`）；VR 调试面板的位置和按钮能否按到
- [ ] 玩家心声字幕（`think`，P0 已实现）：在 Quest 上确认位置 / 大小 / 颜色；决定 Finale 的 EntryGate 是否改用 PlayerVoiceSubtitle
- [ ] 动作占位：她"看一眼手表"`anim glance_watch`、歪头 `anim head_tilt`、伸手接物的手臂动作（现在只有朝向 + 表情）、喝茶
- [ ] 动画清单（StoryMasterOutline 第 12 节）：你找到后，我来核对

## P1：Day 2 和状态系统
- [ ] 状态系统迁移（按 KuriStateSystem v1.1）：NpcState、NpcStatsConfig、rewards.csv、reactions.story、调试面板、StorySave、测试
- [ ] 作息：按游戏小时计算体力，最晚 01:00 睡、最晚 08:00 起，22:00–05:00 不做饭
- [ ] 日常表：按时段和权重随机挑选活动、邀请玩家（StoryMasterOutline 第 8 节）。表和英文标签 P0 已更新，`weight` 列已解析但还没用；头顶标签现在显示成 "[Cooking…]"，要不要去掉方括号待定
- [ ] Day 2 节拍表和 `day2.story`（壁炉长谈要长、要打磨）
- [ ] 🆕 Day 2 深夜读保险箱纸条前锁床：`day2.story` 里 `set bed_locked true`（读到纸条后 `false`）；提前睡觉的节拍写 `var sleep.allowed false` + `set sleep.allowed true`（SleepController 已支持）
- [ ] 🆕 **离场 / 回场**；D2 回场时的视野分支（走廊 +5 / 书房 +25）
- [ ] 收音机自动换台：剧情发出 `radio:switch`，Yunfan 的收音机订阅
- [ ] `SunshineRegistry` 身份系统，接上 WristTag、NameTag、CopyRegistry；手表已留接口：设置 `PlayerIdentity.Provider`
- [ ] **接墓园（P1，紧跟 SunshineRegistry 之后）**：Zijian 已实现 `IGraveyard`（15 × 12 m 墓园，Sora + 前三任固定墓，每局 20 个按种子生成的墓位，之后写到纪念碑上，保留最近 12 个）。SunshineRegistry 在新的一局开始、或收到 `Graveyard.Registered` 时：`Reset(本局种子)` → `SetFixedNames("Sora", 前三任)` → 按顺序补发已死去的名字；每次 `RecordDeath` 调用 `AddGrave`。验收：通过身份系统触发一次死亡，墓园新增墓碑（Zijian 的直接接口测试已在 FarmSide > Zijian > Validate cemetery 通过）
- [ ] 墓园点位对齐：把 `cemetery`、`grave_memory` 摆到 Zijian 的 `CemeterySora` 前 2 × 2 m 的扫墓区；确认 D1-07 扫墓时她面向 Sora 的主墓
- [ ] 名字池：≥ 40 个名字，多国、简短，排除 Sora


## P2：Day 3 的自由模式
- [ ] 🆕 **任务板 prefab**：板子模型 + 任务列表 UI，摆在 `task_board` 锚点上（朝向取锚点蓝轴，中心高度约 1.4 m）。目前只有点位（`task_board`、`task_board_kuri`），还没有 prefab，后面再做；外观和交互（只显示还是可点）见"待讨论"
- [ ] 🆕 **任务板**（道具放在 `task_board`）和**委托系统**：最多 3 个任务；没有任务时布置任务是她的最高优先级；按完成速度分档加 trust；完成时加 affection
- [ ] 🆕 **找人和查看**：两个独立计时器（affection / P 值）→ `kuri:checkin` → control 决定方式，affection 决定台词
- [ ] 🆕 **"嗯？"警告**：detection 到 50 时
- [ ] 🆕 **尾随** `stalk`：只避开视野前方一段；找不到落点就远远看着；被发现后 1 秒切换表情
- [ ] 🆕 **闪现并凝视** `blink`：一直凝视到被看见，期间不去睡觉
- [ ] 🆕 **危险茶**：泡茶 → 30 秒 → "加糖"其实去拿刀 → 持刀追逐 → 强制喝下（死因 Tea）→ 第二天早上她已经站在床边
- [ ] 🆕 死亡演出（视野模糊变暗 / 红闪）

## P3：追逐战和终局
- [ ] 🆕 追逐时打开 `NPCDoorSensor.ChaseMode`（门等 0.8 s 再开，NPCMotor 已会在门前停顿），结束时关掉；`anim stab` / `anim cry` 已接好 Animator
- [ ] 🆕 追逐战 1：拿刀、**眼睛红光**、凶狠表情；速度 ×0.9 / 1.0 / 1.1；转弯减速；6 秒看丢后**搜寻 → 巡航**（巡航点图、压迫感曲线、必经要道加权、每 8–15 秒喊一次、听觉 noise，见总脉络 5.1）；抓住判定 ≤ 1 m 持续 0.4 秒；Stab 动画、红闪、刺刀音效；回 `Chase1_Checkpoint`
- [ ] 终局入口哭戏，按 anxiety 分三档（需要 Crying 动画）
- [ ] 终局机器人分层 A/B/C、上限、速度、外观
- [ ] 终局线索：S、L1–L4 写在机器人身上，K1–K6 写在名字墙上
- [ ] 结局 B：affection 锁定，按锁定值选择行为模板
- [ ] Sandbox / Farm Life 的状态默认值

## P4：表现和打磨
- [ ] 🆕 **BGM 切换**：剧情发出 `bgm:<id>`（看星星、壁炉、追逐、结局），Main 的 BGM_Player 订阅（剧情系统做完之后再加，工作量小）
- [ ] 🆕 自然的视线分配
- [ ] NPC 换装（4 套）
- [ ] **示范**（她亲自做一遍给你看），现在全部用口头说明，以后需要完善时再加
- [ ] 跪姿（扫墓）、喝茶动作、坐下和起身的过渡、Look Around

## 菜单 M7 遗留（详见 Menu.md「M7 视觉重做」）
- [ ] **Quest 真机复测**：木牌 Poke 可达性（站姿和坐姿，含 Farm Life 出现时两端的木箱）；身高自适应（坐姿净空、Settings 的 Height 回到 Home 后才生效、重新定位）；Settings 滑块拖动；远山与天空交接无灰带、远处草甸不发灰；山谷庄园能认出是房子、夜间窗灯；栗子夜间补光（`LightProbeUsage.CustomProvided`）在 Quest 上生效；草 shader 在 Single Pass Instanced 下双眼一致
- [ ] **性能实测**：Home 白天/夜晚、Settings、Revealed + Farm Life 的 draw calls、三角形、帧时间，填进 Menu.md 的实测表
- [ ] **正式音效**：替换程序生成的木牌敲击声和白天/夜晚环境声（MenuConfig 的 `buttonPressClip`、`ambienceDay`、`ambienceNight`）
- [ ] **真实模型（可选）**：摊台、木箱、茶杯、孤树、风车、庄园可用 MenuConfig 覆盖槽替换；换树后手动对齐秋千，换庄园后把 Window Glow 移到一扇窗上
- [ ] 角色圣经 13.1「菜单场景采用路边农产品小摊的方案，具体设计待讨论」改为指向 Menu.md 的 M7 章节
- [ ] 下个版本删除旧出生点 ID 的回退（`MenuFarmSpawn.Legacy*`、MenuSceneFlow 的 Farm Life 回退）

## 待补充的剧情内容（【待补充】）
- [ ] D1-07 / 墓地：墓园已完成（主墓 Sora + 3 块小墓），补全扫墓台词和"看向某块墓"的注视信号
- [ ] D2-02 / 养殖区：喂羊任务做好以后补上流程
- [ ] D2-07：书房里线索的具体摆放（童谣书、作息线索）

## 待埋设的线索
- [ ] 童谣：书房里的一本书
- [ ] 栗子作息规律的线索（可以有多条），暗示 01:00–08:00 的潜行窗口
- [ ] "时间很重要"的线索
- [ ] 农田里关于她喜好的线索：胡萝卜、番茄、蜂蜜或甜食；总脉络里已经在 D1-05 和 D1-06 用台词埋了

## 待讨论
- [ ] UV 光能否冻住机器人
- [ ] 结局 B 的 affection 锁定值分几档，对应哪些行为模板
- [ ] 任务板的外观和交互（只是显示，还是可以点）

## 本轮新增、需要你摆放的点位
等代码同步完成后，你需要摆放：
- `bedroom_door`、`living_room`、`fireplace`、`sheep_pen`、`farm_field`；🆕 `sheep_fence`、`farm_junction`（R1，`farmhouse_door` 不再用于领路）
- `kitchen_stove`、`kitchen_counter`、`dining_table`、`house_back`、`stargazing_kuri`、`cemetery`
- `study_room`、`knife_rack`、`task_board_kuri`、`grave_memory`、`stargazing_player`、`task_board`
- `basement_entrance`、`maze_entrance`、`maze_return_gate`（追逐巡航点）
- `Chase1_Checkpoint`

另外需要确认：`WakeSpawn`（由 Day1_PlayerSpawn 迁移过来）、`bed_side`、`ending_return_spawn`。

## 门感应：请 Yunfan 给门挂 NPCDoorSensor（三步）

> ⚠️ 门不要挂 NavMeshObstacle 的 Carve，否则门洞会被挖掉，她过不去。门扇用 NavMeshModifier（Remove Object）排除在烘焙之外。

脚本在 `Assets/_Shared/Scripts/NPCDoorSensor.cs`，不需要写代码。需要挂的门：**栗子会走过的所有门**——卧室门（`bedroom_door` 早安进来）、正门（领路去田里、看星星、晚上回来）、书房门（她晚上回书房）、厨房 / 客厅之间如果有门也要挂；地下室门等追逐战再说。
1. **选门**：选中门的根物体（门框或整扇门），Add Component → `NPCDoorSensor`；把会转动的门扇拖到 **Door Leaf**（门扇的轴心必须在合页上；不在的话先给门扇套一个空父物体放在合页处）。
2. **配置**：`Hinge Axis` 通常保持 (0,1,0)；`Open Angle` 90–100；`Range` 1.2（不用改）；门扇上**不要**有挖洞的 NavMeshObstacle（门洞里要有 NavMesh，否则她走不过去）。如果门是 XR 可抓的（XRGrabInteractable / 门把手交互），保留就行：玩家抓着门时脚本不会动它。
3. **测试**：Play，让栗子走到门前 1.2 m 内（调试面板 Jump To Task 选 `d1_walk`），门应朝远离她的方向打开，她走远 1 s 后关上；玩家自己开的门不会被关。Scene 视图选中门能看到绿色的感应范围。
