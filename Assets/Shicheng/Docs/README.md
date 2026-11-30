# Docs 索引

整理：2026-11-22。状态：**现行** = 当前依据；**参考** = 仍有用但可能部分过期；**归档** = 见 [_Archive/README.md](_Archive/README.md)。
🔒 = 位置被 Editor 工具 / 测试写死，不要移动（见文末）。

## 顶层

| 路径 | 用途 | 状态 |
|---|---|---|
| [TODO_Shicheng.md](TODO_Shicheng.md) | 待办清单（Unity 操作 / 等队友 / 试玩 / 交付文档） | 现行 |
| [StoryMasterOutline.md](StoryMasterOutline.md) 🔒 | 剧情总脉络（含第 13 节点位表，测试读取） | 现行 |
| [StoryPoints.md](StoryPoints.md) 🔒 | 正式剧情点位 / 区域表（测试与 FlowLint 读取） | 现行 |
| [SignalCatalog.md](SignalCatalog.md) 🔒 | 信号清单，由 Signal Catalog 导出生成 | 现行（自动生成） |
| [Integration_Checklist.md](Integration_Checklist.md) 🔒 | 场景接入清单，由 Integration Check 生成（2026-11-21 版） | 参考（自动生成，需重跑） |

## Design/ 设计

| 路径 | 用途 | 状态 |
|---|---|---|
| [Design/KuriCharacterBible.md](Design/KuriCharacterBible.md) | 栗子角色圣经 | 现行 |
| [Design/KuriStateSystem.md](Design/KuriStateSystem.md) | 状态系统（体力 / 饥饿 / Control 等）规则 | 现行 |
| [Design/FarmSideNarrative.md](Design/FarmSideNarrative.md) | 全流程叙事概览（菜单 → Day 1–3 → 结局） | 现行 |
| [Design/Pacing_Plan.md](Design/Pacing_Plan.md) | Day 1 / Day 2 节奏方案与日程（含 D3-A 时刻修订） | 现行 |
| [Design/Day1_BeatSheet.md](Design/Day1_BeatSheet.md) | Day 1 节拍表 | 现行 |
| [Design/Day2_BeatSheet.md](Design/Day2_BeatSheet.md) | Day 2 节拍表 | 现行 |
| [Design/Day3_Design.md](Design/Day3_Design.md) | Day 3 自由模式与逃亡主线叙述（自称 v1.0） | 参考 |

## Systems/ 系统

| 路径 | 用途 | 状态 |
|---|---|---|
| [Systems/StorySystem.md](Systems/StorySystem.md) | 剧情系统：架构、DSL 语法、数值键名全表 | 现行（部分信号名以 `SignalAliases.cs` 为准） |
| [Systems/Finale.md](Systems/Finale.md) | 终局（Finale）场景与 M7 规则 | 现行 |
| [Systems/Outfit.md](Systems/Outfit.md) | 栗子换装：服装表、两个窗口、阶段表、`outfit` 命令 | 现行 |
| [Systems/Menu.md](Systems/Menu.md) | 主菜单 M1–M7、生命周期、统一点位 | 现行 |
| [Systems/EndingProgress.md](Systems/EndingProgress.md) | 结局进度、菜单解锁、Farm Life | 现行 |

[栗子门口通行优化与实测](D3/NPCDoorTraversalOptimization.md)

## Guides/ 指南

| 路径 | 用途 | 状态 |
|---|---|---|
| [Guides/Guide_FlowAdjust.md](Guides/Guide_FlowAdjust.md) | 流程调整说明：13 个配方、DSL 速查、验证流程 | 现行 |
| [Guides/Implementation_Summary_D3.md](Guides/Implementation_Summary_D3.md) | D3 各批实现摘要（每批 ≤ 8 行） | 现行（新批次需补一节） |

## Handoff/ 队友对接

| 路径 | 用途 | 状态 |
|---|---|---|
| [Handoff/Handoff_README.md](Handoff/Handoff_README.md) | 队友交接总览与信号总表（F2b） | 现行 |
| [Handoff/Handoff_Yunfan.md](Handoff/Handoff_Yunfan.md) | 给 Yunfan 的 R3 清单（草稿，待扩充，未发出）；R2 清单已归档到 `_Archive/Handoff_R2/` | 草稿（R3） |
| [Handoff/Handoff_Zijian.md](Handoff/Handoff_Zijian.md) | 给 Zijian 的 R3 门口导航清单，R2 回传在归档 | 草稿（R3） |
| [Handoff/Handoff_Return_Template.md](Handoff/Handoff_Return_Template.md) | 队友回传模板 | 现行 |
| [_Archive/Handoff_R1/](_Archive/Handoff_R1/) | R1 对接清单与队友回传（已完成） | 归档 |

## D3/ Day 3 开发

| 路径 | 用途 | 状态 |
|---|---|---|
| [D3/README.md](D3/README.md) | D3 开发入口 | 现行 |
| [D3/Handoff.md](D3/Handoff.md) | 各批完成报告（后续批次仍追加） | 现行 |
| [D3/Decisions.md](D3/Decisions.md) | D-01…D-22 决策登记 | 现行 |
| [D3/FastPlan.md](D3/FastPlan.md) | 精简执行方案 | 现行 |
| [D3/IntegrationContracts.md](D3/IntegrationContracts.md) | 接口与资产清单（D3-00 版，部分过期） | 参考 |

## _Archive/ 归档

见 [_Archive/README.md](_Archive/README.md)：Progress_P0 / P1 / R1、D3_ImplementationPlan、Playtest_R1 / R2、Handoff_Teammates、StorySystem_Features、旧版 TODO。

## 位置锁定

Editor 工具或测试按固定路径读写：`Docs/SignalCatalog.md`（SignalCatalogExport）、`Docs/Integration_Checklist.md`（StoryIntegrationCheck）、`Docs/StoryPoints.md` 与 `Docs/StoryMasterOutline.md`（StoryPointsSetupTests、P1aPatchTests、FlowLintTests）。
