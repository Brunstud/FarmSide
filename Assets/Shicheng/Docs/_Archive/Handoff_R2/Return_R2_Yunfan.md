# 回传文档 R2（Yunfan，室内）

姓名：Yunfan　日期：2026-11-25　分支 / 提交：`feature/yunfan-house`，尚未提交

说明：R2 清单的 a–m 和遗留 1 条都做了，已通过批处理重新生成（无编译错误，寻路检查全部通过）。**还没有进过 Play**，所以凡是要"看一眼"才能确认的地方（盖板翻的方向、字号、遮挡）都写的是"未实测"。路径都相对 `Assets/Yunfan/`，场景路径都在 `Indoor_Root/House/` 下。

## 1. 实际发出的信号

| 信号名（逐字） | 文件:行号 | 触发时机 | 一次还是可重复 | 已自测？ |
|---|---|---|---|---|
| `book_read:up` / `book_read:mid` / `book_read:down` | Scripts/Study/Book.cs:36 | 拿着该册按扳机，翻到最后一页时 | 可重复（翻过最后一页会回到第一页，再翻到最后一页会再发） | 否 |
| `knock:study` | Scripts/Study/DoorKnock.cs:54 | 手柄以 ≥ 0.6 m/s 的速度碰到书房门板，且游戏时间在 16:00–18:00 内 | 可重复（两次之间至少隔 0.25 秒） | 否 |

订阅的信号：`study_gramophone:play` / `study_gramophone:stop`（Scripts/Study/Gramophone.cs）。

## 2. 改动清单

| 类型 | 路径 | 改了什么 / 加了什么组件 |
|---|---|---|
| 脚本（新） | Scripts/Study/Book.cs | 手持、扳机翻页的书；三册寓言和农事簿共用 |
| 脚本（新） | Scripts/Study/Gramophone.cs | 留声机 |
| 脚本（新） | Scripts/Study/DoorKnock.cs | 敲门 |
| 脚本 | Scripts/LivingRoom/ClockChime.cs | 时针、分针读 `GameClock.I.hour` |
| 脚本 | Scripts/Interaction/LightSwitch.cs | `LightSwitch.TurnOffAll()` |
| 脚本 | Editor/ 下各 Builder、BuildKit、PlaceholderSfx | 对应的生成改动 |
| Prefab（新） | Prefabs/Props/ 下 18 个 | 见第 3 节 |
| Prefab | Prefabs/ 下 House、五个房间、`House_NavMesh.asset` | 全部重新生成，NavMesh 重烘 |
| 场景 | Scenes/Yunfan_Indoor.unity、Sandbox/ 下各测试场景 | 重新生成 |

各项的做法：

- **a) 盖板感应器**：已挂。`doorLeaf` 留空（盖板根物体就是转动的那块，轴心在合页上），`hingeAxis` = (0, 0, -1)，`openAngle` = 88（合页上限是 90），`range` 1.2。另外在合页边加了一条 6 cm 高的木条 `HingeRail`，让盖板的外形中心略高于合页；按 `AwayAngle` 的算法，她从西侧（走廊或楼梯上）接近时会选正角度，也就是向上翻。**方向未实测。**
- **b) 三册书**：`Book_Up`、`Book_Mid`、`Book_Down`，放在书房西墙新加的矮柜 `Sideboard` 上。拿在手里按扳机翻页，一页一段英文，页脚显示页码。书页是不受光照的材质，房间黑着也能读。
- **c) 挂钟**：客厅的落地钟改名 `WallClock`，时针和分针读 `GameClock`，没有自己的计时器。场景里没有 `GameClock` 时指针不动。
- **d) 暗门可走**：原因不是 `NavMeshModifier`，是暗门厨房一侧那条挡缝的边条 `KitchenTrim` 带碰撞体，把 1.2 m 的门洞收窄到 1.04 m，扣掉寻路半径后不够宽。已去掉它的碰撞体（外观保留），重烘。
- **e、h) 椅子**：餐桌和四把椅子整体往北挪了 0.3 m。两把椅子见第 4 节。
- **i) 沙发**：改名 `Sofa_Fireplace`。茶几 `CoffeeTable` 和上面的书不再参与烘焙，沙发前到壁炉之间整块可走。**后果：她的路径可能穿过茶几**，要绕开的话你可以在运行时给 `CoffeeTable` 挂 `NavMeshObstacle`。
- **f) 留声机**：`Gramophone`，在矮柜北端。3D 音源，循环，clip 槽是空的。书房门和暗门都关着、且玩家在书房外时低通到 900 Hz。没有 clip 时收到 `play` 不会出声。
- **g) 敲门**：见第 1 节。敲门声是占位音效。
- **k) 纸条**：见第 4 节的表。
- **l) 旧物**：花冠 `Crown_Memorial` 在书房东北角的木台上；旧椅垫 `Cushion_Patched` 在客厅西北角扶手椅上；压花夹在农事簿第 3 页。
- **遗留**：`LightSwitch.TurnOffAll()` 已加，关掉所有带墙上开关或按钮的灯（厨房、卧室两盏、客厅）。储藏间通电后的灯和书房揭露后的灯不归它管。

**没做的项和原因：**

- 没有没做的项。下面几处和清单的写法不完全一样，请确认：
  - **花冠和压花是几何体拼的示意物**（小球、细环、扁片），不是模型。我方资源包里没有花。
  - **三册书的英文书名是我译的**，清单里只有中文书名：*The Little Deer's Two Bowls*、*The Door at the Forest's Edge*、*The Next Friend*。显示在每页顶上，要改告诉我。
  - **N01**：客厅原来没有茶杯架。纸签和两只装饰杯放在沙发背后的矮书架顶上（离壁炉约 3 m）。装饰杯叫 `China`，不可抓取。
  - **H04**：厨房的柜子都打不开，纸条放在冰箱里面下层搁板上（冰箱门能开），可以拿起来。
  - **H01**：夹在书房北墙上的一块旧纸夹板上，书桌东边。
  - 书页文字开了自动缩小字号，放不下时会缩小而不是截断；**是否有哪页缩得太小没看过**。

## 3. 道具 prefab

都在 `Prefabs/Props/`，房间 prefab 里是嵌套实例，名字和场景里一致。

| 物件 | prefab 路径 | 场景中的路径 |
|---|---|---|
| 栗子的椅子 | Props/Chair_Kuri.prefab | `Kitchen/Chair_Kuri` |
| 玩家的椅子 | Props/Chair_Player.prefab | `Kitchen/Chair_Player` |
| 沙发 | Props/Sofa_Fireplace.prefab | `LivingRoom/Furniture/Sofa_Fireplace` |
| 正门 | Props/FrontDoor.prefab | `Exterior/FrontDoor` |
| 卧室门 | Props/BedroomDoor.prefab | `Bedroom/BedroomDoor` |
| 书房门 | Props/StudyDoor.prefab | `Study/StudyDoor` |
| 暗门 | Props/SecretDoor.prefab | `Study/SecretDoor` |
| 地窖活板门 | Props/CellarHatch.prefab | `Cellar/CellarHatch` |
| 茶杯（`tea_cup`） | Props/TeaCup.prefab | `Kitchen/TeaCup` |
| 玩家的床 | Props/Bed_Player.prefab | `Bedroom/Bed_Player` |
| 挂钟 | Props/WallClock.prefab | `LivingRoom/WallClock` |
| 三册书 | Props/Book_Up.prefab、Book_Mid.prefab、Book_Down.prefab | `Study/Book_Up` 等 |
| 手镜（`hand_mirror`） | Props/HandMirror.prefab | `LivingRoom/HandMirror`（扫出来之前未激活） |
| 我补的：水壶（`kettle`） | Props/Kettle.prefab | `Kitchen/Kettle` |
| 我补的：收音机 | Props/Radio.prefab | `LivingRoom/Radio` |
| 我补的：留声机 | Props/Gramophone.prefab | `Study/Gramophone` |

两把椅子是两个 prefab，没有共用。

**没做成独立 prefab 的**：灶台和壁炉。它们是房间里固定的结构（灶台是台面模型加旋钮和点火按钮，壁炉是砖砌的一组方块加火），拆出来会带走一大块房间。它们是独立物体、名字唯一：`Kitchen/Furniture/Stove`、`Kitchen/StoveControls`、`LivingRoom/Fireplace`。厨房没有刀架，刀是 `Kitchen/Knife`。

## 4. 场景对象（层级路径 + 命名）

**更正 R1 回传里的两处**：活板门的路径是 `Cellar/CellarHatch`（R1 写成了 `Cellar/StairCover/CellarHatch`）；枕头现在在 `Bedroom/Bed_Player/PillowSleep`（R1 时在 `Bedroom/BedInteraction/PillowSleep`）。

| 对象 | 场景层级路径 | 世界坐标 / 说明 |
|---|---|---|
| 床 | `Bedroom/Bed_Player` | 根在 (-6.78, 0, 4.75)。子物体：床模型 `Bed`、`PillowSleep`（挂 `Bed`）、`BedSide`（床东侧 0.95 m，(-5.83, 0, 4.75)，朝西面向床） |
| 各扇门 | 见第 3 节 | `FrontDoor`、`BedroomDoor`、`StudyDoor` 有感应器；`SecretDoor` 没有 |
| 地窖活板门 | `Cellar/CellarHatch` | 有感应器，见第 2 节 a |
| 栗子的椅子 | `Kitchen/Chair_Kuri` | 餐桌东南那把。座位中心 (4.75, 0, -4.25)，本地 +Z 朝北（朝餐桌）。往后拉是往南 |
| 玩家的椅子 | `Kitchen/Chair_Player` | 栗子正对面。座位中心 (4.75, 0, -3.15)，本地 +Z 朝南（朝餐桌） |
| 栗子椅子背后的空地 | — | (4.75, 0, -4.85) 在 NavMesh 上；南墙内侧在 z = -5.8 |
| 餐垫 | `Kitchen/PlaceMat` | (4.75, 0.75, -3.70)，在玩家椅子正前方的桌面上，离座位中心 0.55 m |
| 沙发 | `LivingRoom/Furniture/Sofa_Fireplace` | 占地 x -4.4..-3.5、z -4.0..-1.9，面朝西（-X，朝壁炉）。座位中心约 (-3.95, 0.42, -2.95)，朝向 yaw = 270° |
| 沙发前的可走地面 | — | 中心 (-5.2, 0, -2.95)，在 NavMesh 上 |
| 暗门两侧 | — | 没有放点位，给坐标：厨房一侧 (6.65, 0, -0.7)，门洞中间 (6.65, 0, 0)，书房一侧 (6.65, 0, 0.8) |
| 挂钟 | `LivingRoom/WallClock` | 客厅北墙，(-3.3, 0, -0.3)，钟面朝南，中心高 1.88 m |
| 留声机 | `Study/Gramophone` | (2.94, 0.78, 3.9) |
| 花冠 | `Study/Crown_Memorial` | (7.01, 0.93, 5.51) |
| 旧椅垫 | `LivingRoom/Furniture/Cushion_Patched` | (-6.85, 0.43, -0.68) |

椅子：不是 Static，不可抓取，没有 Rigidbody，碰撞体在子物体 `Model` 上，带 `NavMeshModifier`（Ignore From Build）。椅背南边到南墙有 1.35 m。

纸条和手记（都不发信号）：

| ID | 物体 | 位置 | 读法 |
|---|---|---|---|
| N01 | `LivingRoom/Furniture/Note_SecondCup` | 沙发背后矮书架顶上，两只杯子旁 | 凑近看 |
| N02 | `Kitchen/Note_Recipe` | 砧板后面靠墙的台面上 | 凑近看 |
| H04 | `Kitchen/Note_SaveSoup` | 冰箱里下层搁板 | 可拿起 |
| H01 | `Study/Keepsakes/Note_TeaAgain` | 北墙纸夹板上，高 1.4 m | 凑近看 |
| H02 | `Study/Note_LastCup` | 书桌抽屉里靠后，手电筒后面 | 可拿起 |
| H03 | `Study/FarmMap/BackNote` | 地图背面，翻过来看 | 地图正面没动 |
| N07、H05、H06、H07 | `Study/FarmBook` | 书桌右后角；一本书 4 页，按扳机翻页 | 第 1 页是栗子的笔迹，后三页是斜体、蓝黑色、纸一页比一页旧；压花在第 3 页（H06） |
| N09 | `Cellar/FuseBox/Plate_Maintenance` | 保险丝盒下方 | 凑近看。文字顺序和实际操作一致（先装保险丝，再拉电闸） |

H01、H02、H03 用了三种墨色和字形（正体蓝黑、斜体棕、粗体暗红），都没写名字。

## 5. NavMesh 变更

| 项 | 做了什么 | 连通性自测（批处理里） |
|---|---|---|
| 重烘 | `Prefabs/House_NavMesh.asset` 重新烘焙 | 从 `door_in` 到门廊、客厅、厨房、灶台前、走廊、卧室、书房、楼梯平台、储藏间、Finale 门洞，10 条全部 PathComplete |
| 暗门 | 去掉 `Study/Bookcases/KitchenTrim` 的碰撞体 | 厨房一侧 → 书房一侧 PathComplete，路径长 1.50 m（直线就是 1.5 m）；门洞中间在网格上 |
| 沙发前 | `CoffeeTable`、`TableBooks` 加 `NavMeshModifier`（Ignore From Build） | (-5.2, 0, -2.95) 在网格上 |
| 两把椅子 | `Chair_Kuri`、`Chair_Player` 加 `NavMeshModifier`（Ignore From Build） | (4.75, 0, -4.85) 在网格上 |
| 地窖楼梯 / 盖板 | 没改 | 盖板下方楼梯顶 (2.0, 0, 4.3) 在网格上；`door_in` → 储藏间地板 PathComplete |
| 正门洞口 | 没改，所有门都没有 `NavMeshObstacle` | 同上 |

## 6. 床

和 R1 相同，没有改动：每次抓枕头发 `player_in_bed:<n>`，不发 `player_out_of_bed`。只是枕头挪进了 `Bed_Player` 下面。

## 7. 日更新

和 R1 相同，另外加了一条：两支蜡烛在新的一天开始时熄灭（`task_done:light_candle` 和 `candle_lit:*` 不重发）。R2 新加的东西（书、纸条、留声机、椅子）都不随日更新复位。

## 8. 自测记录

| 信号 / 项目 | 结果 |
|---|---|
| 编译 | 批处理生成通过，无编译错误（`BuildLogs/r2.log`） |
| 寻路 | 第 5 节各项全部通过 |
| 独立 prefab | `Prefabs/Props/` 下 18 个；房间 prefab 里对应物体是嵌套实例，跨物体的引用（手镜 → 纸条，留声机 → 两扇门）核对过还在 |
| `[Event] book_read:*`、`[Event] knock:study` | **未测**，还没进过 Play |

- 地窖活板门自测：**已挂感应器，未实测。** 按算法推算应向上翻、不穿地板；走近会不会掀开、能不能走下去、放手后抖不抖都没看过。如果方向错，我会把现象补给你。
- m) 换装遮挡检查（按生成数据核对，没有在 Play 里逐个角度看过）：
  1. `StudyDoor` 的门洞里没有会卡住门扇的碰撞体，感应器会把它转回 0°，应能完全关上。未实测。
  2. 书房门四周有挡缝的边框（合页侧、门锁侧、门楣）；暗门厨房一侧有柜面和 `KitchenTrim` 边条挡住缝；门上没有玻璃或镂空；书房的墙除了这两个门洞没有其他缺口。未在 Play 里从各个位置看过。
  3. 书房没有真窗。外墙上的百叶窗只是贴在墙外的装饰，墙没有开洞，从室外看不到书房里面。
  4. 书房中间有空地：地毯在 x 3.6..6.0、z 1.9..3.6，上面没有家具。新加的矮柜贴西墙（x 2.72..3.16，z 2.5..4.2），木台在东北角（x 6.82..7.2，z 5.32..5.7），都不在中间。
- 已知问题：
  - 她走向沙发时可能穿过茶几（见第 2 节 i）。
  - 上锁的书房门挂着感应器，门开着的那一两秒玩家可以跟进去（R1 已说明）。
  - 敲门检测用的是手柄上交互器的位置，没用碰撞体；在你们 `Main` 的 XR Rig 上阈值 0.6 m/s 是否合适没试过。

## 9. 对"待你回答"问题的回答

| 编号 | 回答 |
|---|---|
| c) 挂钟的理解 | 按游戏时钟做的，不是真实时间 |
| b) 书页放不下 | 没有删改文字。开了自动缩小字号，是否够大待实测 |
| N09 顺序 | 和实际操作一致，不用改文案 |

## 10. 给 Shicheng 的接口说明

- 改了名字的物体：`Chair_S2` → `Chair_Kuri`，`Chair_N2` → `Chair_Player`，`Sofa` → `Sofa_Fireplace`，`GrandfatherClock` → `WallClock`。这两把椅子从 `Kitchen/Furniture/` 挪到了 `Kitchen/` 下。
- 餐桌和四把椅子往北挪了 0.3 m，如果你已经按旧位置摆过 `dining_table` 之类的点，需要跟着挪。
- 椅子的碰撞体是不带 Rigidbody 的网格碰撞体，直接移动 Transform 即可。
- `HandMirror` 在扫出来之前是未激活的物体。
- `TeaCup.SetFull(bool)`、`LightSwitch.TurnOffAll()` 是公开方法，类都在 `Yunfan` 命名空间。
- 留声机的 clip：把音频赋给 `Study/Gramophone` 上的 `AudioSource.clip` 即可，音源已设成循环。
