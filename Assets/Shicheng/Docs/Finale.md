# FarmSide 终局（Finale）

负责人：Shicheng。代码在 `Assets/Shicheng/Finale/`。本文件每个阶段结束时更新。最后更新：F1.5。

终局是庄园地下一个 15 m × 27 m 的废弃机器人地下室，入口连着 Yunfan 地下室的一扇门（直接走进来，不传送）。房间里的瓷白机器人是前几个没能逃出去的角色
（每一轮玩家操纵的角色名字都不同；她永远只叫主角 "Sunshine"）。被手电照亮时它们冻结，光移开就慢慢追来，碰到玩家 = 被抓，玩家以"下一个角色"从入口重来。

两个结局：
- **逃脱**：穿过远端的**冷白色**光门。
- **回头**：进入房间后，身后的入口会变成一扇**暖琥珀色**光门；原路走回去穿过它，也是一个结局。玩家通常以为回头等于失败——这是一个反常识的选项。
  两扇门都只有光、看不到门后；一冷一暖，一眼就知道哪扇是来的路、哪扇是要去的地方。

**不用任何 UI 文字**告诉玩家"你是谁、上一个坚持了多久、你是第几个"。这些都藏在场景里（名牌、名字墙、留言、死亡地点的机器人）。
唯一的屏幕文字是没拿手电时门口那一行很淡的「……太黑了。」。

---

## 1. 文件与架构

```
Assets/Shicheng/Finale/
├─ Runtime/   （无 asmdef，Assembly-CSharp）命名空间 FarmSide.Finale
│   ├─ FinaleConfig        ScriptableObject：所有可调数值和文本（Data/FinaleConfig.asset）
│   ├─ FinaleController    流程 Idle → Running → Resetting → … → Escaped | Returned；入口 / 出口 / 回头判定、暖门点亮、被抓、两个结局
│   ├─ ChaserDirector      生成（凹槽 / 随机 / 死亡地点 / 身后补刷）、照射判定、SafeZone 标志、驱动机器人状态机、noise 唤醒
│   ├─ Chaser              单个机器人：Dormant / Frozen / Chasing / Waiting / Caught；凹槽里先走出来再交给 NavMeshAgent；手腕名牌
│   ├─ FlashlightBeam      手电：Grabbed / Attached 两种持有、开关 / White–UV / Focus、硬阴影、Illuminates() 照射判定、HeldAny
│   ├─ CopyRegistry        名字池、当前角色、前任、每轮秒数（数据保留；不再显示成卡片）
│   ├─ FinaleAtmosphere    真正的黑暗：区域内关 SkyController / 日月光，黑色平光、反射 0、黑色指数平方雾；离开 / 结局恢复
│   ├─ GlowDoor            光门（发光平面 + 小点光源 + 挡板）；ReturnDoor 起初是普通门洞，LightUp() 1.5 s 亮起
│   ├─ EntryBarrier        入口隐形挡板（没拿手电时启用）+「……太黑了。」
│   ├─ WristTag            玩家左手腕名牌（微光、乱码换名、RemoveAnimated / wrist_tag:* 信号）
│   ├─ NameTag             丝带圈 + 名牌的构建（玩家：微光；机器人：受光）
│   ├─ NameWall            名字墙：划掉的名字 + 刻痕 + 一个没被划掉的 Sora；被抓后新名字被划掉的动画
│   ├─ WallMessages        留言（普通颜料，FinaleConfig.messages）
│   ├─ FinaleText          世界空间 TMP（受光：TMP URP Lit shader graph；不受光：TMP 默认）
│   ├─ SpawnAnchor         凹槽里的机器人站位（Niche prefab 里）
│   ├─ ScreenFader         VR 全屏淡入淡出（相机前的 Quad）
│   ├─ FinalePlayer        玩家工具：Camera.main、脚底、XROrigin、传送、FindController(左右手)
│   ├─ FinaleDevBootstrap  仅 Editor：单独打开场景时生成 XR Origin、模拟器、门外地板、手电（自动装到右手并打开）
│   ├─ FinaleDebugOverlay  仅 Editor / Development Build：F11 面板 + Ctrl+1–7
│   └─ FinaleSceneLoader   放在 Shicheng_NPC 里：Start 时 Additive 加载 Shicheng_Finale
├─ Editor/
│   ├─ FinaleMenus         菜单入口：Build Flashlight / Chaser Prefab、Build Finale Scene、Add Finale Loader
│   ├─ FinaleAssets        Generate Textures（程序贴图）+ 全部材质
│   ├─ FinaleProps         道具 prefab 定义；Rebuild Prop Prefabs (overwrite)
│   ├─ FinaleSceneBuilder  Generated 层级、统计、Validate Finale Layout (after Bake)
│   └─ FinaleMeshKit       把盒子 / 圆柱 / 球拼成一个多材质网格（UV 按米计）
├─ Shaders/FinaleGlow.shader  FarmSide/Finale/Glow：不受雾影响的 HDR 发光（光门、名牌底板、待机灯）
├─ Textures/   Finale_Concrete / Rust / GreenPaint / Wood / Hazard / OilStain（菜单生成）
├─ Materials/  见第 8 节
├─ Props/      道具 prefab；Props/Meshes/ 每个道具一个网格
├─ Meshes/     建筑网格 Arch_Floor / Ceiling / Walls / Stripes（每次重建覆盖）
├─ Data/FinaleConfig.asset
└─ Animations/Chaser.controller
Assets/Shicheng/Prefabs/Flashlight.prefab、Chaser.prefab
Assets/Shicheng/Scenes/Shicheng_Finale.unity
```

F1 删除的：`CopyCard`（复制体卡片）、`FinaleDoor`（入口门降下关闭）、`FlashlightDropPoint`（手电掉在入口地上）。

### 1.1 场景层级（Build Finale Scene）

```
Finale_Root            (0,0,0)；可整体拖动 / 旋转对齐地下室的门。NavMeshSurface（Humanoid，Current Object Hierarchy，Physics Colliders）
├── Generated          每次执行菜单都会删掉重建（不要手动往里放东西）
│   ├── Architecture   Floor、Ceiling（Not Walkable）、Walls（含两个门洞 + 名字墙面板）、Stripes（警示条纹）、
│   │                  Pilasters（壁柱，每 3 m）、Beams（工字梁，每 3 m）、CeilingPipes（两条管道）
│   ├── Props/Structure  Pillar_1..6（F1 的柱子位置）
│   ├── Props/Walls      Niche_1..5（各带 SpawnAnchor）、Pegboard
│   ├── Props/Workshop   Workbench、OperatingTable、ConveyorSegment
│   ├── Props/Storage    Crate ×4、CrateStack、Barrel ×3、FallenCabinet
│   ├── Props/Ceiling    HangingBulb ×9、HangingChain ×5（最低点 ≥ 2.6 m）
│   ├── Props/Pipes      墙脚管道 ×5
│   ├── Details          RobotParts（13 个零件）、Floor（污渍 ×8、排水沟 ×3）、LEDs（待机灯 ×5）、NameWall、Messages
│   └── Doors            EntryDoorway：DoorFrame_Entry、ReturnDoor（Glow / Light / Blocker）、EntryBarrier
│                        ExitDoorway：DoorFrame_Exit、ExitDoor（Glow / Light / Blocker）
├── Points             EntrancePoint (-6,0,1.5)、ExitPoint (0,0,26)
├── Triggers           EntryTrigger、ExitTrigger、ReturnTrigger（入口门洞内侧 1 m）、SafeZone（NavMeshModifierVolume = Not Walkable）
├── FinaleController   FinaleController、ChaserDirector、CopyRegistry、FinaleAtmosphere、ScreenFader、WristTag、FinaleDevBootstrap、FinaleDebugOverlay
└── Chasers            运行时生成的机器人
```

`Generated` 以外的物体只在**缺失时创建**；已存在就保留位置，只重新连线（SafeZone 的 NavMeshModifierVolume 每次同步成它的 BoxCollider 大小）。
改了 FinaleConfig 里的点位 / 触发器尺寸后，要先删掉对应物体再执行菜单。

尺寸（Finale_Root 本地坐标）：内部 X −7.5 ~ 7.5，Z 0 ~ 27，天花板 4 m，墙厚 0.3 m。入口门洞在 z = 0 的墙上，宽 1.2 m、高 2.2 m，中心 x = −6；
出口门洞在 z = 27 的墙中央，默认和入口一样大（`exitMatchesEntrySize`）。

### 1.2 布局要点

| 区域 | 内容 |
| --- | --- |
| 入口区 z 0 ~ 5（含 SafeZone z 0 ~ 4） | 中间空旷，只有地面细节；左墙 z 2.4 ~ 5.6 是名字墙面板（墙面 x = −7.35）和两条留言 |
| 左墙 z 6 ~ 24 | 5 个 Niche（z 7.5 / 10.5 / 13.5 / 16.5 / 19.5），每个里面一个 SpawnAnchor（朝外） |
| 右墙 z 7 ~ 13 | 工作台 + 洞洞板（z 7.6）、木箱；z 14 手术台 |
| 中间 | 6 根柱子；木箱堆 (−0.6, 11)、传送带 (−5, 16.5)、倒下的柜子 (3.4, 17)、油桶组 (−5, 20.5) |
| 通路 | x ≈ −2.5 和 x ≈ 1.15 两条直线通路，宽 ≥ 1.5 m（`routeCheckX`，Validate 菜单检查） |
| 出口区 z 22 ~ 27 | 只有地面细节；出口用 DoorFrame 包边 |

---

## 2. 黑暗规则

**生效范围**：相机在房间里（X −7.5 ~ 7.5，Z 0 ~ 27），或在入口外侧 4 m、门中心左右各 2 m 的门口区域（站在地下室门口往里看也是黑的）。离开就恢复。
两种结局触发后永久恢复（`Suppressed`）。开发模式下一开始就生效（`ForceOn`）。

**生效时**（全部记录原值，恢复时还原）：
- `FindAnyObjectByType<SkyController>()`：禁用该组件，并把它的 `sun`、`moon` 两个 Light 设为 `enabled = false`。找不到就跳过。
- `RenderSettings.ambientMode = Flat`，`ambientLight = darkAmbientColor`（#000000），`ambientIntensity = 0`，`ambientProbe` = 同色（黑）。
- `RenderSettings.reflectionIntensity = 0`（瓷质机器人不反射天空盒；所有终局 Lit 材质也关了 Environment Reflections）。
- 雾：纯黑，ExponentialSquared，密度 0.07。
- 每帧 LateUpdate（执行顺序 1000）再写一次，防止别的脚本改回去。

**会发光的只有**：两扇光门（各一盏 Point Light，range 3）、玩家手腕名牌（很暗）、5 个待机指示灯（不是 Light，不照亮任何东西）。
`Generated` 下除了两扇门的点光源没有任何 Light；除了光门 / 名牌底板 / 待机灯（FarmSide/Finale/Glow），所有材质都没有 Emission。
光门和待机灯用自己的 Glow shader 而不是 URP Unlit：URP Unlit 会被黑雾吃掉（27 m 外的出口只剩约 3% 亮度）。

---

## 3. 手电

| 方式 | 说明 |
| --- | --- |
| Grabbed | 正常用 XRGrabInteractable 拿着。扳机（XRI activate）开 / 关 |
| Attached | `AttachToHand(InteractorHandedness)`：在 XR Origin 下按 interactor 的 handedness 找到那只手的控制器，手电成为它的子物体并把 Attach 点对齐；Rigidbody kinematic、插值关闭、碰撞体关闭、XRGrabInteractable 禁用。开关读该手的 `triggerPressed`（`<XRController>{RightHand}/triggerPressed`），另有键盘 **T**。`Detach()` 恢复成 Grabbed |

- 持有时只认持有的那只手：主按钮 A / X（键盘 Q）= White / UV；副按钮 B / Y 按住（键盘 E）= Focus。
- `IsHeld`（Grabbed 被握住或 Attached），静态 `FlashlightBeam.HeldAny`。
- 阴影：Spot Light **Hard Shadows**，URP 分辨率档位 Medium（`beamShadowTier = 1`），Near Plane 0.1。这样光不会"穿过"柱子照亮后面的机器人，和照射判定一致。
  **需要 URP Asset 允许 Additional Lights 投射阴影**——见第 11 节。
- 开发模式：生成 XR Origin 后等 2 帧，AttachToHand(Right) 并打开。
- 被抓重来：手电留在手里（原本 Grabbed 的话，AttachToHand 到原来那只手），并打开。
- 任一结局：Detach，放到 NPCPoint `ending_flashlight`（关灯）；没有就放在玩家脚边。

---

## 4. 流程

```
Idle ──(相机进入 EntryTrigger)──► Running ──(被碰到)──► Resetting ──► Running …
                                    │
                                    ├─(相机进入 ExitTrigger)──────────────► Escaped   （逃脱）
                                    └─(ReturnDoor 已亮 且 相机进入 ReturnTrigger)──► Returned （回头）
```

**进门条件**：入口门洞里有隐形挡板 EntryBarrier（BoxCollider，不渲染）。`HeldAny == false` 且相机在门外时启用，挡住 CharacterController；拿着手电时禁用
（玩家在房间里时也不会启用，不会把人关在里面）。被挡住（相机距离挡板 < 0.8 m）时播放一声很轻的空间音效（占位），相机前方显示一行很淡的
`tooDarkText`（「……太黑了。」）2 s 后淡出，冷却 10 s。文本设为空即关闭。

**进入（Idle → Running）**：`Raise("story:finale_enter")`；CopyRegistry 重置；生成本轮机器人；名字墙刷新；手腕名牌显示当前名字。

**入口变成光门**：Running 中相机第一次走到 z > 5（`returnDoorLightZ`）时，ReturnDoor 在 1.5 s 内亮起：门洞从黑暗渐变成暖光
（发光强度和灯光从 0 到目标值），一声低沉的嗡鸣（占位），门洞里的挡板启用。玩家回头能看到它的变化。
- **亮起之前**入口只是普通门洞，玩家可以自由退回地下室（不算结局；离开区域后黑暗恢复，回来再变黑）。
- **亮起之后**地下室再也回不去：入口变成结局门。

**被抓（Running → Resetting → Running）**
1. 记录玩家脚底位置和朝向（死亡地点）；0.5 s 淡出到黑；
2. 清除机器人，记录本轮秒数，deaths +1，切换到下一个名字；名字墙出现新名字（稍后划掉）；
3. 手电留在手里并打开；XR Origin 移到 EntrancePoint，**面朝名字墙上最新的名字**；ReturnDoor 直接点亮（醒来时身后就是暖门）；
4. 重新生成机器人：名字 = 刚死去角色的那个机器人**站在死亡地点**（NavMesh.SamplePosition 校正；落在排除区就沿朝房间内部的方向推出去），Dormant，朝向与玩家死前一致；
5. 手腕名牌 1 s 乱码 → 新名字（咔哒声占位）；淡入；新名字 0.8 s 被划掉（刮擦声占位）；
6. `Raise("finale:caught")`，再 `Raise("finale:restart")`。
醒来的位置在 SafeZone 里，玩家可以直接转身回头——这也是允许的。

**逃脱（→ Escaped）**：1.5 s 淡入冷白色 → 清除机器人 → 黑暗恢复 → XR Origin 移到 NPCPoint `ending_spawn`（面朝它的 forward；没有就警告并留在原地）→
手电放到 `ending_flashlight` → `Raise("story:finale_escaped")` → 1.5 s 淡出。

**回头（→ Returned）**：1.5 s 淡入暖琥珀色 → 清除机器人 → 黑暗恢复 → XR Origin 移到 `ending_return_spawn`（没有就警告并用 `ending_spawn`，再没有就原地）→
手电放到 `ending_flashlight`（没有就在玩家脚边）→ `Raise("story:finale_returned")` → 1.5 s 淡出。

### 4.1 SafeZone（回头是容易的，逃脱是困难的）

入口门洞前 4 m 深、整个房间宽度（`Triggers/SafeZone`，BoxCollider 触发器 + **NavMeshModifierVolume，Area = Not Walkable**）。
**烘焙时机器人不能进入这里**——改了 SafeZone 大小或移动 Finale_Root 后必须重新 Bake。
- 追逐中玩家站进 SafeZone：机器人走到离玩家最近的 NavMesh 点（区域边缘），离区域 < 1.2 m 时进入 **Waiting**：agent 停止、身体转向玩家、Animator.speed = 0。
  玩家离开 SafeZone → 回到 Chasing。玩家在 SafeZone 里不会被抓。
- 机器人的生成和死亡地点推移都避开 SafeZone（和入口 / 出口 5 m 排除区合并处理）。

### 4.2 机器人

| 状态 | 行为 | 转换 |
| --- | --- | --- |
| Dormant | 静止，定格在随机姿势（Animator.speed = 0） | 被冻结光照到 → Frozen；玩家脚底水平距离 < 3 m → Chasing；`noise` 且距离 < 8 m → Chasing |
| Frozen | 停住 | 连续未被照到 > 0.25 s → Chasing |
| Chasing | 每 0.25 s 把目的地设为玩家脚底；凹槽里的机器人先走到最近的 NavMesh 点再交给 agent | 被照到 → Frozen；玩家在 SafeZone 且自己靠近区域 → Waiting；水平距离 < 0.7 m → Caught |
| Waiting | 停在 SafeZone 边缘，转身面朝玩家 | 被照到 → Frozen；玩家离开 SafeZone → Chasing |
| Caught | 通知 ChaserDirector → 被抓流程 | — |

- 照射判定（不变）：头 / 胸两点，开着 && 在锥角内 && 在距离内 && 光源到该点的射线没被挡。UV 不冻结（`uvFreezes = false`）。
- 生成：数量 = baseCount + min(deaths, maxExtra)，不超过 maxActive。① 被抓后：刚死的那个站在死亡地点；② 其余约 40%（`anchorSpawnFraction`）
  站在空闲的 SpawnAnchor 上（凹槽里，面朝外，agent 关闭，醒来时先走出来）；③ 剩下的随机：离入口 / 出口 ≥ 5 m、不在 SafeZone、彼此 ≥ 2.5 m、离遮挡物 ≥ 0.8 m。
- 身后补刷：每 25 ~ 40 s 在玩家身后 6 ~ 10 m 生成 1 个 Chasing（不在任何手电照射范围内、不在 SafeZone）。

---

## 5. 隐含线索（取代 F1 的文字卡片）

| 线索 | 实现 | 设计意图 |
| --- | --- | --- |
| **手腕名牌**（玩家） | 左手控制器上的丝带圈 + 小名牌，TMP 写 `CopyRegistry.CurrentName`，微弱自发光（底板 Glow + 文字不受光，亮度在配置里）。被抓重来时 1 s 乱码 → 新名字 | 抬起左手才知道"我现在叫什么"；名字变了，没人告诉你为什么。**将来由 NPC 剧情在第一天给玩家系上**（发 `wrist_tag:attach`，并把 `wristTagShowFromStart` 关掉） |
| **机器人名牌** | 每个机器人左手腕（Humanoid LeftHand 骨骼）同款丝带名牌，写它的 `characterName`。**不发光**，只有被手电照到才看得清（3 m 内能读） | 它们戴着和你一样的名牌——它们曾经也是"你" |
| **名字墙** | 入口内侧左墙（x ≈ −7.35，z 2.5 ~ 5.5，高 1.2 ~ 1.9 m）：一列手刻的名字（PreviousNames）全部被划掉，旁边一排刻痕（每 5 个一组）；**另外有一个没被划掉的名字 Sora**。深色、不发光，只有被手电照到才看得见。被抓后醒来面朝它，新的一行被划掉 | 兼作 Level Transitions 的场景内统计（第几个、死了几次）。Sora 不在名字池里，房间里没有 Sora 的机器人——没被划掉，是因为她没死在这里 |
| **死亡地点的机器人** | 刚才那个角色的机器人站在你死去的地方、朝着你死前的方向 | 沿原路前进时一定会遇到"刚才的自己" |
| **留言**（普通颜料，白光下可见） | 名字墙旁：「光照着它们的时候，它们不会动。 —Aoi」「别在一个方向上照太久。 —Yuu」；入口门框内侧（右侧墙面，只有站在房间里回头看暖门时才会注意到，暖门的光正好照到它），字更小：「我不跑了。 —Sora」 | Aoi、Yuu 是初始机器人，能找到戴着对应名牌的机器人；Sora 是那个回头的人 |

规则（Build Finale Scene 会检查并警告）：`returnedName` 不能在 `characterNames` 里（有就自动删掉）；除 Sora 外的留言署名必须在 `characterNames` 前 `baseCount` 个里；
`baseCount + maxExtra ≤ maxActive`（否则死很多次后初始机器人可能不再生成）。UV 留言系统在 F2。

---

## 6. 信号表

| 信号 | 谁发 | 含义 |
| --- | --- | --- |
| `story:finale_enter` | FinaleController | 玩家进入终局房间（第一次） |
| `finale:caught` | FinaleController | 被抓（重置完成、淡入之后发） |
| `finale:restart` | FinaleController | 紧接 finale:caught，新一轮开始 |
| `story:finale_escaped` | FinaleController | 逃脱结局，玩家已被移到 ending_spawn |
| `story:finale_returned` | FinaleController | **回头结局**，玩家已被移到 ending_return_spawn（或回退点） |
| `wrist_tag:remove` | **剧情系统**（以后） | WristTag.RemoveAnimated()：名牌从手腕上滑落、淡出。回头结局的剧情（她解下你的丝带）由剧情系统发 |
| `wrist_tag:attach` | **剧情系统**（以后） | WristTag.Attach()：第一天给玩家系上名牌 |
| `noise` | 队友 / 调试 Ctrl+5 | 唤醒玩家 8 m 内的休眠机器人（剧情系统也监听它：noise_made） |

终局**不使用** `story:caught`（那是剧情系统的"被 NPC 发现"）。终局只发信号，不写剧情。
新信号和 StorySystem.md 第 5 节的信号表不重名；需要时请把 `story:finale_*`、`wrist_tag:*` 登记进那张表。

---

## 7. FinaleConfig 参数（Assets/Shicheng/Finale/Data/FinaleConfig.asset）

F1.5 起，默认值改变了的字段换了新名字（`darkFog*`、`characterNames` 等），旧资产会直接拿到新的默认值；F1 的旧字段（卡片、入口门、occluders …）被忽略。

| 分组 | 参数（默认值） |
| --- | --- |
| 房间 | roomWidth 15、roomLength 27、ceilingHeight 4、wallThickness 0.3；entryDoorCenterX −6、entryDoorWidth 1.2、entryDoorHeight 2.2；**exitMatchesEntrySize true**（exitDoorWidth / Height 只在关掉时用）；entrancePoint (−6,0,1.5)、exitPoint (0,0,26)；entryTriggerDepth 1.5、exitTriggerDepth 1、returnTriggerDepth 1 |
| 布局 | pillarPositions（F1 的 6 根柱子）；pilasterSpacing 3；beamSpacing 3、beamStartZ 1.5；ceilingPipeX (−5.8, 3.8)、ceilingPipeY 3.55；stripeBottom 0.9、stripeTop 1.1；nicheZ (7.5, 10.5, 13.5, 16.5, 19.5)；concreteTint、floorTint；routeCheckX (−2.5, 1.15)、routeCheckWidth 1.5；**props**（所有摆放的道具：prefab 名、位置、角度、缩放） |
| 光门 | returnDoorColor #FFB766、exitDoorColor #E8F1FF、doorGlowIntensity 3、doorLightIntensity 1.2、doorLightRange 3（≤ 3.5）；returnDoorLightZ 5、returnDoorLightSeconds 1.5 |
| 进门 | tooDarkText「……太黑了。」、tooDarkDistance 0.8、tooDarkSeconds 2、tooDarkFadeSeconds 0.6、tooDarkCooldown 10、tooDarkColor（很淡）、tooDarkFontSize 0.5、tooDarkTextDistance 1.5、tooDarkHeightOffset −0.2 |
| SafeZone | safeZoneDepth 4、waitEdgeDistance 1.2、waitTurnSpeed 120、safeZoneSampleRadius 8 |
| 手电 | beamRange 12、beamSpotAngle 32、beamIntensity 8、beamWhiteColor；**beamShadows Hard、beamShadowTier 1（Medium）、beamShadowNearPlane 0.1**；focus*；uv*；uvFreezes false；beamBlockMask；keyboardPrimary Q、keyboardSecondary E、**keyboardToggle T**；attachLocalPosition / Euler（Attached 时的额外偏移） |
| 机器人 | speedMin 0.6、speedMax 1.2、walkAnimBaseSpeed 0、initialYawSpread 60、repathInterval 0.25、stepOutSpeed 1；wakeDistance 3、noiseWakeDistance 8、unfreezeDelay 0.25、catchDistance 0.7、catchHeight 1.5；baseCount 6、maxExtra 4、maxActive 10；entranceClearRadius 5、exitClearRadius 5、minSpacing 2.5、occluderClearance 0.8、spawnAttempts 200；**anchorSpawnFraction 0.4**、deathSpotPushStep 0.25；身后补刷 25 ~ 40 s、behindDot −0.3、6 ~ 10 m |
| 流程 | fadeToBlackSeconds 0.5、fadeFromBlackSeconds 0.5、fadeToEndingSeconds 1.5、fadeFromEndingSeconds 1.5、escapeFadeColor #E8F1FF、returnFadeColor #FFC485、fadeDistance 0.1；endingSpawnPointId `ending_spawn`、endingReturnSpawnPointId `ending_return_spawn`、endingFlashlightPointId `ending_flashlight` |
| 黑暗 | darkAmbientColor #000000、darkAmbientIntensity 0、darkReflectionIntensity 0、darkFogColor #000000、darkFogDensity 0.07、darkFogMode ExponentialSquared、darkZoneDoorwayDepth 4、darkZoneDoorwayHalfWidth 2 |
| 手腕名牌 | wristTagShowFromStart true、wristTagLocalPosition (0,−0.03,−0.11)、wristTagLocalEuler；tagRingRadius 0.034、tagRingWidth 0.014、tagPlateSize；wristTagFontSize 0.16、wristTagTextColor、wristTagPlateGlow；tagGlitchSeconds 1、tagGlitchCharacters、tagRemoveSeconds 1.2；robotTagFontSize 0.16、robotTagTextColor |
| 名字墙 | nameWallSurfaceX −7.35、nameWallZMin 2.4、nameWallZMax 5.6、nameColumnStartZ 2.6、nameColumnWidth 0.6、nameTopY 1.88、nameBottomY 1.22、nameLineHeight 0.066、nameFontSize 0.42、carveColor、strikeThickness 0.006、strikeSeconds 0.8；tally*；**returnedName "Sora"、returnedNameIndex 2** |
| 留言 | messageFormat `{0} —{1}`、paintColor、messages（文本、署名、位置、角度、字号） |
| 文本 / 材质 | textFont（原 cardFont）、subtitleFontSet；litTextShader、tagRibbonMaterial、tagPlateMaterial、tagGlowMaterial、carveMaterial（Build Finale Scene 自动填） |
| 音效占位 | returnHumClip、tooDarkClip、scrapeClip、tagClickClip（空 = 无声） |
| 名字 | Ren, Mika, Aoi, Yuu, Haru, Rin, Kai, Nao, Emi, Toma, Yuki, Rui, Sana, Mei, Riku, Hana, Shin, Noa, Kei, Ayu |

名字规则：前 6 个 Ren、Mika、Aoi、Yuu、Haru、Rin 是初始机器人，玩家开局是第 7 个 **Kai**；死一次后 Kai 变成新增的机器人（站在死亡地点），玩家变成 Nao，依此类推。
池用完后名字带序号重复（"Ren 2"）。Sora 不在池里。

---

## 8. 美术：道具 prefab 与替换方法

**贴图**（菜单 `Generate Textures`，可平铺、开 mipmap）：Concrete 512、Rust 512、GreenPaint 512、Wood 512、Hazard 256、OilStain 256（带透明）。
**材质**（URP Lit，GPU Instancing，无 Emission，关 Environment Reflections）：Finale_Concrete、Finale_ConcreteFloor、Finale_RustMetal、Finale_GreenPaint、Finale_Wood、
Finale_Hazard、Finale_DarkMetal、Finale_Rubber、Finale_BulbGlass、Finale_OilStain（透明）、Chaser_Porcelain、Finale_Ribbon、Finale_TagPlate、Finale_Carve。
**发光材质**（FarmSide/Finale/Glow）：Finale_DoorReturn、Finale_DoorExit、Finale_StandbyLED、Finale_TagGlow。F1 的 Finale_Wall、Finale_ExitWhite 已不再使用，可以删除。

**道具**（`Finale/Props/`）：Pillar、WallPilaster、IBeam、PipeRun、HangingBulb、HangingChain、Niche（含 SpawnAnchor）、Workbench、Pegboard、Crate、CrateStack（嵌套 4 个 Crate）、
Barrel、ConveyorSegment、FallenCabinet、OperatingTable、DrainGrate、OilStain、RobotPart_Arm / Head / Torso、StandbyLED、DoorFrame。
- 每个道具 = **一个 GameObject**：MeshFilter（`Props/Meshes/<名字>.asset`，每种材质一个子网格）+ MeshRenderer + 碰撞体。
- 大件（Solid）：BoxCollider、投射阴影、NavMeshModifier = **Not Walkable**（机器人不会站到箱子顶上）、Static（Batching / Occluder / Occludee）。
- 小件（零件、污渍、管道、天花板上的东西、待机灯）：无碰撞、不投射阴影、NavMeshModifier = Ignore From Build、Static（Batching / Occludee）。

**换模型**：打开 `Finale/Props/<名字>.prefab`，把 MeshFilter 的 Mesh 换成你的网格、MeshRenderer 的材质换成对应材质（碰撞体按需调整），保存。场景里所有实例一起更新。
`Build Finale Scene` 只创建**缺失的** prefab，不会覆盖你的修改；`Rebuild Prop Prefabs (overwrite)` 才会全部重新生成（会弹窗确认）。
pivot 约定：落地道具 y = 0 在地面；墙上道具（Niche、Pegboard、WallPilaster、DoorFrame）贴墙面、+Z 朝房间；天花板道具（HangingBulb、HangingChain、IBeam）y = 0 在挂点、向下垂。

**性能**：静态物体全部勾选 Static。按代码估算：场景约 180 个物体（Generated 约 170），静态三角形约 2 万（远低于 15 万）；准确数字在 Build Finale Scene 的弹窗和 Validate 菜单里。
运行时另外有：机器人（每个是一个完整的 VRM，数量 ≤ maxActive）、机器人和玩家的名牌、名字墙 / 留言的文字。

---

## 9. 菜单与调试

### 菜单 `FarmSide/Finale/`

| 菜单 | 作用 |
| --- | --- |
| Generate Textures | 生成 6 张程序贴图到 `Finale/Textures/` |
| Build Flashlight Prefab | 生成 `Prefabs/Flashlight.prefab`（Spot：Hard Shadows、Medium、Near 0.1；镜片改为 Lit） |
| Build Chaser Prefab | 生成 `Prefabs/Chaser.prefab`（瓷白 VRM，关反射） |
| Build Finale Scene | 贴图（缺失时）、材质、缺失的道具 prefab → 重建 Generated → 补齐 Points / Triggers / 控制器并连线 → 删除旧的 FlashlightDropPoint 和 CopyCard 丢失脚本 → 保存；弹窗显示物体数 / 三角形数。**不烘焙 NavMesh，不加入 Build Settings** |
| Rebuild Prop Prefabs (overwrite) | 重新生成全部道具 prefab 和网格（覆盖你的替换） |
| Validate Finale Layout (after Bake) | 烘焙后检查：入口区到出口连通、两条通路宽 ≥ 1.5 m、SafeZone 不在 NavMesh 上、入口 / 出口 5 m 内没有独立障碍物；附统计 |
| Add Finale Loader To Active Scene | 活动场景是 Shicheng_NPC 时，加一个 FinaleSceneLoader |

### 按键（FinaleDebugOverlay，Play 中，仅 Editor / Development Build）

| 键 | 作用 |
| --- | --- |
| F11 | 显示 / 隐藏终局面板 |
| Ctrl+1 | 立即被抓 |
| Ctrl+2 | 立即逃脱结局 |
| Ctrl+3 | 重新生成本轮机器人 |
| Ctrl+4 | 冻结 / 解冻所有机器人 |
| Ctrl+5 | Raise `noise` |
| Ctrl+6 | 立即点亮 ReturnDoor |
| Ctrl+7 | 立即触发回头结局 |
| T | （拿着手电时）开 / 关 |

面板：状态（含结局）、当前名字 / copy # / deaths、ReturnDoor 是否亮起、玩家是否在 SafeZone、黑暗是否生效、各状态机器人数量（含 Waiting）、身后补刷倒计时、
手腕名牌、每个手电的 On / Mode / Focus / 持有方式（Grabbed / Attached + 哪只手）/ 角度和距离。

⚠ 按键冲突：剧情面板的 F11、Ctrl+1–6 与这里重叠；XR Device Simulator 的 Q / E 是上下移动、**T 是 Toggle Manipulate Left**。

---

## 10. 需要队友提供

| 谁 | 内容 |
| --- | --- |
| Yunfan | 地下室那扇门的位置和尺寸（我把 Finale_Root 对齐过去；入口门洞宽 1.2 m、高 2.2 m）；室内放 3 个 NPCPoint：**`ending_spawn`**（逃脱后玩家站的位置，蓝箭头 = 朝向）、**`ending_return_spawn`**（回头后玩家站的位置）、**`ending_flashlight`**（结局后手电放的位置）；在地下室放一个 `Flashlight.prefab` |
| 剧情系统（我自己） | 回头结局剧情：她解下你的丝带 → `Raise("wrist_tag:remove")`；第一天系上名牌 → `Raise("wrist_tag:attach")`（同时把 `wristTagShowFromStart` 关掉） |
| Zijian / 全体 | 需要时 Raise `noise`；订阅 `story:finale_enter` / `finale:caught` / `finale:restart` / `story:finale_escaped` / `story:finale_returned` |
| 场景 | Shicheng_Finale 加入 Build Settings（FinaleSceneLoader 用名字加载） |

---

## 11. 已知限制 / 需要确认

- **Quest 上手电没有阴影**：`Assets/_Shared/Settings/Mobile_RPAsset.asset`（Android 用的质量档 Mobile）里 **Lighting → Additional Lights → Cast Shadows 没勾**（`m_AdditionalLightShadowsSupported: 0`）。
  PC_RPAsset 已勾选，所以编辑器里有阴影。勾上之前，Quest 上光会穿过柱子照亮后面的东西（照射判定仍然正确：被挡住的机器人不会冻结）。这个文件在 _Shared，我没有改。
- 字体：项目里没有中文 TMP 字体资源，默认走 KuriSubtitle 的运行时占位（Windows 的 Microsoft YaHei）；**Quest 上会显示方块**，需要在 `FinaleConfig.textFont` 指定一个中文 TMP 字体资产。
- 刻字 / 留言 / 机器人名牌用 TMP 自带的 `TMP_SDF-URP Lit` shader graph（受光）；如果它不可用，会退回不受光的 TMP 材质（在黑暗里也看得见），控制台有警告。
- XR Origin 自带的射线（Near-Far Interactor 的线）和控制器模型不归终局管；射线是不受光的，在全黑里会发光。
- 手腕名牌的位置 / 角度是按 Quest Touch 控制器估的（`wristTagLocalPosition / Euler` 可调）。
- 醒来"面朝名字墙"是让头朝向最新的名字；手电是否正照在墙上取决于玩家的手。
- 凹槽里的机器人醒来时要先走 0.3 ~ 0.6 m 到 NavMesh 上（`stepOutSpeed`），这一步不受 agent 避让。
- 身后补刷的机器人名字是随机挑一个前任的名字（可能与已有机器人重名）。
- 机器人关闭了 VRM10 运行时：头发 / 裙子不摆动、没有表情；骨骼动画正常。
- 结局后场景保持原样，不会自动卸载；ReturnDoor 亮起后不再熄灭。
- Dev 模式下玩家出生在入口门外 1 m，并在门外生成一块临时地板。
- NavMesh 需要手动 Bake；Finale_Root 移动 / 旋转、SafeZone 或道具改动后都要重新 Bake。

---

## 12. 进度

| 阶段 | 状态 | 内容 |
| --- | --- | --- |
| F1 | 已完成 | 场景生成、手电、机器人、流程（进入 / 被抓 / 逃脱）、复制体卡片、氛围、开发出生器、Loader、调试面板 |
| F1.5 | 已完成（待验收） | 真正的黑暗；手电 Grabbed / Attached + 硬阴影；进门条件；双结局（暖色回头门 / 冷白出口）；SafeZone + Waiting；隐含线索（手腕名牌、机器人名牌、名字墙、死亡地点的机器人、留言）取代卡片；废弃机器人地下室美术（程序贴图、22 个道具 prefab）；Validate 菜单；调试 Ctrl+6 / 7 |
| F2 | 未开始 | UV 留言系统 |
