# FarmSide 主菜单 M1–M4.7

## Editor 入口

| 命令 | 打开的场景，按现有顺序 |
| --- | --- |
| FarmSide → Open Menu Scenes | `Assets/Scenes/Main.unity`，`Assets/Shicheng/Scenes/Shicheng_Menu.unity` |
| FarmSide → Open All Scenes | `Assets/Scenes/Main.unity`，`Assets/Shicheng/Scenes/Shicheng_NPC.unity`，`Assets/Yunfan/Scenes/Yunfan_Indoor.unity`，`Assets/Zijian/Scenes/Zijian_Outdoor.unity`，`Assets/Shicheng/Scenes/Shicheng_Finale.unity` |

两个命令都先调用 Unity 的保存确认。选择 Cancel 会在打开或关闭任何场景前退出。两者以 Single 打开 Main，再 Additive 打开其余场景，重复执行时不会叠加。Open Menu Scenes 按 `MenuController` 选中菜单根，兼容迁移前后的名称。编辑态保留 Main 为活动场景，以便 Main 的 `ExecuteAlways` 天空预览正确。手动点击 Play 时，Editor 依据本轮场景组合刷新 `SessionState` 中的启动意图。Main + Menu 进入 Menu，Open All Scenes 进入 SandboxGameplay，手动只开 Main 也使用 SandboxGameplay。SessionState 经脚本 Domain Reload 保留，不写入 PlayerPrefs 或剧情存档。StoryTest 和 Finale 保留各自的独立调试宿主。单独运行 Menu 时会提示使用 Open Menu Scenes。

顶层顺序由 `MenuItem` priority 控制。Open Menu Scenes 为 999，Open All Scenes 保持共享脚本的默认 1000，排序在现有同优先级工具之前。目标结构为 Open Menu Scenes → Open All Scenes → Tools。下表的共享及 Zijian 工具仍需其所有者移动注册路径，才能完成顶层收口。

### 工具位置

- `FarmSide/Tools/Build/Menu Scene` 在空菜单场景生成 `Menu_root`。已有 `Menu_Generated` 时通过 `MenuController` 找到原对象并改名，保留黑板、栗子、庭院、根 Transform 和现有引用。迁移可 Undo，保存由操作者决定。`FarmSide/Tools/Build/Finale Scene` 沿用原工具。
- `FarmSide/Tools/Build/Finale/` 下保留 Flashlight、Chaser、Entry Gate and Key、Prop Prefabs 和 Placeholder Sounds。`FarmSide/Tools/Build/NPC/` 新增 Setup Story Points，并保留 NPC Prefab、Locomotion Animator、Place NPC In Active Scene 和 Add Speech And Subtitles。
- `FarmSide/Tools/Debug/` 下保留 NPC Sandbox 和 Story Test Scene。 `FarmSide/Tools/Validation/` 下保留 Finale Layout、Story Integration Check 和 Validate All Scripts。 `FarmSide/Tools/Story/` 下保留 Inline Lines 和 TTS 导出。天空、标题、Credits 与过场预览在相应组件的 Inspector 菜单。
- `Assets/_Shared/Scripts/Editor/OpenAllScenes.cs` 的现有命令继续提供 Gameplay 调试入口。共享脚本有自己的 Editor 场景名单，运行时使用 `SceneBootstrap.Scenes`，其农场名单包含 Indoor → Outdoor → NPC。Editor 额外打开 Finale。复用单一名单需要共享脚本所有者修改原命令，保留现有打开顺序。

以下菜单仍由授权目录外的脚本注册。完成顶层整理需所有者修改相应的 `MenuItem` 路径。

| 文件 | 当前命令 | 建议路径 |
| --- | --- | --- |
| `Assets/_Shared/Scripts/Editor/SkySetup.cs` | FarmSide/Setup Sky | FarmSide/Tools/Sky/Setup Sky |
| `Assets/Zijian/Editor/OutdoorTestRigSetup.cs` | FarmSide/Outdoor/Add Test XR Origin If Missing | FarmSide/Tools/Debug/Outdoor/Add Test XR Origin If Missing |
| `Assets/Zijian/Editor/OutdoorStructureBuilder.cs` | FarmSide/Outdoor/Create Initial Structure | FarmSide/Tools/Build/Outdoor/Create Initial Structure |
| 同上 | FarmSide/Outdoor/Validate Structure | FarmSide/Tools/Validation/Outdoor/Validate Structure |
| `Assets/Zijian/Editor/OutdoorNavMeshSetup.cs` | FarmSide/Zijian/Bake Outdoor NavMesh | FarmSide/Tools/Build/Outdoor/Bake Outdoor NavMesh |

## M4.7 统一剧情点位

**后续负责 Day 1–3 剧情设计的 Codex 必须先阅读本节。请使用 Shicheng_NPC 的集中点位，避免在 Indoor／Outdoor 中新增重复导航点。**

退出 Play，执行 **FarmSide → Tools → Build → NPC → Setup Story Points**。工具按资产路径加性打开 `Shicheng_NPC`，保留其它场景和未保存改动。它只补缺项，保留已有对象的 Transform 与父级，支持 Undo。场景有改动时会标记 Dirty，由操作者手动保存。

```text
Shicheng_NPC
└── StoryPoints
    ├── PlayerSpawns
    │   ├── Day1_PlayerSpawn
    │   └── FarmLife_PlayerSpawn
    ├── NPCNavigation
    │   └── bed_side (NPCPoint)
    └── StoryAnchors
```

| 点位 | 用途与摆放 |
| --- | --- |
| `Day1_PlayerSpawn` | StoryGameplay 的普通脚底点。将它移到农舍床边玩家落脚处，蓝轴朝向玩家应面向的水平方向。 |
| `FarmLife_PlayerSpawn` | 预留给未来 Farm Life。当前可以留在原点，正式模式仍使用原 Sandbox 出生姿态。 |
| `bed_side` | `intro_wake` 使用的栗子导航目标，组件 `NPCPoint.id` 为 `bed_side`。将它放到床边可走的 NavMesh，和玩家脚底点分开。 |
| `StoryAnchors` | 暂为空组，后续可放观察、面向、表演和道具提示的锚点。 |

新点位首次创建在世界原点，局部旋转为零，局部缩放为 1。父组已经被移动时，工具通过局部偏移补偿，保证新点位仍从世界原点开始。重复执行只校验和补缺，已有位置保持。已有等价点位按唯一名称或 NPCPoint ID 复用。

`MenuConfig.day1SpawnPath` 留空时，`MenuFarmSpawn.FindDay1Marker` 仅在 `Shicheng_NPC` 解析 `StoryPoints/PlayerSpawns/Day1_PlayerSpawn`。若已有点位采用其他层级，可通过该场景内唯一的 `Day1_PlayerSpawn` 名称找到。自定义路径也限定于 `Shicheng_NPC`。如曾配置 Indoor 路径，清空后使用默认值或改填 NPC 场景内的路径。定位使用当前唯一 XR Origin，引用靠运行时查找。`NPCPoint.OnEnable` 按 ID 注册到 `NPCPoint.All`，`intro_wake` 和 `NPCMotor` 通过已有注册表解析 `bed_side`。

摆放和验证时用 **Open All Scenes** 查看农舍和农场 NavMesh，把 Day 1 两点离开原点，间隔至少 0.1 m，`bed_side` 距烘焙表面至多 0.25 m。再次运行 Setup Story Points，查看 Console 的路径、原点、重叠和 NavMesh 警告。正式 Start 也会验证点位。新增剧情点位时在 `StoryPoints` 合适的父组下添加节点，给 NPC 导航点绑定唯一 `NPCPoint.id`，手动摆放，再在 `.story`／日程表引用该 ID，并运行 **FarmSide → Tools → Validation → Story → Integration Check**。

## Main、Menu 与 Gameplay 生命周期

Main 提供唯一的 XR Origin、相机、AudioListener、`EventSystem + XRUIInputModule` 与 XRI 动作，也包含全局 Volume、背景音乐、`SceneBootstrap`、`GameClock`、`TimeRules` 和 `SkyController`。`GameClock.Awake` 注册时钟实例，`SkyController` 初始化环境并订阅整点，`TimeRules.OnEnable` 订阅 `GameEvents`，`StarField` 初始化星空，BGM 使用场景的 Play On Awake。`SceneBootstrap.Start` 对三个子场景逐个执行缺项加载，完成后发送 `AllScenesLoaded`。其加载判断只有场景是否已加载，无启动模式，且每个 Main 实例只有一次 Unity `Start`。旧 Menu 流程会在识别出已加载 Menu 时暂时禁用 Bootstrap，但识别或激活失败时仍可能回到共享自动启动入口。

| 模式 | 进入方式与场景 | 运行规则 |
| --- | --- | --- |
| `Menu` | Open Menu Scenes 或 APK 启动。Main + Shicheng_Menu，Menu 为活动场景。 | `MenuSceneFlow` 在 `Start` 前抑制共享 Bootstrap，暂停农场时钟、天空、时间信号规则和移动 provider。唯一 XR Origin 移到菜单原点，保留追踪、交互、Settings、Credits 和栗子呈现。菜单天空取设备当地时间。农场三个导演无场景可运行。 |
| `StoryGameplay` | Start / Restart。Main + Indoor、Outdoor、NPC、Finale，Main 为活动场景。 | 黑屏中加性加载，使用已绑定的床边玩家锚点。以既有 Day 1 06:00、Fixed 规则开始，显式调用 `NpcDirector.BeginDay1()` 排入 `intro_wake`，随后交给 Story 调度。Reaction、Routine 一直沿用既有仲裁。 |
| `SandboxGameplay` | Open All Scenes 或 Editor 的 Main Spawn 预览。使用同一农场场景组。 | 保留 Main 的原始 XR 出生姿态及现有 Finale 显式入口调试。GameClock 从 Main 配置的 10:00 起，以配置的 1 游戏分钟/秒自由推进。Story 自动调度、自动读档、启动调试任务及自动存档关闭。Reaction 和 Routine 仍可调度，Story 可通过导演的 Start Task 手动触发。 |

`MenuSceneFlow.Mode` 是当前 Main 实例的运行状态。Main 在进入和退出农场时都存续。现有 `MenuSceneFlow` 统一加性加载与卸载，复用 `SceneBootstrap.Scenes` 的 Indoor → Outdoor → NPC 顺序，再处理 Finale。加载开始前检查所有缺项，已加载场景直接复用。转场锁从开始加载到淡亮、卸载 Menu 或回滚结束均有效。显式返回菜单后，同一 Main 可再次加载农场。共享 `SceneBootstrap.Start` 在这三种受管模式中始终关闭。仓库内没有其他脚本订阅它的 `AllScenesLoaded`。菜单调用方仍可用 `MenuController.FarmEntryCompleted` 接收农场就绪通知，该事件在淡亮结束并开始卸载 Menu 时触发。

### APK 场景列表

从 Main 启动的 Player 默认进入 Menu。当前仓库场景列表只有 Main、Indoor、Outdoor、NPC，缺少 Menu 和 Finale。由 Build Profile 所有者在 **File → Build Profiles** 选用实际打包的 Android / Quest Profile，编辑其生效的 **Scene List**。开启 Override Global Scene List 的 Profile 应编辑自己的列表。保留 Main 第一并启用，保留已启用的三个农场场景，再添加并勾选 `Assets/Shicheng/Scenes/Shicheng_Menu.unity` 和 `Assets/Shicheng/Scenes/Shicheng_Finale.unity`。缺少 Menu 时，Player 会在 Console 报告缺失，且不会启动农场。缺少 Finale 时，Start / Restart 会报告场景组不完整。

## Editor 验证

1. 退出 Play，运行 **Build Menu Scene** 迁移既有场景，确认 `Menu_root` 唯一、手动布局与引用仍在。检查旧天体和天空配置对象已移除，保存 `Shicheng_Menu`，再次运行检查幂等性。用 **Setup Story Points** 生成并手动摆放 Day 1 两个点位，确认再次执行不移动它们，再保存 `Shicheng_NPC`。
2. 用 Open Menu Scenes 打开场景组，修改一个场景后分别验证 Cancel、Save。连续执行命令，Hierarchy 应有两个场景。按 Play，确认只有 Main 一套 XR Origin、AudioListener、EventSystem、XR Device Simulator、SkyController、Sun、Moon、MoonVisual 和 Stars，且无农场子场景。测试 Menu 模式下 GameClock 不推进，日间只有 Main 太阳、夜间显示 Main 月亮和星空。
3. Main 的模拟器默认按住 **Space** 操作右手，按住 **Left Shift** 操作左手。移动鼠标调整手柄，对准 Home 的 `Settings` 后用 **G** 模拟握键。需要转头时使用鼠标右键操控 HMD，**R** 切换移动和旋转。实体按钮仍可用近距离 Poke。进入 Settings 后用手柄扳机（手柄模拟时鼠标左键）操作滑块、Toggle 和 Back。
4. 设置页检查每个滑块的两端、中点和连续拖动，同时测试射线短暂离开滑条再进入。开关须显示 On / Off，Text Preview 随 Plain Font 和 Text Size 改变。检查 Height 是否改变头手偏移且没有累积漂移。返回 Home 后重新打开，确认值未变化。记录若干项，再用下方农场交接预览进入卧室，确认正式板读取同一会话的数据。
5. 在 `MenuController` 的组件菜单测试 **Preview Title**、**Preview Ending A Return**、**Preview Credits** 和 **Preview VR Eye Transition**。查看四个按钮对 Initial / Revealed 的不同反应、开场对白、平移距离与字幕缩放、Standing Idle / Weight Shift、滚动 Pause / Back / Skip。测试 `MenuLocalSky` 的 **Preview Sky** 四个时间与 Real Time。
6. 在 Home 调用 `MenuController` 的 **Preview Farm Handoff (Main Spawn)**。确认全黑后加载四个农场场景，渐亮结束后恢复移动并卸载 Menu。检查 XR Origin、AudioListener、Settings 同会话状态和天空交接。另开 Play 验证 Start。未摆放点位时应恢复可操作的 Home，Console 显示缺项。摆放完成后检查脚底位置、朝向、`intro_wake` 恰好启动一次及冻结时钟。
7. 退出 Play 并执行 Open All Scenes，检查 Main 仍为活动场景，Menu 不在 Hierarchy，保留 Main 出生位置。确认时钟前进，导演的 Story runner 启动为空且 `autoRunStory` 关闭。用接近或互动触发 Reaction，补齐日程点后观察 Routine 巡游。继续回归原 Finale 测试与独立 StoryTest。
8. 按 Menu → Sandbox → Menu 顺序分别退出并进入 Play，确认模式和场景组一致。有调用宿主时，可先在同一 Play 中用 Main Spawn 预览、`ReturnToMenu` 及再次预览验证场景组能重新加载。Day 1 点位接好后，用 `ReturnToMenu` 回到 Revealed Menu，再测试 Restart，核对唯一 Director、时钟重置和旧剧情状态清理。

## Quest 验收

1. 启动含 Main 与 Menu 的授权测试 APK，观察玩家面对黑板、菜单真实时间天空和入场对白。在约 1–1.5 m 分别用站姿和坐姿检查字号、对齐和按钮区。
2. 双手分别用握键打开 Settings。用扳机点轨道、按住手柄连续拖动，并将射线移出滑条再移回。用扳机点击两个 Toggle 和 Back。检查高对比度的黑面板、白文字和黄色状态、文本预览、身高，以及 Back 后 Home 交互恢复。
3. 检查 SFX 反馈和所有音量滑块的实时读数。Music、Ambience 的听感用实际路由到 HouseMixer 的音源验证。再次打开页面核对同会话值；退出并重启 APK 后核对现有默认值。
4. Day 1 接线完成后，用 Start 和 Revealed 模式的 Restart 分别验证双眼渐黑、目标场景齐备、出生脚底和朝向、无菜单天空串场、顺利渐亮。进入农舍核对设置是否带入，并回归 NPC、Credits 与 Finale。真机测试需记录实际结果。

## 场景层级

```text
Shicheng_Menu
└── Menu_root                       MenuController、MenuRig、VR Fade
    ├── Environment                 MenuLocalSky
    │   └── Courtyard               连续草地、视觉围栏、边缘装饰和远景树
    ├── Kuri                       MenuKuriPresenter、NpcLinePlayer、NPCGaze、表情与眨眼控制器
    │   ├── Farm Outfit (VRM)      NPC_Farm.vrm 导入实例及 Animator
    │   └── SubtitleCanvas / B     NpcSubtitleAnchor、SubtitlePlayer
    └── Chalkboard                 木框、深绿板面与支脚
        └── Pages
            ├── Home               Title、Subtitle、Project
            │   └── Start / Settings / Credits / Quit Button
            ├── Settings           Audio / Accessibility、Back（World Space Canvas）
            └── Credits            裁切视口、Pause / Resume、Back 或 Skip
```

按钮根节点持有 `BoxCollider`、`XRSimpleInteractable`、`XRPokeFilter` 和 `MenuButton`。子节点 `Face` 含材质与 3D TextMesh Pro 标签。页面切换同步禁用旧的页面、碰撞体和交互体。黑板中心默认高 1.35 m，板面距原点约 1.1 m，板宽 0.92 m，按钮高 0.10 m。栗子距板中心的横向偏移为 0.80 m，站位和朝向可在 MenuConfig 调整。

## XR 和角色

- `MenuRig` 使用 Main 的 XR Origin、相机、AudioListener、EventSystem、XRUIInputModule 和输入。Main 中已有的 XR Device Simulator 保留。Menu Builder 无 XR Rig、模拟器、输入动作或 EventSystem 副本。当前项目的 XRI 运行设置负责自动查找和注册交互管理器。
- XRI 3.5.1 的 `XRPokeInteractor` 与正面进深过滤器提供直接按压。手柄射线通过 `NearFarInteractor` 和默认交互层选择同一碰撞体。悬停、按下和恢复有独立视觉，统一防抖覆盖所有按钮和跨页操作。默认站位下射线可以远距点选，直接按压需要真实或模拟手柄进入可触及范围。
- 栗子复用农场服 VRM，保持单个 Humanoid Animator。生成器在 `Menu/Generated/` 创建两个 FBX 的菜单专用 Humanoid 导入副本、带 IK Pass 的 Controller 以及字幕字体配置。原始 FBX 的导入类型是 Generic。默认用 `X Bot@Stranding Idle.fbx` 循环，每隔随机 15–25 秒的空闲时间请求播放一次 `X Bot@Weight Shift Idle.fbx`，然后 CrossFade 回基础待机。生成日志会报告实际导入时长。若导入失败，基础待机回退到已导入的 `X Bot@Idle.fbx` 或 M1 Controller，重心变化停用。可在 MenuConfig 指定已导入的 Humanoid Clip，基础片段须循环，重心片段须单次播放。
- 通过 `NPCGaze.LookAt(Transform)` 使用摄像机附近的平滑视线目标，`ExpressionController.Bind/SetExpression` 和 `BlinkController.Bind` 分别处理表情和眨眼。Root Motion 在菜单实例上关闭。
- Initial 各键依次为期待、好奇、害羞和失落。Revealed 各键依次为更强的期待、从容、欣慰和严肃。通过 VRM 表情强度、视线偏移和凝视时的待机减速呈现。多个有效按钮悬停时取最新目标，退出时回退到仍悬停的按钮。页面切换清空悬停候选，Back 不参与反应。可订阅 `MenuKuriPresenter.ReactionChanged`。

## 对白与字幕

- Initial 入场等待约 0.8 秒后问候一次。Settings、Credits 与 Back 不重新触发。普通 Revealed 入场可在 MenuConfig 开启简短欢迎。
- 持续悬停默认 2.2 秒才可触发按钮台词，同次悬停只触发一次，按钮台词共用 8 秒冷却。开场和结局祝贺优先，切页取消待播的 Hover 台词，已经开始的按钮台词可自然播完。
- 菜单和农场复用同一 `NpcLinePlayer`、`NpcSubtitleAnchor`、`SubtitlePlayer`、`Style_En` 和 `kuri` 说话者样式。菜单采用 `FollowAround`，以栗子根节点为原点，绕其身体平滑朝向 `Camera.main`，并使用现有组件的距离缩放。两个 Canvas 按句轮流使用，上句可原地落字。Canvas 无射线模块，保留原有欢迎、Hover 和祝贺台词。
- 首次生成可通过 `MenuConfig` 配置 `subtitleHeight`、`subtitleRadius`、`subtitleScale`、`subtitleReferenceDistance`、`subtitleMaxScale`。已有菜单的布局请在场景中调整。菜单沿用自身的字体配置和默认静态 SDF，可给台词赋 AudioClip 后使用 `SpeechPlayer` 与已有口型。头显测试时左右移动、靠近与远离栗子，确认两眼样式和菜单按钮的留白。
- `MenuController.SetTitleMode(Revealed)` 管理解锁状态的呈现。`MenuController.PlayEndingAWelcome()` 表示当前场景会话收到 Ending A 返回请求，切换标题并播放三句祝贺。

## 按钮行为

| 操作 | 菜单行为 |
| --- | --- |
| Start / Restart | 发出 `StartRequested`。农场宿主与出生点已接线时执行闭眼交接，缺少依赖时显示 `Farm entry is unavailable.` |
| Settings | 在同一黑板调整 HouseMixer 音量与农舍无障碍设置 |
| Credits | 在同一黑板按当前标题模式滚动同一份名单，可 Pause / Resume 或 Back |
| Back | 回到 Home，保留当次标题模式 |
| Quit | Player 调用 `Application.Quit()`。Editor 输出日志并继续保持 Play Mode |

## 当地时间天空

菜单在进入、默认每 60 秒及应用恢复时读取 `DateTime.Now`，按当地小时采样 Main `SkyController` 的公开曲线。Menu 时 Main 的农场 `GameClock` 暂停、`SkyController` 停止写入。`MenuLocalSky` 临时使用 Main 的 Sun、Moon、MoonVisual 和同一个 XR Camera 的 Skybox 覆盖。Main `StarField` 继续负责生成星点，Menu 适配器在其 LateUpdate 后应用当地时间的旋转与亮度。菜单保留自身平面环境光。

离开 Menu 时释放相机覆盖，恢复 Main 天体的 Transform、亮度、颜色、启用状态与渲染属性，接回 Main `SkyController`。StoryGameplay 由剧情 GameClock 驱动，SandboxGameplay 由自由运行的 GameClock 驱动。迁移清理通过 `MenuLocalSky` 的旧序列化引用识别 Builder 的 Sun、Moon、Moon Disc 和 Shared Sky Profile。旧文件尚未迁移时，Play 会停用这四项的旧显示和控制组件。

## Settings 故障审计与数据映射

旧 Settings Canvas 有四个可见 Slider。四个无障碍控件在 `SettingsBoard Accessibility Inputs (Inactive)`，没有可命中的可视控件；菜单还停用了 `SettingsBoard.Update` 扫描，并留空字体、对比度图形。Main 的 EventSystem 启用了 XR Input，左右 Near-Far 射线启用了 UI，并绑定 XRI 的 `UI Press`。实体 Home 按钮用 `Select`（握键），Canvas 用 `UI Press`（扳机）。板面和木框的生成器移除了网格碰撞体，旧 Canvas 的 2D / 3D 遮挡关闭、标签不参与射线，Home 页在切页时停用。静态配置没有指向第二个 EventSystem 或透明遮挡层。

Additive 启动原先使用 Main 的反向姿态且没有模式协调。Starter Assets 的右手 Teleport 模式会暂时关闭 UI 所用的 Near-Far 射线。旧 Slider 使用 UGUI 屏幕点，当射线失去命中时 XRI 会把射线末端投到屏幕上，可能导致拖动跳到边界。M4.5 对齐菜单姿态，临时禁用切换到 Teleport 射线，扩大命中区，且只在持续命中该 Slider 时更新值。原报告的 Quest 拖动故障仍需真机复测。

Settings 复用 Main 的相机与 XRI EventSystem。World Space Canvas 使用 `TrackedDeviceGraphicRaycaster`，屏蔽背面命中，关闭物理遮挡；板上的文字和装饰不接受点击。运行时创建两列控件，设置页 Back 使用同一 Canvas 和 UI Press，Home / Credits 实体按钮保留原 Select / Poke。Settings 和 XR 引用无需手工拖拽。

| 正式 Gameplay 参数 | 旧 Menu 可见 | 旧 Menu 有效性 | M4.5 映射 |
| --- | --- | --- | --- |
| Music | 有 | 有 SettingsBoard 监听器，音源须路由到 Music | `SettingsBoard.music` → `MusicVolume`，0–100%。当前 Main 的 BGM_Player 在接入 Menu 时路由到同一 Music 组 |
| Sound Effects | 有 | 有 SettingsBoard 监听器和 SFX 点击反馈 | `SettingsBoard.sfx` → `SfxVolume`，0–100% |
| Ambience | 有 | 有 SettingsBoard 监听器，影响路由到 Ambience 的音源 | `SettingsBoard.ambience` → `AmbienceVolume`，0–100% |
| Plain Font | 隐藏 | 无法操作，缺字体绑定 | `SettingsBoard.plainFont`，复用 PatrickHand 与 TMP 默认字体 |
| Text Size | 隐藏 | 无法操作，缺可见预览 | `SettingsBoard.textSize` → `HintPanel.TextScale`，80–150%，预览即时更新 |
| Player Height | 隐藏 | 无法操作，缺高度范围 | `SettingsBoard.height` → 同一 XR Camera Floor Offset，−0.50 至 +0.50 m |
| High Contrast | 隐藏 | 无法操作，未配置对比度图形 | `SettingsBoard.highContrast` → 黑背景、黄状态、白字及 `HintPanel.HighContrast` |
| Master Volume（旧 Menu 额外项） | 有 | 直接控制 `HouseMixer.MasterVolume` | 保留同一 Mixer 通道，0–100%。卧室 SettingsBoard 没有这项 |

卧室 SettingsBoard 嵌在 Bedroom prefab，依赖它自己的 Canvas、Slider 和 TMP 资源。Menu 的轻量 UI 使用同一个 `Yunfan.SettingsBoard` 类。在首次打开设置页时初始化并读取同一份静态会话值；退出设置页时停止该实例的扫描，进入农场后由现有卧室实例应用。原项目设置没有 PlayerPrefs 或磁盘存档，重启沿用原初始化默认值。Master 只影响路由到 HouseMixer 的音源，运行时转向模式不在 Gameplay Settings 参数里。PatrickHand 为共享动态 SDF，本次仅引用原资产。

## Credits 数据与调用

`Assets/Shicheng/Menu/CreditsConfig.asset` 是共同的数据源。Inspector 中编辑 `Sections` 和各节的 `Entries`，填写姓名、贡献和可选说明，数组顺序就是显示顺序。当前成员和分工来自仓库根目录的 `README.md`。在同一资产上配置滚动速度、起止停留和 Ending A / B 各自的 Skip 许可。

`CreditsPlayer` 通过世界空间 Canvas、`RectMask2D` 和单份 TMP 内容滚动，使用 unscaled delta time。Initial 手动模式显示 Cozy Farm Simulator 与课程项目，Revealed 手动和两个自动模式显示 FarmSide 与致敬文字。它们共用成员名单，也不改变 Menu 的标题状态。

- 菜单端调用 `MenuController.PlayCredits(CreditsMode, Action onComplete)`，返回值表示是否开始。自然结束或允许的 Skip 会调用一次 `onComplete`，并发出 `CreditsFinished(CreditsMode)`。页面销毁、中止或手动 Back 会取消当前播放。自动完成后保留尾页供查看，Back 或调用方接管下一步。
- M5 处理 Ending A 时，可先订阅 `MenuController.EndingAWelcomeFinished`，再调用 `PlayEndingAWelcome()`，完成后调用 `PlayCredits(CreditsMode.EndingA, onComplete)`。欢迎演出期间禁用 Home 交互，自动 Credits 请求须等欢迎演出结束。
- Ending B 在其他场景可以直接复用 `CreditsPlayer` 和当前 `CreditsConfig`。复制生成场景中 `Credits Display` 的世界空间 Canvas 布局，或在目标展示板上绑定 `CreditsPlayer` 的 Config、Viewport、Text，再调用 `PlayCredits(CreditsMode.EndingB, onComplete)`。独立视口不依赖 MenuController 或 XR Rig。目标场景的按钮和后续行为由宿主接线。

## 当前限制与 M5 接口

- `MenuSceneFlow.ReturnToMenu(Action<MenuController> onReady)` 从当前 Gameplay 加载 Menu，卸载 Finale 与三个农场子场景，保留 Main XR Origin、会话设置和现有存档。由能在场景卸载后继续运行的宿主执行。调用方先覆盖 Main 相机，处理 Gameplay 进度，再在 `onReady` 接收新菜单。Finale 自己的 ScreenFader 随 Finale 卸载，跨场景淡入需由常驻宿主持有。
- Ending A 状态由 M5 的结局宿主通过回调传入。已解锁玩家可调用 `menu.SetTitleMode(MenuTitleMode.Revealed)`。本次为 Ending A 回归时，在可见的时机订阅 `EndingAWelcomeFinished`，调用 `PlayEndingAWelcome()`，回调中启动 `PlayCredits(CreditsMode.EndingA, onComplete)`。解锁状态的存储和 Finale 信号接线留给 M5。
- Ending B 可在目标场景绑定同一 CreditsConfig 后调用 `CreditsPlayer.PlayCredits(CreditsMode.EndingB, onComplete)`。需要 M5 定义目的地、出生点、跨场景 Fade 所有权、结算与手电／手腕资源清理及 Credits 完成后的动作。现有 Finale 信号为 `story:finale_escaped` 和 `story:finale_returned`，无需将现有 Finale 调试流程改为正式结局。
- **Day 1 点位待用户摆放。** 运行 Setup Story Points 后，将 `Day1_PlayerSpawn` 和 `bed_side` 放在已确认的农舍位置。Sandbox 实际日程移动仍依赖补齐 `schedule.csv` / `routes.csv` 中的其它点位。
- Start 和 Restart 共用新一轮 Day 1 入口。重新载入 NPC 场景会生成新一轮黑板、状态、任务历史及触发缓存。沿用存档保护策略，保留已有剧情文件和永久解锁数据，且对新一轮入口跳过自动读档。Finale 死亡检查点重试仍在 Finale 内处理。
- 完整 Start、Restart 和日程巡游依赖上述场景点位，APK 依赖 Build Profile 注册。代码中的重复加载入口已接通，三种模式转换、巡游和 Quest 表现须实测验收。

## M4 庭院与远景

Builder 在 `Environment/Courtyard` 生成平坦中心和一体起伏的远景草坡、低木栏、边缘少量花草和小石头，以及远处树形。中心保留原有地面碰撞尺寸和高度，黑板、栗子和 XR 出生点保持原配置。远景约 95 m，使用约 960 个地面三角形和共享低面数装饰网格，远景无碰撞。地面采用 URP Lit，受 Main 的太阳及月光影响。木栏是视觉边界，实际移动范围仍由 Quest 边界管理。

首次生成时可通过 `MenuConfig.groundSize`、`meadowRadius`、`meadowRise`、`fenceHeight` 和 `borderPlants` 调整。已有菜单的庭院和手工对象由场景维护，Builder 的迁移分支会保留它们。

## M4–M4.6 闭眼过场与农场交接

`VrEyeTransition.TryPlay(Func<IEnumerator> whileClosed, Action<bool> completed)` 复用 Finale 的 `ScreenFader` 与菜单的双眼 URP 遮罩。Fade 默认各 1.2 秒，闭眼默认超时 35 秒。Unity 已提交的异步场景加载仍会完成，因此失败时会隐藏农场根节点，恢复 Menu 天空和输入，并在加载结束后清理农场场景。

正常流程先锁菜单交互。遮罩完全变黑后隐藏菜单内容，切换活动场景到 Main，恢复农场时钟与天空，再由 `MenuSceneFlow` 按场景名单加载缺项。Story 自动调度保持关闭，直至校验场景、XR 相机、GameClock、导演和点位，按 `MenuConfig.day1SpawnPath` 经 `FinalePlayer.TeleportTo` 定位 XR Origin，并显式启动 `intro_wake`。渐亮完成后恢复移动，再卸载持有遮罩的 Menu。转场超时时停止发起后续加载，待本次已提交的加载结束后清理农场。独立测试宿主仍可用 `MenuController.BindFarmEntry` 提供自己的交接流程。

危险茶和 M5 可复用 `TryPlay`、`CoverCurrentCamera` 与完成回调，在全黑期间调用实际存档、身份或检查点接口。
