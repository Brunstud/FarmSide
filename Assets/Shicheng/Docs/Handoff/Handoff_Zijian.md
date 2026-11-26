# 给 Zijian 的对接清单 R3 · 栗子过门

草稿，尚未发出。沿用 R2 的 Handoff/Return 目录和命名。以下均为正式 Zijian_Outdoor 的差额验收。复现时 additive 加载 Yunfan_Indoor、Shicheng_NPC；把提交、场景层级、双向 path.corners、截图或视频写入 Return_R3_Zijian.md。

### a) 门廊与室外网格接缝（P0）

`Outdoor Structure/Yunfan House Reservation` 下的 Removable House Ground Patch 与 Yunfan 的 FrontDoor apron 叠接。Shicheng_NPC/DoorLink 外端约 (-0.002,0,-7.619)。已通过端点短采样；这不能证明去掉 Link 后两块网格仍连通。请对照 `Assets/Zijian/Scenes/Zijian_Outdoor.unity`、`Assets/Zijian/Editor/OutdoorNavMeshSetup.cs` 和 `Assets/Zijian/Navigation/Outdoor Humanoid NavMesh.asset`，从 farmhouse_door 到 living_room 往返，并在隔离测试场景比较有无 Link 的路径、实际所有者和外端落脚高度。若接缝确实错层或断裂，在源工具修复并重烘室外面。验收时原门廊、农田和玩家落地均正常。回传两端命中坐标、角点、方向和视频；Shicheng 继续保留受门控的 Link。

### b) 两个隧道门的实际净空与追逐边界（P2）

`Outdoor Structure/Locked Tunnel Gates/{Front Key Gate,Side Outside-Only Gate}`。涉及 `Assets/Zijian/Scripts/{FarmGateLock,FarmGateMotion,OutsideWoodenLatch}.cs`、室外场景与 OutdoorNavMeshSetup.cs。当前正门 TryUseKey 当帧发 gate_open:front，实际面板在约 1.1 s 内绕 Y 旋转 −90°。已有 Motion.IsFullyOpen 和安全挡板；无需重复加接口。侧门保留外侧拨闩返场。

请在关闭、开至中途、全开、侧门返场关门四种条件下比较从内侧到玩家位置的实际路线及阻挡，复测捕获重生。验收时闭门目标不可穿过，开动中的挡板仍拦截，警报时机与 Chase1_Checkpoint 不回滚。请回传帧序、两扇门的网格边界和剧情方对于可视追逐是否允许出正门的决定。Shicheng 已按实际净空限制路线，保留既有追逐判断；如网格需更改请在你的源工具持久化。

### c) 羊圈入口真实栗子回归（P2，续 R2 c）

`Outdoor Structure/Animal Area/Open Paddock Gate`。R2 c 与 Return_R2_Zijian 的 StoryHandoffNavigation.Run 已验证羊/牛侧采样与测试代理路线；门扇盒禁用且四个动物 carve 已移除。仅补验 `barn` 的斜角路线：玩家堵住后走开、动物横穿、由 sheep_pen 开始进出，记录柱体/动物碰撞与恢复。实际复现永久阻塞才考虑 `Assets/Zijian/Scenes/Zijian_Outdoor.unity` 和 `Assets/Zijian/Editor/OutdoorNavMeshSetup.cs` 的门柱、室外网格。验收为栗子可在让路后继续、动物照料正常、门外剧情点及常开门扇保留。回传坐标、角点、碰撞层级和视频；Shicheng 据此决定是否需要羊圈对正点。
