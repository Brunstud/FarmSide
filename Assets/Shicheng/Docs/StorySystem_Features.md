# FarmSide NPC 剧情系统 — 功能清单与演示方法

> M4.8 已退役 StoryTest 和 test_p2。下文涉及这两项及旧 Day 1 剧情的演示为历史记录。当前使用 Open All Scenes／Sandbox 和 [StoryPoints.md](StoryPoints.md) 验证正式点位。

负责人：Shicheng（NPC）。本文逐条列出已实现的功能、**在哪里演示**（场景 + 操作 + 预期现象）和**对应代码文件**。
完整的语法 / 数值 / 键名表见 [StorySystem.md](StorySystem.md)。

**约定**

- 「StoryTest」= `Assets/Shicheng/Scenes/StoryTest.unity`（菜单 `FarmSide/Tools/Debug/Story/Create Story Test Scene` 生成，NpcDirector 加载 day1.story + reactions.story，
  GameClock 06:00 不流动，空闲模式 Fixed）。玩家 WASD 走、Shift 加速、按住右键转视角。
- 调试面板：Play 中按 F1 显示 / 隐藏。测试信号：数字键 1–6、Ctrl+1–6、F11（见 StorySystem.md 第 9 节）。
- 代码路径省略前缀 `Assets/Shicheng/Story/`。

---

## 1. 剧情脚本语言（DSL）

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| 一行一条指令的 `.story` 脚本：任务、`when` 条件、`if / else`、`call`、`var`、黑板读写 | 打开 `Data/Scripts/day1.story`；Play 后面板的 Blackboard 区显示 `intro_done` 等键随剧情变化 | `Core/StoryParser.cs`、`Core/Steps.cs`、`Core/Condition.cs`、`Core/Blackboard.cs` |
| 错误带「文件:行」，一次报全部问题 | 在 day1.story 里故意写错一个指令 → 菜单 `FarmSide/Tools/Validation/Story/Validate All Scripts` → Console 里 `day1.story:行号 …` | `Core/StoryParser.cs`、`Core/StoryValidator.cs`、`Editor/StoryMenus.cs` |
| 内联台词 `say L_id "[joy]文本"`（稳定 id，可配音）、草稿台词、`line` 只定义不播放 | day1.story 全部台词；写一句 `say "草稿"` → Validate 出现「草稿台词无稳定 id，不能配音」警告 | `Core/StoryParser.cs`、`Core/StoryLibrary.cs`、`Core/LineTable.cs` |
| 同一 id 脚本与 lines.csv 文本不一致 → 报错 | 把 `L_test_inline` 在 lines.csv 里改成别的文字 → Validate 报错（带文件:行） | `Core/StoryLibrary.cs` |
| 菜单：把内联台词追加进 lines.csv | `FarmSide/Tools/Story/Export Inline Lines To CSV` → lines.csv 末尾出现新行，已存在的 id 被跳过并列出 | `Editor/StoryVoiceTools.cs` |
| 台词标签（情绪 / 动作）驱动表情和字幕 | StoryTest 里任何台词：她的表情随 `[joy]` `[shy]` 变化，字幕出现在头顶 | `Runtime/NpcActor.cs`（调用已有的 NpcLinePlayer） |

## 2. 三层导演与打断

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| Story > Reaction > Routine 三层，一个身体 | StoryTest：不做任何事，她按日程活动；F2 / F4 切换剧情；面板最上方 `Owner` 显示谁在控制身体 | `Core/Director.cs`、`Runtime/NpcDirector.cs` |
| 反应不打断剧情；`interrupt=story` 的反应可以打断 | 剧情（如 lesson 的等待）进行时，Ctrl+5 进禁区并让她看见（或 Shift+2 强制 in_forbidden_zone）→ 反应 `react_forbidden` 要等剧情结束；被抓（detection 到 100）的 `react_caught` 会直接打断剧情 | `Data/reactions.story`、`Core/Director.cs` |
| 优雅打断：正在说的话说完再暂停；恢复后接着当前步骤 | 剧情说话时触发打断 → 面板显示 `-> Reaction (finishing line)`，说完才切换；反应结束后剧情从被打断的步骤继续 | `Core/TaskRunner.cs`（RequestPause） |
| **暂停期间信号缓冲**（队列上限 32，溢出丢最旧并警告） | 先把 `Data/Scripts/test_p2.story` 拖进 NpcDirector.scripts；Debug Start 里 `startTask = test_p3a_wait`，她在 wait_signal 时进 forbidden_cellar 被抓；她训话期间按 1（watered:field_b）→ 训话结束后任务直接继续往下走；面板显示 `buffered signals: n` | `Core/TaskRunner.cs`、`Core/Director.cs` |
| 日程自动回到「现在该做的事」，不补过去的时段 | F8 跳到下一个时段；被打断后她回到现在时段的活动 | `Core/Routine.cs` |

## 3. NPC 状态系统

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| 8 个状态（energy / hunger / trust / suspicion / longing / mood / detection / mask_crack）和 8 个标志，每帧镜像到黑板 | 调试面板的 Stats 进度条和 Flags 列表；F7 选状态、`[` `]` 减 / 加 10；Shift+1–8 强制标志 | `Core/NpcState.cs`、`Runtime/NpcDirector.cs` |
| 视野（110°、15 m、射线遮挡）、玩家发呆、噪音、可疑物、动门 | 躲到 HideWall 后面（面板 `sees no`）；站着不动 20 s → `player_idle`；按 4（item_pickup:knife）→ suspicion +10、`holding_suspicious_item` | `Runtime/NpcDirector.cs`、`Core/NpcState.cs` |
| 被抓：进禁区被看见，detection 涨到 100，emit `story:caught` | 走进红色禁区 forbidden_cellar 并站在她视野内，几秒后被抓；Rewards 面板出现 `story:caught -> trust -10, suspicion +30` | `Core/NpcState.cs`、`Data/rewards.csv` |
| 面具裂缝：对话距离随 mask_crack 缩小，高值时偶发表情闪烁；suspicion 高时冷脸、不哼歌、灯闪（emit `env:flicker`） | `]` 把 mask_crack 加到 60 → 她和你说话时站得更近、偶尔 0.3 s 表情异常；suspicion 到 70 → Console 出现 `env:flicker` | `Runtime/NpcFaceDriver.cs`、`Core/NpcState.cs` |
| 被动增长（Passive Dynamics）：她工作时玩家在 3 m 内 trust 缓慢增长（默认 0.05/s，可配置） | 她在做活动（如 till）时站在她身边一分钟，trust 约 +3 | `Core/NpcState.cs`（trustWorkNearRate）、`Runtime/NpcStatsConfig.cs` |

## 4. 日程、路线、活动

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| 表格驱动的一天（schedule / routes / activities），跨午夜时段，需求插入（低能量去睡、饿了做饭吃饭） | 面板 Activity 行显示当前活动和时段剩余；F8 快进；`[` 把 energy 调到 10 → 她去睡觉 | `Data/schedule.csv`、`Data/routes.csv`、`Data/activities.csv`、`Core/Routine.cs` |
| 头顶活动标签（"[浇水]"，哼歌时加 ♪） | 任何活动时她头顶的文字 | `Runtime/ActivityLabel.cs`、`Runtime/NpcActor.cs` |

## 5. 时间规则（只通过共享的 GameClock）

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| 空闲模式 fixed / flow；脚本 `clock jump / flow / fixed`、`wait_hour`（跨午夜向前算） | StoryTest 开局时钟停在 06:00；intro_wake 里 `clock jump 7`，天空 / 时钟平滑跳转；晚饭后 `clock flow` 开始缓慢流动 | `Core/StoryClock.cs`、`Core/Steps.cs`、`Runtime/GameClockDevice.cs` |
| `time=frozen`（story 默认）：任务期间时钟冻结；别的脚本又开起来会被压回并只警告一次；任务结束恢复空闲模式 | 剧情进行中按 F6（×10）→ 立刻被压回，Console 警告一次；面板 `Clock rule` 显示 `FROZEN by <任务>` | `Core/StoryClock.cs`、`Core/Director.cs` |
| `time=free`：长线任务期间时间照常流动 | 先把 test_p2.story 拖进 NpcDirector.scripts；Debug Start 的 blackboard 填 `p3a_free_go=true`（`test_p3a_free`）→ 她去浇水 20 s，期间时间继续走 | `Core/StoryModel.cs`（TaskTime） |
| `controlClock` 开关、没有 GameClock 时只警告一次 | NpcDirector 取消勾选 Control Clock → 面板显示 `read only`，不再写时钟 | `Runtime/NpcDirector.cs` |

## 6. 奖励表

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| rewards.csv：信号 → trust / suspicion / longing，支持通配、`once`、多行累加 | 按 1（watered:field_b）trust +1；按 3（task_done:indoor_dishes）trust +3、suspicion −3；面板 `Rewards` 列出最近 5 次「信号 → 变化」 | `Data/rewards.csv`、`Core/Rewards.cs`、`Runtime/NpcDirector.cs` |
| 脚本里 `reward trust 5`（等价于 add，但出现在最近奖励里） | day1 的 chores_together 完成时 `script:chores_together -> trust +3` | `Core/Steps.cs`（RewardStep） |
| 送礼暂不加分（待手部交互完成），react_gift 反应保留 | Ctrl+4（gift:flower）→ 她收下并道谢，trust 不变 | `Data/reactions.story` |

## 7. 教学（lesson）

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| lesson 块：开场、示范（demo）、stay_near、expect + 提示、做错纠正、praise、fail_soft，编译成普通任务 | StoryTest 从头玩：intro_wake 后进入浇水教学 | `Core/StoryParser.cs`（lesson）、`Core/LessonSteps.cs` |
| 直接成功 | 她示范浇水后，按 1（watered:field_b）→ 夸奖，`lesson.water_crops.done = true`，trust +5（`lesson_done:*`） | `Core/LessonSteps.cs` |
| 做错：温和纠正、继续等待、不失败 | 她等待时按 Ctrl+1（watered:field_a）→ 说「这块我已经浇过啦」，`lesson.water_crops.wrong = 1`，仍在等；再按 1 成功 | `Core/LessonSteps.cs` |
| 提示用尽 → 她帮忙做完 → 剧情继续，不卡关 | 什么都不做：每 30 s 一次提示，3 次后她自己再示范一遍并继续；面板黑板 `lesson.*.helped = true` | `Core/LessonSteps.cs` |
| 教学中被打断 / 恢复，进度不丢 | 教学等待时触发反应（如 Ctrl+5 进禁区被看见），反应结束后提示计数不清零 | `Core/LessonSteps.cs`、`Core/TaskRunner.cs` |
| stay_near：玩家走远她跟过来（路径距离），回到范围就停下面向玩家，不重置等待 | 教学等待时走到 10 m 外 → 她走过来，面板 wait 行显示 `(walking)`，提示倒计时不变 | `Core/LessonSteps.cs`、`Runtime/NpcActor.cs`（PlayerPathDistance） |

## 8. 第一天剧情（day1.story）

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| 6 段剧情用 `when` 串联：醒来 → 浇水教学 → 喂鸡教学 → 一起做家务 → 晚饭 → 夜里地窖异常；31 句内联台词（`L_d1_`） | StoryTest 从头玩一遍（流程见下方「day1 演示流程」） | `Data/Scripts/day1.story` |
| 每段按脚本跳时间；教学期间时间不动；晚饭后缓慢流动 | 看面板 Clock 行：07 → 08 → 10 → 16 → 18，晚饭后 `idle flow 0.5 min/s` | `Core/StoryClock.cs` |
| 晚饭按 trust 分支；夜里 / 靠近地窖触发异常：她瞬间出现在玩家身后，面具裂缝台词，suspicion +15、mask_crack +10 | 晚饭后 F8 / F6 快进到 22:00，再 Ctrl+5（enter:forbidden_cellar）；或直接触发 `enter:door_cellar` | `Core/Steps.cs`、`Core/LessonSteps.cs`（AppearStep）、`Runtime/NpcActor.cs`（AppearBehindPlayer） |

**day1 演示流程（StoryTest）**

1. Play。她走到床边；F11 把玩家传到她面前 1.5 m（或自己走过去）→ 6 句问候，叫出玩家名字，时间 → 07:00。
2. 浇水教学（08:00）：她示范；Ctrl+1 故意浇错一次；等一次提示（30 s）；再按 1 成功。
3. 喂鸡教学（10:00）：Ctrl+2（fed:rooster）喂错一次；按 2（fed:chicken_1）成功。
4. 家务（16:00）：她去厨房；F11 或靠近她；她等 `task_done:indoor_*` → 按 3。
5. 晚饭（18:00）：她坐下吃饭，说亲近（trust ≥ 30）或普通台词；之后时间开始缓慢流动。
6. 夜里：F8 / F6 快进到 22:00 以后，Ctrl+5 进入禁区（或 `enter:door_cellar`）→ 她出现在你身后。

## 9. 存档读档

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| 存档 JSON：黑板、8 状态、once 任务、冷却、奖励 once 记录、当前 story 任务、时间与空闲模式、NPC 位置 | 浇水教学完成后按 F5；Console 打印存档路径和摘要 | `Core/StorySave.cs`、`Runtime/StorySaveFile.cs`、`Runtime/NpcDirector.cs` |
| 读档后从下一段剧情继续；状态、时间、奖励记录一致；once 任务不重复 | 停止 Play → 再 Play → F9：直接进入喂鸡教学，trust / 时间与存档时一致，浇水教学不再重来 | `Core/StorySave.cs`、`Core/Director.cs`（RestoreProgress） |
| 自动存档：story 任务（含 lesson）完成时 + 每个游戏小时；旧会话的存档在你 F9 / F5 / Shift+F9 之前不会被自动存档覆盖 | 连续完成两段剧情，用文件管理器看存档文件的修改时间 | `Runtime/NpcDirector.cs` |
| Shift+F9 删档、`loadOnStart` 选项 | Shift+F9 后重新 Play：从头开始；勾选 Load On Start：Play 开始就读档 | `Runtime/StoryDebugOverlay.cs`、`Runtime/NpcDirector.cs` |
| 缺字段的旧档、版本更高的档、损坏的档都能处理 | 把存档里的 `stats` 整段删掉 → F9 仍可读（状态保持当前值） | `Core/StorySave.cs`、`Tests/EditMode/P3bTests.cs` |

## 10. 配音流程

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| 按 id 自动找语音 `Resources/StoryAudio/<id>.wav/.mp3/.ogg`，没有就只放字幕与表情；有语音时口型同步 | 把任意音频改名 `L_d1_wake_1.wav` 放进 `Story/Resources/StoryAudio/` → intro_wake 第一句有声音和口型 | `Runtime/NpcActor.cs`（Say） |
| 导入设置自动化（单声道、Vorbis 0.7、Decompress On Load、Preload） | 放进音频后看 Inspector 的导入设置 | `Editor/StoryVoiceTools.cs`（StoryAudioPostprocessor） |
| Export TTS Script：tts_export.csv / .txt（无标签文本、首个情绪）、tts_manifest.json；只导出没语音或改过的，另有 (All) | 菜单 `FarmSide/Tools/Story/Export TTS Script (All)` → `Data/Export/` 里有 day1 的全部 31 句 | `Editor/StoryVoiceTools.cs`、`Core/Voice.cs`、`Runtime/StoryAudioConfig.cs` |
| 校验：缺语音汇总、文本改过需重新生成、孤儿语音文件 | 改 day1 里一句已有语音的台词 → Validate 提示「需要重新生成」 | `Core/Voice.cs`（VoiceCheck） |
| CSV 必须是 UTF-8 | 把 lines.csv 另存为 GBK → Validate 报「用 VS Code 或 Google Sheets 导出 UTF-8」 | `Core/Voice.cs`（TextEncodingCheck） |

## 11. 开发与联调工具

| 功能 | 演示 | 代码 |
| --- | --- | --- |
| F10 热重载（Editor）：改 .story / csv 后立即生效，运行中的任务中止，黑板和状态保留 | Play 中改 day1.story 一句台词 → F10 → 下一次说这句就是新文字 | `Runtime/NpcDirector.cs`（HotReload）、`Core/Director.cs`（Reload） |
| debugStart：指定起点任务、时刻、空闲模式、黑板值、已完成的 once 任务 | NpcDirector 勾 Debug Start：`startHour=13`、blackboard `trust=40` → Play 后直接在喂鸡时段、trust 40 | `Runtime/NpcDirector.cs` |
| F11 满足当前等待（wait_signal / expect / wait_player / wait_hour） | 任何等待中按 F11 | `Runtime/NpcDirector.cs`（SatisfyCurrentWait） |
| 调试面板：三层状态、时钟规则、最近奖励、缓冲信号、黑板、最近 10 条信号、存档信息 | F1 | `Runtime/StoryDebugOverlay.cs` |
| Integration Check：汇总需要的点位 / 区域 / 信号，对照已加载场景，生成给队友的清单 | 打开 Main（含子场景）→ `FarmSide/Tools/Validation/Story/Integration Check` → `Docs/Integration_Checklist.md` | `Editor/StoryIntegrationCheck.cs` |
| EditMode 自动测试（P1–P3b，共 122 个） | Window > General > Test Runner > EditMode > Run All | `Tests/EditMode/` |
