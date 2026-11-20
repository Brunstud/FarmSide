# FarmSide 正式剧情点位（M4.8）

**所有 FarmSide 剧情点位统一由 `Shicheng_NPC/StoryPoints` 管理。** 已有交互物和 Finale、Menu 的锚点继续由对应系统持有，本表记录它们的复用约定。剧情依据 [FarmSideNarrative.md](FarmSideNarrative.md) 和 [KuriCharacterBible.md](KuriCharacterBible.md)。后续实现 Day 1–3 前必须先阅读本页。

路径从 `Assets/Shicheng/Scenes/Shicheng_NPC.unity` 的 `StoryPoints` 根节点起算。`PlayerSpawns` 是玩家脚底与水平朝向，`NPCNavigation` 需要同 ID 的 `NPCPoint` 和可达 NavMesh，`StoryAnchors` 与 `EndingAnchors` 是提示或演出参照。后三者中只有 `NPCNavigation` 上挂 `NPCPoint`。Spawn、Anchor 和 NPC 导航点均由 `StoryPointPlacement.PointId` 标识。状态如下：

- **已摆放** 表示保存的场景里已有非零摆位。`Day1_PlayerSpawn` 和 `FarmLife_PlayerSpawn` 会在首次迁移时沿用已存位置并设为 Configured。`bed_side` 保留现有位置，需确认 NavMesh 和配置状态。
- **待生成及摆放** 表示本轮只提交了生成器。用户执行 **Setup Story Points** 后，这些点位进入 **已生成、未摆放** 状态，世界坐标为 `(0,0,0)`、世界旋转为零、局部 Scale 为 1。移动后手动确认。原点也可以是经确认的有效位置。
- **待设计** 表示仅有用途或接口约定，暂不生成。**复用** 表示由现有系统或交互物提供，具体可用性以表中注明的接线状态为准。

## Day 1

| Point ID | 层级路径 | 类型／使用者／NavMesh | 状态 | 剧情节点、现有引用与摆放约定 |
| --- | --- | --- | --- | --- |
| `Day1_PlayerSpawn` | `PlayerSpawns/Day1_PlayerSpawn` | Spawn／玩家／否 | 已摆放 | Menu Start／Restart 用 `MenuFarmSpawn` 定位。床边脚底、蓝轴为起床后朝向。 |
| `bed_side` | `NPCNavigation/bed_side` | 导航／栗子／是 | 已摆放，待确认 | 草案起床、整理与回屋终点。预留给未来 `intro_wake`。床旁留出玩家站位，别与玩家 Spawn 重叠。 |
| `farmhouse_door` | `NPCNavigation/farmhouse_door` | 导航／栗子／是 | 待生成及摆放 | 出门引导。Routine `field_round`、`night_return` 共用的通行点，放在门扇扫掠区外。门的交互由场景持有。 |
| `mirror_search` | `StoryAnchors/mirror_search` | Anchor／玩家提示／否 | 待生成及摆放 | 室内清扫时发现手镜的观察区域。手镜本体复用 `LivingRoom/HandMirror`，具体搜索摆位需对齐交互。暂无 Story／Event 绑定。 |
| `farm_field` | `NPCNavigation/farm_field` | 导航／栗子／是 | 待生成及摆放 | 第一天田里教学、第二天收成，Routine `field_round` 的农田站位。选田边可走地面，农具和作物保持自己的交互位置。 |
| `tea_table` | `StoryAnchors/tea_table` | Anchor／玩家与栗子／否 | 待生成及摆放 | 接水烧开后交杯的演出参照。按真实水壶、茶杯和托放面选点，具体摆台待确认。暂无运行引用。 |
| `cemetery` | `NPCNavigation/cemetery` | 导航／栗子／是 | 待生成及摆放 | 照料墓园的 Routine 目的地，也预留给第二天夜间离场。放在墓园可走区域，午夜采用同一目的地。 |
| `grave_memory` | `StoryAnchors/grave_memory` | Anchor／双方／否 | 待生成及摆放 | 墓园家人回忆的观察／面向参照。与 `cemetery` 的 NPC 到达站位分工，墓碑交互仍由场景持有。暂无运行引用。 |
| `stargazing` | `StoryAnchors/stargazing` | Anchor／双方／否 | 待生成及摆放 | 屋后观星的演出参照。确认视野和躺姿空间后摆放。暂无姿态或 Story 绑定。 |

## Day 2

| Point ID | 层级路径或现有对象 | 类型／使用者／NavMesh | 状态 | 剧情节点、现有引用与摆放约定 |
| --- | --- | --- | --- | --- |
| `Day2_WakeSpawn` | `PlayerSpawns/Day2_WakeSpawn` | Spawn／玩家／否 | 待生成及摆放 | 第二天醒来，脚底靠床边。暂无睡醒初始化引用。 |
| `sheep_pen` | `NPCNavigation/sheep_pen` | 导航／栗子／是 | 待生成及摆放 | 日程照顾羊群，在已有养殖区通道落点。牲畜的正式照料交互待接线。 |
| `kitchen_stove` | `NPCNavigation/kitchen_stove` | 导航／栗子／是 | 待生成及摆放 | Routine 烹饪及 `NpcStatsConfig.cookPoint`。与 `Kitchen/Stove` 对齐，保留玩家操作空间。 |
| `dining_table` | `NPCNavigation/dining_table` | 导航／栗子／是 | 待生成及摆放 | 双人用餐、Routine 和 `NpcStatsConfig.eatPoint`。使用餐桌旁可走位置，餐盘位置交给餐具交互。 |
| `fireplace` | `NPCNavigation/fireplace` | 导航／栗子／是 | 待生成及摆放 | 壁炉、喝茶与收音机谈话的站位。Routine `tea`／`rest` 共用，避开炉体及蜡烛。 |
| `midnight_cemetery` | `NPCNavigation/cemetery` | 复用导航／栗子／是 | 复用，待摆放 | 深夜离场采用同一墓园。未来若确认独立站位，再扩展目录。 |
| `fireplace_card` | `LivingRoom/MirrorNote` | 交互／玩家／否 | 复用 | 手镜照出的壁炉卡片。现有 `SecretPanel` 依赖 `task_done:clue_mirror_note`，剧情等待由后续接线。 |
| `red_book` | `LivingRoom/RedBook` | 交互／玩家／否 | 复用 | 书架抽书机关，引用原物件。 |
| `music_box`、`study_key` | `Bedroom/MusicBox` 及其钥匙交互 | 交互／玩家／否 | 复用，钥匙接线待核实 | 关八音盒后取得钥匙。复用机关和实际钥匙出现处，有需要时再加演出锚点。 |
| `study_room` | `NPCNavigation/study_room` | 导航／栗子／是 | 待生成及摆放 | 书房出口附近的发现／回屋演出参照，避开门扇。暂无 Story／Routine／Event 绑定。 |
| `old_photos`、`lifetime_contract` | `Study` 中的 `Photo` 与 `Contract_*` | 交互／玩家／否 | 复用 | 开保险箱后调查原道具。卧室躺下的重试入口待设计，沿用现有卧室交互而不把 `LyingViewpoint` 当脚底 Spawn。 |

## Day 3 与 Chase 1

| Point ID | 层级路径或现有对象 | 类型／使用者／NavMesh | 状态 | 剧情节点、现有引用与摆放约定 |
| --- | --- | --- | --- | --- |
| `Day3_WakeSpawn` | 未分配 | Spawn／玩家／否 | 待设计 | 大纲定义 Day 3 转自由时间，独立醒来转场未确定。 |
| `basement_entrance` | `NPCNavigation/basement_entrance` | 导航／栗子／是 | 待生成及摆放 | 调查地下室时的 NPC 站位，待接视线条件，靠近地下室通路但让出门口。 |
| `basement_fuse` | `Cellar/FuseBox`、`FuseSlot`，保险丝在 `Study` | 交互／玩家／否 | 复用 | 装保险丝推进线索，复用真实插槽与道具。正式主线接线待完成。 |
| `front_gate` | `NPCNavigation/front_gate` | 导航／栗子／是 | 待生成及摆放 | 正门警报时栗子可到达的门内侧站位，实际正门使用 `Zijian_Outdoor/Front Key Gate`。 |
| `front_gate_alarm` | `StoryAnchors/front_gate_alarm` | Anchor／警报演出／否 | 待生成及摆放 | 对齐正门报警来源，报警逻辑和事件待后续实现。 |
| `Chase1_Checkpoint` | `PlayerSpawns/Chase1_Checkpoint` | Spawn／玩家／否 | 待生成及摆放 | Chase 1 被抓后回到报警处，脚底避开门、碰撞体和重触发区。暂无检查点调用。 |
| `chase_gate` | 未分配 | 返回门／玩家／否 | 待设计 | 大纲要求迷宫绕回庄园另一扇门。具体门与钥匙拾取路线由场景所有者确认。 |
| `finale_old_door` | `Shicheng_Finale` 的入口门，`FinaleConfig` 门禁 | 交互／玩家／否 | 复用 | Chase 1 获得的钥匙对应地下室旧门。开门用现有 `EntryGate`，入口对齐和剧情接线继续沿用 Finale 合同。 |

## Finale 与 Farm Life

| Point ID | 层级路径或现有接口 | 类型／使用者／NavMesh | 状态 | 剧情节点、现有引用与摆放约定 |
| --- | --- | --- | --- | --- |
| `Finale_Checkpoint` | `Shicheng_Finale/…/EntrancePoint` | 锚点／玩家／否 | 复用 | `FinaleController` 捕获或重来时使用既有入口。黑暗房间的机器人路径使用 Finale 自己烘焙的 NavMesh。 |
| `ending_a_menu_return` | Menu 的 Main XR 出生姿态 | Spawn／玩家／否 | 复用接口 | `ExitDoor`／`ExitPoint` 是冷白出口，现有 `story:finale_escaped` 提供接线点。菜单由 `ReturnToMenu` 接管，信号到菜单的剧情衔接留给 M5。 |
| `ending_b_player_return` | Finale 的 `ending_return_spawn` | 既有 ID 合同／玩家／否 | 复用接口，摆位待确认 | `ReturnDoor` 是暖色入口。`FinaleController` 使用 `ending_return_spawn`，回退用 `ending_spawn`，手电用 `ending_flashlight`，再发 `story:finale_returned`。三个 ID 在当前序列化场景中均未找到具体摆位。 |
| `ending_b_kuri_wait` | `EndingAnchors/ending_b_kuri_wait` | Anchor／栗子／演出锚点无需 | 待生成及摆放 | 暖门返回后的栗子演出参照。配合玩家回归点手工确认视线和距离，暂无结局绑定。 |
| `ending_b_sealed_door` | 同 `finale_old_door` 的真实门 | 交互／玩家／否 | 复用 | 回头结局中封闭的是原地下室旧门，锁定规则留给 M5。 |
| `FarmLife_PlayerSpawn` | `PlayerSpawns/FarmLife_PlayerSpawn` | Spawn／玩家／否 | 已摆放，模式待接线 | 独立早晨出生的预留点。Sandbox 仍从 Main 调试姿态进入。农活邀请、昼夜循环和栗子日常可复用农田、农舍和养殖区站位。 |
| NPC 实际睡眠站位 | 未分配 | 导航／栗子／是 | 待设计 | 床侧的教学站位已经明确，栗子的专用睡位待确认。`NpcStatsConfig.sleepPoint` 为空，夜间休息在当前位置播放。 |

## Routine 草案与维护

`schedule.csv` 是当前通用自由日程草案。`routes.csv` 的 `field_round` 连接农舍门与农田，`night_return` 连接农舍门与床侧。`FarmNpcContent` 给 StoryGameplay 预留了成对的 `storySchedule`／`storyRoutes` 引用，留空时使用通用日程。待正式任务制作时可安排自己的时段或暂停 Routine；目前所有时刻仅服务日程演练。日程遇到缺失、未确认或未贴近 NavMesh 的导航点会跳过该站，每个 ID 每轮提示一次。在没有可用目的地时活动留在当前位置，Story > Reaction > Routine 的抢占语义继续有效。

1. 用 **FarmSide → Open All Scenes** 加载农场，再执行 **Tools → Build → NPC → Setup Story Points**。命令支持 Undo，补齐后标记场景 Dirty。确认并保存由用户操作。
2. 手动摆放后选中点位，执行 **Tools → Build → NPC → Confirm Selected Story Points**。再执行 **Tools → Validation → Story → Validate Story Points**，检查缺失、重复 ID、未确认点位、玩家出生重叠及从 NPC 起点是否有完整 NavMesh 路径。现有已摆放点位也应复核路径。
3. 后续先复用目录中的 ID。确实需要新点时，扩展 `StoryPointsSetup` 清单及本页，按用途归入正确父节点，由用户手动摆放及确认。所有剧情点位集中于 Shicheng_NPC，Indoor、Outdoor 保留实际交互物和地面。旧 `field_a`、`yard_a` 等 ID 已退出运行日程。
4. 新增 Story 或 Routine 引用前，检查使用者、脚底或交互面、朝向和点位间距。通过 Validation 下的 **Integration Check** 审核实际内容引用，再在 Unity 及 Quest 验证。现有剧情入口资源仍是 `Story/Data/Scripts/day1.story`。
