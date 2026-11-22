# 信号清单（Signal Catalog）

> 自动生成：**FarmSide → Tools → Story → Export Signal Catalog**（2026-11-21 21:06）。不要手改；改了 .story 以后重新导出。
> 扫描：day1.story、day2.story、reactions.story。信号一律通过 `GameEvents.Raise("…")` 发出（区分大小写）。
> 「怎么等」：`wait_signal` 只认**开始等待之后**发出的信号；`条件读 seen/held` 表示剧情读黑板键 `seen.<信号>` / `held.<物品>`，信号早发晚发都算。
> 调试：Play 模式下 **FarmSide → Debug → Story Signal Panel** 可以一键发出这里的每一个信号。

## 1. 需要发给剧情的信号（按建议负责人）

### 1.1 Yunfan（室内交互）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `light_on:bedroom` | light_on:bedroom | day1.story · d1_dress · L85 `wait_signal light_on:bedroom\|outfit:work timeout=45 else=L_d1_dress_n…`<br>day1.story · d1_light_thanks · L103 `on=light_on:bedroom`<br>day1.story · d1_chores · L120 `if seen.light_on.bedroom` | D1-02、D1-03 | wait_signal、on= 触发、条件读 seen/held | Yunfan |
| `outfit:work` | outfit:work | day1.story · d1_dress · L85 `wait_signal light_on:bedroom\|outfit:work timeout=45 else=L_d1_dress_n…`<br>day1.story · d1_dress · L95 `wait_until seen.outfit.work timeout=45 else=L_d1_dress_nudge_wardrobe…`<br>day1.story · d1_dress · L96 `wait_until seen.outfit.work` | D1-02 | wait_signal、条件读 seen/held | Yunfan |
| `candle_lit:*` | candle_lit:<id> | day2.story · d2_fireside · L291 `wait_signal candle_lit:* timeout=40 else=L_d2_fire_nudge_candle nudge…` | D2-05 | wait_signal | Yunfan |
| `task_done:indoor_sweep` | task_done:indoor_sweep | day1.story · d1_chores · L126 `wait_until seen.task_done.indoor_sweep timeout=45 else=L_d1_sweep_nud…`<br>day1.story · d1_chores · L127 `wait_until seen.task_done.indoor_sweep` | D1-03 | 条件读 seen/held | Yunfan |
| `task_done:indoor_windows` | task_done:indoor_windows | day1.story · d1_chores · L130 `wait_until seen.task_done.indoor_windows timeout=45 else=L_d1_windows…`<br>day1.story · d1_chores · L131 `wait_until seen.task_done.indoor_windows` | D1-03 | 条件读 seen/held | Yunfan |
| `task_done:indoor_plants` | task_done:indoor_plants | day1.story · d1_chores · L135 `wait_until seen.task_done.indoor_plants timeout=20`<br>day1.story · d1_chores · L136 `if seen.task_done.indoor_plants`<br>day1.story · d1_tea · L274 `if seen.task_done.indoor_plants` | D1-03、D1-06 | 条件读 seen/held | Yunfan |
| `item_found:hand_mirror` | item_found:hand_mirror | day1.story · d1_hand_mirror · L157 `when d1.chores_started and seen.item_found.hand_mirror and !d1.mirror…`<br>day2.story · d2_fireside · L312 `if seen.item_found.hand_mirror` | D1-03、D2-05 | 条件读 seen/held | Yunfan |
| `item_placed:hand_mirror@fireplace` | item_placed:<itemId>@<placeId> | day1.story · d1_hand_mirror · L163 `wait_until seen.item_placed.hand_mirror.fireplace timeout=40`<br>day1.story · d1_hand_mirror · L164 `if !seen.item_placed.hand_mirror.fireplace`<br>day2.story · d2_fireside · L314 `if seen.item_placed.hand_mirror.fireplace` | D1-03、D2-05 | 条件读 seen/held | Yunfan |
| `kettle_filled` | （无参数） | day1.story · d1_tea · L288 `wait_until seen.kettle_filled timeout=40 else=L_d1_tea_nudge_fill nud…`<br>day1.story · d1_tea · L289 `wait_until seen.kettle_filled` | D1-06 | 条件读 seen/held | Yunfan |
| `stove_on` | （无参数） | day1.story · d1_tea · L291 `wait_until seen.stove_on timeout=40 else=L_d1_tea_nudge_stove nudges=2`<br>day1.story · d1_tea · L292 `wait_until seen.stove_on` | D1-06 | 条件读 seen/held | Yunfan |
| `kettle_boiled` | （无参数） | day1.story · d1_tea · L294 `wait_until seen.kettle_boiled` | D1-06 | 条件读 seen/held | Yunfan |
| `tea_poured` | （无参数） | day1.story · d1_tea · L296 `wait_until seen.tea_poured timeout=40 else=L_d1_tea_nudge_pour nudges…`<br>day1.story · d1_tea · L297 `wait_until seen.tea_poured` | D1-06 | 条件读 seen/held | Yunfan |
| `chopped:carrot` | chopped:carrot | day2.story · d2_lunch · L187 `wait_until seen.chopped.carrot and seen.chopped.tomato timeout=45 els…`<br>day2.story · d2_lunch · L188 `wait_until seen.chopped.carrot and seen.chopped.tomato timeout=45 els…`<br>day2.story · d2_lunch · L189 `wait_until seen.chopped.carrot and seen.chopped.tomato` | D2-04 | 条件读 seen/held | Yunfan |
| `chopped:tomato` | chopped:tomato | day2.story · d2_lunch · L187 `wait_until seen.chopped.carrot and seen.chopped.tomato timeout=45 els…`<br>day2.story · d2_lunch · L188 `wait_until seen.chopped.carrot and seen.chopped.tomato timeout=45 els…`<br>day2.story · d2_lunch · L189 `wait_until seen.chopped.carrot and seen.chopped.tomato` | D2-04 | 条件读 seen/held | Yunfan |
| `cooked:dish` **新增** | cooked:dish | day2.story · d2_lunch · L196 `wait_until seen.cooked.dish timeout=45 else=L_d2_cook_nudge_pot nudge…`<br>day2.story · d2_lunch · L197 `wait_until seen.cooked.dish timeout=45 else=L_d2_cook_nudge_stove nud…`<br>day2.story · d2_lunch · L198 `wait_until seen.cooked.dish timeout=45 else=L_d2_cook_nudge_stir nudg…`<br>day2.story · d2_lunch · L199 `wait_until seen.cooked.dish` | D2-04 | 条件读 seen/held | Yunfan |
| `washed:plate_1` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L203 `wait_until seen.washed.plate_1 and seen.washed.plate_2 timeout=45 els…`<br>day2.story · d2_lunch · L204 `wait_until seen.washed.plate_1 and seen.washed.plate_2` | D2-04 | 条件读 seen/held | Yunfan |
| `washed:plate_2` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L203 `wait_until seen.washed.plate_1 and seen.washed.plate_2 timeout=45 els…`<br>day2.story · d2_lunch · L204 `wait_until seen.washed.plate_1 and seen.washed.plate_2` | D2-04 | 条件读 seen/held | Yunfan |
| `served:dish` **新增** | served:dish | day2.story · d2_lunch · L207 `wait_until seen.served.dish timeout=45 else=L_d2_cook_nudge_serve nud…`<br>day2.story · d2_lunch · L208 `wait_until seen.served.dish` | D2-04 | 条件读 seen/held | Yunfan |
| `fireplace_lit` | （无参数） | day2.story · d2_fireside · L293 `wait_until seen.fireplace_lit timeout=40 else=L_d2_fire_nudge_fire nu…`<br>day2.story · d2_fireside · L294 `wait_until seen.fireplace_lit` | D2-05 | 条件读 seen/held | Yunfan |
| `radio_on` | （无参数） | day2.story · d2_fireside · L297 `wait_until seen.radio_on timeout=40 else=L_d2_fire_nudge_radio nudges…`<br>day2.story · d2_fireside · L298 `wait_until seen.radio_on` | D2-05 | 条件读 seen/held | Yunfan |
| `clue:mirror_card` | clue:mirror_card | day2.story · d2_investigate · L433 `wait_until seen.clue.mirror_card timeout=90`<br>day2.story · d2_investigate · L434 `if !seen.clue.mirror_card`<br>day2.story · d2_investigate · L437 `wait_until seen.clue.mirror_card` | D2-07 | 条件读 seen/held | Yunfan |
| `clue:red_book` | clue:red_book | day2.story · d2_investigate · L440 `wait_until seen.clue.red_book timeout=90`<br>day2.story · d2_investigate · L441 `if !seen.clue.red_book`<br>day2.story · d2_investigate · L444 `wait_until seen.clue.red_book` | D2-07 | 条件读 seen/held | Yunfan |
| `safe_open` | （无参数） | day2.story · d2_investigate · L463 `wait_until seen.safe_open timeout=120`<br>day2.story · d2_investigate · L464 `if !seen.safe_open`<br>day2.story · d2_investigate · L467 `wait_until seen.safe_open` | D2-07 | 条件读 seen/held | Yunfan |
| `clue:safe_note` | clue:safe_note | day2.story · d2_investigate · L470 `wait_until seen.clue.safe_note timeout=60`<br>day2.story · d2_investigate · L471 `if !seen.clue.safe_note`<br>day2.story · d2_investigate · L474 `wait_until seen.clue.safe_note` | D2-07 | 条件读 seen/held | Yunfan |
| `player_in_bed` | （无参数） | day2.story · d2_return · L508 `if player_in_bed`<br>day2.story · d2_spotted · L549 `if player_in_bed`<br>reactions.story · react_good_night · L127 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L160 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L161 `if !player_asleep and !player_in_bed`<br>reactions.story · bedtime_drowsy · L164 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…` | D2-08、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Yunfan（床） |

### 1.2 Zijian（室外 / 农田 / 墓地）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `tilled:plot_*` | tilled:plot_<n> | day1.story · d1_field · L205 `wait_signal tilled:plot_* timeout=45 else=L_d1_till_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `fertilized:plot_*` | fertilized:plot_<n> | day1.story · d1_field · L208 `wait_signal fertilized:plot_* timeout=45 else=L_d1_fert_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `watered:plot_*` | watered:plot_<n> | day1.story · d1_field · L214 `wait_signal watered:plot_* timeout=45 else=L_d1_water_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `sowed:plot_1:carrot` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L211 `wait_until seen.sowed.carrot or seen.sowed.tomato timeout=60 else=L_d…`<br>day1.story · d1_field · L212 `wait_until seen.sowed.carrot or seen.sowed.tomato`<br>day1.story · d1_field · L218 `if seen.sowed.carrot and seen.sowed.tomato`<br>day2.story · d2_fireside · L318 `if seen.sowed.carrot` | D1-05、D2-05 | 条件读 seen/held | Zijian |
| `sowed:plot_1:tomato` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L211 `wait_until seen.sowed.carrot or seen.sowed.tomato timeout=60 else=L_d…`<br>day1.story · d1_field · L212 `wait_until seen.sowed.carrot or seen.sowed.tomato`<br>day1.story · d1_field · L218 `if seen.sowed.carrot and seen.sowed.tomato` | D1-05 | 条件读 seen/held | Zijian |
| `task_done:harvest` **新增** | task_done:harvest | day2.story · d2_harvest · L140 `if seen.task_done.harvest`<br>day2.story · d2_harvest · L155 `wait_until seen.task_done.harvest timeout=60 else=L_d2_harvest_nudge …`<br>day2.story · d2_harvest · L156 `wait_until seen.task_done.harvest`<br>day2.story · d2_fireside · L319 `if seen.task_done.harvest` | D2-03、D2-05 | 条件读 seen/held | Zijian |

### 1.3 Shicheng（剧情、NPC、睡眠系统自己发；列出来方便核对）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `npc:click` **新增** | npc:click | day1.story · d1_afternoon · L235 `free_time d1_afternoon from=14.5 to=17.5 at=sheep_fence act=tend_shee…`<br>day2.story · d2_morning · L80 `free_time d2_morning from=8.5 to=10.5 at=sheep_pen act=feed on_contac…`<br>day2.story · d2_fridge_hint · L233 `on=npc:click`<br>day2.story · d2_afternoon · L248 `free_time d2_afternoon from=15 to=18 at=study_room act=rest pose=sit …` | R1 下午自由时间 14:30 → 17:30（Flow，现实 3 分钟）、R1 上午自由时间 08:30 → 10:30（Flow，现实 2 分钟）、D2-04、R1 下午自由时间 15:00 → 18:00（Flow，现实 3 分钟） | wait_signal、on= 触发 | Shicheng（#005 点击入口，待实现） |
| `player:look_up` | player:look_up | day1.story · d1_stars · L359 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2` | D1-08 | wait_signal | Shicheng |
| `player_awake` | （无参数） | day1.story · d1_bedtime · L411 `wait_signal player_awake timeout=90`<br>reactions.story · react_good_morning · L103 `on=player_awake` | D1-09、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | wait_signal、on= 触发 | Shicheng |
| `gift:*` | gift:<id> | reactions.story · react_gift · L53 `on=gift:*` | 反应（日常） | on= 触发 | Shicheng（receive 接物） |
| `story:caught` | story:caught | reactions.story · react_caught · L67 `on=story:caught` | 反应（日常） | on= 触发 | Shicheng |
| `bed_refused` | （无参数） | reactions.story · react_bed_refused · L139 `on=bed_refused` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `bed_too_early` | （无参数） | reactions.story · react_bed_early · L145 `on=bed_too_early` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `enter:study` | enter:study | reactions.story · react_study_private · L199 `on=enter:study`<br>reactions.story · react_study_resting · L207 `on=enter:study`<br>day2.story · d2_investigate · L454 `wait_until player.in.study timeout=90`<br>day2.story · d2_investigate · L455 `if !player.in.study`<br>day2.story · d2_investigate · L458 `wait_until player.in.study`<br>day2.story · d2_spotted · L538 `if player.in.study`<br>reactions.story · react_study_resting · L209 `wait_until !player.in.study timeout=3`<br>reactions.story · react_study_resting · L210 `if player.in.study`<br>reactions.story · react_study_intrude · L216 `when !mode.free and free.active == "d2_afternoon" and player.in.study…`<br>reactions.story · react_study_intrude · L217 `wait_until !player.in.study timeout=3`<br>reactions.story · react_study_intrude · L218 `if player.in.study` | R1: her study before the night investigation (Pacing_Plan 4)、D2-07、D2-08 | on= 触发、条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `exit:study` | exit:study | reactions.story · react_study_left · L224 `on=exit:study` | R1: her study before the night investigation (Pacing_Plan 4) | on= 触发 | Shicheng（StoryZone 自动发出） |
| `item_pickup:kettle` | item_pickup:kettle | day1.story · d1_tea · L285 `wait_until seen.item_pickup.kettle timeout=40 else=L_d1_tea_nudge_ket…`<br>day1.story · d1_tea · L286 `wait_until seen.item_pickup.kettle` | D1-06 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `gift:tea_cup` | gift:tea_cup | day2.story · d2_fireside · L325 `if seen.gift.tea_cup` | D2-05 | 条件读 seen/held | Shicheng（receive 接物） |
| `item_pickup:study_key` | item_pickup:study_key | day2.story · d2_investigate · L447 `wait_until seen.item_pickup.study_key timeout=90`<br>day2.story · d2_investigate · L448 `if !seen.item_pickup.study_key`<br>day2.story · d2_investigate · L451 `wait_until seen.item_pickup.study_key` | D2-07 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `enter:bedroom` | enter:bedroom | day2.story · d2_spotted · L552 `if player.in.bedroom` | D2-08 | 条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `sleep:start` | sleep:start | reactions.story · react_good_night · L127 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L158 `if !player_asleep`<br>reactions.story · bedtime_drowsy · L160 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L161 `if !player_asleep and !player_in_bed`<br>reactions.story · bedtime_drowsy · L164 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L166 `if !player_asleep` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Shicheng |

## 2. 剧情发出、需要有人订阅的信号

| 信号 | 在哪里发出（.story · task · 行） | 节拍 | 怎么发 | 建议订阅方 |
|---|---|---|---|---|
| `gift:tea_cup` | day1.story · d1_tea · L300 `receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must` | D1-06 | receive（接物后自动发出） | Shicheng（receive 接物） |
| `bgm:stargazing` | day1.story · d1_stars · L360 `emit bgm:stargazing` | D1-08 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `day_start:2` **新增** | day2.story · d2_wake · L55 `emit day_start:2` | D2-01 | emit（剧情发出） | Yunfan（订阅；由 Yunfan 决定重置范围） |
| `bgm:fireside` | day2.story · d2_fireside · L300 `emit bgm:fireside` | D2-05 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `radio:switch` | day2.story · d2_fireside · L304 `emit radio:switch` | D2-05 | emit（剧情发出） | Yunfan（收音机订阅） |
| `bed:locked` | day2.story · d2_leave · L407 `emit bed:locked`<br>day2.story · d2_investigate · L431 `emit bed:locked` | D2-06、D2-07 | emit（剧情发出） | Yunfan（床订阅） |
| `sfx:front_door` **新增** | day2.story · d2_return · L493 `emit sfx:front_door` | D2-08 | emit（剧情发出） | 待定（音效播放方） |
| `bed:unlocked` | day2.story · d2_return · L497 `emit bed:unlocked` | D2-08 | emit（剧情发出） | Yunfan（床订阅） |
| `bedtime:start` **新增** | reactions.story · bedtime_drowsy · L159 `emit bedtime:start` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `vision:drowsy` | reactions.story · bedtime_drowsy · L163 `emit vision:drowsy` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `sleep:request` | reactions.story · bedtime_drowsy · L167 `emit sleep:request` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |

## 3. 约定

- 参数里的 `<n>` 是地块编号（`plot_1`、`plot_2`…），`<crop>` 是 `carrot` / `tomato`，`<itemId>` 用小写加下划线（`tea_cup`、`hand_mirror`）。
- `item_pickup:<itemId>` / `item_drop:<itemId>`：拿起 / 放下时各发一次（剧情据此维护 `held.<itemId>`）。
- `gift:<itemId>` 由栗子的接物（`receive`）自动发出，队友不需要发。
- 床：玩家躺上床发 `player_in_bed`，起身发 `player_out_of_bed`（睡眠转场、早晚安都读它）；`bed_refused` / `bed_too_early` 由 Shicheng 的 SleepController 发出。
- `task_done:<剧情任务 id>`、`lesson_done:*` 由剧情系统自己发出；`task_done:indoor_*` 是室内家务完成，由 Yunfan 发出。
- **新增**（总脉络里还没有的信号，见进度文件的决策记录）：`sfx:front_door`: P1-b：D2-08 远处的开门声（占位音效；总脉络只写了「一个音效」，没有信号名）; `day_start:2`: R1 #008：Day 2 早上剧情发出；由 Yunfan 决定重置哪些环境物品（剧情自己不重置任何物品）; `task_done:harvest`: R1：D2-03 收获的汇总信号（Zijian 的农田，收完即发；可以在自由时间里提前发）; `cooked:dish`: R1：D2-04 菜做好了的汇总信号（Yunfan 的厨房；替代 pot_added / stove_on / stirred）; `served:dish`: R1：D2-04 菜盛好上桌的汇总信号（Yunfan 的厨房；替代 served:plate_1 / plate_2）; `npc:click`: R1：玩家点击栗子（#005 点击入口待实现；现在用调试面板发），自由时间里算「找到她」; `bedtime:start`: R2-P1：Day 1–2 晚安后开始睡前计时（剧情内部，Director 的 BedtimeCurfew 订阅；不需要队友）
