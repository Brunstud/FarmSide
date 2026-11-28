# V0.5 点击栗子响应与途中不停步修复回执
- **S2 状态**：`V05_RECEIPT_S2.md` 已存在且 Part 2 已实现，本次在其基础上定位断点并修复（未重复重写）。
- **断点定位**：
  1. 空闲不回：`KuriClickTarget` 仅接 XR `selectEntered` 缺 Editor 鼠标点击，且用 `social.Active` 与 `StoryActive` 挡掉了 Day1–2/Sandbox/常规等待中的闲聊池。
  2. 任务中不提示：`TeachStep` 未接入 `ClickHints`，`ReceiveStep`/`WaitPlayerStep` 未开启 `AnswersClicks`，导致几乎全部主线教学等待步骤均无提示。
  3. 去羊圈途中停步：`FreeTimeStep.OnSignal` 在 `Phase.Going` 收到 `npc:click` 直接触发 `on_contact` 停步；Routine `GotoStep` 被 `react_click`/`react_click_busy` 暂停导致 `StopMoving`。
- **改动**：
  - `ClickReply.cs`/`TeachStep.cs`/`Steps.cs`/`BodySteps.cs`/`LeadStep.cs`/`FreeTime.cs`：新增 `IWalkStep` 与 `WalkAsLead`；`TeachStep`/`ReceiveStep`/`WaitPlayerStep` 接入 `ClickHints`；`FreeTimeStep (Going)` 与 `GotoStep` 途中点击不停步，升级为 lead 容错（6.5m 等 / 3.5m 恢复，门洞清空再等），到点后恢复正常点击。
  - `KuriClickTarget.cs`/`reactions.story`：补 Editor 鼠标左键射线点击与外部 `npc:click` 监听；放开空闲闲聊池（仅委托限 `social.Active`）；新增 `click.walking` 防止途中触发 `react_click`/`react_click_busy`；保留 `d2_fridge_hint`、到点 `free_time`、受保护剧情与 8s 连点冷却；全部复用既有台词。
  - `S2LogicTests.cs`：补充优先级顺序、途中点击不停步转 lead、以及 `TeachStep` 任务提示单测（Mono 离线 6/6 通过，`.story` 解析 0 错，`static_qa.py` OK）。
- **作者手动测试步骤**：
  1. Unity 运行 EditMode 测试（`S2LogicTests`、`R1FreeTimeTests`、`FlowLintTests`）与 `Validate All Scripts`。
  2. Day1 下午 / Day2 早晨去羊圈途中（VR 或 Editor 鼠标）点栗子：不停步、叠加“跟上来”语音，拉开 >6.5m 才等，到点后再点正常触发找到她。
  3. Day1–2 扫地/种田/泡茶/做饭任务中点她：立刻播当前任务提示；Day2 切菜期间仍走 `d2_fridge_hint`；空闲/Day3+ 按「主线提示 > 委托 > 忙碌(90s) > 闲聊池」回应，连点 8s 内只注视，危险茶/追逐/观星/篝火不打断。
