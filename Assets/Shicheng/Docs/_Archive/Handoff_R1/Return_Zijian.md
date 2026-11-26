> R1 已由队友完成，不再要求（归档，2026-11-24）。

# Zijian → Shicheng · 室外剧情对接回传

2026-11-22 · F2b · 分支 `feature/zijian-story-handoff` · 基于 `800f818`，本次为工作区改动。

**Q4 · 追逐重试：** 真钥匙第一次开正门后，门保持打开。向外穿过仍记录 `HasExited`，回正门检查点可直接再次通过。重放开门或发日期事件不会再触发第一次开门警报。

**Q5 · 地窖真钥匙：** 原 `Front Door Test Key` 就是正门锁引用的刚体，场景中已改名 `GateKey_Front`。地窖 `GateKeySpot` 在 Start、Outdoor 加载完成、所有场景加载完成时尝试放置；首次成功后停止，移除原 30 秒截止。掉落恢复点随真钥匙迁到地窖。

## 1. 实际发出的信号

文件名以下均相对 `Assets/Zijian/Scripts/`。冒号后的参数属于同一字符串；农田 ID 按场景层级顺序固化为 `plot_1` 至 `plot_6`。

| 信号名 | 文件与行 | 成功条件 | 频率 | Console 自测 |
|---|---|---|---|---|
| `tilled:<plotId>` | FarmCareSite.cs:312 | 锄头首次把该轮平土翻成田垄 | 每次成功翻地 | 见 §8 |
| `sowed:<plotId>:carrot` / `sowed:<plotId>:tomato` | FarmCareSite.cs:334 | 地块可播种且成功消耗对应种子 | 每株一次 | 见 §8 |
| `watered:<plotId>` | FarmCareSite.cs:322 | 干燥的已翻地块浇湿 | 每次成功浇水 | 见 §8 |
| `fertilized:<plotId>` | FarmCareSite.cs:342 | 成功施用一份肥料 | 每次成功施肥 | 见 §8 |
| `task_done:harvest` | FarmCareSite.cs:252 | 一株成熟作物收获并清空地块 | 每株一次，上午自由时间也发，产量 2/4 不影响次数 | 见 §8 |
| `gate_open:front` | FarmGateLock.cs:34 | 真钥匙使正门从关变开 | 此次加载首次解锁一次；侧门不发 | 见 §8 |
| `fed:sheep` / `fed:cow` | FarmFeedingWalk.cs:39；动物类型由 FarmAnimalCare.cs 提供 | 动物到达喂食位并完成六秒等待 | 每只、每次完成；同一天可再次喂；摇铃本身不给完成奖励 | 见 §8 |
| `milked:cow` / `sheared:sheep` | FarmAnimalCare.cs:35 | 对相应动物当日首次成功照料 | 每只每天最多一次 | 见 §8 |

## 2. 改动清单

| 类型 | 路径或对象 | 改动 |
|---|---|---|
| 室外脚本 | FarmCare、FarmCareSite、FarmGateLock、FarmAnimalCare、FarmFeedingWalk | 剧情日、成功动作事件、正门检查点重试 |
| 地窖钥匙适配 | `Assets/Yunfan/Scripts/Study/GateKeySpot.cs` | 按加载事件搬运真实钥匙，保留替身和任务回调 |
| 场景 | `Assets/Zijian/Scenes/Zijian_Outdoor.unity` | 6 个稳定地块 ID；隐藏手动次日按钮及标签；保留日期显示、Return Items；正门钥匙改名；迷宫出口内新增钥匙台 |
| 导航 | `Assets/Zijian/Navigation/Outdoor Humanoid NavMesh.asset` | 用实际场景碰撞重新烘焙 |
| 编辑器 | `Assets/Zijian/Editor/` | 更新钥匙命名、农田/牲畜与门的验证预期，新增导航和迟加载检查 |
| Prefab | 本次无新增道具 prefab | 台子为室外场景对象，锚点为空子物体 |

旧门钥匙实体、拾取识别、追逐与检查点传送由 Shicheng 接入；床、室内门和地窖活板门属于 Yunfan。

## 3. 道具

| itemId | 来源 | 实际实例名 |
|---|---|---|
| `gate_key` | Outdoor 场景内已绑定正门的 XR 刚体 | `GateKey_Front`；由地窖搬运，保留原场景层级 |
| `old_door_key` | Shicheng 的 Finale 道具 | 放到 §4 的空锚点；可抓取钥匙名含 `OldDoorKey` |
| `carrot` / `tomato` | `Assets/Zijian/Prefabs/Harvested Carrot.prefab`、`Harvested Tomato.prefab`（同目录） | 采收得到的 Harvested Carrot / Harvested Tomato |

## 4. 场景对象

以下路径从 `Zijian_Outdoor/Outdoor Structure/` 起算。

| 对象 | 层级路径 |
|---|---|
| 正门 | `Locked Tunnel Gates/Front Key Gate` |
| 真钥匙 | `Locked Tunnel Gates/GateKey_Front` |
| 旧钥匙台 | `Exterior Maze/OldDoorKeyPedestal` |
| 放置锚点 | `Exterior Maze/OldDoorKeyPedestal/OldDoorKeySpot`；台面中心，高 1.00 m，up 为世界向上；台面 0.72 × 0.62 m |
| 墓园 | `Communal burial ground`；启用 FarmGraveyard，Capacity = 20；NPC 访问点 `CemeterySora` |
| 室内对象 | 床/枕头、FrontDoor/BedroomDoor/StudyDoor/SecretDoor、地窖活板门、灯/FuseSlot 均由 Yunfan 回传其室内路径 |

## 5. NavMesh

| 项 | 实现与检查 |
|---|---|
| 烘焙范围 | Outdoor Structure 的 Humanoid、Physics Colliders。农舍门口、实际 `farm_field` 点、羊圈、迷宫入口、墓园、观星丘顶均为导航检查目标 |
| 农田 | 田地和六个床站标为 Not Walkable；田面叠加同范围 ModifierVolume 排除下层草地。保留田边步道 |
| 迷宫 | 验证入口到 4 × 3 全部通道中心及取钥匙站位。站位到出口检查 NavMesh 直线，台面另做物理触达检查 |
| 正门 | 移动门扇和临时挡板排除烘焙；洞口无 carving obstacle；关闭时仍由门的物理挡板挡玩家 |
| 地窖楼梯和地板 | 由 Yunfan 管理，本次室外烘焙不包含室内楼层 |

## 6. 床

`player_in_bed:<n>` 的点击频率、n 的来源、`player_out_of_bed:<n>` 与 `task_done:sleep_day1` 的实现由 Yunfan 回传。本次农场只接收剧情日期。

## 7. 日更新

| 问题 | 回答 |
|---|---|
| 订阅和入口 | FarmCare.cs:116–125：启用/禁用时订阅/退订 GameEvents；解析 `day_tick:<n>` 后直接调用 `BeginDay(n)` |
| 起点与幂等 | Day 从 1 开始，开局无需发 tick。n ≤ 当前日直接返回；若跨数天，仅结算最近一晚一次 |
| 结算 | 已施肥或累计浇水两晚的作物成熟；清当日浇水；未浇未施肥会萎蔫；木头至多再生一根；动物按新 Day 重新可照料 |
| 保留 | 日期事件不调用 ResetOutdoorItems，不移动真钥匙、旧钥匙或其他掉落物，不改门锁、保险丝、迷宫道具、已种作物或剧情进度 |

## 8. 自测记录

Unity 6000.5.6f1，已保存场景的 Editor 导航检查和 Play Mode 实测。下列事件来自实际交互组件；测试驱动器只模拟 XR 操作及剧情方发出的日期。

| 项目 / 日志 | 观测与断言 |
|---|---|
| 地块与收获 · `Handoff-FarmAchievementPlayValidation.log` | `[Event] tilled:plot_1` → `sowed:plot_1:carrot` → `watered:plot_1` → `fertilized:plot_1`；第二块为 `sowed:plot_2:tomato`。未成熟采摘无收获事件，过夜后每株只见一次 `[Event] task_done:harvest`，即使再尝试采摘。重复/倒序日期没有重复过夜。 |
| Day 1 → Day 2 · `Handoff-FarmCarePlayValidation.log` | 手动次日入口已隐藏；`[Event] day_tick:2` 后日历显示 DAY 2。已施肥番茄隔夜可采，普通作物只浇一晚仍未成熟；正常浇水两晚可采。 |
| 动物 · `Handoff-FarmAchievementPlayValidation.log` 及 `Handoff-FeedingRingPlayValidation.log` | `[Event] milked:cow`、`[Event] sheared:sheep`；对同一只当日重试未增加事件。一声铃响时无喂食完成事件，四只到位停留后各发一次，共两条 `fed:sheep`、两条 `fed:cow`。 |
| 地窖与正门 · `Handoff-StoryGateKeyValidation.log` | Indoor 先运行 31 个游戏秒，再叠加载 Outdoor。真钥匙出现在地窖，替身隐藏，掉落恢复锚点正确。错误钥匙无事件；正确钥匙产生一条 `[Event] gate_open:front`。跨门、重复用钥匙、重复 `day_tick:3` 和倒序 `day_tick:2` 均未再次报警，也未移动钥匙。 |
| 导航 · `Handoff-StoryHandoffNavigation.log` | `HANDOFF_NAV_PASS`。保存后重新加载 Outdoor 与 Shicheng_NPC，以实际 farm_field 测到六处连通；六块田中心均无可走面；逐个检测 12 个迷宫格中心；门洞直线通过，台子可触达，取钥匙站位可直达出口。 |

批处理入口位于 `Assets/Zijian/Editor/`，分别调用以上日志名对应类的 `Run()`。本地日志目录为 `FarmSide/OutdoorValidation/`。

地窖活板门的掀开方向、下楼与抖动属于 Yunfan 的验收；完整剧情追逐和 Quest 真机体验仍由对应集成测试确认。

## 9. 待回答问题

| 编号 | 回答 |
|---|---|
| Q1 | 同意。六个 ID 按层级首次分配并序列化，运行时重新排序也不会改 ID。 |
| Q2 | 每株成功收获一次；不等其他地块。 |
| Q3a–c | 到喂食位完成六秒计时才算一次；每只每次发 `fed:sheep` 或 `fed:cow`。挤奶/剪毛另发信号，每只每天一次。 |
| Q4 | 首次用钥匙后门持续可通行。`HasExited` 只记出门经历，死亡后回检查点不需要重新拿钥匙。 |
| Q5 | 是真钥匙，现名 `GateKey_Front`。Indoor/Outdoor 任意先后均按加载事件放真钥匙，丢失恢复点一起移到地窖。 |
| Q6 | 1。室外场景初始化为 1；手动次日入口在正式场景隐藏。 |
| Q7 | 同意幂等；重复或倒序日期不重复成熟或刷新动物。 |
| Q8 | 同意；死亡后跳到次日 08:30，只要发新日号就正常过夜一次，保留钥匙与正门解锁。 |

## 10. 给 Shicheng 的接口说明

把 Finale 的钥匙放在 `OldDoorKeySpot` 的世界位置，并使用其朝上方向。Outdoor 只提供台子与锚点；拾取信号由识别实际抓取的钥匙产生。监听农田与动物事件时，应按委托/剧情自己的完成状态消费事件；一次摇铃可能有两只羊分别完成。重试追逐时可直接将玩家送回正门检查点，已开的门不会补发警报。
