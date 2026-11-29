# V0.2 → 现有脚本 差异审计（S5，2026-11-25）

来源：`Docs/Imports/V02_Plot_TTS.json`（rows 97 句、changes 68 项，下面按数组顺序记 C01–C68）。对照对象：本次改动**之前**的 `day1/day2/reactions.story`。
裁决依据：`D3/V03_UnifiedPlan.md` §0–§1、S5 任务要点。状态：**改** = 稳定 ID 不变、文字换新；**同** = 文字一致，不动；**新** = 新 ID；**删** = 删除 ID；**S6/S4…** = 归别的会话；**P1** = 本批不做。
rows 里没有 priority 字段，P0/P1 取自 changes；要点里点名的 P1 项（任务板 / 镜子 / 羊名 / 上菜提示 / sunshine 普通词）按要点做。

## 1. rows（97 句）

| 候选 | 现有稳定 ID | 处置 |
|---|---|---|
| M01–M15 | 无 `.story` ID（在 `MenuConfig` 的反应文字里） | **S6 已做**（M01–M03 只留作候选，默认保留旧开场句 "Welcome to FarmSide…"）：新字段在 `MenuConfig`「V0.2 Menu lines」；旧悬停句（含 "Ready, Sunshine?"）不再说出口（`speakHoverLines` 关），M04 在点击时说 |
| G01 | `L_d1_graves_family` | 同 |
| G02 | `L_d1_graves_alone` | 同 |
| G03 | `L_d1_graves_tonight` | 新 |
| G04 | `L_d1_graves_today` | 改（原 "But not today. I'm glad you're here, Sunshine."） |
| G05 | `P_d1_graves_name` | 新（心声）；删 `P_d1_graves_sorry`、`P_d1_graves_here` |
| S00 | `L_d1_stars_follow` | 同 |
| S01 | `L_d1_stars_lie` | 同 |
| S02 | `L_d1_stars_names` | 改 |
| S03–S08 | `L_d1_stars_terrible` / `_light` / `_years` / `_past` / `_distance` / `_here` | 新 ×6 |
| S09 | `L_d1_stars_wonderful` | 新 |
| S10 | `L_d1_stars_glad` | 改（原 "I'm glad you came."） |
| S11 | `L_d1_think_sleepy` | 同 |
| S12 | `L_d1_stars_home` | 同 |
| — | `L_d1_stars_before`、`L_d1_stars_hum`、`P_d1_stars_pretty`、`P_d1_stars_unsure` | 删（S00–S12 里没有；哼唱与 First Step 抢声） |
| L01 | `L_d2_cook_done` | 改；移到 `task_done:cook_soup` 之后（原来在上菜之后） |
| L02 | `L_d2_lunch_sit` | 新（`L_d2_lunch_come` 保留为提醒） |
| L03 | `L_d2_lunch_taste` | 改 |
| L04 | `L_d2_lunch_sweet` | 新 |
| L05 | `L_d2_lunch_two` | 改 |
| L06 | `L_d2_lunch_nice` | 新 |
| L07 | `L_d2_lunch_more` | 改 |
| L08 | `L_d2_lunch_thanks` | 新 |
| L09 | `L_d2_free_intro_pm` | 改（合并，不重复报"去书房"） |
| — | `P_d2_lunch_good`、`P_d2_lunch_glad`、`L_d2_cook_simmer` | 删（simmer 在"菜做好了"之后才说，已不成立） |
| — | "It's quiet without her."（L10） | 全库检索 0 处，无需删除 |
| F01 | `L_d2_fire_evening` | 改 |
| F02 | `L_d2_fire_ask` | 改 |
| F03 | `L_d2_fire_radio` | 改 |
| F04 | `L_d2_radio_notthis` | 改 |
| F05 | `L_d2_talk_warmer` | 新 |
| F06 | `L_d2_talk_nice` | 同 |
| F07 | `L_d2_talk_lunch` | 新 |
| F08 | `L_d2_talk_teatime` | 改。候选写"可选：仅 Day1 喝茶"，Day1 泡茶是必做，所以无条件播；放在 F09 前 |
| F09 | `L_d2_talk_cups` | 改 |
| F10 | `L_d2_talk_didnt` | 新 |
| F11–F14 | `L_d2_talk_deer_1` … `_4` | 新 ×4 |
| F15 | `L_d2_talk_someone` | 改 |
| F16 / F17 | `L_d2_talk_stayed` / `L_d2_talk_hill` | 同 / 同 |
| F18 / F19 | `L_d2_talk_hill_night` / `L_d2_talk_toobig` | 新 / 新 |
| F20 | `L_d2_talk_then_you` | 同 |
| F21 | `L_d2_talk_careful` | 改 |
| F22–F25 | `L_d2_talk_this` / `_forever` / `_sentimental` / `_thanks` | 同 ×4（三句必保留的在内） |
| F26 / F27 | `L_d2_leave_graves` / `L_d2_leave_goodnight` | 同 / 同 |
| — | `L_d2_talk_mirror_mantel`、`_mirror`、`_carrots`、`_planted`、`_lamb`、`_lamb_always`、`_used`、`_strange` | 删（流水账 / 候选里没有） |
| — | `P_d2_fire_metoo`、`_thanks`、`_lonely`、`_what`、`_alright`、`_here` | 删（6 句主观心声） |
| B01 | `L_d1_wake_oh` + `L_d1_wake_morning` | 改：前半同，后半改 "Good morning!"（门口一句、床边一句，合起来即 B01） |
| B02 | `L_d1_wake_intro` | 改；删 `L_d1_wake_blank`、`L_d1_wake_name`、`P_d1_wake_name` |
| B03 | `L_d1_dress_light` | P1 已做：改 |
| B04 / B05 | `L_d1_list_board` / `L_d1_list_help` | 改 / 改 |
| B06 / B07 | `L_d1_mirror_found` / `L_d1_mirror_there` | 改 / 改（B07 变成独立反应）；删 `L_d1_mirror_later` |
| B08 | `P_d1_mirror_card` | P1 已做：新（`d1_mirror_thanks` 之后，清扫未完且卡片未解） |
| B09 | `L_d1_field_sun` | 新；删 `L_d1_chat_weather`（与 B09 句式重复） |
| B10 | `L_d1_fert_sun` | 新（施肥完成后的一句） |
| B11 | `L_d1_sheep` | 改；看向 `Sheep_Clover` / `Sheep_Mallow` |
| B12 | `L_d1_sheep_oops` | 同 |
| B13 | `L_d1_free_clover` | P1 已做：新；`L_d1_free_intro` 缩短，保留"来找我" |
| B14 | `L_d2_wake_morning` | 同（加 `anim waveleft`） |
| B15–B18 | `L_d2_free_intro_am` / `L_d2_sheep_fav` / `L_d2_harvest_bag` / `L_d2_harvest_later` | P1 已做：B15、B16、B18 改；B17 新（"basket" 按场景物体改成 "bag"），删 `P_d2_harvest_bag` |
| B19 | `L_d2_cook_table_skip` | 改（只提示餐垫） |
| B20–B23 | `L_r_think_study_resting` / 敲门 SFX / `L_d2_free_found_pm` / `L_d2_free_invite_pm` | P1 已做：改 ×3 + 16:00 起 `knock:study` 结束休息（信号与音效等 Yunfan 回传）；新提示心声 `P_d2_study_knock`（我拟） |
| B24、B26、B27 | `L_d1_talk_home_air`（新）/ `L_d1_talk_graves_farm`（改）/ `L_d1_talk_stars_night`（改） | P1 已做；B28 与 B24 二选一，不用 |
| B25 | `L_d1_goodnight` | 同 |

## 2. 墓地之前的 Sunshine 称呼（全库检索）

| ID | 何时会播 | 处置 |
|---|---|---|
| `L_d1_lead_wait`（共用领路） | Day1 起 | 改 "Over here! Take your time~" |
| `L_seek_call`（共用找人） | Day1 下午自由时间到点 | 改 "Hello~? Over here!" |
| `L_d1_wake_morning` / `L_d1_wake_name` / `P_d1_wake_name` / `L_d1_mirror_found` | Day1 | 改 / 删 / 删 / 改 |
| `react_*`（早安、晚安、邀请）、`d3_*`、`day2` | 只在 `mode.free` 或 Day2 之后 | 保留 |
| `ending_b.story`：`cellar_1` / `house_1` / `gate` / `cellar_door` | Ending B | 只记录，不改（S2 正在改） |
| `MenuConfig`（"Ready, Sunshine?"、"Welcome back, Sunshine." 等） | 菜单 | S6 |

## 3. changes（68 项）

| 项 | 处置 |
|---|---|
| C01、C02、C05、C07、C66 | 原则，遵守；惯用手只做动作线索 |
| C04、C17、C26–C28、C37、C39、C42–C44、C47（壁炉部分）、C57–C60、C64 | **P0，本批做** |
| C19、C20、C22、C23、C36 | json 为 P1，但要点点名，**本批做** |
| C06、C08、C65 | S7（Fish 字段 / TTS 管线）；本批只写 tone |
| C09–C16、C56 | S6（Menu） |
| C30–C32、C38（座位部分）、C45 | S6（VR 锚点） |
| C38（BGM 部分）、C52 | S4 / S7 |
| C48、C49、C62、C63 | Yunfan（三册书，见 `Handoff_Yunfan.md`） |
| C03、C54、C55 | 人设 / 验收文档，不改脚本；C03 见 §4 |
| C50、C51 | 授权 / 创作原则，不做 |
| C18、C21、C24、C29、C33–C35、C40、C41、C46 | P1 已做。C25（honey 家庭回忆，rows 没给台词）、C53、C61、C67、C68（QA）留 S7 / S8 |

## 4. 冲突与待确认

1. **观星时钟**：候选文档曾写 2 分钟/秒；按决策 1 保持 3。108 s ≈ 324 游戏分 → 约 02:24；`clock flow until=3` 本身就是 03:00 的 clamp，不另加。
2. **S08 起点**：候选 1:11，实现用 1:10，给配音留 1 s 余量（必须在 1:19 前说完）；晚于 1:12.5 就跳过，不压高潮。
3. **哼唱**（仍待定）：`L_d1_stars_hum` 是 Outline 的"童谣旋律第一次出现"。删除后童谣首次出现要改放别处（八音盒？），请确认。
4. **寓言主角**：作者定稿以三册书为准（主角小鹿、#2 刺猬）；Bible、Narrative、Finale、Menu 文档与菜单涂鸦已统一。
5. **B07 与"早放晚放"**：田间之前、Day2 早上到收获前随时触发；再晚（Day2 收获后才放）在壁炉开头补说一次。
6. **L01 时机**：切菜 / 烹饪都已提前做完时，会先说合并句 `L_d2_all_done` 再说 L01，两句都成立。
7. **上菜**：90 s 仍没端上桌就继续吃饭（不卡关），但不再声称"我自己端"。
8. `P_d1_plants_reply`、`P_d2_wake_morning`：作者确认，已删。

## 5. 需你审英文（全部未批准，未生成 TTS）

- Day1：`L_d1_lead_wait`、`L_seek_call`（我拟）、`L_d1_wake_morning`、`L_d1_wake_intro`、`L_d1_list_board`、`L_d1_list_help`、`L_d1_mirror_found`、`L_d1_mirror_there`、`L_d1_sheep`、`L_d1_field_sun`、`L_d1_fert_sun`
- 墓地 / 观星：`L_d1_graves_tonight`、`L_d1_graves_today`、`L_d1_stars_names`、`_terrible`、`_light`、`_years`、`_past`、`_distance`、`_here`、`_wonderful`、`_glad`
- 午餐：`L_d2_cook_done`、`L_d2_cook_wash`（我拟，去掉 "While it cooks"）、`L_d2_cook_table_skip`、`L_d2_lunch_sit`、`_taste`、`_sweet`、`_two`、`_nice`、`_more`、`_thanks`、`L_d2_free_intro_pm`
- 壁炉：`L_d2_fire_evening`、`L_d2_fire_ask`、`L_d2_fire_radio`、`L_d2_radio_notthis`、`L_d2_talk_warmer`、`_lunch`、`_teatime`、`_cups`、`_didnt`、`_deer_1`–`_4`、`_someone`、`_hill_night`、`_toobig`、`_careful`
- P1：`L_d1_dress_light`、`L_d1_free_intro`（缩短）、`L_d1_free_clover`、`L_d1_talk_graves_farm`、`L_d1_talk_stars_night`、`L_d1_talk_home_air`、`L_d2_free_intro_am`、`L_d2_sheep_fav`、`L_d2_harvest_bag`、`L_d2_harvest_later`、`L_d2_free_found_pm`、`L_d2_free_invite_pm`
- 心声（不进 TTS）：`P_d1_graves_name`、`P_d1_mirror_card`、`L_r_think_study_resting`、`P_d2_study_knock`
