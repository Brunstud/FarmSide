# D3 交接 · 2026-11-21

**阶段**：Story 开发前的审计与定稿。最近完成 **D3-00**，待负责人验收。当前待执行 **D3-01 时间、状态、睡眠**，推荐 **GPT-6.2 Astra / High**。D3-01 尚未动工。

## 本轮状态

- 仅文档变更。正式体现在项目中的是三层导演、状态/存档/身份与墓园、共享时钟与闭眼转场、日常选择器，以及原 Finale/双结局链。D3 危险茶、共用追逐、正式逃亡、入口演出及可重复委托仍在计划中。
- Day 1–2 的手环、睡眠、中转点、观星由负责人报告完成。代码可见 WristTag 读 Main 时钟、Bedtime、抬头/观星 2 min/s、返程 via。保存场景缺 stargaze_return 的 pointId；实际场景版本和 Quest 的视角/字幕/手环待复验，不重排开发。
- Day 2 末尾当前仍为 `clock flow 1`。Control 仍按历史 Suspicion 积分；ResetForIdentity 与 v2 存档仍有旧 floor；Hunger 以真实秒增长。现有普通睡眠窗口 22–06，睡眠回调总把黑板 day 加一，缺自然跨日与每日 08:00 去重。
- 真实床发 `task_done:sleep_day1`，带一次性/杂务/夜间限制。正式 D3 全天床点击需 Yunfan 对接，01 可用面板 `player_in_bed` 先验证。门锁、迷宫旧钥匙、守候点、部分委托动作及正式手电在后批接入。
- **开工阻塞**：无。待负责人明确的是 08:00 整点是否仍可点击睡眠（Q-01），影响该边界断言；先做窗口两侧和统一日期接口。其余未决项按所属批次解决。

## D3-01 最小阅读集与代码入口

1. [README](README.md) → [实施计划 D3-01](../_Archive/D3_ImplementationPlan.md#d3-01) → [Decisions](Decisions.md) D-02–07、Q-01 → [IntegrationContracts](IntegrationContracts.md)「时间、感知和身份」。
2. [KuriStateSystem](../Design/KuriStateSystem.md) §3、6、10；[Day2_BeatSheet](../Design/Day2_BeatSheet.md) 最后交接。遇到证据差异再看 D3-00 详报。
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

## Debug-lite 完成（仅静态检查，未运行 Unity、未跑测试）

1. **改动文件**：`Story/Core/Director.cs`（`InterruptRoutine()`、`Suspended`、`IDebugBodyActor`）、`Story/Runtime/NpcActor.cs`（`ForceClearBody`：停步/站起/清标签/放手）、`NpcDirector.cs`（Sandbox 与 debugStart 默认 Routine 关，仅 Editor/Dev Build；`HoldRoutine`）、`StoryDebugController.cs`、`Story/Editor/StorySignalPanel.cs`、新测试 `Story/Tests/EditMode/DebugLiteTests.cs`（3 例，纯逻辑）。DSL / 对白 / 状态数值未动，正式 Day 1–3 不变。
2. **面板位置**：FarmSide → Debug → Story Signal Panel →「推进 Advance」区顶部：`Mode` 状态行（Routine On/Off · Follow On/Off）+ 一排 `Routine: Off/On`、`Interrupt Routine`、`Follow Mode: Off/On`。默认：Sandbox 里 Routine 关、Follow 关。
3. **打断**：Jump To Task / 发信号（含 Held 勾选、Signals 列表）/ 状态滑条 / Set key / 模拟死亡 / 时钟跳转，启动前先关 Follow、立即中断 Routine（Routine 无"不可中断"态，睡觉/`act` 也一律强制清理）。
4. **Unity 3 分钟验证**：①进 Sandbox，确认她站着不自己干活，Mode 显示 Routine Off。②点 `Routine: On`，等她开始活动（走/坐/拿东西）→ 选任一 Story 任务点 Jump，她应当帧内停下并起身、头顶标签和手持物消失后开始剧情；再试 `Interrupt Routine`（她停住，5 s 内不选新活动）。③开 `Follow Mode`，走几步看她保持约 3 m 跟随、不说话；关闭 → 她原地停下，Routine 开关回到开启前的值。开着 Follow 点 Jump，应先自动关 Follow 再跳。
5. **已知限制**：VR 调试面板（F12）未加这三个控件；Follow 开启会 Abort 当前 Story 任务（关闭后若该任务仍满足条件会从头再来）；Routine 开启时被打断后 5 s 内不再选活动，之后按日常表重新选；坐/躺的起身走 0.9 s 起身剪辑，不是瞬间；沙盒里 Routine 关时，Dev Build 只能靠 Editor 面板打开。

## A 完成：Day 3 时间 / 状态 / 睡眠 / 死亡基础（未开 Unity；用 Unity 自带 Roslyn 离线编译 Core+Tests 通过，离线跑 EditMode 440 过 / 9 败：8 例为 JsonUtility/Debug 原生调用无法离线，1 例 DebugLiteTests.InterruptRoutine… 与本批无关）

1. **改动**：Core `StoryClock`（`FlowMinutesPerSecond`）、`FreeTime`、`Steps`（ClockStep）、`TalkEstimate`、`StoryValidator`、`SleepRules`、`NpcState`、`StorySave`、`DailyRoutine`；新 `Core/DayService.cs`、`Identity/DeathCoordinator.cs`；Runtime `NpcDirector`、`SleepController`、`StoryDebugOverlay`；Editor `StorySignalPanel`；`Finale/Runtime/CopyRegistry.cs`（Finale 死亡改走统一入口）；`day1.story`、`day2.story`、`NpcStatsConfig.asset`；Docs `Pacing_Plan.md` §9、`Day2_BeatSheet.md`（只改时刻）。
2. **参数（NpcStatsConfig）**：`freeClockMinPerSec`=3（取代 idleMinutesPerSecond，全游戏唯一流速）、`hungerPerGameHour`=6（取代 hungerRate）、`controlPerDiscovery`=15（取代 controlRate/controlSuspicionFrom）、`controlCapOnDeath`=80、`anxietyCapOnDeath`=80；删除 trustStepPerIdentity、trustMin、controlFloorPerTeaDeath。常量：`SleepRules.FreeSleepFrom/Until`=22/8（08:00 不可睡）、`DayService.DayStartHour`=8、`TalkEstimate.WarnSeconds`=55、`DeathGate` 去重窗 1 s。
3. **新信号**：`day_tick:<n>`（同时写黑板 day）、`control_max`、`chase1:reset`。床被拒 / SleepBlocked 复用 `bed_too_early`（心声 "I'm not sleepy yet."）。
4. **规则要点**：Day 1–2 只有睡眠转场时跨 08:00 才加日（剧情/调试跳时不加日），Day 3+ 自然流逝 / 跳时都算；进入 `mode.free` 时代码开 3 min/s（day2 不再 `clock flow 1`）。观星 `clock flow until=23.99`，晚安 `if hour < 23.5 → clock jump 23.5`。Day 2：收获 11:00、午餐 11:30→`clock jump 12`、下午自由 12→18。on_timeout / no_contact_in 不含时长，无需换算。Control 只在发现（detection 满 100）时 +15；死亡：Control/Anxiety=min(死前,80)，Trust/Suspicion/Affection 保持，Detection 清零，无下限。
5. **改动的旧断言**：R1Pacing（free_time 流速 start 1→3、超时 180→60 s、d2 下午 15→12、午餐结束 15→12、观星 until/流速）；R2P1（观星流速与上限、晚安改为带 if 的 23:30 跳转、TalkEstimate 改按 3 min/s 并检查 55 s 警告、「发布脚本无估算警告」改为只允许观星这一条）；P1bDay2（Day2 零警告过滤观星长度警告）；P2State（饥饿按游戏小时、Control 不随 Suspicion 积分）；P1StateRoutineIdentity（Trust 不递减、无 floor、死亡上限、存档 v2 断言）。新测试 `D3ATimeSleepDeathTests.cs`（17 例，离线全过）。
6. **待你处理**：观星估算 ~90 s（39 词 + 74 s 停顿）> 55 s，校验器警告，时钟会在 23:59 先停；恢复 R1 停顿 5/6/6/5/6/3 约 47 s 即可。
7. **已知限制**：手中关键物品释放未做；普通灯关闭未做（LightSwitch 无统一接口，需 Yunfan 提供如 `LightSwitch.TurnOffAll()`）；真实床点击待 Yunfan 改 `Bed.cs` 在 Day 3 发 `player_in_bed`（现 Bed 只发一次 `task_done:sleep_day1`，且有 18–5 夜间限制），本批用面板；Chase1 无闭眼转场、她到厨房后的停留行为留给 B/C；Tea 死在 08:00–08:30 只推进到当天 08:30、不算新一天；同 1 s 内不同原因的死亡也只算一次；`SleepBlocked` 只有属性和面板开关；存档里的 controlFloor 字段忽略（无迁移）。
8. **Unity 验证**（Story Signal Panel → State 区 D3-A 行）：① 面板 `day = 3` → 时钟显示 3 min/s；② 跳到 21:59 → `player_in_bed` → 心声、不睡；③ 等到 22:00 再 `player_in_bed` → 闭眼睡到 08:30，Console 一条 `day 4 begins`、一条 `day_tick:4`；④ 跳到 07:59 → 自然过 08:00 → day +1 一次；勾 Sleep Blocked 点床只出心声；⑤ 先把 Control/Anxiety 拉到 95，再分别模拟 Tea / Chase1 / Finale（连点两次）→ 每次只换一个名字 / 一块墓碑 / 腕带更新一次，Control/Anxiety 变 80，Trust 不变；Tea 在 WakeSpawn 醒来、她站在 bed_side；Chase1 玩家到 Chase1_Checkpoint、她在 kitchen_stove、时钟不变；⑥ 回归 Day 1–2：Jump `d1_afternoon`（约 1 分钟到 17:30）、`d1_stars`（流到最晚 23:59，晚安跳到 23:30 或不跳，不回绕）、`d2_lunch`（结束 12:00）、`d2_afternoon`（12→18 约 2 分钟）、`d2_return` 睡觉后 day=3 且 3 min/s。

## B 完成：通用追逐核心（未开 Unity；用 Unity 自带 Roslyn 离线编译 Core+Tests、Assembly-CSharp、Assembly-CSharp-Editor 均 0 错误；离线跑 EditMode 472 过 / 9 败 = A 的同 9 例（8 例原生 JsonUtility + DebugLiteTests.InterruptRoutine…）；新 D3BChaseTests 32 例、StoryPointsSetupTests 6 例全过）

1. **改动**：Core 新 `ChaseLogic.cs`（计时器 / 档位 / 选点 / 调速，纯逻辑）、`ChaseTask.cs`（状态机 + `ChaseStep`）；改 `Director`（`Chase` 持有 Story 层、只在 Story 层拥有身体时 Tick，被 interrupt=story 反应打断则暂停后续跑）、`TaskRunner`（`Owner`）、`Gait`（`NpcGait.Jog`）、`StoryParser`、`SignalCatalog`、`StoryValidator`、`NpcState`（`settings.chase`）。Runtime 新 `ChaseWorld.cs`；改 `NpcDirector`（视线可传距离/角度、`StartChase/StopChase`、Gizmos）、`NpcActor`（Jog 映射、移动目标 `GoToMovingPosition`）、`StoryDebugOverlay`。`Scripts/NPC/NPCMotor.cs`（Jog 步态、追逐播放速率 0.6–1.6、转向倍率、跑→走距离覆盖；brakeDistance/tuning 未动）。Editor 新 `Scripts/Editor/NPCJogSetup.cs`；改 `NPCSetup`（重建控制器时也补 Jog）、`StoryPointsSetup`、`StoryZonesSetup`、`Story/Editor/StorySignalPanel`。Docs `StoryPoints.md`（2 行 + 1 条说明）。测试 `D3BChaseTests.cs`。
2. **DSL / 信号**：`chase start cause=Tea|Chase1 [from=seen|<pointId>]`（瞬时；追逐由导演持有，脚本接 `wait_signal chase:end` 或 `chase:caught`）、`chase stop`。信号 `chase:start`、`chase:state:<prepare|chase|lost|search|patrol|guard|caught|exit>`、`chase:lost`、`chase:caught`、`chase:end`（已登记 SignalCatalog）。Validator 新警告：`chase start` 后紧跟身体步骤；routine 任务里 `chase start`。抓到后 `DeathCoordinator.Die(cause)`；开始时 `NPCDoorSensor.ChaseMode=true`、`SleepBlocked=true`，结束时 ChaseMode 关、SleepBlocked 恢复原值。
3. **参数**（NpcStatsConfig → settings → Chase，asset 未改、用代码默认值）：visionRange 25 / visionAngle 130 / sightUpdateInterval 0.2 / loseSightSeconds 6；catchDistance 1 / catchHoldSeconds 0.4 / caughtDelay 1.2（stab 到 Die）/ approachStop 0.6；prepareSeconds 0.5；lookAround 2–3 s；searchRadius 5 / searchPoints 2–3 / searchSeconds 10 / legTimeout 25；patrolPoints、guardPoints（guard_maze_exit）、estateZone（estate）；anxietyTierFrom 34/67/100、tierSpeedRatio .75/.85/.95/1.10、playerRefSpeed 2.0；jogClipSpeed 2.6 / runClipSpeed 3.6（起始估计，追逐中按实测自动修正）；chaseTurnSpeedScale 0.7；chaseFastToWalkDistance 0.6。
4. **需要你手摆**：① FarmSide/Tools/Build/NPC/**Add Estate Zone (Chase)** → `estate`（200×30×200 m 占位盒），调到覆盖全庄园、迷宫留在外面，Confirm；② **Add Chase Story Points (fill missing)** → `guard_maze_exit`（迷宫出口外，留逃跑余地）、`barn`（牛棚）生成在 (0,0,0)，摆好后 Confirm；③ 巡航还用到已有但 configured=0 的 `maze_return_gate`。两个点和 estate 放在独立清单（29 点 / 3 区主清单被现有测试锁定，未改），菜单只补缺、不删不移；Validate Story Points / Zones 会对缺失、未摆放、未确认给警告。
5. **Jog 动画**：`Animations/X Bot@Jog Forward.fbx` 已在（还没有 .meta，Unity 打开时导入）；`X Bot@Jogging.fbx` 目前是 Generic 导入。打开 Unity 后运行 **Add Jog To Locomotion Animator**（优先 Jog Forward、改成 Humanoid 循环 + 根运动，无根运动的 In Place 会跳过），把对话框里的 m/s 填到 jogClipSpeed。在此之前 Jog 用 Run 降速播放（Console 警告一次）。
6. **已知限制**：守候 / 巡航只在搜索结束时决定一次，守候一直守到重新看见或 `chase stop`；无伏击 / 重入搜索 / 压迫 / 噪声；Prepare 只是 0.5 s 占位（无取刀、表情）；环视 = 身体与视线绕一圈（无 Looking Around 动画）；她要走进 1 m 才能抓（NPCMotor 个人空间 0.7 m），若总停在 1 m 外就调小 approachStop；实际速度靠播放速率闭环，转弯 / 过门 / 起步时偏低；搜索点只保证与上一个点相距 ≥1.5 m；`from=<pointId>` = 把该点当最后目击点；VR 调试面板未加按钮；FreeTime 的 `TODO jog` 仍是 Walk（没动既有行为）；单独重跑 Add Run 会删掉 Run↔Jog 直连（经 Walk 仍能切换，再跑一次 Add Jog 即可）。
7. **Unity 验证**：① 进 Play，Story Signal Panel → 状态 State → 追逐 Chase 选 Tea → Start Chase，F1 看到 Prepare→Chase；② 躲到墙后，F1 的 unseen 计到 6 s → Lost（她跑到红圈处环视）→ Search（黄框 2–3 个点）→ 庄园内 Patrol（走路、点间环视）/ 庄园外 Guard（去 guard_maze_exit 站住）；③ 任一状态回到她视野 → 立刻 Chase；④ 站在她 1 m 内不动 0.4 s → stab → `chase:caught` → `[Death] Tea …`（睡到 08:30；选 Chase1 则回 Chase1_Checkpoint）→ `chase:end`，Sleep Blocked 回到原值；擦身而过不被抓；⑤ Anxiety 滑条 20 / 50 / 80 / 100 → F1 tier 1–4、Jog/Jog/Jog/Run、target 1.5/1.7/1.9/2.2 m/s，对照 her m/s；先在 F1 读连续移动时的 player m/s 校准 playerRefSpeed；⑥ 回归 `goto … run`、lead、seek 的速度和以前一样。

### B 补丁（观星 / 守候巡航；离线编译 0 错误，EditMode 472 过 / 9 败同上）

- **观星**：`clock flow until=3`（03:00 封顶，对话先说完就先走；估算 21:00→约 01:28）；`TalkEstimate.WarnSeconds` 55→110；晚安只在 12:00–23:30 之间才 `clock jump 23.5`（过了午夜不跳，否则会向前跳一整天）。测试里的 23.99 / 23:59 已改。
- **追逐逻辑**：任何状态看见玩家立即追击；玩家在 estate 外且丢视野 → 直接去 `guard_maze_exit` 守候，直到看见玩家或感知到玩家进入 estate，然后去玩家入界那一刻的位置（Lost → 转圈 → 巡航）；玩家在 estate 内丢视野 → 去最后目击点，原地转圈 `spinWaitSeconds`（默认 8 s，`spinSecondsPerTurn` 3 s/圈）后自动巡航；巡航 / 转圈时玩家走出 estate → 立刻去守候。已删除随机搜索点（`searchRadius` / `searchPoints*` / `searchSeconds` 参数不再存在）。

## C 完成：危险茶 + Day 3 主线链（未开 Unity；Roslyn 离线编译 Core+Tests、Assembly-CSharp、Assembly-CSharp-Editor 均 0 错误；离线 EditMode 496 过 / 9 败 = 前述同一批 9 例；新 D3CMainLineTests 24 例全过，含 d3_*.story 解析 / 校验）

1. **新增文件**：Core `MainLine.cs`（`TeaFlow` 茶阶段机 + 30 s 计时、`MainLineLogic` 幂等规则、`ChaseShoutRules`，纯逻辑）；Runtime `MainLineCoordinator.cs`（信号路由、按 id 启动脚本、SleepBlocked、杯 / 刀 / 表情清理）、`DangerousTeaCup.cs`（XRGrabInteractable，只在递杯时启用）、`ChaseShouts.cs`；Editor `D3Setup.cs`（2 个菜单）；Data/Scripts `d3_tea.story`、`d3_main.story`；Tests `D3CMainLineTests.cs`。小改：`ChaseTask`（`SetCause`、`MarkLastSeen`、`from=marked`）、`NpcFaceDriver.Override`、`NpcDirector.MainLine`、`ItemCatalog` 默认 +`tea_dangerous`、`activities.csv` +`make_tea`（"Making tea..."）、`SignalCatalog`（所有者 / 新增信号）、F1 一行、Signal Panel "Main Line" 分组（8 个按钮 + 阶段 / 倒计时 / did.* 文本）。
2. **DSL / 信号 / 参数**：`chase start cause=Tea|Chase1 from=seen|<point>|marked`（marked = 协调器在 30 s 到点时记下的玩家位置）。信号 `tea:cup_ready|offer|accepted|expired`、`drank:tea`、`alarm:on`、`d3:face_angry|face_sad|face_clear`。黑板 `d3.active`（仅正式故事 Day 3+，协调器写）、`d3.manual`（恒 false，任务只被协调器按 id 启动）、`d3.knife|restart|tea_expired|fuse|gate_key|old_key`、`did.alarm`、`did.chase1_done`。参数：递杯 30 s=`TeaFlow.OfferSeconds`；制茶 6 s=`d3_tea.story` 的 `act make_tea 6`；回厨房停 3 s=`d3_main.story` 的 `wait 3`；喊叫 8–15 s=`ChaseShoutRules`；追逐数值仍是 NpcStatsConfig > Chase。
3. **与你的描述的偏差**：`control_max` 由协调器接（要等她自然醒、先挂 SleepBlocked、再用 `StartTaskById` 启动 `d3_tea_run`），不是脚本头的 `on=`；`gate_open:front` / `chase1:reset` / `finale:gate_unlocked` / `story:finale_enter` 同样由协调器接，脚本只写台词和动作。追逐喊叫是 `ChaseShouts`（监听 `chase:state:*`，不碰 ChaseTask 内部）。
4. **信号来源**：真实 = 杯子被抓（→`tea:accepted`）、A 的 `control_max` 与 `chase1:reset`、B 的 `chase:*`、Finale 代码里已有的 `finale:gate_unlocked` / `story:finale_enter`（场景需接通）；**面板** = `fuse_installed`、`gate_open:front`（队友未交付）、`item_pickup:gate_key|old_door_key`（ItemCatalog 里这两个还没有名字规则，真实拾取识别不到）、以及上面所有真实信号的手动替身。
5. **缺的资源**：警报音（只发 `alarm:on` + Console 警告）；专用递杯动画（`anim give` 占位，实际只是面向玩家 + 杯子在手）；眼睛红光（ExpressionController 没有 emission 接口，只做 `angry` / `sad` 表情覆盖，红光未做）；杯 / 刀 prefab 要跑菜单生成（占位圆柱 / 长方体，手中偏移 holdPosition / holdEuler 需你在 ItemCatalog 里调）；旧钥匙 / 手电实例不归本批。没跑菜单时：杯用运行时占位圆柱，刀会抓场景里最近的刀（放下后留在原地）。
6. **已知限制**：结局 B 标志 = `director.Phase == EndingB`（本次会话；不读磁盘 EndingProgress，所以上次通关不会屏蔽新开局）；Sandbox / Farm Life 的 Phase 是 Settled，一律不触发；30 s 到点后她要先说台词、回厨房、取刀才开追，追逐起点是到点时玩家的位置；`story:finale_enter` 后用 `HoldRoutine(86400)` 让她站着，Phase 变 EndingB 时自动解除；杯子碰撞体忽略她自身碰撞体；从存档读到 Chase 1 中途会按"被抓后"重启；红光 / 警报音 / 动画见上；没在 Unity 里实测任何场景行为。
7. **你要做的 2 个菜单**（FarmSide/Tools/Build/Story/）：**Register Day 3 Scripts**（把两个 .story 补进 FarmNpcContent 和已开场景里列了 day2 的 NpcDirector）→ **Add Day 3 Props**（建 `Prefabs/D3_DangerousTea`、`D3_Knife` + 材质，并补 ItemCatalog 的 `tea_dangerous` / 刀 prefab）。都只补缺。
8. **Unity 验证**（Signal Panel：State 里 `Set key day = 3` 进入 Day 3 自由模式，再用 Main Line 分组）：① Control=100 → Sleep Blocked 立即开；她去 kitchen_stove，头顶 "Making tea..." 约 6 s，手里有杯，找到玩家说 "You look tired…"，F1 看到 `tea Offering` 倒计时；玩家一边走她一边跟，倒计时不重置；② 抓杯（或 Accept Tea）→ `drank:tea` → 闭眼 08:30 床边醒来，Sleep Blocked 恢复；再点一次 Control=100 可再触发；③ 再来一次不接 30 s → "Not sweet enough…"，杯回炉灶、取刀、`chase:start` 从到点位置追，被抓 → Die(Tea)；④ 茶追逐中点 `gate_open:front` → `alarm:on`，Console 里 cause 变 Chase1、没有新的 Prepare；⑤ 新开局直接点 `gate_open:front`（含睡着时）→ 立刻起身取刀去 Chase1_Checkpoint 追；被抓 → 玩家回检查点、她回厨房停 ~3 s 再出发（只重启一次）；再点 `gate_open:front` 无反应（did.alarm）；⑥ `finale:gate_unlocked` → 追逐停止、刀收起、她闪现到 basement_entrance → ending_b_kuri_wait 哭诉（按 Anxiety 三档）；玩家可自由走动；⑦ `story:finale_enter` → 她停下不再被本批任务控制；⑧ 追逐中每 8–15 s 喊一句（Anxiety 20 / 50 / 80 各听一次）。

### C 补丁（离线编译 Core / Tests / Assembly-CSharp / Editor 均 0 错误；EditMode 497 过 / 8 败 = 原 9 例去掉已修的 DebugLite，其余 8 例是离线无法跑的原生调用）

1. **测试**：`DebugLiteTests.Make()` 里 `d.AutoRunStory = false`（无触发条件的 story 任务不再被第一帧自动启动）。
2. **统一茶杯**：Day 3 `hold tea_cup`（`d3_tea.story`）；`MainLineCoordinator.FindCup()` 取她手里的 `tea_cup` 实例，`DangerousTeaCup.GetOrAdd` 运行时补组件（缺则补 kinematic Rigidbody、禁用的 XRGrabInteractable，Instantaneous / throwOnDetach=false）；找不到杯时才用运行时占位 `TeaCup`。`ItemCatalog.Defaults` 删去 `tea_dangerous`、给 `gate_key` / `old_door_key` 加默认规则（`gatekey` / `olddoorkey`，只对新建目录生效）；"Add Day 3 Props" 只建 `D3_Knife`，发现旧 `D3_DangerousTea` 只在 Console 提示手动删（现有 `FarmSideItemCatalog.asset` 里的 `tea_dangerous` 条目与旧 prefab 未动，已无引用）。`Validate Item Catalog` 新增：tea_cup / knife 无 prefab 提示，两把钥匙无规则 Warning（钥匙物体名需含 `gate_key` / `old_door_key`）。
3. **红眼**：新 `Runtime/NpcEyeGlow.cs`，由 `MainLineCoordinator.Attach` 挂到 NPC 根；`chase:start` 开、`chase:end` / `finale:gate_unlocked` 关，`SetGlow(bool)` 公开。颜色 / 强度 / 半径(1.2 cm) / 前移 / 淡入出 0.3 s / 无眼骨时的头骨偏移都是该组件的序列化字段；无实时灯，球体无碰撞体，材质是自己的实例。
4. **信号面板**：面板原来只信 `StoryDebugController.Instance`（静态量，OnEnable 设、OnDisable 清）。现在 `Resolve()`：Instance 不可用时每 0.5 s 用 `FindFirstObjectByType<NpcDirector>(Include)` 找 Director，没有控制器就 `Attach`，并直接驱动找到的控制器；失败时显示具体原因（No NpcDirector / GameObject inactive / Core is null / controller disabled）。**真实根因我没能复现确认**（只读代码）：最可能是 Instance 被某次 disable 清空或被另一个控制器占用后没恢复；也可能是 Director 的 Start 没走完（Core 为空）——面板现在会直接写出是哪种。
5. **Unity 验证**：Play 后打开面板，工具栏应显示 `Director: … · layer …`，按钮可点、State 区有内容；若仍是灰的，看工具栏新的具体文字并告诉我。Day 3（Set key day = 3）→ Control=100：她拿的应是场景里的 `TeaCup`，递杯时能抓；Day 1 递茶行为不变；`chase:start` 后眼睛红光 0.3 s 淡入，被抓 / 追逐结束淡出。
6. **无法在 Unity 验证**：场景里 `TeaCup` 的实际物体名 / Collider / 是否已带 XRGrabInteractable、红球位置是否贴眼（VRM 眼骨轴向）、面板根因、放杯后场景杯子的落点（`hold` 对场景物体的现有行为：松手后留在手的位置）。

### C 补丁 2：直接 Play 自动挂沙盒 Director（离线编译 Assembly-CSharp / Editor 0 错误）

- **位置**：新 `Story/Runtime/SandboxAutoDirector.cs`（`#if UNITY_EDITOR || DEVELOPMENT_BUILD`，`RuntimeInitializeOnLoadMethod(AfterSceneLoad)`）。
- **条件**（等 3 帧后全部满足才动手）：场景里没有 `MenuSceneFlow`（有就由菜单流程接管，含它自己的 BootSandbox，不会产生第二个 Director）；没有任何 `NpcDirector`（含未激活）；找得到 `NPCMotor`。找不到 NPC 只警告一次并说明缺什么。
- **做了什么**：复用 `FarmNpcContent.Bind(motor, false)` + `ConfigureFarmSession(true)`，与菜单沙盒同一套代码。进入的系统：自由会话（Phase=Settled，不触发 C 批主线）、不自动跑剧情、不控制时钟（flow 模式）、Routine 默认 Off（Editor）、StoryDebugController / 信号面板 / SleepController / MainLine 都由 NpcDirector.Start 照常挂上。不像菜单沙盒那样调用 StartSandboxClock / 加载缺的农场场景。
- **面板**：未就绪时给具体原因（No NPC in scene / NPC found but no NpcDirector yet / Core is null …）。
- **Unity 验证**：Open All Scenes（不含 Menu 场景）→ Play 不点菜单 → Console 有 "SandboxAutoDirector: … bound one"；面板按钮可点、Routine 为 Off；然后从 Main 菜单进一次（Story 或 Sandbox），`FindObjectsByType<NpcDirector>` 应只有 1 个。若 Main 已加载，实际走的是原有 BootSandbox，本启动器直接退出。
- **未验证**：没有 Main 的测试场景里 Bind 所需的玩家 / GameClock 缺失时的表现；NPC 场景缺 NPCMotor 时的警告文字。

## D 完成：找人 / 查看 / "Hm?" / 尾随 / 任务板与委托（未开 Unity；Unity 自带 Roslyn 离线编译 Core+Tests、Assembly-CSharp、Assembly-CSharp-Editor 均 0 错误；离线 EditMode 515 过 / 8 败 = 前述同一批原生调用 8 例；新 D3DSocialTests 18 例全过，含 d3_social.story 解析 / 校验）

1. **新增 / 修改**：新 Core `SocialLogic.cs`（参数、两个计时器、尾随规则、任务板规则，纯逻辑）、Runtime `SocialCoordinator.cs`、`TaskBoardView.cs`、Editor `TaskBoardSetup.cs`、`Data/Scripts/d3_social.story`、`Tests/D3DSocialTests.cs`。小改：`NpcState`（`settings.social`）、`NpcDirector`（`Social` 属性 + Attach）、`SignalCatalog`、`D3Setup`（注册 d3_social.story）、`StorySignalPanel`（"找人 / 委托 Day 3 Social" 分组）、`StoryDebugOverlay`（F1 加一行：两个计时器剩余秒数 / 板上条目 / 尾随被看到计时）。没有现成的"找人 / 查看"可复用（grep 无）；Yunfan 无可复用清单 UI（只有 Study 里的道具文字），所以用最简 TMP 板。
2. **DSL / 信号 / 参数**：无新 DSL。内部信号 `social:arrived`、`social:done`（已登记）。任务 `d3_social_find|check|hold`（只用 Story 层占住身体，台词由协调器随机挑、不重复上一句）、反应 `d3_hm`（`on=kuri:hm`，`cooldown=10` 即 Hm? 冷却，`look player` → "Hm?"(curious, wary) → 1.5 s → 恢复）。参数全在 NpcStatsConfig → settings → **social**（asset 未改，用代码默认值）：找人 240→90 s（affection）、查看 150→30 s（`CheckP`）、±25%、尾随 60–79 档 30% / 80–99 档 60%、距离 3–5 m、被看到 1 s、最长 25 s、可见距离 12 m、查看距离 5 m、板 5 行 / 同时未完成 3 条、affection +2~4、trust 按完成速度 +0~2（180 s / 600 s）、`controlReduction`。台词 `L_d3_*`：闲聊亲密 / 熟悉各 6、查看请求 / 提醒 / 轻松各 3、圆场 3、委托发布每类 2 + 完成每类 1、Hm? 1，全带 tone 与中文注释。
3. **与 Decisions 冲突（以 Decisions 为准）**：D-19 "完成后加 Affection、Trust，**不降 Control**"（旧版"委托降 Control"已退出）→ `controlReduction` 默认 **0**，要降设成正值（如 8，不低于 0）。D-18 板上最多 5 行 → 板容量 5，"同时未完成 ≤3"保留你的参数（`maxActive`）。D-19 初始池有挤牛奶 / 耕地，但没有现成完成信号，仍用你指定的 6 类。D-17：找人 90–240、查看 30–150 与你的默认一致；尾随概率 Decisions 写"待调"，用你的 30% / 60%；自由模式不闪现，已遵守。
4. **与你描述的偏差**：①"Hm?"没做成独立 Runtime 组件，而是 reaction 任务：Director 本来就负责暂停 / 恢复 routine，并在 Story / 追逐 / 茶期间不让普通反应启动，更简单；代价：Director 的 10 s 触发窗口，Story 期间到 50 的 Hm? 可能在 ≤10 s 内补播。②计时器只在 Day 3+ 正式剧情（Phase=Free）或 Sandbox 面板开关 On 时走；暂停条件 = Story / 反应 / 追逐 / 茶 / SleepBlocked / 她睡 / 玩家睡 / 离场 / 无玩家。
5. **信号来源**：`day_tick`（08:00 清已完成）= **真实**（A）；`kuri:hm` = **真实**（NpcState detection ≥ 50，只在 Free 相位发）；委托完成信号 `watered:*`、`task_done:indoor_sweep`、`gift:tea`、`served:*`、`task_done:harvest` = 在 Yunfan / Zijian 代码里没找到发射点，**暂用面板**，队友交付后自动生效；`fed:sheep` = **面板占位**（Zijian 的 `fed:<动物>` 具体名未定，缺口）。找人 / 查看 / 尾随 / 发布委托都由面板触发或计时器触发，没有外部依赖。
6. **缺的资源 / 未做项**：Prefabs/TaskBoard 由菜单生成（深色板 + TMP，勾用 "√"，因为默认字体没有 ✓；字体 / 美术自行换）；未做：委托跨存档 / 读档保存（板在重开后清空）、生成权重（均匀随机）、VR 调试面板按钮（只做了 Editor 面板）、查看到不了视线时的绕路（只多等 3 s 再静默离开）、尾随 / 查看没有专用动画。
7. **已知限制**：尾随从起点不在玩家视野里才稳（起点在视野里会 1 s 后圆场）；在她回头到玩家一半被 Story / 追逐 / 茶接管时会话直接结束，不补播；板上"完成"回应：她空闲且玩家 ≤15 m 立刻说，否则攒到下一次找人开头说；Sandbox 里 08:00 不会自己清（A 的 day_tick 只在 Free 或睡觉跨 08:00 时发），用面板 "08:00 clear done"；完成奖励在 `rewards.csv` 的 +1（`watered:*` 等）之外再加。
8. **你要做的 2 个菜单**（FarmSide/Tools/Build/Story/）：**Register Day 3 Scripts**（把 d3_social.story 补进 FarmNpcContent 和已开场景的 NpcDirector；不跑则面板报 "task d3_social_* is missing"、没有 Hm?）→ 先摆好并 Confirm `task_board` 点，再 **Add Task Board**（建 Prefabs/TaskBoard，没有板才在该点放一块；已有的不动；之后保存 Shicheng_NPC）。
9. **Unity 验证**：Play → 面板 "Day 3 Social" → 勾 On（Sandbox）或 `day = 3`（正式）：① **Find now** → 她走到你面前说一句闲聊，必要时再口头交代一个委托、板上多一行，之后回到 Routine；② **Check now** → 她走到约 5 m 看你；在禁区 / 持可疑物（State 里勾 Forbidden）时：Control 20–39 说请求，40+ 说提醒；平时一句轻松话或沉默离开；③ Control 滑条 60–99 → **Stalk now** → 她停在你视野外 3–5 m 跟着（F1 看 seen 计时）；回头看她连续 1 s → "Oh! There you are…" 走近，转成普通找人；25 s 无人看见 → 放弃回 Routine；④ detection 滑条拉到 ≥50（或面板发 `kuri:hm`）→ 她停下，看你 1.5 s，"Hm?"，继续原活动，10 s 内不重复；⑤ **Post commission**（下拉）→ 板上出现；点对应完成信号按钮 → 勾 + 删除线（绿）、affection +2~4、trust +0~2、Control 不变；发布前的信号不算、同类不重复、最多 3 条未完成；⑥ **08:00 clear done**（或 Day 3+ 过 08:00 / 睡过 08:00）→ 只清已完成的；⑦ Control=100 / 追逐 / 茶期间不发布，也不触发找人。

## F1 审计（静态；未开 Unity。Unity 自带 Mono csc 离线编译 Core / Tests 0 错，MainLineCoordinator 对现有 Assembly-CSharp 单文件编译 0 错）

**① 信号账本**（只读脚本 `ledger.py` 扫 .story / C# / 场景与 Prefab 的 inspector 事件，放在会话临时目录，未入库）：被消费但无发出方 22 个 + `seen.*` 条件 26 处；其中面板占位 2（`gate_open:front`、草案名 `fuse_installed`），Shicheng/接口待做 3（`npc:click` #005、`player_in_bed` 要 Yunfan 的床、`wrist_tag:*` 调试用），内部未用 2（`bedtime:cancel`、`hint:*`），其余约 40 处都是队友侧：Zijian 农田不发任何 GameEvents（tilled/sowed/watered/fertilized/harvest/fed），Yunfan 只发 `task_done:<自己的 id>`，与剧本名不一致（见 ③-3）。死信号 22：设计内信息信号（`chase:lost`、`drank:tea`、`tea:cup_ready`、`alarm:on` 音频占位、`env:flicker`/`story:suspicion_max` 旧契约）、Finale 内部 7、`story:ending_a/b_complete` 无人订阅、Yunfan `anomaly:*` 4。前缀 `finale:` / `chase:` / `tea:` 大小写统一；拼写不一致见 ②-4、③-3。登记缺失：`kuri:hm`、`day_tick:*`（已补）。
**② 已修小问题**（共 30 行改动）
1. 追逐中 `interrupt=story` 的反应（react_caught、react_bed_early/refused、react_good_morning）会暂停追逐，违反 D-01 → 追逐期间不再启动这类反应 → `Story/Core/Director.cs`。
2. 茶流程被外部中止（读档、调试跳转、Follow）后，TeaFlow 会停在 Brewing/Offering/Hunting，导致 SleepBlocked 一直开、找人和委托永久暂停、control_max 一直被忽略 → 加看门狗：`d3_tea_run` 不在跑且没有追逐时重置流程并清理道具，警告一次 → `Story/Runtime/MainLineCoordinator.cs`。
3. `d3_fuse` / `d3_gate_key` 只认草案信号，而 Yunfan 的 TaskTracker 已实发 `task_done:restore_power`（插保险丝 + 拉闸）和 `task_done:get_gate_key` → 在 `on=` 里加这两个备选 → `Story/Data/Scripts/d3_main.story`。
4. 委托"泡茶"等的是 `gift:tea`，但接物发的是 `gift:tea_cup`（P0 已统一）→ 匹配改为 `gift:tea_cup|gift:tea`，面板按钮改发 `gift:tea_cup` → `Story/Core/SocialLogic.cs`。
5. `kuri:hm`、`day_tick:<n>`、上面两个 Yunfan id 在 SignalCatalog 里没有登记 → 补 OwnerRules / AddedSignals → `Story/Core/SignalCatalog.cs`。
**③ 大问题（未改，按严重度）**
1. **[P0] 正门警报没有真实来源**：Zijian 的 FarmGateLock 不发事件，追逐战 1 → 旧钥匙 → 地下室 → Finale 只能靠面板。方案：A 请 Zijian 在开门处 Raise `gate_open:front`（1 行，队友改）；B 在 Shicheng 加只读观察器，轮询 FrontKey 规则门的 `IsOpen` 后发信号（约 30 行，不改队友代码）；C 维持面板。**推荐 B 先接通，A 作正式版。**
2. **[P0] Day 3 真床不发 `player_in_bed`**（Yunfan 的 Bed 只发一次 `task_done:sleep_day1`，并限 18–5 点）：玩家无法主动睡觉，只有茶死亡能跨天。方案：A Yunfan 改 Bed（Q-05）；B Shicheng 监听 Bed 的交互并转发（要读它的公开接口，可能没有）；C 面板。**推荐 A。**
3. **[P1] 队友信号名对不上**：Yunfan 实发 `task_done:sweep_dust|clean_window|water_houseplant|bedroom_light|get_dressed|light_fire|light_candle|tune_radio|safe_opened|clue_*`，剧本等的是 `task_done:indoor_*`、`light_on:bedroom`、`outfit:work`、`fireplace_lit`、`candle_lit:*`、`radio_on`、`safe_open`、`clue:*`；TaskTracker 每项只发一次，委托无法重复完成。方案：A 在 Core 加别名表，NpcDirector 转发规范名（约 60 行，影响 Day 1–2 的所有等待）；B 请队友改名；C 维持面板。**推荐 A，但需你逐条确认语义**（例如 clue_mirror_note 是否等于 clue:mirror_card）。
4. **[P1] 危险茶的 `seek player` 不会放弃**：玩家待在不可达处时，她原地等到玩家 ≤3 m，期间 SleepBlocked 一直开。方案：A 超时（如 60 s）后原地递杯、开始 30 s 计时；B 加大超时、改喊话；C 保持。**推荐 A**（这是设计改动）。
5. **[P2] 结局 B 的屏蔽只在本次会话有效**（看 Phase，不读 EndingProgress）。方案：A 主线协调器读磁盘进度；B 保持（新开局本来就是新游戏）。**推荐 B**，请确认 D-15 的含义。
6. **[P2] 追逐 / 茶期间 Detection→Control 仍在涨**（每次发现 +15，可能在 Chase 1 循环里到 100 后被锁存忽略）。方案：A 追逐 / 茶期间冻结 detection（Core + Runtime 约 10 行，属数值）；B 保持。**推荐 A。**
7. **[P2] 与 D-08/09/10 的偏差**：B 补丁按你的指示删掉了随机局搜、Ambush、Reentry；巡航候选里没有"庄园正门"。方案：A 把 `Chase1_Checkpoint`（有 NPCPoint）加进 patrolPoints；B 新建 front_gate 点；C 保持。**推荐 A。**
8. **[P3] D-07 未做**：死亡瞬间释放玩家手中的关键物品、普通灯关闭。都要等队友提供接口（A 批已知）。
**④ 你要在 Unity 摆放 / 确认**（已读 Shicheng_NPC.unity）：Chase1_Checkpoint、guard_maze_exit、barn、knife_rack、kitchen_stove、basement_entrance、ending_b_kuri_wait（带 NPCPoint）、task_board、task_board_kuri、stargaze_return、sheep_fence、farm_junction、bed_side、WakeSpawn 均已存在且 configured=1，estate 区也已确认。**待处理**：`maze_entrance`、`maze_return_gate` 仍是 configured=0（巡航时会跳过并警告）；场景里还没有 TaskBoardView → 跑 Add Task Board；ItemCatalog 里 `gate_key` / `old_door_key` 的 nameContains 为空，真实拾取认不出（gate_key 现在由 task_done 兜底）；旧的 `tea_dangerous` 条目和 prefab 可以手删。另外请核实各点在 NavMesh 上可达、estate 覆盖全庄园。
**⑤ 新测试**：`Story/Tests/EditMode/FlowLintTests.cs`（6 例，纯逻辑；读 .story、lines.csv、CSV、StoryPoints.md、ItemCatalog.asset 和 C# 源码文本）：零解析 / 校验错误；脚本和代码里的信号都在 SignalCatalog 登记；点位都在 StoryPoints.md；物品都在目录里；协调器拼出来的台词 ID 都存在。离线结果：FlowLint 6/6；全套 521 过 / 8 败（与之前相同的 8 例原生调用：JsonUtility / Application）。反证：换回 HEAD 版 SignalCatalog 后 2 例失败（kuri:hm、day_tick、两个 task_done 未登记）。它看不到的：场景 / Prefab 里 inspector 填的信号名、点位是否摆放与可达、队友是否真的发出已登记的信号。
**⑥ 必须在 Unity 验证**：①追逐时走进禁区或点床，她不应停顿说话；②茶处于 Brewing 时开 Follow Mode 或 Jump，Console 应出现 `[D3] danger tea … reset`，Sleep Blocked 恢复；③真实插保险丝 + 拉闸后出现心声 "…What's behind that door?"，抓到正门钥匙后 `d3.gate_key` 变 true；④Day 3 时 Finale 的 EntryGate 是否已加载、能真实发出 `finale:gate_unlocked` / `story:finale_enter`，Finale 能否接管她；⑤`goto ending_b_kuri_wait` 能否走到；⑥Test Runner 跑 FlowLintTests 和全套（工作目录须为项目根）。


## F2b 补丁：床 / 名字对齐 / 日更新对接（未开 Unity；离线编译 Core / Tests / Assembly-CSharp / Editor 均 0 错误）

1. **床（Yunfan 改，我们不再适配）**：Bed.cs 只在"做完家务 + 18–5 点 + 首次"发一次 `task_done:sleep_day1`（:47–57），从不发 `player_in_bed`，时段用共享 `GameClock.I.hour`（:34–36）。新约定：玩家每次点床他发 `player_in_bed:<n>`（n = 当天剧情天数，GameEvents.Raise 只有字符串重载，所以写在冒号后），起身发 `player_out_of_bed:<n>`，无任何条件。我方：Day 3+ 睡眠窗口 22:00–08:00 → **18:00–05:00**（`SleepRules.FreeSleepFrom/FreeSleepUntil` 一处；`SleepController` 日志、面板文字与「跳到 17:59 / 04:59」按钮同步）；窗外或 `SleepBlocked` 只播心声。**新旧信号关系**：`task_done:sleep_day1` 保留给 Day 1，我们不消费；`player_in_bed[:n]` 才是睡眠请求；两者都到时靠 `Busy`（转场中重复点击不再睡）保证幂等。
2. **信号入口**：新增 `Core/SignalAliases.cs`（数据驱动别名表 + 剥 `:<n>`），`StoryBus.OnGameEvent` 与 `Director.PostSignal` 统一翻译；`SignalPattern.Match`、`SignalMemory.Record`（同时写旧 `seen.*` 键）也认旧名。8 条改名（旧 → 队友已在发的名字）：`task_done:indoor_sweep → sweep_dust` · `indoor_windows → clean_window` · `indoor_plants → water_houseplant` · `outfit:work → task_done:get_dressed` · `fireplace_lit → task_done:light_fire` · `tea_poured → task_done:make_tea` · `cooked:dish → task_done:cook_soup` · `safe_open → task_done:safe_opened`。改动：day1 / day2 .story、rewards.csv、SocialLogic、SignalCatalog（owner / 参数格式 / 新增表）、面板、Docs（SignalCatalog.md 已离线重导；两份 BeatSheet、Pacing_Plan、StoryMasterOutline、Handoff_Teammates 等）。**未改（待队友回答）**：`radio_on`、`candle_lit:<id>`、`washed:plate_1/2`、`light_on:bedroom`、`clue:*`（5 项）。**未动的文档**：StorySystem.md、IntegrationContracts.md、Progress_*（按规则不读 / 不改）里仍有旧名，以 `SignalAliases.cs` 为准。
3. **测试**：离线 EditMode 改前 521 过 / 8 败 → 改后 **551 过 / 8 败**（同样 8 例原生调用）；新增 `F2bSignalNameTests`（29 例）；`D3ATimeSleepDeathTests` 窗口用例改为 18–05（+1 例）；旧测试的名字改为新名（D3DSocial、P0WrapUpSignal、R1Pacing）；FlowLintTests 6/6。
4. **与 Decisions 不一致（只在此点出）**：D-03 "22:00 至次日 08:00" 现为 18:00–05:00。
5. **日更新对接（文档方案，不写桥接）**：见 `Docs/Handoff/Handoff_Zijian.md` E、`Handoff_Yunfan.md` E；`FarmCare.BeginDay` 现只被 FarmDayButton 手动调用（FarmDayButton.cs:48）。
