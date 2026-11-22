# FarmSide · Shicheng 待办清单

> 相关文档：[StoryMasterOutline.md](../StoryMasterOutline.md)、[StoryPoints.md](../StoryPoints.md)、[KuriStateSystem.md](../Design/KuriStateSystem.md)、[Finale.md](../Systems/Finale.md) 的 M7 节。
> D3-00 更新：当前批次顺序、模型与范围以 [ImplementationPlan](D3_ImplementationPlan.md) 为准，从 [Handoff](../D3/Handoff.md) 续做。旧 P0/P1/R1/R2 勾选项保留为遗留核验清单；是否已实机验收见各报告。未核实项不删除。

## 当前优先级

1. 负责人验收 D3-00 后进入 D3-01，先做共享时间、状态、睡眠；02–08 完成 Story 主线。
2. D3-09–11 做 Reaction 与五条委托，D3-12 做动态日常，D3-13 用真实信号最终回归。
3. Day 1–2 手环、睡眠、中转和观星按负责人报告只验收。以下 S1、R2 细项供定位现场差异；Q1 的找羊、台词统一改和美术等独立遗留仍保留。

### S1 验收（你要做的，来自 Progress_R1.md 最终报告）
- [ ] 核对负责人当前场景中的 `sheep_fence`、`farm_junction`。旧 Setup 会清理废弃点，先比对已保存场景与手摆点。
- [ ] 摆放两个点位（`sheep_fence`：羊圈栅栏外路边，蓝轴面向栅栏里的小羊；`farm_junction`：耕地区与动物区之间的岔路口），选中后 **Confirm Selected Story Points** → **Validate Story Points** → 保存 Shicheng_NPC
- [ ] **Test Runner → EditMode → Run All**：`R1PacingTests`（32）通过；基线 8 个离线失败不算
- [ ] Quest / Play 实测：三段自由时间的站位、`seek` 找人、经过岔路口不停、观星星空旋转、书房字幕与硬闯
- [ ] #012（Day 2 做饭她没去厨房）在**正常流程**里复测一次（S1 已删掉"必须手持两样"的检查，很可能已解决）
- [ ] 检查现有 `X Bot@Jogging.fbx` 的导入、Root Motion 与控制器引用，随 D3-03 校准。

## R2：第二轮试玩（2026-11-21 晚）
> 原文见 [Playtest_R2.md](Playtest_R2.md)。限制：只改 `Assets/Shicheng/`；不重置现有点位；复用现有寻路 / DSL / GameClock / VR UI；不大幅重构已正常的 Day 1–2 剧情。

### R2-P1 历史需求与验收细目

第 1–4 项按负责人报告核验结果，其余按已有脚本或遗留清单逐项核实。
- [ ] **手表并入身份手环**：以现有身份手环（`WristTag`）的外观和佩戴方向为准（横过手腕、正面朝上读）；删除独立的 `PlayerWristWatch` 及其多余文字；**时间用 GameClock 读（不另建计时器）**，名字调小、重排版（上时间、下名字）；任何时候只显示一套腕部 UI；终局的摘下 / 重置动画保留。Quest 上验收字号
- [ ] **Day 1–2 睡眠超时**：先审计现状（`bedtime_drowsy` 已有：60 s 心声 + 视野变暗 → 再 60 s 闭眼转场）——Day 1 晚安后、Day 2 D2-08 结束后都要生效；**Day 2 深夜调查（`bed_locked` 期间）豁免**，调查中不会被强制入睡；不能黑屏突兀（沿用闭眼转场）；时间可调（参数放在一处）
- [ ] **观星返回中转点**：新增 `stargaze_return`（初始 (0,0,0)，你手动摆；验证在 NavMesh 上）；D1-08 返回路线 `stargazing_kuri → stargaze_return → farmhouse_door`（用 `lead … via`）；同步 StoryPoints.md；**提醒你摆放**
- [ ] **观星时钟**：流动速度改 **2 游戏分钟 / 现实秒**（星星转得更快）；从第一句台词开始流动；**以台词说完为准**（不再卡 23:00 截止）；上限用作息最晚入睡 01:00 兜底（超过就停住）；台词过长则在测试里提示。⚠ 2 倍速下 2 小时只有 60 秒，所以台词要控制在约 90 秒内，不然进入 00:00 之后
- [ ] **Day 1 任务列表剧情**（只写剧情，不做 prefab）：D1-03 扫完房间后，她稍微提一下任务列表——"我把每天要做的事列了一张，放在这儿，你有空的话帮帮忙"，走到 `task_board`（占位：只走过去、说话，不生成板子），然后继续去田里。**这就是玩家自由时间的可选任务清单**，和 Day 3 的任务板是同一个 prefab；Day 2 早上可以再补一句"今天又添了几件"。具体清单、奖励等 Day 3 设计完成后再补
- [ ] **`seek` 通用化 → "找到玩家并交谈"**：S1 的 `seek player` 已有；补全：停在**对话距离**（读状态系统的对话距离 d，而不是固定 2.5 m）→ 面向玩家 → 说话 → 回到原来的任务 / 日程；找不到路（15 s）要有兜底台词，不传送玩家、不瞬移她；应用：**Day 2 及以后的早安**（不再走到固定的 `bed_side`）、**日常晚安**（`react_good_night`）、**自由时间结束**；Day 1 早安保持"从卧室门走进来"的演出
- [ ] **书房硬闯兜底**（S1 遗留）：玩家一直不跟她出来时，`lead living_room` 会一直等；加 20 s 超时：她说一句 "Well… I'll go back to my book." 自己回书房，自由时间继续

### R2-P2 观星体验（负责人报告完成，以下仅作现场验收指标）
- [ ] 躺下的视角：她说 "Lie down with me?" 后，玩家视点平滑降到躺姿高度（约 0.3–0.4 m；2 s 渐变），并固定在 `stargazing_player`；**不旋转玩家头部**（VR 里强制转头会晕）
- [ ] 锁定移动：这段期间关掉走路 / 传送 / 转向，**头部转动不受影响**（可以左右看），结束后恢复
- [ ] 字幕：这段时间的字幕出现在玩家**仰头方向**（世界固定，俯仰角做成参数，默认约 50°；真正的正上方 90° 在 VR 里太累，你试了再调；不跟头）；结束后恢复默认位置
- [ ] 结束：以她把话说完为准 → 心声 "…I'm getting sleepy." → 解锁，回农舍（经 `stargaze_return`）→ 晚安 → 睡觉（不是原地睡着）
- [ ] ⚠ 要改的是 Main 里的玩家 rig 运行时状态（不改文件）；先查 rig 上有哪些 locomotion provider，需要时只用运行时禁用

### R2-Q1 增强（P2 之后）
- [ ] **Day 2 动态找小羊**：栗子照顾小羊时找到指定小羊的实时位置 → 走到它前方合适位置（NavMesh 采样）→ 面向小羊 → 再开始喂养 / 介绍；小羊移动时更新目标（超过阈值才重算）；先只做站位和找目标的基础能力，正式喂养信号等 Zijian
- [ ] **自由时间可选任务（数据表 + 奖励）**：等 Day 3 详细设计后做；与任务板 prefab、委托系统一起
- [ ] **#005 点击栗子互动**：点击入口 + `hint`（见 R1）

### R2 协作 / 未来（低优先级）
- [ ] **手环时间同步（原写"与 Yunfan"）**：手环是我方代码，直接读 Main 的 GameClock，**不需要 Yunfan 动**；只需验证 `Sky Objects` 与手环在剧情跳时、自由时间流动时一致
- [ ] **Zijian：农田 NavMesh**：请他检查农田及附近的烘焙，用 `NavMesh Modifier` 调整农田区域的导航参与方式（避免 NPC 穿过不该走的农田）；具体范围看实际 Bake；由场景所有者调整，我们不改他的资源。→ 加进给队友的清单
- [ ] **NPC 换装系统**（不急）：流程 = 剧情或日程要求 → 她走到书房 → 玩家看不到时切模型 → 保持身份 / 表情 / 动画 / 状态 → 走出书房；之后在 Day 2 节拍表里写清每个阶段的服装；**角色系统设计时预留**，现在不做

## R1 遗留（S1 已完成其余，见 Progress_R1.md）
- [ ] **M1 移动批次**（保留原移动反馈）：#009 到点停稳；#003 开门（停留 → 开门 → 等 1–2 s → 进入 → 身体完全通过再关）；#011 跟随 3 m + 滞回；#010 Jog / Run（D3 追逐三档 Jogging、极限 Running，巡航 Walking）
- [ ] **#005 点击栗子**（Q1）
- [ ] **#014 午夜交谈**：增加男主简短回应、压缩长度；文字最后统一改
- [ ] S1 台词小瑕疵：`L_d2_cook_wash` "While it cooks…" 现在在菜做好之后说（台词统一改时处理）
- [ ] 真正的黑屏转场：S1 的 `clock jump … 3` 只是天空平滑过渡，没有黑屏；需要时接 SleepController 的眼睛转场
- [ ] 通用非阻塞 `act`（S1 没做，自由时间块自带头顶标签）：P4
- [ ] #013 收音机：AudioSource 由 Yunfan 挂，我们不管

## 对接队友（Day 1–2 走通后发送）
- [ ] 发送 [Handoff_Teammates.md](Handoff_Teammates.md) + [SignalCatalog.md](../SignalCatalog.md) 给 Yunfan / Zijian（信号、物品 prefab、需订阅的信号）
- [ ] ItemCatalog 的匹配规则按 Handoff 第 2 节的关键词统一（TeaCup、Kettle、HandMirror、StudyKey、Fuse、GateKey、Carrot、Tomato、OldDoorKey），确认包含 `kettle` 条目；队友交付 prefab 后执行 Validate Item Catalog
- [ ] 🆕 第一轮试玩后追加的信号：**已写进 Handoff_Teammates.md 第 6 节「第一轮试玩后追加」，由你自己发给队友**：`day_start:2`（Yunfan 决定重置哪些环境物品，#008）、`task_done:harvest`（Zijian）、`task_done:cook_soup`、`served:dish`（Yunfan）、两盏灯都发 `light_on:bedroom`（Yunfan）
- [ ] 🆕 给 Zijian 的一句话：请检查农田及附近的 NavMesh 烘焙，用 `NavMesh Modifier` 调整农田区域，避免 NPC 穿过不该走的农田（R2）
- [ ] （低优先级）Export Signal Catalog 自动附上 ItemCatalog 的物品表，以后只发一个文件

## P0：Day 1 能跑起来的前提
- [ ] 用 **FarmSide → Debug → Story Signal Panel**（VR 里长按左手菜单键 / F12）走通 Day 1（步骤见 Progress_P0.md 第 10 节最终报告），同时审阅 [Day1_BeatSheet.md](../Design/Day1_BeatSheet.md) 和 `day1.story` 的英文台词
- [ ] 核对 WakeSpawn、已保存点与待补点（见本页末尾）；核验 **Add Run To Locomotion Animator**、**Add Poses To Locomotion Animator**，检查 Run / Sit / Lie / Stab / Crying 状态和过渡
- [ ] Day 1–2 走通后，把 [SignalCatalog.md](../SignalCatalog.md)（**Export Signal Catalog** 重新导出）发给 Yunfan 和 Zijian
- [ ] 转达 Yunfan：给门挂 `NPCDoorSensor`（三步说明见本页末尾「门感应」）；床发 `player_in_bed` / `player_out_of_bed`；茶杯要是 XRGrabInteractable，名字含 cup / mug / teacup（或在 ItemCatalog 里加规则）
- [ ] Day 1 待补的信号（总脉络未定义）：扫墓时"看向某块墓"、"对没耕过的地施肥"（看星星的"抬头 45° / 3 秒"已由 PlayerGazeProbe 实现，在 Quest 上实测阈值）
- [ ] DSL：非阻塞的 `act`（边做边等）
- [ ] 🆕 **Quest 确认（P0 收尾）**：坐 / 躺的位置和朝向（躺反了把 NpcActor 的 `lieYawOffset` 改成 180，坐偏了调 `sitOffset`）；接茶的接收区大小（`receiveRadius` 0.4 m、`receiveReach` 0.3 m）；手环（R2-P1 并入手表后的位置 / 字号）；睡前视野变暗的强度（SleepController 的 `drowsyStrength`）；VR 调试面板的位置和按钮能否按到
- [ ] 玩家心声字幕（`think`，P0 已实现）：在 Quest 上确认位置 / 大小 / 颜色；决定 Finale 的 EntryGate 是否改用 PlayerVoiceSubtitle
- [ ] 动作占位：她"看一眼手表"`anim glance_watch`、歪头 `anim head_tilt`、伸手接物的手臂动作（现在只有朝向 + 表情）、喝茶
- [ ] 动画清单（StoryMasterOutline 第 12 节）：你找到后，我来核对

## P1：Day 2 和状态系统（留存验收清单）
- [ ] 状态系统迁移（按 KuriStateSystem v1.1）：NpcState、NpcStatsConfig、rewards.csv、reactions.story、调试面板、StorySave、测试
- [ ] 作息：按游戏小时计算体力，最晚 01:00 睡、最晚 08:00 起，22:00–05:00 不做饭
- [ ] 日常表：按时段和权重随机挑选活动、邀请玩家（StoryMasterOutline 第 8 节）。当前 DailyPlanner 已按权重选取，activities.csv 已提供英文标签；到达后随机时长及三路联络见 D3-12
- [ ] Day 2 节拍表和 `day2.story`（壁炉长谈要长、要打磨）
- [ ] 🆕 Day 2 深夜读保险箱纸条前锁床：`day2.story` 里 `set bed_locked true`（读到纸条后 `false`）；提前睡觉的节拍写 `var sleep.allowed false` + `set sleep.allowed true`（SleepController 已支持）
- [ ] 🆕 **离场 / 回场**；D2 回场时的视野分支（走廊 +5 / 书房 +25）
- [ ] 收音机自动换台：剧情发出 `radio:switch`，Yunfan 的收音机订阅
- [ ] 验收已有 SunshineRegistry、IdentityBindings、WristTag 与 CopyRegistry 的真实更名和墓园表现
- [ ] **接墓园（P1，紧跟 SunshineRegistry 之后）**：Zijian 已实现 `IGraveyard`（15 × 12 m 墓园，Sora + 前三任固定墓，每局 20 个按种子生成的墓位，之后写到纪念碑上，保留最近 12 个）。SunshineRegistry 在新的一局开始、或收到 `Graveyard.Registered` 时：`Reset(本局种子)` → `SetFixedNames("Sora", 前三任)` → 按顺序补发已死去的名字；每次 `RecordDeath` 调用 `AddGrave`。验收：通过身份系统触发一次死亡，墓园新增墓碑（Zijian 的直接接口测试已在 FarmSide > Zijian > Validate cemetery 通过）
- [ ] 墓园点位对齐：把 `cemetery`、`grave_memory` 摆到 Zijian 的 `CemeterySora` 前 2 × 2 m 的扫墓区；确认 D1-07 扫墓时她面向 Sora 的主墓
- [ ] 名字池：≥ 40 个名字，多国、简短，排除 Sora


## Day 3 自由模式与追逐（原 P2/P3 对照）

- [ ] D3-01/02：时间、普通睡眠、目击加 Control、长期心理、三种死亡且只记一次、世界进度与掉落。
- [ ] D3-03/04：四档实际步速、门前停顿、Estate 边界、最后目击、出口守候与随机巡航；核对 `NPCDoorSensor.ChaseMode` 退出清理及 Stab、Cry。
- [ ] D3-05/06/07：危险茶 30 秒、取刀、共用追逐升级、正门复活、旧门解锁后挽留和既有 Finale 接管。死亡与转场表现需 Quest 验收。
- [ ] D3-09/10：点击、Hm?、找人/查看、尾随/圆场；自由模式普通闪现暂缓。
- [ ] D3-11/12：优先复用 Yunfan Checklist、口头委托/最多五条、发布后有效信号、08:00 清已完；生活需求与动态日常。
- [ ] D3-08 调试信号逻辑闭环；D3-13 真实场景信号与最终回归。

## 终局既有遗留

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
- [ ] 确认 Yunfan Checklist 能否复用、勾/绿/划线及可读性；D3-11 完成无需点击板面。

## 本轮新增、需要你摆放的点位
以下为历史需求的用途清单。先对照 [D3 点位现状](../D3/IntegrationContracts.md)，逐点验已有布置，只补缺项。
- `bedroom_door`、`living_room`、`fireplace`、`sheep_pen`、`farm_field`；🆕 `sheep_fence`、`farm_junction`（S1，`farmhouse_door` 不再用于领路）、`stargaze_return`（R2-P1，观星返回中转点）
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
