# V0.5 导航 / 卡门 / 跟随容错 / 路上闲聊 回执

## 根因判断
1. **已证实死锁（主因，已修复）**：`Assets/_Shared/Scripts/NPCDoorSensor.cs` L198 原仅在 `DoorState.Closed` 时调用 `BeginOpen()`；物理门叶（`m_IsKinematic=0`）被玩家蹭开至 `5° < |ActualAngle| < 82°` 时，`state` 变为 `Open` 且 `openedByNpc=false`，`NpcDoorGate` 死等 `StableForPassage(>=82°)` 超时判死。现已改为 `requester != null && state == DoorState.Open && !StableForPassage` 时也触发 `BeginOpen()`。
2. **叠加原因（已加防线）**：`NpcDoorGate` 采样（0.19 m）或 `FrontDoor` `NavMeshLink` 单帧失败原直接 `FailNavigation`；`NPCMotor.CheckProgress` 2+2 s 判死；`LeadStep` 曾在门洞内 `StopMoving()`。现已改为暂挂重算 + 6 s 两段兜底 + 门洞清空后才停等。
3. **wait_signal / 区域排查**：`day2.story` 的 `d2_wake → d2_morning → d2_sheep` 无阻塞性 `wait_signal` 或音乐/区域等待；`d2_morning` 直接 `at=sheep_pen`（未配 `via=farm_junction`）。

## 改动文件
- 门与导航：`Assets/_Shared/Scripts/NPCDoorSensor.cs`、`Assets/Shicheng/Scripts/NPC/NPCMotor.cs`、`Scripts/NPC/NpcDoorGate.cs`、`Scripts/NPC/NPCFollowPlayer.cs`、`Story/Core/NpcMoveMath.cs`
- 领路/闲聊/剧本：`Story/Core/LeadStep.cs`、`Story/Core/TaskRunner.cs`、`Story/Runtime/NpcActor.cs`、`Story/Editor/LeadDistanceMenu.cs`、`Story/Data/Scripts/day1.story`、`Story/Data/Scripts/day2.story`
- 测试与文档：`Story/Tests/EditMode/V05LeadDoorTests.cs`、`P0MoveTests.cs`、`TestSupport.cs`、`Docs/V05/receipts/V05_WALK_LINES_CANDIDATES.md`

## Inspector 配置字段位置（栗子 `NPCMotor` → `Tuning`）
- `Stuck watchdog & recovery`：`logStuckWatchdog`（默认关）、`stuckWatchdogSeconds`（2 s）、`stuckRecoverySeconds`（6 s，不瞬移）。
- `Follow & Lead tolerance`：`leadWaitDistance`（6.5 m）、`leadResumeDistance`（3.5 m）、`leadMinPersonalSpace`（1.5 m）。
- `Lead walk chatter`：`leadChatFirstDelay`（0.8 s）、`leadChatMinSeconds`（8 s）、`leadChatMaxSeconds`（12 s）、`leadChatMinRouteSeconds`（6 s）。

## 作者在 Unity 里要做什么
1. 运行 EditMode 测试（含 `V05LeadDoorTests`、`NPCDoorSensorTests`、`P0MoveTests`、`M1LiteMoveTests`）与 `Validate All Scripts`、`Export Inline Lines To CSV`。
2. 核对 `NPCMotor > Tuning` 是否为 `6.5 / 3.5 / 1.5`（旧实例可运行 `Apply Lead Distance Default`）；复现 Day 2 可勾选 `logStuckWatchdog`；为新增 10 句闲聊安排配音。
