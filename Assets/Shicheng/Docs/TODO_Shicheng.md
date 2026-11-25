# FarmSide · Shicheng 待办清单

更新：2026-11-24（R1 队友回传已合入；V0.2/V0.3 计划见 [D3/V03_UnifiedPlan.md](D3/V03_UnifiedPlan.md)）。依据：[D3/Handoff.md](D3/Handoff.md) 的 F1 / F2b 报告、[Handoff/Handoff_README.md](Handoff/Handoff_README.md)。旧版（含 S1 / R2 勾选细目）存档在 [_Archive/TODO_Shicheng_2026-11-21.md](_Archive/TODO_Shicheng_2026-11-21.md)。
改流程时看 [Guides/Guide_FlowAdjust.md](Guides/Guide_FlowAdjust.md)。

## 1. 我在 Unity 里要做的

- [ ] **点位摆放**：`maze_entrance`、`maze_return_gate`（仍 configured=0，巡航会跳过并警告）；核实各点在 NavMesh 上可达、`estate` 覆盖全庄园；摆好后 Confirm Selected Story Points → Validate → 保存 Shicheng_NPC。
- [ ] **Add Task Board**（FarmSide/Tools/Build/Story/）：先确认 `task_board` 点，再建 Prefabs/TaskBoard；之后保存场景。
- [ ] **Register Day 3 Scripts**：把 d3_tea / d3_main / d3_social 补进 FarmNpcContent 和已开场景的 NpcDirector。再跑 **Add Day 3 Props**（只建 `D3_Knife`）。
- [ ] **ItemCatalog 规则**：`gate_key` / `old_door_key` 的 nameContains 仍为空（真实拾取认不出）；Validate Item Catalog。旧 `tea_dangerous` 条目和 `D3_DangerousTea` prefab 可手删。
- [ ] **手电 / 刀**：刀的 holdPosition / holdEuler 在 ItemCatalog 里调；手电等队友交付后接入。
- [ ] **旧钥匙**：在 Finale 场景里把旧钥匙放到 `OldDoorKeySpot`（Zijian 只做台子）。
- [ ] **校准 `playerRefSpeed`**：F1 读玩家连续移动的 m/s，填进 NpcStatsConfig → Chase。
- [ ] **Jogging 动画**：运行 Add Jog To Locomotion Animator，m/s 填 `jogClipSpeed`；检查 `X Bot@Jogging.fbx` 的导入 / Root Motion。
- [ ] Test Runner：跑 FlowLintTests 与全套（工作目录须为项目根）；基线 8 个离线失败不算。

## 2. 等队友回传（R2）

- [ ] **Yunfan R2**（[Handoff/Handoff_Yunfan.md](Handoff/Handoff_Yunfan.md)）：三册书 `book_read:*`（P0）、挂钟读 GameClock（P0；他若理解为真实时间会回传疑问）、书房暗门 NavMesh（回传实际做法 + 点位名）、午餐 / 壁炉座位位置（我摆 PlayerAnchor_Lunch / Fireside）、留声机（P1）、`knock:study`（P1）。
- [ ] **Zijian R2**（[Handoff/Handoff_Zijian.md](Handoff/Handoff_Zijian.md)）：`collected:wood` / `mined:stone`（P1）、`Sheep_Clover` / `Sheep_Mallow` 命名（P1）。
- [ ] 回传后用 [Handoff/Handoff_Return_Template.md](Handoff/Handoff_Return_Template.md) 核对；R1 已完成并归档（[_Archive/Handoff_R1/](_Archive/Handoff_R1/)）。

- [ ] **V0.4.1 新增**：Yunfan k)–m)（前任手记 / 食谱 / 花冠 / 书房遮挡检查）；Zijian f)–g)（Sora 主墓 + 花环 P0、羊圈 / 迷宫纸条）。计划见 [D3/V041_Plan.md](D3/V041_Plan.md)。

## 2b. S2–S8 手动步骤（待各会话报告后补）

- [ ] S2 Ending B + 音乐核心 + 标题同步：待补（导入《夢灯籠》→ 标记 `firstVocalSample` → 头显看一遍）
- [ ] S3 共用 Routine + Day 3 修改：待补
- [ ] S4 其余 BGM 槽位：P1 已写 `Assign BGM Clips` 菜单（待在 Unity 里跑一次并保存 Main；B07 / B08 / B10 / B11 / B12 仍无曲）
- [ ] S5 Day1/Day2 剧本 P0 改写：待补（逐句审英文）
- [ ] S6 Menu + VR 锚点 + 星星：代码与脚本已接（见 D3/Handoff.md「S6」）；待你：跑两个菜单工具、摆 3 个 PlayerAnchor、Quest 测晕动
- [ ] S7 TTS：待补（先听样例再批量）
- [ ] S8 回归 + 文档同步：待补

## 2c. V0.4.1 我方（O1 → O2）

- [ ] O1 NPC 换装系统（Opus 5.5 / high）；手动：跑 Setup Outfits、逐套看、确认 NPC_Baker = 厨房服
- [ ] O2 剧情接线（Sonnet 5.5 / high）；手动：审 `L_d1_change` / `L_d1_graves_flowers`、摆 `grave_sora_focus`

## 3. 整局试玩

- [ ] Unity 验证 F1 §⑥ 的 6 项（追逐中不停顿说话、茶流程看门狗、保险丝 / 钥匙心声、Finale 接管、`ending_b_kuri_wait` 可达、FlowLint）。
- [ ] Day 1 → Day 2 → Day 3 → 结局 A / B 整局试玩（Editor，再 Quest）；Console 红字 / 现象回传。
- [ ] 待你拍板（F1 ③）：正门警报只读观察器（B 方案）、危险茶 `seek` 超时、结局 B 屏蔽是否读磁盘进度、追逐期间冻结 detection、巡航加 `Chase1_Checkpoint`。

## 4. 文档（课程交付）

- [ ] Design Vision Doc
- [ ] Technical Design Doc
- [ ] Story Points 证据（点位清单 + 场景截图，见 [StoryPoints.md](StoryPoints.md)）

## 5. 低优先级遗留

- [ ] #005 点击栗子互动；#014 午夜交谈压缩；台词统一改（含 `L_d2_cook_wash` 顺序）。
- [ ] 手中关键物品释放、普通灯关闭（等队友接口）；委托跨存档；VR 调试面板按钮。
