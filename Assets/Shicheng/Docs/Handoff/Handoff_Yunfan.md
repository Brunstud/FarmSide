# 给 Yunfan 的对接清单 R3（待扩充）

状态：**草稿，尚未发给 Yunfan**。R2 清单已完成并归档到 [../_Archive/Handoff_R2/Handoff_Yunfan.md](../_Archive/Handoff_R2/Handoff_Yunfan.md)；她的 R2 回传见 [../_Archive/Handoff_R2/Return_R2_Yunfan.md](../_Archive/Handoff_R2/Return_R2_Yunfan.md)。
本文件只放**新增**任务，已完成的不再重复。条目由 Shicheng 陆续补充；发出前再整理成最终版。
回传：复制 Handoff_Return_Template.md，填好命名 **`Return_R3_Yunfan.md`**，放 `Docs/Handoff/`，然后通知 Shicheng。

## A. 新任务

### a) 去掉书房 `Reveal` 里的背景音乐（P0）

- **现象**：Play 时一直有一首循环的背景声，不是八音盒也不是我们放的。来源是 `Indoor_Root/House/Study/Reveal/MusicCalm`（`music_calm`，循环、Play On Awake、2D、音量 0.3），以及同级的 `MusicTense`（`music_tense`，音量 0，也在播）。
- **为什么要去掉**：游戏的背景音乐统一由 Shicheng 这边的音乐系统控制，Day 2 深夜调查有自己的曲子；你的这两首会一开场就响，打开保险箱后还会渐变成 `music_tense`，和我们的音乐叠在一起。
- **做法**：
  1. `MusicCalm`、`MusicTense` 两个 AudioSource 都关掉 Play On Awake，不要让它们响。
  2. **不要只把这两个对象删掉**：`Reveal.cs` 的 `Run()` 里直接用了 `calm.volume`、`tense.volume`，没有判空；对象被删后，打开保险箱时会抛空引用，后面的**灯光闪烁、暗门松动（`KeyLock.Release`）、`anomaly:conspiracy_revealed` 信号**都不会执行。请二选一：
     - 保留这两个 AudioSource，只关 Play On Awake，并把 `Reveal` 的 `musicVolume` 设为 0；或
     - 删掉对象，同时在 `Reveal.cs` 里给 `calm`、`tense` 加判空，渐变那几行跳过。
  3. `Reveal` 的其余行为（灯光闪烁、暗门松动、提示文字、`anomaly:conspiracy_revealed`）**保持不变**。
  4. 重新生成书房 prefab，保存 `Yunfan_Indoor`。
- **验收**：Play 进来时书房没有任何循环背景声；Day 2 深夜打开保险箱后，灯光照常闪烁、暗门照常松动、`[Event] anomaly:conspiracy_revealed` 照常出现，没有 NullReference。
- **回传**：写明用了哪种做法。
- **优先级**：P0

### b) 书房书架暗门：去掉 NavMeshModifier，重烘（P0）

- **现象**：厨房一侧到书房的暗门（书架门 `Study/SecretDoor`）上仍然有一个 `NavMeshModifier`，Shicheng 这边要把它去掉。
- **做法**：
  1. 把 `Study/SecretDoor` 上的 `NavMeshModifier` 去掉（它自己和子物体上的都查一遍，有就去掉）。
  2. **要在生成脚本里去掉，不要只在 prefab 上手删**：这些房间 prefab 是 Builder 生成的，`BuildKit.Finish()` 会给**所有带 Rigidbody 的物体**自动加一个 `NavMeshModifier`（`ignoreFromBuild`），暗门有 Rigidbody，所以每次重新生成都会加回来。给暗门做一个例外（比如 `Finish()` 里跳过 `SecretDoor`），然后重新生成书房 prefab。
  3. **重新烘焙 NavMesh**。其它不用动。
- **验收**：`SecretDoor` 上没有 `NavMeshModifier`；重烘后重新生成不会又加回来。
- **回传**：写明改在哪里；顺手写一下去掉后，厨房一侧 (6.65, 0, -0.7) 到书房一侧 (6.65, 0, 0.8) 的 `NavMesh.CalculatePath` 结果（PathComplete 与否）。
- **优先级**：P0

**11 月 26 日更新 b 的实施口径。** 以下永久切面和路径验收优先，保留上面的原提案供追溯。 R2 d 回传的 1.50 m 直达路线正好穿过玩家捷径。当前 `Assets/Yunfan/Prefabs/Props/SecretDoor.prefab` 根仍有 `m_IgnoreFromBuild: 1`。请在 `Assets/Yunfan/Editor/StudyBuilder.cs` 的书柜生成源或 `Assets/Yunfan/Prefabs/House.prefab` 的静态导航几何设置永久 NPC 禁行切面，持久化到正式 `Assets/Yunfan/Prefabs/House_NavMesh.asset`。在 Yunfan_Indoor 的 `Indoor_Root/House/Study/SecretDoor` 关闭、Reveal 开门、手动打开三种状态，检查厨房灶台与 study_room 双向完整 corners。验收需要 PathComplete、实际经过 StudyDoor 且不穿暗门。保留玩家传送、Reveal、钥匙和开关暗门能力。回传 Builder、烘焙提交、六条路径与玩家穿越录像。Shicheng 的运行时拒绝和备用路线依赖正式书房门可走。

### c) 客厅收音机、壁炉、蜡烛的声音：交给 Shicheng 控制（P0）

- **现象**：Day 2 晚上客厅谈话是全游戏的高潮，现在同时有壁炉燃烧声、蜡烛燃烧声、你做的收音机播放的音乐，再叠上我们这边这一场的专属 BGM，非常嘈杂，听起来像有好几首曲子。
- **我们的方案**：这一场的音乐统一由 Shicheng 的音乐系统播放，只留一首。收音机这一晚不能再自己出声；壁炉、蜡烛的环境声谈话期间要压低。以后玩家自己再打开收音机时，仍然用你的音乐。
- **要你做的**：
  1. 收音机的 AudioSource：关掉 Play On Awake，**不能自动播放**，只有玩家主动打开收音机才播。
  2. 把下面这些**路径和对象名**回传给我（我要在运行时压低它们的音量，不会改你的场景）：收音机的 AudioSource、壁炉的 AudioSource、蜡烛的 AudioSource（有几个列几个，写 Hierarchy 完整路径和各自当前音量）。
  3. 收音机被玩家打开、关闭时，有没有发信号？有的话写出信号名；没有就加 `radio:on`、`radio:off` 两个（不要求别的行为变化）。
  4. 收音机里的曲目目前有几首、各是什么，写一下。
- **验收**：Play 进客厅，不碰收音机时没有任何音乐；壁炉、蜡烛声保留，但路径已回传；玩家手动打开收音机能正常放。
- **回传**：写路径、信号名、曲目列表。
- **优先级**：P0

### d) 书房桌面 Collider 没盖住桌面，三本书沉到桌子里（P1）

- **现象**：书房桌子上的三本书，进书房后会沉进桌面，从外面看不见。原因应该是书房桌子的 Collider 没有包住桌面（桌面比 Collider 高，或 Collider 偏薄偏低），书本的刚体穿过去掉进桌子里。
- **做法**：
  1. 把书房桌子的 Collider 调整到完整覆盖桌面，顶面和桌面一致；必要时加一个薄的 Box Collider 专门做桌面。
  2. 三本书的初始高度略高于桌面（约 1–2 cm），避免出生时就穿插。
  3. 在**生成脚本里**改，不要只手改 prefab；改完重新生成书房 prefab。
- **验收**：进书房后三本书稳稳停在桌面上，从外面看得见；不会再下沉。
- **回传**：写改在哪里，并写一下三本书最终的世界坐标。
- **优先级**：P1


### e) 正门门廊与室内门实体净空（正门 P0，卧室和书房 P1）

- 场景均为 Yunfan_Indoor，路径分别为 `Indoor_Root/House/Exterior/FrontDoor`、`Indoor_Root/House/Bedroom/BedroomDoor`、`Indoor_Root/House/Study/StudyDoor`。源为 `Assets/Yunfan/Prefabs/Props/{FrontDoor,BedroomDoor,StudyDoor}.prefab`，对应 `Assets/Yunfan/Editor/{HouseExteriorBuilder,BedroomBuilder,StudyBuilder}.cs`。门廊见 `Assets/Yunfan/Prefabs/House.prefab`，正规烘焙见 `Assets/Yunfan/Prefabs/House_NavMesh.asset`。
- 三扇门净宽约 1.2 m，书房把手有实体盒。正门内端距门面 0.28 m，书房室内侧中心线采样未通过。请在正式三场景双向从门前走入，分别加入半开、抓持、拉出椅子、玩家跟随四个条件，标出最窄截面与碰撞层级。若证实有碰撞或网格问题，再在相应生成源调整门扇止点、家具或平台。避免对成功验证过的椅子重复改造。
- 验收看实际栗子胶囊及把手的净空、地板连续、门完全离开后才关。书房玩家 KeyLock、DoorKnock、StudyEntryBlocker 与 XR 推拉均须工作。回传两侧落脚坐标、路径、阻挡体和视频。Shicheng 用结果调整点位；前门室外端与 Zijian 对照同测。

### f) 地窖楼梯双向净空与固定开向（P1，续 R2 a）

- R2 已装 sensor，无须再挂。Yunfan_Indoor 的 `Indoor_Root/House/Cellar/CellarHatch` 使用局部 -Z 铰链、0–90° 限位、目标 88°；Slab、RingCollider、FixedBoards 和下坡共同限制头部空间。具体源为 `Assets/Yunfan/Editor/CellarBuilder.cs` 的 BuildHatch、`Assets/Yunfan/Prefabs/Props/CellarHatch.prefab`、`Assets/Yunfan/Prefabs/Cellar.prefab`。
- 共享 sensor 新增 SwingDirection。验证本地正角确实向上后，在 Builder 配 Positive，重建源 prefab。用顶平台和底平台双向走，另测同 XZ 楼上平走与楼下经过、半开、抓住拉环、放手。探测上缘和固定板下方的 1.70 m 身体。仅在坡面确有断裂时改 House 坡体并重烘室内网格。
- 验收为不下翻、不穿头、不悬浮、离开后关盖，玩家抓持、D3 可见时走楼梯与 Ending B 均可用。回传实际签名角、限位、最小头空、双向 corners 与视频；Shicheng 的三维门控读取传感器实角并逐步扫掠，不需要地窖 Link。
