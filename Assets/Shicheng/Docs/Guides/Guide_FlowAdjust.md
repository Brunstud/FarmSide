# 流程调整说明（Guide_FlowAdjust）

给负责人自己看的"调流程时该改哪里"速查。核对基线：分支 `feature/npc`，HEAD `118b05f`（2026-11-22）。

**约定**

- 路径一律相对 `Assets/Shicheng/`（带 `../` 的除外）；`文件:行号` 取自上述 HEAD，之后有改动请以符号名为准重新搜索。
- 菜单名、字段名、信号名都在代码里核对过；查不到或无法静态确认的，在句末标 **【未核实】**，不要当事实用。
- 本文只是指路，不改任何代码；设计依据见 `Docs/D3/Decisions.md`（D-01～D-22）。

**先记住四个会坑人的事实**

1. **`Data/NpcStatsConfig.asset` 里已经序列化了整个 `chase:` 块**（asset 第 112–158 行），所以改 `ChaseLogic.cs` 里的字段默认值**不会生效**，必须改 asset（Inspector 或直接改文本）。`social:` 块目前**不在** asset 里，用的是 `SocialLogic.cs` 的代码默认值；在 Inspector 里改过一次并保存后才会被序列化进 asset。
2. **Sandbox 的相位是 `Settled`，不是 `Free`**（`Story/Runtime/NpcDirector.cs:477-482`：`freeSession → Settled`）。危险茶、正门警报、追逐战 1、地下室、Control 数值（Settled 下每帧被强制成 0，`Story/Core/NpcState.cs:802-808`）都**只在正式剧情模式（StoryGameplay）且 `day ≥ 3` 时生效**。Sandbox 里只能测找人 / 委托（面板勾 On）和追逐核心本身。
3. **主菜单上没有 Sandbox 按钮**（`Menu/Runtime/MenuButton.cs:12`：`Start, Settings, Credits, Quit, Back, ToggleCreditsPause, FarmLife`）。进入方式见 §4。
4. **"Register Scripts" 菜单的真名是 `Register Day 3 Scripts`**，而且只注册 `D3Setup.cs:22` 数组里列出的三个文件（`d3_main / d3_tea / d3_social`）。新增 .story 文件必须先把文件名加进那个数组。

---

## 1. 流程地图

| 阶段 | .story 文件与任务 id（按文件顺序即为推进顺序） | 协调器 / 关键代码 | 关键参数所在位置 |
|---|---|---|---|
| **Day 1** | `Story/Data/Scripts/day1.story`：`intro_wake`(:55) → `d1_dress`(:82) → `d1_chores`(:114) → `d1_walk`(:175) → `d1_field`(:200) → `d1_afternoon`(:229，内含 `free_time d1_afternoon from=14.5 to=17.5` :236) → `d1_tea`(:264) → `d1_graves`(:321) → `d1_stars`(:349，`clock flow until=3` :366) → `d1_goodnight`(:390) → `d1_bedtime`(:409)。反应：`d1_light_thanks`(:104)、`d1_hand_mirror`(:158)；routine：`d1_afternoon_found/_invite`(:241/:250) | `Story/Core/Director.cs`、`TaskRunner.cs`、`StoryClock.cs`、`FreeTime.cs`；睡眠转场 `Story/Runtime/SleepController.cs`，规则 `Story/Core/SleepRules.cs`、`Bedtime.cs` | 时刻：.story 里的 `clock jump <时> [blend]`（:56/:115/:176/:201/:266/:322/:350/:393）与 `free_time`；Day 1–2 床规则 `SleepRules.BedtimeHour=22 / NightEndHour=6`（`SleepRules.cs:38-39`）；睡前计时 `NpcStatsConfig.asset` 的 `bedtimeDrowsySeconds/bedtimeSleepSeconds`（:108/:109） |
| **Day 2** | `day2.story`：`d2_wake`(:49) → `d2_morning`(:79，`free_time d2_morning from=8.5 to=10.5` :80) → `d2_sheep`(:103) → `d2_harvest`(:138) → `d2_lunch`(:177) → `d2_afternoon`(:243，`free_time d2_afternoon from=12 to=18` :248) → `d2_fireside`(:276) → `d2_leave`(:395) → `d2_investigate`(:421) → `d2_return`(:488，睡后 `day=3`) | 同上 | 同上；午餐后 `clock jump 12 3`(:227)、下午结束 `clock jump 18`(:280) |
| **Day 3 自由模式** | `reactions.story`（`react_*`，全局反应）；`d3_social.story`：`d3_social_find`(:73) / `d3_social_check`(:80) / `d3_social_hold`(:87) / `d3_hm`(:92)；日常活动表 `Data/activities.csv`（`schedule.csv` 是遗留表，文件首行注释写明） | `Story/Runtime/SocialCoordinator.cs`（找人/查看/尾随/委托）、`TaskBoardView.cs`、`Core/SocialLogic.cs`、`Core/DailyRoutine.cs`（DailyPlanner）、`NpcDirector.ObserveDay`(:534)、`Core/DayService.cs`、`Runtime/SleepController.cs`、`Core/NpcState.cs`（8 项状态、detection→Control） | 时钟 `NpcStatsConfig.asset: freeClockMinPerSec`(:107，=3 游戏分/真实秒；`StoryClock.DefaultFlowMinutesPerSecond` `StoryClock.cs:50`)；`DayService.DayStartHour=8`(`DayService.cs:19`)；睡眠窗口 `SleepRules.FreeSleepFrom/FreeSleepUntil`(`SleepRules.cs:43/45`，18:00–05:00)；Control/Detection `NpcStatsSettings`（`NpcState.cs:211-219`）；找人/查看/尾随/板 `SocialSettings`（`SocialLogic.cs:13-51`） |
| **危险茶** | `d3_tea.story`：`d3_tea_run`(:21) | `Runtime/MainLineCoordinator.cs`：`OnControlMax`(:186) → `StartTea`(:198) → `OnOffer`(:212) → `OnAccepted`(:253) / `OnExpired`(:268)；阶段机 `Core/MainLine.cs` 的 `TeaFlow`(:30)；`Runtime/DangerousTeaCup.cs`；触发 `NpcState.cs:812-818`（Control ≥ 100 发 `control_max`） | 递杯 30 s = `TeaFlow.DefaultOfferSeconds`(`MainLine.cs:32`，**常量，不在 asset**)；制茶 6 s = `d3_tea.story:24` 的 `act make_tea 6`；杯/刀 = `Resources/FarmSideItemCatalog.asset` 的 `tea_cup` / `knife` |
| **主线（保险丝 → 供电 → 正门钥匙）** | `d3_main.story`：`d3_fuse`(:28，`on=fuse_installed|task_done:restore_power`)、`d3_gate_key`(:33)、`d3_old_key`(:38)（都是 reaction，只写黑板 `d3.fuse/d3.gate_key/d3.old_key`） | `MainLineCoordinator`（每帧写 `d3.active`，:95-96） | 无数值参数；顺序由信号链决定（D-13） |
| **追逐战 1（正门警报）** | `d3_main.story`：`d3_chase1_go`(:46) | `MainLineCoordinator.OnGateOpenFront`(:279)、`OnChase1Reset`(:321)、`TickRestart`(:328)；规则 `Core/MainLine.cs` 的 `MainLineLogic`(:129)；追逐核心 `Core/ChaseTask.cs`、`Core/ChaseLogic.cs`、`Runtime/ChaseWorld.cs`、`Runtime/ChaseShouts.cs`、`Runtime/NpcEyeGlow.cs`；死亡 `Identity/DeathCoordinator.cs` | `NpcStatsConfig.asset: chase:`(:112-158)；回厨房停 3 s = `d3_main.story:49` 的 `wait 3`；喊叫 8–15 s = `ChaseShoutRules.MinSeconds/MaxSeconds`(`MainLine.cs:225-226`) |
| **地下室演出** | `d3_main.story`：`d3_basement`(:72) + `L_d3_base_0/1/2` | `MainLineCoordinator.OnGateUnlocked`(:337)（信号 `finale:gate_unlocked`，由 `Finale/Runtime/EntryGate.cs:12` 定义） | 站位点 `basement_entrance`、`ending_b_kuri_wait`（`StoryPointsSetup.cs:25-54`）；台词档由 Anxiety 分 `<34 / ≤66 / 其余`（`d3_main.story:81-89`） |
| **Finale** | 无 .story；入场信号 `story:finale_enter` | `Finale/Runtime/FinaleController.cs`（`SignalEnter` :27）；农场侧放手 `MainLineCoordinator.OnFinaleEnter`(:354)；死亡重试在 `FinaleController`（`DeathCoordinator.cs:37` 注释） | Finale 内部数值在 `Finale/Runtime/FinaleConfig.cs` **【未核实】**（本次按规则未打开 Finale 文档与配置） |

---

## 2. 常见调整配方

### 配方 1：改一句台词（行 ID 稳定、tone、TTS 导出）

- **改哪里**：台词定义在 .story 里的 `line <ID> "文字" tone="..."`（如 `d3_tea.story:18`），或在 `say <ID> "文字" tone="..."` 的内联形式；反应类台词在 `Data/lines.csv`（表头 `id,speaker,text,audio,note,tone`，`LineTable.cs:30` 注释）。`think` 台词是玩家心声（speaker `player_voice`，不配音，`LineTable.cs:39/43`）。
- **怎么改**：只改引号里的文字和 `tone`，**ID 不动**（ID 就是配音文件名，规则 `LineTable.IsValidId` `LineTable.cs:49`：字母/数字/下划线，字母或下划线开头）。
  ```
  # d3_tea.story:18  改前
  line L_d3_tea_offer "[joy]You look tired, Sunshine. I made you some tea." tone="sweet, soft"   # 你看起来累了……
  # 改后（ID 不变，中文注释同步）
  line L_d3_tea_offer "[joy]You look exhausted, Sunshine. Here, tea." tone="soft, a little too sweet"   # 你看起来累坏了……来，喝茶。
  ```
  `tone` 里不能有 `[` `]`（`StoryParser.cs:1078`，会变成 `[tone]` 提示），不能为空（`:1072`）；`[joy]` 这类标签在文字里。
- **怎么验证**：菜单 `FarmSide/Tools/Validation/Story/Validate All Scripts`（`StoryMenus.cs:83`）→ 已配过音的行会出现警告 "changed after the TTS export … 需要重新生成"（`Core/Voice.cs:237`）；重新导出 `FarmSide/Tools/Build/Story/Export TTS Script`（`StoryVoiceTools.cs:122`）→ 生成 `Story/Data/Export/tts_export.csv / .txt / tts_manifest.json`（先清空该目录旧文件，`StoryVoiceTools.cs:12-19` 注释）→ 用外部 TTS 按 `<ID>.wav|.mp3` 命名放进 `Story/Resources/StoryAudio/`（`Voice.cs:16-17`）→ 再 Validate。
- **常见坑**：①没有 ID 的草稿台词 `say "text"` 不能配音，只给警告（`StoryParser.cs:1133`）；②改 ID = 配音文件对不上，别改；③追逐喊叫是固定 3 档 × 3 句 `L_d3_shout_<档>_<n>`（`ChaseShoutRules.LineId` `MainLine.cs:236`），委托台词是每类 `L_d3_post_<类>_1/2` + `L_d3_done_<类>`，数量被 `FlowLintTests.EveryLineTheCoordinatorsBuildExists`(`Tests/EditMode/FlowLintTests.cs:187`) 锁死，改数量要同步改代码和测试；④台词文字改了，hash 对不上就算"需重配"，只改标点也会触发；⑤`d3_social.story` 里的台词被 `D3DSocialTests.TheSocialLinesAreEnglishWithATone`（`Tests/EditMode/D3DSocialTests.cs:320-346`）约束：ID 以 `L_d3_` 开头、必须有非空 `tone`、**不能含中文字符**（中文只能放 `#` 注释里）、有配音的行**文字两两不重复**、总数 ≥ 40，并且 `"Oh! There you are, Sunshine."`、`"Could you not...? For me?"` 这两句的文字和 `L_d3_hm` 的 tone `"curious, wary"` 被逐字断言，改这三处要同步改测试。

### 配方 2：增删 / 调整一个节拍

- **改哪里**：对应 .story 里的一个 `task … end` 块。Day 1/2 是**线性链**：每个任务的 `when` 引用上一个任务写的黑板标志（例 `d1_field once when d1.walk_done and !d1.field_done`，`day1.story:200`）。文件内的**书写顺序就是 Jump 面板的"前面算完成、后面重置"的顺序**（`StorySignalPanel.cs:288` 的勾选项说明）。
- **怎么改（插入一个节拍）**：
  ```
  # day1.story：在 d1_field 之后插入
  var d1.demo_done false
  task d1_demo once when d1.field_done and !d1.demo_done
    say L_d1_demo "[joy]Look at that sky." tone="light, easy"   # 看那天空。
    set d1.demo_done true
  end
  # 然后把下一个任务的 when 从 d1.field_done 改成 d1.demo_done：
  task d1_afternoon once when d1.demo_done and !d1.afternoon_done
  ```
  删除一个节拍：删块，并让下游 `when` 改接上游标志（或在上游任务末尾 `set` 被删任务原本写的标志），否则链断。Day 3 的 manual 任务（`when d3.manual`）是协调器按 id 启动的，不要删，也不要让它们自动跑（`d3.manual` 恒 false，`d3_main.story:16`）。
- **怎么验证**：Unity 自动重新导入 .story → `Validate All Scripts` → Test Runner 跑 `FlowLintTests` 与 `P0Day1Tests`/`P1bDay2Tests` → 进游戏用面板 `Jump To Task`（勾 prepare）跳到新任务（`StorySignalPanel.cs:283-288`）。
- **常见坑**：①Story 任务既没 `once` 也没 `cooldown=` 会被校验警告（`StoryValidator.cs:41`），reaction 同理（`:45`）；②新增**文件**才需要注册：把文件名加进 `D3Setup.D3Scripts`（`D3Setup.cs:22`）再跑 `FarmSide/Tools/Build/Story/Register Day 3 Scripts`（`D3Setup.cs:26`，只补缺不删）；Day 1/2 新文件如何挂进 `NpcDirector.scripts` / `FarmNpcContent.asset` 没有专用菜单 **【未核实】**；③Day 2 现有测试 `P1bDay2Tests.Day2ValidatesWithoutErrorsOrWarnings`(`P1bDay2Tests.cs:434`) 要求 Day 2 零警告；④脚本里读到从未设置的黑板键会警告（`StoryValidator.cs:89`），所以要写 `var` 或先 `set`。

### 配方 3：调整 Day 1 / Day 2 时间表与自由时间长度

- **改哪里**：没有表，时间全写在 .story 的两类命令里：`clock jump <时> [blend秒]` 和 `free_time <id> from=<时> to=<时> …`（语法 `StoryParser.cs:580-622` 与 `:943-1007`）。小数小时：`14.5` = 14:30。
- **怎么改**：
  ```
  # day2.story:248  下午自由 12:00–18:00 改成 12:00–17:00
  free_time d2_afternoon from=12 to=17 at=study_room act=rest pose=sit no_contact_in=study on_contact=d2_afternoon_found on_timeout=d2_afternoon_invite
  # 下一拍 d2_fireside 开头的 clock jump 18 (:280) 同步改 17
  clock jump 17
  ```
  真实时长 = `(to − from) × 60 ÷ 3`（流速 3 游戏分/真实秒，`NpcStatsConfig.asset:107`）：12→18 约 120 s，14.5→17.5 约 60 s。流速是全局唯一的一个数，改 `freeClockMinPerSec` 会同时改变 Day 1–2 自由时间、观星 `clock flow until=3`（`day1.story:366`）与 Day 3 自由模式。
- **怎么验证**：`Validate All Scripts`（`free_time` 要求 `to` 晚于 `from`，`StoryParser.cs:1001`；观星一类 `clock flow until=` 会估算台词时长，超出 `TalkEstimate.WarnSeconds`=110 s 警告，`Core/TalkEstimate.cs`）→ 面板 `Jump To Task` 跳 `d2_afternoon`，面板 "推进" 区会显示 Free time 剩余，并有 "End free time early" / "Jump to its end" 两个按钮（`StorySignalPanel.cs:256-265`）。
- **常见坑**：①向后跳不超过一个小阈值会被跳过（`StoryClock.cs:75` 的 R1 说明），所以 `from/to` 与下一拍 `clock jump` 必须一致；②观星晚安只在 12:00–23:30 之间才 `clock jump 23.5`（`day1.story:393` 前的 `if`），别改成会向前跳一整天的值；③BeatSheet 文档里的时刻（`Docs/Day1_BeatSheet.md`、`Day2_BeatSheet.md`）需手动同步，没有测试守护；④追逐 / 危险茶期间时钟照常流，不要把这类任务放进 `time=frozen`。

### 配方 4：改 Control 增量 / 上限与死亡规则

- **改哪里**：`Data/NpcStatsConfig.asset` → `settings`：`controlPerDiscovery: 15`（:69）、`controlCapOnDeath: 80`（:24）、`anxietyCapOnDeath: 80`（:25）、`detectionWarnAt: 50`（:68，Hm? 触发线）。字段定义与说明见 `Core/NpcState.cs:150-151`、`:211-219`。
- **怎么改**：
  ```
  # NpcStatsConfig.asset（或 Inspector：NpcStatsConfig → settings）
  controlPerDiscovery: 15   →  20      # 每次发现 +20（约 5 次到 100，原约 7 次）
  controlCapOnDeath: 80     →  70
  ```
  规则位置：发现（detection 满 100）→ `Add(Control, controlPerDiscovery)`（`NpcState.cs:789`）；`Control ≥ 100` → 发一次 `control_max`（`:812-818`，掉回 100 以下才会再发）；死亡 `ResetForIdentity`（`:628-635`）：Control/Anxiety = `min(死前, 上限)`，Detection 清零，Trust/Affection/Suspicion 保留；一次死亡只结算一次靠 `DeathGate`（`Identity/DeathCoordinator.cs:10-14`，去重窗 1 s）。"Control ≥ 100"的 100 是字面量，不是配置（`NpcState.cs:812` 与 `:635`）。
- **怎么验证**：**必须在正式模式**（Control 在 Settled 下被强制 0）：面板 "状态 State" 区拉 `control` 滑条到 100 → 触发 `control_max`；或用 "模拟死亡 Simulate death" 三个按钮（Tea / Chase1 / Finale，`StorySignalPanel.cs:404-410`），看 State 行的 `control <值>/cap <上限>`（:361）。回归测试 `D3ATimeSleepDeathTests`（`controlPerDiscovery` 用 Settings 而不是字面量，`:154`，改配置不会让它失败）。
- **常见坑**：①起始 Control 是多少未在 `NpcStatsSettings` 找到字段 **【未核实】**；②Decisions D-04/05 写的是"死前值与上限较小者、各自独立配置、初值 80"，改上限前确认你想背离 D-05；③Control 不被时间流逝和委托改变（D-04/D-19，`SocialSettings.controlReduction` 默认 0，见配方 8）。

### 配方 5：改危险茶（30 s 计时、触发条件）

- **改哪里**：计时 `Core/MainLine.cs:32` `TeaFlow.DefaultOfferSeconds = 30f`（唯一来源，协调器不覆盖 `OfferSeconds`，`MainLineCoordinator.cs:224/417` 只读）；触发门槛 `NpcState.cs:812`（Control ≥ 100）；协调器过滤规则 `MainLine.cs:161`（`OnControlMax`：结局 B / 追逐战 1 循环 / 已有茶或追逐时忽略）与 `MainLineCoordinator.cs:78`（`Formal = Phase == Free`）；脚本节拍 `d3_tea.story:21-55`。
- **怎么改**：
  ```
  // MainLine.cs:32
  public const float DefaultOfferSeconds = 30f;   →  45f
  // d3_tea.story:24   制茶时间
  act make_tea 6   →   act make_tea 10
  ```
- **怎么验证**：先跑 Test Runner（见坑 ①），然后正式模式面板 "主线 Main Line"：`Control=100` → Sleep Blocked 立刻开、她去 `kitchen_stove`、头顶 `Making tea...` → 递杯后 F1 覆盖层显示倒计时（`MainLineCoordinator.cs:417`）→ `Accept Tea` 走接受分支，或等满秒数走 `tea:expired`（加糖台词、取刀、`chase start cause=Tea from=marked`）。
- **常见坑**：①**`D3CMainLineTests` 里写死了 30**（`Tests/EditMode/D3CMainLineTests.cs:39/40/61/75/123`），改常量后要同步改这些用例；②茶流程被外部中止（读档、Jump、Follow Mode）时有看门狗会重置并 `LogWarning`（`MainLineCoordinator.cs:120-126`），测试时别以为是 bug；③结局 B 标志只看本次会话的 `Phase == EndingB`（`:87`），不读磁盘进度；④杯子是场景里名字含 `teacup/cup/mug` 的物体（`ItemCatalog.cs:76`），改 `tea_cup` 规则会让茶杯找不到、回退成占位圆柱（`MainLineCoordinator.cs:240-248`）。

### 配方 6：改追逐参数（速度档、视野、抓捕、搜索 / 巡航）

- **改哪里**：`Data/NpcStatsConfig.asset` 的 `chase:` 块（:112-158，**asset 优先于 `Core/ChaseLogic.cs:15-76` 的代码默认值**）。字段分组：
  视野 `visionRange / visionAngle / sightUpdateInterval / loseSightSeconds`；抓捕 `catchDistance / catchHoldSeconds / caughtDelay / approachStop`；搜索巡航 `lookAroundMin/Max / spinWaitSeconds / spinSecondsPerTurn / legTimeout / patrolPoints / guardPoints / estateZone`；速度档 `anxietyTierFrom[3] / tierSpeedRatio[4] / playerRefSpeed / jogClipSpeed / runClipSpeed / chaseTurnSpeedScale / chaseFastToWalkDistance`；`prepareSeconds`。
- **怎么改**：
  ```
  # 让她更容易甩掉、抓捕更严
  loseSightSeconds: 6     →  4
  catchHoldSeconds: 0.4   →  0.6
  # 想让第 2 档追得更快（档 = Anxiety 0–33 / 34–66 / 67–99 / 100）
  tierSpeedRatio: [0.75, 0.85, 0.95, 1.1]  →  [0.75, 0.9, 0.95, 1.1]
  # playerRefSpeed 用 F1 覆盖层读到的 "player m/s" 校准
  ```
- **怎么验证**：Play → 面板 "状态 State" → "追逐 Chase" 选 Tea/Chase1 → `Start Chase`（`StorySignalPanel.cs:412-422`）；按 F1 开覆盖层（`StoryDebugOverlay.cs:107`），面板同一区显示 `state / sees / unseen / catch / tier / her m/s / player m/s / in estate`（`:423-427`）。用 Anxiety 滑条切档，看 Jog/Run 与 target m/s。
- **常见坑**：⓪asset 的 `chase:` 块**缺少** `spinWaitSeconds` 和 `spinSecondsPerTurn`（grep asset 无此二字段；它们是 B 补丁之后新增的，`ChaseLogic.cs:45-47`），这两个现在取代码默认值 8 s / 3 s；想改要先在 Inspector 里保存一次 asset 把它们序列化出来，或直接改代码默认值；①asset 里还留着已删除的 `searchRadius / searchPointsMin/Max / searchSeconds`（asset :124-127），代码已不读，别以为还有随机局搜；②`approachStop` 必须小于 `catchDistance`（`ChaseLogic.cs:34` 注释）；③`patrolPoints` 里没摆放 / 不可达的点会被跳过并警告一次；`maze_entrance`、`maze_return_gate` 在 F1 审计时 configured=0（引自 `Docs/D3/Handoff.md` F1 ④，现状 **【未核实】**）；④`D3BChaseTests` 对档位用显式参数（`D3BChaseTests.cs:106`），改 asset 不会让它失败，改代码默认值也不影响 asset；⑤"伏击 / 重入搜索 / 压迫 / 噪声"当前没有实现（Handoff B 已知限制）。

### 配方 7：改找人 / 查看间隔与尾随概率

- **改哪里**：`Core/SocialLogic.cs` 的 `SocialSettings`（:13-51），Inspector 路径 `NpcStatsConfig → settings → social`（`NpcState.cs:308`）：`findMaxSeconds=240`、`findMinSeconds=90`（亲密度 0→100 线性）、`checkMaxSeconds=150`、`checkMinSeconds=30`、`jitter=0.25`、`closeAffection=67`、`findGiveUpSeconds=60`、`checkDistance=5`、`checkRemarkChance=0.6`、`stalkChance60=0.30`、`stalkChance80=0.60`、`stalkMinDistance/MaxDistance=3/5`、`stalkSeenSeconds=1`、`stalkNoticeRange=12`、`stalkMaxSeconds=25`、`stalkAngleMargin=25`。
- **怎么改**：asset 里还没有 `social:` 块，二选一：①在 Inspector 里改并保存（会把整个块序列化进 asset，之后代码默认值不再生效）；②直接改默认值 `SocialLogic.cs:16/29`：
  ```
  public float findMaxSeconds = 240f;  →  180f
  public float stalkChance60  = 0.30f; →  0.50f
  ```
  尾随的 Control 档位边界 60 / 80 是字面量（`SocialLogic.cs:113-118`）。
- **怎么验证**：面板 "找人 / 委托 Day 3 Social" 区（`StorySignalPanel.cs:465-490`）：Sandbox 先勾 "Day3 Social: On"；`Find now / Check now / Stalk now`；F1 覆盖层有两个计时器的剩余秒数（Handoff D：F1 加一行）。Stalk 要先把 Control 滑条拉到 60–99。
- **常见坑**：①计时器只在 `Phase == Free` 或 Sandbox 面板开关为 On 时走，Story / 反应 / 追逐 / 茶 / SleepBlocked / 她睡 / 玩家睡 / 离场时暂停（Handoff D 4②）；②尾随起点在玩家视野里 1 s 后会"被看到"圆场，所以测试要从背后触发；③`D3DSocialTests` 里的板用显式参数，改默认值不会失败，但 Decisions D-17 的 90–240 / 30–150 是设计要求，背离请记录。

### 配方 8：增加一类委托、改任务板容量 / 奖励

- **改哪里**：①`Core/SocialLogic.cs`：枚举 `CommissionKind`(:165)、表 `CommissionCatalog.All`(:204)，每行 `(Kind, id, 完成信号模式, 面板信号, 板上标签)`；②`Data/Scripts/d3_social.story`：每类 2 句发布台词 `L_d3_post_<id>_1/_2` + 1 句完成台词 `L_d3_done_<id>`（命名由 `SocialCoordinator.cs:344/476` 拼出）；③`Data/rewards.csv`（可选，玩家自己做家务的 +1，表头 `signal,affection,trust,suspicion,once,note`）；④信号登记（配方 11）。容量与奖励 = `SocialSettings`：`boardCapacity=5`（运行时被夹在 1–5，`SocialCoordinator.cs:135`）、`maxActive=3`、`postChance=1`、`affectionMin/Max=2/4`、`trustFastSeconds=180`、`trustSlowSeconds=600`、`controlReduction=0`、`boardClearHour=8`（`SocialLogic.cs:41-51`）。
- **怎么改**（加"挤牛奶"）：
  ```csharp
  // SocialLogic.cs:165   枚举只能追加在末尾（All[(int)kind] 按下标取，:218）
  public enum CommissionKind { Water, Sweep, Tea, Dish, Harvest, FeedSheep, Milk }
  // SocialLogic.cs:204 表末尾追加
  new CommissionDef(CommissionKind.Milk, "milk", "milked:*", "milked:cow_1", "Milk the cow"),
  ```
  ```
  # d3_social.story 追加（ID 前缀必须是 L_d3_post_milk_ / L_d3_done_milk）
  line L_d3_post_milk_1 "[joy]Could you milk the cow for me?" tone="warm, asking"   # 能帮我挤牛奶吗？
  line L_d3_post_milk_2 "[fun]The cow looks ready for milking!" tone="playful, light"   # 奶牛好像该挤奶了！
  line L_d3_done_milk "[joy]Fresh milk, thank you!" tone="bright, grateful"   # 新鲜牛奶，谢谢！
  ```
  再把 `milked:*` 登记进 `SignalCatalog.AddedSignals`（配方 11）。
- **怎么验证**：Test Runner 的 `FlowLintTests.EveryLineTheCoordinatorsBuildExists`（`FlowLintTests.cs:187`，自动遍历 `CommissionCatalog.All`）和 `EverySignalTheScriptsUseIsRegistered`；面板 "Post commission" 下拉会自动出现新类，完成按钮也自动出现（`StorySignalPanel.cs:478-489`）；板上显示由 `TaskBoardView.Show`(`Runtime/TaskBoardView.cs:19`)。
- **常见坑**：①枚举顺序必须与 `All` 数组一致，否则 `Of(kind)` 取错；新类还必须满足 `D3DSocialTests.EveryKindIsCompletedBySignalsThatExist`（`D3DSocialTests.cs:92-99`：面板信号必须匹配完成模式）与 `TheSocialLinesAreEnglishWithATone`（`:320-346`：每类至少 1 句发布 + 1 句完成台词，英文 + tone + 文字不重复）；板容量测试用 `All.Take(5)` / "只放得下 5 条"（`:131/:185`），加到 7 类不会让它失败；②D-19 初始池里的"挤牛奶 / 耕地"目前没有现成完成信号，Zijian 的 `fed:<动物>`、`watered:*` 等发射点在其代码中未找到（Handoff D 5），完成靠面板模拟；③"生成权重"没做，是均匀随机（Handoff D 6）；④完成奖励在 `rewards.csv` 的 +1 之外**另加**（Handoff D 7）；⑤板的美术是最简 TMP 板（`Add Task Board` 菜单 `FarmSide/Tools/Build/Story/Add Task Board`，`TaskBoardSetup.cs:27/30`，需要先摆好并 Confirm `task_board` 点）。

### 配方 9：增加 StoryPoint / Zone 并摆放

- **改哪里**（三条路，按用途选）：
  - **追逐 / 其他补缺点**（推荐）：加进 `Scripts/Editor/StoryPointsSetup.cs` 的 `ChasePoints`(:63)；文档加一行到 `Docs/StoryPoints.md` 的 "NPCNavigation" 表（参考 `guard_maze_exit` 行 :49）。
  - **主清单点**：改 `StoryPointsSetup.Points`(:25)；必须同步 `Docs/StoryMasterOutline.md` §13 与 `Docs/StoryPoints.md` 的 `POINTS` 块（两份必须逐字一致，`StoryPointsSetupTests.OutlineSection13AndStoryPointsMdAreIdentical`），并把 `StoryPointsSetupTests.cs:38` 的 `29` 改掉，表格 6 列、状态列写 `保留`。
  - **Zone**：加进 `Core/StoryZones.cs:50` 的 `StoryZoneCatalog.Defaults`，并同步两份文档的 `ZONES` 块（`P1aPatchTests.cs:278` 校验一致）；"estate" 是特例，不在 Defaults，由 `StoryZonesSetup.EstateZoneId` 管（`StoryZonesSetup.cs:34`）。
- **怎么改**（加点 `lantern_hook`）：
  ```csharp
  // StoryPointsSetup.cs:63 ChasePoints 末尾
  (Navigation, "lantern_hook", "patrol / story: lantern by the barn"),
  ```
  然后菜单：`FarmSide/Tools/Build/NPC/Add Chase Story Points (fill missing)`（`StoryPointsSetup.cs:17`，只补缺，不动已有）→ 在 `Shicheng_NPC` 场景里 `StoryPoints/NPCNavigation/lantern_hook` 出现在 (0,0,0)，手摆到 NavMesh 上、蓝轴朝向 → 选中 → `FarmSide/Tools/Build/NPC/Confirm Selected Story Points`（:16）→ 保存场景。Zone：`FarmSide/Tools/Build/NPC/Setup Story Zones` → 调盒子（需要多盒用 `Add Box To Selected Story Zone`）→ `Confirm Selected Story Zones` → 保存。
  在脚本里用：`goto lantern_hook`；想让追逐巡航也用，把它加进 asset 的 `chase.patrolPoints`。
- **怎么验证**：`FarmSide/Tools/Validation/Story/Validate Story Points`（:15）、`Validate Story Zones`（`StoryZonesSetup.cs:28`）——需要 `Shicheng_NPC` 场景已打开（`StoryZonesSetup.cs:290` 的提示）；`Validate All Scripts` 用打开场景里的 NPCPoint 检查脚本中的点名（`StoryMenus.cs:90`，跳过提示在 `:130`）；Test Runner 的 `FlowLintTests.EveryPointTheCodeAndTablesUseIsAStoryPoint`（`:128`，从 `StoryPoints.md` 读 ID，读到 `## 复用` 为止）。
- **常见坑**：①新点停在 (0,0,0) 会被当成"未摆放"，只有 `StoryPointsSetup.Unplaced` 里的点在原点时仅提醒；②`Setup Story Points` 会**删除**已废弃 ID 的残留（`DeprecatedPoints`，`:81-88`），而 `Add Chase Story Points` 不会，所以补点请用后者；③Zone 的 `enter:<id>` / `exit:<id>` 信号只有当 ID 在 `Defaults` 里才被自动认领 owner（`SignalCatalog.cs:366-369`）；④没保存 `Shicheng_NPC` 场景 = 白摆。

### 配方 10：增加物品 itemId（ItemCatalog）

- **改哪里**：资产 `Story/Resources/FarmSideItemCatalog.asset`（`ItemCatalog.ResourceName`，`Runtime/ItemCatalog.cs:19`）；条目字段 `id / displayName / nameContains / excludeContains / tags / holdPosition / holdEuler / prefab`（:25-37）。代码 `ItemCatalog.Defaults()`（:69）**只对新建目录生效**，已有 asset 里要手加（`Handoff.md` C 补丁 ②）。
- **怎么改**：在 Inspector 里给 asset 加一项：
  ```
  id: lantern
  displayName: Lantern
  nameContains: [lantern]        # 场景物体（或其父物体）名字里的片段，小写匹配
  excludeContains: []
  prefab: （要让她拿在手里就拖一个 prefab，holdPosition/holdEuler 调手心位置）
  ```
  然后在 .story 里用 `hold lantern` / `receive lantern`（`StoryParser.cs:703/732`），黑板键 `held.lantern`（面板 "手持物 Held" 区自动列出）。想让它算"可疑物"，加到 `NpcStatsConfig` 的 `suspiciousItems`（`NpcState.cs:196`，`SuspiciousEntry(id, suspicion, fromDay)`）。
- **怎么验证**：`FarmSide/Tools/Validation/Story/Validate Item Catalog`（`ItemCatalogMenu.cs:24/63`）：报重复 ID、无规则条目、`tea_cup/knife` 无 prefab、两把钥匙无规则；`FlowLintTests.EveryItemIdIsInTheShippedItemCatalog`（`:162`）读的是这个 asset 文本，**ID 不在 asset 里就会失败**。需要重新生成默认条目可跑 `FarmSide/Tools/Build/Story/Create Item Catalog`（`ItemCatalogMenu.cs:23/26`，只补缺默认项）。
- **常见坑**：①物品 ID 要小写 + 下划线（`StoryParser.cs:743` 会警告，因为会变成 `gift:<id>` / `held.<id>`）；②`nameContains` 太宽（如 `cup`）会误匹配 `cupboard`，用 `excludeContains` 排除（`tea_cup` 已排除 `cupboard`，`ItemCatalog.cs:76`）；③旧的 `tea_dangerous` 条目已无引用（Handoff C 补丁 ②），不要再用。

### 配方 11：增加一个新信号（SignalCatalog / StoryValidator / 别名表 / 面板按钮）

- **改哪里 / 怎么改**：
  1. **发出**：C# 里 `StorySignalLog.RaiseSystem("lamp:lit")`（`Runtime/StorySignalLog.cs:68`），或 .story 里 `emit lamp:lit`（`StoryParser.cs:822`）。C# 常量写成 `const string SignalXxx = "…"`（Runtime / Finale 目录下的这种常量会被 FlowLint 自动扫描，`FlowLintTests.cs:112-116`）。
  2. **登记**（必须）：`Core/SignalCatalog.cs:415` 的 `AddedSignals`（键 = 信号，值 = 说明，键可含 `*`）；若是一整类前缀，改 `OwnerRules`（:376）。
     ```csharp
     ["lamp:lit"] = "D3-X：提灯点亮（Zijian 的灯发出；面板可替身）",
     ```
  3. **面板按钮**：主线链上的在 `StorySignalPanel.DrawMainLine`（:437-447）加一行 `DrawMainLineRow(c, ("lamp:lit", "lamp:lit"));`；任何被 .story 的 `wait_signal` / `on=` 用到的信号，点工具栏 `Rescan .story`（:119）后会自动出现在 "全部信号 All signals" 区带 `Send` 按钮（`DrawSignals` :494-528）；也可用 "推进" 区的 `Send any signal` 文本框（:291）。
  4. **别名**：只有队友实际发的名字和你的不同才需要（配方 12）。
  5. **导出文档**：`FarmSide/Tools/Story/Export Signal Catalog`（`SignalCatalogExport.cs:22`）重写 `Docs/SignalCatalog.md`。
- **怎么验证**：Test Runner：`FlowLintTests.EverySignalTheScriptsUseIsRegistered`(:93) 与 `EverySignalTheCodeRaisesIsRegistered`(:104)。
- **常见坑**：①**`StoryValidator` 不检查信号名**（它只查台词 ID、点位、`call`、黑板键、`chase start` 后紧跟身体步骤等，`StoryValidator.cs:20-120`），信号漏登记只会在 FlowLint 测试里失败；②`FlowLintTests.Registered`(:69) 认三种登记：`AddedSignals`、`SuggestOwner` 对 Emit 返回非 "Shicheng"、或 `SuggestOwner` 返回不以 `?` 开头；③`SignalPattern` 支持 `*` 和 `|`（`wait_signal a|b`，`StoryParser.cs:661-667`）；④队友 `GameEvents.Raise` 只有字符串重载，参数只能写在冒号后（Handoff F2b）。

### 配方 12：把某事件从"面板模拟"换成"队友真实信号"（别名表怎么用）

- **现状（grep 核实）**：`gate_open:front` 在 `Assets` 下除 Shicheng 自己的文件外**没有任何发射点**；Yunfan 目录里**没有** `player_in_bed`；`npc:click` 在 `Story/Runtime` 里没有发射点（#005 未实现）。`task_done:restore_power` / `task_done:get_gate_key` 是 Yunfan 的 TaskTracker 已在发的真实名字，`d3_main.story:28/33` 已经同时接收。
- **改哪里**：`Core/SignalAliases.cs` 的 `Renames` 数组（:30）。每行 `new Rename(旧名, 规范名, 负责人)`：**规范名 = 队友代码里实际发的名字**，旧名 = 我们脚本 / 面板里用过的名字；入口 `StoryBus.OnGameEvent`（`Runtime/StoryBus.cs:61`）与 `Director.PostSignal`（`Core/Director.cs:207`）都会先翻译，之后所有监听者只看到规范名；旧名永远继续被接受（面板按钮不会失效）。带天数后缀的信号（`player_in_bed:3`）由 `DayArgumentSignals` 剥掉（`SignalAliases.cs:43`，`TryStripDay` :63），队友要是给别的信号也加 `:n`，把名字加进那个数组。
- **怎么改**（假设 Zijian 的正门锁实际发 `gate:front_open`）：
  ```csharp
  // SignalAliases.cs:30 Renames 追加
  new Rename("gate_open:front", "gate:front_open", "Zijian"),   // FarmGateLock.cs:<行>
  ```
  然后把我们这边用旧名的地方统一改成规范名：`MainLineCoordinator.SignalGateOpenFront`（`MainLineCoordinator.cs:32`）、`d3_main.story` 的 `on=`（如有）、面板按钮（`StorySignalPanel.cs:445`）、测试。
- **怎么验证**：Test Runner 跑 `F2bSignalNameTests`（Renames 的翻译、幂等和 owner 登记）+ `FlowLintTests`；Play 里真实触发队友动作，F1 / 面板 "日志 Log" 区看到 `system` / `game` 来源的该信号（`StorySignalPanel.cs:536-551`），并确认 `MainLineLogic` 的幂等（`did.alarm`）：面板按钮与真实信号同时到只会处理一次。
- **常见坑**：①**只列语义完全相同的对**；不确定的（`radio_on`、`candle_lit:*`、`washed:plate_n`、`light_on:bedroom`、`clue:*`）在 Handoff F2b 里是悬而未决，不要猜；②只改我们这边，**不要改队友目录**（`Assets/Yunfan`、`Assets/Zijian`、`Assets/_Shared` 只读，要队友改请写进 `Docs/Handoff/`）；③如果队友的名字带动态后缀（如 `gate:front_open:2`）别名表不能处理，需要扩展剥后缀逻辑 **【未核实】是否已有通用手段**；④`gate_open:front` 的方案 B（Shicheng 侧只读轮询门的 `IsOpen`）只在 Handoff F1 里作为推荐方案出现，当前未实现。

### 配方 13：改睡眠窗口

- **改哪里**：Day 3+ 玩家床：**只改** `Core/SleepRules.cs:43` `FreeSleepFrom = 18f` 与 `:45` `FreeSleepUntil = 5f`（区间是 `from ≤ 小时 < until`，可跨午夜；05:00 整点不能睡）。面板文字、按钮（"跳到 17:59 / 04:59"）、日志都由这两个常量派生（`SleepRules.cs:47`、`StorySignalPanel.cs:360/367/368`、`SleepController.cs:103`）。
- **怎么改**：
  ```csharp
  public const float FreeSleepFrom  = 18f;  →  20f
  public const float FreeSleepUntil = 5f;   →  6f
  ```
  其他相关但**不是同一个东西**的数：Day 1–2 床规则 `BedtimeHour=22 / NightEndHour=6`（:38-39）；睡眠后起床时刻 `WakeHour=8.5`（:40）；每天换日点 `DayService.DayStartHour=8`（`DayService.cs:19`）；栗子自己的睡眠 `latestSleepHour=1 / latestWakeHour=8 / sleepBelow=10 / wakeAbove=90`（`NpcState.cs:159-165`）；不开火 `noCookFrom=22 / noCookUntil=5`（:174-176）。
- **怎么验证**：面板 "状态 State" 区：`跳到 17:59`（窗口前一分钟）→ `player_in_bed` → 只出心声 "I'm not sleepy yet."；到窗口内再点 → 闭眼睡到 08:30；勾 `Sleep Blocked` 再点只出心声（`StorySignalPanel.cs:363-371`）。Test Runner：`F2bSignalNameTests`（:160-162 写死 18 / 5 / "18:00-05:00"）与 `D3ATimeSleepDeathTests`。
- **常见坑**：①**这两个测试会因你改窗口而失败**，一起改；②Decisions D-03 里写的 22:00–08:00 已被 F2b 的 18–05 取代（D-03 文字未更新，按代码为准）；③真床目前不会发 `player_in_bed`（Yunfan 的 Bed 要他自己改，Handoff F2b；我们不做场景侧适配），所以现在只能靠面板按钮验证；④窗口外 / `SleepBlocked` 只播心声 `bed_too_early`；转场中重复点击由 `Busy` 吃掉。

---

## 3. DSL 速查

结构：`var <键> <默认值>`（顶层）；`line <ID> "文字" [tone="…"]`（顶层，只定义）；`task <id> [选项] [when <条件>]` … `end`；任务内 `when`（必须在第一个步骤前，只能一个）、`if <条件>` / `else` / `end`；`#` 开头的词为注释；缩进自由（`StoryParser.cs:27-43`）。

**任务头选项**（`StoryParser.cs:305-366`）：`priority=story|reaction|routine`、`once`、`cooldown=秒`、`interrupt=story|none`（仅 reaction 有效）、`on=<信号模式>`、`time=frozen|free`。示例：
`task d3_hm priority=reaction cooldown=10 on=kuri:hm`（`d3_social.story:92`）

**条件**（`Core/Condition.cs:8-22`）：`and/or/not`（也接受 `&& || !`）、`== != >= <= > <`、括号；操作数 = 黑板键 / `true|false` / 数字 / `"字符串"`；未定义键裸写为 false。示例：`when d1.field_done and !d1.afternoon_done`

**步骤命令**（解析入口 `StoryParser.cs:410-845`；"示例来源"为现有 .story，无出处的标"仅解析器"）：

| 命令 | 用法与最小示例 | 示例来源 |
|---|---|---|
| `goto` | `goto <点> [run] [optional] [on_see=<任务>]` → `goto kitchen_stove` | d3_tea.story:23 |
| `offstage` / `onstage` | `offstage`；`onstage <点> [face=player|point] [onlyUnseen=true|false]` → `onstage cemetery` | day2.story:415/501 |
| `warp` | `warp <点> [face=…] [onlyUnseen=…]` → `warp basement_entrance onlyUnseen=false` | d3_main.story:76 |
| `lead` | `lead <点> [near=3] [wait=6] [back=12] [chat=前缀|id,id] [require="条件"] [else=行] [missing=行] [catchup=行] [run] [via] [timeout=秒]` → `lead living_room else=L_d1_lead_wait catchup=L_d1_lead_back` | day1.story:100 |
| `seek` | `seek player [dist=<米>] [call=<行>] [timeout=<秒>]` → `seek player timeout=40` | d3_social.story:74 |
| `approach` | `approach player [距离] [run] [on_see=<任务>]` → `approach player 1.5 run` | day1.story:159 |
| `free_time` | `free_time <id> from=<时> to=<时> at=<点> act=<活动> [pose=sit|lie] [on_contact=<任务>] [on_timeout=<任务>] [contact=2.5] [seen=1] [no_contact_in=<区>] [blend=3]` → `free_time d1_afternoon from=14.5 to=17.5 at=sheep_fence act=tend_sheep on_contact=d1_afternoon_found on_timeout=d1_afternoon_invite` | day1.story:236 |
| `face` / `look` | `face player|none|<点>` / `look player|none|<点>` | d3_main.story:78-79 |
| `gait` | `gait run [0.8–1.25]` / `gait walk` | 仅解析器 |
| `pose` | `pose sit|lie|stand [at=<点>]` → `pose sit at=dining_table` | day1.story:279 |
| `hold` / `release` | `hold <物品> [hand=right|left]`；`release [hand=right|left|both]` → `hold tea_cup` | d3_tea.story:25 |
| `receive` | `receive <物品> [hand=…] [timeout=秒] [else=行] [nudges=n] [must]` → `receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must` | day1.story:301 |
| `anim` / `act` | `anim <标签>`；`act <活动> <秒>` → `anim cry`、`act make_tea 6` | d3_main.story:80 / d3_tea.story:24 |
| `follow` | `follow on|off` | d3_tea.story |
| `say` | `say <ID> ["文字"] [nowait] [tone="…"]` 或 `say "草稿"`（无 ID，不能配音）→ `say L_d3_tea_offer` | d3_tea.story:33 |
| `think` | `think <ID> ["文字"] [nowait]`（玩家心声）→ `think L_d3_think_fuse "…What's behind that door?"` | d3_main.story:29 |
| `wait` | `wait <秒>` | d3_main.story（`wait 3`） |
| `wait_player` | `wait_player <距离> [timeout=] [else=] [nudges=]` → `wait_player 2.5 timeout=30 else=L_d1_stars_come nudges=2` | day1.story:358 |
| `wait_gaze` | `wait_gaze [angle=20] [hold=0.5] [timeout=] [else=] [nudges=]` → `wait_gaze timeout=5` | day2.story:333 |
| `wait_signal` | `wait_signal <模式>[|<模式>] [timeout=] [else=] [nudges=]` → `wait_signal chase:end` | d3_main.story:60 |
| `wait_until` | `wait_until <条件> [timeout=] [else=] [nudges=]` → `wait_until seen.task_done.get_dressed timeout=45 else=L_d1_dress_nudge_wardrobe nudges=2` | day1.story:96 |
| `wait_hour` | `wait_hour <时> [timeout=秒]` | 仅解析器 |
| `clock` | `clock jump <时> [blend秒]`；`clock flow [分/秒] [until=<时>]`；`clock fixed` → `clock jump 17.5 3`、`clock flow until=3` | day1.story:266/366 |
| `appear` | `appear behind player [米]` | 仅解析器 |
| `set` / `add` / `reward` | `set <键> <值>`；`add <键> <数>`；`reward <键> <数>` → `set d3.knife true`、`reward affection 2` | d3_main.story / day1.story:73；`add` 仅解析器 |
| `emit` / `unlock` / `hint` | `emit <信号>`；`unlock <id>`（= `emit unlock:<id>`）；`hint "文字"` → `emit d3:face_angry` | d3_main.story:57；`unlock`/`hint` 仅解析器 |
| `call` | `call <任务>` → `call bedtime_drowsy` | day1.story:414 |
| `chase` | `chase start cause=Tea|Chase1 [from=seen|<点>|marked]`；`chase stop` → `chase start cause=Chase1 from=Chase1_Checkpoint` | d3_main.story:59 |
| `lesson … end` | 教学块，指令 `intro / demo / stay_near / expect / on_wrong / praise / fail_soft`（`StoryParser.cs:1176-1366`）；现有 .story 没有使用 | **【未核实】**用法示例 |

**常用黑板键**（只读系统写入）：`day`、`hour`、`activity`、`mode.free`、`seen.<信号>`、`held.<物品>`、`player.in.<区>`（`StoryZoneCatalog.PlayerInPrefix`，`StoryZones.cs:53`）、`player_in_bed`；D3 写入：`d3.active`（协调器每帧写）、`d3.manual`（恒 false）、`d3.knife/restart/tea_expired/fuse/gate_key/old_key`、`did.alarm`、`did.chase1_done`（`d3_main.story:16-24`、`MainLineCoordinator.cs:38-40`）。

---

## 4. 验证流程

### 4.1 改完后的固定顺序

1. **Register**：只有新增了 `d3_*` 类 .story 文件才需要 → `FarmSide/Tools/Build/Story/Register Day 3 Scripts`（先把文件名加进 `D3Setup.D3Scripts` :22）；补缺 Prefab 用 `FarmSide/Tools/Build/Story/Add Day 3 Props`（:82，只建刀）与 `Add Task Board`。
2. **校验**（先 `FarmSide/Open All Scenes` 把场景打开，否则点位检查会被跳过，`StoryMenus.cs:130`）：
   - `FarmSide/Tools/Validation/Story/Validate All Scripts`（`StoryMenus.cs:83`）
   - `FarmSide/Tools/Validation/Story/Validate Story Points`（`StoryPointsSetup.cs:15`）
   - `FarmSide/Tools/Validation/Story/Validate Story Zones`（`StoryZonesSetup.cs:28`）
   - `FarmSide/Tools/Validation/Story/Validate Item Catalog`（`ItemCatalogMenu.cs:24`）
   - 可选：`FarmSide/Tools/Validation/Story/Integration Check`（`StoryIntegrationCheck.cs:59`，写 `Docs/Integration_Checklist.md`）、`FarmSide/Tools/Story/Export Signal Catalog`
3. **Test Runner**：Unity 内置的 Test Runner 窗口 **【未核实】**（菜单项不是项目代码定义的，通常是 Window → General → Test Runner），选 EditMode，运行程序集 `FarmSide.Story.Tests`（`Story/Tests/EditMode/FarmSide.Story.Tests.asmdef`）。至少看 `FlowLintTests`（它读文件，工作目录须为项目根，Handoff F1 ⑥）。离线基线：551 过 / 8 败，8 例是离线跑不了的原生 JsonUtility / Debug 调用（Handoff F2b 3），在 Unity 里是否全绿 **【未核实】**。`Menu/Editor/Tests` 与 `Scripts/Editor/Tests` 里还有 Menu / StoryPoints 的测试。
4. **进游戏**：
   - **正式模式**（测 Day 3 主线 / 危险茶 / Control 必须用这个）：`FarmSide/Open Menu Scenes`（`Menu/Editor/OpenMenuScenes.cs:9`）→ Play → 主菜单点 `Start`（`MenuController.cs:282-283`）→ 进入 Day 1。XR 射线 / 桌面点击 Start 的具体操作 **【未核实】**。
   - **Sandbox**（测 Day 1/2 任意跳转、找人 / 委托、追逐核心）：`FarmSide/Open All Scenes`（`Assets/_Shared/Scripts/Editor/OpenAllScenes.cs:8`，不含 Menu 场景）→ Play → `MenuSceneFlow` 发现没加载 Menu 场景就走 `BootSandbox`（`MenuSceneFlow.cs:68-79`）。也可以在 Menu 已打开时用 `MenuController` 的右键菜单 `Preview Farm Handoff (Main Spawn)`（`MenuController.cs:402-405`，仅 Editor，`RequestFarmEntry(true)` = Sandbox）。若场景里没有 `MenuSceneFlow` 也没有 `NpcDirector`，`SandboxAutoDirector` 会自动挂一个（`Story/Runtime/SandboxAutoDirector.cs`，Handoff C 补丁 2）。
5. **打开面板**：`FarmSide/Debug/Story Signal Panel`（`StorySignalPanel.cs:29`）。工具栏应显示 `Director: … · layer …`，不是灰的；灰的就看工具栏里的原因文字。F1 开覆盖层（`StoryDebugOverlay.cs:107`；F2/F3/F4 跳步 / 重来 / 下一个任务，F6 快进时钟，F5 存档，F10 热重载，F11 满足当前等待，`:114-141`）。VR 面板：左手菜单键长按或 F12（`StoryDebugVrPanel.cs:15-16`），**没有**主线 / 追逐 / 找人按钮（Handoff）。

### 4.2 各关键阶段的面板按钮序列

面板分区名（`StorySignalPanel.cs:124-138`）：`正在等待 Waiting`、`推进 Advance`、`手持物 Held`、`状态 State`、`主线 Main Line (D3-C)`、`找人 / 委托 Day 3 Social (D3-D)`、`全部信号 All signals`、`日志 Log`。

| 阶段 | 模式 | 按钮序列 |
|---|---|---|
| **Day 1 起点** | 正式：`Start` 即自动开始；Sandbox：任意 | 推进 → `Jump To Task` 选 `day1.story / intro_wake`，勾 *prepare* → `Jump`。之后 `Waiting` 区会列出当前等待，用 `Satisfy all` / `Skip Current Step`（`:176-177`、`:240`）推进 |
| **Day 2** | 任意 | 推进 → `Jump To Task` 选 `day2.story / d2_wake`，勾 prepare → `Jump`；自由时间块用 `End free time early` / `Jump to its end`（`:263-264`） |
| **Day 3 自由模式** | **仅正式** | 状态 → `Set key` 填 `day` = `3` → `Set`（`:392-402`）→ State 行应显示 phase **Free**、时钟 `3 min/s`（`:358-359`）。（Sandbox 此步无效：相位仍是 Settled） |
| **Day 3 找人 / 查看 / 尾随** | 正式或 Sandbox | 找人 / 委托 区：Sandbox 先勾 `Day3 Social: On`（`:471`）→ `Find now` → `Check now` → 状态区把 `control` 滑条拉到 60–99（仅正式）→ `Stalk now`。Hm?：状态区 `detection` 滑条 ≥ 50，或推进区 `Send any signal` 填 `kuri:hm` |
| **Day 3 委托** | 正式或 Sandbox | 找人 / 委托 区：下拉选类 → `Post commission` → 点该类完成信号按钮（如 `watered:plot_1`）→ `08:00 clear done`；`Clear board` 重置（`:478-489`） |
| **危险茶** | **仅正式**，day≥3 | 主线区：`Control=100` →（她去灶台做茶、递杯，F1 里看倒计时）→ 接受：`Accept Tea`；超时：等满 30 s。再测一次：状态区把 `control` 拉回 <100 后重来（`control_max` 掉回 100 以下才会再发，`NpcState.cs:820`） |
| **正门警报** | **仅正式** | 主线区：`fuse_installed` → `gate_key`（`item_pickup:gate_key`）→ `gate_open:front`（`:443-446`）。茶追逐中点 `gate_open:front` = 就地升级为 Chase1 |
| **追逐战 1** | **仅正式** | 紧接上一步（`d3_chase1_go` 自动跑）；被抓测试：站在她 1 m 内不动 0.4 s；纯追逐核心（不经协调器）：状态区 追逐 Chase 选 `Chase1` → `Start Chase` / `Stop Chase`（`:412-422`）；档位用 Anxiety 滑条 |
| **旧门入锁** | **仅正式** | 主线区：`old_door_key`（`item_pickup:old_door_key`）→ `finale:gate_unlocked` |
| **地下室** | **仅正式** | `finale:gate_unlocked` 之后 `d3_basement` 自动跑：她闪现 `basement_entrance` → `ending_b_kuri_wait`，按 Anxiety 三档说哭诉；玩家可自由走动 |
| **Finale** | **仅正式** | 主线区 `story:finale_enter`（只让农场剧情放手）；真正进入要走进 Finale 的入口触发器（`FinaleController.cs:11` 注释）；死亡路径测试：状态区 `模拟死亡 Finale` |

---

## 5. 不要碰的东西与已知限制

### 5.1 不要碰

**Decisions 关键数值**（`Docs/D3/Decisions.md`；"现状"列是代码里查到的当前值）

| 编号 | 要点 | 现状 |
|---|---|---|
| D-02 | 3 游戏分/真实秒；24 游戏小时 = 8 真实分钟 | `freeClockMinPerSec: 3`（asset :107） |
| D-03 | 睡眠窗口 | **已被 F2b 取代为 18:00–05:00**（`SleepRules.cs:43/45`）；文档 D-03 未改 |
| D-04/05 | 发现 → Control 增量；死亡取 `min(死前, 上限)`，各上限初值 80 | `controlPerDiscovery 15`、`controlCapOnDeath 80`、`anxietyCapOnDeath 80`（asset :24/:25/:69） |
| D-06 | Tea = 睡到 08:30；Chase1 回检查点 | `SleepRules.WakeHour=8.5`（:40）；`Chase1_Checkpoint`（`NpcDirector.cs:524`） |
| D-08 | Anxiety 四档 0–33 / 34–66 / 67–99 / 100 对应 75 / 85 / 95 / 110 % | `anxietyTierFrom [34,67,100]`、`tierSpeedRatio [0.75,0.85,0.95,1.1]`（asset） |
| D-08/09 | 失去视野 6 s；抓捕 1 m 内连续 0.4 s | `loseSightSeconds 6`、`catchDistance 1`、`catchHoldSeconds 0.4`（asset）。Decisions 里的"局搜半径 5 m / 2–3 点 / 10 s"已被 B 补丁删除（见 5.2） |
| D-11/12 | 递茶 30 真实秒，开始后不重启 | `TeaFlow.DefaultOfferSeconds`（`MainLine.cs:32`）；被 `D3CMainLineTests` 写死 |
| D-13 | 开放顺序：保险丝 → 地下室供电 → 正门钥匙 → 正门警报 → 追逐战 1 → 迷宫旧门钥匙 → 地下室旧门 → Finale，无额外日期 / 好感 / 委托数条件 | 顺序由 `d3_main.story` 与 `MainLineLogic` 的幂等规则保证 |
| D-15/16 | 结局 B 后屏蔽危险茶与正式逃亡；点击栗子按情境选对白 | `MainLineLogic.Blocked`（`MainLine.cs:147`）；点击入口 `npc:click` 未实现 |
| D-17 | 找人 90–240 s、查看 30–150 s（真实秒） | `findMin/Max 90/240`、`checkMin/Max 30/150`（`SocialLogic.cs:16-19`） |
| D-18/19 | 板最多 5 条；委托不降 Control | `boardCapacity 5`（夹在 1–5）、`controlReduction 0` |
| D-19/21 | 高好感邀请引路 / 告知 / 独行 25% / 35% / 40%，等候上限 20 s | 代码里没有对应的 25/35/40 字段；现有邀请字段是 `inviteAbove 67 / inviteChance 0.5`（`NpcState.cs:282-283`），D-21 的实现程度 **【未核实】** |
| D-22 | 队友未交付时用面板调试信号替身 | 当前就是面板（配方 12） |

**稳定行 ID**：`lines.csv` 与所有 .story 里的 `L_*` ID 就是配音文件名；改 ID = 配音对不上。固定集合：`L_d3_shout_<0-2>_<1-3>`（9 句）、`L_d3_chat_c_1..6` / `L_d3_chat_f_1..6`、`L_d3_check_req_/rem_/ok_1..3`、`L_d3_cover_1..3`、`L_d3_post_<类>_1..2`、`L_d3_done_<类>`、`L_d3_base_0..2`、`L_d3_hm`、`L_d3_tea_offer/sugar`（`FlowLintTests.cs:187-204` 锁定）。`SeekStep.DefaultCallLine` 也必须存在。

**队友目录只读**：`Assets/Yunfan/`、`Assets/Zijian/`、`Assets/_Shared/`（含 `GameClock`、`Bed.cs`、`TaskTracker`）。我方一律靠信号别名 / 文档请求对接，规则见 `Docs/Handoff/`（`Handoff_README.md`、`Handoff_Yunfan.md`、`Handoff_Zijian.md`，回执模板 `Handoff_Return_Template.md`）。F2b 约定：床由 Yunfan 改成每次点击发 `player_in_bed:<n>`；日更新由 Zijian 订阅 `day_tick:<n>`；旧门钥匙 `OldDoorKeyPedestal` / `OldDoorKeySpot` 由 Zijian 摆，钥匙本身 Shicheng 在 Finale 场景放。

**其他别碰**：`StoryPointsSetup.Points` 的 29 点清单（被 `StoryPointsSetupTests.cs:38` 与两份文档锁定）；`StoryZoneCatalog.Defaults` 与两份文档的 `ZONES` 块；`SignalAliases.Renames` 里已有的 8 行（旧名永远要被接受）；`NpcStatsConfig.asset` 里 `chase:` 的数组字段长度（`anxietyTierFrom` 3、`tierSpeedRatio` 4）。

### 5.2 已知限制（引自 `Docs/D3/Handoff.md` 的 F1 一节；"现状"列是本次 grep 的复核）

| # | 限制（F1 原文要点） | 现状 |
|---|---|---|
| P0-1 | 正门警报没有真实来源（Zijian 的 FarmGateLock 不发事件）；推荐方案 B：Shicheng 侧只读观察器，A 作正式版 | 复核：`gate_open` 在 Assets 下只出现在 Shicheng 自己的文件里，仍靠面板 |
| P0-2 | Day 3 真床不发 `player_in_bed` | F2b 已改为"Yunfan 改 Bed"；复核：`Assets/Yunfan` 里没有 `player_in_bed`，仍靠面板按钮 |
| P1-3 | 队友信号名对不上 | F2b 已加别名表（8 条）；5 项不确定名（`radio_on`、`candle_lit:*`、`washed:plate_n`、`light_on:bedroom`、`clue:*`）仍悬而未决 |
| P1-4 | 危险茶的 `seek player` 不会放弃：玩家待在不可达处时她原地等，期间 `SleepBlocked` 一直开 | 是否已改 **【未核实】**（F1 推荐超时 60 s 后原地递杯，属设计改动） |
| P2-5 | 结局 B 屏蔽只在本次会话有效（看 Phase，不读 `EndingProgress`） | 复核：`MainLineCoordinator.cs:87` 仍是 `Phase == EndingB` |
| P2-6 | 追逐 / 茶期间 Detection→Control 仍在涨 | 是否已冻结 **【未核实】** |
| P2-7 | 与 D-08/09/10 的偏差：B 补丁删了随机局搜 / Ambush / Reentry；巡航候选里没有"庄园正门" | 复核：`chase.patrolPoints` 里仍无 `Chase1_Checkpoint` / front gate |
| P3-8 | D-07 未做：死亡时释放手中关键物品、普通灯关闭，都要等队友接口 | 未复核 |

另外在各批次交接里记过的限制：红眼 / 警报音 / 递杯动画缺（Handoff C 5）；委托板不跨存档、无生成权重（D 6）；追逐中无伏击 / 压迫 / 噪声、守候巡航只在搜索结束时决定一次（B 6）；VR 调试面板没有主线 / 追逐 / 找人按钮；`Handoff.md` 里 D-03 与 Decisions 的窗口差异（F2b 4）。

---

## 6. 改动前检查清单

1. **在哪个模式测**：涉及危险茶 / 警报 / 追逐战 1 / 地下室 / Control → 必须正式模式 + `day=3`；Sandbox 做不了（事实 2）。
2. **数值改 asset 还是改代码**：追逐参数改 `NpcStatsConfig.asset`（asset 优先）；找人 / 委托在 asset 里还没有块；`TeaFlow` 的 30 s 与睡眠窗口是代码常量，且各有测试写死（`D3CMainLineTests`、`F2bSignalNameTests`），要一起改。
3. **ID 与名字**：台词 ID、任务 id、信号名、点位 ID、物品 ID 一律不重命名；新增的要同步登记（信号 → `SignalCatalog`；点位 → `StoryPoints.md` + 必要时 `StoryMasterOutline.md`；物品 → asset）。
4. **不碰队友目录**；队友侧要改的写进 `Docs/Handoff/`，我方用 `SignalAliases` 适配。
5. **改完固定顺序**：Register（仅新 .story）→ Validate All Scripts / Story Points / Story Zones / Item Catalog → Test Runner → Play → 面板跳到被改的位置；改过的场景（点位、Zone、TaskBoard）记得保存 `Shicheng_NPC`。
