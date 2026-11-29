# FarmSide 结局进度与菜单解锁（M6）

> 本文档于 M7 时根据代码重建（原文件未提交到仓库）。依据：`Menu/Runtime/EndingProgress.cs`、`MenuSceneFlow.cs`、`MenuSceneFlow.Endings.cs`、`MenuSceneFlow.FreeRoam.cs`、`Menu/Editor/EndingProgressTools.cs`。菜单表现见 [Menu.md](Menu.md)，结局演出见 [Finale.md](Finale.md)。

## 永久进度文件

| 项 | 内容 |
| --- | --- |
| 路径 | `Application.persistentDataPath/farm_side_ending_progress.json`（另有 `.tmp`、`.bak`） |
| 格式 | JSON：`version`（当前 1）、`endingACompleted`、`endingBCompleted`、`farmLifeUnlocked`、`revealedMenuUnlocked` |
| 读取 | 主文件不存在时读 `.bak`；都不存在时使用默认值（全部未完成）。读取时 `farmLifeUnlocked` 与 `revealedMenuUnlocked` 一律由 `endingACompleted` 推出 |
| 损坏或无效 | Console 警告，本次运行使用默认值，不覆盖文件 |
| 更新版本的文件 | 以只读方式运行：使用默认值，之后的完成记录不写盘，原文件保留 |
| 写入 | 先写 `.tmp` 并 Flush；已有主文件时改名为 `.bak`；再把 `.tmp` 改名为主文件。任一步失败只打警告，解锁在本次会话内仍然有效 |

进度与剧情存档、团队存档互相独立；Start / Restart 不会清除它。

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
| Reset M6 Completion Records | 确认后删除本项目 Editor 下的进度文件（含 `.tmp`、`.bak`），下次启动重新锁定；不影响剧情与团队存档 |

## 验收

1. 删除进度后启动：Initial 菜单、Start，无 Farm Life。
2. 正式穿冷白门完成 A：回到 Revealed 菜单，三句祝贺后自动 Credits，进入自由游玩；重启后仍为 Revealed，并出现 Farm Life。
3. 用 Preview Ending A 或调试访问后穿门：本次会话 Revealed，重启后恢复 Initial。
4. 完成 B：重启后菜单不变（Initial），`endingBCompleted` 为 true（用 Log Free Roam State 查看）。
5. Farm Life：进入无主线农场，不加载 Finale，出生在 `WakeSpawn`（旧场景回退到 `FarmLife_PlayerSpawn` / `Day1_PlayerSpawn` 并警告）；点位缺失时回滚到菜单并给出提示。
6. 手动把进度文件改坏或删除主文件只留 `.bak`，确认警告与回退行为符合上表。
