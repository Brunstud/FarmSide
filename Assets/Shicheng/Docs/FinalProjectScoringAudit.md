# FarmSide Final Project — Comprehensive Story Points Audit

审计日期：2026-11-22（America/Chicago）。审计分支：`feature/npc`；起始 HEAD `4686418`，包括当时未提交文件。审计期间外部操作将这些既有改动提交为 `2db48f4`（L1·V0.2 fix: B01/B03/B10/B11）；收尾 HEAD 为 `2db48f4d28d8865386ad0408738d7f7a64708f9e`，仅本报告尚未跟踪。本审计未执行该提交。仅审计，不运行 Unity、不导入资源、不执行构建、不修改实现。分值是依据当前本地官方文档的推荐申报值，不代替课程最终裁定。

## Part 1 — Executive Summary

| 口径 | 分数 | 含义 |
|---|---:|---|
| A. Confirmed Points | **69** | 代码、数据及资源/运行时自动绑定足以支持；仍应按课程要求录屏 |
| B. Confirmed + Plausible Points | **88** | A + 19；包括空间教学、Sandbox、可访问性、协作历史等有条件 Claim |
| C. Current Implementation Maximum | **93** | B + 5：仅把 Code Review 从 1 提至 4、Revising Code from Feedback 从 1 提至 3；分别需要 8 个、5 个候选 PR 合格 |
| D. TODO Additional Points | **额外 24** | Part 6 明确列出的有限未来工作包，含 Small Fix 的完成工作和真正 TODO；不含 A–C 已计算的分数 |

**积极申报的重点**：Threshold Content 7、Confirmation Content 5、Poke Verb Content 4、Passive Dynamics 4、Lure Content 4、Path Following + Path Planning 5、Visible Flag + Flag Content 5；此外，隐藏文字/Blacklight、数据驱动 NPC、程序化草甸与 Finale、VR 菜单和舒适性均有独立价值。

**69 分采用的合理解释须在提交中写清**：

- Threshold 的原文允许解锁 “content” 和 “displays”，没有把内容限于新物理道具。因此计入由独立状态条件首次释放的剧情任务、NPC 教学/领路/调查内容；不会把 21 个普通布尔声明直接当成 21 个解锁。
- Passive Dynamics 的单位是 dynamics，未要求独立 Stat 名称。不同活动以不同激活条件持续积分 Energy，是数据驱动的独立动态实例；并非把 13 行相同资源复制计数。如果教师坚持每个受影响 Stat 仅一项，这一项会从 4 降为 2（A 相应 67）。
- Wild Instances 的启动证据采用菜单启动时生成的 GPU 草/花实例；Finale 随机机器人是在进入挑战时生成，不冒称在 APK 刚启动时就已生成。
- 整个评分表中无单独分值的父级 Story 只验证依赖，不再次加分。Visible Flag 自身明确有 2 分，Flag Content 另有 3 分，故两者可分别计入。
- **Plausible 并不等于已验证数量。** B 中 Code Review / Revising 各 1 分，依据用户明确确认做过这些工作，并以两个候选 PR 达标为条件；本次工具没有取得评论。C 是候选历史全部通过后的条件上界，不是已查明的审查次数。若不足两例，对应 B 也需扣除。

### 四项最近完成功能

| 功能 | 结论 | 本次计分 |
|---|---|---:|
| Outline Shaders | **Confirmed**：顶点外扩 Shader、Resources 材质、自动扫描及实际目标物品链齐全 | 1 |
| FOV Restriction | **Confirmed**：自动创建、测量 XR Origin 人工位移/转向、双眼遮罩 | 1 |
| FOV Restriction Slider | **Confirmed**：已绑定 MenuAudioSettings 运行时建立控制、写 ComfortSettings | 1 |
| Music Scoring | **Small Fix**：控制器及六组信号已完成；当前磁盘场景/Prefab 中其 GUID 引用为 0，且无运行时 AddComponent 入口 | 0；补存配置后 +1 |

Music Scoring **不是“尚未开发”**。这次发现的是可具体复核的保存/接线缺口：`StoryBgmController.cs.meta` GUID 为 `1dd02e1af1b23b848bb59ae52c5364f8`，全 Assets 的 Scene/Prefab 搜索无引用；`StoryBgmMenu` 只对选中且已经挂组件的对象填表，不能自动创建运行组件。若 Unity 当前有尚未保存的 BGM_Player Inspector 配置，只需保存该已有状态并重新审计，不需要重写功能。

### 范围、归属与资源覆盖

用户声明的个人贡献范围为 `Assets/Shicheng/` 与 `Assets/_Shared/`。这两处可申报自行实现及系统集成；目录外只读追踪。索引统计：269 个 C#、5 个 Unity Scene、32 个 Prefab、9 个 Shader、61 个 Material、77 个 .asset、3 个 Animator Controller、7 个 .story、8 个 CSV、3 个 JSON、42 个 Markdown（报告创建前，按后缀统计；.asset 不全是 ScriptableObject）。未发现这两个目录中的 .shadergraph 或独立 .anim；动画另有 FBX/VRM 导入及 Controller。

- **自有核心**：三层 Director、状态/日程/追逐、故事 DSL、NPC 身体/眼神/表情/字幕、Finale、菜单生成/交互/生命周期、舒适性、隐藏文字、共享时钟/天空/门传感器、测试与文档。
- **自有集成**：收集队友真实事件，解释成功/错误/进度，奖励与 NPC 社交反馈，跨 Scene 转场和复用唯一 XR Rig；这些可以独立 Claim Feedback、Learning、Pathing 等。
- **队友核心**：Yunfan 的 SettingsBoard 通用设置实现、HandMirror 反射与室内工具；Zijian 的耕作、作物、动物、采矿等。报告只 Claim 自有菜单控制生成/接线与剧情响应，不把这些玩法底层重新记为个人 Building/Harvest/Care/Crafting 分。
- 第三方 VRM/MToon/XRI 可作为“应用了”的 Shader 或 affordance 故事证据，不声称发明了底层库或制作了所有角色美术。
- 工作区起始已有 17 个 tracked 修改和 4 个 untracked 文件/路径（含 Rubric）；它们不是此次审计产生的。未回滚、格式化或覆盖这些内容。

### 官方原件的边界

已先通过 `rg --files` 定位并逐段完整读取 [Open-ended Project Features Story Points.md](Open-ended%20Project%20Features%20Story%20Points.md) **全部 243 行**，没有使用互联网版本。下表 R 是原件行号。

- R243 的 Code Documentation 只有 “(2pts):”，缺失完整定义。因此本报告只能 Plausible 2，不能编造“注释率/文档数量”的课程要求。
- R96 Resource Loss 没有标分；不擅自给它 1/2 分。
- 原文的 Resource Simulation、Temporal Dynamics、Leveling 存在用语不完全对齐；Loot Drop、Neighbor、Objectives Ranking 等依赖按其实际机制理解，不能用不存在的独立父级分数加分。
- Networked Object Content 原文 13 与 21 都是 5 分，照录，不自行改成 6。
- 本次没有运行测试；“648”仅是源码中 Test/TestCase attribute 出现数，包含参数化条目，不冒称 648 个测试已通过。当前日志不是评分依据中的运行成功证明。

## Part 2 — Complete Rubric Matrix

下表覆盖原件全部 **147 个 Story/Content/分组条目**（含无独立分值的定义行）。所有分档直接提取原文；`—` 表示无独立分值。Valid Count 对非计数项表示一套完整机制；候选数量与已验证数量明确区分。

计分列：Confirmed 纳入 A；Plausible 只纳入 B；Small Fix / TODO / Not Claimed 当前为 0。父项标“定义→子项”并继承主要状态，**不额外收费**。证据 E 编号在 Part 3；未申报项说明在矩阵后。

| Category / R | Rubric Item | Max | 全部分档（数量→分数）/ 固定分 | 前置依赖 | Valid Count | Current Points | 主要状态 | Evidence |
|---|---|---:|---|---|---|---:|---|---|
| Interactables / R7 | Physics Constraints | — | — | — | — | 0 | Not Claimed | E00 |
| Interactables / R8 | Constraint Content | 4 | 3 constraints → 1pts, 5 constraints → 2pts, 8 constraints → 3pts, 13 constraints → 4pts | — | — | 0 | Not Claimed | E00 |
| Interactables / R9 | Affordance by Poke | — | — | — | 定义→子项 | 0 | Confirmed | E01 |
| Interactables / R10 | Poke Verb Content | 4 | 3 Poke Verbs → 1pts, 5 Poke Verbs → 2pts, 8 Poke Verbs → 3pts, 13 Poke Verbs → 4pts | Affordance by Poke | 13 | 4 | Confirmed | E01 |
| Interactables / R11 | Affordance by Rotation | — | — | — | — | 0 | Not Claimed | E00 |
| Interactables / R13 | Tilt Verb Content | 4 | 3 Tilt Verbs → 1pts, 5 Tilt Verbs → 2pts, 8 Tilt Verbs → 3pts, 13 Tilt Verbs → 4pts | Affordance by Rotation | — | 0 | Not Claimed | E00 |
| Interactables / R14 | Affordance by Hitting | — | — | — | 定义→子项 | 0 | Plausible | E03 |
| Interactables / R16 | Hitbox Verb Content | 4 | 3 Hitbox Verbs → 1pts, 5 Hitbox Verbs → 2pts, 8 Hitbox Verbs → 3pts, 13 Hitbox Verbs → 4pts | Affordance by Hitting | 3 | 1 | Plausible | E03 |
| Interactables / R17 | Affordance by Prop Button | — | — | Grab Interactable | 定义→子项 | 0 | Confirmed | E02 |
| Interactables / R18 | Prop Verb Content | 4 | 3 Prop Verbs → 1pts, 5 Prop Verbs → 2pts, 8 Prop Verbs → 3pts, 13 Prop Verbs → 4pts | Affordance by Prop Button / Grab Interactable | 5 | 2 | Confirmed | E02 |
| Interactables / R19 | Copier | 1 | 1pts | — | — | 0 | Not Claimed | E00 |
| Inventory / R24 | Hotswap Modal | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Inventory / R25 | Sortable Inventory | 2 | 2pts | the Hotswap Modal story | — | 0 | Not Claimed | E00 |
| Inventory / R26 | Bag of Holding | 2 | 2pts | the Sortable Inventory | — | 0 | Not Claimed | E00 |
| Inventory / R27 | Spatial Inventory | 2 | 2pts | the Sortable Inventory story | — | 0 | Not Claimed | E00 |
| Juice / R31 | Direct Feedback | — | — | — | 定义→子项 | 0 | Confirmed | E04 |
| Juice / R32 | Confirmation Content | 5 | 2 feedbacks → 1pts, 4 feedbacks → 2pts, 7 feedbacks → 3pts, 11 feedbacks → 4pts, 16 feedbacks → 5pts | Direct Feedback | 16 | 5 | Confirmed | E04 |
| Juice / R33 | Ambient Highlighting | — | that would be captured by the Direct Feedback story | — | 定义→子项 | 0 | Confirmed | E05 |
| Juice / R34 | Highlight Content | 5 | 2 highlights → 1pts, 4 highlights → 2pts, 7 highlights → 3pts, 11 highlights → 4pts, 16 feedbacks → 5pts | Ambient Highlighting | 7 | 3 | Confirmed | E05 |
| Juice / R35 | Multimodal Feedback | 3 | 2 modalities → 1pt, 3 modalities → 2pts, 5 modalities → 3pts | Direct Feedback or Ambient Highlighting | 2 | 1 | Confirmed | E06 |
| Juice / R41 | Expressive Face | 2 | 2pts | — | 1 | 2 | Confirmed | E07 |
| Juice / R42 | Stylized Shaders | — | — | — | 定义→子项 | 0 | Confirmed | E08 |
| Juice / R43 | Outline Shaders | 1 | 1pts | — | 1 | 1 | Confirmed | E08 |
| Juice / R44 | Toon Shaders | 2 | 2pts | — | 1 | 2 | Confirmed | E09 |
| Juice / R45 | Solar Coaster | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Juice / R46 | Solar Blast | 2 | 2pts | the Solar Coaster story | — | 0 | Not Claimed | E00 |
| Juice / R47 | UV Distortion | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Accessibility Options / R51 | Audio Sliders | — | — | — | 定义→子项 | 0 | Confirmed | E10 |
| Accessibility Options / R53 | Audio Slider Content | 5 | 2 sliders → 2pts, 3 sliders → 3pts, 5 sliders → 4pts, 8 sliders → 5pts | Audio Sliders | 4 | 3 | Confirmed | E10 |
| Accessibility Options / R54 | Height Adjustment | 2 | 2pts | — | 1 | 2 | Confirmed | E10 |
| Accessibility Options / R55 | FOV Restriction Slider | 1 | 1pts | FOV Restriction | 1 | 1 | Confirmed | E11 |
| Accessibility Options / R56 | Rest Frame Options | 1 | 1pts | Rest Frame Vehicle or Rest Frame Skybox | — | 0 | Not Claimed | E00 |
| Accessibility Options / R57 | Colorblindness Outliner | 2 | 2pts | Outline Shaders | 2 | 2 | Plausible | E08 |
| Accessibility Options / R58 | Outliner Sliders | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Accessibility Options / R59 | Colorblindness Filter Modes | — | — | — | — | 0 | Not Claimed | E00 |
| Accessibility Options / R60 | Colorblindness Filters | 5 | 1 filter → 1pts, 3 filters → 3pts, 5 filters → 5pts | — | — | 0 | Not Claimed | E00 |
| Accessibility Options / R61 | High Contrast Mode | 2 | 2pts | — | 1 | 0 | Small Fix | E10 |
| Accessibility Options / R62 | Simplified Text Mode Mode | 2 | 2pts | — | 1 | 0 | Small Fix | E10 |
| Accessibility Options / R64 | Legible Text | 1 | 1pts | Simplified Text Mode | 1 | 0 | Small Fix | E10 |
| Accessibility Options / R65 | Adjustable Tolerance | — | — | — | — | 0 | Not Claimed | E00 |
| Accessibility Options / R66 | Tolerance Sliders | 5 | 1 margin slider → 1pts, 3 margin sliders → 2pts, 5 margin sliders → 3pts, 8 margin sliders → 4pts, 13 margin sliders → 5pts | — | — | 0 | Not Claimed | E00 |
| Accessibility Options / R67 | Audio Delay Calibration | 2 | 2 pts | Music Scoring | — | 0 | Not Claimed | E00 |
| Multiplayer / R71 | Networked Objects | — | — | — | — | 0 | Not Claimed | E00 |
| Multiplayer / R72 | Networked Object Content | 5 | 1 Objects → 1 pts, 3 Objects → 2pts, 5 Objects → 3pts, 8 Objects → 4pts, 13 Objects → 5pt, 21 Objects → 5pts | — | — | 0 | Not Claimed | E00 |
| Multiplayer / R73 | Networked Object Ownership | 2 | 2pts | Networked Objects | — | 0 | Not Claimed | E00 |
| Multiplayer / R74 | Matchmaking Lobby | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Multiplayer / R75 | Selectable Lobbies | 2 | 2pts | Matchmaking Lobby | — | 0 | Not Claimed | E00 |
| Multiplayer / R76 | Networked Avatars | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Multiplayer / R77 | Fullbody Avatars | 3 | 3pts | Networked Avatars | — | 0 | Not Claimed | E00 |
| Multiplayer / R78 | Avatar Selection | 2 | 2pts | Networked Avatars | — | 0 | Not Claimed | E00 |
| Multiplayer / R79 | Avatar Customization | 2 | 2pts | Avatar Selection | — | 0 | Not Claimed | E00 |
| Multiplayer / R80 | Avatar Sliders | — | — | Avatar Customization | — | 0 | Not Claimed | E00 |
| Multiplayer / R81 | Avatar Slider Content | 5 | 1 slider → 1pts, 3 sliders → 2pts, 5 sliders → 3pts, 8 sliders → 4pts, 13 sliders → 5pts | — | — | 0 | Not Claimed | E00 |
| Multiplayer / R82 | Voice Chat/Communication | 4 | 4pts | — | — | 0 | Not Claimed | E00 |
| Multiplayer / R83 | Shared Resources | 2 | 2pts | Player Resource | — | 0 | Not Claimed | E00 |
| Multiplayer / R84 | Role-based Affordances | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Simulation / R89 | Statted Instances | — | — | — | 定义→子项 | 0 | Confirmed | E12 |
| Simulation / R91 | Prefab Content | 5 | 3 Prefabs → 1pts, 5 Prefabs → 2pts, 8 Prefabs → 3pts, 13 Prefabs → 4pts, 21 Prefabs → 5pts | Statted Instances | 3 | 1 | Confirmed | E12 |
| Simulation / R92 | Stat Content | 5 | 3 Stats → 1pts, 5 Stats → 2pts, 8 Stats → 3pts, 13 Stats → 4pts, 21 Stats → 5pts | Statted Instances | 8 | 3 | Confirmed | E13 |
| Simulation / R93 | Player Resource | — | — | — | — | 0 | Not Claimed | E00 |
| Simulation / R95 | Resource Content | 6 | 3 Resources → 1pts, 5 Resources → 2pts, 8 Resources → 3pts, 13 Resources → 4pts, 21 Resources → 5pts, 34 Resources → 6pts | Player Resource | — | 0 | Not Claimed | E00 |
| Simulation / R96 | Resource Loss | — | — | Player Resource | — | 0 | Not Claimed | E00 |
| Simulation / R98 | Wild Instances | 1 | 1pts | — | 1 | 1 | Confirmed | E14 |
| Instantiation / R102 | Intermittent Instances | 1 | 1pts | Wild Instances | 1 | 1 | Confirmed | E14 |
| Instantiation / R103 | Death | 1 | 1pts | Statted Instances | — | 0 | Not Claimed | E00 |
| Instantiation / R104 | Loot Drop | 2 | 2pts | Death and Resource Simulation | — | 0 | Not Claimed | E00 |
| Temporal Dynamics / R108 | Passive Stat Gain | — | — | Statted Instances | 定义→子项 | 0 | Confirmed | E15 |
| Temporal Dynamics / R110 | Passive Dynamics | 4 | 3 dynamics → 1pts, 5 dynamics → 2pts, 8 dynamics → 3pts, 13 dynamics → 4pts | Passive Stat Gain → Statted Instances | 13 | 4 | Confirmed | E15 |
| Temporal Dynamics / R111 | Engined Dynamics | — | — | Statted Instances | — | 0 | Not Claimed | E00 |
| Temporal Dynamics / R112 | Force Dynamics | 4 | 3 forces → 1pts, 5 forces → 2pts, 8 forces → 3pts, 13 forces → 4pts | — | — | 0 | Not Claimed | E00 |
| Temporal Dynamics / R113 | Force Interconnections | 7 | 1 interconnections → 1pts, 3 interconnections → 2pts, 5 interconnections → 3pts, 8 interconnections → 4pts, 13 interconnections → 5pts, 21 interconnections → 6pts, 34 interconnections → 7pts | — | — | 0 | Not Claimed | E00 |
| Management Affordances / R117 | Building Affordance | — | — | Statted Instances | — | 0 | Not Claimed | E00 |
| Management Affordances / R119 | Building Content | 5 | 3 Affordances → 1pts, 5 Affordances → 2pts, 8 Affordances → 3pts, 13 Affordances → 4pts, 21 Affordances → 5pts | — | — | 0 | Not Claimed | E00 |
| Management Affordances / R120 | Harvesting Affordance | — | — | Statted Instances and Player Resource | — | 0 | Not Claimed | E00 |
| Management Affordances / R121 | Harvesting Content | 4 | 3 Affordances → 1pts, 5 Affordances → 2pts, 8 Affordances → 3pts, 13 Affordances → 4pts | — | — | 0 | Not Claimed | E00 |
| Management Affordances / R122 | Caretaking Affordance | — | — | Statted Instances | — | 0 | Not Claimed | E00 |
| Management Affordances / R123 | Caretaking Content | 4 | 3 Affordances → 1pts, 5 Affordances → 2pts, 8 Affordances → 3pts, 13 Affordances → 4pts | — | — | 0 | Not Claimed | E00 |
| Management Affordances / R124 | Shatter Affordance | — | — | Harvesting Affordance | — | 0 | Not Claimed | E00 |
| Management Affordances / R125 | Shatter Content | 4 | 3 Affordances → 1pts, 5 Affordances → 2pts, 8 Affordances → 3pts, 13 Affordances → 4pts | — | — | 0 | Not Claimed | E00 |
| Management Affordances / R126 | Crafting Affordance | — | — | Player Resource | — | 0 | Not Claimed | E00 |
| Management Affordances / R127 | Crafting Content | 5 | 3 recipes → 1pts, 5 recipes → 2pts, 8 recipes → 3pts, 13 recipes → 4pts, 21 recipes → 5pts | — | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R131 | Collisions | — | — | — | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R133 | Collision Dynamic Content | 4 | 3 collision scripts → 1pts, 5 collision scripts → 2pts, 8 collision scripts → 3pts, 13 collision scripts → 4pts | — | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R134 | Timed Spawning | — | — | Passive Stat Gain | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R135 | Spawning Dynamic Content | 4 | 3 spawners → 1pts, 5 spawners → 2pts, 8 spawners → 3pts, 13 spawners → 4pts | — | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R136 | Neighbor Dynamics | — | — | Building Affordance and Temporal Dynamics | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R137 | Neighbor Dynamic Content | 5 | 3 interacting pairs → 1pts, 5 interacting pairs → 2pts, 8 interacting pairs → 3pts, 13 interacting pairs → 4pts, 21 interacting pairs → 5pts | — | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R138 | Foundation Buildings | — | — | Building Affordance | — | 0 | Not Claimed | E00 |
| Spatial Dynamics / R139 | Foundation Content | 4 | 3 foundation building → 1pts, 5 foundation building → 2pts, 8 foundation building → 3pts, 13 foundation building → 4pts | — | — | 0 | Not Claimed | E00 |
| Motion Schemes / R143 | FOV Restriction | 1 | 1pts | — | 1 | 1 | Confirmed | E11 |
| Motion Schemes / R144 | Constant Velocity Motion Scheme | 1 | 1pts | — | — | 0 | Not Claimed | E00 |
| Motion Schemes / R145 | Rest-frame Skybox | 1 | 1pts | — | — | 0 | Not Claimed | E00 |
| Motion Schemes / R146 | Rest-frame Vehicle | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Motion Schemes / R148 | Rest-frame Dots | 1 | 1pts | — | — | 0 | Not Claimed | E00 |
| Motion Schemes / R149 | Teleportation | 1 | 1pts | — | 1 | 1 | Plausible | E16 |
| Motion Schemes / R150 | Portals | 1 | 1pts | the Teleportation feature | — | 0 | Not Claimed | E00 |
| Game Intelligence / R154 | Path Following | 2 | 2pts | — | 1 | 2 | Confirmed | E17 |
| Game Intelligence / R155 | Path Planning | 3 | 3pts | Path Following | 1 | 3 | Confirmed | E17 |
| Game Intelligence / R156 | Built Paths | 2 | 2pts | Path Following and Building Affordance | — | 0 | Not Claimed | E00 |
| Game Intelligence / R158 | Planning down Pathways | 2 | 2pts | Built Paths and Path Planning | — | 0 | Not Claimed | E00 |
| Game Intelligence / R159 | Population Resource with Pathing | 3 | 3pts | Path Planning | — | 0 | Not Claimed | E00 |
| Game Intelligence / R161 | Visible Flag | 2 | 2pts | Path Following | 1 | 2 | Confirmed | E18 |
| Game Intelligence / R162 | Flag Content | 3 | 2 flags → 1 pts, 4 flags → 2pts, 8 flags → 3pts | Visible Flag → Path Following | 8 | 3 | Confirmed | E18 |
| Learning Curve / R168 | Pop-up Tutorials | — | — | — | 定义→子项 | 0 | Plausible | E19 |
| Learning Curve / R169 | Pop-up Content | 5 | 3 pop-ups → 1pts, 5 pop-ups → 2pts, 8 pop-ups → 3pts, 13 pop-ups → 4pts, 21 pop-ups → 5pts | Pop-up Tutorials | 8 | 3 | Plausible | E19 |
| Learning Curve / R170 | Tutorial Progression | 1 | 1pts | — | 0 | 0 | Small Fix | E19 |
| Learning Curve / R171 | Mastery Thresholding | — | — | — | 定义→子项 | 0 | Confirmed | E20 |
| Learning Curve / R173 | Threshold Content | 7 | 2 thresholds → 2pts, 3 thresholds → 3pts, 5 thresholds → 4pts, 8 thresholds → 5pts, 13 thresholds → 6pts, 21 thresholds → 7pts | Mastery Thresholding | 21 | 7 | Confirmed | E20 |
| Learning Curve / R174 | Error Tolerant Lessons | — | — | — | 定义→子项 | 0 | Confirmed | E21 |
| Learning Curve / R176 | Error Content | 5 | 3 catches → 1pts, 5 catches → 2pts, 8 catches → 3pts, 13 catches → 4pts, 21 catches → 5pts | Error Tolerant Lessons | 3 | 1 | Confirmed | E21 |
| Learning Curve / R177 | Thresholds on the Horizon | — | — | Mastery Thresholding | 定义→子项 | 0 | Confirmed | E22 |
| Learning Curve / R178 | Lure Content | 4 | 3 lures → 1pts, 5 lures → 2pts, 8 lures → 3pts, 13 lures → 4pts | Thresholds on the Horizon → Mastery Thresholding | 13 | 4 | Confirmed | E22 |
| Learning Curve / R179 | Progress Scoreboard | 1 | 1pt | Mastery Thresholding | 1 | 1 | Plausible | E23 |
| Learning Curve / R180 | Music Scoring | 1 | 1pts | Mastery Thresholding | 6 | 0 | Small Fix | E24 |
| Learning Curve / R181 | Combo Streak | — | — | Player Resource | — | 0 | Not Claimed | E00 |
| Learning Curve / R182 | Combo Judge | 2 | 2pts | — | — | 0 | Not Claimed | E00 |
| Learning Curve / R183 | Combo Challenge Content | 6 | 1 sequence → 1pts, 2 sequences → 2pts, 3 sequences → 3pts, 5 sequences → 4pts, 8 sequences → 5pts, 13 sequences → 6pts | — | — | 0 | Not Claimed | E00 |
| Learning Curve / R185 | Chart Import | 2 | 2pts | Statted Instances or Combo Challenge Content | — | 0 | Not Claimed | E00 |
| Unlocks / R189 | Sandbox Feedback | — | — | Mastery Thresholding | 定义→子项 | 0 | Plausible | E25 |
| Unlocks / R191 | Sandbox Content | 6 | 1 sandbox → 1pts, 2 sandboxes → 2pts, 3 sandboxes → 3pts, 5 sandboxes → 4pts, 8 sandboxes → 5pts, 13 sandboxes → 6pts | Sandbox Feedback → Mastery Thresholding | 8 | 5 | Plausible | E25 |
| Unlocks / R192 | Unlock Reveal | — | — | Mastery Thresholding | 定义→子项 | 0 | Small Fix | E26 |
| Unlocks / R194 | Reveal Content | 6 | 2 Reveals → 1pt, 3 Reveals → 2pts, 5 Reveals → 3pts, 8 Reveals → 4pts, 13 Reveals → 5pts, 21 Reveals → 6pts | Unlock Reveal → Mastery Thresholding | 0 | 0 | Small Fix | E26 |
| Unlocks / R195 | Secrets | 1 | 1pts | — | 1 | 1 | Confirmed | E27 |
| Level Up / R200 | Level Transitions | — | — | Mastery Thresholding | 定义→子项 | 0 | Small Fix | E28 |
| Level Up / R201 | Level Content | 4 | 2 Scenes → 1pt, 3 Scenes → 2pts, 5 Scenes → 3pts, 8 Scenes → 4pts | Level Transitions → Mastery Thresholding | 2 | 0 | Small Fix | E28 |
| Level Up / R202 | Branching Routes | 2 | 2pts | Level Transition | — | 0 | Not Claimed | E00 |
| Level Up / R203 | Door Affordance | 1 | 1pt | Level Transitions | 1 | 0 | Small Fix | E28 |
| Level Up / R204 | Level Liquidation | 2 | 2pts | Leveling | — | 0 | Not Claimed | E00 |
| Level Up / R206 | Objectives Ranking | 2 | 2pts | Leveling | 0 | 0 | TODO | E28 |
| Level Up / R208 | Achievements | — | — | — | 定义→子项 | 0 | TODO | E29 |
| Level Up / R210 | Achievement Content | 5 | 1 Achievement → 1pts, 3 Achievements → 2pts, 5 Achievements → 3pts, 8 Achievements → 4pts, 13 Achievements → 5pts | Achievements | 0 | 0 | TODO | E29 |
| Level Up / R211 | Procedural Generation | 2 | 2pts | — | 1 | 2 | Confirmed | E14 |
| Level Up / R213 | Looped Level | 1 | 1pts | — | — | 0 | Not Claimed | E00 |
| Pausing / R217 | Restart Option | 1 | 1pts | — | 1 | 1 | Confirmed | E30 |
| Pausing / R218 | Quit Option | 1 | 1pts | — | 1 | 1 | Confirmed | E30 |
| Pausing / R219 | Inter-session Saves | 3 | requires Restart Option; 3pts | Restart Option | 1 | 0 | Small Fix | E31 |
| Pausing / R220 | Idle Progress | 2 | 2pts | the Inter-session Saves story | — | 0 | Not Claimed | E00 |
| Exploration / R224 | Invisible Writing | 2 | 2 points | — | 1 | 2 | Confirmed | E27 |
| Exploration / R225 | Blacklight | 2 | 2 points | Invisible Writing | 1 | 2 | Confirmed | E27 |
| Exploration / R226 | Handmirror | 1 | 1 points | — | — | 0 | Not Claimed | E00 |
| Exploration / R229 | Magnifying Glass | 1 | 1 points | — | — | 0 | Not Claimed | E00 |
| Exploration / R230 | Angle-dependent Sound Filtering | 2 | 2 points | — | 0 | 0 | Small Fix | E32 |
| On Github / R236 | Code Review | 4 | 2 reviews → 1pts, 3 reviews → 2pts, 5 reviews → 3pts, 8 reviews → 4pts | — | 0核实 / 9候选PR | 1 | Plausible | E33 |
| On Github / R237 | Revising Code from Feedback | 4 | 2 revisions → 1pts, 3 revisions → 2pts, 5 revisions → 3pts, 8 revisions → 4pts | — | 0核实 / 6候选PR | 1 | Plausible | E33 |
| On Github / R238 | Merge Conflict Management | 3 | 1 deconflicts → 1pts, 2 deconflicts → 2pts, 3 deconflicts → 3pts | — | 1 | 1 | Confirmed | E33 |
| On Docs / R242 | Design Rescoping | 2 | 2pts | — | 0云端核实 / ≥3本地设计记录 | 2 | Plausible | E34 |
| On Docs / R243 | Code Documentation | 2 | 2pts | — | 1 | 2 | Plausible | E35 |

## Part 3 — Detailed Evidence Inventory

路径简写：`S/` = `Assets/Shicheng/`，`H/` = `Assets/_Shared/`。行号依据本次磁盘快照；运行时生成的物体用类名、稳定 ID、方法名定位，不要求它们预先存在于 Scene YAML。各项的官方最高分、完整分档和依赖见 Part 2，这里逐项给出数量、触发链、效果和演示。

### E00 — Not Claimed 项目的排除依据

| 范围 | 本次结论 |
|---|---|
| Physics Constraints / Constraint Content | 检查 Key、NPC、Flashlight Prefab Rigidbody，`m_Constraints: 0`；Kinematic 不自动等于玩家可见的物理约束演示。未建立 ≥3 个合格约束清单。 |
| Affordance by Rotation / Tilt Verb Content | 手电转向改变照射、腕带钟针转动有视觉结果，但未找到 3 个“倾斜某道具触发”的独立 affordance。自动门转动是结果，不是玩家 tilt 输入。当前可考虑手电方向 1 个，不足首档。 |
| Copier | Chaser 的 Instantiate 不等于“玩家交互复制具有 Rigidbody 的物体”；没有完成这一完整链的证据。 |
| 全部 Inventory | 菜单/调试面板不是能选取多个物品的 Hotswap Modal；不存在可验证的 Sortable→Bag/Spatial 前置链。 |
| Solar Coaster / Solar Blast / UV Distortion | 草摆动、星空与淡出不是“滚动纹理 UV”或“第二张滚动噪声纹理偏移第一张 UV”的完整实现。 |
| Rest Frame Options / Rest-frame Skybox / Vehicle / Dots | 普通世界天空、腕带或头部遮罩不能代替要求的现实追踪坐标系固定 rest frame。 |
| Outliner Sliders / Colorblindness Filters / Tolerance Sliders / Audio Delay Calibration | 当前没有对应分类颜色选择、滤镜、玩家难度容差或声音延迟校准控制；FOV slider 不重复算容差。 |
| 全部 Multiplayer | 未发现个人范围的多客户端同步、网络 ownership、lobby、avatar/voice/team/role 链。NPC 多实例不是 Networked Avatars。 |
| Player Resource / Resource Content / Resource Loss | NPC 八项数值是 NPC Stats，不能改名当玩家资源；身份、死亡次数不是当前已显示并可增减的 ≥3 类玩家资源。Resource Loss 原文无分值。 |
| Death / Loot Drop | 当前死亡是玩家更换身份、重试；不是某个实例 Stat 降至零后 Destroy。也没有完成 Death→Resource Simulation→Loot 的链。 |
| Engined Dynamics / Force Dynamics / Force Interconnections | NavMesh/root motion、自定义速度/Transform 不等于施加在 Rigidbody 上的非默认力；没有按帧自定义力关系的计分清单。 |
| Building / Harvesting / Caretaking / Shatter / Crafting 与各 Content | 农田、种植、收获、饲养、烹饪主要由队友代码完成；自有教学/奖励/反馈已在对应项目计分，不把底层玩法重新归为个人实现。 |
| Collision Dynamic / Spawning Dynamic / Neighbor Dynamic / Foundation Content | 普通 Collider 触发未同时证明“一方 Destroy、另一方 Stat 修改”；机器人随机刷新不是 ≥3 个按被动 Stat 重置生成的 spawner；没有自有网格邻居/基础建造链。 |
| Constant Velocity Motion Scheme / Portals | NPC 路径不是玩家移动方案；Fade+TeleportTo 是瞬移，不是直线匀速。没有带远端视图 RenderTexture 的 portal。 |
| Built Paths / Planning down Pathways / Population Resource with Pathing | 玩家没有建造道路、限定道路规划及人口资源消耗流动链。 |
| Combo Judge / Combo Challenge Content / Chart Import | 时限、距离门槛不自动等于 combo；故事 JSON/CSV/DSL 导入不等于用 JSON 重排同 Scene 的挑战位置。 |
| Branching Routes / Level Liquidation | 两个结局门不是在合格 level-up 结算屏选择下个关卡；也没有重置资源转换优势的可见动画。 |
| Looped Level | 名字池确实用取模循环（SunshineIdentity.cs:121），但这是身份命名，不足以稳健 Claim “Looped Level”；没有把重试本身再加 1。 |
| Idle Progress | 存档没有基于离线时差补算动态；本次不把时钟跨日或读档恢复当作离线进展。 |
| Handmirror / Magnifying Glass | 手镜核心位于 `Assets/Yunfan/Scripts/LivingRoom/HandMirror.cs`。自有反向字提示/故事消费有贡献，但不声称自己实现了镜面反射；未找到自有可抓放大镜。 |

以上为“不计分”，不是断言整个团队游戏没有这些功能。尚未开发的明确路线另见 TODO；不建议为了覆盖全部空白而开发多人、库存、网格工厂等大系统。

### E01 — Affordance by Poke / Poke Verb Content：Confirmed ≥13 → 4/4

官方 R9–10。证据：

- `S/Menu/Runtime/MenuButton.cs:9`：XRSimpleInteractable，select→Selected→MenuController 命令；`S/Menu/Editor/MenuSceneBuilder.cs:557` 设置 XRPokeFilter、Collider 与正面方向。
- `S/Scenes/Shicheng_Menu.unity` 有 7 个 MenuButton 脚本绑定（如 :415、:1784、:10078、:11322、:22425、:23390、:24446）。
- `S/Menu/Runtime/MenuAudioSettings.cs:84–94` 在运行时创建不同用途的 slider；`MenuSettingsSlider.cs` 处理 UI pointer 拖动，World Space Canvas 已有 TrackedDeviceGraphicRaycaster（Scene :22786 附近）。
- Main 的 XR Rig 引用 GUID `f6336ac4ac8b4d34bc5072418cdc62a0`；其 XRI Starter prefab :2115、:2357 均绑定 XRPokeInteractor GUID `0924bcaa9eb50df458a783ae0e2b59f5`。不是只有 PokeFilter 而没有手部 interactor。

计数达到上限后停止扩展；不再加入 Plain Font、High Contrast、Text Size 或调试按钮：

| # | 独立 affordance | 结果 |
|---:|---|---|
| 1 | Start / Revealed Restart（同物件只计一次） | 启动/重启农场挑战 |
| 2 | Settings | 打开设置页 |
| 3 | Credits | 打开制作人员页 |
| 4 | Quit | 请求退出 |
| 5 | Farm Life | 解锁后进入自由模式 |
| 6 | Credits Pause/Resume（一次） | 改变滚动状态 |
| 7 | Back（两处返回不重复计） | 回 Home |
| 8 | Music slider | 调整 MusicVolume |
| 9 | Sound Effects slider | 调整 SfxVolume |
| 10 | Ambience slider | 调整 AmbienceVolume |
| 11 | Master Volume slider | 调整 MasterVolume |
| 12 | Player Height slider | 修改 XR camera offset |
| 13 | FOV Restriction slider | 修改自动视野限制强度 |

**Confirmed count ≥ 满分门槛 13。** 归属：自有菜单的 affordance/控件构建和接线；XRI 与 SettingsBoard 是复用底层。录屏：Quest 近距离用手部 poke 分页展示；对 slider 必须展示手指触碰改变数值，不能仅用射线证明。

### E02 — Affordance by Prop Button / Prop Verb Content：5 → 2/4

`S/Finale/Runtime/FlashlightBeam.cs:198–276`：OnActivated 必须来自当前抓持的 interactor；Update 在 `!IsHeld` 时直接 return，之后只读取 HeldBy 对应左右手输入。Prefab `S/Prefabs/Flashlight.prefab:232` 绑定脚本；有 XRGrabInteractable 和 Rigidbody。

| # | 操作 | 实际结果 |
|---:|---|---|
| 1 | 当前手激活/扳机 | 灯开/关 |
| 2 | Primary | White↔UV |
| 3 | Secondary 按住 | Focus，光束角度/距离/亮度平滑变化 |
| 4 | Flash button | 白光下、冷却结束才产生强光并 Stun |
| 5 | 当前手摇杆 Y | 连续调整 beamWidth，改变基础光束宽度 |

宽/窄、左/右手、开/关不拆成额外项。演示：先空手按键无效果，再抓手电做五种输入；白光模式展示 flash，UV 下不能 flash。自有实现，置信度高。不能因为共用一个 prefab 只算一个 verb；原文按 interactions 计数。

### E03 — Hitbox Verb Content：1 明确持物实例 + 2 body-zone 候选 → Plausible 1/4

| 候选 | 代码 | 触发与效果 |
|---|---|---|
| 锁孔放入正确 Key | `S/Finale/Runtime/KeyLock.cs:48–116` | 对比 KeyItem.keyId、XRGrab；Socket 选择后 Seat→gate.Unlock，钥匙固定、锁声/门状态变化 |
| 进入冷白出口 | `S/Finale/Runtime/FinaleController.cs` 的 exitTrigger/出口测试 | 玩家进入目标区域→Ending A |
| 进入暖门返回区域 | 同文件 returnTrigger | 玩家进入目标区域→Ending B |

原文 R15 明确给 “player moves their whole body into a goal-zone” 的例子，但 R16 Content 又写持物撞 Collider。采用有利解释可算 3→1；**唯一关键补证**：实机展示两个 body-zone 与钥匙碰撞是独立可控 affordance，并让教师确认 Content 接受同段的 body-goal 示例。若只接受持物，当前计数 1、得分 0。不把 NPC 碰玩家或普通走进 StoryZone 一律扩成 hitbox verb。

### E04 — Direct Feedback / Confirmation Content：Confirmed ≥16 → 5/5

R31–32 按触发 audiovisual feedback 的 affordances 计数。这里选取 **10 类委托玩法响应 + 6 类菜单动作**，不把同一动作的颜色、字幕、声音分别再算一次。

通用执行链：`S/Story/Core/SocialLogic.cs:211` CommissionCatalog → `S/Story/Runtime/SocialCoordinator.cs:453、510–524` OnCompleted、Board 更新、奖励、pendingReplies → DoneLine → NpcActor.Say → `S/Scripts/Performance/NpcLinePlayer.cs` → SpeechPlayer + SubtitlePlayer。以下十个 `S/Story/Resources/StoryAudio/<ID>.mp3` 已逐个确认存在，并非仅导出 manifest：

| # | 独立 affordance / 完成信号 | 明确反馈 ID |
|---:|---|---|
| 1 | Water / watered:* | L_d3_done_water |
| 2 | Sweep / task_done:sweep_dust | L_d3_done_sweep |
| 3 | Tea handover / gift:tea_cup | L_d3_done_tea |
| 4 | Dish serve / served:dish | L_d3_done_dish |
| 5 | Harvest / task_done:harvest | L_d3_done_harvest |
| 6 | Feed sheep / fed:sheep | L_d3_done_sheep |
| 7 | Milk cow / milked:cow | L_d3_done_milk |
| 8 | Till / tilled:* | L_d3_done_till |
| 9 | Shear / sheared:sheep | L_d3_done_shear |
| 10 | Houseplant / task_done:water_houseplant | L_d3_done_houseplant |

这十项 Claim 的是**自有委托识别、完成响应、奖励与 NPC 呈现**；队友种地/挤奶底层不归本人。必须先有对应未完成委托，不能空发信号证明自然交互。回复队列上限 3，因此演示不要一帧刷完十种事件，应逐项完成并等待反馈。

| # | 菜单 affordance | 反馈 |
|---:|---|---|
| 11 | Start/Restart | 按压外观 + 木头敲击 + 进入过渡 |
| 12 | Settings | 按压外观 + 木声 + 设置页 |
| 13 | Credits | 按压外观 + 木声 + Credits |
| 14 | Farm Life | 按压外观 + 木声 + 模式变化 |
| 15 | Credits Pause | 按压外观 + 木声 + 滚动停止/继续 |
| 16 | Back | 页面恢复及按钮声 |

`MenuButton.cs:96` ShowPress 播放指定 clip 或 AudioSource.clip，场景按钮共用 pressSource `196213839`；Scene :1457 的 AudioSource 有有效 `m_Resource` GUID `93166c460294bec4683df8f108844041`，并路由 SFX（不能只看到 pressClip:0 就误判无声）。`MenuController.cs` 接收选择、防抖、ShowPress 后执行命令。Quit 不纳入这 16 项，避免平台退出使反馈难观察。

**Confirmed count ≥ 满分门槛 16。** 演示用一段菜单 + 多段真实委托即可；PlayerVoice 无语音的心声不用于凑 audiovisual 数量。

### E05 — Ambient Highlighting / Highlight Content：7 → 3/5

以下按系统到时/到阶段后的自动提示计数，**不把刚按按钮后的提示混入 Ambient**。引用 `S/Story/Core/DailyRoutine.cs:160–245`、`SocialLogic.cs:58–94`、`SocialCoordinator.cs`、`Data/reactions.story`、`Data/Scripts/d3_tea.story` 与 `MainLineCoordinator.cs`。

| # | 非即时输入的状态变化 | 可观察反馈 / 稳定定位 |
|---:|---|---|
| 1 | 自动日程抽中 tea 且 Affection 达邀请线 | routine_invite_tea：接近、L_r_invite_tea 语音字幕 |
| 2 | 晚间自动日程抽中 stargaze 且条件满足 | routine_invite_stargaze：L_r_invite_stargaze |
| 3 | 进入 NPC sleep activity，玩家仍醒着 | react_good_night：seek player、L_r_goodnight |
| 4 | 找人计时器 FindDue | d3_social_find 到达后 chat_f/chat_c 语音字幕 |
| 5 | CheckDue、非可疑且抽中 checkRemarkChance | d3_social_check、L_d3_check_ok_*；可有静默分支，不计静默次数 |
| 6 | Control 触顶后自动制茶、走向玩家、进入 Offering | d3_tea_run：L_d3_tea_offer + 递杯状态 |
| 7 | Offering 30 秒未接受自动到期 | d3.tea_expired、糖台词、取刀/愤怒表情及追逐阶段 |

R34 上一档 4→2、下一档 11→4；当前精确列 7→3。采用系统定时完成的事件作为 Ambient；#6 的前因可能是玩家先前行为，但播放时机由异步制茶/阶段推进决定。此项置信度中高；建议录连续等待片段而非信号面板触发。纯视觉困倦、无音效活动标签、同一台词随机变体均未另计。

### E06 — Multimodal Feedback：2 → 1/3

只计算 R36–40 枚举的模态：

1. **Spatialized Sound Effects**：`S/Scripts/Performance/SpeechPlayer.cs:31–37` 保证语音 AudioSource.spatialBlend=1；NPC 声音定位在嘴部。菜单/门锁也有空间声源。这里的 spatialized 不强行要求 HRTF（HRTF 另有 Exploration 定义）。
2. **Motion Eases**：`S/Finale/Runtime/EntryGate.cs:46、154` 在开启事件中按 SmoothStep 推进门；`H/Scripts/NPCDoorSensor.cs` 也有脚本门运动 easing。展示状态改变的开门运动有明确反馈作用。

没有把“声音+字幕+颜色+震动”直接报 4 modalities。未取得 asset-bound unique non-looping feedback clip 的完整实际绑定证据；普通循环走路/待机不算。Particle Emission Rate Tracking 未找到与资源增长率绑定，故不算。依赖由 E04/E05 已满足。归属自有声音设置/门运动及集成。

### E07 — Expressive Face：1 套 → 2/2

`S/Scripts/NPC/NPCGaze.cs:67–73` 使用 Vrm10Instance 的 LookAtTarget/SpecifiedTransform 驱动**眼睛**，并在 OnAnimatorIK 驱动头；并非只有头部转动。`S/Story/Runtime/NpcFaceDriver.cs:30–58` 将状态 MoodExpression/Override 应用于 ExpressionController。NpcState.Mood 与能量/关系状态相关，正面任务/礼物及负面发现/追逐产生 joy/sad/angry 等反应。`NpcActor` 的 look player 与 `NPC.prefab:634` 已绑定。

演示：头在左右移动时录下 NPC 眼球跟踪；完成任务后喜悦、触发发现/追逐后冷/怒，必要时 Inspector 显示状态与表情映射。归属：角色表现代码与剧情控制自有，VRM 模型/底层表情库复用。置信度高。

### E08 — Outline Shaders 1/1；Colorblindness Outliner Plausible 2/2

`S/Shaders/FarmSide_OutlineHull.shader:68–88` 在 **vertex** stage 计算世界法线、外扩 positionWS，再 TransformWorldToHClip；Cull Front。不是仅 emission 变亮。

`S/Shaders/Resources/FarmSide_OutlineHull.mat:11` 指向 Shader GUID `7c3e1f0a5b8d4e29a6d4c1b2f8e90a31`。`S/Story/Runtime/StoryItemOutline.cs:147–215` 为目标 Renderer 添加材质，多 submesh 用子 Renderer；:244 起扫描器周期找活动 XRGrabInteractable；:310 附近 AfterSceneLoad 自动启动，因此不要求每个 Prefab 预挂组件。

目标清单（6，不是 6 分）：GateKey_Front、OldDoorKey、Fuse、StudyKey、HandMirror、Flashlight。选中/使用后移除；inactive 新出现物件后续可被扫描。Knife 明确未实现且不是 grabbable，不计。

Colorblindness 候选：Keys 为 cyan `#00E5FF`、Tools 为 yellow `#FFD400`；不需要分类颜色 slider 才满足 Outliner。**唯一关键补证**：Quest 中同时展示两类有效关键物体，并用至少两种色觉缺陷模拟/检查记录证明边线仍有区别（建议 protanopia、deuteranopia）。颜色注释不是验证结果，所以此 2 分为 Plausible。Danger red 当前不用于凑类别。

### E09 — Toon Shaders：2/2

并非从“卡通外观”推断：

- 只读解析 `S/Characters/NPC_Farm.vrm` 的 GLB JSON chunk，实际 extensionsUsed 含 **VRMC_materials_mtoon**；Body、Tops、Shoes、Onepiece 多材质的 `shadingToonyFactor = 1`。
- 模型 GUID `bd9fa8c2f3a758e47a12af6254263e1b` 在 `S/Prefabs/NPC.prefab:726–782` 和 Menu Scene :10916 起有真实实例引用。
- 已安装本地 UniVRM 的 `Library/PackageCache/com.vrmc.vrm@9b011104821b/MToon10/Shaders/vrmc_materials_mtoon_lighting_mtoon.hlsl:33–47` 以 shadingToony 控制 linearstep，:60、:177 使用 step 形成硬边光照。
- `S/Menu/Runtime/MenuKuriLook.cs:16、117` 实际识别 MToon 并控制其 outline pass；关 MToon 描边不等于关闭 Toon lighting。

建议 Inspector 展示实际导入材质 Shader 和衣服在光影边界的硬切换。Claim “applied/integrated MToon rendering”，不声称自研 MToon。原文对 diffuse/specular 都提及；本模型使用 MToon 风格化光照，不把普通 URP/Lit 材质算入。

### E10 — Audio Sliders 3/5、Height Adjustment 2/2；字体/对比度 Small Fix

`S/Menu/Runtime/MenuAudioSettings.cs:36–122` 是本人实现的运行时菜单生成与接线；Scene :22767 有组件、有效 Mixer 引用。`S/Menu/Editor/MenuSceneBuilder.M3.cs:14–30` 定位 HouseMixer/字体；`S/Menu/MenuConfig.asset` 配置菜单。

| 控件 | 实际链 | 计数 |
|---|---|---:|
| Music | SettingsBoard→HouseMixer.MusicVolume | 1 |
| Sound Effects | →SfxVolume | 1 |
| Ambience | →AmbienceVolume | 1 |
| Master Volume | MenuAudioSettings.cs:145–149→MasterVolume | 1 |
| Height | 生成 height slider→SettingsBoard.ApplyHeight→XROrigin.CameraFloorOffsetObject.localPosition.y | 单独 Height 2 分 |

Audio Slider 4 个，原档为 2→2、3→3、5→4、8→5，所以**当前 3 分，不是 4 分**。Master 即使作用于总体，也是 Mixer 的不同元素；不再给同一个 Music 设置在卧室和菜单各算一次。

Plain Font/Text Size/High Contrast 已有真实控制，不是全无实现。边界是 `Assets/Yunfan/Scripts/Core/SettingsBoard.cs:95–121` 只替换匹配 handFont 的 TMP 文本及 HintPanel，尺寸也按这个集合应用；对比度主要针对 panels/accents/labels 和 TaskTracker。本人 KuriSubtitle 样式、任务板、全部 Home 木牌与 Finale 显示不由此证明全覆盖。

因此主要状态：**High Contrast、Simplified Text Mode Mode、Legible Text 均 Small Fix，当前 0**；补全应扩展覆盖清单而非重写菜单。不把队友 SettingsBoard 的原始实现整套当成本人开发；菜单中的可操纵入口、额外 Master、FOV 和生命周期接入是本人独立集成。

### E11 — FOV Restriction 1/1 + FOV Restriction Slider 1/1

`S/Scripts/Comfort/FovRestrictor.cs:73–87` AfterSceneLoad Boot/GetOrAdd、DontDestroyOnLoad。`:140–169` 用前一帧 head 的 rig-local 坐标投影到当前 XR Origin，测量**仅人工 root motion**；真实头部摇动不产生该 root delta。超过移动/转向阈值收缩；teleport/snap turn 产生短 pulse；停下后打开。

`:172–185` 把 ComfortSettings 强度映射到 aperture；`:208–248` 创建相机前 Quad、引用 `FarmSide/FovRestriction` Shader，单眼/双眼宏见 `S/Shaders/Resources/FovRestriction.shader`。`ComfortSettings.cs` 用 PlayerPrefs 保留 0–1（默认 0.5），0 时关闭渲染。`MenuAudioSettings.cs:92、122` 建立 slider 并写值。场景挂载 MenuAudioSettings 已核实，所以新增 FOV 控件不需要重新 Build Menu。

演示：人工摇杆前进、平滑转向/瞬移→视野收窄；停止恢复；原地真实转头不误触发；slider Off→High 作比较。双眼、Quest Shader 和人工/真实移动的区别仍需录屏，**缺少实机录像不把源码充分的这 2 分判零**。归属：自有舒适性实现和菜单集成，置信度高。

### E12 — Statted Instances / Prefab Content：3 → 1/5

| Prefab（Contribution Summary 必须列名） | 可变数据及视觉 | ≥3 个影响该实例的 affordance / spatial dynamics |
|---|---|---|
| NPC | 八项 Stats，经 Director runtime bind；表情、日程、追逐可见 | npc:click 情境互动；receive/gift；与玩家距离/可视关系改变行为与数值 |
| Flashlight | beamWidth、Focus blend、flash/冷却时序；光束形态可见 | Toggle；Mode；Focus；Flash；调宽（5 种，非复刻 prefab） |
| Chaser | Speed、StunTimer/unlitFor；追逐/停止可见 | 接近唤醒；灯照冻结；强光 Stun；noise 唤醒；捕获碰撞 |

NPC 的运行时 `S/Story/Runtime/FarmNpcContent.cs:18–40` Bind 不是漏挂组件；`S/Story/Resources/FarmNpcContent.asset:15–33` 已有六个脚本和表格引用，MenuSceneFlow StageFarmScene 创建 Director。ChaserDirector 在 Finale Scene :1573 的 chaserPrefab 引用有效。

Prefab Content 原文同时要求“受至少三项 Affordances or Spatial Dynamics 影响”，不能把所有 32 个 Prefab、静态 Crate、Pipe、Niche、RobotPart、TaskBoard 等都计入。Key 只有抓取/放锁且缺少可增减 Stat，EntryGate 的 GateState 也不硬塞成数值 Stat。当前只推荐这 3 个；若教师将此处 Spatial Dynamics 限定为后文 Destroy/Stat 碰撞章节，而不接受追逐/光照交互，需重审 NPC/Chaser 的三行为资格；本报告采用互动系统的一般含义，置信度中高。

### E13 — Stat Content：8 → 3/5

原文按不同名称累计；`S/Story/Core/NpcState.cs:9、34–36、494–533、711–880`。以下均为实际储存、被脚本或 Tick 修改的 float，**没有把任何 Boolean Flag 混入**。

| # | 名称 | 实际变化来源 | 非纯日志的可观察影响 |
|---:|---|---|---|
| 1 | energy | Awake/activity 消耗，sleep 恢复 | 睡觉/起床、活动选择、Mood |
| 2 | hunger | GameHours 积分；eat 重置 | 自动去 cook/eat |
| 3 | affection | 陪伴积分、任务/礼物奖励 | 对话距离、亲密语句、邀请/尾随间隔 |
| 4 | trust | 委托按完成耗时奖励 | CheckP、检查频率/台词 |
| 5 | suspicion | 发现可疑行为后写入 | 警告台词、CheckP、flicker |
| 6 | detection | 可疑且看见时增加、离开视野衰减 | 50 时 Hm?，100 时 caught |
| 7 | control | 每次有效发现 +15 | 尾随概率、危险茶/追逐、靠近行为 |
| 8 | anxiety | 共同时间积分 | 追逐档位、喊叫情绪、催促版本 |

推荐直接列这八个名字。源码调试 UI `S/Story/Runtime/StoryDebugOverlay.cs` 可辅助 Inspector 证明数值，但游戏视觉/行为链已经存在，不把只能在 Console 看见当作唯一证据。Mood/ControlTier 是派生 getter，不为达到 13 强算独立更新 Stat；Chaser 的属性候选也未补够下一档 13。八项按名称算 8，多个服装/同 NPC 实例不乘倍。

### E14 — Wild Instances 1、Intermittent Instances 1、Procedural Generation 2

| 项 | 实际实现/绑定 | 合格理由 |
|---|---|---|
| Wild Instances | `S/Menu/Runtime/MenuGrassField.cs:100–124、206–255`，Menu 场景草甸与 MenuConfig.grassDensity=5 | 启动建立实例矩阵；以 seed 的 System.Random 采样草、花的位置/旋转/高度。固定 seed 保证可重现，不使随机算法变成手摆坐标 |
| Intermittent Instances | `S/Finale/Runtime/ChaserDirector.cs:398–429` ScheduleRespawn/TrySpawnBehind；:343 Update | 每次在 min..max 随机时间后，尝试在玩家后方、避开光束生成一个新 Chaser；前置 Wild 已由启动草甸满足 |
| Procedural Generation | MenuGrassField.BuildPlan + ChaserDirector.PickSpots :234–254 | 密度随半径变化、keep-out 与边缘条件、花丛 patch；机器人随机采样、NavMesh.SamplePosition、间距/安全区/障碍过滤，是 semi-random spatial distribution |

Finale Scene :1573–1589 有 Config、Chaser prefab、roomRoot、safeZone、anchorRoot 等有效绑定；:1496 的 Controller 在 Begin/Enter 阶段调用 SpawnRound（Runtime/FinaleController.cs:174）。`ChaserDirector.cs:91–136` 也随机混排 roster/niches，作为程序化补充证据。

**不把“随机刷新”一次包办所有条目**：Wild 用 app-start 草甸，Intermittent 用随机到时 Instantiate，Procedural 用分布算法。没有拿仅随机名字或随机旋转冒充全套。演示 Inspector 显示 seed/keep-out；两次运行可比较不同 seed 的空间生成，但无需修改项目来证明本次；Quest 连续等待一个随机后方刷新。

### E15 — Passive Stat Gain / Passive Dynamics：Confirmed ≥13 → 4/4

`S/Story/Core/NpcState.cs:743–776、852–880` 是明确 Euler 式 `value += rate * dt/gameHours`；`NpcDirector.cs:825` 将活动表的 rate 输入模型。`S/Story/Data/activities.csv` 不是死配置，DailyPlanner 会选择活动并执行对应 Act/HoldActivity。

| # | 独立有效动态实例 | 激活条件 / Rate |
|---:|---|---|
| 1 | Awake/moving Energy 消耗 | 醒且无特定 activity / 正在走，-5/game hour |
| 2 | Sleep Energy 恢复 | sleep，+11/game hour |
| 3 | Cook Energy 消耗 | cook，-6/game hour |
| 4 | Eat Energy 消耗 | eat，-2/game hour |
| 5 | Till Energy 消耗 | till，-8/game hour |
| 6 | Feed Energy 消耗 | feed，-6/game hour |
| 7 | Sweep Energy 消耗 | sweep，-6/game hour |
| 8 | Read Energy 消耗 | read，-3/game hour |
| 9 | Tea Energy 消耗 | tea，-2/game hour |
| 10 | Tend graves Energy 消耗 | tend_graves，-4/game hour |
| 11 | Stargaze Energy 消耗 | stargaze，-2/game hour |
| 12 | Hunger 增加 | 普通流逝、非 clock jump，+6/game hour |
| 13 | Affection 增加 | 非 Story、NPC 工作、距离≤nearDistance，+0.02/real second |

**Confirmed count ≥ 满分门槛 13。** 另外已核到 Anxiety 共同时间积分与 Detection gain/decay，但不用为满档继续堆数。没有把一次性 trust、suspicion、control 奖励当作被动积分。也没有把同一活动的每一帧算一个 dynamics。

解释敏感性：#3–11 有独立活动条件、日程、地点和效果，但部分 rate 数字相同。原文不禁止同一 Stat 有多个 dynamics；故推荐完整 Claim。若教师按“唯一微分状态量”合并，则 Energy/Hunger/Affection/Anxiety/Detection 共 5 →2 分，此为需要在视频展示的**计数解释**，不是代码不存在。

### E16 — Teleportation：Plausible 1/1

Main 引用 XRI XR Origin，左右 Teleport Interactor/action 和 preview 组件存在于实际 Starter prefab；`S/Menu/Runtime/MenuSceneFlow.cs:116、210–218` 自有代码记录、禁用和恢复 locomotion provider，明确保留 tracking/ray/grab；自己的转场/Finale 还复用同一玩家 Rig。

`FinalePlayer.TeleportTo` / `MenuFarmSpawn` 的定点传送**单独不满足**“point + landing visualization”。推荐只申报**已接入项目的指向预览瞬移及其生命周期集成**。唯一关键补证：在当前正式农场有效 teleport surface 上，录指向落点预览→提交→落地，并说明自有 integration；若实际只能 fixed warp 或教师不接受此集成归属，则此 1 分撤回。Main 的 git history 有 hsc/Shicheng Hu 改动，但不能因此自动认领整个 XRI 样例。

### E17 — Path Following 2/2 + Path Planning 3/3

- 非直线设计路线：`S/Story/Data/Scripts/day1.story:365–367` cemetery→house_rear_right→house_rear_left→stargazing_kuri；:417–419 经 stargaze_return/farmhouse_door/bed_side 返回。不是“两点直走也叫非直线”。
- `S/Story/Core/LeadStep.cs:45–75、175–215` 实现 Advance/Wait/CatchUp/Arrived，via 点不停留，按玩家落后情况等待/回追。
- `S/Scripts/NPC/NPCMotor.cs:415–435` NavMesh.SamplePosition、Agent.CalculatePath 检查完整路径、SetDestination；:780–794 在变化时重规划。`PlayerNavObstacle.cs` 动态 carving，`NpcDoorGate.cs` 与 `H/Scripts/NPCDoorSensor.cs` 处理门前等待/开门后继续。
- 实际 NPC Prefab 绑定 Motor :532，场景通过该 Prefab 实例和 NPCPoints 连接；`S/Scenes/Shicheng_NPC.unity` 是正式接线，不能只用 Editor Builder 的理想输出。

演示：一段跟随绕屋路线同时证明设计非直线与障碍规避；玩家站在路线中间，NPC 换路/等待；Inspector NavMeshAgent/path 可作补证。归属为本人 NPC 核心，场景地面/NavMesh 可依赖队友，不排除本人路径规划实现。

### E18 — Visible Flag 2/2 + Flag Content：8 →3/3

选择八个有实际消费者及视听 cue 的 **Boolean**；不将其加入 Stat Content。原文 R161–162 的 Path Following 前置已满足。Blackboard bool 与独立组件 bool 均可，原文没有要求统一命名/储存方式。

| # | Boolean / 稳定状态 | 玩家行为及设置链 | 路径变化 / cue |
|---:|---|---|---|
| 1 | d1.dressed | get_dressed 被 d1_dress 接收→set true | Follow me 语音→lead living_room |
| 2 | d1.chores_done | 教学完成后 d1_chores 收尾 | d1_walk→sheep_fence/field；Come on 台词 |
| 3 | d1.tea_done | 制茶/递杯后 d1_tea 收尾 | d1_graves→cemetery，邀请去新地方 |
| 4 | d1.graves_done | 玩家跟到墓地/该段完成 | d1_stars 非直线路线；One more place |
| 5 | d2.spotted | d2_return 的 goto on_see 调用 d2_spotted | 当前路线停下，按玩家所在区走近/警告，再安排返回 |
| 6 | did.alarm / Logic.AlarmHandled（镜像同一件事只算一次） | 玩家 gate_open:front | MainLineLogic.OnGateOpenFront→Chase1，追逐/愤怒 cue |
| 7 | did.chase1_done / Logic.Chase1Done（同一件事一次） | 正确钥匙导致 finale:gate_unlocked | chase stop→basement 路线与 sad/台词 |
| 8 | Chaser.IsLit（及冻结测试的同一光照事实） | 玩家把开启的手电照向机器人 | Tick 中 Chasing/Dormant→Frozen，停止追逐，移开后恢复 |

定位：day1.story :100、156、321、350；day2.story :572 起；`Core/MainLine.cs:151–220`；`Runtime/MainLineCoordinator.cs:338`；`Finale/Runtime/ChaserDirector.cs` 逐机器人 light test→`Chaser.cs:315–386`。#3/#4 有剧情收尾等待，flag 仍由玩家推进的完成链产生。

**Confirmed count ≥ 满分门槛 8。** 不为冲数量把所有 NpcFlag enum 直接算上：noise_made/near_exit 等仅 face/look 的消费者未单独证明 path change，因此不使用。演示可取早期成功、Day2 被发现、Day3 报警/解锁、Finale 冻结四段。

### E19 — Pop-up Content：8 候选 → Plausible 3/5；Tutorial Progression Small Fix

核心实现 `S/Story/Core/TeachStep.cs:73–107、148–179、190–218`：首次未完成才播 Intro；seen.* 已完成则跳过，不能把反复 nudge 当作新的 first encounter。字幕用 `NpcSubtitleAnchor` 跟在现场 NPC 附近，不是固定屏幕心声。以下八个语句真正解释工具/机制：

| # | Intro ID / 所在脚本行 | 对象 |
|---:|---|---|
| 1 | L_d1_sweep_intro / day1:138 | 扫帚/地面灰尘 |
| 2 | L_d1_windows_intro / :139 | 窗户清洁 |
| 3 | L_d1_plants_hint / :141 | 盆栽浇水 |
| 4 | L_d1_till / :222 | 地块/锄头 |
| 5 | L_d1_sow / :224 | 种子/地块 |
| 6 | L_d1_fert / :225 | 肥料/地块 |
| 7 | L_d1_water / :226 | 水壶/地块 |
| 8 | L_d2_cook_chop / day2:234 | 菜/砧板 |

**缺的唯一关键证据**：首次流程中字幕与被教学的物体实际空间相邻的连续画面。代码保证 NPC 字幕空间化，但不保证 NPC 站位永远在每一件教学物体旁。若字幕离目标很远，不能以“同房间”代替原文 next to object。普通心声、谜题感想不算本清单。

Tutorial Progression 要求开头 **none of core loop affordances available/visible**。目前 teach 有逐步解释、跳过逻辑，却未找到所有核心物理交互在最初被隐藏/禁用的完整链，故此 **1 分 Small Fix**；不能因为故事顺序已完成就认定满足。最短补全是对教学道具/交互做小范围 staged gating。

### E20 — Mastery Thresholding / Threshold Content：Confirmed ≥21 →7/7

共同链：StoryLibrary 解析 `task ... when ...`，Director/TaskRunner 只在条件满足后运行新任务；say/lead/free_time/场景准入将前一阶段不存在的**特定交互上下文、NPC 表现和文本显示**释放。原文 R171 明确包括 displays 和 scenes，允许叙事内容。这里计的是新内容条件，不是“每句台词一个 Threshold”。

| # | distinct 条件 | 首次释放的新内容（任务） | 入口 |
|---:|---|---|---|
| 1 | d1.wake | 换装/开灯教学 d1_dress | day1.story:83 |
| 2 | d1.dressed | 室内 chores 教学 d1_chores | :127 |
| 3 | d1.chores_done | 农场领路 d1_walk | :183 |
| 4 | d1.walk_done | 田地教学上下文 d1_field | :214 |
| 5 | d1.field_done | 下午探索与 NPC 在羊圈的 free-time 内容 | :240 |
| 6 | d1.afternoon_done | 傍晚茶教学/递杯响应 d1_tea | :281 |
| 7 | d1.tea_done | 墓地叙事与路线 d1_graves | :334 |
| 8 | d1.graves_done | 后屋观星邀请/抬头交互 d1_stars | :360 |
| 9 | d1.stars_done | 回家晚安路线 d1_goodnight | :411 |
| 10 | d1.goodnight | bedtime_drowsy/sleep 链 | :430 |
| 11 | d1.done | Day2 新日醒来内容 d2_wake | day2.story:53 |
| 12 | d2.wake | 早间寻羊圈 free-time 上下文 d2_morning | :83 |
| 13 | d2.morning_done | 剪羊毛教学/赞赏 d2_sheep | :108 |
| 14 | d2.sheep_done | 首次收获教学/条件回应 d2_harvest | :164 |
| 15 | d2.harvest_done | 午餐教学上下文 d2_lunch | :225 |
| 16 | d2.lunch_done | NPC 书房休息及相关互动 d2_afternoon | :283 |
| 17 | d2.afternoon_done | 烛火/壁炉/广播的 fireside 叙事 d2_fireside | :319 |
| 18 | d2.fireside_done | 她离开，解除书房阻挡并开启调查窗口 | :421；StudyEntryBlocker |
| 19 | d2.left | 夜间线索链与阶段提示 d2_investigate | :453 |
| 20 | d2.note_read | NPC 返回与 on_see 捉现行内容 d2_return | :524 |
| 21 | did.chase1_done / finale:gate_unlocked | 停止 Chase1，地下室/Finale 准入阶段 | Core/MainLine.cs、MainLineCoordinator.cs:338 |

每个条件首次释放的 NPC 内容/提示在先前 task 不可用；“场景里早已有一个水壶”不会否定新上下文，但**不据此声称水壶物理抓取此前锁定**（这也是 E19/E25 保留条件的原因）。不把 Sandbox 的成功判定拿来作为这里同一个 unlock check：E25 使用“教学上下文先进入”作为前置，后续真实行动信号为练习成功。

**Confirmed count ≥ 满分门槛 21。** 演示用 Director 当前 task/when 与实际新增行为并列；不要仅拍 Blackboard 一列 true。若课程将 Mastery 限为新物理 affordance，而排除由独立条件释放的故事显示/上下文，需要教师明确这一比原文更窄的解释，再统一调整本项和依赖项；不能只把剧情变量数量直接提交。

### E21 — Error Tolerant Lessons / Error Content：3 →1/5

| # | 无效尝试 | 识别/修正提示 | 实现 |
|---:|---|---|---|
| 1 | 没拿手电试图进入黑暗区域 | “It's too dark. I need a flashlight.” | DarknessThreshold.Speak，FinaleConfig.cs:264 |
| 2 | 手里有手电但没开灯，试图进入 | “I should turn on the flashlight first.” | 同组件根据 HeldAny 分支；不能把 #1/#2 合并，因为修正动作不同 |
| 3 | Fireside 未结束时试进书房 | “…Not now. I shouldn't leave her alone.”，保持门槛/退回 | StudyEntryBlocker.cs:25–31、Update/Bump；应回到她身边继续当前阶段 |

前两项 `S/Finale/Runtime/DarknessThreshold.cs:64–82、最后的 Speak` 同时约束人工 locomotion 和真实头部穿越，不是只有文本变量未调用。#3 有明确原因与所需行为“不要离开她”，采用积极解释为修正指引。

下列未加入已确认三项：锁门只说 “It's locked.” 未解释找哪把钥匙；早睡只说“不困”不说明时间；扫地/施肥 nudge 的 timeout 不是捕获某个错误动作；`L_d1_fert_untilled` 虽写了 “Till it first”，源文件明确缺队友错误事件，**不计已实现**。lead 走错路也不把相同“这边”复制为多个 distinct instructions。

演示：门已打开后先空手、再拿关闭手电、再开灯通过；第二段 Fireside 试入书房。归属自有门槛/错误呈现，置信度高到中高。

### E22 — Thresholds on the Horizon / Lure Content：Confirmed ≥13 →4/4

原文要求 **previous threshold cleared 后才可见**。本清单全是受任务链 when/step 控制的空间字幕/语音目标；非开局就摆好的常驻指示牌。

| # | 前一条件完成 | 新出现的目标 cue / ID |
|---:|---|---|
| 1 | 醒来 d1.wake | L_d1_dress_light / clothes：先开灯、换衣 |
| 2 | 换装完成 | L_d1_dress_follow：Follow me，室内 chores |
| 3 | chores 完成 | L_d1_walk_go：领去室外 |
| 4 | 到达田地阶段 | L_d1_till：使用锄头 |
| 5 | 翻地 teach 结束 | L_d1_sow：种胡萝卜/番茄 |
| 6 | 播种 teach 达成（must） | L_d1_fert：肥料在哪里/用多少 |
| 7 | 施肥教学结束 | L_d1_water：去拿水壶浇地 |
| 8 | 下午探索段结束 | L_d1_tea_ask：请求泡茶 |
| 9 | 递茶阶段完成 | L_d1_tea_somewhere：带去墓地 |
| 10 | 墓地段完成 | L_d1_stars_follow：去最喜欢的地方 |
| 11 | 观星完成 | L_d1_stars_home：回家 |
| 12 | Day2 早间段完成 | L_d2_shear_ask：尝试剪羊毛 |
| 13 | 羊圈段完成 | L_d2_sheep_field / L_d2_harvest_first：下一目标是田地收获 |

定位 day1.story:85–102、183–228、301–321、363、401；day2.story:108–180。#5/#7 的前一步可能软超时；视频使用实际完成路径，证明先前阈值真的完成，不能用空等超时来拍“完成后的 lure”。共同模板只负责调度，不把不同工具目标合并成一个。

### E23 — Progress Scoreboard：Plausible 1/1

`S/Story/Core/BoardTasks.cs:112 起` BoardTaskText.Format 显示有限任务清单、进度 `(n/Target)`、完成 √/划线；`SocialLogic.cs` CommissionBoardText.Format；`Runtime/TaskBoardView.cs:19`→已绑定 TaskBoard.prefab:45。`SocialCoordinator.cs:488–501` 实际完成后刷新显示，并有奖励。

合理 Claim：任务板把当天完成/未完成目标同时显示，可数出已清与剩余，是原文 “otherwise hit some benchmark” 的局部 benchmark。唯一关键补证：拍全板的一整组当日任务从未完成到完成，证明该组是明确有限 benchmark。它不是已经实现的全游戏 “21/21” 总表；如果教师要求显式总数量，建议只加一行 `Completed X / Total Y; Remaining Z`，不要重构任务板。尚未收到真实 wood/stone 事件的两条不能靠面板当作自然通关证据。

### E24 — Music Scoring：Small Fix，当前0，完成接线后1/1

`S/Story/Runtime/StoryBgmController.cs:136–192、230–288、310–318`：订阅 StoryBus、选择非空 clip 的 cue、双 AudioSource crossfade、优先级与默认恢复。六个独立配置候选：

| cue | start | end |
|---|---|---|
| stargaze | stargaze:start | stargaze:end |
| fireside | fireside:start | fireside:end |
| tea_danger | tea:offer | tea:accepted / tea:expired / chase:start |
| chase | chase:start | chase:end |
| basement | finale:gate_unlocked | story:finale_enter |
| finale | story:finale_enter | escaped / returned / give_up |

day1.story:376/399 与 day2.story:343/433 已实际 emit，MainLine/Chase/Finale 也有相应发出方；不是单凭注释的 `bgm:*` 占位判定。**缺口**：当前保存资源无组件 GUID 引用；类没有 RuntimeInitializeOnLoad 自动挂载；没有可检查的 cues clip 序列化值。WarnEmpty 会忽略 clip=null。原文必须有阶段音乐实际改变，不能拿未连接控制器直接算 Confirmed。

人工最短核查：选 Main/BGM_Player，看是否当前 Inspector 已挂 StoryBgmController、takeOverPlayer=true、至少两阶段 clip 不同且非空；若是未保存更改，保存后纳入新证据。然后正常触发 fireside/stargaze 听 crossfade。此项目未列 TODO，且不因近期新增而忽略。

### E25 — Sandbox Feedback / Sandbox Content：8 候选 → Plausible 5/6

安全练习及正确反馈本身已存在。下面的**解锁条件与成功检查分开**，避免原文明确禁止的一次 condition check 同时算 Mastery 与 Sandbox：

| # | 已进入的新教学上下文（前置） | 独立目标成功检查 → 反馈 |
|---:|---|---|
| 1 | d1_chores（换装后释放） | task_done:sweep_dust→L_d1_sweep_good |
| 2 | 同段 window teach | task_done:clean_window→L_d1_windows_good |
| 3 | 同段 plants teach | task_done:water_houseplant→L_d1_plants_good |
| 4 | d1_field（walk_done 后释放） | tilled:plot_*→L_d1_till_good |
| 5 | d2_sheep（morning_done 后） | sheared:sheep→L_d2_shear_done |
| 6 | d2_harvest（sheep_done 后） | task_done:harvest→L_d2_harvest_good |
| 7 | d2_lunch 的 chopping teach | chopped:carrot & chopped:tomato→L_d2_cook_chop_good |
| 8 | d2_lunch 的 soup teach | task_done:cook_soup→L_d2_cook_simmer |

TeachStep 在真正成功或已存在永久 seen 的完成状态才 Praise；超时 soft pass 不会乱赞。day2 的 harvest_skipped 也不会给成功表扬。这是本人实现的教学/识别/强化系统；底层农活由队友实现。

**唯一关键补证/判断点**：在首轮正常游玩中展示新教学交互上下文被解锁后，玩家安全练习并获得成功专属反馈。物理工具多数在此前也可操作；若教师将“new affordance unlocked”限定为此前物理上不可用，则这 5 分需改列 Small Fix，添加 staged interactable gating 后才可计分。B 的 5 分采用“新教学/反馈 affordance”是新内容的积极解释，绝不声称代码已有所有物理封锁。

### E26 — Unlock Reveal / Reveal Content：Small Fix，当前0

已有大量 intro 文本与阶段触发，但原文 R192 明确要求：阈值之后、机制所有 UI（包括 tutorial popup）出现之前，介绍 interface metaphor。不能把刚开始已可见的锄头旁一句台词自动当 reveal，也不能把同一句 Popup 无时序证据重报 Reveal。

现有结构便于补 5 个：室内 chores、农田种植、茶、剪羊毛、烹饪；先 reveal 文本、结束后显示该组对象/指示与教学 UI，5→3 分。尚未实现这个严格顺序，当前0，未来工作包计3。

### E27 — Secrets 1、Invisible Writing 2、Blacklight 2

`S/Finale/Shaders/FinaleHiddenWriting.shader:98–139` 两个真实 fragment 分支：

- `_ClueMode=1`：head→glyph 的方向与 floorDirectionWS 点积，按指定角度范围淡入；`S/Finale/Materials/Finale_FloorWriting.mat:32` 值为1，Scene :7321 有 `InvisibleWriting` 对象。不是普通透明材质。
- `_ClueMode=0`：使用 `_FinaleUVDirection` / lamp position，计算光束夹角与距离 alpha；`FlashlightBeam.cs` PublishUV 设置全局参数；`UVNote.cs:71–126` 额外做遮挡与读者方向/距离/持续时间检查。`S/Finale/Prefabs/UVNote.prefab`、Scene :1506 的六个 uvNotes 引用齐全。
- **Secrets**：隐蔽的 UV 查看 affordance→脚本 Evaluate/SetVisible→新铭文内容出现，符合 R195 “or otherwise cause new content to appear”。不以普通钥匙开门当 Secret。6 张 note 是同一种隐藏揭示系统，不把 Secrets 固定1分报成6分。

Invisible 与 Blacklight 均独立实现，extends 前置由地面角度字满足。允许同一隐藏机制支持不同类别的故事，没有原文禁止 Secrets/Blacklight 同时算；禁止重复的 Flag/Stat 和 Sandbox/Threshold 已另行遵守。

演示：先照白光看不到 UV 字、切UV出现；转开或遮挡消失；保持照射累计读到后信号只发一次。地面字另拍从两个观看角度显隐，不能拿UV画面证明角度字。归属自有 Shader、生成器、道具与读字逻辑。

### E28 — Level Transitions / Level Content / Door / Ranking：当前均0

MenuSceneFlow 加性加载 Indoor、Outdoor、NPC、Finale，并进行黑屏、出生点和模式切换；Finale 有冷/暖出口。**尚未找到**前关结束的可见 UI 同时 tally 已取得进度及 carry-over vs reset，因此 R200 的前置机制不满足。

- 有意义的挑战场景组：农场（Main+Indoor+Outdoor+NPC 作为一个游玩关卡）与 Finale（另一个 affordance 子集）→可形成 **2 scenes/levels，Level Content 1 分**。不把 additive 组成层凭名字直接当 4 个关卡，Menu 也不当独立挑战。
- 门/退出区域是进入下一阶段的 affordance，但 Door Affordance 要求已合格 Level Transitions；目前 **Small Fix 0，补结算后 +1**。
- Objectives Ranking 当前没用表现数据算等级，为 **TODO 0**。未来用现有时长/死亡/读字统计做 rank +2，但必须先补结算级 Leveling；本报告未来工作包包含这个依赖。
- Cold/Return 两个结局不等于 level-up 屏上的 Branching Routes，且当前两者没有同一合格结算屏选择下一关的链。

最短后续实现：农场→Finale 前显示本局完成阈值/身份信息、哪些保留/重置，再由门的继续操作提交；不用把加性场景架构拆成新系统。

### E29 — Achievements：TODO，当前0，计划13→5/5

EndingProgress 已记录结局与解锁，但原文 R208 要求条件脚本满足后**场景中出现 Achievement Trophy**。单独的完成 bool、菜单换样、日志或过场字幕不自动够。未找到符合这条完整定义的 1 个 trophy 实例，所以没有把已完成结局冒报 Achievement。

未来13个条件/奖杯建议（新增内容，绝非当前事实）：首次换装、完成家务、种下两种作物、首次泡茶、找到手镜、首次观星、首次剪毛、首次收获、首次做饭、完成夜间调查、读完六张UV字、Ending A、Ending B。每项独立 condition→一次性 trophy/persistent展示；不用做13套代码。该建议可复用已有信号/进度，但仍是新开发。

### E30 — Restart Option 1/1 + Quit Option 1/1

`S/Menu/Runtime/MenuController.cs:178` Revealed 把 Start 改为 Restart；:319–324 Quit 分支在 Player 调 Application.Quit（Editor 只日志）；:337 起启动新 run，`MenuSceneFlow` 黑屏加载、定位 WakeSpawn、BeginDay1。Finale 另有回到安全点重试（FinaleController 的 restart hold/死亡 checkpoint 链），所以 Restart 不只依赖通关才出现的按钮。

演示：Finale 手动重试→安全入口、农场菜单 Restart→Day1；Quit 在 Quest 中退出到系统。两项均自有，置信度高。不要把每个重试点重复报多个固定分。

### E31 — Inter-session Saves：Small Fix 0，完整后+3/3

现有实现远超过空 TODO：

- `S/Story/Core/StorySave.cs` Capture/Apply，包括黑板、数值、任务/时钟/奖励/身份。
- `S/Story/Runtime/StorySaveFile.cs:30–43` JSON 文件写临时文件再 Move；`NpcDirector.cs:635–686` SaveGame/LoadGame。
- `S/Menu/Runtime/EndingProgress.cs:16–80` 结局跨会话进度、有 .bak 回退；FarmLife 菜单据其恢复解锁。

官方 R219 还要求 UI button reload saved game。当前正常菜单没有明确 Continue/Load Saved Game 按钮；LoadGame 的 ContextMenu/F9 是调试入口，不算玩家 UI；Farm Life 是按已存解锁重新进入，不能冒称重载存档按钮。因此当前0；最短后续是接一颗正常玩家 Continue/Load 按钮并两次启动验证，不需要重写持久化。前置 Restart 已满足。

### E32 — Angle-dependent Sound Filtering：Small Fix 0，完整后+2/2

不能把普通3D panning 当 HRTF：`ProjectSettings/AudioManager.asset:16` 的确选了 **Meta XR Audio**，且 `S/Finale/Runtime/FinaleAudio.cs:59–63、271–282` 检查插件可用并令 spatial source.spatialize=true。核心能力已写。

但 `S/Finale/Data/FinaleConfig.asset:614` 的 `finaleAudio: {fileID:0}`；未找到实际 FinaleAudioConfig .asset；Finale Scene ChaserDirector.audioHub=0，未找到自动创建 FinaleAudio 的入口。仅选择项目插件不会让普通 AudioSource 自动使用它。已有原型，故由用户的 TODO 候选提升为 Small Fix，而非判定已达成。

最短补全：挂已有 FinaleAudio、绑定有效 config/clips，确认可用平台上的空间声源 spatialize=true；录头部左右转向及前后源差异，**录制左右声道必须分开**（R230 明确要求），mono Quest 录屏不能单独完成证据。

### E33 — GitHub Collaboration

本地 author 有 `hsc` 与 `Shicheng Hu`；`git show 3e86007` 同时能定位邮箱及作者。只读查询没有 fetch、merge、commit、push。仓库 remote 为 `https://github.com/Brunstud/FarmSide.git`。

#### Merge Conflict Management：Confirmed 1/3

`3e860075f649f9e9f58270f7b9e9c2d55a283f65`，作者 hsc，2026-11-22，两个 parent `ccd0ad6` / `74f04f9`。完整 commit message **明确列出 # Conflicts**：Shicheng_NPC.unity，以及 Jogging、WristDial、Bedtime、FreeTime、PlayerIdentity 等 .meta。合并提交保留了最终解决后的内容，可支持一次已处理冲突。

所有这些冲突合计只算 **一次 deconflict**；普通 merge/PR merge 不自动算。未找到第2、第3次同等级冲突清单，不把多个 merge 的数量直接报成3分。`git show --cc` 没给 Scene 的 combined hunk：说明可能在该文件选择了某个 parent 的解决结果；这不抹去明确冲突记录，但视频最好对比两个 parent 与最终文件，指出实际人工选择过的行/片段。

#### Code Review：Plausible 1（B）；候选全通过最高4（C）

官方必须：队友分支→PR，**合并批准前本人至少两条要求修改的 comment**，一个 PR 算一次。审批按钮/普通 commit/单条 LGTM 都不够。

可核查的队友 PR 候选共9个（不是已确认的9次 review）：
[#1](https://github.com/Brunstud/FarmSide/pull/1)、[#3](https://github.com/Brunstud/FarmSide/pull/3)、[#4](https://github.com/Brunstud/FarmSide/pull/4)、[#7](https://github.com/Brunstud/FarmSide/pull/7)、[#10](https://github.com/Brunstud/FarmSide/pull/10)、[#13](https://github.com/Brunstud/FarmSide/pull/13)、[#16](https://github.com/Brunstud/FarmSide/pull/16)、[#19](https://github.com/Brunstud/FarmSide/pull/19)、[#20](https://github.com/Brunstud/FarmSide/pull/20)。
本地 merge log 记录 Shicheng Hu 多次合入这些分支。优先检查 #19 / #20 的最近 handoff；B 的1分**以其中至少两PR符合两条评论要求为条件**；达到8个才可把此行改4分。

#### Revising Code from Feedback：Plausible 1（B）；候选全通过最高3（C）

本人 feature/npc 的候选6个：
[#6](https://github.com/Brunstud/FarmSide/pull/6)、[#8](https://github.com/Brunstud/FarmSide/pull/8)、[#9](https://github.com/Brunstud/FarmSide/pull/9)、[#14](https://github.com/Brunstud/FarmSide/pull/14)、[#17](https://github.com/Brunstud/FarmSide/pull/17)、[#18](https://github.com/Brunstud/FarmSide/pull/18)。

每PR必须找到队友 requested change→本人后续 commit 对应修改→merge 时间的顺序。B 先按两个合格PR条件计1；C 按最多6个候选中≥5个合格计3；没有8个候选，因此不报4。bugfix commit 或 handoff 修复叙述本身不证明是在 PR feedback 后、merge 前修改。

**访问结果**：GitHub connector 对 Brunstud/FarmSide PR20 的评论请求返回 API404/Not Found。本次没有拿到任何 PR 评论；404 不是证明 PR 不存在，也不是证明没有做审查。最短人工证据是登录GitHub，打开候选PR Conversation/Files changed，展开 resolved threads，以带姓名和时间的两条修改评论、后续 commit、merge顺序录屏。两个项目的条件分不可伪装为已经验证的次数。

### E34 — Design Rescoping：Plausible 2/2

本地有实质范围调整依据：`S/Docs/Design/Pacing_Plan.md`、`Design/Day3_Design.md`、`D3/Decisions.md`（D-01…后续决策）、`Guides/Implementation_Summary_D3.md`、`_Archive/D3_ImplementationPlan.md`。例如从 Day1/2 强流程转自由时间块、Day3 分层追逐/茶/委托、精简执行方案和对接契约，明显不是空口声称 rescope。Git 可追 `a4c82be`（Narrative Pacing）、`dcd1dd6`（Day3 Plan）、`5d80b41`（docs整理，**整理本身不当作第三次设计调整**）。

但 R242 要求 **Google Docs version/comment history 中同一姓名三个 timestamps/comments**。使用 Google Drive 技能检索 FarmSide，结果空；本地也未找到能唯一定位官方团队设计 Google Doc 的链接。无法据此宣布无历史。

唯一关键补证：在真实团队 Google Doc 打开版本历史或评论历史，依次展示本人三个与范围重定向有关的时间点/评论。Markdown 的三个 commit 不能替换这项明确视频要求。B/C 的2分有用户确认及本地设计演变支撑，仍须云端历史成立。

### E35 — Code Documentation：Plausible 2/2

实际文档包括系统架构/接口/DSL、状态设计、Finale、Menu、跨场景生命周期、开发/集成记录、信号账本、测试文件，以及实现中的 XML summary。入口 `S/Docs/README.md`，详见 Systems/StorySystem.md、Systems/Finale.md、Systems/Menu.md、Systems/EndingProgress.md、Guides/Guide_FlowAdjust.md、D3/Handoff.md 与 Handoff/Return_*.md；不是只有自动生成空壳README。

测试覆盖结构包括 Parser/CSV/Blackboard/Director、P0/P1/P2/P3、D3A/B/C/D、FlowLint/信号别名、菜单场景幂等与场景接线测试。共有648个 Test/TestCase attribute 出现，**没有在本次运行**。Editor 工具有 StoryImporter、Voice/TTS Export、SignalCatalogExport、IntegrationCheck、点位/Zone工具、Menu/Finale Builder 与验证器；它们不凭工具数量直接多加分，但构成成熟工程与文档证据。

官方文件 R243 缺完整定义；唯一关键外部问题是教师补充 Code Documentation 的完整要求。现有内容强烈支持2分候选，不能宣称满足未提供的隐藏规则。

## Part 4 — Recommended Contribution Summary

以下英文可直接作为 **Confirmed 范围**的草稿；按课程提交格式补自己的姓名、视频时间戳。Plausible 项不要在没补证前改写成无条件事实。

> I implemented FarmSide's data-driven NPC and narrative systems, including a three-layer Story/Reaction/Routine director, blackboard conditions, designer-authored multi-waypoint guidance, NavMesh path planning, player-responsive path changes, and contextual NPC dialogue, gaze and expressions. I implemented eight distinct NPC stats: energy, hunger, affection, trust, suspicion, detection, control and anxiety. My passive simulation includes activity-specific energy dynamics, hunger growth and proximity-based affection gain.
>
> I authored the Day 1–3 progression and integrated the indoor and outdoor gameplay events into NPC teaching, goal cues, error guidance, commission completion, rewards and audiovisual feedback. My claims include 21 distinct content-release conditions, 13 sequential goal cues, 16 feedback-producing affordances, eight visible path-affecting flags and 13 poke affordances. The underlying farming, cooking and animal-care mechanics supplied by teammates are not claimed as my own implementations.
>
> I built the VR menu interactions and scene lifecycle integration, four audio controls, manual height adjustment, restart and quit flows, automatic FOV restriction and its menu control. I implemented the inverted-hull item outline shader and its runtime application, and integrated the VRM character's MToon rendering.
>
> I implemented Finale's flashlight interactions, chaser behavior and randomized spawning, procedural spatial distribution, hidden UV inscriptions and angle-dependent floor writing. I also implemented procedural instanced grass and wildflower distribution for the menu. The prefabs claimed for Prefab Content are **NPC, Flashlight and Chaser**.
>
> I maintained architecture, integration and design documentation and authored automated test and Editor validation infrastructure. A local merge records one conflict-resolution event (3e86007). PR-review, feedback-revision and design-rescoping claims are submitted separately with their required external history evidence.

提交时附上两个重要计数说明：

- “21 content-release conditions” 使用原文允许的 story displays/interaction contexts；若教师排除叙事上下文，先按明确反馈修订相应子项，不伪称21个新工具。
- “13 passive dynamics” 的完整活动/条件表为 E15；不声称13个独立 stat。

如补证通过，可另加：

> My additional verified contributions include object-adjacent first-encounter teaching, safe practice feedback after newly available teaching contexts, a finite task-progress board, accessible outline colors, and teleportation lifecycle integration. My collaboration evidence demonstrates [N] qualifying code reviews, [N] feedback-driven revisions, and three named design-document history entries.

不要把占位 `[N]` 留在正式提交；只有真实 PR 合格列表确认后填写。Music Scoring 在当前仓库缺口解决前不写成已接线；可在补存 Inspector 状态并正常播放后追加一句 “I implemented phase-dependent music cues with crossfades.”

## Part 5 — Video Demonstration Checklist

本次没有拍摄、执行或声称已通过任何实机测试。下面是最少来回切换的证据采集顺序；先录干净游戏画面，再补 Inspector/GitHub/Docs，避免用调试按钮代替真实触发。

| 片段 | 最少操作与应记录内容 | 同时证明 | 需要 |
|---|---|---|---|
| V1 菜单/设置，约2–3分钟 | Initial Home 操作 Start/Settings/Credits/Back/Pause；解锁存档再拍 Farm Life/Restart。逐个poke六个不同用途slider，听四音量通道；调身高、FOV Off/High。不要把两个Back重复计数 | Poke 13、Confirmation菜单6、Audio4→3、Height、FOV slider、Restart/Quit入口 | **Quest VR 录屏**；Unity Inspector 补 Mixer/controls |
| V2 Day1真实教学，剪为约3分钟 | 换装后领路、扫地/窗户/盆栽；田里翻地、播种、施肥、浇水；录下一目标只在上一步后出现；字幕与工具同框 | Threshold/Lure、Popup候选、Sandbox候选、Flag；NPC正面表情/眼球追踪 | **Quest VR 录屏** + **Unity Play Mode** 可辅助 |
| V3 NPC路径/状态，约2分钟 | 跟随绕屋 via 路线，中途落后/阻挡；切到日常状态，展示计时找人/邀请、实际状态变化及响应；录 Inspector 中8个Stats及活动rate | Path Following/Planning、Passive、Stats、Ambient、Expressive Face | Quest；**Unity Inspector** 或 Play Mode调试状态面板 |
| V4 Day3到Finale，约2–3分钟 | 触发警报追逐→正确钥匙入锁、停止追逐；开门后空手进入被拒→拿关闭灯再被拒→开灯进入；Fireside书房错误另补10秒 | VisibleFlag/Flag、Hitbox候选、3个Error、真实解锁链 | **Quest VR 录屏** |
| V5 Finale手电/探索，约2分钟 | 空手按键对比持灯；toggle、UV、focus、调宽、flash；光照冻结机器人；白光不显UV字、UV显字、移开隐藏；换角度看地字 | Prop5→2、Prefab、Secrets、Blacklight、Invisible Writing、Flags | **Quest VR 录屏**；Shader/Material Inspector补证 |
| V6 生成/委托/重试，剪辑约3–5分钟 | 保留一段连续等待随机后方刷新；录seed/keep-out、草甸实例与机器人spawner配置。十类委托逐类先发布再自然完成、等待回复；不要积压超过3条。最后Finale Restart、通关后的菜单Restart和Quit | Wild、Intermittent、Procedural、Confirmation10、Scoreboard候选、Restart/Quit | **Unity Inspector + Play Mode**，Quest体验/退出 |
| V7 外部工作证据，约2分钟起 | PR逐个展示本人两条修改comment及批准/merge时间；本人PR展示队友反馈→修订commit→merge；冲突merge双parent和结果；Google Doc三个姓名时间点 | Code Review、Revising、Merge Conflict、Design Rescoping；文档/测试入口 | **GitHub PR 页面**、**Google Docs 历史**、只读Git |
| V8 有条件补录 | 若BGM已有未保存配置，保存后正常进入两个阶段听切歌；若补HRTF，录左右声道独立的转头对比 | Music Scoring / HRTF 后续验收 | Inspector、Quest或立体声采集；当前不算已完成证据 |

逐项补充：

- Toon：拍衣服/身体材质实际 MToon Shader 与分段阴影；不要只拍角色全貌。
- Outline：两个关键道具同时显示cyan/yellow边线；Inspector显示FarmSide/OutlineHull，并记录两种色觉模式验证。
- FOV：要有人工摇杆移动、停止、真实原地转头的对照，说明只对人工移动收窄；Quest双眼遮罩不能只用Scene视图替代。
- Popup：首次展示必须把文字与对应新机制物体放在同一空间画面；后续重复提示不填新的计数格。
- Sandbox：在上下文解锁前/后对照；正确结果触发表扬，错误/超时不应产生成功反馈。
- Progress：完整板面要拍清，显示完成和剩余，而不是只截某个已打勾任务。
- 协作：先保证最低档的2+2 PR，再扩展至8 reviews/5 revisions。无需录每个普通commit。
- Build Profile：`ProjectSettings/EditorBuildSettings.asset` 当前全局Scene列表缺 Menu/Finale，源码 MenuSceneFlow 也会检查缺项。实际Quest Profile可能Override；先在有效Profile只读确认列表，录屏前由项目所有者处理配置。这不否定Editor已接线机制，也不能当APK必然可启动。

## Part 6 — Low-Cost Improvements

以下是**建议，不是本次修改**。D=24 是这张表指定、依赖闭合、相对 C 不重复的未来工作包；不是把整个Rubric剩余所有功能都假想完成的理论值。“Small Fix”虽已有核心，仍需未来工作才有新增分，因此单列状态但在D工作包中列入。C已经包括的Popup/Sandbox/Colorblindness等补证不再算新增分。

| 优先级 | 工作 | 主要状态 | 预计新增分数 | 修改工作量 | 体验提升 / 完整计分条件 |
|---:|---|---|---:|---|---|
| 1 | 保存/补上现有BGM_Player的StoryBgmController与非空cue clips | Small Fix | **+1** | 极小：已有状态则只需保存；否则挂组件/填clip | 阶段音乐可感知；以已有Threshold为前置 |
| 2 | 玩家菜单 Continue/Load Saved Game 接现有 LoadGame | Small Fix | **+3** | 小：一个按钮与禁用/可用状态，跨两次启动验证 | 无需重写存档；Restart前置已满足 |
| 3 | 补全Plain Font目标集合 | Small Fix | **+2** | 小到中：菜单/任务板/字幕的文本覆盖与字体映射 | 全游戏关键文字真正可读；不是只变预览 |
| 4 | 在同一覆盖集合应用全局字号 | Small Fix | **+1** | 小，依赖上一行Simplified Text | 避免VR远处字过小；不要只调设置页 |
| 5 | 将High Contrast设置扩展至自有关键UI/提示 | Small Fix | **+2** | 小到中：颜色覆盖/对比表 | 菜单/任务/关键显示跨场景统一 |
| 6 | 挂现有FinaleAudio、配置实际clip与HRTF源 | Small Fix | **+2** | 配置小，立体声采集验证中 | 声源方向更清晰；须真实HRTF和左右分轨录像 |
| 7 | 两关之间加完成/保留/重置结算 | Small Fix | **+1** | 小到中：复用CopyRegistry/Blackboard数据及一页UI | 解锁Level Content（2关→1）；这是Ranking的必需前置 |
| 8 | 把现有继续门动作接在合格结算之后 | Small Fix | **+1** | 极小，依赖上一行 | Door Affordance的Level Transitions依赖闭合 |
| 9 | 13个已有事件条件对应一次性场景trophies | TODO | **+5** | 中：共用组件与13个数据项/显示位 | 收集感、回顾成就；具体13条件见E29，不能只有toast |
| 10 | 对已有时长/死亡/读字统计计算rank | TODO | **+2** | 小到中，依赖第7行合格Leveling | 清晰总结表现；不是给结局硬贴S/A标签 |
| 11 | 新机制物体/交互最初隐藏，逐步释放并解释 | Small Fix | **+1** | 小到中，限定教学组 | 达到严格Tutorial Progression；同时稳定既有Sandbox候选但不重复加5 |
| 12 | 5个解锁后、对象/UI前的metaphor reveal | Small Fix | **+3** | 小到中，需时序及5条文本 | chores / field / tea / sheep / cooking；5→3；不能复用已经同时弹出的Popup偷计 |
| | **D 合计** | | **+24** | | A–C中的点数均未再次加入 |

D依赖核对：Music→现有Mastery；Saves→现有Restart；字号→新增字体模式；Door/Ranking→本表新增Level Transitions。没有计算Idle Progress或不存在的Leveling父级固定分。若把整包都完成，且C全部验证，合计上界为93+24=117；**117不是当前分数，也不是承诺课程最终认定**。

另外几项无需或几乎无需开发的高回报工作：

- GitHub/Google历史补证可保住 B 的4分及 C额外5分，不能记成“新增开发分”。
- 合格Popup录像最多保住B中的3分；Sandbox解释/解锁对照保住5分；任务板benchmark证据保住1分。它们均已在B，补证不重复加。
- Error下一档5→2：当前3项，若为早睡和锁门各加**明确失败原因+具体修正动作**可再+1；本表D没有纳入这两个新增catch，因为实际方案尚待决定，不能既写“可选”又加到24。
- Audio当前4个，下一档5个→4分，只需新增一个**独立Mixer元素**的可用slider（例如Dialog），可+1；未把同一参数的重复控件凑数，也未纳入本次D包。
- Inter-session Saves已有基础且+3性价比高；若仍按用户偏好低优先级，可后排，D相应从24改为21。无需为了小分重构Director或切换Scene架构。

## Part 7 — Unverified Questions

只保留不能由当前磁盘源码/已有文档解决的问题。已确认的缺口（BGM无保存绑定、FinaleAudioConfig未赋值、无完整level tally）已在Small Fix写明，不重复伪装成“再找找代码”的问题。

| 问题 | 影响 | 最短人工验证 |
|---|---|---|
| 当前Unity是否保留尚未保存的BGM组件和非空cue？ | Music从Small Fix转Confirmed +1 | Main/BGM_Player Inspector截图/保存已有状态；正常进入两阶段听切歌 |
| Quest双眼下FOV/Outline Shader实际显示及色觉区分是否正确？ | 3项已Confirmed机制的交付录像；Outliner Plausible2 | 人工摇杆/真实转头对照，Off/High；两道具并列，用两种色觉检查 |
| 8个首次教学字幕是否空间上贴近对应对象？ | Popup Plausible3 | 用新run逐个首次触发，物体和字幕同框 |
| 教师是否接受叙事显示/互动上下文作为Threshold；各活动条件作为独立Passive Dynamics？ | Threshold7及其依赖、Passive差额2 | 提交E20/E15清单和原文R171/R108–110，要求按实际计数单位判定；不另找网络版Rubric |
| 新教学上下文的安全练习是否被接受为“unlocked affordance”？ | Sandbox Plausible5 | 拍上下文前后+成功专属反馈；若只接受物理解锁，按Part6做局部gating |
| R15的body-goal示例能否用于Hitbox Content的两个出口？ | Hitbox Plausible1 | 冷/暖门body-zone与钥匙三个独立操作，教师确认同段示例适用 |
| 有限任务板的完成勾选/剩余清单是否足够“displays how many”？ | Scoreboard Plausible1 | 拍清当天整板/全部目标；若要求数字，补一行完成/总数/剩余 |
| 正式农场是否有可用指向预览瞬移，集成归属能否申报？ | Teleportation Plausible1 | Quest指向有效surface→preview→落地；说明XRI与本人生命周期代码分工 |
| 至少2/最多8个review与至少2/最多5个revision是否满足全部时间和评论条件？ | B计2分；C再多5分 | 登录GitHub，按E33候选逐PR勾“本人2条修改评论/批准前”或“队友反馈→本人修改→merge前” |
| 团队Google Doc有本人3条范围调整comment/版本时间点吗？ | Design Rescoping Plausible2 | 打开真实团队设计Doc的clock/comment history，展示姓名和3个相关时间点 |
| Code Documentation完整官方定义是什么？ | Plausible2 | 课程原文R243只有标题；请教师提供缺失段，再用现有架构/接口/测试文档核对 |
| 实际Quest Build Profile是否Override并包含Menu/Finale？ | 最终演示可达性，不凭缺终端运行把机制全部归零 | File→Build Profiles查看当前Android/Quest Scene List，确认Main首个且Menu/Finale启用 |

### 分数复核账本

| 状态/部分 | 组成 | 小计 |
|---|---|---:|
| Confirmed：交互与反馈 | Poke4 + Prop2 + Confirmation5 + Highlight3 + Multimodal1 + Face2 | 17 |
| Confirmed：Shader与设置 | Outline1 + Toon2 + Audio3 + Height2 + FOV Slider1 + FOV1 | 10 |
| Confirmed：模拟/生成 | Prefab1 + Stat3 + Wild1 + Intermittent1 + Passive4 + Procedural2 | 12 |
| Confirmed：AI | PathFollowing2 + PathPlanning3 + VisibleFlag2 + FlagContent3 | 10 |
| Confirmed：学习/目标 | Threshold7 + Error1 + Lure4 | 12 |
| Confirmed：探索/暂停/协作 | Secrets1 + Invisible2 + Blacklight2 + Restart1 + Quit1 + Conflict1 | 8 |
| **A** | 17+10+12+10+12+8 | **69** |
| Plausible：玩法候选 | Hitbox1 + ColorblindnessOutliner2 + Teleportation1 + Popup3 + Scoreboard1 + Sandbox5 | 13 |
| Plausible：历史/定义候选 | Review1 + Revising1 + Rescoping2 + Documentation2 | 6 |
| **B** | 69+13+6 | **88** |
| 仅C的候选历史升档 | Review (4−1) + Revising (3−1) | 5 |
| **C** | 88+5 | **93** |
| **D** | Part6十二项未来工作（依赖闭合） | **额外24** |

**审计限制**：静态源码/资源追踪不等于实际Quest验收；没有运行Unity或自动测试以避免本任务禁止的导入/资产写入。报告已将缺接线、缺平台录像、缺外部历史及Rubric原件缺定义分开。无论最终采用哪项合理解释，均不应把队友玩法底层、普通commit数量、数据声明数量或TODO台词当作已实现的个人分数。

