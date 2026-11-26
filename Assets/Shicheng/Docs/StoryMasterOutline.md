# FarmSide 剧情总脉络（Story Master Outline）

> 版本：v0.4（2026-11-21） · D3 机制已定稿，实施进度见 [D3 交接](D3/Handoff.md)。本页 D3 剧情节拍号早于工程批次号。
> **R1 节奏改版（2026-11-21，第一轮试玩后）**：Day 1 / Day 2 的时间、路线和可选任务按 [Pacing_Plan.md](Design/Pacing_Plan.md) 调整（自由时间块、汇总信号、`sheep_fence` / `farm_junction`）；详细见 [Day1_BeatSheet.md](Design/Day1_BeatSheet.md)、[Day2_BeatSheet.md](Design/Day2_BeatSheet.md)，进度见 [Progress_R1.md](_Archive/Progress_R1.md)。
> 依据：[KuriCharacterBible.md](Design/KuriCharacterBible.md)、[KuriStateSystem.md](Design/KuriStateSystem.md)、[FarmSideNarrative.md](Design/FarmSideNarrative.md)、[Finale.md](Systems/Finale.md) M7
> **点位以本文为准**：本文出现的点位（`ID` 格式）和 [StoryPoints.md](StoryPoints.md) 必须完全一致；StoryPoints.md 是 Setup Story Points 编辑器的依据。
> 标记说明：
> - 🆕 新的 NPC 能力（见第 11 节）
> - 【待补充】内容或场景还没有确定
> - 📍 本节拍用到的点位

---

## 0. 全局规则

### 0.1 结构

| 幕 | 时间 | 她是谁 | 目标 | 主导层 |
|---|---|---|---|---|
| Menu | 设备当地时间 | 等待已久的主人 | 期待 | 菜单 |
| Day 1 | **Fixed**：每完成一个任务跳一次时间 | 天真的女孩 | 相信她、喜欢她 | Story |
| Day 2（包括深夜） | **Fixed** 剧情节拍，含两段 Flow 自由时间 | 女孩 → 女主人 | 依恋，然后第一次发现真相 | Story |
| Day 3+ | **Flow**：3 游戏分钟/真实秒 | 按 control 分层 | 表面日常，暗中潜行 | Routine + Reaction + 主线 Story |
| 追逐战 1 | Flow | 持刀者 | 恐惧 | Story |
| 终局入口 → 结局 | — | 挽留 / 祝贺 / 欣慰 | 温馨和不安混在一起 | Finale / Menu |

### 0.2 台词原则（所有节拍通用）

圣经第 2.2 节：她**从不命令**，只是**邀请**、**请求**、**一起做**。目标是让玩家下意识地照她说的做，而不产生逆反心理。

| ✗ 避免 | ✓ 改成 |
|---|---|
| "Go till the soil." | "Want to try tilling? The hoe's right next to the seed table." |
| "Pick up the kettle." | "Could you grab the kettle on the stove for me?" |
| "Hurry up." | "Take your time! …The sun won't wait forever, though." |

- 多用 *let's / we / our*，表示一起做；给出理由（"so the soil gets soft"）；**夸具体的事**，不说空泛的 "good job"。
- **说清楚位置**（"by the bed"、"on the seed table"），**不做指向动作**，省去标点位和动画的工作量。
- 每句台词附一列**语气**，用于 Fish Audio S2 的方括号语气提示，见第 10 节。

### 0.3 每天的固定反应（Reaction，第 1 天起生效）

- **早安**：玩家每次醒来（睡眠转场结束、重生），她都会来说 Good morning。Day 1、2 写在剧情节拍里；**自由模式**（Day 3 起、Farm Life、Sandbox，黑板只读键 `mode.free`）由 Reaction 负责。
  - 平时：她从 `bedroom_door` 走进来（**不做敲门音效和逻辑**）。R2-P1：Day 1 走到 `bed_side`（特定演出）；**Day 2 起**进门后**找到玩家**（`seek player`：对话距离停下、面向玩家），不再一律走到 `bed_side`。
  - 危险茶死亡后的早晨：玩家睁眼时**她已经站在床边看着你**（黑屏期间 `warp bed_side`，不检查视野）。
- **晚安**：自由模式（Day 3 起、Farm Life、Sandbox）下，她自己要去睡觉时，如果玩家还没睡，她会先找到玩家（R2-P1：`seek player`，走不到时远远喊一句，不传送）说 "Good night, Sunshine. Don't stay up too late."，然后再去睡。
- **上床**：正式 D3 允许 18:00 至次日 05:00 自愿睡到下一次 08:30。危险茶挂起/执行、茶追逐及正式追逐中禁普通睡眠。D1–2 仍按下节执行。

### 0.4 第 1–2 天的睡前约束

她说完晚安以后：
- 60 秒内玩家没有上床：心声 "We did so much today… I'm so tired."，视野边缘开始变暗。
- 再过 60 秒：自动闭眼，进入睡眠转场。

- 这种"犯困"是剧情里的自然现象，**和菜单按 Start 进入第一天早上用的是同一个闭眼转场**（VrEyeTransition）。
- 不锁门，也不强行传送，但节奏仍然由剧情控制。
- R2-P1：两天用同一套机制（reactions.story `bedtime_drowsy` + Director 的睡前计时 `BedtimeCurfew`），计时不会被插入的反应打断重来；**先暗角再闭眼**，不会突然黑屏。两个时间（约 60 s / 约 60 s）和暗角强度在 `NpcStatsConfig` → Bedtime。

**Day 2 深夜例外**：保险箱里的纸条读到之前，床**不能用来睡觉**。点床时心声："I can't sleep… that mirror's still on my mind."（R2-P1：这段时间睡前计时不走；纸条读完、她回来看过玩家之后才开始计时。）

---

## 1. Menu（已实现）
- 首次进入：保留旧开场句 "Welcome to FarmSide. I've been waiting for you so long."（作者决定；M01–M03 为候选，默认不播）；V0.2 S6：点 Start 时 M04 + 右手挥手 → 淡黑 → D1-01。Settings 首点 M05（FOV）、Credits M06 / M07+M08、Quit M09–M11 / M12–M13、Ending A 返回 M14 + M15，详见 Systems/Menu.md。

---

## 2. Day 1：培养真实的情感（08:30 起，Fixed；R1：下午 14:30 → 17:30 自由时间；D3-A：全游戏统一 3 游戏分钟/秒，观星 21:00 起 Flow，以对话说完为准，硬上限 03:00）

### D1-01 醒来 `intro_wake` 📍`WakeSpawn` `bedroom_door` `bed_side`

**两种方案比较**

| 方案 | 玩家的感受 | 评价 |
|---|---|---|
| A：睁眼时她已经站在床边看着你 | 有点被看着的不适：她看了多久？ | 太早暴露不安，违背 Day 1"不要有明显恐怖元素"的要求（圣经 14.1） |
| B：她从门外走进来，走到床边 | 被照顾、有礼貌、有边界感 | 符合圣经 27.2"不要未经铺垫突然贴近玩家" |

**采用 B，同时把 A 留到死亡之后**：
- Day 1–2 的每天早上，她都从门外走进来，**不做敲门**。
- 死亡重生的那个早上，玩家一睁眼**她已经在床边看着你**，然后和平时一样笑着说 Good morning。
- 同一个动作，用在不同时机，就是最好的伏笔。

**流程**
1. 黑屏结束。她从 `bedroom_door` 走进来，看到玩家醒了：*"Oh! You're awake!"*
2. 走到 `bed_side`，面向玩家。
3. 台词方向：
   - *"Good morning!"*（S5 / V0.2：不起名、不说 "You're safe here"；墓地之前不叫 Sunshine）
   - 她看一眼玩家的手表，0.5 秒后笑着移开目光。
   - *"I'm Kuri. This is my farm."*
4. `set d1.wake true`，affection +2。

### D1-02 开灯（可选）、换工作服（必须） 📍`bed_side`
- *"It's a little dim in here. Feel free to turn on a light."*（R1：只建议开灯，**不说灯在哪**；床头灯、门边灯两盏都发 `light_on:bedroom`）
- *"And your work clothes are in the wardrobe. Want to change? We've got a fun day ahead!"*
- **逻辑**：开灯是可选的，换衣服是必须的。
  - 等 `light_on:bedroom` **或** `task_done:get_dressed`，哪个先到都可以：
    - 先开了灯："Much better! Now, the wardrobe~"，然后继续等 `task_done:get_dressed`。
    - 先换了衣服："Oh, you found them already!"
  - 换好衣服就进入下一步。之后再开灯，她会说一句 "Thanks!"。
  - 需要的 DSL 扩展见第 11 节："多选一等待"和"等待条件成立"。
- 完成后说 "Perfect! Follow me~"，🆕领路到 `living_room`。

### D1-03 室内清扫（09:30） 📍`living_room` `fireplace`
**不示范**：她站在 `living_room`，用口头说明来引导，自己做 `act sweep` 并显示头顶标签。

1. **扫地**：*"Let's start with the floor! The broom's leaning by the door. I'll take this side."* 等 `task_done:sweep_dust`。
   - **手镜事件**：收到 `item_found:hand_mirror`。
     - 她🆕跑过来，惊喜地说："My mirror! You found it! Oh, thank you!"
     - 接着说："Could you put it on the fireplace for now? We'll find it a proper home later."
     - 不等待；`item_placed:hand_mirror@fireplace` 之后（早放晚放都算）她单独说 "There it is, right on the mantel. Thank you so much!"
     - affection +3。
2. **擦窗**：*"The windows next? Give them a spray of cleaner first, then wipe them with the sponge."* 等 `task_done:clean_window`（汇总信号：三扇窗都擦完）。她夸具体的事："Look how clear they are!"
3. **浇室内植物（R1：可选）**：擦完窗她顺口提一句 *"Oh, and the plants look a little thirsty… the watering can's by the window, if you feel like it."*，等 20 秒；浇了（`task_done:water_houseplant`）夸一句 "Look at them perk up! Thank you."，没浇也不催。
   - 小伏笔（浇没浇都说）："I talk to them sometimes. They never talk back… but they never leave either." 说完马上笑。
- **扫地、擦窗必须**（各一个汇总信号，剧情不逐项检查）。开灯做了的话，本节开头她提一句（可选任务回响）。
- **完成**：affection +4。她说 "The field's waiting for us!"，**直接衔接下一段**，不处理午饭。
- **R2-P1 任务列表**（只加剧情，不做 prefab）：说完 "The field's waiting for us!" 后，她顺口提一下自己列了一份日常小事（打扫屋子、浇室内植物、照顾田地、看看小羊），放在门边的板子上："I keep a little list on the board by the door. Just a few things that help around the farm." / "If you find time to help with one or two, I'd really appreciate it." `task_board_kuri` 摆好了就走过去停一下再说（`goto … optional`），没摆好就原地说；写 `d1.tasklist_mentioned`，然后接 D1-04 领路。
  - 这份清单就是 Day 1–2 自由时间的**可选任务**入口，和 Day 3 起的**任务板是同一个 prefab**。**任务内容、奖励、与自由时间的衔接等 Day 3 设计后补。**
  - D1 下午自由时间的开场加一句 "The list on the board has a few small things, if you get bored."；D2-01 加一句 "There are a few new things on the list today, if you feel like it."

### D1-04 领路去田里（12:30） 📍`sheep_fence` `farm_junction` `farm_field`
R1（#006）：路线 屋内 → `sheep_fence` → `farm_junction` → `farm_field`，**不再经过 `farmhouse_door`**（门感应自动开门照旧）。
1. 🆕领路到 `sheep_fence`（**行为点**），**故意走错路**。她站定，面向小羊说："And these are my sheep! The sheep are so cute!" 再转向玩家笑着认错："…Oh wait, the field's the other way. Hehe."
   - 这样顺便带玩家认识了羊圈，Day 2 就不用再领路。
2. 🆕经过岔路口 `farm_junction`（**途经点**，`lead … via`，经过不停）。
3. 🆕领路到 `farm_field`。路上闲聊：天气、"Watch your step!"、小羊。

### D1-05 田间教学（13:00） 📍`farm_field`
她站在种子台旁，用口头说明，**不示范**。

| 步骤 | 她说 | 等的信号 |
|---|---|---|
| 耕地 | "The hoe's right next to the seed table. Want to try tilling? It makes the soil nice and soft." | `tilled:plot_*` |
| 施肥 | "The fertilizer's on the other side. A little goes a long way!" 对没耕过的地施肥时：先说 "Till it first~" | `fertilized:plot_*` |
| 播种 | "Seeds are on the seed table — carrots and tomatoes. Let's plant both! I love both." → **喜好伏笔 1** | R1：**种一种即可**；两种都种了记 `did.sow_both`（D2-03 回响） |
| 浇水 | "The watering can's by the seed table too. Just toss it onto the soil — that counts!" | `watered:plot_*` |

- **浇水那句的第四面墙暗示**："扔到地里就算浇过了"，这是游戏的判定方式，她却很自然地说出来。玩家会心一笑，但第一遍不会多想。
- **完成**："Look! We did it. They'll be ready by tomorrow." affection +5。

### 下午自由时间（R1：14:30 → 17:30，Flow，现实 3 分钟） 📍`sheep_fence`
- 她说主要农活做完了，去照顾小羊，玩家随意逛逛、无聊就来找她。时钟从 13:00 平滑跳到 14:30，然后以全游戏统一流速 3 游戏分钟 / 秒流动（约 1 现实分钟）。
- **提前找到她**（她到栅栏后，玩家走开过再回来、2.5 m 内被她看见 1 s，或点击她）："Oh! You came to find me~"，affection +1 → D1-06 平滑跳到 17:30。
- **一直没来**：17:30 她结束照顾小羊，走去找玩家（不传送），邀请回屋泡茶 → D1-06。期间不催促。

### D1-06 泡茶（17:30） 📍`kitchen_stove` `dining_table`
1. 🆕领路到 `kitchen_stove`，她在 `dining_table` 坐下（🆕坐姿）。（R1：提前找到她的话开头先说 "I'm glad you came looking for me."；浇过植物的话进屋后提一句窗边的植物。）
2. 歪头请求（圣经 7.1 习惯一）：*"Would you… make me some tea? I'd really like that."*
3. 一步一步教，每完成一步才说下一步：
   1. 拿起灶台上的水壶。"The kettle's on the stove."
   2. 放到水龙头下接水。`kettle_filled`
   3. 放回灶台。
   4. 把灶台旋钮向右拧，开火。`stove_on`
   5. 等水烧开。`kettle_boiled`
   6. 倒进茶杯。`task_done:make_tea`
   7. 把茶杯递给坐着的她。`gift:tea`
4. 她接过来（🆕接物）喝了一口，惊喜："…Oh! This is lovely. Honey would make it perfect — but this is perfect too." → **喜好伏笔 2**
   - 喝茶的动作【待补充】，现在先做"接过 → 停顿 → 表情"。
5. 这是情感反转：之前一直是她照顾你，这一次是你照顾她。affection **+12**。
6. **伏笔**：桌上本来就摆着两只杯子。
7. 她起身："There's somewhere I'd like to show you."

### D1-07 扫墓（19:30）【墓地待补充】 📍`cemetery` `grave_memory`
- O2（C01）：领路前她先说 "Just a moment. I'd like to get changed before we go."，进 `study_room` 关门换上**观星服**（`outfit stargazing`，玩家看不到），出来走回玩家身边再 `lead cemetery`；之后不再换。
- 🆕领路到 `cemetery`，她面向 `grave_memory`，🆕跪下【跪姿动画待补充，先站着】，整理花。
- **这一段的目的**：让玩家对她产生**亲近、一点点同情，更多的是欣赏**。她坚强、有爱、温暖。话说得半真半假。
- 台词方向，允许长时间沉默：
  - "My family's been on this farm for a long, long time. I'm the only one left to look after it."（坚强）
  - "I like coming here. It makes me feel less alone."（圣经 11.2）
  - 玩家看向 #1–#3 的墓时："…Friends. Good friends." 不再多说。（半真半假）
  - 对 Sora 的墓（O2 已接入：`L_d1_graves_family` 之后、`L_d1_graves_alone` 之前，视线转向点位 `grave_sora_focus`；可选的前一句 "She loved these little blue flowers. I still bring her fresh ones."，开关 `use_grave_flowers_line`）："She stayed till the very end. She was the kindest person I ever knew."（温暖，也是重要伏笔）
  - *"But tonight feels different."* / *"I'm glad you're here… Sunshine."*（第一次叫 Sunshine）→ 心声 "Sunshine… that's me?"
- affection +10。

### D1-08 看星星（21:00）⭐ 剧情大高峰 📍`house_rear_right` `house_rear_left` `stargazing_kuri` `stargazing_player`
1. 🆕领路，从屋后经 `house_rear_right`、`house_rear_left`（途经，不停）绕到 `stargazing_kuri`。（P3：`house_back` 已无引用，从清单移除）
2. 她躺下（🆕躺姿），拍拍身边的草地："Lie down with me?"
3. 玩家站在 `stargazing_player` 附近，抬头超过 45° 并保持 3 秒 → 🆕 **BGM 切换** `bgm:stargazing`。
4. **对话**（S5：按 First Step 的播放时间 `song.time` 走）：星星的名字 → 星光来自过去 → 今晚抵达这里（1:19 前说完）→ **1:19–1:33 只有音乐** → *"I'm glad we saw it together, Sunshine."*。童谣旋律不再在这里出现（首次出现处待作者定）。
5. 心声："…I'm getting sleepy." 她说："Let's go home."
   - **R2-P1 时间流逝**（取代 R1 的 21:00 → 23:00）：玩家抬头、对话开始时时钟以全游戏统一的 **3 游戏分钟 / 秒**流动（D3-A；R2-P1 曾为 2 分钟 / 秒，已退役），星空转得更快（Main 的 StarField 按时钟转，15°/小时）。**以她把话说完为准**（最后一句是玩家心声 "…I'm getting sleepy."），说完 `clock fixed`，**不再跳到 23:00**；时钟硬上限 **03:00**（21:00 → 03:00 = 360 游戏分 ≈ 120 真实秒，容得下 First Step 107.77 s），到了就停住，对话照常说完。S5：台词按 First Step 时间轴，107 s 结束 → 约 02:24（校验器超过 110 秒给警告）。越过 24:00 不改 `day`（只有睡眠转场加一天）。
   - 之后要加（S2，不在本轮）：玩家躺下视角、字幕在头顶、观星时锁移动。
6. affection +15。

### D1-09 晚安 📍`stargaze_return` `farmhouse_door` `bed_side`
- 🆕领路回卧室。R2-P1 路线：`stargazing_kuri` → **`stargaze_return`**（中转点，途经不停；避免沿屋角贴墙走）→ `farmhouse_door`（农舍入口，途经）→ `bed_side`。她站在 `bed_side`："Sleep well, Sunshine. See you in the morning~" 然后离开，回 `study_room`。
- R2-P1：**不跳时间**，晚安发生在观星结束的时刻（现稿约 02:24，最晚 03:00）；原来的 `clock jump 22` 已删除（落后两小时以上会绕一整天）；仅当时间在 12:00–23:30 之间才 `clock jump 23.5`，过了午夜不跳。
- 睡前约束见 0.4。上床后睡眠转场 → D2-01。

---

## 3. Day 2：共同生活，然后第一次发现真相（Fixed；R1：上午 08:30 → 10:30、下午 12:00 → 18:00 两段自由时间 Flow）

### D2-01 早安 📍`bedroom_door`
- R1：一开始剧情发出 `day_start:2`（#008，Yunfan 订阅，**由 Yunfan 决定重置哪些环境物品**；剧情自己不重置）。
- 和平时一样，从门外走进来说早安。R2-P1：进门后**找到玩家**（`seek player`，对话距离停下、面向玩家；玩家在床上 = 停在床边最近的可走处），不再固定走到 `bed_side`。"Clothes!" 然后："Today I'll show you how to look after the sheep! I'll head over first — come find me whenever you like." "There are a few new things on the list today, if you feel like it."（R2-P1）"Meet me at the sheep pen — you remember where it is!"
- **不领路**：放手让玩家自己行动，这本身就是信任的表现。

### 上午自由时间（R1：08:30 → 10:30，Flow，3 分钟/秒 = 现实约 40 秒） 📍`sheep_pen`
- 她自己去羊圈喂羊。提前到羊圈找她 → 立即开始照顾小羊（D2-02）；10:30 还没来 → 她走来找玩家，温柔地说小羊很可爱、邀请一起去看。不瞬移玩家，不连续催促。

### D2-02 小羊（R1：10:30）【养殖区待补充】 📍`sheep_pen`
- 她站在羊圈前，`act feed`，头顶显示 "Feeding…"。
- 台词（圣经 9.1）：
  - "This one's my favorite. She follows me everywhere."
  - "Sheep are easy to love. They never wander off."
- 养殖任务做好之前，这一段只保留台词，然后直接过渡。

### D2-03 收获（R1：11:00） 📍`farm_field`
- R1：**只依赖一个汇总信号 `task_done:harvest`**（Zijian 的农田）。玩家可能在自由时间里就收完了：已完成 → 跳过教学，夸一句 "You've already brought the harvest in? Look at you, Sunshine!"
- 未完成：领到田里，"Our first harvest!"（注意用的是 *our*），建议先浇水再试着收，表现出对收成的期待（两样都种了的话说得更具体）。
- 然后："Let's take them to the kitchen!" 🆕领路到厨房。**不再要求两样都拿在手上**（删除 "We'll need both!"）：玩家可以带自己收的菜，也可以用冰箱里的。

### D2-04 做饭、吃饭（R1：11:30 → 12:00） 📍`kitchen_counter` `dining_table`
- 她站在 `kitchen_counter`（切菜板旁，和泡茶时的 kitchen_stove 不是同一个位置），一步一步口头指导（R1：减少信号检查，不删真实的烹饪互动）：
  1. 切菜 `chopped:carrot`、`chopped:tomato`（迟迟不切或点击她："There's carrot and tomato in the fridge too~"）
  2. 烹饪：她说下锅、开火、搅拌，**只等 `task_done:cook_soup`**（不再分别等 `pot_added:*`、`stove_on`、`stirred:pot`）
  3. 洗两只盘子 `washed:plate_1`、`washed:plate_2`
  4. 盛菜上桌，**只等 `served:dish`**（不再分别等两盘）
- 两人在 `dining_table` 坐下吃饭。聊天（S5 L01–L08）：菜做好后才具体夸奖 → 尝味 → "I haven't had lunch like this with someone in a long time." → 自嘲着迅速重新微笑 → 道谢
- affection +8。午餐结束，时钟跳到 12:00。

### 下午自由时间（R1：12:00 → 18:00，Flow，3 分钟/秒 = 现实 2 分钟） 📍`study_room`
- 她说有点累，想自己休息一会儿，去**书房**坐着休息。玩家独处：整理房屋、浇花、探索农舍，有机会注意到异常。
- 进书房 → 心声 "She's resting in the study. I'd better let her have some quiet."（16:00 起改为提示可以敲门，`knock:study` = 找到她）；硬闯（还待在里面）→ 她坐在书桌前 "Hm? Did you need something?"，把玩家领到客厅："I'll rest a little longer. Make yourself at home."，自由时间继续（不加 suspicion，detection 略抬）。
- O2（C03）：她进书房坐下休息、门关好之后立刻换上**睡衣**（`free_time … outfit=sleepwear`，玩家看不到），所以敲门 / 到点 / 提前接触三个出口出来时都已经是睡衣；接触发生在她进书房之前就不换。
- 在门口找到她 / 点击她 → "Oh! You came to get me? Hehe… I must have lost track of time."；18:00 她走出书房找玩家（不传送），温柔邀请到壁炉旁坐坐 → D2-05。
- 书房心声在 Day 1 全天和 Day 2 晚上之前都有（"Walking into someone else's room doesn't feel right."），D2-06 起关闭。Q2：Day 1 全天和 Day 2 拿到书房钥匙之前，玩家身体物理进不了书房（门洞盒子 + 传送过滤 + 探身淡出，见 StorySystem 19.5）。

### D2-05 壁炉长谈（18:00）⭐⭐ 全篇最大的高峰 📍`fireplace`
1. 她坐在 `fireplace` 旁（🆕坐姿）："Could you light the candle? And the fire, too?"
   - 等 `candle_lit:*`、`task_done:light_fire`、`radio_on`。
   - 🆕 BGM 切换为收音机音乐。
2. **新闻插播**：收音机播出 "…still no word on the missing—"
   - 她轻声说："Oh… not this one."，**收音机自己换了台**（剧情发出 `radio:switch`，由收音机订阅）。
   - 她不用走过去，**暗示她能悄悄控制这里的一切**，同时省掉了她走过去换台的动画。
3. **长谈**：这一段一定要长，总共 6 段，每段之间短暂沉默（S5：1.5 s + 最多 3 s 视线等待），玩家用视线回应就算回应；没有替玩家表态的心声。
   1. **此刻与午餐**："This afternoon, I kept thinking about our lunch."
   2. **两只杯子**：甜茶与蜂蜜 → 摆两只、收回一只 → "Today, I didn't have to."
   3. **小鹿和两只碗**：只讲故事开头（全文在书房三册书里，非必读）。
   4. **曾经有人陪过她**："Someone once stayed here with me for a very long time." 暗指 Sora，但不说名字。
   5. **欣赏玩家**："You make even the little everyday things feel important." 害羞地移开视线（圣经 7.3）。
   6. ⭐ *"If only it could stay like this forever."*
- **两个目的**：一是让玩家**对她产生强烈的好感**，二是**把她的人设完整地呈现出来**：温柔、孤独、执着，还有对"永远"的渴望。
- affection **+20**，anxiety 开始明显累积。

### D2-06 她离开（22:00） 📍`fireplace` `farmhouse_door` `cemetery`
- 她伸了个懒腰："Mm… I'm going to visit the graves on the hill. You go on to bed, okay?"
- 🆕离场：她走出 `farmhouse_door`，然后走到 `cemetery`。
- 玩家的🆕心声："…That mirror. And the card on the fireplace."

### D2-07 深夜调查（玩家独立行动；时间仍然 Fixed，每推进一步跳一次时间）
1. 用手镜照壁炉卡片：`clue:mirror_card`
2. 抽出红书：`clue:red_book`
3. 回卧室关上八音盒，弹出书房钥匙：`item_pickup:study_key`
4. 进入书房：`enter:study`（P1-a 补丁起由 StoryZone `study` 自动发出，按头显位置判定，不需要 Yunfan 发；同时 `player.in.study` = true）。心声要**委婉**，不能让玩家太早起疑："It's getting late… she'll be back soon. I shouldn't be poking around her room. Just a quick look."
5. 解谜，打开保险箱：`task_done:safe_opened`
6. 读到纸条：`clue:safe_note`
   - 保险箱里有：前任们的照片、终身合同、逃生地图，以及一张前任留下的纸条。
   - 纸条内容：

     > *There are three things you need to do:*
     > 1. *Keep what you found in the study a secret.*
     > 2. *Put the fuse back in the cellar.*
     > 3. ***Suspect Kuri. But never make her your enemy.***

- **书房里同时埋设**：童谣书、作息线索之一。【线索的具体摆放待补充】

### D2-08 她回来 📍`cemetery` `farmhouse_door` `study_room` `bed_side`
- **触发**：`clue:safe_note`。远处传来开门声（只是一个音效）。心声："She's back. I need to get to my room — now."
- 她的路线：`cemetery` → `farmhouse_door` → `study_room`（她晚上睡在书房）。路上用正常的视野检测。

| 她看到玩家的位置 | 她的反应 | 状态写入 |
|---|---|---|
| 走廊或卧室外 | 温和："Sunshine? It's so late. Off to bed, okay?" | suspicion +5 |
| **书房里** | 突然安静（圣经 7.1 习惯二），1 秒后："…What are you doing in here?" 停顿："It's late. You should be asleep." 表情严肃 | suspicion +25 |
| 没看到 | 回到 `study_room` 前先去 `bed_side`：玩家已经在床上就轻声说 "Goodnight, Sunshine."；玩家不在床上就会去找，找到后按上面两行处理 | — |

- **只是警告，不回到检查点**。被她看到以后，她明显变得不对劲：话少、一直盯着你，但还是劝你去睡。
- 睡前约束同 0.4 → Day 3。

---

## 4. Day 3 起：自由生活（Flow）

### D3-00 新的一天 📍`bed_side` `task_board` `task_board_kuri`
- 早安后不做首次领路到任务板的段落（作者 2026-11-25 砍掉）；委托 / 任务板由 SocialCoordinator 运行，见 Handoff D 段。
- 时钟开始流动，Routine、Reaction 和完整的状态系统全部启用。

### D3-01 委托任务和任务板

栗子可先看板再当面发布可选委托。五条封顶，完成标绿、勾选、划线，每天 08:00 清已完、保留未完。完成按本次真实动作加 Affection 和 Trust，Control 保持。口头委托不依赖板面。见 [D-18/19](D3/Decisions.md)。

### D3-02 找人和查看

以真实秒分别计时；普通点击按情境直接回应。她可请求 “Could you not…? For me?”，也会在再次发现时严肃提醒。Control 60–79 开放概率尾随，80–99 提高概率，身份暴露时仍可开心地打招呼。暂缓普通闪现。

### D3-03 暗中调查

避开她的视线进入书房、地下室，寻找保险丝，接通供电，取正门钥匙。心声：“…What's behind that door?” 夜间是机会，白天也能直接推进。接口在[对接清单](D3/IntegrationContracts.md)逐项注明发送端。

### D3-04 危险茶

Control 满 100，她醒着便结束普通活动，去灶台制茶、持杯找玩家：“You look tired, Sunshine. I made you some tea.” 睡着则等自然醒。递杯（左手 ReachOut）后跟随，**10 真实秒**内点击栗子或这杯茶便闭眼（V03-R 批保持 10 s，旧稿「定稿 30 s」作废；计时从邀请台词说完起，TeaFlow 单一持有），下一次早晨 08:30 她已在床边。超时说借口台词（定稿 honey，V03-R 已落地），杯子就地放下，去刀架取刀，再去最后目击处；被抓同为 Tea 死亡。[完整分支](Design/Day3_Design.md)

### D3-05 正门警报

持钥匙打开正门即触发警报。即使她在睡觉，也会起床取刀。危险茶追逐已开始则就地升级为正式追逐，保留位置、目标和目击记忆。

## 5. 追逐战 1

栗子在厨房取刀后先去正门。抓到玩家后，身份与墓碑只更新一次；玩家回正门检查点，栗子回厨房稍停取刀再出发。原地掉落物和世界进度都保留。玩家在迷宫中找到旧门钥匙（作者 2026-11-25 砍掉原心声 “This key… the old door in the cellar.”）

### 5.1 搜寻、守候与巡航

两种追逐共用核心。真实看见才更新精确位置，可以直接追进迷宫。失去视野后从最后目击处局搜；庄园外持续守候迷宫出口，重入即搜当次入界点；庄园内按可达点随机 Walking 巡航、环视再换点。三个普通 Anxiety 档 Jogging，极限档 Running。暂定参数及 12 个候选地点见 [D-08–10](D3/Decisions.md)。

## 6. 终局入口

旧钥匙成功入锁即停追逐；栗子闪现至地下室指定入口，步行到演出点，收刀、解除追逐表现，哭着说 “Please… it's dangerous out there. Don't go.”（全员可听；玩家留步才按 Affection、Anxiety 各追加一句，走开即停；V03-R）玩家可以留步、背对她、折返拿门旁手电或直接进门。真正进入时原 Finale 接管。

## 7. 终局与结局 📍`Finale_Checkpoint` `ending_return_spawn` `ending_b_kuri_wait`
- **终局**：见 Finale.md 和 M7。
- **结局 A**：回到菜单。招牌上的 Sunshine Farm 被擦掉、改写成 FarmSide，台面上变成两只茶杯。她说："You made it, Sunshine! I'm so proud of you." 然后播放 Credits。
- **结局 B**：回到地下室，她从痛苦慢慢变成欣慰："You came back… Let's live like this, together." 封门，播放 Credits，进入自由生活。affection 锁定。现状（会话 E + S2，代码已改、未实机）：传送回地下室的那一刻起《夢灯籠》（前奏垫在欢迎三句和封门音效下面，P1）→ 封门 → 黑幕 → 全屏 Credits → 地窖一幕（缩短）→ 次晨两句后立即 `story:farm_life_begin` → Farm Life；《夢灯籠》整曲跨 Credits 到 Farm Life 不重启。

---

## 8. 日常（Routine）表

她没有剧情任务、也没有反应要处理时，按下面规则选择要做的事：
1. 先处理**需求**：体力低就去睡觉，饿了就去做饭吃饭。
2. 否则从**当前时段可以做的活动**里**按权重随机**挑一个，不连续重复同一件事。

所有活动都**不需要专门的动作**：她走到点位、站在那里，头顶用字幕字体显示英文标签，例如 "Cooking…"。

| 活动 | 标签 | 点位 | 可以做的时段 | 权重 | 时长（游戏分钟） | 体力/游戏小时 |
|---|---|---|---|---|---|---|
| cook（需求） | Cooking… | `kitchen_stove` | 05–22 | 需求触发 | 20 | −6 |
| eat（需求） | Eating… | `dining_table` | 跟在 cook 后面 | — | 15 | −2 |
| till / water | Tending the field… | `farm_field` | 07–18 | 3 | 40 | −8 |
| feed | Feeding the sheep… | `sheep_pen` | 07–17 | 3 | 30 | −6 |
| sweep | Tidying up… | `living_room` | 08–20 | 2 | 30 | −6 |
| read | Reading… | `study_room` | 08–23 | 2 | 45 | −3 |
| tea | Tea time~ | `fireplace` | 14–22 | 2 | 30 | −2 |
| tend_graves | Visiting the graves… | `cemetery` | 16–20 | 1 | 30 | −4 |
| stargaze | Stargazing… | `stargazing_kuri` | 21–01，晴天 | 2 | 40 | −2 |
| sleep（需求） | Zzz… | `study_room` | 见下 | 需求触发 | 睡到醒 | **+11** |

- 表中时长和数值是 activities.csv 当前基线。确认设计要求到达后随机本次时长，按生活需求睡眠/进食，普通活动可被生理需求、Reaction、Story 打断。正式追逃才可强制唤醒，危险茶等自然醒。
- 高好感联络分邀请引路、告知后独行、直接独行，初始建议 25% / 35% / 40%，引路等候上限 20 真实秒。

## 9. 时间轴速查

| 天 | 时间 | 节拍 |
|---|---|---|
| D1 | 08:30 → 09:30 → 12:30 → 13:00 → **14:30–17:30 自由（Flow）** → 17:30 → 19:30 → **21:00 起观星（Flow，3 分钟/秒，以对话说完为准，现稿约 02:24，上限 03:00）** → 晚安、睡觉（不跳时间） | 醒来、开灯换衣、清扫（手镜）、领路（走错到栅栏）、田间教学、下午自由时间、泡茶、扫墓、看星星、晚安 |
| D2 | 08:30 → **08:30–10:30 自由（Flow）** → 10:30 → 11:00 → 11:30–12:00 → **12:00–18:00 自由（Flow）** → 18:00 → 22:00 → 深夜 | 早安、上午自由时间、小羊、收获、做饭吃饭、下午自由时间（她在书房）、壁炉长谈、她离开、调查、她回来 |
| D3+ | 自由流动，08:30 醒 | 任务板、委托、找人和查看、暗中调查、危险茶、正门警报 |

## 10. 台词表格式和 Fish Audio 导出

- `lines.csv` 新增一列 **`tone`**，用英文描述语气，例如 `softly, holding back tears`、`playful, teasing`、`whispering`。
- `.story` 内联写法建议：`say L_id "[joy]Text" tone="softly, holding back tears"`
- **导出 TTS 时**：去掉表情和动作标签，把语气转成 **Fish Audio S2 的方括号自然语言提示**，放在句首，例如：

  ```
  [softly, holding back tears] Please… it's dangerous out there. Don't go.
  ```

- S1 的圆括号写法 `(sad)` 将在 2026-12-31 停用，**不采用**。
- **Export TTS Script 每次全量覆盖**（P1-a 补丁）：先清空 `Story/Data/Export/` 里的旧文件，再导出全部台词。不提供其他格式，也不写 API / 批量生成脚本。
- 注意：我们的 `.story` 已经用方括号 `[joy]` 表示表情。导出时先去掉这些表情标签，再加上语气提示，所以两者不会冲突。

## 11. 新的 NPC 能力和系统扩展（🆕）

| 能力 | 用在哪 | 要点 |
|---|---|---|
| 跑步 | 领路回追、手镜事件、追逐、找人 | Animator 加 Run 状态；NPCMotor 增加 `SetGait` |
| **领路** `lead` | D1 共 7 处，D2 收获 | 四个状态：前进、等待、回追、到达；支持 `require=<条件>`，条件不满足就停下等待并提示 |
| **尾随** `stalk` | D3，control 60–79 | **只避开玩家视野前方一段范围**（视锥 ±55°、12 m 内），不是整个视野；被发现后保持严肃 1 秒，再切换成笑脸；**找不到落点时远远站着看你** |
| 自由模式闪现 | 暂缓 | 地下室入口的剧情闪现仍保留 |
| 追逐的搜寻和巡航 | 追逐战 1、危险茶的持刀追逐 | 见 5.1；最后目击、可达点、庄园归属与入界点 |
| 门感应 | 领路、追逐 | 平时提前开门；**追逐时先在门前停 0.8 秒** |
| 坐、躺、跪三种姿态 | 泡茶、吃饭、壁炉、看星星、扫墓 | 跪姿【待补充】 |
| 道具挂点和接物 | 茶杯、花、刀 | `gift:<item>` 加上手部挂点 |
| 离场 / 回场 | D2 深夜 | 在玩家看不见的路线上走，到达后隐藏 |
| 任务板和委托系统 | D3 | 最多五条，完成自动确认，每天 08:00 清理已完 |
| 死亡演出、身份更替 | 危险茶、追逐战 1 | 视野模糊或红闪，黑屏，换名字 |
| 早安 / 晚安反应 | 每天 | 见 0.3；死后重生的早上改为"已经在床边"（`warp`）；Day 3 起 / Farm Life / Sandbox 由 `mode.free` 触发 |
| **瞬移** `warp` | D1-01 开场、死后的早晨 | 默认只在她和目标点都不在玩家视野（±55°、无遮挡）时执行，5 s 后还看得见就改成走过去；黑屏时可 `onlyUnseen=false` |
| **抬头检测** `player:look_up` | D1-08 | 相机俯仰角 ≥ 45° 持续 3 s 发信号，低于 30° 后可再触发；阈值在 NpcStatsConfig |
| 睡前犯困 | D1–D2 | 见 0.4 |
| **DSL：多选一等待** | D1-02 | `wait_signal A\|B`，命中的是哪一个会写进黑板 `wait.matched` |
| **DSL：等待条件成立** | 播种两样、拿着两样 | `wait_until <条件> [timeout] [hint]` |
| **自动记录信号** | 同上 | 收到的信号自动写成黑板键 `seen.<信号>`；`item_pickup` 和 `item_drop` 自动维护 `held.<物品>` |
| BGM 切换 | 看星星、壁炉、追逐、结局 | Main 的 BGM_Player 上的 `StoryBgmController` 按 cue 订阅 `stargaze:*` / `fireside:*` / `chase:*` / `finale:*` 等信号（V03-B 起另有 farm_work / graves / lunch / investigation / gramophone / reunion 六个 cue，P1 再加 wake_box（起床八音盒）/ ending_a（Ending A 歌曲）两个 cue 和菜单曲 `menuClip`，见 `StoryBgmController.DefaultCues`；clip 由菜单 `FarmSide/Tools/Build/Story/Assign BGM Clips` 按文件名关键词填入）；剧情发出的 `bgm:<id>` 目前没有 cue 订阅；结局 B 歌曲走独占锁（S2）；Q1：观星曲 First Step 也走独占锁（只播一遍、不被 `stargaze:end` 截断、对白 Ducking 照常），稻香从 `farm_work:start` 续播到 `stargaze:start`，见 Systems/Music.md §8 |
| 台词语气列和 TTS 导出 | 全部台词 | 见第 10 节 |
| 心声字幕、睡眠转场、手表 | 全程 | 已在待办清单里 |

**示范**（她亲自演示怎么做）**推迟**：所有教学先用口头说明。以后需要完善时再加。

## 12. 需要的动画清单（请帮忙找，找到后我来核对）

| 必须 | 用途 |
|---|---|
| Idle、Walk（已有） | — |
| **Run** | 领路回追、追逐 |
| **Sitting Idle** | 餐桌、壁炉 |
| **Lying Idle**（仰躺） | 看星星；也用于她在书房睡觉 |
| **Stab**（单手向前刺） | 追逐战 1 抓到玩家 |
| **Crying**（站着或蹲下哭） | 终局入口的哭戏 |
| Wave 或 Happy 类（可选） | 早安、被发现后的圆场 |

| 可以以后再做 | 用途 |
|---|---|
| Kneeling Idle | 扫墓 |
| Drinking（坐着喝） | 泡茶 |
| Sit Down / Stand Up 的过渡 | 坐下和起身 |
| Look Around | 追逐时搜寻 |
| Head Tilt（可以只用表情加头部旋转代替） | 请求时的歪头习惯 |

## 13. 点位与区域总表（和 StoryPoints.md 完全一致）

**B1 补丁审计（2026-11-21）**：逐个核对了 `StoryPointsSetup.Points`、StoryPoints.md 和 Shicheng_NPC 场景里 `StoryPoints` 根节点下的所有点位。保留标准：当前代码 / 脚本 / 配置在用，或本总脉络 v0.3 有明确节拍会用到；删除标准：没有使用方、总脉络里也没有对应节拍。26 个正式点位全部保留（下表）；旧 ID 见「已废弃 ID」，执行 Setup Story Points 时会从场景里直接删除。下面两张表与 StoryPoints.md 里的同名表逐字一致（有测试检查）。

### 正式点位（29 个）

<!-- POINTS:BEGIN -->
| ID | 分组 | 使用者 | 用在哪（总脉络节拍） | 谁在用（代码 / 脚本 / 配置 / 表） | 结论 |
|---|---|---|---|---|---|
| `WakeSpawn` | PlayerSpawns | 玩家 | 每天早上醒来（D1-01、每日早安）、死亡重生、Farm Life 开局（合并了原来的 Day1_PlayerSpawn、Day2_WakeSpawn、FarmLife_PlayerSpawn） | 代码：MenuFarmSpawn.WakeSpawnId、MenuSceneFlow（Day 1 / Farm Life 出生）、MenuConfig.day1SpawnPath | 保留 |
| `Chase1_Checkpoint` | PlayerSpawns | 玩家 | 追逐战 1 被抓后重生（第 5 节） | 代码：DeathCoordinator、MainLineCoordinator、NpcDirector、SleepController；脚本：d3_main.story | 保留 |
| `ending_return_spawn` | PlayerSpawns | 玩家 | 结局 B 回到地下室（第 7 节） | 代码：FinaleConfig、FinaleController | 保留 |
| `bedroom_door` | NPCNavigation | 栗子 | D1-01 开场她从门外进来；每日早安从这里走进来 | 脚本：day1.story intro_wake（warp）、day2.story d2_wake（warp）、reactions.story react_good_morning（goto） | 保留 |
| `bed_side` | NPCNavigation | 栗子 | D1-01 早安、D1-09 晚安、D1-02 开灯换衣、死后早晨她已经在床边（R2-P1：Day 2 起的早安改为 `seek player`，不再固定走到这里） | 脚本：day1.story（intro_wake、d1_goodnight）、reactions.story（react_good_morning 死后分支 warp）；代码：MenuFarmSpawn.BedSideId | 保留 |
| `living_room` | NPCNavigation | 栗子 | D1-03 室内清扫；D2 下午硬闯书房时她把玩家领到这里；日常 sweep | 脚本：day1.story（d1_dress、d1_chores）、reactions.story study_walk_out；表：schedule.csv（sweep） | 保留 |
| `fireplace` | NPCNavigation | 栗子 | 手镜、D2-05 壁炉长谈（坐）；日常 tea | 脚本：day2.story d2_fireside（lead、pose sit）；表：schedule.csv（tea） | 保留 |
| `farmhouse_door` | NPCNavigation | 栗子 | D2-06 离场、D2-08 回场；路线经过点（R1：不再用于 D1-04 领路）；R2-P1：D1-09 观星回农舍的入口（途经点） | 脚本：day1.story d1_goodnight（lead via）、day2.story（d2_leave、d2_return）；表：routes.csv（field_round、night_return） | 保留 |
| `sheep_pen` | NPCNavigation | 栗子 | D2 上午自由时间（喂羊）、D2-02 小羊；日常 feed | 脚本：day2.story（d2_morning、d2_sheep）；表：schedule.csv（feed） | 保留 |
| `sheep_fence` | NPCNavigation | 栗子 | R1：D1-04 故意走错路、停下看小羊（行为点）；D1 下午自由时间她在这里照顾小羊 | 脚本：day1.story（d1_walk、d1_afternoon） | 保留 |
| `farm_junction` | NPCNavigation | 栗子 | R1：D1-04 耕地区与动物区之间的岔路口（途经点，经过不停） | 脚本：day1.story d1_walk（lead via） | 保留 |
| `farm_field` | NPCNavigation | 栗子 | D1-05 田间教学、D2-03 收获；日常 till | 脚本：day1.story（d1_walk、d1_field）；表：routes.csv（field_round） | 保留 |
| `kitchen_stove` | NPCNavigation | 栗子 | D1-06 泡茶、D3-04 危险茶；日常 cook | 脚本：day1.story d1_tea；配置：NpcStatsConfig.cookPoint；表：schedule.csv（cook） | 保留 |
| `kitchen_counter` | NPCNavigation | 栗子 | D2-03 收获后领去厨房、D2-04 做饭教学 | 脚本：day2.story d2_harvest（lead）、d2_lunch | 保留 |
| `dining_table` | NPCNavigation | 栗子 | D1-06 泡茶（坐）、D2-04 吃饭；日常 eat | 脚本：day1.story d1_tea；配置：NpcStatsConfig.eatPoint；表：schedule.csv（eat） | 保留 |
| `stargazing_kuri` | NPCNavigation | 栗子 | D1-08 看星星时她躺的位置；日常 stargaze | 脚本：day1.story d1_stars；表：schedule.csv（stargaze） | 保留 |
| `stargaze_return` | NPCNavigation | 栗子 | R2-P1：D1-09 观星后返回农舍的中转点（途经点，经过不停；避免沿屋角贴墙走） | 脚本：day1.story d1_goodnight（lead via） | 保留 |
| `cemetery` | NPCNavigation | 栗子 | D1-07 扫墓、D2-06 离场的目的地；日常 tend_graves | 脚本：day1.story d1_graves；表：schedule.csv（tend_graves） | 保留 |
| `study_room` | NPCNavigation | 栗子 | **她的夜间住处**（睡觉、阅读）；R1：D2 下午自由时间她在这里坐着休息；D2-08 回场的终点 | 脚本：day1.story d1_goodnight、day2.story d2_afternoon、reactions.story study_walk_out；配置：NpcStatsConfig.sleepPoint；表：routes.csv（night_return）、schedule.csv（read、sleep） | 保留 |
| `knife_rack` | NPCNavigation | 栗子 | 危险茶超时取刀、正式警报首次取刀（工程 D3-05/06） | 脚本：d3_tea.story、d3_main.story | 保留 |
| `task_board_kuri` | NPCNavigation | 栗子 | R2-P1：D1-03 清扫后她提到任务列表（已摆放才走过去，没摆放就原地说）；自由模式介绍任务板时她站的位置（工程 D3-11） | 脚本：day1.story d1_chores（goto optional） | 保留 |
| `basement_entrance` | NPCNavigation | 栗子 | 地下室入口；室内巡航与终局门外演出的候选点，待核可达性 | 代码：ChaseLogic（巡航候选）；脚本：d3_main.story | 保留 |
| `maze_entrance` | NPCNavigation | 栗子 | 正门外的迷宫入口；正门落点候选，迷宫内部不巡航 | 暂无（当前代码 / 脚本均未引用；追逐用 `guard_maze_exit` 与 Estate 区域） | 保留 |
| `maze_return_gate` | NPCNavigation | 栗子 | 迷宫返回门；出口巡航与守候位置由负责人核对 | 代码：ChaseLogic（巡航候选） | 保留 |
| `grave_memory` | StoryAnchors | 双方 | D1-07 扫墓时她面向的墓碑（cemetery 的朝向也对着它） | 暂无（墓碑做好后接入） | 保留 |
| `grave_sora_focus` | StoryAnchors | 栗子 | O2：D1-07 扫墓时她说 Sora 的话前，视线（NPCGaze）转向的 Sora 主墓；没摆放 / 没确认就不转头、直接说 | 脚本：day1.story d1_graves（`look obj:grave_sora_focus`） | 保留 |
| `stargazing_player` | StoryAnchors | 玩家 | D1-08 看星星时玩家的站位提示 | 暂无（抬头检测不依赖它，只作摆放提示） | 保留 |
| `task_board` | StoryAnchors | 道具 | 自由模式任务板放置位置与朝向（工程 D3-11） | 代码：TaskBoardSetup、TaskBoardView | 保留 |
| `sky` | StoryAnchors | 栗子 | D1-08 观星时栗子的仰望视线点；没摆放 / 没确认时跳过 | 脚本：day1.story d1_stars（`look sky`） | 保留 |
| `radio` | StoryAnchors | 栗子 | D2-05 壁炉长谈时收音机方向视线点；没摆放 / 没确认时跳过 | 脚本：day2.story d2_fireside（`look radio`） | 保留 |
| `bookshelf` | StoryAnchors | 栗子 | D2-05 壁炉长谈讲小鹿故事时的书架方向视线点；没摆放 / 没确认时跳过 | 脚本：day2.story d2_fireside（`look bookshelf`） | 保留 |
| `fireplace_focus` | StoryAnchors | 栗子 | D1-04 手镜感谢与 D2-05 壁炉长谈时的炉火视线点；没摆放 / 没确认时跳过 | 脚本：day1.story d1_mirror_thanks、day2.story d2_fireside（`look fireplace_focus`） | 保留 |
| `ending_b_kuri_wait` | EndingAnchors | 栗子 | 终局入口的哭戏、结局 B 重逢（第 6、7 节） | 代码：MenuSceneFlow.Endings | 保留 |
<!-- POINTS:END -->

### 已废弃 ID

<!-- RETIRED:BEGIN -->
| 已废弃 ID | 原因 / 去向 | Setup Story Points 的处理 |
|---|---|---|
| `Day1_PlayerSpawn` | 改名为 `WakeSpawn` | Setup 时自动迁移（保留位置、朝向、确认状态） |
| `Day2_WakeSpawn` | 合并进 `WakeSpawn` | 与 WakeSpawn 同位置（1 cm 内）才自动删除，否则只报告 |
| `FarmLife_PlayerSpawn` | 合并进 `WakeSpawn` | 与 WakeSpawn 同位置（1 cm 内）才自动删除，否则只报告 |
| `mirror_search` | 手镜在扫地时被找到（`item_found:hand_mirror`），不需要独立点位 | Setup 直接删除 |
| `tea_table` | 合并进 `dining_table` | Setup 直接删除 |
| `stargazing` | 拆成 `stargazing_kuri` + `stargazing_player` | Setup 直接删除 |
| `front_gate` | 正门复用 `Zijian_Outdoor/Front Key Gate`；追逐入口用 `maze_entrance` | Setup 直接删除 |
| `front_gate_alarm` | 警报是信号，不是点位；追逐重生用 `Chase1_Checkpoint` | Setup 直接删除 |
| `midnight_cemetery` | 合并进 `cemetery` | Setup 直接删除 |
<!-- RETIRED:END -->

### StoryZones（3 个，P1-a 补丁）

三维盒子区域，放在 `Shicheng_NPC/StoryZones`，摆放方法见 StoryPoints.md「StoryZones」。判定点是玩家头显相机的世界位置（三维包含，含 Y），进出防抖 0.3 s；进出时发 `enter:<zoneId>` / `exit:<zoneId>`，并维护黑板 `player.in.<zoneId>`。禁区被她看见时按 severity 写 suspicion。下表与 StoryPoints.md 的同名表逐字一致（有测试检查）。

<!-- ZONES:BEGIN -->
| ID | 禁区 | severity | 用在哪（总脉络节拍） | 信号 / 黑板 | 摆放约定 |
|---|---|---|---|---|---|
| `study` | 是 | 10 | 她的书房（夜间住处）：D2-07 深夜调查进入书房、D3-03 暗中调查；在这里被她看见 suspicion +10 | `enter:study` / `exit:study`；`player.in.study` | 盒子覆盖整个书房，从地板到天花板；门扇和走廊留在盒子外 |
| `basement` | 是 | 20 | 地下室（保险丝盒、旧门）：在这里被她看见 suspicion +20 | `enter:basement` / `exit:basement`；`player.in.basement` | 覆盖整个地下室，从地板到天花板；楼梯只算下半段，不要伸进一楼 |
| `bedroom` | 否 | 0 | 玩家卧室：晚安（D1-09、每日晚安）、D2-08 回场时玩家在不在卧室的分支 | `enter:bedroom` / `exit:bedroom`；`player.in.bedroom` | 覆盖整个卧室，从地板到天花板 |
<!-- ZONES:END -->

**复用、不需要生成点位**：
- 手镜：`LivingRoom/HandMirror`
- 壁炉卡片：`LivingRoom/MirrorNote`
- 红书：`LivingRoom/RedBook`
- 八音盒：`Bedroom/MusicBox`
- 书房道具：`Study/*`
- 保险丝盒：`Cellar/FuseBox`
- 正门：`Zijian_Outdoor/Front Key Gate`
- 旧门：Finale 的 `EntryGate`
- 终局入口：`Finale_Checkpoint`
