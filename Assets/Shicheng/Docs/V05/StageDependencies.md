# 阶段依赖清单

每节从指定阶段进入。表中列出之前阶段能写入、而本阶段、后续任务或并行反应会读取的键。脚本变量来自 set；seen / held 来自真实交互、任务完成或实际发出的信号。玩家也可能在自由活动中提前完成交互。定位列给出脚本行号。

近似跳转重建主线变量。勾选“假设已发生”只在条件读取时采用列出的假设，下一次跳转或载入会清除它们；正式记录和存档仍反映实际交互。有效快照整份载入。

## intro_wake · 醒来 08:30

可选假设（默认关）　无跨阶段布尔记录。

未发现读取被跳过阶段写入键的任务。

## d1_dress · 开灯（可选）、换工作服（必须）

现场需要 衣柜。

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_dress（day1.story 第 91 行） | `d1.wake` | intro_wake | 直接进入，跳过入口条件。 |

## d1_chores · 室内清扫 09:30（不示范，口头说明）

现场需要 扫尘与擦窗工具。

可选假设（默认关）　seen.light_on.bedroom。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_chores（day1.story 第 135 行） | `d1.dressed` | d1_dress | 直接进入，跳过入口条件。 |
| d1_chores（day1.story 第 142 行） | `seen.light_on.bedroom` | d1_dress、d1_light_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_walk · 领路去田里 12:30（故意走错到羊圈）

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、seen.task_done.water_houseplant。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_walk（day1.story 第 200 行） | `d1.chores_done` | d1_chores | 直接进入，跳过入口条件。 |
| d1_tea（day1.story 第 320 行） | `seen.task_done.water_houseplant` | d1_chores | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_field · 田间教学 13:00（不示范）

现场需要 农田与种子。

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、seen.task_done.water_houseplant。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_field（day1.story 第 235 行） | `d1.walk_done` | d1_walk | 直接进入，跳过入口条件。 |
| d1_tea（day1.story 第 320 行） | `seen.task_done.water_houseplant` | d1_chores | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_afternoon · 下午自由时间 14:30 → 17:30（Flow，现实 3 分钟）

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both、seen.task_done.water_houseplant。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_afternoon（day1.story 第 265 行） | `d1.field_done` | d1_field | 直接进入，跳过入口条件。 |
| d1_tea（day1.story 第 320 行） | `seen.task_done.water_houseplant` | d1_chores | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_tea · 泡茶 17:30（一步一步教；情感反转）

现场需要 茶壶、炉与杯子。

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.found_d1、did.sow_both、seen.task_done.water_houseplant。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_tea（day1.story 第 307 行） | `d1.afternoon_done` | d1_afternoon | 直接进入，跳过入口条件。 |
| d1_tea（day1.story 第 314 行） | `did.found_d1` | d1_afternoon_found | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d1_tea（day1.story 第 320 行） | `seen.task_done.water_houseplant` | d1_chores | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_graves · 扫墓 19:30【墓地待补充】（允许长时间沉默）

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_graves（day1.story 第 372 行） | `d1.tea_done` | d1_tea | 直接进入，跳过入口条件。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_stars · 看星星 21:00 ⭐ 剧情大高峰

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_stars（day1.story 第 429 行） | `d1.graves_done` | d1_graves | 直接进入，跳过入口条件。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_goodnight · 晚安

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_goodnight（day1.story 第 514 行） | `d1.stars_done` | d1_stars | 直接进入，跳过入口条件。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d1_bedtime · 就寝

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d1_bedtime（day1.story 第 533 行） | `d1.goodnight` | d1_goodnight | 直接进入，跳过入口条件。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_wake · 早安 08:30

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_player_dressed（day2.story 第 57 行） | `d1.done` | d1_bedtime | 反应或日常分支可能不触发；按需完成对应交互。 |
| d2_wake（day2.story 第 61 行） | `d1.done` | d1_bedtime | 直接进入，跳过入口条件。 |
| d2_wake（day2.story 第 62 行） | `day` | d1_bedtime | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 370 行） | `day` | d1_bedtime | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_morning · 上午自由时间 08:30 → 10:30（Flow，3 游戏分钟/秒，现实约 40 秒）

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_morning（day2.story 第 96 行） | `d2.wake` | d2_wake | 直接进入，跳过入口条件。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 370 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_sheep · 小羊 10:30【养殖区待补充】

现场需要 羊圈与羊。

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.found_d2_am、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_sheep（day2.story 第 121 行） | `d2.morning_done` | d2_morning | 直接进入，跳过入口条件。 |
| d2_sheep（day2.story 第 127 行） | `did.found_d2_am` | d2_morning_found | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 370 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_harvest · 收获 11:00

现场需要 熟作物（未熟有超时兜底）。

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked、did.sow_both。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_harvest（day2.story 第 188 行） | `d2.sheep_done` | d2_sheep | 直接进入，跳过入口条件。 |
| d2_harvest（day2.story 第 201 行） | `did.sow_both` | d1_field | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 370 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_lunch · 做饭、吃饭 11:30 → 12:00（口头一步一步指导，不示范）

现场需要 胡萝卜、番茄、两只盘子。

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_lunch（day2.story 第 253 行） | `d2.harvest_done` | d2_harvest | 直接进入，跳过入口条件。 |
| d2_fireside（day2.story 第 370 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_afternoon · 下午自由时间 12:00 → 18:00（Flow，3 游戏分钟/秒，现实 2 分钟）

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_afternoon（day2.story 第 329 行） | `d2.lunch_done` | d2_lunch | 直接进入，跳过入口条件。 |
| d2_fireside（day2.story 第 370 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_fireside · 壁炉长谈 18:00 ⭐⭐ 全篇最大的高峰

现场需要 柴火与收音机。

可选假设（默认关）　d1.mirror_done、d1.mirror_thanked。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_fireside（day2.story 第 369 行） | `d2.afternoon_done` | d2_afternoon | 直接进入，跳过入口条件。 |
| d2_fireside（day2.story 第 370 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_done` | d1_hand_mirror | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_fireside（day2.story 第 383 行） | `d1.mirror_thanked` | d1_mirror_thanks | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |

## d2_leave · 她离开 22:00

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_leave（day2.story 第 468 行） | `d2.fireside_done` | d2_fireside | 直接进入，跳过入口条件。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake、d2_fireside | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake、d2_fireside | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.fireside_done` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.study_blocked` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |

## d2_investigate · 深夜调查（玩家独立行动；Fixed，每推进一步跳一次时间）

现场需要 镜卡、红书、书房钥匙、保险箱。

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_investigate（day2.story 第 500 行） | `d2.left` | d2_leave | 直接进入，跳过入口条件。 |
| d2_investigate（day2.story 第 501 行） | `day` | d1_bedtime、d2_wake、d2_fireside | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake、d2_fireside | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| react_bed_refused（reactions.story 第 171 行） | `bed_locked` | d2_leave | 反应或日常分支可能不触发；按需完成对应交互。 |
| bedtime_drowsy（reactions.story 第 192 行） | `bed_locked` | d2_leave | 主线推进值按阶段恢复；可核对 when 或等待条件。 |
| react_study_private（reactions.story 第 233 行） | `d2.fireside_done` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.study_blocked` | d2_fireside、d2_leave | 反应或日常分支可能不触发；按需完成对应交互。 |

## d2_return · 她回来（00:10）

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| d2_return（day2.story 第 583 行） | `d2.note_read` | d2_investigate | 直接进入，跳过入口条件。 |
| d2_return（day2.story 第 584 行） | `day` | d1_bedtime、d2_wake、d2_fireside、d2_investigate | 影响分支、提示或限时等待；可继续流程，按需补做交互。 |
| react_bed_refused（reactions.story 第 171 行） | `bed_locked` | d2_leave、d2_investigate | 反应或日常分支可能不触发；按需完成对应交互。 |
| bedtime_drowsy（reactions.story 第 192 行） | `bed_locked` | d2_leave、d2_investigate | 主线推进值按阶段恢复；可核对 when 或等待条件。 |
| react_study_private（reactions.story 第 233 行） | `d2.fireside_done` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.study_blocked` | d2_fireside、d2_leave、d2_investigate | 反应或日常分支可能不触发；按需完成对应交互。 |

## d3_new · 新的一天

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| react_bed_refused（reactions.story 第 171 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 反应或日常分支可能不触发；按需完成对应交互。 |
| bedtime_drowsy（reactions.story 第 192 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 主线推进值按阶段恢复；可核对 when 或等待条件。 |
| react_study_private（reactions.story 第 233 行） | `d2.fireside_done` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.study_blocked` | d2_fireside、d2_leave、d2_investigate | 反应或日常分支可能不触发；按需完成对应交互。 |

## d3_tea · 危险茶

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| react_bed_refused（reactions.story 第 171 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 反应或日常分支可能不触发；按需完成对应交互。 |
| bedtime_drowsy（reactions.story 第 192 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 主线推进值按阶段恢复；可核对 when 或等待条件。 |
| react_study_private（reactions.story 第 233 行） | `d2.fireside_done` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.study_blocked` | d2_fireside、d2_leave、d2_investigate | 反应或日常分支可能不触发；按需完成对应交互。 |

## d3_gate · 开正门→追逐战1

现场需要 正门钥匙。

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| react_bed_refused（reactions.story 第 171 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 反应或日常分支可能不触发；按需完成对应交互。 |
| bedtime_drowsy（reactions.story 第 192 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 主线推进值按阶段恢复；可核对 when 或等待条件。 |
| react_study_private（reactions.story 第 233 行） | `d2.fireside_done` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.study_blocked` | d2_fireside、d2_leave、d2_investigate | 反应或日常分支可能不触发；按需完成对应交互。 |

## d3_finale · 终局入口

现场需要 手电与终局入口。

可选假设（默认关）　无跨阶段布尔记录。

| 下游任务与位置 | 读取键 | 之前的写入或交互 | 缺失时的影响与处理 |
|---|---|---|---|
| react_bed_refused（reactions.story 第 171 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 反应或日常分支可能不触发；按需完成对应交互。 |
| bedtime_drowsy（reactions.story 第 192 行） | `bed_locked` | d2_leave、d2_investigate、d2_return | 主线推进值按阶段恢复；可核对 when 或等待条件。 |
| react_study_private（reactions.story 第 233 行） | `d2.fireside_done` | d2_fireside | 反应或日常分支可能不触发；按需完成对应交互。 |
| react_study_private（reactions.story 第 233 行） | `d2.study_blocked` | d2_fireside、d2_leave、d2_investigate | 反应或日常分支可能不触发；按需完成对应交互。 |

## 现场阻塞与兜底

换衣等衣柜；清扫必须扫尘、擦窗；田间必须播种；泡茶需要壶、炉和交茶。收获缺熟作物约 90 秒后继续。午饭必须切胡萝卜与番茄、做汤、洗两只盘子，冰箱食材可用。壁炉必须点火、开收音机。调查必须读镜卡、红书、取得书房钥匙、进入书房并打开保险箱；纸条未读有超时兜底。优先完成真实交互，缺实物时修复场景布置或直接进入下一阶段。正门与终局分别使用场内现有钥匙和手电。
