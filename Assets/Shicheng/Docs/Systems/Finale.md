# FarmSide 终局（Finale）

> D3-07 接口边界：成功入锁 `finale:gate_unlocked` 停 Chase1 并启动门外挽留；`finale:gate_open` 只表示门扇开完；持亮灯实际进入才发 `story:finale_enter`，由原终局接管。此处为待接农场演出，玩家可自由走动/取灯。[契约及证据](../D3/IntegrationContracts.md)

负责人为 Shicheng。代码在 `Assets/Shicheng/Finale/`。最后更新为会话 B。

终局是庄园地下一个 15 m × 27 m、净高 2.6 m 的废弃机器人地下室，玩家经 Yunfan 地下室墙洞和 Finale 的入口门步行进入。房间里的瓷白机器人是前几个没能逃出去的角色
（每一轮玩家操纵的角色名字都不同；她永远只叫主角 "Sunshine"）。被手电照亮时它们冻结，光移开就慢慢追来，碰到玩家 = 被抓，玩家以"下一个角色"从入口重来。

两个结局：
- **逃脱**：穿过远端的**冷白色**光门。
- **回头**：进入房间后，身后的入口会变成一扇**暖琥珀色**光门；原路走回去穿过它，也是一个结局。玩家通常以为回头等于失败——这是一个反常识的选项。
  两扇门都只有光、看不到门后；一冷一暖，一眼就知道哪扇是来的路、哪扇是要去的地方。

**不用任何 UI 文字**告诉玩家"你是谁、上一个坚持了多久、你是第几个"。这些都藏在场景里（名牌、名字墙、留言、死亡地点的机器人）。
推上锁的门或未经照明尝试跨过门槛时，入口会出现简短的英文内心独白。

---

## 1. 文件与架构

```
Assets/Shicheng/Finale/
├─ Runtime/   （无 asmdef，Assembly-CSharp）命名空间 FarmSide.Finale
│   ├─ FinaleConfig        ScriptableObject：所有可调数值和文本（Data/FinaleConfig.asset）
│   ├─ FinaleController    流程 Idle → Running → Resetting → … → Escaped | Returned；入口 / 出口 / 回头判定、暖门点亮、被抓、两个结局
│   ├─ ChaserDirector      生成（凹槽 / 随机 / 死亡地点 / 身后补刷）、照射判定、SafeZone 标志、驱动机器人状态机、noise 唤醒
│   ├─ Chaser              单个机器人：Dormant / Frozen / Chasing / Waiting / Caught / Stunned；凹槽里先走出来再交给 NavMeshAgent；手腕名牌
│   ├─ FlashlightBeam      手电：Grabbed / Attached 两种持有、开关 / White–UV / Focus / Flash / 光束宽度、硬阴影、Illuminates() 照射判定、HeldAny
│   ├─ CopyRegistry        洗牌后的名字池、四位前任、每轮时间 / 已读数 / 死因、死亡位置
│   ├─ FinaleAtmosphere    真正的黑暗：区域内关 SkyController / 日月光，黑色平光、反射 0、黑色指数平方雾；离开 / 结局恢复
│   ├─ GlowDoor            光门（发光平面 + 小点光源 + 挡板）；ReturnDoor 起初是普通门洞，LightUp() 1.5 s 亮起
│   ├─ EntryGate / KeyLock / KeyItem    铰链门、钥匙过滤和永久插锁
│   ├─ FinaleVignette      连续移动和转向使用 XRI 隧道暗角
│   ├─ WristTag            玩家左手腕名牌（微光、乱码换名、RemoveAnimated / wrist_tag:* 信号）
│   ├─ NameTag             丝带圈 + 名牌的构建（玩家：微光；机器人：受光）
│   ├─ NameWall            自动换列；逐笔刻名字、划掉、加刻痕，再逐笔写适用遗言
│   ├─ WallStrokes         用有序线段绘制名字、刻痕和遗言；旧内容按颜料合批
│   ├─ UVNote              TMP 留言、运行时署名、光源遮挡和持续阅读判定
│   ├─ WallMessages        留言（普通颜料，FinaleConfig.messages）
│   ├─ FinaleText          世界空间 TMP（受光：TMP URP Lit shader graph；不受光：TMP 默认）
│   ├─ SpawnAnchor         凹槽里的机器人站位（Niche prefab 里）
│   ├─ ScreenFader         VR 全屏淡入淡出（相机前的 Quad）
│   ├─ FinalePlayer        玩家工具：Camera.main、脚底、XROrigin、传送、FindController(左右手)
│   ├─ FinaleDevBootstrap  仅 Editor：单独打开场景时生成 XR Origin、模拟器、门外地板、手电（自动装到右手并打开）
│   ├─ FinaleDebugOverlay  仅 Editor / Development Build：F11 面板与 Ctrl+0–9
│   └─ FinaleSceneLoader   放在 Shicheng_NPC 里：Start 时 Additive 加载 Shicheng_Finale
├─ Editor/
│   ├─ FinaleGatePrefabs   用 Unity Editor API 生成 EntryGate、Key
│   ├─ FinaleMenus         菜单入口：Build Flashlight / Chaser Prefab、Build Finale Scene
│   ├─ FinaleAssets        程序贴图和材质，构建时补齐缺失资源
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
Assets/Shicheng/Prefabs/EntryGate.prefab、Key.prefab、Flashlight.prefab、Chaser.prefab
Assets/Shicheng/Scenes/Shicheng_Finale.unity
```

F1 删除的：`CopyCard`（复制体卡片）、`FinaleDoor`（入口门降下关闭）、`FlashlightDropPoint`（手电掉在入口地上）。

### 1.1 场景层级（Build Finale Scene）

```
Finale_Root            原点在入口门洞底边中点，局部 +Z 指向房间。NavMeshSurface（Humanoid，Current Object Hierarchy，Physics Colliders）
├── Generated          每次执行菜单都会删掉重建（不要手动往里放东西）
│   ├── Architecture   Floor、Ceiling（Not Walkable）、Walls（含两个门洞 + 名字墙面板）、Stripes（警示条纹）、
│   │                  Pilasters（壁柱，每 3 m）、Beams（工字梁，每 3 m）、CeilingPipes（两条管道）
│   ├── Props/Structure  Pillar_1..6（F1 的柱子位置）
│   ├── Props/Walls      Niche_1..5（各带 SpawnAnchor）、Pegboard
│   ├── Props/Workshop   Workbench、OperatingTable、ConveyorSegment
│   ├── Props/Storage    Crate ×4、CrateStack、Barrel ×3、FallenCabinet
│   ├── Props/Ceiling    HangingBulb ×9、HangingChain ×5（默认最低点 ≥ 2.30 m，纯视觉）
│   ├── Props/Pipes      墙脚管道 ×5
│   ├── Details          RobotParts（13 个零件）、Floor（污渍 ×8、排水沟 ×3）、LEDs（待机灯 ×5）、NameWall、Messages
│   └── Doors            EntryDoorway：EntryGate（Frame / Hinge / Key Lock）、DarknessThreshold、ReturnDoor（Glow / Light / Blocker）
│                        ExitDoorway：DoorFrame_Exit、ExitDoor（Glow / Light / Blocker）
├── Points             EntrancePoint (0,0,1.5)、ExitPoint (6,0,26)，数值相对 Finale_Root
├── Triggers           EntryTrigger、ExitTrigger、ReturnTrigger（入口门洞内侧 1 m）、SafeZone（NavMeshModifierVolume = Not Walkable）
├── FinaleController   FinaleController、ChaserDirector、CopyRegistry、FinaleAtmosphere、ScreenFader、WristTag、FinaleDevBootstrap、FinaleDebugOverlay、FinaleVignette
└── Chasers            运行时生成的机器人
```

房间、门、锁、触发器和点位都随 Finale_Root 移动和旋转。配置以房间中央为 X = 0，默认 Generated 偏移 (+6, 0, 0)，因此在 Finale_Root 坐标中房间横跨 X = −1.5 至 13.5，Z = 0 至 27。入口净空 1.20 m × 2.20 m，出口默认同尺寸。地板上表面为 Y = 0，墙体从 Y = 0 到 2.60。`Generated/Architecture/Ceiling` 的 Transform 局部 Y = 2.60，位于顶板下表面。顶板网格和碰撞体向上延伸至 Y = 2.90，中心在 Y = 2.75。验证菜单分别报告可见网格和碰撞体的内表面净高。工字梁底在 Y = 2.30，顶管附件最低在 Y = 2.33，均为纯视觉。

### 地下室对齐

1. 在 `Assets/Shicheng/Finale/Data/FinaleConfig.asset` 的 Inspector 确认 **Ceiling Height = 2.6**、**Ceiling Pipe Y = 2.45**、**Ceiling Hanging Clearance = 2.30**、**Darkness Threshold Setback = 0.05**、**Gate Voice Cooldown = 6**。正常验收时关闭 **Skip Gate Requirements** 和 **Skip Darkness Threshold**。
2. 需要生成场景或更新生成布局时，执行 **FarmSide → Finale → Build Finale Scene**。该菜单会重建 `Generated` 并保存 `Shicheng_Finale`。
3. 用 **FarmSide → Open All Scenes** 加载对接场景，在 `Shicheng_Finale` 选中 `Finale_Root`，按下方约定对齐后仅保存该场景。
4. 在 `Finale_Root` 的 **NavMeshSurface → Bake** 重新烘焙，保存 `Shicheng_Finale`，再执行 **FarmSide → Finale → Validate Finale Layout (after Bake)**。烘焙范围是 Finale 的节点层级。

- 将 Finale_Root 原点对准墙洞底边中点，蓝色 +Z 轴指向终局房间。根节点保持单位缩放，用 Y 轴旋转对齐。门平面为局部 Z = 0，地下室在 −Z，洞底、地下室地板和 Finale 地板均对齐到局部 Y = 0。
- 现有门框两侧立柱各宽 0.15 m，横梁厚 0.15 m，外宽 **1.50 m**、外高 **2.35 m**，框深 0.12 m。给 Yunfan 的墙洞尺寸为**宽 1.54 m、高 2.39 m，洞底齐地**。左右各留 0.02 m。门框落地，名义竖向 0.04 m 余量集中在上方，保持地面连续。
- 墙洞贯穿地下室墙体和碰撞体的全厚，沿门洞 X 居中。地下室墙与 Finale 入口墙可以在 −Z 一侧并存。门洞通行范围保持贯通，地面接缝无台阶，+Z 一侧给向内翻开的门扇留出约 1.20 m 的扫掠空间。入口使用 Finale 的 EntryGate 一扇门。
- `Key.prefab` 和 `Flashlight.prefab` 由队友在关卡放置。场景构建保存开发测试用的 Prefab 引用。

### 1.2 布局要点

| 区域 | 内容 |
| --- | --- |
| 入口区 z 0 ~ 5（含 SafeZone z 0 ~ 4） | 中间空旷，只有地面细节；左墙 z 2.4 ~ 5.6 是名字墙面板（墙面 x = −7.35） |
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
| Attached | `AttachToHand(InteractorHandedness)`：在 XR Origin 下按 interactor 的 handedness 找到那只手的控制器，手电成为它的子物体并把 Attach 点对齐；Rigidbody kinematic、插值关闭、碰撞体关闭、XRGrabInteractable 禁用。开关读该手的 `triggerPressed`（`<XRController>{RightHand}/triggerPressed`），桌面键见计分演示。`Detach()` 恢复 Grabbed |

- 五项输入由实际拿着手电的控制器提供。常规光束 18°–45°，射程反向线性对应 18–9 m；按住 Focus 优先使用聚光参数。机器人照射检查使用当帧实际角度、射程和遮挡。
- 白光打开时按摇杆打出一次 0.15 s 闪光，光锥 60°、射程 8 m，亮度 4 倍。闪光瞬间位于锥体内且头或胸无遮挡的机器人眩晕 2.5 s。冷却 8 s，UV 无法触发。
- `IsHeld`（Grabbed 被握住或 Attached），静态 `FlashlightBeam.HeldAny`。
- 阴影：Spot Light **Hard Shadows**，URP 分辨率档位 Medium（`beamShadowTier = 1`），Near Plane 0.1。这样光不会"穿过"柱子照亮后面的机器人，和照射判定一致。
  **需要 URP Asset 允许 Additional Lights 投射阴影**——见第 11 节。
- 开发模式：生成 XR Origin 后等 2 帧，AttachToHand(Right) 并打开。
- 被抓重来：手电留在手里（原本 Grabbed 的话，AttachToHand 到原来那只手），并打开。
- 任一结局：Detach，放到 NPCPoint `ending_flashlight`（关灯）；没有就放在玩家脚边。

---

## 4. 流程

```
Idle ──(相机进入 EntryTrigger)──► Running ──(被碰到或主动重来)──► Resetting ──► Running …
                                    │
                                    ├─(相机进入 ExitTrigger)──────────────► Escaped   （逃脱）
                                    └─(ReturnDoor 已亮 且 相机进入 ReturnTrigger)──► Returned （回头）
```

**EntryGate**。匹配 `keyId`（默认 `basement`）的钥匙进入锁座周围 0.18 m 后会向正确插入姿态吸附预览，放开握持后永久插入门锁，播放咔哒声并发出 `finale:gate_unlocked`。其他物体和错误钥匙不会触发预览。门依次进入 Locked、Unlocked、Open。任一控制器靠近门扇表面 0.15 m 内，或头部距门扇 0.6 m 内且面向门（点积 > 0.5），即可尝试推门。解锁后即可推门，门扇约 1.2 秒旋入房间约 100°，停用门扇自己的通行碰撞并发出 `finale:gate_open`。ReturnDoor 按原流程点亮。

**DarknessThreshold**。门打开后，地下室侧可走到距门平面 0.05 m 处观察。入口有效宽度取门洞净宽。跨向 +Z 前须持有并开启手电，沿 −Z 返回可直接通过。通过后熄灯仍处于室内，退回门外后再次进门会重新检查。入口内侧出生视为已通过。

门槛通过 XRI 的 `XRBodyTransformer` 和已有 CharacterController 限制向内的移动分量。实际头显跨线时暂时偏移 XR Camera Floor Offset 下的头手追踪空间，并使胶囊水平中心跟随头部。进入流程同时检查门槛状态。门槛节点没有 Collider。需要在 Quest 上验证实际跨步、转头、侧移，以及跨线时打开手电解除追踪偏移的观感。自定义移动提供器如果跳过 XRI 的约束移动，也需要单独验收。

| 条件 | 内心独白 |
| --- | --- |
| 门仍上锁 | It's locked. |
| 打开门后尝试进入，手上没有手电 | It's too dark. I need a flashlight. |
| 打开门后尝试进入，手电尚未开启 | I should turn on the flashlight first. |

同一句间隔至少 6 秒。门锁和黑暗门槛调用 NPC 使用的 `KuriSubtitle.SubtitlePlayer`，沿用英文样式的逐字出现、停留和落字动画。独白使用独立的世界空间字幕实例，默认采用淡蓝 `#BFD8FF` 的字幕色调。

**暗角**。进入黑暗区域时使用 XR Origin 上已有的 XRI 暗角，缺失时在 XR 相机下实例化 Starter Assets 的 `TunnelingVignette`。连续移动和连续转向 provider 驱动暗角。离开区域或触发任一结局时恢复配置。

**进入（Idle → Running）**：CopyRegistry 在场景启动时洗牌一次。进入时用四位前任的实际名字填入 UV 署名，发 `story:finale_enter`，生成开局机器人，刷新名字墙并更新手腕名牌。

**入口变成光门**：Running 中相机第一次走到 z > 5（`returnDoorLightZ`）时，ReturnDoor 在 1.5 s 内亮起：门洞从黑暗渐变成暖光
（发光强度和灯光从 0 到目标值），一声低沉的嗡鸣（占位），门洞里的挡板启用。玩家回头能看到它的变化。
- **亮起之前**入口只是普通门洞，玩家可以自由退回地下室（不算结局；离开区域后黑暗恢复，回来再变黑）。
- **亮起之后**地下室再也回不去：入口变成结局门。

**被抓（Running → Resetting → Running）**

1. 记录本轮名字、生存秒数、本轮首次读到的 UV 留言数、死因、脚底位置和朝向。身份推进一个名字，画面淡出。
2. 清空本轮机器人。手电留在手里并开启，XR Origin 回到 EntrancePoint，朝向新名字所在的位置，暖门立即点亮。
3. 用四位前任和前六次死亡记录重建休眠机器人。死亡位置优先贴合原位置；NavMesh 排除区、重叠或不可走时校正到可用位置。
4. 更新手腕名牌并淡入。清算依次逐笔刻名字（1 s）、划线（0.5 s）、加刻痕（0.3 s）、逐笔写前六次死亡的遗言（2 s）。玩家可以移动，机器人由导演暂停。第七次起仍保留约 4 s 的总节奏，继续更新刻名、划线和刻痕。
5. 恢复追逐和身后补刷计时。捕获发 `finale:caught`，重来发 `finale:restart`，最后发 `finale:liquidation_done`。

**主动重来**。Running 时长按左手菜单键 2 秒（桌面 Home），左腕名牌旁的圆环显示进度。提前松开会取消，同一次长按最多触发一次。放弃时发 `finale:give_up`，写入同一套死亡记录并执行清算。清算期间的重复死亡输入会被当前状态挡住。

**正式双门**。StoryGameplay 和 SandboxGameplay 中冷白 ExitTrigger 和已点亮暖门的 ReturnTrigger 进入 M5 演出，详细接线与验收见下节。单独运行 Finale 的旧房间调试仍可使用本地传送与淡入流程。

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
| Stunned | 保持静止 2.5 s；计时期间可以移开手电 | 到期后按当前照射与先前状态继续 |
| Caught | 通知 ChaserDirector → 被抓流程 | — |

- 照射判定：头 / 胸两点，开着 && 在锥角内 && 在距离内 && 光源到该点的射线没被挡。UV 不冻结（`uvFreezes = false`）。
- 每轮名单按 **M7.3 分层**（P1-a 补丁）：A 层（#1、#2 + 本局茶死亡）、B 层（#3 + 本局追逐战 1 死亡）在凹槽与随机点生成；C 层（终局内死亡）站在那次死亡的位置和朝向（死亡发生在本次加载的终局场景里时；否则随机点）。没死过 = 3 台，最多 12 台。
- 身后补刷：每 25 ~ 40 s 尝试在玩家身后 6 ~ 10 m 生成 1 个 Chasing，随机复制名单里的一台（名字和层的速度都一样）。身后补刷可能提高当轮实时数量，和名单共享 maxActive（12）上限。重来时回到名单。

---

## 5. 隐含线索（取代 F1 的文字卡片）

| 线索 | 实现 | 设计意图 |
| --- | --- | --- |
| **手腕名牌**（玩家） | 左手控制器上的丝带圈 + 小名牌，TMP 写 `CopyRegistry.CurrentName`，微弱自发光（底板 Glow + 文字不受光，亮度在配置里）。被抓重来时 1 s 乱码 → 新名字（V0.2 B11：名字放大 ×1.4、琥珀色 `#FFC94A` + 描边，换名后 1.5 s 高亮脉冲；Tea 死亡在睁眼后才播；参数在 FinaleConfig 的 Wrist name highlight 组） | 抬起左手才知道"我现在叫什么"；名字变了，没人告诉你为什么。**将来由 NPC 剧情在第一天给玩家系上**（发 `wrist_tag:attach`，并把 `wristTagShowFromStart` 关掉） |
| **机器人名牌** | 每个机器人左手腕（Humanoid LeftHand 骨骼）同款丝带名牌，写它的 `characterName`。**不发光**，只有被手电照到才看得清（3 m 内能读） | 它们戴着和你一样的名牌——它们曾经也是"你" |
| **名字墙** | 入口内左墙自动换列，约 40 个名字。开局刻四位前任并划掉，刻痕每五道一组，只有 Sora 保持完整。后续每次死亡刻一名，首次六次在对应名字下留普通颜料遗言 | 名字、刻痕和遗言显示逃亡的历史 |
| **死亡地点的机器人** | 前六个死亡的角色保留记录，在各自的死亡点附近重建 | 沿原路能找到原来的角色 |
| **留言**（普通颜料，白光下可见） | 入口门框内侧右侧墙面保留 `I'm not running anymore. —Sora` | Sora 是那个回头的人 |

### 5.1 Blacklight 演示

在 `FinaleConfig.uvNotes` 按房间坐标调整六条留言的位置、朝向和宽度。默认位置依次为左墙安全区后、两个左墙凹槽、中段右通路立柱、手术台附近右壁、出口旁。构建后在 `Generated/Details/HiddenClues` 检查；TMP 正面为本地 −Z。位置应略高于承载面，并避开凹槽侧板、柱子与墙体碰撞面。

1. 从入口走到安全区外，按 A（右手，桌面 `]`）切到 UV，再照向相应表面。紫白字迹在光锥和射程边缘柔和衰减，切回白光或关灯会消失。光源使用手持手电；无手持手电时可用场内开启的手电。
2. 走到 3 m 内，将 UV 持续照在文字上 0.5 s。检查 Overlay 与 Console 中的 `finale:note_read:0` 至 `finale:note_read:5`。中途移开或隔墙会中断计时；同一局反复照同一条只记一次。每个角色记录自己首次读到的条数。
3. 用柱子或凹槽侧板阻隔光束再测试。与机器人照射共用 `beamBlockMask` 和 Raycast 过滤。运行时按文字范围采样，采样点受阻时隐藏整条留言；阅读还测试灯和玩家到字形的射线。

### 5.2 Invisible Writing 演示

地面刻字在房间局部坐标 `(-0.6, 0.004, 6.1)`。关手电，从入口一侧沿中线向前，在字前约 2.4 m 低头斜视。看到凹槽阴影和较亮的槽边后，从正上方俯视或绕到出口侧，观察字迹淡出。位置、朝向、角度和过渡可在 `floorWriting*` 中调整。

Blacklight 由光锥曝光驱动。Invisible Writing 单独使用玩家视线方向与刻字朝向的夹角。两者共用一个 URP TMP SDF Shader 的不同材质模式。Shader 用逐眼投影，地面模式在单通道 XR 中使用双眼位置的平均值来算角度。

---

## 6. 信号表

| 信号 | 谁发 | 含义 |
| --- | --- | --- |
| `story:finale_enter` | FinaleController | 玩家进入终局房间（第一次） |
| `finale:caught` | FinaleController | 捕获或调试死亡清算完毕 |
| `finale:restart` | FinaleController | 捕获或主动放弃后的新一轮开始 |
| `finale:gate_unlocked` | EntryGate | 匹配钥匙固定到锁座，门解锁 |
| `finale:gate_open` | EntryGate | 门扇缓动打开完成 |
| `finale:give_up` | FinaleController | Running 中长按完成，进入重置 |
| `finale:note_read:<index>` | CopyRegistry | 零基索引，对应 `FinaleConfig.uvNotes`，每局每条首次读完时发一次 |
| `finale:liquidation_done` | FinaleController | 每次清算完成并恢复正常机器人流程时发一次 |
| `story:finale_escaped` | FinaleController | 正式 A 已遮挡，即将从农场回菜单 |
| `story:finale_returned` | FinaleController | 正式 B 已回到确认的地下室站位，门已封闭 |
| `wrist_tag:remove` | **剧情系统**（以后） | WristTag.RemoveAnimated()：名牌从手腕上滑落、淡出。回头结局的剧情（她解下你的丝带）由剧情系统发 |
| `wrist_tag:attach` | **剧情系统**（以后） | WristTag.Attach()：第一天给玩家系上名牌 |
| `noise` | 队友 / 调试 Ctrl+5 | 唤醒玩家 8 m 内的休眠机器人（剧情系统也监听它：noise_made） |

终局**不使用** `story:caught`（那是剧情系统的"被 NPC 发现"）。终局只发信号，不写剧情。
会话 A 和 B 的新增信号已登记在 StorySystem.md 第 5 节。

---

## 7. FinaleConfig 参数（Assets/Shicheng/Finale/Data/FinaleConfig.asset）

F1.5 起，默认值改变了的字段换了新名字（`darkFog*`、`characterNames` 等），旧资产会直接拿到新的默认值；F1 的旧字段（卡片、入口门、occluders …）被忽略。

| 分组 | 参数（默认值） |
| --- | --- |
| 房间 | roomWidth 15、roomLength 27、ceilingHeight 2.6、wallThickness 0.3；entryDoorCenterX −6、entryDoorWidth 1.2、entryDoorHeight 2.2；**exitMatchesEntrySize true**（exitDoorWidth / Height 只在关掉时用）；entrancePoint (−6,0,1.5)、exitPoint (0,0,26)；entryTriggerDepth 1.5、exitTriggerDepth 1、returnTriggerDepth 1 |
| 布局 | pillarPositions（F1 的 6 根柱子）；pilasterSpacing 3；beamSpacing 3、beamStartZ 1.5；ceilingPipeX (−5.8, 3.8)、ceilingPipeY 2.45、ceilingHangingClearance 2.30；stripeBottom 0.9、stripeTop 1.1；nicheZ (7.5, 10.5, 13.5, 16.5, 19.5)；concreteTint、floorTint；routeCheckX (−2.5, 1.15)、routeCheckWidth 1.5；**props**（所有摆放的道具：prefab 名、位置、角度、缩放） |
| 光门 | returnDoorColor #FFB766、exitDoorColor #E8F1FF、doorGlowIntensity 3、doorLightIntensity 1.2、doorLightRange 3（≤ 3.5）；returnDoorLightZ 5、returnDoorLightSeconds 1.5 |
| 入口门与独白 | gateFrameWidth 0.15、gateFrameDepth 0.12、gateSocketRadius 0.18（检测与悬停吸附预览）、gateOpenSeconds 1.2、gateOpenAngle 100、gateHandDistance 0.15、gateHeadDistance 0.6、gateHeadFacingDot 0.5、gateVoiceCooldown 6、gateKeyId `basement`；钥匙几何由 key* 配置，锁门提示用 gateLockedText |
| 黑暗门槛 | darknessThresholdSetback 0.05、darknessThresholdNoFlashlightText、darknessThresholdFlashlightOffText，提示共用 gateVoiceCooldown |
| 暗角 | tunnelingVignettePrefab 由菜单指向 XRI Starter Assets；vignetteAperture 0.7、vignetteFeathering 0.2、vignetteEaseIn / Out 0.3 s |
| 主动重来 | restartHoldSeconds 2、keyboardRestart `<Keyboard>/home`、restartRing* 可调 |
| SafeZone | safeZoneDepth 4、waitEdgeDistance 1.2、waitTurnSpeed 120、safeZoneSampleRadius 8 |
| 手电 | beamSpotAngle 32、beamNarrowAngle 18、beamWideAngle 45、beamNarrowRange 18、beamWideRange 9；beamIntensity 8、beamShadows Hard、beamShadowTier 1、beamShadowNearPlane 0.1；focus*、uv*、beamBlockMask、keyboard*；flashSeconds 0.15、flashSpotAngle 60、flashRange 8、flashStunSeconds 2.5、flashCooldown 8 |
| 机器人 | 速度 = robotReferenceSpeed 1.0 m/s × 层倍率（layerASpeed 1.15、layerBSpeed 1.0、layerCSpeed 0.75）± speedJitter 5%、walkAnimBaseSpeed 0、initialYawSpread 60、repathInterval 0.25、stepOutSpeed 1；wakeDistance 3、noiseWakeDistance 8、unfreezeDelay 0.25、catchDistance 0.7、catchHeight 1.5；layerACap 3、teaExtraCap 1、entryCap 6、totalCap 12、maxActive 12（M7.3）；entranceClearRadius 5、exitClearRadius 5、minSpacing 2.5、occluderClearance 0.8、spawnAttempts 200；anchorSpawnFraction 0.4、deathSpotPushStep 0.25、deathSpotMinSpacing 0.9；身后补刷 25 ~ 40 s、behindDot −0.3、6 ~ 10 m |
| 流程 | fadeToBlackSeconds 0.5、fadeFromBlackSeconds 0.5、fadeToEndingSeconds 1.5、fadeFromEndingSeconds 1.5、escapeFadeColor #E8F1FF、returnFadeColor #FFC485、fadeDistance 0.1；endingSpawnPointId `ending_spawn`、endingReturnSpawnPointId `ending_return_spawn`、endingFlashlightPointId `ending_flashlight` |
| 黑暗 | darkAmbientColor #000000、darkAmbientIntensity 0、darkReflectionIntensity 0、darkFogColor #000000、darkFogDensity 0.07、darkFogMode ExponentialSquared、darkZoneDoorwayDepth 4、darkZoneDoorwayHalfWidth 2 |
| 手腕名牌 | wristTagShowFromStart true、wristTagLocalPosition (0,−0.03,−0.11)、wristTagLocalEuler；tagRingRadius 0.034、tagRingWidth 0.014、tagPlateSize；wristTagFontSize 0.16、wristTagTextColor、wristTagPlateGlow；tagGlitchSeconds 1、tagGlitchCharacters、tagRemoveSeconds 1.2；robotTagFontSize 0.16、robotTagTextColor |
| 名字墙 | 墙面 x −7.35、z 2.4 ~ 5.6，列起点 z 2.6、目标列宽 0.6；nameTopY 1.88、nameBottomY 1.18、nameLineHeight 0.066、nameLetterHeight 0.043、carveColor、strikeThickness 0.006、tally* |
| 清算与颜料 | liquidationSeconds 4、nameCarveSeconds 1、strikeSeconds 0.5、tallyCarveSeconds 0.3、lastWordsWriteSeconds 2；lastWords、lastWordsLetterHeight、lastWordsLineHeight、lastWordsStrokeWidth、messageFormat `{0} —{1}`、paintColor、messages |
| 隐藏留言 | uvNotes（文本、零基署名索引、位置、朝向、宽度）、uvNoteFontSize、uvInkColor、uvRangeFadeStart 0.65、beamInnerAngleRatio 0.6、uvReadDistance 3、uvReadSeconds 0.5、uvReadMinimumLight、uvOcclusionSamplesAcross |
| 地面刻字 | floorWritingText、floorWritingPosition、floorWritingEuler、floorWritingViewDirection、floorWritingFadeStartDegrees 12、floorWritingFadeEndDegrees 29、floorWritingOpacity、floorWritingGroove、floorWritingLip、floorWritingLipTexels |
| 文本 / 材质 | textFont（原 cardFont）、subtitleFontSet；litTextShader、tagRibbonMaterial、tagPlateMaterial、tagGlowMaterial、carveMaterial（Build Finale Scene 自动填） |
| 音效 | `FinaleAudioConfig` 控制 Clip、音量、音调、衰减距离、优先级、脚步间距、冻结冷却和低语并发。旧 Clip 会补到新配置的对应空字段 |
| 名字 | characterNames 中的 30 个英文短名；Sora 为保留名 |

每局启动洗牌一次。前四个是初始机器人，第五个是第一轮玩家。每次死亡取下一名，池尾循环回第一个名字。UV 署名索引 0–3 对应四位前任，六条留言覆盖这四位。Overlay 显示当前池位置和本局已读、已写数量。角色记录保留在当局的 `CopyRegistry.Rounds` 中，供调试查询。

---

## 8. 美术：道具 prefab 与替换方法

**贴图**由构建流程补齐。Concrete 512、Rust 512、GreenPaint 512、Wood 512、Hazard 256、OilStain 256（带透明），可平铺并开启 mipmap。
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

### 菜单（`FarmSide/Tools/Build/`、`Tools/Build/Finale/`、`Tools/Validation/Finale/`）

| 菜单 | 作用 |
| --- | --- |
| Build Flashlight Prefab | 生成 `Prefabs/Flashlight.prefab`（Spot：Hard Shadows、Medium、Near 0.1；镜片改为 Lit） |
| Build Entry Gate and Key Prefabs | 重新生成 EntryGate.prefab 和 Key.prefab；修改门框、锁或钥匙几何后执行，再重建场景 |
| Build Chaser Prefab | 生成 `Prefabs/Chaser.prefab`（瓷白 VRM，关反射） |
| Build Finale Scene | 补齐资源；生成 `Finale/Prefabs/UVNote.prefab`、两种隐藏文字材质和场景内的隐藏线索；重建 Generated、连接引用并保存 Shicheng_Finale；之后手动 Bake |
| Rebuild Prop Prefabs (overwrite) | 重新生成全部道具 prefab 和网格（覆盖你的替换） |
| Validate Finale Layout (after Bake) | 烘焙后检查隐藏线索与材质引用、入口到出口连通、两条通路宽 ≥ 1.5 m、SafeZone 不在 NavMesh 上、入口 / 出口 5 m 内没有独立障碍物；附统计 |

### 按键（FinaleDebugOverlay，Play 中，仅 Editor / Development Build）

| 键 | 作用 |
| --- | --- |
| F11 | 显示 / 隐藏终局面板 |
| Ctrl+0 | Running 时模拟一次死亡。与被抓共用清算，死因记为 Debug |
| Ctrl+1 | 立即被抓 |
| Ctrl+2 | 立即逃脱结局 |
| Ctrl+3 | 重新生成本轮机器人（P1-a 补丁：按当前分层名单，并重画名字墙） |
| Ctrl+4 | 冻结 / 解冻所有机器人 |
| Ctrl+5 | Raise `noise` |
| Ctrl+6 | 立即点亮 ReturnDoor |
| Ctrl+7 | 立即触发回头结局 |
| Ctrl+8 | 循环切换 Normal → Peaceful → None → Normal |
| Ctrl+9 | 切换 invincible |
| Home | 长按主动重来 |
| Ctrl+Shift+M | 在 Finale 音频区域内切换专用音源的静音，离开区域后自动解除。Overlay 的 `Active 3D Audio Sources` 统计当前正在播放的 3D AudioSource，静音时仍统计正在播放的音源 |

生效的原有调试开关会在 Console 发黄色 Warning，面板顶部显示 `DEBUG: ...`。`Peaceful` 生成静止机器人，`None` 清空本轮机器人，`invincible` 保留追逐并取消接触捕获。`skipGateRequirements` 只跳过钥匙要求。Inspector 中的 `skipDarknessThreshold` 单独跳过手电门槛，默认关闭。`devStartAtGate` 会把玩家移到门外 2 m 朝门站立，右手临时生成已打开的手电，脚边生成钥匙。正式构建会忽略这些开关和桌面调试按键。

单独打开 `Shicheng_Finale` 时，Editor 中由 FinaleDevBootstrap 生成 XR Origin 和模拟器。关闭 `devStartAtGate` 时从入口内侧 EntrancePoint 出生，EntryGate 已打开，适合测试房间、追逐和结局。开启 `devStartAtGate` 时从门外出生。`devStartWithKeyInserted` 关闭时门保持 Locked、钥匙在脚边，用于测试手动插锁；开启时钥匙会在开局永久插入并把门置为 Unlocked。`devStartFlashlightOn` 控制右手附着的测试手电开局是否点亮。将三个值设为 true、true、false，可直接测试“钥匙已插入、手电已持有但关闭”的门槛分支。测试时让 Game 窗接收键盘输入。FINALE 面板和 F11、Ctrl+1–9 在单场景测试或显式开启的入口测试中可用。Ctrl+0 在 Editor 或 Development Build 的 Running 阶段可用，也可在从 Main 进入 Finale 后使用。

### 计分演示

#### Ambient Highlighting

| 效果 | 触发与检查 |
| --- | --- |
| 机器人苏醒 | 让休眠机器人首次进入追逐，检查两个跟随头骨的微小眼点亮起约 1 s 后淡出，并听到苏醒声。 |
| 机器人补刷 | 身后定时补刷和前六次死亡首次生成对应机器人时，各在实际生成位置发出一次落地声。死亡点离入口远时可在 Unity Audio Profiler 中确认发声位置。 |
| 冷白出口 | 从入口沿通路靠近出口至 6 m 内，检查白门缓慢脉动且嗡鸣逐渐变响。 |
| 追逐低语 | 让追逐机器人进入 6 m，等待 8–15 s，检查定向低语。当前占位是合成气声，语句 “Sunshine...” 由后续替换的 Clip 提供。 |
| 暖光入口 | 走过 returnDoorLightZ，检查既有 1.5 s 亮起渐变并播放低沉门响。 |
| 名字墙清算 | 在被抓后听取名字刻入、划线、刻痕和前六次遗言的逐段声音。 |

#### 空间音频

当前工作区的 `ProjectSettings/AudioManager.asset` 已选择 `Meta XR Audio`。3D 音源使用 `spatialBlend = 1`。所选 Spatializer 出现在当前运行平台的可用列表时启用 `spatialize`，否则使用 Unity 基础 3D 混音。团队需在 Quest 构建上确认插件实际可用，并戴耳机验证转头、前后定位和十机器人时的性能。

退出 Play 后执行 **FarmSide → Finale → Generate Placeholder Sounds**，然后执行 **Build Finale Scene**。菜单沿用 `FinaleConfig` 已绑定的音频配置。首次没有绑定时使用 `Finale/Data/FinaleAudioConfig.asset`。生成菜单只写入 Shicheng 下的配置并只补空引用，保留已有 WAV 和真实素材引用。构建后按原流程烘焙 NavMesh 并保存 Finale 场景。眼点位置可用 `eyeOffset` 按当前 VRM 外观微调。

| 操作 | Quest | 桌面（可配置） | 演示 |
| --- | --- | --- | --- |
| 开关 | 持灯手扳机 | 反引号 | 拿着手电交替开关，观察光源和照射状态。 |
| White / UV | 持灯手 A / X | 右方括号 `]` | 切换白光和 UV，观察颜色。 |
| 聚光 | 按住持灯手 B / Y | 左方括号 `[` | 按住观察光束收窄和射程增加，松开恢复。 |
| Flash | 按下持灯手摇杆 | Insert | 在白光开启时，对 8 m 内视线畅通的机器人闪光并立即移开。检查 2.5 s 眩晕、8 s 冷却、遮挡与 UV 禁用。 |
| 光束宽度 | 持灯手摇杆上下 | 按住 `-` / `=` | 观察面板角度从 18° 到 45°、射程从 18 m 到 9 m。用锥边机器人验证实际照射随之变化，再按住聚光验证优先级。 |

用空手重复五项控制，确认光束不响应。在 Main 的完整 XR 流程验证入口门、内心独白、暗角和重来。

---

## 10. 需要队友提供

| 谁 | 内容 |
| --- | --- |
| Yunfan | 地下室墙洞默认宽 1.54 m、高 2.39 m、底边齐地；提供洞口位置供 Finale_Root 对齐；室内放 3 个 NPCPoint：**`ending_spawn`**（逃脱后玩家站的位置，蓝箭头 = 朝向）、**`ending_return_spawn`**（回头后玩家站的位置）、**`ending_flashlight`**（结局后手电放的位置）；在关卡内放置 `Flashlight.prefab` 和 `Key.prefab` |
| 剧情系统（我自己） | 回头结局剧情：她解下你的丝带 → `Raise("wrist_tag:remove")`；第一天系上名牌 → `Raise("wrist_tag:attach")`（同时把 `wristTagShowFromStart` 关掉） |
| Zijian / 全体 | 需要时 Raise `noise`；订阅 `story:finale_enter` / `finale:caught` / `finale:restart` / `story:finale_escaped` / `story:finale_returned` |
| 场景 | 用 FinaleSceneLoader 从 Main 加载时，确认 Build Profile 的 Scene List 包含 Shicheng_Finale |

---

## 11. 已知限制 / 需要确认

- 当前项目使用 URP 17.5.0 和 UGUI/TMP 2.5.0。Mobile_RPAsset 当前开启附加光阴影。UV 的遮挡由碰撞体采样计算，细小或无碰撞体的遮挡可能漏掉，部分采样受阻会整条熄灭。
- 需要 Quest 实机验证双眼渲染、Shader 变体、颜色和地面刻字对比度，也需要 Unity Play 验证留言射线与生成位置。Shader 在单通道 XR 使用双眼中点计算地面刻字显隐。
- 英文 TMP 文本默认使用项目 SDF 字体；替换 `FinaleConfig.textFont` 时，字体自身须覆盖英文和破折号（构建菜单检查）。旧普通留言和机器人名牌仍使用项目的 TMP URP Lit。名字墙笔画使用 URP Lit 材质。
- XR Origin 自带的射线（Near-Far Interactor 的线）和控制器模型不归终局管；射线是不受光的，在全黑里会发光。
- 手腕名牌的位置 / 角度是按 Quest Touch 控制器估的（`wristTagLocalPosition / Euler` 可调）。
- 醒来"面朝名字墙"是让头朝向最新的名字；手电是否正照在墙上取决于玩家的手。
- 凹槽里的机器人醒来时要先走 0.3 ~ 0.6 m 到 NavMesh 上（`stepOutSpeed`），这一步不受 agent 避让。
- 身后补刷的机器人可能与当轮常驻机器人重名。死亡点重复、处于安全区或靠近门时，生成位置可能向可用 NavMesh 偏移。
- 机器人关闭了 VRM10 运行时：头发 / 裙子不摆动、没有表情；骨骼动画正常。
- 结局后场景保持原样，不会自动卸载；ReturnDoor 亮起后不再熄灭。
- 单场景测试会生成门外临时地板，便于检查进入与退出黑暗区域。
- NavMesh 需要手动 Bake；Finale_Root 移动 / 旋转、SafeZone 或道具改动后都要重新 Bake。

---

## 12. 进度

| 阶段 | 状态 | 内容 |
| --- | --- | --- |
| F1 | 已完成 | 场景生成、手电、机器人、流程（进入 / 被抓 / 逃脱）、复制体卡片、氛围、开发出生器、Loader、调试面板 |
| F1.5 | 已完成（待验收） | 真正的黑暗；手电 Grabbed / Attached + 硬阴影；进门条件；双结局（暖色回头门 / 冷白出口）；SafeZone + Waiting；隐含线索（手腕名牌、机器人名牌、名字墙、死亡地点的机器人、留言）取代卡片；废弃机器人地下室美术（程序贴图、22 个道具 prefab）；Validate 菜单；调试 Ctrl+6 / 7 |
| 会话 A / A.1 | Unity 已验收 | 入口门、钥匙、手电、独白、暗角、主动重来、2.6 m 净高及单向门槛 |
| 会话 B | 代码完成，待 Unity / Quest 验收 | 六条 UV 留言、视角刻字、名字池、名字墙清算、死亡点名单和调试 |

待办：达到上限后，可考虑把最早的死亡机器人重新命名并移到新的死亡地点。会话 B 保留前六次死亡的机器人身份和地点。

## M5 双结局与独立验收

Main 上现有的 `MenuSceneFlow.Ending` 记录转场、欢迎、封门、Credits 和完成阶段。冷白门和暖门都由 FinaleController 检测 Main 相机进入触发区。选择成功时即锁定终局状态、停止追捕与死亡判定。正式选择信号分别是 `story:finale_escaped` 和 `story:finale_returned`。任何持久化解锁应等待 Credits 后的完成信号。

**Ending A**。Main 持有切换协程。冷白遮罩完全覆盖后 Additive 加载并暂时隐藏 Menu，将同一张相机遮罩交给菜单已有 ScreenFader，再停农场、卸载 Finale 和三个 Gameplay 子场景。激活 Menu、复位 Main XR、交还天空并显示 Revealed 标题。淡入后 `MenuController.PlayEndingAWelcome()` 使用现有栗子与空间字幕，`EndingAWelcomeFinished` 后播放 EndingA Credits，结束返回 Home。Settings 和 Restart 继续使用当前会话。

**Ending B**。暖色遮挡期间以 `FinalePlayer.TeleportTo` 调整唯一 XR Origin，玩家脚底落在 `PlayerSpawns/ending_return_spawn`，水平面向 `EndingAnchors/ending_b_kuri_wait`。两者在 Shicheng_NPC 的 StoryPoints 内按唯一 ID 查找，均须确认。栗子在静态表演期间释放导航控制，保留原模型、Animator、表情和空间字幕。Shicheng 的 EntryGate 关闭并恢复门扇碰撞，暖门光幕熄灭，木板、封条和钉子在睁眼前就位。地下室环境归 Yunfan，封闭的是 Shicheng_Finale 的旧门。请在叠加场景中检查门框与地下室通道的对齐。

三句对白按惊讶、释然、微笑播放。门边 3D AudioSource 在对白后依次播放关门、敲击、拉封条和重击。三句对白现在是 `ending_b.story` 里的声明行 `L_endb_welcome_1..3`（文字不变，可走 TTS）。**会话 E 之后的流程**（P1：《夢灯籠》在 `TeleportTo` 成功的那一刻启动，见下方 S2 / P1 说明）：三句欢迎 → 封门音效 → 最后一个声音结束后停 `endingBSealHold`（1 s）→ 0.25 s 切黑 → 全屏装置 Credits（`EndingBCreditsRig`：黑场心跳 → 糖果 FarmSide 标题卡 → 圆柱滚动名单 → 终卡；Credits 期间遮罩 queue 临时降到 4990；可跳过）→ 地窖一幕（`CellarB`，S2：4 s 静默后 `L_endb_cellar_1` / `_2`，点击她或走近 1.3 m 接受，15 s 超时）→ 黑场里回家（`WakeSpawn`、时钟 08:30、栗子到 `bed_side`）→ `CompleteEnding(true)` → 晨起两句 `ending_b_house`（说完发 `story:farm_life_begin`）→ EndingBFreeRoam（Farm Life）。旧版「六秒自由观察 + 世界空间展示板 Credits、原地恢复输入」已退役（`EndingBSet` 展示板仍随 `Setup Ending B Presentation` 生成，用于封门）。**S2 / P1**：`FinalePlayer.TeleportTo` 成功的那一刻（暖光遮挡下，欢迎三句之前）`StoryBgmController.PlayExclusiveOnce(CreditsConfig.endingBSong)`（不再等切黑），前奏垫在三句欢迎和封门音效下面；整曲跨封门 / Credits / 地窖 / 回家 / Farm Life 播完才恢复日常曲，只启动一次。欢迎三句和封门音效期间歌曲自动压 3 dB（`SetExclusiveDuck`，封门音效结束即恢复，只此一段）。**时序保护**：进入封门前按歌曲播放进度（`timeSamples`）算出切黑时刻，要早于 `firstVocalSample` − 1 s；否则只压缩等待——① 封门音效间隔 0.18 s → 0.04 s，② `endingBSealHold` 1 s → 0.5 s，③ 黑场心跳段 4 s → 1 s（只把花瓣 / 心跳提前，不移动切黑）——不删对白、不改歌曲速度；压缩后仍超出就在日志里写出超出秒数。开发构建打日志 `Ending B song timeline`：传送 / 切黑 / firstVocal 三个时刻（歌曲进度，秒）。Credits 装置接手时歌曲已在播：Phase 0 只等到 `firstVocalSample`（花瓣 / 光尘在 `EndingBPacing.DustPlan` 给出的时刻淡入，切黑晚了就立刻开始，早了就在黑场心跳之后慢淡入，不是纯黑静止），标题在 timeSamples 到达的第一帧淡入，停 `endingBTitleSeconds`；没有歌曲、没有 clip 或没标记 `firstVocalSample` 时沿用旧计时（黑 `endingBBlackSeconds` → 标题卡）。保留地下室、农场、封板、碰撞和 Finale 的终局状态。

**Sandbox 正常访问**。Open All Scenes 载入农场后，在地下室旧门外约两米处可拾取地下室钥匙和手电。若场景已有匹配物品则复用。手动插钥匙、推门并持亮灯越过门槛。冷白出口触发 A，深入房间让暖门点亮后折返触发 B。无需先完成 Day 1–3，也无需 Preview。选门开始后立即停用追捕和死亡结算。

正常 Sandbox 会要求物理钥匙及亮灯，即便资产中编辑器的 Skip Gate Requirements 打开。显式启用 Dev Start At Gate 仍可走原调试入口。使用调试开门、无灯门槛、强制点亮暖门或调试出生后再穿门，仍可看完整演出，但不发正式结局事件或写入永久记录。Preview A/B 则直接启动演出，跳过实际门触发，同样不写入永久记录。

**首次配置及测试**

1. 在 Edit Mode 执行 `FarmSide/Tools/Build/Finale/Setup Ending B Presentation`。该命令在独立预览场景创建 `Assets/Shicheng/Prefabs/EndingBSet.prefab`，并绑定到现有 FinaleConfig 的 Ending B Set。已绑定时重复执行会直接返回。展示板复用 Menu Builder 的 Credits 布局及同一份 CreditsConfig。无需执行 Build Finale Scene。
2. 可在 FinaleConfig 的 Seal Door Close、Seal Hammer、Seal Tape、Seal Final Hit 上绑定四个真实 AudioClip。留空时相应段落静音。封板和展示板共用上述 Prefab，无需手工拖入场景。
3. 执行 Setup Story Points 补齐缺少的玩家回归点。在地下室摆放玩家与栗子两个点，使门位于玩家身后。选择这两个点执行 Confirm Selected Story Points，再手工保存。磁盘中的栗子点已确认，玩家回归点已摆放，若其 Configured 仍未保存则先确认并保存。A 可以先独立测试。详见 [StoryPoints.md](../StoryPoints.md)。
4. Open All Scenes → Play → `FarmSide/Tools/Debug/Finale/Preview Ending A`。检查白色遮挡、Hierarchy 仅余 Main + Menu、一个启用的 XR Origin / AudioListener / EventSystem、三句空间字幕和滚动名单。名单后检查回到 Revealed Home（V0.2 B03：Ending A 不再进入庭院自由走，改为 Menu 模式 + MenuMoveBounds）。退出 Play，再进入并选 Preview Ending B。检查即时回头也已封门、门扇阻挡、字幕和声音方位、封门后切黑、全屏 Credits、地窖一幕与回家早餐。重复触发时仍只完成一次。再进入新的 Sandbox 验证日程、Reaction 和 Finale 死亡重试。
5. Editor / Development 的默认快捷键是 Ctrl+2 和 Ctrl+7。预览使用正式演出，跳过终局回合记录与正式选择、完成信号。有 Main 的场景由 StoryGameplay 或 SandboxGameplay 的实际门触发正式演出。Quest 上另验双眼覆盖、物理转头、玩家脚底和空间声方向。

**Quest 打包前**。仓库默认构建列表目前仅含 Main、NPC、Indoor、Outdoor。由 Build Profile 所有者核对实际 Quest 配置，在 Main 保持首场景的前提下启用 Shicheng_Menu 和 Shicheng_Finale。Editor 的按路径加载不会验证 APK 已打包这两个场景。

**M6 自由游玩与存档**。正式完成事件由 Main 在 Credits 交接及尝试写入之后发出，Preview 走同一控制交接。A 完成后回到 Revealed 菜单 Home（B03），B 保留地下室和封门、回家后进入 Farm Life（`story:ending_b_complete` 在黑场回家时发出）。详见 [EndingProgress.md](EndingProgress.md)。

## M7 身份、机器人与线索（设计已定稿；M7.2 身份系统已接入（P1-a）；M7.3 数量与名字已实现（P1-a 补丁，2026-11-21），外观差异和 M7.4 线索待实现（P3））

与 [KuriStateSystem.md](../Design/KuriStateSystem.md) 第 6 节（换身份时的重置）、[TODO_Shicheng.md](../TODO_Shicheng.md) 配套。本节**取代**旧设计中的 baseCount 4 / maxExtra 6 和"前 4 个机器人签名 UV 留言"的方案。

### M7.1 前任与童谣

| # | 童谣 | 名字 | 死因 | 机器人层 |
|---|---|---|---|---|
| 1 | 小兔子（爱吃胡萝卜） | 每次运行随机 | 危险茶 | A |
| 2 | 小刺猬（怕生） | 每次运行随机 | 危险茶 | A |
| 3 | 小狐狸（想看山那边） | 每次运行随机 | 追逐时被刀杀 | B |
| 4 | 小白猫 | **Sora**（固定） | 走到终局门口又回来，陪她直到老死 | 没有机器人；名字不划掉；葬在花坡 |
| 5 | 小羊 = 玩家 | 随机 | — | — |

- 名字池：≥ 40 个，来自多个国家，名字简短。排除 Sora。每次运行打乱一次，用完就重复。
- 童谣的出处：书房里的一本书（待埋设）。

### M7.2 身份系统 `SunshineRegistry`

- 静态服务，代码放在 `Assets/Shicheng/Story/Identity/`。用 `RuntimeInitializeOnLoadMethod` 初始化，不挂在任何场景上。Start / Restart 时调用 `Reset()`。
- 接口：
  - `CurrentName`、`CurrentIndex`
  - `History`：每条记录包含 name、index、cause
  - `RecordDeath(cause)`，cause 为 Tea、Chase1 或 Finale
  - 事件 `OnIdentityChanged`、`OnDeathRecorded`
- `CopyRegistry`、`WristTag`、`NameTag`、`NameWall`、`IdentityBindings` / `GraveyardSync` 都从这里读数据。

**已实现（P1-a，2026-11-21）**

- 代码：`Story/Identity/SunshineIdentity.cs`（纯逻辑）、`SunshineRegistry.cs`（静态门面，`BeforeSceneLoad` 开一局）、`GraveyardSync.cs`；
  `Story/Identity/FarmSide.Story.Identity.asmref` 把这个文件夹并入 `FarmSide.Story.Core` 程序集（测试可以直接用）。
- 名字池：`Story/Resources/SunshineNames.csv`（45 个、多国、2–5 个字母为主，每行一个，`#` 注释），找不到时用代码里同样的内置列表。
  每局用本局种子打乱一次：#1、#2、#3 取前三个，#4 固定 Sora，玩家 #5 取第四个，之后每次死亡取下一个，用完从头重复。
- 菜单 Start / Restart（`MenuController.RequestFarmEntry`）调用 `SunshineRegistry.Reset()`：新种子、重新打乱、回到 #5。Farm Life 不重置。
- 接口：`CurrentName`、`CurrentIndex`、`Seed`、`Predecessors`（#1–#3）、`History`（本局死者：name / index / cause）、`RecordDeath(Tea|Chase1|Finale)`、
  `PreFinaleTeaDeaths`、`PreFinaleChase1Deaths`、`FinaleDeaths`；事件 `OnIdentityChanged`、`OnDeathRecorded`，以及 `OnRunStarted`（新的一局 / 读档恢复）。
- 手表：`PlayerIdentity.Provider` = `SunshineRegistry.CurrentName`（`Story/Runtime/IdentityBindings.cs`）。
- 终局：`CopyRegistry.CurrentName` 就是注册表的当前名字（WristTag / NameTag 都经过它）；机器人数量与名字按 M7.3 分层（P1-a 补丁，见 M7.3「已实现」），
  "初始保持 4 个、名字循环"的旧做法已删除；终局内每次死亡（被抓、放弃、调试）调用 `RecordDeath(Finale)`。`FinaleConfig.characterNames` 不再使用。
- 墓园（Zijian 的 `IGraveyard`）：新的一局、读档恢复、或 `Graveyard.Registered` 时全量同步：`Reset(本局种子)` → `SetFixedNames("Sora", #1–#3)` →
  按顺序对本局所有死者 `AddGrave`；之后每次死亡 `AddGrave(刚死去的名字)`（返回 false = 写进纪念碑，不用处理）。`Graveyard.Current` 为空时什么也不做，等注册后补发。
- 状态：现行 `OnIdentityChanged` 调 NpcStateModel.ResetForIdentity（旧惩罚）；D3-01/02 迁移为长期心理保留与 Control/Anxiety 独立封顶，Finale 只保留一次 CopyRegistry 记死。
- 存档：StorySave 版本 2 保存种子、名字游标、#1–#3、当前名字和编号、死亡记录。
- 调试：Story Signal Panel「状态」区的「模拟死亡 Tea / Chase1 / Finale」按钮，并显示当前身份、历任、墓园连接状态。

| 死因 | 回到哪里 | 换名字 | 墓碑 | 机器人 | 名字墙清算 |
|---|---|---|---|---|---|
| Tea | 接下来的 08:30 卧室床边 | ✓ | ✓ | A 层 +1（最多 1 次） | ✗ |
| Chase1 | 警报检查点 | ✓ | ✓ | B 层 +1 | ✗ |
| Finale | 终局入口内侧 | ✓ | ✓ | C 层 +1 | ✓ |

### M7.3 机器人数量与速度

| 层 | 来源 | 速度（相对玩家） | 数量规则 |
|---|---|---|---|
| A | #1、#2，加本轮的茶死亡 | ×1.15 | 2 + min(茶死亡次数, 1)，**最多 3** |
| B | #3，加本轮追逐战 1 的死亡 | ×1.0 | 1 + 追逐战 1 死亡次数，且**进门时 A+B ≤ 6** |
| C | 终局内死亡 | ×0.75 | 加入后**总数 ≤ 12** |

- 完全没死过就进终局：3 个机器人（2 个 A + 1 个 B）。
- **名字墙**：记录**全部**名字，包括 #1–#3、Sora 和本轮所有死者。名字多时自动分列、缩小字号。
- **机器人身上的名字**：在同一层内，用最新的名字替换最旧的。
- 第 2 次及以后的茶死亡：只记上名字墙、立墓碑，不再增加机器人。
- **外观 = 死因 = 速度**：
  - A 层：领口有茶渍，瓷面老旧。
  - B 层：躯干上有刀痕。
  - C 层：崭新干净。
- 所有数字都放在 `FinaleConfig`：aCap=3、entryCap=6、totalCap=12、三层的速度倍率。

**已实现（P1-a 补丁，2026-11-21；外观差异仍是 P3）**

- 纯逻辑 `Story/Identity/FinaleRoster.cs`（Core 程序集，EditMode 测试覆盖）：`Build(run, limits)` 返回每台机器人的层和名字，`WallNames(run)` 返回名字墙。数据全部来自 SunshineRegistry。
  - A = #1、#2 + 本局茶死亡，数量 2 + min(茶死亡, teaExtraCap 1)，≤ layerACap 3。
  - B = #3 + 本局追逐战 1 死亡，数量 1 + 追逐战 1 死亡，进门时 A + B ≤ entryCap 6（A 优先占位）。
  - C = 终局内死亡，每次 +1，A + B + C ≤ totalCap 12。
  - 每层内名字按时间排列；来源比机器人多时**最新的替换最旧的**（例如茶死亡 3 次：A 层 = 三个茶死者，#1、#2 被替换）。
- `FinaleConfig`：删除 `baseCount` / `maxExtra` / `speedMin` / `speedMax` / `returnedNameIndex`；新增 `layerACap`、`teaExtraCap`、`entryCap`、`totalCap`（12）、`maxActive`（12）、
  `robotReferenceSpeed`（1.0 m/s）、`layerASpeed` 1.15 / `layerBSpeed` 1.0 / `layerCSpeed` 0.75、`speedJitter` 0.05。
  - **速度基准**：设计写"相对玩家"，但玩家的连续移动是 2.5 m/s，直接相乘会让 A 层跑 2.9 m/s（旧版机器人 0.6 ~ 1.2 m/s）。所以基准放在 `robotReferenceSpeed`，默认 1.0 保持原来的难度；想严格按设计，把它改成 2.5。
- `CopyRegistry.Roster` / `WallNames` 随注册表版本重建；终局内的死亡编号 = 本局第几次终局死亡，C 层机器人按编号找死亡地点。
- `ChaserDirector`：A / B 混合放进凹槽和随机点，C 站死亡点；每台的速度 = 基准 × 层倍率；`Chaser.Layer` 记录层（P3 换外观用）。身后补刷复制名单里的一台（同名同速）。
- **名字墙**：#1、#2、#3（划掉）、Sora（不划）、本局所有死者按时间（划掉，茶 / 追逐 / 终局都在）；第 k 次终局死亡带第 k 句遗言（K1–K6）；名字多时自动分列、缩小字号（原有排版逻辑）。
- UV 留言的署名：沿用 #1–#3 + 终局前死者循环（`CopyRegistry.SignerName`，`FinaleConfig.UVSignerCount` = 4），M7.4 的新线索布局是 P3。
- 调试：终局 F1 面板显示每台机器人的层和名字；Story Signal Panel「状态」区的模拟死亡按钮可以组合出各种分层（见 Progress_P1.md 补丁验证步骤）。

### M7.4 终局内部的留言与清算（历史方案）

D3 农场的前任线索开局即有。原终局中本轮死者的刻名、划线和遗言属于终局专有清算；此历史提案不设农场谜题或关键物的死亡次数门槛。

| 线索 | 作者 | 位置 | 性质 |
|---|---|---|---|
| — | #1–#3 | — | 他们没走到地下室，所以**没有**留下线索 |
| S | Sora | 名字墙旁，用 UV 看 | 故事：*"I'm not running anymore."* 加一句童谣片段 |
| L1–L4 | 本轮终局前的死者（茶或刀） | **写在他们机器人的背上或手臂上**，用 UV 看 | 故事，**与攻略无关** |
| K1–K6 | 本轮终局内的死者 | 名字墙上，伴随清算动画手写出来 | **攻略关键**，固定顺序 |

**L 示例**（按死因选取）
- 茶："The tea was sweet. She was smiling." / "I just got so sleepy."
- 刀："She called me Sunshine. That isn't my name." / "The gate opens to the same garden."
- 通用："There are always two bowls on the table."

**K 的顺序**
1. They can't move while the light is on them.
2. Don't walk too close. They wake up.
3. Press A. The purple light shows what we wrote.
4. The stained ones are fast. The clean ones are slow.
5. Hold B to see further. Flash if they get too close.
6. Why is the door behind us always warm?

**设计意图**
- 要读机器人身上的 UV 字，就得在 UV 模式下照着它。需要确认 UV 光能否冻住机器人：如果不能，读线索本身就带风险。
- 终局前死得多：故事看懂了，但仍然不会过关。
- 终局内第一次死亡之前，玩家得不到任何攻略信息。
