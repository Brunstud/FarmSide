# 信号清单（Signal Catalog）

> 自动生成：**FarmSide → Tools → Story → Export Signal Catalog**（2026-11-25 23:56）。不要手改；改了 .story 以后重新导出。
> 扫描：d3_main.story、d3_tea.story、day1.story、day2.story、ending_b.story、kuri_social.story、menu.story、reactions.story。信号一律通过 `GameEvents.Raise("…")` 发出（区分大小写）。
> 「怎么等」：`wait_signal` 只认**开始等待之后**发出的信号（G：写了 `seen` 的 `wait_signal … seen` 也认之前发过的）；`条件读 seen/held` 表示剧情读黑板键 `seen.<信号>` / `held.<物品>`，信号早发晚发都算。
> 调试：Play 模式下 **FarmSide → Debug → Story Signal Panel** 可以一键发出这里的每一个信号。

## 1. 需要发给剧情的信号（按建议负责人）

### 1.1 Yunfan（室内交互）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `task_done:restore_power` | task_done:restore_power | d3_main.story · d3_fuse · L28 `on=fuse_installed\|task_done:restore_power` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Yunfan（TaskTracker escape 组） |
| `task_done:get_gate_key` | task_done:get_gate_key | d3_main.story · d3_gate_key · L33 `on=item_pickup:gate_key\|task_done:get_gate_key` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Yunfan（TaskTracker escape 组） |
| `light_on:bedroom` | light_on:bedroom | day1.story · d1_dress · L93 `wait_signal light_on:bedroom\|task_done:get_dressed seen timeout=45 el…`<br>day1.story · d1_light_thanks · L111 `on=light_on:bedroom`<br>day1.story · d1_chores · L139 `if seen.light_on.bedroom` | D1-02、D1-03 | wait_signal、on= 触发、条件读 seen/held | Yunfan |
| `task_done:get_dressed` | task_done:get_dressed | day1.story · d1_dress · L93 `wait_signal light_on:bedroom\|task_done:get_dressed seen timeout=45 el…`<br>day1.story · d1_dress · L94 `if seen.task_done.get_dressed`<br>day1.story · d1_dress · L103 `wait_until seen.task_done.get_dressed timeout=45 else=L_d1_dress_nudg…`<br>day1.story · d1_dress · L104 `wait_until seen.task_done.get_dressed` | D1-02 | wait_signal、条件读 seen/held | Yunfan |
| `task_done:sweep_dust` | task_done:sweep_dust | day1.story · d1_chores · L143 `teach intro=L_d1_sweep_intro act=sweep:8 nudge=L_d1_sweep_nudge wait=…` | D1-03 | wait_signal | Yunfan |
| `task_done:clean_window` | task_done:clean_window | day1.story · d1_chores · L144 `teach intro=L_d1_windows_intro nudge=L_d1_windows_nudge wait=task_don…` | D1-03 | wait_signal | Yunfan |
| `task_done:water_houseplant` | task_done:water_houseplant | day1.story · d1_chores · L146 `teach intro=L_d1_plants_hint wait=task_done:water_houseplant praise=L…`<br>day1.story · d1_tea · L317 `if seen.task_done.water_houseplant` | D1-03、D1-06 | wait_signal、条件读 seen/held | Yunfan |
| `kettle_filled` | （无参数） | day1.story · d1_tea · L329 `teach intro=L_d1_tea_fill nudge=L_d1_tea_nudge_fill wait=kettle_fille…` | D1-06 | wait_signal | Yunfan |
| `stove_on` | （无参数） | day1.story · d1_tea · L330 `teach intro=L_d1_tea_stove nudge=L_d1_tea_nudge_stove wait=stove_on t…` | D1-06 | wait_signal | Yunfan |
| `kettle_boiled` | （无参数） | day1.story · d1_tea · L331 `teach intro=L_d1_tea_boil wait=kettle_boiled timeout=0 all=L_d1_all_d…` | D1-06 | wait_signal | Yunfan |
| `task_done:make_tea` | task_done:make_tea | day1.story · d1_tea · L332 `teach intro=L_d1_tea_pour nudge=L_d1_tea_nudge_pour wait=task_done:ma…` | D1-06 | wait_signal | Yunfan |
| `chopped:carrot` | chopped:carrot | day2.story · d2_lunch · L250 `teach intro=L_d2_cook_chop nudge=L_d2_cook_fridge\|L_d2_cook_nudge_cho…` | D2-04 | wait_signal | Yunfan |
| `chopped:tomato` | chopped:tomato | day2.story · d2_lunch · L250 `teach intro=L_d2_cook_chop nudge=L_d2_cook_fridge\|L_d2_cook_nudge_cho…` | D2-04 | wait_signal | Yunfan |
| `task_done:cook_soup` **新增** | task_done:cook_soup | day2.story · d2_lunch · L254 `teach intro=L_d2_cook_pot\|L_d2_cook_salt\|L_d2_cook_stir nudge=L_d2_co…` | D2-04 | wait_signal | Yunfan |
| `washed:plate_1` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L258 `teach intro=L_d2_cook_wash nudge=L_d2_cook_nudge_wash wait=washed:pla…` | D2-04 | wait_signal | Yunfan |
| `washed:plate_2` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L258 `teach intro=L_d2_cook_wash nudge=L_d2_cook_nudge_wash wait=washed:pla…` | D2-04 | wait_signal | Yunfan |
| `candle_lit:*` | candle_lit:<id> | day2.story · d2_fireside · L379 `teach intro=L_d2_fire_ask nudge=L_d2_fire_nudge_candle wait=candle_li…` | D2-05 | wait_signal | Yunfan |
| `task_done:light_fire` | task_done:light_fire | day2.story · d2_fireside · L380 `teach nudge=L_d2_fire_nudge_fire wait=task_done:light_fire timeout=40…` | D2-05 | wait_signal | Yunfan |
| `radio_on` | （无参数） | day2.story · d2_fireside · L382 `teach intro=L_d2_fire_radio nudge=L_d2_fire_nudge_radio wait=radio_on…` | D2-05 | wait_signal | Yunfan |
| `item_found:hand_mirror` | item_found:hand_mirror | day1.story · d1_hand_mirror · L167 `when d1.chores_started and (seen.item_found.hand_mirror or seen.item_…` | D1-03 | 条件读 seen/held | Yunfan |
| `item_placed:hand_mirror@fireplace` | item_placed:<itemId>@<placeId> | day1.story · d1_hand_mirror · L167 `when d1.chores_started and (seen.item_found.hand_mirror or seen.item_…`<br>day1.story · d1_hand_mirror · L172 `if !seen.item_placed.hand_mirror.fireplace`<br>day1.story · d1_mirror_thanks · L181 `when d1.mirror_done and !d1.mirror_thanked and seen.item_placed.hand_…`<br>day2.story · d2_fireside · L371 `if d1.mirror_done and seen.item_placed.hand_mirror.fireplace and !d1.…` | D1-03、D2-05 | 条件读 seen/held | Yunfan |
| `clue:mirror_card` | clue:mirror_card | day1.story · d1_mirror_thanks · L189 `if !d1.chores_done and !seen.clue.mirror_card`<br>day2.story · d2_leave · L476 `if !seen.clue.mirror_card`<br>day2.story · d2_investigate · L502 `wait_until seen.clue.mirror_card timeout=90`<br>day2.story · d2_investigate · L503 `if !seen.clue.mirror_card`<br>day2.story · d2_investigate · L506 `wait_until seen.clue.mirror_card` | D1-03、D2-06、D2-07 | 条件读 seen/held | Yunfan |
| `served:dish` **新增** | served:dish | day2.story · d2_lunch · L261 `if !seen.served.dish`<br>day2.story · d2_lunch · L263 `wait_until seen.served.dish timeout=30 else=L_d2_cook_nudge_table nud…`<br>day2.story · d2_lunch · L264 `if !seen.served.dish`<br>day2.story · d2_lunch · L266 `wait_until seen.served.dish timeout=30` | D2-04 | 条件读 seen/held | Yunfan |
| `clue:red_book` | clue:red_book | day2.story · d2_investigate · L509 `wait_until seen.clue.red_book timeout=90`<br>day2.story · d2_investigate · L510 `if !seen.clue.red_book`<br>day2.story · d2_investigate · L513 `wait_until seen.clue.red_book` | D2-07 | 条件读 seen/held | Yunfan |
| `task_done:safe_opened` | task_done:safe_opened | day2.story · d2_investigate · L523 `wait_until player.in.study or seen.task_done.safe_opened timeout=90`<br>day2.story · d2_investigate · L524 `if !player.in.study and !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L527 `wait_until player.in.study or seen.task_done.safe_opened`<br>day2.story · d2_investigate · L529 `if !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L534 `wait_until seen.task_done.safe_opened timeout=120`<br>day2.story · d2_investigate · L535 `if !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L538 `wait_until seen.task_done.safe_opened` | D2-07 | 条件读 seen/held | Yunfan |
| `clue:safe_note` | clue:safe_note | day2.story · d2_investigate · L545 `wait_until seen.clue.safe_note or seen.task_done.read_map timeout=6`<br>day2.story · d2_investigate · L546 `if !seen.clue.safe_note and !seen.task_done.read_map`<br>day2.story · d2_investigate · L549 `wait_until seen.clue.safe_note or seen.task_done.read_map timeout=120`<br>day2.story · d2_investigate · L552 `if seen.clue.safe_note or seen.task_done.read_map` | D2-07 | 条件读 seen/held | Yunfan |
| `task_done:read_map` | task_done:read_map | day2.story · d2_investigate · L545 `wait_until seen.clue.safe_note or seen.task_done.read_map timeout=6`<br>day2.story · d2_investigate · L546 `if !seen.clue.safe_note and !seen.task_done.read_map`<br>day2.story · d2_investigate · L549 `wait_until seen.clue.safe_note or seen.task_done.read_map timeout=120`<br>day2.story · d2_investigate · L552 `if seen.clue.safe_note or seen.task_done.read_map` | D2-07 | 条件读 seen/held | Yunfan |
| `player_in_bed` | player_in_bed:<n>（n = 当天剧情天数；无天数的写法也认） | day2.story · d2_return · L589 `if player_in_bed`<br>day2.story · d2_spotted · L630 `if player_in_bed`<br>reactions.story · react_good_night · L153 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L187 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L188 `if !player_asleep and !player_in_bed`<br>reactions.story · bedtime_drowsy · L191 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…` | D2-08、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Yunfan（床） |

### 1.2 Zijian（室外 / 农田 / 墓地）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `tilled:plot_*` | tilled:plot_<n> | day1.story · d1_field · L244 `teach intro=L_d1_till nudge=L_d1_till_nudge wait=tilled:plot_* praise…` | D1-05 | wait_signal | Zijian |
| `sowed:plot_*:*` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L246 `teach intro=L_d1_sow nudge=L_d1_sow_nudge wait=sowed:plot_*:* timeout…` | D1-05 | wait_signal | Zijian |
| `fertilized:plot_*` | fertilized:plot_<n> | day1.story · d1_field · L247 `teach intro=L_d1_fert nudge=L_d1_fert_nudge wait=fertilized:plot_* pr…` | D1-05 | wait_signal | Zijian |
| `watered:plot_*` | watered:plot_<n> | day1.story · d1_field · L248 `teach intro=L_d1_water nudge=L_d1_water_nudge wait=watered:plot_* tim…` | D1-05 | wait_signal | Zijian |
| `gate_open:front` | gate_open:front | ending_b.story · react_endb_gate · L45 `on=gate_open:front` | Farm Life (captive): two small reactions, Ending B only | on= 触发 | Zijian（FarmGateLock.cs:34，真实） |
| `sowed:plot_1:carrot` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L252 `if seen.sowed.carrot and seen.sowed.tomato` | D1-05 | 条件读 seen/held | Zijian |
| `sowed:plot_1:tomato` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L252 `if seen.sowed.carrot and seen.sowed.tomato` | D1-05 | 条件读 seen/held | Zijian |
| `sheared:sheep` | sheared:sheep | day2.story · d2_sheep · L145 `if seen.sheared.sheep`<br>day2.story · d2_sheep · L150 `wait_until seen.sheared.sheep timeout=30 else=L_d2_shear_nudge nudges…`<br>day2.story · d2_sheep · L151 `if seen.sheared.sheep` | D2-02 | 条件读 seen/held | Zijian |
| `task_done:harvest` **新增** | task_done:harvest | day2.story · d2_harvest · L178 `if seen.task_done.harvest`<br>day2.story · d2_harvest · L195 `wait_until seen.task_done.harvest timeout=30 else=L_d2_harvest_nudge …`<br>day2.story · d2_harvest · L196 `if seen.task_done.harvest` | D2-03 | 条件读 seen/held | Zijian |

### 1.3 Shicheng（剧情、NPC、睡眠系统自己发；列出来方便核对）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `item_pickup:gate_key` | item_pickup:gate_key | d3_main.story · d3_gate_key · L33 `on=item_pickup:gate_key\|task_done:get_gate_key` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Shicheng（XR 选中物自动识别） |
| `item_pickup:old_door_key` | item_pickup:old_door_key | d3_main.story · d3_old_key · L38 `on=item_pickup:old_door_key` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Shicheng（XR 选中物自动识别） |
| `chase:end` **新增** | chase:end | d3_main.story · d3_chase1_go · L65 `wait_signal chase:end`<br>d3_tea.story · d3_tea_run · L54 `wait_signal chase:end` | front-gate alarm: Chase 1 (D-13)、— | wait_signal | Shicheng（追逐核心 ChaseTask） |
| `story:finale_enter` | story:finale_enter | d3_main.story · d3_basement · L95 `wait_signal story:finale_enter` | basement (D-14/15): after finale:gate_unlocked | wait_signal | Shicheng |
| `tea:accepted` **新增** | tea:accepted | d3_tea.story · d3_tea_run · L42 `wait_signal tea:accepted\|tea:expired` | — | wait_signal | Shicheng（危险茶 D3-C；tea:accepted 的真实来源 = 玩家抓杯子） |
| `tea:expired` **新增** | tea:expired | d3_tea.story · d3_tea_run · L42 `wait_signal tea:accepted\|tea:expired` | — | wait_signal | Shicheng（危险茶 D3-C；tea:accepted 的真实来源 = 玩家抓杯子） |
| `npc:click` **新增** | npc:click | day1.story · d1_afternoon · L270 `free_time d1_afternoon from=14.5 to=17.5 at=sheep_pen via=farm_juncti…`<br>day2.story · d2_morning · L85 `free_time d2_morning from=8.5 to=10.5 at=sheep_pen act=feed on_contac…`<br>day2.story · d2_fridge_hint · L304 `on=npc:click`<br>day2.story · d2_afternoon · L323 `free_time d2_afternoon from=12 to=18 at=study_room act=rest pose=sit …`<br>reactions.story · react_click_busy · L80 `on=npc:click`<br>reactions.story · react_click · L87 `on=npc:click` | R1 下午自由时间 14:30 → 17:30（Flow，现实 3 分钟）、R1 上午自由时间 08:30 → 10:30（Flow，3 游戏分钟/秒，现实约 40 秒）、D2-04、R1 下午自由时间 12:00 → 18:00（Flow，3 游戏分钟/秒，现实 2 分钟）、反应（日常） | wait_signal、on= 触发 | Shicheng（KuriClickTarget：XR 点击栗子；递茶时点击 = 接茶喝下） |
| `item_pickup:kettle` | item_pickup:kettle | day1.story · d1_tea · L328 `teach intro=L_d1_tea_kettle nudge=L_d1_tea_nudge_kettle wait=item_pic…` | D1-06 | wait_signal | Shicheng（XR 选中物自动识别） |
| `anchor:ready:stargaze` | anchor:ready:stargaze | day1.story · d1_stars · L429 `wait_signal anchor:ready:stargaze timeout=8` | D1-08 | wait_signal | Shicheng（S6 PlayerAnchorController：anchor:enter:<名> 请求，anchor:ready:<名> 回答） |
| `player:look_up` | player:look_up | day1.story · d1_stars · L431 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2` | D1-08 | wait_signal | Shicheng |
| `player_awake` | （无参数） | day1.story · d1_bedtime · L512 `wait_signal player_awake timeout=90`<br>reactions.story · react_good_morning · L124 `on=player_awake` | D1-09、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | wait_signal、on= 触发 | Shicheng |
| `anchor:ready:lunch` | anchor:ready:lunch | day2.story · d2_lunch · L277 `wait_signal anchor:ready:lunch timeout=8` | D2-04 | wait_signal | Shicheng（S6 PlayerAnchorController：anchor:enter:<名> 请求，anchor:ready:<名> 回答） |
| `anchor:ready:fireside` | anchor:ready:fireside | day2.story · d2_fireside · L386 `wait_signal anchor:ready:fireside timeout=8` | D2-05 | wait_signal | Shicheng（S6 PlayerAnchorController：anchor:enter:<名> 请求，anchor:ready:<名> 回答） |
| `enter:basement` | enter:basement | ending_b.story · react_endb_cellar_door · L55 `on=enter:basement`<br>ending_b.story · react_endb_cellar_door_again · L64 `on=enter:basement` | Farm Life (captive): two small reactions, Ending B only | on= 触发 | Shicheng（StoryZone 自动发出） |
| `social:done` **新增** | social:done | kuri_social.story · d3_social_find · L113 `wait_signal social:done`<br>kuri_social.story · d3_social_check · L120 `wait_signal social:done`<br>kuri_social.story · d3_social_hold · L124 `wait_signal social:done` | body tasks (started by id from SocialCoordinator; d3.manual is never true, so the director never starts them itself) | wait_signal | Shicheng（找人 / 查看 / 尾随 D3-D 内部） |
| `kuri:hm` **新增** | kuri:hm | kuri_social.story · d3_hm · L133 `on=kuri:hm` | "Hm?" (kuri:hm: detection reached 50). Reaction layer: the routine pauses and resumes by itself. | on= 触发 | Shicheng（NpcState：detection 到 50） |
| `gift:*` | gift:<id> | reactions.story · react_gift · L53 `on=gift:*` | 反应（日常） | on= 触发 | Shicheng（receive 接物） |
| `story:caught` | story:caught | reactions.story · react_caught · L67 `on=story:caught` | 反应（日常） | on= 触发 | Shicheng |
| `bed_refused` | （无参数） | reactions.story · react_bed_refused · L166 `on=bed_refused` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `bed_too_early` | （无参数） | reactions.story · react_bed_early · L172 `on=bed_too_early` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `enter:study` | enter:study | reactions.story · react_study_private · L228 `on=enter:study`<br>reactions.story · react_study_resting · L236 `on=enter:study`<br>day2.story · d2_investigate · L523 `wait_until player.in.study or seen.task_done.safe_opened timeout=90`<br>day2.story · d2_investigate · L524 `if !player.in.study and !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L527 `wait_until player.in.study or seen.task_done.safe_opened`<br>day2.story · d2_spotted · L619 `if player.in.study`<br>reactions.story · react_study_resting · L243 `wait_until !player.in.study timeout=3`<br>reactions.story · react_study_resting · L244 `if player.in.study`<br>reactions.story · react_study_intrude · L250 `when !mode.free and free.active == "d2_afternoon" and player.in.study…`<br>reactions.story · react_study_intrude · L251 `wait_until !player.in.study timeout=3`<br>reactions.story · react_study_intrude · L252 `if player.in.study` | R1: her study before the night investigation (Pacing_Plan 4)、D2-07、D2-08 | on= 触发、条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `exit:study` | exit:study | reactions.story · react_study_left · L258 `on=exit:study` | R1: her study before the night investigation (Pacing_Plan 4) | on= 触发 | Shicheng（StoryZone 自动发出） |
| `item_pickup:study_key` | item_pickup:study_key | day2.story · d2_investigate · L516 `wait_until seen.item_pickup.study_key timeout=90`<br>day2.story · d2_investigate · L517 `if !seen.item_pickup.study_key`<br>day2.story · d2_investigate · L520 `wait_until seen.item_pickup.study_key` | D2-07 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `enter:bedroom` | enter:bedroom | day2.story · d2_spotted · L633 `if player.in.bedroom` | D2-08 | 条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `sleep:start` | sleep:start | reactions.story · react_good_night · L153 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L185 `if !player_asleep`<br>reactions.story · bedtime_drowsy · L187 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L188 `if !player_asleep and !player_in_bed`<br>reactions.story · bedtime_drowsy · L191 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L193 `if !player_asleep` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Shicheng |

### 1.4 其他 / 待定

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `fuse_installed` | （无参数） | d3_main.story · d3_fuse · L28 `on=fuse_installed\|task_done:restore_power` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | 待定（保险丝，队友未交付；暂用面板） |
| `knock:study` | knock:study | day2.story · d2_afternoon · L323 `free_time d2_afternoon from=12 to=18 at=study_room act=rest pose=sit …` | R1 下午自由时间 12:00 → 18:00（Flow，3 游戏分钟/秒，现实 2 分钟） | wait_signal | 待队友（Yunfan R2 g：knock:study，16:00–18:00 敲书房门） |
| `keywatch:done` **新增** | keywatch:done | kuri_social.story · d3_key_hold · L129 `wait_signal keywatch:done` | body tasks (started by id from SocialCoordinator; d3.manual is never true, so the director never starts them itself) | wait_signal | ?（待定） |

## 2. 剧情发出、需要有人订阅的信号

| 信号 | 在哪里发出（.story · task · 行） | 节拍 | 怎么发 | 建议订阅方 |
|---|---|---|---|---|
| `d3:face_angry` **新增** | d3_main.story · d3_chase1_go · L62 `emit d3:face_angry`<br>d3_tea.story · d3_tea_run · L52 `emit d3:face_angry` | front-gate alarm: Chase 1 (D-13)、— | emit（剧情发出） | Shicheng |
| `d3:face_sad` | d3_main.story · d3_basement · L85 `emit d3:face_sad` | basement (D-14/15): after finale:gate_unlocked | emit（剧情发出） | Shicheng |
| `d3:plea_start` **新增** | d3_main.story · d3_basement · L94 `emit d3:plea_start` | basement (D-14/15): after finale:gate_unlocked | emit（剧情发出） | Shicheng |
| `tea:cup_ready` | d3_tea.story · d3_tea_run · L33 `emit tea:cup_ready` | — | emit（剧情发出） | Shicheng |
| `tea:offer` **新增** | d3_tea.story · d3_tea_run · L40 `emit tea:offer` | — | emit（剧情发出） | Shicheng |
| `d3:face_clear` | d3_tea.story · d3_tea_run · L59 `emit d3:face_clear` | — | emit（剧情发出） | Shicheng |
| `wake:start` **新增** | day1.story · intro_wake · L62 `emit wake:start` | D1-01 | emit（剧情发出） | Shicheng |
| `farm_work:start` **新增** | day1.story · d1_field · L236 `emit farm_work:start` | D1-05 | emit（剧情发出） | Shicheng |
| `tea_evening:start` **新增** | day1.story · d1_tea · L308 `emit tea_evening:start` | D1-06 | emit（剧情发出） | Shicheng |
| `gift:tea_cup` | day1.story · d1_tea · L335 `receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must` | D1-06 | receive（接物后自动发出） | Shicheng（receive 接物） |
| `cemetery_talk:start` **新增** | day1.story · d1_graves · L380 `emit cemetery_talk:start` | D1-07 | emit（剧情发出） | Shicheng |
| `anchor:enter:stargaze` | day1.story · d1_stars · L428 `emit anchor:enter:stargaze` | D1-08 | emit（剧情发出） | Shicheng |
| `bgm:stargazing` | day1.story · d1_stars · L432 `emit bgm:stargazing` | D1-08 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `stargaze:start` | day1.story · d1_stars · L434 `emit stargaze:start` | D1-08 | emit（剧情发出） | Shicheng |
| `stargaze:end` | day1.story · d1_stars · L473 `emit stargaze:end` | D1-08 | emit（剧情发出） | Shicheng |
| `day_start:2` **新增** | day2.story · d2_wake · L59 `emit day_start:2` | D2-01 | emit（剧情发出） | Yunfan（订阅；由 Yunfan 决定重置范围） |
| `sheep_care:start` **新增** | day2.story · d2_sheep · L113 `emit sheep_care:start` | D2-02 | emit（剧情发出） | Shicheng |
| `anchor:enter:lunch` | day2.story · d2_lunch · L276 `emit anchor:enter:lunch` | D2-04 | emit（剧情发出） | Shicheng |
| `lunch:seated` **新增** | day2.story · d2_lunch · L279 `emit lunch:seated` | D2-04 | emit（剧情发出） | Shicheng |
| `anchor:release` **新增** | day2.story · d2_lunch · L296 `emit anchor:release`<br>day2.story · d2_fireside · L450 `emit anchor:release` | D2-04、D2-05 | emit（剧情发出） | Shicheng |
| `anchor:enter:fireside` | day2.story · d2_fireside · L385 `emit anchor:enter:fireside` | D2-05 | emit（剧情发出） | Shicheng |
| `bgm:fireside` | day2.story · d2_fireside · L388 `emit bgm:fireside` | D2-05 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `fireside:start` | day2.story · d2_fireside · L390 `emit fireside:start` | D2-05 | emit（剧情发出） | Shicheng |
| `radio:switch` | day2.story · d2_fireside · L394 `emit radio:switch` | D2-05 | emit（剧情发出） | Yunfan（收音机订阅） |
| `fireside:end` | day2.story · d2_leave · L468 `emit fireside:end` | D2-06 | emit（剧情发出） | Shicheng |
| `bed:locked` | day2.story · d2_leave · L471 `emit bed:locked`<br>day2.story · d2_investigate · L498 `emit bed:locked` | D2-06、D2-07 | emit（剧情发出） | Yunfan（床订阅） |
| `sfx:front_door` **新增** | day2.story · d2_investigate · L551 `emit sfx:front_door` | D2-07 | emit（剧情发出） | 待定（音效播放方） |
| `bed:unlocked` | day2.story · d2_return · L578 `emit bed:unlocked` | D2-08 | emit（剧情发出） | Yunfan（床订阅） |
| `story:farm_life_begin` **新增** | ending_b.story · ending_b_house · L38 `emit story:farm_life_begin` | the morning after: two lines, then Farm Life | emit（剧情发出） | Shicheng |
| `social:arrived` **新增** | kuri_social.story · d3_social_find · L112 `emit social:arrived`<br>kuri_social.story · d3_social_check · L119 `emit social:arrived` | body tasks (started by id from SocialCoordinator; d3.manual is never true, so the director never starts them itself) | emit（剧情发出） | Shicheng |
| `bedtime:start` **新增** | reactions.story · bedtime_drowsy · L186 `emit bedtime:start` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `vision:drowsy` | reactions.story · bedtime_drowsy · L190 `emit vision:drowsy` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `sleep:request` | reactions.story · bedtime_drowsy · L194 `emit sleep:request` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |

## 3. 约定

- 参数里的 `<n>` 是地块编号（`plot_1`、`plot_2`…），`<crop>` 是 `carrot` / `tomato`，`<itemId>` 用小写加下划线（`tea_cup`、`hand_mirror`）。
- `item_pickup:<itemId>` / `item_drop:<itemId>`：拿起 / 放下时各发一次（剧情据此维护 `held.<itemId>`）。
- `gift:<itemId>` 由栗子的接物（`receive`）自动发出，队友不需要发。
- `outfit:changed:<key>`（key = work / stargazing / kitchen / sleepwear）：O1，NpcOutfit 真的换了栗子的衣服之后发一次（`outfit <key>`、`free_time … outfit=<key>`（O2，她到达书房后请求）或黑屏阶段换装）；超时 / 已经穿着不发，不记入 `seen.*`，队友不需要发。和旧名 `outfit:work`（玩家穿衣，= `task_done:get_dressed`）无关。
- 床：玩家**每次**抓枕头 Yunfan 发 `player_in_bed:<n>`（n = 当天剧情天数；不带天数的写法也认；连抓连发，Shicheng 1 s 去抖；**没有** `player_out_of_bed`，被拒绝的一次和醒来时由 Shicheng 复位）；能不能睡由 Shicheng 判断；`bed_refused` / `bed_too_early` 由 Shicheng 的 SleepController 发出。
- `task_done:<剧情任务 id>`、`lesson_done:*` 由剧情系统自己发出；室内家务完成用 Yunfan 已在发的名字（`task_done:sweep_dust` 等，见 SignalAliases；我们旧用的 `task_done:indoor_*` 等仍被接受）。
- **新增**（总脉络里还没有的信号，见进度文件的决策记录）：`sfx:front_door`: P1-b：D2-08 远处的开门声（占位音效；总脉络只写了「一个音效」，没有信号名）; `day_start:2`: R1 #008：Day 2 早上剧情发出；由 Yunfan 决定重置哪些环境物品（剧情自己不重置任何物品）; `task_done:harvest`: R1：D2-03 收获的汇总信号（Zijian 的农田，收完即发；可以在自由时间里提前发）; `task_done:cook_soup`: R1 / F2b：D2-04 菜做好了（Yunfan 的 SoupPot 搅拌完成时 TaskTracker 自己发；旧名 cooked:dish 仍被接受）; `served:dish`: R1：D2-04 菜盛好上桌的汇总信号（Yunfan 的厨房；替代 served:plate_1 / plate_2）; `npc:click`: R1 / V0.2 B04：玩家点击栗子（KuriClickTarget；面板也可发），自由时间里算「找到她」，其余时候 react_click 转身看玩家；递茶时点击改发 tea:accepted; `bedtime:start`: R2-P1：Day 1–2 晚安后开始睡前计时（剧情内部，Director 的 BedtimeCurfew 订阅；不需要队友）; `chase:end`: D3-B：追逐结束（抓到、chase stop 或导演中止）; `tea:offer`: D3-C：她左手把杯子递出且邀请台词说完（reaching out；V03-R 起 10 s 计时从这里开始，点击栗子或杯子 = 接茶）; `tea:accepted`: D3-C / V0.2 B04：玩家点击栗子或杯子 = 接茶喝下（面板也可发）；杯子 0.8 s 缩小消失后 drank:tea 与 DeathCoordinator.Die(Tea); `tea:expired`: D3-C：递杯 10 s 未接（面板发也按同一次结算）；之后加糖台词、杯子放在原地、取刀、Tea 追逐; `story:farm_life_begin`: 会话 E / S2：结局 B 晨起两句说完（ending_b_house 最后一步；任务没跑成时由 MenuSceneFlow 补发），Farm Life 开始；目前无人订阅；不会停《夢灯籠》; `farm_work:start`: V03-B：B03 农场劳动音乐开始（day1 d1_field 到达农田后发；StoryBgmController cue farm_work 订阅，Q1：Day 1 起这首稻香一直续播到 stargaze:start（不吃 task_done:d1_field / 迟滞，睡觉丢掉）；Day 2/3 另认任何 tilled/sowed/fertilized/watered/harvested:plot_*，迟滞 45 s，锄一下不重播）; `cemetery_talk:start`: V03-B：B05 墓地谈话音乐开始（day1 d1_graves 到墓地后发；cue graves，task_done:d1_graves 结束）; `lunch:seated`: V03-B：B07 午餐音乐开始（day2 d2_lunch 玩家坐定后发；cue lunch，task_done:d2_lunch 结束）; `wake:start`: P1：起床八音盒开始（day1 intro_wake 开头发；之后每次起床用 player_awake，死亡后的新复制体醒来也一样；cue wake_box，player_out_of_bed / task_done:intro_wake 淡出，40 s 迟滞兜底）; `tea_evening:start`: V1.0：Day 1 傍晚沏茶音乐开始（day1 d1_tea 开头发；cue tea_evening，task_done:d1_tea 结束）; `sheep_care:start`: V1.0：Day 2 打理羊圈音乐开始（day2 d2_sheep 开头发；cue sheep_care，task_done:d2_sheep 结束）; `d3:face_angry`: D3-C：凶狠表情（NpcFaceDriver.Override；红光暂缺）; `d3:plea_start`: V03-R：旧门核心句说完（d3_basement 发出），MainLineCoordinator 开始看玩家是否停留：停留则按 Affection / Anxiety 各补一句（玩家离开即停）; `social:arrived`: D3-D：找人 / 查看走到位（d3_social_find / d3_social_check 发出，SocialCoordinator 接着说话）; `kuri:hm`: D3-D：detection 到 50，她「Hm?」（d3_hm 反应；只在 Day 3+ 正式自由模式由 NpcState 发出）; `anchor:release`: S6：剧情结束这一幕，让玩家站回原位并解锁移动 / 传送（也由结束信号、追逐、睡眠、死亡、场景卸载、看门狗触发）; `social:done`: D3-D：这次找人 / 查看 / 尾随结束（SocialCoordinator 发出，d3_social_* 任务随之结束）; `keywatch:done`: U-B：她看到玩家拿着钥匙的这一次结束（放下 / 被别的事接管；KeyWatchCoordinator 发出，d3_key_hold 任务随之结束）

## 4. 队友真实发出的信号（G，发出者 · 真实）

| 信号 | 发出者 · 真实 | 代码位置（Assets/<发出者>/Scripts/） | 频率 |
|---|---|---|---|
| `tilled:plot_*` | Zijian · 真实 | FarmCareSite.cs:312 | 每次成功翻地 |
| `sowed:plot_*:carrot / sowed:plot_*:tomato` | Zijian · 真实 | FarmCareSite.cs:334 | 每株一次 |
| `watered:plot_*` | Zijian · 真实 | FarmCareSite.cs:322 | 每次成功浇水（干地块） |
| `fertilized:plot_*` | Zijian · 真实 | FarmCareSite.cs:342 | 每次成功施肥 |
| `task_done:harvest` | Zijian · 真实 | FarmCareSite.cs:252 | 每株一次（可连发） |
| `gate_open:front` | Zijian · 真实 | FarmGateLock.cs:34 | 每次加载首次开门一次 |
| `fed:sheep / fed:cow` | Zijian · 真实 | FarmFeedingWalk.cs:39 | 每只每次（一次摇铃连发多条） |
| `milked:cow / sheared:sheep` | Zijian · 真实 | FarmAnimalCare.cs:35 | 每只每天一次 |
| `player_in_bed:*` | Yunfan · 真实 | Bedroom/Bed.cs:43 | 每次抓枕头（连抓连发；无 player_out_of_bed） |
| `task_done:sleep_day1` | Yunfan · 真实 | Bedroom/Bed.cs:46 | 一次（我方不消费） |
| `kettle_filled` | Yunfan · 真实 | Kitchen/Kettle.cs:47 | 一次 |
| `kettle_boiled` | Yunfan · 真实 | Kitchen/Kettle.cs:64 | 一次 |
| `stove_on` | Yunfan · 真实 | Kitchen/StoveBurner.cs:33 | 可重复 |
| `chopped:carrot / chopped:tomato` | Yunfan · 真实 | Kitchen/Ingredient.cs:31 | 每个食材一次 |
| `washed:plate_1 / washed:plate_2` | Yunfan · 真实 | Interaction/Cleanable.cs:82 | 各一次 |
| `served:dish` | Yunfan · 真实 | Interaction/PlaceSpot.cs:39 | 每天一次（日更新后可再发） |
| `radio_on` | Yunfan · 真实 | LivingRoom/Radio.cs:45 | 每次开机 |
| `anomaly:radio_sos` | Yunfan · 真实 | LivingRoom/Radio.cs:66 | 首次开机一次 |
| `candle_lit:candle_1 / candle_lit:candle_2` | Yunfan · 真实 | LivingRoom/Flammable.cs:34 | 各一次 |
| `clue:mirror_card / clue:safe_note` | Yunfan · 真实 | Core/TaskTracker.cs:94 | 一次 |
| `clue:red_book` | Yunfan · 真实 | LivingRoom/SecretPanel.cs:49 | 一次 |
| `anomaly:secret_opened` | Yunfan · 真实 | LivingRoom/SecretPanel.cs:48 | 一次 |
| `light_on:bedroom` | Yunfan · 真实 | Interaction/LightSwitch.cs:23 | 可重复 |
| `item_found:hand_mirror` | Yunfan · 真实 | Interaction/Cleanable.cs:80 | 一次 |
| `item_placed:hand_mirror@fireplace` | Yunfan · 真实 | Interaction/PlaceSpot.cs:39 | 一次 |
| `door_tamper:study_door` | Yunfan · 真实 | Study/KeyLock.cs:63 | 可重复 |
| `task_done:safe_opened` | Yunfan · 真实 | Study/Keypad.cs:53 | 一次 |
| `task_done:sweep_dust / task_done:water_houseplant / task_done:get_dressed` | Yunfan · 真实 | Core/TaskTracker.cs:93 | 日更新后可再发 |
| `task_done:clean_window / task_done:read_list / task_done:bedroom_light` | Yunfan · 真实 | Core/TaskTracker.cs:93 | 一次 |
| `task_done:make_tea / task_done:cook_soup / task_done:wash_dishes / task_done:serve_dish` | Yunfan · 真实 | Core/TaskTracker.cs:93 | 一次（serve_dish 每天一次） |
| `task_done:light_candle / task_done:light_fire / task_done:tune_radio` | Yunfan · 真实 | Core/TaskTracker.cs:93 | 一次（tune_radio = 开机） |
| `task_done:clue_tea_warning / task_done:clue_mirror_note / task_done:clue_diary / task_done:read_map` | Yunfan · 真实 | Core/TaskTracker.cs:93 | 一次 |
| `task_done:restore_power / task_done:get_gate_key` | Yunfan · 真实 | Core/TaskTracker.cs:93 | 一次 |
| `task_done:indoor_day1 / task_done:indoor_day2 / task_done:kitchen_day1 / task_done:clues_all / task_done:escape_ready` | Yunfan · 真实 | Core/TaskTracker.cs:96 | 清单全部完成时（我方不等待） |

已不再发出（剧本不得等待）：`task_done:kitchen_light`、`player_out_of_bed`。
