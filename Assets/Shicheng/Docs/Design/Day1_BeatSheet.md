# Day 1 节拍表（Beat Sheet）

> 依据：[StoryMasterOutline.md](../StoryMasterOutline.md) v0.3 第 2 节（D1-01 ~ D1-09）、[KuriCharacterBible.md](KuriCharacterBible.md) 第 2.2、7、14、26、27 章、[StoryPoints.md](../StoryPoints.md)。
> 实现：`Assets/Shicheng/Story/Data/Scripts/day1.story`（入口任务 `intro_wake`，由 `NpcDirector.BeginDay1()` 启动）。
> 状态：P0 草稿，2026-11-21；**R1 节奏改版**（2026-11-21，第一轮试玩后，设计见 [Pacing_Plan.md](Pacing_Plan.md)）：开灯 / 浇植物可选、新路线、播种一种即可、下午自由时间、观星时间流动、可选任务回响。**R2-P1**（2026-11-21，第二轮试玩后，见 [Playtest_R2.md](../_Archive/Playtest_R2.md)、Progress_R2P1.md）：D1-03 末尾的任务列表、观星以对话说完为准（流速 R2-P1 曾为 2 分钟/秒，**D3-A 起统一 3 分钟/秒**，见 §0）、回农舍经 `stargaze_return`、晚安不再跳时间、睡前计时不被打断。台词全部英文、内联（`say L_d1_xxx "..." tone="..."`），每句后有中文注释。

## 0. 约定

- **串联**：每个节拍是一个 `once` 的 story 任务，用黑板键 `d1.*` 的 `when` 串起来（前一个任务结束时写入）。任务默认 `time=frozen`，开头 `clock jump` 到总脉络的时间点（空闲模式保持 Fixed）。
- **时间（R1 / R2-P1）**：剧情节拍 Fixed（时钟停在名义时刻）；**下午自由时间 14:30 → 17:30** 时钟 Flow；**D3-A 起全游戏只有一个流速 `freeClockMinPerSec` = 3 游戏分钟 / 真实秒**（Decisions D-02；下午自由时间约 1 现实分钟）；**观星**从 21:00 起同样 3 分钟/秒 Flow（不再是例外；旧 R1 的 1 分钟/秒、R2-P1 的 2 分钟/秒均已退役），以对话说完为准，**硬上限 03:00**（21:00 → 次日 03:00 = 360 游戏分 ≈ 120 真实秒，容得下 First Step 107.77 s；V0.3 决策 1）。自由时间提前结束时时钟不追赶，下一个节拍用 `clock jump <名义时刻> 3`（3 秒平滑过渡）跳过去；已经在那个时刻（到点出口）就跳过。
- **自由时间块（R1）**：`free_time <id> from= to= at= act= on_contact= on_timeout=`（StorySystem.md 第 19 节）。接触（她到了自己的位置后，玩家走开过再回来、2.5 m 内被她看见 1 s，或点击她 `npc:click`）→ `on_contact`；到点 → 她走去找玩家（`seek`）→ `on_timeout`。两个出口都接同一个下一节拍。
- **可选任务回响（R1）**：可选的事做了，后面她会提一句（`if seen.* / did.*`，每项一句）；没做就跳过，不扣分、不催。见各节拍的「可选任务回响」行和第 4 节。
- **台词规范**：只邀请、不命令（*let's / we / could you / want to*）；说清楚物品位置；**不做指向动作**；**不示范**（她只做头顶标签的 `act`）；夸具体的事。
- **affection**：暂用脚本变量 `var affection 30` + `reward affection N`（状态系统迁移是 P1，迁移后映射到新状态）。全天合计 +51（不含手镜时 +48）。
- **等待写法**：玩家可能提前完成的事用 `wait_until seen.<信号>`（自动记录，见 StorySystem.md）；"必须完成"的步骤在带提醒的等待后再接一个不带超时的 `wait_until`。非必须的田间步骤提醒两次后继续，避免卡关。
- **领路**：`lead <点位> else=L_d1_lead_wait catchup=L_d1_lead_back [chat=L_d1_chat_]`，默认 near=3 / wait=6 / back=12。**行为点**（停下、面向玩家、等玩家走近）是默认；**途经点**写 `lead <点位> via`（经过不停，R1 #006）。
- **B2 已接线（P0 收尾）**：`pose sit|lie|stand [at=<点位>]`（泡茶坐、看星星躺）、`receive tea_cup`（接茶，自动发 `gift:tea_cup`）、`release`、睡眠转场（SleepController 订阅 `vision:drowsy` / `sleep:request`，黑屏中 day + 1 并发 `player_awake`）、腕部 UI（R2-P1：手表已并入身份手环 `WristTag`，表盘在名字上方，见 StorySystem.md 第 20 节）。见 StorySystem.md 第 17 节。
- **仍是占位**：`anim kneel|glance_watch|head_tilt`（没有 Animator 状态时什么也不做）、`emit bgm:<id>`（现在由 `StoryBgmController` 的 cue 按 `startSignal` 订阅，clip 为空的 cue 不播；12 个 cue 槽位已接线（V03-B），曲目由作者在 Inspector 拖入）。**手持 / 惯用手**：庄园栗子的默认手是**左手**（`NpcHands.Dominant`，V0.2 B04）；下文 `receive tea_cup` 等不写 `hand=` 时都用左手。心声用 `think`（⑦ 已实现）。
- **走流程**：队友信号接好之前，用 **FarmSide → Debug → Story Signal Panel**（或 VR 里长按左手菜单键）手动发信号；信号清单见 [SignalCatalog.md](../SignalCatalog.md)。

## 1. 节拍

### D1-01 醒来 `intro_wake`（08:30）

| 项 | 内容 |
|---|---|
| 触发 | `BeginDay1()` 直接启动；保险条件 `when !d1.wake` |
| 点位 | `bedroom_door` → `bed_side`（玩家在 `WakeSpawn`） |
| 她的行为 | `clock jump 8.5 0`（黑屏中瞬间跳）；`warp bedroom_door`（B1 补丁：她和门口都不在玩家视野里时瞬移，5 s 后还看得到就改成走过去）→ 看到玩家 → 走到床边、面向玩家；不等回答；看一眼手表 |
| 等待信号 | 无 |
| 提示 / 超时 | 无 |
| 台词 | `L_d1_wake_oh` + `L_d1_wake_morning`（S5 B01："Oh! You're awake!" / "Good morning!"）、`L_d1_wake_intro`（B02："I'm Kuri. This is my farm."）。S5：墓地之前不叫 Sunshine，起名与 "You're safe here" 已删 |
| affection | +2；写 `d1.wake` |
| 队友信号 | 无 |
| 待补充 | 手环（R2-P1：表盘 + 名字，左手腕）；她「看一眼手表」的动作仍是 `anim glance_watch` 占位 |

### D1-02 开灯（可选）、换工作服（必须） `d1_dress`

| 项 | 内容 |
|---|---|
| 触发 | `d1.wake and !d1.dressed` |
| 点位 | `bed_side` → 领路到 `living_room` |
| 她的行为 | 面向玩家：**只建议开灯，不说灯在哪**（R1）；明确说工作服在衣柜里；多选一等待；换好后 "Perfect! Follow me~"，`lead living_room` |
| 等待信号 | `wait_signal light_on:bedroom\|task_done:get_dressed`（命中写 `wait.matched`）→ 分支；然后 `wait_until seen.task_done.get_dressed`（必须）。**开灯可选**：床头灯、门边灯两盏都发 `light_on:bedroom`（信号不变） |
| 提示 / 超时 | 45 s × 2 次 `L_d1_dress_nudge`（R1：只提衣柜）；衣柜 45 s × 2 次 `L_d1_dress_nudge_wardrobe`；之后无超时继续等 |
| 台词 | `L_d1_dress_light`（S5 B03："It's a little dim in here. Feel free to turn on a light."）、`L_d1_dress_clothes`、`L_d1_dress_better`（先开灯）/ `L_d1_dress_found`（先换衣）、`L_d1_dress_follow` |
| 附加反应 | `d1_light_thanks`（reaction，interrupt=story，once）：换好衣服后才开灯 → "Thanks!"（`L_d1_light_thanks`） |
| affection | 无；写 `d1.dressed`、`d1.light_first` |
| 队友信号 | Yunfan：`light_on:bedroom`、`task_done:get_dressed` |

### D1-03 室内清扫 `d1_chores`（09:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.dressed and !d1.chores_done` |
| 点位 | `living_room` |
| 她的行为 | 口头说明，自己 `act sweep 8`（头顶 "Tidying up…"），然后等玩家；不示范。擦窗时说"先喷清洁喷雾，再用海绵擦"。擦完窗顺口提一句植物（**可选**） |
| 等待信号 | **扫地、擦窗必须**：`seen.task_done.sweep_dust` → `seen.task_done.clean_window`（各一个汇总信号，场景汇总三处目标 / 三扇窗，剧情不逐项检查）。**浇植物可选**：`wait_until seen.task_done.water_houseplant timeout=20`（不提醒）；浇了夸一句，没浇直接收尾 |
| 提示 / 超时 | 扫地、擦窗各 45 s × 2 次提醒（`L_d1_sweep_nudge`、`L_d1_windows_nudge`），之后继续等；植物等 20 s，不提醒 |
| 台词 | `L_d1_sweep_intro`、`L_d1_sweep_good`、`L_d1_windows_intro`（R1：喷雾 + 海绵）、`L_d1_windows_good`、`L_d1_plants_hint`（R1 新：顺口一句）、`L_d1_plants_good`（R1 新：浇了才说）、`L_d1_plants_talk`、`L_d1_plants_leave`（小伏笔，浇没浇都说）、`L_d1_chores_done`（说完马上笑）；`L_d1_plants_intro`、`L_d1_plants_nudge` 已删除（植物改为可选） |
| 任务列表（R2-P1） | `L_d1_chores_done` 之后、D1-04 领路之前：`goto task_board_kuri optional`（点位摆好了就走过去停一下；还在原点 / 没确认就原地说）→ `L_d1_list_board` "I keep a little list on the board by the door. Just a few things that help around the farm."（S5 B04） → `L_d1_list_help` "If you find time to help with one or two, I'd really appreciate it."（S5 B05）；写 `d1.tasklist_mentioned`。**只加剧情，不生成板子、不做任务系统**。这份清单是 Day 1–2 自由时间可选任务的入口，和 **Day 3 任务板是同一个 prefab**；**任务内容和奖励等 Day 3 设计后补** |
| 可选任务回响 | 开灯：本节拍开头 `if seen.light_on.bedroom` → `L_d1_echo_light` |
| 手镜事件 | `d1_hand_mirror`（reaction，interrupt=story，once）：`d1.chores_started and (found or placed)` → `approach player 1.5 run` → `L_d1_mirror_found`（B06）、还没放就 `L_d1_mirror_place`（不再等待）→ affection +3。**S5：放好后由 `d1_mirror_thanks` 单独感谢**（`L_d1_mirror_there`，B07；once；当天泡茶前，或 Day 2 早上到收获前；更晚放 = D2-05 开头补说）；清扫没做完且卡片没解时再接心声 `P_d1_mirror_card`（B08）。清扫任务被优雅暂停，期间到达的信号恢复后照常处理；如果镜子在清扫开始前就被找到，清扫一开始就触发 |
| affection | 完成 +4；手镜 +3；写 `d1.chores_started`、`d1.chores_done`、`d1.mirror_done`、`d1.tasklist_mentioned`（R2-P1） |
| 队友信号 | Yunfan：`task_done:sweep_dust`、`task_done:clean_window`、`task_done:water_houseplant`（可选）、`item_found:hand_mirror`、`item_placed:hand_mirror@fireplace` |
| 遗留 | 边扫边等需要非阻塞的 `act`（P1）；现在是先扫 8 s 再等（R1 未做通用 nowait，见 Progress_R1.md 决策记录） |

### D1-04 领路去田里 `d1_walk`（12:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.chores_done and !d1.walk_done` |
| 点位 | 屋内 → `sheep_fence`（**行为点**，故意走错，停下看小羊）→ `farm_junction`（**途经点**，经过不停）→ `farm_field`。**R1 删除 `farmhouse_door`**（#006；D2-06 / D2-08 仍用它） |
| 她的行为 | 三段 `lead`；到栅栏 `goto sheep_fence`（转向蓝轴 = 面向小羊）说小羊、"The sheep are so cute!"，再转向玩家笑着认错；`lead farm_junction via` 经过岔路口不停；路上随机闲聊 |
| 等待信号 | 无（lead 内部按距离） |
| 提示 / 超时 | 落后 > 6 m：停下面向玩家，3 s 后 `L_d1_lead_wait`；> 12 m 或往反方向走 3 s：跑回玩家 2.5 m 处说 `L_d1_lead_back` |
| 台词 | `L_d1_walk_go`、`L_d1_sheep`（S5 B11：Clover / Mallow，`look obj:Sheep_Clover` / `obj:Sheep_Mallow`，物体不在就只说台词）、`L_d1_sheep_cute`（R1 新）、`L_d1_sheep_oops`；闲聊组（S5 删 `L_d1_chat_weather`）`L_d1_chat_step`、`L_d1_chat_lambs` |
| affection | 无；写 `d1.walk_done` |
| 队友信号 | 无（门感应自动开门属于门系统） |

### D1-05 田间教学 `d1_field`（13:00）

| 项 | 内容 |
|---|---|
| 触发 | `d1.walk_done and !d1.field_done` |
| 点位 | `farm_field`（种子台旁） |
| 她的行为 | 口头说明四步，不示范；面向玩家 |
| 等待信号 | `wait_signal tilled:plot_*` → `wait_signal fertilized:plot_*` → `wait_until seen.sowed.carrot or seen.sowed.tomato`（**R1：种一种即可**）→ `wait_signal watered:plot_*`；结束时两样都种了记 `did.sow_both`（D2-03 回响） |
| 提示 / 超时 | 翻地 / 施肥 / 浇水：45 s × 2 次提醒后继续（不卡关）；播种：60 s × 2 次 `L_d1_sow_nudge` 后继续等 |
| 台词 | `L_d1_field_sun`（S5 B09，普通名词 sunshine）、`L_d1_till`、`L_d1_till_good`、`L_d1_fert`、`L_d1_fert_sun`（B10，施完肥才说）、`L_d1_sow`（喜好伏笔 1）、`L_d1_water`（第四面墙暗示）、`L_d1_field_done`；提醒 `L_d1_till_nudge`、`L_d1_fert_nudge`、`L_d1_sow_nudge`、`L_d1_water_nudge` |
| affection | +5；写 `d1.field_done`、`did.sow_both` |
| 队友信号 | Zijian：`tilled:plot_<n>`、`fertilized:plot_<n>`、`sowed:plot_<n>:<crop>`（crop = `carrot` / `tomato`）、`watered:plot_<n>` |
| 遗留 | "对没耕过的地施肥 → Till it first~"：需要队友提供"施肥失败"信号（总脉络没有定义），台词 `L_d1_fert_untilled` 已定义未使用 |

### 下午自由时间 `d1_afternoon`（R1：14:30 → 17:30，Flow，D3-A 起 3 分钟/秒 = 现实约 1 分钟）

| 项 | 内容 |
|---|---|
| 触发 | `d1.field_done and !d1.afternoon_done` |
| 点位 | `sheep_fence`（她照顾小羊） |
| 她的行为 | 面向玩家说主要农活做完了、随便逛逛、无聊就来找她（`L_d1_free_intro`）、她去照顾 Clover、明天正式介绍（`L_d1_free_clover`，B13）；R2-P1 接一句 `L_d1_free_list` "The list on the board has a few small things, if you get bored."；`free_time d1_afternoon from=14.5 to=17.5 at=sheep_fence act=tend_sheep`：时钟从 13:00 平滑跳到 14:30 并开始流动，她走到栅栏旁，头顶 "Looking after the sheep…"。不催促 |
| 出口 | **接触**（她到栅栏后，玩家走开过再回来、2.5 m 内被她看见 1 s，或点击她）→ `d1_afternoon_found`：`L_d1_free_found`、affection +1、`did.found_d1`；**到点 17:30** → 她走去找玩家（`seek`；R2-P1：停在对话距离，走不到时远远喊一句 `L_seek_call` 再原地等，不传送）→ `d1_afternoon_invite`：`L_d1_free_invite`（邀请回屋泡茶）。两个出口都接 D1-06 |
| 期间 | Story 层持有她，Routine 不接管；反应（手镜、书房心声）照常；信号照常记录（`seen.*`）。栅栏旁和农田里能做的互动由队友的场景提供 |
| affection | 提前来找她 +1（仅本块）；写 `d1.afternoon_done` |

### D1-06 泡茶 `d1_tea`（17:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.afternoon_done and !d1.tea_done`（R1：自由时间之后；开头 `clock jump 17.5 3`，到点出口时已是 17:30 就跳过） |
| 点位 | 领路到 `kitchen_stove`，她坐在 `dining_table`（`pose sit at=dining_table`：N2 起走 `Seat_Lunch_Kuri`——拉椅子、坐下、推回；座位没摆时仍按蓝轴对齐后坐下） |
| 她的行为 | 坐下、歪头请求（圣经 7.1 习惯一）；一步一步教，每完成一步才说下一步；伸手接茶（`receive tea_cup … must`：玩家把茶杯递到她手边时自动松手、杯子挂到她手上）→ 停顿 → 表情；把杯子放下（`release`）、起身（`pose stand`） |
| 等待信号（全部必须） | `seen.item_pickup.kettle` → `seen.kettle_filled` →（放回灶台无信号，与开火合并为一句）→ `seen.stove_on` → `seen.kettle_boiled` → `seen.task_done.make_tea` → 接物 `gift:tea_cup`（由 receive 自动发出） |
| 提示 / 超时 | 每步 40 s × 2 次提醒（`L_d1_tea_nudge_*`），之后继续等；烧水无提醒 |
| 台词 | `L_d1_tea_home`、`L_d1_tea_ask`、`L_d1_tea_kettle`、`L_d1_tea_fill`、`L_d1_tea_stove`、`L_d1_tea_boil`、`L_d1_tea_pour`、`L_d1_tea_bring`、`L_d1_tea_taste`、`L_d1_tea_honey`（喜好伏笔 2）、`L_d1_tea_somewhere` |
| affection | **+12**；写 `d1.tea_done` |
| 队友信号 | Yunfan：`item_pickup:kettle`、`kettle_filled`、`stove_on`、`kettle_boiled`、`task_done:make_tea`（`gift:tea_cup` 不用队友发；茶杯要是 XRGrabInteractable，名字含 cup / mug / teacup） |
| 可选任务回响 | 开头 `if did.found_d1` → `L_d1_echo_found`（提前来找她）；进屋后 `if seen.task_done.water_houseplant` → `L_d1_echo_plants` |
| 待补充 | 歪头 `anim head_tilt`、伸手动作（现在只有朝向 + 表情）、喝茶动作。桌上本来就摆两只杯子（道具） |

### D1-07 扫墓 `d1_graves`（19:30）【墓地待补充】

| 项 | 内容 |
|---|---|
| 触发 | `d1.tea_done and !d1.graves_done` |
| 换观星服（O2，C01） | `clock jump 19.5` 之后、`lead cemetery` 之前：`L_d1_change`（"Just a moment. I'd like to get changed before we go."，待审）→ `goto study_room` → `outfit stargazing`（窗口 A：书房门关好、玩家看不到；最长等 20 s，超时只记日志、保持原服装、故事继续）→ `approach player` → `lead cemetery`。她不在场期间没有催促台词、时钟保持 Fixed、睡前计时未开始；`goto` 失败（点没摆 / 走不通）就跳过 `outfit`。`lead cemetery` 开始之后不再换 |
| 点位 | 领路到 `cemetery`；她面向 `grave_memory`（通过 `cemetery` 的蓝轴，`face` 只支持 NPCPoint） |
| 她的行为 | 跪下（占位，先站着）整理花（`act tend_graves 6`），长时间沉默（3–6 s 的 `wait`），最后转向玩家 |
| 等待信号 | 无 |
| 台词 | S5（G01–G05）：`L_d1_graves_family`、（O2）`look obj:grave_sora_focus` →（O2，可选）`L_d1_graves_flowers`（"She loved these little blue flowers. I still bring her fresh ones."，待审，无语音；开关 `var use_grave_flowers_line`，默认 true）→（O2）`L_d1_graves_sora`、`L_d1_graves_alone`（圣经 11.2）、`L_d1_graves_tonight`、`L_d1_graves_today`（"I'm glad you're here… Sunshine."，**全庄园第一次叫 Sunshine**，位置不变），心声只留 `P_d1_graves_name`。`grave_sora_focus` 没摆放 / 没 Confirm 时她不转头、直接说 |
| 已定义未播放 | `L_d1_graves_friends`（看向 #1–#3）——需要"玩家注视某块墓"的信号，总脉络没有定义，待墓地做好后接 |
| affection | +10；写 `d1.graves_done` |
| 队友信号 | 无（墓地待 Zijian） |
| 待补充 | 跪姿 `anim kneel`（P4） |

### D1-08 看星星 `d1_stars`（21:00）⭐

| 项 | 内容 |
|---|---|
| 触发 | `d1.graves_done and !d1.stars_done` |
| 点位 | 领路 `house_rear_right` → `house_rear_left`（途经）→ `stargazing_kuri`，躺在 `Seat_Stargaze`（N2；没摆时用点位）；玩家站位 `stargazing_player` |
| 她的行为 | 躺下 "Lie down with me?"；等玩家到身边；起名逗趣 → 星光来自过去 → 今晚抵达这里 → 音乐高潮留白 → "…Sunshine." → "Let's go home."（S5：不哼童谣、没有玩家回应心声） |
| 等待信号 | `wait_player 2.5 … must`（30 s × 2 次 `L_d1_stars_come`，之后安静等：玩家不到位不开音乐，S5）；然后 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2`（B1 补丁：PlayerGazeProbe 在相机俯仰角 ≥ 45° 持续 3 s 时发出；超时提醒两次后照常继续） |
| 时间（D3-A 取代 R2-P1 / R1 #007） | `clock jump 21` 不变；玩家抬头、对话开始时 `clock flow until=3`（**不写速度** = 全游戏统一流速 **3 游戏分钟 / 秒**），星空由 Main 的 `StarField` 按时钟旋转（15°/小时）。**以她把话说完为准**（最后是心声 "…I'm getting sleepy."），说完 `clock fixed`；**硬上限 03:00**（21:00 → 03:00 约 120 真实秒；越过 24:00 不改 `day`），到了就停住，对话照常说完。S5：107 s ≈ 321 游戏分 → 约 02:24 结束，`until=3` 就是上限 |
| BGM / 时间轴（S5） | `emit bgm:stargazing` + `stargaze:start` = 0:00。每句前 `wait_until song.time >= 秒`（只读键，`StargazeSongClock` 读观星 cue 的播放位置；没有 clip 时按帧时间走）：S02 7 · S03 18 · S04 28 · S05 40 · S06 52 · S07 63 · S08 70（1:19 前说完）· **1:19–1:33 无台词** · S09 93.3 · S10 96.4 · S11 心声 101 · S12 104 · `clock fixed` + `stargaze:end` 107。**Q1**：`stargaze:end` 之后 First Step 继续播到自然结束（clip 107.77 s，所以 `stargaze:end` 后只剩不到 1 s 的尾奏），再用 2 s 淡入夜晚曲；没放完就睡 / 换日 = 1.5 s 淡出丢弃 |
| 台词 | `L_d1_stars_follow`、`L_d1_stars_lie`、`L_d1_stars_look`（抬头提醒）、`L_d1_stars_names`、`_terrible`、`_light`、`_years`、`_past`、`_distance`、`_here`、`_wonderful`、`L_d1_stars_glad`、`L_d1_stars_home` |
| 心声 | "…I'm getting sleepy."（`think L_d1_think_sleepy`，淡蓝心声字幕，不配音） |
| affection | +15；写 `d1.stars_done` |
| 玩家躺下视角 | 躺姿已改为 `pose lie at=stargazing_kuri`（B2）；S6 已做：`wait_player` 之后 `emit anchor:enter:stargaze` + `wait_signal anchor:ready:stargaze`（先淡黑、头落到 `PlayerAnchor_Stargaze`、锁移动 / 传送，`stargaze:end` 放人）再开音乐；星星此时更亮更大（`StargazeTwinkle.stargazeStarBoost` 1.8）。点位没摆时跳过。**Q3**：她走到 `Seat_Stargaze` → LieDown → Laying Idle，躺着说完全部台词（只动头 / 眼看天）；"…I'm getting sleepy." 和 "Let's go home." 之后 `stargaze:end`、`pose stand`（LieUp，20 s 兜底瞬间站起），站好后 D1-09 才领路。玩家在锚点上时她的字幕出现在仰头方向（50°，世界固定，样式同她平时），心声保持淡蓝样式并错开；离开锚点自动回到她身边 |

### D1-09 晚安 `d1_goodnight` + 睡前约束 `d1_bedtime`

> O2（C02）：睡眠黑屏里她换成厨房服由 O1 的阶段默认服装完成（`day 2` 行 → `kitchen`，`SleepController` 在 `sleep:start` 预加载、最多多黑 3 s），脚本里没有 `outfit` 命令。

| 项 | 内容 |
|---|---|
| 触发 | `d1.stars_done and !d1.goodnight`；随后 `d1.goodnight and !d1.done`（R2-P1：**删除 `clock jump 22`**——观星可能结束在 00:00 以后，跳 22 会落后两小时以上而绕一整天；现状：只有时间在 12:00–23:30 之间才 `clock jump 23.5`，过了午夜（0–3 点）不跳） |
| 点位 | R2-P1：`stargazing_kuri` → `lead stargaze_return via`（中转点，经过不停）→ `lead farmhouse_door via`（农舍入口）→ `lead bed_side`，然后她回 `study_room`。**`stargaze_return` 需要手动摆放** |
| 她的行为 | "Sleep well, Sunshine. See you in the morning~"，离开 |
| 等待信号 | 还没睡（`day < 2`）时 `call bedtime_drowsy`（reactions.story）：`emit bedtime:start` 开始睡前计时（R2-P1：Director 的 `BedtimeCurfew`，插入的反应不会让计时重来）→ 约 60 s 没上床：心声 + `emit vision:drowsy`（视野边缘慢慢变暗）→ 再约 60 s → `emit sleep:request`（闭眼转场）；期间上床 = 立即睡。两个时间在 `NpcStatsConfig` → Bedtime。然后等睡眠转场的 `player_awake`（90 s）。SleepController 在黑屏中 day + 1；没有转场时兜底 `set day 2` |
| 台词 | `L_d1_goodnight`；心声 "We did so much today… I'm so tired."（`think L_r_think_tired`，在 bedtime_drowsy 里） |
| affection | 无；写 `d1.goodnight`、`d1.done` |
| 队友 / B2 | `player_in_bed`（床，Yunfan）；SleepController（B2）订阅 `vision:drowsy` 与 `sleep:request`，22:00 后上床直接睡；睡眠转场后 → D2-01（见 [Day2_BeatSheet.md](Day2_BeatSheet.md)） |

## 2. 需要队友的信号（与总脉络一致）

| 信号 | 谁 | 节拍 |
|---|---|---|
| `light_on:bedroom` | Yunfan | D1-02（R1：床头灯和门边灯**都发这个**；开灯可选） |
| `task_done:get_dressed` | Yunfan | D1-02 |
| `task_done:sweep_dust` / `clean_window` / `water_houseplant`（植物可选） | Yunfan | D1-03（汇总信号：三处扫完 / 三扇窗擦完才发） |
| `item_found:hand_mirror` | Yunfan | D1-03 |
| `item_placed:hand_mirror@fireplace` | Yunfan | D1-03 |
| `tilled:plot_<n>` / `fertilized:plot_<n>` / `watered:plot_<n>` | Zijian | D1-05 |
| `sowed:plot_<n>:<crop>` | Zijian | D1-05（格式见决策记录） |
| `item_pickup:kettle`、`kettle_filled`、`stove_on`、`kettle_boiled`、`task_done:make_tea` | Yunfan | D1-06（`gift:tea_cup` 由接物自动发出） |
| `player_in_bed` / `player_out_of_bed` | Yunfan（床） | D1-09（⑧） |
| `npc:click`（新增） | Shicheng（V0.2 B04-5 已实现：`KuriClickTarget` 在栗子身上挂 `XRSimpleInteractable`；交互层待实机确认；调试面板也可发） | 下午自由时间：算「找到她」 |

剧情发出、需要订阅方的信号：`bgm:stargazing`（目前无人订阅；音乐实际由 `stargaze` cue 订 `stargaze:start`：Q1 起观星曲只播一遍到自然结束，`stargaze:end` 不再截断它；稻香从 `farm_work:start` 续播到 `stargaze:start`；见 [Music.md](../Systems/Music.md) §8；clip 由作者拖入）；`vision:drowsy`、`sleep:request` 已由 SleepController 订阅。完整、自动生成的清单见 [SignalCatalog.md](../SignalCatalog.md)。

## 3. affection 汇总

| 节拍 | 数值 |
|---|---|
| D1-01 醒来 | +2 |
| D1-03 手镜 / 清扫完成 | +3 / +4 |
| D1-05 田间 | +5 |
| 下午自由时间：提前来找她 | +1（可选） |
| D1-06 泡茶 | +12 |
| D1-07 扫墓 | +10 |
| D1-08 看星星 | +15 |
| 合计 | 30 → 81（没找到手镜时 78；提前来找她再 +1） |

## 4. 可选任务回响（R1，Pacing_Plan 第 5 节）

| 可选任务 | 判定 | 回响位置 | 台词 |
|---|---|---|---|
| 开灯 | `seen.light_on.bedroom` | D1-03 开头 | `L_d1_echo_light` "You got the lights on first thing — I love a bright start to the day." |
| 浇室内植物 | `seen.task_done.water_houseplant` | 当场 `L_d1_plants_good`；D1-06 进屋后 `L_d1_echo_plants` | "The plants by the window look so perky since you watered them." |
| 两种作物都种 | `did.sow_both`（D1-05 结束时写） | D2-03 | 见 Day2_BeatSheet.md 第 4 节 |
| 提前来找她（下午） | `did.found_d1` | 接触时 `L_d1_free_found` + affection +1；D1-06 开头 `L_d1_echo_found` | "I'm glad you came looking for me." |
