# FarmSide 剧情系统（Story System）

> 2026-11-21 · D3-00 工程基线。下文带 P0/P1/R1 的章节记录该版代码与历史验证。当前设计见 [Day3_Design](../Design/Day3_Design.md)，信号发送端与真实场景证据见 [D3 接口清单](../D3/IntegrationContracts.md)。

负责人：Shicheng（NPC）。代码全部在 `Assets/Shicheng/Story/`。
本文件每个阶段结束时更新。最后更新：R1 节奏改版（2026-11-21，`free_time`、`seek`、`lead … via`、`clock flow … until=`、时钟规则、书房心声，见第 19 节）；之前：P1-b（2026-11-21，Day 2 剧情 day2.story、offstage / onstage、on_see=、wait_gaze、lead missing=、sleep.hold，见第 18 节）；之前：P0 + B1 补丁（DSL 扩展、跑步、领路、Day 1 草稿、warp、抬头检测、自由模式，见第 16 节）。

---

## 1. 架构

```
Assets/Shicheng/Story/
├─ Core/        asmdef FarmSide.Story.Core —— 纯逻辑，不引用任何 NPC 脚本 / Assembly-CSharp，可做 EditMode 测试
│   ├─ Blackboard / StoryValue      剧情进度键值（bool/int/float/string）；P2：WriteInterceptor / SetSystem
│   ├─ Condition                    条件表达式
│   ├─ Csv / LineTable              台词表（RFC 4180 CSV）；P3a：Csv.Escape/Join，内联台词标记 Inline / Draft
│   ├─ StoryParser / StoryModel     DSL 解析 → StoryTask + Step 列表；P3a：内联 say、clock、wait_hour、reward、time=
│   ├─ Steps                        每条指令一个 Step 类（Enter / Tick / Exit / CanPauseNow）
│   ├─ TaskRunner                   单任务状态机（调用栈、暂停/恢复/中止/跳过；P2 优雅暂停；P3a 暂停期间信号缓冲）
│   ├─ StoryScheduler               P1 单层调度（StoryRunner 用）
│   ├─ Director  (P2)               三层导演：Arbiter（纯函数仲裁）+ Director（Story / Reaction / Routine 三个 TaskRunner）
│   ├─ NpcState  (P2)               8 状态 + 8 标志：NpcStatsSettings / NpcStateModel / NpcKeys
│   ├─ Routine   (P2)               schedule / routes / activities 表 + RoutinePlanner（日程 → 例行任务）
│   ├─ StoryClock (P3a)             时间规则（空闲模式 fixed/flow、time=frozen），只通过 IClockDevice 读写 GameClock
│   ├─ Rewards   (P3a)              rewards.csv（RewardTable）+ RewardBook（应用、once 记录、最近 5 次）
│   ├─ Voice     (P3a)              StoryAudioPaths、TtsScript（导出）、TtsManifest、VoiceCheck、TextEncodingCheck（UTF-8）
│   ├─ LessonSteps (P3b)            lesson 编译出的步骤：LessonBegin / LessonExpect（提示、纠正、stay_near、fail_soft）/ LessonDone，AppearStep
│   ├─ SignalMemory (P0)            收到的信号自动写黑板：seen.* / held.*（只读），wait.matched
│   ├─ Gait (P0)                    NpcGait、可选身体接口 IGaitActor（跑步）
│   ├─ LeadStep (P0)                lead 领路状态机 + 可选身体接口 ILeadActor（玩家到目标的路径距离）
│   ├─ StorySave  (P3b)             存档数据（StorySaveData）+ Capture / Apply / JSON，不碰文件
│   ├─ StoryValidator               静态校验
│   ├─ INpcActor                    运行器驱动 NPC 身体的接口（P2：Capture/Restore/ResetBody）
│   └─ StoryLog                     日志出口（测试可截获）
├─ Runtime/     （无 asmdef，属于 Assembly-CSharp）Unity 胶水层
│   ├─ NpcDirector (P2)    场景入口：状态模型 + 视野 + 日程 + 三层导演；P3a：StoryClock、奖励表、F10 热重载、debugStart、F11
│   ├─ GameClockDevice (P3a) IClockDevice → 共享 GameClock（hour / flowing / gameMinutesPerSecond / JumpTo / StartFlow / StopFlow）
│   ├─ NpcStatsConfig (P2) ScriptableObject，装 NpcStatsSettings（所有数值）
│   ├─ StoryAudioConfig (P3a) ScriptableObject：情绪 → TTS 前缀映射（默认全空）
│   ├─ NpcFaceDriver (P2)  心情默认表情 / 冷脸 / 面具裂缝闪烁
│   ├─ NpcActor            INpcActor 实现：包装 NPCMotor / NPCGaze / NpcLinePlayer / NPCFollowPlayer；P3a：按 id 自动找语音
│   ├─ StoryRunner         P1 场景入口（单层，仍可用）
│   ├─ StoryBus            GameEvents ⇄ 剧情信号桥（含最近 10 条信号）
│   ├─ ActivityLabel       头顶活动占位标签 "[浇水]"（哼歌时加 ♪）
│   ├─ StoryDebugOverlay   IMGUI 调试面板 + 调试按键（仅 Editor / Development Build）
│   ├─ StorySaveFile (P3b) 存档文件 Application.persistentDataPath/farmside_story.json（临时文件 + 替换）
│   ├─ DebugKeys           按键封装（新输入系统，旧输入 #if 兼容）
│   ├─ DesktopTestPlayer   测试场景里的桌面玩家（WASD + 右键转视角；P3a：Teleport 供 F11 用）
│   └─ FaceCameraBillboard 测试场景点位标签朝向相机
├─ Editor/      StoryImporter（.story → TextAsset）、StoryMenus（校验 / 测试场景）、
│               StoryVoiceTools（P3a：导出内联台词 / TTS 脚本、StoryAudioPostprocessor）、StoryIntegrationCheck（P3a）
├─ Resources/StoryAudio/   P3a：语音文件 <lineId>.wav / .mp3 / .ogg
├─ Tests/EditMode/  asmdef FarmSide.Story.Tests（P1 39 + P2 27 + P3a 35 + P3b 21 = 122 个用例；P0 新增 P0DslTests 25 + P0MoveTests 16 + P0Day1Tests 3 + P0DailyTests 7 = 51 个）
└─ Data/
    ├─ lines.csv                台词表
    ├─ rewards.csv              奖励表（P3a）
    ├─ reactions.story          反应规则（P2）
    ├─ schedule.csv / routes.csv / activities.csv   日程（P2）
    ├─ NpcStatsConfig.asset     状态数值（菜单 Create Story Test Scene 自动创建）
    ├─ StoryAudioConfig.asset   情绪 → TTS 前缀（P3a，第一次 Export TTS Script 时自动创建）
    ├─ Export/                  P3a：tts_export.csv / tts_export.txt / tts_manifest.json（不在 Resources 里）
    └─ Scripts/*.story          day1（正式 Day 1 草稿，P0；节拍表见 Docs/Day1_BeatSheet.md）、day2（P1-b；Docs/Day2_BeatSheet.md）
```

### 1.1 三层导演（P2）

```
            ┌──────────── NpcDirector.Update（每帧）────────────┐
场景 ──────►│ 玩家位置 / 视野射线 / GameClock / 当前活动          │
GameEvents ►│ NpcStateModel.OnSignal / Tick  → 镜像到 Blackboard  │──► emit env:flicker / story:caught …
            │ RewardBook.OnSignal（rewards.csv，P3a）             │
            │ 效果：talkDistance、默认表情、哼歌                   │
            │ Director.Tick：                                    │
            │   1 候选：story（when/once/cooldown/on=）           │
            │          reaction（Arbiter.CanStartReaction）       │
            │          routine（RoutinePlanner.Choose）           │
            │   2 仲裁：Arbiter.Active → 切换层（优雅暂停/恢复）  │
            │   3 只 Tick 拥有身体的那一层                         │
            │   4 StoryClock.Tick（time=frozen，P3a）             │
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

### 1.2 暂停期间的信号缓冲（P3a）

- Story 层和 Reaction 层的 TaskRunner 在**暂停期间**收到的信号进入该 runner 的队列（上限 32，超出丢最旧，每次暂停只警告一次）。
  暂停那一刻还没交给步骤的信号也进队列。Routine 层不缓冲（日程步骤不等信号）。
- Resume 后：第一个**等信号的步骤**（wait_signal；P3b 的 expect / on_wrong）拿到整个队列，然后立刻 Tick 一次（匹配就直接完成）。
  恢复时重说的台词（被切断的 say）会把队列留给下一步；其他等待步骤（goto、wait、act…）会丢弃队列，避免陈旧信号。
- 调试面板：被暂停的层显示 `buffered signals: n`。
- `on=` 触发保持 10 s 规则（不受缓冲影响）。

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
| `lesson <id> [选项…] [when <条件>]` … `end` | （P3b）教学块，编译成普通任务（默认 once）。见 2.2。 |
| `line <lineId> "文本" [tone="…"]`             | （P3b）只定义一句内联台词、不播放（给 `else=` / `hint=` / P0 `chat=` 引用；顶层或任务内都可以）。 |

任务选项：

| 选项                                | 说明                                                                                                 |
| ----------------------------------- | ---------------------------------------------------------------------------------------------------- |
| `priority=story\|reaction\|routine` | 层，默认 story。routine 任务不会被自动启动（日程来自 schedule.csv），只能被 call。                   |
| `once`                            | 本次运行只执行一次。                                                                                 |
| `cooldown=秒`                     | 结束后多久才能再次启动（反应必须有，否则校验警告）。                                                 |
| `interrupt=story`                 | （P2）反应可以打断剧情任务，并替换正在运行的普通反应。                                               |
| `on=<信号模式>`                   | （P2）需要收到匹配信号才可触发（10 s 内有效，启动即消耗），可再加 when 进一步限制。例：`on=gift:*` |
| `time=frozen\|free`               | （P3a）任务活动（运行或被暂停）期间时钟是否冻结。默认：story = frozen，reaction / routine = free。见第 7 节。 |

### 任务内

| 指令                                                         | 说明                                                                                                        |
| ------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------- |
| `when <条件>`                                              | 启动条件，必须写在第一个步骤之前，最多一个。                                                                |
| `goto <pointId> [run] [on_see=<taskId>]`                   | 走到 NPCPoint，到达后转向该点的蓝色箭头（最多等 2.5 s 转身）。P0：`run` = 这一步跑过去，结束（或被打断）后恢复原步态。P1-b：`on_see=` 走路时一看到玩家就停下、call 该任务，本步结束（见 18.2）。 |
| `gait run\|walk [speed]`                                   | （P0）设置步态，直到再次改变。`speed` 只用于 run：Run 动画播放倍率 0.8–1.25（默认 1），跑速完全由根运动 × 倍率决定。 |
| `lead <pointId> [near=3] [wait=6] [back=12] [chat=…] [require="…"] [else=id] [catchup=id] [run] [via]` | （P0）领路，见第 16.4 节。（R1）`via` = 途经点：她走到 1.5 m 内（或到达）就结束，不停、不转身、不等玩家，下一段 lead / goto 直接接着走；落后时照样等 / 回追。不写 `via` = 行为点（停下、面向玩家、等玩家走近）。 |
| `free_time <id> from=<h> to=<h> at=<point> act=<活动> [pose=sit\|lie] [on_contact=<task>] [on_timeout=<task>] [contact=2.5] [seen=1] [no_contact_in=<zone>] [blend=3]` | （R1）自由时间块，见第 19 节。 |
| `seek player [distance]` | （R1）走路去找玩家（不看视线，跟着玩家当前位置），停在 distance（默认 2.5）m 外、面向玩家；不传送玩家。见第 19 节。 |
| `face player\|none\|<pointId>`                               | 站立时身体朝向。`none` = 不再追踪目标（保持最后方向）。                                                   |
| `look player\|none\|<pointId>`                               | 头+眼注视。`none` 取消。                                                                                  |
| `approach player [距离] [run] [on_see=<taskId>]`           | 走到离玩家「路径距离」≤ 距离。**省略距离 = 当前对话距离**（P1-a 补丁：d = 2.0 − 0.6·affection/100 − 0.4·max(0, control−40)/60，限制在 1.0–2.0 m；control > 40 时走到玩家正前方）。P0：`run` 同 goto。 |
| `say <lineId> [nowait]`                                    | 播放 lines.csv（或脚本内联定义）的台词（字幕+表情+语音），默认等说完。                                      |
| `say <lineId> "<带标签文本>" [nowait] [tone="…"]`          | （P3a）**内联台词**：在脚本里直接定义并播放。id 规则见下。P0：`tone=` 语气（Fish Audio S2 提示），见 16.3。 |
| `think <lineId> ["文本"] [nowait]`                         | （P0）玩家心声（淡蓝字幕，不配音），见 16.6。 |
| `subtitle auto|npc|sky`                                    | （Q3）她的字幕位置：auto（默认）= 玩家在 `PlayerAnchor_Stargaze` 上时进天空，否则在她胸前；npc / sky 强制。见 16.6。 |
| `say "<带标签文本>" [nowait]`                              | （P3a）**草稿台词**：自动 id `draft_<文件名>_<任务id>_<序号>`，校验警告「草稿台词无稳定 id，不能配音」。 |
| `wait <秒>`                                                | 等待。                                                                                                      |
| `wait_player <米> [timeout=秒] [else=lineId] [nudges=n]`   | 等玩家进入水平距离 ≤ 米。                                                                                  |
| `wait_signal <模式> [timeout=秒] [else=lineId] [nudges=n]` | 等信号，支持通配 `*` `?`。只计步骤开始之后到达的信号（P3a：加上暂停期间缓冲的信号）。P0：`A\|B` 多选一，命中的信号写进 `wait.matched`。 |
| `offstage` / `onstage <pointId> [face=player\|point] [onlyUnseen=true\|false]` | （P1-b）离场 / 回场，见 18.1。 |
| `wait_gaze [angle=20] [hold=0.5] [timeout=秒] [else=lineId] [nudges=n]` | （P1-b）等玩家看向她（她的头在玩家视线中心 angle° 内持续 hold 秒），见 18.3。 |
| `warp <pointId> [face=player\|point] [onlyUnseen=true\|false] [reason=Day1Morning\|…]` | （B1 补丁；N1：`reason=` 是 `NpcTeleport` 白名单里的原因，缺省或不在白名单时开发构建 LogError、仍照常执行）把她瞬移到点位（`NavMeshAgent.Warp`）。`face=point`（默认）取点位的蓝轴朝向，`face=player` 朝向玩家。`onlyUnseen=true`（默认）：只有她当前位置**和**目标点都不在玩家视野里（视锥 ±55°，视线无遮挡）才执行；不满足每 0.25 s 重试，最长 5 s，超时后 warning 并改为走过去。`onlyUnseen=false` 立刻瞬移（用在黑屏中）。身体没有 `IWarpActor` 时直接走过去（警告一次）。 |
| `outfit <work\|stargazing\|kitchen\|sleepwear>` | （O1）栗子换衣服，阻塞到换好；只在玩家看不见时换，最长等 20 s，超时警告、保持原服装、继续；已穿着立刻过。换好发 `outfit:changed:<key>`。见 [Outfit.md](Outfit.md)。 |
| `wait_until <条件> [timeout=秒] [else=lineId] [nudges=n]` | （P0）等条件成立（每帧判断）。条件是自由文本，只有末尾的 `timeout=` / `else=` / `nudges=` 是选项。常配合 `seen.*` / `held.*`。 |
| `anim <tag>`                                               | 动作标签，转发给 `NpcLinePlayer.onAction`；P2：Animator 有同名 Trigger / 状态时也会播放（B2 起 Trigger 名不区分大小写：`anim stab` → Stab，`anim cry` → Cry）。`anim sit/lie/stand` 等同于 `pose`。 |
| `pose sit\|lie\|stand [at=<pointId>]`                        | （B2）姿态。带 `at=`：先走到点位（坐着时先站起来），按点位位置和蓝轴对齐后坐下 / 躺下；`pose stand` 原地站起。姿态中不能移动，下一个移动指令会先自动站起。见 17.2。 |
| `hold <propPrefabOrId> [hand=right\|left]`                  | （B2）把道具挂到她手上：ItemCatalog 的物品 id（有预制体就生成，否则找场景里最近的同类物品）、Resources 预制体路径或场景物体名。 |
| `release [hand=right\|left\|both]`                           | （B2）松手（默认两只手）。场景物体恢复物理，`hold` 生成的道具直接删除。 |
| `receive <itemId> [hand=right\|left] [timeout=秒] [else=lineId] [nudges=n] [must]` | （B2）接物：她伸手（面向、注视玩家），玩家抓着的物品进入她手前的接收区且 id 匹配时，强制玩家松手、物品挂到她手上，发出 `gift:<itemId>`，步骤结束。提醒规则同 wait_signal；`must` = 提醒用完后继续等。也可写 `receive <itemId> <timeout> [elseLine]`。 |
| `act <活动> <秒>`                                          | 活动占位：头顶显示标签（来自 activities.csv），持续 N 秒。                                                  |
| `follow on\|off`                                            | 启用 / 关闭 NPCFollowPlayer。                                                                               |
| `appear behind player [米=1.2]`                            | （P3b）瞬间出现在玩家身后（NavMesh 上最近点），并面向玩家。没有玩家 / 没有落点：警告并继续。               |
| `set <key> <值>` / `add <key> <数>`                      | 写黑板。NPC 状态键见第 3 节（多数只读）。                                                                   |
| `reward <key> <数>`                                        | （P3a）等价于 `add`，但会出现在调试面板「最近奖励」里。例：`reward trust 5` / `reward suspicion -3`。     |
| `clock jump <hour> [blendSeconds]`                         | （P3a）GameClock.JumpTo，默认 4 s 平滑（第二个参数是**平滑过渡秒数**，天空连续推过去，不是黑屏）；只向前走（跳到更早的时刻 = 跨午夜）。也可写 `blend=2`。（R1）目标在当前时刻之前 ≤ 2 小时（= 已经到了 / 刚过）时**跳过**，不再绕一整天。 |
| `clock flow [minutesPerSecond] [until=<hour>]`             | （P3a）空闲模式改为 flow（可选新速度）。（R1）带 `until=`：在**当前任务里**开一个流动窗口——即使任务是 time=frozen，时钟也按这个速度流动，到该时刻停住；`clock fixed` 或任务结束时关闭。见第 19 节。 |
| `clock fixed`                                              | （P3a）空闲模式改为 fixed。（R1）同时关闭本任务的流动窗口。                                                |
| `wait_hour <hour> [timeout=秒]`                            | （P3a）等 GameClock.hour 到达该时刻，**永远向前**算（23:00 时 `wait_hour 2` 等到次日 02:00；正好在该时刻立即完成）。 |
| `emit <信号>` / `unlock <id>` / `hint "文本"`          | 发信号（unlock:/hint: 前缀）。                                                                              |
| `if <条件>` / `else` / `end`                           | 可嵌套。                                                                                                    |
| `call <taskId>`                                            | 执行另一个任务的步骤，结束后返回。                                                                          |
| `end`                                                      | 关闭最近的 if，否则关闭 task。                                                                              |

**timeout / else / nudges**：没有 timeout = 永远等；有 timeout 无 else = 超时继续；有 else：超时说提醒台词，说完重新计时，
已提醒 nudges 次（默认 2）后再超时就继续。提醒期间条件满足也立即结束。
**P2：急躁提醒**——anxiety > 70（P1 起替代 longing；NpcStatsConfig.impatientAbove）且台词表里有 `<else>_impatient` 时，改说这句。
`else=` 只能写台词 id（来自 lines.csv 或某处的内联定义）。

**到不了的目标**：路径 Partial / Invalid、采样失败、或站着不动 4 s 都算不可达；连续不可达 15 s 后跳过该步骤并警告。

**时间指令没有 GameClock 时**：警告一次，之后所有时间指令跳过（wait_hour 立即完成）。

### 2.1 台词写法（P3a）

```
say L_d1_wake "[joy][wave]早上好呀。"     # 内联定义 + 播放（推荐，id 稳定，可配音）
say L_d1_wake                             # 之后再用同一句：只写 id
say L_p1_wake                             # 引用 lines.csv
say "[think]这句还没想好 id"               # 草稿：能播，但不能配音（校验警告）
```

- **台词 id 规则**：字母、数字、`_`，以字母或 `_` 开头（与黑板键相同，但允许大写、不允许 `.`，因为 id 也是语音文件名）。建议前缀 `L_`，第一天用 `L_d1_`。
- 同一 id 在脚本和 lines.csv（或两处内联）**文本不一致 → 校验报错**（文件:行）。文本相同则以 lines.csv 那行为准（保留它的 audio 列）。
- 内联台词的 speaker 固定为 `kuri`。
- 菜单 **FarmSide/Tools/Story/Export Inline Lines To CSV**：把所有带 id 的内联台词追加到 lines.csv（已存在的 id 跳过并列出；草稿不导出），
  保持原来的 UTF-8 / BOM 与换行风格。导出后若要改文本，**脚本和 lines.csv 两处一起改**（否则校验报不一致）。

### 2.2 教学 lesson（P3b）

```
lesson water_crops time=frozen
  when intro_done and !lesson.water_crops.done
  clock jump 8                                  # 普通步骤（expect 之前的在教学开始前运行）
  intro L_d1_water_intro "[fun]来，我教你浇水。"          # 开场白（内联；也可只写 id 引用 lines.csv）
  demo water field_a 4                          # 她走到 field_a，act water 4 秒
  stay_near player 3                            # 教学期间保持在玩家 3 m 内（路径距离）
  expect watered:field_b timeout=30 hint=L_d1_water_hint "[think]试试旁边那块？" max_hints=3
  on_wrong watered:field_a say=L_d1_water_wrong "[sad]这块浇过啦。"    # 做错：温和纠正，继续等待
  on_wrong item_drop:watering_can say=L_pick_it_up                     # say= 也可以引用已有 id
  praise L_d1_water_good "[joy]对，就是这样！"
  fail_soft L_d1_water_skip "[fun]没关系，这次我来。"
  reward trust 1                                # expect 之后的普通步骤：在 praise / fail_soft 之后运行
end
```

lesson 在**解析时编译成一个普通任务**（所以能被打断 / 恢复，信号走第 1.2 节的缓冲），默认 `once`，选项和 task 一样（`time=`、`cooldown=` …）：

| 步骤顺序 | 内容 |
| --- | --- |
| 1 | 重置 `lesson.<id>.hints / .wrong / .seconds / .helped / .done` |
| 2 | expect 之前写的普通步骤、`intro`、`demo`（`goto` + `act`），按书写顺序 |
| 3 | `expect`（见下） |
| 4 | `if lesson.<id>.helped`：`fail_soft` 台词 + 再做一遍 demo ／ 否则 `praise` 台词 |
| 5 | expect 之后写的普通步骤 |
| 6 | `lesson.<id>.done = true`，emit `lesson_done:<id>`（触发 rewards.csv 的 `lesson_done:*`：trust +5，每个 lesson 一次） |

**expect 的规则**

- `expect <信号模式> [timeout=30] [hint=lineId ["文本"]] [max_hints=3]`：先判断是否成功（匹配 expect 的信号），再判断 `on_wrong`。
  `timeout=0` = 不给提示、一直等。`hint=` 后面可以跟一段引号文本，同时定义这句提示（和 `say <id> "文本"` 一样）。
- **做错**（`on_wrong <信号模式> say=<id> ["文本"]`）：她说纠正台词，`lesson.<id>.wrong` +1，**继续等待，不失败**；纠正说完才重新计时。
  同时来多个错误最多排 3 个。
- **提示**：每 `timeout` 秒没有成功就说提示台词（`.hints` +1），最多 `max_hints` 次；没有 `hint=` 就不给提示。
- **fail_soft**：提示用完、再等一个 `timeout` 仍然没做 → `.helped = true`，走 fail_soft 分支（她帮忙做完、再 demo 一遍），
  然后剧情继续，**不会卡关**。fail_soft 不会替玩家 emit `watered:*` 之类的信号（不触发浇水奖励，也不影响队友的农田状态）。
- **stay_near player N**：等待期间如果她到玩家的**路径距离** > N + 0.25 m（NpcActor 用 NavMesh 路径算，没有路径时用直线），
  她用 `approach` 走到约 N−1 m（至少 1 m）；到了就停下、面向玩家。走路不重置提示计时 / 计数。走不到（不可达）就 2 秒后再试。
- **被打断恢复**：计数在黑板里，不会清零；只有当前这一次的提示计时重新开始。暂停期间到达的信号（包括 `on_wrong`）恢复后会被处理。
- 黑板键：`lesson.<id>.done`（bool）、`.hints`（int）、`.wrong`（int）、`.seconds`（float，花在 expect 上的真实秒数）、`.helped`（bool，fail_soft 时为 true）。
  lesson 自动声明这些键的默认值（var）。
- 限制：lesson 里不能写 `if` / `else`（需要分支就 `call` 一个任务）；一个 lesson 只有一个 `expect` 和一个 `demo`；
  `intro` / `demo` 必须写在 `expect` 之前；`stay_near` / `on_wrong` / `praise` / `fail_soft` 写在哪里都行。

### 条件表达式

```
key   !key   not key   key == v   key != v   key >= n   key <= n   key > n   key < n
a and b   a or b   ( … )        字面量：true false 123 4.5 "字符串"
```

优先级 `!` > 比较 > and > or。未定义键：单独出现 = false，比较时取另一侧类型默认值。裸词一律是键名，字符串加引号。

### 黑板键命名

小写字母、数字、`_`、`.`，以字母或 `_` 开头。

---

## 3. NPC 状态（当前代码基线，D3-01 待迁移）

确认规格见 [KuriStateSystem.md](../Design/KuriStateSystem.md)。以下表格记录迁移前代码。代码：`Core/NpcState.cs`（NpcStateModel、NpcStatsSettings）、
`Core/DailyRoutine.cs`（自由模式日常）、`Story/Identity/`（身份），接线在 `Runtime/NpcDirector.cs`。所有参数在
`Data/NpcStatsConfig.asset`。速率默认按**真实秒**，体力按**游戏小时**。每帧镜像到黑板。

### 3.1 状态（float 0–100，键名同下）

| 键 | 规则（默认值） | 一轮身份内 | 影响 |
| --- | --- | --- | --- |
| `energy` | 初始 90。按游戏小时：清醒 −5/h（活动按 activities.csv 的 `energy_per_game_hour`：重活 −8、轻活 −3、休息 −2），睡眠 +11/h。时钟跳转时按睡眠规则分段模拟 | 升降 | 硬规则：< 10 或到 01:00 必睡；睡眠中 ≥ 90 或到 08:00 必起（`WantsSleep`），白天可小睡 |
| `hunger` | 初始 20，+0.03/s；开始 `eat` 时归零 | 升降 | > 70 插入做饭 → 吃饭；22:00–05:00 不做饭 |
| `affection` | 启动游戏时 20，**整次运行只增不减**（换身份、Restart、Farm Life、结局 B 都不重置；不写磁盘，读档取 max）。剧情 `reward affection N`；rewards.csv（家务 +1、喜欢的东西 +4/+5）；自由 / 设定模式下她做活动时玩家在 3 m 内 +0.02/s | 只升 | 门槛 34 熟悉 / 67 亲密；≥ 67 时 50% 邀请玩家喝茶 / 看星星；anxiety 的输入；对话距离；结局 B 自由生活里不变 |
| `trust` | 初始按身份：#5 = 70，之后每位 −10，最低 30。只由她交代的任务增加：`OnAssignedTaskCompleted(T, elapsed)` ≤T +8、≤2T +4、≤3T +1（委托系统是 P2） | 只升 | P 值（查看频率，P2） |
| `suspicion` | 初始 0。**只能**由 detection 满 100 写入（按行为：书房 +10、地下室 +20、关键道具 +10、动门 +15，取当时最重的一项），以及剧情直接写入（D2 回场） | 只升 | P 值；control 的输入；≥ 70 仍发 `env:flicker`、100 发 `story:suspicion_max`（保留的旧信号） |
| `detection` | Day 3 起：她看得见玩家**且**玩家在做可疑行为时 +40/s × (1 − 距离/8)，否则 −20/s；睡觉、Day 1–2、设定模式恒为 0 | 快升快降 | 50 发 `kuri:hm`（表现 P2）；100 写入 suspicion、发 `story:caught`、归零 |
| `control` | d/dt = 0.15 × max(0, suspicion − 30)/70（Day 3 起）；不低于下限（每次 Tea 死亡 +20） | 只升 | 等级 0–5（none / request / remind / stalk / blink / danger tea，`control_tier`）；行为在 P2 |
| `anxiety` | d/dt = 0.02 × affection/100，只在「共处」时：6 m 内且互相可见，或正在进行剧情任务（Day 1 起，设定模式不用） | 只升 | 追逐战 1 速度、哭戏（P3） |

推导量（只读，不存档）：`mood` = 50 + 0.3(affection − 50) + 0.2(trust − suspicion) − 15[energy < 30] − 15[hunger > 70]，
> 65 开心并哼歌、< 35 低落；`control_tier`（0–5）。P 值 = clamp01(0.5 + (suspicion − trust)/100) 只在调试面板显示。

**阶段**（KuriStateSystem 第 5 节，NpcDirector 每帧判断）：

| 阶段 | 何时 | 规则 |
| --- | --- | --- |
| Story | 正式剧情 Day 1–2 | 只有剧情写关系状态（affection；D2 回场可写 suspicion）；没有 detection / control 积分、没有被动 affection、rewards.csv 不生效；anxiety 照常积累；**没有日常** |
| Free | 剧情 Day 3 起（`mode.free`） | 全部启用；日常表运行 |
| Settled | Farm Life / Sandbox | trust = 100、suspicion = control = detection = 0、anxiety 不用；energy、hunger、affection、mood 正常 |
| EndingB | 结局 B 自由生活 | 同 Settled，且 affection 锁定 |

**现行代码，待 D3-01 迁移**（SunshineRegistry.OnIdentityChanged）：trust → 该身份的起点；suspicion、detection、anxiety → 0；
control → 下限；energy、hunger、affection（P1-a 补丁）保持。

**D3-01 差异**：Hunger 与 Energy 按游戏时长。Control 仅在本次真实目击完成时加可配置值；死亡保留 Trust、Suspicion，Control/Anxiety 分别封顶，初始上限各 80。读档时亦须移除旧 floor。当前代码的 `Blink` 档名不代表已实现闪现，80–99 设计为概率更高的尾随。

### 3.2 标志（bool，每帧计算）

| 键 | 含义 |
| --- | --- |
| `player_idle` | 玩家 20 s 内移动 < 0.5 m |
| `in_forbidden_zone` | P1-a 补丁：玩家头显在勾了「禁区」的 StoryZone 里（`study`、`basement`；三维盒子，防抖 0.3 s，见 StoryPoints.md「StoryZones」）。按名字猜的 `forbidden_*` / `suspiciousAreas` 已删除 |
| `holding_suspicious_item` | 拿着 suspiciousItems 里的道具（hand_mirror 从 Day 3 起 / fuse / study_key / gate_key / old_door_key）。P1-a 补丁：NpcDirector 自己读 XR 交互器的 select 物（ItemCatalog 识别）并发 `item_pickup` / `item_drop`，队友的同名信号去重 |
| `player_out_of_sight` | 她的视野（身体前方 110°、15 m、眼睛到玩家头部射线无遮挡）看不到玩家；睡觉时永远看不到 |
| `noise_made` | 收到 `noise` 后 2 s 内 |
| `player_spotted` | 夜间（22–6 点）或玩家在可疑区域内时，她直接看到玩家 |
| `door_tampered` | 收到 `door_tamper:*` 后为真，直到剧情 `set door_tampered false`；动门后 4 s 内算「正在做可疑行为」 |
| `near_exit` | 玩家在 areaId 以 `exit_` 开头的区域内 |

其他镜像键：`hour`（float，GameClock）、`is_night`、`humming`、`activity`（当前活动名）、`mood`、`control_tier`。

**写入规则**：脚本可以 `set` / `add` / `reward` 8 个状态和 `set door_tampered false`。affection、trust、suspicion、control、
anxiety 只升：往下写会被忽略并警告；结局 B 里 affection 锁定。写已删除的 `longing` / `mask_crack` 会被忽略并警告。
其他镜像键只读（写入被忽略并警告，校验也会警告）。调试面板的滑条和 `[` `]` 可以强制改。

### 3.3 键名表

| 类别 | 键 | 谁写 |
| --- | --- | --- |
| 状态 | energy hunger affection trust suspicion detection control anxiety | NpcStateModel（脚本可写，规则见上） |
| 推导 | mood control_tier | NpcStateModel（只读） |
| 标志 | player_idle in_forbidden_zone holding_suspicious_item player_out_of_sight noise_made player_spotted door_tampered near_exit | NpcStateModel（只读，door_tampered 可清除） |
| 系统 | hour is_night humming activity | NpcDirector（只读） |
| 模式 | mode.free | Director（只读，B1） |
| 反应用 | forbid_warned、bed_locked、wake.after_death、night.greeted | reactions.story |
| P1-b | `npc.offstage`（只读：离场中或正要隐藏）、`debug.sees_player`（只读：调试面板的一次强制看见，on_see 用掉）、`sleep.hold`（脚本键：躺下但先不睡）、`d2.*`（day2.story） | Director / 调试面板 / day2.story |
| 测试用 | p2_done、p3a_go / p3a_done、p3a_free_go | test_p2.story |

---


### 3.4 P1-a 补丁（2026-11-21）

| 项 | 实现 |
|---|---|
| 可疑区域 | `StoryZone` 组件（`Story/Runtime/StoryZone.cs`）+ `StoryZoneCatalog` / `ZoneTracker`（`Story/Core/StoryZones.cs`）。NpcDirector 每帧用头显相机世界位置做三维盒子判定，0.3 s 防抖，发 `enter:` / `exit:`，状态模型写 `player.in.<zoneId>`。菜单 Setup / Add Box / Confirm / Validate Story Zones（`Scripts/Editor/StoryZonesSetup.cs`）。 |
| 关键道具 | NpcDirector 每 2 s 重新收集 XR Origin 下的交互器（不含 Socket），每帧读它们的 `interactablesSelected`，ItemCatalog 识别 id；`HeldItemTracker` 按 `held.<id>` 去重后发 `item_pickup:` / `item_drop:`（来源 System）。ItemCatalog 新增 fuse / study_key / gate_key / old_door_key，**Validate Item Catalog** 列出没有规则的条目。 |
| 对话距离 | `NpcStatsSettings.TalkDistanceFor(affection, control)`；`NpcActor.approachFrontal`（control > 40 时走向玩家视线正前方）。F1 显示 d、正面程度、所在区域、手里的东西。 |
| affection | 启动 20；`AffectionMemory.Run` 记住整次运行；`IAffectionPolicy` 预留减少；读档取 max。 |

## 4. 日程（当前 DailyPlanner 实现）

**正式游戏**（自由模式：Day 3 起、Farm Life、Sandbox、结局 B）用 `Core/DailyRoutine.cs` 中的 `DailyPlanner`，表是 `Data/activities.csv`（StoryMasterOutline 第 8 节）：

1. 需求优先：`WantsSleep`（体力 < 10、01:00 起、睡到 ≥ 90 或 08:00）→ 去 `sleepPoint`（study_room）睡；hunger > 70 且不在 22:00–05:00 → 做饭 → 吃饭。
2. 否则在当前时段可做的活动里按 weight 加权随机挑一个，**不连续重复**（只剩它一个时允许重复）；任务 = [邀请] → 走到 point → 做 game_minutes 游戏分钟（按当前时钟速度换算成秒）。
3. 邀请：affection ≥ 67 时，开始 tea / stargaze 前 50% 概率先 `call routine_invite_<活动>`（reactions.story，英文台词带 tone）。
4. 头顶标签用字幕英文字体显示 label，不加方括号（例如 `Cooking…`）。stargaze 的 `clear` 需要晴天：黑板键 `weather.clear`（没有这个键 = 晴天）。

D3-12 将按需求中断普通活动，到点随机取时长并支持高好感三路联络。当前代码仅在选新任务前判断饥饿，见 DailyPlanner.Choose。

**正式剧情 Day 1–2 没有日常**（由剧情控制）。不在自由模式的单独测试场景仍用旧的 `schedule.csv`（RoutinePlanner，第一个覆盖当前时刻的时段）。

| 文件 | 列 | 说明 |
| --- | --- | --- |
| `Data/activities.csv` | activity,label,anim_tag,energy_rate,hunger_effect,window,weight,game_minutes,energy_per_game_hour,point | window `07-18` / `21-01 clear`（其他写法 = 不参与随机）；weight `need` / 空 = 需求触发；energy_rate 是旧的每秒值，只在没有 energy_per_game_hour 时 ×60 使用 |
| `Data/schedule.csv` | start_hour,end_hour,activity,point_or_route,loop[,weight] | **旧**：只给测试场景用 |
| `Data/routes.csv` | route_id,order,point_id,dwell_seconds | **旧**：schedule.csv 的 `route:<id>` |

调试面板 F1 显示当前日常模式（daily / schedule / off）、活动、原因和上次的候选列表。

---

## 5. 信号表（GameEvents 字符串）

表中约定与实际生产端须分开核对。当前 D3 的命名差异、真实生产者、接入状态和调试能力见 [IntegrationContracts](../D3/IntegrationContracts.md)。

| 信号                                                                            | 含义                             | 谁负责 Raise                         | 状态 / 奖励影响                                                           |
| ------------------------------------------------------------------------------- | -------------------------------- | ------------------------------------ | ------------------------------------------------------------------------ |
| `enter:<zoneId>` / `exit:<zoneId>`（StoryZone）                             | 玩家进入 / 离开 StoryZone          | **Shicheng 自动发出**（P1-a 补丁，`study` / `basement` / `bedroom`） | 禁区：in_forbidden_zone，被看见按 severity 写 suspicion；黑板 `player.in.<zoneId>` |
| `enter:<areaId>` / `exit:<areaId>`（其他）                                   | 玩家进入 / 离开区域              | 已有 `AreaTrigger`，场景作者放置   | `exit_*`：near_exit |
| `task_done:<taskId>`                                                          | 剧情 / 反应任务正常结束          | Director / StoryScheduler（自动）    |                                                                          |
| `task_done:indoor_<id>`                                                       | 室内家务完成                     | Yunfan                               | rewards.csv：trust +3、suspicion −3                                      |
| `task_done:outdoor_<id>`                                                      | 室外农活完成                     | Zijian                               | rewards.csv：trust +3、suspicion −3                                      |
| `lesson_done:<lessonId>`                                                      | 教学完成（P3b）                  | 剧情（自动）                          | rewards.csv：trust +5（每个 lesson 一次）                                |
| `story:<事件>`                                                                | 剧情节点                         | 剧情脚本 `emit`                    |                                                                          |
| `story:caught`                                                                | detection 到 100                 | NpcStateModel（自动）                | rewards.csv：trust −10、suspicion +30；触发 react_caught                 |
| `story:suspicion_max`                                                         | suspicion 到 100                 | NpcStateModel（自动）                |                                                                          |
| `env:flicker`                                                                 | 灯闪（suspicion ≥ 70，每 20 s） | NpcStateModel（自动）                | **场景实现灯光效果**                                               |
| `unlock:<id>`                                                                 | 解锁                             | 剧情脚本 `unlock`；门 / 交互方订阅 |                                                                          |
| `hint:<文本>`                                                                 | 提示文字                         | 剧情脚本 `hint`；UI 订阅           |                                                                          |
| `item_pickup:<itemId>` / `item_drop:<itemId>`                               | 拿起 / 放下物品                  | **Shicheng 自动识别**（P1-a 补丁：XR 交互器 select 物 + ItemCatalog）；队友也可以发，会去重 | 可疑物：holding_suspicious_item、被看见 suspicion +10；P0：`held.<itemId>` = true / false |
| `sowed:<plotId>:<crop>`                                                       | （P0）播种                       | 农田（Zijian）                        | 自动记 `seen.sowed.<plotId>.<crop>` 和 `seen.sowed.<crop>`（Day 1 两样都种） |
| `player_in_bed` / `player_out_of_bed` / `sleep:start` / `player_awake`         | （P0）上床 / 下床 / 开始睡 / 醒来 | 床交互与睡眠转场（B2）               | 维护 `player_in_bed`、`player_asleep`；`player_awake` 触发早安（Day 3 起） |
| `player:look_up`                                                               | （B1 补丁）玩家抬头：相机俯仰角 ≥ 45° 持续 3 s；低于 30° 后可以再次触发（阈值和时长在 NpcStatsConfig 的 Look up 里） | PlayerGazeProbe（自动，挂在 XR 主相机）|
| `bed_refused` / `bed:locked` / `bed:unlocked`                                 | （P0）床拒绝入睡 / 剧情锁床 / 解锁 | 床（B2）/ 剧情 `emit`                | `bed_locked` 时心声                                                       |
| `bgm:<id>` / `voice:<id>` / `vision:drowsy` / `sleep:request`                 | （P0）剧情占位：BGM 切换 / 心声 / 视野变暗 / 睡眠转场 | 剧情脚本 `emit`；订阅方待 B2 | 无                                                                        |
| `gift:<itemId>`                                                               | 把物品交给 NPC                   | 交互系统（队友）                     | 触发 react_gift；**暂不加分**（待手部交互完成）                          |
| `door_tamper:<doorId>`                                                        | 擅自开 / 撬门                    | 门交互（队友）                       | door_tampered、suspicion +20                                             |
| `noise`                                                                       | 制造噪音                         | 交互 / 物理（队友）                  | noise_made 2 s                                                           |
| `watered:<plotId>` / `fed:<animalId>`                                         | 浇水 / 喂动物                    | 农田 / 动物（队友）                  | rewards.csv：trust +1                                                    |
| `swept:<areaId>` / `chore:<id>`                                               | 其他家务                         | 清扫等（队友）                       | 目前无奖励（需要时在 rewards.csv 加行）                                  |
| `finale:gate_unlocked` | 匹配钥匙固定到入口锁座 | EntryGate | 门进入 Unlocked |
| `finale:gate_open` | 入口门完成打开 | EntryGate | 门进入 Open |
| `finale:give_up` | 终局中长按菜单键主动放弃 | FinaleController | 计一次死亡，切换角色并重置 |
| `finale:note_read:<index>` | 首次在 3 m 内持续用 UV 照亮对应留言 0.5 s，光源与玩家均有无遮挡视线。十进制索引从 0 开始，按 FinaleConfig.uvNotes 顺序 | CopyRegistry | 每局每条一次，增加本角色和本局的已读数 |
| `finale:liquidation_done` | 一次死亡的名字、划线、刻痕和适用遗言全部写完，机器人恢复正常追逐流程 | FinaleController | 每次捕获、主动放弃或调试死亡的清算完成后发一次 |

约定：前缀小写 + 冒号 + id；id 用小写下划线。新增信号请在此表登记。
**FarmSide/Tools/Validation/Story/Integration Check** 会根据脚本和表格自动生成「需要队友 Raise 的信号」清单（第 9 节）。

---

## 6. 奖励表（`Data/rewards.csv`）

列（P1）：`signal,affection,trust,suspicion,once,note`。旧表头 `signal,trust,suspicion,longing,once,note` 仍可读取：longing 列被忽略，并给出警告。

- `signal` 支持通配 `*` `?`；一条信号匹配多行时**累加**。
- `once=true`：每个**具体信号**只奖励一次（记录在 RewardBook.OnceGiven，随存档保存）。
- 数值通过 NPC 状态写入（与 `add` 相同的规则：只升的状态写负数无效）。
- **只在 Day 3 起和 Farm Life / Sandbox 生效**（Day 1–2 只有剧情写状态）。
- 脚本里 `reward affection 5` 等价于 `add affection 5`，但会出现在调试面板「最近奖励」里。
- 被抓不再走奖励表：detection 满 100 时状态模型按行为写 suspicion。
- 当前内容：家务 / 喂动物 affection +1（`watered:*`、`fed:*`、`task_done:indoor_*`、`task_done:outdoor_*`）；她喜欢的东西
  `gift:carrot` / `gift:tomato` +4、`gift:honey` / `gift:sweets` +5。

**新增奖励**：在 rewards.csv 加一行（UTF-8 保存），F10 热重载或重新 Play 生效。

---

## 7. 时间规则（P3a 与 D3 边界）

D3-01 将正式自由模式改为 3 游戏分钟/真实秒；22:00 至次日 08:00 的普通入睡推进到下一次 08:30。按日追踪经过 08:00，不能同时依赖 OnHourPassed 和睡眠回调各刷一遍。D1–2 的 Bedtime、观星和锁床分支保持原节拍。

时间的**唯一来源**是共享的 `GameClock`（主场景天空也读它）。剧情只通过它的公开 API 读写
（hour、flowing、gameMinutesPerSecond、JumpTo、StartFlow、StopFlow、OnHourPassed），不自己计时。

- **StoryClock**（NpcDirector 持有）。`controlClock`（默认 true）；false = 只读不写（clock 指令、冻结、空闲模式都不生效，wait_hour 仍可用）。
  场景没有 GameClock：警告一次，跳过所有时间指令。
- **空闲模式**（没有冻结任务时）：
  - `fixed`：不流动，只由脚本跳转（开局教学期用）。
  - `flow`：按 `idleMinutesPerSecond` 流动（NpcStatsConfig，默认 0.5 游戏分钟/秒）。
  - 初始模式在 NpcDirector Inspector 的 `Idle Mode`（默认 Fixed）；脚本 `clock flow` / `clock fixed` 改变。
- **time=frozen**（story 任务默认）：任务活动（运行，或被反应暂停）期间 StopFlow。期间若别的脚本（例如队友的 TimeRules、F6）
  又把时间开起来，每帧重新 StopFlow，只警告一次。任务结束 / 中止后恢复空闲模式。冻结期间改空闲模式（`clock flow`）会在任务结束时生效。
- **time=free**（reaction / routine 默认；种菜、做饭这类长线 story 任务可写 `time=free`）：完全不碰时钟，时间照常按空闲模式流动。
- `clock jump` 在冻结中也可以用（天空平滑跳转，跳完仍冻结）。
- 旧的 P2 选项 `startClockFlow` 只在 controlClock 关闭时生效。

---

## 8. 配音流程（P3a）

1. **写台词**：脚本里 `say L_d1_xxx "[joy]……"`（或写进 lines.csv）。草稿 `say "…"` 不能配音。
2. **FarmSide/Tools/Build/Story/Export TTS Script**：**每次全量覆盖**（P1-a 补丁）——先删除输出目录 `Assets/Shicheng/Story/Data/Export/` 里的所有旧文件（`.gitkeep` 除外），再导出全部台词：
   - `tts_export.csv`：`id,speaker,text,emotion`——text 去掉所有 `[标签]` 和多余空格；emotion = 该句第一个情绪标签
     （neutral / joy / fun / sad / angry / surprised / shy / think，没有则 neutral）。带 BOM，Excel 直接打开不乱码。
   - `tts_export.txt`：每行 `id|text`，方便复制到批量工具。
   - `tts_manifest.json`：每条 id 导出时的文本哈希（情绪 + 去标签文本），每次重新生成。
   - 导出全部有配音的台词（心声、草稿不导出）。原来的「只导出改过的」和 **Export TTS Script (All)** 已删除。不提供其他格式，也没有 API / 批量生成脚本。
   - `Data/StoryAudioConfig.asset`：情绪 → TTS 前缀（默认全空，例如以后可填 joy → `(happy)`），非空时加在 text 前。
3. **用 Fish Audio 批量生成**，把文件命名为 `<id>.wav`（或 `.mp3` / `.ogg`）。
4. **放进 `Assets/Shicheng/Story/Resources/StoryAudio/`**。导入设置自动改为 Force To Mono、Vorbis 质量 0.7、Decompress On Load、Preload Audio Data（StoryAudioPostprocessor）。
5. **FarmSide/Tools/Validation/Story/Validate All Scripts**：
   - 缺语音的台词数量（一条汇总警告，列出前 20 个 id）；
   - 已有语音但文本在导出后改过 → 警告「需要重新生成」（重新 Export 后该警告消失，所以先生成再导出下一批）；
   - StoryAudio 里有但台词表没有的孤儿文件 → 警告。

播放时：lines.csv 的 `audio` 列非空时优先用该 Resources 路径；否则 `Resources.Load<AudioClip>("StoryAudio/" + id)`。
找不到就只放字幕与表情（不报错）。有语音时 NpcLinePlayer 同时驱动口型。

---

## 9. 调试

### 菜单（`FarmSide/Tools/Story/`、`Tools/Validation/Story/`、`Tools/Debug/Story/`）

- **Validate All Scripts**：解析 `Assets/Shicheng` 的生产 `.story` + `lines.csv` + schedule / routes / activities / rewards，检查
  未知台词 id、内联台词与 CSV 不一致、草稿台词（警告）、未知 NPCPoint（扫描当前打开场景；没有点位则跳过）、未定义 call、递归 call、
  重复任务 id、未定义黑板键（警告）、只读键写入（警告）、未知活动 / 路线、**CSV 不是 UTF-8（错误：用 VS Code 或 Google Sheets 导出 UTF-8）**、
  语音（见第 8 节）。消息格式 `文件:行 说明`。
- **Export Inline Lines To CSV**（P3a）：见 2.1。
- **Export TTS Script**（P3a；P1-a 补丁起每次清空导出目录并全量导出）：见第 8 节。
- **Integration Check**（P3a）：汇总所有脚本、日程、路线引用的 NPCPoint、StoryZones / exit_* 区域、需要队友 Raise 的信号
  （wait_signal / on= / rewards.csv + 状态模型监听的信号）、NPC 会发出的信号（emit / unlock / hint / env:flicker …），
  对照**当前已加载的所有场景**标出缺失的点位和区域，检查玩家（Camera.main 的 CharacterController 所在物体）是否有 Player 标签，
  输出 `Assets/Shicheng/Docs/Integration_Checklist.md`（可直接发给队友）并在 Console 打印摘要。
- **Validate Story Points**（M4.8）：检查 Shicheng_NPC 的正式摆位、重复 ID 和从 NPC 起点到目标的 NavMesh 路径。维护和摆放规范见 [StoryPoints.md](../StoryPoints.md)。
- **FarmSide → Debug → Story Signal Panel**（P0 收尾）：手动发信号推进剧情的编辑器窗口，见 17.1。
- **FarmSide → Tools → Story → Export Signal Catalog**（P0 收尾）：生成 [SignalCatalog.md](../SignalCatalog.md)（发给队友的信号清单），见 17.1。
- 旧 StoryTest 测试场景、生成菜单及 test_p2 已退役。test_p1 作为解析器单元测试夹具留在 `Story/Tests/EditMode/Fixtures`。日常运行验证从 **Open All Scenes** 进入 Sandbox，继续使用现有导演面板和手动任务入口。

### NpcDirector 的测试起点 debugStart（P3a，仅 Editor / Development Build）

| 字段            | 说明                                                                 |
| --------------- | -------------------------------------------------------------------- |
| enabled         | 勾上才生效                                                           |
| startTask       | 立即启动的任务（任意层，忽略 when / once），可空                     |
| startHour       | 立即跳到的时刻（JumpTo 0 s），-1 = 不改                              |
| idleMode        | NoChange / Fixed / Flow                                             |
| blackboard      | 多行 `key=value`（例 `trust=40`、`intro_done=true`、`name="Ann"`）；状态键写进 NPC 状态 |
| completedOnce   | 多行任务 id：视为已完成的 once 任务                                  |

Play 时在 Start 末尾**最先**应用（早于第一次导演选择），Console 打印一行 `[Story] debugStart: hour 13:00 · trust=40 · …`。

### 按键（StoryDebugOverlay，Play 中）

| 键            | 功能                                                                             |
| ------------- | -------------------------------------------------------------------------------- |
| F1            | 显示 / 隐藏面板                                                                  |
| F2            | 跳过当前步骤（拥有身体的那一层）                                                 |
| F3            | 重新开始当前任务（拥有身体的那一层）                                             |
| F4            | 下一个剧情任务                                                                   |
| 1–6          | Raise 测试信号（P3a 默认：`watered:field_b`、`fed:chicken_1`、`task_done:indoor_dishes`、`item_pickup:knife`、`noise`、`door_tamper:cellar`；Inspector 可改；场景里仍是 P2 默认值的会自动换成新默认） |
| F6            | GameClock 流速 ×10 开关（冻结任务期间会被压回）                                 |
| F7            | （P2）循环选择一个状态（面板里黄色 `>`）                                       |
| `[` / `]` | 所选状态 −10 / +10（只升的状态也可以减，仅调试）                         |
| F8            | （P2）时钟跳到下一个日程时段开始（JumpTo，1 s）                                  |
| Shift+1–8    | （P2）切换对应标志的强制值：无 → 强制 true → 强制 false → 无（序号同 3.2 表） |
| F10           | （P3a，仅 Editor）热重载：从磁盘重新读取所有 .story、lines.csv、schedule / routes / activities / rewards.csv，重建任务库与日程；正在运行的任务全部中止，导演重新挑选；黑板、状态、once / cooldown、奖励 once 记录保留。解析失败则保留旧库并在 Console 报错 |
| F11           | （P3a）满足当前等待：拥有身体的层在 wait_signal → Raise 一个匹配的信号（`*` 换成 `test`，`?` 换成 `x`）；在 wait_player → 把 DesktopTestPlayer 传送到她面前 1.5 m；在 wait_hour → JumpTo 该时刻 |
| Ctrl+1–6      | （P3b）Raise 备用测试信号：`watered:field_a`（浇错）、`fed:rooster`（喂错）、`item_drop:watering_can`、`gift:flower`、`enter:basement`、`exit:basement`（P1-a 补丁：原 forbidden_cellar 自动迁移；Inspector 的 altSignals 可改） |
| F5            | （P3b）存档（Application.persistentDataPath/farmside_story.json） |
| F9            | （P3b）读档；**Shift+F9 删除存档** |

面板：拥有身体的层 + 是否在等台词说完、三层各自任务 / 状态 / 步骤 / 等待原因（P3a：被暂停层的缓冲信号数）、
**Clock rule**（P3a：空闲模式、是否被冻结、由哪个任务冻结、最近一次时钟操作）、当前活动 + 日程原因 + 时段剩余、8 状态进度条、8 标志、
**Rewards**（P3a：最近 5 次「信号 → 变化」）、脚本黑板键、最近 10 条信号、时钟。

NpcDirector 右键菜单：Start Task、Skip Step、Restart Task、Next Story Task、Jump To Next Slot、Dump Blackboard、Hot Reload (F10)、Satisfy Current Wait (F11)。

### 日志

每步一行：`[Story] test_p1#4 (test_p1.story:14) say L_p1_wake`；层切换 `[Story] director: Routine -> Story`；
状态事件 `[Story] state: story:caught`；P3a：`[Story] clock: frozen by 'x'`、`[Story] reward: watered:field_b -> trust +1`、
`[Story] story: delivering 2 signal(s) received while paused …`。关闭 verboseLog 只保留警告和错误。

---

## 10. 如何新增内容

- **剧情任务**：在 `Data/Scripts/` 新建或编辑 `.story`，拖到 NpcDirector.scripts；台词用内联 `say L_xxx "…"`；跑 Validate。
- **反应**：在 `reactions.story` 加 `task … priority=reaction cooldown=秒 [on=信号] when …`。
- **活动 / 日程**：activities.csv 加活动；schedule.csv / routes.csv 引用它。
- **奖励**：rewards.csv 加一行（第 6 节）。
- Play 中改完按 F10 立即生效（Editor）。

---

## 11. 第一天剧情（P0 草稿，`Data/Scripts/day1.story`）

**P0 起 day1.story 是正式 Day 1 的英文草稿**（入口 `intro_wake`，D1-01 ~ D1-09，77 句内联台词，全部带 tone 和中文注释）。逐节拍的触发、点位、信号、台词 id 和 affection 见 [Day1_BeatSheet.md](../Design/Day1_BeatSheet.md)。以下是 P3b 测试流程的历史记录（已被替换）。

开局：NpcDirector 空闲模式 = **Fixed**，GameClock 06:00 不流动，时间只由脚本 `clock jump` 推进。每段 story 任务冻结时钟，段与段之间用 `when` 串联
（空档里日程和反应照常运行）。台词全部内联，id 以 `L_d1_` 开头，共 31 句（用 Export TTS Script 一次导出）。

| 顺序 | 任务 | 触发（when） | 时间 | 内容 | 需要的信号 / 点位 |
| --- | --- | --- | --- | --- | --- |
| 1 | `intro_wake` | `!intro_done` | jump 7 | 去 bed_side，等玩家靠近（20 s 超时 + 1 次催促），说 6 句；**直接叫出玩家名字（违和点 1）**；`set intro_done true` | bed_side |
| 2 | lesson `water_crops` | intro_done 且没教过 | jump 8 | 示范浇水，等 `watered:field_b`；浇错 `watered:field_a`、扔下水壶有纠正；3 次提示后 fail_soft | field_a；`watered:field_b`（Zijian） |
| 3 | lesson `feed_chickens` | 浇水教完 | jump 10 | 示范喂鸡，等 `fed:chicken_*`；`fed:rooster` 是喂错对象 | coop；`fed:chicken_*`（Zijian） |
| 4 | `chores_together` | 喂鸡教完 | jump 16 | 带玩家去 kitchen_stove，等玩家 3 m 内，等 `task_done:indoor_*`（60 s 超时 + 2 次催促），完成后 `reward trust 3` | kitchen_stove；`task_done:indoor_*`（Yunfan） |
| 5 | `dinner` | chores_done | jump 18 | 在 dining_chair 吃饭 12 s；**trust ≥ 30 说亲近台词，否则普通**；叮嘱别去地窖；结束后 `clock flow`（空闲开始缓慢流动 0.5 分钟/秒） | dining_chair |
| 6 | `anomaly_cellar` / `anomaly_cellar_door` | dinner_done 且（hour ≥ 22 且 in_forbidden_zone，**或** `enter:door_cellar`） | 冻结 | 调 `anomaly_scene`：**瞬间出现在玩家身后（appear）**，面具裂缝台词，`add mask_crack 10`、`add suspicion 15` | enter:forbidden_cellar、enter:door_cellar（AreaTrigger） |

要点：

- 玩家名字是**占位**「小禾」（搜索替换）。违和点：她知道没人告诉过她的名字；说话中的小停顿；晚饭时「我好久没有和谁一起吃过晚饭了」；地窖「什么都没有」。
- 教学期间时间不动；每段剧情按脚本跳时间；晚饭后时间开始缓慢流动（晚饭 18:00 → 22:00 约 8 分钟真实时间，可用 F6 / F8 / debugStart 加速）。
- trust 分支：起点 trust = 20；两个 lesson 各 +5（rewards.csv）→ 至少 30，所以正常流程走亲近台词；要看普通台词，用 `[` 把 trust 调低（F7 选 trust）。
- 完整流程的测试：用 1–6 / Ctrl+1–6 / F11 代替队友的信号（见第 9 节按键表）。F11 在 lesson 的 expect 上会 Raise 一个匹配的成功信号。

---

## 12. 存档读档（P3b）

- 文件：`Application.persistentDataPath/farmside_story.json`（Windows：`%USERPROFILE%/AppData/LocalLow/<公司>/<项目>/farmside_story.json`），JSON，写入走临时文件再替换。
- 内容（`StorySaveData`，版本号 `version`，当前 1）：

| 字段 | 内容 |
| --- | --- |
| `blackboard` | 脚本键（key / kind / value）；NPC 状态镜像键和标志不存（标志每帧重算） |
| `stats` | 8 个状态的值 |
| `completed` | 已完成的 once 任务（lesson 也是 once）|
| `cooldowns` | 还在冷却的任务和剩余秒数 |
| `rewardOnce` | 奖励表 once 记录（`pattern|signal`） |
| `currentStory` | 存档时正在运行的 story 任务 id（"" = 无）；读档后**从该任务开头重来**（lesson 会重置自己的 hints / wrong / seconds / helped） |
| `hasHour / hour`、`idleMode / idleMinutesPerSecond` | GameClock.hour（读档时 `JumpTo(hour, 0)`）和空闲模式 |
| `hasNpc / npcPosition / npcYaw` | NPC 位置：读档时 NavMesh.SamplePosition 校正后 Warp |

- **自动存档**：每个 story 任务（含 lesson）正常结束时（在它的奖励结算之后）+ `GameClock.OnHourPassed`（跳时间一次跨很多小时，最多每 2 真实秒存一次）。
  NpcDirector.autoSave 可关。**上一次会话留下的存档**在这次会话 F9 读取 / F5 覆盖 / Shift+F9 删除之前不会被自动存档覆盖
  （否则新一轮开局的第一次跳时间就把存档冲掉了；Console 会提示一次）。
- **调试键**：F5 存、F9 读、Shift+F9 删除。NpcDirector 选项 `loadOnStart`（默认 false，测试场景里可勾）：Play 开始时读档；`debugStart` 在它之后应用。
- **兼容**：字段缺失用默认值（黑板缺的键由 `var` 补上，没有状态 = 保持当前，没有时间 = 不动时钟）；版本比当前高 → 警告并尽量读取；JSON 损坏 → 警告并当作没有存档。
- 读档会：中止所有运行中的任务和台词、清掉暂停期间缓冲的信号和 `on=` 触发、替换 once / 冷却记录。

---

## 13. 接入 Main 的步骤

### M4.6 农场运行模式

`MenuSceneFlow` 管理 Main 上的 `Menu`、`StoryGameplay` 和 `SandboxGameplay`。进入农场时复用 `Shicheng_NPC` 的 NPC。场景里已有 `NpcDirector` 时使用现有实例。当前场景缺少导演和 `NpcActor`，因此运行时使用 `Story/Resources/FarmNpcContent.asset` 给现有 NPC 接入同一导演、Reaction、日程和 Day 1 脚本资源。场景卸载时释放当轮对象和事件订阅。`Director` 仍按 Story > Reaction > Routine 仲裁，保留已有 `interrupt=story` 的反应例外。

- **StoryGameplay** 在闭眼期间先冻结并设置 06:00，完成玩家床边定位与场景检查后显式调用 `NpcDirector.BeginDay1()`，从 `intro_wake` 开始，再启用 Story 自动调度。跳过自动读档和 Play 启动调试任务。仍使用 `StoryClock` 处理 `time=frozen`、`clock jump` 和剧情指定的时间窗口。day2.story 已接入；day >= 3 进入自由相位。结尾的 `clock flow 1` 是 D3-01 修改入口。
- **SandboxGameplay** 保留 Reaction、Routine 和 NPC 状态模型，关闭自动 Story、自动读档、启动调试任务及自动存档。`StoryClock` 只读，Main 自由推进 `GameClock`。可显式用导演组件的 Start Task 启动单个任务。日程移动须配置 `schedule.csv` / `routes.csv` 依赖的 `NPCPoint` 和 NavMesh。
- **Menu** 保留 Main 时钟实例并暂停其推进。农场场景尚未载入，或者已在显式返回时卸载。

正式 `intro_wake` 尚待实现。现有 Day 1 出生点可直接定位玩家。用 **FarmSide → Tools → Build → NPC → Setup Story Points** 在 `Shicheng_NPC/StoryPoints` 补齐其余点位，再摆放、确认并验证 NavMesh。后续 Day 1–3 剧情开发先阅读 [StoryPoints.md](../StoryPoints.md)，优先复用集中点位，避免在 Indoor 或 Outdoor 中重复注册相同的 NPCPoint ID。

### 场景接线参考

1. 在 Main（或它的子场景）里放好 NPC（`NPC.prefab`，带 NpcActor）；在场景里放一个空物体挂 **NpcDirector** + **StoryDebugOverlay**（可选）。
2. NpcDirector 的槽：`Scripts` = day1.story + reactions.story；`Lines` = lines.csv；`Rewards` = rewards.csv；`Schedule / Routes / Activities` = 三张表；
   `Config` = NpcStatsConfig.asset，`Idle Mode` = Fixed，`Control Clock` 打开。`Load On Start` 用于独立调试读档。经 Menu 开始新一轮时由 M4.6 入口控制初始化。
3. 场景里需要：`NPCPoint`（id 见 Integration Check）、StoryZones（Setup Story Zones，见 StoryPoints.md）、`AreaTrigger`（exit_* / door_cellar …，Collider 勾 Is Trigger）、
   **Player 标签**在玩家（带 CharacterController 的物体）上、相机带 MainCamera 标签、NPC 所在地面烘焙了 NavMesh。
4. 运行 **FarmSide/Tools/Validation/Story/Integration Check**（Main 与它的子场景都打开）→ 把 `Docs/Integration_Checklist.md` 发给队友。
5. 队友按清单 `GameEvents.Raise(...)`：`watered:*`、`fed:*`、`task_done:indoor_*`（Yunfan）、`task_done:outdoor_*`（Zijian）、`item_pickup:*`、`door_tamper:*`、`noise` ……
6. **不要**在 Main 里放第二个会写 GameClock 的脚本而不告诉我：剧情冻结时会把时间压回并警告（TimeRules 之类要和 time=frozen 配合）。
7. 订阅方：`env:flicker`（灯闪）、`unlock:<id>`（门）、`hint:<文本>`（UI）。

---

## 14. 其他 P3b 说明

- INpcActor 新增两个成员（NpcActor / 测试的 FakeActor 实现）：`PlayerPathDistance`（路径距离，stay_near 用）、`AppearBehindPlayer(distance)`（appear 用）。
  NpcActor 另有 `WarpTo(position, yaw)`（读档用）。没有改 NPCMotor / NPCGaze / NPCFollowPlayer / NpcLinePlayer / NpcSubtitleAnchor。
- 按键 Ctrl+1–6 的备用信号、F5 / F9 / Shift+F9 在 StoryDebugOverlay；面板新增一行 `Save: …`。

---

## 15. 进度

| 阶段 | 状态             | 内容                                                                                                                      |
| ---- | ---------------- | ------------------------------------------------------------------------------------------------------------------------- |
| P1   | 已完成           | Core（黑板、条件、CSV、DSL、运行器、调度、校验）、Runtime 胶水、编辑器菜单、调试面板、39 个测试、test_p1                  |
| P2   | 已完成           | 三层导演 + 优雅打断、8 状态 / 8 标志、视野、日程 / 路线 / 活动表、反应规则 8 条、面具裂缝、调试扩展、27 个测试、test_p2 |
| P3a  | 已完成（待验收） | 信号缓冲、内联台词 + 稳定 id、语音自动匹配 + TTS 导出 + 语音校验、StoryClock 时间规则、奖励表、F10 热重载、debugStart、F11、UTF-8 检查、Integration Check、35 个测试 |
| P3b  | 已完成（待验收） | lesson 教学结构（提示 / 纠正 / fail_soft / stay_near）、第一天剧情 day1.story（31 句）、存档读档（StorySave）、appear / line 指令、Ctrl+1–6 备用信号、StoryTest 场景改用 day1、21 个测试、文档补齐（本文件 + StorySystem_Features.md） |

### 已知限制

- 只有一个 NPC。`on=` 触发在 10 s 内有效；暂停期间的信号只缓冲 story / reaction 层，且只交给恢复后第一个等信号的步骤。
- 视野以身体朝向为准（头 / 眼的额外转动不算）。
- 活动动画只在 Animator 有同名 Trigger / 状态时播放；目前 NPC_Locomotion 没有，所以只有头顶标签。
- 被打断后恢复时，说到一半被切断的台词会重说；暂停期间 follow / face / look 会恢复，但「正在走向哪里」由重新进入的步骤重新发出。
- 存档只有一个槽位；读档后正在运行的 story 任务（含 lesson）从开头重来，台词和走路进度不保存。
- 头顶标签字体用 KuriSubtitle 的中文占位字体（Windows 有；Quest 需在 ActivityLabel.font 指定字体资产）。
- P3a：wait_hour 永远向前算（已过的时刻要等到第二天）。F6 ×10 在冻结任务期间会被压回（并警告一次）。
- P3a：F10 热重载只在 Editor 可用；重建日程会清掉「正在插入的睡觉 / 吃饭」状态（按当前状态重新判断）。
- P3a：Export TTS Script 更新 manifest 后，「需要重新生成」的警告就消失——请先生成语音再导出下一批。
- P3a：草稿台词（无 id）不导出、不配音。
- P3b：lesson 每个只有一个 expect 和一个 demo，不能写 if；多段提示用同一句台词（没有逐次不同的提示）；stay_near 只支持 player。
- P3b：fail_soft 的「她帮忙做完」只是再演示一遍动作和台词，不会替玩家 emit watered:* / fed:*（农田 / 动物状态由队友的系统决定）。
- P3b：`appear behind player` 是瞬移（无淡入淡出）；落点取玩家身后的 NavMesh 最近点（2.5 m 内），找不到就警告并继续。
- P3b：存档的 NPC 位置读档时 Warp 到 NavMesh；`hour` 用 JumpTo(0 s) 恢复，会触发一次 OnHourPassed。
- P3b：上一次会话的存档在 F9 / F5 / Shift+F9 之前不会被自动存档覆盖；没有存档文件时从第一个存档点起正常自动存档。
- P3b：玩家名字「小禾」是占位，day1.story 里还没有按玩家实际名字替换的机制。

## M6 结局后导演交接

StoryGameplay 与 SandboxGameplay 共用 Finale 的实际门触发。Sandbox 的 Day 1–3 自动调度仍关闭，实际穿门可以正式完成，Preview 或借助 Finale 调试访问只播放演出。B 的 Credits 后进入 EndingBFreeRoam，原导演恢复 Reaction 和 Routine，保持原来的人物位置、封门和自由时钟，主线与剧情时钟控制保持关闭。站位接不上 NavMesh 时保留站立日程和非移动反应。Farm Life 使用正式点位和 Sandbox 调度，结局 A 的既有菜单庭院暂保留菜单栗子。修改生命周期前请先读 [EndingProgress.md](EndingProgress.md)。


## 16. P0 扩展（2026-11-21）

### 16.1 多选一等待、等待条件

```
wait_signal light_on:bedroom|outfit:work timeout=45 else=L_nudge nudges=2
if wait.matched == "light_on:bedroom"
  say L_better "[joy]Much better! Now, the wardrobe~"
end
wait_until seen.outfit.work timeout=45 else=L_nudge2 nudges=2
wait_until held.carrot and held.tomato
```

- `|` 分隔多个模式，**对所有信号模式都有效**（wait_signal、`on=`、rewards.csv、lesson 的 expect / on_wrong）。F11 取第一个分支；Integration Check 把每个分支列成一条需要队友 Raise 的信号。
- wait_signal 命中时把**实际收到的信号**写进 `wait.matched`（字符串，每个 wait_signal 命中都会写）。
- `wait_until <条件>`：每帧判断，timeout / else / nudges 规则和 wait_signal 相同。条件是自由文本（可以有 `==`、引号、空格），只有写在最后的 `timeout=` / `else=` / `nudges=` 被当成选项。F11 不能自动满足它（会打印提示）。

### 16.2 信号自动记录：seen.* / held.*

Director 每收到一个信号（在分发给各层之前）写黑板：

| 键 | 规则 |
|---|---|
| `seen.<信号>` | = true。字母转小写，`:` 和 `[a-z0-9_]` 以外的字符转成 `.`，连续的点合并，首尾的点去掉：`sowed:plot_1:carrot` → `seen.sowed.plot_1.carrot`，`item_placed:hand_mirror@fireplace` → `seen.item_placed.hand_mirror.fireplace` |
| `seen.<首段>.<末段>` | 有三段及以上的信号额外记一个：`sowed:plot_1:carrot` → `seen.sowed.carrot`（"任意地块"） |
| `held.<物品>` | `item_pickup:<id>` → true，`item_drop:<id>` → false（P1-a 补丁：NpcDirector 读 XR select 物自动发这两个信号） |
| `player.in.<zoneId>` | P1-a 补丁：玩家头显在 StoryZone 里（`study` / `basement` / `bedroom`）；只读、不存档 |
| `player_in_bed` / `player_asleep` | 睡眠状态信号，见 16.7 |
| `wait.matched` | 见 16.1 |

- `hint:<文本>` 不记录；超过 96 个字符的键不记录。`Director.RecordSignals = false` 可以关闭。
- **只读**：脚本 `set` / `add` / `reward` / `var` seen.* 或 held.* 会被忽略并警告（每个键一次），校验也会警告。系统写入走 `Blackboard.SetSystem`。
- 读这些键不需要 `var` 声明（校验不会报"从未设置"）。
- **存档**：包含 seen.*，不包含 held.*（读档后手里拿着什么由交互系统决定）。

### 16.3 台词语气 tone 与 Fish Audio S2 导出

- `say L_x "[sad]Please… don't go." tone="softly, holding back tears"`；`line`、lesson 的 `intro` / `praise` / `fail_soft` 也可以写 `tone=`。tone 只能跟在**本处定义文本**的台词后面（引用 lines.csv 的 `say L_x tone=…` 是错误），不能为空，不能含 `[` `]`。
- lines.csv 新增可选列 `tone`（旧表没有这一列也能读）。同一 id 的内联文本与 CSV 相同但 tone 不同 → 警告，以先定义的那一行为准。
- **Export Inline Lines To CSV** 带出 tone；表头没有 tone 列时自动在表头末尾加上。
- **Export TTS Script**：有 tone 的台词导出为 Fish Audio S2 格式 `[tone] 去掉标签的文本`（先去掉 `[joy][wave]` 等内部标签，所以不会冲突），此时不再加 StoryAudioConfig 的 S1 情绪前缀；没有 tone 的行为不变。tts_export.csv 的列不变（提示写在 text 列里）。
- manifest 哈希包含 tone：改 tone 也会提示"需要重新生成"；tone 为空时哈希与旧版完全相同。
- Validate All Scripts：lines.csv 的 tone 含方括号 → 警告。

### 16.4 领路 lead

```
lead kitchen_counter near=3 wait=6 back=12 chat=L_d1_chat_ require="held.carrot and held.tomato" else=L_need_both catchup=L_back
```

| 状态 | 条件（d = 她到玩家的路径距离） | 行为 |
|---|---|---|
| 前进 | d ≤ near（前进中 d ≤ wait 也继续） | 走向目标；每 8–12 s 从 chat 随机说一句（不连续重复、不打断正在说的话） |
| 等待 | d > wait，或 require 不成立 | 停下、面向玩家；3 s 后（require：0.5 s）说一次 `else=`；d ≤ near 且 require 成立时继续前进 |
| 回追 | d > back，或玩家到目标的路径距离比最近值大 0.5 m 以上并持续 3 s | 跑回玩家 2.5 m 处，说 `catchup=`（没写就用 `else=`），说完继续前进；回追结束后 4 s 内不再回追；回追不可达 15 s → 改为等待 |
| 到达 | 到了目标 | 站定、面向玩家，等 d ≤ near 且 require 成立后结束（不回追） |

- `chat=` 含逗号 = 台词 id 列表，否则 = id 前缀（校验：前缀找不到台词 → 警告）。`require=` 有空格时加引号。`run` = 整段跑着领路。要求 near ≤ wait < back。
- 暂停：说话中先让这句说完（P2 规则），退出时停步、恢复步态；恢复后从「前进」重新开始。前进中目标不可达 15 s → 跳过本步（同 goto）。
- 需要身体实现可选接口 `ILeadActor.PlayerPathDistanceTo(pointId)`（NpcActor 已实现，NavMesh 路径、0.25 s 缓存）；没有时不检测"往反方向走"。
- F11：把测试玩家传送到她面前（满足 near）。

### 16.5 跑步（根运动）

- `NPCMotor.SetGait(Gait.Walk|Gait.Run, speed)`；`runSpeed`（0.8–1.25，默认 1）驱动 Animator 参数 `RunSpeed`（Run 状态的速度倍率）；`IsRunning`（bool）在步态为 Run 且离目标 > `runToWalkDistance`（1.6 m）时为 true，靠近目标先切回 Walk，再用原来的走路停步落点。跑速完全由 Run 片段的根运动 × 倍率决定，不用 In Place。
- 菜单 **FarmSide/Tools/Build/NPC/Add Run To Locomotion Animator**：在 `Assets/Shicheng/Animations/` 找文件名含 "Run" 的模型（现在是 `X Bot@Running.fbx`），按 Walk 片段的流程设成 Humanoid（循环、旋转 / 高度烘焙、XZ 作根运动），加 `Run` 状态和过渡（Idle / StartWalk / Walk / StopWalk / Turn → Run 放在各状态过渡列表最前；Run → Walk、Run → StopWalk）。幂等，控制器改动可以 Undo（模型重新导入不能）。找不到片段时只加参数。**Build Locomotion Animator** 重建后也会自动把 Run 加回来。
- Animator 没有 `IsRunning` 时 `SetGait(Run)` 警告一次并继续走路。
- DSL：`gait run|walk [speed]`、`goto <id> run`、`approach player [距离] run`；身体通过可选接口 `IGaitActor`（NpcActor 已实现）。body 快照包含步态，层切换时 ResetBody 回到走路。

### 16.6 玩家心声 think

```
think L_d2_mirror "…That mirror. And the card on the fireplace."
think L_d2_mirror nowait
```

- 写法和 `say` 相同（内联定义 / 引用 / 草稿、`nowait`），但没有 `tone=`。内联心声台词的 speaker 是 `player_voice`：**不配音**（Export TTS Script 不导出，Validate 不报缺语音）。
- 显示：`KuriSubtitle.PlayerVoiceSubtitle`（复用 SubtitlePlayer 和 NPC 字幕的英文样式 / 字体），淡蓝 #BFD8FF，出现在玩家视线前方 1.4 m、沿视线上方向低 0.15 m，**出现后位置固定**；默认等字出完并停留后（开始下落时）进入下一步。去掉 `[joy]` 等标签后显示。
- SubtitleStyle 默认说话人表和 Style_En / Style_Zh 新增 `player_voice`（同色）。
- Finale 适配：`PlayerVoiceSubtitle.Instance.Configure(style, fonts, color)` + `ConfigureLayout(innerVoiceDistance, innerVoiceHeightOffset, forceEnglish: true)` + `Speak(line, view, distance)` 与 EntryGate 现有的心声参数一一对应；EntryGate 暂未改用（行为不变）。
- 身体通过可选接口 `IInnerVoice`（NpcActor 已实现）；没有时只打日志。
- **Q3 观星字幕**：玩家被 `stargaze` 锚点固定时（`PlayerAnchorController.ActiveName`），她每句开始时 `NpcSubtitleAnchor` 把她自己的字幕画布放到天空：玩家头部朝向抬高 `skyPitch`（默认 50°，0–80）、距眼 `skyDistance` 1.4 m、再上移 `skyLift` 0.1 m，整句世界固定；心声在屏时多上移 `skyStagger` 0.3 m 错开。用的是她原来的画布，所以颜色 / 字体 / 大小 / 逐字弹出完全相同（`kuri` #FFA83D、Style_En fontSize 40、白→桃渐变、紫描边、画布 0.0015）；字母按样式自带的短距离下落（不落到地面）。声音 / 口型 / 表情仍在她身上。锚点没摆 / 被跳过 / 释放后自动回到胸前。剧本覆盖：`subtitle npc|sky|auto`（ISubtitleSpotActor，参数错误由 StoryValidator 报错）。心声本身样式不变。

### 16.7 早安 / 晚安 / 睡前犯困（reactions.story）

| 信号（B2：床与睡眠转场） | 黑板（系统写，只读，不存档） |
|---|---|
| `player_in_bed` / `player_out_of_bed` | `player_in_bed` = true / false |
| `sleep:start`（闭眼开始） | `player_asleep` = true |
| `player_awake`（睡眠转场结束、重生） | `player_asleep` = false，`player_in_bed` = false |

脚本键：`day`（day1.story 声明为 1，Day 1 睡前改为 2，以后的天由各自脚本写）、`bed_locked`（剧情写；同时 `emit bed:locked` / `bed:unlocked` 给床）、`wake.after_death`（死亡系统写）、`night.greeted`。

| 任务 | 触发 | 内容 |
|---|---|---|
| `react_good_morning`（interrupt=story） | `on=player_awake`，`mode.free`（自由模式；Day 1、2 由剧情自己说早安） | 从 `bedroom_door` 走到 `bed_side` 说早安；`wake.after_death` 时在黑屏期间 `warp bed_side face=player onlyUnseen=false`，她已经站在床边，停 1.5 s 再说 |
| `react_good_night` | `mode.free`、她的活动是 sleep、玩家没睡也没上床、今晚还没说过 | 找到玩家说 "Good night, Sunshine. Don't stay up too late."，然后日程带她回去睡 |
| `react_bed_refused` | `on=bed_refused`，`bed_locked` | 心声 "I can't sleep… that mirror's still on my mind." |
| `bedtime_drowsy`（priority=routine，只能被 call） | Day 1–2 的剧情在晚安后 `call` | 60 s 没上床 → 心声 + `emit vision:drowsy`；再 60 s → `emit sleep:request`；期间上床 → 立即 `emit sleep:request` |

犯困只发事件请求，视野变暗和闭眼由 B2 的 VrEyeTransition 订阅 `vision:drowsy` / `sleep:request` 实现。

### 16.8 兼容性

- `INpcActor` 没有改动；新能力都是可选接口（`IGaitActor`、`ILeadActor`、`IWarpActor`），旧实现照常工作（不能跑、不检测反方向）。
- 现有 DSL、事件、CSV 都向后兼容：旧 lines.csv（没有 tone 列）、旧 schedule.csv（没有 weight 列）照常读取。

### 16.9 B1 补丁：warp、抬头检测、自由模式（2026-11-21）

**warp 指令**（`Core/Warp.cs`，可选接口 `IWarpActor`，NpcActor 已实现）

- 语法见第 2 节 DSL 表。`onlyUnseen` 的判断：玩家主相机的前方 ±55° 视锥内、并且从头部到目标没有碰撞体挡住（她自己的身体和玩家的 Rig 不算挡）才算"看得见"；她的胸口高度和目标点的胸口高度都要在视野外。没有玩家时算"看不见"。
- 每 0.25 s 重试，最长 5 s；超时 → warning `…the player kept looking for 5 s; walking there instead` → 改成 `goto`（`face=player` 时再 `face player`）。瞬移本身失败（点位不存在、附近没有 NavMesh）也走同样的回退。
- 步骤被打断（暂停）时，如果已经在走路回退，会停下。
- 用在：`day1.story` 的 `intro_wake`（先 `warp bedroom_door`，再 `goto bed_side`）；`reactions.story` 的 `react_good_morning` 死后分支（`warp bed_side face=player onlyUnseen=false`，`player_awake` 到来时玩家还在黑屏）。
- 测试：`FakeActor` 实现了 `IWarpActor`（`Unseen`、`WarpResult` 可设；日志 `warp <id> player|point`）。

**抬头检测 `PlayerGazeProbe`**（`Runtime/PlayerGazeProbe.cs`，纯逻辑在 Core 的 `LookUpDetector`）

- NpcDirector 找到玩家相机时自动把它挂到 XR 主相机上（已有就只更新配置）。
- 相机俯仰角（由 `transform.forward` 算，向上为正）≥ `lookUpAngle`（45°）连续 `lookUpHoldSeconds`（3 s）→ `StoryBus.Raise("player:look_up")`；之后必须低于 `lookUpResetAngle`（30°）才重新计时、才能再次触发。中途低于 45° 会重新开始计时。
- 三个数在 `NpcStatsConfig` 的 **Look up** 一栏（`NpcStatsSettings.lookUpAngle / lookUpHoldSeconds / lookUpResetAngle`）。
- 用在：`d1_stars` 的 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2`（超时轻轻提醒两次，之后照常继续）。`seen.player.look_up` 也会被自动记录。注意：信号只在**开始等待之后**发出才算数；玩家在她说"Lie down with me?"之前就已经盯着天空超过 3 s 时，要先低头再抬头。

**自由模式 `mode.free`**（`StoryMode`，在 `SignalMemory.cs`）

- 只读黑板键（脚本不能写，不存档，每帧由 Director 刷新）。`true` 的条件：`FreeSession`（Farm Life / Sandbox 入口：`MenuSceneFlow` 调 `NpcDirector.ConfigureFarmSession(sandbox)` → `SetFreeSession`）**或** 剧情里 `day >= 3`（Day 3 及以后；`day` 由各天脚本写）。Day 1–2 的剧情会话是 `false`，早安 / 晚安仍写在剧情节拍里。
- `react_good_morning`、`react_good_night` 的条件从 `day >= 3` 改成 `mode.free`。校验器把 `mode.free` 当成已知读取键。

## 17. P0 收尾：调试面板、姿态 / 接物、睡眠、手表、门感应（2026-11-21）

### 17.1 信号调试面板

**编辑器窗口 FarmSide → Debug → Story Signal Panel**（Play 模式；StoryGameplay 和 SandboxGameplay 都能用）。背后是运行时组件 `StoryDebugController`（只在 Editor / Development Build 编译，NpcDirector 在 Start 时挂上，不写进场景）。

| 区 | 内容 |
|---|---|
| 正在等待 | 三层各自正在等什么（拥有身体的层在前，暂停的层标 paused）：`wait_signal` / lesson `expect` / `receive` 的模式（`A\|B` 每个分支一个按钮，通配符给默认参数 `plot_1`、`carrot`、`tea_cup`，旁边可改）、`wait_until` 条件、lead 的 `require`、`wait_player`、`wait_hour`。每个可满足项一个按钮：`seen.x` → 发对应信号，`held.x` → `item_pickup:x` / `item_drop:x`，`player_in_bed` / `player_asleep` → 睡眠信号，其他脚本键 → 直接写键，wait_player / lead → 把玩家传送到她面前，wait_hour → 拨钟。★ 标出「满足它所需的最少动作」，**Satisfy all** 一次做完。 |
| 推进 | **Skip Current Step**：能满足就执行最少动作（真的发信号，`seen.*` 会被记下），不是等待（goto / say / wait）就跳过这一步。**Auto Advance**：每个等待开始 N 秒（默认 2）后自动满足一次。**Jump To Task**：按 TaskRunner 规则中断所有层后从任务开头开始；勾 prepare 时同文件之前的 once 剧情任务记为完成、目标及之后任务写的 bool 键恢复 `var` 默认值、目标的 `when` 用最少翻转满足（Day 1 的 d1.* 串联可以前后跳）。**Send any signal**：手输任意信号。 |
| 手持物 | `held.*` 勾选框（来源：脚本条件里的 `held.*`、`item_pickup/drop` 信号、ItemCatalog、黑板现有键）。勾上 = `item_pickup:<id>`，取消 = `item_drop:<id>`。 |
| 全部信号 | 扫描 `Assets/Shicheng` 下所有 .story（测试除外），按文件 → 任务分组，每条一键发送；搜索框匹配信号 / 任务 / 节拍 / 键。剧情发出的信号（`vision:drowsy`、`sleep:request`、`bgm:*`）也能发，用来测订阅方。 |
| 日志 | 最近 50 条信号，来源 panel（面板）/ scene（场景、队友）/ system（剧情、NPC 状态、睡眠、接物），可清空。 |

**VR 面板**（只在 Editor / Development Build）：左手菜单键**长按 0.8 s** 或 **F12** 开关；浮在玩家左前方，头转开 40° 以上才跟过来。内容：正在等待、Skip、Auto 开关、等待时长 −/+、当前等待的前 4 个动作按钮、最后一次操作。按钮是 `XRSimpleInteractable`（射线 select / activate 或 poke），碰撞体是 trigger。Finale 追逐进行中（左手菜单键是重开）时长按不响应，用 F12。

**信号清单 FarmSide → Tools → Story → Export Signal Catalog** → `Docs/SignalCatalog.md`：按建议负责人（Yunfan 室内 / Zijian 室外 / Shicheng 自己）分表，每个信号的参数格式、谁在等（.story · task · 行 · 步骤）、节拍（取任务上方最近的 `# ---- D1-xx` 标题）、怎么等；第 2 节是剧情发出、需要订阅的信号。逻辑在 Core 的 `SignalCatalog` / `SignalCatalogMarkdown`（可测）。

### 17.2 姿态 pose

- 菜单 **FarmSide → Tools → Build → NPC → Add Poses To Locomotion Animator**（幂等、一步 Undo；Build Locomotion Animator 也会调用）：在 `Animations/` 按名字找 Sitting Idle / Laying Idle / Stabbing / Crying，按 Walk 管线改成 Humanoid（旋转、高度、XZ 都烘焙），加状态 Sit / Lie / Stab / Crying 和 Trigger `Sit` `Lie` `Stab` `Cry` `Stand`：Any State --Trigger--> 状态；Sit / Lie / Crying --Stand--> Idle；Stab 播完回 Idle。
- `pose sit at=dining_table`：走到点位 → `NPCMotor.SetPoseLock(true)`（不走、不转、不吃根运动）→ 0.5 s 滑到点位位置、朝向 = 蓝轴 + `sitYawOffset` / `lieYawOffset`（NpcActor 上可调，另有 `sitOffset` / `lieOffset`）→ 触发 Sit / Lie → 等 `poseEnterSeconds`。`pose stand`：触发 Stand → 等 `poseExitSeconds` → 滑回坐下前的站立点 → 解锁（重新贴到 NavMesh）。
- **N2 座位**：点位 id 出现在已摆好的 `SeatPoint.storyPointIds` 里时改走 `NpcSeatController`（不再先走到点位）：走到 approach → 背对座位 → 锁 motor → `StandToSit` + `Animator.MatchTarget` 到 seat（seat = 脚底高度的根位置，蓝轴 = 坐姿朝向 / 躺下后**脚**的方向）→ Sit 循环；起身 `SitToStand` 回 approach 再贴 NavMesh。躺 = `LieDown`（Standing Up 状态 speed −1）再融到 Lie 循环，起身 `LieUp`。椅子按名字找（`Chair_Kuri` / `Chair_Player`），没有就直接坐。追逐开始 / 瞬移 / 离场 = 立即起身。走向座位途中来了别的移动指令 = 取消入座。`PoseStep` 的超时在有座位时为 45 s；**Q3**：`pose stand` 超时 20 s，到时直接瞬间站起（`IForceStandActor`），下一步再走。seat 点离她站的 NavMesh 地面高差 > 0.5 m 时按地面高度躺 / 坐（警告一次）。开发构建日志 `[Pose]` / `[Seat]` 逐步说明走了哪条分支，以及是谁让她站起来的。菜单 `Create Seat Points`；新动画状态由 `Add Poses To Locomotion Animator` 补。（R2：椅子现路径 `Kitchen/Chair_Kuri`、`Kitchen/Chair_Player`，沙发 `LivingRoom/Furniture/Sofa_Fireplace`，挂钟 `LivingRoom/WallClock`，活板门 `Cellar/CellarHatch`；座位坐标见 StoryPoints.md「Yunfan R2 回传坐标」。）
- 姿态中任何移动指令（goto / approach / lead / 跟随）先自动站起再走；`warp` / 读档瞬移直接结束姿态。到不了点位（15 s）就原地坐下并警告。身体快照记录姿态：被反应打断后恢复，只有她还在点位 1 m 内才重新坐下。
- `anim stab` / `anim cry` 只接好 Animator（P3 用）。旧脚本的 `anim sit/lie/stand` 等同 `pose`。

### 17.3 道具挂点、hold / release、接物 receive

- 手骨挂点：第一次用到时在 Humanoid 的 RightHand / LeftHand 骨骼下生成 `HoldPoint_R` / `HoldPoint_L`（手掌中心 = 手骨到中指根 60%）。
- `hold <id>`：物品挂到挂点，按 ItemCatalog 的 `holdPosition` / `holdEuler` 摆放；挂着时关闭刚体物理、碰撞体和 XR 交互。`release` 恢复。
- **ItemCatalog**（ScriptableObject，`Resources/FarmSideItemCatalog`，菜单 **FarmSide → Tools → Build → Story → Create Item Catalog** 生成可编辑副本；没有资源时用内置默认值）：itemId → 名称片段（不区分大小写，忽略空格 / `_` / `-`，检查物体和最多 3 层父物体）、排除词、标签、手中偏移、可选预制体。默认：tea_cup（teacup / cup / mug，排除 cupboard）、kettle、hand_mirror、carrot、tomato、flower、knife。**不要求队友加组件**。
- `receive <itemId>`：她面向、注视玩家，`onAction("receive")` 给表情 / 动作留口；接收区 = 她手前 `receiveReach`（0.3 m）处、半径 `receiveRadius`（0.4 m）的球。每 0.1 s 检查被玩家（XR Origin 下的交互器）抓着的 `XRGrabInteractable`：在区内且 ItemCatalog 匹配 → `SelectExit` 强制松手（关掉 throwOnDetach）→ 挂到她手上 → 发 `gift:<itemId>`（日志来源 system）→ 步骤结束。调试面板 / 别的系统发 `gift:<itemId>` 也能结束步骤（不会有实物）。
- Day 1：泡茶 `pose sit at=dining_table` …… `receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must` …… `release` → `pose stand`；看星星 `pose lie at=stargazing_kuri` …… `pose stand`。`gift:tea` 改为 `gift:tea_cup`，由接物自动发出。

### 17.4 睡眠与醒来（SleepController）

NpcDirector 的 `sleepTransition`（默认开）在 Start 时挂 `SleepController`；规则在 Core 的 `SleepRules`（可测）。

| 收到 | 处理 |
|---|---|
| `player_in_bed` | 黑板 `bed_locked` 为 true → 发 `bed_refused`（`react_bed_refused` 心声）；22:00–06:00 或 `sleep.allowed` 为 true → 睡觉；否则发 `bed_too_early`（`react_bed_early` 心声 "I'm not sleepy yet."）。 |
| `sleep:request` | 强制睡觉（Day 1–2 睡前约束），不看时间和 bed_locked。 |
| `vision:drowsy` | 视野边缘在 25 s 内逐渐变暗（`DrowsyVignette`：贴在主相机前 0.15 m、程序生成的径向遮罩，最暗 0.85）；睡着或 `player_awake` 时消失。 |

**睡觉**：发 `sleep:start` → 闭眼（优先用菜单的 `VrEyeTransition`；不可用时自己建一个，复用场景里 ScreenFader 的材质）→ 黑屏中：GameClock 跳到下一个 08:30、黑板 `day + 1`、玩家传送到 `WakeSpawn`、停 1.5 s → **仍在黑屏时**发 `player_awake`（早安反应 / 死后早晨的 warp 在玩家看不见时完成）→ 睁眼。没有可用的转场时不带淡入淡出直接做（警告）。

`d1_bedtime`：`day < 2`（还没睡）才 `call bedtime_drowsy` 并等 `player_awake`（90 s 超时）；之后 `day` 仍 < 2 才兜底 `set day 2`。晚安时玩家已经上床睡着的情况也对。剧情需要提前睡时写 `set sleep.allowed true`（脚本里要先 `var sleep.allowed false`）。

### 17.5 手表（PlayerWristWatch）

NpcDirector 的 `wristWatch`（默认开）生成。挂在左手控制器上（与 WristTag 同一个 `FinalePlayer.FindController(Left)`），位置 `localPosition` (−0.012, 0.028, −0.135)，表盘朝向 `faceNormal`（控制器的上方偏外 30°），12 点朝 `twelveDirection`（手指方向）。只有时针，12 小时制（`HourAngle = (hour mod 12) / 12 × 360°`），随 GameClock 转。表盘下方刻名字：`PlayerIdentity.Current` = `PlayerIdentity.Provider`（留给 SunshineRegistry）→ Finale 的 `CopyRegistry.CurrentName` → 黑板 `player.name` → "Sunshine"，每秒刷新。全部运行时生成（表盘 + 12 刻度一个网格、时针一个网格、一个 TextMeshPro），unlit、无阴影、无贴图，三个 draw call。

### 17.6 门感应 NPCDoorSensor（`Assets/_Shared/Scripts/`）

- 挂在门上，`doorLeaf` = 门扇（轴心在合页上），`hingeAxis`（门扇本地，默认 up）、`openAngle`（95°）、`openSeconds` / `closeSeconds`、`range`（1.2 m，从关着时门扇中心量水平距离）、`closeDelay`（1 s）、`npcTag`（默认 "NPC"；任何 NPCMotor 都算）。
- 她进入范围 → 门朝**离她远的一侧**打开（比较两个方向开门后门扇中心离她的距离）；她离开范围 + 0.4 m 满 `closeDelay` 后关上，**只关自己打开的门**。玩家抓着门（门上任何 `XRBaseInteractable.isSelected`）时不动画，玩家动过的门以后也不会被自动关。门扇有非运动学刚体时，动画期间临时设为 kinematic。
- **追逐模式**：`NPCDoorSensor.ChaseMode = true`（追逐逻辑设置）→ 门先等 `ChaseOpenDelay`（0.8 s）再开；`NPCDoorSensor.ShouldWait(位置, 方向, out door)` 在门前（范围 + 0.3 m 内、朝门走）且门还没开到 60% 时为 true。`NPCMotor` 每帧读它（`WaitingAtDoor`），为 true 时停下脚步，所以 goto / lead / approach 都会在门前停顿。事件 `NPCDoorSensor.Opening(door, npc)` 可用来放开门音效。
- 门扇不能用 NavMeshObstacle 挖掉门洞的 NavMesh。给 Yunfan 的配置步骤见 TODO_Shicheng.md。
- **她过门（N1，普通模式，`Scripts/NPC/NpcDoorGate.cs` + `NpcDoorOpener.cs`，不改 _Shared）**：路径经过门（0.8 m 内、在她前方）且路径剩余距离 ≤ D_open（`max(tuning.doorPreOpenDistance 2 m, 速度×(开门时间+0.1)+0.5)`）时，`NpcDoorOpener` 把该门 `NPCDoorSensor.range` 临时抬到 D_open（公开字段），传感器自己开门，她**不刹车**；门到身后或路径变了就还原 range。起步闸门：要出发时路径上第一扇门（≤ `doorStartGateDistance` 2.5 m）还没开始开，站着等，最多 `doorStartGateSeconds` 1 s，超时照走。旧的"门前刹停—停顿—等门—nudge / 超时"只作兜底，用于锁着的门（门扇刚体为 kinematic 且关着）和玩家抓着的门；追逐模式仍是 `ShouldWait`。开发构建每个事件一行 `[NpcDoorGate] 门名: …`。
- **瞬移统一入口（N1）**：所有 NPC 瞬移走 `NpcTeleport.Warp(pos, rot, WarpReason)`。白名单 Day1Morning、Day2Morning、EndingB、BeforeFinalRoom、DeathReset、OldDoorFlash、FinaleReset；另有四个机械原因 SaveLoad、Onstage、AppearBehind、Rebind 不报错。其他原因开发构建 LogError 但照常执行。NPCMotor 在开发构建里会对"一帧位移 > 1 m 且没走 NpcTeleport"打 warning，NavMesh 吸附把一步推得比步长多 0.4 m 以上时拒绝（防穿墙闪现）。

### 17.7 兼容性

- `INpcActor` 没改：新能力都是可选接口（`IPoseActor`、`IHoldActor`、`IReceiveActor`），FakeActor 已实现；旧身体收到 `pose` 只播 `anim`，`hold` / `receive` 只是不挂实物（receive 仍可被 `gift:<id>` 结束）。
- `NudgeWaitStep` 新增可覆盖的 `KeepWaitingAfterNudges`（默认 false）；`TaskRunner` 新增只读 `CurrentContext`、`EnterCount`；`Director` 新增 `JumpToTask`。NpcDirector 自己发出的信号仍经 GameEvents，只是先经过 `StorySignalLog` 标记来源。
- 测试：`P0WrapUpSignalTests`（27）、`P0WrapUpBodyTests`（28）、`NPCDoorSensorTests`（2，Editor 程序集，需在 Unity 里跑）。

## 18. P1-b：Day 2 与离场 / 回场（2026-11-21）

Day 2 剧情在 `Data/Scripts/day2.story`（入口 `d2_wake`，D2-01 ~ D2-08，87 句配音台词 + 13 句心声），逐节拍见 [Day2_BeatSheet.md](../Design/Day2_BeatSheet.md)。`Resources/FarmNpcContent.asset` 的 scripts 已加上 day2.story。新代码在 `Core/Stage.cs`、`Runtime/NpcActor.Stage.cs`，测试 `Tests/EditMode/P1bDay2Tests.cs`。

### 18.1 离场 offstage / 回场 onstage

```
goto cemetery
offstage                       # 到了之后，在玩家看不见时隐藏（不阻塞，后面的步骤马上继续）
...
onstage cemetery               # 在玩家看不见时瞬移到点位并恢复
goto farmhouse_door on_see=d2_spotted
```

- `offstage`：等她当前这段走路结束（MoveStatus 不是 Moving），然后请求隐藏，**步骤立即结束**。身体（`IStageActor`，NpcActor 已实现）每 0.2 s 检查一次：她的胸口不在玩家视锥（±55°、无遮挡，和 warp 同一个判断）里时才隐藏：关掉所有启用的 Renderer 和 Collider、NavMeshAgent（NPCMotor 在 agent 关闭时什么也不做），停步、站起、收标签、停台词。
- `onstage <点位>`：规则同 warp（B1）：点位**和**她（还没隐藏时）都不在玩家视野里才执行，每 0.25 s 重试；先恢复显示（只恢复之前关掉的东西，agent 重新贴到 NavMesh），再瞬移到点位。15 s 后仍被看着：隐藏中的身体**照样出现**（警告，她必须回来），在场的身体改为走过去。`onlyUnseen=false` 立即执行。没有隐藏时 = 带 15 s 上限的 warp。
- 离场期间（隐藏或正要隐藏，黑板只读键 `npc.offstage`）：
  - Director **不跑 Routine**（已在跑的中止），Reaction 只启动**不需要身体**的（任务及其 call 的任务里只有 think / set / add / reward / emit / wait / clock / if / call，或不带 else= 的等待；`Step.UsesBody`、`Director.NeedsBody`）。例：`react_bed_refused` 的心声照常出现。
  - NpcDirector：她看不到玩家（`player_out_of_sight` = true），玩家也看不到她；剧情任务不再算"共处"（anxiety 不涨）。
  - 任何移动 / 跟随 / 坐躺指令会让她在原地恢复显示并警告（脚本应该先 `onstage`）。
  - `Director.AbortAll`（Jump To Task、读档、F10 热重载）先让她回到场上；离场的节拍自己会再次离场（D2-07 开头 `if !npc.offstage` → 走到墓地再 offstage）。
- 存档不记离场状态（读档后从任务开头重来，见上一条）。

### 18.2 走路时的视线分支 on_see=

- `goto <点位> on_see=<任务>`、`approach player [距离] on_see=<任务>`：每帧（含开始那一刻）看黑板 `player_out_of_sight`（NPC 状态的视野：身体前方 110°、15 m、视线无遮挡，NpcStatsConfig visionAngle / visionRange）。一看到玩家：停步，`call` 该任务，**本步结束**；任务返回后脚本继续下一行（一般用任务里写的键跳过剩下的路线）。隐藏时永远看不到；没有视野数据（键不存在）也算看不到。
- 玩家在哪里由被调用的任务自己判断：书房 / 卧室用 StoryZones 的 `player.in.study` / `player.in.bedroom`，床用 `player_in_bed`，其他都算"走廊或卧室外"。
- 校验：on_see 的任务必须存在（同 call）。
- 调试：黑板只读键 `debug.sees_player` = true 算一次"看见"（用掉后自动变回 false）。

### 18.3 视线回应 wait_gaze

- 等玩家看向她：她的头（Humanoid Head 骨骼）和玩家视线中心的夹角 ≤ `angle`（默认 20°）并持续 `hold`（默认 0.5 s）。timeout / else / nudges 同 wait_signal；不带 else 时超时就继续。
- 壁炉长谈的沉默写成 `wait 5` + `wait_gaze timeout=5`：5–10 s，玩家看向她就提前结束。
- 身体通过可选接口 `IGazeActor.PlayerGazeAngle`（NpcActor 已实现；隐藏时 180°）。没有时直接完成（警告一次）。

### 18.4 其他

- `lead … missing=<lineId>`：因为 `require=` 不满足而停下时说这句（没写就用 else=）；落后时仍说 else=。D2-03："We'll need both! Don't forget the other one~"。
- `sleep.hold`（脚本键，day2.story 声明）：为 true 时玩家上床**不入睡**，也没有拒绝提示（`SleepDecision.Held`）；`sleep:request` 照常入睡。D2-08 她回来时设为 true，她看过玩家后设回 false，再走 0.4 睡前约束。
- `react_bed_refused`、`react_bed_early` 改为 `interrupt=story`（只有心声，不用身体）：Day 1–2 一直有剧情任务在跑，否则点床时不会有心声。
- 新增 / 改用的信号见 [SignalCatalog.md](../SignalCatalog.md)：Day 2 等待的 `harvested:*`、`chopped:*`、`pot_added:*`、`stirred:pot`、`washed:plate_1|2`、`served:plate_1|2`、`candle_lit:*`、`fireplace_lit`、`radio_on`、`clue:*`、`safe_open`；发出的 `bgm:fireside`、`radio:switch`、`bed:locked` / `bed:unlocked`、`sfx:front_door`（**新增**：总脉络没有信号名）。

### 18.5 调试面板

- 「正在等待」新增两类：`Sight`（带 on_see 的 goto / approach）——按钮「she sees you」「she sees you outside the rooms (hallway)」「she sees you in the study / basement / bedroom」（先发对应的 `enter:` / `exit:`，再强制看见一次）；**不加入 Satisfy**（没被看到也是合法结果，Auto Advance 不会替你触发）。`Gaze`（wait_gaze）——把玩家传送到她面前并面向她。按钮可以串联（`WaitAction.Then`）。
- `player.in.<zone>` 条件现在映射到 `enter:<zone>` / `exit:<zone>` 信号（D2-07 的 `wait_until player.in.study` 一键满足）。
- **Jump To Task**（prepare）：除了同文件之前的 once 剧情任务，**更早加载的文件**里的 once 剧情任务也记为完成（跳进 Day 2 以后不会重播 Day 1）。Day 2 的 `d2_wake`、`d2_fireside`、`d2_investigate`、`d2_return` 开头会把 `day` 兜底设为 2。

## 19. R1：节奏改版——自由时间、找人、途经点、时钟规则（2026-11-21）

设计见 [Pacing_Plan.md](../Design/Pacing_Plan.md)，进度和决策见 [Progress_R1.md](../_Archive/Progress_R1.md)。新代码在 `Core/FreeTime.cs`（`ClockWindow`、`FreeTimeStep`、`SeekStep`），测试 `Tests/EditMode/R1PacingTests.cs`。

### 19.1 时钟规则（Fixed 与 Flow 混合）

- 剧情节拍 **Fixed**：故事任务默认 `time=frozen`，时钟停在节拍的名义时刻（开头 `clock jump`）。
- D1–2 自由时间 **Flow** 为 1 游戏分钟/秒；R2-P1 的观星窗口为 2。day2.story 交给 D3 时仍为 1，D3-01 目标为 3。
- **流动窗口 `ClockWindow`**：`free_time` 或 `clock flow <mps> until=<h>` 在当前任务的 runner 上开一个窗口。窗口流动时 Director 不为这个故事任务冻结时钟（`ClockFreezer`），StoryClock 每帧保持 GameClock 以窗口速度流动（跳转的平滑过渡结束后才开始）。进度按游戏小时累计（没有 GameClock 时按现实秒），到 `to` / `until` 时窗口"到点"，时钟停在那里。窗口在暂停时保留（反应插入期间时间照走），任务结束 / 中止（Jump To Task、读档、热重载）时丢弃。
- **提前结束不追赶**：下一个节拍用 `clock jump <名义时刻> 3` 平滑跳过去；如果已经在那个时刻（到点出口多走了一帧），跳转被跳过（见上表 `clock jump`）。
- 调试面板的 Clock rule 一行显示 `FLOW window <id> m:ss left (→ HH:MM)`。

### 19.2 自由时间块 `free_time`

```
free_time d1_afternoon from=14.5 to=17.5 at=sheep_fence act=tend_sheep on_contact=d1_afternoon_found on_timeout=d1_afternoon_invite
set d1.afternoon_done true
```

- **进入**：时钟不在 `from` 时平滑跳过去（`blend=`，默认 3 s；已经在 `from` 或刚过不超过 2 小时就从当前时刻算起）→ 以 1 分钟/秒流动 → 她走到 `at`，到达后做 `act`（头顶标签一直显示，可选 `pose=sit|lie`）。黑板只读键 `free.active` = 块 id（没有块时为空字符串）。
- **出口 1：接触**——满足任一：
  - 玩家在 `contact=`（默认 2.5）m 内，且被她看见（状态系统视野：110°、15 m、无遮挡）持续 `seen=`（默认 1）s。**只在她到了自己的位置之后、且玩家这一块里至少离开过 contact + 1.5 m 一次**才算（开场那句是面对面说的，不能立刻结束）；玩家在 `no_contact_in=<zoneId>` 区域里时不算（D2 下午：进书房 = 硬闯，不是找到她）。
  - 信号 `npc:click`（玩家点击她；#005 点击入口还没做，调试面板可发）。
  - 调试请求 `free.request = "contact"`。
  → 她停下、面向玩家，窗口关闭（时钟在当前时刻重新 Fixed），`call on_contact`。
- **出口 2：到点**——时钟到 `to`（或调试请求 `free.request = "timeout"`：时钟 1 s 跳到 `to`）→ 窗口关闭（时钟停在 `to`），她 `seek` 玩家（走路，2.5 m 停下，不看视线，不传送），面向玩家，`call on_timeout`。
- 两个出口之后都继续 `free_time` 的下一行（一般是 `set <块>_done true`），然后进入同一个下一节拍。
- **期间**：Story 层一直持有她（Routine 不接管）；`interrupt=story` 的反应可以插入（手镜、书房心声），结束后块继续（不重新跳时间，她走回 `at`）；不改 `day`、不碰任何 d1.* / d2.* 键（不会误启动 Day 3）；所有信号照常记录（`seen.*` / `held.*`），所以自由时间里提前完成的事（例如收获）后面的节拍能识别。
- 校验：`at` 是点位、`on_contact` / `on_timeout` 必须是已有任务；`npc:click` 列入 SignalCatalog。

### 19.3 找人 `seek player`

- `Approach(player, 2.5)`：NpcActor 每 0.3 s 重新取玩家位置；到 2.5 m（+0.3 m 容差）内或身体报告到达 → 停下、面向玩家。走路档（`TODO jog`：等 #010 的 Jog 档）；步态在步骤结束后恢复。15 s 不可达就放弃（警告）。不看视线（不同于 `approach … on_see=`）。

### 19.4 途经点 `lead … via`

- 行为点（默认）：到点停下、面向玩家、等玩家走到 near 内。
- 途经点（`via`）：前进阶段她离点位水平 1.5 m 内（`IWaypointActor.DistanceToPoint`，NpcActor 已实现）或身体报告到达就结束本步，**不调用 StopMoving、不转身**，下一段 `lead` / `goto` 直接接手。落后 / 回追规则不变。真正的"不减速"还取决于 NavMeshAgent 收到新目标时的表现（#009 StopAtPoint）。
- Day 1：`lead sheep_fence`（行为点）→ `lead farm_junction via` → `lead farm_field`。

### 19.5 书房心声与硬闯（reactions.story）

| 反应 | 条件 | 行为 |
|---|---|---|
| `react_study_private` | `on=enter:study`，`!mode.free and !d2.fireside_done and free.active != "d2_afternoon"`，冷却 60 s | 心声 `L_r_think_study_private` "Walking into someone else's room doesn't feel right."（Day 1 全天、Day 2 晚上之前） |
| `react_study_resting` | `on=enter:study`，`free.active == "d2_afternoon"`，冷却 60 s | 心声 `L_r_think_study_resting` "She's resting in there. Better not disturb her."；3 s 后玩家还在书房 → `study_walk_out` |
| `react_study_intrude` | `free.active == "d2_afternoon" and player.in.study`，冷却 10 s | 60 s 内再次进去：不再心声，3 s 后还在里面就 `study_walk_out` |
| `study_walk_out`（只能 call） | — | 她在书桌前坐着（`pose sit at=study_room`）`L_r_study_need` "Hm? Did you need something?" → detection +10、不加 suspicion → 起身 `lead living_room`（else / catchup = `L_r_study_this_way` "Come on, this way~"）→ `L_r_study_rest` "I'll rest a little longer. Make yourself at home."；反应结束后自由时间继续，她回书房 |

- 都是 `interrupt=story`（和 `react_bed_refused` 一样：Day 1–2 一直有剧情任务在跑）；心声只占她的身体 0.3–1.5 s。
- D2-06 起（`d2.fireside_done`）不再触发：深夜调查要进书房。自由模式（Day 3+、Farm Life）不触发。
- **Q2 物理禁入**（`StudyEntryBlocker` + `StudyGate`）：Day 1 全天、Day 2 拿到书房钥匙之前（`seen.item_pickup.study_key`，或保险箱已开 `seen.task_done.safe_opened`），玩家身体进不了书房：①门洞处运行时实心盒子（宽 = 门宽 + 0.4、高 2.2、厚 0.3，忽略她所有碰撞体，不进 NavMesh）；②传送：所有 XRI 传送交互物挂了选择过滤器，落点在 `study` 区域内就判无效（无提示）；③头进了 `study` 区域 = 0.3 s 淡黑，把 rig 移到门外 1.0 m，再淡入（不加新台词，沿用上面的反应；所以硬闯只剩探身这一种，来不及走完 `study_walk_out`）；④门板 / 暗门本来就是 kinematic + 抓取关闭，直到 Yunfan 的 KeyLock / Reveal 放开。Day 3 起不启用。`sleep.allowed` 只管床（SleepController），与书房无关；`d2.study_blocked`（壁炉谈话）只剩「走近门时出心声」的作用。调试：Editor 菜单 `FarmSide/Tools/Debug/Unlock Study`（EditorPrefs，打包无效）。
- Day 1–2 状态系统把 detection 每帧归零（Story 阶段），硬闯的 +10 只出现在调试面板的 recent rewards 里。

### 19.6 调试面板

- 「正在等待」：自由时间显示 `free time <id>: m:ss left (→ HH:MM)`，按钮 **end free time early (she is found)**（= 接触；Auto Advance 用它）、**jump to HH:MM (time-out, she comes)**、**npc:click**。到点后找人阶段 = 把玩家传送到她面前。
- Signal Panel 的 Advance 区：自由时间期间多一行剩余时间和两个按钮（`StoryDebugController.EndFreeTime(timeout)` → `Director.RequestFreeTimeEnd`）。
- **Jump To Task** 可以直接跳到 `d1_afternoon`、`d2_morning`、`d2_afternoon`（它们是普通的 once 剧情任务）。
