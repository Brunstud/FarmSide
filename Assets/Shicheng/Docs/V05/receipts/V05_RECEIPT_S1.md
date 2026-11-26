# V0.5 S1 回执

## 变更文件
- 剧本：`day1.story`, `day2.story`, `kuri_social.story`, `menu.story`, `d3_tea.story`, `d3_main.story`, `ending_b.story`
- 代码与测试：`MenuConfig.cs`, `MenuLineBook.cs`, `MenuLogic.cs`, `P2MenuTests.cs`
- 文档：`Docs/V05/V05_RETIRED_LINES.md`, `Docs/V05/receipts/V05_RECEIPT_S1.md`

## 完成项
- **Part 1**：`apply_lines_patch.py` 应用 28 条（DRIFT/MISSING/MULTIPLE 均为 0）；确认 `ResponseParser`/`NpcLinePlayer` 已支持句中 `[tag]` 且 `TtsScript.CleanText` 会剥离全部标签，已为 5 条 `MULTI_FACE` 台词（`L_d1_tea_honey`, `L_d1_stars_terrible`, `L_d3_key_release`, `L_d3_cover_3`, `L_menu_m14_ending_welcome_1`）及 `L_d2_talk_lunch` 在句界插入第二表情；微调 `L_d1_sow_nudge` 适配单作物播种（`sowed:plot_*:*`）。
- **Part 2**：Initial 菜单默认启用 `L_menu_m01_hello`（含 FarmSide，不含 Sunshine）→ `m02_goods` → `m03_inside`（右手挥手）；Ending A 返回仅播 `L_menu_m14_ending_welcome_1`，不再串联 `L_menu_welcome_revealed`；保留 `L_menu_m07/m08` 仅通关后播放；新增 `MenuLogic.WelcomeLineIds` 及 `P2MenuTests` 纯逻辑单测。
- **Part 3**：`d2_fireside` 替换为 V4 全部 16 句（含 5 条新 ID）；移除并记录 12 条退役台词到 `V05_RETIRED_LINES.md`（音频未删）；在 `day1.story` 观星与 `day2.story` 壁炉添加动态 `look`（`fireplace`/`player`/`none`）；核实 `L_d1_stars_terrible` 在 `song.time >= 18`（约 0:18）触发，不压 1:19–1:33 间奏。

## 需要作者在 Unity 手动处理
1. 运行菜单：`FarmSide > Tools > Build > Story > Export Inline Lines To CSV`，再运行 `Validate All Scripts` 与 EditMode 测试（含 `P2MenuTests`、`FlowLintTests`）。
2. 若需使用对应视线目标，在场景与 `StoryPoints.md` 中补充 `sky`、`radio`、`bookshelf` 三个点位后取消脚本中的 `TODO(gaze)` 注释。
3. 在 Inspector 中核对 `MenuConfig.asset`（`firstWelcome` 与 `endingAWelcome`，C# 已兜底旧资产序列化值）并在菜单预览实机效果。

## 风险
- 本会话未启动 Unity Editor 编译与跑测试，C#/单测与脚本校验结果需在 Unity 内运行确认；`apply_lines_patch.py` 生成的 `.v05bak~` 备份暂留于 `Scripts/` 目录。
