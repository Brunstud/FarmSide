# FarmSide 剧情总脉络（Story Master Outline）

> 版本：v0.1 草案（2026-11-21） · 负责人：Shicheng · 状态：**待审**，审过后再拆成节拍表和 `.story`
> 依据：[KuriCharacterBible.md](KuriCharacterBible.md)（人格和台词规范）、[KuriStateSystem.md](KuriStateSystem.md)（状态）、[FarmSideNarrative.md](FarmSideNarrative.md)（大纲）、[Finale.md](Finale.md) M7（身份和终局）、[StoryPoints.md](StoryPoints.md)（点位）
> 约定：
> - 台词正式版全部用英文，这里只给**关键句和方向**，完整台词在 `.story` 阶段写，并附中文对照。
> - 信号名是**提议**，需要队友确认后实现，汇总在第 9 节。
> - 标 🆕 的是新的 NPC 能力，见第 10 节和 [TODO_Shicheng.md](TODO_Shicheng.md)。

---

## 0. 全局结构

| 幕 | 时间规则 | 她是谁（圣经第 2 章） | 情感目标 | 主导层 |
|---|---|---|---|---|
| Menu | 设备当地时间 | 等了很久的主人 | 期待、被欢迎 | 菜单 |
| Day 1 | **Fixed**：完成任务才跳时间 | 第一层：天真的女孩 | 相信她、喜欢她 | Story |
| Day 2 | Fixed；深夜段 time=free | 第一层 → 第二层 | 依恋，然后第一次发现真相 | Story |
| Day 3+ | **Flow**：1 游戏分钟/秒 | 第二层 → 第三层（按 control） | 表面日常，暗中潜行 | Routine + Reaction，主线节点由 Story 处理 |
| 追逐战 1 | Flow 冻结在夜里 | 第三层：持刀 | 恐惧 | Story |
| 终局入口 | — | 痛苦的挽留者 | 动摇 | Story |
| 终局 / 结局 | — | 不在场 / 祝贺 / 欣慰 | 温馨和不安混在一起 | Finale / Menu |

**贯穿全程的伏笔**（每一条都要让玩家第一遍觉得温暖，重玩时觉得发冷）：
- **Sunshine**：她从不问玩家的名字。手表上刻着名字，她只叫 Sunshine。
- **两只碗 / 两只茶杯**：她的桌上永远摆着第二份。
- **小羊**：她说喜欢小羊，是因为小羊"会留下来"。
- **墓地**：墓碑的数量、新旧。
- **手镜**：照出"另一面"。
- **童谣**：哼唱的旋律 → 书房里的书 → 菜单招牌上的动物涂鸦。

---

## 1. Menu（已实现，补充台词方向）

- 首次进入：*"Welcome to FarmSide. I've been waiting for you so long."*
- 手放在 Start 上：期待；放在 Quit 上：收起笑容，长时间凝视。
- 按下 Start：闭眼转场，进入 D1-01。

---

## 2. Day 1：培养真实的情感

起点：`Day1_PlayerSpawn`，06:30，时钟 Fixed。Story 自动调度，Reaction 只保留温和的几条，没有查看玩家的系统。

### D1-01 醒来 `intro_wake`
- **触发**：`BeginDay1()`。
- **她**：
  - 站在 `bed_side`，面向床。玩家睁眼的一瞬间，她已经在看着你。
  - `wait_player 2.5`，超时 15 秒后催一次。
- **台词方向**：
  - "Good morning, Sunshine!"
  - 玩家对自己是谁一片空白，她安抚：*"It's okay if you don't remember. I'll call you Sunshine. Is that alright?"*
    （这里不等回答，这一点本身就是伏笔）
  - 自我介绍："I'm Kuri. This is my farm."
- **伏笔**：她说 Sunshine 之前，目光在玩家的手表上停留 0.5 秒（`look` 手腕锚点，或者先看玩家的左手）。
- **完成**：`set d1.wake true`，affection +2。

### D1-02 开灯、换工作服 `morning_routine`
- **她**：
  - 指着电灯开关说："It's a bit dark, isn't it? The switch is right there."（看向开关的方向）
  - 等 `light_on:bedroom`。
  - 然后说"Your work clothes are in the wardrobe!"，等 `outfit:work`。
  - 完成后用 lesson 的写法：做错不批评，超时给提示，`fail_soft` 时她帮忙开灯。
- **完成**：她说 "Perfect. Come on, there's lots to do today!" → 🆕**领路**到 `living_room`。

### D1-03 室内清扫 `indoor_chores`（clock jump 08:00）
三个子教学按顺序进行，她在一旁 `stay_near player 3`，同时自己做 `act sweep` 占位动作。

1. **扫地**
   - 她拿起另一把扫帚示范，等 `task_done:indoor_sweep`。
   - **手镜事件**：收到 `item_found:hand_mirror`（扫地扫出手镜）时，打断当前教学插入一个小反应：
     - 她惊喜地跑过来（🆕跑步）："Oh! My mirror! I've been looking everywhere for it. Thank you, Sunshine!"
     - 接着说："Could you put it on the fireplace for now? Let's keep cleaning."
     - 等 `item_placed:hand_mirror@fireplace`；超时就由她自己拿过去放好。
     - affection +3。
   - 圣经 14.3：不能暗示这是她故意安排的。
2. **擦窗**：等 `task_done:indoor_windows`。她在另一扇窗前做 `act wipe`，看到你擦完会夸："You're a natural!"
3. **浇室内植物**：等 `task_done:indoor_plants`。她顺口说："I talk to them sometimes. They never talk back… but they never leave either." → **第一条小伏笔**，说完马上笑。
- **完成**：affection +4，trust 走"交代任务"的速度分档。她说 "Lunch, then the field!"（午饭用黑屏一笔带过）。

### D1-04 领路去田里（clock jump 12:30）
- 🆕**领路**：`farmhouse_door` → `farm_field`。🆕门感应会自动开门。
- **路上闲聊**（领路时随机抽）：天气、小羊在哪、"Watch the step!"。
- 玩家走到反方向时，她会追回来："Hey, the field's this way!"

### D1-05 田间教学 `field_lesson`（13:00）
四个 lesson 连在一起，每个都是一次示范、一个期待的信号，做错会被纠正。

| 步骤 | 示范 | 期待的信号 | 做错时 |
|---|---|---|---|
| 耕地 | `act till` | `tilled:plot_*` | — |
| 施肥 | `act fertilize` | `fertilized:plot_*` | 对没耕过的地施肥 → "Till it first!" |
| 播种 | 她问："Carrots or tomatoes first? …Both! I love both." → **喜好伏笔 1** | `sowed:plot_*:carrot`、`sowed:plot_*:tomato` | — |
| 浇水 | `act water` | `watered:plot_*` | — |

- **完成**：她拍掉手上的土："Look! We did it. They'll be ready by tomorrow." affection +5。

### D1-06 泡茶 `tea_for_kuri`（clock jump 17:30）
- 🆕**领路**到 `kitchen_stove`。她坐到 `dining_table`（🆕坐姿），歪头请求（圣经 7.1 习惯一）：*"Would you… make me some tea? I'd really like that."*
- 玩家：接水 `kettle_filled` → 烧开 `kettle_boiled` → 倒茶 `tea_poured` → 递给她 `gift:tea`（🆕接物：茶杯挂到她手上）。
- **她**：双手接过、小口喝，然后安静 2 秒："…Honey would make it perfect. But this is perfect too." → **喜好伏笔 2**
- **这是情感反转**：之前一直是她照顾你，这一次是你照顾她。affection **+12**。
- **伏笔**：桌上本来就摆着两只杯子。

### D1-07 扫墓 `cemetery_visit`（clock jump 19:30）
- 🆕领路到 `cemetery`。她跪在墓前（🆕跪姿），手里拿着花（🆕道具），先整理花，再开口。
- **墓地布局**：2 块旧家人墓（名字看不清）、#1–#3 的墓（较新，名字是本轮随机的）。Sora 的墓在一旁的花坡上。
- **台词方向**（允许长时间沉默，圣经 27.4）：
  - 家：*"My family's been on this farm for a long, long time."*
  - 墓前："I like coming here. It makes me feel less alone."（圣经 11.2）
  - 如果玩家看向 #1–#3 的墓（视线检测）："…Friends. Good friends." 然后不再多说。
  - 对 Sora 的墓："She stayed till the very end." → **重要伏笔**
  - *"I'm really glad you're here, Sunshine."*
- affection +10。

### D1-08 看星星 `stargazing`（clock jump 21:00）
- 🆕领路到 `stargazing_kuri`。她躺下（🆕躺姿），拍拍旁边的草地："Lie down with me?"
- 玩家站在 `stargazing_player` 附近、抬头 `look_up`（头朝上超过 45°，持续 3 秒）。
- **允许沉默 10–20 秒**，然后她轻声哼两句童谣的旋律（**旋律第一次出现，没有歌词**）。
- 关键句：*"I'm glad you came."*
- 玩家打哈欠，她说："You're sleepy. Let's go home."
- affection +15。

### D1-09 睡觉 `day1_sleep`
- 🆕领路回到 `bed_side`："Sleep well, Sunshine. See you tomorrow."
- 玩家上床 `player_in_bed` → 🆕睡眠转场 → Day 2，06:30，`Day2_WakeSpawn`。

---

## 3. Day 2：共同生活，然后第一次发现真相

### D2-01 早晨 `day2_wake`
- 简化版的醒来：她在床边说 "Morning, sleepyhead!"，提醒"Clothes!"；**不再领路**，直接说"Meet me at the sheep pen!"，然后自己先走。
- 这是信任的表现：开始放手让玩家自己行动。

### D2-02 小羊 `sheep_time`（08:00）
- 她在 `sheep_pen` 等着，摸着小羊（`act feed`）。
- 养殖区还没做好时，这段**只保留台词**，不需要任务。
- **核心台词**（圣经 9.1）：
  - *"This one's my favorite. She follows me everywhere."*
  - *"Sheep are easy to love. They never wander off."*
- 可选任务：喂小羊 `fed:sheep_*`。affection +3。

### D2-03 收获 `harvest`（10:00）
- 她：*"Our first harvest!"*（注意用的是 *our*）
- 等 `harvested:carrot`、`harvested:tomato`。
- 玩家把菜放进篮子：`item_placed:basket`。

### D2-04 做饭、吃饭 `cooking`（12:00）
- 领路到厨房。教学：
  1. 切菜 `chopped:carrot` / `chopped:tomato`
  2. 下锅 `pot_added:*`
  3. 搅拌 `stirred:pot`
  4. 开火 `stove_on`
  5. 洗盘子 `washed:plate_*`
  6. 盛盘 `served:plate_*` ×2
- 两人在 `dining_table` 坐下吃饭（🆕坐姿）。
- 台词方向："I haven't cooked for two in a long time." 停顿一下："…Well. Not in a while."
- affection +8。

### D2-05 壁炉、收音机长谈 `fireside_talk`（clock jump 18:00）⭐ 全篇最重要的情感场景
- 她坐在 `fireplace` 前，请求："Could you light the candles? And the fire?"
  - 等 `candle_lit:*` ×N、`fireplace_lit`、`radio_on`。
- 收音机放起轻音乐。🆕收音机插播一条新闻："…still no word on the missing…"，**她走过去换台**。不评论，回来坐下继续微笑。
- **长谈分三段**，每段之间沉默 5–10 秒，让玩家用视线回应（她看向你，你看向她，就算回应）：
  1. **回忆**：下午茶、照顾刚出生的小羊（圣经 10.2）。
  2. **欣赏玩家**：具体说出你今天做过的事，比如你泡的茶、你种的胡萝卜、你扫出了她的镜子。用黑板上的记录挑出真实发生过的事来说。
  3. **担忧和愿望**：*"Sometimes I worry this is all too good."* → ⭐ *"If only it could stay like this forever."*
- affection **+20**（全篇最高），**anxiety 开始明显累积**。

### D2-06 她离开 `kuri_leaves`（clock jump 22:00，进入 time=free）
- 她起身："It's late. I'm going to visit the graves on the hill. You go to sleep, okay?"
- 她走出 `farmhouse_door` 后 🆕**离场**：走到 `cemetery`，然后隐藏或停在远处。
- 玩家的 🆕**心声**："…That mirror. And the card on the fireplace."

### D2-07 深夜调查（玩家独立行动，她不在场）
- 线索链和信号：
  1. 用手镜照壁炉卡片 → `clue:mirror_card`（现有的 `task_done:clue_mirror_note`）
  2. 抽出红书 → `clue:red_book`
  3. 回卧室关上八音盒，弹出书房钥匙 → `item_pickup:study_key`
  4. 打开书房 → `enter:study`
  5. 解谜、开保险箱 → `safe_open`
- 保险箱里有：照片、终身合同、逃生地图、三条留言。
- **书房里同时埋设**：童谣书、她的作息线索之一。
- 每一步都可以有一句心声提示，作为卡关时的保底。

### D2-08 她回来 `kuri_returns` ⏱
- **触发**：`safe_open` 之后玩家离开书房 `exit:study`。门外传来开门声，她回来了。
- 她从 `farmhouse_door` 走向 `bed_side`，路程约 20–30 秒：
  - 进门时自言自语："Sunshine? Are you asleep?"
  - 走到半路时："I brought you a flower…"
- **成功**：她到达之前玩家已经上床 `player_in_bed`。她轻声说 "Goodnight, Sunshine."，在床边站 3 秒，**再看一眼书房的方向**，然后离开。玩家没法确定她到底知不知道。
- **失败**：她先到，玩家不在床上，她就会去找。被她看到的那一刻：她安静下来（圣经 7.1 习惯二）。
  - "…Why are you up?" 停顿一下，又换上笑脸："You should be in bed."
  - 黑屏，🆕回到检查点：`safe_open` 之后、玩家还在书房里的那一刻。**不算死亡。**
- 睡觉 → Day 3。

---

## 4. Day 3 起：自由生活和暗中调查（时钟开始流动）

### D3-00 规则切换
- 时钟改为 Flow。Routine 按 `schedule.csv` 运行，包括最晚 01:00 睡、最晚 08:00 起。
- 启用完整的状态系统：查看系统、control 等级、危险茶。
- 早上她说："Today's a free day! I've got a few small things for you, if you don't mind?"

### D3-01 宽松任务（随机任务池，可重复）
- 每个游戏上午和下午，她各发布 1–2 个 🆕**交代任务**，带预期时间 T，trust 按完成速度分档。

| 任务 | T（真实秒） | 完成信号 |
|---|---|---|
| 浇田 | 120 | `watered:plot_*` ×N |
| 喂小羊 | 90 | `fed:sheep_*` |
| 扫地 | 120 | `task_done:indoor_sweep` |
| 给她泡茶 | 150 | `gift:tea` |
| 做一道菜 | 240 | `served:*`；用她喜欢的食材 → affection 额外 +3 到 +6 |

- 她自己按日程生活。affection 高时会主动来找你聊天（这是友好的查看，control < 20）。

### D3-02 暗中调查的主线
1. **装保险丝**：
   - 拿着保险丝属于可疑物，detection 涨得更快。
   - 进地下室 → `enter:basement`（禁区）。
   - 装上保险丝 → `fuse_installed`。灯亮了，同时看到那扇旧门。心声："…What's behind that door?"
2. **得到正门钥匙**：`item_pickup:gate_key`。
- **最佳时机**是她睡着的 01:00 到起床前，这正是作息线索暗示的潜行窗口。
- 白天做也可以，但会更容易被发现。

### D3-03 查看玩家的系统（Reaction，持续运行，详见 KuriStateSystem 第 4 节）

| control | 她的方式 | 示例 |
|---|---|---|
| 0–19 | 找人（approach），开心 | "There you are! Want to see the lambs?" |
| 20–39 | 请求 | "Could you stay out of the cellar? For me?" |
| 40–59 | 提醒 | "That's not a place for you, Sunshine." |
| 60–79 | 🆕**尾随**（见第 10 节） | 被发现后："Oh! Hi~ I was just… looking for you!" |
| 80–99 | 🆕**闪现并凝视**（见第 10 节） | 被发现后，从严肃切换成天真："Boo! Did I scare you?" |
| 100 | 危险茶 | 见 D3-04 |

- **被发现的瞬间**：她在禁区附近看到你、detection 涨到 50 时 🆕"嗯？"一声并转头，给你一次收手的机会。

### D3-04 危险茶 `danger_tea`（control = 100 时触发，priority=story）
- 她来找你，速度取决于 control 等级（可能闪现过来）："You look tired, Sunshine. Let's have some tea."
- 🆕领路到 `dining_table`。她坐下、倒茶，**桌上两只杯子**，她自己的那杯不动。
- 玩家拿起茶杯，送到嘴边 `drank:tea`（头部靠近杯子即可判定）。
- **拒绝**：30 秒不喝，她站起来，绕到你身后（闪现）："…Then let me help you." 直接黑屏，结果相同。危险茶**无法回避**，但玩家知道是怎么回事。
- 喝下：视野模糊、变暗 → 🆕死亡 `RecordDeath(Tea)` → 墓地新增墓碑 → 当天早上醒来，**名字换了**。
- **醒来**：她在床边，像什么都没发生过（圣经 7.1 习惯三）："Good morning, Sunshine!" 玩家低头看手表，**名字变了**。

### D3-05 打开正门 → 警报
- `gate_open:front` → 全场警报，进入追逐战 1。

---

## 5. 追逐战 1：她拿着刀

- **开场**（只演一次）：警报响起，她停下手上的事。表情从惊讶变成安静，然后走进厨房 `knife_rack`，🆕拿起刀，眼睛发出红光，表情变凶。玩家可能看到这一幕，也可能没看到。
- **追逐 AI**：
  - 🆕跑步追逐，速度由 anxiety 分档（×0.95 / ×1.05 / ×1.2）。
  - 一路喊玩家，语气也按 anxiety 分档：
    - 低："Sunshine, come back. Please."
    - 中："Where are you going?! SUNSHINE!"
    - 高：喊声里带着哭腔。
  - 追不上时会"看丢"：失去视野 6 秒后，改为搜索路线。
- **抓到**：🆕死亡演出（黑屏，加刀声音效，不展示血腥）→ `RecordDeath(Chase1)` → 回到 `Chase1_Checkpoint`，追逐状态保持。
- **迷宫**（Zijian 负责）：最后绕回另一扇通往庄园的门。路上捡到旧门钥匙 `item_pickup:old_door_key`，心声："This key… the old door in the cellar."
- 跑回地下室，打开旧门 → 已有的 EntryGate 流程，需要手电。

## 6. 终局入口：最后一次挽留

- 玩家拿着手电跨过门槛时，她已经站在 `ending_b_kuri_wait`（入口身后）。**刀不见了，眼里的红光也消失了。**
- 哭戏按 anxiety 分档：
  - 低："Please… it's dangerous out there. Don't go."
  - 中：同一句，带着哭腔，多一句 "I'll be good. I promise."
  - 高：语句断续，蹲下哭泣。
- 她**不会进入**终局房间（圣经 18.3）。玩家进门后，她留在原地。

## 7. 终局与结局

- **终局**：见 Finale.md 和 M7。机器人的层级、线索都由本轮的死亡历史决定。
- **结局 A**：回到菜单。招牌上的标题被擦掉、改写成 FarmSide，台面上变成两只茶杯。她说："You made it, Sunshine! I'm so proud of you. Welcome back." 然后播放 Credits。
- **结局 B**：回到地下室。她从痛苦慢慢变成欣慰："You came back… Let's live like this, together." 封门，播放 Credits，进入自由生活。affection 在此**锁定**，决定之后的行为模板。

---

## 8. 时间轴速查

| 天 | 时钟 | 节拍 |
|---|---|---|
| D1 | 06:30 → 08:00 → 12:30 → 13:00 → 17:30 → 19:30 → 21:00 → 睡觉 | 醒来、开灯换衣、清扫（手镜）、领路去田里、田间教学、泡茶、扫墓、看星星、睡觉 |
| D2 | 06:30 → 08:00 → 10:00 → 12:00 → 18:00 → 22:00（时钟开始流动） | 醒来、小羊、收获、做饭吃饭、壁炉长谈、她离开、深夜调查、她回来 |
| D3+ | 自由流动 | 宽松任务、查看系统、暗中调查、危险茶循环、正门警报 |

---

## 9. 需要队友实现的信号（提议）

命名规则：`动作:对象`。完成整个任务时额外发一个 `task_done:<区域>_<任务>`。

**Yunfan（室内）**

| 用在哪 | 信号 |
|---|---|
| D1-02 | `light_on:bedroom`、`outfit:work` |
| D1-03 | `task_done:indoor_sweep`、`item_found:hand_mirror`、`item_placed:hand_mirror@fireplace`、`task_done:indoor_windows`、`task_done:indoor_plants` |
| D1-06 | `kettle_filled`、`kettle_boiled`、`tea_poured`、`gift:tea`（玩家把杯子递到她手边） |
| D1-09 / D2-08 | `player_in_bed` |
| D2-04 | `chopped:<veg>`、`pot_added:<veg>`、`stirred:pot`、`stove_on`、`washed:plate_<n>`、`served:plate_<n>` |
| D2-05 | `candle_lit:<n>`、`fireplace_lit`、`radio_on` |
| D2-07 | `clue:mirror_card`、`clue:red_book`、`item_pickup:study_key`、`safe_open`；AreaTrigger：`enter:study` / `exit:study` |
| D3 | `item_pickup:fuse`、`fuse_installed`、`item_pickup:gate_key`、`drank:tea`；AreaTrigger：`forbidden_basement` |

**Zijian（室外）**

| 用在哪 | 信号 |
|---|---|
| D1-05 | `tilled:plot_<n>`、`fertilized:plot_<n>`、`sowed:plot_<n>:<crop>`、`watered:plot_<n>` |
| D2 | `fed:sheep_<n>`、`harvested:<crop>`、`item_placed:basket` |
| D1-07 | `enter:cemetery`；墓地布局（见 TODO） |
| D3-05 | `gate_open:front`（触发警报） |
| 追逐战 1 | `item_pickup:old_door_key` |

## 10. 新的 NPC 能力（🆕，详细设计）

### 10.1 领路 `lead`
- **DSL**：`lead <pointId> [near=3] [wait=6] [back=12] [chat=<行组>]`
- **状态机**（全部用**路径距离**）：

| 状态 | 进入条件 | 她的行为 |
|---|---|---|
| 前进 | 玩家离她 ≤ near | 走向目标，速度略微匹配玩家；每 8–12 秒说一句闲聊 |
| 等待 | 玩家离她 > wait | 停下、转身面向玩家；3 秒后催一句（"This way!"） |
| 回追 | 玩家离她 > back，**或者**玩家到目标的距离持续增大超过 3 秒 | 🆕跑步回到玩家身边约 2.5 m 处，说 "Hey, the field's this way!"，然后转回前进 |
| 到达 | 她到达目标 | 站定、面向玩家，`wait_player` 直到玩家到达，然后才开始下一步 |

- 玩家走在她前面也没关系，她照样走到目标。
- 去其他场景的路线要经过门，需要门感应配合。

### 10.2 跑步
- 在 Animator 加一个 Run 状态，用 Speed 参数混合走和跑，NPCMotor 增加 `SetGait(Walk|Run)`。
- 用在：领路时回追、手镜事件、查看时赶过来、追逐战 1。

### 10.3 尾随 `stalk`（control 60–79）
- **目标**：保持在玩家**视野之外**，距离玩家 6–10 m。
- **实现**：
  - 每 0.5 秒在玩家周围采样一圈候选点。
  - 删掉在玩家视锥内（±55°）且视线无遮挡的点，同时删掉**路径会穿过玩家视野**的点。
  - 在剩下的点里选最近、可达的一个。
  - 这相当于"把玩家视线内的点从可选范围里删掉"。不在运行时重新烘焙 NavMesh：在 Quest 上太贵，也不实时。
- **表情**：严肃，不哼歌。
- **被发现**：她进入玩家视锥、视线无遮挡、在 15 m 内，持续 0.3 秒，就算被发现。
  - 先**维持严肃 1 秒**，再切换成开朗。
  - 然后走向玩家，按 affection 选一句圆场的话。
- **不会超时**，直到被发现。
- 剧情任务可以打断尾随；她睡觉时不会尾随。

### 10.4 闪现并凝视 `blink`（control 80–99）
- **触发条件**：同时满足才能闪现：
  - 她自己当前**不在玩家视野内**；
  - 玩家身后 2.5–4 m 有一个合法的落点：在 NavMesh 上、不在玩家视锥内、离墙有空隙。
- **之后**：瞬移过去，`face player`，严肃表情，**一动不动**。
- **凝视期间**：
  - 用一个 `priority=reaction`、不会被其他反应抢占的任务一直占着身体。
  - **Routine 拿不到身体，所以她不会去睡觉**，这就是你要的"连强制睡觉都失效"。
  - 只有剧情任务（比如警报）能打断她。
- **结束**：玩家回头看到她：1 秒后从严肃切换成天真，说一句 "Boo!" 之类的话。
- 玩家走远超过 8 m 而且看不到她时：她会**再闪现一次**到玩家身后。

### 10.5 其他还缺的能力
- **门感应**：她靠近门时门会自动打开，只关她自己开的门。领路必需。
- **坐、躺、跪三种姿态**：用在餐桌、看星星、墓前、壁炉。
- **道具挂点**：手上拿茶杯、花、刀。
- **接物**：玩家递给她的东西被吸到她手上（`gift:<item>` 加上挂点）。
- **离场 / 回场**：她在玩家看不见的地方隐藏或出现。用在 Day 2 深夜。
- **剧情检查点**：Day 2 深夜被发现时回到 `safe_open` 之后；追逐战 1 回到警报处。
- **死亡演出和身份更替**：用在危险茶、追逐战 1。
- **"嗯？"警告**：detection 到 50 时转头并发出声音。
- **眼睛红光和凶狠表情**：用在追逐战 1。
- **玩家心声字幕**、**睡眠转场**、**手表**。
- **自然的视线分配**：在玩家的脸、手、任务对象和环境之间切换（圣经 27.1）。

## 11. 需要新增的点位（审定后再加进 StoryPointsSetup）

| ID | 分组 | 用途 |
|---|---|---|
| `living_room` | NPCNavigation | D1-03 室内清扫时她的站位 |
| `stargazing_kuri` | NPCNavigation | D1-08 她躺下的位置，放在 `stargazing` 锚点旁 |
| `stargazing_player` | StoryAnchors | D1-08 玩家的观星位置 |
| `knife_rack` | NPCNavigation | 追逐战 1 她拿刀的位置 |
| `sheep_pen` 等已有点位 | — | 复用 |

- Day 3 早上重生时，复用 `Day2_WakeSpawn` 作为"每天早上醒来的位置"。
