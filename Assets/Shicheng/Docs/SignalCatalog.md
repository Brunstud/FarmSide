# 信号清单（Signal Catalog）

> 自动生成：**FarmSide → Tools → Story → Export Signal Catalog**（2026-11-21 15:01）。不要手改；改了 .story 以后重新导出。
> 扫描：day1.story、day2.story、reactions.story。信号一律通过 `GameEvents.Raise("…")` 发出（区分大小写）。
> 「怎么等」：`wait_signal` 只认**开始等待之后**发出的信号；`条件读 seen/held` 表示剧情读黑板键 `seen.<信号>` / `held.<物品>`，信号早发晚发都算。
> 调试：Play 模式下 **FarmSide → Debug → Story Signal Panel** 可以一键发出这里的每一个信号。

## 1. 需要发给剧情的信号（按建议负责人）

### 1.1 Yunfan（室内交互）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `light_on:bedroom` | light_on:bedroom | day1.story · d1_dress · L70 `wait_signal light_on:bedroom\|outfit:work timeout=45 else=L_d1_dress_n…`<br>day1.story · d1_light_thanks · L88 `on=light_on:bedroom` | D1-02 | wait_signal、on= 触发 | Yunfan |
| `outfit:work` | outfit:work | day1.story · d1_dress · L70 `wait_signal light_on:bedroom\|outfit:work timeout=45 else=L_d1_dress_n…`<br>day1.story · d1_dress · L80 `wait_until seen.outfit.work timeout=45 else=L_d1_dress_nudge_wardrobe…`<br>day1.story · d1_dress · L81 `wait_until seen.outfit.work` | D1-02 | wait_signal、条件读 seen/held | Yunfan |
| `stove_on` | （无参数） | day2.story · d2_lunch · L141 `wait_signal stove_on timeout=40 else=L_d2_cook_nudge_stove nudges=2`<br>day1.story · d1_tea · L215 `wait_until seen.stove_on timeout=40 else=L_d1_tea_nudge_stove nudges=2`<br>day1.story · d1_tea · L216 `wait_until seen.stove_on` | D2-04、D1-06 | wait_signal、条件读 seen/held | Yunfan |
| `candle_lit:*` | candle_lit:<id> | day2.story · d2_fireside · L197 `wait_signal candle_lit:* timeout=40 else=L_d2_fire_nudge_candle nudge…` | D2-05 | wait_signal | Yunfan |
| `task_done:indoor_sweep` | task_done:indoor_sweep | day1.story · d1_chores · L108 `wait_until seen.task_done.indoor_sweep timeout=45 else=L_d1_sweep_nud…`<br>day1.story · d1_chores · L109 `wait_until seen.task_done.indoor_sweep` | D1-03 | 条件读 seen/held | Yunfan |
| `task_done:indoor_windows` | task_done:indoor_windows | day1.story · d1_chores · L112 `wait_until seen.task_done.indoor_windows timeout=45 else=L_d1_windows…`<br>day1.story · d1_chores · L113 `wait_until seen.task_done.indoor_windows` | D1-03 | 条件读 seen/held | Yunfan |
| `task_done:indoor_plants` | task_done:indoor_plants | day1.story · d1_chores · L116 `wait_until seen.task_done.indoor_plants timeout=45 else=L_d1_plants_n…`<br>day1.story · d1_chores · L117 `wait_until seen.task_done.indoor_plants` | D1-03 | 条件读 seen/held | Yunfan |
| `item_found:hand_mirror` | item_found:hand_mirror | day1.story · d1_hand_mirror · L127 `when d1.chores_started and seen.item_found.hand_mirror and !d1.mirror…`<br>day2.story · d2_fireside · L218 `if seen.item_found.hand_mirror` | D1-03、D2-05 | 条件读 seen/held | Yunfan |
| `item_placed:hand_mirror@fireplace` | item_placed:<itemId>@<placeId> | day1.story · d1_hand_mirror · L133 `wait_until seen.item_placed.hand_mirror.fireplace timeout=40`<br>day1.story · d1_hand_mirror · L134 `if !seen.item_placed.hand_mirror.fireplace`<br>day2.story · d2_fireside · L220 `if seen.item_placed.hand_mirror.fireplace` | D1-03、D2-05 | 条件读 seen/held | Yunfan |
| `kettle_filled` | （无参数） | day1.story · d1_tea · L212 `wait_until seen.kettle_filled timeout=40 else=L_d1_tea_nudge_fill nud…`<br>day1.story · d1_tea · L213 `wait_until seen.kettle_filled` | D1-06 | 条件读 seen/held | Yunfan |
| `kettle_boiled` | （无参数） | day1.story · d1_tea · L218 `wait_until seen.kettle_boiled` | D1-06 | 条件读 seen/held | Yunfan |
| `tea_poured` | （无参数） | day1.story · d1_tea · L220 `wait_until seen.tea_poured timeout=40 else=L_d1_tea_nudge_pour nudges…`<br>day1.story · d1_tea · L221 `wait_until seen.tea_poured` | D1-06 | 条件读 seen/held | Yunfan |
| `chopped:carrot` | chopped:carrot | day2.story · d2_lunch · L128 `wait_until seen.chopped.carrot and seen.chopped.tomato timeout=45 els…`<br>day2.story · d2_lunch · L129 `wait_until seen.chopped.carrot and seen.chopped.tomato` | D2-04 | 条件读 seen/held | Yunfan |
| `chopped:tomato` | chopped:tomato | day2.story · d2_lunch · L128 `wait_until seen.chopped.carrot and seen.chopped.tomato timeout=45 els…`<br>day2.story · d2_lunch · L129 `wait_until seen.chopped.carrot and seen.chopped.tomato` | D2-04 | 条件读 seen/held | Yunfan |
| `pot_added:carrot` | pot_added:carrot | day2.story · d2_lunch · L133 `wait_until seen.pot_added.carrot and seen.pot_added.tomato timeout=45…`<br>day2.story · d2_lunch · L134 `wait_until seen.pot_added.carrot and seen.pot_added.tomato` | D2-04 | 条件读 seen/held | Yunfan |
| `pot_added:tomato` | pot_added:tomato | day2.story · d2_lunch · L133 `wait_until seen.pot_added.carrot and seen.pot_added.tomato timeout=45…`<br>day2.story · d2_lunch · L134 `wait_until seen.pot_added.carrot and seen.pot_added.tomato` | D2-04 | 条件读 seen/held | Yunfan |
| `stirred:pot` | stirred:pot | day2.story · d2_lunch · L137 `wait_until seen.stirred.pot timeout=45 else=L_d2_cook_nudge_stir nudg…`<br>day2.story · d2_lunch · L138 `wait_until seen.stirred.pot` | D2-04 | 条件读 seen/held | Yunfan |
| `washed:plate_1` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L145 `wait_until seen.washed.plate_1 and seen.washed.plate_2 timeout=45 els…`<br>day2.story · d2_lunch · L146 `wait_until seen.washed.plate_1 and seen.washed.plate_2` | D2-04 | 条件读 seen/held | Yunfan |
| `washed:plate_2` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L145 `wait_until seen.washed.plate_1 and seen.washed.plate_2 timeout=45 els…`<br>day2.story · d2_lunch · L146 `wait_until seen.washed.plate_1 and seen.washed.plate_2` | D2-04 | 条件读 seen/held | Yunfan |
| `served:plate_1` | served:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L149 `wait_until seen.served.plate_1 and seen.served.plate_2 timeout=45 els…`<br>day2.story · d2_lunch · L150 `wait_until seen.served.plate_1 and seen.served.plate_2` | D2-04 | 条件读 seen/held | Yunfan |
| `served:plate_2` | served:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L149 `wait_until seen.served.plate_1 and seen.served.plate_2 timeout=45 els…`<br>day2.story · d2_lunch · L150 `wait_until seen.served.plate_1 and seen.served.plate_2` | D2-04 | 条件读 seen/held | Yunfan |
| `fireplace_lit` | （无参数） | day2.story · d2_fireside · L199 `wait_until seen.fireplace_lit timeout=40 else=L_d2_fire_nudge_fire nu…`<br>day2.story · d2_fireside · L200 `wait_until seen.fireplace_lit` | D2-05 | 条件读 seen/held | Yunfan |
| `radio_on` | （无参数） | day2.story · d2_fireside · L203 `wait_until seen.radio_on timeout=40 else=L_d2_fire_nudge_radio nudges…`<br>day2.story · d2_fireside · L204 `wait_until seen.radio_on` | D2-05 | 条件读 seen/held | Yunfan |
| `clue:mirror_card` | clue:mirror_card | day2.story · d2_investigate · L339 `wait_until seen.clue.mirror_card timeout=90`<br>day2.story · d2_investigate · L340 `if !seen.clue.mirror_card`<br>day2.story · d2_investigate · L343 `wait_until seen.clue.mirror_card` | D2-07 | 条件读 seen/held | Yunfan |
| `clue:red_book` | clue:red_book | day2.story · d2_investigate · L346 `wait_until seen.clue.red_book timeout=90`<br>day2.story · d2_investigate · L347 `if !seen.clue.red_book`<br>day2.story · d2_investigate · L350 `wait_until seen.clue.red_book` | D2-07 | 条件读 seen/held | Yunfan |
| `safe_open` | （无参数） | day2.story · d2_investigate · L369 `wait_until seen.safe_open timeout=120`<br>day2.story · d2_investigate · L370 `if !seen.safe_open`<br>day2.story · d2_investigate · L373 `wait_until seen.safe_open` | D2-07 | 条件读 seen/held | Yunfan |
| `clue:safe_note` | clue:safe_note | day2.story · d2_investigate · L376 `wait_until seen.clue.safe_note timeout=60`<br>day2.story · d2_investigate · L377 `if !seen.clue.safe_note`<br>day2.story · d2_investigate · L380 `wait_until seen.clue.safe_note` | D2-07 | 条件读 seen/held | Yunfan |
| `player_in_bed` | （无参数） | day2.story · d2_return · L414 `if player_in_bed`<br>day2.story · d2_spotted · L455 `if player_in_bed`<br>reactions.story · react_good_night · L120 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L146 `wait_until player_in_bed timeout=60`<br>reactions.story · bedtime_drowsy · L147 `if !player_in_bed`<br>reactions.story · bedtime_drowsy · L150 `wait_until player_in_bed timeout=60` | D2-08、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Yunfan（床） |

### 1.2 Zijian（室外 / 农田 / 墓地）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `tilled:plot_*` | tilled:plot_<n> | day1.story · d1_field · L172 `wait_signal tilled:plot_* timeout=45 else=L_d1_till_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `fertilized:plot_*` | fertilized:plot_<n> | day1.story · d1_field · L175 `wait_signal fertilized:plot_* timeout=45 else=L_d1_fert_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `watered:plot_*` | watered:plot_<n> | day1.story · d1_field · L181 `wait_signal watered:plot_* timeout=45 else=L_d1_water_nudge nudges=2` | D1-05 | wait_signal | Zijian |
| `sowed:plot_1:carrot` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L178 `wait_until seen.sowed.carrot and seen.sowed.tomato timeout=60 else=L_…`<br>day1.story · d1_field · L179 `wait_until seen.sowed.carrot and seen.sowed.tomato`<br>day2.story · d2_fireside · L224 `if seen.sowed.carrot` | D1-05、D2-05 | 条件读 seen/held | Zijian |
| `sowed:plot_1:tomato` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L178 `wait_until seen.sowed.carrot and seen.sowed.tomato timeout=60 else=L_…`<br>day1.story · d1_field · L179 `wait_until seen.sowed.carrot and seen.sowed.tomato` | D1-05 | 条件读 seen/held | Zijian |
| `harvested:carrot` | harvested:carrot | day2.story · d2_harvest · L101 `wait_until seen.harvested.carrot and seen.harvested.tomato timeout=60…`<br>day2.story · d2_harvest · L102 `wait_until seen.harvested.carrot and seen.harvested.tomato`<br>day2.story · d2_fireside · L225 `if seen.harvested.carrot` | D2-03、D2-05 | 条件读 seen/held | Zijian |
| `harvested:tomato` | harvested:tomato | day2.story · d2_harvest · L101 `wait_until seen.harvested.carrot and seen.harvested.tomato timeout=60…`<br>day2.story · d2_harvest · L102 `wait_until seen.harvested.carrot and seen.harvested.tomato` | D2-03 | 条件读 seen/held | Zijian |

### 1.3 Shicheng（剧情、NPC、睡眠系统自己发；列出来方便核对）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `player:look_up` | player:look_up | day1.story · d1_stars · L283 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2` | D1-08 | wait_signal | Shicheng |
| `player_awake` | （无参数） | day1.story · d1_bedtime · L325 `wait_signal player_awake timeout=90`<br>reactions.story · react_good_morning · L99 `on=player_awake` | D1-09、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | wait_signal、on= 触发 | Shicheng |
| `gift:*` | gift:<id> | reactions.story · react_gift · L53 `on=gift:*` | 反应（日常） | on= 触发 | Shicheng（receive 接物） |
| `story:caught` | story:caught | reactions.story · react_caught · L67 `on=story:caught` | 反应（日常） | on= 触发 | Shicheng |
| `bed_refused` | （无参数） | reactions.story · react_bed_refused · L132 `on=bed_refused` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `bed_too_early` | （无参数） | reactions.story · react_bed_early · L138 `on=bed_too_early` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `item_pickup:kettle` | item_pickup:kettle | day1.story · d1_tea · L209 `wait_until seen.item_pickup.kettle timeout=40 else=L_d1_tea_nudge_ket…`<br>day1.story · d1_tea · L210 `wait_until seen.item_pickup.kettle` | D1-06 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `item_pickup:carrot` | item_pickup:carrot | day2.story · d2_harvest · L106 `lead kitchen_counter require="held.carrot and held.tomato" missing=L_…` | D2-03 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `item_pickup:tomato` | item_pickup:tomato | day2.story · d2_harvest · L106 `lead kitchen_counter require="held.carrot and held.tomato" missing=L_…` | D2-03 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `gift:tea_cup` | gift:tea_cup | day2.story · d2_fireside · L231 `if seen.gift.tea_cup` | D2-05 | 条件读 seen/held | Shicheng（receive 接物） |
| `item_pickup:study_key` | item_pickup:study_key | day2.story · d2_investigate · L353 `wait_until seen.item_pickup.study_key timeout=90`<br>day2.story · d2_investigate · L354 `if !seen.item_pickup.study_key`<br>day2.story · d2_investigate · L357 `wait_until seen.item_pickup.study_key` | D2-07 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `enter:study` | enter:study | day2.story · d2_investigate · L360 `wait_until player.in.study timeout=90`<br>day2.story · d2_investigate · L361 `if !player.in.study`<br>day2.story · d2_investigate · L364 `wait_until player.in.study`<br>day2.story · d2_spotted · L444 `if player.in.study` | D2-07、D2-08 | 条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `enter:bedroom` | enter:bedroom | day2.story · d2_spotted · L458 `if player.in.bedroom` | D2-08 | 条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `sleep:start` | sleep:start | reactions.story · react_good_night · L120 `when mode.free and activity == "sleep" and !player_asleep and !player…` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Shicheng |

## 2. 剧情发出、需要有人订阅的信号

| 信号 | 在哪里发出（.story · task · 行） | 节拍 | 怎么发 | 建议订阅方 |
|---|---|---|---|---|
| `gift:tea_cup` | day1.story · d1_tea · L224 `receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must` | D1-06 | receive（接物后自动发出） | Shicheng（receive 接物） |
| `bgm:stargazing` | day1.story · d1_stars · L284 `emit bgm:stargazing` | D1-08 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `bgm:fireside` | day2.story · d2_fireside · L206 `emit bgm:fireside` | D2-05 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `radio:switch` | day2.story · d2_fireside · L210 `emit radio:switch` | D2-05 | emit（剧情发出） | Yunfan（收音机订阅） |
| `bed:locked` | day2.story · d2_leave · L313 `emit bed:locked`<br>day2.story · d2_investigate · L337 `emit bed:locked` | D2-06、D2-07 | emit（剧情发出） | Yunfan（床订阅） |
| `sfx:front_door` **新增** | day2.story · d2_return · L399 `emit sfx:front_door` | D2-08 | emit（剧情发出） | 待定（音效播放方） |
| `bed:unlocked` | day2.story · d2_return · L403 `emit bed:unlocked` | D2-08 | emit（剧情发出） | Yunfan（床订阅） |
| `vision:drowsy` | reactions.story · bedtime_drowsy · L149 `emit vision:drowsy` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `sleep:request` | reactions.story · bedtime_drowsy · L152 `emit sleep:request` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |

## 3. 约定

- 参数里的 `<n>` 是地块编号（`plot_1`、`plot_2`…），`<crop>` 是 `carrot` / `tomato`，`<itemId>` 用小写加下划线（`tea_cup`、`hand_mirror`）。
- `item_pickup:<itemId>` / `item_drop:<itemId>`：拿起 / 放下时各发一次（剧情据此维护 `held.<itemId>`）。
- `gift:<itemId>` 由栗子的接物（`receive`）自动发出，队友不需要发。
- 床：玩家躺上床发 `player_in_bed`，起身发 `player_out_of_bed`（睡眠转场、早晚安都读它）；`bed_refused` / `bed_too_early` 由 Shicheng 的 SleepController 发出。
- `task_done:<剧情任务 id>`、`lesson_done:*` 由剧情系统自己发出；`task_done:indoor_*` 是室内家务完成，由 Yunfan 发出。
- **新增**（总脉络里还没有的信号，见进度文件的决策记录）：`sfx:front_door`: P1-b：D2-08 远处的开门声（占位音效；总脉络只写了「一个音效」，没有信号名）
