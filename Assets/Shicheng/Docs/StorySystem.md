·

# FarmSide 剧情系统（Story System）

负责人：Shicheng（NPC）。代码全部在 `Assets/Shicheng/Story/`。
本文件每个阶段结束时更新。最后更新：P2。

---

## 1. 架构

```
Assets/Shicheng/Story/
├─ Core/        asmdef FarmSide.Story.Core —— 纯逻辑，不引用任何 NPC 脚本，可做 EditMode 测试
│   ├─ Blackboard / StoryValue      剧情进度键值（bool/int/float/string）；P2：WriteInterceptor / SetSystem
│   ├─ Condition                    条件表达式
│   ├─ Csv / LineTable              台词表（RFC 4180 CSV）
│   ├─ StoryParser / StoryModel     DSL 解析 → StoryTask + Step 列表
│   ├─ Steps                        每条指令一个 Step 类（Enter / Tick / Exit / CanPauseNow）
│   ├─ TaskRunner                   单任务状态机（调用栈、暂停/恢复/中止/跳过；P2：RequestPause 优雅暂停）
│   ├─ StoryScheduler               P1 单层调度（StoryRunner 用）
│   ├─ Director  (P2)               三层导演：Arbiter（纯函数仲裁）+ Director（Story / Reaction / Routine 三个 TaskRunner）
│   ├─ NpcState  (P2)               8 状态 + 8 标志：NpcStatsSettings / NpcStateModel / NpcKeys
│   ├─ Routine   (P2)               schedule / routes / activities 表 + RoutinePlanner（日程 → 例行任务）
│   ├─ StoryValidator               静态校验
│   ├─ INpcActor                    运行器驱动 NPC 身体的接口（P2：Capture/Restore/ResetBody）
│   └─ StoryLog                     日志出口（测试可截获）
├─ Runtime/     （无 asmdef，属于 Assembly-CSharp）Unity 胶水层
│   ├─ NpcDirector (P2)    场景入口（取代 StoryRunner）：状态模型 + 视野 + 日程 + 三层导演
│   ├─ NpcStatsConfig (P2) ScriptableObject，装 NpcStatsSettings（所有数值）
│   ├─ NpcFaceDriver (P2)  心情默认表情 / 冷脸 / 面具裂缝闪烁
│   ├─ NpcActor            INpcActor 实现：包装 NPCMotor / NPCGaze / NpcLinePlayer / NPCFollowPlayer
│   ├─ StoryRunner         P1 场景入口（单层，仍可用）
│   ├─ StoryBus            GameEvents ⇄ 剧情信号桥（含最近 10 条信号）
│   ├─ ActivityLabel       头顶活动占位标签 "[浇水]"（哼歌时加 ♪）
│   ├─ StoryDebugOverlay   IMGUI 调试面板 + 调试按键（仅 Editor / Development Build）
│   ├─ DebugKeys           按键封装（新输入系统，旧输入 #if 兼容）
│   ├─ DesktopTestPlayer   测试场景里的桌面玩家（WASD + 右键转视角）
│   └─ FaceCameraBillboard 测试场景点位标签朝向相机
├─ Editor/      StoryImporter（.story → TextAsset）、StoryMenus（FarmSide/Story/...）
├─ Tests/EditMode/  asmdef FarmSide.Story.Tests（P1 39 + P2 27 = 66 个用例）
└─ Data/
    ├─ lines.csv                台词表
    ├─ reactions.story          反应规则（P2）
    ├─ schedule.csv / routes.csv / activities.csv   日程（P2）
    ├─ NpcStatsConfig.asset     状态数值（菜单 Create Story Test Scene 自动创建）
    └─ Scripts/*.story          test_p1 / test_p2
```

### 1.1 三层导演（P2）

```
            ┌──────────── NpcDirector.Update（每帧）────────────┐
场景 ──────►│ 玩家位置 / 视野射线 / GameClock / 当前活动          │
GameEvents ►│ NpcStateModel.OnSignal / Tick  → 镜像到 Blackboard  │──► emit env:flicker / story:caught …
            │ 效果：talkDistance、默认表情、哼歌                   │
            │ Director.Tick：                                    │
            │   1 候选：story（when/once/cooldown/on=）           │
            │          reaction（Arbiter.CanStartReaction）       │
            │          routine（RoutinePlanner.Choose）           │
            │   2 仲裁：Arbiter.Active → 切换层（优雅暂停/恢复）  │
            │   3 只 Tick 拥有身体的那一层                         │
            └────────────────────────────────────────────────────┘
```

**优先级**：Story > Reaction > Routine；带 `interrupt=story` 的反应高于 Story。

- Story：priority=story 的任务，when 满足即启动（一次一个）。运行时其他层暂停。
- Reaction：priority=reaction，由 when 条件或 `on=` 信号触发，有 cooldown。打断 Routine；不打断 Story（除非 interrupt=story）。
  interrupt=story 的反应还会直接中止（Abort）正在运行的普通反应。一次只运行一个反应。
- Routine：日程活动，永远在底层。由 RoutinePlanner 按「当前时刻」选择，被打断后**回到现在应做的活动**（不补过去的时段）；
  时段没变则 Resume（当前步骤重新 Enter，例如走向当前路线点）。

**打断流程**（TaskRunner.RequestPause）：

1. 当前步骤可以暂停（不在说话）→ 立刻 Pause（以“中断”方式 Exit：停走路、收活动标签）。
2. 正在说台词 → 让这句说完（最多 `pauseGrace` = 3 s），说完后在**步骤边界**暂停，不进入下一步；超时则 StopSpeaking 并暂停（恢复时这句重说）。
3. 被暂停层的身体设置（follow / face / look）存档；恢复时还原。新开始的层拿到中性身体（follow off、face/look none、无活动标签）。

**行为组件约定（沿用 NPCFollowPlayer）**：同一时间只启用一个行为。NpcActor 在 Start 时禁用 NPCFollowPlayer，
由剧情拥有 motor 目标 / 朝向目标 / 视线目标。`follow on` 时 NpcActor 清空这三者并启用 NPCFollowPlayer；
之后任何 goto / approach / face / look 都会先把 NPCFollowPlayer 关掉（它的 OnDisable 负责清空）。

---

## 2. DSL 语法（`.story`）

- 一行一条指令，缩进随意；`#` 开始注释（引号外、且在词首）。
- 字符串用双引号，支持 `\"`。数字用 `.` 作小数点。
- 文件由 StoryImporter 导入为 TextAsset，拖到 NpcDirector.scripts（或 P1 的 StoryRunner.scripts）。

### 顶层

| 写法                                            | 说明                                                |
| ----------------------------------------------- | --------------------------------------------------- |
| `var <key> <默认值>`                          | 声明黑板键及默认值（加载时若黑板没有该键就写入）。  |
| `task <id> [选项…] [when <条件>]` … `end` | 任务块。when 可以写在同一行（P2），也可以单独一行。 |

任务选项：

| 选项                                | 说明                                                                                                 |
| ----------------------------------- | ---------------------------------------------------------------------------------------------------- |
| `priority=story\|reaction\|routine` | 层，默认 story。routine 任务不会被自动启动（日程来自 schedule.csv），只能被 call。                   |
| `once`                            | 本次运行只执行一次。                                                                                 |
| `cooldown=秒`                     | 结束后多久才能再次启动（反应必须有，否则校验警告）。                                                 |
| `interrupt=story`                 | （P2）反应可以打断剧情任务，并替换正在运行的普通反应。                                               |
| `on=<信号模式>`                   | （P2）需要收到匹配信号才可触发（10 s 内有效，启动即消耗），可再加 when 进一步限制。例：`on=gift:*` |

### 任务内

| 指令                                                         | 说明                                                                                                        |
| ------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------- |
| `when <条件>`                                              | 启动条件，必须写在第一个步骤之前，最多一个。                                                                |
| `goto <pointId>`                                           | 走到 NPCPoint，到达后转向该点的蓝色箭头（最多等 2.5 s 转身）。                                              |
| `face player\|none\|<pointId>`                               | 站立时身体朝向。`none` = 不再追踪目标（保持最后方向）。                                                   |
| `look player\|none\|<pointId>`                               | 头+眼注视。`none` 取消。                                                                                  |
| `approach player [距离]`                                   | 走到离玩家「路径距离」≤ 距离。**P2：省略距离 = 当前对话距离**（随 mask_crack 从 2.0 m 缩到 1.1 m）。 |
| `say <lineId> [nowait]`                                    | 播放台词（字幕+表情+语音），默认等说完。                                                                    |
| `wait <秒>`                                                | 等待。                                                                                                      |
| `wait_player <米> [timeout=秒] [else=lineId] [nudges=n]`   | 等玩家进入水平距离 ≤ 米。                                                                                  |
| `wait_signal <模式> [timeout=秒] [else=lineId] [nudges=n]` | 等信号，支持通配 `*` `?`。只计步骤开始之后到达的信号。                                                  |
| `anim <tag>`                                               | 动作标签，转发给 `NpcLinePlayer.onAction`；P2：Animator 有同名 Trigger / 状态时也会播放。                 |
| `act <活动> <秒>`                                          | 活动占位：头顶显示标签（来自 activities.csv），持续 N 秒。                                                  |
| `follow on\|off`                                            | 启用 / 关闭 NPCFollowPlayer。                                                                               |
| `set <key> <值>` / `add <key> <数>`                      | 写黑板。NPC 状态键见第 3 节（多数只读）。                                                                   |
| `emit <信号>` / `unlock <id>` / `hint "文本"`          | 发信号（unlock:/hint: 前缀）。                                                                              |
| `if <条件>` / `else` / `end`                           | 可嵌套。                                                                                                    |
| `call <taskId>`                                            | 执行另一个任务的步骤，结束后返回。                                                                          |
| `end`                                                      | 关闭最近的 if，否则关闭 task。                                                                              |

**timeout / else / nudges**：没有 timeout = 永远等；有 timeout 无 else = 超时继续；有 else：超时说提醒台词，说完重新计时，
已提醒 nudges 次（默认 2）后再超时就继续。提醒期间条件满足也立即结束。
**P2：急躁提醒**——longing > 70（NpcStatsConfig.impatientAbove）且台词表里有 `<else>_impatient` 时，改说这句。

**到不了的目标**：路径 Partial / Invalid、采样失败、或站着不动 4 s 都算不可达；连续不可达 15 s 后跳过该步骤并警告。

### 条件表达式

```
key   !key   not key   key == v   key != v   key >= n   key <= n   key > n   key < n
a and b   a or b   ( … )        字面量：true false 123 4.5 "字符串"
```

优先级 `!` > 比较 > and > or。未定义键：单独出现 = false，比较时取另一侧类型默认值。裸词一律是键名，字符串加引号。

### 黑板键命名

小写字母、数字、`_`、`.`，以字母或 `_` 开头。

---

## 3. NPC 状态（P2）

所有数值在 `Data/NpcStatsConfig.asset`（NpcStatsSettings），按**真实秒**计算，每帧镜像到黑板。

### 3.1 状态（float 0–100，键名同下）

| 键             | 规则（默认值）                                                                       | 影响                                                                                             |
| -------------- | ------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------ |
| `energy`     | 走路 −0.1/s；做活动时按 activities.csv 的 energy_rate（工作 −0.3、坐 +0.5、睡 +1） | <20 → 日程插入「去睡」，睡到 >90                                                                |
| `hunger`     | +0.03/s；开始 `eat`（hunger_effect=reset）时归零                                   | >70 → 日程插入「做饭→吃饭」                                                                    |
| `trust`      | 一起做家务 +5、送礼 +3~8、她工作时玩家在 3 m 内 +0.2/s、被抓 −10                    | 剧情门槛 30 / 60                                                                                 |
| `suspicion`  | 进禁区 +15、拿可疑物 +10、动门 +20、被抓 +30、一起做家务 −5、自然 −0.05/s          | ≥40 冷脸、不哼歌；≥70 emit `env:flicker`（每 20 s 重复）；≥100 emit `story:suspicion_max` |
| `longing`    | 看不见玩家 +0.15/s；看得见但 >6 m +0.05/s；3 m 内看得见或对话中 −0.5/s              | >70 反应 react_longing；急躁提醒                                                                 |
| `mood`       | 平滑趋向 50 + (trust − suspicion)/2（energy<30 或 hunger>70 再 −15），时间常数 5 s | >65 joy、<35 sad、否则 neutral；>65 且不冷 = 哼歌                                                |
| `detection`  | 看得见玩家且玩家在禁区：+40/s × (1 − 距离/8)；否则 −10/s                          | 到 100：emit `story:caught`、suspicion +30、trust −10（一次；降回 0 后才会再次结算）          |
| `mask_crack` | 只增不减；longing>80 或 suspicion>60 时 +0.02/s；剧情可 `add mask_crack N`         | 对话距离 = lerp(2.0, 1.1, mask_crack/100)；>50 偶发 0.3 s 表情闪烁（每 60–120 s，台词中不触发） |

### 3.2 标志（bool，每帧计算）

| 键                          | 含义                                                                                                                   |
| --------------------------- | ---------------------------------------------------------------------------------------------------------------------- |
| `player_idle`             | 玩家 20 s 内移动 < 0.5 m                                                                                               |
| `in_forbidden_zone`       | 玩家在 areaId 以 `forbidden_` 开头的 AreaTrigger 内（enter/exit 信号维护）                                           |
| `holding_suspicious_item` | 收到 `item_pickup:<id>` 且 id 在 suspiciousItems（knife / cellar_key / matches / lockpick），`item_drop:<id>` 清除 |
| `player_out_of_sight`     | 她的视野（身体前方 110°、15 m、眼睛到玩家头部射线无遮挡）看不到玩家；睡觉时永远看不到                                 |
| `noise_made`              | 收到 `noise` 后 2 s 内                                                                                               |
| `player_spotted`          | 夜间（22–6 点）或玩家在禁区内时，她直接看到玩家                                                                       |
| `door_tampered`           | 收到 `door_tamper:*` 后为真，直到剧情 `set door_tampered false`                                                    |
| `near_exit`               | 玩家在 areaId 以 `exit_` 开头的区域内                                                                                |

其他镜像键：`hour`（float，GameClock）、`is_night`、`humming`、`activity`（当前活动名）。

**写入规则**：脚本可以 `set` / `add` 8 个状态（mask_crack 只能变大）和 `set door_tampered false`；其他镜像键只读（写入被忽略并警告，校验也会警告）。

---

## 4. 日程（P2）

| 文件                    | 列                                                | 说明                                                                                                                |
| ----------------------- | ------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| `Data/schedule.csv`   | start_hour,end_hour,activity,point_or_route,loop  | 22,6 表示跨午夜。按文件顺序取第一个覆盖当前时刻的时段。                                                             |
| `Data/routes.csv`     | route_id,order,point_id,dwell_seconds             | `route:<id>`：按 order 依次 goto + act（停留秒数，最少 1 s）；loop=true 时循环，否则停在最后一点继续做            |
| `Data/activities.csv` | activity,label,anim_tag,energy_rate,hunger_effect | label = 头顶文字；anim_tag = Animator 同名 Trigger / 状态（没有就跳过）；hunger_effect = `reset` 或每秒额外饥饿值 |

插入需求（优先级从高到低）：低能量去睡（bed）> 饿了做饭 20 s（kitchen_stove）+ 吃饭 15 s（dining_chair）> 日程时段。点位和时长在 NpcStatsConfig。
跟随 GameClock.hour 切换；测试场景 GameClock 从 06:00 开始，1 游戏分钟/秒（1 游戏小时 = 1 真实分钟），F6 ×10，F8 跳到下一个时段。

---

## 5. 信号表（GameEvents 字符串）

| 信号                                                                            | 含义                             | 谁负责 Raise                         | 状态影响（P2）                                                           |
| ------------------------------------------------------------------------------- | -------------------------------- | ------------------------------------ | ------------------------------------------------------------------------ |
| `enter:<areaId>` / `exit:<areaId>`                                          | 玩家进入 / 离开区域              | 已有 `AreaTrigger`，场景作者放置   | `forbidden_*`：in_forbidden_zone、suspicion +15；`exit_*`：near_exit |
| `task_done:<taskId>`                                                          | 剧情 / 反应任务正常结束          | Director / StoryScheduler（自动）    |                                                                          |
| `story:<事件>`                                                                | 剧情节点                         | 剧情脚本 `emit`                    |                                                                          |
| `story:caught`                                                                | detection 到 100                 | NpcStateModel（自动）                | 触发 react_caught                                                        |
| `story:suspicion_max`                                                         | suspicion 到 100                 | NpcStateModel（自动）                |                                                                          |
| `env:flicker`                                                                 | 灯闪（suspicion ≥ 70，每 20 s） | NpcStateModel（自动）                | **场景实现灯光效果**                                               |
| `unlock:<id>`                                                                 | 解锁                             | 剧情脚本 `unlock`；门 / 交互方订阅 |                                                                          |
| `hint:<文本>`                                                                 | 提示文字                         | 剧情脚本 `hint`；UI 订阅           |                                                                          |
| `item_pickup:<itemId>` / `item_drop:<itemId>`                               | 拿起 / 放下物品                  | 交互 / 物品系统（队友）              | 可疑物：holding_suspicious_item、suspicion +10                           |
| `gift:<itemId>`                                                               | 把物品交给 NPC                   | 交互系统（队友）                     | trust +3~8；触发 react_gift                                              |
| `door_tamper:<doorId>`                                                        | 擅自开 / 撬门                    | 门交互（队友）                       | door_tampered、suspicion +20                                             |
| `noise`                                                                       | 制造噪音                         | 交互 / 物理（队友）                  | noise_made 2 s                                                           |
| `watered:<plotId>` / `fed:<animalId>` / `swept:<areaId>` / `chore:<id>` | 做完一件家务                     | 农田 / 动物 / 清扫（队友）           | 玩家在她 3 m 内：trust +5、suspicion −5（一起做家务）                   |

约定：前缀小写 + 冒号 + id；id 用小写下划线。新增信号请在此表登记。

---

## 6. 调试

### 菜单 `FarmSide/Story/`

- **Validate All Scripts**：解析 `Assets/Shicheng` 下所有 `.story` + `lines.csv` + schedule / routes / activities，检查
  未知台词 id、未知 NPCPoint（扫描当前打开场景；没有点位则跳过）、未定义 call、递归 call、重复任务 id、
  未定义黑板键（警告）、只读键写入（警告）、未知活动 / 路线、缺失语音（警告）。消息格式 `文件:行 说明`。
- **Create Story Test Scene**：生成 `Assets/Shicheng/Scenes/StoryTest.unity`（已存在会询问覆盖）并烘焙 NavMesh；
  P2 版：NpcDirector（reactions.story + test_p2.story + 日程表 + NpcStatsConfig），GameClock 06:00 起 1 分钟/秒。

### StoryTest 场景

- 点位：bed、bed_side、kitchen_stove、dining_chair（面向地窖，约 5 m）、field_a、field_b、coop、yard_a/b/c、door_cellar、forbidden_cellar。
- 区域：field_a、field_b、kitchen、coop、forbidden_cellar（红，6×4 m）、exit_gate（红，西边缘）。HideWall：地窖前的矮墙，躲在后面她看不见。
- 玩家：TestPlayer（WASD 走，Shift 加速，按住右键转视角）。

### 按键（StoryDebugOverlay，Play 中）

| 键            | 功能                                                                             |
| ------------- | -------------------------------------------------------------------------------- |
| F1            | 显示 / 隐藏面板                                                                  |
| F2            | 跳过当前步骤（拥有身体的那一层）                                                 |
| F3            | 重新开始当前任务（拥有身体的那一层）                                             |
| F4            | 下一个剧情任务                                                                   |
| 1–6          | Raise 测试信号（Inspector 可改）                                                 |
| F6            | GameClock 流速 ×10 开关                                                         |
| F7            | （P2）循环选择一个状态（面板里黄色 `>`）                                       |
| `[` / `]` | （P2）所选状态 −10 / +10（mask_crack 也可以减，仅调试）                         |
| F8            | （P2）时钟跳到下一个日程时段开始（JumpTo，1 s）                                  |
| Shift+1–8    | （P2）切换对应标志的强制值：无 → 强制 true → 强制 false → 无（序号同 3.2 表） |

面板（P2）：拥有身体的层 + 是否在等台词说完、三层各自任务 / 状态（Running / Paused / Idle）/ 步骤 / 等待原因、
当前活动 + 日程原因 + 时段剩余（真实分:秒）、8 状态进度条、8 标志（forced 标记）、脚本黑板键、最近 10 条信号、时钟。

NpcDirector 右键菜单：Start Task、Skip Step、Restart Task、Next Story Task、Jump To Next Slot、Dump Blackboard。

### 日志

每步一行：`[Story] test_p1#4 (test_p1.story:14) say L_p1_wake`；层切换 `[Story] director: Routine -> Story`；
状态事件 `[Story] state: story:caught`。关闭 verboseLog 只保留警告和错误。

---

## 7. 进度

| 阶段 | 状态             | 内容                                                                                                                      |
| ---- | ---------------- | ------------------------------------------------------------------------------------------------------------------------- |
| P1   | 已完成           | Core（黑板、条件、CSV、DSL、运行器、调度、校验）、Runtime 胶水、编辑器菜单、调试面板、39 个测试、test_p1                  |
| P2   | 已完成（待验收） | 三层导演 + 优雅打断、8 状态 / 8 标志、视野、日程 / 路线 / 活动表、反应规则 8 条、面具裂缝、调试扩展、27 个新测试、test_p2 |
| P3   | 未开始           | 存档（Blackboard.ToDictionary + once / cooldown / 状态）、提示 UI、解锁对接                                               |

### 已知限制

- 只有一个 NPC。暂停中的层收不到信号（wait_signal 会错过）；`on=` 触发在 10 s 内有效。
- 视野以身体朝向为准（头 / 眼的额外转动不算）。
- 活动动画只在 Animator 有同名 Trigger / 状态时播放；目前 NPC_Locomotion 没有，所以只有头顶标签。
- 被打断后恢复时，说到一半被切断的台词会重说；暂停期间 follow / face / look 会恢复，但「正在走向哪里」由重新进入的步骤重新发出。
- once / cooldown / 状态只在本次运行内有效（P3 存档）。
- 头顶标签字体用 KuriSubtitle 的中文占位字体（Windows 有；Quest 需在 ActivityLabel.font 指定字体资产）。
