# Day 2 节拍表（Beat Sheet）

> 依据：[StoryMasterOutline.md](../StoryMasterOutline.md) v0.3（0.2 台词原则、0.4 睡前约束、第 3 节 D2-01 ~ D2-08、第 13 节点位）、[KuriCharacterBible.md](KuriCharacterBible.md) 第 2、7、9、10、14、15、26、27、29、32 章、[KuriStateSystem.md](KuriStateSystem.md) 3.5 / 第 5 节。
> 实现：`Assets/Shicheng/Story/Data/Scripts/day2.story`（入口任务 `d2_wake`，Day 1 睡眠转场后 `d1.done` 为真时自动开始）。
> 状态：P1-b 草稿，2026-11-21；**R1 节奏改版**（2026-11-21，第一轮试玩后，设计见 [Pacing_Plan.md](Pacing_Plan.md)）：上午 / 下午两段自由时间、收获和做饭改用汇总信号、`day_start:2`、可选任务回响；D2-05 之后不变（只把读 `seen.harvested.carrot` 的回响改成读 `seen.task_done.harvest`）。台词全部英文、内联（`say L_d2_xxx "..." tone="..."`），每句后有中文注释；心声用 `think`（不配音）。
> 新的 DSL（P1-b）：`offstage` / `onstage <点位>`、`goto|approach … on_see=<任务>`、`wait_gaze`、`lead … missing=<台词>`、脚本键 `sleep.hold`。见 [StorySystem.md](../Systems/StorySystem.md) 第 18 节。

## 0. 约定

- **串联**：每个节拍是一个 `once` 的 story 任务，用 `d2.*` 键串起来（前一个任务结束时写入）。剧情节拍 **Fixed**：每个节拍开头 `clock jump` 到总脉络的时间点，深夜调查每完成一步跳一次。
- **时间（R1）**：名义时刻 D2-01 08:30 → **上午自由时间 08:30 → 10:30（Flow）** → D2-02 10:30 → D2-03 11:00 → D2-04 11:30（午餐结束 `clock jump 12`）→ **下午自由时间 12:00 → 18:00（Flow）** → D2-05 18:00 → 其后不变。D3-A：Flow 统一为 NpcStatsConfig `freeClockMinPerSec`（3 游戏分钟 / 现实秒）。自由时间提前结束时时钟不追赶，下一个节拍 `clock jump <名义时刻> 3`（平滑过渡）；已在那个时刻就跳过。
- **自由时间块（R1）**：同 Day 1（`free_time`，StorySystem.md 第 19 节）：接触 → `on_contact`；到点 → 她走去找玩家（`seek`）→ `on_timeout`；两个出口都接同一个下一节拍。不瞬移玩家，不重复催促。
- **台词规范**同 Day 1：只邀请、不命令（*let's / we / could you*）；说清楚物品位置；不做指向动作；不示范；夸具体的事。
- **affection**：D2-04 +8、D2-05 +20（Day 1–2 只由剧情写入）。**suspicion**：只在 D2-08 写（走廊 +5 / 书房 +25，KuriStateSystem 3.5「剧情直接写入」）。anxiety 在剧情任务期间自动累积（D2-05 很长，会明显增加）；她离场期间不累积。
- **等待写法**：玩家可能提前完成的事用 `wait_until seen.<信号>`（R1：收获、烹饪、上桌都用汇总信号）。必须完成的步骤：带提醒的等待后再接一个不带超时的等待。
- **深夜她不在场**：D2-07 的提示全部是玩家心声（`think`），不用她的提醒台词（测试 `TheNightNeedsNoHerVoiceWhileSheIsAway` 检查）。
- **走流程**：队友信号接好之前，用 **FarmSide → Debug → Story Signal Panel**「正在等待」一键满足；见第 3 节。
- **换装（O2，Docs/Systems/Outfit.md）**：C02 Day 1 晚 → Day 2 晨（厨房服）、C04 Day 2 夜 → Day 3 晨（农活服）都在睡眠黑屏里由 O1 的阶段默认服装完成，脚本里没有 `outfit` 命令；Day 3 起不再每日换装。C03 下午睡衣见下午自由时间。

## 1. 节拍

### D2-01 早安 `d2_wake`（08:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.done and !d2.wake`（Day 1 睡眠转场后；SleepController 已把 `day` 设为 2，脚本再兜底一次） |
| 开头 | **R1 #008：`emit day_start:2`**（新信号，Yunfan 订阅并**由 Yunfan 决定重置哪些环境物品**；剧情自己不重置任何物品，也不清任何 d1.* 状态） |
| 点位 | `bedroom_door` → `bed_side`（玩家在 `WakeSpawn`），然后她自己走去 `sheep_pen`（上午自由时间） |
| 她的行为 | 复用 Day 1 写法：`warp bedroom_door`（她和门口都不在玩家视野里时瞬移，5 s 后还看得到就走过去）→ 走到床边、面向玩家；提醒换衣服；说今天教你照顾小羊、她先去羊圈、有兴趣随时来找她；**不领路**，说完自己先走 |
| 等待 | 无（换衣服只提醒，不等待；工作服在 Day 1 已经换过一次） |
| 台词 | `L_d2_wake_oh`、`L_d2_wake_morning`、`L_d2_wake_clothes`（"Clothes!"）、`L_d2_free_intro_am`（S5 B15："Come find me at the pen. Clover and Mallow are waiting to meet you!"）、`L_d2_free_list`（R2-P1：清单上有新小事）；玩家无声回应已删（S5）。旧 `L_d2_wake_pen` 已不存在。S5 B14：早安前 `anim waveleft`（左手挥手） |
| 状态 | 写 `d2.wake` |

### 上午自由时间 `d2_morning`（R1：08:30 → 10:30，Flow，现实约 40 秒）

| 项 | 内容 |
|---|---|
| 触发 | `d2.wake and !d2.morning_done` |
| 点位 | `sheep_pen` |
| 她的行为 | `free_time d2_morning from=8.5 to=10.5 at=sheep_pen act=feed`：她走到羊圈，头顶 "Feeding the sheep…"；时钟流动 |
| 出口 | **接触**（提前到羊圈找她）→ `d2_morning_found`：`L_d2_free_found_am`、affection +1、`did.found_d2_am` → 立即开始 D2-02；**到点 10:30** → 她走来找玩家（`seek`）→ `d2_morning_invite`：`L_d2_free_invite_am`（小羊很可爱，邀请一起去看）。**不瞬移玩家，不连续催促**（D2-02 原有的等待 / 接人照旧） |
| 写入 | `d2.morning_done` |
| 伏笔呼应 | 和 Day 1 同样从门外走进来（0.3）；"you remember where it is" 回收 D1-04 故意走错到羊圈 |

### D2-02 小羊 `d2_sheep`（10:30）【养殖区待补充】

| 项 | 内容 |
|---|---|
| 触发 | `d2.morning_done and !d2.sheep_done`（R1：名义时刻 09:30 → 10:30，开头 `clock jump 10.5 3`） |
| 点位 | `sheep_pen`（蓝轴 = 面向羊圈） |
| 她的行为 | `act feed`（头顶 "Feeding the sheep…"）等玩家到 4 m 内；一直不来：她走过去接，再领回羊圈；面向羊圈说小羊，再转向玩家 |
| 等待 / 提示 | `wait_player 4`，60 s × 2 次 `L_d2_sheep_call`；之后 `approach player 4` + `lead sheep_pen`（回追台词 `L_d2_sheep_fetch`） |
| 台词 | `L_d2_sheep_fav`（S5 B16："This is Clover. She follows me everywhere. And Mallow's the quiet one."，看向 `Sheep_Clover` / `Sheep_Mallow`）、`L_d2_sheep_easy`（"Sheep are easy to love. They never wander off."，圣经 9.1）、`L_d2_sheep_field` |
| 状态 | 写 `d2.sheep_done` |
| 待补充 | 养殖任务（喂羊信号 `fed:sheep_*`）做好以后：她请玩家一起喂，等信号；现在只有标签和台词（R1：不做临时测试条件） |
| 可选任务回响 | 开头 `if did.found_d2_am` → `L_d2_echo_found`（提前来找她）。「自由时间看过小羊」**省略**：没有羊圈区域（StoryZone）或喂羊信号可判定（见 Progress_R1.md 决策记录）；提前到羊圈找她已由上一行覆盖 |
| 伏笔 | "never wander off" = 小羊即玩家（圣经 32.2：#5 是童谣里的小羊）；D1 闲聊 "The lambs were born this spring" |

### D2-03 收获 `d2_harvest`（11:00）

| 项 | 内容 |
|---|---|
| 触发 | `d2.sheep_done and !d2.harvest_done`（D3-A：名义时刻 11:00，开头 `clock jump 11 3`） |
| 点位 | 未收获：领路到 `farm_field`（路上闲聊 `L_d2_chat_*`）；然后领路到 `kitchen_counter` |
| 她的行为 | **R1：只依赖一个汇总信号 `task_done:harvest`**（Zijian 的农田）。先看 `seen.task_done.harvest`：**已经收好**（自由时间里提前收了）→ 跳过教学，夸一句；**没收** → 领到田里，"Our first harvest!"（用 *our*），建议先浇水再试着收，表现出对收成的期待；收完夸具体的事（"You grew these"）。然后邀请去厨房，`lead kitchen_counter`（**无 require**：玩家可以带自己收的菜，也可以用冰箱里的） |
| 等待 / 提示 | 未收获时 `wait_until seen.task_done.harvest`（30 s × 2 次 `L_d2_harvest_nudge`，90 s 仍没有 → `L_d2_harvest_later`（B18，改用冰箱里的菜）；收完说 `L_d2_harvest_basket`（R2-B：桌上收获的菜可以用篮子装起来带回去，待配音；旧 `L_d2_harvest_bag` 已并入、禁用）） |
| 台词 | `L_d2_harvest_already`（R1 新：已经收好）、`L_d2_harvest_first`、~~`L_d2_harvest_water`~~（R2-B 禁用：不再说"先浇水"，id 保留）、`L_d2_harvest_good`、`L_d2_harvest_kitchen`。**删除**：`L_d2_need_both`（"We'll need both!"）和 `require="held.carrot and held.tomato"`；`L_d2_harvest_how`（"…We'll need both for lunch!"，只种一种时也不成立）不再使用 |
| 可选任务回响 | 已收获分支的 `L_d2_harvest_already` = 「自由时间提前收获」；未收获分支 `if did.sow_both` → `L_d2_echo_both`（两样都种了：对收成的期待更具体） |
| 状态 | 写 `d2.harvest_done` |
| 伏笔 | D1-05 "Let's plant both! I love both."（喜好伏笔 1） |
| #012 | 试玩里"做饭时她没去厨房"：很可能就是旧的 `lead kitchen_counter require="held.carrot and held.tomato"`——玩家手上没有同时被 ItemCatalog 识别为 carrot 和 tomato 的物品时，她停在原地反复说 "We'll need both!"，永远到不了厨房，D2-04 也不会开始。R1 删除 require 后排除了这个原因；如果复测仍出现，再查 `kitchen_counter` 点位和 NavMesh（见 Progress_R1.md） |

### D2-04 做饭、吃饭 `d2_lunch`（11:30 → 12:00）

| 项 | 内容 |
|---|---|
| 触发 | `d2.harvest_done and !d2.lunch_done`（D3-A：名义时刻 11:30，开头 `clock jump 11.5 3`，结束 `clock jump 12 3`） |
| 点位 | `kitchen_counter`（切菜板旁）→ `dining_table`（坐；N2：`Seat_Lunch_Kuri`，先拉玩家的椅子再拉自己的椅子坐下） |
| 她的行为 | 站在切菜板旁**口头**一步一步指导，不示范；做完一起在餐桌坐下（`pose sit at=dining_table`），`act eat`，聊天；**午餐结束 `clock jump 12 3`** |
| 步骤（R1，等待） | ① 切菜 `seen.chopped.carrot and seen.chopped.tomato` → ② 烹饪：她口头说放进锅里、撒盐、搅拌（R2-B：`L_d2_cook_pot` → `L_d2_cook_salt`（待配音）→ `L_d2_cook_stir`；"开火" `L_d2_cook_stove` 已禁用，SoupPot 不需要点火，但搅拌要先撒盐才解锁），**只等 `seen.task_done.cook_soup`**（新汇总信号，Yunfan 的厨房；不再等 `pot_added:*`、`stove_on`、`stirred:pot`，真实的烹饪互动照旧由厨房提供）→ ③ 洗两只盘子 `seen.washed.plate_1 and seen.washed.plate_2` → ④ 盛菜上桌 **只等 `seen.served.dish`**（新汇总信号，不再分别等 `served:plate_1/2`）→ ⑤ 玩家到餐桌 2.5 m 内，共进午餐（原样） |
| 提示 / 超时 | 切菜：第一次 45 s 提示冰箱 `L_d2_cook_fridge`（"There's carrot and tomato in the fridge too~"），第二次 45 s 提示刀 `L_d2_cook_nudge_chop`；切菜期间玩家点击她（`npc:click`）也说冰箱这句（`d2_fridge_hint`）。烹饪：45 s 一次，依次 `L_d2_cook_nudge_pot` / `_stove` / `_stir`；洗盘、上桌 45 s × 2 次；以上之后都继续等（必须）。餐桌 30 s × 2 次 `L_d2_lunch_come` |
| 台词 | `L_d2_cook_intro`、`L_d2_cook_chop`、`L_d2_cook_chop_good`、`L_d2_cook_pot`、`L_d2_cook_salt`（R2-B 新，提示 `L_d2_cook_nudge_salt`）、`L_d2_cook_stir`、`L_d2_cook_done`（S5 L01：`task_done:cook_soup` 之后才夸）、`L_d2_cook_wash`、`L_d2_cook_table`（I-C：端到桌上，30 s 后 `L_d2_cook_nudge_table`，60 s 仍没放则 `L_d2_cook_table_skip` 只提示餐垫（S5 B19），90 s 照常继续）、`L_d2_cook_fridge`（R1 新）、`L_d2_lunch_taste`、`L_d2_lunch_two`（现稿 "I haven't cooked for two in a while."，停顿落在 'a while' 前；旧 `L_d2_lunch_while` 已并入，不存在）、`L_d2_lunch_more`（迅速重新微笑，圣经 7.1 习惯三） |
| 状态 | affection **+8**；写 `d2.lunch_done` |
| 待补充 | 物品位置（刀在切菜板旁、汤勺挂在锅边、盘子在水池边）按场景核对；盘子 id 约定 `plate_1` / `plate_2`（见第 2 节） |
| 伏笔 | "for two… not in a while" = 前任们；D1-06 桌上本来就有两只杯子 |

### 下午自由时间 `d2_afternoon`（D3-A：12:00 → 18:00，Flow，现实 2 分钟）

| 项 | 内容 |
|---|---|
| 触发 | `d2.lunch_done and !d2.afternoon_done` |
| 点位 | `study_room`（她在书房坐着休息） |
| 她的行为 | 午饭后说去书房休息一会儿、中午很开心（`L_d2_free_intro_pm`，S5 L09；厨房始终开放）；`free_time d2_afternoon from=12 to=18 at=study_room act=rest pose=sit no_contact_in=study outfit=sleepwear`：她去书房坐下，头顶 "Resting…"；**O2（C03）：到了书房、坐下之后立刻请求换睡衣**（`outfit=` 只在她真的到达后才请求、不阻塞；O1 等书房门关好、玩家视线被挡才换，超时就保持厨房服）。所以敲门 / 到点 / 提前接触三个出口出来时都已是睡衣，不另处理出口；接触发生在她进书房之前就不换（下一次黑屏按阶段表补）。玩家可以整理房屋、浇花、探索农舍，有机会注意到异常 |
| 出口 | **接触**（在书房门口等处、书房区域外被她看见；点击她；或 16:00 起敲书房门 `knock:study`，S5 B21，Yunfan 待回传）→ 她走出来 → `d2_afternoon_found`：`L_d2_free_found_pm`、affection +1、`did.found_d2_pm`；**到点 18:00** → 她走出书房找玩家（`seek`，不传送）→ `d2_afternoon_invite`：`L_d2_free_invite_pm`（温柔邀请到壁炉旁坐坐）。两个出口都接 D2-05 |
| 书房 | 走进书房（StoryZone `study`）= 心声：16:00 前 "She's resting in the study. I'd better let her have some quiet."（B20），16:00 起 "She might be awake by now. I could knock."（`P_d2_study_knock`）；3 s 后还在里面 = **硬闯**：她坐在书桌前 "Hm? Did you need something?" → 把玩家领到 `living_room` → "I'll rest a little longer. Make yourself at home." → 回书房，自由时间继续；不加 suspicion，detection +10（reactions.story：`react_study_resting` / `react_study_intrude` / `study_walk_out`）。在书房里不算「找到她」（`no_contact_in=study`）。**Q2：书房对玩家身体是封的**（Day 1 全天、Day 2 拿钥匙前；门洞盒子 + 传送拒绝 + 头探进去 0.3 s 淡黑被带到门外 1 m），上面的心声 / 硬闯只会在探身那一瞬出现 |
| 写入 | `d2.afternoon_done` |

### D2-05 壁炉长谈 `d2_fireside`（18:00）⭐⭐ 全篇最大的高峰

| 项 | 内容 |
|---|---|
| 触发 | `d2.afternoon_done and !d2.fireside_done`（R1：下午自由时间之后；S5：长谈按 V0.2 F05–F25 重写） |
| 点位 | 领路到 `fireplace`，她坐下（`pose sit at=fireplace`；N2：坐 `Seat_Sofa`，没摆时用点位） |
| 准备 | 歪头请求（`anim head_tilt` 占位）："Could you light the candle? And the fire, too?" → `wait_signal candle_lit:*`（40 s × 2 次，之后继续，蜡烛只是气氛）→ `seen.task_done.light_fire`（必须）→ "There. That's much better. Shall we have the radio on?" → `seen.radio_on`（必须）→ `emit bgm:fireside`（占位） |
| VR 定点（S6） | 点灯 / 点火 / 开收音机要走动，所以收音机之后才 `emit anchor:enter:fireside` + `wait_signal anchor:ready:fireside`（玩家的头落到 `PlayerAnchor_Fireside`，锁移动 / 传送）；谈话结束 `emit anchor:release`。午餐同理：`wait_player` 之后吸附到 `PlayerAnchor_Lunch`，说完谢谢后释放。点位没摆时跳过 |
| 新闻插播 | 收音机开机后自己播出 "…still no word on the missing—"（收音机的音频，Yunfan）；4 s 后她轻声 "Oh… not this one." → `emit radio:switch`（收音机订阅、自己换台；**她不走过去**） |
| 长谈 6 段 | 每段之后 `wait 1.5` + `wait_gaze timeout=3`（玩家看向她就提前结束 = 用视线回应；第 6 次在 "forever" 之后，1.5–2.5 s）。S5：没有玩家心声 |
| ① 此刻与午餐 | F05 `L_d2_talk_warmer`、F06 `L_d2_talk_nice`、F07 `L_d2_talk_lunch`（S5：不再逐项回顾镜子 / 胡萝卜；镜子放得太晚时开头补一句感谢 `L_d1_mirror_there`） |
| ② 两只杯子 | F08 家里的甜茶（蜂蜜）、F09 摆两只杯子再收回一只、F10 "Today, I didn't have to." |
| ③ 小鹿和两只碗 | F11–F14（只讲开头，不提朋友的去向；三册书在书房，非必读） |
| ④ 曾经有人陪过她 | F15–F18：很久很久 → "But she stayed." → "With the flowers." → 现在还去道晚安（暗指 Sora，不说名字） |
| ⑤ 然后你来了 | F19 房子太大、F20 "But then you came."、F21 小事也变得重要 → 移开视线再看回来（圣经 7.3） |
| ⑥ 永远 | "The fire. The radio. You, right here." → ⭐ "If only it could stay like this forever." → 最长的沉默（视线回应）→ "…Hehe. The fire's making me sentimental."（迅速重新微笑）→ "Thank you for tonight, Sunshine." |
| 台词数 | 长谈 21 句（S5），测试要求整节 ≥ 20 句、6 次视线沉默 |
| 状态 | affection **+20**；写 `d2.fireside_done` |
| 人设检查（圣经 29） | 同一人格：温柔是真的（回忆、感谢），孤独（冬天、两只杯子），执着（清单、"永远"），引导（请求点火、开收音机，"There. That's better."）；没有第 26.6 节的禁忌句；不提囚禁、合同、机器人、游戏 |
| 待补充 | 收音机的新闻音频和换台由 Yunfan 实现（开机即播，约 3–4 s）；壁炉音乐由 `StoryBgmController` 的 `fireside` cue 订 `fireside:start`（`bgm:fireside` 目前无人订阅；clip 由作者拖入）；蜡烛 / 收音机的位置台词（"on the mantel"、"on the shelf"）按场景核对 |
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
| 5 解谜，打开保险箱 | `seen.task_done.safe_opened`（120 s） | "A safe… the numbers must be written down somewhere in here." | 00:00 |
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
| Day 3 入口 | `wait_until day >= 3`（90 s 兜底 `set day 3`）；`mode.free` 随 `day >= 3` 自动变真，早安由 `react_good_morning` 负责；脚本只写 `d2.done`；D3-A：进入自由模式时由 NpcDirector 以 `freeClockMinPerSec`（3 游戏分钟/真实秒）开始流动（不再 `clock flow 1`）。板面与委托在 D3-11 处理 |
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
| `task_done:harvest` **（R1 新增）** | Zijian | D2-03 | 收获的汇总信号（收完即发；自由时间里提前收也一样） |
| `chopped:carrot` / `chopped:tomato` | Yunfan | D2-04 | `chopped:<食材>` |
| `task_done:cook_soup` **（R1 新增）** | Yunfan | D2-04 | 菜做好了的汇总信号 |
| `washed:plate_1` / `washed:plate_2` | Yunfan | D2-04 | **约定：两个盘子的 id 是 `plate_1`、`plate_2`** |
| `served:dish` **（R1 新增）** | Yunfan | D2-04 | 菜盛好上桌的汇总信号 |
| `npc:click` **（R1 新增）** | Shicheng（V0.2 B04-5 已实现：`KuriClickTarget`；交互层待实机确认；调试面板可发） | 自由时间、D2-04 切菜 | 自由时间里算「找到她」；切菜时她提示冰箱 |
| ~~`harvested:*`、`pot_added:*`、`stove_on`（D2-04）、`stirred:pot`、`served:plate_*`~~ | — | — | R1 起剧情**不再等待**（仍然接受、照常记录 `seen.*`；`stove_on` 仍用于 D1-06 泡茶） |
| `candle_lit:<id>` | Yunfan | D2-05 | 任意一支蜡烛 |
| `task_done:light_fire`、`radio_on` | Yunfan | D2-05 | |
| `clue:mirror_card`、`clue:red_book`、`clue:safe_note`、`task_done:safe_opened` | Yunfan | D2-07 | |
| `item_pickup:study_key` | 自动（ItemCatalog 需要有 study_key）/ Yunfan | D2-07 | |
| `enter:study` / `exit:study`、`enter:bedroom` / `exit:bedroom` | 自动（StoryZones） | D2-07、D2-08 | 只要摆好 StoryZones |
| `player_in_bed` / `player_out_of_bed` | Yunfan（床） | D2-08 | |

剧情发出、需要订阅方的信号：

| 信号 | 订阅方 | 说明 |
|---|---|---|
| `day_start:2` **（R1 新增）** | Yunfan（订阅；**由 Yunfan 决定重置范围**） | D2-01 开头发出，#008 Day 2 早晨物品重置；剧情自己不重置任何物品 |
| `bgm:fireside` | 无人订阅（实际由 `fireside` cue 订 `fireside:start`，clip 由作者拖入） | 壁炉 / 收音机音乐 |
| `radio:switch` | Yunfan（收音机） | 新闻插播后自己换台 |
| `bed:locked` / `bed:unlocked` | Yunfan（床，可选） | SleepController 已经读 `bed_locked`；床可以用它改提示 |
| `sfx:front_door` **（新增）** | 待定（音效） | D2-08 远处的开门声；总脉络只写了"一个音效"，没有信号名 |

完整、自动生成的清单见 [SignalCatalog.md](../SignalCatalog.md)。

## 3. 用调试面板走一遍 Day 2

1. Main → Start 进入 Day 1，用面板 **Jump To Task** 选 `d2_wake`（或走完 Day 1）。勾 prepare：Day 1 的任务记为完成，不会在 Day 2 之后重播。
2. 每个等待都在「正在等待」里有按钮：`seen.*` → 对应信号、`held.*` → `item_pickup:*`、`player.in.study` → `enter:study`、`wait_player` / `wait_gaze` → 把玩家传送到她面前并面向她。**Satisfy all** 一次做完；**Auto Advance** 可以自动推进（但不会替你"被她看到"）。
3. 直接跳：**Jump To Task** `d2_morning`、`d2_afternoon`（R1 自由时间）、`d2_fireside`（D2-05）、`d2_investigate`（D2-07）、`d2_return`（D2-08）。自由时间期间「正在等待」显示剩余时间，按钮 **end free time early**（= 找到她）/ **jump to 10:30 / 18:00**（= 到点，她来找你）/ `npc:click`。
4. D2-08 的三种分支（她走路时「正在等待」显示 `walking to farmhouse_door; on_see=d2_spotted`）：
   - **走廊**：点「she sees you outside the rooms (hallway)」→ "Sunshine? It's so late…"，suspicion +5。
   - **书房**：点「she sees you in the study」（= `enter:study` + 一次强制看见）→ 停 1 s，"…What are you doing in here?"，suspicion +25。
   - **没看到**：什么都不点，让她走到 `bed_side`。之前在「手持物 / 推进」里发 `player_in_bed` → 轻声 "Goodnight, Sunshine."；不发 → 她去找你（`approach player`），这时再点上面的按钮或等她走到你身边。
   - 也可以在她走到卧室门口时点「she sees you in the bedroom」。

## 4. affection / suspicion 汇总

| 节拍 | affection | suspicion |
|---|---|---|
| 上午自由时间：提前来找她 | +1（可选） | — |
| D2-04 做饭吃饭 | +8 | — |
| 下午自由时间：提前来找她 | +1（可选） | — |
| D2-05 壁炉长谈 | +20 | — |
| D2-08 被看到 | — | 走廊 +5 / 书房 +25 |
| Day 2 合计 | +28（提前来找她最多再 +2；Day 1 是 +51；起点见 KuriStateSystem 3.3，上限 100） | 0 / 5 / 25 |

## 5. 可选任务回响（R1，Pacing_Plan 第 5 节）

| 可选任务 | 判定 | 回响位置 | 台词 |
|---|---|---|---|
| 两种作物都种 | `did.sow_both`（D1-05 写） | D2-03 未收获分支 | `L_d2_echo_both` "Carrots and tomatoes, side by side… I've been dreaming about both since yesterday!" |
| 自由时间提前收获 | `seen.task_done.harvest`（D2-03 开始时） | D2-03 开头 | `L_d2_harvest_already` "You've already brought the harvest in? Look at you, Sunshine!" |
| 自由时间看过小羊 | — | — | **省略**：没有现成的判定键（无羊圈 StoryZone、无喂羊信号），见 Progress_R1.md |
| 提前来找她（上午） | `did.found_d2_am` | 接触时 `L_d2_free_found_am` + affection +1；D2-02 开头 `L_d2_echo_found` | "I hoped you'd come early. The lambs did too~" |
| 提前来找她（下午） | `did.found_d2_pm` | 接触时 `L_d2_free_found_pm` + affection +1 | D2-05 一字不改，所以不在 D2-05 开头另加回响 |
