# D3 精简执行方案（FastPlan）· 2026-11-21

> 目标：课程项目，**核心功能优先、少 token**。以 [Decisions.md](Decisions.md) 为设计依据（D-01…D-22 不变），但**执行不再按 ImplementationPlan 的 14 批 / 每批 Progress + 全套回归**，改成下面 5 个会话。冲突时以本页为准。
> 旧 Day3_Design.md v0.1 的 2 min/s、全世界重置等已被 Decisions 退役；时钟以 D-02 的 3 min/s 为准。

## 1. 先砍什么（省 token 的大头）

| 砍掉 | 原因 / 替代 |
|---|---|
| 每批独立会话重读 README + Handoff + 计划 + 决策 + 接口台账 | 每次会话 prompt **自带本批要点**（我写），只允许 grep Decisions 指定 D 编号；禁读下面"禁读清单" |
| 每批 `Progress/D3-XX.md`、更新 IntegrationContracts / 计划 / 专项文档 | 每批只在 `Handoff.md` 追加 ≤ 20 行（改了哪些文件、新信号、你要在 Unity 做什么、已知缺口）。文档同步由我最后一次做 |
| Editor / Quest 验收矩阵、跨场景回归 | 你每批用调试面板玩 10 分钟；把 Console 红字 / 现象粘回来 |
| 大量 EditMode 测试 | Claude 不能开 Unity，测试写了也没人跑。每批最多 1 个测试文件，只测纯逻辑（状态数学、追逐状态切换） |
| StorySave 迁移 / 旧档兼容 | 总脉络已定"没有存档、每次新游戏"，整块跳过 |
| D-07 手中关键物品释放 | 暂不处理（物品随 rig 走），记为已知限制 |
| D3-12 动态 Routine（邀请引路、活动权重重构） | 现有 DailyPlanner 已能日常；最后有余力再做 |
| D3-09 完整点击系统 | 只保留 `Hm?`；茶用"接过杯子"代替点击（见 §3 C） |
| 追逐：Ambush、重入位置搜索、压迫曲线、声音 | 失去视野 → 最后目击点局搜 → 巡航；庄园外在出口守候 |
| 尾随的精细规则、闪现 | 只做"从玩家视野外接近 + 被看到圆场" |

**禁读清单**（每个 prompt 里写明）：`StorySystem.md`(107 KB，只许 grep 具体语法)、`Finale.md`、`KuriCharacterBible.md`、`Menu.md`、`Progress_P0/P1/R1.md`、`IntegrationContracts.md` 全文。

## 2. 会话安排（一次一个，顺序执行）

| 会话 | 内容（对应原批次） | 模型 / 强度 | 产出你能验收的东西 |
|---|---|---|---|
| **M1-lite** | #009 到点停稳、#003 开门流程、#011 跟随 3 m（#010 步态并入 B） | Sonnet 5.5 / high | 引路不卡、过门自然 |
| **A 时间·状态·死亡** | D3-01 + 02 | Opus 5.5 / high | 3 min/s 时钟接 D2→D3；Control 只在"被发现"时加；Hunger 按游戏时间；08:00 日刷新事件；床睡到 08:30；三种死亡走同一入口（Tea→次日 08:30 床边、Chase1→正门检查点、Finale 不动）；上限 80/80 |
| **B 追逐核心** | D3-03 + 04（含 Jog/Run 步态） | Opus 5.5 / high | 面板一键让她追你：看丢→局搜→巡航；庄园外出口守候；按 Anxiety 变速；抓住→死亡入口 |
| **C 危险茶·主线·地下室** | D3-05 + 06 + 07 | Sonnet 5.5 / high | Control=100→茶→接杯/30 秒超时→取刀追逐；正门警报→追逐；旧钥匙入锁→停追逐→地下室哭诉→自由进入 Finale |
| **D 找人·委托** | D3-10 + 11（+ Hm?） | Sonnet 5.5 / high | 定时找人/查看/尾随圆场；任务板（≤5 条，能复用 Yunfan 清单就复用，否则只显示的 TMP 板）；6 类委托用已有信号 |
| **F 修复** | D3-13 精简版 | Sonnet 5.5 / medium，按需多轮 | 你整局走通后的 bug 清单 |

**到 C 结束 = 可演示的完整主线闭环**（用调试信号驱动队友未交付的事件）。D 是第二加分点；时间紧就砍 D 的尾随和委托奖励细节，也别砍 A–C。

不并行：A、B、C 都改 `NpcDirector`，并行必冲突。

## 3. 各会话要点（我据此写 prompt）

- **A**：D2 末尾 `clock flow 3`；日期事件（跨 08:00 只发一次，睡眠跳时与自然流逝共用）；Control 增量参数（每次"发现判定"+X，删掉历史 suspicion 积分与死亡下限）；死亡协调器 `RecordDeath(cause)` 重入保护；Tea 睡眠式：时钟到 08:30、床边醒来；Chase1：玩家回正门检查点、她回厨房；复活后 Control/Anxiety = min(死前, 80)；床 22:00–08:00 可睡，其余播心声；输入口 `SleepBlocked`（茶/追逐时禁睡）。
- **B**：一个 `ChaseTask`（Prepare/Chase/Lost/Search/Patrol/Caught/Exit），只在真实视线内更新目标，抓捕 1 m·0.4 s·无遮挡；Estate StoryZone 内外判定 + 出口守候点；局搜取 NavMesh 可达随机点 2–3 个；巡航在 D-10 候选点里选（缺的点跳过并警告）；步态按 Anxiety 四档，前三档 Jog、仅 100 档 Run（需要你先导入 Jogging 动画，沿用 root motion）；调试面板加"开始/停止追逐"。
- **C**：茶——Control≥100 一次挂起（睡着等醒）→ 灶台 `Making tea...` → 持杯找人 → 递杯 30 真实秒 → **玩家接过杯子（XR 抓取）= 喝下 = Tea 死亡**；超时：借口加糖、放杯取刀、从最后目击点转入同一 `ChaseTask`。主线信号走调试面板：`fuse_installed`→`item_pickup:gate_key`→`gate_open:front`→警报立即追逐（已在茶追逐就地升级，不重 Prepare）→`item_pickup:old_door_key`→旧门插钥匙→停追逐→她闪现到地下室入口点、走到演出点、收刀、Cry 与挽留台词→玩家自由入内，由原 Finale 接管。
- **D**：找人/查看两个真实秒计时（D-17 数值）；`seek` 到对话距离；Control 60–79 概率尾随，80+ 更高：从玩家视野外接近，被看到 1 s 后圆场；`kuri:hm` 表现（停下转头 + "Hm?"）；任务板五行、完成变绿勾划线、08:00 清已完成；委托池 6 类用现有完成信号（`watered:*`、`task_done:indoor_sweep`、`gift:tea`、`served:*`、`task_done:harvest`、喂羊待信号），仅计发布后的匹配信号，奖励 Affection/Trust。
- **所有 prompt 的固定头部**（沿用既有规则）：只改 `Assets/Shicheng/`、不动 git 状态、不开 Unity、不手改 .unity/.prefab、英文注释 / 中文报告、玩家可见对白英文带 tone 与中文注释、只补缺点位不清理用户对象。再加两句：**"不做超出本批要点的严谨性工作；遇到不确定就选最简单实现并在报告里写明；报告 ≤ 20 行，写进 Handoff.md，不新建 Progress 文件，不改接口台账。"**

## 4. 你要做的（几乎不花 token）

1. 每批结束：打开 Unity 看有没有编译错误 → 面板玩 10 分钟 → 把现象 / 红字发回。
2. 点位：Estate StoryZone、出口守候点、地下室闪现入口 / 演出点、`Chase1_Checkpoint`（正门）、`knife_rack`、`kitchen_stove`。工具只补缺，你摆。
3. 队友（你自己发）：Yunfan —— 床点击事件、保险丝供电信号；Zijian —— 正门锁、迷宫旧钥匙。没交付就一直用调试信号，最后一天再换真实的。
4. 先导入 Jogging 动画（Mixamo "Jog Forward"，不勾 In Place）。

## 5. 砍线（时间不够时按序放弃）

闪现入口的演出细节 → 尾随 → 委托奖励 → 任务板视觉（改口头） → 巡航（只留局搜 + 守候）→ D 整块。**A、B、C 与终局交接必须保住。** 功能冻结后留最后 3–4 天写 Design Vision Doc / Technical Design Doc / Story Points 证据，文档由我根据 Handoff 报告一次性起草。
