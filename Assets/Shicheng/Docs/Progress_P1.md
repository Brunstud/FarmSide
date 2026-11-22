# P1-a 进度：状态系统迁移、日常表、身份系统（+ P1-a 补丁，见第 9 节）

> 2026-11-21 · 负责人：Shicheng（Claude 无人值守执行）
> 依据：KuriStateSystem.md v1.1、StoryMasterOutline.md v0.3（0.3、8 节）、Finale.md M7、KuriCharacterBible.md 第 32 节
> 规则：只改 `Assets/Shicheng/`；不动 git、不开 Unity；场景改动写成菜单命令；离线编译 0 错误（含正式版构建宏）；离线测试基线 8 个失败以外不新增失败。

## 1. 清单

- [x] 1 状态系统迁移：8 个存储状态 + mood 推导；阶段规则；身份更替重置；rewards.csv 新列（兼容旧列）；reactions.story；day1.story；存档 v2；F1 面板；信号面板「状态」区
- [x] 2 日常表：需求优先 → 按时段权重随机、不连续重复；英文标签（无方括号、字幕英文字体）；affection ≥ 67 时 50% 邀请；只在自由模式运行
- [x] 3 身份系统 SunshineRegistry + 墓园同步 + 手表 / Finale 名字来源 + 存档 + 菜单 Start / Restart 重置
- [x] 4 文档：KuriStateSystem.md（已实现 + 第 10 节偏差）、StorySystem.md 第 3 节（重写，并同步第 4、6 节）、Finale.md M7、TODO_Shicheng.md、本文件

## 2. 当前进行中

全部完成。没有进行中的子任务。下一步：你在 Unity 里按第 6 节执行，按第 7 节验证。

## 3. 改动文件

新增：
- `Story/Core/DailyRoutine.cs`：`DailyPlanner`（自由模式日常：需求 → 加权随机 → [邀请] → goto → act 游戏分钟）。
- `Story/Identity/FarmSide.Story.Identity.asmref`：把 Identity 文件夹并入 `FarmSide.Story.Core` 程序集（测试可直接引用）。
- `Story/Identity/SunshineIdentity.cs`：一局的身份（纯逻辑）：名字池打乱、#1–#3、#5 起、RecordDeath、计数、快照 / 恢复。
- `Story/Identity/SunshineRegistry.cs`：静态门面（`SubsystemRegistration` 清空、`BeforeSceneLoad` 开一局），名字池读取，事件。
- `Story/Identity/GraveyardSync.cs`：`IGraveSink` + 全量同步 / 逐个补墓的逻辑（可用假墓园测试）。
- `Story/Runtime/IdentityBindings.cs`：`PlayerIdentity.Provider`、`IGraveyard` 适配与 `Graveyard.Registered` 订阅（`AfterAssembliesLoaded`）。
- `Story/Resources/SunshineNames.csv`：45 个名字（多国、2–5 个字母为主、无 Sora）。
- `Story/Tests/EditMode/P1StateRoutineIdentityTests.cs`：22 个用例。
- `Docs/Progress_P1.md`（本文件）。

修改：
- `Story/Core/NpcState.cs`：重写。`NpcStat` = energy、hunger、affection、trust、suspicion、detection、control、anxiety；`StatPhase`、`ControlTier`；`NpcStatsSettings` 全部新参数；
  `NpcStateModel`：只升规则、control 下限、affection 锁定、`Mood` / `CheckP` / `Tier`、`WantsSleep`（睡眠硬规则 + 时钟跳转模拟）、detection → `kuri:hm` / `story:caught`、
  control 积分、anxiety 共处积分、设定模式固定值、`ResetForIdentity`、`OnAssignedTaskCompleted`；黑板镜像增加 `mood`、`control_tier`；写已删除的键会警告。
- `Story/Core/Routine.cs`：`ActivityDef` 读第 8 节的列（window、weight、game_minutes、energy_per_game_hour、point），`ActivityTable.Ordered`；活动点位校验。
- `Story/Core/Rewards.cs`：列 affection / trust / suspicion；旧表头可读（longing 忽略 + 警告）。
- `Story/Core/StorySave.cs`：版本 2；control 下限、身份快照；版本 1 迁移。
- `Story/Core/Steps.cs`：急躁提醒的键 longing → anxiety。
- `Story/Runtime/NpcDirector.cs`：阶段判定、时钟小时数、玩家视锥、日常选择（daily / schedule / off）、身份更替重置、rewards 只在非 Day 1–2 生效、存档带身份、调试 API `SetStat` / `SimulateDeath`。
- `Story/Runtime/NpcFaceDriver.cs`：只按 mood（去掉冷脸和面具裂缝闪烁）。
- `Story/Runtime/StoryDebugOverlay.cs`（F1）：8 个状态条、阶段、身份、mood、P、control 等级名和下限、是否想睡、日常模式和候选。
- `Story/Runtime/ActivityLabel.cs`、`Story/Runtime/NpcActor.cs`：头顶标签用字幕英文字体，去掉方括号。
- `Story/Editor/StorySignalPanel.cs`：新「状态 State」区（滑条、身份、墓园状态、模拟死亡按钮、写任意黑板键，例如 `day = 3`）。
- `Story/Editor/StoryIntegrationCheck.cs`：NPC 自发信号表加 `kuri:hm`。
- `Finale/Runtime/CopyRegistry.cs`：名字来源改为 SunshineRegistry；终局内死亡 `RecordDeath(Finale)`。
- `Menu/Runtime/MenuController.cs`：Start / Restart 时 `SunshineRegistry.Reset()`。
- 数据：`NpcStatsConfig.asset`（按新字段重写，数值 = 设计默认值）、`rewards.csv`、`reactions.story`、`Scripts/day1.story`、`activities.csv`、`schedule.csv`（注释）、`lines.csv`（备注）。
- 测试：`P2StateTests.cs`（状态模型部分按新规则重写；日程测试里体力阈值 15 → 5）、`P3aTests.cs`（奖励测试改新列 + 旧列兼容 + 被抓按行为）、`P3bTests.cs`（trust 55 → 75、MaskCrack → Control、奖励表头）、`P2DirectorTests.cs`（longing → anxiety、mask_crack → control）。
- 文档：`KuriStateSystem.md`、`StorySystem.md`、`Finale.md`、`TODO_Shicheng.md`。

不是我改的：`Assets/Shicheng/Scenes/Shicheng_NPC.unity` 在本次工作期间（13:15）被 Unity 保存过（bedroom_door、house_back 等点位被摆放并标记 configured），看起来是你在 Unity 里摆点位。我没有碰它。

## 4. 决策记录

| 问题 | 选择 | 理由 |
|---|---|---|
| Identity 放在哪个程序集 | `Story/Identity/` 用 `.asmref` 并入 `FarmSide.Story.Core`；墓园 / 手表的接线放 `Story/Runtime/IdentityBindings.cs`（Assembly-CSharp） | 规格要求路径在 Story/Identity；Core 已被测试程序集引用，纯逻辑可离线测；`IGraveyard` 在 Assembly-CSharp，asmdef 引不到，所以用 `IGraveSink` 接口 + 运行时适配器 |
| 墓园补发 | 新一局 / 读档 / `Graveyard.Registered` → 全量同步；之后每次死亡 AddGrave；若死亡时发现是还没同步过的墓园，只做全量同步（已包含这次死亡） | 避免重复加墓；顺序固定，同一种子重复注册得到同样的调用序列 |
| 体力"按游戏小时" | 每帧读 GameClock 走过的小时数；时钟跳转（比流速快）时按睡眠规则 0.25 h 一步模拟 | 否则玩家 22:30 上床一跳到 08:30，她会被当作清醒 10 小时、早上体力为 0、直接去睡，早安就没了 |
| 08:00 必起 | 判定为时钟**经过** 08:00 | 若按"08:00 之后醒着"判断，白天小睡会立刻被叫醒，形成循环 |
| 01:00 必睡与 ≥ 90 起床冲突 | 01:00–08:00 内睡足起床后，同一晚不再被 01:00 规则拉回去 | 两条硬规则同时成立时会每帧来回切换 |
| Day 1–2 的 anxiety | 照常积累（剧情任务中 = 共处） | 第 5 节只说 affection 由剧情写入；不积累的话追逐战 1 几乎都是低档 |
| Day 1–2 的 rewards.csv、被动 affection | 不生效 | "Day 1–2 只有 affection 由剧情写入" |
| Day 1–2 的日常 | 正式剧情会话里不运行；不在自由模式的单独测试场景仍用旧 schedule.csv | 规格"Day 1–2 由剧情控制"；保留测试场景原行为，最容易回退 |
| 同时有多个可疑行为 | 写入最重的一项 | 一次"被发现"是一次事件；累加会出现一次 +40 的跳变 |
| "她从没带你去过的地方" | 用 NpcStatsConfig.suspiciousAreas 列表表示 | 现在没有"带去过"的记录；列表可在 Inspector 改 |
| 互相可见 | 她的视野射线（已有）+ 玩家相机视锥 ±55°（`playerViewAngle` 110°） | 视线对称，不必再打一条射线 |
| 旧信号 env:flicker、story:suspicion_max | 保留 | 新设计没提到，但场景 / 集成清单可能已订阅；删除不可逆，保留无害 |
| 冷脸、面具裂缝闪烁 | 删除 | 依附于已删除的 suspicion 衰减和 mask_crack；control 等级表现是 P2 |
| 对话距离 | 固定 2.0 m（`talkDistance`） | 原来随 mask_crack 缩短；按 control 等级缩短属于 P2 的等级行为 |
| react_hungry_player | 加 `mode.free` | trust 起点从 20 变成 70，不加条件会在 Day 1 第一分钟就触发 |
| react_gift 的亲近台词 | `trust >= 60` → `affection >= 67` | trust 起点 70 会让门槛失效；亲密程度本来就是 affection 的含义 |
| react_longing | 注释为 P2 占位（找人 / 查看系统） | longing 删除；规格允许"注释为 P2 占位" |
| react_caught 的 `add mask_crack 3` | 删除（control 现在自己从 suspicion 积分） | mask_crack 删除 |
| rewards.csv 内容 | 家务 / 喂动物 affection +1；喜欢的东西（胡萝卜、番茄 +4，蜂蜜、甜食 +5）；删除 lesson_done（trust 只由委托增加）和 story:caught（改为按行为） | 对应 D3-01 和 3.3；trust 不能再由家务涨，suspicion 不能再降 |
| NpcStatsConfig.asset | 直接按新字段重写（数值 = 设计默认值） | 旧 asset 里的 energy 80、trust 20 会覆盖新默认值；规则只禁止编辑 .unity / .prefab |
| 存档版本 1 | longing / mask_crack / mood 丢弃并警告；缺少的状态取当前身份默认值；文件里完全没有状态时不改动 | 规格；最后一条保持旧测试 OlderFileWithMissingFields 的约定 |
| Finale 的初始机器人名字 | #1–#3 + 终局前死者，数量仍为 InitialRobotCount（4），不够时**循环** | 规格"不改机器人数量与清算行为"；若不补满，第 4 个 UV 留言不会初始化。代价：没死过时第 4 个机器人和名字墙重复 #1 的名字（P3 分层后消失） |
| 名字池 | `Resources/SunshineNames.csv`（name,origin），代码里有同样的内置列表 | 可编辑的资源；没有资源时也能跑；测试保证两者一致 |
| 种子 | `Guid.NewGuid().GetHashCode()`；Menu Start / Restart 重置，Farm Life 不重置 | 规格只要求 Start / Restart |
| 不连续重复 | 只剩一个可做的活动时允许重复 | 否则她会站着发呆（例如 22:00–23:00 阴天只有 read） |
| 没有可做的活动 | 返回空（她原地等），每小时最多记一次日志 | 例如 06:00 起床后到 07:00 之前表里没有活动 |
| 活动时长 | 游戏分钟 ÷ 当前时钟速度（不流动时用 idleMinutesPerSecond） | 表里是游戏分钟 |
| 邀请台词 | reactions.story 里的 `routine_invite_tea` / `routine_invite_stargaze`（priority=routine，只供调用），内联英文台词 + tone | 和早安 / 晚安一样放在 reactions，TTS 导出会自动带上 |
| 晴天 | 黑板键 `weather.clear`，没有这个键 = 晴天 | 项目里没有天气系统 |

## 5. 编译与测试

- **最终**：6 个程序集 0 错误；Story.Core + KuriSubtitle + Assembly-CSharp 按正式版玩家构建宏（去掉 UNITY_EDITOR* / DEVELOPMENT_BUILD）再编译一次，0 错误。
- 离线测试 **PASS 269 / FAIL 8**；8 个失败与基线完全相同（SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.ShippedTestScriptValidatesAgainstShippedLines：JsonUtility / Application 原生调用）。
- 新增 22 个用例全过（P1SleepAndIdentityStateTests 5、P1DailyRoutineTests 7、P1IdentityTests 7、P1SaveMigrationTests 3）；改写后的 StateModelTests 14 个、RewardTests 6 个全过。
- day1.story + reactions.story 校验：26 个任务（删 react_longing、加 2 个邀请任务），0 错误 0 警告。
- 基线（改动前）：0 错误；PASS 241 / FAIL 8。
- 工具：scratchpad 的 `cc.py`（新增：Story/Identity 归入 Core；环境变量 `PLAYER=1` 去掉编辑器宏）、`rt.sh`、`runner/Validate.exe`，思路同 Progress_P0 第 5 节。

## 6. 需要你在 Unity 里执行的命令（按顺序）

1. 等 Unity 重新编译，Console 没有编译错误（新文件夹 `Story/Identity/`、`.asmref` 和各 .meta 会自动生成）。
2. 选中 `Story/Data/NpcStatsConfig.asset` 看 Inspector：energy 90、trust 起点 70、sleepBelow 10 等新字段齐全（如果 Unity 在我重写前把旧版本缓存了，右键 Reimport 一次）。
3. **Test Runner → EditMode → Run All**。重点看：P1 的 22 个新用例；离线跑不了的 8 个（SaveTests ×6 会用到新的存档版本 2，VoiceTests、ParserTests 照旧）。
4. **FarmSide → Tools → Validation → Story → Validate All Scripts**：应 0 错误。
5. （可选）**FarmSide → Tools → Story → Export TTS Script**：把两句新的邀请台词（L_r_invite_tea、L_r_invite_stargaze）导出给 Fish Audio。
6. （可选）**FarmSide → Tools → Story → Export Signal Catalog**：重新生成 SignalCatalog.md（这次信号没有变，内容应基本不变）。
7. 按第 7 节验证。

## 7. 用调试面板验证

**状态**
1. Main + **Start** 进入 Day 1。F1 面板 `State` 行：phase **Story**，you are **#5 <名字>**，trust 70、affection 30、mood 58、P 0.00、control tier 0 none。
2. 抬左手看手表：表下的名字 = 面板里的 #5 名字。
3. 打开 **FarmSide → Debug → Story Signal Panel**，展开「状态 State」：拖 suspicion 到 100 → F1 里 P 变大；Day 1 里 control 不会涨（phase Story）。
4. 用面板「推进」里的 Send any signal 发 `item_pickup:gate_key`，站在她面前：Day 1 detection 不动（Day 3 才启用）。
5. 状态区的「Set key」行填 `day` = `3` 点 Set（单独测试场景也可以用 debugStart 写 `day=3`），phase 变成 **Free**、日常启动：再拿着 gate_key 站到她视野里 8 m 内 → detection 上升，50 时 Console 出现 `kuri:hm`，100 时 `story:caught`、suspicion +10、detection 归零；suspicion > 30 后 control 开始缓慢增加，等级名随之变化。

**日常**（phase Free，或 Sandbox / Farm Life）
6. F1 `Activity` 行显示 `routine [daily]`、当前活动、原因和候选（picked from: …）。她走到点位，头顶是英文标签（无方括号，例如 `Tending the field…`）。
7. 连续观察几次：不会连续两次做同一件事；时段外的活动不会出现。
8. 状态区把 hunger 拖到 80（白天）→ 去 `kitchen_stove` "Cooking…" → `dining_table` "Eating…" → hunger 归零。22:00 以后拖到 80 不会做饭。
9. 把 energy 拖到 5 → 走到 `study_room` "Zzz…"，F1 `sleep wanted`；拖到 95 → 起床继续日常。或用 F6 / F8 让时钟流到 01:00 → 她去睡。
10. affection 拖到 80，时钟到 14:00–22:00：轮到 tea 时约一半概率先走到你面前说 "I'm making tea by the fire, Sunshine. Want to sit with me for a bit?"。
11. Day 3 的正式剧情里 Day 1–2 不会出现日常（F1 显示 `off (Day 1-2)`）。

**模拟死亡**
12. 状态区点「Tea」：Console `[Identity] #5 X died; you are now #6 Y`；手表名字 1 秒内变成 Y；F1 显示 #6、trust 60、affection 30、control 下限 20；suspicion / detection / anxiety 归零，energy / hunger 不变。
13. 墓园场景已加载时：状态区显示 `Graveyard connected: 1 grave(s)`，墓园里出现 X 的新墓；Sora 的墓和 #1–#3 三块小墓写着面板里的名字。墓园后加载时，注册那一刻会按顺序补齐全部墓。
14. 「Chase1」：#7，trust 50，control 下限仍是 20；「Finale」同理。墓位用完后名字写到纪念碑（Console 提示）。
15. 回菜单按 **Restart / Start**：新的一局，名字池重新打乱，回到 #5，墓园清空重建。
16. F5 存档 → 模拟一次死亡 → F9 读档：名字、编号、死亡记录和状态都回到存档时。

## 8. 交接说明 / 已知问题

- 尚未在 Unity 里实测（只做了离线编译和纯逻辑测试）：NpcDirector 的阶段判定、玩家视锥、时钟跳转、日常的实际走位、F1 / 信号面板 UI、手表换名、墓园调用、Finale 名字。
- ~~Finale：没死过时第 4 个机器人和名字墙会重复 #1 的名字~~ → P1-a 补丁已按 M7.3 分层（第 9 节）；`FinaleConfig.characterNames` 不再使用。
- 头顶标签改用字幕英文字体（`SubtitleFontSet.Resolve(null, En)`）：需要在 Quest 上看一下可读性。
- ~~对话距离暂时固定 2.0 m~~（P1-a 补丁：按 affection + control）；control 等级行为、`kuri:hm` 表现、找人 / 查看、委托系统、危险茶和追逐战 1 的死亡调用都是 P2 / P3（已写进 TODO_Shicheng.md）。
- ~~可疑区域 id 和关键道具 id 是按文档猜的默认值~~ → P1-a 补丁：区域改为 StoryZones，道具由 XR 选中物自动识别（第 9 节）。
- 日常没有活动可做时（例如 06:00–07:00）她原地站着，直到有活动进入时段。
- Day 1–2 的正式剧情没有日常；如果某个节拍之间需要她"自己做点事"，要在剧情里写。
- ~~`tts_export.*` 还是旧的导出结果~~ → P1-a 补丁已删除旧导出，Export TTS Script 改为每次清空后全量导出。

---

## 9. P1-a 补丁（2026-11-21）

依据：本次补丁任务说明、Finale.md M7.3、KuriStateSystem.md v1.2、StoryPoints.md「StoryZones」。规则同上（只改 `Assets/Shicheng/`，不动 git，不开 Unity，场景改动写成菜单命令）。

### 9.1 清单

- [x] 1 终局机器人数量和名字：按 M7.3 分层（A / B / C、上限、名字"最新替换最旧"、名字墙全量）；删除 baseCount = 4；上限和速度倍率进 FinaleConfig；数据全部来自 SunshineRegistry
- [x] 2 StoryZones：`Shicheng_NPC/StoryZones` + Setup / Add Box / Confirm / Validate 菜单；三维盒子、头显位置判定、0.3 s 防抖；`enter:` / `exit:` + `player.in.<zoneId>`；状态系统改读 StoryZone，删除按名字猜的区域 id
- [x] 3 关键道具：每帧读玩家 XR 交互器的 select 物 → ItemCatalog → `held.*` + `item_pickup` / `item_drop`（来源 System，和已有信号去重）；ItemCatalog 默认条目 + Validate；severity 在 NpcStatsConfig
- [x] 4 对话距离 d = 2.0 − 0.6·affection/100 − 0.4·max(0, control − 40)/60，限制在 [1.0, 2.0]；control > 40 时走到玩家正前方；F1 显示
- [x] 5 affection：启动 20；整次运行只增不减（换身份、Restart、Farm Life、结局 B 不重置）；不写磁盘，读档取 max；上限 100；`IAffectionPolicy` 预留减少
- [x] 6 Export TTS Script 每次清空导出目录后全量导出；删除旧的测试导出和测试台词
- [x] 7 TODO：P4「Day 1–2 等待表演」
- [x] 文档：本节、KuriStateSystem.md（3.3、3.5、第 4 节对话距离、5、6、7、10）、Finale.md M7（M7.2 / M7.3、第 4.2 / 7 / 9 节）、StorySystem.md（3.1、3.2、3.4、信号表、第 8 节导出）、StoryPoints.md「StoryZones」、StoryMasterOutline（D2-07、第 10、13 节）、TODO_Shicheng.md

### 9.2 改动文件

新增：
- `Story/Identity/FinaleRoster.cs`：终局分层纯逻辑（`Build`、`WallNames`、`FinaleRosterLimits`、`RobotLayer`）。
- `Story/Core/StoryZones.cs`：`StoryZoneDef`、`StoryZoneCatalog`（默认清单 study / basement / bedroom + 场景注册）、`StoryZoneMath`（三维盒子判定）、`ZoneTracker`（0.3 s 防抖）、`HeldItemTracker`（拿起 / 放下去重）、`AffectionMemory`、`IAffectionPolicy` / `GrowOnlyAffectionPolicy`。
- `Story/Runtime/StoryZone.cs`：区域组件（zoneId、severity、forbidden、enter / exit 信号开关、configured；Gizmo：红 = 禁区、蓝 = 普通；Play 时关掉盒子的 Collider）。
- `Scripts/Editor/StoryZonesSetup.cs`：Setup Story Zones、Add Box To Selected Story Zone、Confirm Selected Story Zones、Validate Story Zones。
- `Story/Tests/EditMode/P1aPatchTests.cs`：20 个用例。
- `Story/Tests/EditMode/Fixtures/test_lines.csv`：从 lines.csv 移出的测试台词（ParserTests 用）。

修改：
- Finale：`FinaleConfig.cs`（新字段见 Finale.md M7.3；`RobotLimit` 10 → 12；删除 baseCount / maxExtra / speedMin / speedMax / returnedNameIndex）、`CopyRegistry.cs`（`Roster`、`WallNames`、`TryGetDeath`、`SignerName`；死亡编号 = 本局第几次终局死亡）、`ChaserDirector.cs`（按层生成、层速度、身后补刷复制名单）、`Chaser.cs`（`Layer`）、`NameWall.cs`（新顺序）、`UVNote.cs`（`SignerName`）、`FinaleController.cs`（Ctrl+3 同时重画名字墙）、`FinaleDebugOverlay.cs`（显示每台机器人的层和名字）、`Editor/FinaleMenus.cs`、`Editor/FinaleHiddenClues.cs`（校验改用新字段）、`Data/FinaleConfig.asset`（新字段 = 设计值）。
- Story Core：`NpcState.cs`（区域 / 道具 / 对话距离 / affection 记忆与策略 / `Day` / `zoneHysteresis`）、`SignalMemory.cs`（`player.in.*` 只读、不存档）、`StorySave.cs`（affection 读档取 max，缺省保持当前值）、`SignalCatalog.cs`（enter:/exit:<区域> 和 item_pickup / item_drop 的负责人改为 Shicheng）。
- Story Runtime：`NpcDirector.cs`（接 AffectionMemory、`TrackZones`、`TrackHeldItems`、`trackHeldItems` 开关、`approachFrontal`）、`NpcActor.cs`（正面靠近）、`StoryDebugOverlay.cs`（F1：d、正面程度、所在区域、手里的东西；Ctrl+5/6 改成 enter/exit:basement，旧值自动迁移）、`ItemCatalog.cs`（默认条目、`HasNoRule`）。
- Story Editor：`StoryVoiceTools.cs`（全量导出 + 清空目录，删除 "(All)" 菜单）、`ItemCatalogMenu.cs`（Create 会补齐缺少的默认条目；新增 Validate Item Catalog）、`StoryIntegrationCheck.cs`（检查 StoryZones，删除 forbidden_* 检查）。
- 数据：`Story/Data/NpcStatsConfig.asset`（affection 20、suspiciousItems + fromDay、对话距离参数、zoneHysteresis；删除 suspiciousAreas / forbiddenPrefix）、`Story/Resources/FarmSideItemCatalog.asset`（加 fuse、study_key、gate_key、old_door_key）、`Story/Data/lines.csv`（只留正式的 L_r_* 台词）。
- 测试（规则改变导致的期望值更新）：`P2StateTests.cs`（affection 起点 20、mood 55、区域改用 basement / study）、`P1StateRoutineIdentityTests.cs`（换身份保持 affection、v1 存档不再默认 affection）、`P3aTests.cs`、`ParserTests.cs`（`FixtureTestScriptValidatesAgainstFixtureLines` 读 Fixtures/test_lines.csv）。

删除（第 6 项）：
- 旧的测试导出：`Story/Data/Export/tts_export.csv`、`tts_export.txt`、`tts_manifest.json`（及 3 个 .meta）。`.gitkeep` 保留。
- lines.csv 里的测试台词：**直接删除** 12 条（没有任何脚本或测试使用）：`L_intro_001`、`L_intro_002`、`L_intro_nudge`、`L_hurry`、`L_warm`、`L_cold`、`L_p2_morning_1`、`L_p2_morning_2`、`L_p2_nudge`、`L_p2_nudge_impatient`、`L_p2_idle`、`L_p3a_nudge`；
  **移到测试夹具** `Tests/EditMode/Fixtures/test_lines.csv` 14 条（`test_p1.story` 和 ParserTests 要用）：`L_p1_wake`、`L_p1_come`、`L_p1_nudge`、`L_p1_warm`、`L_p1_cold`、`L_p1_kitchen`、`L_p1_cook_done`、`L_p1_go_field`、`L_p1_hurry`、`L_p1_field`、`L_p1_done`、`L_csv_demo`、`L_p1_nudge_impatient`、`L_p1_hurry_impatient`。
  正式台词源（day1.story / reactions.story 的内联台词、lines.csv 的 11 条 `L_r_*`）没有动。

### 9.3 决策记录

| 问题 | 选择 | 理由 |
|---|---|---|
| 分层逻辑放哪 | `Story/Identity/FinaleRoster.cs`（Core 程序集） | 纯逻辑可离线测试；Finale 只负责生成和摆放 |
| "最新替换最旧" | 每层取来源列表（按时间）的最后 N 个 | 例：茶死 3 次，A 层 = 三个茶死者（#1、#2 被换掉）；追逐死 4 次且 A = 3，B = 最新 3 个 |
| C 层站哪 | 那次终局死亡的位置和朝向；死亡不是在本次加载的终局场景里发生的（例如面板模拟）→ 随机点 | 保留"死在哪里就站在哪里"；名单来自注册表，位置来自 CopyRegistry |
| 速度基准 | `robotReferenceSpeed` = 1.0 m/s × 层倍率 | 设计写"相对玩家"，但玩家 2.5 m/s，直接相乘会让 A 层 2.9 m/s（旧版 0.6–1.2）。默认保持原难度，改成 2.5 即严格按设计 |
| 身后补刷 | 复制名单里随机一台（同名同速） | 外观 = 死因 = 速度；旧版补刷固定用最慢速度，现在 A 层补刷会更快（已知问题） |
| maxActive | 10 → 12，与 totalCap 一致 | M7.3 总数 ≤ 12；Quest 吃不消时调低 maxActive（会同时限制名单） |
| UV 留言署名 | 保持 #1–#3 + 终局前死者循环（`UVSignerCount` = 4） | M7.4 的线索重排是 P3；保证 6 条 UV 留言照常初始化 |
| 区域判定 | 头显相机世界位置 vs 盒子（`InverseTransformPoint` 后比较，支持旋转和缩放） | 规格明确三维；不依赖物理触发器，也不需要玩家有 Collider / Player 标签 |
| 盒子 Collider | Play 时关掉 | 判定是纯数学；关掉后不会挡 NPC 视线射线（`queriesHitTriggers` 默认会命中触发器）或 XR 射线 |
| 区域进出信号 | 系统发 `enter:` / `exit:`（来源 System），状态模型同时直接更新 | 信号开关关掉时，`player.in.*` 和可疑判定照样工作；面板手动发 `enter:study` 也能模拟 |
| 未知区域 id 的 enter: | 不算可疑 | 规格"删除按名字猜的 AreaTrigger id"；`exit_*` 出口仍走 AreaTrigger |
| 道具识别 | XR Origin 下的 `XRBaseInteractor`（不含 Socket），每 2 s 重新收集，每帧读 `interactablesSelected` | Socket 也是交互器，但它"拿着"的东西不在玩家手里 |
| 和队友信号去重 | 发之前看 `held.<id>`：已经是同样的值就不发 | 队友的 item_pickup 先到、我们后到（或反过来）都只有一次 |
| study_key 规则 | 填了 `studykey`（场景里有 `StudyKey`） | 有确定的物体名；gate_key、old_door_key 场景里没有明确的物体，按规格留空，Validate 会提示 |
| hand_mirror Day 3 | `SuspiciousEntry.fromDay` = 3，状态模型读黑板 `day` | detection 本来也只在 Day 3 起运行，这里让规则显式、可配 |
| 正面靠近 | 方向 = 在"从玩家指向她"和"玩家视线正前方"之间按 max(0, control − 40)/60 插值，站在 d 处（NavMesh 采样），到点才算到达 | control ≤ 40 时与原行为完全相同 |
| affection 记忆 | 进程内静态 `AffectionMemory.Run`，NpcDirector 创建状态模型时接上 | 不写磁盘；测试用各自的实例，不会互相污染 |
| 调试面板拖低 affection | 允许（强制写入），记忆跟着变 | 方便测试；正常流程只增不减 |
| 结局 B 锁定 | 结局 B 自由生活里不变；之后 Farm Life 继续增加 | 规格"之后只能在 Farm Life 里继续增加，没有任何减少" |
| 读档 | affection = max(内存, 存档)；存档里没有 affection 时保持当前值 | 规格 |
| TTS 导出 | 一个菜单，先删目录里的所有旧文件（含 manifest），再全量导出，manifest 重新生成 | 规格；"语音过期"的提示以最后一次全量导出为准 |
| 测试台词 | 没人用的直接删；test_p1 需要的移到测试夹具 | 规格要删除测试台词，又要求不破坏现有测试 |

### 9.4 编译与测试

- 6 个程序集 0 错误；Story.Core + KuriSubtitle + Assembly-CSharp 按正式版构建宏再编译一次，0 错误。
- 离线测试 **PASS 289 / FAIL 8**：8 个失败与基线相同（SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests 那个读文件的用例——改名为 `FixtureTestScriptValidatesAgainstFixtureLines`，原因同前：`Application.dataPath` 离线不可用）。它的逻辑我用离线校验器单独跑过：test_p1.story + test_lines.csv 0 错误 0 警告。
- 新增 20 个用例全过：`P1aFinaleRosterTests` 6、`P1aStoryZoneTests` 7（含文档表与代码一致）、`P1aHeldItemTests` 3、`P1aTalkAndAffectionTests` 4。
- 正式脚本（day1.story + reactions.story）对瘦身后的 lines.csv 校验：26 个任务，0 错误 0 警告。
- 基线（改动前）：0 错误；PASS 269 / FAIL 8。
- `Scripts/Editor/StoryZonesSetup.cs` 和 `ItemCatalogMenu`、`StoryVoiceTools` 的菜单只能在 Unity 里验证（离线只编译）。

### 9.5 需要你在 Unity 里执行的命令（按顺序）

1. 等 Unity 重新编译，Console 没有编译错误。
2. 选中 `Story/Data/NpcStatsConfig.asset`、`Finale/Data/FinaleConfig.asset`、`Story/Resources/FarmSideItemCatalog.asset` 看 Inspector：NpcStatsConfig 的 affection = 20、suspiciousItems 带 fromDay（手镜 3）、Talk distance 五个参数、zoneHysteresis 0.3；FinaleConfig 的 layerACap 3 / teaExtraCap 1 / entryCap 6 / totalCap 12 / maxActive 12、三个层速度；如果显示的还是旧字段，右键 Reimport。
3. **Test Runner → EditMode → Run All**：重点看 P1a 的 20 个用例和 `ParserTests.FixtureTestScriptValidatesAgainstFixtureLines`。
4. **FarmSide → Open All Scenes**，然后 **FarmSide → Tools → Build → NPC → Setup Story Zones**：在 Shicheng_NPC 生成 `StoryZones/study`、`basement`、`bedroom`，各带一个 1×1×1 m 的 `Box`（在原点）。
5. **摆区域**（每个区域重复）：
   - 在 Hierarchy 选中 `StoryZones/<区域>/Box`，Scene 视图里用移动工具（W）把它放进房间，用缩放工具（R）或 Inspector 里 BoxCollider 的 **Size** 把它盖住整个房间：**底面贴地板、顶面贴天花板**，四面贴墙（门扇在外面）。红色框 = 禁区，蓝色框 = 普通区域。建议把 Box 的 Scale 保持 1，只改 BoxCollider 的 Size / Center。
   - L 形房间：选中区域（或它的一个 Box），**FarmSide → Tools → Build → NPC → Add Box To Selected Story Zone**，再摆第二个盒子。
   - 地下室：只盖地下室本身（楼梯只算下半段），不要伸进一楼；书房和卧室的盒子不要互相重叠。
   - 摆好后选中这几个区域，**FarmSide → Tools → Build → NPC → Confirm Selected Story Zones**。
6. **FarmSide → Tools → Validation → Story → Validate Story Zones**：应输出 `OK: 3 zone(s)`；然后保存 Shicheng_NPC。
7. **FarmSide → Tools → Build → Story → Create Item Catalog**（资产已存在时会补齐缺少的默认条目），然后 **FarmSide → Tools → Validation → Story → Validate Item Catalog**：会提示 `gate_key`、`old_door_key` 没有规则——在 `FarmSideItemCatalog` 里给它们填 Name Contains（物体名或父物体名的一段）或 Tags；`study_key` 我填了 `studykey`，请确认；`fuse` 排除了 FuseBox / FuseSlot / FuseInBox / FuseFeedback。
8. **FarmSide → Tools → Validation → Story → Validate All Scripts**：应 0 错误。
9. （可选）**FarmSide → Tools → Build → Story → Export TTS Script**：会先删掉 `Story/Data/Export/` 里的旧文件再全量导出（对话框会列出删了什么）。
10. （可选）**FarmSide → Tools → Validation → Story → Integration Check**、**Export Signal Catalog**：重新生成 Integration_Checklist.md / SignalCatalog.md（区域那一节会变成 StoryZones，enter:study 的负责人变成 Shicheng）。

### 9.6 验证步骤

**终局分层（用模拟死亡按钮组合测试）**

准备：Main + **Start** 进入（或任何有 NpcDirector 的场景），打开 **FarmSide → Debug → Story Signal Panel** 展开「状态」区；进入终局后按 **F11** 打开终局面板（`Robots:` 一行列出每台机器人的层和名字）。每组测试前回菜单按 **Restart**（新的一局），或者在终局里模拟死亡后按 **Ctrl+3**（按当前名单重新生成本轮，并重画名字墙）。

| 组合（先点这些按钮，再进终局或按 Ctrl+3） | 期望的 Robots | 期望的名字墙 |
|---|---|---|
| 不点 | A:#1 A:#2 B:#3（3 台，名字不重复） | #1 #2 #3（划掉）、Sora（不划） |
| Tea ×1 | A:#1 A:#2 A:茶1、B:#3（4 台） | …、Sora、茶1（划掉） |
| Tea ×3 | A:茶1 A:茶2 A:茶3、B:#3（4 台；#1、#2 被最新的替换） | …、Sora、茶1 茶2 茶3 |
| Chase1 ×2 | A:#1 A:#2、B:#3 B:追1 B:追2（5 台） | …、Sora、追1 追2 |
| Tea ×1 + Chase1 ×4 | A 3 台、B:追2 追3 追4（A+B = 6，A 优先） | …、Sora、5 个死者按时间顺序 |
| 上一行 + Finale ×8（面板点或终局里 Ctrl+0） | A 3、B 3、C 6 台 = 12 台；C 是最新的 6 个终局死者 | 全部 16 个名字，自动分列缩小；第 k 次终局死亡带第 k 句遗言（前 6 次） |

- 终局里真实死亡（被抓 / Ctrl+0）：醒来后新的 C 机器人站在死亡位置，Console `[Finale] … stands 0.x m from their death spot`；`round N: … chaser(s) (A a, B b, C c)`。
- 速度：Play 中选中机器人（`Finale_Root/…/Chaser(Clone)`），看 NavMeshAgent 的 **Speed**：A ≈ 1.15、B ≈ 1.0、C ≈ 0.75（±5%，基准 1.0 m/s）。
- 面板模拟的终局死亡没有死亡位置 → 那台 C 机器人在随机点。

**StoryZones**
1. Day 3（状态区 Set key `day` = `3`）或任意场景 Play，F1 看 `Zones:` 一行。走进书房：约 0.3 s 后显示 `study`，Signal Panel 的 Log 出现 `enter:study`（来源 System），黑板 `player.in.study` = true；走出去出现 `exit:study`。在门口来回晃（< 0.3 s）不会刷信号。
2. 站在书房正上方 / 正下方的另一层：不会进 study（三维判定）。
3. Day 3 在书房里让她看见你 → detection 上升，满 100 时 suspicion +10；地下室 +20；卧室不会涨 detection。

**关键道具**
4. 用手（或射线）抓起保险丝：F1 `holding: fuse`，Log 出现 `item_pickup:fuse`（System），黑板 `held.fuse` = true；放下出现 `item_drop:fuse`。队友的交互同时发同名信号时 Log 里只有一条。
5. 手镜：Day 1–2 拿着不算可疑（F1 的 holding_suspicious_item 为 false），Day 3 起算。

**对话距离**
6. 状态区把 affection 拖到 0 / 100、control 拖到 40 / 70 / 100，F1 `talk d` 分别是 2.00 / 1.40 / … / 1.00；让她 `approach player`（或等早安）时停下的距离随之变化；control ≥ 70 时她会绕到你视线正前方停下。

**affection**
7. Main + Start：F1 affection = 20。拖到 45 → 面板「Tea」模拟死亡：affection 仍是 45（trust、control 下限照规则变）。回菜单 Restart：仍是 45。进入 Farm Life：仍是 45。退出 Play 再进：回到 20。
8. F5 存档（affection 45）→ 拖到 60 → F9 读档：仍是 60（取较大值）。

### 9.7 已知问题 / 交接

- 未在 Unity 实测：StoryZone 的 Gizmo 和菜单、XR 交互器读取（只在 XR Origin 下找，不含 Socket）、正面靠近的走位、终局按层生成和名字墙排版、Export TTS 清空目录。
- `gate_key`、`old_door_key` 的 ItemCatalog 规则为空：在你填写之前，拿着它们不会被系统识别（队友发的 item_pickup 仍然有效）。
- 速度基准 `robotReferenceSpeed` = 1.0 m/s（保持旧难度）；严格按"相对玩家"需要改成 2.5，难度会大幅上升，建议实测后决定。
- 身后补刷的机器人现在用它所复制那一层的速度（以前固定用最慢速度），A 层补刷会更快。
- 终局里用面板模拟的死亡不会自动刷新已经生成的机器人和名字墙，按 Ctrl+3；模拟的终局死亡没有死亡位置。
- StoryZone 的盒子 Collider 在 Play 时被关掉（判定只用变换）。如果以后有其他系统想用这些触发器，需要改这个行为。
- `held.*` 不存档：读档时清空道具跟踪，手里正拿着的东西会在下一帧重新发一次 `item_pickup`（剧情如果在等这个信号会被满足一次）。
- `in_forbidden_zone` 现在只看 study / basement；reactions.story 里的 `react_forbidden` 和 L_r_forbid_* 台词（中文，非本次范围）会在这两个区域触发。
- Integration_Checklist.md、SignalCatalog.md 是生成文件，本次没有手改，重新执行对应菜单即可更新。

---

# P1-b 进度：Day 2 剧情（2026-11-21 起）

> 依据：StoryMasterOutline v0.3（0.2、0.4、D2-01 ~ D2-08、第 13 节）、KuriCharacterBible（2、7、9、10、14、15、26、27、29、32 章）、KuriStateSystem v1.2。
> 前置检查：P1-a（状态系统迁移、日常表、身份系统 SunshineRegistry）**已完成**（见本文件上半部分），所以 P1-b 的代码部分照常进行。
> 离线工具：scratchpad 的 `cc.py` / `rt.sh` / `runner`（从 P1-a 补丁会话复制）。基线：6 个程序集 0 错误；离线测试 PASS 289 / FAIL 8（8 个离线限制，同 P1-a）。

## P1-b.1 清单

- [x] 1 Day2_BeatSheet.md
- [x] 2 day2.story（D2-01 ~ D2-08；87 句配音台词 + 13 句心声；壁炉长谈本节拍 36 句）
- [x] 3 代码：offstage / onstage、goto|approach `on_see=`、wait_gaze、lead `missing=`、离场时导演不跑 Routine / 用身体的 Reaction、sleep.hold、调试面板（正在等待 / Jump To Task）
- [x] 4 EditMode 测试（P1bDay2Tests.cs）；离线编译 0 错误（含正式版宏）；day1 + day2 + reactions 联合校验 0 错误 0 警告；离线测试 PASS 323 / FAIL 8（同基线）
- [x] 5 文档：SignalCatalog（离线重新导出）、StorySystem 第 18 节、Outline / StoryPoints 第 13 节"谁在用"列（无新点位）、TODO、本文件

## P1-b.2 当前进行中

全部完成。下一步：你在 Unity 里按 P1-b.6 执行，按 Day2_BeatSheet.md 第 3 节走一遍。

## P1-b.3 改动文件

新增：
- `Story/Data/Scripts/day2.story`（+ 自建的 `.meta`，GUID 98f408e23bfc44d5b0517ced5fbc1529）：D2-01 ~ D2-08，10 个任务（8 个节拍 + `d2_spotted`、`d2_goodnight_soft` 两个只供 call 的任务）。
- `Story/Core/Stage.cs`：`IStageActor`、`IGazeActor`、`Stage`（`npc.offstage`）、`SightWatch`（on_see 的视线判断 + `debug.sees_player`）、`OffstageStep`、`OnstageStep`、`WaitGazeStep`。
- `Story/Runtime/NpcActor.Stage.cs`：隐藏 / 恢复（Renderer、Collider、NavMeshAgent）、等玩家看不见再隐藏、移动指令自动回场、`PlayerGazeAngle`。
- `Story/Tests/EditMode/P1bDay2Tests.cs`：`P1bStageTests`（19 个测试，含 8 个参数化错误用例，共 26 次）、`P1bDay2Tests`（8 个，含 D2-08 四种分支走导演）。
- `Docs/Day2_BeatSheet.md`。

修改：
- `Core/StoryModel.cs`：`Step.UsesBody`。`Core/Steps.cs`：goto / approach 的 `OnSee`；非身体步骤 `UsesBody = false`。`Core/StoryParser.cs`：`offstage`、`onstage`、`wait_gaze`、`on_see=`、lead `missing=`。`Core/LeadStep.cs`：`MissingLine`。
- `Core/Director.cs`：离场时不跑 Routine、只启动不需要身体的 Reaction（`NeedsBody`，跟随 call）；镜像 `npc.offstage`；`AbortAll` 让她回场；`JumpToTask` 把更早加载的文件里的 once 剧情任务记为完成。
- `Core/SignalMemory.cs`：`npc.offstage`、`debug.sees_player` 只读、不存档。`Core/SleepRules.cs` + `Runtime/SleepController.cs`：`sleep.hold` → `SleepDecision.Held`。
- `Core/WaitInspector.cs`：`WaitKind.Sight` / `Gaze`、串联按钮 `WaitAction.Then`、看见按钮（走廊 / 书房 / 卧室 / 地下室）。`Runtime/StoryDebugController.cs`：执行串联按钮。`Core/SignalCatalog.cs`：`player.in.<zone>` → `enter:/exit:`；Day 2 信号的建议负责人；`plate_<n>` 参数格式；`AddedSignals`（新增标记）。`Core/SignalCatalogMarkdown.cs`：「新增」标记和说明。
- `Runtime/NpcActor.cs` / `NpcActor.Body.cs`：移动 / 跟随 / 坐躺前自动回场；隐藏时 warp 的视野判断只看目标点；LateUpdate 检查待隐藏。`Runtime/NpcDirector.cs`：离场时看不见、不算共处。
- `Data/reactions.story`：`react_bed_refused`、`react_bed_early` 加 `interrupt=story`。`Resources/FarmNpcContent.asset`：scripts 加 day2.story。
- `Tests/EditMode/TestSupport.cs`：FakeActor 实现 `IStageActor`、`IGazeActor`。
- 文档：`StorySystem.md`（DSL 表、键名表、第 18 节）、`SignalCatalog.md`（重新生成）、`StoryMasterOutline.md` / `StoryPoints.md` 第 13 节表格"谁在用"列（两处逐字一致）、`TODO_Shicheng.md`、本文件。

## P1-b.4 决策记录

| 问题 | 选择 | 理由 |
|---|---|---|
| offstage 是否阻塞 | 不阻塞：等当前走路结束后请求隐藏，身体在玩家看不见时才真正隐藏 | D2-06 之后马上进入调查；玩家盯着墓地时她不能凭空消失，但剧情也不能卡住 |
| "正要隐藏"算不算离场 | 算（Routine / 身体 Reaction 都不启动，`npc.offstage` = true） | 她已经在"离开"；中途被 Reaction 拉回来会穿帮 |
| onstage 一直被看着 | 15 s 后：隐藏的身体照样出现（警告），在场的身体走过去 | 回场不能卡住剧情；在场时和 warp 的回退一致 |
| 离场期间的 Reaction | 只允许不需要身体的（静态分析步骤，跟随 call） | 需求"不参与 Routine / Reaction"，但床的心声（react_bed_refused）在 D2-07 必须能出现 |
| react_bed_refused / react_bed_early | 加 `interrupt=story` | Day 1–2 一直有剧情任务在跑，普通 Reaction 永远启动不了；两者都只有心声 |
| on_see 的视线 | 读 NPC 状态的 `player_out_of_sight`（110° / 15 m、无遮挡），隐藏时永远看不到 | 需求"沿用状态系统的视野参数"；不另做一套视野 |
| on_see 触发后 | 停步、call 任务、本步结束；路线剩余部分由脚本键（`d2.spotted`）跳过 | 可复用、不写死在 day2.story 里；call 返回后脚本自己决定 |
| 区域判定 | 书房 / 卧室用 StoryZones（`player.in.study` / `player.in.bedroom`），床用 `player_in_bed`，其他都算"走廊或卧室外" | P1-a 补丁已有 StoryZones；总脉络只分了书房和走廊两档 |
| 在自己卧室里、没躺下被看到 | 不加 suspicion，轻声催睡后回书房 | 总脉络 +5 只写了"走廊或卧室外"；玩家已经回到房间，最保守 |
| 回场路线 | cemetery → farmhouse_door → bed_side → study_room | 总脉络"回到 study_room 前先去 bed_side" |
| 玩家先躺下、她还没到 | 新脚本键 `sleep.hold`：躺下不入睡（也不拒绝），她看过后设回 false | 00:xx 是睡觉时间，SleepController 会立刻入睡，"玩家在床上就轻声晚安"就无法发生；不是信号，不需要队友 |
| 被看到之后 | 她原地面向、注视玩家（不跟随），只说一两句，然后走 0.4 睡前约束 | "话少、一直盯着你，但还是劝你去睡"；跟随进卧室太侵犯身体距离（圣经 27.2） |
| Day 3 入口 | `wait_until day >= 3`（90 s 兜底），`clock flow 1`；mode.free 由 day 推导；任务板留 TODO(P2) | 用 `wait_signal player_awake` 会被 react_good_morning（interrupt=story）暂停后重新进入而错过，白等 90 s |
| 视线回应 | 新步骤 `wait_gaze`（头在视线中心 20° 内 0.5 s），沉默 = `wait 5` + `wait_gaze timeout=5` | 需求允许"wait_gaze 或等价方式"；可测试；调试面板可满足 |
| 6 次沉默 | 每段之后一次，最后一次在 "forever" 之后 | 6 段之间只有 5 个间隔；"forever" 之后的沉默最需要玩家回应 |
| "We'll need both!" | lead 新选项 `missing=`：只在 require 不满足时说；落后时说普通的等待台词 | 原来 else= 两种情况共用一句，落后时说 "We'll need both!" 不对 |
| 盘子 | 约定 `plate_1`、`plate_2`，等两个都洗、两个都盛 | 总脉络写 `served:plate_*` ×2；没有"计数"条件，用固定 id 最简单（写进 TODO 发给 Yunfan） |
| 切菜 / 下锅 | 胡萝卜和番茄都要（`chopped:<食材>`、`pot_added:<食材>`） | 和 D2-03 "两样都要" 一致 |
| 开火 | `wait_signal stove_on`，提醒两次后继续 | 昨天泡茶已经记过 `seen.stove_on`；灶台可能本来就开着，不能卡关 |
| 蜡烛 | `wait_signal candle_lit:*`，提醒两次后继续 | 两段式信号没有"任意"的 seen 键；蜡烛只是气氛 |
| 新闻插播 | 不新增信号：收音机开机即播新闻（Yunfan），她在开机 4 s 后说话、`emit radio:switch` | 总脉络只定义了 `radio:switch`；不新增需要队友实现的信号 |
| 开门声 | `emit sfx:front_door`（**新增**，SignalCatalog 标「新增」） | 需求指定；总脉络只写了"一个音效" |
| 纸条第三条加粗 | 粗体在纸条道具上；心声逐条读，第三条前停 1.5 s 单独一句 | 字幕 `richText = false`，打开富文本会影响所有字幕 |
| D2-07 的提示 | 心声 `think`，每步 90 s（保险箱 120 s、纸条 60 s）只提示一次，然后无限等待 | 她不在场，不能用她的提醒台词；保底不卡关 |
| 进入书房的判定 | `wait_until player.in.study`（当前在里面），不用 `seen.enter.study` | 防止早先误入记过的旧信号让这一步直接通过 |
| 小羊：玩家一直不来 | 3 分钟后她走过去接，再领回羊圈 | "不领路"是开头的信任表现，但不能卡关 |
| affection | 只在 D2-04（+8）和 D2-05（+20） | 按总脉络；收获、小羊不加 |
| 跳转进 Day 2 | `JumpToTask` 把更早加载的文件里的 once 剧情任务记为完成；Day 2 的四个可跳任务开头兜底 `day = 2` | 否则跳进 Day 2 后 Day 1 的节拍（任务表里排在前面）会重新开始 |
| Jump / 读档 / 热重载时她在离场 | `AbortAll` 先让她回场；D2-07 开头 `if !npc.offstage` 再走去墓地离场 | 离场状态不存档；从任务开头重来时状态一致 |
| day2.story 接入 | 自建 `.meta`（随机 GUID）并加进 `Resources/FarmNpcContent.asset` 的 scripts | 规则只禁止编辑 .unity / .prefab；不加的话正式流程不会加载 Day 2 |

## P1-b.5 编译与测试

- 6 个程序集 0 错误；Story.Core + KuriSubtitle + Assembly-CSharp 按正式版玩家构建宏再编译一次，0 错误。
- 离线测试 **PASS 323 / FAIL 8**；8 个失败与基线完全相同（SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.FixtureTestScriptValidatesAgainstFixtureLines：JsonUtility / Application 原生调用）。新增 34 次全过。
- day1 + day2 + reactions + lines.csv 联合校验：36 个任务，**0 错误 0 警告**（点位按 StoryPoints 的 NPCNavigation 列表）。
- SignalCatalog.md：用 Core 的 `SignalCatalog` / `SignalCatalogMarkdown` 离线生成（和菜单同一套代码）：49 个等待信号，3 个文件。

## P1-b.6 需要你在 Unity 里执行的命令（按顺序）

1. 等 Unity 重新编译，Console 没有编译错误（新 .cs 的 .meta 会自动生成；`day2.story.meta` 我已经建好）。
2. 选中 `Story/Resources/FarmNpcContent.asset`：Scripts 里应有 reactions、day1、day2 三个。
3. **Test Runner → EditMode → Run All**：重点看 `P1bStageTests`、`P1bDay2Tests`；离线跑不了的 8 个照旧。
4. **FarmSide → Tools → Validation → Story → Validate All Scripts**：应 0 错误。
5. **FarmSide → Tools → Story → Export TTS Script**：导出 Day 2 的 87 句新台词（心声不导出）。
6. （可选）**FarmSide → Tools → Story → Export Signal Catalog**：结果应和我离线生成的一致（只有时间戳不同）。
7. 摆放 / 确认 StoryZones（`study`、`bedroom`，P1-a 补丁的 TODO）：D2-07 进书房、D2-08 的分支都靠它们。
8. 按 Day2_BeatSheet.md 第 3 节用调试面板走一遍。

## P1-b.7 已知问题

- 尚未在 Unity 里实测：隐藏 / 恢复（Renderer、Collider、NavMeshAgent 的重新贴地）、回场路程长短、视线分支的手感、`wait_gaze` 的角度（20°）在 VR 里是否太严。
- 隐藏判断没有距离上限：玩家一直盯着远处的墓地时她不会消失（剧情照常继续）；需要时可以加"超过 N 米算看不见"。
- 调试按钮「she sees you in the study」会发 `enter:study`，StoryZone 跟踪器不会自动纠正（直到你真的进出一次）；测完点一次 `exit:study`。
- 收音机新闻的时长 / 时机是假设（开机即播、4 s 后她说话）。
- 物品位置台词（mantel / shelf / board / sink）未按场景核对，录音前要改。
- 读档后正在进行的 Day 2 任务从开头重来（原有规则）；D2-07 会先把她送回墓地再离场。
