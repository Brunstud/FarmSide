# 音乐系统（BGM V1.0）

只有一套音乐控制器：Main 的 `BGM_Player` 上的 `StoryBgmController`（没有第二个 MusicDirector）。本页是 V1.0 选曲绑定、室内外默认音乐、Chase 1 警报交接、对白 Ducking 的速查。**所有商业歌曲只是制作期接线，发行授权未核实；不要把音频提交到远程仓库。**

## 1. 选曲 → 槽位

| 场景 | 曲目（文件名关键词） | 槽位 |
|---|---|---|
| Menu 初见 | MusicMenu-MakenCat | `menuClip`（MenuSceneFlow 运行时覆盖） |
| 起床八音盒 | Hoshi Ga Matataku … Orgel | cue `wake_box` |
| 白天室内默认 | 久遠寺邸で朝食を（breakfast at the Kuonjis） | `defaultClip` |
| 白天室外默认 = 农场向导 | 稻香-周杰伦（或 Carefree） | `outdoorClip` = cue `farm_work` 的 clip（同一个 AudioClip）；`outdoorUsesAlt` 勾上改用 `farmWorkAlt`（Carefree）。Day 1 从农田教学起整段续播到观星，见 §8 |
| 夜间默认 | 帰り道 | `nightClip` |
| Day 1 傍晚沏茶 | 午後の眠り（Gogo no Nemuri） | cue `tea_evening`（day1 `d1_tea` 开头 `emit tea_evening:start`，`task_done:d1_tea` 结束） |
| Day 1 墓地 | OPUS：Echo of Starsong (feat.Eda) | cue `graves` |
| Day 1 观星 | First Step-Hans Zimmer | cue `stargaze`（Q1：`stargaze:start` 起**只播一遍**，走独占锁 `stargaze_song`，不被 `stargaze:end` 截断，见 §8） |
| Day 2 打理羊圈 | Cattails | cue `sheep_care`（day2 `d2_sheep` 开头 `emit sheep_care:start`，`task_done:d2_sheep` 结束） |
| Day 2 午餐 | Lumière - Le Grand Café de Lumière | cue `lunch` |
| Day 2 壁炉 | I Know That I'll Always Have a Place Here | cue `fireside`（全局 BGM；收音机见 §6） |
| Day 2 书房潜行 | Sleep | cue `investigation`（音量 0.6×） |
| Day 3 危险茶 | Darkest Child | cue `tea_danger` |
| Chase 1 / 茶追逐 | Chase Pulse | cue `chase1`（警报后 1.2 s 淡入）/ cue `chase`（茶追逐，无警报） |
| 初入地下室 | Double Back VHS ver | cue `basement_explore`（`story:finale_enter` → `finale:deep`） |
| Finale 地下逃亡 | Nightmare Assembly Line | cue `finale`（`finale:deep` → 结局） |
| Ending A | 米塔の小曲 | cue `ending_a`（用无后缀版 `米塔の小曲.mp3`；Main 里原先绑的是【Lighting Moment】，需跑 Overwrite Conflicts 换掉） |
| Ending B | 夢灯籠-RADWIMPS | `CreditsConfig.endingBSong` |
| 书房唱片机 | Jessica EP -「Catch You Now」 | `gramophoneClip`（只是引用，实际在云帆的 Gramophone AudioSource 上，见 §5） |

文件夹：`Assets/Shicheng/Audio/BGM`。`sb_signaltonoise.mp3` 没有任何槽位；`Somewhere Sunny` 不在文件夹里（备用，不需要）。

## 2. 重新绑定（Editor）

`FarmSide → Tools → Audio → Rebind BGM`（也可在 `Build/Story/Assign BGM Clips` 找到同一功能）：

- 只用文件名里的关键词找文件（`%20` 当空格），只在 Editor 里做；运行时只读序列化引用，Quest 包不会搜索文件。
- 空槽才填；已有同一首＝「已正确」；已有另一首＝「冲突」，**保留**并列出；多个文件匹配且槽里没有其中一个＝「有歧义」，不绑定；找不到＝「缺失」，绝不用别的歌顶替。
- 可重复执行，不新增对象 / AudioSource / 订阅。Undo 可撤。
- `Rebind BGM (Overwrite Conflicts)`：把冲突槽换成清单里的那首（仅当唯一匹配），并把默认 cue 的信号 / 优先级重置为默认值。
- `Set Long BGM To Streaming (Quest)`：把 >20 s 且仍是 Decompress On Load 的曲子改成 Streaming（只改导入设置，不重新编码）。先在头显上听过再决定。
- 报告还列：未接线的文件、缺的 `farmhouse` 区域、云帆 Gramophone 的 clip 状态、长曲目内存估计、重复的 controller。

## 3. 白天室内 / 室外

`Daily` 的选择 = 夜间（`nightFrom`~`dayFrom`）> 白天室外 > 白天室内。

- 室内 = 玩家**头显相机**在 `farmhouse` StoryZone 里（或 `bedroom|study|basement`）。直接读 NpcDirector 已有的区域状态（3D 盒子 + 0.3 s 防抖），不新建碰撞体，也不看 XR Origin 根节点或 Y 坐标。
- 再叠 `ambientSettleSeconds`（0.8 s）：新选择必须持续这么久才切；门框来回走不会切歌。切换用 `ambientCrossfadeSeconds`（2.5 s）。室内外是同一个 clip 时不重启。
- **没有已确认的 `farmhouse` 区域时，全部当室内**（等于旧行为），所以不会在没配置时误播室外曲。
- 需要手动：打开 Shicheng_NPC → `FarmSide/Tools/Build/NPC/Add Farmhouse Zone (Indoor BGM)`（占位 20×8×20 m，未确认）→ 用盒子盖住农舍**每一个房间**（地板到天花板，多个盒子拼，`Add Box To Selected Story Zone`）→ `Confirm Selected Story Zones` → 保存。区域不会发 enter/exit 信号，也不参与重叠检查。
- 专属剧情 cue（Story 层）、农活 cue / 起床八音盒（Daily 层，优先于默认）都盖过默认；cue 结束后按**当时**的时间和位置回到对应默认，不会播回剧情前的歌。

## 4. Chase 1 警报 → 追逐音乐

1. 正门打开：`alarm:on`，`AlarmPlayer` 循环警报（复用同一个 AudioSource）。
2. `AlarmPlayer` 的状态边沿发 `alarm:loop_on`（读档回来也发）→ cue `chase1` 延迟 `startDelay`=1.2 s 后 Chase Pulse 淡入 1.5 s。
3. 警报独奏 `soloSeconds`=1.2 s，之后 `fadeAwaySeconds`=4.5 s 线性淡到 `tailLevel`=0（AlarmPlayer 上调）。
4. Chase 1 死亡重试：`StoryBgmController.OnDied` 对 `DeathCause.Chase1` 不再复位，警报状态没变不发新的边沿，所以既不会回到农场音乐也不会叠新警报。
5. 旧门解锁 / Finale / 结局 B：`alarm:loop_off` 结束 `chase1`；旧门挽留（`basement` cue 无 clip）播默认音乐，不是追逐曲。
6. 参数全在 Inspector：cue `chase1.startDelay / fadeIn / fadeOut`、`AlarmPlayer.soloSeconds / fadeAwaySeconds / tailLevel`。

## 5. NPC 开口说话时 BGM 降 5 dB

- `NpcLinePlayer`（Story 的 NpcActor 与 Menu 的栗子共用）在语音开始时 `StoryBgmController.BeginVoice(id, 长度)`，结束 / 被打断 / 组件禁用时 `EndVoice(id)`；漏掉也会在「长度 + 3 s」后自己解除。多个说话者各占一项，**全部结束**才恢复。
- `duckDb`=5（可调 0–8，目标 4–6）；`duckAttackSeconds`=0.18；`duckReleaseSeconds`=0.5；`duckHoldSeconds`=0.4（两句连着时不松开）。
- 只乘在 BGM 两个 AudioSource 的 volume 上；Settings 音乐音量是 HouseMixer 的 MusicVolume（Mixer 层），Crossfade 是 Level，两者与 Ducking 互不覆盖。不改 AudioClip 资源音量，不降 NPC 语音，不降警报 / XR 音效。Ending B 独占歌曲仍然只吃 `SetExclusiveDuck`。
- 其它音乐声源想一起让位：读 `StoryBgmController.DuckGain`（0.56 左右 = −5 dB，1 = 不降）乘到自己的 volume 上（云帆的收音机 / 唱片机 / 八音盒未接入，改他的脚本要他同意）。

## 6. 需要云帆配合 / 待你确认

- **唱片机**：`Gramophone`（云帆）的 AudioSource 上目前没有 clip；把 `Catch You Now` 拖上去（他的预制体 `Assets/Yunfan/Prefabs/Props/Gramophone.prefab`）。Shicheng 这边的 `StudyGramophoneTrigger` 只在 Day 3 自由模式（无追逐 / 无旧门）或 Ending B Farm Life（`endb.done`）下，玩家进 `study` 区域时发 `study_gramophone:play`，离开 8 s 后发 `study_gramophone:stop`；Day 1/2（首次潜行）永远不发。cue `gramophone` 保持无 clip，不会变成全局音乐。
- **壁炉收音机**：现在 `fireside` cue 把 I Know That… 当全局 BGM 播，云帆的 `Radio` 只播自己的 `stations[]`（占位 wav）。如果要这首歌实际从收音机发出，需要云帆把它放进 `stations[]`，同时把 cue `fireside` 的 clip 清空（否则两个声源同时播）。
- **八音盒**：云帆的 `MusicBox` 是床边按钮的交互音乐；起床时的 BGM 是 cue `wake_box`，不修改他的脚本。
- **循环接缝**：MP3 编码器会在首尾加静音，需要循环的曲子请在 Unity 里听一遍接缝；Credits 使用的有结尾歌曲（夢灯籠）是一次性独占，不循环。

## 7. 信号

| 信号 | 谁发 | 谁收 |
|---|---|---|
| `alarm:loop_on` / `alarm:loop_off` | AlarmPlayer（状态边沿） | cue `chase1` |
| `finale:deep` | FinaleController（返回门亮起 / 每次重来） | cue `basement_explore` 结束、`finale` 开始 |
| `tea_evening:start` | day1 `d1_tea` | cue `tea_evening` |
| `sheep_care:start` | day2 `d2_sheep` | cue `sheep_care` |
| `study_gramophone:play` / `:stop` | StudyGramophoneTrigger | 云帆的 Gramophone |

## 8. Day 1 音乐衔接（Q1）：稻香续播 + First Step 放完再接夜晚曲

按 **cue 名字**认（不改场景里的 cue 表）：`farm_work`、`stargaze`；常量在 `Story/Core/MusicLogic.cs` 的 `Day1Music`。

**优先级 / 层次**（从高到低）：独占歌曲锁（Ending B 的 `ending_b…`、观星的 `stargaze_song`）> Story 层 cue（墓地 / 傍晚茶 / 追逐 / Finale…）> Daily 层 cue（稻香 `farm_work`、起床八音盒）> 日常默认曲（室内 / 室外 / 夜晚）。同一层按 priority，再按最新。

| 事件 | 稻香（cue `farm_work`） | 观星曲（cue `stargaze`） |
|---|---|---|
| `farm_work:start`（只有 day1 `d1_field` 发） | **续播开始**：不再吃 `task_done:d1_field` / `farm_work:end` / 45 s 迟滞；中间不掉回默认曲 | — |
| 更高 cue（墓地…）开始 / 结束 | 被盖住后留在表里，高 cue 结束**回到稻香**（`farmWorkResumeAfterOverride`，默认开；关 = 被盖住就丢掉） | — |
| `stargaze:start` | 释放并淡出（cue 的 `fadeOut`，缺省 = `crossfadeSeconds` 1.5 s） | 独占锁起播，淡入同 cue 的 `fadeIn`（缺省 1.5 s）；一遍，不循环 |
| `stargaze:end` / `bgm:stargazing` | — | **无影响**：对白、领路、晚安期间继续播到自然结束 |
| 自然结束 | — | 当时的默认曲（夜晚《帰り道》）用 `afterSongFadeInSeconds`（2 s）淡入；它在播时默认曲不起播；普通 cue 只被记住、不打断；对白 Ducking 照常（`DuckForVoice` / `BeginVoice` 对它生效） |
| `sleep:start` / `player_awake`（睡眠转场；`day` 在其间 +1） | 丢掉 | 没放完：`songDropFadeSeconds`（1.5 s）淡出并丢弃，不带进 Day 2 |
| Day 2 / Day 3 的农场劳动 | 不变：`tilled / sowed / …:plot_*` 续 45 s 迟滞，`task_done:d1_field` 只在 Day 1 起作用 | — |

- 稻香的整首循环设置沿用 cue 原有的 `loop`，没新加。
- S5 观星对时（`StargazeSongClock` 读 `stargaze` clip 的播放位置，1:19–1:33 无台词）没改：只改「结束之后」。
- 新字段（Inspector「Day 1 hand-over (Q1)」）：`farmWorkResumeAfterOverride`、`afterSongFadeInSeconds`、`songDropFadeSeconds`；老场景缺字段时取代码默认值，**不需要跑任何菜单**。
- 没有用 `day` 轮询：只认 `sleep:start` / `player_awake` 两个信号（测试场景里不经睡眠转场直接 `set day 2` 不会丢掉观星曲）。
- 测试：`Story/Tests/EditMode/Q1MusicTests.cs`（9 个，纯逻辑）。

## 9. R2：室外曲按天数 / 壁炉长谈只留一首 / 书房与地下室区域曲

**A 室外曲按天数**（`StoryBgmController.outdoorByDay`，数据表 `Day → clip → volume`；纯逻辑 `OutdoorDayTable` / `OutdoorLatch`，`MusicLogic.cs`）：Day 1 = 稻香、Day 2 = 农场照料曲、Day 3 起 = 原默认室外曲（`outdoorClip`，或 `outdoorUsesAlt` 时 Carefree）。场景没填的行运行时补：Day 1 ← `outdoorClip`；Day 2 ← cue `sheep_care` 的 clip（Cattails，**暂定，作者未确认**，日志 `[BGM] outdoor song of Day 2 = ...`）。**稻香被版权替换：只改 Day 1 那一行的 clip**（Day 1 的 farm_work cue 续播另算，见 §8）。`stickyOutdoorDays`（默认 `2`）：这些天里第一次在白天走到室外后，回屋也继续放室外曲，直到夜晚曲 / 第二天；夜晚曲、观星曲、剧情 cue 的优先级不变。

**C 壁炉长谈（fireside:start → fireside:end）只留一首**：BGM 只由 `fireside` cue 播（I Know That…）。`LivingRoomAmbience`（Story/Runtime，`MainLineCoordinator.Attach` 挂到导演上）运行时按**层级路径关键词**找 AudioSource（`FireLoop|EmberLoop|Fireplace`、`Candle`、`Radio`，大小写不敏感）：壁炉 / 蜡烛 × 0.25（缓动 0.8 s，Yunfan 的 `FeedbackPlayer` 每帧改自己的 volume，所以在 LateUpdate 里按当帧值乘，原值缓存、结束精确还原），收音机 `mute`。找不到的类别只 Warn 一次并跳过，不改场景。谈话前就开着的收音机，谈话后**继续静音**，直到玩家把它关掉再打开；玩家在谈话后自己打开的收音机能听到，此时 `StoryBgmController.ExternalMusic = true`，场景 BGM 约 1 s 淡出（`externalFadeSeconds`，静音继续走，不重播），收音机关掉后淡回。谈话 / 收音机之外的时段规则不变。测试：`R2MusicTests`。

**F 区域曲（任何一天）**：运行时用现有 cue 的 clip 合成两个区域 cue（场景同名 cue 优先，不需要改场景 / 跑菜单）：`zone_basement`（`enter:basement` → `exit:basement`，clip = `basement_explore` 的 Double Back，Story 层 priority 35：高于危险茶 30、低于追逐 40/45 与 Finale）、`zone_study`（`enter:study` → `exit:study`，clip = `investigation` 的 Sleep，priority 15，延迟 0.6 s；`study_gramophone:play` 会取消 / 结束它，唱片机在放时书房曲不出声）。**天数不是条件**。离开后按原优先级回到上一条。前提：场景里 `basement` / `study` 两个 StoryZone 已摆放并 Confirm（否则没有 enter 信号）；`basement_explore` / `investigation` 两个 cue 已绑 clip（否则 `[BGM] zone cue ... is off`）。测试：`R2MusicTests`（`EnteringTheBasementStartsItsCueOnEveryDay` 等）。

纯逻辑与测试：`Story/Core/BgmSlots.cs`（文件匹配、`BgmCueTable`）、`Story/Core/MusicLogic.cs`（Settle / VoiceDuck / DuckMath / DelayedStarts / AlarmEnvelope）、`Story/Tests/EditMode/V1MusicTests.cs`（含对真实音频文件夹的匹配检查）。
