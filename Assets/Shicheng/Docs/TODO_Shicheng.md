# FarmSide · Shicheng 待办清单

> 相关文档：[StoryMasterOutline.md](StoryMasterOutline.md)、[StoryPoints.md](StoryPoints.md)、[KuriStateSystem.md](KuriStateSystem.md)、[Finale.md](Finale.md) 的 M7 节。
> 规则：每完成一项就删掉它；没完成的继续保留。每次开始新任务前先看一遍。按轻重缓急排序。
> 最后更新：2026-11-21（P1-b：Day 2 剧情 day2.story、离场 / 回场、视线分支；之前 P1-a 补丁：终局分层、StoryZones、关键道具自动识别、对话距离、affection 跨周目保留、TTS 全量导出）

## P0：Day 1 能跑起来的前提
- [ ] 审定剧情总脉络 v0.3 → 出 Day 1 节拍表 → 写 `day1.story`（英文正式版，附中文对照和语气列）
- [ ] **代码同步点位**：按 StoryPoints.md 更新 `StoryPointsSetup.Points`；三个出生点合并成 `WakeSpawn`（改 `MenuFarmSpawn` 常量，沿用 Day1 的位置）；更新 `NpcStatsConfig` 的 cook、eat、sleep 点 → **然后提醒你摆放新点位**
- [ ] 把 Day 1 需要的信号发给 Yunfan 和 Zijian（见 StoryMasterOutline 各节拍）
- [ ] 🆕 DSL 扩展：`wait_signal A|B`（多选一）、`wait_until <条件>`、自动写入 `seen.<信号>` 和 `held.<物品>`、`lead … require=<条件>`
- [ ] 🆕 **跑步**：Run 动画、NPCMotor 增加 `SetGait`
- [ ] 🆕 **领路** `lead`：前进、等待、回追、到达，加上路上闲聊和 require
- [ ] 🆕 **门感应** NPCDoorSensor，放在 `_Shared`，需要授权；包括追逐时在门前停 0.8 秒的模式
- [ ] 🆕 **坐、躺**两种姿态，加上**道具挂点**（茶杯）和**接物**
- [ ] 🆕 **早安 / 晚安反应**（她从 `bedroom_door` 走进来，不做敲门）；第 1–2 天的**睡前犯困**约束（复用菜单的闭眼转场）；第 2 天深夜床不能用
- [ ] 🆕 **玩家心声字幕**：复用 SubtitlePlayer，换一种颜色
- [ ] 🆕 **睡眠转场**：上床（22:00 以后）→ 第二天 08:30 醒来
- [ ] 🆕 **手表**：只有时针，下面刻名字
- [ ] 动画清单（StoryMasterOutline 第 12 节）：你找到后，我来核对

## P1：Day 2 和状态系统
- [ ] 在 Unity 里走一遍 Day 2（Day2_BeatSheet.md 第 3 节），重点：离场 / 回场的显示和 NavMesh、从墓地走回来的时间够不够玩家逃回卧室、三种视线分支、壁炉长谈的节奏（沉默长度、视线回应角度 20°）
- [ ] 把 Day 2 的信号发给 Yunfan / Zijian（SignalCatalog.md；Day2_BeatSheet.md 第 2 节）：做饭 `chopped:*` / `pot_added:*` / `stirred:pot` / `washed:plate_1|2` / `served:plate_1|2`（**两个盘子的 id 约定 plate_1、plate_2**）；壁炉 `candle_lit:*` / `fireplace_lit` / `radio_on`；调查 `clue:mirror_card` / `clue:red_book` / `safe_open` / `clue:safe_note`；收获 `harvested:carrot|tomato`（Zijian）
- [ ] 收音机（Yunfan）：开机即播新闻 "…still no word on the missing—"（约 3–4 s）；订阅 `radio:switch` 换台
- [ ] `sfx:front_door`（D2-08 远处的开门声，**新增信号**）：决定由谁播放；在总脉络 D2-08 补上信号名
- [ ] 纸条道具（Yunfan）：三条文字，第三条加粗（字幕不支持富文本，心声里只能用停顿强调）
- [ ] Day 2 台词里的物品位置按场景核对后再录音：蜡烛 "on the mantel"、收音机 "on the shelf"、刀 "beside the board"、汤勺 "by the pot"、盘子 "by the sink"
- [ ] D2-07 每步的心声提示按实际谜题措辞再对一遍
- [ ] Export TTS Script：导出 Day 2 的 87 句新台词（13 句心声不导出）
- [ ] **台词语气列**：lines.csv 加 `tone` 列，`say … tone="…"`；导出 TTS 时转成 Fish Audio S2 的 `[语气] 文本`

## P2：Day 3 的自由模式
- [ ] 死亡流程接身份系统：危险茶 / 追逐战 1 调用 `SunshineRegistry.RecordDeath(Tea|Chase1)`（名字、墓碑、状态重置都会自动跟上），并设 `wake.after_death`
- [ ] 委托系统调用 `NpcStateModel.OnAssignedTaskCompleted(T, elapsed)`（trust 按 T / 2T / 3T 分档，接口 P1-a 已有）；完成任务 affection +2 到 +4
- [ ] `kuri:hm`（detection 50）的表现：转头、"嗯？"
- [ ] control 等级的行为（请求 / 提醒 / 尾随 / 闪现 / 危险茶）；F1 显示下一次查看的倒计时（对话距离已按 affection + control 实现，P1-a 补丁）
- [ ] **摆放 StoryZones**（study、basement、bedroom）：Setup Story Zones → 盖住整个房间（地板到天花板）→ Confirm → Validate（见 StoryPoints.md「StoryZones」）
- [ ] ItemCatalog 填写 `gate_key`、`old_door_key` 的匹配规则（Name Contains / Tags，物体在 Zijian / Yunfan 的场景里）；`study_key` 已按场景里的 `StudyKey` 填好，请确认；Validate Item Catalog 应 0 问题
- [ ] 告诉 Yunfan：D2-07 的 `enter:study` / `exit:study` 不用再发（StoryZone 自动发）；item_pickup / item_drop 可以继续发（会去重），不发也行
- [ ] "她从没带你去过的地方"：现在用禁区 StoryZone 表示；需要时加"带去过"的记录
- [ ] 天气：有天气系统时写黑板 `weather.clear`（stargaze 需要晴天；没有这个键 = 晴天）
- [ ] 🆕 **任务板**（道具放在 `task_board`）和**委托系统**：最多 3 个任务；没有任务时布置任务是她的最高优先级；按完成速度分档加 trust；完成时加 affection
- [ ] 🆕 **找人和查看**：两个独立计时器（affection / P 值）→ `kuri:checkin` → control 决定方式，affection 决定台词
- [ ] 🆕 **"嗯？"警告**：detection 到 50 时
- [ ] 🆕 **尾随** `stalk`：只避开视野前方一段；找不到落点就远远看着；被发现后 1 秒切换表情
- [ ] 🆕 **闪现并凝视** `blink`：一直凝视到被看见，期间不去睡觉
- [ ] 🆕 **危险茶**：泡茶 → 30 秒 → "加糖"其实去拿刀 → 持刀追逐 → 强制喝下（死因 Tea）→ 第二天早上她已经站在床边
- [ ] 🆕 死亡演出（视野模糊变暗 / 红闪）
- [ ] 给 Zijian 的墓地需求：2 块旧家人墓、#1–#3 的墓碑（名字动态）、Sora 的花坡墓、动态墓位、`enter:cemetery`

## P3：追逐战和终局
- [ ] 追逐战 1 期间冻结 suspicion 和 control（StatPhase 加一个 Chase 阶段）
- [ ] 🆕 追逐战 1：拿刀、**眼睛红光**、凶狠表情；速度 ×0.9 / 1.0 / 1.1；转弯减速；6 秒看丢后**搜寻 → 巡航**（巡航点图、压迫感曲线、必经要道加权、每 8–15 秒喊一次、听觉 noise，见总脉络 5.1）；抓住判定 ≤ 1 m 持续 0.4 秒；Stab 动画、红闪、刺刀音效；回 `Chase1_Checkpoint`
- [ ] 终局入口哭戏，按 anxiety 分三档（需要 Crying 动画）
- [ ] 终局机器人分层的**外观**：A 层领口茶渍、瓷面老旧；B 层躯干刀痕；C 层崭新干净（数量、名字、速度、上限已在 P1-a 补丁实现，`Chaser.Layer` 可直接用）
- [ ] 终局机器人速度基准：现在 `robotReferenceSpeed` = 1.0 m/s（保持旧难度）；设计写"相对玩家"（玩家 2.5 m/s），实测后决定
- [ ] 终局线索：S、L1–L4 写在机器人身上，K1–K6 写在名字墙上
- [ ] 结局 B：按 affection 选择行为模板（P1-a 补丁：affection 整次运行累积，结局 B 自由生活里不变，之后只在 Farm Life 里增加）

## P4：表现和打磨
- [ ] 🆕 **BGM 切换**：剧情发出 `bgm:<id>`（看星星、壁炉、追逐、结局），Main 的 BGM_Player 订阅（剧情系统做完之后再加，工作量小）
- [ ] 菜单美化的详细设计讨论（路边农产品小摊方案），然后写提示词
- [ ] 菜单标题 **Sunshine Farm** / *a cozy farm life sim · CS 417 project*；Revealed 状态时擦掉旧标题改写 FarmSide；同步更新 Credits
- [ ] 🆕 自然的视线分配
- [ ] NPC 换装（4 套）
- [ ] **示范**（她亲自做一遍给你看），现在全部用口头说明，以后需要完善时再加
- [ ] 跪姿（扫墓）、喝茶动作、坐下和起身的过渡、Look Around
- [ ] 「Day 1–2 等待表演」——剧情等待玩家时的温和反应（长时间注视→害羞、走远→呼唤、45 s 无进展→位置提示、快速完成→夸奖、空闲小动作），不开日常和查看反应。不急，P4。

## 待补充的剧情内容（【待补充】）
- [ ] D1-07 / 墓地：墓碑做好以后调整 `cemetery`、`grave_memory`，补全台词
- [ ] D2-02 / 养殖区：喂羊任务做好以后补上流程（现在只有 `act feed` 标签和台词）
- [ ] D2-05 歪头 `anim head_tilt`、D2-06 伸懒腰 `anim stretch`：没有动画时什么都不做
- [ ] D2-07：书房里线索的具体摆放（童谣书、作息线索）

## 待埋设的线索
- [ ] 童谣：书房里的一本书
- [ ] 栗子作息规律的线索（可以有多条），暗示 01:00–08:00 的潜行窗口
- [ ] "时间很重要"的线索
- [ ] 农田里关于她喜好的线索：胡萝卜、番茄、蜂蜜或甜食；总脉络里已经在 D1-05 和 D1-06 用台词埋了
- [ ] 菜单小摊招牌上的童谣动物涂鸦

## 待讨论
- [ ] UV 光能否冻住机器人
- [ ] 结局 B 的 affection 分几档，对应哪些行为模板
- [ ] 以后要不要让 affection 下降（接口 `IAffectionPolicy` 已预留，现在只增不减）
- [ ] 任务板的外观和交互（只是显示，还是可以点）

## 本轮新增、需要你摆放的点位
等代码同步完成后，你需要摆放：
- `bedroom_door`、`living_room`、`fireplace`、`farmhouse_door`、`sheep_pen`、`farm_field`
- `kitchen_stove`、`kitchen_counter`、`dining_table`、`house_back`、`stargazing_kuri`、`cemetery`
- `study_room`、`knife_rack`、`task_board_kuri`、`grave_memory`、`stargazing_player`、`task_board`
- `basement_entrance`、`maze_entrance`、`maze_return_gate`（追逐巡航点）
- `Chase1_Checkpoint`

另外需要确认：`WakeSpawn`（由 Day1_PlayerSpawn 迁移过来）、`bed_side`、`ending_return_spawn`。
