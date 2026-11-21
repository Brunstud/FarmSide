# Day 2 节拍表（Beat Sheet）

> 依据：[StoryMasterOutline.md](StoryMasterOutline.md) v0.3（0.2 台词原则、0.4 睡前约束、第 3 节 D2-01 ~ D2-08、第 13 节点位）、[KuriCharacterBible.md](KuriCharacterBible.md) 第 2、7、9、10、14、15、26、27、29、32 章、[KuriStateSystem.md](KuriStateSystem.md) 3.5 / 第 5 节。
> 实现：`Assets/Shicheng/Story/Data/Scripts/day2.story`（入口任务 `d2_wake`，Day 1 睡眠转场后 `d1.done` 为真时自动开始）。
> 状态：P1-b 草稿，2026-11-21。台词全部英文、内联（`say L_d2_xxx "..." tone="..."`），每句后有中文注释；心声用 `think`（不配音）。
> 新的 DSL（P1-b）：`offstage` / `onstage <点位>`、`goto|approach … on_see=<任务>`、`wait_gaze`、`lead … missing=<台词>`、脚本键 `sleep.hold`。见 [StorySystem.md](StorySystem.md) 第 18 节。

## 0. 约定

- **串联**：每个节拍是一个 `once` 的 story 任务，用 `d2.*` 键串起来（前一个任务结束时写入）。Day 2 全天 **Fixed**：每个节拍开头 `clock jump` 到总脉络的时间点，深夜调查每完成一步跳一次。
- **台词规范**同 Day 1：只邀请、不命令（*let's / we / could you*）；说清楚物品位置；不做指向动作；不示范；夸具体的事。
- **affection**：D2-04 +8、D2-05 +20（Day 1–2 只由剧情写入）。**suspicion**：只在 D2-08 写（走廊 +5 / 书房 +25，KuriStateSystem 3.5「剧情直接写入」）。anxiety 在剧情任务期间自动累积（D2-05 很长，会明显增加）；她离场期间不累积。
- **等待写法**：玩家可能提前完成的事用 `wait_until seen.<信号>`；**昨天已经记过的信号**（`stove_on`）用 `wait_signal`（只认开始等待之后的）。必须完成的步骤：带提醒的等待后再接一个不带超时的等待。
- **深夜她不在场**：D2-07 的提示全部是玩家心声（`think`），不用她的提醒台词（测试 `TheNightNeedsNoHerVoiceWhileSheIsAway` 检查）。
- **走流程**：队友信号接好之前，用 **FarmSide → Debug → Story Signal Panel**「正在等待」一键满足；见第 3 节。

## 1. 节拍

### D2-01 早安 `d2_wake`（08:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.done and !d2.wake`（Day 1 睡眠转场后；SleepController 已把 `day` 设为 2，脚本再兜底一次） |
| 点位 | `bedroom_door` → `bed_side`（玩家在 `WakeSpawn`），然后她自己走去 `sheep_pen` |
| 她的行为 | 复用 Day 1 写法：`warp bedroom_door`（她和门口都不在玩家视野里时瞬移，5 s 后还看得到就走过去）→ 走到床边、面向玩家；提醒换衣服；**不领路**，说完自己先走 |
| 等待 | 无（换衣服只提醒，不等待；工作服在 Day 1 已经换过一次） |
| 台词 | `L_d2_wake_oh`、`L_d2_wake_morning`、`L_d2_wake_clothes`（"Clothes!"）、`L_d2_wake_pen`（"Meet me at the sheep pen — you remember where it is!"） |
| 状态 | 写 `d2.wake` |
| 伏笔呼应 | 和 Day 1 同样从门外走进来（0.3）；"you remember where it is" 回收 D1-04 故意走错到羊圈 |

### D2-02 小羊 `d2_sheep`（09:30）【养殖区待补充】

| 项 | 内容 |
|---|---|
| 触发 | `d2.wake and !d2.sheep_done` |
| 点位 | `sheep_pen`（蓝轴 = 面向羊圈） |
| 她的行为 | `act feed`（头顶 "Feeding the sheep…"）等玩家到 4 m 内；一直不来：她走过去接，再领回羊圈；面向羊圈说小羊，再转向玩家 |
| 等待 / 提示 | `wait_player 4`，60 s × 2 次 `L_d2_sheep_call`；之后 `approach player 4` + `lead sheep_pen`（回追台词 `L_d2_sheep_fetch`） |
| 台词 | `L_d2_sheep_fav`（"This one's my favorite. She follows me everywhere."）、`L_d2_sheep_easy`（"Sheep are easy to love. They never wander off."，圣经 9.1）、`L_d2_sheep_field` |
| 状态 | 写 `d2.sheep_done` |
| 待补充 | 养殖任务（喂羊信号 `fed:sheep_*`）做好以后：她请玩家一起喂，等信号；现在只有标签和台词 |
| 伏笔 | "never wander off" = 小羊即玩家（圣经 32.2：#5 是童谣里的小羊）；D1 闲聊 "The lambs were born this spring" |

### D2-03 收获 `d2_harvest`（10:30）

| 项 | 内容 |
|---|---|
| 触发 | `d2.sheep_done and !d2.harvest_done` |
| 点位 | 领路到 `farm_field`（路上闲聊 `L_d2_chat_*`）→ 领路到 `kitchen_counter` |
| 她的行为 | "Our first harvest!"（用 *our*）；等两样都收获；夸具体的事（"You grew these"）；领路去厨房，**要求两样都拿在手上** |
| 等待 / 提示 | `wait_until seen.harvested.carrot and seen.harvested.tomato`（60 s × 2 次 `L_d2_harvest_nudge`，之后继续等）；`lead kitchen_counter require="held.carrot and held.tomato" missing=L_d2_need_both`：只拿了一样或半路掉了一样 → 停下说 "We'll need both! Don't forget the other one~"，两样都在手上才继续走（落后只说普通的 `L_d1_lead_wait`） |
| 台词 | `L_d2_harvest_first`、`L_d2_harvest_how`、`L_d2_harvest_good`、`L_d2_harvest_kitchen`、`L_d2_need_both` |
| 状态 | 写 `d2.harvest_done` |
| 伏笔 | D1-05 "Let's plant both! I love both."（喜好伏笔 1）→ 今天两样都收获、都要用 |

### D2-04 做饭、吃饭 `d2_lunch`（12:00）

| 项 | 内容 |
|---|---|
| 触发 | `d2.harvest_done and !d2.lunch_done` |
| 点位 | `kitchen_counter`（切菜板旁）→ `dining_table`（坐） |
| 她的行为 | 站在切菜板旁**口头**一步一步指导，不示范；做完一起在餐桌坐下（`pose sit at=dining_table`），`act eat`，聊天 |
| 步骤（等待） | ① 切菜 `seen.chopped.carrot and seen.chopped.tomato` → ② 下锅 `seen.pot_added.carrot and seen.pot_added.tomato` → ③ 搅拌 `seen.stirred.pot` → ④ 开火 `wait_signal stove_on`（昨天已记过 seen.stove_on，所以只认开始等待之后的；提醒两次后继续，灶台可能本来就开着）→ ⑤ 洗盘子 `seen.washed.plate_1 and seen.washed.plate_2` → ⑥ 盛两盘 `seen.served.plate_1 and seen.served.plate_2` → 玩家到餐桌 2.5 m 内 |
| 提示 / 超时 | 每步 45 s × 2 次（`L_d2_cook_nudge_*`），①②③⑤⑥之后继续等（必须）；④ 40 s × 2 次后继续；餐桌 30 s × 2 次 `L_d2_lunch_come` |
| 台词 | `L_d2_cook_intro`、`L_d2_cook_chop`、`L_d2_cook_chop_good`、`L_d2_cook_pot`、`L_d2_cook_stir`、`L_d2_cook_stove`、`L_d2_cook_simmer`、`L_d2_cook_wash`、`L_d2_cook_serve`、`L_d2_cook_done`、`L_d2_lunch_taste`、`L_d2_lunch_two`（"I haven't cooked for two in a long time."）、`L_d2_lunch_while`（"…Well. Not in a while."）、`L_d2_lunch_more`（迅速重新微笑，圣经 7.1 习惯三） |
| 状态 | affection **+8**；写 `d2.lunch_done` |
| 待补充 | 物品位置（刀在切菜板旁、汤勺挂在锅边、盘子在水池边）按场景核对；盘子 id 约定 `plate_1` / `plate_2`（见第 2 节） |
| 伏笔 | "for two… not in a while" = 前任们；D1-06 桌上本来就有两只杯子 |

### D2-05 壁炉长谈 `d2_fireside`（18:00）⭐⭐ 全篇最大的高峰

| 项 | 内容 |
|---|---|
| 触发 | `d2.lunch_done and !d2.fireside_done` |
| 点位 | 领路到 `fireplace`，她坐下（`pose sit at=fireplace`） |
| 准备 | 歪头请求（`anim head_tilt` 占位）："Could you light a candle? And the fireplace, too?" → `wait_signal candle_lit:*`（40 s × 2 次，之后继续，蜡烛只是气氛）→ `seen.fireplace_lit`（必须）→ "Could you turn on the radio?" → `seen.radio_on`（必须）→ `emit bgm:fireside`（占位） |
| 新闻插播 | 收音机开机后自己播出 "…still no word on the missing—"（收音机的音频，Yunfan）；4 s 后她轻声 "Oh, not this one…" → `emit radio:switch`（收音机订阅、自己换台；**她不走过去**）→ "There. That's better." |
| 长谈 6 段 | 每段之后沉默 5–10 s：`wait 5` + `wait_gaze timeout=5`（玩家看向她就提前结束 = 用视线回应；第 6 次在 "forever" 之后） |
| ① 回顾这两天 | 只说真实发生过的事：`seen.item_found.hand_mirror` → 镜子（`seen.item_placed.hand_mirror.fireplace` 时补一句"就在壁炉台上，你放的地方"）；`seen.sowed.carrot`（+ `seen.harvested.carrot`）→ 胡萝卜；`seen.gift.tea_cup` → 你泡的茶；`d1.stars_done` → 饼干和饼干屑；收尾 "I keep a little list in my head. Of everything we've done." |
| ② 她的回忆 | 圣经 10.2：家里的下午茶（"Someone always put too much honey in mine"，回收蜂蜜喜好）、第一只小羊站不起来，她陪了一夜，早上站起来了 → "I'd always look after things. So they'd never be alone." |
| ③ 孤独 | "It gets so quiet here in winter." 雪、羊圈、只有收音机说话；摆出两只杯子再放回去一只（圣经 9.7）；"You get used to it. …Mostly." |
| ④ 曾经有人陪过她 | "Someone stayed with me once. For a very long time." 和她一起听这台收音机；"She could have gone anywhere, you know. But she stayed."；"She's up on the hill now. With the flowers."（暗指 Sora，不说名字） |
| ⑤ 欣赏玩家 | "But then you came." "You do the little things I ask, and you do them so carefully."（把配合当成感情，圣经 29）；"I don't think I've smiled this much in a long time." → 移开视线（`look none`，圣经 7.3）→ "…Sorry. That was a strange thing to say, wasn't it?" → 看回来 |
| ⑥ 永远 | "The fire. The radio. You, right here." → ⭐ "If only it could stay like this forever." → 最长的沉默（视线回应）→ "…Hehe. Listen to me. The fire's making me sentimental."（迅速重新微笑）→ "Thank you for tonight, Sunshine." |
| 台词数 | 本节拍共写 36 句（准备 7 + 长谈 29，其中胡萝卜两句互斥）；按 seen.* 实际播出 30–35 句，长谈本身至少 23 句；测试要求 ≥ 25 句、6 次视线沉默 |
| 状态 | affection **+20**；写 `d2.fireside_done` |
| 人设检查（圣经 29） | 同一人格：温柔是真的（回忆、感谢），孤独（冬天、两只杯子），执着（清单、"永远"），引导（请求点火、开收音机，"There. That's better."）；没有第 26.6 节的禁忌句；不提囚禁、合同、机器人、游戏 |
| 待补充 | 收音机的新闻音频和换台由 Yunfan 实现（开机即播，约 3–4 s）；`bgm:fireside` 由 BGM_Player 订阅（P4）；蜡烛 / 收音机的位置台词（"on the mantel"、"on the shelf"）按场景核对 |
| 伏笔 | 镜子在壁炉台上 → D2-07 第一条线索；"she stayed" ↔ D1-07 "She stayed till the very end" ↔ Sora 走到终局门口又回来（圣经 32.2）；"forever" ↔ 终身合同（D2-07）、结局 B |

### D2-06 她离开 `d2_leave`（22:00）

| 项 | 内容 |
|---|---|
| 触发 | `d2.fireside_done and !d2.left` |
| 点位 | `fireplace` → `farmhouse_door` → `cemetery`，然后离场 |
| 她的行为 | 起身、伸懒腰（`anim stretch` 占位）："Mm… I'm going to visit the graves on the hill. You go on to bed, okay?" "I like to say goodnight to them. Don't wait up~" → 走出门 → 走到墓地 → `offstage`（到了之后，在玩家看不见时隐藏：渲染、碰撞、NavMeshAgent 关闭，不参与 Routine / 用身体的 Reaction） |
| 心声 | 她出门时："…That mirror. And the card on the fireplace."（`think … nowait`） |
| 状态 | `set bed_locked true` + `emit bed:locked`（纸条读到之前床不能睡；点床 → `bed_refused` → `react_bed_refused` 心声 "I can't sleep… that mirror's still on my mind."）；写 `d2.left` |
| 伏笔 | D1-07 扫墓（她说 "I like coming here. It makes me feel less alone."） |

### D2-07 深夜调查 `d2_investigate`（22:00 → 00:00，玩家独立行动）

| 步骤 | 等待 | 卡住时的心声（90 s，保底，只说一次） | 完成后时间 |
|---|---|---|---|
| 0 | 她不在场时什么都不做；跳转 / 读档进来她还在场：先 `goto cemetery` + `offstage`；`bed_locked` = true | — | — |
| 1 用手镜照壁炉卡片 | `seen.clue.mirror_card` | "That card on the fireplace… the writing looks backwards. And her mirror's right there." | 22:30 |
| 2 抽出红书 | `seen.clue.red_book` | "A red book… there was one on the shelf, wasn't there?" | 23:00 |
| 3 回卧室关八音盒，弹出书房钥匙 | `seen.item_pickup.study_key` | "The music box in my room… it's still playing." | 23:20 |
| 4 进入书房 | `player.in.study`（StoryZone `study`，玩家头显在书房里才算） | "This key… it has to be for her study." | 进门后心声 "It's getting late… she'll be back soon. I shouldn't be poking around her room. Just a quick look."；23:40 |
| 5 解谜，打开保险箱 | `seen.safe_open`（120 s） | "A safe… the numbers must be written down somewhere in here." | 00:00 |
| 6 读到纸条 | `seen.clue.safe_note`（60 s） | "There's a folded note under the photos." | — |

- **纸条**（道具文字，Yunfan；第三条**加粗**）：

  > *There are three things you need to do:*
  > 1. *Keep what you found in the study a secret.*
  > 2. *Put the fuse back in the cellar.*
  > 3. ***Suspect Kuri. But never make her your enemy.***

  读到后玩家在心里读一遍（4 句 `think`）。字幕不支持富文本（KuriSubtitle `richText = false`），所以第三条单独一句、前面停 1.5 s 来强调；**粗体在纸条道具上**。
- 保险箱里：前任们的照片、终身合同、逃生地图、纸条（道具，Yunfan）。
- 状态：写 `d2.note_read`。
- 【待补充】书房里同时埋设的童谣书、作息线索；各步心声提示要按实际谜题措辞再核对。
- 伏笔：D1-03 手镜（她请你放在壁炉上）、D2-05 她提到镜子"就在壁炉台上"；纸条第 2 条 → D3-03 保险丝；"Suspect Kuri" 与 D2-05 刚建立的好感正面冲突（本日的反转）。

### D2-08 她回来 `d2_return`（00:10）

| 项 | 内容 |
|---|---|
| 触发 | `d2.note_read and !d2.done`（= 读到纸条） |
| 开场 | `emit sfx:front_door`（远处的开门声，占位，**新增信号**）+ 心声 "She's back. I need to get to my room — now."；`set bed_locked false` + `emit bed:unlocked`；`set sleep.hold true`（玩家可以躺下，但先不睡着，等她来看过）；`onstage cemetery`（在玩家看不见时出现在墓地） |
| 路线 | `cemetery` → `farmhouse_door` → `bed_side`（先看一眼玩家）→ `study_room`；每段 `goto … on_see=d2_spotted`：**走路时一直用状态系统的视野（110° / 15 m、无遮挡）检测**，看到玩家就停下、按玩家所在的地方处理 |
| 视线分支 | 见下表 |
| 之后 | 被看到（走廊 / 书房）：她站在原地 `face player` + `look player`，话少、一直注视你，但仍劝睡；`set sleep.hold false` → `call bedtime_drowsy`（0.4：60 s 没上床 → 心声 + 视野变暗；再 60 s → 闭眼；已经在床上 = 立刻入睡）→ 睡眠转场（day → 3）→ Day 3 |
| Day 3 入口 | `wait_until day >= 3`（90 s 兜底 `set day 3`）；`mode.free` 随 `day >= 3` 自动变真，早安由 `react_good_morning` 负责；`clock flow 1`（Day 3 起时间流动，1 游戏分钟/秒）；写 `d2.done`。**TODO(P2)**：D3-00 早安后第一次领路到任务板 |
| 只是警告 | 不回检查点（圣经 15.6 的"该段重试"按总脉络 v0.3 改为只警告） |

| 她看到玩家时，玩家在 | 判定 | 她的反应 | 状态 |
|---|---|---|---|
| **书房里** | `player.in.study`（StoryZone） | 突然安静（圣经 7.1 习惯二）：面向、注视、停 1 s → "…What are you doing in here?" → 停 2 s → "It's late. You should be asleep."（`[neutral]`，严肃） | suspicion **+25**，`d2.caught_study` |
| 床上 | `player_in_bed` | 走到 `bed_side`，轻声 "Goodnight, Sunshine."，然后回书房 | — |
| 自己卧室里、没躺下 | `player.in.bedroom` | "Oh — still up? Into bed with you, sleepyhead~"，然后回书房 | — |
| 走廊或卧室外（其他任何地方） | 以上都不是 | "Sunshine? It's so late. Off to bed, okay?" → "Go on. I'll wait." | suspicion **+5**，`d2.caught_hall` |
| 一路都没看到 | — | 到 `bed_side`：玩家在床上 → 轻声晚安；不在 → `approach player 2 on_see=d2_spotted` 去找，看到后按上面几行处理（走到身边还没"看到"也按找到处理） | 同上 |

- 区域判定：书房 / 卧室用 StoryZones（`player.in.study`、`player.in.bedroom`，头显位置，防抖 0.3 s）；其他区域都算"走廊或卧室外"。
- 时间窗口：从墓地走回来的路程就是玩家逃回卧室的时间。太长 / 太短时调整 `onstage` 的点位（例如改成 `farmhouse_door` 附近）。

## 2. 需要队友的信号（与总脉络一致）

| 信号 | 谁 | 节拍 | 说明 |
|---|---|---|---|
| `harvested:carrot` / `harvested:tomato` | Zijian | D2-03 | 也可以发 `harvested:plot_<n>:<crop>`（会自动记成同样的 `seen.harvested.<crop>`） |
| `item_pickup:carrot` / `item_pickup:tomato`、`item_drop:*` | 自动（NpcDirector 读 XR 选中物 + ItemCatalog） | D2-03 | 队友也发的话会去重 |
| `chopped:carrot` / `chopped:tomato` | Yunfan | D2-04 | `chopped:<食材>` |
| `pot_added:carrot` / `pot_added:tomato` | Yunfan | D2-04 | `pot_added:<食材>` |
| `stirred:pot` | Yunfan | D2-04 | |
| `stove_on` | Yunfan | D2-04 | 和 Day 1 泡茶是同一个信号（每次开火都发） |
| `washed:plate_1` / `washed:plate_2` | Yunfan | D2-04 | **约定：两个盘子的 id 是 `plate_1`、`plate_2`** |
| `served:plate_1` / `served:plate_2` | Yunfan | D2-04 | 同上 |
| `candle_lit:<id>` | Yunfan | D2-05 | 任意一支蜡烛 |
| `fireplace_lit`、`radio_on` | Yunfan | D2-05 | |
| `clue:mirror_card`、`clue:red_book`、`clue:safe_note`、`safe_open` | Yunfan | D2-07 | |
| `item_pickup:study_key` | 自动（ItemCatalog 需要有 study_key）/ Yunfan | D2-07 | |
| `enter:study` / `exit:study`、`enter:bedroom` / `exit:bedroom` | 自动（StoryZones） | D2-07、D2-08 | 只要摆好 StoryZones |
| `player_in_bed` / `player_out_of_bed` | Yunfan（床） | D2-08 | |

剧情发出、需要订阅方的信号：

| 信号 | 订阅方 | 说明 |
|---|---|---|
| `bgm:fireside` | BGM_Player（P4） | 收音机音乐 |
| `radio:switch` | Yunfan（收音机） | 新闻插播后自己换台 |
| `bed:locked` / `bed:unlocked` | Yunfan（床，可选） | SleepController 已经读 `bed_locked`；床可以用它改提示 |
| `sfx:front_door` **（新增）** | 待定（音效） | D2-08 远处的开门声；总脉络只写了"一个音效"，没有信号名 |

完整、自动生成的清单见 [SignalCatalog.md](SignalCatalog.md)。

## 3. 用调试面板走一遍 Day 2

1. Main → Start 进入 Day 1，用面板 **Jump To Task** 选 `d2_wake`（或走完 Day 1）。勾 prepare：Day 1 的任务记为完成，不会在 Day 2 之后重播。
2. 每个等待都在「正在等待」里有按钮：`seen.*` → 对应信号、`held.*` → `item_pickup:*`、`player.in.study` → `enter:study`、`wait_player` / `wait_gaze` → 把玩家传送到她面前并面向她。**Satisfy all** 一次做完；**Auto Advance** 可以自动推进（但不会替你"被她看到"）。
3. 直接跳：**Jump To Task** `d2_fireside`（D2-05）、`d2_investigate`（D2-07）、`d2_return`（D2-08）。
4. D2-08 的三种分支（她走路时「正在等待」显示 `walking to farmhouse_door; on_see=d2_spotted`）：
   - **走廊**：点「she sees you outside the rooms (hallway)」→ "Sunshine? It's so late…"，suspicion +5。
   - **书房**：点「she sees you in the study」（= `enter:study` + 一次强制看见）→ 停 1 s，"…What are you doing in here?"，suspicion +25。
   - **没看到**：什么都不点，让她走到 `bed_side`。之前在「手持物 / 推进」里发 `player_in_bed` → 轻声 "Goodnight, Sunshine."；不发 → 她去找你（`approach player`），这时再点上面的按钮或等她走到你身边。
   - 也可以在她走到卧室门口时点「she sees you in the bedroom」。

## 4. affection / suspicion 汇总

| 节拍 | affection | suspicion |
|---|---|---|
| D2-04 做饭吃饭 | +8 | — |
| D2-05 壁炉长谈 | +20 | — |
| D2-08 被看到 | — | 走廊 +5 / 书房 +25 |
| Day 2 合计 | +28（Day 1 是 +51；起点见 KuriStateSystem 3.3，上限 100） | 0 / 5 / 25 |
