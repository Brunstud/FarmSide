# V0.4.1 执行计划 · 前任线索 / Sora 墓 / NPC 换装（2026-11-25）

来源：`Docs/Imports/V041_Clues_Outfit_Source.md`（交接包主文档，原样存档）。本页只记**怎么做、谁做**。

## 1. 决定

- 线索（N01–N09、H01–H07）与 Sora 墓美术**全部交给队友**，写进 `Handoff_Yunfan.md` k)–m) 与 `Handoff_Zijian.md` f)–g)；不发信号、不加门禁，交互方式由队友自定，我方不调、不接。
- 不做：N05 观星小星图、N06 采购清单；E01 / E02（床头、农田纸条）已有，不重复。
- 我方只做两块：**NPC 换装系统**（O1）和**剧情接线**（O2：Day 1 茶后换观星服、墓地启用 Sora 台词、各天衣服切换）。
- 四套服装资源已在 `Characters/`：`NPC_Farm`（农活）、`NPC_Stargaze`（观星）、`NPC_Baker`（厨房，O1 已看贴图：黄围裙 + 巧克力糕点裙，待你目视确认）、`NPC_Sleepwear`（睡衣）。`AvatarLoader.SetAvatar()` 已留好换模型入口。

## 2. 与源文档不同的地方（简化，已按你的"工程量小"原则）

| 项 | 源文档 | 本计划 | 原因 |
|---|---|---|---|
| C01 Day 1 茶后 | 书房关门换观星服 | **同左** | 玩家醒着，必须遮挡 |
| C02 Day 1 晚 → Day 2 晨 | 进书房换厨房服 | **在睡眠黑屏里换**，不要求进书房 | 黑屏本身就是遮挡，少一个导航依赖 |
| C03 Day 2 下午睡衣 | 休息结束出来前换 | **她进书房休息时就换**，出来已是睡衣 | 敲门 / 到点 / 早接触三个出口都不用再处理 |
| C04 Day 2 夜 → Day 3 晨 | 进书房换农活服 | **在睡眠黑屏里换** | 同 C02 |
| 死亡 / 重来 | 未写 | 复制体醒来（黑屏）直接设为对应阶段的衣服 | 否则读档 / 重来会穿错 |

## 3. 换装允许的两个窗口（O1 的核心规则）

1. 栗子在书房内、门关好、玩家视线射线被挡住。
2. 屏幕完全黑（睡眠闭眼 / 死亡重来 / 结局转场）。

两个都不满足就**等**；等超时只告警并保持原服装，**绝不在玩家面前切，也不卡主线**。

## 4. Session

| Session | 内容 | 模型 / 强度 | 前置 | 你的手动步骤 |
|---|---|---|---|---|
| **O1 换装系统** | `NpcOutfit` + 四套服装按需加载 + 遮挡判定 + DSL `outfit <key>` + 阶段默认服装 + 校验工具与测试 | Opus 5.5 / high | N1、N2 已合入 | 跑 `Setup Outfits`；Play 里逐套看（动画、眼神、口型、手持物）；确认 `NPC_Baker` 是厨房服 |
| **O2 剧情接线** | `day1.story` / `day2.story` 接 C01–C04；启用 `L_d1_graves_sora`；`grave_sora_focus` 点；文档同步 | Sonnet 5.5 / high | O1 完成；Zijian 回传 `Grave_Sora` 位置（没回传也能做，点先留 (0,0,0) 不触发） | 审 2 句新台词；摆 `grave_sora_focus`；整局看一遍 |
| 队友 | Handoff 新增条目 | — | — | 回传后核对 |

O1 → O2 串行（都改 NPC / story，不并行）。

## 5. 待你审的台词（TTS 在你审完前不生成）

| ID | 英文 | tone | 中文 |
|---|---|---|---|
| `L_d1_change` | `[think]Just a moment. I'd like to get changed before we go.` | gentle, a little shy, casual | 稍等一下，出发前我想换件衣服。 |
| `L_d1_graves_flowers`（可选） | `[sad]She loved these little blue flowers. I still bring her fresh ones.` | soft, fond remembrance, steady and unforced; a small breath, no overt sobbing | 她很喜欢这些浅蓝色的小花。我现在还会给她带新鲜的花。 |

已有的 `L_d1_graves_sora`（"She stayed till the very end…"）直接启用，不改字。墓地里 Sunshine 首次出现的位置（`L_d1_graves_today`）**不动**。

## 6. QA 重点

- Day 1 茶后：她进书房 → 门关 → 出来穿观星服 → 才开始领路；玩家站在门外怎么转头都看不到切换。
- Day 2 下午三个出口（敲门 / 到点 / 提前接触）出来都是睡衣，台词不重复。
- 睡眠 / 死亡 / 读档后第一帧服装正确，不闪。
- 换装前后：根对象、NavMesh、手势惯用手（左手递物 / 持刀）、口型、眼神、字幕锚点不丢。
- Menu 栗子不受影响。
- Day 3 起不做每日动态换装（本轮只保证 Day 3 初始是农活服）。

## 7. 风险

| 风险 | 对策 |
|---|---|
| Quest 内存：4 套 VRM 同时常驻（单文件 20–26 MB，运行时更大） | O1 只保留当前一套，其余按需加载；报告写明做法 |
| 换模型后 Gaze / 口型 / 手持挂点丢引用 | 表情 / 眨眼 / 口型走 `AvatarLoader.SetAvatar` 事件；NPCMotor / NPCGaze / 手持挂点不订阅该事件，由 `NpcOutfit` 直接重绑（清单见 Systems/Outfit.md） |
| 书房窗户 / 缝隙露馅 | Yunfan m) 检查 + 代码里的视线射线双保险 |
| 睡眠转场与换装抢时序 | 换装只在"全黑"窗口执行；转场代码只加一处：服装没加载完时 SleepController 最多多黑 3 s |
