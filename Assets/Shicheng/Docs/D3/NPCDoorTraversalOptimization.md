# 栗子门口通行优化交接

## 已落盘

正式工作区的 Shicheng_NPC 已含四组八点。原有 StoryPoint 的 Transform 和 Stable ID 无差异。上一轮接入了路径穿越判定、请求式预开、实际胶囊扫掠、Link 门控和真实位移超时。正常移动、领路、Routine、Reaction 和 Chase 使用同一个 motor。门锁和 StudyEntryBlocker 保留原有玩家逻辑，传感器按门自己的 NPC 权限、实角和铰链范围工作。已确认点才用于对正，书房仍可按门洞几何做物理门控。超时只允许一次恢复，失败返回 Unreachable。Story 的合法 Warp 清理门请求。

续接修复包括从 Agent 当前所属多边形算路、在 Link 完成时保留原生落点、内部目标用短距离采样，以及把玩家重叠推离接到门口的同一步安全检查。测试夹具等一帧再清掉上一次试走的动画余步，并输出失败时的角点。

## 门前停滞回归

- 辅助段原先走向短采样后的 NavMesh 落点，切换时却要求距门洞中心线不超过 0.13 m。采样可偏移至 0.19 m，导致 Agent 走完内部路径后仍停留在 Approach。穿门段的固定朝向和横向阈值还可能拒绝本来用于转向或横移修正的步进。现以实际落点和辅助路径剩余距离交接，继续按 NavMesh 路径转向。同一目标重复提交时保留当前辅助段。剧情到达仍以原始目标为准。
- 移除运行时的硬性对正门槛、固定中心线转向和 0.5 m 直线预扫。按门状态和实际开度等待，每个实际步进仍检查胶囊净空与路径限制，长时间无位移仍有限时重试。Link 落脚已经清场时直接接回真实目标，避免强制额外寻路到清场辅助点。若实际落脚多边形无法接回原始路径，仍需按 Zijian R3 a 修正接缝。
- Unity 6000.5.6f1 的已缓存 Bee 参数下单独编译 `Assembly-CSharp` 通过。本轮未进入 PlayMode。手动验收时在正常剧情或导航中，从辅助点之外斜向接近原复现门口，开启 `logDoorTraversal`。辅助段应出现 `ApproachReached`，随后是 `phase=Traversing` 下的开度等待或 `ClearanceGranted`、`BodyCleared`，最后到原始目标。若仍停住，记录从 `Approach target` 开始的日志及最后一条 `Unreachable` 或 `Recovering`，其中有路径状态、剩余距离、门角和碰撞体。
- 当前序列化配置中，室外 Surface 收集包含 Ground Patch 的室外层级，室内 Surface 收集含 `Porch_Deck` 和两根 `Porch_Post` 的 House 层级。R3 a 补齐按实测几何分配覆盖、保留柱子避让、重烘和双向实际路径的回传要求。实际 NavMesh 重叠、Link 外端接续及绕柱待在 Unity 验证。[Zijian R3 a](../Handoff/Handoff_Zijian.md#a-门廊与室外网格接缝p0)

## 八个点

所有对象都在 `Shicheng_NPC/DoorTraversalPoints/<门组>/<点名>`。坐标为场景实际序列化的世界值，四舍五入到毫米。旋转为世界 Yaw，蓝轴均指向要穿过的门洞。旋转门点位用于双向对正和退出，地窖点位用于上下平台和清场。

| 门组 | 点名 | 世界坐标 | Yaw / 蓝轴 | 确认与 Editor 验证 |
|---|---|---|---|---|
| FrontDoor | frontdoor_approach_in | (0, 0.042, −4.380) | 180°，向室外 −Z | 已确认，点对及 Link 端点采样通过 |
| FrontDoor | frontdoor_approach_out | (0, 0.042, −7.980) | 0°，向屋内 +Z | 已确认，点对及 Link 端点采样通过 |
| BedroomDoor | bedroom_approach_in | (−3.280, 0.042, 3.000) | 90°，向走廊 +X | 已确认，点对通过 |
| BedroomDoor | bedroom_approach_out | (−0.320, 0.042, 3.000) | 270°，向卧室 −X | 已确认，点对通过 |
| StudyDoor | study_approach_in | (4.080, 0.000, 5.200) | 270°，向走廊 −X | 待人工，室内侧短采样失败 |
| StudyDoor | study_approach_out | (1.120, 0.042, 5.200) | 90°，向书房 +X | 已按一层平台放置，点对待室内侧重验，当前未启用 |
| CellarHatch | cellar_approach_top | (2.000, 0.042, 5.190) | 180°，沿坡向下 −Z | 已确认，双向路径通过 |
| CellarHatch | cellar_approach_bottom | (2.000, −2.792, −0.750) | 0°，沿坡向上 +Z | 已确认，双向路径通过 |

### Unity 最短操作

1. Additive 打开正式 `Yunfan_Indoor`、`Zijian_Outdoor`、`Shicheng_NPC`。菜单位于 **FarmSide → Tools → NPC → Door Traversal**。当前八点已生成。缺失时可运行 **Generate Door Traversal Points**，重复运行保留已摆 Transform。
2. 在书房选 `DoorTraversalPoints/StudyDoor/study_approach_in`。以 (4.08, 0.04, 5.20) 为参考，沿 +X 检查室内地板上可走中心带，查看墙边、家具及门扇扫掠。脚底放在一层 NavMesh，蓝轴指向 −X。外侧点留在楼梯顶平台。当前失败记录为一层短采样无可用落点，具体是网格缺口还是实体挤占仍待定位。若中心通道找不到两侧有效位置，保留该组未确认。
3. 用 **Show Door Traversal Gizmos** 查看方向、门线与 Link。选书房点运行 **Confirm Selected Door Traversal Points**，检查两侧采样、实体重叠和双向路径。**Auto Place Door Traversal Points** 可对未确认点执行短程采样。接着运行 **Validate Door Traversal Points**、**Save Shicheng_NPC**。
4. Play 时开启 NPCMotor → tuning → logDoorTraversal。先从 `task_board_kuri` / `living_room` 往返 `farmhouse_door`，再测 45° / 65° 斜走、短距启动、Chase、玩家抓半开门和堵门后让开。日志应显示先净空再进入，清场后释放。未开放时等候，长期堵塞应给出失败。双向重测卧室、地窖，以及未解锁书房时玩家跟进仍被挡。最后从厨房跑到书房，确认完整路径走书房正门或明确报不可达。
5. 可通过 Unity Test Runner 的 EditMode 启动 `DoorTraversalSceneTests.FormalDoorRoundTrips`，该用例进入 PlayMode 使用真实模型与动画。批处理传 `-doorSmoke` 每方向一次。后续再做 Day 1–3、Menu Start/Restart、存档、Finale、Ending B、Android Build、Quest 及每方向 20 次统计。

## Handoff

- Yunfan R3 b 已在原暗门条目补永久导航切面、源 Builder 与正式重烘、保留玩家交互、开启及闭合时厨房 ↔ 书房完整角点。依赖队友提交与回传。R3 e 是正门/卧室/书房实体和门廊净空，f 紧接 R2 a 的地窖传感器，补正向铰链、双向坡道和头部实测。[Yunfan R3](../Handoff/Handoff_Yunfan.md)
- Zijian R3 a 对应门廊接缝和 Link 外端，b 复用已有 IsFullyOpen 和安全挡板，补锁门与追逐边界的场景回归，c 延续 R2 c，只补真实栗子过羊圈。正门锁定和转动中拒绝该路径，完全开后仍施加实体检查。剧情是否允许可视追逐出钥匙正门待确认。侧门维持玩家专用。[Zijian R3](../Handoff/Handoff_Zijian.md)

## 门口改动文件

| 路径（相对仓库） | 行为与验证位置 |
|---|---|
| Assets/Shicheng/Scenes/Shicheng_NPC.unity | 添加门口点与 Link 引用。Editor 生成幂等、双向采样结果见上表。 |
| Assets/Shicheng/Scripts/NPC/DoorTraversalPortal.cs | 新增门洞参考面、地板轮廓和 Link 绑定。实际路径按门宽与楼层判断。 |
| Assets/Shicheng/Scripts/NPC/NpcDoorGate.cs | 以共用通行流程取代旧 P3 和 Chase 的独立等待。实际开度、实体净空、对正及清场。 |
| Assets/Shicheng/Scripts/NPC/NPCMotor.cs | Root Motion 与 Link 共用胶囊检查。保存真实目标，以世界位移限时重试。 |
| Assets/Shicheng/Scripts/NPC/NpcBodyClearance.cs | 新增含头部空间的无分配查询，遵循碰撞对与 Trigger 规则。 |
| Assets/Shicheng/Scripts/NPC/NpcRoutePolicy.cs | 新增暗门/室外锁门/Finale 路径判断及正式几何边界。 |
| Assets/Shicheng/Scripts/NPC/NpcDoorOpener.cs | 以独立请求替代对共享 range 的修改。 |
| Assets/Shicheng/Scripts/NPC/NpcTeleport.cs | 既有合法传送前清理门请求。 |
| Assets/_Shared/Scripts/NPCDoorSensor.cs | 请求者计数、实角和可配置开门方向。保留传统感应入口。 |
| Assets/Shicheng/Story/Core/NpcDoorMath.cs、NpcMoveMath.cs | 门平面交点和集中调参。 |
| Assets/Shicheng/Story/Core/ChaseTask.cs、Assets/Shicheng/Story/Runtime/NpcActor.cs | 重复更新目标保留停滞状态，内部过门不报正式到达。 |
| Assets/Shicheng/Story/Editor/TeammateIntegrationCheck.cs | 检查完整角点是否穿暗门，区分采样、无效及部分路径。 |
| Assets/Shicheng/Scripts/Editor/DoorTraversalTools.cs | 新增生成、确认、可视化和短采样验证。 |
| Assets/Shicheng/Scripts/Editor/Tests/NPCDoorSensorTests.cs、DoorTraversalSceneTests.cs、Assets/Shicheng/Story/Tests/EditMode/P3DoorApproachTests.cs | 测请求释放、开度、实体、跨平面和正式场景试走。 |
| Assets/Shicheng/Docs/README.md、Handoff/Handoff_Yunfan.md、Handoff/Handoff_Zijian.md、D3/NPCDoorTraversalOptimization.md | 索引、续补交接和本报告。新增脚本和文档附 Unity .meta。 |

## 验证

- Unity 6000.5.6f1 增量用现有隔离副本。此前 `-executeMethod DoorTraversalTools.PrepareBatch` 两次生成共 8 点，保存 NPC 场景。首轮 `-nographics` 缺 VRM Shader，D3D11 重导入角色后恢复真实动画。
- 上一版 D3D11 抽测明确通过 4/6 个方向。正门入屋 5.311 s，卧室出来 3.889 s，地窖下行 5.556 s、上行 5.111 s。正门出屋停在室外原始 Link 端点，卧室进屋停在门内侧。每方向仅一次，耗时仅供复现。
- 续接用同一副本执行 `-batchmode -force-d3d11 -runTests -testPlatform EditMode -testFilter "DoorTraversalSceneTests|NPCDoorSensorTests|P3DoorApproachTests|D3BChaseTests" -doorSmoke`。门口代码与副本逐文件比对一致，Unity 增量编译通过。传感器 6/6、门洞数学 3/3、D3 Chase 32/32。进入 PlayMode 的正式场景集合用例 0/1，六个方向里 5 个通过。
- 续接 PlayMode 各一次。正门入屋 3.422 s，卧室出/入 3.911/2.933 s，地窖下/上 5.911/5.044 s。卧室入内这次通过，两个方向都无重试。正门出屋仍在 (-0.002, 0, -7.619) 完成 Link 后返回 `link exit path`。本次变更排除了单纯以世界坐标发起寻路的问题，原始外端到清场点的接续仍需定位。静态端点采样不能证明 Link 落在能接续的多边形。保留失败状态和路径日志，待 Zijian R3 a 提供网格接缝与实际 Link owner 证据。该方向未验收。
- 真实玩家抓持、堵门让开、Chase 下的正式过门、书房门禁、长程剧情和存档回归尚未跑。Player Build、Quest、性能和每方向 20 次后续验收。
- 续接开始时工作区已有 Main、XR、Yunfan、Zijian、ProjectSettings 和其他修改。门口交付清单仅覆盖本功能。队友场景、烘焙、设置与其他用户修改按现状保留。续接前后对 31 个权限外已有变更比对 SHA-256，无差异。门口交付文件通过 `git diff --check`。
