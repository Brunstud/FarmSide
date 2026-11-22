# FarmSide · D3 开发入口

目标是让玩家在 Day 3 自由调查农场，从危险茶或正门警报进入追逐，再经地下室旧门接上已有 Finale。工程顺序为 Story → Reaction → Routine → 真实场景回归。当前停点、实装范围和最近测试见 [Handoff](Handoff.md)。

> ⚡ **执行以 [FastPlan.md](FastPlan.md) 为准**（5 个会话、精简汇报）；ImplementationPlan 的 14 批只作范围参考，不再逐批执行。

## 新对话从这里开始

1. 先读本页与 [Handoff](Handoff.md)。从[实施计划](../_Archive/D3_ImplementationPlan.md)只读当前批次标题下的范围、依赖、验收条件。
2. 按下表读取指定主题。在[决策](Decisions.md)按 D 编号、在[接口台账](IntegrationContracts.md)按道具/事件/点位搜索。只打开当前入口相关代码。无需重扫工程或通读历史报告。
3. 若上批未完，先续 Handoff 中的子任务、失败用例或缺口；已完成的前两天内容只做对应回归。

| 批次 | 按需阅读 |
|---|---|
| 01–02 | D-02–07；接口「时间、感知和身份」；[状态](../Design/KuriStateSystem.md)、[Day 2 末拍](../Design/Day2_BeatSheet.md)，02 加 [Finale 身份](../Systems/Finale.md)。 |
| 03–04 | D-01、08–10；接口 Animator、StoryPoints、StoryZone；[点位](../StoryPoints.md)、[三层导演](../Systems/StorySystem.md)。 |
| 05–06 | D-03、05–13；[主线设计](../Design/Day3_Design.md)、接口茶杯/钥匙/警报与本场景未验项。 |
| 07–08 | D-13–15、22；接口旧门三事件；[Finale](../Systems/Finale.md)、[结局与模式](../Systems/EndingProgress.md)，08 读 05–07 尚未验证的分支。 |
| 09–10 | D-16/17；[角色圣经](../Design/KuriCharacterBible.md) §7/26、状态 §4、接口 Reaction。 |
| 11–12 | D-03、18–21；接口委托/清单、[StorySystem](../Systems/StorySystem.md) §4/6、activities.csv。 |
| 13 | D-22；完整接口清单与未通过验收表、[Day 1](../Design/Day1_BeatSheet.md)/[Day 2](../Design/Day2_BeatSheet.md)、双结局回归。 |

## 依据与边界

- 负责人新确认的决定进入 Decisions，再同步 Day3_Design 和相应专项文档；旧草案、进度报告和试玩意见保留各自日期。暂定数值仍可调。早期总纲的 D3-0x 是**剧情节拍号**；本目录标题是**工程批次号**。
- 实装以当前源码、序列化引用和实际运行记录为据。代码存在、Prefab 已挂、调试信号闭环、Editor 真实场景、Quest 实机分别记录。验收缺项要写清，负责人报告的完成项可保留待复验。
- D3-00 只改 `Assets/Shicheng/Docs/` 的 Markdown，不启动 Unity，不写运行时代码/配置，不生成场景，不做 Git 写操作。后续按当批授权在我方范围工作，队友文件只读，场景手摆坐标由负责人确认。不要运行会清理用户对象的旧生成器来补点。
- D3-08 是 Story 逻辑里程碑；真实事件欠缺时明确写「调试信号驱动」。D3-13 最终交付需要真实场景与 Quest 结果。

## 每批收尾

1. 执行当批可用测试，区分本次运行、历史记录、未运行。记录环境、用例、预期/实际和信号来源。
2. 新建 `Progress/D3-XX.md`，写明子任务结果、改动文件、外部依赖、遗留问题和负责人在 Unity/Quest 的步骤。历史报告不覆盖。
3. 更新受影响技术文档、IntegrationContracts、ImplementationPlan 的实际状态及 Handoff。Handoff 保留最近结果、下一批模型/强度和最小阅读集；若未完成，写出续做编号及阻塞条件。
4. 停在本批等待验收。下一次独立对话从本页重新进入。
