# FarmSide 正式剧情点位（M4.9，对应总脉络 v0.3）

**本页以 [StoryMasterOutline.md](StoryMasterOutline.md) 第 13 节为准，两者必须完全一致。** 增删点位时，先改总脉络，再同步本页，最后更新 `StoryPointsSetup.Points` 清单。

所有 FarmSide 剧情点位统一放在 `Assets/Shicheng/Scenes/Shicheng_NPC.unity` 的 `StoryPoints` 根节点下。已有的交互物、Finale 和 Menu 的锚点继续由各自的系统持有，本页只记录它们的复用约定。

- **`PlayerSpawns`**：玩家脚底的位置和水平朝向。
- **`NPCNavigation`**：挂同 ID 的 `NPCPoint`，必须在可达的 NavMesh 上。
- **`StoryAnchors` / `EndingAnchors`**：提示或演出用的参照点。

只有 `NPCNavigation` 挂 `NPCPoint`。所有点位都用 `StoryPointPlacement.PointId` 标识。

**状态说明（2026-11-25 复核）**：下表按保存的 Shicheng_NPC 场景逐项读取 `pointId` 与 `configured`；复核时场景里 36 个点位（29 个正式点位 + 4 个追逐 / 路线点 + 3 个 PlayerAnchor，S8 对账）**全部已序列化且 configured=1**（`configured` 只代表 Confirm 过，不保证位置在 NavMesh 上或手摆正确；Validate 为准）。原 2026-11-21 状态说明：1 表示有 Confirm 标记；0 表示已有物体、未 Confirm。缺项先与负责人现场版本核对。三种状态都不等同于实机可达。

## PlayerSpawns

| Point ID | 状态 | 用在哪 | 摆放约定 |
| --- | --- | --- | --- |
| `WakeSpawn` | 已序列化，configured=1 | 每天早上醒来、Start / Restart、死亡后重生（危险茶）、Farm Life 开局 | 床边，脚底着地；蓝轴是起床后的朝向。别和 `bed_side` 重叠 |
| `Chase1_Checkpoint` | 已序列化，configured=1 | 追逐战 1 被抓后重生 | 正门警报附近，避开门扇、碰撞体和重新触发警报的区域 |
| `ending_return_spawn` | 已序列化，configured=1 | 结局 B 回到地下室 | 地下室地面，旧门在玩家身后，玩家面向 `ending_b_kuri_wait` |

## NPCNavigation

| Point ID | 状态 | 剧情 / 日常用途 | 摆放约定 |
| --- | --- | --- | --- |
| `bedroom_door` | 已序列化，configured=1 | 早安时她从这里走进来 | 卧室**门外**，避开门扇扫过的范围，蓝轴朝向门 |
| `bed_side` | 已序列化，configured=1 | 早安、晚安、D1 开灯换衣 | 床边留出玩家的位置，蓝轴朝向床或玩家醒来的位置 |
| `living_room` | 已序列化，configured=1 | D1 室内清扫；日常 sweep | 客厅中间可以走的地方，能看到扫帚、窗户和植物 |
| `fireplace` | 已序列化，configured=1 | 手镜、D2 壁炉长谈（坐）；日常 tea | 壁炉旁的座位前，避开炉体和蜡烛；蓝轴是**坐下时的朝向** |
| `farmhouse_door` | 已序列化，configured=1 | D2 离场 / 回场；路线 `field_round`、`night_return`（R1：不再用于 D1 领路，不删） | 门外，避开门扇扫过的范围 |
| `sheep_pen` | 已序列化，configured=1 | D2 上午自由时间、D2 小羊；日常 feed | 羊圈外的通道，蓝轴**面向羊圈** |
| `sheep_fence` | 已序列化，configured=1 | D1 领路时停下看小羊（**行为点**）；D1 下午自由时间她在这里照顾小羊 | 羊圈**栅栏外**、从屋子去田里的路边可以走的地面；蓝轴**面向栅栏里的小羊**；留出玩家站在她旁边的位置 |
| `farm_junction` | 已序列化，configured=1 | D1 领路的**途经点**（经过不停）：耕地区与小羊 / 小牛照料区之间的岔路口 | 两条路分叉处的路中间，NavMesh 上；朝向不重要（途经点不转身） |
| `farm_field` | 已序列化，configured=1 | D1 田间教学、D2 收获；日常 till | 种子台旁边可以走的地面，蓝轴面向田地 |
| `kitchen_stove` | 已序列化，configured=1 | D1 泡茶、危险茶；日常 cook；`NpcStatsConfig.cookPoint` | 对着 `Kitchen/Stove`，留出玩家操作的空间 |
| `kitchen_counter` | 已序列化，configured=1 | D2 做饭教学 | 切菜板旁边，**和 `kitchen_stove` 分开** |
| `dining_table` | 已序列化，configured=1 | D1 泡茶（坐）、D2 吃饭（坐）；日常 eat；`NpcStatsConfig.eatPoint` | 她的椅子位置，蓝轴是坐下时的朝向；餐具交给交互系统处理 |
| `stargazing_kuri` | 已序列化，configured=1 | D1 看星星（躺）；日常 stargaze | 草地上的平地，**蓝轴是她躺下后头部的朝向**；留出 2 m 让玩家站在旁边 |
| `stargaze_return` | 已序列化，configured=1 | D1-09 观星后回农舍的**途经点**（经过不停）：路线 `stargazing_kuri` → `stargaze_return` → `farmhouse_door` → `bed_side` | 观星地点和农舍入口之间、**离开屋角和墙至少 1.5 m** 的开阔地面，NavMesh 上；朝向不重要（途经点不转身）。没摆放时 Validate 只给警告 |
| `cemetery` | 已序列化，configured=1 | 扫墓、D2 离场的目的地；日常 tend_graves | 墓地中间可以走的空地 |
| `study_room` | 已序列化，configured=1 | **她的夜间住处**（睡觉、阅读）、D2 回场的终点；`NpcStatsConfig.sleepPoint` | 书房里，避开门扇；蓝轴是她躺下或坐下时的朝向 |
| `knife_rack` | 已序列化，configured=1 | 危险茶和追逐战 1 拿刀 | 厨房刀架前 |
| `task_board_kuri` | 已序列化，configured=1 | R2-P1：D1-03 提到任务列表时她走过去（没摆放就原地说）；自由模式介绍任务板时她站的位置 | `task_board` 旁边，和玩家站的位置隔开约 1 m |
| `basement_entrance` | 已序列化，configured=1 | 追逐时的巡航咽喉点 | 地下室入口外可以走的地方，避开门扇 |
| `maze_entrance` | 已序列化，configured=1 | 追逐时的巡航咽喉点 | 正门外、迷宫入口处（Zijian 的室外 NavMesh 上） |
| `maze_return_gate` | 已序列化，configured=1 | 追逐时的巡航咽喉点 | 迷宫绕回庄园的那扇门的内侧 |
| `guard_maze_exit` | 已序列化，configured=1（D3-B 新增，Add Chase Story Points 补缺） | 追逐：玩家在庄园外时她在这里守候（迷宫出口） | 迷宫出口外、NavMesh 上，给玩家留出逃跑的余地；蓝轴朝向迷宫出口。不在 29 点主清单里（只给追逐用） |
| `house_rear_right` | 已序列化，configured=1（P1-06 新增，Add Chase Story Points 补缺） | D1-08 墓地 → 观星路线的**途经点**（经过不停、不转身、不等玩家）：`cemetery` → `house_rear_right` → `house_rear_left` → `stargazing_kuri` | 房屋右后侧，**离墙至少 1.5 m**，NavMesh 上；朝向不重要。不在 29 点主清单里 |
| `house_rear_left` | 已序列化，configured=1（P1-06 新增，同上） | 同上（第二个途经点） | 房屋左后侧，离墙至少 1.5 m，NavMesh 上；朝向不重要。不在 29 点主清单里 |
| `barn` | 已序列化，configured=1（D3-B 新增，Add Chase Story Points 补缺） | 追逐：庄园内巡航候选点（牛棚） | 牛棚门外可以走的地面，NavMesh 上；蓝轴朝向牛棚。不在 29 点主清单里（只给追逐用） |

## StoryAnchors

| Point ID | 状态 | 用途 | 摆放约定 |
| --- | --- | --- | --- |
| `grave_memory` | 已序列化，configured=1 | 扫墓时她面向的墓碑 | 放在要讲的那块墓碑前 |
| `stargazing_player` | 已序列化，configured=1 | 看星星时玩家的站位提示 | `stargazing_kuri` 旁 1–2 m，视野开阔 |
| `task_board` | 已序列化，configured=1 | 任务板放置的位置和朝向 | 室内墙边，蓝轴是板面朝外的方向，中心高度约 1.4 m |
| `grave_sora_focus` | O2 新增，待摆放（Setup Story Points 补缺，初始 (0,0,0)） | D1-07 她说 Sora 的话前视线转向的点（`look obj:grave_sora_focus`） | Sora 主墓的墓碑中心附近（高度约 0.8 m），离 `cemetery` ≤ 6 m；不需要 NavMesh，也不挂 NPCPoint。没摆放 / 没 Confirm 时她不转头、直接说台词；Validate 只警告 |
| `sky` | V0.5 新增，待摆放（Setup Story Points 补缺，初始 (0,0,0)） | D1-08 观星时栗子的仰望视线点（`look sky`） | 观星点 `stargazing_kuri` 正上方夜空方向（如高度约 10–15 m），不需要 NavMesh |
| `radio` | V0.5 新增，待摆放（Setup Story Points 补缺，初始 (0,0,0)） | D2-05 壁炉长谈时收音机方向视线点（`look radio`） | 客厅收音机所在位置，不需要 NavMesh |
| `bookshelf` | V0.5 新增，待摆放（Setup Story Points 补缺，初始 (0,0,0)） | D2-05 壁炉长谈讲小鹿故事时的书架方向视线点（`look bookshelf`） | 客厅/壁炉旁的书架方向位置，不需要 NavMesh |
| `fireplace_focus` | V0.5 新增，待摆放（Setup Story Points 补缺，初始 (0,0,0)） | D1-04 手镜感谢与 D2-05 壁炉长谈时的炉火视线点（`look fireplace_focus`） | 壁炉火焰/炉膛中心位置，不需要 NavMesh（区别于导航/坐姿点 `fireplace`） |

## PlayerAnchors（S6，VR 定点；不在总脉络的 29 点里；三个均已序列化，configured=1；座位位置是否合适待头显核对）

「FarmSide/Tools/Build/NPC/Add Player Anchors (fill missing)」只补缺（建在 (0,0,0)，不动已有的）。**位置 = 玩家头（眼睛）的世界位置**，不用旋转（HMD 从不被转动，保留真实头部转向）。摆好后选中点位 → Confirm Selected Story Points → 存 Shicheng_NPC。没摆放 / 没确认时，剧情照常往下走（`anchor:ready` 立刻回，玩家不被吸附）。

| Point ID | 用途 | 摆放约定 |
| --- | --- | --- |
| `PlayerAnchor_Stargaze` | D1-08：靠近后淡黑，玩家的头落在这里，仰望星空（`stargaze:end` 释放）| `stargazing_kuri` 旁约 1 m 的草地上，高度 = 躺着的头高（地面上约 0.3 m）|
| `PlayerAnchor_Lunch` | D2-04：玩家坐在她对面（午餐结束释放）| 餐桌她对面的座位（Yunfan R2：`Kitchen/Chair_Player`，座位中心 (4.75, 0, -3.15)，朝南），高度 = 坐姿眼高（约 1.15 m）；**R2 餐桌往北挪了 0.3 m，需按新坐标重摆** |
| `PlayerAnchor_Fireside` | D2-05：玩家坐在她身边（谈话结束释放；点灯 / 开收音机之后才吸附）| 壁炉旁沙发她的身边（Yunfan R2：`LivingRoom/Furniture/Sofa_Fireplace`，座位中心约 (-3.95, 0.42, -2.95)，yaw 270），坐姿眼高 |

规则：玩家离点位超过 5 m 不吸附；锁移动 / 传送（转向不锁）；看门狗 = 这一幕预计长度 + 60 s（观星 125、午餐 120、壁炉 240）；追逐 / 抓到 / Finale 立刻放人，睡眠 / 醒来 / 死亡 / 场景卸载只解锁。

## Yunfan R2 回传坐标（座位 / 沙发 / 挂钟 / 暗门，2026-11-25，只记录，点位未改）

来源：`_Archive/Handoff_R2/Return_R2_Yunfan.md` 第 4 节；世界坐标（x, y, z），y 为地面时写 0。**餐桌和四把椅子整体往北挪了 0.3 m**：`dining_table`、`PlayerAnchor_Lunch`、`Seat_Lunch_Kuri` 要在 Shicheng_NPC 里按新坐标重摆（手动）。

| 位置 | 坐标 / 朝向 | 备注 |
|---|---|---|
| 栗子的椅子 `Kitchen/Chair_Kuri` 座位中心 | (4.75, 0, -4.25)，朝北（朝餐桌） | 往后拉是往南；`SeatPoint.furnitureName` 默认 `Chair_Kuri` |
| 玩家的椅子 `Kitchen/Chair_Player` 座位中心 | (4.75, 0, -3.15)，朝南（朝餐桌） | `SeatPoint.playerChairName` 默认 `Chair_Player` |
| 栗子椅背后的空地 | (4.75, 0, -4.85) | 在 NavMesh 上；南墙内侧 z = -5.8（椅背到南墙 1.35 m） |
| 沙发 `LivingRoom/Furniture/Sofa_Fireplace` 座位中心 | (-3.95, 0.42, -2.95)，yaw 270（面朝壁炉 -X） | 旧名 `Sofa`；占地 x -4.4..-3.5、z -4.0..-1.9 |
| 沙发前可走区域 | 中心 (-5.2, 0, -2.95) | 茶几 `CoffeeTable` 已不参与烘焙，路径可能穿过茶几（Yunfan 已自行处理，见回传） |
| 书房暗门两侧 | 厨房 (6.65, 0, -0.7) / 门洞 (6.65, 0, 0) / 书房 (6.65, 0, 0.8) | 没有放点位，只给坐标；暗门没有感应器，她不能开 |
| 挂钟 `LivingRoom/WallClock` | (-3.3, 0, -0.3)，钟面朝南，中心高 1.88 m | 旧名 `GrandfatherClock`；指针读 `GameClock`，不是真实时间 |
| 地窖活板门 `Cellar/CellarHatch` | 路径已改（旧 `Cellar/StairCover/CellarHatch`） | R2 挂了 `NPCDoorSensor`（`hingeAxis` (0,0,-1)，`openAngle` 88），方向未实测；`TeammateBridge` 见到感应器就不再自己驱动合页 |
| 床 `Bedroom/Bed_Player/PillowSleep` | 旧 `Bedroom/BedInteraction/PillowSleep` | `BedSide` 在 (-5.83, 0, 4.75)，朝西 |

## EndingAnchors

| Point ID | 状态 | 用途 | 摆放约定 |
| --- | --- | --- | --- |
| `ending_b_kuri_wait` | 已序列化，configured=1 | 终局入口的哭戏、结局 B 重逢 | 和玩家至少隔 0.65 m；玩家面向她时，旧门在玩家身后 |

## 复用、不生成点位

| 用途 | 对象 |
| --- | --- |
| 手镜 / 壁炉卡片 / 红书 | `LivingRoom/HandMirror`、`LivingRoom/MirrorNote`、`LivingRoom/RedBook` |
| 八音盒、书房钥匙 | `Bedroom/MusicBox` 及其钥匙交互 |
| 照片、合同、保险箱 | `Study` 里的对应道具 |
| 保险丝 | `Cellar/FuseBox`、`FuseSlot`；保险丝本身在 `Study` |
| 正门 | `Zijian_Outdoor/Front Key Gate` |
| 旧门 | `Shicheng_Finale` 的 `EntryGate` |
| 终局重生 | `Shicheng_Finale/…/EntrancePoint`（`Finale_Checkpoint`） |
| 结局 A | Main 的菜单姿态 |

## StoryZones（可疑区域与房间，P1-a 补丁，2026-11-21）

和点位一样由编辑器生成、你来摆：根节点 `Shicheng_NPC/StoryZones`，每个区域一个物体（名字 = zoneId），挂 `StoryZone` 组件，下面挂一个或多个 `BoxCollider` 子物体（Is Trigger、层 Ignore Raycast）。L 形房间用多个盒子拼。**本节的区域表与 StoryMasterOutline.md 第 13 节逐字一致，并且与代码 `StoryZoneCatalog.Defaults` 一致**（`P1aStoryZoneTests` 会检查）。

- **判定**：区域是**三维盒子**，从房间地板覆盖到天花板。判定点是**玩家头显相机的世界位置**，点在任意一个盒子里（三维包含，含 Y）就算在区域内。不做 XZ 平面判断，所以地下室和楼上互不干扰。进出各有 **0.3 s** 迟滞防抖（`NpcStatsConfig.zoneHysteresis`）。
- **输出**：进出时由 NpcDirector 自己发 `enter:<zoneId>` / `exit:<zoneId>`（StoryZone 上可以分别关掉），并维护只读黑板键 `player.in.<zoneId>`（不存档）。D2-07 的 `enter:study` / `exit:study` 由这里提供，不再需要 Yunfan 发。
- **状态系统**：只有勾了「禁区」的区域算可疑地点；被她看见时按该区域的 `severity` 写 suspicion（KuriStateSystem 3.5）。按名字猜的 AreaTrigger id（`forbidden_*`、`study_room` 等）已删除。
- **组件字段**：`zoneId`、`severity`、`forbidden`（禁区）、`raiseEnterSignal` / `raiseExitSignal`、`configured`（Confirm 后为 true）。Play 时盒子的 Collider 会被关掉（判定只读盒子的变换），所以不会挡射线、不会触发任何物理。

<!-- ZONES:BEGIN -->
| ID | 禁区 | severity | 用在哪（总脉络节拍） | 信号 / 黑板 | 摆放约定 |
|---|---|---|---|---|---|
| `study` | 是 | 10 | 她的书房（夜间住处）：D2-07 深夜调查进入书房、D3-03 暗中调查；在这里被她看见 suspicion +10 | `enter:study` / `exit:study`；`player.in.study` | 盒子覆盖整个书房，从地板到天花板；门扇和走廊留在盒子外 |
| `basement` | 是 | 20 | 地下室（保险丝盒、旧门）：在这里被她看见 suspicion +20 | `enter:basement` / `exit:basement`；`player.in.basement` | 覆盖整个地下室，从地板到天花板；楼梯只算下半段，不要伸进一楼 |
| `bedroom` | 否 | 0 | 玩家卧室：晚安（D1-09、每日晚安）、D2-08 回场时玩家在不在卧室的分支 | `enter:bedroom` / `exit:bedroom`；`player.in.bedroom` | 覆盖整个卧室，从地板到天花板 |
<!-- ZONES:END -->

**操作流程**

1. **FarmSide → Open All Scenes**，然后 **FarmSide → Tools → Build → NPC → Setup Story Zones**：缺少的区域生成在原点（1×1×1 m 的 `Box`），已有的不改数值，只补缺失的盒子、改正 Is Trigger / 层（支持 Undo）。
2. 选中区域下的 `Box`，用移动 / 缩放工具（或 Inspector 的 BoxCollider Size / Center）把它盖住整个房间：**底面贴地板、顶面贴天花板**。红色 = 禁区，蓝色 = 普通区域。L 形房间：选中区域或其中一个盒子，执行 **Add Box To Selected Story Zone** 再加一个盒子。
3. 选中摆好的区域（选区域本身或它的任意盒子都可以），执行 **FarmSide → Tools → Build → NPC → Confirm Selected Story Zones**。
4. **FarmSide → Tools → Validation → Story → Validate Story Zones**：检查缺失 / 重复 / 不在清单里的区域、未确认、盒子还是原点 1×1×1、盒子低于 2 m、没勾 Is Trigger 或层不对、两个区域重叠超过 5 cm。保存 Shicheng_NPC。
5. 新增区域时：先改 StoryMasterOutline.md 第 13 节，再改本节，最后改 `StoryZoneCatalog.Defaults`（Story/Core/StoryZones.cs）。
6. D3-B 追逐用的 `estate`（整个庄园，迷宫在外）不在上表里：**FarmSide → Tools → Build → NPC → Add Estate Zone (Chase)** 只在缺失时生成 200×30×200 m 占位盒子，不发 enter/exit 信号，只用 `player.in.estate`；手动调大小后 Confirm。Validate 缺失 / 未确认 / 仍是占位时警告，重叠检查跳过它。

## 点位审计与已废弃 ID（B1 补丁，2026-11-21）

逐个核对了 `StoryPointsSetup.Points`、本页和场景里 `StoryPoints` 根节点下的所有点位。保留标准：当前代码 / 脚本 / 配置在用，或总脉络 v0.3 有明确节拍会用到；删除标准：没有使用方、总脉络里也没有对应节拍。结果：26 个正式点位全部保留（R1 又新增 `sheep_fence`、`farm_junction`，R2-P1 新增 `stargaze_return`，共 29 个），每个点位的用途见上面各分组表（摆放约定）和下面的审计表；旧 ID 全部废弃。**下面两张表与 StoryMasterOutline.md 第 13 节逐字一致**（`StoryPointsSetupTests` 会检查）。

### 正式点位（29 个）

<!-- POINTS:BEGIN -->
| ID | 分组 | 使用者 | 用在哪（总脉络节拍） | 谁在用（代码 / 脚本 / 配置 / 表） | 结论 |
|---|---|---|---|---|---|
| `WakeSpawn` | PlayerSpawns | 玩家 | 每天早上醒来（D1-01、每日早安）、死亡重生、Farm Life 开局（合并了原来的 Day1_PlayerSpawn、Day2_WakeSpawn、FarmLife_PlayerSpawn） | 代码：MenuFarmSpawn.WakeSpawnId、MenuSceneFlow（Day 1 / Farm Life 出生）、MenuConfig.day1SpawnPath | 保留 |
| `Chase1_Checkpoint` | PlayerSpawns | 玩家 | 追逐战 1 被抓后重生（第 5 节） | 代码：DeathCoordinator、MainLineCoordinator、NpcDirector、SleepController；脚本：d3_main.story | 保留 |
| `ending_return_spawn` | PlayerSpawns | 玩家 | 结局 B 回到地下室（第 7 节） | 代码：FinaleConfig、FinaleController | 保留 |
| `bedroom_door` | NPCNavigation | 栗子 | D1-01 开场她从门外进来；每日早安从这里走进来 | 脚本：day1.story intro_wake（warp）、day2.story d2_wake（warp）、reactions.story react_good_morning（goto） | 保留 |
| `bed_side` | NPCNavigation | 栗子 | D1-01 早安、D1-09 晚安、D1-02 开灯换衣、死后早晨她已经在床边（R2-P1：Day 2 起的早安改为 `seek player`，不再固定走到这里） | 脚本：day1.story（intro_wake、d1_goodnight）、reactions.story（react_good_morning 死后分支 warp）；代码：MenuFarmSpawn.BedSideId | 保留 |
| `living_room` | NPCNavigation | 栗子 | D1-03 室内清扫；D2 下午硬闯书房时她把玩家领到这里；日常 sweep | 脚本：day1.story（d1_dress、d1_chores）、reactions.story study_walk_out；表：schedule.csv（sweep） | 保留 |
| `fireplace` | NPCNavigation | 栗子 | 手镜、D2-05 壁炉长谈（坐）；日常 tea | 脚本：day2.story d2_fireside（lead、pose sit）；表：schedule.csv（tea） | 保留 |
| `farmhouse_door` | NPCNavigation | 栗子 | D2-06 离场、D2-08 回场；路线经过点（R1：不再用于 D1-04 领路）；R2-P1：D1-09 观星回农舍的入口（途经点） | 脚本：day1.story d1_goodnight（lead via）、day2.story（d2_leave、d2_return）；表：routes.csv（field_round、night_return） | 保留 |
| `sheep_pen` | NPCNavigation | 栗子 | D2 上午自由时间（喂羊）、D2-02 小羊；日常 feed | 脚本：day2.story（d2_morning、d2_sheep）；表：schedule.csv（feed） | 保留 |
| `sheep_fence` | NPCNavigation | 栗子 | R1：D1-04 故意走错路、停下看小羊（行为点）；D1 下午自由时间她在这里照顾小羊 | 脚本：day1.story（d1_walk、d1_afternoon） | 保留 |
| `farm_junction` | NPCNavigation | 栗子 | R1：D1-04 耕地区与动物区之间的岔路口（途经点，经过不停） | 脚本：day1.story d1_walk（lead via） | 保留 |
| `farm_field` | NPCNavigation | 栗子 | D1-05 田间教学、D2-03 收获；日常 till | 脚本：day1.story（d1_walk、d1_field）；表：routes.csv（field_round） | 保留 |
| `kitchen_stove` | NPCNavigation | 栗子 | D1-06 泡茶、D3-04 危险茶；日常 cook | 脚本：day1.story d1_tea；配置：NpcStatsConfig.cookPoint；表：schedule.csv（cook） | 保留 |
| `kitchen_counter` | NPCNavigation | 栗子 | D2-03 收获后领去厨房、D2-04 做饭教学 | 脚本：day2.story d2_harvest（lead）、d2_lunch | 保留 |
| `dining_table` | NPCNavigation | 栗子 | D1-06 泡茶（坐）、D2-04 吃饭；日常 eat | 脚本：day1.story d1_tea；配置：NpcStatsConfig.eatPoint；表：schedule.csv（eat） | 保留 |
| `stargazing_kuri` | NPCNavigation | 栗子 | D1-08 看星星时她躺的位置；日常 stargaze | 脚本：day1.story d1_stars；表：schedule.csv（stargaze） | 保留 |
| `stargaze_return` | NPCNavigation | 栗子 | R2-P1：D1-09 观星后返回农舍的中转点（途经点，经过不停；避免沿屋角贴墙走） | 脚本：day1.story d1_goodnight（lead via） | 保留 |
| `cemetery` | NPCNavigation | 栗子 | D1-07 扫墓、D2-06 离场的目的地；日常 tend_graves | 脚本：day1.story d1_graves；表：schedule.csv（tend_graves） | 保留 |
| `study_room` | NPCNavigation | 栗子 | **她的夜间住处**（睡觉、阅读）；R1：D2 下午自由时间她在这里坐着休息；D2-08 回场的终点 | 脚本：day1.story d1_goodnight、day2.story d2_afternoon、reactions.story study_walk_out；配置：NpcStatsConfig.sleepPoint；表：routes.csv（night_return）、schedule.csv（read、sleep） | 保留 |
| `knife_rack` | NPCNavigation | 栗子 | 危险茶超时取刀、正式警报首次取刀（工程 D3-05/06） | 脚本：d3_tea.story、d3_main.story | 保留 |
| `task_board_kuri` | NPCNavigation | 栗子 | R2-P1：D1-03 清扫后她提到任务列表（已摆放才走过去，没摆放就原地说）；自由模式介绍任务板时她站的位置（工程 D3-11） | 脚本：day1.story d1_chores（goto optional） | 保留 |
| `basement_entrance` | NPCNavigation | 栗子 | 地下室入口；室内巡航与终局门外演出的候选点，待核可达性 | 代码：ChaseLogic（巡航候选）；脚本：d3_main.story | 保留 |
| `maze_entrance` | NPCNavigation | 栗子 | 正门外的迷宫入口；正门落点候选，迷宫内部不巡航 | 暂无（当前代码 / 脚本均未引用；追逐用 `guard_maze_exit` 与 Estate 区域） | 保留 |
| `maze_return_gate` | NPCNavigation | 栗子 | 迷宫返回门；出口巡航与守候位置由负责人核对 | 代码：ChaseLogic（巡航候选） | 保留 |
| `grave_memory` | StoryAnchors | 双方 | D1-07 扫墓时她面向的墓碑（cemetery 的朝向也对着它） | 暂无（墓碑做好后接入） | 保留 |
| `grave_sora_focus` | StoryAnchors | 栗子 | O2：D1-07 扫墓时她说 Sora 的话前，视线（NPCGaze）转向的 Sora 主墓；没摆放 / 没确认就不转头、直接说 | 脚本：day1.story d1_graves（`look obj:grave_sora_focus`） | 保留 |
| `stargazing_player` | StoryAnchors | 玩家 | D1-08 看星星时玩家的站位提示 | 暂无（抬头检测不依赖它，只作摆放提示） | 保留 |
| `task_board` | StoryAnchors | 道具 | 自由模式任务板放置位置与朝向（工程 D3-11） | 代码：TaskBoardSetup、TaskBoardView | 保留 |
| `sky` | StoryAnchors | 栗子 | D1-08 观星时栗子的仰望视线点；没摆放 / 没确认时跳过 | 脚本：day1.story d1_stars（`look sky`） | 保留 |
| `radio` | StoryAnchors | 栗子 | D2-05 壁炉长谈时收音机方向视线点；没摆放 / 没确认时跳过 | 脚本：day2.story d2_fireside（`look radio`） | 保留 |
| `bookshelf` | StoryAnchors | 栗子 | D2-05 壁炉长谈讲小鹿故事时的书架方向视线点；没摆放 / 没确认时跳过 | 脚本：day2.story d2_fireside（`look bookshelf`） | 保留 |
| `fireplace_focus` | StoryAnchors | 栗子 | D1-04 手镜感谢与 D2-05 壁炉长谈时的炉火视线点；没摆放 / 没确认时跳过 | 脚本：day1.story d1_mirror_thanks、day2.story d2_fireside（`look fireplace_focus`） | 保留 |
| `ending_b_kuri_wait` | EndingAnchors | 栗子 | 终局入口的哭戏、结局 B 重逢（第 6、7 节） | 代码：MenuSceneFlow.Endings | 保留 |
<!-- POINTS:END -->

### 已废弃 ID

执行 **Setup Story Points** 时，场景里 `StoryPoints` 根节点下还留着这些 ID 的点位，会被**直接删除**（Undo 可撤销，Console 逐个列出；只删 `StoryPoints` 下的点位标记，不碰场景里其他同名物体；有子物体的会跳过并警告）。WakeSpawn 的迁移逻辑不变：`Day1_PlayerSpawn` 改名，`Day2_WakeSpawn`、`FarmLife_PlayerSpawn` 与 WakeSpawn 同位置才删。**Validate Story Points** 发现不在正式清单、也不在废弃列表里的点位会警告。

<!-- RETIRED:BEGIN -->
| 已废弃 ID | 原因 / 去向 | Setup Story Points 的处理 |
|---|---|---|
| `Day1_PlayerSpawn` | 改名为 `WakeSpawn` | Setup 时自动迁移（保留位置、朝向、确认状态） |
| `Day2_WakeSpawn` | 合并进 `WakeSpawn` | 与 WakeSpawn 同位置（1 cm 内）才自动删除，否则只报告 |
| `FarmLife_PlayerSpawn` | 合并进 `WakeSpawn` | 与 WakeSpawn 同位置（1 cm 内）才自动删除，否则只报告 |
| `mirror_search` | 手镜在扫地时被找到（`item_found:hand_mirror`），不需要独立点位 | Setup 直接删除 |
| `tea_table` | 合并进 `dining_table` | Setup 直接删除 |
| `stargazing` | 拆成 `stargazing_kuri` + `stargazing_player` | Setup 直接删除 |
| `front_gate` | 正门复用 `Zijian_Outdoor/Front Key Gate`；追逐入口用 `maze_entrance` | Setup 直接删除 |
| `front_gate_alarm` | 警报是信号，不是点位；追逐重生用 `Chase1_Checkpoint` | Setup 直接删除 |
| `midnight_cemetery` | 合并进 `cemetery` | Setup 直接删除 |
<!-- RETIRED:END -->

**P3 清理（2026-11-25）**：逐点审计见 [D3/StoryPoints_Audit.md](D3/StoryPoints_Audit.md)。`house_back` 没有任何行为引用（day1.story 只剩一行注释，P1-06 起观星路线改走 `house_rear_right` / `house_rear_left`），已从 `Points` 移到 `StoryPointsSetup.RemovedPointIds`；场景里的残留物体用菜单 **FarmSide/Tools/Build/Story/Remove Unused Story Points** 删除（先列清单、弹确认框、可 Undo；删前会重新扫描，仍有引用就跳过）。Validate 对残留的 `RemovedPointIds` 点位给警告。

O2（2026-11-25）新增：`grave_sora_focus`（StoryAnchors，墓地 Sora 台词的视线点）。R1（第一轮试玩后）新增：`sheep_fence`（行为点）、`farm_junction`（途经点）。R2-P1（第二轮试玩后）新增：`stargaze_return`（途经点）。相对 M4.8 新增的点位：`bedroom_door`、`kitchen_counter`、`house_back`、`stargazing_kuri`、`knife_rack`、`task_board_kuri`、`maze_entrance`、`maze_return_gate`、`stargazing_player`、`task_board`。`study_room`、`basement_entrance` 保留，用途改了。

## D3 追逐巡航点

庄园正门、迷宫出口、观星点、墓园、农田、羊圈、牛棚，以及卧室、客厅、灶台前、书房和地下室。排除迷宫内部；搜寻失败按庄园内外巡航或守候。各位置与现有 ID 的对应、Estate 盒及另需负责人确认的入口/守候位置见 [D3 接口台账](D3/IntegrationContracts.md)。

## 日程路线（routes.csv 需要同步）

| route_id | 路线 |
| --- | --- |
| `field_round` | `farmhouse_door` → `farm_field` |
| `night_return` | `farmhouse_door` → `study_room` |

## 操作流程

1. 负责人在农场加载后先 Validate，对照手摆坐标。历史 Setup 会删除列为废弃的对象（2026-11-21 时场景里仍有 configured=1 的 front_gate；2026-11-25 复核：保存的 Shicheng_NPC 里已没有它）；D3 补缺需保留这些现场对象与变换。
2. 手动摆放后，选中这些点执行 **Confirm Selected Story Points**，再执行 **Validate Story Points**，检查缺失、重复的 ID、没有确认的点、玩家出生点重叠，以及 NavMesh 路径是否完整。
3. 需要新的点位时，先改 StoryMasterOutline.md 第 13 节，再改本页，最后改 `StoryPointsSetup.Points`。

## 代码同步（P0 已完成，2026-11-21）

- `StoryPointsSetup.Points`：29 个点位（P3 移除 `house_back`，见下面「P3 清理」；O2 新增 `grave_sora_focus`；R1 新增 `sheep_fence`、`farm_junction`；R2-P1 新增 `stargaze_return`，`StoryPointsSetup.Unplaced` 里的点在原点时 Validate 只提醒摆放），与本页一致。
- **WakeSpawn 迁移**：Setup 时如果场景里没有 `WakeSpawn`、只有一个 `Day1_PlayerSpawn`，就把它改名为 `WakeSpawn`（GameObject 名和 `StoryPointPlacement.PointId`），世界姿态和 configured 状态不变（可 Undo）。`Day2_WakeSpawn`、`FarmLife_PlayerSpawn` 如果和 `WakeSpawn` 在同一位置（1 cm 内）会被删除，否则只在 Console 报告，由你决定。
- **废弃 ID（B1 补丁起自动删除）**：`StoryPointsSetup.DeprecatedPoints` 是已废弃列表（对应上面的「已废弃 ID」表）；Setup 会把 `StoryPoints` 下残留的这些点位删掉（Undo 一步撤销）。Validate 对残留的废弃点位、以及不在清单里也不在废弃列表里的点位给出 warning。新增 / 删除点位时，先改总脉络第 13 节，再改本页，最后改 `Points` / `DeprecatedPoints`。
- `MenuFarmSpawn.WakeSpawnId = "WakeSpawn"`；`Day1SpawnId`、`FarmLifeSpawnId` 保留（值也是 WakeSpawn）。Day 1 和 Farm Life 都从 `WakeSpawn` 出生；找不到时**回退一个版本**：Day 1 用 `Day1_PlayerSpawn`，Farm Life 依次用 `FarmLife_PlayerSpawn`、`Day1_PlayerSpawn`，并在 Console 警告。`MenuConfig.day1SpawnPath` 留空 = `StoryPoints/PlayerSpawns/WakeSpawn`。
- `NpcStatsConfig`：`cookPoint = kitchen_stove`、`eatPoint = dining_table`、`sleepPoint = study_room`（代码默认值已改；Setup 时只填空值，不覆盖）。
- `schedule.csv`、`routes.csv`、`activities.csv`：按 StoryMasterOutline 第 8 节更新（英文标签；`night_return` 终点改为 `study_room`）。
