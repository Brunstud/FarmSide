# 给 Yunfan 的对接清单 R2（室内）

2026-11-25 · 只含本批**新增**任务。R1 已完成，不再要求。
约定：信号 = `GameEvents.Raise("名字")`，区分大小写，只在动作**成功**时发；Play 后 Console 能看到 `[Event] <名字>`。
回传：复制 Handoff_Return_Template.md，填好命名 **`Return_R2_Yunfan.md`**，放 `Docs/Handoff/`，然后通知 Shicheng。没做的写"未做 + 原因"，不确定的写"不确定"。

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

## B. R1 遗留（≤ 5 条）

1. **`LightSwitch.TurnOffAll()`**（P2）：一次关掉所有普通灯，供"断电 / 就寝"演出。公开静态方法即可，不发信号。

（R1 的其余项——床、日更新、NavMesh、信号名——回传已完成，不再列。）
