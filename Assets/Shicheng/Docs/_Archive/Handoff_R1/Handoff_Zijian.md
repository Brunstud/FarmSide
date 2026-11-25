> R1 已由队友完成，不再要求（归档，2026-11-24）。

# 给 Zijian 的对接清单（室外）

2026-11-22（F2b 修订）· 来自 Shicheng · 只写你要做的 · 信号名**区分大小写**，一律 `GameEvents.Raise("…")`，没有额外载荷（参数写在冒号后面）。

## A. 为什么要做

栗子靠室外信号推进 Day 1 的农田教学、Day 2 的收获，以及 Day 3 的正门警报 → 追逐 → 旧门钥匙。你们的农田和大门目前**不发任何 `GameEvents`**（`Zijian/` 全部脚本里没有一处 `GameEvents.Raise`），这些步骤现在全靠我用调试面板手动模拟。**不做 = 剧情停在"等待"**：Day 1 播种、Day 2 收获过不去；Day 3 正门被打开也没有警报，追逐战 1 永远不会开始；作物也不会随剧情过夜成熟。
**P0** 主线必需 · **P1** 体验必需（缺了会卡顿或台词对不上，但不断）· **P2** 加分。发信规则：只在动作**成功**时发；"1"= 一次就够，"↻"= 每次都发。

## B. 信号表

| 优 | 信号 + 示例（直接复制） | 何时发 · 加在哪 | 次数 | 没做的后果 |
|---|---|---|---|---|
| P0 | `GameEvents.Raise($"sowed:{plotId}:{(tomato ? "tomato" : "carrot")}");` → 如 `sowed:plot_1:carrot` | 播种成功 · FarmCareSite.cs:327（`state.planted = true` 之后） | ↻ | Day 1 卡在播种 |
| P0 | `GameEvents.Raise("task_done:harvest");` | 一株成熟作物收获成功 · FarmCareSite.cs:247（`CollectCrop` 之后）。玩家在上午自由时间提前收完也要发 | ↻ 每株 | Day 2 卡在收获；"收获委托"完不成 |
| P0 | `GameEvents.Raise("gate_open:front");` | 正门被钥匙**打开**的那一刻 · FarmGateLock.cs:28–33（见 D） | 每次开一次 | **Day 3 追逐战 1 不会触发**，之后的旧钥匙 / 地下室 / 终局全断 |
| P0 | **迷宫里放钥匙的台子**（场景任务，见 G.0）；旧门钥匙拿起时由**我们**发 `item_pickup:old_door_key` | 玩家抓起台子上的旧门钥匙 | — | 迷宫里没有放钥匙的地方，进不了旧门 |
| P0 | **你订阅** `day_tick:<n>` → 调 `FarmCare.BeginDay(n)`（见 E） | 每次越过 08:00 | — | **作物不会随剧情日期成熟**（现在只有场景里那个要玩家手按的 FarmDayButton 会调 `NextDay`），Day 2 收不了 |
| P1 | `GameEvents.Raise($"tilled:{plotId}");` | 翻地成功 · FarmCareSite.cs:303 | ↻ | 她提醒两次后照常继续 |
| P1 | `GameEvents.Raise($"fertilized:{plotId}");` | 施肥成功 · FarmCareSite.cs:336 | ↻ | 同上 |
| P1 | `GameEvents.Raise($"watered:{plotId}");` | 浇水成功 · FarmCareSite.cs:317 | ↻ | 同上；"浇水委托"完不成，少 +1 好感 |
| P1 | 正门钥匙命名（我们发 `item_pickup:gate_key`） | 场景里的 `Front Door Test Key` 不含 `GateKey`，认不出（见 F） | — | 目前由 Yunfan 的 `task_done:get_gate_key` 兜底，不断 |
| P2 | `GameEvents.Raise("fed:sheep");` | 喂羊成功（具体名字和时机见 Q3） | ↻ | "喂小羊委托"完不成 |

`plotId` = `plot_1`、`plot_2`…（地块编号，**必须是 `plot_<数字>` 形式**）。

## C. 你们已经在发的信号

**我们已经和你们一致，你们不需要改任何已有信号**：`Zijian/` 里没有任何 `GameEvents.Raise`，不存在名字冲突，只需按 B 新增。

**请回答：**
- **Q1** 地块编号：`FarmCareSite` 没有编号概念。建议加一个 `plotId` 字段，默认按 Hierarchy 顺序 `plot_1…`；可以吗？
- **Q2** 收获：我们要"每株成功收获发一次 `task_done:harvest`"（剧情只需要第一次，其余给委托用）。还是你想"所有作物都收完才发"？

## D. 已知缺口

**1. 正门开门信号（P0）**。在 FarmGateLock.cs:28–33 的 `TryUseKey` 里，从"关着"变成"打开"的那一次发（只加 3 行）：

```csharp
public bool TryUseKey(Rigidbody key)
{
    if (rule != GateRule.FrontKey || HasExited || key == null || key != requiredKey) return false;
    bool wasOpen = IsOpen;
    if (!wasOpen) FarmActionAudio.Play(FarmActionAudio.Cue.Unlock, this, key.worldCenterOfMass);
    SetOpen(true);
    if (!wasOpen) GameEvents.Raise("gate_open:front");   // 每次开只发一次
    return true;
}
```
我们这边对重复的 `gate_open:front` 只处理第一次，所以加了不会冲突。别的门（`OutsideOnly` / `OutsideLatch`）**不要**发。
- **Q4** `HasExited` 一旦玩家走出去，正门就永久关闭、`TryUseKey` 返回 false（FarmGateLock.cs:30、:53）。Day 3 玩家被抓后我们会把他送回"正门检查点"。重来时门要保持"钥匙已解锁、能再次通过"——现在的 `HasExited` 会不会卡死？需要怎么改？

**2. `fed:<动物>` 的具体信号名需要你定（P2）**：
- **Q3a** 哪个动作算"喂成功"？点击召唤环（FarmFeedingRing.cs:10–14），还是动物走到喂食点停满 6 s（FarmFeedingWalk.cs:32–37）？
- **Q3b** 名字：`fed:sheep` / `fed:cow`？每只一次还是每天一次？
- **Q3c** 挤奶（FarmAnimalCare.cs:20–32）和剪毛要不要发？（初始委托池里有"挤牛奶"，建议 `milked:cow` / `sheared:sheep`，你定。）

## E. 日更新（P0）

**我们的事实**：`day_tick:<n>`，n = 新的剧情天数，每次越过 08:00 发一次（含睡过去 / 自然流逝 / 死亡后跳到的 08:30；Day 1–2 只在玩家睡觉那次发，Day 3 起每个 08:00 都发）。**起点**：Day 1 开局 = 1（不发 `day_tick:1`）；睡过第一晚发 `day_tick:2`（= Day 2 早晨），再睡发 `day_tick:3`（= Day 3），之后 4、5…。你的 `FarmCare.Day` 起点也是 1（FarmCare.cs:9），所以 **n 直接等于你的 Day，不用换算**。

**你代码里的现状（已核对）**：`BeginDay(int day)`（FarmCare.cs:118–125）对 `day <= Day` 直接忽略，所以重复 / 乱序发送安全；跳过多天只结算**一次** `FinishDay`（:121–122，每块地只记最近一天）。**唯一的调用处**是 FarmDayButton.Press → `NextDay()`（FarmDayButton.cs:48，Zijian_Outdoor.unity:9603、:24077 两个实例，场景里要玩家手按），所以**作物不会随剧情过夜成熟**。成熟规则（FarmCareSite.cs:88–93）：施过肥或浇水满两晚 → 成熟；当晚没浇水也没施肥 → `wilted`。Day 1 播种 + 施肥 → 睡一晚（`day_tick:2`）→ Day 2 就能收。动物照料标记（FarmAnimalCare.cs:16–30）、木头重生（FarmCareSite.cs:72–86）都挂在同一个 `BeginDay` 上。

**方案 A（推荐）**：你在 FarmCare 里订阅，收到后调用已有的 `BeginDay`；防重入靠 `BeginDay` 自带的 `day <= Day` 检查：
```csharp
void OnEnable()  => GameEvents.OnEvent += OnEvent;      // FarmCare.cs 里新增三个方法，共 5 行
void OnDisable() => GameEvents.OnEvent -= OnEvent;
void OnEvent(string id) { if (id.StartsWith("day_tick:") && int.TryParse(id.Substring(9), out var n)) BeginDay(n); }
```
**同时**请在正式场景里禁用 / 隐藏 FarmDayButton（否则玩家按一下 `Day` 就比剧情快一天，之后 `day_tick` 对不上）。
**方案 B（备选）**：你告诉我公开方法名（现成的 `FarmCare.BeginDay(int)`），我加一个小适配器 `FindAnyObjectByType<FarmCare>().BeginDay(n)`——会引入对你类名 `FarmCare` 的编译依赖，所以优先方案 A。

| 该重置（`BeginDay` 里已有，不用另写） | **不能重置**（主线进度，死亡后也保留） |
|---|---|
| 作物成熟计算、浇水标记、动物当日照料标记（按 `farm.Day`）、木头重生 | 正门锁状态（`IsOpen` / `HasExited` / 钥匙已解锁）· 正门钥匙和旧门钥匙的位置（别被日更新放回原处；`FarmKeyRespawn` 的掉落保护保留即可）· 迷宫里的物品 · 田里已有的作物进度 · 已完成的主线进度 |

我们的规则：死亡后（含茶死亡跳到次日 08:30）作物照常过一天，门和钥匙状态不变；死亡时玩家手里的关键物品由我们释放在死亡处，你不用管。
- **Q6** 你的"天"计数从哪个值开始？（代码是 1：FarmCare.cs:9；主场景里有没有别处改过它？）
- **Q7** `BeginDay` 是否幂等？（代码：是，`day <= Day` 直接返回，FarmCare.cs:120；FarmCarePlayValidation.cs:569–570 也在测。请确认你认可这个行为。）
- **Q8** 死亡后跳到的 08:30 也算新的一天（我们会发 `day_tick:<n>`），作物会多过一天——你同意吗？`FarmCare.ResetOutdoorItems()`（:94）日更新时**不要**调用，除非你确认它不会动钥匙。

## F. 道具 prefab

物品靠**名字含关键词**识别（大小写不敏感，会检查物体及其上 3 层父物体的名字），关键词只能出现在对的物体上，也别放进父物体名。

| itemId | 名字必须含 | 现状 | 用在哪 |
|---|---|---|---|
| `old_door_key` | `OldDoorKey` | **钥匙由 Shicheng 在 Finale 场景里放到你的台子上，你不用做钥匙 prefab** | 追逐战 1：迷宫里捡到，插进旧门 |
| `gate_key` | `GateKey` | ⚠ 现在叫 `Front Door Test Key`，认不出 | 拿着算可疑；真正拿到由 Yunfan 的信号兜底 |
| `carrot` / `tomato` | `Carrot` / `Tomato` | ✅ `Harvested Carrot` / `Harvested Tomato` | 递给她算礼物（+好感） |

- **`GateKey`**：把正门那把钥匙改名成含 `GateKey` 的名字（如 `GateKey_Front`），`FarmGateLock` 引用不受影响。
- 注意：`Carrot Seed Packet` / `Ripe Carrot` / `Carrot Plants`（番茄同理）名字里也含关键词，会被当成 carrot 道具。目前剧情没有依赖它们，可暂时不改。
- **Q5** `Front Door Test Key` 是正式的正门钥匙吗？另外 Yunfan 的 GateKeySpot 只在 Start 后 **30 秒内**把真钥匙搬进地窖（GateKeySpot.cs:22、:27）；Quest 上 Outdoor 加载晚于 30 s，钥匙会留在院子里，地窖里只剩替身 → 主线断。你们俩商量改成"Outdoor 加载完成后再搬"（`SceneBootstrap.AllScenesLoaded` 可用）。

## G. 场景改动

0. **【P0 新增】迷宫内部、靠出口一侧，造一个放钥匙的台子**：
   - 台子物体命名 **`OldDoorKeyPedestal`**；台面中心放一个**空子物体 `OldDoorKeySpot`**（朝上，即它的 `up` = 世界向上，作为钥匙摆放锚点）。
   - 台子在 **NavMesh 可达处**，玩家拿钥匙后**一步就能走向出口**（台子和出口之间不要有挡路的墙 / 障碍）。
   - 台面大小能放下一把钥匙（建议 ≥ 0.3 × 0.3 m），玩家手能够到：**台面高度约 0.9–1.1 m**。
   - **钥匙本身由 Shicheng 在 Finale 场景里放，你不需要做钥匙 prefab。** 请在回传文档里给出台子在场景里的**层级路径**。
1. **农田移出 NavMesh**：给农田地面 / 田垄加 `NavMeshModifier`，Area 设 `Not Walkable`，然后重新烘焙 `Outdoor Humanoid NavMesh`。烘完请确认**仍然连通**：农舍 ↔ 农田（田边步道）↔ 羊圈 ↔ 迷宫入口 ↔ 墓园 ↔ 观星点。她白天要去 `farm_field` 点，点在田边步道上，不要被一起挖掉。
2. **迷宫内部 NavMesh 必须连通**：追逐战 1 她会直接追进迷宫，迷宫入口到各通道、到钥匙台子（`OldDoorKeyPedestal`）、到迷宫出口都要有路径。
3. **正门洞口不要 Carve**：`Front Key Gate` 的挡板 / 门扇不要带会 Carve 的 `NavMeshObstacle`，门打开后洞口必须可走（和室内门同理）。
4. **`IGraveyard`**：你的 `FarmGraveyard` 已实现接口并自动注册（FarmGraveyard.cs:7、:21），**只需你确认**它在正式的 Outdoor 场景里启用着、容量 20 就是你要的。

## H. 测试方法

Play 后每个信号都会在 Console 打 `[Event] <信号名>`，看名字对不对即可；完整 Main 场景里还可开 **FarmSide → Debug → Story Signal Panel → 日志 Log**：来源 `scene` 就是你们的代码发的（`panel` 是我手动模拟的）。日更新：Console 看到 `[Event] day_tick:2` 后，作物应按"施肥 / 浇水满两晚 → 成熟"长大。NavMesh：Scene 视图打开 AI → Navigation 检查连通；追逐的实际走位我这边测。

## I. 完成后请留给我们的回传文档

做完后复制 [Handoff_Return_Template.md](Handoff_Return_Template.md)，填好，命名 **`Return_Zijian.md`**，放在 `Docs/Handoff/`，然后通知我。重点：实际发出的信号（文件:行号、一次还是可重复）、**`OldDoorKeyPedestal` / `OldDoorKeySpot` 的场景路径**、`GateKey` 改名、NavMesh 变更与连通测试、日更新（是否订阅了 `day_tick`、调用了什么）、对 Q1–Q8 的回答。先答 Q4、Q5 对我最有用（它们会影响 Day 3 的重来流程）。谢谢！

## J. 木头与石头（P1，I-C 任务板）

Day 1–2 的任务板（门边 `task_board`）要显示 `Wood 0/5`、`Stone 0/3` 两条带计数的可选任务。你的回传里没有这两个信号，我这边 grep 了 `FarmCare` / `FarmCareSite`：`CollectWood()`（FarmCare.cs:153，由 `FarmCareSite.HarvestLog` 调用）和 `CollectStone()`（FarmCare.cs:154，由石头 `Kind.Rock` 的挖取分支调用）只改库存、**不发事件**；木头 / 石头也不是可抓取物品（原木是 `selectEntered` 的 XRSimpleInteractable），所以 `item_pickup:` 通道认不出来。请在这两处各加一行 `GameEvents.Raise`：

| 信号（逐字） | 时机 | 频率 |
|---|---|---|
| `collected:wood` | 每收集 1 根木头（`HarvestLog` 成功的那一次，和 `farm.CollectWood()` 同时） | 每根一条，可重复 |
| `mined:stone` | 每挖到 1 块石头（`Kind.Rock` 分支里 `remaining--` 成功的那一次，和 `farm.CollectStone()` 同时） | 每块一条，可重复 |

板子按"收到 1 条 +1"计数（木头满 5、石头满 3 打勾；每天 08:00 `day_tick` 归零，Day 1 的两条在 Day 2 继续出现），**不看库存**，所以你不需要保证每天的可用量刚好够：只要原木 / 石头每天加起来至少有 5 / 3 个可拿即可（上限由你定，板上的目标数在我这边可改）。新增信号请在回传里补一行（文件:行号、一次还是可重复）。

## K. 篮子 / 收获包（说明，无需动作）

我们 grep 过：场景和代码里**没有**名字含 `Basket` 的物体，但有你的可抓取 **`Harvest bag`**（`Prefabs/Harvest bag stand.prefab`、`FarmHarvestBag`，提示牌 `HARVEST BAG`），作物放进去会随包带走。所以 Day 2 收获时她只弹一句心声"…I could carry these back in the bag."，**不需要你另做篮子**。放入包里没有信号，我们不做反馈；若你想要，可以在 `FarmHarvestBag.OnTriggerStay` 把作物收入包时发一条 `packed:<crop>`，我们再接。
