# V0.5 S2 回执

## 变更文件
- 剧本：`day2.story`, `kuri_social.story`, `reactions.story`
- 代码与测试：`SocialLogic.cs`, `SocialCoordinator.cs`, `ClickReply.cs`, `Steps.cs`, `KuriClickTarget.cs`, `S2LogicTests.cs`
- 文档与工具：`V05_RETIRED_LINES.md`, `V05_changed_ids.csv`, `tools/static_qa.py`, `tools/gen_changed_ids.py`, `receipts/V05_RECEIPT_S2.md`, `receipts/V05_RECEIPT_ALL.md`

## 完成项
- **Part 1（社交/追逐/旧门逻辑）**：确认 Control 真实范围为 `0–100`（阈值已入 `SocialSettings`：`remindControl=40`, `remindHighControl=60`, `repeatedViolationChecks=2`, `coverHoldSeconds=0.5`）。#10 用 `d2.dressed` 监听当日 `task_done:get_dressed` 门控 `L_d2_wake_clothes`；#16 拆分 `L_d3_check_req_1_zone`/`_item`（未知回落 zone）并退役旧 ID；#17 实现 40–59 vs ≥60 重复违规分档；#19 尾随被抓先停顿 `0.5s` `surprised` 表情再播问候（Ending B 不尾随）；#25 确认 `L_d3_tea_offer` 说完后才 `emit tea:offer`，超时常数为 `MainLine.DefaultOfferSeconds = 10f`（未改）；#26–#32 核实均正确（可见性喊话门控 `ChaseShoutRules.Sees`、旧门核心句+至多 1 条 Affection+1 条 Anxiety 且走开即停、`warp basement_entrance onlyUnseen=true` 先移动再 `release` 收刀）；#30 确认 `L_endb_forever` 停顿 `ForeverPauseSeconds=1f` 后独播再进封门/字幕。
- **Part 2（点击栗子必有回应）**：排查 `KuriClickTarget` 链路正常（XR ray/poke 均发 `npc:click`），原因为 `react_click` 仅转身看 1.5s 且未接提示/委派/闲聊池。已新增 `ClickReplyPlanner`/`ClickHints`，按「主线当前步骤 nudge 提示 > Day3+ 未完成委派 > `react_click_busy`（保留在 `react_click` 前、90s 冷却）> 既有社交池随机」回应；危险茶/刀追/观星音乐锁/壁炉表演与 8s 连点冷却仅转身注视；保留 Day1–2 既有流（如 `d2_fridge_hint`）。
- **Part 3（导出校验与静态 QA）**：确认 `TtsScript.CleanText`/`S2Text` 剥离 5 条混合表情句中全部 `[face]` 标签并保留 `tone=`；生成 `V05_changed_ids.csv`；`static_qa.py` 0 失败；Roslyn 编译 `Core` 0 错，Mono 跑通 `S2LogicTests` 4 项纯逻辑单测；汇总 `V05_RECEIPT_ALL.md`（S3 标为 pending）。

## 需要作者在 Unity 手动处理
1. 运行 `FarmSide > Tools > Build > Story > Export Inline Lines To CSV`、`Validate All Scripts` 与 EditMode 测试（含 `S2LogicTests`、`P2MenuTests`、`FlowLintTests`）。
2. 在 Unity 实测：Day2 早晨已换衣跳过 `L_d2_wake_clothes`；Day3 禁区/持可疑物检查路由与 Control≥60 重复违规；尾随被抓 0.5s 表情停顿；VR/Editor 点击栗子按四级优先级回应且不打断受保护剧情。
3. 按 `V05_changed_ids.csv` 分级安排配音（切勿自动跑付费 TTS）；核对 `NpcStatsConfig` 新增的 `SocialSettings` 阈值。

## 风险
- 离线仅能编译 `Story.Core` 与跑纯逻辑单测（`Runtime` 需 Unity 完整程序集，`S2LogicTests` 中读 `Application.dataPath` 的导出器测试需在 Unity EditMode 执行，已另用 Python 脚本复核 5 条混合表情句）。
- `S3`（前任模型与性别池）尚未执行，已在总回执中标为 pending。
