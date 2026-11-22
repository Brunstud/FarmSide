# FarmSide 剧情总脉络（Story Master Outline）

> 版本：v0.3（2026-11-21） · 负责人：Shicheng · 状态：**待审**，审过后再拆成节拍表和 `.story`
> **R1 节奏改版（2026-11-21，第一轮试玩后）**：Day 1 / Day 2 的时间、路线和可选任务按 [Pacing_Plan.md](Pacing_Plan.md) 调整（自由时间块、汇总信号、`sheep_fence` / `farm_junction`）；详细见 [Day1_BeatSheet.md](Day1_BeatSheet.md)、[Day2_BeatSheet.md](Day2_BeatSheet.md)，进度见 [Progress_R1.md](Progress_R1.md)。
> 依据：[KuriCharacterBible.md](KuriCharacterBible.md)、[KuriStateSystem.md](KuriStateSystem.md)、[FarmSideNarrative.md](FarmSideNarrative.md)、[Finale.md](Finale.md) M7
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
| Day 2（包括深夜） | **Fixed**：全天都不流动 | 女孩 → 女主人 | 依恋，然后第一次发现真相 | Story |
| Day 3+ | **Flow**：1 游戏分钟/秒 | 按 control 分层 | 表面日常，暗中潜行 | Routine + Reaction + 主线 Story |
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
  - 刚死过一次之后：玩家睁眼时**她已经站在床边看着你**（黑屏期间 `warp bed_side`，不检查视野）。
- **晚安**：自由模式（Day 3 起、Farm Life、Sandbox）下，她自己要去睡觉时，如果玩家还没睡，她会先找到玩家（R2-P1：`seek player`，走不到时远远喊一句，不传送）说 "Good night, Sunshine. Don't stay up too late."，然后再去睡。
- **上床**：22:00 以后可以上床睡觉，固定在 **08:30** 醒来。她最晚 08:00 起床，所以每天早上都能说 Good morning。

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
- 首次进入："Welcome to FarmSide. I've been waiting for you so long." 按下 Start → D1-01。

---

## 2. Day 1：培养真实的情感（08:30 起，Fixed；R1：下午 14:30 → 17:30 自由时间；R2-P1：观星 21:00 起 2 分钟/秒 Flow，以对话说完为准，上限 01:00）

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
   - *"Good morning, Sunshine!"*
   - 玩家对自己是谁一片空白，她安抚：*"Don't remember much? That's alright. I'll call you Sunshine — is that okay?"* 不等回答。
   - 她看一眼玩家的手表，0.5 秒后笑着移开目光。
   - *"I'm Kuri. This is my farm. You're safe here."*
4. `set d1.wake true`，affection +2。

### D1-02 开灯（可选）、换工作服（必须） 📍`bed_side`
- *"It's still dim in here… maybe turn on a light?"*（R1：只建议开灯，**不说灯在哪**；床头灯、门边灯两盏都发 `light_on:bedroom`）
- *"And your work clothes are in the wardrobe. Want to change? We've got a fun day ahead!"*
- **逻辑**：开灯是可选的，换衣服是必须的。
  - 等 `light_on:bedroom` **或** `outfit:work`，哪个先到都可以：
    - 先开了灯："Much better! Now, the wardrobe~"，然后继续等 `outfit:work`。
    - 先换了衣服："Oh, you found them already!"
  - 换好衣服就进入下一步。之后再开灯，她会说一句 "Thanks!"。
  - 需要的 DSL 扩展见第 11 节："多选一等待"和"等待条件成立"。
- 完成后说 "Perfect! Follow me~"，🆕领路到 `living_room`。

### D1-03 室内清扫（09:30） 📍`living_room` `fireplace`
**不示范**：她站在 `living_room`，用口头说明来引导，自己做 `act sweep` 并显示头顶标签。

1. **扫地**：*"Let's start with the floor! The broom's leaning by the door. I'll take this side."* 等 `task_done:indoor_sweep`。
   - **手镜事件**：收到 `item_found:hand_mirror`。
     - 她🆕跑过来，惊喜地说："My mirror! I've been looking everywhere for it! Thank you, Sunshine!"
     - 接着说："Could you put it on the fireplace for now? We'll find it a proper home later."
     - 等 `item_placed:hand_mirror@fireplace`，超时就自己说 "I'll do it later." 然后继续。
     - affection +3。
2. **擦窗**：*"The windows next? Give them a spray of cleaner first, then wipe them with the sponge."* 等 `task_done:indoor_windows`（汇总信号：三扇窗都擦完）。她夸具体的事："Look how clear they are!"
3. **浇室内植物（R1：可选）**：擦完窗她顺口提一句 *"Oh, and the plants look a little thirsty… the watering can's by the window, if you feel like it."*，等 20 秒；浇了（`task_done:indoor_plants`）夸一句 "Look at them perk up! Thank you."，没浇也不催。
   - 小伏笔（浇没浇都说）："I talk to them sometimes. They never talk back… but they never leave either." 说完马上笑。
- **扫地、擦窗必须**（各一个汇总信号，剧情不逐项检查）。开灯做了的话，本节开头她提一句（可选任务回响）。
- **完成**：affection +4。她说 "The field's waiting for us!"，**直接衔接下一段**，不处理午饭。
- **R2-P1 任务列表**（只加剧情，不做 prefab）：说完 "The field's waiting for us!" 后，她顺口提一下自己列了一份日常小事（打扫屋子、浇室内植物、照顾田地、看看小羊），放在门边的板子上："Oh, and I keep a little list of everyday things on the board by the door — tidying up, watering the plants, the field, the sheep." / "If you ever have some free time, you could help with one or two. Only if you feel like it~" `task_board_kuri` 摆好了就走过去停一下再说（`goto … optional`），没摆好就原地说；写 `d1.tasklist_mentioned`，然后接 D1-04 领路。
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
- 她说主要农活做完了，去照顾小羊，玩家随意逛逛、无聊就来找她。时钟从 13:00 平滑跳到 14:30，然后 1 游戏分钟 / 秒流动。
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
   6. 倒进茶杯。`tea_poured`
   7. 把茶杯递给坐着的她。`gift:tea`
4. 她接过来（🆕接物）喝了一口，惊喜："…Oh! This is lovely. Honey would make it perfect — but this is perfect too." → **喜好伏笔 2**
   - 喝茶的动作【待补充】，现在先做"接过 → 停顿 → 表情"。
5. 这是情感反转：之前一直是她照顾你，这一次是你照顾她。affection **+12**。
6. **伏笔**：桌上本来就摆着两只杯子。
7. 她起身："There's somewhere I'd like to show you."

### D1-07 扫墓（19:30）【墓地待补充】 📍`cemetery` `grave_memory`
- 🆕领路到 `cemetery`，她面向 `grave_memory`，🆕跪下【跪姿动画待补充，先站着】，整理花。
- **这一段的目的**：让玩家对她产生**亲近、一点点同情，更多的是欣赏**。她坚强、有爱、温暖。话说得半真半假。
- 台词方向，允许长时间沉默：
  - "My family's been on this farm for a long, long time. I'm the only one left to look after it."（坚强）
  - "I like coming here. It makes me feel less alone."（圣经 11.2）
  - 玩家看向 #1–#3 的墓时："…Friends. Good friends." 不再多说。（半真半假）
  - 对 Sora 的墓："She stayed till the very end. She was the kindest person I ever knew."（温暖，也是重要伏笔）
  - "But I'm not sad. Not today. Today I have you." / *"I'm really glad you're here, Sunshine."*
- affection +10。

### D1-08 看星星（21:00）⭐ 剧情大高峰 📍`house_back` `stargazing_kuri` `stargazing_player`
1. 🆕领路，从屋后 `house_back` 绕到 `stargazing_kuri`。
2. 她躺下（🆕躺姿），拍拍身边的草地："Lie down with me?"
3. 玩家站在 `stargazing_player` 附近，抬头超过 45° 并保持 3 秒 → 🆕 **BGM 切换** `bgm:stargazing`。
4. **对话**：问答式，有停顿。
   - 星星的名字（她给星星取名字）。
   - "Do you ever feel like you've been somewhere before?"
   - 哼两句童谣的旋律（第一次出现）。
   - *"I'm glad you came."*
5. 心声："…I'm getting sleepy." 她说："Let's go home."
   - **R2-P1 时间流逝**（取代 R1 的 21:00 → 23:00）：玩家抬头、对话开始时时钟以 **2 游戏分钟 / 秒**流动（全游戏只有这一处例外），星空转得更快（Main 的 StarField 按时钟转，15°/小时）。**以她把话说完为准**（最后一句是玩家心声 "…I'm getting sleepy."），说完 `clock fixed`，**不再跳到 23:00**；时钟上限 **01:00**（她最晚入睡的时间），到了就停住，对话照常说完。台词 + 停顿估算约 90 秒 → 结束在 00:00 前后（校验器估算，超过 01:00 给警告）。越过 24:00 不改 `day`（只有睡眠转场加一天）。
   - 之后要加（S2，不在本轮）：玩家躺下视角、字幕在头顶、观星时锁移动。
6. affection +15。

### D1-09 晚安 📍`stargaze_return` `farmhouse_door` `bed_side`
- 🆕领路回卧室。R2-P1 路线：`stargazing_kuri` → **`stargaze_return`**（中转点，途经不停；避免沿屋角贴墙走）→ `farmhouse_door`（农舍入口，途经）→ `bed_side`。她站在 `bed_side`："Sleep well, Sunshine. See you in the morning~" 然后离开，回 `study_room`。
- R2-P1：**不跳时间**，晚安发生在观星结束的时刻（约 00:00，最晚 01:00）；原来的 `clock jump 22` 已删除（落后两小时以上会绕一整天）。
- 睡前约束见 0.4。上床后睡眠转场 → D2-01。

---

## 3. Day 2：共同生活，然后第一次发现真相（Fixed；R1：上午 08:30 → 10:30、下午 15:00 → 18:00 两段自由时间 Flow）

### D2-01 早安 📍`bedroom_door`
- R1：一开始剧情发出 `day_start:2`（#008，Yunfan 订阅，**由 Yunfan 决定重置哪些环境物品**；剧情自己不重置）。
- 和平时一样，从门外走进来说早安。R2-P1：进门后**找到玩家**（`seek player`，对话距离停下、面向玩家；玩家在床上 = 停在床边最近的可走处），不再固定走到 `bed_side`。"Clothes!" 然后："Today I'll show you how to look after the sheep! I'll head over first — come find me whenever you like." "There are a few new things on the list today, if you feel like it."（R2-P1）"Meet me at the sheep pen — you remember where it is!"
- **不领路**：放手让玩家自己行动，这本身就是信任的表现。

### 上午自由时间（R1：08:30 → 10:30，Flow，现实 2 分钟） 📍`sheep_pen`
- 她自己去羊圈喂羊。提前到羊圈找她 → 立即开始照顾小羊（D2-02）；10:30 还没来 → 她走来找玩家，温柔地说小羊很可爱、邀请一起去看。不瞬移玩家，不连续催促。

### D2-02 小羊（R1：10:30）【养殖区待补充】 📍`sheep_pen`
- 她站在羊圈前，`act feed`，头顶显示 "Feeding…"。
- 台词（圣经 9.1）：
  - "This one's my favorite. She follows me everywhere."
  - "Sheep are easy to love. They never wander off."
- 养殖任务做好之前，这一段只保留台词，然后直接过渡。

### D2-03 收获（R1：11:30） 📍`farm_field`
- R1：**只依赖一个汇总信号 `task_done:harvest`**（Zijian 的农田）。玩家可能在自由时间里就收完了：已完成 → 跳过教学，夸一句 "You've already brought the harvest in? Look at you, Sunshine!"
- 未完成：领到田里，"Our first harvest!"（注意用的是 *our*），建议先浇水再试着收，表现出对收成的期待（两样都种了的话说得更具体）。
- 然后："Let's take them to the kitchen!" 🆕领路到厨房。**不再要求两样都拿在手上**（删除 "We'll need both!"）：玩家可以带自己收的菜，也可以用冰箱里的。

### D2-04 做饭、吃饭（R1：13:00 → 15:00） 📍`kitchen_counter` `dining_table`
- 她站在 `kitchen_counter`（切菜板旁，和泡茶时的 kitchen_stove 不是同一个位置），一步一步口头指导（R1：减少信号检查，不删真实的烹饪互动）：
  1. 切菜 `chopped:carrot`、`chopped:tomato`（迟迟不切或点击她："There's carrot and tomato in the fridge too~"）
  2. 烹饪：她说下锅、开火、搅拌，**只等 `cooked:dish`**（不再分别等 `pot_added:*`、`stove_on`、`stirred:pot`）
  3. 洗两只盘子 `washed:plate_1`、`washed:plate_2`
  4. 盛菜上桌，**只等 `served:dish`**（不再分别等两盘）
- 两人在 `dining_table` 坐下吃饭。聊天的台词方向："I haven't cooked for two in a long time." 停一下："…Well. Not in a while."
- affection +8。午餐结束，时钟跳到 15:00。

### 下午自由时间（R1：15:00 → 18:00，Flow，现实 3 分钟） 📍`study_room`
- 她说有点累，想自己休息一会儿，去**书房**坐着休息。玩家独处：整理房屋、浇花、探索农舍，有机会注意到异常。
- 进书房 → 心声 "She's resting in there. Better not disturb her."；硬闯（还待在里面）→ 她坐在书桌前 "Hm? Did you need something?"，把玩家领到客厅："I'll rest a little longer. Make yourself at home."，自由时间继续（不加 suspicion，detection 略抬）。
- 在门口找到她 / 点击她 → "Oh — you came to get me? Hehe, I must have dozed off."；18:00 她走出书房找玩家（不传送），温柔邀请到壁炉旁坐坐 → D2-05。
- 书房心声在 Day 1 全天和 Day 2 晚上之前都有（"Walking into someone else's room doesn't feel right."），只提示不阻挡；D2-06 起关闭。

### D2-05 壁炉长谈（18:00）⭐⭐ 全篇最大的高峰 📍`fireplace`
1. 她坐在 `fireplace` 旁（🆕坐姿）："Could you light a candle? And the fireplace, too?"
   - 等 `candle_lit:*`、`fireplace_lit`、`radio_on`。
   - 🆕 BGM 切换为收音机音乐。
2. **新闻插播**：收音机播出 "…still no word on the missing—"
   - 她轻声说："Oh, not this one…"，**收音机自己换了台**（剧情发出 `radio:switch`，由收音机订阅）。
   - 她不用走过去，**暗示她能悄悄控制这里的一切**，同时省掉了她走过去换台的动画。
3. **长谈**：这一段一定要长，总共 6 段，每段之间沉默 5–10 秒，玩家用视线回应就算回应。
   1. **回顾这两天**，用黑板上的记录挑出真实发生过的事来说：玩家扫出了镜子、种了胡萝卜、泡的茶。
   2. **她的回忆**：家里的下午茶，第一次看到小羊站起来（圣经 10.2）。
   3. **孤独**：*"It gets so quiet here in winter."*
   4. **曾经有人陪过她**："Someone stayed with me once. For a very long time." 暗指 Sora，但不说名字。
   5. **欣赏玩家**："I don't think I've smiled this much in a long time." 害羞地移开视线（圣经 7.3）。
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
5. 解谜，打开保险箱：`safe_open`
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
- 早安以后，她第一次领路到任务板：*"From today, I'll leave little notes here. If you forget anything, just check the board!"*
- 时钟开始流动，Routine、Reaction 和完整的状态系统全部启用。

### D3-01 委托任务和任务板
- **任务板**（🆕）：同一时间最多 3 个任务。她跑过来当面交代，任务板同步更新。
- **布置规则**：
  - 没有任务时：布置任务是她**最高优先级**的事，以 story 优先级执行。
  - 有 1–2 个任务时：偶尔再布置一个。
  - 有 3 个任务时：不再布置。
- **完成任务**：affection +2 到 +4，trust 按完成速度分档（只升不降，所以做任务没有坏处）。
- **玩家自己主动做的家务**（浇水、扫地）：affection +1。

| 任务池 | T（真实秒） | 完成信号 |
|---|---|---|
| 浇田 | 120 | `watered:plot_*` |
| 喂小羊【待补充】 | 90 | `fed:sheep_*` |
| 扫地 | 120 | `task_done:indoor_sweep` |
| 给她泡茶 | 150 | `gift:tea` |
| 做一道菜 | 240 | `served:*`；用她喜欢的食材，affection 再加 +3 |

### D3-02 找人和查看（详见 KuriStateSystem 第 4 节）
- **找人**由 affection 驱动，**任何时候都成立**：她单纯想你了，来找你聊天。
- **查看方式**由 control 解锁，和找人互不冲突：就算尾随被发现，她照样开心地打招呼、聊天。

| control | 解锁 |
|---|---|
| 0–19 | 无负面效果 |
| 20–39 | **看到**她不喜欢的事时：请求 "Could you not…? For me?" |
| 40–59 | **看到**时：提醒，语气变重 "That's not a place for you, Sunshine." |
| 60–79 | 找人时**有概率**改为🆕尾随。概率随 control 升高 |
| 80–99 | 找人时**有概率**改为🆕闪现并凝视。概率随 control 升高 |
| 100 | 触发危险茶，见 D3-04 |

### D3-03 暗中调查的主线 📍`study_room`（她的夜间位置）
**可疑行为**（只有**她看着你**时 detection 才会上升；她没看到，就什么都不会发生）：
- **出现在她从没带你去过的地方**：书房、地下室。
- **拿着关键道具**：手镜（Day 3 起）、保险丝、书房钥匙、正门钥匙、旧门钥匙。

**主线**：
1. 装保险丝：`fuse_installed`。灯亮了，看到那扇旧门。心声："…What's behind that door?"
2. 拿到正门钥匙：`item_pickup:gate_key`。
- **最佳时机**是她睡着的 01:00–08:00，作息线索会暗示这一点。

### D3-04 危险茶（control = 100，story 优先级） 📍`kitchen_stove`
1. 之后**不再布置其他任务**。
2. 她走到 `kitchen_stove`，站一会儿（头顶显示 "Making tea…"），然后端着茶来找你："You look tired, Sunshine. I made you some tea."
3. **喝**：`drank:tea` → 视野模糊变暗 → `RecordDeath(Tea)` → 当天 08:30 醒来，她**已经站在床边**，名字换了。
4. **30 秒不喝**：她俏皮地说："Hmm? Not sweet enough? Let me add some sugar~" 然后走向厨房 `knife_rack`，**拿的其实是刀**。
5. 拿着刀出现，🆕追逐，速度按 anxiety 分档：
   - 被追上："Then let me help you." → 强制喝下 → 同上（死因仍然是 **Tea**）。
   - 甩掉她：她会一直搜寻，直到找到你为止。
- **设计意图**：不喝在玩法上**可以拖延时间**（比如逃到地下室继续调查），但代价是被持刀追赶。

### D3-05 打开正门 → 警报 → 追逐战 1
- `gate_open:front` → 全场警报。

---

## 5. 追逐战 1 📍`knife_rack` `Chase1_Checkpoint`
- **开场**：警报响起，她停下手上的事，表情从惊讶变得安静。走到 `knife_rack` 拿起刀，**眼睛冒出红光**，表情变凶。
- **速度**（相对玩家，比原方案下调，**玩家直线可以跑得掉**）：

| anxiety | 速度 | 喊叫 |
|---|---|---|
| < 34 | ×0.9 | "Sunshine, come back. Please." |
| 34–66 | ×1.0 | "Where are you going?! SUNSHINE!" |
| > 66 | ×1.1 | 带着哭腔嘶喊 |

- **给玩家的喘息**：不加道具，全靠地形和规则：
  - **过门要停顿**：她在门前先站 0.8 秒，门才打开（门感应的追逐模式）。
  - **转弯会减速**：她的加速度和转身速度比较低，绕障碍物、在迷宫转角能拉开距离。
  - **看丢**：玩家离开她视线 6 秒，她进入**搜寻 → 巡航**（见 5.1），**不会一直守在原地**。
  - **抓住判定**：她距离玩家 ≤ 1 m 并持续 0.4 秒才算抓到，擦身而过不算。
- **抓到**：她举刀，🆕刺下，屏幕红闪，加刺刀音效，黑屏 → `RecordDeath(Chase1)` → 回到 `Chase1_Checkpoint`，继续追逐。
- **迷宫**（Zijian 负责）：最后绕回另一扇通往庄园的门。路上捡到旧门钥匙 `item_pickup:old_door_key`，心声："This key… the old door in the cellar."

### 5.1 看丢以后：搜寻和巡航

目标：让玩家始终感到**她就在附近**，但又**有喘息的机会**。思路参考《异形：隔离》里"压迫感导演"的简化版。

1. **搜寻**（约 8 秒）：跑到最后看见玩家的位置，原地左右环视，然后检查附近一两个转角。
2. **巡航**：在一张**巡航点图**上移动，每次到达一个点后选下一个点：

```
得分 = w1·(距上次巡视过的时间) + w2·(靠近玩家"大致区域"的程度) − w3·(离她的路程)
```

   - **大致区域**：取玩家真实位置，加上 ±15 m 的随机偏移。她不会精准锁定玩家，但总是越转越近。
   - **压迫感曲线**：
     - 刚看丢后的 10 秒，w2 很低，给玩家喘口气。
     - 之后 w2 随时间上升，她会越来越往玩家附近转。
     - anxiety 越高，w2 上升得越快。
   - **必经要道加权**：农舍门、地下室入口、迷宫入口和出口这些咽喉位置，额外加分。玩家要回地下室，就一定会经过她可能出现的地方。
3. **声音线索**（公平性）：巡航时每隔 8–15 秒喊一次（按 anxiety 分档），让玩家听得出她的大致方位。空间音频本身就是压迫感的来源。
4. **听觉**：玩家制造的 `noise` 信号会让她直接改去声源位置搜寻。
5. **重新发现**：一旦看到玩家，立刻切回追逐。

**巡航点**：复用 `farmhouse_door`、`living_room`、`kitchen_stove`、`study_room`、`house_back`、`farm_field`、`sheep_pen`、`cemetery`，另外新增 `basement_entrance`、`maze_entrance`、`maze_return_gate` 三个咽喉点（见第 13 节）。

## 6. 终局入口 📍`ending_b_kuri_wait`
- 玩家拿着手电跨过门槛时，她已经站在入口身后。**刀不见了，眼里的红光也消失了。**
- 哭戏按 anxiety 分三档，从"哽咽"到"哭求"再到"崩溃蹲下"。核心台词："Please… it's dangerous out there. Don't go."
- 她**不会进入**终局房间。

## 7. 终局与结局 📍`Finale_Checkpoint` `ending_return_spawn` `ending_b_kuri_wait`
- **终局**：见 Finale.md 和 M7。
- **结局 A**：回到菜单。招牌上的 Sunshine Farm 被擦掉、改写成 FarmSide，台面上变成两只茶杯。她说："You made it, Sunshine! I'm so proud of you." 然后播放 Credits。
- **结局 B**：回到地下室，她从痛苦慢慢变成欣慰："You came back… Let's live like this, together." 封门，播放 Credits，进入自由生活。affection 锁定。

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

- **邀请玩家**：affection ≥ 67 时，她在开始 tea 或 stargaze 前，有 50% 的概率先去找玩家："Want to look at the stars with me?"
- **作息**：
  - 体力 < 10，或者到了 **01:00**，一定去睡觉。
  - 睡眠中体力 ≥ 90，或者到了 **08:00**，一定起床。
  - 起床时体力约 90，清醒时平均每游戏小时 −5，大约 16 小时后降到 10 → 一般 **23:30 左右睡，07:30 左右起，睡 8 小时**。干重活多的日子会更早睡。
  - 白天体力意外降到 10 以下时可以小睡，这是允许的。
- **22:00–05:00 不做饭**。

## 9. 时间轴速查

| 天 | 时间 | 节拍 |
|---|---|---|
| D1 | 08:30 → 09:30 → 12:30 → 13:00 → **14:30–17:30 自由（Flow）** → 17:30 → 19:30 → **21:00 起观星（Flow，2 分钟/秒，以对话说完为准，约 00:00，上限 01:00）** → 晚安、睡觉（不跳时间） | 醒来、开灯换衣、清扫（手镜）、领路（走错到栅栏）、田间教学、下午自由时间、泡茶、扫墓、看星星、晚安 |
| D2 | 08:30 → **08:30–10:30 自由（Flow）** → 10:30 → 11:30 → 13:00–15:00 → **15:00–18:00 自由（Flow）** → 18:00 → 22:00 → 深夜 | 早安、上午自由时间、小羊、收获、做饭吃饭、下午自由时间（她在书房）、壁炉长谈、她离开、调查、她回来 |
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
| **闪现并凝视** `blink` | D3，control 80–99 | 只在她自己不被玩家看到时才闪现；凝视期间占住身体，不去睡觉；玩家回头后 1 秒才切换表情 |
| 追逐的搜寻和巡航 | 追逐战 1、危险茶的持刀追逐 | 见 5.1；巡航点图、压迫感曲线、喊叫声线索、听觉 |
| 门感应 | 领路、追逐 | 平时提前开门；**追逐时先在门前停 0.8 秒** |
| 坐、躺、跪三种姿态 | 泡茶、吃饭、壁炉、看星星、扫墓 | 跪姿【待补充】 |
| 道具挂点和接物 | 茶杯、花、刀 | `gift:<item>` 加上手部挂点 |
| 离场 / 回场 | D2 深夜 | 在玩家看不见的路线上走，到达后隐藏 |
| 任务板和委托系统 | D3 | 最多 3 个任务，T 分档，任务板显示 |
| 死亡演出、身份更替 | 危险茶、追逐战 1 | 视野模糊或红闪，黑屏，换名字 |
| 早安 / 晚安反应 | 每天 | 见 0.3；死后重生的早上改为"已经在床边"（`warp`）；Day 3 起 / Farm Life / Sandbox 由 `mode.free` 触发 |
| **瞬移** `warp` | D1-01 开场、死后的早晨 | 默认只在她和目标点都不在玩家视野（±55°、无遮挡）时执行，5 s 后还看得见就改成走过去；黑屏时可 `onlyUnseen=false` |
| **抬头检测** `player:look_up` | D1-08 | 相机俯仰角 ≥ 45° 持续 3 s 发信号，低于 30° 后可再触发；阈值在 NpcStatsConfig |
| 睡前犯困 | D1–D2 | 见 0.4 |
| **DSL：多选一等待** | D1-02 | `wait_signal A\|B`，命中的是哪一个会写进黑板 `wait.matched` |
| **DSL：等待条件成立** | 播种两样、拿着两样 | `wait_until <条件> [timeout] [hint]` |
| **自动记录信号** | 同上 | 收到的信号自动写成黑板键 `seen.<信号>`；`item_pickup` 和 `item_drop` 自动维护 `held.<物品>` |
| BGM 切换 | 看星星、壁炉、追逐、结局 | 剧情发出 `bgm:<id>`，Main 的 BGM_Player 订阅 |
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
| `Chase1_Checkpoint` | PlayerSpawns | 玩家 | 追逐战 1 被抓后重生（第 5 节） | 暂无（追逐战是 P3） | 保留 |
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
| `house_back` | NPCNavigation | 栗子 | D1-08 去看星星路上绕屋后的路线点 | 脚本：day1.story d1_stars | 保留 |
| `stargazing_kuri` | NPCNavigation | 栗子 | D1-08 看星星时她躺的位置；日常 stargaze | 脚本：day1.story d1_stars；表：schedule.csv（stargaze） | 保留 |
| `stargaze_return` | NPCNavigation | 栗子 | R2-P1：D1-09 观星后返回农舍的中转点（途经点，经过不停；避免沿屋角贴墙走） | 脚本：day1.story d1_goodnight（lead via） | 保留 |
| `cemetery` | NPCNavigation | 栗子 | D1-07 扫墓、D2-06 离场的目的地；日常 tend_graves | 脚本：day1.story d1_graves；表：schedule.csv（tend_graves） | 保留 |
| `study_room` | NPCNavigation | 栗子 | **她的夜间住处**（睡觉、阅读）；R1：D2 下午自由时间她在这里坐着休息；D2-08 回场的终点 | 脚本：day1.story d1_goodnight、day2.story d2_afternoon、reactions.story study_walk_out；配置：NpcStatsConfig.sleepPoint；表：routes.csv（night_return）、schedule.csv（read、sleep） | 保留 |
| `knife_rack` | NPCNavigation | 栗子 | D3-04 危险茶拿刀、第 5 节追逐战 1 拿刀 | 暂无（P2 / P3） | 保留 |
| `task_board_kuri` | NPCNavigation | 栗子 | R2-P1：D1-03 清扫后她提到任务列表（已摆放才走过去，没摆放就原地说）；D3-00 / D3-01 介绍任务板时她站的位置 | 脚本：day1.story d1_chores（goto optional） | 保留 |
| `basement_entrance` | NPCNavigation | 栗子 | 追逐时的巡航咽喉点（地下室入口，5.1） | 暂无（P3） | 保留 |
| `maze_entrance` | NPCNavigation | 栗子 | 追逐时的巡航咽喉点（正门外的迷宫入口，5.1） | 暂无（P3） | 保留 |
| `maze_return_gate` | NPCNavigation | 栗子 | 追逐时的巡航咽喉点（迷宫绕回庄园的那扇门，5.1） | 暂无（P3） | 保留 |
| `grave_memory` | StoryAnchors | 双方 | D1-07 扫墓时她面向的墓碑（cemetery 的朝向也对着它） | 暂无（墓碑做好后接入） | 保留 |
| `stargazing_player` | StoryAnchors | 玩家 | D1-08 看星星时玩家的站位提示 | 暂无（抬头检测不依赖它，只作摆放提示） | 保留 |
| `task_board` | StoryAnchors | 道具 | D3-01 任务板放置的位置和朝向（任务板 prefab 见 TODO P2） | 暂无（P2） | 保留 |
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
