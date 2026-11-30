# V0.5 总回执 (V05_RECEIPT_ALL)

> 汇总来源：`V05_RECEIPT_P0.md`、`V05_RECEIPT_S1.md`、`V05_RECEIPT_S2.md`（`S3` 尚未执行，见末行 `avatars`）。

| # | scene | ids | phase | status | files | audio? | tested? | notes |
|---|---|---|---|---|---|---|---|---|
| 1 | Menu 首次欢迎 | L_menu_m01_hello L_menu_m02_goods L_menu_m03_inside | P1+P2 | done | menu.story, MenuConfig.cs, MenuLineBook.cs, MenuLogic.cs, P2MenuTests.cs | yes (`m01` changed; `m02`/`m03` keep) | tested (static/unit, Unity pending) | 默认三句欢迎，右手挥手，含 FarmSide 不含 Sunshine；退役 `L_menu_welcome_initial` |
| 2 | Day1 客厅植物 | L_d1_plants_talk | P1 | done | day1.story | yes (T3) | static QA ok | 补丁已应用 |
| 3 | Day1 播种教学 | L_d1_sow | P1 | done | day1.story | yes (T4) | static QA ok | 同步微调 `L_d1_sow_nudge` 适配单作物播种 |
| 4 | Day1 浇水教学 | L_d1_water | P1 | done | day1.story | no (keep) | static QA ok | 保护措辞 "that counts" 未改 |
| 5 | Day1 蜂蜜 | L_d1_tea_honey | P1 | done | day1.story | yes (T3) | static QA + exporter ok | 句中表情 `joy→shy`，Fish 导出剥离全部标签 |
| 6 | Day1 换装 | L_d1_outfit_ask | P1 | done | day1.story | yes (T1) | static QA ok | 补丁已应用 |
| 7 | Day1 Sora 墓 | L_d1_graves_sora | P1 | done | day1.story | yes (T1) | static QA ok | 补丁已应用 |
| 8 | Day1 前往观星 | L_d1_talk_stars_hope | P1 | done | day1.story | yes (T1) | static QA ok | 补丁已应用 |
| 9 | Day1 星星命名 | L_d1_stars_terrible | P1+P3 | done | day1.story | yes (T1) | static QA + exporter ok | 句中表情 `fun→shy`；核实约 0:18 触发，不压 1:19–1:33 间奏 |
| 10 | Day2 早晨换衣 | L_d2_wake_clothes | P1+P4 | done | day2.story | yes (T3) | static QA ok, Unity pending | 仅当日未 `task_done:get_dressed`（`!d2.dressed`）时播放，已换衣静默跳过 |
| 11 | Day2 羊圈 | L_d2_sheep_easy | P1 | done | day2.story | no (keep) | static QA ok | 保护措辞 "they never wander off" 未改 |
| 12 | Day2 壁炉 V4 | d2_fireside（整段） | P3 | done | day2.story, V05_RETIRED_LINES.md | yes (T1, 16 lines incl. 5 new) | static QA ok (no Sora) | 替换 V4 全部 16 句，退役 10 条旧壁炉台词 |
| 13 | Day3 主动找到玩家 | L_d3_chat_c_1 | P1 | done | kuri_social.story | yes (T2) | static QA ok | 补丁已应用 |
| 14 | Day3 亲密陪伴 | L_d3_chat_c_5 | P1 | done | kuri_social.story | yes (T2) | static QA ok | 补丁已应用 |
| 15 | Day3 小清单 | L_d3_chat_c_4 | P1 | done | kuri_social.story | no (keep) | static QA ok | 保护台词未改 |
| 16 | Day3 低 Control 请求 | L_d3_check_req_1_zone L_d3_check_req_1_item | P1+P4 | done | kuri_social.story, SocialLogic.cs, SocialCoordinator.cs, S2LogicTests.cs | yes (T2, 2 new) | tested (unit + static QA) | 按禁区/持可疑物分流，未知回落 zone；退役旧 `L_d3_check_req_1` |
| 17 | Day3 Control 升级 | L_d3_check_rem_2 L_d3_check_rem_2_high | P1+P4 | done | kuri_social.story, SocialLogic.cs, SocialCoordinator.cs, S2LogicTests.cs | yes (T2, 1 changed + 1 new) | tested (unit + static QA) | 阈值入 `SocialSettings`（40–59 vs ≥60 且重复违规），Control 范围 0–100 |
| 18 | Day3 放下钥匙 | L_d3_key_release | P1 | done | kuri_social.story | yes (T2) | static QA + exporter ok | 句中表情 `neutral→joy` |
| 19 | Day3 尾随露馅 | L_d3_cover_3 | P1+P4 | done | kuri_social.story, SocialLogic.cs, SocialCoordinator.cs | yes (T2) | static QA + exporter ok, Unity pending | 句中表情 `surprised→fun`；被抓先停顿 `coverHoldSeconds=0.5s` `surprised`，Ending B 不尾随 |
| 20 | Day3 随机检查玩笑 | L_d3_chat_f_5 | P1 | done | kuri_social.story | no (keep) | static QA ok | 保护台词未改 |
| 21 | Day3 提醒休息 | L_d3_chat_f_6 | P1 | done | kuri_social.story | yes (T2) | static QA ok | 补丁已应用 |
| 22 | Day3 提供帮助 | L_d3_chat_f_3 | P1 | done | kuri_social.story | yes (T2) | static QA ok | 补丁已应用 |
| 23 | Day3 邀请看羊 | L_d3_chat_f_4 | P1 | done | kuri_social.story | yes (T2) | static QA ok | 补丁已应用 |
| 24 | Day3 收获委托 | L_d3_post_harvest_2 | P1 | done | kuri_social.story | yes (T2) | static QA ok | 补丁已应用（另含 patch 中 `dish/sweep/till_2`、`check_ok_3`） |
| 25 | Day3 危险茶邀请 | L_d3_tea_offer | P1+P4 | done | d3_tea.story (verified MainLine.cs) | yes (T2) | verified | `say L_d3_tea_offer` 说完后才 `emit tea:offer`；实际超时常数 `DefaultOfferSeconds = 10f`（未改） |
| 26 | Chase 低 Anxiety | L_d3_shout_0_2 | P1+P4 | done | d3_main.story (verified ChaseShouts.cs/MainLine.cs) | yes (T1) | verified | `ChaseShoutRules.NeedsSight(0,2)` + `Sees(state, SeesPlayerRaw)` 门控正确 |
| 27 | Chase 高 Anxiety | L_d3_shout_2_3 | P1+P4 | done | d3_main.story (verified ChaseShouts.cs/MainLine.cs) | yes (T1) | verified | `NeedsSight(2,3)` 门控正确 |
| 28 | 旧门 高 Affection | L_d3_base_aff_high | P1+P4 | done | d3_main.story (verified MainLine.cs/MainLineCoordinator.cs) | yes (T1) | verified | `OldDoorPlea` 核心句后至多 1 条 Affection + 1 条 Anxiety，走开即停；`warp basement_entrance onlyUnseen=true` 先移再 `release` 收刀 |
| 29 | 旧门 高 Anxiety | L_d3_base_anx_high | P1+P4 | done | d3_main.story (verified MainLine.cs/MainLineCoordinator.cs) | yes (T1) | verified | 同 #28 核实通过 |
| 30 | Ending B Forever | L_endb_forever | P1+P4 | done | ending_b.story (verified MenuSceneFlow.Endings.cs) | yes (T1, tone_only) | verified | 保护文本 "Forever."；确认在 `welcome_3` 后停 `ForeverPauseSeconds=1f` 独播再进封门/字幕，音乐同步未动 |
| 31 | Chase 中 Anxiety | L_d3_shout_1_3 | P1+P4 | done | d3_main.story (verified ChaseShouts.cs/MainLine.cs) | yes (T1) | verified | 失视时可播呼叫，文本不含位置/again |
| 32 | Chase 低 Anxiety 担忧 | L_d3_shout_0_3 | P1+P4 | done | d3_main.story (verified ChaseShouts.cs/MainLine.cs) | yes (T1) | verified | 失视时可播呼叫 |
| 33 | Ending A 返 Menu | L_menu_m14_ending_welcome_1 (L_menu_m15 retired) | P1+P2 | done | menu.story, MenuConfig.cs, MenuLineBook.cs, MenuLogic.cs, P2MenuTests.cs | yes (T1, `m14` changed; `m15` retired) | tested (unit + exporter + static QA) | 仅播 `m14`（`surprised→joy`），不再串联 `revealed` 与 `m15`；退役 `L_menu_m15_ending_welcome_2` |
| 34 | Ending A Credits 恐怖玩笑 | L_menu_m07_credits_cleared_1 L_menu_m08_credits_cleared_2 | P2 | done | menu.story, MenuLogic.cs, P2MenuTests.cs | no (keep) | tested (unit) | 保护笑话对保留，仅通关后播放 |
| 35 | 旧门 普通 Affection | L_d3_base_aff_other | P1+P4 | done | d3_main.story (verified MainLine.cs) | yes (T1) | verified | 核实通过 |
| 36 | 旧门 低 Anxiety | L_d3_base_anx_low | P1+P4 | done | d3_main.story (verified MainLine.cs) | yes (T1) | verified | 核实通过 |
| click | 点击栗子回应 (P5) | （复用既有提示/委派/busy/社交池，无新配音） | P5 | done | ClickReply.cs, Steps.cs, KuriClickTarget.cs, SocialCoordinator.cs, reactions.story, S2LogicTests.cs | no | tested (unit), Unity pending | 优先级：主线 nudge 提示 > Day3+ 委派 > `react_click_busy`（90s）> 社交池；受保护场景与 8s 连点仅转身注视；保留 `d2_fridge_hint` |
| avatars | 前任模型与性别池 (P6) | — | P6 (S3) | pending | — | no | not tested | S3 尚未执行，待单独会话实现 |
| gaze | 观星/壁炉动态视线 (P3 B) | — | P3 | partly | day1.story, day2.story | no | static QA ok, Unity pending | 已加 `fireplace`/`player`/`none` 动态 `look`；`sky`/`radio`/`bookshelf` 缺场景点位，已留 `TODO(gaze)` |

## 与旧设计的冲突（均按 V0.5 胜出处理）
- **菜单欢迎流**：旧设计 Initial 播单句 `L_menu_welcome_initial`、Ending A 返回串联 `m14`+`m15`+`revealed` → 已改为 Initial 播 `m01–m03`，Ending A 返回仅播 `m14`，旧 ID 已退役。
- **壁炉对话**：旧 `d2_fireside` 10 条旧台词已被 V4 16 句替换并退役，全程不提 Sora。
- **Day3 检查请求/提醒**：旧 `SocialCoordinator` 硬编码 `Control >= 40` 且无禁区/物品分流 → 已拆 `L_d3_check_req_1_zone`/`_item`（退役旧 `L_d3_check_req_1`）并将阈值迁入 `SocialSettings`。
- **退役台词**：共 13 条已记录于 `Assets/Shicheng/Docs/V05/V05_RETIRED_LINES.md`（音频未删），并在 `Assets/Shicheng/Docs/V05/V05_changed_ids.csv` 标为 `retired-unused`。

## 作者必须在 Unity 中完成的操作（合并去重）
1. **导出与校验**：运行菜单 `FarmSide > Tools > Build > Story > Export Inline Lines To CSV`（刷新 `lines.csv` / 导出表并清除已退役 ID），再运行 `Validate All Scripts` 与全部 EditMode 测试（`S2LogicTests`、`P2MenuTests`、`D3DSocialTests`、`FlowLintTests` 等）。
2. **清理临时备份**：确认无误后删除 `Assets/Shicheng/Story/Data/Scripts/` 下 S1 补丁脚本生成的 `.v05bak~` 备份文件。
3. **Inspector 核对**：核对 `MenuConfig.asset`（`firstWelcome`、`endingAWelcome`）与 `NpcStatsConfig.asset`（`social` 下新增的 `remindControl=40`、`remindHighControl=60`、`repeatedViolationChecks=2`、`coverHoldSeconds=0.5`）。
4. **场景点位（可选）**：如需启用完整视线切换，在场景与 `StoryPoints.md` 中补充 `sky`、`radio`、`bookshelf` 点位并取消 `day1.story`/`day2.story` 中的 `TODO(gaze)` 注释。
5. **实机体验验证**：
   - Menu 首次欢迎三句与 Ending A 返回单句 `m14` 预览。
   - Day 2 早晨提前换好工作服跳过 `L_d2_wake_clothes`。
   - Day 3 禁区/持可疑物检查分流、Control≥60 重复违规触发 `L_d3_check_rem_2_high`、尾随被抓 0.5s 表情停顿。
   - VR（poke/ray）与 Editor 点击栗子：验证四级优先级、8s 连点静默、不打断危险茶/刀追/观星/壁炉、Day 2 切菜 `d2_fridge_hint` 正常。
6. **配音清单**：按 `Assets/Shicheng/Docs/V05/V05_changed_ids.csv`（`needs_audio=yes`，按 Tier 1→4 优先级）安排后续配音。
