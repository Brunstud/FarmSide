# 给 Zijian 的对接清单 R2（室外）

2026-11-25 · 只含本批**新增**任务。R1 已完成，不再要求。
约定：`GameEvents.Raise("名字")`，区分大小写，只在动作**成功**时发；Play 后 Console 能看到 `[Event] <名字>`。
回传：复制 Handoff_Return_Template.md，填好命名 **`Return_R2_Zijian.md`**，放 `Docs/Handoff/`，然后通知 Shicheng。

## A. 新任务

### a) 木头与石头信号（P1）

- **目的**：Day 1 任务板有 `wood 0/5`、`stone 0/3`，需要你的事件计数。
- **做法**：
  - 木头：`FarmCareSite.HarvestLog` 成功、与 `farm.CollectWood()` 同一时刻，`GameEvents.Raise("collected:wood")`，**每根一条**。
  - 石头：石头 `Kind.Rock` 分支里 `remaining--` 成功、与 `farm.CollectStone()` 同一时刻，`GameEvents.Raise("mined:stone")`，**每块一条**。
  - 库存不用管。任务板按"收到 1 条 +1"计数，不看库存。只需保证每天可拿的木头 ≥ 5、石头 ≥ 3。
- **信号**：`collected:wood`、`mined:stone`，均可重复。
- **验收**：每收一根木头 / 每挖一块石头，Console 出现一条 `[Event]`。
- **优先级**：P1

### b) 两只小羊的对象命名（P1）

- **做法**：场景里两只羊分别命名为 **`Sheep_Clover`** 和 **`Sheep_Mallow`**（逐字，大小写敏感）。固定、不要运行时改名。
- **信号**：无。喂 / 照料继续用 `fed:sheep`、`milked:cow`、`sheared:sheep`。
- **验收**：Hierarchy 里能按这两个名字找到唯一对象；回传里写层级路径。
- **优先级**：P1

### c) 羊圈 / 牛圈导航不通（P0，必须排查并回传）

- **现象**：把导航点定在羊圈 / 牛圈里面时，点会失效，角色（和 NPC）找不到路。
- **可能原因**（我们无法在 Unity 里验证，只从代码推断，请按顺序查）：
  1. **圈门是实心挡板**：`OutdoorStructureBuilder.cs` 里 `Open Paddock Gate` 是一个 Box（约 2.4 × 1.1 × 0.12 m，位于 x≈4.2、z≈23.4），和 `Animal Yard Entrance` 锚点（3, 0, 22）都在入口缺口附近。若挡板参与烘焙，入口会被切断。
  2. **圈内地面不在烘焙范围**：`Animal Area` 的地面是否标为 Humanoid、是否被某个 `NavMeshModifier` 标成 Not Walkable 或 Area 错误（看 `OutdoorNavMeshSetup` 的 Modifier 逻辑）。
  3. **动物的碰撞体**：羊 / 牛身上的碰撞体若参与烘焙，或动物带 `NavMeshObstacle`（carving），移动时会让点临时失效。代码里我们没有给动物加 `NavMeshObstacle`，但请在 Inspector 里确认。
  4. **点贴着栅栏**：采样半径太小，点落在栅栏或门柱上会被判无效。
- **请你做**：
  - Scene 视图打开 AI → Navigation，看圈内是否有可走面。没有就是烘焙问题（1 / 2）。
  - 选中羊圈地面，检查 `NavMeshModifier`（Area）与碰撞体设置；选中 `Open Paddock Gate`，检查是否参与烘焙或有 `NavMeshModifier`。
  - 选中两只动物，确认没有 `NavMeshObstacle`。
  - 把圈门改成**不挡路**（挡板不参与烘焙，或改成开着的门、不加阻挡碰撞），然后**重烘焙**。
  - 回传：圈内是否有可走面、你改了哪个组件、重烘后 `farm_field` 与羊圈中心、牛圈中心的 `NavMesh.SamplePosition` 结果。
- **验收**：点定在羊圈中心和牛圈中心，角色都能走到；动物移动时点不失效。
- **优先级**：P0

### d) 删除你场景里的 XR Origin（P0）

- **现象 / 原因**：整个游戏只允许有**一个** XR Origin、一个 AudioListener、一个 EventSystem，全部在 `Main` 场景里（`Zijian_Outdoor` 是叠加加载进来的）。你的场景里如果还带着自己的 XR Origin（测试用），叠加后会出现两套相机/手柄，输入、传送和定位都会错。
- **做法**：打开 `Zijian_Outdoor.unity`，删掉场景里的 `XR Origin`（整个对象，含 Camera / 控制器子物体）；同时删掉多余的 `AudioListener` 和 `EventSystem`（如果有）。想单独测试就用你自己的 `Sandbox` 场景，别放在正式场景里。
- **验收**：Open All Scenes 后 Hierarchy 里只剩 Main 的那一个 XR Origin / AudioListener / EventSystem；Play 后手柄、传送、走路正常；Console 无 "There are 2 audio listeners"。
- **回传**：写明删掉了哪些对象；删之后场景里原先挂在 XR Origin 下的东西（如果有）放到了哪里。
- **优先级**：P0

### e) 菜篮取菜 Bug（P0）

- **现象**：菜篮可以把菜装进去，但装进去之后取不出来。菜篮拿到厨房后，无法从中取出菜。
- 这是一个已确认的 bug，本条只陈述现象，修复方式由你们决定。
- **回传**：写明你们的修复方式，以及修好后的验收结果（装入、取出、拿到厨房都正常）。
- **优先级**：P0

## B. R1 遗留

无。`gate_open:front`、农田 NavMesh、`OldDoorKeyPedestal` / `OldDoorKeySpot` 已回传，不再列。
