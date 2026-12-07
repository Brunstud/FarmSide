# FarmSide 结局进度与菜单解锁（M6）

> 本文档于 M7 时根据代码重建（原文件未提交到仓库）。依据：`Menu/Runtime/EndingProgress.cs`、`MenuSceneFlow.cs`、`MenuSceneFlow.Endings.cs`、`MenuSceneFlow.FreeRoam.cs`、`Menu/Editor/EndingProgressTools.cs`。菜单表现见 [Menu.md](Menu.md)，结局演出见 [Finale.md](Finale.md)。

## 统一进度与 T2 接口

单槽文件为 `Application.persistentDataPath/farmside_progress.json`。根节点包含 `version`、`statsModelVersion`、`ending`、`story` 和 `ui.hintsShown`。结局块保留 A、B 完成标记、两项菜单解锁和 `farmLifeHinted`。正式结局完成时在同一事务中清空剧情槽。

首次读取会导入旧的 `farm_side_ending_progress.json` 和 `farmside_story.json`，新文件落盘后将旧文件改名为 `.old`。写入先刷盘到 `.tmp`，再将主文件移到 `.bak` 并换入新文件。主文件缺失时读备份。损坏和未知新版禁止覆盖。数值公式变化时递增 `NpcStatsModelVersion`，旧剧情快照失效，保留菜单进度。

| T2 调用（FarmSide.Story.Runtime） | 接入位置 |
| --- | --- |
| `ProgressService.TryReadSummary()` | 首页按 `valid` 显示 Continue，用 `day / checkpointLabel / savedAt` 渲染摘要 |
| `StoryGameplay.StartNewRun() / BeginFromSave()` | Start 或 Continue 按下后、启动已有的正式进场过渡前调用。Start 的首次存盘覆盖旧剧情槽 |
| `director.SetPausedForUi(true / false)` | 左手菜单键短按打开返回面板时暂停，关闭时恢复 |
| `ProgressService.CanManualSave(out reason) / ManualSave()` | 检查按钮可用性及禁用原因，保存返回成功标志 |
| `ProgressService.ReturnToMenuPlan(save)` | 返回菜单前调用，返回保留的断点标签，T2 执行原有退场 |
| `ProgressService.HasHint(id) / MarkHintShown(id)` | 查询或标记提示，例如 `saveTap` |
| `ProgressService.ResetAll()` | Settings 原 Reset Progress 二次确认后调用，清空单槽和提示，回到 Initial 首页，保留调试断点 |
| `CheckpointLibrary.List() / Load(taskId)` | 编辑器或开发版的剧情任务列表及精确跳转 |

[剧情断点及 Auto Advance](StorySystem.md#12-存档读档)。队友场景物体、手持道具和物理状态由对应系统管理。

## 合并前的只读核对（ca39dd9）

| 来源 | 当时的字段或入口 |
| --- | --- |
| StorySaveData | `version, savedAt, blackboard, stats, completed, cooldowns, rewardOnce, currentStory, hasHour, hour, idleMode, idleMinutesPerSecond, hasNpc, npcPosition, npcYaw, controlFloor, hasIdentity, identity, hasTaskBoard, fixedBoardDay, fixedBoardTasks, commissions, commissionsUsedToday` |
| EndingProgress | `Read / RecordCompletion / RecordFarmLifeHint` 读写旧结局文件。先刷盘到 tmp，再轮转 bak，主文件缺失时回读 bak。新版设置只读；旧实现的损坏分支只返回默认值，统一存储补上了禁止覆盖 |
| StorySaveFile | `Exists / Read / Write / Delete` 操作独立剧情 JSON，原写法用 tmp 替换主文件 |
| StoryGameplay 进场 | `MenuSceneFlow.PrepareFarm` 在闭眼期间等待演员就绪，调用 `NpcDirector.BeginDay1()` 启动 `intro_wake` |
| SunshineRegistry | `Capture / Restore / Reset / RecordDeath`；`CurrentName / Predecessors / History / Seed` 及 Tea、Chase1、Finale 死亡计数。恢复时 `OnRunStarted` 触发墓园 FullSync |
| NPC 数值 | `NpcStatsConfig.settings` 提供公式参数，`NpcStateModel.Get / Set` 管理 energy、hunger、affection、trust、suspicion、detection、control、anxiety |
| 任务板与音乐 | `SocialCoordinator.Fixed / Board` 持有固定任务、委托及当日已用种类。`StoryBgmController` 持有当前声道、MusicArbiter、延迟和持续 cue，以及独占歌曲播放位置 |

## 何时记录

`MenuSceneFlow.CompleteEnding` 调用时机：Ending A 在 Credits 自然结束或被允许 Skip 后；**Ending B（会话 E 起）在 Credits 与地窖一幕之后、黑场里回家（传送到 `WakeSpawn`、时钟 08:30）时才调用**，所以 `story:ending_b_complete` 在那一刻发出，不是 Credits 结束时。只有**正式穿门**（`EndingEntry.Door`）才写入永久进度并发出信号：

| 结局 | 写入 | 信号 |
| --- | --- | --- |
| A（冷白出口，回到菜单） | `endingACompleted`、`farmLifeUnlocked`、`revealedMenuUnlocked` 全部为 true | `story:ending_a_complete` |
| B（返回地下室，留下） | `endingBCompleted` | `story:ending_b_complete` |

通过 Preview 或使用了 Finale 调试访问后的穿门只影响当前会话：Ending A 仍让本次会话的菜单变为 Revealed（`revealedThisSession`），但不写盘，导演的自动存档也会关闭。StoryGameplay 和 SandboxGameplay 中的正式穿门都会记录。

## 菜单如何使用进度

`MenuSceneFlow.ApplyMenuProgress` 在激活菜单时调用 `MenuController.SetProgress(revealed, farmLife)`：

- `revealed = revealedThisSession || revealedMenuUnlocked || 模拟解锁`：标题 FarmSide / A Tribute to MiSide、Start 改为 Restart、Revealed 道具（见 Menu.md「Revealed 细节」）。
- `farmLife = farmLifeUnlocked || 模拟解锁`：番茄篮上的 "Fresh today" 价签换成 Farm Life 小木牌（M7；四个木箱不动）。

| 进度 | 菜单 |
| --- | --- |
| 未完成 A | Initial：Sunshine Farm、Start，无 Farm Life |
| 本次会话正式穿门完成 A | Revealed；Farm Life 已解锁（即使写盘失败也在本次会话有效），回到 Home 时出现 |
| 本次会话用 Preview 或调试访问完成 A | Revealed；不解锁 Farm Life |
| 已写盘完成 A | Revealed、Restart、Farm Life |
| 只完成 B | 仍为 Initial（B 不解锁菜单） |

## Farm Life 模式

`FarmRunMode.FarmLife`，从菜单的 Farm Life 按钮进入：

- 前置：`FarmEntryBlocker(farmLife: true)` 要求 `FarmLifeAvailable`，否则在招牌上显示 `Farm entry is unavailable.`，Console 写 `Farm Life is locked.`。
- 场景：Main + Indoor、Outdoor、NPC，**不加载 Finale**。NPC 场景中的 `FinaleSceneLoader` 与所有 `StoryRunner` 停用，导演以 sandbox 会话配置（无主线）。
- 时间：Main GameClock 从 Sandbox 的起始时刻自由推进；`TimeRules` 不启用。
- 出生点：`Shicheng_NPC/StoryPoints/PlayerSpawns/WakeSpawn`（P0 起与 Day 1 共用，见 [StoryPoints.md](../StoryPoints.md)），必须存在、启用并已 Confirm，且有水平朝向；缺失时回退一个版本，依次使用旧的 `FarmLife_PlayerSpawn`、`Day1_PlayerSpawn` 并在 Console 警告；都没有时转场回滚到菜单并在 Console 说明缺项。

## 结局后的自由游玩

| 模式 | 来源 | 说明 |
| --- | --- | --- |
| `PostEndingFreeRoam`（V0.2 B03 起 Ending A 不再进入此模式） | 旧：Ending A | 旧行为：菜单页面隐藏（`HideEndingPages`，已删除），释放菜单天空，GameClock 自由推进，Courtyard 5×5 隐形墙。**现在 Ending A 的 Credits 结束后直接是 `Menu` 模式 + 完整 Revealed Home**（`MenuController.RestoreHomeAfterEnding`），走动由 `MenuMoveBounds` 负责（Ending A 半径），Restart / Farm Life 走普通 `FarmEntryBlocker` 通道。栗子仍是菜单里的同一个实例。`ReturnToMenu` 的庭院分支仍保留（枚举值与分支未删）。 |
| `EndingBFreeRoam` | Ending B | 会话 E 流程：封门 → 全屏 Credits（`EndingBCreditsRig`）→ 地窖一幕（`CellarB`）→ 黑场回家（`PostCreditsHandoff`：玩家到 `WakeSpawn`，栗子到 `bed_side`，day + 1，发 `day_tick`）→ 晨起两句 `ending_b_house`（`EpilogueB`，说完发 `story:farm_life_begin`；移动从睁眼起就放开）→ Farm Life（栗子交还导演，恢复 Reaction 与日常）。D3-07/13 须验证即使收到旧警报或 Control 触顶，也不会重新触发危险茶或逃亡剧情（`MainLineLogic.Blocked`）。S2 / P1：《夢灯籠》从传送回去的那一刻起整曲跨封门 / Credits 至 Farm Life 不切歌（代码已改、未实机）。 |

## 编辑器工具

`FarmSide → Tools → Debug → Progress`：

| 命令 | 作用 |
| --- | --- |
| Log Free Roam State | Play 时打印模式、结局阶段、移动锁定、各 locomotion provider、XRI 动作启用数与已存进度 |
| Simulate Unlocked Menu | Play 时切换「模拟解锁」（Revealed + Farm Life），只影响当前会话，不写盘 |
| Reset M6 Completion Records | 确认后只重置统一文件中的结局块，保留剧情断点和提示记录 |

## 验收

1. 删除进度后启动：Initial 菜单、Start，无 Farm Life。
2. 正式穿冷白门完成 A：回到 Revealed 菜单，三句祝贺后自动 Credits，进入自由游玩；重启后仍为 Revealed，并出现 Farm Life。
3. 用 Preview Ending A 或调试访问后穿门：本次会话 Revealed，重启后恢复 Initial。
4. 完成 B：重启后菜单不变（Initial），`endingBCompleted` 为 true（用 Log Free Roam State 查看）。
5. Farm Life：进入无主线农场，不加载 Finale，出生在 `WakeSpawn`（旧场景回退到 `FarmLife_PlayerSpawn` / `Day1_PlayerSpawn` 并警告）；点位缺失时回滚到菜单并给出提示。
6. 手动把进度文件改坏或删除主文件只留 `.bak`，确认警告与回退行为符合上表。
