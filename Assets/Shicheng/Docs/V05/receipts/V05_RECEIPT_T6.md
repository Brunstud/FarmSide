# V0.5 T6 演示床面板回执（git HEAD 061dd10，离线静态审查，未跑 Unity 编译）

- **A 真因 = 第 7 条（叠加物理同步）**：TryOpen 先 `SetPausedForUi(true)`（`Time.timeScale=0`）再 `Draw()`；项目 `m_AutoSyncTransforms=0`，timeScale=0 时没有 FixedUpdate，新建/移动的按钮碰撞体永远不同步进 PhysX，射线打不到看得见的按钮。Editor 里 Zijian 的 `FarmSimulatorCollision` 在 XR Device Simulator 下每帧 `Physics.SyncTransforms()`，所以只在 Quest 上坏。调试面板不暂停，所以能点。
- 其余逐条：1 在自身 select 事件里销毁会触发 SelectCancel 链，次要隐患，已延后；2 只影响反馈（ReturnMenuPanel 无 activated 也能点）；3 Follow 写世界位姿，非主因，已挂场景根；4 0.009 m 薄但仍可命中，已加厚到 0.03 m；5 开面板那下是握床的 select，无新按下沿，低风险，已加 0.3 s 宽限；6 三个面板同一套 trigger 碰撞体与同一 rig，不是差异点。
- 改动：`Demo/DemoBedPanel.cs` 重写（圆角网格底板+细边框 0.62x0.42 m、前方 0.9 m 略低、药丸按钮、hover 变亮放大、按下闪色、select+activated 0.25 s 防抖、重绘/动作一律下一帧、每次构建与跟随后 SyncTransforms、日志 `[DemoBed] open/hover/press/close/not shown: <原因>`）；`Demo/Logic/DemoStages.cs` 新增 `BedPanelBlockReason`（`CanShowBedPanel` 签名不变）、分页数学、ASCII 文案；`StageTimelineTests` 加 4 组测试。DemoOptions.asset 未改。
- 注意：ReturnMenuPanel 也是暂停后才 Follow，碰撞体可能停在上次位姿；若 Quest 上偶发点不中，同样补一行 SyncTransforms（本次未改）。

## 作者在 Unity 里要做的事
1. 等编译通过，Test Runner 跑 `StageTimelineTests`（含 BedPanelReason / PageCount / PagingMath / TextIsAscii）。
2. 演示时临时勾 DemoOptions.bedSkip，或用调试面板 Stages > Daytime Bed（忽略 bedSkip）；不要提交 bedSkip=true。

## Quest 验证
- 白天点床 -> 前方出现深暖色圆角面板 "Rest a while?" + 副标题 -> 射线悬停按钮变亮 -> 逐个按：Rest a while（分页 4 项，Prev/Next/Back/Go，选中高亮）-> Go 闭眼进阶段；Skip to next morning (Day N, 08:30) -> WakeSpawn 睁眼；Cancel -> 关闭且时间恢复流动。Console 看 `[DemoBed]` 行；不弹时看 `not shown:` 原因。
- 追逐：Signal Panel 设 day=2、d2.left=true，发 gate_open:front，确认追逐开始；此时点床应输出 `not shown: chase active`（或 sleepBlocked）。

## B 跳过保险丝的风险
- 剧情侧 `d3.fuse` 只置位并播心声 "What's behind that door?"，没有任何 task 以它为门槛，跳过不会卡剧情。地下室旧门能否在未通电时打开取决于 Yunfan/Zijian 场景脚本（未读未改）：若门要求通电，Skip/EnterStage 进 D3 后会软锁；若不要求，只是少了通电与心声这一拍。需在 Quest 上实测。

## 其他 Phase 依赖（详见 Docs/V05/StageDependencies.md）
- 依赖现场实物：d1_dress 衣柜、d1_chores、d1_field、d1_tea、d2_lunch 两盘菜、d2_fireside 柴火/收音机、d2_investigate 镜卡/红书/书房钥匙/保险箱、d3_gate 正门钥匙、d3_finale 手电/入口；d2_harvest 缺熟作物约 90 s 超时继续。
