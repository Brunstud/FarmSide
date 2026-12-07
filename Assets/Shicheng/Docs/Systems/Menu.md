# FarmSide 主菜单 M1–M7

M7 起，菜单是「Sunshine Farm 路边农产品小摊」，立在开阔的山顶草甸上。原有的流程、接口与交互（M1–M6）不变，视觉部分见 [M7 视觉重做](#m7-视觉重做)。

## Editor 入口

| 命令 | 打开的场景，按现有顺序 |
| --- | --- |
| FarmSide → Open Menu Scenes | `Assets/Scenes/Main.unity`，`Assets/Shicheng/Scenes/Shicheng_Menu.unity` |
| FarmSide → Open All Scenes | `Assets/Scenes/Main.unity`，`Assets/Shicheng/Scenes/Shicheng_NPC.unity`，`Assets/Yunfan/Scenes/Yunfan_Indoor.unity`，`Assets/Zijian/Scenes/Zijian_Outdoor.unity`，`Assets/Shicheng/Scenes/Shicheng_Finale.unity` |

两个命令都先调用 Unity 的保存确认。选择 Cancel 会在打开或关闭任何场景前退出。两者以 Single 打开 Main，再 Additive 打开其余场景，重复执行时不会叠加。Open Menu Scenes 按 `MenuController` 选中菜单根，兼容迁移前后的名称。编辑态保留 Main 为活动场景，以便 Main 的 `ExecuteAlways` 天空预览正确。手动点击 Play 时，Editor 依据本轮场景组合刷新 `SessionState` 中的启动意图。Main + Menu 进入 Menu，Open All Scenes 进入 SandboxGameplay，手动只开 Main 也使用 SandboxGameplay。SessionState 经脚本 Domain Reload 保留，不写入 PlayerPrefs 或剧情存档。StoryTest 已退役，Finale 保留独立调试。单独运行 Menu 时会提示使用 Open Menu Scenes。

顶层顺序由 `MenuItem` priority 控制。Open Menu Scenes 为 999，Open All Scenes 保持共享脚本的默认 1000，排序在现有同优先级工具之前。目标结构为 Open Menu Scenes → Open All Scenes → Tools。下表的共享及 Zijian 工具仍需其所有者移动注册路径，才能完成顶层收口。

### 工具位置

- `FarmSide/Tools/Build/Menu Scene` 在空菜单场景生成基础的 `Menu_root`（M1–M4 结构）。已有 `Menu_Generated` 时通过 `MenuController` 找到原对象并改名，保留根 Transform 和现有引用。迁移可 Undo，保存由操作者决定。
- `FarmSide/Tools/Build/Menu Scene (M7 Revamp)` 对现有 `Menu_root` 做 M7 原地升级（没有菜单时先调用上一条）。可重复执行，一步 Undo，不自动保存，结束时在 Console 打印验证报告。详见 [M7 生成器](#生成器与幂等)。
- `FarmSide/Tools/Validation/Menu Scene (M7)` 只打印报告：引用完整性、按钮命令表、渲染预算、字幕净空、远景可见性、栗子夜间亮度。
- `FarmSide/Tools/Build/Finale Scene` 沿用原工具。`FarmSide/Tools/Build/Finale/` 下保留 Flashlight、Chaser、Entry Gate and Key、Prop Prefabs、Placeholder Sounds 和 Setup Ending B Presentation。`FarmSide/Tools/Build/NPC/` 下有 Setup Story Points，并保留 NPC Prefab、Locomotion Animator、Place NPC In Active Scene 和 Add Speech And Subtitles。
- `FarmSide/Tools/Debug/` 下保留 NPC Sandbox、Story Test Scene 和 Progress（见 [EndingProgress.md](EndingProgress.md)）。`FarmSide/Tools/Validation/` 下保留 Finale Layout、Story Integration Check 和 Validate All Scripts。`FarmSide/Tools/Story/` 下保留 Inline Lines 和 TTS 导出。天空、标题、Credits、过场、Revealed 道具、雾和身高的预览在相应组件的 Inspector 菜单。
- `Assets/_Shared/Scripts/Editor/OpenAllScenes.cs` 的现有命令继续提供 Gameplay 调试入口。共享脚本有自己的 Editor 场景名单，运行时使用 `SceneBootstrap.Scenes`，其农场名单包含 Indoor → Outdoor → NPC。Editor 额外打开 Finale。复用单一名单需要共享脚本所有者修改原命令，保留现有打开顺序。

以下菜单仍由授权目录外的脚本注册。完成顶层整理需所有者修改相应的 `MenuItem` 路径。

| 文件 | 当前命令 | 建议路径 |
| --- | --- | --- |
| `Assets/_Shared/Scripts/Editor/SkySetup.cs` | FarmSide/Setup Sky | FarmSide/Tools/Sky/Setup Sky |
| `Assets/Zijian/Editor/OutdoorTestRigSetup.cs` | FarmSide/Outdoor/Add Test XR Origin If Missing | FarmSide/Tools/Debug/Outdoor/Add Test XR Origin If Missing |
| `Assets/Zijian/Editor/OutdoorStructureBuilder.cs` | FarmSide/Outdoor/Create Initial Structure | FarmSide/Tools/Build/Outdoor/Create Initial Structure |
| 同上 | FarmSide/Outdoor/Validate Structure | FarmSide/Tools/Validation/Outdoor/Validate Structure |
| `Assets/Zijian/Editor/OutdoorNavMeshSetup.cs` | FarmSide/Zijian/Bake Outdoor NavMesh | FarmSide/Tools/Build/Outdoor/Bake Outdoor NavMesh |

## 统一剧情点位（M4.8）

正式点位目录、摆放规则和验收见 [StoryPoints.md](../StoryPoints.md)。在 Open All Scenes 后执行 **FarmSide → Tools → Build → NPC → Setup Story Points**，保留已存摆位并补齐新点。移动后用 **Confirm Selected Story Points** 标记就绪，再用 **Validate Story Points** 检查 NavMesh 并保存 Shicheng_NPC。P0 起 Day 1 与 Farm Life 共用 `WakeSpawn`：Setup 会把已摆好的 `Day1_PlayerSpawn` 改名为 `WakeSpawn`（位置和确认状态不变）；旧场景里找不到 `WakeSpawn` 时回退到旧 ID 并警告。Start / Restart 在黑屏中先定位玩家，然后启动 `day1.story` 的 `intro_wake`（P0 草稿，第一步把时钟从 06:00 瞬间跳到 08:30）。

## Main、Menu 与 Gameplay 生命周期

Main 提供唯一的 XR Origin、相机、AudioListener、`EventSystem + XRUIInputModule` 与 XRI 动作，也包含全局 Volume、背景音乐、`SceneBootstrap`、`GameClock`、`TimeRules` 和 `SkyController`。`GameClock.Awake` 注册时钟实例，`SkyController` 初始化环境并订阅整点，`TimeRules.OnEnable` 订阅 `GameEvents`，`StarField` 初始化星空，BGM_Player 的 AudioSource 勾着 Play On Awake；V0.3 P2 起 `StoryBgmController.Awake` 关掉它并停掉已响的默认曲，`Start` 看 `MenuMode`（`MenuSceneFlow.StartMain` 在首个 Start 之前设好）：菜单模式不启动默认曲，等菜单层给歌。`SceneBootstrap.Start` 对三个子场景逐个执行缺项加载，完成后发送 `AllScenesLoaded`。其加载判断只有场景是否已加载，无启动模式，且每个 Main 实例只有一次 Unity `Start`。旧 Menu 流程会在识别出已加载 Menu 时暂时禁用 Bootstrap，但识别或激活失败时仍可能回到共享自动启动入口。

| 模式 | 进入方式与场景 | 运行规则 |
| --- | --- | --- |
| `Menu` | Open Menu Scenes 或 APK 启动。Main + Shicheng_Menu，Menu 为活动场景。 | `MenuSceneFlow` 在 `Start` 前抑制共享 Bootstrap，暂停农场时钟、天空、时间信号规则和移动 provider。唯一 XR Origin 移到菜单原点，保留追踪、交互、Settings、Credits 和栗子呈现。菜单天空取设备当地时间。农场三个导演无场景可运行。 |
| `StoryGameplay` | Start / Restart。Main + Indoor、Outdoor、NPC、Finale，Main 为活动场景。 | 黑屏中加性加载，使用已绑定的床边玩家锚点。以既有 Day 1 06:00、Fixed 规则开始，显式调用 `NpcDirector.BeginDay1()` 排入 `intro_wake`，随后交给 Story 调度。Reaction、Routine 一直沿用既有仲裁。 |
| `SandboxGameplay` | Open All Scenes 或 Editor 的 Main Spawn 预览。使用同一农场场景组。 | 保留 Main 的原始 XR 出生姿态。可在地下室拾取钥匙和手电，经正规门禁进入 Finale，两扇门都可触发完整结局。GameClock 从 Main 配置的 10:00 起，以配置的 1 游戏分钟/秒自由推进。Story 自动调度、自动读档、启动调试任务及自动存档关闭。Reaction 和 Routine 仍可调度，Story 可通过导演的 Start Task 手动触发。 |

`MenuSceneFlow.Mode` 是当前 Main 实例的运行状态。Main 在进入和退出农场时都存续。现有 `MenuSceneFlow` 统一加性加载与卸载，复用 `SceneBootstrap.Scenes` 的 Indoor → Outdoor → NPC 顺序，再处理 Finale。加载开始前检查所有缺项，已加载场景直接复用。转场锁从开始加载到淡亮、卸载 Menu 或回滚结束均有效。显式返回菜单后，同一 Main 可再次加载农场。共享 `SceneBootstrap.Start` 在这三种受管模式中始终关闭。仓库内没有其他脚本订阅它的 `AllScenesLoaded`。菜单调用方仍可用 `MenuController.FarmEntryCompleted` 接收农场就绪通知，该事件在淡亮结束并开始卸载 Menu 时触发。

### APK 场景列表

从 Main 启动的 Player 默认进入 Menu。当前仓库场景列表只有 Main、Indoor、Outdoor、NPC，缺少 Menu 和 Finale。由 Build Profile 所有者在 **File → Build Profiles** 选用实际打包的 Android / Quest Profile，编辑其生效的 **Scene List**。开启 Override Global Scene List 的 Profile 应编辑自己的列表。保留 Main 第一并启用，保留已启用的三个农场场景，再添加并勾选 `Assets/Shicheng/Scenes/Shicheng_Menu.unity` 和 `Assets/Shicheng/Scenes/Shicheng_Finale.unity`。缺少 Menu 时，Player 会在 Console 报告缺失，且不会启动农场。缺少 Finale 时，Start / Restart 会报告场景组不完整。

## Editor 验证（流程回归）

M7 视觉部分的逐项验收见 [M7 验收清单](#m7-验收清单)。

1. 退出 Play，运行 **Menu Scene (M7 Revamp)** 升级既有场景，确认 `Menu_root` 唯一、手动布局与引用仍在，Console 报告无问题。保存 `Shicheng_Menu`，再次运行检查幂等性。用 **Setup Story Points** 生成并手动摆放 Day 1 两个点位，确认再次执行不移动它们，再保存 `Shicheng_NPC`。
2. 用 Open Menu Scenes 打开场景组，修改一个场景后分别验证 Cancel、Save。连续执行命令，Hierarchy 应有两个场景。按 Play，确认只有 Main 一套 XR Origin、AudioListener、EventSystem、XR Device Simulator、SkyController、Sun、Moon、MoonVisual 和 Stars，且无农场子场景。测试 Menu 模式下 GameClock 不推进，日间只有 Main 太阳、夜间显示 Main 月亮和星空。
3. Main 的模拟器默认按住 **Space** 操作右手，按住 **Left Shift** 操作左手。移动鼠标调整手柄，对准木箱上的 `Settings` 木牌后用 **G** 模拟握键。需要转头时使用鼠标右键操控 HMD，**R** 切换移动和旋转。木牌也可近距离 Poke。进入 Settings 后用手柄扳机（手柄模拟时鼠标左键）操作滑块、Toggle 和 Back。
4. 设置页检查每个滑块的两端、中点和连续拖动，同时测试射线短暂离开滑条再进入。开关须显示 On / Off，Text Preview 随 Plain Font 和 Text Size 改变。检查 Height 是否改变头手偏移且没有累积漂移；小摊高度在回到 Home 约 1 秒后才跟随。返回 Home 后重新打开，确认值未变化。记录若干项，再用下方农场交接预览进入卧室，确认正式板读取同一会话的数据。
5. 在 `MenuController` 的组件菜单测试 **Preview Title**、**Preview Ending A Return**、**Preview Credits**、**Preview VR Eye Transition** 和 **Preview Revealed Props**。查看四个按钮对 Initial / Revealed 的不同反应、开场对白、平移距离与字幕缩放、Standing Idle / Weight Shift、滚动 Pause / Back / Skip。测试 `MenuLocalSky` 的 **Preview Sky** 四个时间与 Real Time。
6. 在 Home 调用 `MenuController` 的 **Preview Farm Handoff (Main Spawn)**。确认全黑后加载四个农场场景，渐亮结束后恢复移动并卸载 Menu。检查 XR Origin、AudioListener、Settings 同会话状态和天空交接。另开 Play 验证 Start。未摆放点位时应恢复可操作的 Home，Console 显示缺项。摆放完成后检查脚底位置、朝向、`intro_wake` 恰好启动一次及冻结时钟。
7. 退出 Play 并执行 Open All Scenes，检查 Main 仍为活动场景，Menu 不在 Hierarchy，保留 Main 出生位置。确认时钟前进，导演的 Story runner 启动为空且 `autoRunStory` 关闭。用接近或互动触发 Reaction，补齐日程点后观察 Routine 巡游。继续回归 Finale 独立测试。
8. 按 Menu → Sandbox → Menu 顺序分别退出并进入 Play，确认模式和场景组一致。有调用宿主时，可先在同一 Play 中用 Main Spawn 预览、`ReturnToMenu` 及再次预览验证场景组能重新加载。Day 1 点位接好后，用 `ReturnToMenu` 回到 Revealed Menu，再测试 Restart，核对唯一 Director、时钟重置和旧剧情状态清理。

## Quest 验收（流程回归）

1. 启动含 Main 与 Menu 的授权测试 APK，观察玩家面对小摊和招牌、菜单真实时间天空和入场对白。在原地分别用站姿和坐姿检查字号、对齐和木箱木牌。
2. 双手分别用握键打开 Settings。用扳机点轨道、按住手柄连续拖动，并将射线移出滑条再移回。用扳机点击两个 Toggle 和 Back。检查高对比度的黑面板、白文字和黄色状态、文本预览、身高，以及 Back 后 Home 交互恢复。
3. 检查木牌的木头敲击声（SFX）和所有音量滑块的实时读数。Music、Ambience 的听感分别用 BGM 和菜单环境声（风、鸟或蟋蟀）验证。再次打开页面核对同会话值；退出并重启 APK 后核对现有默认值。
4. Day 1 接线完成后，用 Start 和 Revealed 模式的 Restart 分别验证双眼渐黑、目标场景齐备、出生脚底和朝向、无菜单天空串场、顺利渐亮。进入农舍核对设置是否带入，并回归 NPC、Credits 与 Finale。真机测试需记录实际结果。

## 场景层级（M7）

```text
Shicheng_Menu
└── Menu_root (0,0,0)            MenuController · MenuRig · ScreenFader · VrEyeTransition   （不要移动：Ending A 把玩家放在这里）
    ├── Environment              MenuLocalSky · MenuAtmosphere
    │   ├── Courtyard            BoxCollider 5×5（Ending A 自由游玩的地面与边界墙依据）
    │   │   └── Meadow Ground    原 Continuous Meadow，FarmSide/MenuMeadow
    │   ├── Dirt Road · Meadow Grass (MenuGrassField)
    │   ├── Lone Tree / Swing (MenuAmbientMotion) · Windmill / Blades (MenuAmbientMotion) · Valley Manor / Window Glow
    │   ├── Dandelion Seeds · Fireflies
    │   └── Ambience Day · Ambience Night        → HouseMixer/Ambience
    ├── Kuri                     MenuKuriPresenter · NpcLinePlayer · NPCGaze · 表情 · 眨眼 · MenuKuriLook
    │   ├── Farm Outfit (VRM)
    │   └── SubtitleCanvas / B   NpcSubtitleAnchor（FollowAround，高 1.65 m）
    └── Farm Stand               MenuStandAdapter · MenuRevealedProps（弧形木箱的圆心＝玩家出生点）
        ├── Button Sounds        AudioSource → HouseMixer/SFX
        ├── Counter Base         腿、前裙板、侧板、搁板（随台面高度缩放）· Free Roam Colliders
        ├── Counter              台面 · Counter Goods（含番茄篮）· Teacup · Second Teacup · Fresh Tag · Fresh Tag Text
        │   └── Crates           4 个木箱 · Crate Goods · Free Roam Colliders
        ├── Sign Posts · Awning（条纹布 · 斜撑）
        ├── Signboard            原 Chalkboard 对象：Board Frame · Slate
        └── Pages                原 Pages（引用不变）
            ├── Home
            │   ├── Sign Face    Title · Subtitle · Project · Start Status · Nursery Rhyme Doodles · Erased Title · Revealed Chalk
            │   └── Crate Signs  Start / Settings / Credits / Quit Button（木箱木牌）· FarmLife Button（番茄篮上的小木牌）
            ├── Settings / Sign Face   Title · Audio Controls（World Space Canvas，Back 为木色 UGUI 按钮）
            └── Credits / Sign Face    Title · Credits Display · ToggleCreditsPause / Back Button（招牌下沿挂牌）
```

按钮根节点持有 `BoxCollider`、`XRSimpleInteractable`、`XRPokeFilter` 和 `MenuButton`。子节点 `Face` 含木牌网格、悬停暖色描边（`Hover Glow`）与 3D TextMesh Pro 标签。页面切换同步禁用旧的页面、碰撞体和交互体；切到 Settings / Credits 时木牌随 Home 隐藏，木箱本体保留。木牌位于半径 0.55 m 的弧上，向后倾 20°，Poke 方向为木牌的本地 +Z。招牌外框 1.00 × 0.74 m（内框 0.92 × 0.66 m），中心 x −0.12、z 1.12；栗子站在台面后方右侧 (0.74, 0, 1.16)。

## XR 和角色

- `MenuRig` 使用 Main 的 XR Origin、相机、AudioListener、EventSystem、XRUIInputModule 和输入。Main 中已有的 XR Device Simulator 保留。Menu Builder 无 XR Rig、模拟器、输入动作或 EventSystem 副本。当前项目的 XRI 运行设置负责自动查找和注册交互管理器。
- XRI 3.5.1 的 `XRPokeInteractor` 与正面进深过滤器提供直接按压。手柄射线通过 `NearFarInteractor` 和默认交互层选择同一碰撞体。悬停、按下和恢复有独立视觉，统一防抖覆盖所有按钮和跨页操作。XRI 的远程射线会被第一个非交互碰撞体挡住，所以摊台碰撞体只在页面隐藏（Ending A 自由游玩）时启用。
- 栗子复用农场服 VRM，保持单个 Humanoid Animator。生成器在 `Menu/Generated/` 创建两个 FBX 的菜单专用 Humanoid 导入副本、带 IK Pass 的 Controller 以及字幕字体配置。原始 FBX 的导入类型是 Generic。默认用 `X Bot@Stranding Idle.fbx` 循环，每隔随机 15–25 秒的空闲时间请求播放一次 `X Bot@Weight Shift Idle.fbx`，然后 CrossFade 回基础待机。生成日志会报告实际导入时长。若导入失败，基础待机回退到已导入的 `X Bot@Idle.fbx` 或 M1 Controller，重心变化停用。可在 MenuConfig 指定已导入的 Humanoid Clip，基础片段须循环，重心片段须单次播放。
- 通过 `NPCGaze.LookAt(Transform)` 使用摄像机附近的平滑视线目标，`ExpressionController.Bind/SetExpression` 和 `BlinkController.Bind` 分别处理表情和眨眼。Root Motion 在菜单实例上关闭。
- `MenuKuriLook` 只作用于菜单里的栗子实例：关闭 MToon 描边 pass（Quest 用的 Mobile_Renderer 没有描边 feature，属于防御性设置），保留投射阴影，并在夜间给她的渲染器单独加一份环境光补光（见 [夜间可读性](#夜间可读性)）。VRM 原资源不变。
- Initial 各键依次为期待、好奇、害羞和失落。Revealed 各键依次为更强的期待、从容、欣慰和严肃。通过 VRM 表情强度、视线偏移和凝视时的待机减速呈现。多个有效按钮悬停时取最新目标，退出时回退到仍悬停的按钮。页面切换清空悬停候选，Back 和 Farm Life 不参与反应。可订阅 `MenuKuriPresenter.ReactionChanged`。

## 对白与字幕

- **惯用手**：Menu 场景的栗子用**右手**；庄园（Main / NPC 场景）的栗子默认**左手**（`NpcHands.Dominant`，递茶 ReachOut、刀、杯子均为左手），两者有意不同。
- Initial 入场等待约 0.8 秒后问候（V0.2 的 M01–M03 只是候选，见下方「V0.2 菜单台词」）。**作者决定保留旧句伏笔**：`MenuConfig.firstWelcome` 默认为空，仍播 *Welcome to FarmSide. I've been waiting for you so long.*（`initialWelcome`）；M01–M03 作为候选留在 `MenuConfig.CandidateFirstWelcome()`，想试就填进 `firstWelcome`（带右手 Wave）。Settings、Credits 与 Back 不重新触发欢迎。普通 Revealed 入场可在 MenuConfig 开启简短欢迎。
- **V0.3 P2 台词单一来源 = `Story/Data/Scripts/menu.story`**：全部菜单台词（欢迎、M01–M15、悬停、Farm Life 解锁提示，共 27 句）是该文件里的 `line L_menu_* "[tag]English" tone="..."` 声明，文件头有「ID → 何时播」表。`MenuConfig.Line.id` 按 ID 去 menu.story 取文本，声音取 `Resources/StoryAudio/<id>`（`voice` 字段非空优先）；菜单场景没有 Director，`MenuLineBook` 自己解析 FarmNpcContent 里登记的 menu.story（`Register Day 3 Scripts` 会登记；编辑器里文件本身是后备）。取不到 ID 时用 `MenuConfig` 里同内容的 C# 文本做后备（改台词请改 menu.story，不要改 C#）。有声音时：字幕与声音同步、口型随 clip 驱动（`Assign Menu Voices` 会给旧场景补 uLipSync）、对白期间 `StoryBgmController.DuckForVoice` 压低菜单音乐。TTS：`Export TTS Script` 自动包含 menu.story，行首表情 tag 不送 Fish。
- **V0.2 菜单台词（S6，候选稿，未配音）**：台词在 `MenuConfig` 的「V0.2 Menu lines」组（旧资产没有这些字段，读 C# 默认值）。**悬停只换脸和视线，不再说话**（`speakHoverLines` 默认关；Farm Life 小木牌仍有悬停句）。一次性标记在每次进入菜单时清空（`OnEnable` / `RestoreHome`）。

| 代号 | 触发 | 说明 |
| --- | --- | --- |
| M01–M03（候选，`firstWelcome` 为空时不播）| Initial 入场（首次）| M01 带右手 Wave（`[joy]`），M02、M03 接着说 |
| M04 | 点击 Start / Restart | 右手 Wave + 一句，说完（上限 8 秒）才闭眼入 Day 1；农场进不去时跳过、直接报错；Farm Life 木牌不说 |
| M05 | 每次进菜单第一次点 Settings | FOV 建议（FOV 设置本来就有）|
| M06 | 未通关，第一次点 Credits | 只有表情，没有新动画 |
| M07 + M08 | 通关后（Revealed），第一次点 Credits | 紧接着说 |
| M09–M11 | 未通关，第一次把手 / 射线放到 Quit 上 | 失落一次，Quit 不被阻拦（点击随时退出）|
| M12–M13 | 通关后第一次碰 Quit | 允许称呼 Sunshine |
| M14 + M15 | Ending A 返回菜单的祝贺 | M14 带右手 Wave；与自动 Credits 不重复（手动 Credits 才触发 M06 / M07）|

- 右手 Wave 用 `X Bot@Waving.fbx`（右手）。菜单控制器 `Generated/MenuKuriIdle.controller` 需要一个 `Wave` 状态：跑 **FarmSide/Tools/Build/Menu/Add Wave To Menu Kuri Controller (fill missing)**（重跑 Menu Scene 生成器也会补）。没有这个状态时只有台词和表情，没有挥手。M06 不做动画。
- 持续悬停默认 2.2 秒才可触发按钮台词（**V0.2 S6 起整体默认关闭**，`speakHoverLines`；Farm Life 小木牌除外），同次悬停只触发一次，按钮台词共用 8 秒冷却。开场和结局祝贺优先，切页取消待播的 Hover 台词，已经开始的按钮台词可自然播完。
- 菜单和农场复用同一 `NpcLinePlayer`、`NpcSubtitleAnchor`、`SubtitlePlayer`、`Style_En` 和 `kuri` 说话者样式。菜单采用 `FollowAround`，以栗子根节点为原点，绕其身体平滑朝向 `Camera.main`，并使用现有组件的距离缩放。两个 Canvas 按句轮流使用，上句可原地落字。Canvas 无射线模块，保留原有欢迎、Hover 和祝贺台词。
- M7 把字幕锚点从 0.9 m 提到 1.65 m（`MenuConfig.subtitleHeight`），避免被台面挡住；字幕底部对齐，文字在台面之上、遮阳棚之下。Validate 报告会给出站姿和坐姿下与遮阳棚的净空。
- 首次生成可通过 `MenuConfig` 配置 `subtitleHeight`、`subtitleRadius`、`subtitleScale`、`subtitleReferenceDistance`、`subtitleMaxScale`。已有菜单的布局请在场景中调整（M7 生成器只迁移仍为旧默认 0.9 m 的锚点）。菜单沿用自身的字体配置和默认静态 SDF，可给台词赋 AudioClip 后使用 `SpeechPlayer` 与已有口型。
- `MenuController.SetTitleMode(Revealed)` 管理解锁状态的呈现（文字、Restart、Revealed 道具），并发出 `TitleModeChanged`。`MenuController.PlayEndingAWelcome()` 表示当前场景会话收到 Ending A 返回请求，切换标题并播放三句祝贺。

## 按钮行为

有有效进度时，Home 在 Farm Life 木牌上方显示 Continue 木牌和断点标签。木牌在运行时从同款按钮创建，使用现有 XR 选择与淡入。Start / Restart 直接开始新局，首次存档才覆盖旧槽。Continue 使用现有闭眼过场读取断点。

Settings 的 Reset Progress 保留二次点击确认。清档成功后立即回 Initial 首页、恢复 Sunshine Farm 标题、Start、初始音乐和栗子的首次欢迎，并收起 Farm Life 与 Continue。

Quest 左手菜单键按住不到 0.8 秒并松开，会打开玩家前方的返回面板。Resume 恢复游戏，Save & Return 保存后返回，任务运行时显示上次自动存档标签并提供返回，Return without saving 沿用已有进度。面板打开期间暂停剧情。Finale 追逐、结局和 Credits 保留原按键。Editor 与 Development Build 长按 0.8 秒打开调试面板。

| 操作 | 菜单行为 |
| --- | --- |
| Start / Restart（番茄箱） | 发出 `StartRequested`。农场宿主与出生点已接线时执行闭眼交接，缺少依赖时在招牌上显示 `Farm entry is unavailable.` |
| Settings（种子袋箱） | 在招牌上调整 HouseMixer 音量与农舍无障碍设置 |
| Credits（蜂蜜罐箱） | 在招牌上按当前标题模式滚动同一份名单，可 Pause / Resume 或 Back |
| Quit（空箱，最靠近栗子） | Player 调用 `Application.Quit()`。Editor 输出日志并继续保持 Play Mode |
| Farm Life（番茄篮上的小木牌，Revealed 且已解锁） | 替换篮子上的 "Fresh today" 价签，大字 Farm Life、小字 open every day~；进入无主线农场。悬停 0.6 秒后栗子说 *The whole farm is yours! …Well, ours. Hehe~*（`L_menu_hover_revealed_farmlife`，同一次悬停只说一次，8 秒冷却）。第一次通关 Ending A、Credits 播完回到 Revealed 菜单后，她在对话间隙看向木牌并说一次 `L_menu_farmlife_unlock`（`EndingProgress.farmLifeHinted` 记录，每个存档一次；Initial 不提） |
| Back | 回到 Home，保留当次标题模式 |

所有木牌按下时下沉并播放木头敲击声（`MenuConfig.buttonPressClip`，留空用生成的占位音），路由到 HouseMixer/SFX。

## 当地时间天空

菜单在进入、默认每 60 秒及应用恢复时读取 `DateTime.Now`，按当地小时采样 Main `SkyController` 的公开曲线。Menu 时 Main 的农场 `GameClock` 暂停、`SkyController` 停止写入。`MenuLocalSky` 临时使用 Main 的 Sun、Moon、MoonVisual 和同一个 XR Camera 的 Skybox 覆盖。Main `StarField` 继续负责生成星点，Menu 适配器在其 LateUpdate 后应用当地时间的旋转与亮度。菜单保留自身平面环境光，M7 的 `MenuAtmosphere` 在夜间把它压暗到 `nightAmbient`。

离开 Menu 时释放相机覆盖，恢复 Main 天体的 Transform、亮度、颜色、启用状态与渲染属性，接回 Main `SkyController`。StoryGameplay 由剧情 GameClock 驱动，SandboxGameplay 由自由运行的 GameClock 驱动。Ending A 自由游玩时 `MenuSceneFlow` 会释放菜单天空（M7 修正了此前找不到 Environment 上 `MenuLocalSky` 的问题，返回菜单时同样重新启用）。M7 生成器删除了旧版遗留的菜单 Sun（运行时本来就被停用），菜单只使用 Main 的太阳。

## Settings 故障审计与数据映射

旧 Settings Canvas 有四个可见 Slider。四个无障碍控件在 `SettingsBoard Accessibility Inputs (Inactive)`，没有可命中的可视控件；菜单还停用了 `SettingsBoard.Update` 扫描，并留空字体、对比度图形。Main 的 EventSystem 启用了 XR Input，左右 Near-Far 射线启用了 UI，并绑定 XRI 的 `UI Press`。实体 Home 按钮用 `Select`（握键），Canvas 用 `UI Press`（扳机）。板面和木框的生成器移除了网格碰撞体，旧 Canvas 的 2D / 3D 遮挡关闭、标签不参与射线，Home 页在切页时停用。静态配置没有指向第二个 EventSystem 或透明遮挡层。

Additive 启动原先使用 Main 的反向姿态且没有模式协调。Starter Assets 的右手 Teleport 模式会暂时关闭 UI 所用的 Near-Far 射线。旧 Slider 使用 UGUI 屏幕点，当射线失去命中时 XRI 会把射线末端投到屏幕上，可能导致拖动跳到边界。M4.5 对齐菜单姿态，临时禁用切换到 Teleport 射线，扩大命中区，且只在持续命中该 Slider 时更新值。原报告的 Quest 拖动故障仍需真机复测。

Settings 复用 Main 的相机与 XRI EventSystem。World Space Canvas 使用 `TrackedDeviceGraphicRaycaster`，屏蔽背面命中，关闭物理遮挡；板上的文字和装饰不接受点击。运行时创建两列控件，设置页 Back 使用同一 Canvas 和 UI Press（M7 起为木色挂牌样式），Home / Credits 实体按钮保留原 Select / Poke。Settings 和 XR 引用无需手工拖拽。M7 招牌比旧黑板大，Canvas 仍为 1 mm/单位、字号不变，显示区域更大；招牌板面为 Unlit，夜间对比度不变。

| 正式 Gameplay 参数 | 旧 Menu 可见 | 旧 Menu 有效性 | M4.5 映射 |
| --- | --- | --- | --- |
| Music | 有 | 有 SettingsBoard 监听器，音源须路由到 Music | `SettingsBoard.music` → `MusicVolume`，0–100%。当前 Main 的 BGM_Player 在接入 Menu 时路由到同一 Music 组。V0.3 P2：菜单曲由 `StoryBgmController` 的 Menu 层提供（不新建播放器），`MenuConfig.menuMusicInitial`（MusicMenu-MakenCat，从未通关 Ending A）/ `menuMusicRevealed`（米塔の小曲，第一次通关 Ending A 之后每次进菜单，包括 Restart 回菜单）、`menuMusicVolume` 0.5、`menuMusicFade` 1.5 s，选曲用现有 EndingProgress 的 Revealed 标志（`MenuLogic.PickMenuSong`）。进入游戏 Menu 模式时默认曲不启动（Awake 关 Play On Awake）；点 Start / Farm Life 时菜单曲与淡黑同步淡出，之后日夜曲 / 起床八音盒接上；Ending B 的锁优先于菜单层；菜单环境音上限 0.3，比菜单曲小；缺 clip 保持原样不报错。`FarmSide/Tools/Build/Menu/Assign Menu Music` 填 clip（只补空）。（旧：P1 = `menuClip`（MusicMenu），随 `MenuSceneFlow.Mode == Menu` 播放）；Ending A 期间由 `ending_a` cue（米塔の小曲）盖过，名单后回到 Revealed 菜单时 `ending_a:end` 交还菜单曲 |
| Sound Effects | 有 | 有 SettingsBoard 监听器和 SFX 点击反馈 | `SettingsBoard.sfx` → `SfxVolume`，0–100% |
| Ambience | 有 | 有 SettingsBoard 监听器，影响路由到 Ambience 的音源 | `SettingsBoard.ambience` → `AmbienceVolume`，0–100%（M7 菜单环境声路由到此组） |
| Plain Font | 隐藏 | 无法操作，缺字体绑定 | `SettingsBoard.plainFont`，复用 PatrickHand 与 TMP 默认字体 |
| Text Size | 隐藏 | 无法操作，缺可见预览 | `SettingsBoard.textSize` → `HintPanel.TextScale`，80–150%，预览即时更新 |
| Player Height | 隐藏 | 无法操作，缺高度范围 | `SettingsBoard.height` → 同一 XR Camera Floor Offset，−0.50 至 +0.50 m |
| High Contrast | 隐藏 | 无法操作，未配置对比度图形 | `SettingsBoard.highContrast` → 黑背景、黄状态、白字及 `HintPanel.HighContrast` |
| Master Volume（旧 Menu 额外项） | 有 | 直接控制 `HouseMixer.MasterVolume` | 保留同一 Mixer 通道，0–100%。卧室 SettingsBoard 没有这项 |

卧室 SettingsBoard 嵌在 Bedroom prefab，依赖它自己的 Canvas、Slider 和 TMP 资源。Menu 的轻量 UI 使用同一个 `Yunfan.SettingsBoard` 类。在首次打开设置页时初始化并读取同一份静态会话值；退出设置页时停止该实例的扫描，进入农场后由现有卧室实例应用。原项目设置没有 PlayerPrefs 或磁盘存档，重启沿用原初始化默认值。Master 只影响路由到 HouseMixer 的音源，运行时转向模式不在 Gameplay Settings 参数里。PatrickHand 为共享动态 SDF，菜单只引用原资产；M7 的粉笔字体是从 PatrickHand TTF 另外生成的静态 SDF（`Generated/M7/Fonts/M7_Chalk SDF.asset`），避免在编辑器里把新字形写回共享资产。

## Credits 数据与调用

`Assets/Shicheng/Menu/CreditsConfig.asset` 是共同的数据源。Inspector 中编辑 `Sections` 和各节的 `Entries`，填写姓名、贡献和可选说明，数组顺序就是显示顺序。当前成员和分工来自仓库根目录的 `README.md`。在同一资产上配置滚动速度、起止停留和 Ending A / B 各自的 Skip 许可。

`CreditsPlayer` 通过世界空间 Canvas、`RectMask2D` 和单份 TMP 内容滚动，使用 unscaled delta time。Initial 手动模式显示 Sunshine Farm 与课程项目，Revealed 手动和两个自动模式显示 FarmSide 与致敬文字。它们共用成员名单，也不改变 Menu 的标题状态。

- 菜单端调用 `MenuController.PlayCredits(CreditsMode, Action onComplete)`，返回值表示是否开始。自然结束或允许的 Skip 会调用一次 `onComplete`，并发出 `CreditsFinished(CreditsMode)`。页面销毁、中止或手动 Back 会取消当前播放。手动 Credits 保留 Back，正式或显式预览的 Ending A 自动进入庭院自由游玩。
- M7 中 Pause / Resume 与 Back / Skip 是挂在招牌下沿的两块小木牌，命令不变。

## M5 双结局与菜单

冷白出口由 Main 上的 `MenuSceneFlow` 接管。它复用 `ReturnToMenu` 的内部 `EnterMenu` 协程。先遮住 Main 相机，再 Additive 加载并暂时隐藏菜单。菜单已有的 ScreenFader 接手同一张不透明遮罩后，流程停用农场、停止 GameClock，依次卸载 Finale、Indoor、Outdoor、NPC。最后激活菜单、复位同一个 XR Origin 并把相机和共享天空交还 MenuRig。MenuLocalSky 恢复设备当地时间。

启动菜单仍正常显示栗子。从农场进入 Ending A 的正式剧情重逢只由 Finale 冷白门触发，StoryGameplay 和 SandboxGameplay 均适用。

菜单显示 FarmSide / A Tribute to MiSide / Restart，屏幕恢复可见后调用 `PlayEndingAWelcome()`。Main 监听 `EndingAWelcomeFinished`，空间对白（V0.2：M14、M15 两句；旧资产里序列化的是三句，同义）结束后调用 `PlayCredits(CreditsMode.EndingA, onComplete)`。完成或允许的 Skip 直接回到 Menu 模式的完整 Revealed Home（V0.2 B03，`MenuController.RestoreHomeAfterEnding`；不再进入 `PostEndingFreeRoam`，Restart / Farm Life / Settings 按钮可用）。走动边界由 `MenuMoveBounds`（Ending A 半径）负责，旧的 Courtyard 5×5 隐形墙 `EnsureCourtyardBounds` 保留但 Ending A 不再调用，没有围栏；边界外地面微微下沉、草明显变高，形成自然的尽头。摊台碰撞体在此时启用，玩家不能穿过台面、立柱和木箱。正式 A 将 Revealed 和 Farm Life 一起写入永久进度，正常穿门后的正式完成在两种农场模式中均可保存。Preview 和使用 Finale 调试访问后的穿门只影响当前会话。Restart 继续使用已有 Day 1 入口。

暖门（Ending B）的 Credits 不再在地下室用 CreditsPlayer 的世界空间展示板：会话 E 起由 `EndingBCreditsRig` 播放**全屏装置 Credits**（黑场心跳 → 糖果 FarmSide 标题卡 → 圆柱滚动名单 → 终卡，名单文字仍来自同一 CreditsConfig，`CreditsPlayer.BuildText` 复用），之后是地窖一幕与回家（见 [Finale.md](Finale.md) M5）。测试入口、点位、可选音效及 M6 完成信号见 [Finale.md](Finale.md)。Editor 与 Quest 需分别验证遮罩、字幕和回归后的每个菜单按钮。

- **Day 1 出生点已摆放。** `bed_side` 及新增日程点需按 [StoryPoints.md](../StoryPoints.md) 确认配置和 NavMesh。正式剧情开场已有 P0 草稿（`day1.story`，节拍表见 [Day1_BeatSheet.md](../Design/Day1_BeatSheet.md)）。
- Start 和 Restart 共用新一轮 Day 1 入口。重新载入 NPC 场景会生成新一轮黑板、状态、任务历史及触发缓存。沿用存档保护策略，保留已有剧情文件和永久解锁数据，且对新一轮入口跳过自动读档。Finale 死亡检查点重试仍在 Finale 内处理。
- 完整 Start、Restart 和日程巡游依赖上述场景点位，APK 依赖 Build Profile 注册。代码中的重复加载入口已接通，三种模式转换、巡游和 Quest 表现须实测验收。

## M6 启动与菜单解锁

启动时 Main 读取永久进度。未完成正式 A 时显示 Initial 菜单及 Start。完成 A 后显示 FarmSide、A Tribute to MiSide、Restart 和 Farm Life。Farm Life 是台面左端番茄篮上的一块小木牌（`MenuController.farmLifeSign`），解锁后替换篮子上的 "Fresh today" 价签，独立进入无主线农场；四个木箱不动。未接线的旧场景仍回退为克隆 Start。状态、场景限制和验收见 [EndingProgress.md](EndingProgress.md)。

## M4–M4.6 闭眼过场与农场交接

`VrEyeTransition.TryPlay(Func<IEnumerator> whileClosed, Action<bool> completed)` 复用 Finale 的 `ScreenFader` 与菜单的双眼 URP 遮罩。Fade 默认各 1.2 秒，闭眼默认超时 35 秒。Unity 已提交的异步场景加载仍会完成，因此失败时会隐藏农场根节点，恢复 Menu 天空和输入，并在加载结束后清理农场场景。

正常流程先锁菜单交互。遮罩完全变黑后隐藏菜单内容，切换活动场景到 Main，恢复农场时钟与天空，再由 `MenuSceneFlow` 按场景名单加载缺项。Story 自动调度保持关闭，直至校验场景、XR 相机、GameClock、导演和点位，按 `MenuConfig.day1SpawnPath` 经 `FinalePlayer.TeleportTo` 定位 XR Origin，并显式启动 `intro_wake`。渐亮完成后恢复移动，再卸载持有遮罩的 Menu。转场超时时停止发起后续加载，待本次已提交的加载结束后清理农场。独立测试宿主仍可用 `MenuController.BindFarmEntry` 提供自己的交接流程。

危险茶和 M5 可复用 `TryPlay`、`CoverCurrentCamera` 与完成回调，在全黑期间调用实际存档、身份或检查点接口。

## M4 庭院（已被 M7 取代）

M4 的低木栏、边缘花草与石头、远景树剪影已由 M7 生成器删除（结构与生成器输出一致的才删，自定义过的保留并在 Console 警告）。保留的部分：`Environment/Courtyard` 及其 5×5 BoxCollider（高度 0、中心 z 0.6），`MenuSceneFlow` 按这个路径为 Ending A 自由游玩生成边界墙；原 `Continuous Meadow` 对象改名为 `Meadow Ground` 并换成新的地形网格。`groundSize` 仍决定庭院范围；`meadowRadius`、`meadowRise`、`fenceHeight`、`borderPlants` 只供旧版 Build Menu Scene 使用。

---

# M7 视觉重做

## 概念

「Sunshine Farm 路边农产品小摊，坐落在开阔的山顶草甸」。菜单是全作品唯一没有墙的地方：360° 草甸一直延伸到地平线，风吹草动，远处有风车和一棵挂秋千的孤树，一条土路从栗子身边伸向山谷，山谷里有一个很小的庄园剪影，夜里有一扇窗亮着。小摊是温馨的农场生活模拟的门面：木台面、条纹遮阳棚、粉笔招牌，按钮是插在木箱里的手绘木牌，栗子是站在台后的店主。

童谣伏笔（[角色圣经 32.1](../Design/KuriCharacterBible.md)）：招牌上的五只涂鸦依次是兔、刺猬、狐、猫、羊（2026-11-25 刺猬取代鹿；跑 `FarmSide/Tools/Build/Menu/Redraw Chalk Doodles` 重画贴图）。通关后猫旁多一朵小花，羊被粉笔圈起来；台面上多出第二只茶杯；旧标题被擦掉，FarmSide 写在上面。

## 旧对象 → 新对象

| 旧对象 | M7 对象 | 处理 |
| --- | --- | --- |
| `Menu_root` 及 MenuController / MenuRig / ScreenFader / VrEyeTransition | 同一对象 | 不动 Transform 与组件 |
| `Environment`（MenuLocalSky） | 同一对象 | 新增 MenuAtmosphere |
| `Environment/Sun`（旧版遗留平行光） | 删除 | 清空 `MenuLocalSky.sun` 和场景 RenderSettings.sun |
| `Courtyard`（BoxCollider） | 同名同路径 | 尺寸不变 |
| `Continuous Meadow` | `Meadow Ground` | 复用对象，换地形网格与材质 |
| `Low Wooden Fence` / `Meadow Border` / `Distant Tree Silhouettes` | 删除 | 由开阔草甸、草、花、孤树、风车和庄园取代 |
| `Kuri` | 同一对象 | 仍在旧默认位置时移到 (0.74, 0, 1.16)；字幕锚点 0.9 → 1.65 m；新增 MenuKuriLook |
| `Chalkboard` | `Farm Stand/Signboard` | 改名重挂；旧板面、横框、支脚删除 |
| `Pages`、`Home`、`Settings`、`Credits` | 同一对象 | 重挂到 Farm Stand，内部新增 Sign Face / Crate Signs 分组 |
| Title / Subtitle / Project / Start Status | 同一对象 | 移入 `Home/Sign Face`，改用粉笔字体 |
| Start / Settings / Credits / Quit Button | 同一对象 | 移入 `Home/Crate Signs`，Face 换成木牌 |
| （运行时克隆的）Farm Life Button | 场景中的 `FarmLife Button` | 番茄篮上的小木牌，`MenuController.farmLifeSign`（M7 第一版的第五个胡萝卜箱已移除） |
| Settings / Audio Controls、Audio Feedback | 同一对象 | 移入 Sign Face，按招牌尺寸调整 |
| Settings / Back Button（休眠的 MenuButton） | 删除 | Settings 的 Back 一直是 MenuAudioSettings 的 UGUI 按钮 |
| Credits / Credits Display、ToggleCreditsPause、Back | 同一对象 | 移入 Sign Face；两个按钮改为挂牌 |
| `Menu/Materials/Menu_*.mat` | `Generated/M7/Materials/M7_*.mat` | 旧材质保留（旧版 Build 仍使用） |

## 小摊与按钮

- **台面**：以玩家出生点为圆心的弧形台面（内半径 0.53 m、外半径 1.03 m、±60°，背面宽约 1.8 m），木纹贴图程序生成。前裙板、侧板、后腿与搁板在 `Counter Base`，随台面高度纵向缩放。
- **木箱与木牌**：四个木箱以出生点为圆心排成对称的浅弧（−31.5°、−10.5°、+10.5°、+31.5°），木牌面在半径 0.55 m 处，站在原地伸手可按。从左到右：Start / Restart（番茄）、Settings（种子袋）、Credits（蜂蜜罐）、Quit（空箱，最靠近栗子）。悬停：木牌抬起 1.2 cm 并显示暖色描边；按下：下沉并播放木头敲击声。
- **Farm Life 入口**：台面左端（−51.5°）的番茄篮。Initial 时篮子上插着牛皮纸 "Fresh today" 吊牌（装饰；会话 M-1 起绳子系在最前面那颗番茄的茎上，需跑 Menu Scene (M7 Revamp) 并保存场景才会出现）；Farm Life 解锁后价签换成一块 0.16 × 0.10 m 的小木牌（`MenuButton`，Command = FarmLife），大字 "Farm Life"、下方小字 "open every day~"。木牌面同样在 0.55 m 的弧上，与 Start 木牌留出约 1.2° 的间隔，Poke、射线、悬停和按下反馈与木箱木牌一致。
- **招牌**：两根立柱挂着深绿粉笔招牌（Unlit 板面），Home 内容为 Sunshine Farm / a cozy farm life sim / CS 417 Project，四角与下沿是五只童谣动物涂鸦。Settings、Credits 显示在同一块招牌上。Revealed 时标题换成糖果风 FarmSide（Fredoka 字体，渐变 + 描边 + 阴影 + 星光，逐字错落）与被粉笔斜线划掉的 Sunshine Farm，副标题 A Tribute to MiSide（会话 M-2；需先跑 `Build Fredoka Title Font`，再跑 `Menu Scene (M7 Revamp)` 并保存 `Shicheng_Menu`；Initial 不变）。
- **遮阳棚**：奶油色与鼠尾草绿条纹布、扇形垂边和两根斜撑；投射阴影。
- **台面装饰**：一篮番茄（见上）、一捆胡萝卜、一罐蜂蜜、一只茶杯、一小瓶野花。道具只接收阴影。
- **按钮音效**：`Farm Stand/Button Sounds`，HouseMixer/SFX。

## 身高自适应

`MenuStandAdapter` 在 Home 页采样 HMD 高度 h（相对 Farm Stand 地面），连续 1 秒波动不超过 3 cm 视为稳定，然后用 0.5 秒平滑过渡：

- 台面高度 = clamp(h − 0.45, 0.80, 1.15)
- 招牌中心 = max(h + 0.10, 台面 + 0.30 + 招牌半高 0.37)（坐姿净空约束）

生成的布局按设计眼高 1.65 m 摆放（台面 1.15、招牌中心 1.82）；运行时只在作者摆放值上叠加高度差，手动调整会作为偏移保留。只移动台面、木箱木牌、招牌、遮阳棚和 Sign Face，栗子留在地面。Settings 页不采样：调整 Player Height 后回到 Home，约 1 秒后小摊才跟随，避免滑块在射线下移动。XR 重新定位（`trackingOriginUpdated`）会重启稳定计时。0.9–2.3 m 以外视为未追踪。`MenuStandAdapter` 的 Inspector 菜单 **Preview Height** 可在 Play 时预览坐姿 1.20 / 1.45 / 设计值 / 1.85 m，**Live Headset** 恢复跟随头显。

| 眼高 h | 台面 | 招牌中心 |
| --- | --- | --- |
| 1.20（坐姿） | 0.80 | 1.47 |
| 1.45 | 1.00 | 1.67 |
| 1.60–1.72 | 1.15 | 1.82 |
| 1.90 | 1.15 | 2.00 |

## 环境

- **地形**：`MenuMeadowShape` 同时供生成器（地面、土路网格）与草地布局使用。庭院 5×5 范围内高度恒为 0（与 Courtyard 碰撞体一致）；边界外先下沉 0.15 m，然后山顶缓缓降到约 22 m 深的山谷，150–360 m 处是起伏的远山，地平线 420 m。
- **地面材质**：`FarmSide/MenuMeadow`。近处是平铺草地贴图；12–80 m 逐渐过渡到低频草甸颜色（`meadowFarColor` × 顶点色色斑）并提高饱和度，避免 mipmap 平均成灰。接收摊台阴影，不投射阴影。
- **风吹草与野花**：`MenuGrassField` 以 GPU instancing 绘制（自写 `FarmSide/MenuGrass`，顶点风摆，支持 Single Pass Instanced），只铺 12 m 半径，脚下密度是边缘的两倍，避开台面、立柱、土路和树干；自由游玩边界附近草高约一倍。实例由固定种子在运行时生成，不写进场景。分 8 个扇区绘制以便视锥剔除；不投射也不接收阴影。
- **地标**（极坐标：度，0 为正前方，正值向右；米）：孤树与秋千 (−58°, 8.5 m)，风车 (+53°, 70 m)，庄园 (−42°, 165 m)，土路从栗子身边弯向庄园。首次生成后保留手动摆放的位置；仍在 Phase 2 旧默认位置的风车和庄园会被迁移。
- **远景伏笔**：庄园剪影约 22.7 m 宽，站在出生点看约 **7.9° 宽、5° 高**，位于视线下方 3°–8°、左转 42°，不被招牌、立柱、遮阳棚或栗子遮挡（Validate 报告逐项检查站姿与坐姿）。夜晚（`nightThreshold`）一扇窗亮暖光（Unlit，不是光源）。
- **雾**：与 Main 相同的 Exponential Squared（打包保留同一套雾 shader 变体），密度 0.0045。雾色取当前天空的地平线颜色：`MenuSkyHorizon` 是 Unity 内置程序化天空散射公式的 C# 移植，按当前天空材质与太阳方向计算约 1° 仰角处的颜色并环绕取平均，再向白天（暖绿蓝）或夜晚（深蓝）色调混合（`fogTintBlend` 白天 0.2、夜晚 0.7），远山与天空衔接处没有灰带。Ending A 自由游玩时雾色交还 Main 的 SkyController。`MenuAtmosphere` 的 Inspector 菜单 **Preview Fog → On / Off** 可在编辑态预览（仅在渲染期间临时生效，不写入任何场景设置；需在 Scene 视图效果菜单中开启 Fog）。
- **夜间环境光**：Menu 场景自身的平面环境光在夜间压暗到 `nightAmbient`，只在运行时修改 Menu 场景，离开时恢复。
- **粒子**：白天的蒲公英种子（≤ 40）与夜晚的萤火虫（≤ 30），按夜晚程度交叉。
- **环境声**：白天风 + 鸟、夜晚风 + 蟋蟀，12 秒无缝循环的程序生成占位音，路由到 HouseMixer/Ambience；可在 `ambienceDay` / `ambienceNight` 替换。

## Revealed 细节

全部由 `MenuController.SetTitleMode` 驱动（`MenuRevealedProps` 位于 Farm Stand）：

| Initial | Revealed |
| --- | --- |
| 标题 Sunshine Farm，副标题 a cozy farm life sim，项目标签 CS 417 Project | 第一行：原标题位置留下被擦掉的 Sunshine Farm（淡灰色、不透明度 35%，横向擦痕）；第二行：FarmSide，原标题 1.32 倍大；第三行：小号 A Tribute to MiSide；项目标签隐藏。会话 M-2 起 FarmSide 默认是糖果风（Fredoka Expanded Bold，粉色渐变 #FF9AD0 → #FF3D8F + 白描边 + 深粉阴影，3 颗星光；Sunshine Farm 上多一道粉笔斜线）；没跑 `Build Fredoka Title Font` 时回退为暖黄色粉笔 #FFE08A |
| Start | Restart；已解锁时番茄篮上的 "Fresh today" 价签换成 Farm Life 小木牌 |
| 一只茶杯 | 第二只茶杯 |
| 五只童谣涂鸦 | 猫旁多一朵小花，羊被粉笔圈起来 |

三行的布局（招牌坐标，单位 m；**M7 初版数值，会话 M-2 起行距改按字体行高计算：下移 = (上一行行高 + 本行行高)/2 + 0.008，跑 Builder 时打印到 Console，且 Builder 写过一次就保留手调值**）：擦痕行中心 y 0.175；FarmSide 下移 0.125 到 0.05；致敬行再下移 0.10 到 −0.05。Start Status 移到 −0.115，下方是三只动物涂鸦（顶边约 −0.125），致敬行距招牌下沿约 0.25 m。招牌随身高整体移动，三行之间的关系不变；Validate 会量出每行的实际宽高，检查三行之间、与涂鸦和 Start Status 不重叠、与招牌下沿的净空，并分别从站姿和坐姿视点检查是否被台面道具或木牌挡住。颜色、倍率和字号在 MenuConfig：`revealedTitleColor`、`revealedTitleScale`、`revealedSubtitleSize`、`erasedTitleColor`。

`MenuController` 的 **Preview Revealed Props → Initial / Revealed** 在编辑态也可用（一步 Undo），Revealed 会同时显示 Farm Life 小木牌。保存场景前请切回 Initial；Validate 会提示以 Revealed 状态保存的道具。生成器每次运行都会把它们重置为 Initial。

## 夜间可读性

- 招牌板面、粉笔字、Settings / Credits UI 和木牌材质均为 Unlit，夜间对比度不变（木牌在 Phase 2 由 Simple Lit 改为 Unlit）。
- 栗子：`MenuKuriLook` 让菜单实例的渲染器使用自定义环境光（`LightProbeUsage.CustomProvided`）：场景环境光加上 `kuriNightFill × 夜晚程度`。仍走 MToon 的正常贴图光照，不增加光源，不改 VRM 资源。Validate 报告估算脸部亮度（sRGB）：白天约 0.80，夜晚无补光约 0.34，有补光约 0.46（目标 ≥ 0.40）。

## MenuConfig 新参数

| 分组 | 参数 | 默认 | 说明 |
| --- | --- | --- | --- |
| Titles | `initialTitle` / `initialSubtitle` / `initialProjectLabel` | Sunshine Farm / a cozy farm life sim / CS 417 Project | 生成器只替换仍为旧默认值的文本 |
| | `revealedTitleColor` / `revealedTitleScale` / `revealedSubtitleSize` | #FFE08A / 1.32 / 0.36 | Revealed 的 FarmSide 与致敬行（`revealedTitleColor` 仅在非糖果回退时生效；糖果渐变见 `revealedGradientTop` / `revealedGradientBottom`，M-2） |
| | `erasedTitleColor` | (0.80, 0.80, 0.76, 0.35) | 被擦掉的 Sunshine Farm（alpha 为不透明度） |
| V0.2 Menu lines（S6） | `speakHoverLines` / `firstWelcome` / `farewell` / `settingsHint` / `creditsFirst` / `creditsCleared` / `quitFirst` / `quitCleared` | 关 / 空（保留旧句，M01–M03 为候选）/ M04 / M05 / M06 / M07–M08 / M09–M11 / M12–M13 | 新字段，旧 `MenuConfig.asset` 读代码默认值；`endingAWelcome` 默认改为 M14、M15（旧资产保持原三句）|
| Button Performances | `revealed.farmLife` | Calm 0.62，"[joy]The whole farm is yours! [shy]...Well, ours. [fun]Hehe~"（后备文本，正文在 menu.story） | Farm Life 小木牌的悬停反应；`initial.farmLife` 留空（无反应） |
| M7 Farm Stand | `standPosition` | (0, 0, 0) | Farm Stand 根节点，弧心＝出生点 |
| | `counterRadii` / `counterHalfAngle` / `counterThickness` | (0.53, 1.03) / 60° / 0.05 | 弧形台面（原 56° 的配置会被迁移） |
| | `farmLifeAngle` / `farmLifeSignSize` / `basketRadius` | −51.5° / (0.16, 0.10) / 0.66 m | 番茄篮与 Farm Life 小木牌 |
| | `crateArcRadius` / `crateSlotDegrees` | 0.55 m / 21° | 木牌所在弧与槽位间隔 |
| | `crateSize` / `crateSignSize` / `crateSignTilt` | (0.20, 0.12, 0.16) / (0.20, 0.11) / 20° | 木箱与木牌 |
| | `signboardPosition` / `signboardSize` / `signboardFrame` | (−0.12, —, 1.12) / (1.00, 0.74) / 0.04 | 招牌（高度由身高适配决定） |
| | `standKuriPosition` | (0.74, 0, 1.16) | 店主站位，朝向沿用 `kuriYawOffset` |
| | `signHoverOffset` / `signPressedOffset` | (0, 0.012, −0.004) / (0, −0.006, 0.006) | 悬停抬起、按下下沉 |
| | `standWood`、`signWood*`、`signHighlight`、`signInk` | — | 颜色 |
| M7 Height Fit | `fitDesignEyeHeight` | 1.65 | 生成布局对应的眼高 |
| | `fitCounterBelowEye` / `fitCounterRange` | 0.45 / (0.80, 1.15) | 台面公式 |
| | `fitSignAboveEye` / `fitSignClearance` | 0.10 / 0.30 | 招牌公式与坐姿净空 |
| | `fitStableSeconds` / `fitStableTolerance` / `fitBlendSeconds` | 1 / 0.03 / 0.5 | 稳定判定与过渡 |
| | `fitTrackedEyeRange` | (0.9, 2.3) | 有效头显高度 |
| M7 Art | `chalkFont` / `buttonPressClip` | 空 | 留空使用生成的静态粉笔字体与占位音 |
| | `counterPrefab` / `cratePrefab` / `teacupPrefab` | 空 | 美术覆盖槽，填入即替换程序生成的网格 |
| M7 Meadow | `boundaryDip` / `meadowDescent` / `meadowRolling` / `meadowFarHills` / `meadowHorizon` | 0.15 / 22 / 3 / 28 / 420 | 地形 |
| | `meadowTint` / `meadowFarColor` / `meadowFarBlend` / `meadowFarSaturation` | — / (0.40, 0.58, 0.22) / (12, 80) / 0.35 | 地面近远颜色 |
| M7 Grass and Flowers | `grassRadius` / `grassDensity` / `grassMaxClumps` | 12 m / 5 /m² / 2200 | 每丛 18 个三角形 |
| | `grassHeight` / `boundaryGrassBoost` / `wildflowerCount` | (0.22, 0.38) / 1.1 / 360 | |
| | `grassBase` / `grassTip` / `windDirection` / `windStrength` / `windSpeed` | — | 颜色与风 |
| M7 Landmarks | `treePlacement` / `windmillPlacement` / `manorPlacement` | (−58, 8.5) / (53, 70) / (−42, 165) | 极坐标（度，米） |
| | `roadPoints` / `roadWidth` | 10 个点 / 1.3 m | 土路 |
| | `treePrefab` / `windmillPrefab` / `manorPrefab` | 空 | 美术覆盖槽；风车 Prefab 中名为 `Blades` 的子物体会旋转；秋千与窗灯保持可手动移动 |
| M7 Atmosphere | `fogDensity` | 0.0045 | Exponential Squared |
| | `fogDayTint` / `fogNightTint` / `fogTintBlend` | 暖绿蓝 / 深蓝 / (0.2, 0.7) | 雾色向色调的混合 |
| | `nightAmbient` / `nightThreshold` / `windowGlow` | (0.26, 0.29, 0.40) / 0.35 / 暖橙 | 夜间 |
| | `kuriNightFill` | (0.42, 0.40, 0.40) | 只给菜单栗子的夜间补光 |
| | `dandelionMax` / `fireflyMax` | 40 / 30 | 粒子上限 |
| | `ambienceDay` / `ambienceNight` / `ambienceVolume` | 空 / 空 / 0.55 | 环境声 |
| Dialogue | `subtitleHeight` | 1.65 | 原 0.9 |

## 生成器与幂等

- 命令：**FarmSide → Tools → Build → Menu Scene (M7 Revamp)**。需先用 Open Menu Scenes 打开场景（未打开时会自动以 Additive 打开）。一步 Undo；不自动保存。
- 生成的节点带 `MenuM7Part`（id），重复执行按 id 原地更新。首次迁移后保留 Transform 的对象：Farm Stand、Signboard、Kuri、各段文字、按钮、孤树、风车、庄园、秋千、庄园窗灯。其余（台面、木箱、立柱、遮阳棚、Sign Face、地面、土路、草、粒子、环境声）每次按配置重新生成。移动 Signboard 后重跑，立柱、遮阳棚和文字会跟上。
- 生成的资源在 `Assets/Shicheng/Menu/Generated/M7/`（Textures、Materials、Meshes、Fonts、Audio）。网格每次原地覆盖（GUID 不变）。贴图、字体、音频只在缺失时生成，可以直接替换同名文件；删除后重跑即可重新生成。材质只创建一次，之后只补空贴图；例外是 `M7_Meadow` 的远景参数和 `M7_MeadowGrass` 的颜色，每次从 MenuConfig 同步。
- 不再保存的运行时对象：草和花的实例、MToon 实例材质、Kuri 的补光 property block。
- Validate 报告（构建结束时自动打印，或 **FarmSide → Tools → Validation → Menu Scene (M7)**）：
  - 引用完整性；
  - 按钮命令表（7 个 Command 各恰好一个）；
  - Home 页渲染预算（Kuri 单列，草按最坏情况）；
  - 字幕与遮阳棚净空（站姿、坐姿）；
  - 庄园、风车的方位、角大小与遮挡（站姿、坐姿）；
  - 栗子夜间亮度估算；
  - 是否以 Revealed 状态保存。
- EditMode 测试：`Assets/Shicheng/Menu/Editor/Tests/`（MenuM7Tests、MenuM7EnvironmentTests、MenuM7RevealedTests），在 Test Runner → EditMode 运行。

## 性能预算

硬性预算：菜单 draw calls ≤ 150、三角形 ≤ 150k；除 Main 的实时阴影光源外不加光源；不新增后处理；不用烘焙光照。材质均为 URP Unlit / Simple Lit / Particles Unlit 或自写 URP shader（`FarmSide/MenuGrass`、`FarmSide/MenuMeadow`，均支持 Single Pass Instanced）。

| 部分 | Draw calls（估算） | 三角形（估算） |
| --- | --- | --- |
| Kuri（23 个子网格，MToon 描边关） | 23 + 阴影 23 | 41,148 |
| 小摊、木箱、招牌、文字、木牌 | ~25 + 阴影 ~4 | ~12k |
| 地面、土路、孤树与秋千、风车、庄园、窗灯 | ~9 + 阴影 2 | ~8k |
| 草与野花（最坏情况全部扇区） | ~11 | ~45k |
| 粒子（白天或夜晚其一可见）、天空、字幕 | ~5 | — |
| **合计** | **~100** | **~106k** |

静态批处理会在打包时合并孤树、风车塔身和庄园（同一材质），实际 draw call 更低。Settings 页隐藏 Home 时另有约 10 个 UI 批次。

**Quest 实测**（待填写）：

| 场景 | Draw calls | 三角形 | 帧时间 | 备注 |
| --- | --- | --- | --- | --- |
| Home 白天 | | | | |
| Home 夜晚 | | | | |
| Settings | | | | |
| Revealed + Farm Life | | | | |

## M7 验收清单

**Editor（XR Device Simulator）**

1. 运行 M7 生成器两次：第二次无重复节点，报告一致；Ctrl+Z 一步撤回整次升级。Test Runner 中 EditMode 测试全部通过。
2. 四个木牌（Start、Settings、Credits、Quit）：分别用射线（G 握键）和近距离 Poke 触发；悬停时木牌抬起、出现暖色描边，按下下沉并有木头声；防抖有效。
3. 悬停四个木牌时栗子的表情与视线反应（Initial、Revealed 各一轮），持续悬停 2.2 秒后的台词。
4. Settings：Music、SFX、Ambience、Master、Plain Font、Text Size、Player Height、High Contrast、Back 每一项（按 [Editor 验证](#editor-验证流程回归) 第 4 条）。
5. Credits：Initial 手动（Sunshine Farm 标题）、Revealed 手动（FarmSide + 致敬）、Ending A 自动（Preview Credits/Ending A Auto），Pause / Resume、Back / Skip 挂牌。
6. Start 进入农场；Revealed 下 Restart 进入农场；Preview Ending A Return 的三句祝贺与自动 Credits；Ending A 自由游玩时不能穿过小摊，边界处地面下沉、草变高。
7. `Simulate Unlocked Menu` 后番茄篮上的价签换成 Farm Life 小木牌，四个木箱位置不变；原地伸手能 Poke 到它，射线也能选中；悬停时栗子说 "The whole farm is yours! …Well, ours. Hehe~"；按下进入无主线农场。
8. `Preview Revealed Props`：第一行是淡灰色的 Sunshine Farm 擦痕，第二行是更大的 FarmSide（糖果粉色渐变；回退时为暖黄色），第三行是小号 A Tribute to MiSide，三行不重叠；第二只茶杯、猫旁小花、被圈起来的羊、Farm Life 小木牌出现；切回 Initial 后全部复原。白天和夜晚各看一次 FarmSide 的清晰度。
9. `Preview Height`：坐姿 1.20 时台面 0.80、招牌底边高于台面 0.30；Settings 中调 Player Height，回到 Home 约 1 秒后小摊跟随。
10. `Preview Sky` 四个时间：远山与天空交接处无灰带，远处草甸不发灰；夜晚庄园窗灯亮起、萤火虫出现、环境声换成蟋蟀；栗子脸部可辨。`Preview Fog` 在编辑态预览雾色。

**Quest**

1. 站姿、坐姿各一次：原地伸手能 Poke 到全部木牌（含 Revealed 时番茄篮上的 Farm Life 小木牌）；招牌文字清晰，Revealed 三行标题不重叠、不被台面挡住；字幕不被台面或遮阳棚挡住。
2. 双手分别用射线操作四个木牌与 Settings 全部控件（包含拖动时射线移出滑条再移回）。
3. 轻微左转约 40° 能看出山谷里是一座房子；夜间窗灯可见；右转能看到风车转动，左侧孤树秋千在摆。
4. Start、Restart、Ending A 返回、Farm Life 各走一遍（依赖 Day 1 点位与 Build Profile）。
5. 夜晚（或改设备时间）检查天空、雾、萤火虫、庄园窗灯、栗子亮度与 Settings 可读性。
6. 用 OVR Metrics Tool / RenderDoc 记录上表的 draw calls、三角形与帧时间，填入实测表。
