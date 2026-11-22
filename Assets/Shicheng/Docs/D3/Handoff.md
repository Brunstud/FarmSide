# D3 交接 · 2026-11-21

**阶段**：Story 开发前的审计与定稿。最近完成 **D3-00**，待负责人验收。当前待执行 **D3-01 时间、状态、睡眠**，推荐 **GPT-6.2 Astra / High**。D3-01 尚未动工。

## 本轮状态

- 仅文档变更。正式体现在项目中的是三层导演、状态/存档/身份与墓园、共享时钟与闭眼转场、日常选择器，以及原 Finale/双结局链。D3 危险茶、共用追逐、正式逃亡、入口演出及可重复委托仍在计划中。
- Day 1–2 的手环、睡眠、中转点、观星由负责人报告完成。代码可见 WristTag 读 Main 时钟、Bedtime、抬头/观星 2 min/s、返程 via。保存场景缺 stargaze_return 的 pointId；实际场景版本和 Quest 的视角/字幕/手环待复验，不重排开发。
- Day 2 末尾当前仍为 `clock flow 1`。Control 仍按历史 Suspicion 积分；ResetForIdentity 与 v2 存档仍有旧 floor；Hunger 以真实秒增长。现有普通睡眠窗口 22–06，睡眠回调总把黑板 day 加一，缺自然跨日与每日 08:00 去重。
- 真实床发 `task_done:sleep_day1`，带一次性/杂务/夜间限制。正式 D3 全天床点击需 Yunfan 对接，01 可用面板 `player_in_bed` 先验证。门锁、迷宫旧钥匙、守候点、部分委托动作及正式手电在后批接入。
- **开工阻塞**：无。待负责人明确的是 08:00 整点是否仍可点击睡眠（Q-01），影响该边界断言；先做窗口两侧和统一日期接口。其余未决项按所属批次解决。

## D3-01 最小阅读集与代码入口

1. [README](README.md) → [实施计划 D3-01](ImplementationPlan.md#d3-01) → [Decisions](Decisions.md) D-02–07、Q-01 → [IntegrationContracts](IntegrationContracts.md)「时间、感知和身份」。
2. [KuriStateSystem](../KuriStateSystem.md) §3、6、10；[Day2_BeatSheet](../Day2_BeatSheet.md) 最后交接。遇到证据差异再看 [D3-00 详报](Progress/D3-00.md)。
3. 相对 `Assets/Shicheng/Story/`：从 `Data/Scripts/day2.story` 末尾、`Core/{StoryClock,SleepRules,Bedtime,NpcState,StorySave}.cs`、`Runtime/{GameClockDevice,NpcDirector,NpcStatsConfig,SleepController}.cs` 及 `Data/NpcStatsConfig.asset` 入手。只读 `Assets/_Shared/Scripts/GameClock.cs` 和 `Assets/Yunfan/Scripts/Bedroom/Bed.cs`。保留 R2P1Tests、P1StateRoutineIdentityTests 和 P3bTests 的兼容用例。
4. 准备四个边界样例：普通过午夜、瞬跳跨 08:00、危险茶挂起禁睡、旧档带非零 floor。使用真实相位 StoryGameplay → day≥3；Sandbox 的 mode.free 不能代替正式相位。

## 最近测试与下一次交接

- D3-00 只做只读源码/场景及文档静态检查。未运行 Unity Test Runner、Play、Quest 或编译。
- 已有 Editor TestResults.xml 记录 317/317 通过（11 月 21 日 14:03 CST，未含 R2P1）；R1 报告另记离线 355 通过/8 失败、联合 50 任务零错零警。两份覆盖不同，均不能证明当前 D3 通过。
- 01 完成后新建 `Progress/D3-01.md`，更新本页、计划、接口及专项文档，写明真床/现场验收缺项并停止。

## M1-lite 完成（NPC 移动手感，仅静态检查，未运行 Unity）

1. **#009 根因（代码推断，未在 Unity 复现）**：站定后的转向由 TurnLeft/TurnRight 剪辑的根旋转开环驱动（>60° 起、<10° 停，无角速度上限、无超时），且要等 1.76 m 的停步剪辑走完才开始，剪辑滞后和过冲会来回转多圈。改动：新增 `Story/Core/NpcMoveMath.cs`（含 `NpcMoveTuning`、`FinalTurn`），改 `Scripts/NPC/NPCMotor.cs`、`Story/Runtime/NpcActor.cs`、`Story/Core/LeadStep.cs`（`IViaGoalActor`）。
   - 行为点（goto/walk/lead 终点/日常/自由时间）进入制动半径后按最短弧、≤120°/s 逐步转向；站定 0.8 s 未到位则吸附，从开始起 3 s 硬上限；容差 0.25 m / 10°。朝向优先级：显式 Face 目标 > `finalFacing`（蓝轴/玩家/不管）。
   - `lead … via` 的点现在只过不停（不制动、不转向），语义不变；只有 `lead via` 能被识别为途经点，其他 goto 一律按行为点。
   - 站立转向剪辑超过 2.5 s 会被切断，改由受控转向收尾，防止转多圈。
2. **#003**：新增 `Scripts/NPC/NpcDoorGate.cs`，由 NPCMotor 调用，只读 NPCDoorSensor 的公开成员，**不需要改 _Shared**。她在门前约 1.0 m 处站定，停顿 0.7 s，门开始开后再等 1.2 s 且门全开才继续；门已开（含玩家开的）不等；玩家抓着门最多等 3.5 s 后放行；追逐模式仍走原 0.8 s 逻辑。
   - 关门：NPCDoorSensor 只在她离门心超过 range+0.4（1.6 m）持续 closeDelay（1 s）后才关，所以"进门前不关、过门后才关"本来就成立，没有单独的 0.6 m 参数，无需补丁。
3. **#011 审计**：真正生效的"跟随距离"是 `follow on`，而 `NpcDirector.cs:744` 每帧把 talk 距离（1.0–2.0 m）写进 `NPCFollowPlayer.talkDistance`，即你看到的约 1.5 m。现改为 `tuning.followDistance = 3.0`，`followResumeMargin = 0.75`（跟随期间替换 restartMargin）。**未改（原因）**：`lead` Near=3 / Wait=6 / Back=12 已是 3 m 且带滞回；`ViaRadius` 1.5 只是途经点判定；`defaultApproachDistance` 1.5 / `seek` 2.5、WaitNear 3 是对话距离；`stay_near` 由脚本给值（FollowMargin 0.25）；`playerGoalRange`、`ArmMargin`、`TeleportDistance` 与跟随无关。
4. **参数位置（一处）**：NPC prefab 上 NPCMotor 的 `Movement feel` → `tuning`（`NpcMoveTuning`）：brakeRadius、finalFacing、maxYawSpeed、positionTolerance、angleTolerance、snapAfterSeconds、maxSettleSeconds、maxClipTurnSeconds、doorHoldDistance、doorPauseSeconds、doorOpenWaitSeconds、doorMaxHoldSeconds、followDistance、followResumeMargin。旧 prefab 会取默认值；新增测试 `Story/Tests/EditMode/M1LiteMoveTests.cs`（纯逻辑）。
5. **Unity 验证（约 5 分钟）**：FarmSide → Debug → Story Signal Panel → Jump To Task。
   - `d1_walk`：领路去田里，到点应逐步转向蓝轴、不转圈（Scene 里选中 NPC，看 NPCMotor 的 FinalFacingSettled）；中途途经点不停。
   - `d1_morning`：她从卧室门进来，应在门前约 1 m 停住，门开后约 1.2 s 才进，进门后才关门。
   - 带 `seek` 的自由时间块：到玩家 talk 距离停稳，不转圈；再用 `follow on` 的任务走开又停下，3 m 附近晃动不应反复启停。
6. **已知限制**：①停步剪辑 `brakeDistance`=1.758（prefab 实测），所以她停在 3.0 m 处，但重新起步要在 3.0+1.76+0.75≈5.5 m 外，达不到字面上的 3.75 m；要做到需缩短/重录停步剪辑。②终点转向期间停步剪辑仍在向前走，路径会略微弯曲，位置误差可能略大于 0.25 m，需实机微调 maxYawSpeed。③终点离门不足约 2.5 m 时不做门前等待。④via 点后若没有紧接的移动步骤，她会走到点上才停。⑤旋转时双脚无转身动画（站立转向 >60° 以外的情况仍用剪辑）。

### 补丁：到点乒乓（仅静态检查，未运行 Unity）

- **根因（代码验证，假设 1+2 成立）**：`TryArrivalTurn` 在刹车剪辑还在位移时就逐帧转身，root motion 沿被拐弯的朝向前进，停下的位置偏离原路径；站立时 `NextWalking` 只要 `remaining > brakeDistance + restartMargin`（约 2.06 m）就重新起步，于是偏出去后再走、再刹、再偏。假设 3 不成立：播放速率不改变剪辑位移，root motion 平滑只会让位移略多；若仍停远，用日志确认。
- **改动**：`Story/Core/NpcMoveMath.cs`（`FinalTurn.Step` 在 standing=false 时原样返回朝向，不转也不吸附；新增 `ShouldRestartAfterBrake`；删除 `maxSettleSeconds`）、`Scripts/NPC/NPCMotor.cs`（到达锁存 `ArrivalLatched`、重启计数、`logArrival` 日志、`AtFinalPoint` 放宽）、`Story/Runtime/NpcActor.cs`（`IsClose` 认锁存）、`M1LiteMoveTests.cs`（替换 2 个用例）。
- **新增参数**（NPCMotor → `tuning`）：`arrivalLatchExtra` = 1.0 m；`maxAutoRestarts` = 2；`logArrival` = 关。
- **规则**：为行为点刹过车且站稳后，只有 `remaining > brakeDistance + restartMargin + 1.0`（约 3.06 m）且重启不足 2 次才再走；否则就地视为到达，并执行最终转向。via、追逐、follow/seek 玩家不受影响。Step 层（goto/lead/free_time）只发一次 GoTo、按 MoveStatus 等待，没有重复发 GoTo，无需改；follow 的 `SetRestartMargin` 在 `OnDisable` 已清除，无残留。
- **取舍**：她刹停后不再自动走过去，也不滑步；正常刹停应离点位 ≲1 m，但锁存带本身是 remaining ≤ 3.06 m，最坏会在这个范围内就地算到达（要收紧就调小 `arrivalLatchExtra`）。
- **Unity 验证**：NPCMotor 勾选 `tuning.logArrival`；Jump To Task 依次跑 `d1_walk`、`d1_morning`、一个 `seek` 自由时间块，Console 里每个 `[NPCMotor-arrival]` 的 `restarts` 应为 0，最多 2，且没有 RESTART 反复出现；用完关掉日志。
- **补丁 2（刹车过晚）**：刹车日志现输出 goalMoving/GoalSpeed/viaGoal/arrivalArmed/hardStop。静态行为点强制 `goalMoving=false`；新静态目标 GoTo 后 1 s 内 `GoalSpeed` 清零，destination 抖动 <0.05 m 忽略（累积后才算位移，移动目标 follow/seek 不受影响）。
- 未发现 Step 每帧重复发同一 GoTo（NpcActor 只对玩家目标按 0.3 s 重发），故未改。
- 若刹车开始时 `remaining < brakeDistance-0.3`，置 `hardStop`：刹停期间丢弃 root motion 位移，不冲过目标（停步剪辑画面仍会播，动画控制器无法绕过，需改 Animator 才能直接切 Idle）。
