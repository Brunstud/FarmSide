# P1-a 进度：状态系统迁移、日常表、身份系统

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
- Finale：没死过时第 4 个机器人和名字墙会重复 #1 的名字（数量保持 4 的代价，P3 分层后消失）；`FinaleConfig.characterNames` 不再使用。
- 头顶标签改用字幕英文字体（`SubtitleFontSet.Resolve(null, En)`）：需要在 Quest 上看一下可读性。
- 对话距离暂时固定 2.0 m；control 等级行为、`kuri:hm` 表现、找人 / 查看、委托系统、危险茶和追逐战 1 的死亡调用都是 P2 / P3（已写进 TODO_Shicheng.md）。
- 可疑区域 id 和关键道具 id 是按文档猜的默认值（forbidden_study / study_room / basement …、hand_mirror / fuse / study_key / gate_key / old_door_key），需要和 Yunfan / Zijian 的 AreaTrigger、物品 id 对齐（在 NpcStatsConfig 里改即可）。
- 日常没有活动可做时（例如 06:00–07:00）她原地站着，直到有活动进入时段。
- Day 1–2 的正式剧情没有日常；如果某个节拍之间需要她"自己做点事"，要在剧情里写。
- `tts_export.*` 还是旧的导出结果（含 L_r_longing），重新导出即可。
