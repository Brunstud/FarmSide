# 给 Zijian 的对接清单 R2（室外）

2026-11-25 · 只含本批**新增**任务。R1 已完成，不再要求。
约定：`GameEvents.Raise("名字")`，区分大小写，只在动作**成功**时发；Play 后 Console 能看到 `[Event] <名字>`。
回传：复制 Handoff_Return_Template.md，填好命名 **`Return_R2_Zijian.md`**，放 `Docs/Handoff/`，然后通知 Shicheng。

## 建议顺序

1. **先做 P0**：c) 圈内导航、d) 删除 XR Origin、e) 菜篮取菜 bug、f) Sora 主墓与花环。
2. **再做 P1**：a) 木头石头信号、b) 羊的命名、g) 纸条（N03、N08 先做，墓旁小纸条和羊圈栅栏最后）。
3. 每做完一项就在 `Return_R2_Zijian.md` 里记一行，不用等全部做完再回传。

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

### f) Sora 主墓与蓝白花环（P0）

- **目的**：墓地里的 Sora 墓要成为**视觉主墓**，让玩家一眼看出这是被长期照料的那一座。参考图在 `Docs/Handoff/Reference/`（`Kuri_FlowerCrown_Original.png` 与 `_Detail.png`，是栗子观星服上的花冠，只作配色和形态参照）。
- **做法**：
  1. 现有"Sora 花坡墓"原位升级，**不是新增第五块墓**；家族 2 块、前三任 3 块的数量与摆放不变，死亡后动态生成新墓碑的逻辑和位置不能受影响（新墓不能刷到它上面）。
  2. 墓碑比其它旧墓**更精致**：石材细、边缘有自然磨损和维护痕迹；正面刻 `Sora`，VR 里 1.5–2 m 外清楚可辨。**只刻名字**，不要生卒年、死因、"第四任"之类的字。
  3. 做一个**蓝白花环**挂在碑顶或放在碑前：淡蓝和白色的小花、细长的金黄枝叶，局部有蓝色垂下的花穗；比例适合墓碑，**不能盖住 `Sora` 字样**，不要做成夸张的大型纪念物，也不要有恐怖祭品的感觉。
  4. 石基旁有一圈**被照顾过的蓝白小花**。
  5. 墓前留一块**不小于 1.5 m 宽、平整、在 NavMesh 上**的空地（栗子要站在这里献花、说话）；墓不能挡住现有 `cemetery` 点的导航和玩家看向墓的视线。
  6. 墓碑做成独立对象 `Grave_Sora`（花环 `Wreath_Sora` 做它的子物体），独立 prefab 放 `Assets/Zijian/Prefabs/`，不要并进整张墓地 prefab。
- **验收**：Quest 里站在墓前 1.5 m 能读出 `Sora`，花环不挡字；其它墓和动态新墓照常出现。
- **回传**：`Grave_Sora` 的层级路径；墓前站位的世界坐标和碑面朝向（我据此摆 `grave_sora_focus` 点）。
- **优先级**：P0

### g) 室外可读小纸条（P1，墓旁与羊圈旧栅栏为 P2）

先读本文末尾的"可读小纸条通用要求"。**不要做**：观星草地的小星图、厨房的采购清单（已砍）。

| ID | 放哪里 | 英文（逐字） | 中文对照 | 优先级 |
|---|---|---|---|---|
| N03 | 羊圈饲料箱边的喂养记录牌 | Clover eats too quickly. Mallow hangs back. Make sure they both get enough. — Kuri | Clover 吃得太急，Mallow 总是躲在后面。记得让它们都吃够。——栗子 | P1 |
| N08 | 外侧循环迷宫里，玩家绕一圈回到原处后会路过的一条岔路边：一张破旧便条，不署名 | I followed the road out, but it brought me back. There must be another way. | 我沿着路往外走，却又回到了这里。一定还有别的路。 | P1 |
| N04 | Sora 墓旁、压在小花束下面的园艺签 | The same flowers, every spring. She always liked these. — Kuri | 每年春天都种同样的花。她一直很喜欢这些。——栗子 | P2 |
| A05 | 羊圈一侧已有栅栏中的一段 | （无文字，无交互） | 一段明显曾换过、颜色略新的木栏，不抢镜 | P2 |

- N08 要放在玩家**追逐中也能余光扫到、不用停下**的位置（岔路的壁龛、路边都行），不要直接标出旧钥匙在哪。
- N03 里的 Clover / Mallow 就是上面 b) 的两只羊。
- **回传**：每一项的层级路径；没做的写原因。

## 可读小纸条通用要求（下面所有"纸条 / 手记"都按这个）

- **全部可选**：不发信号、不加 wait、不挡主线、不做配音。玩家什么时候发现都行，**怎么读**（凑近看 / 拿起来 / 翻页）由你自己定，做成 VR 里顺手的方式；沿用你已经做过的纸条 / 书的读法，不要再做第二套。
- **英文逐字**用表里的原文（中文只是对照，不进游戏）。每张最多 2 行。字号以 Quest 里手持 0.4–0.5 m 能一眼读清为准，请戴上头显自己看一遍。
- 摆放：自然视线高度、不盖住已有的谜题物件；同一间房新增的单张纸条不超过 2 张。
- 死亡 / 读档 / 重新开始：物件不要复制；不需要记录"读过没"。
- 已经有的床头"不要喝茶"和农田"栗子喜欢汤"两张纸条**不要重复做**，原样保留。
- 这些纸条本身没有门禁：书房里的东西天然要到 Day 2 深夜拿到钥匙才进得去，不用你再加条件。

## B. R1 遗留

无。`gate_open:front`、农田 NavMesh、`OldDoorKeyPedestal` / `OldDoorKeySpot` 已回传，不再列。
