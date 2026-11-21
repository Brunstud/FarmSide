# Day 1 节拍表（Beat Sheet）

> 依据：[StoryMasterOutline.md](StoryMasterOutline.md) v0.3 第 2 节（D1-01 ~ D1-09）、[KuriCharacterBible.md](KuriCharacterBible.md) 第 2.2、7、14、26、27 章、[StoryPoints.md](StoryPoints.md)。
> 实现：`Assets/Shicheng/Story/Data/Scripts/day1.story`（入口任务 `intro_wake`，由 `NpcDirector.BeginDay1()` 启动）。
> 状态：P0 草稿，2026-11-21。台词全部英文、内联（`say L_d1_xxx "..." tone="..."`），每句后有中文注释。

## 0. 约定

- **串联**：每个节拍是一个 `once` 的 story 任务，用黑板键 `d1.*` 的 `when` 串起来（前一个任务结束时写入）。任务默认 `time=frozen`，开头 `clock jump` 到总脉络的时间点（空闲模式保持 Fixed）。
- **台词规范**：只邀请、不命令（*let's / we / could you / want to*）；说清楚物品位置；**不做指向动作**；**不示范**（她只做头顶标签的 `act`）；夸具体的事。
- **affection**：暂用脚本变量 `var affection 30` + `reward affection N`（状态系统迁移是 P1，迁移后映射到新状态）。全天合计 +51（不含手镜时 +48）。
- **等待写法**：玩家可能提前完成的事用 `wait_until seen.<信号>`（自动记录，见 StorySystem.md）；"必须完成"的步骤在带提醒的等待后再接一个不带超时的 `wait_until`。非必须的田间步骤提醒两次后继续，避免卡关。
- **领路**：`lead <点位> else=L_d1_lead_wait catchup=L_d1_lead_back [chat=L_d1_chat_]`，默认 near=3 / wait=6 / back=12。
- **B2 已接线（P0 收尾）**：`pose sit|lie|stand [at=<点位>]`（泡茶坐、看星星躺）、`receive tea_cup`（接茶，自动发 `gift:tea_cup`）、`release`、睡眠转场（SleepController 订阅 `vision:drowsy` / `sleep:request`，黑屏中 day + 1 并发 `player_awake`）、手表。见 StorySystem.md 第 17 节。
- **仍是占位**：`anim kneel|glance_watch|head_tilt`（没有 Animator 状态时什么也不做）、`emit bgm:<id>`（BGM_Player 订阅是 P4）。心声用 `think`（⑦ 已实现）。
- **走流程**：队友信号接好之前，用 **FarmSide → Debug → Story Signal Panel**（或 VR 里长按左手菜单键）手动发信号；信号清单见 [SignalCatalog.md](SignalCatalog.md)。

## 1. 节拍

### D1-01 醒来 `intro_wake`（08:30）

| 项 | 内容 |
|---|---|
| 触发 | `BeginDay1()` 直接启动；保险条件 `when !d1.wake` |
| 点位 | `bedroom_door` → `bed_side`（玩家在 `WakeSpawn`） |
| 她的行为 | `clock jump 8.5 0`（黑屏中瞬间跳）；`warp bedroom_door`（B1 补丁：她和门口都不在玩家视野里时瞬移，5 s 后还看得到就改成走过去）→ 看到玩家 → 走到床边、面向玩家；不等回答；看一眼手表 |
| 等待信号 | 无 |
| 提示 / 超时 | 无 |
| 台词 | `L_d1_wake_oh`、`L_d1_wake_morning`、`L_d1_wake_blank`、`L_d1_wake_name`、`L_d1_wake_intro` |
| affection | +2；写 `d1.wake` |
| 队友信号 | 无 |
| 待补充 | 手表已在玩家左手腕（B2）；她「看一眼手表」的动作仍是 `anim glance_watch` 占位 |

### D1-02 开灯（可选）、换工作服（必须） `d1_dress`

| 项 | 内容 |
|---|---|
| 触发 | `d1.wake and !d1.dressed` |
| 点位 | `bed_side` → 领路到 `living_room` |
| 她的行为 | 面向玩家说明开关和衣柜的位置；多选一等待；换好后 "Perfect! Follow me~"，`lead living_room` |
| 等待信号 | `wait_signal light_on:bedroom\|outfit:work`（命中写 `wait.matched`）→ 分支；然后 `wait_until seen.outfit.work`（必须） |
| 提示 / 超时 | 45 s × 2 次 `L_d1_dress_nudge`；衣柜 45 s × 2 次 `L_d1_dress_nudge_wardrobe`；之后无超时继续等 |
| 台词 | `L_d1_dress_light`、`L_d1_dress_clothes`、`L_d1_dress_better`（先开灯）/ `L_d1_dress_found`（先换衣）、`L_d1_dress_follow` |
| 附加反应 | `d1_light_thanks`（reaction，interrupt=story，once）：换好衣服后才开灯 → "Thanks!"（`L_d1_light_thanks`） |
| affection | 无；写 `d1.dressed`、`d1.light_first` |
| 队友信号 | Yunfan：`light_on:bedroom`、`outfit:work` |

### D1-03 室内清扫 `d1_chores`（09:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.dressed and !d1.chores_done` |
| 点位 | `living_room` |
| 她的行为 | 口头说明，自己 `act sweep 8`（头顶 "Tidying up…"），然后等玩家；不示范 |
| 等待信号 | `seen.task_done.indoor_sweep` → `seen.task_done.indoor_windows` → `seen.task_done.indoor_plants`（每项都必须） |
| 提示 / 超时 | 每项 45 s × 2 次提醒（`L_d1_sweep_nudge`、`L_d1_windows_nudge`、`L_d1_plants_nudge`），之后继续等 |
| 台词 | `L_d1_sweep_intro`、`L_d1_sweep_good`、`L_d1_windows_intro`、`L_d1_windows_good`、`L_d1_plants_intro`、`L_d1_plants_talk`、`L_d1_plants_leave`（小伏笔）、`L_d1_chores_done`（说完马上笑） |
| 手镜事件 | `d1_hand_mirror`（reaction，interrupt=story，once）：`d1.chores_started and seen.item_found.hand_mirror` → `approach player 1.5 run` → `L_d1_mirror_found`、`L_d1_mirror_place` → 等 `seen.item_placed.hand_mirror.fireplace` 40 s，超时说 `L_d1_mirror_later` → affection +3。清扫任务被优雅暂停，期间到达的信号恢复后照常处理；如果镜子在清扫开始前就被找到，清扫一开始就触发 |
| affection | 完成 +4；手镜 +3；写 `d1.chores_started`、`d1.chores_done`、`d1.mirror_done` |
| 队友信号 | Yunfan：`task_done:indoor_sweep`、`task_done:indoor_windows`、`task_done:indoor_plants`、`item_found:hand_mirror`、`item_placed:hand_mirror@fireplace` |
| 遗留 | 边扫边等需要非阻塞的 `act`（P1）；现在是先扫 8 s 再等 |

### D1-04 领路去田里 `d1_walk`（12:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.chores_done and !d1.walk_done` |
| 点位 | `farmhouse_door` → `sheep_pen`（故意走错）→ `farm_field` |
| 她的行为 | 三段 `lead`；到羊圈 `goto sheep_pen`（转向蓝轴 = 面向羊圈）说小羊，再转向玩家笑着认错；路上随机闲聊 |
| 等待信号 | 无（lead 内部按距离） |
| 提示 / 超时 | 落后 > 6 m：停下面向玩家，3 s 后 `L_d1_lead_wait`；> 12 m 或往反方向走 3 s：跑回玩家 2.5 m 处说 `L_d1_lead_back` |
| 台词 | `L_d1_walk_go`、`L_d1_sheep`、`L_d1_sheep_oops`；闲聊组 `L_d1_chat_weather`、`L_d1_chat_step`、`L_d1_chat_lambs` |
| affection | 无；写 `d1.walk_done` |
| 队友信号 | 无（门感应自动开门属于门系统） |

### D1-05 田间教学 `d1_field`（13:00）

| 项 | 内容 |
|---|---|
| 触发 | `d1.walk_done and !d1.field_done` |
| 点位 | `farm_field`（种子台旁） |
| 她的行为 | 口头说明四步，不示范；面向玩家 |
| 等待信号 | `wait_signal tilled:plot_*` → `wait_signal fertilized:plot_*` → `wait_until seen.sowed.carrot and seen.sowed.tomato`（**必须两样都种**）→ `wait_signal watered:plot_*` |
| 提示 / 超时 | 翻地 / 施肥 / 浇水：45 s × 2 次提醒后继续（不卡关）；播种：60 s × 2 次 `L_d1_sow_nudge` 后继续等 |
| 台词 | `L_d1_till`、`L_d1_till_good`、`L_d1_fert`、`L_d1_sow`（喜好伏笔 1）、`L_d1_water`（第四面墙暗示）、`L_d1_field_done`；提醒 `L_d1_till_nudge`、`L_d1_fert_nudge`、`L_d1_sow_nudge`、`L_d1_water_nudge` |
| affection | +5；写 `d1.field_done` |
| 队友信号 | Zijian：`tilled:plot_<n>`、`fertilized:plot_<n>`、`sowed:plot_<n>:<crop>`（crop = `carrot` / `tomato`）、`watered:plot_<n>` |
| 遗留 | "对没耕过的地施肥 → Till it first~"：需要队友提供"施肥失败"信号（总脉络没有定义），台词 `L_d1_fert_untilled` 已定义未使用 |

### D1-06 泡茶 `d1_tea`（17:30）

| 项 | 内容 |
|---|---|
| 触发 | `d1.field_done and !d1.tea_done` |
| 点位 | 领路到 `kitchen_stove`，她坐在 `dining_table`（`pose sit at=dining_table`：按蓝轴对齐后坐下） |
| 她的行为 | 坐下、歪头请求（圣经 7.1 习惯一）；一步一步教，每完成一步才说下一步；伸手接茶（`receive tea_cup … must`：玩家把茶杯递到她手边时自动松手、杯子挂到她手上）→ 停顿 → 表情；把杯子放下（`release`）、起身（`pose stand`） |
| 等待信号（全部必须） | `seen.item_pickup.kettle` → `seen.kettle_filled` →（放回灶台无信号，与开火合并为一句）→ `seen.stove_on` → `seen.kettle_boiled` → `seen.tea_poured` → 接物 `gift:tea_cup`（由 receive 自动发出） |
| 提示 / 超时 | 每步 40 s × 2 次提醒（`L_d1_tea_nudge_*`），之后继续等；烧水无提醒 |
| 台词 | `L_d1_tea_home`、`L_d1_tea_ask`、`L_d1_tea_kettle`、`L_d1_tea_fill`、`L_d1_tea_stove`、`L_d1_tea_boil`、`L_d1_tea_pour`、`L_d1_tea_bring`、`L_d1_tea_taste`、`L_d1_tea_honey`（喜好伏笔 2）、`L_d1_tea_somewhere` |
| affection | **+12**；写 `d1.tea_done` |
| 队友信号 | Yunfan：`item_pickup:kettle`、`kettle_filled`、`stove_on`、`kettle_boiled`、`tea_poured`（`gift:tea_cup` 不用队友发；茶杯要是 XRGrabInteractable，名字含 cup / mug / teacup） |
| 待补充 | 歪头 `anim head_tilt`、伸手动作（现在只有朝向 + 表情）、喝茶动作。桌上本来就摆两只杯子（道具） |

### D1-07 扫墓 `d1_graves`（19:30）【墓地待补充】

| 项 | 内容 |
|---|---|
| 触发 | `d1.tea_done and !d1.graves_done` |
| 点位 | 领路到 `cemetery`；她面向 `grave_memory`（通过 `cemetery` 的蓝轴，`face` 只支持 NPCPoint） |
| 她的行为 | 跪下（占位，先站着）整理花（`act tend_graves 6`），长时间沉默（3–6 s 的 `wait`），最后转向玩家 |
| 等待信号 | 无 |
| 台词 | `L_d1_graves_family`、`L_d1_graves_alone`（圣经 11.2）、`L_d1_graves_today`、`L_d1_graves_glad` |
| 已定义未播放 | `L_d1_graves_friends`（看向 #1–#3）、`L_d1_graves_sora`（Sora 的墓）——**需要墓碑与"玩家注视某块墓"的信号**，总脉络没有定义，待墓地做好后接 |
| affection | +10；写 `d1.graves_done` |
| 队友信号 | 无（墓地待 Zijian） |
| 待补充 | 跪姿 `anim kneel`（P4） |

### D1-08 看星星 `d1_stars`（21:00）⭐

| 项 | 内容 |
|---|---|
| 触发 | `d1.graves_done and !d1.stars_done` |
| 点位 | 领路 `house_back` → `stargazing_kuri`；玩家站位 `stargazing_player` |
| 她的行为 | 躺下（占位）"Lie down with me?"；等玩家到身边；问答式、有停顿；哼童谣；"Let's go home." |
| 等待信号 | `wait_player 2.5`（30 s × 2 次 `L_d1_stars_come`）；然后 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2`（B1 补丁：PlayerGazeProbe 在相机俯仰角 ≥ 45° 持续 3 s 时发出；超时提醒两次后照常继续） |
| BGM | `emit bgm:stargazing` |
| 台词 | `L_d1_stars_follow`、`L_d1_stars_lie`、`L_d1_stars_look`（抬头提醒）、`L_d1_stars_names`、`L_d1_stars_before`、`L_d1_stars_hum`、`L_d1_stars_glad`、`L_d1_stars_home` |
| 心声 | "…I'm getting sleepy."（`think L_d1_think_sleepy`，淡蓝心声字幕，不配音） |
| affection | +15；写 `d1.stars_done` |
| 待补充 | 躺姿已改为 `pose lie at=stargazing_kuri`（B2）；BGM_Player 订阅 `bgm:*`、哼唱音频 |

### D1-09 晚安 `d1_goodnight` + 睡前约束 `d1_bedtime`

| 项 | 内容 |
|---|---|
| 触发 | `d1.stars_done and !d1.goodnight`；随后 `d1.goodnight and !d1.done` |
| 点位 | 领路到 `bed_side`，然后她回 `study_room` |
| 她的行为 | "Sleep well, Sunshine. See you in the morning~"，离开 |
| 等待信号 | 还没睡（`day < 2`）时 `call bedtime_drowsy`（reactions.story）：`player_in_bed`（60 s）→ 没上床：心声 + `emit vision:drowsy` → 再等 60 s → `emit sleep:request`；然后等睡眠转场的 `player_awake`（90 s）。SleepController 在黑屏中 day + 1；没有转场时兜底 `set day 2` |
| 台词 | `L_d1_goodnight`；心声 "We did so much today… I'm so tired."（`think L_r_think_tired`，在 bedtime_drowsy 里） |
| affection | 无；写 `d1.goodnight`、`d1.done` |
| 队友 / B2 | `player_in_bed`（床，Yunfan）；SleepController（B2）订阅 `vision:drowsy` 与 `sleep:request`，22:00 后上床直接睡；睡眠转场后 → D2-01（Day 2 尚未编写） |

## 2. 需要队友的信号（与总脉络一致）

| 信号 | 谁 | 节拍 |
|---|---|---|
| `light_on:bedroom` | Yunfan | D1-02 |
| `outfit:work` | Yunfan | D1-02 |
| `task_done:indoor_sweep` / `indoor_windows` / `indoor_plants` | Yunfan | D1-03 |
| `item_found:hand_mirror` | Yunfan | D1-03 |
| `item_placed:hand_mirror@fireplace` | Yunfan | D1-03 |
| `tilled:plot_<n>` / `fertilized:plot_<n>` / `watered:plot_<n>` | Zijian | D1-05 |
| `sowed:plot_<n>:<crop>` | Zijian | D1-05（格式见决策记录） |
| `item_pickup:kettle`、`kettle_filled`、`stove_on`、`kettle_boiled`、`tea_poured` | Yunfan | D1-06（`gift:tea_cup` 由接物自动发出） |
| `player_in_bed` / `player_out_of_bed` | Yunfan（床） | D1-09（⑧） |

剧情发出、需要订阅方的信号：`bgm:stargazing`（P4）；`vision:drowsy`、`sleep:request` 已由 SleepController 订阅。完整、自动生成的清单见 [SignalCatalog.md](SignalCatalog.md)。

## 3. affection 汇总

| 节拍 | 数值 |
|---|---|
| D1-01 醒来 | +2 |
| D1-03 手镜 / 清扫完成 | +3 / +4 |
| D1-05 田间 | +5 |
| D1-06 泡茶 | +12 |
| D1-07 扫墓 | +10 |
| D1-08 看星星 | +15 |
| 合计 | 30 → 81（没找到手镜时 78） |
