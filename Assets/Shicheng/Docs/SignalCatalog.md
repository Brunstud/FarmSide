# 信号清单（Signal Catalog）

> 自动生成：**FarmSide → Tools → Story → Export Signal Catalog**（2026-11-22 23:47）。不要手改；改了 .story 以后重新导出。
> 扫描：d3_main.story、d3_social.story、d3_tea.story、day1.story、day2.story、ending_b.story、reactions.story。信号一律通过 `GameEvents.Raise("…")` 发出（区分大小写）。
> 「怎么等」：`wait_signal` 只认**开始等待之后**发出的信号（G：写了 `seen` 的 `wait_signal … seen` 也认之前发过的）；`条件读 seen/held` 表示剧情读黑板键 `seen.<信号>` / `held.<物品>`，信号早发晚发都算。
> 调试：Play 模式下 **FarmSide → Debug → Story Signal Panel** 可以一键发出这里的每一个信号。

## 1. 需要发给剧情的信号（按建议负责人）

### 1.1 Yunfan（室内交互）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `task_done:restore_power` | task_done:restore_power | d3_main.story · d3_fuse · L28 `on=fuse_installed\|task_done:restore_power` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Yunfan（TaskTracker escape 组） |
| `task_done:get_gate_key` | task_done:get_gate_key | d3_main.story · d3_gate_key · L33 `on=item_pickup:gate_key\|task_done:get_gate_key` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Yunfan（TaskTracker escape 组） |
| `light_on:bedroom` | light_on:bedroom | day1.story · d1_dress · L88 `wait_signal light_on:bedroom\|task_done:get_dressed seen timeout=45 el…`<br>day1.story · d1_light_thanks · L106 `on=light_on:bedroom`<br>day1.story · d1_chores · L134 `if seen.light_on.bedroom` | D1-02、D1-03 | wait_signal、on= 触发、条件读 seen/held | Yunfan |
| `task_done:get_dressed` | task_done:get_dressed | day1.story · d1_dress · L88 `wait_signal light_on:bedroom\|task_done:get_dressed seen timeout=45 el…`<br>day1.story · d1_dress · L89 `if seen.task_done.get_dressed`<br>day1.story · d1_dress · L98 `wait_until seen.task_done.get_dressed timeout=45 else=L_d1_dress_nudg…`<br>day1.story · d1_dress · L99 `wait_until seen.task_done.get_dressed` | D1-02 | wait_signal、条件读 seen/held | Yunfan |
| `task_done:sweep_dust` | task_done:sweep_dust | day1.story · d1_chores · L138 `teach intro=L_d1_sweep_intro act=sweep:8 nudge=L_d1_sweep_nudge wait=…` | D1-03 | wait_signal | Yunfan |
| `task_done:clean_window` | task_done:clean_window | day1.story · d1_chores · L139 `teach intro=L_d1_windows_intro nudge=L_d1_windows_nudge wait=task_don…` | D1-03 | wait_signal | Yunfan |
| `task_done:water_houseplant` | task_done:water_houseplant | day1.story · d1_chores · L141 `teach intro=L_d1_plants_hint wait=task_done:water_houseplant praise=L…`<br>day1.story · d1_tea · L292 `if seen.task_done.water_houseplant` | D1-03、D1-06 | wait_signal、条件读 seen/held | Yunfan |
| `kettle_filled` | （无参数） | day1.story · d1_tea · L304 `teach intro=L_d1_tea_fill nudge=L_d1_tea_nudge_fill wait=kettle_fille…` | D1-06 | wait_signal | Yunfan |
| `stove_on` | （无参数） | day1.story · d1_tea · L305 `teach intro=L_d1_tea_stove nudge=L_d1_tea_nudge_stove wait=stove_on t…` | D1-06 | wait_signal | Yunfan |
| `kettle_boiled` | （无参数） | day1.story · d1_tea · L306 `teach intro=L_d1_tea_boil wait=kettle_boiled timeout=0 all=L_d1_all_d…` | D1-06 | wait_signal | Yunfan |
| `task_done:make_tea` | task_done:make_tea | day1.story · d1_tea · L307 `teach intro=L_d1_tea_pour nudge=L_d1_tea_nudge_pour wait=task_done:ma…` | D1-06 | wait_signal | Yunfan |
| `chopped:carrot` | chopped:carrot | day2.story · d2_lunch · L234 `teach intro=L_d2_cook_chop nudge=L_d2_cook_fridge\|L_d2_cook_nudge_cho…` | D2-04 | wait_signal | Yunfan |
| `chopped:tomato` | chopped:tomato | day2.story · d2_lunch · L234 `teach intro=L_d2_cook_chop nudge=L_d2_cook_fridge\|L_d2_cook_nudge_cho…` | D2-04 | wait_signal | Yunfan |
| `task_done:cook_soup` **新增** | task_done:cook_soup | day2.story · d2_lunch · L237 `teach intro=L_d2_cook_pot\|L_d2_cook_stove\|L_d2_cook_stir nudge=L_d2_c…` | D2-04 | wait_signal | Yunfan |
| `washed:plate_1` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L239 `teach intro=L_d2_cook_wash nudge=L_d2_cook_nudge_wash wait=washed:pla…` | D2-04 | wait_signal | Yunfan |
| `washed:plate_2` | washed:plate_<n>（两个盘子：plate_1、plate_2） | day2.story · d2_lunch · L239 `teach intro=L_d2_cook_wash nudge=L_d2_cook_nudge_wash wait=washed:pla…` | D2-04 | wait_signal | Yunfan |
| `candle_lit:*` | candle_lit:<id> | day2.story · d2_fireside · L336 `teach intro=L_d2_fire_ask nudge=L_d2_fire_nudge_candle wait=candle_li…` | D2-05 | wait_signal | Yunfan |
| `task_done:light_fire` | task_done:light_fire | day2.story · d2_fireside · L337 `teach nudge=L_d2_fire_nudge_fire wait=task_done:light_fire timeout=40…` | D2-05 | wait_signal | Yunfan |
| `radio_on` | （无参数） | day2.story · d2_fireside · L339 `teach intro=L_d2_fire_radio nudge=L_d2_fire_nudge_radio wait=radio_on…` | D2-05 | wait_signal | Yunfan |
| `item_found:hand_mirror` | item_found:hand_mirror | day1.story · d1_hand_mirror · L162 `when d1.chores_started and (seen.item_found.hand_mirror or seen.item_…`<br>day2.story · d2_fireside · L355 `if seen.item_found.hand_mirror` | D1-03、D2-05 | 条件读 seen/held | Yunfan |
| `item_placed:hand_mirror@fireplace` | item_placed:<itemId>@<placeId> | day1.story · d1_hand_mirror · L162 `when d1.chores_started and (seen.item_found.hand_mirror or seen.item_…`<br>day1.story · d1_hand_mirror · L167 `if seen.item_placed.hand_mirror.fireplace`<br>day1.story · d1_hand_mirror · L171 `wait_until seen.item_placed.hand_mirror.fireplace timeout=40`<br>day1.story · d1_hand_mirror · L172 `if !seen.item_placed.hand_mirror.fireplace`<br>day2.story · d2_fireside · L352 `if seen.item_placed.hand_mirror.fireplace` | D1-03、D2-05 | 条件读 seen/held | Yunfan |
| `served:dish` **新增** | served:dish | day2.story · d2_lunch · L242 `if !seen.served.dish`<br>day2.story · d2_lunch · L244 `wait_until seen.served.dish timeout=30 else=L_d2_cook_nudge_table nud…`<br>day2.story · d2_lunch · L245 `if !seen.served.dish` | D2-04 | 条件读 seen/held | Yunfan |
| `clue:mirror_card` | clue:mirror_card | day2.story · d2_leave · L441 `if !seen.clue.mirror_card`<br>day2.story · d2_investigate · L467 `wait_until seen.clue.mirror_card timeout=90`<br>day2.story · d2_investigate · L468 `if !seen.clue.mirror_card`<br>day2.story · d2_investigate · L471 `wait_until seen.clue.mirror_card` | D2-06、D2-07 | 条件读 seen/held | Yunfan |
| `clue:red_book` | clue:red_book | day2.story · d2_investigate · L474 `wait_until seen.clue.red_book timeout=90`<br>day2.story · d2_investigate · L475 `if !seen.clue.red_book`<br>day2.story · d2_investigate · L478 `wait_until seen.clue.red_book` | D2-07 | 条件读 seen/held | Yunfan |
| `task_done:safe_opened` | task_done:safe_opened | day2.story · d2_investigate · L488 `wait_until player.in.study or seen.task_done.safe_opened timeout=90`<br>day2.story · d2_investigate · L489 `if !player.in.study and !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L492 `wait_until player.in.study or seen.task_done.safe_opened`<br>day2.story · d2_investigate · L494 `if !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L499 `wait_until seen.task_done.safe_opened timeout=120`<br>day2.story · d2_investigate · L500 `if !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L503 `wait_until seen.task_done.safe_opened` | D2-07 | 条件读 seen/held | Yunfan |
| `clue:safe_note` | clue:safe_note | day2.story · d2_investigate · L506 `wait_until seen.clue.safe_note timeout=60`<br>day2.story · d2_investigate · L507 `if !seen.clue.safe_note`<br>day2.story · d2_investigate · L510 `wait_until seen.clue.safe_note` | D2-07 | 条件读 seen/held | Yunfan |
| `player_in_bed` | player_in_bed:<n>（n = 当天剧情天数；无天数的写法也认） | day2.story · d2_return · L544 `if player_in_bed`<br>day2.story · d2_spotted · L585 `if player_in_bed`<br>reactions.story · react_good_night · L140 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L173 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L174 `if !player_asleep and !player_in_bed`<br>reactions.story · bedtime_drowsy · L177 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…` | D2-08、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Yunfan（床） |

### 1.2 Zijian（室外 / 农田 / 墓地）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `tilled:plot_*` | tilled:plot_<n> | day1.story · d1_field · L222 `teach intro=L_d1_till nudge=L_d1_till_nudge wait=tilled:plot_* praise…` | D1-05 | wait_signal | Zijian |
| `sowed:plot_*:*` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L224 `teach intro=L_d1_sow nudge=L_d1_sow_nudge wait=sowed:plot_*:* timeout…` | D1-05 | wait_signal | Zijian |
| `fertilized:plot_*` | fertilized:plot_<n> | day1.story · d1_field · L225 `teach intro=L_d1_fert nudge=L_d1_fert_nudge wait=fertilized:plot_* ti…` | D1-05 | wait_signal | Zijian |
| `watered:plot_*` | watered:plot_<n> | day1.story · d1_field · L226 `teach intro=L_d1_water nudge=L_d1_water_nudge wait=watered:plot_* tim…` | D1-05 | wait_signal | Zijian |
| `gate_open:front` | gate_open:front | ending_b.story · react_endb_gate · L60 `on=gate_open:front` | Farm Life (captive): two small reactions, Ending B only | on= 触发 | Zijian（FarmGateLock.cs:34，真实） |
| `sowed:plot_1:carrot` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L230 `if seen.sowed.carrot and seen.sowed.tomato`<br>day2.story · d2_fireside · L359 `if seen.sowed.carrot` | D1-05、D2-05 | 条件读 seen/held | Zijian |
| `sowed:plot_1:tomato` | sowed:plot_<n>:<crop>（crop = carrot / tomato） | day1.story · d1_field · L230 `if seen.sowed.carrot and seen.sowed.tomato` | D1-05 | 条件读 seen/held | Zijian |
| `sheared:sheep` | sheared:sheep | day2.story · d2_sheep · L140 `if seen.sheared.sheep`<br>day2.story · d2_sheep · L145 `wait_until seen.sheared.sheep timeout=30 else=L_d2_shear_nudge nudges…`<br>day2.story · d2_sheep · L146 `if seen.sheared.sheep` | D2-02 | 条件读 seen/held | Zijian |
| `task_done:harvest` **新增** | task_done:harvest | day2.story · d2_harvest · L166 `if seen.task_done.harvest`<br>day2.story · d2_harvest · L183 `wait_until seen.task_done.harvest timeout=30 else=L_d2_harvest_nudge …`<br>day2.story · d2_harvest · L184 `if seen.task_done.harvest`<br>day2.story · d2_fireside · L360 `if seen.task_done.harvest` | D2-03、D2-05 | 条件读 seen/held | Zijian |

### 1.3 Shicheng（剧情、NPC、睡眠系统自己发；列出来方便核对）

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `item_pickup:gate_key` | item_pickup:gate_key | d3_main.story · d3_gate_key · L33 `on=item_pickup:gate_key\|task_done:get_gate_key` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Shicheng（XR 选中物自动识别） |
| `item_pickup:old_door_key` | item_pickup:old_door_key | d3_main.story · d3_old_key · L38 `on=item_pickup:old_door_key` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | Shicheng（XR 选中物自动识别） |
| `chase:end` **新增** | chase:end | d3_main.story · d3_chase1_go · L65 `wait_signal chase:end`<br>d3_tea.story · d3_tea_run · L51 `wait_signal chase:end` | front-gate alarm: Chase 1 (D-13)、— | wait_signal | Shicheng（追逐核心 ChaseTask） |
| `story:finale_enter` | story:finale_enter | d3_main.story · d3_basement · L95 `wait_signal story:finale_enter` | basement (D-14/15): after finale:gate_unlocked | wait_signal | Shicheng |
| `social:done` **新增** | social:done | d3_social.story · d3_social_find · L90 `wait_signal social:done`<br>d3_social.story · d3_social_check · L97 `wait_signal social:done`<br>d3_social.story · d3_social_hold · L101 `wait_signal social:done` | body tasks (started by id from SocialCoordinator; d3.manual is never true, so the director never starts them itself) | wait_signal | Shicheng（找人 / 查看 / 尾随 D3-D 内部） |
| `kuri:hm` **新增** | kuri:hm | d3_social.story · d3_hm · L105 `on=kuri:hm` | "Hm?" (kuri:hm: detection reached 50). Reaction layer: the routine pauses and resumes by itself. | on= 触发 | Shicheng（NpcState：detection 到 50） |
| `tea:accepted` **新增** | tea:accepted | d3_tea.story · d3_tea_run · L39 `wait_signal tea:accepted\|tea:expired` | — | wait_signal | Shicheng（危险茶 D3-C；tea:accepted 的真实来源 = 玩家抓杯子） |
| `tea:expired` **新增** | tea:expired | d3_tea.story · d3_tea_run · L39 `wait_signal tea:accepted\|tea:expired` | — | wait_signal | Shicheng（危险茶 D3-C；tea:accepted 的真实来源 = 玩家抓杯子） |
| `npc:click` **新增** | npc:click | day1.story · d1_afternoon · L247 `free_time d1_afternoon from=14.5 to=17.5 at=sheep_fence act=tend_shee…`<br>day2.story · d2_morning · L84 `free_time d2_morning from=8.5 to=10.5 at=sheep_pen act=feed on_contac…`<br>day2.story · d2_fridge_hint · L273 `on=npc:click`<br>day2.story · d2_afternoon · L288 `free_time d2_afternoon from=12 to=18 at=study_room act=rest pose=sit …`<br>reactions.story · react_click · L76 `on=npc:click` | R1 下午自由时间 14:30 → 17:30（Flow，现实 3 分钟）、R1 上午自由时间 08:30 → 10:30（Flow，3 游戏分钟/秒，现实约 40 秒）、D2-04、R1 下午自由时间 12:00 → 18:00（Flow，3 游戏分钟/秒，现实 2 分钟）、反应（日常） | wait_signal、on= 触发 | Shicheng（KuriClickTarget：XR 点击栗子；递茶时点击 = 接茶喝下） |
| `item_pickup:kettle` | item_pickup:kettle | day1.story · d1_tea · L303 `teach intro=L_d1_tea_kettle nudge=L_d1_tea_nudge_kettle wait=item_pic…` | D1-06 | wait_signal | Shicheng（XR 选中物自动识别） |
| `player:look_up` | player:look_up | day1.story · d1_stars · L373 `wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2` | D1-08 | wait_signal | Shicheng |
| `player_awake` | （无参数） | day1.story · d1_bedtime · L436 `wait_signal player_awake timeout=90`<br>reactions.story · react_good_morning · L112 `on=player_awake` | D1-09、P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | wait_signal、on= 触发 | Shicheng |
| `enter:basement` | enter:basement | ending_b.story · react_endb_cellar_door · L69 `on=enter:basement` | Farm Life (captive): two small reactions, Ending B only | on= 触发 | Shicheng（StoryZone 自动发出） |
| `gift:*` | gift:<id> | reactions.story · react_gift · L53 `on=gift:*` | 反应（日常） | on= 触发 | Shicheng（receive 接物） |
| `story:caught` | story:caught | reactions.story · react_caught · L67 `on=story:caught` | 反应（日常） | on= 触发 | Shicheng |
| `bed_refused` | （无参数） | reactions.story · react_bed_refused · L152 `on=bed_refused` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `bed_too_early` | （无参数） | reactions.story · react_bed_early · L158 `on=bed_too_early` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | on= 触发 | Shicheng |
| `enter:study` | enter:study | reactions.story · react_study_private · L212 `on=enter:study`<br>reactions.story · react_study_resting · L220 `on=enter:study`<br>day2.story · d2_investigate · L488 `wait_until player.in.study or seen.task_done.safe_opened timeout=90`<br>day2.story · d2_investigate · L489 `if !player.in.study and !seen.task_done.safe_opened`<br>day2.story · d2_investigate · L492 `wait_until player.in.study or seen.task_done.safe_opened`<br>day2.story · d2_spotted · L574 `if player.in.study`<br>reactions.story · react_study_resting · L222 `wait_until !player.in.study timeout=3`<br>reactions.story · react_study_resting · L223 `if player.in.study`<br>reactions.story · react_study_intrude · L229 `when !mode.free and free.active == "d2_afternoon" and player.in.study…`<br>reactions.story · react_study_intrude · L230 `wait_until !player.in.study timeout=3`<br>reactions.story · react_study_intrude · L231 `if player.in.study` | R1: her study before the night investigation (Pacing_Plan 4)、D2-07、D2-08 | on= 触发、条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `exit:study` | exit:study | reactions.story · react_study_left · L237 `on=exit:study` | R1: her study before the night investigation (Pacing_Plan 4) | on= 触发 | Shicheng（StoryZone 自动发出） |
| `item_pickup:study_key` | item_pickup:study_key | day2.story · d2_investigate · L481 `wait_until seen.item_pickup.study_key timeout=90`<br>day2.story · d2_investigate · L482 `if !seen.item_pickup.study_key`<br>day2.story · d2_investigate · L485 `wait_until seen.item_pickup.study_key` | D2-07 | 条件读 seen/held | Shicheng（XR 选中物自动识别） |
| `enter:bedroom` | enter:bedroom | day2.story · d2_spotted · L588 `if player.in.bedroom` | D2-08 | 条件读 seen/held | Shicheng（StoryZone 自动发出） |
| `sleep:start` | sleep:start | reactions.story · react_good_night · L140 `when mode.free and activity == "sleep" and !player_asleep and !player…`<br>reactions.story · bedtime_drowsy · L171 `if !player_asleep`<br>reactions.story · bedtime_drowsy · L173 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L174 `if !player_asleep and !player_in_bed`<br>reactions.story · bedtime_drowsy · L177 `wait_until player_asleep or (player_in_bed and !bed_locked) or bedtim…`<br>reactions.story · bedtime_drowsy · L179 `if !player_asleep` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | 条件读 seen/held | Shicheng |

### 1.4 其他 / 待定

| 信号 | 参数格式 | 谁在等（.story · task · 行 · 步骤） | 节拍 | 怎么等 | 建议负责人 |
|---|---|---|---|---|---|
| `fuse_installed` | （无参数） | d3_main.story · d3_fuse · L28 `on=fuse_installed\|task_done:restore_power` | inner voice beats (reactions; formal story Day 3+ only) | on= 触发 | 待定（保险丝，队友未交付；暂用面板） |

## 2. 剧情发出、需要有人订阅的信号

| 信号 | 在哪里发出（.story · task · 行） | 节拍 | 怎么发 | 建议订阅方 |
|---|---|---|---|---|
| `d3:face_angry` **新增** | d3_main.story · d3_chase1_go · L62 `emit d3:face_angry`<br>d3_tea.story · d3_tea_run · L49 `emit d3:face_angry` | front-gate alarm: Chase 1 (D-13)、— | emit（剧情发出） | Shicheng |
| `d3:face_sad` | d3_main.story · d3_basement · L80 `emit d3:face_sad` | basement (D-14/15): after finale:gate_unlocked | emit（剧情发出） | Shicheng |
| `social:arrived` **新增** | d3_social.story · d3_social_find · L89 `emit social:arrived`<br>d3_social.story · d3_social_check · L96 `emit social:arrived` | body tasks (started by id from SocialCoordinator; d3.manual is never true, so the director never starts them itself) | emit（剧情发出） | Shicheng |
| `tea:cup_ready` | d3_tea.story · d3_tea_run · L31 `emit tea:cup_ready` | — | emit（剧情发出） | Shicheng |
| `tea:offer` **新增** | d3_tea.story · d3_tea_run · L36 `emit tea:offer` | — | emit（剧情发出） | Shicheng |
| `d3:face_clear` | d3_tea.story · d3_tea_run · L56 `emit d3:face_clear` | — | emit（剧情发出） | Shicheng |
| `gift:tea_cup` | day1.story · d1_tea · L310 `receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must` | D1-06 | receive（接物后自动发出） | Shicheng（receive 接物） |
| `bgm:stargazing` | day1.story · d1_stars · L374 `emit bgm:stargazing` | D1-08 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `stargaze:start` | day1.story · d1_stars · L376 `emit stargaze:start` | D1-08 | emit（剧情发出） | Shicheng |
| `stargaze:end` | day1.story · d1_stars · L399 `emit stargaze:end` | D1-08 | emit（剧情发出） | Shicheng |
| `day_start:2` **新增** | day2.story · d2_wake · L59 `emit day_start:2` | D2-01 | emit（剧情发出） | Yunfan（订阅；由 Yunfan 决定重置范围） |
| `bgm:fireside` | day2.story · d2_fireside · L341 `emit bgm:fireside` | D2-05 | emit（剧情发出） | Shicheng（Main 的 BGM_Player 订阅） |
| `fireside:start` | day2.story · d2_fireside · L343 `emit fireside:start` | D2-05 | emit（剧情发出） | Shicheng |
| `radio:switch` | day2.story · d2_fireside · L347 `emit radio:switch` | D2-05 | emit（剧情发出） | Yunfan（收音机订阅） |
| `fireside:end` | day2.story · d2_leave · L433 `emit fireside:end` | D2-06 | emit（剧情发出） | Shicheng |
| `bed:locked` | day2.story · d2_leave · L436 `emit bed:locked`<br>day2.story · d2_investigate · L463 `emit bed:locked` | D2-06、D2-07 | emit（剧情发出） | Yunfan（床订阅） |
| `sfx:front_door` **新增** | day2.story · d2_return · L529 `emit sfx:front_door` | D2-08 | emit（剧情发出） | 待定（音效播放方） |
| `bed:unlocked` | day2.story · d2_return · L533 `emit bed:unlocked` | D2-08 | emit（剧情发出） | Yunfan（床订阅） |
| `story:farm_life_begin` **新增** | ending_b.story · ending_b_house · L53 `emit story:farm_life_begin` | the morning after: breakfast, then Farm Life | emit（剧情发出） | Shicheng |
| `bedtime:start` **新增** | reactions.story · bedtime_drowsy · L172 `emit bedtime:start` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `vision:drowsy` | reactions.story · bedtime_drowsy · L176 `emit vision:drowsy` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |
| `sleep:request` | reactions.story · bedtime_drowsy · L180 `emit sleep:request` | P0: daily morning / night (StoryMasterOutline 0.3, 0.4) | emit（剧情发出） | Shicheng |

## 3. 约定

- 参数里的 `<n>` 是地块编号（`plot_1`、`plot_2`…），`<crop>` 是 `carrot` / `tomato`，`<itemId>` 用小写加下划线（`tea_cup`、`hand_mirror`）。
- `item_pickup:<itemId>` / `item_drop:<itemId>`：拿起 / 放下时各发一次（剧情据此维护 `held.<itemId>`）。
- `gift:<itemId>` 由栗子的接物（`receive`）自动发出，队友不需要发。
- 床：玩家**每次**抓枕头 Yunfan 发 `player_in_bed:<n>`（n = 当天剧情天数；不带天数的写法也认；连抓连发，Shicheng 1 s 去抖；**没有** `player_out_of_bed`，被拒绝的一次和醒来时由 Shicheng 复位）；能不能睡由 Shicheng 判断；`bed_refused` / `bed_too_early` 由 Shicheng 的 SleepController 发出。
- `task_done:<剧情任务 id>`、`lesson_done:*` 由剧情系统自己发出；室内家务完成用 Yunfan 已在发的名字（`task_done:sweep_dust` 等，见 SignalAliases；我们旧用的 `task_done:indoor_*` 等仍被接受）。
- **新增**（总脉络里还没有的信号，见进度文件的决策记录）：`sfx:front_door`: P1-b：D2-08 远处的开门声（占位音效；总脉络只写了「一个音效」，没有信号名）; `day_start:2`: R1 #008：Day 2 早上剧情发出；由 Yunfan 决定重置哪些环境物品（剧情自己不重置任何物品）; `task_done:harvest`: R1：D2-03 收获的汇总信号（Zijian 的农田，收完即发；可以在自由时间里提前发）; `task_done:cook_soup`: R1 / F2b：D2-04 菜做好了（Yunfan 的 SoupPot 搅拌完成时 TaskTracker 自己发；旧名 cooked:dish 仍被接受）; `served:dish`: R1：D2-04 菜盛好上桌的汇总信号（Yunfan 的厨房；替代 served:plate_1 / plate_2）; `npc:click`: R1 / V0.2 B04：玩家点击栗子（KuriClickTarget；面板也可发），自由时间里算「找到她」，其余时候 react_click 转身看玩家；递茶时点击改发 tea:accepted; `bedtime:start`: R2-P1：Day 1–2 晚安后开始睡前计时（剧情内部，Director 的 BedtimeCurfew 订阅；不需要队友）; `chase:end`: D3-B：追逐结束（抓到、chase stop 或导演中止）; `tea:offer`: D3-C：她左手把杯子递出（reaching out；10 s 计时开始，点击栗子或杯子 = 接茶）; `tea:accepted`: D3-C / V0.2 B04：玩家点击栗子或杯子 = 接茶喝下（面板也可发）；杯子 0.8 s 缩小消失后 drank:tea 与 DeathCoordinator.Die(Tea); `tea:expired`: D3-C：递杯 10 s 未接（面板发也按同一次结算）；之后加糖台词、杯子放在原地、取刀、Tea 追逐; `story:farm_life_begin`: 会话 E：结局 B 早餐结束（ending_b_house 最后一步），囚禁版 Farm Life 开始；目前无人订阅，供队友 / 音乐接入; `d3:face_angry`: D3-C：凶狠表情（NpcFaceDriver.Override；红光暂缺）; `social:arrived`: D3-D：找人 / 查看走到位（d3_social_find / d3_social_check 发出，SocialCoordinator 接着说话）; `kuri:hm`: D3-D：detection 到 50，她「Hm?」（d3_hm 反应；只在 Day 3+ 正式自由模式由 NpcState 发出）; `social:done`: D3-D：这次找人 / 查看 / 尾随结束（SocialCoordinator 发出，d3_social_* 任务随之结束）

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
