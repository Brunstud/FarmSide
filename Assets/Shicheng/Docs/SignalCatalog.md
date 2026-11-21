# 信号清单（Signal Catalog）

> 自动生成：**FarmSide → Tools → Story → Export Signal Catalog**（2026-11-21 12:51）。不要手改；改了 .story 以后重新导出。
> 扫描：day1.story、reactions.story。信号一律通过 `GameEvents.Raise("…")` 发出（区分大小写）。
> 「怎么等」：`wait_signal` 只认**开始等待之后**发出的信号；`条件读 seen/held` 表示剧情读黑板键 `seen.<信号>` / `held.<物品>`，信号早发晚发都算。
> 调试：Play 模式下 **FarmSide → Debug → Story Signal Panel** 可以一键发出这里的每一个信号。

## 1. 需要发给剧情的信号（按建议负责人）

### 1.1 Yunfan（室内交互）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `light_on:bedroom` | light_on:bedroom | day1.story · d1_dress · L70 `wait_signal light_on:bedroom\|outfit:work timeout=45 else=L_d1_dress_n…`<br>day1.story · d1_light_thanks · L88 `on=light_on:bedroom` | D1-02 | wait_signal、on= 触发 | Yunfan |
| `outfit:work` | outfit:work | day1.story · d1_dress · L70 `wait_signal light_on:bedroom\|outfit:work timeout=45 else=L_d1_dress_n…`<br>day1.story · d1_dress · L80 `wait_until seen.outfit.work timeout=45 else=L_d1_dress_nudge_wardrobe…`<br>day1.story · d1_dress · L81 `wait_until seen.outfit.work` | D1-02 | wait_signal、条件读 seen/held | Yunfan |
| `task_done:indoor_sweep` | task_done:indoor_sweep | day1.story · d1_chores · L108 `wait_until seen.task_done.indoor_sweep timeout=45 else=L_d1_sweep_nud…`<br>day1.story · d1_chores · L109 `wait_until seen.task_done.indoor_sweep` | D1-03 | 条件读 seen/held | Yunfan |
| `task_done:indoor_windows` | task_done:indoor_windows | day1.story · d1_chores · L112 `wait_until seen.task_done.indoor_windows timeout=45 else=L_d1_windows…`<br>day1.story · d1_chores · L113 `wait_until seen.task_done.indoor_windows` | D1-03 | 条件读 seen/held | Yunfan |
| `task_done:indoor_plants` | task_done:indoor_plants | day1.story · d1_chores · L116 `wait_until seen.task_done.indoor_plants timeout=45 else=L_d1_plants_n…`<br>day1.story · d1_chores · L117 `wait_until seen.task_done.indoor_plants` | D1-03 | 条件读 seen/held | Yunfan |
| `item_found:hand_mirror` | item_found:hand_mirror | day1.story · d1_hand_mirror · L127 `when d1.chores_started and seen.item_found.hand_mirror and !d1.mirror…` | D1-03 | 条件读 seen/held | Yunfan |
| `item_placed:hand_mirror@fireplace` | item_placed:<itemId>@<placeId> | day1.story · d1_hand_mirror · L133 `wait_until seen.item_placed.hand_mirror.fireplace timeout=40`<br>day1.story · d1_hand_mirror · L134 `if !seen.item_placed.hand_mirror.fireplace` | D1-03 | 条件读 seen/held | Yunfan |
| `item_pickup:kettle` | item_pickup:kettle | day1.story · d1_tea · L209 `wait_until seen.item_pickup.kettle timeout=40 else=L_d1_tea_nudge_ket…`<br>day1.story · d1_tea · L210 `wait_until seen.item_pickup.kettle` | D1-06 | 条件读 seen/held | Yunfan |
| `kettle_filled` | （无参数） | day1.story · d1_tea · L212 `wait_until seen.kettle_filled timeout=40 else=L_d1_tea_nudge_fill nud…`<br>day1.story · d1_tea · L213 `wait_until seen.kettle_filled` | D1-06 | 条件读 seen/held | Yunfan |
| `stove_on` | （无参数） | day1.story · d1_tea · L215 `wait_until seen.stove_on timeout=40 else=L_d1_tea_nudge_stove nudges=2`<br>day1.story · d1_tea · L216 `wait_until seen.stove_on` | D1-06 | 条件读 seen/held | Yunfan |
| `kettle_boiled` | （无参数） | day1.story · d1_tea · L218 `wait_until seen.kettle_boiled` | D1-06 | 条件读 seen/held | Yunfan |
| `tea_poured` | （无参数） | day1.story · d1_tea · L220 `wait_until seen.tea_poured timeout=40 else=L_d1_tea_nudge_pour nudges…`<br>day1.story · d1_tea · L221 `wait_until seen.tea_poured` | D1-06 | 条件读 seen/held | Yunfan |
| `player_in_bed` | （无参数） | reactions.story · react_good_night · L114 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L137 `wait_until player_in_bed timeout=60`<br>reactions.story · bedtime_drowsy · L138 `if !player_in_bed`<br>reactions.story · bedtime_drowsy · L141 `wait_until player_in_bed timeout=60` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Yunfan（床） |

### 1.2 Zijian（室外 / 农田 / 墓地）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `tilled:plot_*` | tilled:plot_<n> | day1.story · d1_field · L172 `wait_signal tilled:plot_* timeout=45 else=L_d1_till_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `fertilized:plot_*` | fertilized:plot_<n> | day1.story · d1_field · L175 `wait_signal fertilized:plot_* timeout=45 else=L_d1_fert_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `watered:plot_*` | watered:plot_<n> | day1.story · d1_field · L181 `wait_signal watered:plot_* timeout=45 else=L_d1_water_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `sowed:plot_1:carrot` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L178 `wait_until seen.sowed.carrot and seen.sowed.tomato timeout=60 else=L_…`<br>day1.story · d1_field · L179 `wait_until seen.sowed.carrot and seen.sowed.tomato` | D1-05 | 条件读 seen/held | Zijian |
| `sowed:plot_1:tomato` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L178 `wait_until seen.sowed.carrot and seen.sowed.tomato timeout=60 else=L_…`<br>day1.story · d1_field · L179 `wait_until seen.sowed.carrot and seen.sowed.tomato` | D1-05 | 条件读 seen/held | Zijian |

### 1.3 Shicheng（剧情、NPC、睡眠系统自己发；列出来方便核对）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `player:look_up` | player:look_up | day1.story · d1_stars · L283 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2` | D1-08 | wait_signal | Shicheng |
| `player_awake` | （无参数） | day1.story · d1_bedtime · L325 `wait_signal player_awake timeout=90`<br>reactions.story · react_good_morning · L93 `on=player_awake` | D1-09、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | wait_signal、on= 触发 | Shicheng |
| `gift:*` | gift:<id> | reactions.story · react_gift · L48 `on=gift:*` | 反应（日常） | on= 触发 | Shicheng（receive 接物） |
| `story:caught` | story:caught | reactions.story · react_caught · L60 `on=story:caught` | 反应（日常） | on= 触发 | Shicheng |
| `bed_refused` | （无参数） | reactions.story · react_bed_refused · L124 `on=bed_refused` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `bed_too_early` | （无参数） | reactions.story · react_bed_early · L129 `on=bed_too_early` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `sleep:start` | sleep:start | reactions.story · react_good_night · L114 `when mode.free and activity == "sleep" and !player_asleep and !player…` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Shicheng |

## 2. 剧情发出、需要有人订阅的信号

| 信号 | 在哪里发出（.story · task · 行） | 节拍 | 怎么发 | 建议订阅方 |
|---|---|---|---|---|
| `gift:tea_cup` | day1.story · d1_tea · L224 `receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must` | D1-06 | receive（接物后自动发出） | Shicheng（receive 接物） |
| `bgm:stargazing` | day1.story · d1_stars · L284 `emit bgm:stargazing` | D1-08 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `vision:drowsy` | reactions.story · bedtime_drowsy · L140 `emit vision:drowsy` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `sleep:request` | reactions.story · bedtime_drowsy · L143 `emit sleep:request` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |

## 3. 约定

- 参数里的 `<n>` 是地块编号（`plot_1`、`plot_2`…），`<crop>` 是 `carrot` / `tomato`，`<itemId>` 用小写加下划线（`tea_cup`、`hand_mirror`）。
- `item_pickup:<itemId>` / `item_drop:<itemId>`：拿起 / 放下时各发一次（剧情据此维护 `held.<itemId>`）。
- `gift:<itemId>` 由栗子的接物（`receive`）自动发出，队友不需要发。
- 床：玩家躺上床发 `player_in_bed`，起身发 `player_out_of_bed`（睡眠转场、早晚安都读它）；`bed_refused` / `bed_too_early` 由 Shicheng 的 SleepController 发出。
- `task_done:<剧情任务 id>`、`lesson_done:*` 由剧情系统自己发出；`task_done:indoor_*` 是室内家务完成，由 Yunfan 发出。
