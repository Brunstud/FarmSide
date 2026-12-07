# V0.5 T3 阶段时间线与演示床跳转回执

## 与种子表的不一致（以 .story 真实值为准）
- D2 时刻：`d2_sheep` 10:30、`d2_harvest` 11:00、`d2_lunch` 11:30（均与种子表不同，已保留生成值）。
- 剧本实际多出的 once 阶段：`d1_afternoon`(14:30)、`d1_goodnight`(23:30)、`d1_bedtime`(signal)、`d2_morning`(08:30)、`d2_afternoon`(12:00)、`d2_investigate`(22:30, 种子表写“深夜”)、`d2_return`(00:10, signal)。
- 已确认决定：时间优先于信号仅对外部设时间（调试面板/演示床）生效，剧情自身 `clock jump` 不触发跳转；玩家可见文本全部使用英文。

## 依赖清单会卡住的项（见 Docs/V05/StageDependencies.md）
- `seen.*` / `held.*` 跨阶段读键无硬性死锁，但以下阶段依赖现场实物交互：`d1_dress`(衣柜)、`d1_chores`(扫尘/擦窗)、`d1_field`(农田播种)、`d1_tea`(茶壶/炉/杯)、`d2_lunch`(胡萝卜/番茄/两盘)、`d2_fireside`(柴火/收音机)、`d2_investigate`(镜卡/红书/书房钥匙/保险箱，纸条未读有超时兜底)、`d3_gate`(正门钥匙)、`d3_finale`(手电/入口)。`d2_harvest` 缺熟作物约 90s 超时继续。

## 作者在 Unity 里要做的事
1. 跑编译与 EditMode 测试：`Window > General > Test Runner` 运行 `StageTimelineTests`（共 8 个 `[Test]`/`[TestCase]` 用例，覆盖 13 组输入；本次离线仅做静态审查，未跑 Unity 编译）。
2. 如需改阶段中文/英文依赖文档，可跑菜单 `FarmSide > Story > Regenerate stage timeline`（注意重新生成后请确认 `StageTimeline.csv` 保持英文标签）。
3. 菜单 `FarmSide > Story > Create or select DemoOptions` 检查 `Assets/Shicheng/Story/Demo/Resources/DemoOptions.asset`；需要演示床跳转时勾选 `bedSkip`（默认 `false`）。

## Quest 上如何验证
- 调试面板（`StorySignalPanel` / `StoryDebugVrPanel`）：测试 `Set Time`、`Enter`（含 `Assume occurred` 与 `exact`/`approx`）、以及任意天的独立 `Skip Today`。
- 演示床跳转（开启 `DemoOptions.bedSkip` 后）：D1/D2 白天点床弹出英文 `Rest a while?`，分别测试 `Rest a while` 选阶段、`Skip today -> Day N+1, 08:30`（WakeSpawn 睁眼、栗子从 `bedroom_door` 走进来说早安）、`Cancel`；验证 `bed_locked`、22:00 后、追逐/终局或关闭 `bedSkip` 时不弹出。
