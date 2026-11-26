# 给 Yunfan 的对接清单 R2（室内）

2026-11-25 · 只含本批**新增**任务。R1 已完成，不再要求。
约定：信号 = `GameEvents.Raise("名字")`，区分大小写，只在动作**成功**时发；Play 后 Console 能看到 `[Event] <名字>`。
回传：复制 Handoff_Return_Template.md，填好命名 **`Return_R2_Yunfan.md`**，放 `Docs/Handoff/`，然后通知 Shicheng。没做的写"未做 + 原因"，不确定的写"不确定"。

## 建议顺序

1. **先做 P0**：a) 活板门、b) 三册书、c) 挂钟、d) 暗门可走、e) 座位位置、h) 椅子、i) 沙发、j) 独立 prefab、m) 书房遮挡检查。h) i) j) 会改房间结构，**建议先做 j)**，再做 h) i) e)，这样位置只回传一次。
2. **再做 P1**：f) 留声机、g) 敲门、k) 纸条与手记、l) 花冠。时间不够就留到下一轮，不影响主线。
3. 每做完一项就在 `Return_R2_Yunfan.md` 里记一行，不用等全部做完再回传。

## A. 新任务

### a) 地窖活板门感应器（P0，必做，不得跳过）
- **目的**：现在她**进不了地窖**（活板门没有感应器，她走到门前不会开）。这是阻断性问题。
- **做法**：给 `Indoor_Root/House/Cellar/StairCover/CellarHatch` 挂一个 `NPCDoorSensor`（`_Shared/Scripts/NPCDoorSensor.cs`，和另外三扇门做法相同）：
  1. `doorLeaf`：活板门本体（转动的那一块，轴心在合页上）。
  2. `hingeAxis`：填**合页轴在活板门局部坐标里的方向**（水平轴，不是默认的 `(0,1,0)`；对着合页看 HingeJoint 的 Axis，换算到局部空间）。
  3. `openAngle` 约 95–100，`range` 1.2（默认即可）。
- **已知风险**：`NPCDoorSensor.AwayAngle` 是按"水平距离"选开门方向的。活板门合页是水平轴，向上翻和向下翻算出的水平距离几乎一样，方向可能选错，活板门可能翻进地板。**先挂上，Play 测一次：**
  - 方向对：完成。
  - 方向错（翻进地板 / 翻向反面）：不要自己改 `_Shared`。回传里写清"方向错，现象是……"。我们已备好补丁草案，需要 `_Shared` 的负责人同意后再改 `NPCDoorSensor.cs`：
    ```csharp
    // NPCDoorSensor.cs: new field; AwayAngle() returns the fixed swing when it is set.
    [Tooltip("If non-zero, the leaf always swings toward this direction (leaf-parent space), ignoring the NPC side. Use for horizontal hinges such as hatches.")]
    public Vector3 fixedOpenDirection = Vector3.zero;
    ```
- **回传要写**：是否挂上、`doorLeaf` 与 `hingeAxis` 填的值、Play 结果（开的方向、是否穿地板）。
- **验收**：她走到活板门前能下到地窖；活板门开的方向正确、不穿进地板；`door_in` → 地窖地板 PathComplete。
- **优先级**：P0

### b) 书房三册书（P0）
- **目的**：书房里藏着一个完整寓言，玩家夜里读到后半段会发现真相。**非主线必读，不替换原红书谜题，不设任何门槛。**
- **做法**：三本可抓取的小书摆在书房。VR 里可读、可翻页（一页一段）。夜间书房要看得清（读书位置给一点灯光，或让字够亮）。文字如下：**中文为作者书面稿，英文为游戏版。文字仍是"候选"，若书页放不下，回传时告诉我，不要自己删改。**

  **上册《小鹿的两只碗》**（P1–P3）

  - **P1 中文**：在一片飘着栗子香气的森林里，住着一只小鹿。她喜欢清晨的阳光、门前的野花，还有交朋友。森林里的小路弯弯曲曲，她总担心有谁第一次来时会迷路。于是，她在门口放了两只小碗：一只给自己，另一只留给可能到来的朋友。
  - **P1 English**: In a forest that smelled of chestnuts lived a little deer. She loved the morning sunlight, the wildflowers by her door, and making friends. The forest paths twisted and turned, and she worried that a first-time visitor might get lost. So she kept two little bowls beside her door: one for herself, and one for whoever might come along.

  - **P2 中文**：一天，小兔子来了。她蹦蹦跳跳，喜欢甜甜的胡萝卜。小鹿和她一起找最鲜嫩的叶子，晚上还留了一盏灯。等森林安静下来，小兔子便在柔软的草地上睡着了。小鹿轻轻收好了她用过的小碗。
  - **P2 English**: One day, a rabbit arrived, hopping along in search of sweet carrots. The deer showed her where the tenderest leaves grew and left a little light burning after dark. When the forest grew quiet, the rabbit fell asleep in the soft grass. The deer gently put away the bowl her friend had used.

  - **P3 中文**：后来，小刺猬来了。她有些怕生，总把自己缩成一个小球。小鹿每天给她讲故事，直到她愿意舒展开来。再后来，小刺猬也不再跑到林间的小路上玩了。小鹿把她喜欢的小石子留在了窗边。
  - **P3 English**: Later came a hedgehog. She was shy and often curled herself into a little ball. The deer told her stories each day until she dared to uncurl. In time, the hedgehog stopped coming out to play on the forest path. The deer kept her favorite little pebble by the window.

  **中册《森林尽头的门》**（P4–P6）

  - **P4 中文**：再后来，一只狐狸顺着晚风走来。他喜欢远山，常常问森林外面是什么样子。小鹿告诉他每一条小路该怎么走，也记得他最爱听的歌。直到一个没有月亮的夜晚，森林里响起急促的脚步声。天亮以后，小路又安静了。
  - **P4 English**: After that, a fox followed the evening wind into the woods. He loved distant mountains and often asked what lay beyond the trees. The deer knew every path and remembered the song he liked best. Then, on a moonless night, hurried footsteps echoed through the forest. By morning, the path had fallen silent again.

  - **P5 中文**：后来呀，一只小白猫来了。她走过浓浓的雾，找到森林尽头的一扇旧门。门外吹来很远很远的风。小白猫站在那里想了许久，最后转身，沿着小路回到了小鹿身边。小鹿什么也没问，只是悄悄把第二只小碗洗得干干净净。
  - **P5 English**: Then one day, a white cat arrived. She crossed the thick mist and found an old door at the edge of the forest. A wind from somewhere far away blew through it. The cat stood there a long while. At last, she turned back and followed the path to the little deer. The deer asked no questions. She simply washed the second bowl until it shone.

  - **P6 中文**：春去秋来，花开花落。小白猫的步子慢慢变轻，白色的毛发也渐渐失去了光泽。她最后安睡在开满鲜花的小山坡上。小鹿给她种下最喜欢的花。岁月在森林里走过了一圈又一圈，小鹿看起来却还是从前的模样。
  - **P6 English**: Spring followed winter, and blossoms came and went. The white cat's steps grew slower, and her fur lost some of its shine. At last, she rested on a hill covered in flowers. The deer planted her favorite blooms there. Seasons passed through the forest again and again, yet the deer looked much as she always had.

  **下册《下一位朋友》**（P7–P9）

  - **P7 中文**：每天早晨，小鹿依旧擦亮两只小碗，坐在门前，望着那条弯弯曲曲的小路。她想，今天会有谁来呢？有时候，风把很久以前的歌送回来，她就轻轻跟着哼。
  - **P7 English**: Each morning, the deer polished the two little bowls and sat by her door, looking down the winding path. Who might come today? Sometimes the wind carried an old song back through the trees, and she hummed along.

  - **P8 中文**：你瞧，多美丽的森林呀。来过这里的朋友，似乎都留下了点什么。小鹿总记得他们的喜好，也总记得为下一位朋友摆好碗。森林里的朋友来了一只又一只，却从来没有一只真正离开过。
  - **P8 English**: What a beautiful forest it was. Every friend who came seemed to leave something behind. The deer remembered what each one loved, and she always set a bowl for the next visitor. Friends came to the forest, one after another. Yet somehow, not one of them had ever truly left.

  - **P9 中文**：嘘。你听，树叶又响了。小路那头，一只小羊正探出脑袋，好奇地望着那间亮着灯的小屋。
  - **P9 English**: Shh. Listen. The leaves are rustling again. At the far end of the path, a little lamb peeks out from behind the trees, curious about the cottage with the light still on.

- **信号**：`book_read:up` / `book_read:mid` / `book_read:down`，翻到该册最后一页时各发一次（可重复）。只记录，不设门槛。
- **验收**：三册各看到一条 `[Event]`；不读书时红书谜题和主线完全不受影响。
- **优先级**：P0

### c) 客厅挂钟显示游戏时钟（P0）
- **目的**：墙上挂钟要和手环、天空一致。
- **做法**：读 Main 场景的 `GameClock`（`_Shared/Scripts/GameClock.cs`），**不要另起计时器**，也不要用设备真实时间。Day 1–2 的固定节点跳时、自由时间流动、睡眠跳时后，钟面都要立刻对上。
- **信号**：无。
- **验收**：用 Story Signal Panel 的"跳到 17:59 / 04:59"之类按钮跳时，钟面同步。
- **疑问**：我们把"挂钟"理解为**显示游戏时钟**。若你理解为真实时间，请在回传里写明，先不要做。
- **优先级**：P0

### d) 书房暗门可走（P0）
- **目的**：栗子要能走进暗门（深夜剧情）。现在门处的导航网格被切掉了。
- **做法**：找到覆盖暗门处的 `NavMeshModifier`（Level mesh 那一层，Area = Not Walkable），去掉或缩小，让暗门洞口和门后可走；必要时重烘 `House_NavMesh.asset`。**具体组件由你核实。** `SecretDoor` 暂不挂 `NPCDoorSensor`，我们按"门已开"处理。
- **验收**：从 `door_in` 到暗门内侧 PathComplete。回传里写**实际做法**（改了哪个组件、是否重烘）和**门内外两侧的点位名**。
- **优先级**：P0

### e) 午餐位置确认（P0）
- **目的**：Day 2 午餐要把玩家定点到座位，我们摆 `PlayerAnchor_Lunch`、`PlayerAnchor_Fireside`。
- **做法**：
  1. 餐垫（`Kitchen/PlaceMat`）放在**玩家座位面前**。
  2. 回传**餐桌对面座位**（栗子坐的位置）和**玩家座位**的场景路径与世界坐标；确认椅子 / 空位够坐。
  3. 回传**壁炉旁沙发座位**的位置（世界坐标 + 朝向壁炉）。
- **验收**：回传里有三处路径 / 坐标；餐垫在玩家面前、手够得着。
- **优先级**：P0

### f) 书房留声机（P1，可选）
- **做法**：放一个本地 `AudioSource`（3D，带门遮挡：门关时变闷）。播放 clip 由我们提供，先留空槽。订阅 `study_gramophone:play` / `study_gramophone:stop`（你不用发），收到后开始 / 停止播放。
- **验收**：Console 手动 Raise 两个信号，能放 / 停；关门时听感变闷。
- **优先级**：P1

### g) 书房敲门（P1）
- **做法**：玩家敲击书房门（碰撞速度够大即可，参数你定）时播敲门音效并发信号。**只在游戏时间 16:00–18:00 内发信号**（读 `GameClock`），其余时间只播音效。
- **信号**：`knock:study`（每次有效敲击一条，可重复）。
- **验收**：16:00–18:00 内敲门有 `[Event] knock:study`；其他时段没有。
- **优先级**：P1

### h) 厨房两把椅子：栗子要拉椅子坐下（P0）
- **目的**：Day 2 午餐，栗子坐下前要把椅子**往后拉开**，坐下时再推回桌边；现在她会坐在空中。玩家对面的椅子同理（可拉可不拉，我们看工程量）。
- **只涉及两把椅子**：
  - **栗子的椅子**：厨房**靠外侧角落**、离砧板和灶（锅）最远、也离水槽最远的那一把。
  - **玩家的椅子**：栗子正对面那把。
- **做法**：
  1. 两把椅子各自是**独立的 GameObject**，名字唯一：`Chair_Kuri`、`Chair_Player`（代码默认找这两个名字；你们现有名字不同也行，**保持原名不要再改**，在回传里写清楚完整场景路径，我这边改配置）。**与 e) 的座位位置一起回传。**
  2. **不要勾 Static**（尤其是 Navigation Static、Batching Static），不要合并进别的网格；碰撞体在椅子自己身上或子物体上，随椅子一起移动。
  3. **Pivot 放在座位中心，本地 +Z（forward）朝向餐桌**。我们用"沿 -forward 方向往后滑 0.3–0.4 m"来拉开椅子，所以轴向必须对。
  4. 椅子背后（远离餐桌一侧）**留出至少 0.6 m 的空地**，且这块空地在 NavMesh 上（她要站在那里拉椅子、转身坐下）。
  5. 椅子**不要做成玩家可抓取物**，也不要带非 kinematic 的 Rigidbody；如果现在可抓取，请关掉。
  6. 椅子不参与 NavMesh 烘焙（NavMeshModifier 选 Ignore From Build，或把它们放到不被烘进去的层）；之后重烘一次。我们会在运行时按名字给它们挂 `NavMeshObstacle`（拉开时自动绕开），不需要你加。
- **验收**：Hierarchy 里两把椅子是独立对象，移动它们的 Transform 时椅子和碰撞体一起走、不会被卡住；背后空地有 NavMesh。
- **回传**：两把椅子的完整路径、哪把是栗子的（写清楚位置）、背后空地的世界坐标（大致）。
- **优先级**：P0

### i) 壁炉沙发：前面要有可走的地面（P0）
- **目的**：栗子坐沙发要先走到沙发前，现在沙发前一块不在 NavMesh 里，她没法走近。
- **做法**：
  1. 沙发独立成一个对象，名字 `Sofa_Fireplace`，不勾 Static 以外的限制（沙发本身可以是 Static，别移动它）。
  2. 沙发正前方留出一块**约 1.0 m（宽）× 0.8 m（进深）**的可走地面：确认这块不被沙发的 NavMeshModifier / 茶几 / 地毯的排除区盖住，必要时加一个 `NavMeshModifier`（Walkable）区块，**重烘 NavMesh**。
  3. 回传沙发座位的世界坐标和朝向（朝壁炉），以及沙发前这块可走地面的中心点。
- **验收**：Scene 视图打开 NavMesh 显示，沙发前有一块连通到客厅的蓝色区域；栗子可以用 SetDestination 走到这块区域的中心。
- **优先级**：P0

### j) 栗子会用到的物件：做成独立 prefab（P0，再次强调）
- **背景**：现在这些物件全都包在整个房间的 prefab 里（`House.prefab`、`Bedroom.prefab`、`Study.prefab` 等）。我们**不能**编辑你的房间 prefab，也没法单独引用它里面的子物体；房间 prefab 里没有独立资源的东西，我这边既不能替换、也不能挂组件，只能靠名字去找。这是 R1 就要求过、但没有做的事，这次必须做。
- **做法**：下面每个物件各做成**一个独立的 Prefab 资源**，放在 `Assets/Yunfan/Prefabs/Props/`，然后让房间 prefab 里的对应物件**变成这个 prefab 的嵌套实例**（Nested Prefab，不是复制一份），这样你以后改它，房间里的也同步。
  - 椅子 ×2（`Chair_Kuri`、`Chair_Player`，可共用一个 prefab，实例名不同）
  - 沙发 `Sofa_Fireplace`
  - 门板：`FrontDoor`、`BedroomDoor`、`StudyDoor`、`SecretDoor`
  - 地窖活板门 `CellarHatch`
  - 茶杯 `TeaCup`
  - 玩家的床 `Bed_Player`（含床边点）
  - 挂钟 `WallClock`
  - 书房三册书 `Book_Up`、`Book_Mid`、`Book_Down`
  - 手镜 `HandMirror`
  - 还有**栗子会碰 / 会走去操作 / 会看的**其它室内物件（灶台、刀架、收音机、壁炉等），你按这个原则自己补，回传里列出来。
- **要求**：prefab 内含它自己的碰撞体和已有脚本；名字 = 场景里的名字；不要把整张桌子或整个房间塞进去。
- **最低要求（不能做成 prefab 时）**：必须保证场景里每个物件是独立对象、名字唯一、不勾 Static、不被合并网格。我们会按名字在运行时绑定。但请在回传里说明**为什么做不了**，不要跳过。
- **验收**：Project 窗口能看到这些 prefab；双击房间 prefab，里面这些物件在 Hierarchy 里显示为蓝色（嵌套 prefab 图标）。
- **回传**：prefab 路径列表 + 哪些没做成和原因。
- **优先级**：P0

### k) 室内可读纸条与前任手记（P1，地下室标签 P2）

先读本文末尾的"可读小纸条通用要求"。书房里的东西沿用 b) 三册书的读法 / 翻页方式，但**不发 `book_read:*` 那类信号**。

| ID | 放哪里 | 英文（逐字） | 中文对照 | 优先级 |
|---|---|---|---|---|
| N01 | 客厅壁炉附近的茶杯架：杯旁小纸签（别和手镜 / 反字卡片挤在一起） | Please leave the second cup out. I like having one ready. — Kuri | 请把第二只杯子也留在外面。我喜欢提前备好。——栗子 | P1 |
| N02 | 厨房切菜板旁：手写食谱卡（两行） | Tomato & carrot soup: simmer gently. Taste before serving.<br>Tea: a little honey makes it perfect. — Kuri | 番茄胡萝卜汤：小火慢炖，上桌前记得尝味道。<br>茶：加一点蜂蜜就更好了。——栗子 | P1 |
| H04 | 厨房储物柜**内侧**（和 N02 分开） | Kuri forgets to eat when she's busy. Save her some soup. — S. | 栗子忙起来就会忘记吃饭。记得给她留点汤。——S. | P1 |
| H01 | 书房旧纸夹里的一张短页 | Kuri made me tea again. She's always so thoughtful. I think I'll turn in early tonight. | 栗子又给我泡茶了。她总是这么细心。我想今晚早点睡。 | P1 |
| H02 | 书房抽屉里的一张折纸（笔迹和 H01 不同） | I told her I wanted to leave. She didn't argue. She just asked if I'd have one last cup of tea with her. | 我告诉她我想离开。她没有争辩，只问我愿不愿意再陪她喝最后一杯茶。 | P1 |
| H03 | **现有逃生地图的背面**（地图正面的所有交互原样保留） | She said the gate should stay shut. Tonight, I'm opening it. | 她说大门应该一直关着。今晚，我就要把它打开。 | P1 |
| N07 | 书房书桌上的**农事簿**第 1 页（栗子笔迹） | The harvest keeps the stall stocked. But I think I keep planting because it's nice to have something to care for tomorrow. — Kuri | 收成能让小摊一直有货卖。不过我想，我一直种田，是因为喜欢明天还有东西值得照顾。——栗子 | P1 |
| H05 | **同一本农事簿**中段（Sora 笔迹，纸更旧） | We fixed the sheep fence again today. I can't even remember how many times we've done it together. | 今天我们又修好了羊圈的栅栏。我都记不清我们已经一起修过多少次了。 | P1 |
| H06 | 同一本农事簿后段（Sora 笔迹，字迹更抖） | I can't carry the heavy baskets anymore. Kuri noticed before I said a word. She carries them for me now. | 我现在已经提不动那些沉重的篮子了。我还没开口，栗子就注意到了。现在都是她替我提。 | P1 |
| H07 | 同一本农事簿末页 | There was a day when I could have left. I chose to come back. I wonder if she knows how much that meant to me, too. | 曾经有一天，我本来可以离开。但我选择回来了。不知道她是否明白，这个决定对我而言也同样重要。 | P1 |
| N09 | 地下室保险丝 / 断路器旁的设备铭牌（维护标签，不是人物纸条）；文字要和实际操作顺序一致，顺序不同就告诉我，我改文案 | Cellar lights: replace the fuse, then reset the breaker. — Maintenance | 地下室照明：先更换保险丝，再复位断路器。——维护记录 | P2 |

- 农事簿是**一本**书：N07 → H05 → H06 → H07 依次是不同年代的页（栗子 / Sora 两种笔迹和纸张旧度）；不要做成四本。它和三册寓言书、红书、保险箱各自独立，**不替代保险箱里的三张警告纸条**，也不放进保险箱。
- H01 / H02 / H03 三人笔迹各不相同，**不写名字**。Sora 的条目不署名（H04 只有一个 `S.`）。

### l) 书房纪念花冠与 Sora 的旧物（P1 / P2）

- **花冠（P1）**：书房一角（盒子、木架或书柜角落）摆一顶纪念花冠 `Crown_Memorial`，配色形态参照 `Docs/Handoff/Reference/` 里两张图（淡蓝 + 白小花、细金色枝、两侧蓝色垂穗），做得**更旧、略褪色**，像有人小心保存。**不写名字、不加标签**，不需要交互。
- **旧椅垫（P2）**：客厅一把椅子上放一个**多次缝补过的旧椅垫** `Cushion_Patched`，无交互。
- **压花（P2）**：农事簿某页夹一朵干花，无交互。
- **验收**：Quest 里能辨认花冠颜色；不挡书房原有谜题物件（保险箱、书架、红书位置）。

### m) 书房换装遮挡检查（P0，只需检查并回传）

- **背景**：栗子会在书房里关上门换衣服（Day 1 傍晚、Day 2 下午），换的瞬间模型会切换。**玩家绝不能看到这一瞬间**。我们的代码只负责"门关好 + 视线检查"，场景遮挡要你来确认。
- **请你检查并回传结论**：
  1. `StudyDoor` 栗子进去后能**完全关上**（不是虚掩、不卡在碰撞体上）。
  2. 门关上后，从客厅、厨房、走廊、楼梯任何位置**都看不到书房内部**：门缝、玻璃、门上镂空、墙体缺口、书房暗门边缘都查一遍。
  3. 书房窗户：从室外窗口能不能看到房间中间那块地面。能看到的话，加窗帘 / 磨砂 / 抬高窗台，或告诉我窗口位置，我给 NPC 换一个站位。
  4. 书房里有一块约 1 × 1 m 的空地面可站（我用现有的 `study_room` 点），周围没有家具卡位。
- **有问题能直接修就修，不能修的写明位置**；不需要写代码、不需要信号。
- **优先级**：P0

## 可读小纸条通用要求（下面所有"纸条 / 手记"都按这个）

- **全部可选**：不发信号、不加 wait、不挡主线、不做配音。玩家什么时候发现都行，**怎么读**（凑近看 / 拿起来 / 翻页）由你自己定，做成 VR 里顺手的方式；沿用你已经做过的纸条 / 书的读法，不要再做第二套。
- **英文逐字**用表里的原文（中文只是对照，不进游戏）。每张最多 2 行。字号以 Quest 里手持 0.4–0.5 m 能一眼读清为准，请戴上头显自己看一遍。
- 摆放：自然视线高度、不盖住已有的谜题物件；同一间房新增的单张纸条不超过 2 张。
- 死亡 / 读档 / 重新开始：物件不要复制；不需要记录"读过没"。
- 已经有的床头"不要喝茶"和农田"栗子喜欢汤"两张纸条**不要重复做**，原样保留。
- 这些纸条本身没有门禁：书房里的东西天然要到 Day 2 深夜拿到钥匙才进得去，不用你再加条件。

## B. R1 遗留（≤ 5 条）

1. **`LightSwitch.TurnOffAll()`**（P2）：一次关掉所有普通灯，供"断电 / 就寝"演出。公开静态方法即可，不发信号。

（R1 的其余项——床、日更新、NavMesh、信号名——回传已完成，不再列。）
