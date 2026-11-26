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


## G 接入队友（真实信号 / 场景对象；未开 Unity；离线编译 6 个程序集 0 错误）

**① Part A**：无未解决冲突（`git diff --diff-filter=U` 空）；工作区只有回传文档从 `Docs/Handoff/` 移到 `Assets/Shicheng/Docs/Handoff/`。回传的信号逐条 grep 到，行号与回传一致（FarmGateLock:34、FarmCare:116–125、FarmCareSite:252/312/322/334/342、FarmFeedingWalk:39、FarmAnimalCare:35；Bed:43/46、TaskTracker:60/93/94/96、Kettle:47/64、StoveBurner:33、Ingredient:31、Cleanable:80/82、PlaceSpot:39、Radio:45/66、Flammable:34、SecretPanel:48–49、LightSwitch:23、KeyLock:63）；prefab 里的信号字段也核对了。注意：Unity 没重新生成 csproj（缺 PlaceSpot.cs 等 3 个），离线编译改为按目录收队友脚本。基线 551 过 / 8 败（原生调用）。
**② 信号账本**：F2b 已把名字对齐，本批 0 改名。新增登记表 `Core/TeammateSignals.cs`（两人全部真实信号 + 文件:行 + 频率，`SignalCatalog.md` §4 导出），SuggestOwner 兜底、面板"real: Yunfan/Zijian"标签都读它；`gate_open:front` 不再是"待定"。我方从没等过 `task_done:kitchen_light` / `indoor_day1` / `kitchen_day1`；新增校验：等待已退役名字或队友不发的信号会报 "would never end"（现有剧本 0 条）。通配 `*` 本来就能跨 `:` 和 `@`，补了测试。
**③ 剧情节拍**：DSL 新增 `wait_signal <模式> seen`（开始等待时 `seen.*` 已有匹配就直接通过）。用在 5 处：d1_dress（已换衣 → 直接 "found them already"）、d1_field 的翻地 / 施肥 / 浇水、d2_fireside 的蜡烛；其余家务、厨房、调查本来就是锁存的 `wait_until seen.*`。d1_field 改为 翻地 → 播种 → **施肥** → 浇水（施在种了的地上才会一夜成熟）。汇总信号：我方只等单项。收音机：`seen.radio_on` 只放行一次，4 s 后 `radio:switch`，不会重复触发。床：`BedEntry`（1 s 去抖，`task_done:sleep_day1` 永远不触发睡眠）；锁床 / 太早 / Blocked 被拒后下一帧复位 `player_in_bed`（没有起床信号）；醒来照旧复位。Day 2 收获：nudge 30 s × 2 后约 90 s 仍无 `task_done:harvest` → 说 `L_d2_harvest_later`（"Hmm, they need another night. Let's cook with what's in the pantry." · light, reassuring），设 `d2.harvest_skipped`，直接去厨房（切菜用厨房预置食材）。深夜调查五步都是真实信号；锁床由我方判断、只播心声。日号：`DayService.Announce`——黑板 day 没过 08:00 就变了（脚本兜底 `set day 2/3`、跳节拍、读档）时补发一次 `day_tick:<n>`；Farm Life / Sandbox（Settled）的 08:00 也计日；危险茶死亡走睡眠转场 → 08:30 发下一个日号。
**④ 委托**：池子 6 → 10：新增挤奶 `milked:cow`、耕地 `tilled:*`、剪毛 `sheared:sheep`、浇盆栽 `task_done:water_houseplant`（每类 2 句交代 + 1 句完成，英文带 tone）。做菜改成 `served:dish` + `OncePerDay`（今天发过就不再发布，08:00 清）。一条信号最多完成一条委托、完成过的不再计（连发的 `fed:*` / 每株收获只算一次），`fed:cow` 不算喂羊。"给她泡茶"：自由模式没有 receive 步骤，所以新增最简交接——有茶委托时，玩家拿着茶杯（`held.tea_cup`）走到她 1.5 m 内就发一次 `gift:tea_cup`（不检查杯子满没满）。容量 / 上限 / 08:00 清理没变。旧测试 `NoRepeatedKindAndAtMostThreeOpen` 的期望池改了一行（新增 4 类）。
**⑤ 场景对象**：唯一的对外适配器 `Runtime/TeammateBridge.cs`（不引用队友类型；SendMessage / 按名字找）。茶杯：`hold tea_cup` 本来就优先拿场景里的 TeaCup（目录里没有 prefab，所以不会出现第二个杯子）；拿起时 `SetFull(true)`，递出时 `SetFull(true)`，超时 / 清理 / 放下时 `SetFull(false)`；放下改为竖着放到手下方的台面上（不再从手里掉下去）。物品识别：对象**自身名字**被排除就不匹配；内置排除 `GateKey_StandIn` / `GateKeySpot`、`OldDoorKeyPedestal` / `OldDoorKeySpot`、`MirrorNote` / `MirrorSpot`。刀：保留 `D3_Knife`（目录 prefab 优先）。旧钥匙：场景加载后 10 s 内重试，把名字含 OldDoorKey 的钥匙放到 OldDoorKeySpot（锚点的 up，先设 kinematic 再还原；玩家拿过就不放；缺一方警告一次）；**场景里目前没有 OldDoorKey** → 新菜单 `Build/Story/Add Old Door Key`（幂等，只往 Shicheng_Finale 补 Key.prefab）。重名点位：运行时 `NPCPoint.All` 优先我方同名点（例如 kitchen_stove），每秒重申，每个 id 记一条日志。门：三扇门有感应器；暗门由 Integration Check 检查路线。活板门：它本身是 HingeJoint（0–90°）+ XR 抓取，直接改 transform 会和关节打架，所以改用**它自己的合页马达**：她往下 / 往上走、离它 2.5 m 内且盖板关着就翻开（150°/s，约 0.6 s），离开 3.5 m 后合上；玩家抓着或玩家开的都不动。
**⑥ 工具**：`FarmSide/Tools/Validate/Integration Check`（只读，Console 表格 FAIL/WARN/OK + 修复提示）：点位是否在 NavMesh（0.5 m）、地窖两点 y≈-2.8 且能从 door_in 走到、farm_field、guard_maze_exit↔钥匙台（>15 m 警告）、墓地↔CemeterySora、18 个回传对象按路径存在（门检查感应器）、NPCPoint 重名、路线是否穿暗门、旧钥匙、活板门关节。Signal Log：Story Signal Panel 里最近 30 条，带来源列 Yunfan / Zijian / Shicheng / Panel / Scene。README §6 是逐信号的验证清单，§7 写了真实状态和 Q 的答案。
**⑦ 测试**：新增 `GSignalHookupTests`（通配、真实登记、退役名校验、seen 锁存、d1_field / d1_dress 提前完成、床去抖 + sleep_day1 只睡一次、日号补发）和 `GCommissionHarvestTests`（连发只完成一次、fed:cow、新委托、做菜一天一次、收获兜底只触发一次 / 真收获不触发、相似名字识别）。离线全套 **600 过 / 8 败**（还是那 8 个原生调用失败，没有新增失败）；FlowLintTests 6/6。
**⑧ 需队友处理**：没有必须项。两个条件项（README §8）：Integration Check 若报路线穿暗门 → Yunfan 在暗门处挖掉 NavMesh；活板门马达若抖动 / 翻不到位 → Yunfan 给感应器加固定开启方向，我们再删掉运行时逻辑。
**⑨ 你在 Unity 的验证顺序**：Open All Scenes → 跑 Build/Story/Add Old Door Key（存场景）→ Validate/Integration Check 清零 → Main 菜单进 Story，全程开 Story Signal Panel 看 Signal Log：Day 1 换衣 / 扫灰 / 擦窗 → 田间 翻地 / 播种 / 施肥 / 浇水 → 泡茶并递杯（杯子回到桌上、变空）→ 抓枕头睡觉（只睡一次，出现 `day_tick:2`）→ Day 2 收获（或等 90 s 兜底）/ 做饭 / 炉边点蜡烛、开壁炉、开收音机 / 深夜调查五步（中途抓枕头只出心声）→ Day 3 委托（挤奶 / 耕地 / 喂羊各做一次，看是否只打一次勾）→ 地窖保险丝 + 真钥匙开正门 → 追逐战 1（看她下地窖时活板门）→ 迷宫钥匙台上拿旧钥匙 → 地下室 → Finale。

## H 台词节奏 + Fish TTS + 口型（未开 Unity；离线编译 6 个程序集 0 错误；EditMode 600 过 / 8 败 = 基线；按要求没写新测试）
**Part 0 英文化**：lines.csv 11 条 L_r_* 改成指定译文并带 tone（中文原文移到 note 列 `zh: …`），Export 三个文件（csv / txt / manifest 哈希）同步改；NpcActor 12 个活动标签改英文；.story 里中文只剩行尾 `#` 对照注释；Validate 新增"台词含 CJK"警告（StoryValidator，按 id 列）。无法判定的位置：0（.asset / .prefab / .unity 里序列化的字符串不能扫也不能改）。
**节奏参数**集中在 `DialoguePacing`（Story/Core/DialoguePacing.cs）→ NpcStatsConfig.asset > Dialogue Pacing，NpcDirector 每帧发布，`speed` 0.7–1.5。旧→新：字速 8.3→11.7 字/s；句末停留 1.0→0.2~0.3 s；句间隔 0→0.15 s；逗号/句号/省略号停顿 无→0.06/0.12/0.3（省略号封顶 0.35）；转身等待 2.5→1.5 s；有音频时停留 = `audioTailGap` 0.25，字幕速度 = 字数/音频长度（夹在 6–24 字/s）。NpcLinePlayer 的 secondsPerChar / holdAfterLine 与 NpcActor.fallbackSecondsPerChar 已删（Menu 构建器两行赋值同删）。
**wait 缩短**：>1.5 s 的共 30 条 ×0.6（day1 11、day2 18、d3_main 1）；保留 day2 收音机新闻那条 wait 4（等收音机自带音频）和全部 wait_signal / wait_player / wait_gaze。注意：day1 观星 6 个长停顿也缩了（估算约 60 s）。
**TTS 脚本**：`Assets/Shicheng/Tools~/FishTTS/fish_tts.py`（+json +README）。先 `set FISH_API_KEY=…` 并填 `reference_id`，再 `python fish_tts.py --dry-run` → `--only "L_d1_wake_*"` → `--limit 10` → `--day day1`。接口按官方文档：POST /v1/tts、Bearer、模型走 header `model`（文档里没有 "s2"，默认 `s2.1-pro`，`s2.1-pro-free` 为 $0 测试）、`prosody.speed`。已用本地假服务测过 429 重试 / 缓存 / lines.csv 补 audio；未连真实 API。dry-run：276 条、约 1.95 万字符；跳过 CJK 0、skip_ids 1（L_d1_stars_hum）。
**音频位置**：`Story/Resources/StoryAudio/<id>.mp3`（NpcActor 本来就按 audio 列 → `StoryAudio/<id>` 回退，没改代码）；导入设置改在既有 StoryAudioPostprocessor（Mono、Vorbis 0.5、不后台加载）。偏离：保留 Decompress On Load 而非 Compressed In Memory，因为 LipSyncDriver 每帧 `AudioClip.GetData`。
**口型**：没有新建 NpcLipSync——NPC.prefab 已有 LipSyncDriver（uLipSync 元音，无 Profile 退音量）写 ExpressionController 独立嘴型通道 aa/ih/ou/ee/oh，不碰情绪；最大开口由 NpcLinePlayer 设 `MouthWeightScale`=0.7。打断：Stop() 停音频→嘴立即归零→字幕落下；Play 先 Stop，不叠音；SpeechPlayer 保证 3D。F1 面板新增 Voice 行。
**需你在 Unity 看**：嘴型是否自然（0.7 上限）、音量与 3D 衰减、字幕与语音是否同步结束、Decompress On Load 的内存；在 Unity 点一次 Export TTS Script 刷新 tts_export.csv（我离线只改了那 11 条）；先填 reference_id。

## I 实测 Bug 清单复核（未开 Unity；离线编译 0 错误；EditMode 600 过 / 8 败 = 基线；未新增测试）
**状态表**：已修 3（P0-01 M1-lite 到点停稳，`brakeDistance` / `NpcMoveMath` 短距离分支仍在，未动；P1-07、P1-08 路线与 `via` 不刹车已正确：屋内→`sheep_fence`(停+两句)→`farm_junction`(via)→`farm_field`，`farmhouse_door` 按 R1 已删）；部分 1（P0-02）；未修 5（P1-03、P1-04、P1-05、P1-06、P2-09）→ 本次修 6 项。
**P0-02**：`sheepn` 全项目不存在（场景 / StoryPoints.md / 代码均无），实际喂羊点是 `sheep_pen`（≠ 剧情点 `sheep_fence`，保持分开）。`goto` 被跳过（点缺失 / 不可达，原有 Console 警告）时新增只读系统键 `goto.failed`（Steps.cs `GotoStep.FailedKey` + SignalMemory 登记），day2.story `d2_sheep` 两处 `act feed` 用 `if !goto.failed` 包住，失败就不原地喂羊，剧情照常继续。
**P1-03**：day1.story `d1_graves` 删掉 `anim kneel / act tend_graves / wait` 与配套 `anim stand`，到点直接对话；`tend_graves` 活动与 Day 3 Routine 未动。
**P1-04**：`LeadStep.DefaultWait` 6→5 m（Near 3 / Back 12 / follow 3 m 未动）；day2 `lead sheep_pen` 显式 `wait=7`→`wait=5`。
**P1-05**：`SeekRun.Begin`（FreeTime.cs，`seek player` 与 free_time 找人共用）改 `NpcGait.Jog`，结束还原原步态；无 Jog 状态时 NPCMotor 既有回退 + 警告一次。`lead` / goto / Routine 仍 Walk。R1PacingTests 里 "seek 走路" 的一条断言按新规格改成 Jog（意图变更，非新增测试）。
**P1-06**：路线改 `cemetery → house_rear_right(via) → house_rear_left(via) → stargazing_kuri`（`house_back` 不再作停点）。新点位走"只补缺"：StoryPointsSetup.`ChasePoints` 加 `house_rear_right`、`house_rear_left`（菜单 Add Chase Story Points (fill missing)，初始 (0,0,0)，不动 29 点主清单与 Outline 镜像表），StoryPoints.md 补两行；B1PatchTests / P0Day1Tests / P1bDay2Tests 的点位清单同步加这两个。
**P2-09**：`lead … chat=` 本就是边走边说且落后时暂停；原只有农场段有。给 喝茶→墓地 / 墓地→观星 / 观星→卧室 各补 2 句（`L_d1_talk_graves_*`、`L_d1_talk_stars_*`、`L_d1_talk_home_*`，英文带 tone + 中文注释），无需 DSL 扩展。**lines.csv 与 TTS Export 没重生成**——请在 Unity 点 Export TTS Script / 同步 lines。
**需你手摆**：`house_rear_right`、`house_rear_left`（先跑菜单补缺；房屋右后 / 左后，离墙 ≥1.5 m，NavMesh 上）。没摆时 `lead via` 会因不可达等 UnreachableTimeout 后跳过。
**Unity 验证**：①开场卧室→门前不绕圈；②D2 到 `sheep_pen` 喂羊（临时改名点位看 Console 警告 + 不原地喂）；③D1 到墓地直接开口，无蹲/看碑；④墓地→观星绕屋后、途经点不停不说话、落后 5 m 左右她才等；⑤`sheep_fence` 停下两句小羊台词，岔路口不停；另看 seek 找人是否小跑。

## I-A 剧情小修（未开 Unity；离线编译 0 错误；EditMode 600 过 / 8 败 = 基线，FlowLint 6/6；没写新测试，3 条旧断言按新规格改了）
**①书房挡板**：新增 `Runtime/StudyEntryBlocker.cs`（运行时自建物体，不改场景）；day2.story `d2_fireside` 开头 `set d2.study_blocked true`，`d2_leave` 她说完晚安后清除（`d2_investigate` 开头再清一次；组件另有 3 s 看门狗：键为 true 但 d2_fireside / d2_leave 都没在跑 = 被中断 / 读档 / 死亡 / 非 Day 2，就自己清）。**选了物理挡板**：rig 有 CharacterController 时，在 StudyDoor 包围盒（+0.4 宽 / +0.5 厚 / +0.2 高）建隐形 BoxCollider（层取与 rig 层碰撞的那层）；玩家人在书房里时关掉不会被锁在里面；≤1.2 m 弹心声 `P_d2_study_blocked`（冷却 8 s）。没有 CC 或找不到门 → 退化为 enter 时传回"进书房前最后站的位置"（没用 study_door_out，StoryPoints 没新增），0.2 s 淡出入（场景里有带材质的 ScreenFader 才淡）。reactions.story `react_study_private` 加了 `!d2.study_blocked`（防双心声）。
**②锁存**：不新造——`seen.*` 就是全局锁存（Director.PostSignal 对任意信号、任意节拍都写；存档；不随天数 / 死亡清除；`wait_signal … seen` 早在 G 批有）。逐个核对后的改动：day1 `d1_hand_mirror` 触发条件加 `seen.item_placed.hand_mirror.fireplace`，已放好则说新增 `L_d1_mirror_there` 并跳过请求；day2 炉边手镜台词二选一（放了→mantel，没放但找到→mirror）；`d2_leave` 的手镜心声在 `seen.clue.mirror_card` 已有时跳过；`d2_investigate` 第 4 步改 `player.in.study or seen.task_done.safe_opened`、保险箱已开则不再说"就看一眼"。其余（clue:* / study_key / safe_note）本来就是 `wait_until seen.*`，已完成直接通过；d3_*.story 不依赖这些事件，没改。
**③喂羊**：全项目 grep，`sheepn` 只剩本文件旧记录里；`act feed`、`lead sheep_pen`、activities.csv / schedule.csv 的 feed 点位本来就是 `sheep_pen` → **无改动**，`sheep_fence` 保持剧情点。留意：Day 1 下午 `free_time at=sheep_fence act=tend_sheep` 用的是 tend_sheep（不是 feed），按你的规则没动。
**④重复原因（已确认，不是猜的）**：墓地→观星是 3 段 `lead`（house_rear_right / house_rear_left via + stargazing_kuri）共用 `chat=L_d1_talk_stars_`，池里只有 2 句，每段 lead 都是新的 LeadRun（LastChat 清空、随机挑）→ 跨段可能连播同一句；暂停 / 恢复会重进步骤、状态清零，同样会重播。没有"原有 chat + P2-09 同句"的重复来源。修复：`TaskRunner.LeadChatPlayed`（每次 Start 清空，跨 lead 段、跨暂停保留），LeadStep 抽句前剔除、Say 成功才记，用完就安静；`P0MoveTests.LeadChatsEvery…` 断言改成"每句只一次"。
**⑤压缩（句数 前→后；词数）**：炉边 35→22（383→207 词，−46%）；墓前 4→3（46→26），含路上闲聊 6→4；观星 9→8（含路上闲聊 74→51，−32%）；午餐 4→3（34→28）；另 d2_wake 6→5、植物独白 2→1。这些段落的 wait 全部 ×0.5（观星 8.4→4.2 等；炉边 `wait 3`→1.5、`wait_gaze` 5→3），dialoguePacing 参数未动。**被删 ID（18）**：L_d1_plants_leave L_d1_graves_glad L_d1_talk_graves_land L_d1_talk_stars_like L_d2_wake_pen L_d2_lunch_while L_d2_fire_candle L_d2_fire_cosy L_d2_radio_better L_d2_talk_tea L_d2_talk_stars L_d2_talk_list L_d2_talk_honey L_d2_talk_lamb_night L_d2_talk_winter L_d2_talk_snow L_d2_talk_radio_sleep L_d2_talk_smiled。**新增 `P_` 回应 15 条**（炉边 6 / 墓前 2 / 观星 2 / 午餐 2 / d2_wake 1 / d1_wake 1 / 植物 1，think、无语音、tone 写在 lines.csv tone 列；另 `P_d2_study_blocked` 1 条给挡板用）；新增 Kuri 句 `L_d1_mirror_there`。线索都保留（两只杯子、Sora"留下来"+山坡 / 花、"Where does the day go"、蜂蜜、Biscuit/Crumb、手镜回响）；剧本里本来没有 `fed` 回响，未新增。lines.csv 已同步（改文 21 / 删 18 / 增 17，note 行号刷新）。**文本改过的 21 条仍是旧 mp3**（字幕与语音会对不上），新增的 L_d1_mirror_there 还没有 mp3。
**★我需要在 Unity 里改哪些设置值？——无需改动任何序列化值**：StudyEntryBlocker 是运行时自建；`LeadStep.DefaultWait = 5` 是代码常量，.story 里只有 day2 `lead sheep_pen near=4 wait=5 back=14` 显式写 5；NPC prefab / NpcStatsConfig / 场景里没有任何 lead 等待距离的序列化字段，不会被覆盖。**但需要你点 / 跑**：Unity 菜单 Export TTS Script（刷新 Data/Export 三个文件），再 `fish_tts.py` 重生成这 22 条（21 改文 + 1 新增）；被删 ID 的 mp3 留在 StoryAudio 里成孤儿，可手删。
**Unity 验证**：①炉边期间走到书房门：被挡住 + 出心声（Console 找 `StudyEntryBlocker: box … at …`，核对盒子和门洞对齐；门轴不在门中心会偏位，调 `WidthPad / ThicknessPad` 常量）；她说完晚安后能进；18:00 时人在书房里不被关住；②墓地→观星：边走边说每句只一次，落后暂停再追上不重播；③炉边全程：6 句玩家回应字幕颜色 / 位置正常，节奏不拖；先放手镜再聊 → 说 mantel 句，Day 1 一开始就把手镜放壁炉台 → 她只说 `L_d1_mirror_there`；④白天提前用手镜读了卡，夜里不再出"That mirror…"心声；⑤TTS 重生成后字幕与语音一致。

## I-C 补充需求 6 项（未开 Unity；离线编译 0 错误；EditMode 600 过 / 8 败 = 基线，FlowLint 6/6；按要求没写新测试）
**1 做饭上桌**：day2.story `d2_lunch`：洗完 plate_1+plate_2 → `if !seen.served.dish` 才说 `L_d2_cook_table`（"Now let's put it on the table — the placemat's all set~"）→ `wait_until seen.served.dish timeout=30 nudges=1`（nudge `L_d2_cook_nudge_table`，再 30 s 共 60 s 参数）→ 超时 `L_d2_cook_table_skip` 圆场继续；已放好直接跳过（用 `seen.*` 锁存）。删 `L_d2_cook_serve`、`L_d2_cook_nudge_serve`。
**2 篮子**：场景 / 代码里没有 `Basket`，但 Zijian 有可抓取的 **`Harvest bag`**（`Prefabs/Harvest bag stand.prefab`，`FarmHarvestBag`，牌子 HARVEST BAG，作物放入随包带走）→ 视为篮子，不需要他再做。d2_harvest 里（Day 2 第一次收获）加心声 `P_d2_harvest_bag` "…I could carry these back in the bag."（只弹一次）；放入包里无信号，不做反馈。Handoff_Zijian.md §K 只是说明。
**3 剪毛**：`d2_sheep` 里"去田里"之前：问 `L_d2_shear_ask` → 等 `sheared:sheep`（30 s ×3 = 90 s 参数，nudge `L_d2_shear_nudge`，完成 `L_d2_shear_done`，超时 `L_d2_shear_later` "Maybe later~"）；已剪过（`seen.sheared.sheep`）→ `L_d2_shear_already`；完成与已剪均 `reward affection 2`。Zijian 回传没有剪刀 / 位置描述（直接选中羊），台词不提位置。
**4 任务板**：新增 `Core/BoardTasks.cs`（固定清单 `FixedTaskBoard`，不动 CommissionCatalog）；`SocialCoordinator` 在 Phase=Story 且 day≤2 时用固定清单（SyncFixedMode），`day_tick:n` 清完成项并归零计数，Day 3+ / Sandbox 仍是委托池；`TaskBoardView.ShowText`；完成 affection +2 走奖励表新行 `rewards.csv: board_done:*`（直接喂 `Rewards.OnSignal`，Control 不变，无新台词）；`SignalCatalog` 登记 fireside: / collected: / mined: / board_done:；面板 Social 分组下加 Day 1–2 Board 的 `+1 wood/stone/water/milk/sweep` 按钮。`L_d1_list_board` 改文（木头、石头、浇水）；Day 2 早上原本没有"又添了几件"一句，没新增（省配音）。
　真实信号：Water `watered:<plotId>` ×3（FarmCareSite.cs:322，每次浇水一条，不区分地块）；Milk `milked:cow` ×2（FarmAnimalCare.cs:35，每只每天一次）；Sweep `task_done:sweep_dust`（三堆灰只发一个，Cleanable.cs:83，日更新复位）；**Wood `collected:wood` ×5、Stone `mined:stone` ×3 Zijian 没有**（`CollectWood/CollectStone` 只改库存，原木 / 石头不是可抓取物，item_pickup 通道认不出）→ 需 Zijian 各加一行，见 `Handoff_Zijian.md` §J；在他加之前只能用面板按钮。
**5 BGM**：新增 `Story/Runtime/StoryBgmController.cs`（BGM_Player 现在是普通循环 AudioSource，无自定义脚本；两个声道交叉淡入淡出，第二个自动建在其子物体）+ `Story/Editor/StoryBgmMenu.cs`（Fill Default BGM Cues，只补缺不放 clip）。Inspector：takeOverPlayer / onlyInStory / defaultClip+defaultVolume / cues(name clip volume loop startSignal endSignal priority fadeIn fadeOut restoreDefaultOnEnd) / resetSignals / crossfadeSeconds 1.5 / musicVolumeMultiplier。回默认：死亡（Finale 回合除外）、任一场景卸载（回菜单 / 重开）、resetSignals。Cue（起 → 止，优先级）：stargaze `stargaze:start`→`stargaze:end` 10；fireside `fireside:start`→`fireside:end` 10；tea_danger `tea:offer`→`tea:accepted|tea:expired|chase:start` 30；chase `chase:start`→`chase:end` 40；basement `finale:gate_unlocked`→`story:finale_enter` 50；finale `story:finale_enter`→`story:finale_escaped|story:finale_returned|finale:give_up` 60。**新补发**：`fireside:start`（day2.story d2_fireside，收音机开后）、`fireside:end`（d2_leave 她说完晚安）；stargaze 对本来就有（day1.story d1_stars）。`tension` 没有 Control≥80 信号，略；真实信号名是 `tea:offer`（不是 offered）。farm_day = defaultClip（留空则沿用 BGM_Player 现有 clip / 音量）。
**6 描边**：`Shaders/FarmSide_OutlineHull.shader`（URP inverted hull 顶点描边：Cull Front、沿平滑法线外扩、`_OutlineColor/_OutlineWidth/_DistanceScale`，无几何着色器，SPI 兼容；硬边靠 `_SmoothBlend` 混径向方向，细长物体末端宽度略不均）+ `Shaders/Resources/FarmSide_OutlineHull.mat`（手写，供 Resources.Load，Shader.Find 兜底）+ `Story/Runtime/StoryItemOutline.cs`（扫描器每 4 s 给场景里 active 的 XRGrabInteractable 按名字 GetOrAdd；单子网格追加材质，多子网格建子物体；被抓 / 收到 item_pickup 等信号后永久关；`StoryItemOutline.Enabled` ↔ PlayerPrefs `FarmSide.ItemOutline` 默认开；颜色为静态字段 KeyColor #00E5FF / ToolColor #FFD400 / DangerColor #FF3B30，**不是序列化字段**）。名单：GateKey_Front、OldDoorKey、Fuse、StudyKey（青）、HandMirror、Flashlight（黄）；**没做** D3_Knife（她的道具，不是可抓取物）和 TeaCup。Contribution Summary 可引用：「Outline Shaders：Assets/Shicheng/Shaders/FarmSide_OutlineHull.shader（URP 顶点 inverted-hull 描边），运行时由 StoryItemOutline 给 GateKey_Front / OldDoorKey / Fuse / StudyKey / HandMirror / Flashlight 的材质数组追加描边材质」。
**追加到 Handoff_Zijian.md**：§J 木头与石头（P1：`collected:wood` / `mined:stone`）、§K 篮子 / Harvest bag 说明。
**★我需要在 Unity 里手动做什么**：①打开 Main，选 BGM_Player → Add Component `StoryBgmController`（自动带入现有 clip 和音量 0.25）→ 菜单 `FarmSide/Tools/Build/Story/Fill Default BGM Cues` → 给 6 个 cue 各拖 clip（要换默认 farm_day 就拖到 defaultClip）→ 存 Main；②菜单 Export TTS Script，`fish_tts.py` 重生成 9 条（新增 8：L_d2_cook_table / _nudge_table / _table_skip、L_d2_shear_ask / _nudge / _done / _later / _already；改文 1：L_d1_list_board；另有 P_ 心声无语音）；③让 Zijian 加 §J 的两行信号；④Shicheng_NPC 里没有 TaskBoardView 的话先跑 Add Task Board；⑤无需改任何序列化数值（shader / mat / 脚本由 Unity 自动导入）。
**验证**：①Play Day 1：板上 3 条，面板按 `+1 water` ×3 → Water 3/3 变绿勾删除线，Console `[Social] fixed board` + affection +2；睡到 Day 2 的 08:00 → 5 条且计数归零，Day 3 切回委托；②Day 2 剪毛（90 s 兜底）、做饭洗盘后提示上桌（提前放好应跳过，60 s 兜底）；③BGM 面板发 `stargaze:start/end`、`chase:start/end`、`story:finale_enter`，听交叉淡入淡出、高优先级不被打断；④Play 看钥匙 / 保险丝 / 手电的描边，抓起后消失，Quest 上看 Single Pass Instanced 双眼是否一致、描边宽度是否合适（`width` 默认 4 mm）。

**补丁 J（lead 等待距离全局可调）**：①字段 `leadWaitDistance`（默认 5.0 m，`[Min(1)]`），在 `NpcMoveTuning`（`NPCMotor.tuning`）的 Follow 组里，紧跟 `followDistance` / `followResumeMargin`；`LeadStep.EffectiveWait` 经 `NpcActor.LeadWaitDistance`（ILeadTuningActor）读取，没有该接口（EditMode 测试）或值 <1 时回退常量 `DefaultWait = 5`，并夹在 near ≤ wait < back 之内；`.story` 的 `wait=` 仍然优先。
②Unity 里改：Hierarchy 选 `Shicheng_NPC`（NPC 根对象，挂 NPCMotor 的那个）→ Inspector 的 NPCMotor → `Movement feel` → `tuning` → `Follow (#011…)` → `Lead Wait Distance`（想改所有场景就改 NPC prefab，不要只改场景实例）。
③`.story`：删除 day2 `lead sheep_pen near=4 wait=5 back=14` 的 `wait=5`（等于旧默认，走全局）；保留 near=4、back=14（有意）。day1 与其余 lead 本来就没写 wait=。`P0MoveTests` 里 `wait=5` 是测试夹具，未动。
④F1 面板新增一行 `Lead wait: global X m · this lead Y m (default / wait=)`（`UNITY_EDITOR || DEVELOPMENT_BUILD` 内，随现有调试代码）。
⑤**需要**跑一次菜单 `FarmSide/Tools/Build/Story/Apply Lead Distance Default`：旧 prefab / 已打开场景里的 NPCMotor 序列化值是 0（未初始化，运行时会走常量 5，所以不跑也不会出错，但 Inspector 里会显示 0）；它只把 0 改成 5.0，幂等、场景部分可撤销，不碰其它字段。离线编译 0 错误，EditMode 600 通过 / 8 失败（与基线相同，均为离线 JsonUtility 限制）。

**K-B（菜单走动 · 任务板命名 · 教学自动跳过）**——离线编译 0 错误，EditMode 600 通过 / 8 失败（与基线相同）；未启动 Unity，菜单走动没有在 Unity / 头显里实测。
**① MenuMoveBounds**（新 `Menu/Runtime/MenuMoveBounds.cs`）：`MenuSceneFlow.ActivateMenu` 里运行时 `GetOrAdd` 到 Menu_root（MenuController 所在物体），不改任何场景。菜单里 XRI 的 provider 全被禁用、也没有重力 provider，庭院外的草地只有视觉网格没有碰撞体，所以**不启用 provider**，改用自己的 InputAction（左摇杆 / WASD / 方向键走，右摇杆 X / Q E 转向）直接移动 XR Origin 根节点（I-B 的 FovRestrictor 会因此收缩）。`menuRadius` 默认 **4 m**（庭院 5×5 m，柜台外半径 1.03 m，木牌在 (-0.12, 1.12)；4 m 圆内草地只比庭院低 0.15 m，没有悬崖）；`EndingARadius` = 风车 / 庄园到出生点的最大距离 + `endingAMargin` 5 m ≈ **170 m**（庄园在 165 m；位置取 `Environment/Windmill`、`Valley Manor` 的 Transform，找不到才用 MenuConfig 的极坐标；`endingARadiusOverride` 可手填）。结局 A 标志：只读新属性 `MenuSceneFlow.EndingAUnlocked` = 存档 `EndingProgress.endingACompleted` ‖ 本次 `CompletedEnding==EndingA` ‖ 编辑器模拟解锁。越界按指数平滑推回边界（`pushBackSharpness`），不是硬卡。地面：向下射线（忽略 rig 自身；与草地解析高度差 >0.35 m 的碰撞体当家具忽略），射线打空就用 `MenuMeadowShape.Height`（和地面网格同一函数），Y 平滑；坡度 >30° 不走。**没有用 NavMesh**，场景里也没有水面 / 悬崖；"距庄园 / 风车 8 m 的观景点"退路已实现（`viewpointStandoff`），只在 MenuConfig 缺失时才触发，当前场景不会触发。另有禁入圆（柜台弧、木牌、Kuri、树、风车 3.2 m、庄园 12.5 m）防穿模。启用条件：Mode==Menu 且未 busy，页面 Home / Settings，没有眼睛过渡 / 结局欢迎；点 Start / Farm Life 后（`transitioning` / `busy`）立即停，回菜单自动恢复。结局 A 后的庭院自由走动（PostEndingFreeRoam，原有 5×5 围栏）没动。Gizmos：Play 中选中 Menu_root，绿圈 = menuRadius、橙圈 = EndingARadius、红圈 = 禁入圆。
**② 任务板**：名称只在 `Story/Core/BoardTasks.cs` 的 `BoardTaskCatalog.All` 一张表里（有计数的自动加 `(n/m)`）：Day 1 `Collect the wood (0/5)`、`Mine the rocks (0/3)`、`Water the plant in the living room`（Target=1，信号 `task_done:water_houseplant`，Yunfan 日更新后会复位）；Day 2 另加 `Milk the cows (0/2)`、`Sweep up the dust in the house`。奖励（`board_done:*` affection +2）、面板按钮（按 def.Id 发 PanelSignal，`+1 water` 现在一次就完成）不用动；没有测试依赖旧名称 / 旧计数。`L_d1_list_board` 改文为 "…collecting some wood, mining a few rocks, and watering the plant in the living room."（day1.story + lines.csv 已改；`Export/tts_*` 与 manifest 没手改，下次 Export TTS 会按 hash 标出这一行需要重录）。
**③ 教学自动跳过**：新 DSL 步骤 `teach intro=A|B nudge=C|D wait=<signal>[&<signal>] praise=E timeout=s nudges=n [must] [act=name:秒] [all=<行>]`（`Story/Core/TeachStep.cs` + 解析器 1 个 case + TaskRunner 两个集合）。锁存沿用 I-A 的 `seen.*`（任何信号任何时候发出就记，存档，不随日 / 任务清空，所以没有另建 `done.`）。进入步骤时 `wait` 已在 seen 里 → 跳过 intro / act / nudge，只播 praise；同一块里紧跟着的多个步骤也已完成 → 只播一句 `all=` 的总夸奖，其余步骤直接放行（中间夹 `set` 不打断）；没做完则 intro → 按时间提醒 → 完成后 praise。改造的块：`d1_chores` 扫地 + 擦窗（总夸奖 `L_d1_all_done`）、浇花（可选，单独，已浇直接夸）；`d1_field` 翻地 / 播种 / 施肥 / 浇水（`L_d1_all_done_2`）；`d1_tea` 拿壶 / 接水 / 开火 / 烧开 / 倒茶（`L_d1_all_done`；原本没有 praise 的步骤已完成就静默跳过，"Is that for me?" 和 receive 递杯子没动）；`d2_lunch` 切菜 / 下锅开火搅拌 / 洗盘（`L_d2_all_done`；上桌原本就有 `if !seen.served.dish`）；`d2_fireside` 蜡烛 / 壁炉 / 收音机（`L_d2_all_done_2`）。没动：lead / goto / receive / sit 等要玩家在场的节拍。**新增台词 4 条（待 TTS）**：`L_d1_all_done` "[surprised]Oh, you've already done all of that!"、`L_d1_all_done_2` "[joy]You've been busy! That's all done already."、`L_d2_all_done` "[surprised]Oh, you got ahead of me — that's all done!"、`L_d2_all_done_2` "[shy]You've even got the room all cosy already."（均带 tone，已进 lines.csv）。行为变化请知悉：①提醒用完仍没做，**不再播 praise**（以前照夸）；②`seen` 是"曾经做过"，Day 2 的步骤若玩家 Day 1 已做过也会被跳过；③炉边壁炉一步没有 intro（蜡烛已点时，壁炉要等 40 s 才有提醒）。已改的旧测试：GSignalHookupTests（田间全做完 → 一句总夸奖）、R1PacingTests ×2、P0WrapUpSignalTests ×1（结构 / 信号种类断言）；`Docs/SignalCatalog.md` 已重导。另用临时场景测试跑过 正常 / 提醒 / 首步已做 / 前两步已做 / 讲第一步时抢先做完 / 午饭全做完 / 午饭做一半，全部符合预期后已删除。
**④ 你需要在 Unity 里手动改什么**：**无需改动**，没有必填数值。可选：Play 中选中 Menu_root 看 Gizmos，按手感调 `MenuMoveBounds` 的 `menuRadius` / `moveSpeed`（默认 4 m / 1.6 m/s）；首次打开 Unity 会给 `MenuMoveBounds.cs`、`TeachStep.cs` 生成 .meta；待重录 TTS：`L_d1_list_board` + 上面 4 条新台词。
**⑤ 验证步骤**：a) Play 菜单：摇杆 / WASD 走动，绕摊台、木牌、Settings 木牌一圈，走到 4 m 外应被缓缓推回，不穿柜台 / Kuri，走动时 FOV 应收缩；点 Settings 仍可走，点 Start 立即停；b) 通关结局 A（或编辑器 Toggle Simulated Unlock）回菜单：能一路走到风车和庄园边（约 170 m 半径），远处地面随草地起伏，不悬空；c) Day 1 田间：先自己翻地 / 播种 / 施肥 / 浇水做完再让她开口，应只听到 `L_d1_all_done_2` "You've been busy! That's all done already." 一句，随后 `L_d1_field_done`（不再讲锄头 / 肥料）；只做完翻地则直接听到 "Look at that, nice and soft!" 再讲播种；d) 任务板 Day 1 显示三条新名称，浇一次客厅盆栽即打勾。


## V0.2 L1 · 会话 1（B01 / B03 / B09 / B10 / B11）——未开 Unity；离线 Roslyn 编译 0 错误（6 个程序集）；EditMode 600 过 / 8 败 = 基线（同一批 JsonUtility 离线失败）；没新增测试文件，改了 2 条旧断言（见 B09 / B10）
**B01 大门警报音**（做法已确认，听感未确认）：新增 `Story/Runtime/AlarmPlayer.cs`，`MainLineCoordinator.Attach` 里和 ChaseShouts / NpcEyeGlow 一样自动挂到 director 上；沿用 `alarm:on` 信号（目录描述改成 B01，`Docs/SignalCatalog.md` 已重导），`Debug.LogWarning("ALARM (placeholder)…")` 改成 `Debug.Log`。是否发声由主线状态决定：`Logic.Chase1Loop`（did.alarm 真且 did.chase1_done 假）且未 Blocked（Ending B / Released）且 director 阶段为 Free。所以：Chase1 死亡重试期间继续响（这些标志不动）；读档 / 重进场景由协调器 `Logic.Restore` 恢复后自动续播；`finale:gate_unlocked`、`story:finale_enter` 另外直接订阅，立刻淡出；Sandbox / Menu / Farm Life（阶段非 Free）不响。2D（spatialBlend 0），AudioSource 自己 loop，淡入淡出 0.6 s；混音组跟随 `StoryBgmController.Instance` 的 BGM_Player 组（Main 运行时由 MenuSceneFlow 指派），这样总音量滑条生效；没有 BGM 组就直出。
　**选了 `Audio/alarm/seamless-loop-alarm.mp3`**：名字声明可无缝循环，三个文件里最长（约 0.9 MB，循环周期长，不像短 siren 那样一圈圈刺耳）；`siren-loop-alarm` 是备选（短、更刺耳），`security-alarm` 不带 loop 标记。**我没法听，也没法验证文件头是否真无缝**，由 AudioSource.loop 兜底，接缝若有咔哒声请换 siren。
　**剪辑与音量放在 `NpcStatsConfig`（新字段 `alarmClip` / `alarmVolume` 默认 0.35）而不是 StoryAudioConfig**：StoryAudioConfig 只是编辑器 TTS 配置，不在 Resources 也没人在运行时引用它；director.config（NpcStatsConfig）在场景实例和 FarmNpcContent 两条路都能拿到。AlarmPlayer 另有 `clipOverride` 字段可手拖。
　文件：`AlarmPlayer.cs`(新)、`NpcStatsConfig.cs`、`MainLineCoordinator.cs`、`SignalCatalog.cs`、`Story/Editor/NpcTuningMenus.cs`(新)。
　**我要在 Unity 里做**：等 Unity 导入 `Audio/alarm/*.mp3`（这三个文件之前没有 .meta）→ 菜单 `FarmSide/Tools/Build/NPC/Fill Alarm Clip`（只填空：对所有 NpcStatsConfig 资产，alarmClip 为空才写）。再调 `alarmVolume`（NpcStatsConfig 里 Alarm 组，0.35）。验收：开前门 → 响 → 被抓重试仍响 → 开旧门停。

**B03 Ending A Credits 后 Home 消失**（根因已确认；Unity 内未验证）：
　· `HideEndingPages` 的调用点只有一处：`MenuSceneFlow.FreeRoam.cs:50`（`CompleteEnding(returned:false)`，即 Ending A 的 Credits 结束 / 跳过）；Ending B 走 `returned:true` 分支，从没调用过它，没动。`RestoreHome` 唯一调用者是静态 `ReturnToMenu`（MenuSceneFlow.cs:538），全仓库（含 Yunfan / Zijian / _Shared / Finale / Story）没有任何 `ReturnToMenu` 调用方。
　· 隐藏是 K-B 之前"PostEndingFreeRoam 只露场景"的设计，**不是为了不挡风车 / 庄园**（Home 挂在牌子上本来不挡路）。但真正的问题不止页面：Ending A 结束后 `Mode = PostEndingFreeRoam`，而 `FarmEntryBlocker` 要求 `Mode == Menu`（Restart / Farm Life 会报 "A scene change is still in progress."），`MenuMoveBounds.ShouldRun` 也要求 `Mode == Menu`（扩大后的走动半径不会生效）。只把 Home 显示出来，按钮会是死的。
　· **改法**：Ending A 的 Credits 结束（自然播完与 `TrySkip` 都经 `CreditsPlayer.Finish` → 同一个回调 → `CompleteEnding`）后直接进入 **Menu 模式 + 完整 Revealed Home**。`MenuController.HideEndingPages` 删除，新增 `RestoreHomeAfterEnding()`：清 `pendingButton` / `hovered`，`CurrentPage` 若是 Credits / Hidden 走 `ShowPage(Home)`，若已是 Home（`ShowPage` 同页短路）则手动开 home、关 settings / credits，`SetHomeInput(true)`，`RefreshCreditsControls()`，`ApplyHover()`。`CompleteEnding(false)` 里：不再 `ReleaseSky`、不再 `EnsureCourtyardBounds`、不再 `SetFarmSystems(true)` / 启动 GameClock（这些是 XRI 自由走的配套）；`Mode = Menu`（Ending B 仍是 `EndingBFreeRoam`，原样）；记录完成（Door 入口）后 `ApplyMenuProgress(menu)`，让 Farm Life 牌子按现有解锁规则立刻出现（之前记录在显示之后才写，牌子会漏）。
　· 走动：由 `MenuMoveBounds` 接管（Ending A 半径，K-B 的设计目标），旧的 5×5 隐形墙 `EnsureCourtyardBounds` 方法保留但 Ending A 不再调用（MenuMoveBounds 直接改 rig 位置，物理墙既挡不住它也无必要）。`PostEndingFreeRoam` 枚举值、`ReturnToMenu` 庭院分支都没删。**这是对"Ending A 后 XRI 自由走 + 5×5 围栏"的行为变更**：现在走动速度是 MenuMoveBounds 的 1.6 m/s、天空用菜单本地时间、GameClock 不再流动；请在头显里确认可接受。
　· **Restart 完整调用链（读代码得到）**：Home 的 Restart 按钮（Revealed 时 Start 的标签）→ `MenuController.QueueClick`（`CanClick`：非 endingArrival / transitioning / welcome）→ `Update` 的 `case Command.Start` → `RequestFarmEntry()`：`SunshineRegistry.Reset()`（新种子、#5）+ `StartRequested` → `sceneFlow.FarmEntryBlocker(false)`（`!busy && Mode == Menu`，场景可加载）→ `TryEyeTransition`（要求 `CurrentPage == Home`）→ `MenuSceneFlow.PrepareFarm`：`HideMenuPresentation` → `SetFarmSystems(true, 无移动, 无时间规则)` → `clock.JumpTo(Day1StartHour)`（**时钟重置**）→ `StageFarmLoad(StoryGameplay)` + `LoadFarm`（Ending A 进菜单时 `EnterMenu` 已 `UnloadFarm` 且 `director = null`，所以是全新加载，**旧剧情状态不残留、Director 唯一**；`StageFarmScene` 找到新 director，出现第二个才报 "only one NpcDirector"）→ `TeleportToDay1Spawn` → `BeginDay1` → `Ending = None; CompletedEnding = null; Mode = StoryGameplay` → `FinishFarmEntry` → `UnloadMenu`。
　· 文件：`MenuController.cs`、`MenuSceneFlow.FreeRoam.cs`、`Docs/Systems/EndingProgress.md`（PostEndingFreeRoam 那一行）。
　· **我要在 Unity 里做**：无菜单。头显里走一遍：Ending A → 栗子祝贺 → 自动 Credits（再试一次中途 Skip）→ Home 完整（FarmSide / A Tribute to MiSide，Restart / Settings / Credits / Quit，Farm Life 牌按解锁）→ 悬停表情 → 走到风车 / 庄园 → Settings 往返 → Restart 重开 Day 1（时钟 08:00 类起点、只有一个栗子）。

**B09 Chase1 巡逻跑步 + 速度**（做法已确认；实机手感未验证）：`ChaseTask.UpdateGait` 的 walk 集合去掉 `Patrol`，只剩 Search / Prepare / Caught；Patrol 沿用 `ChaseGaitTable.GaitOf(tier)` 与 `TargetSpeed`，仍走 `ChaseWorld.ApplyGait` → `ChaseSpeedTuner`，没写新通道。`tierSpeedRatio` 与 `DefaultRatio` 的 C# 默认值改为 {0.85, 0.92, 1.00, 1.10}，`playerRefSpeed` 默认 2.0 → 2.5。
　**单位**：`tierSpeedRatio` = 占 `playerRefSpeed` 的比例，乘出来是目标 m/s；Animator 播放倍率另由 `ChaseSpeedTuner` 算（= 目标速度 / 片段速度，夹 0.6–1.6），你说的 0.8–0.9 是前者。
　**playerRefSpeed 核对**：Main 里 XR Origin 是 Starter Assets 的 `XR Origin (XR Rig)` 预制体，`DynamicMoveProvider.m_MoveSpeed = 2.5`（`Main.unity` 里没有对它的覆盖），所以摇杆推满 = **2.5 m/s，不是 2.0**（只读核对；摇杆没推满、转弯、FOV 限制器会让实测更低，F1 面板 `world.PlayerSpeed` 可实测）。
　**旧值 → 新值（NpcStatsConfig.asset 实际序列化值，前后都记录在此）**：`settings.chase.tierSpeedRatio` {0.75, 0.85, 0.95, 1.1} → {0.85, 0.92, 1.0, 1.1}；`playerRefSpeed` 2 → 2.5。目标速度 m/s 旧 1.5 / 1.7 / 1.9 / 2.2 → 新 2.125 / 2.30 / 2.50 / 2.75。以片段速度 jog 2.58 / run 3.72 估算播放倍率：旧 tier1 ≈ 0.58（被夹到 0.6）→ 新 tier1–3 ≈ 0.82 / 0.89 / 0.97（jog），tier4 run ≈ 0.74；tier4 用 run 片段慢放 0.74×，脚步滑动与否**未验证**。ChaseSpeedTuner 会在跑动中修正片段速度估计。
　**Jog 比例 < 1 的设计保留**：tier 1–2（0.85 / 0.92）玩家直线跑就能甩开她，靠转弯 / 障碍拉距离，tier 3（1.00）持平，tier 4（1.10）才追上；没动。
　旧测试 `D3BChaseTests.TierSpeedsAreShareOfThePlayersSpeed` 的期望值按新比例改成 {1.7, 1.84, 2.0, 2.2}（playerRefSpeed=2 的固定输入，非新增测试）。
　**菜单** `FarmSide/Tools/Build/NPC/Apply Chase Tuning Defaults`（`Story/Editor/NpcTuningMenus.cs`）：对所有 NpcStatsConfig 资产按字段表 `NpcTuningMenus.ChaseTuning`（路径 + 新值 + 原因）逐项写入，只写字段表里的项，幂等（第二次 0 项改动）、可 Undo、Console 每项记录 旧→新；不碰 Main / 场景 / 预制体。**会话 2 往同一个数组追加一行即可**（数组类型用同一个 `Field(path, why, values…)`，标量写 1 个值，数组写多个）。
　**我要做**：Unity 里点一次 `Apply Chase Tuning Defaults`（不点的话，已序列化资产仍是旧值，C# 默认值不会改动它）。
　文件：`ChaseLogic.cs`、`ChaseTask.cs`、`D3BChaseTests.cs`、`NpcTuningMenus.cs`。

**B10 死后醒来的内心独白**（做法已确认；Unity 内时序未验证）：不新造信号。`react_good_morning` 的 `wake.after_death` 分支（只有 Tea 死亡——喝茶和茶追逐被抓——经 `NpcDirector.OnDied` 设置；普通睡觉醒来与 Chase1 死亡都走不到）里，原 `wait 1.5` 之后、她说 `L_r_morning_after` 之前加 `think L_d3_wake_dream` + `wait 0.6`。时序：`player_awake` 在黑屏中发出，眼睛渐亮 1.2 s（VrEyeTransition.fadeIn），`wait 1.5` 之后眼睛已睁开；`think` 阻塞到字幕播完，栗子的晨间招呼在独白结束 + 0.6 s 之后才出，所以不会抢同一时刻。每次 Tea 死亡都会重设 `wake.after_death`，故每次都出（`react_good_morning` 自带 60 s 冷却，两次 Tea 死亡间隔 <60 s 在实际流程里不会发生；`when mode.free` 在 Day 3+ 成立）。
　**新增台词（1 条）**：`L_d3_wake_dream` "…Was that a dream? What time is it…"　# 心声：……是梦吗？现在几点了……（speaker `player_voice`，tone 按现有 think 惯例写在注释里：quiet, a little dazed）。**不进 TTS**：`LineTable.IsVoiced` 对 player_voice 返回 false，Export TTS 与 manifest 都跳过；不用重录。已同步 `lines.csv`（note 行号 113）。reactions.story 此处之后的行号整体 +4，`lines.csv` / `Docs/SignalCatalog.md` 里 "inline: reactions.story:N" 的注记（仅说明文字）有的已过期，下次同步会刷新（SignalCatalog 已重导）。
　旧测试 `P0DailyTests.AfterADeathSheIsAlreadyByTheBed` 的时间轴按新顺序改了（先 think，再 say），断言意图不变。
　文件：`Story/Data/reactions.story`、`Story/Data/lines.csv`、`P0DailyTests.cs`。**我要做**：无。

**B11 手环名字放大 + 换色**（做法已确认；VR 内可读性与描边效果未验证）：
　· 手环脚本全在 Shicheng 内：`Finale/Runtime/WristTag.cs`（行为 / 名字变化）、`NameTag.cs`、`WristDial.cs`（`BuildPlayerBand` 布局）、`FinaleConfig.cs` + `Finale/Data/FinaleConfig.asset`。手环是运行时生成的（`NpcDirector` 创建 ambient 版，Finale 场景里有自己配置的一个），不是 Editor 菜单 / 预制体生成，**没有菜单要跑**，也没有 Shicheng 以外的东西要谁改。
　· 放大：新字段 `wristNameScale`（默认 **1.4**）同时乘名字行高与行宽（`wristNameMaxHeight` / `wristNameWidth`），底板随之变大；表盘大小不变。颜色：新字段 `wristNameColor` 默认 `#FFC94A`（暖琥珀），底板是近黑 `wristTagPlateGlow (0.035,0.03,0.025)`，对比度足够；描边 `wristNameOutlineColor #3A2200` / `wristNameOutlineWidth 0.18`（TMP 描边）；`wristNameGlow 0.25` 仅在文字着色器带 `_GlowColor` 时生效——默认移动版 SDF 着色器没有，**所以实际靠描边 + 闪烁**，是否够醒目未验证。这些全是 FinaleConfig 的新字段：已有 FinaleConfig.asset 里没有它们，会直接取 C# 默认值（不需要菜单），Inspector 里会出现新的 "Wrist name highlight" 组，可调。
　· 名字变化提示：`WristTag.Update` 的名字轮询（每 1 s，身份变化时才触发；抬手不触发）→ 原有 scramble（`tagGlitchSeconds`）→ 新增 `NameHighlight`：`wristNamePulseSeconds` 1.5 s，两次颜色闪烁（琥珀 → `wristNameFlashColor #FFECB0`，非纯白）+ 大小脉冲 `wristNamePulseScale` 1.15 + 新名字 alpha 0.35 → 1 淡入；`SetName` 被打断 / 非动画设置时会复位颜色与缩放。**Tea 死亡时名字在闭眼期间就变了**，所以变更检测在 `SleepController.IsSleeping` 期间推迟，睁眼后才播 scramble + 高亮（轮询 0.2 s），保证玩家看得见；Chase1 死亡不睡觉，立即播。不改手环模型、名字生成规则、存档格式。
　· 文件：`FinaleConfig.cs`、`WristDial.cs`、`WristTag.cs`、`WristNameStyle.cs`(新)。**我要做**：Quest 上抬手看大小是否够；不满意在 FinaleConfig 的 Wrist name highlight 组里调 `wristNameScale` / 颜色 / 描边（名字显示上限 `wristNameMaxHeight` 的 Inspector 滑条上限 0.015，乘 1.4 后仍在范围内）。

**★我必须手动做的清单**
1. 等 Unity 导入 `Audio/alarm` 后：菜单 `FarmSide/Tools/Build/NPC/Fill Alarm Clip`。
2. 菜单 `FarmSide/Tools/Build/NPC/Apply Chase Tuning Defaults`（把 tierSpeedRatio / playerRefSpeed 写进 NpcStatsConfig 资产）。
3. Inspector 可选微调：NpcStatsConfig 的 `alarmVolume`；FinaleConfig 的 Wrist name highlight 组。
4. 没有要放的点位；没有要重录 TTS 的台词（新增的 `L_d3_wake_dream` 是 think，不进 TTS）。
5. 新脚本（`AlarmPlayer.cs`、`NpcTuningMenus.cs`、`WristNameStyle.cs`）首次打开 Unity 会生成 .meta。

**没有验证的**：①alarm 文件的听感与循环接缝；②B03 整条 Ending A → Home → 走动 → Restart 链路都只做了读码 + 编译，没跑 Unity / 头显（尤其 Mode.Menu 下 MenuMoveBounds 以 Ending A 半径启动、Farm Life 牌子出现、Restart 全链路）；③B09 Patrol 慢跑的手感、tier4 run 片段 0.74× 慢放是否滑步、`ChaseSpeedTuner` 修正后的实际速度；④B10 think 与栗子晨间招呼的实际先后（按 fadeIn 1.2 s / wait 1.5 s 算的，没在游戏里看）；⑤B11 TMP 描边是否生效、1.4× 在 VR 手腕上是否清晰、Tea 死亡后高亮是否落在睁眼之后；⑥`AlarmPlayer` 混音组跟随 BGM 组的时机（BGM_Player 的组由菜单流程在运行时指派，没实机确认）。
**离线结果**：`cc.py all`：Core / KuriSubtitle / Assembly-CSharp / Story.Tests / 两个 Editor 程序集全部 0 错误；EditMode：600 PASS / 8 FAIL（SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.FixtureTestScript…，与基线相同）。

## V0.2 L2 · 会话 2（B04 / B05 / B06 / B07）——未开 Unity；离线 Roslyn 编译 0 错误（6 个程序集）；EditMode 600 过 / 8 败 = 基线（同一批 JsonUtility / Application 离线失败）；没新增测试文件，改了 4 条旧断言（30 s→10 s ×2、默认右手→左手 ×2），另加 1 条 `ForceExpire` 断言

**B04 左撇子递茶 / 点击接茶**（做法已确认；Unity 内动画与手感未验证）
　· **剪辑与 DSL 名字**：`X Bot@Reaching Out.fbx` → 状态 `ReachOut`，DSL **`anim reachout`**（触发器 ReachOut）；`X Bot@Drinking.fbx` → 状态 `Drinking`，DSL **`anim drink`**（触发器 Drink）；`X Bot@Sitting Idle.fbx` 就是已有的 Sit 状态，DSL **`pose sit`**（老写法 `anim sit` 也行）。两个新 FBX **还没有 .meta（Unity 没导入过），所以不在 Controller 里**。Controller 是生成的：改在 `Scripts/Editor/NPCPoseSetup.cs` 的表里（菜单 `FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator`，幂等 / Undo），没手改 `.controller`。ReachOut：非循环、**没有 Exit Time**（停最后一帧），只有 `IsMoving → Idle`（她开始走才放下）；Drinking：非循环，exit time 0.92 → Idle，外加 IsMoving → Idle。都从 Any State 进（不可自转）。
　· **惯用手**：`Story/Core/BodySteps.cs` 新增 `NpcHands.Dominant = Left`（唯一一处）。`hold` / `receive` 不写 hand= 时都用它；`FindCup` / `BuildFallbackCup` / `KnifeInHand` / `CleanupCup` / `CleanupProps` 读它；刀也在左手。`release` 不写仍是两只手。注意：Day 1 的 `receive tea_cup` 现在也是左手接。
　· **左手偏移**：`ItemCatalog.Entry` 新增 `leftHoldSet` / `holdPositionLeft` / `holdEulerLeft`；没勾 `leftHoldSet` 时用右手镜像兜底（位置 x 取反，旋转 y/z 取反）。现在资产里所有物品的右手偏移都是 0，所以镜像也是 0。新菜单 **`FarmSide/Tools/Build/Story/Fill Left Hand Hold Offsets`**：只填没设过的条目（镜像值）并勾上，幂等 / Undo，跑完选中资产，在 Inspector 微调。
　· **d3_tea.story**：`goto kitchen_stove → act make_tea 6 → hold tea_cup（左）→ emit tea:cup_ready → seek → face/look → anim reachout → emit tea:offer → say L_d3_tea_offer → follow on → wait_signal tea:accepted|tea:expired`；`anim give` 和那行注释已删。跟随时她走路会放下手臂，**协调器在她停下 0.6 s 后自动把 ReachOut 再伸出来**（Offering 期间；没 ReachOut 状态时只警告一次）。
　· **接茶 = 点击栗子或杯子**：新文件 `Story/Runtime/KuriClickTarget.cs`，由 `MainLineCoordinator.Attach` 运行时挂到栗子身上（不改 prefab），在她身上的 CapsuleCollider 上加 `XRSimpleInteractable`。select 一次 = 点一次（下一帧自动放开，0.5 s 去抖）：Offering 中 → `MainLineCoordinator.TryAcceptByClick()` → `RaiseSystem(tea:accepted)`（与 `OnCupGrabbed` 同一条路径，不发 npc:click，所以**优先于普通点击反应**）；否则发 `npc:click`。面板的 npc:click 在 Offering 中也按接茶处理。杯子仍 `Arm`，`Cache()` 改成查子物体的 `XRGrabInteractable`，找不到只警告一次；`GetOrAdd` 也按子物体判断。两条路径都过 `TeaFlow.Accept`，只结算一次。
　· **喝下再死**：`OnAccepted` 立刻停掉 `d3_tea_run`（否则脚本会 release 杯子）、`HoldRoutine(2.8 s)`、停步；协程里杯子 0.8 s 缩小并隐藏（玩家若抓到了，会先强制松手、杯子回她手里），她保持 ReachOut 末帧；然后 `drank:tea` → `DeathCoordinator.Die(Tea)` → 杯子恢复大小、放下在她手下方（空杯）、手臂回 Idle。没加台词。
　· 文件：`BodySteps.cs`、`ItemCatalog.cs`、`NpcActor.Body.cs`、`NpcActor.cs`、`DangerousTeaCup.cs`、`KuriClickTarget.cs`(新)、`MainLineCoordinator.cs`、`d3_tea.story`、`NPCPoseSetup.cs`、`ItemCatalogMenu.cs`、`reactions.story`、`SignalCatalog.cs`。

**B04-5 点击没反应：根因已确认（读码）**：#005 点击入口**从来没做过**——全项目只有调试面板会发 `npc:click`；栗子身上只有一个 CapsuleCollider（Default 物理层，非 Trigger），**没有任何 Interactable**；而且就算发了 `npc:click`，也只有 Day 1/2 自由时间和 `d2_fridge_hint` 在听，平时没有任何反应任务。Director 没有"吞掉"它（普通 reaction 在剧情任务占身体时本来就被拒，这是设计）。修法：上面的 `KuriClickTarget` + 新反应 `react_click`（`on=npc:click cooldown=4`：转身、看玩家 1.5 s，**无台词**；剧情任务占身体时自然不触发）。**交互层未确认**：`XRSimpleInteractable` 用默认 Interaction Layer（Default）；如果 Starter Rig 的手部 Near-Far / Ray Interactor 的 Interaction Layer Mask 不含 Default，就点不到——这是队友 / 共享 rig 的设置，我没改，请在 Unity 里看 Console 的 `[Click] … clickable (… interaction layers N)` 并对照手上 Interactor 的设置。

**B04-6 Day 1 / Day 2 的茶与坐姿：只检查**：Day 1 喝茶是**坐着**（`pose sit at=dining_table` + `receive tea_cup` + "喝茶动作待补充" 的 `wait 1.5`）；Day 2 午饭是坐着 `act eat 6`（`eat` 没有对应动画状态，现在什么都不播）。Base Layer 里坐（Sit）和喝（Drinking）是同一层的两个全身状态，在坐着时 `anim drink` 会把她从 Sit 拉成站姿喝水，**不能直接替换**；"sit idle + 左手 drinking" 需要新建一个上半身 Animator 层 + 左臂 Avatar Mask，**按要求没做**。站着喝茶 `anim drink` 跑完菜单后可直接用，但现有脚本里没有站着喝的地方，所以没替换任何 `anim`。

**B05 Chase1 重试卡厨房（根因未确认）**
　· 我把整条链逐段读了一遍：`TickCaught → Die → OnDied（传送玩家、WarpToPoint(kitchen_stove)、chase1:reset）→ Finish（chase:end）→ 同帧协调器 Update(110) → TickRestart → StartTaskById(d3_chase1_go)`。**纯逻辑上这条链是通的**（`StartTaskById` 对正在运行的同层任务是先 Abort 再起新的，chase:end 只是排队，不会吃掉新任务第一步；层切换的 `ResetBody` 不释放手里的东西；`ChaseTask.Start` 的 `InterruptRoutine` 只在 Routine 层拥有身体时才清手，追逐重启时不会；死亡保护 / `OnIdentityChanged` 不占 Story 层；SocialCoordinator 在 Chase1 循环里因 SleepBlocked 一直是 busy，不会抢 Story 层）。所以**离线找不到确定根因**。可疑点：①`ConfirmRestart` 先清 pending、再启动，启动失败或启动后被别的东西中止就**没有任何补救**；②`d3.knife` 是缓存标志且 `KnifeInHand` 只看右手——黑板说有刀而手里没有时，脚本会跳过拿刀；③`DeathCoordinator.Died` 的某个监听抛异常时 `Finish()` 不执行，追逐会卡在 Caught。
　· **面板里的 `low poly`**：F1 叠层的 "holding:" 显示的是**玩家**手里拿着的物品（ItemCatalog id），不是她的刀；刀 prefab `D3_Knife` 是内置 Cube，名字里没有 low poly；整个 Assets 的场景 / prefab 里也搜不到叫 low poly 的对象（FBX 内部网格名搜不到）。**未确认是哪个字段**——请截图告诉我是哪一行。
　· **修复**：`StartChase1Task` 返回 bool，检查 `StartTaskById` 的返回值 + 任务确实在 Story 层运行；`TickRestart` 只有真正启动后才消费 pending，失败下一帧重试（10 次后交给看门狗）；`TickCaught` 只 Die 一次，并用 try/finally 保证 `Finish()`。**看门狗**（`MainLineCoordinator.WatchChase1`）：Formal + `Chase1Loop` + 没追逐 + 没 pending + `d3_chase1_go` / `d3_tea_run` / `d3_basement` 都不在跑 + 不在喝茶协程 + 调试 Follow 没开，持续 ≥ 2 s → `Logic.OnChase1Reset()` 再走一次重启（Warning 日志带层 / 任务 / 追逐状态 / 两只手的东西），最多 3 次；只要有一次 Chase1 真的 `chase:start` 就清零。诊断日志前缀 `[D3·B05]`（StoryLog，每次启动 / 拒收各一行）。
　· **刀**：`d3.knife` 不再是事实来源——协调器每帧把它写成 `Actor.HeldIn(左手) == "knife"` 的镜像（脚本里的 `set d3.knife` 已删）。`d3_chase1_go`：重试分支 `wait 1.8` 后，左手没刀就**直接 `hold knife`（瞬间生成，不走 knife_rack）**；首次警报分支保留 `goto knife_rack + hold knife`。临时测试（跑完已删）确认：重试无刀 = 只有 `hold knife left`；重试有刀 = 不拿；首次无刀 = `goto knife_rack | hold knife left`。
　· **距离**：点位在 `Shicheng_NPC.unity`（Main 加载的 NPC 场景）：`kitchen_stove` (3.57, 0, −1.30)，`Chase1_Checkpoint` (0, 0, −30)，直线约 **28.9 m**（路径只会更长）。重试时间线：1.8 s 等待 + 0.5 s Prepare，之后以 2.1–2.75 m/s 跑，**玩家复活后至少约 12–16 s 才会被追上**（站着不动的情况；未实测）。注意 Yunfan 的 `House.prefab` 里还有一个 `NPCPoint_kitchen_stove`（同 id），哪个生效取决于加载顺序，**未确认**。
　· **不会出现的状态（读码 + 设计保证，未实机）**：回 Routine（Chase1 循环里 SleepBlocked、Story 层一直有 d3_chase1_go 或追逐；漏了就看门狗）；卡厨房（看门狗）；重复启动两次追逐（`ChaseTask.Start` 已在跑时拒绝；pending 只消费一次）；`chase:end` 后 `d3.active` 被误关（`d3.active` 只由 Formal && !Blocked 决定，与追逐无关）。
　· 文件：`MainLine.cs`（`RestartAllowed`）、`MainLineCoordinator.cs`、`ChaseTask.cs`、`d3_main.story`。

**B06 近身捕获不播 Walk Stop**（做法已确认；动画衔接未实机验证）
　· 根因（已确认，读码）：追逐目标的 `GoalSpeed` 在玩家慢 / 停时 < 0.3 → 被当"固定目标"按 `brakeDistance` 提前刹车（Walk Stop）；`chaseFastToWalkDistance 0.6` 还会让她在最后一段先跑转走；进 Caught 时 `StopMoving` + Any State 触发器，IsMoving 与 Stab 同帧竞争。
　· 改法：`NPCMotor.GoToMoving()`（`NpcActor` 的追逐腿走它）+ `ChaseMovingGoal`（仅 `NPCDoorSensor.ChaseMode` 开启时生效）：追逐目标**永远按移动目标**，不刹车、Run/Jog 保持到底；进入 overrun / 被玩家挡住的区域后再跑 `chaseOverrunGrace 0.35 s`（个人空间照样不让她穿过玩家），正常捕获 0.15 s 先到；真的停下时用 hardStop（不滑）。走到行为点的普通导航不变。`NPCMotor.HardStop()` 新增；`ChaseWorld.Strike()`：`StopMoving` + `HardStop` + 直接 `CrossFadeInFixedTime("Stab", 0.08 s)`（不经 Any State / Idle，同时清掉 Stab 触发器）。
　· 捕获判定：水平 ≤ `catchDistance` + 视线 + **`|Δy| ≤ catchMaxHeight`（新，1.2 m）** + **NavMesh 路径 ≤ `catchDistance × catchPathFactor`（新，1.6）**，算不出路径 = 不可达。`catchHoldSeconds` 默认 0.4 → **0.15**；`caughtDelay` 默认 1.2 → **0.6**（Stabbing 共 80 帧 ≈ 2.67 s @30fps，**刀刺中的确切帧没量过**，0.6 是估计，可调）。Caught 只进一次、只 Die 一次，不依赖 DeathGate。
　· **Apply Chase Tuning Defaults** 追加 3 项（会话 1 的两项不动）：`catchHoldSeconds` 资产旧值 **0.4** → 0.15；`caughtDelay` 资产旧值 **1.2** → 0.6；`catchMaxHeight` 资产里**原本没有**（新字段，加载即 1.2），菜单写 1.2 只是为了显式。`catchPathFactor` 新字段不进菜单（加载即 1.6）。
　· 文件：`NPCMotor.cs`、`NpcActor.cs`、`ChaseWorld.cs`、`ChaseTask.cs`、`ChaseLogic.cs`、`NpcTuningMenus.cs`。

**B07 茶的等待与超时**（做法已确认；未实机）
　· `TeaFlow.DefaultOfferSeconds` 30 → **10**；协调器头注释、`d3_tea.story` 头注释、F1 叠层注释、`SignalCatalog` 描述里的 30 s 都改了，`Docs/SignalCatalog.md` 已离线重导。NpcStatsConfig 里没有这项（不需要菜单）。
　· 超时流程：`face/look → say L_d3_tea_sugar → release`（**杯子放在她站的位置**：从手的位置向下射线到地面 / 桌面，直立，恢复碰撞 / 交互 / Rigidbody 原状态，`Arm(false)`，`SetCupFull(false)` 沿用）→ `goto knife_rack → hold knife（左）→ emit d3:face_angry → chase start cause=Tea from=marked → wait_signal chase:end`；原来的 `goto kitchen_stove + release` 已删。放下后是普通茶杯（`Armed` 假，点它 / 抓它都不接茶）。超时那一刻协调器把手臂放回 Idle（说加糖台词时不再伸手）。
　· 放置工具：`NpcActor.PlaceHeldProp(hand)`（= `Release`，并在 Release 里对 `DangerousTeaCup` 先 `Arm(false)`）；接茶 / 死亡 / 警报 / 旧门的 `CleanupCup` 都走它，不会悬空。
　· **面板 Tea Expire 等价**：根因已确认——面板直接发 `tea:expired`，协调器以前不处理它，`d3.tea_expired` 仍是 false，脚本跳过整个追逐分支。现在 `OnSignal(tea:expired)` → `TeaFlow.ForceExpire()`（只在 Offering 时结算一次）→ 与自动超时同一个 `OnExpired`（先写黑板再让脚本继续）；我们自己发出的 tea:expired（阶段已是 Hunting）被忽略；接茶后再发也不结算。面板的 `tea:accepted` 本来就走完整路径（`OnAccepted`），核实无误。接茶后 `Stage = Accepted`，`Poll` 不再触发（测试覆盖）。
　· 设计决定已写进 `DangerousTeaCup.cs` 头注释：**点击 = 喝下**，不区分拿起 / 喝下。
　· 文件：`MainLine.cs`、`MainLineCoordinator.cs`、`d3_tea.story`、`NpcActor.Body.cs`、`DangerousTeaCup.cs`、`D3CMainLineTests.cs`。

**★我必须手动做的清单**
1. 打开 Unity，等它导入 `Animations/X Bot@Reaching Out.fbx` 和 `X Bot@Drinking.fbx`（第一次生成 .meta）。
2. 菜单 **`FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator`**（会把两个 FBX 设成 Humanoid、非循环，加 ReachOut / Drinking 状态与触发器；对话框里应出现 "ReachOut = X Bot@Reaching Out.fbx; Drinking = …"）。
3. 菜单 **`FarmSide/Tools/Build/NPC/Apply Chase Tuning Defaults`**（写入 catchHoldSeconds 0.15、caughtDelay 0.6、catchMaxHeight 1.2；会话 1 没点过的话 B09 两项也会一起写）。
4. 菜单 **`FarmSide/Tools/Build/Story/Fill Left Hand Hold Offsets`**，然后在 `Story/Resources/FarmSideItemCatalog` 的 `tea_cup`、`knife` 条目里调 `holdPositionLeft` / `holdEulerLeft`（Play 时看她左手里的杯子 / 刀）。
5. Inspector 可选：`NpcStatsConfig > settings > chase > caughtDelay`（按 Stabbing 刺中帧调）；NPC 的 `NPCMotor > chaseOverrunGrace`（0.35）。
6. 验证点击交互层：Play 后 Console 有 `[Click] … clickable`，用手柄射线 / 手点她，Console 应出 `npc:click`（递茶时是 `tea:accepted`）。
7. 新脚本 `KuriClickTarget.cs` 首次打开 Unity 会生成 .meta。没有要放的新点位。

**新增台词**：无（`react_click` 不说话），不需要重新导出 TTS。

**需要队友配合（请转发，我没改）**：如果点不到栗子，需要确认 XR Origin 手上 Interactor 的 Interaction Layer Mask 包含 Default（共享 rig / Main 归谁管谁改）。

**没有验证的**：①两个新 FBX 导入后是否真是左手版本、ReachOut 末帧是否自然、`IsMoving → Idle` 放手臂的 0.2 s 过渡；②左手偏移镜像兜底（现在全是 0）是否穿模；③`XRSimpleInteractable` 能否被 Starter Rig 的手部 Interactor 选中（交互层、射线是否打到她的胶囊）、选中后下一帧强制松开在 XRI 3.5.1 里是否有警告；④杯子被玩家真的抓走时的强制松手与 0.8 s 缩小；⑤B05 的真实根因（只有防护 + 日志 + 看门狗；请复现一次后把 Console 里 `[D3·B05]` 和 `[Chase]` 的行发我）和面板 `low poly` 是哪一行；⑥B06 在 VR 里是否真的从 Run/Jog 直接切到 Stabbing、0.35 s 宽限是否会让她贴着玩家原地跑、`caughtDelay 0.6` 是否对上刀刺中；⑦Chase1 重试后她到玩家的距离 / 时间只按点位坐标估算；⑧`react_click` 在 Day 1/2 普通时段是否打扰其他反应；⑨Day 3 外的 `receive tea_cup`（Day 1）改左手后的手感。

**离线结果**：`cc.py all`：Core / KuriSubtitle / Assembly-CSharp / Story.Tests / 两个 Editor 程序集全部 0 错误；EditMode：600 PASS / 8 FAIL（SaveTests ×6、VoiceTests.ManifestJsonRoundTrip、ParserTests.FixtureTestScript…，与基线相同）。`Docs/SignalCatalog.md` 已用离线导出器重导。另：工作区里有个**不是我写的**未跟踪文件 `Docs/FinalProjectScoringAudit.md`（本会话期间 21:34 出现），我没碰。

---

## 会话 M · Menu 视觉（Fresh today 标签 / FarmSide 标题换糖果风）

**M-0 追逐速度表对齐旧值**
　· `ChaseSettings.tierSpeedRatio` / `ChaseGaitTable.DefaultRatio` 改回 `{0.75, 0.85, 0.95, 1.10}`，`playerRefSpeed` 改回 `2`；`NpcTuningMenus.ChaseTuning` 这两项同步；`D3BChaseTests.TierSpeedsAreShareOfThePlayersSpeed` 期望值改成 `{1.5, 1.7, 1.9, 2.2}`（ref 2）。巡逻 Jogging（B09 第 1 点）没动；`catchHoldSeconds / caughtDelay / catchMaxHeight` 三项没动；没有脚本碰 `.asset`。
　· 菜单 **Apply Chase Tuning Defaults** 现在再点应该是 **0 项改动**——前提是你的 `NpcStatsConfig` 里那三项已经是 0.15 / 0.6 / 1.2（之前点过菜单）。这三项的当前资产值**未确认**；如果不是，会写入它们，属预期。

**M-1 番茄上 "Fresh today" 只有字没有牌**
　· 根因（**已确认**，读场景文件）：`Shicheng_Menu.unity` 里有 `Fresh Tag Text`（id `counter.tag.text`），但**没有** `counter.tag`（牌的网格物体）——场景保存于 03:57，`M7_FreshTag.asset` 是 04:13 才生成的，也就是 Builder 加上牌之后场景没有重新保存。不是材质 / 激活 / 被遮挡的问题。顺带：旧牌是浮在番茄上方 0.15 m 的一块平纸 + 一根竖线，不像吊牌。
　· 改动（`MenuSceneBuilder.M7.cs` `BuildCounterTop`）：牛皮纸（Burlap 色）吊牌，上缘略窄（切角），朝玩家一侧挂在篮子前沿，下端略外摆 8°；一根细绳呈 V 形系到最前面那颗番茄的茎上，带一个小绳结；字挂在牌子的子物体上（牌前 2 mm，字在牌前面）。**不加动画**。Farm Life 木牌出现时随 `freshTag` 列表一起隐藏（原逻辑不变）。
　· 幂等 / 只填空：`MeshPart` 新增 `keepPlacement`——牌只在**首次创建**时写位置；重建不覆盖你手调的摆放。字：旧场景里字是 counter 的直接子物体，首次重建会**一次性**挪到牌上并重设样式，之后不再动。网格资产 `M7_FreshTag` 每次重建会刷新（形状改了会跟着变）。
　· **你要点**：菜单 `FarmSide/Tools/Build/Menu Scene (M7 Revamp)` → **保存 `Shicheng_Menu` 场景**（别忘了保存，上次就是漏了这一步）。

**M-2 Revealed 标题：糖果风 FarmSide + 被划掉的 Sunshine Farm**
　· **菜单顺序**（Fonts 目录里的 ttf 目前**还没有 .meta**，要先让 Unity 导入）：①切回 Unity 等字体导入；②`FarmSide/Tools/Build/Menu/Build Fredoka Title Font`；③`FarmSide/Tools/Build/Menu Scene (M7 Revamp)`；④保存 `Shicheng_Menu`。（没跑②就跑③：Revealed 保持旧的黄色粉笔标题，Console 有警告，不会报错。）
　· ②做了什么：`Assets/Shicheng/Fonts/Generated/` 下 `Fredoka_Expanded-Bold SDF.asset`（2048×1024，ASCII 32–126，采样 72 / 边距 12）、`Fredoka-SemiBold SDF.asset`（1024²，副标题）、材质 `FarmSide_Title.mat`、`FarmSide_Subtitle.mat`。都是**已存在就复用、不覆盖**。同一个菜单顺手在 `CreditsConfig` 加了 `Fonts` section → `Fredoka — SIL Open Font License`（已有含 "Fredoka" 的条目就不重复；优先用 `MenuConfig.credits` 引用的那份，否则 `Menu/CreditsConfig.asset`）。
　· 标题材质用的 TMP 属性（没写 shader）：**colorGradient**（`MenuRevealedProps` 在 Revealed 时开启，顶 `#FF9AD0` → 底 `#FF3D8F`，存在 `MenuConfig.revealedGradientTop/Bottom`）+ **Outline**（白，`_OutlineWidth 0.32`）+ **Underlay**（`#B0125E`，`OffsetY -0.55`，`Dilate 0.45`，`Softness 0.12`）+ **Bevel**（`_Bevel 0.30`，作"一点高光"）。副标题：白字 + `#FF3D8F` 细描边（0.16）。
　· 逐字错落：`MenuTitleStyle.Candy` 把 "FarmSide" 的每个字母包成 `<rotate=±1.5–3°><voffset=±0.02–0.03em>`；只在 Revealed 且 layout 的 `candy` 为真时写进 `title.text`，回 Initial 会还原成纯文本，`config.revealedTitle` 本身不变（Credits 用的还是纯文本）。
　· 星光：3 颗四角小星（`MenuTitleSparkle`），缩放 0.45↔1 慢速呼吸 + 摆 ±4°，周期 2.4 / 2.8 / 3.3 s、相位错开；是 `revealedOnly` 成员，Initial 下不激活。贴图 `M7_TitleStar` 由 Builder 生成。
　· **行距核对**：旧值是固定下移 0.125 m。现在改成按字体行高算：`下移 = (上一行行高 + 本行行高)/2 + 0.008`，数值会在跑 ③ 时打印到 Console（`[Menu M7] Revealed rows: FarmSide … m below the crossed-out title (the old fixed drop was 0.125)…`）。我**没有**在 Unity 里量过旧布局，所以"旧的是不是真的不在下一行"我不能确认——新值是按字体度量算的，请你看一眼实际位置。
　· **划线**：旧场景只有一团橡皮擦式的 Smudge（淡色横抹），没有明显划线。新增 `Erased Title Slash`：一道略斜的粉笔斜线（外加一道短的第二笔），贴图 `M7_ChalkStrike` 由 Builder 生成，宽度按 "Sunshine Farm" 字宽 ×1.14 取，保持粉笔质感；是 `revealedOnly`，只在 Revealed 显示。已有的粉笔 ghost / smudge 没动。
　· Initial 完全不变（`initialTitle/Subtitle` 仍是 chalk 字体 + 原材质；layout 里额外记了 font/material，只是为了从 Revealed 切回时能还原）。`MenuMoveBounds` / 页面状态 / 按钮逻辑没碰。
　· 只填空：Revealed 行布局**一旦由本 Builder 写过**（`revealedTitle.font` 非空）就保留，重建不会覆盖你在 `MenuRevealedProps` Inspector 里改的位置 / 字号；星光与划线的 Transform 同样首次创建后保留。想重新计算：把 Inspector 里 `Revealed Title > Font` 清空再重建。
　· **可在 Inspector 里微调**：`MenuRevealedProps` 的 Revealed Title / Subtitle（position、size、box）；`MenuConfig` 的 `revealedTitleScale`（1.32）、`revealedSubtitleSize`（0.36）、`revealedGradientTop/Bottom`；`FarmSide_Title.mat` 的 Outline Thickness / Underlay Offset Y / Dilate / Bevel（想去掉高光把 Bevel 设 0）；星光的 `MenuTitleSparkle`（period / minScale / swing）。
　· 字体署名：`CreditsConfig` 的 `Fonts` section，条目 `Fredoka — SIL Open Font License`（由菜单②写入）。许可文件 `OFL.txt` 在 `Assets/Shicheng/Fonts/Fredoka/OFL.txt`（项目里没有现成的第三方许可目录，我没移动你的字体目录）。

**新增台词**：无（Menu 只用了 "Fresh today" / "A Tribute to MiSide" 等已有文字；`Fredoka — SIL Open Font License` 是致谢文字，不是语音），不需要重新导出 TTS。

**没有验证的**：①所有视觉都没在 Unity 里看过（牌的位置 / 朝向 / 绳子是否穿番茄、字是否压在牌上、字号是否可读）；②Fredoka 图集 2048×1024 是否放得下 95 个字符（放不下 Console 会列出 missing）、采样 72 / 边距 12 是否够粗描边——描边 / 阴影 / 斜面的数值只是估计，渲染效果（尤其 Bevel 与渐变叠加）未知；③`<rotate>` / `<voffset>` 在这版 TMP 里逐字生效且不撑坏自动缩放；④Revealed 行距的新数值与 Report 的"行重叠 / 被柜台挡住"检查结果（跑 ③ 后看 Console / 报告）；⑤划线宽度与走向是否落在 "Sunshine Farm" 字上；⑥Quest 上 TMP Distance Field + Underlay + Bevel 的性能（只有三行字，预计可忽略）；⑦`Apply Chase Tuning Defaults` 的 "0 项" 取决于另外三项资产值；⑧没有改 `MenuM7Tests` / `MenuM7RevealedTests`，它们是 Unity EditMode 测试，离线只做了编译，没有运行。

**离线结果**：`cc.py all`：Core / KuriSubtitle / Assembly-CSharp / Story.Tests / 两个 Editor 程序集全部 0 错误；EditMode：600 PASS / 8 FAIL（同基线，8 个 JsonUtility / Application 离线失败）。`D3BChaseTests.TierSpeedsAreShareOfThePlayersSpeed` 单独跑 PASS。没有新增测试文件。

---

## 会话 E · Ending B（全屏 Credits → 地窖一幕 → 回家早餐 → 囚禁版 Farm Life）——未开 Unity；离线 Roslyn 编译 0 错误（6 个程序集）；EditMode 600 过 / 8 败 = 基线（同一批 JsonUtility / Application 离线失败），FlowLint 6/6；没新增测试文件（临时行为测试跑完已删）

**新流程**（`MenuSceneFlow.Endings.cs`）：封门（原样）→ `endingBSealHold`（1 s）→ 0.25 s 切黑 → **CreditsB**（全屏装置）→ **CellarB**（地窖一幕）→ 黑场里 **PostCreditsHandoff**（回家交接）→ **EpilogueB**（早餐任务）→ **FreeRoam**。`EndingStage` 新增 `CellarB`、`EpilogueB`。Ending A 分支、黑板 Credits、`HideEndingPages` 相关代码都没碰。

**E-1 全屏 Credits**（做法已确认；画面 / 帧率 / 听感未验证）
　· 新运行时：`Finale/Runtime/EndingBCreditsRig.cs`（四个阶段 + 跳过）、`CurvedCreditsText.cs`（把 TMP 3D 文字弯到半径 R 的圆柱上 + 顶点透明度渐隐），新 shader `Finale/Shaders/FinaleOverlayDust.shader`（花瓣 / 光尘，程序化软圆，Unlit，ZTest Always，支持 Quest 单通道立体）。
　· 阶段：Phase 0 黑场 `endingBBlackSeconds` 4 s，心跳 60 bpm × `endingBHeartbeats`（4，剪辑为空就静音）→ Phase 1 糖果 `FarmSide`（Fredoka Expanded Bold，em 1.0 m @2.4 m）+ 下方带删除线的粉笔 `Sunshine Farm`（TMP `<s>`），共 6 s（淡入 1.5 / 停 / 淡出 1.5）→ Phase 2 圆柱滚动（半径 `endingBRadius` 2.4，弧 `endingBArcDegrees` 150°，**放好后固定在世界里，不跟头**），上下 0.38 m 软渐隐；花瓣 2.5 s 淡入 → Phase 3 终卡 `endingBClosing`，停 `endingBClosingHold` 4 s，再 2 s 淡入黑。
　· 内容：`CreditsPlayer.BuildText` 改成静态 `BuildText(config, revealed, style)`，黑板仍用原来的包装（输出逐字不变）；Ending B 只换包装：段落标题粉色 `#FF7DB8` 加粗、名字白色加粗。**段落标题是 Fredoka SemiBold 的 `<b>`（假粗体），不是 Expanded Bold**：TMP 同一段文字混用字体需要把字体放进 Resources，按要求没做。
　· 速度：`scrollSpeed` 的单位是黑板 UI 单位。换算成"每秒几行"不变：世界速度 = scrollSpeed / 黑板字号(33) × 正文 em(0.14 m) × `endingBScrollScale`(0.85) ≈ 0.12 m/s。现有名单约 30–40 s 滚完。
　· **渲染顺序（已查清）**：遮罩是 `ScreenFader` 挂在相机前 0.1 m 的四边形，queue 5000（Unity 上限）且 ZTest Always。5000 之上没有空间，所以 **Credits 期间把遮罩临时降到 4990**（新 API `ScreenFader.SetCoverQueue / RestoreCoverQueue`；alpha 全程 1，看不到地窖）。装置的材质都是 ZTest Always：花瓣 4994、名单 4996、标题 / 终卡 4998，渲染器 sortingOrder 100。备用字体的子网格会被自动换成 Overlay 材质。Credits 结束立刻恢复 5000。**Game 视图里是否真看得见：未验证。**
　· 舒适度：不移动、不旋转视角；所有亮度变化都是 ≥1.2 s 的渐变（远低于 3 Hz），粒子只有缓慢的寿命淡入淡出，不闪烁；正文 em 0.14 m（大写约 9.8 cm @2.4 m）；**没有用 Canvas**（0 个 ≤ 1 个），粒子系统 1 个，材质全 Unlit。72 fps **未实测**。Credits 期间锁玩家移动 / 转向（以前不锁）：装置固定在世界里，防止走进去；头仍可自由转。
　· 跳过：`ISkippableCredits` 接口，`FinaleController` 的菜单键对黑板和新装置都生效；`allowEndingBSkip` 沿用；跳过和自然播完走同一个 `Finish` → 同一个回调。
　· 新字段（`CreditsConfig`，标题 "Ending B · full-screen credits"；新字段读 C# 默认值，不需要菜单）：`endingBClosing`、`endingBScrollScale`、`endingBHeartbeat`、`endingBHeartbeats`、`endingBAmbience`、`endingBAmbienceVolume`、`endingBParticles`(40)、`endingBArcDegrees`、`endingBRadius`、`endingBBlackSeconds`、`endingBTitleSeconds`、`endingBClosingHold`。`FinaleConfig` 新增 `endingBCreditsRig`、`endingBSealHold`（1 s）。
　· **行为变更**：封门后到名单之间原来有 6 s 停顿（看着封死的门），现在是 `endingBSealHold` 1 s 后切黑（按"最后一击之后画面全黑"）。嫌短就在 FinaleConfig 里调。
　· 菜单 **`FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig`**（`Finale/Editor/EndingBCreditsRigBuilder.cs`，幂等 / Undo / 只填空）：在 `Finale/Materials/` 建 `EndingB_Title / _Erased / _Body / _Closing / _Dust.mat`（已存在就跳过）；建 `Finale/Prefabs/EndingB_CreditsRig.prefab`（已存在就保留；想重建先删掉）；`FinaleConfig.endingBCreditsRig` 为空才赋值。前提是已跑过会话 M 的 `Build Fredoka Title Font`，没跑会弹窗提示并退出。`StartEnding` 的检查：原来的 "Setup Ending B Presentation" 仍有效，另外加了 Credits Rig、`ending_b.story` 注册、`bed_side`、`WakeSpawn` 四项。
　· 文件：`CreditsConfig.cs`、`CreditsPlayer.cs`、`ScreenFader.cs`、`FinaleController.cs`、`FinaleConfig.cs`、`EndingBCreditsRig.cs`（新）、`CurvedCreditsText.cs`（新）、`FinaleOverlayDust.shader`（新）、`EndingBCreditsRigBuilder.cs`（新）。

**E-2 地窖一幕**（做法已确认；动画与时序未实机）
　· `RunCellarB` 协程，不走 `ResumeAfterEnding`，她全程不动 NavMesh、不走路。黑场中依次：`StopSpeaking`、`ResetBody`、新 `NpcActor.ReturnToIdle`（清掉所有 Animator 触发器后 CrossFade 到 Idle，Cry 就没了）、表情 `joy 0.3`；在她面前 0.9 m 地面放一个临时注视点（新 `NpcActor.LookAt(Transform)`），让她低头看地。**只恢复玩家移动和转向**（`SetPlayerLocomotion(true)`；时钟 / 天空 / TimeRules 等回家再开）→ 淡入。
　· 10 s 完全静默（没有字幕或台词）→ 抬头看玩家 → 0.8 s → `L_endb_cellar_1` → 1.2 s → `L_endb_cellar_2` → `ReachOut`（左手，停在末帧；没有这个状态只警告一次，照常继续）。
　· 接受：点击她（新的 `KuriClickTarget.Interceptor`，独占这次点击，优先于接茶和 npc:click），或走到 1.3 m 以内。**距离要在伸手 1.5 s 之后才算**，因为回归点可能本来就离她不到 1.3 m，否则会立刻判定接受。20 s 没反应 → `L_endb_cellar_3` → 再等 20 s → 自动继续。之后 `L_endb_cellar_4` → 锁移动 → 1.5 s 淡出到黑。每句台词有 20 s 超时保护；台词 ID 缺失只停 1.5 s 并记日志，不会卡死。
　· 三句欢迎台词（"You came back." 等）已改为 `ending_b.story` 里的声明行 `L_endb_welcome_1..3`，文字不变；现在会尝试播放 TTS（以前一直没有语音）。

**E-3 回家 + 早餐**（做法已确认；未实机）
　· `RunHomeB`（全程黑场；这是 Ending B 唯一的一次传送）：`SetFarmSystems(true, 不能移动, 不开 TimeRules)` → `clock.JumpTo(08:30, 0)` → 玩家 `TeleportPlayer(WakeSpawn)`（和睡醒用同一个 `MenuFarmSpawn.FindDay1Marker`）→ 栗子：停说话、`ReturnToIdle`、两只手都 `Release`、表情 neutral、`WarpToPoint(bed_side, 面向玩家)`、`motor.ResumeAtCurrentPose()`（Agent 开、motor 开；失败就 `motor.enabled = true`，让它自己找 NavMesh）→ **`CompleteEnding(true)` 在这里才执行**：`ResumeAfterEnding`，进度只记一次，`story:ending_b_complete` 现在在这一刻发出（全仓库没有订阅者），`Mode = EndingBFreeRoam`，`Ending = EpilogueB` → 新的 `NpcDirector.BeginEndingBMorning()`：day + 1，并发一次 `day_tick:<n>`（导演退役期间 DayService 丢失了时间点，所以显式设置）→ 开放移动 → 用同一个遮罩 1.6 s 淡入（和 SleepController 的 openSeconds 一样）。
　· **VrEyeTransition 没有直接调用**：它的 `TryPlay` 在任何 ScreenFader alpha > 0 时会拒绝，而这时 Finale 遮罩已经是全黑。它本身也只是同一个 ScreenFader 的淡出淡入，所以视觉效果相同。
　· `SleepBlocked` 在 `ResumeAfterEnding` 里显式设为 false。主线封锁：Tea / Chase1 / 警报都已被 `MainLineLogic.Blocked` 挡住（`story:finale_enter` 置 `Released`，交接后导演阶段为 `EndingB` → `EndingBDone`）。代码里**没有 `did.ending_b` 这个键**，真正的开关就是上面这两项，核对无误，没有新加键。`ObserveDay` 在 EndingB 阶段也计数了，以前 Ending B 之后日子永远不会前进。
　· 光线：没改场景灯，只靠 08:30 的时钟（SkyController 由 `SetFarmSystems` 打开）。
　· 早餐：新文件 `Story/Data/Scripts/ending_b.story`，任务 `ending_b_house`（`priority=story`，`when endb.manual`，按 ID 启动）：面向 / 看玩家 → `think L_endb_wake_think` → `L_endb_house_1` → `_2` → `lead dining_table timeout=90 else=L_d1_lead_wait catchup=L_d1_lead_back`（复用 Day 1 的 lead 台词；跟随距离用全局默认）→ `hold tea_cup`（左手，普通杯子，不 Arm，不发 tea:*）→ `anim drink` → 等 2.5 s → `L_endb_house_3` → `think L_endb_house_think2` → `release`（杯子放到她手下方的桌面 / 地面）→ `emit story:farm_life_begin`（**新信号**，之前没有现成的；已登记到 SignalCatalog，没有订阅者）→ `set endb.done true`。**她站着喝**：B04 的结论是坐着 + 左手喝需要上半身 Animator 层，那层没有建。
　· 不卡死：临时测试确认任务能跑到底；玩家一直不跟时 lead 在 90 s 放弃，约 102 s 结束。协程另有 300 s 保底，超时就 Abort 任务并强制 `endb.done`。之后 `Ending = FreeRoam`，Routine + Reaction 接管。

**E-4 囚禁版 Farm Life**（两条都做了）
　· `react_endb_gate`：`on=gate_open:front when endb.done cooldown=120`，`seek player timeout=20` → `L_endb_gate`。Ending B 之后开前门不再触发警报或追逐（Blocked）。
　· `react_endb_cellar_door`：`on=enter:basement when endb.done cooldown=120` → `L_endb_cellar_door`。**不需要队友加信号**：Shicheng_NPC 里已有 StoryZone `basement`，它自己会发 `enter:basement`。注意原有的 `react_forbidden`（basement 是禁区）也可能同时触发，没动它。

**E-5 收尾检查**（读码 + 离线测试；没有跑完整流程）
　· 顺序：封门 → 切黑 → 标题卡 → 名单 → 终卡 → 地窖（10 s 静默）→ 台词 → 接受 / 40 s 超时 → 黑场 → 卧室醒来 → 早餐 → Farm Life。每个等待都有超时：Credits 由装置计时，可跳过；地窖最多 40 s；台词各 20 s；lead 90 s；早餐保底 300 s。装置在 Play 失败或中途被卸载时，协程会直接进入地窖一幕。
　· `endingBCompleted`：`CompleteEnding` 由阶段（CellarB）把关，只进一次，记录一次。**Restart**：Ending B 之后游戏内没有回菜单的路（`ReturnToMenu` 没有调用者，这一点没改）；下一次从菜单 Restart 会重新加载农场场景（Director 唯一、时钟 `JumpTo(Day1)`、`endb.*` 回到 var 默认值；Ending B 之后 `autoSave = false`，不会存档）。装置在 Credits 结束时 Destroy，临时注视点在 finally 里 Destroy，`Interceptor` 在 finally 里清空，并在 SubsystemRegistration 时重置，遮罩 queue 已恢复。
　· Ending A：只有共用的 `BuildText` 被重构（输出不变）、`CompleteEnding` 加了 `returned` 判断；A 的阶段 / 回调 / Home 恢复都没变。
　· 栗子：地窖里的表情和姿态是上面设置的；回家后 neutral + Idle，早餐结束后交给 Routine + Reaction。没有任何对玩家的强制位移；唯一的传送在黑场里。

**新增台词（14 条；12 条要重新导出 TTS）**：`L_endb_welcome_1/2/3`（迁移，文字不变）、`L_endb_cellar_1/2/3/4`、`L_endb_house_1/2/3`、`L_endb_gate`、`L_endb_cellar_door`；不进 TTS 的心声：`L_endb_wake_think`、`L_endb_house_think2`（player_voice）。全部写在 `ending_b.story`，带 tone 和中文对照，并已同步进 `lines.csv`（CRLF，跳过已有 ID）。

**★我必须手动做的**
1. 打开 Unity，等它导入新文件（2 个 runtime、1 个 editor、1 个 shader、`ending_b.story`）。
2. 如果还没做：`FarmSide/Tools/Build/Menu/Build Fredoka Title Font`（会话 M）。
3. **`FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig`**。
4. **`FarmSide/Tools/Build/Story/Register Day 3 Scripts`**（现在也会注册 `ending_b.story`）→ 如果 Console 提示场景里的 NpcDirector 有改动，**保存 Shicheng_NPC**。
5. 如果 B04 还没做：`FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator`（需要 ReachOut / Drinking 状态）。
6. `FarmSide/Tools/Build/Story/Export TTS Script` → 重新生成上面 12 条语音。
7. 可选音频（`Menu/CreditsConfig.asset`，Ending B 组）：`endingBHeartbeat`（单下心跳）、`endingBAmbience`（循环氛围）。**温馨早晨 BGM 我没加字段**：没找到现成的"早晨音乐"接口。要的话可以订阅 `story:farm_life_begin`，或告诉我放在哪儿。
8. 没有缺失的点位：用到 `ending_return_spawn`、`ending_b_kuri_wait`、`WakeSpawn`、`bed_side`、`dining_table`，都已存在。不需要保存别的场景；菜单会自己保存 FinaleConfig。
9. 需要队友配合：**无**。

**没有验证的**：①遮罩降到 4990 之后 Credits 是否真的画在黑色之上（Game 视图 + 头显），以及 TMP Overlay shader 在 Quest 单通道下的表现；②圆柱弯曲后的观感、标题 em 1 m 是否超出 120° 被缩小、`<s>` 删除线在粉笔字体上是否出现（需要字体里有 `_` 字形）、渐隐带宽度、花瓣密度和亮度；③72 fps；④心跳 / 氛围的接入（字段为空时静音）；⑤ReturnToIdle 能否真的切断 Cry、地面注视点的低头幅度（受 NPCGaze 限制）、ReachOut 末帧；⑥XR 点击她时 Interceptor 是否生效（交互层的问题同 B04）；⑦`ResumeAtCurrentPose` 在 bed_side 的 1.5 cm 吸附是否成功（失败时会走"motor 自己找 NavMesh"的兜底）；⑧08:30 晨光的实际效果；⑨`day_tick` 有没有被队友的 FarmCare 收到；⑩站着喝 + 杯子放下的位置；⑪`seek player timeout=20` 在玩家已经出门时的表现。

**离线结果**：`cc.py all`：Core / KuriSubtitle / Assembly-CSharp / Story.Tests / 两个 Editor 程序集全部 0 错误；EditMode **600 PASS / 8 FAIL**（与基线相同）；FlowLint 6/6（`ending_b.story` 的解析、信号、点位、物品都通过）。临时行为测试（`ending_b_house` 跑完 + 门的反应只在 `endb.done` 之后出现 + 玩家不跟随时约 102 s 结束 + 7 条声明台词都能查到）跑过后已删除。`Docs/SignalCatalog.md` 已用离线导出器重新生成。另外：`FinaleController.cs` 第一次被我的脚本误转成 LF，已经改回原来的 CRLF。

---

## S0 · 文档先行（2026-11-25；只改 Docs，未动代码 / 场景 / git，未开 Unity）
**文档修正**：Design/{Day1,Day2,Day3_Design,FarmSideNarrative,KuriCharacterBible,KuriStateSystem,Pacing_Plan}、StoryMasterOutline、StoryPoints、Systems/{Menu,Finale,EndingProgress}，共 12 份，均为就地小改（共约 90 行）。完整变更表（34 行）与「需作者确认」清单见 `Docs/Design/Docs_Audit_2026-11-25.md`。
- 主要纠正：观星 / 自由时间统一 3 分钟/秒（观星 21:00→03:00 ≈120 s，上限 03:00，现稿约 23:15）；Day 2 时间表（11:00 / 11:30→12:00 / 12:00→18:00）；危险茶 10 s、点击栗子或杯、杯子就地放下→刀架取刀；`L_d1_graves_glad`、`L_d2_wake_pen`、`L_d2_cook_serve`、`L_d2_lunch_while` 不存在；StoryPoints 场景 33 点全 configured=1；Ending A 回 Home、Ending B 现状（Credits→地窖→早餐，EndingProgress 里 `ending_b_complete` 在黑场回家时发出）；KuriStateSystem 标注 D3-A 已迁移。
- 未实现项已标【计划 V0.2/V0.3】：sugar→honey（S3）、Ending B 晨起两句 / 《夢灯籠》（S2）、观星台词重写（S5）、VR 锚点 / 星星（S6）、BGM 曲目接线（S4）。
- **作者已确认（2026-11-25）**：危险茶超时定稿 30 s（代码仍 10 s，S3 改回）；honey 版定稿；Menu 栗子右手已写入 Menu.md；Outline 两句台词已砍；`until=3` 正确（本文 A 段的 23.99 已过期）；新点位 NavMesh 由作者 Validate。

## S1 Handoff R2 补充（2026-11-25）
- **文件**：Handoff_Yunfan.md 已把书房三册书全文写入（不再需要 StudyBooks_Text.md）；Handoff_Zijian.md §J 木头 / 石头细节内联。两份都不再引用 _Archive/Handoff_R1/（R1 文件不发给队友）。
- **Yunfan P0 新增**：地窖活板门 NPCDoorSensor（阻断项，必须挂）。hingeAxis 由他填水平合页轴；方向错时补丁草案在清单里，需 _Shared 负责人同意才改 NPCDoorSensor.cs（加 fixedOpenDirection）。我们没改 _Shared。
- **Zijian P0 新增**：羊圈 / 牛圈导航不通，列出四个推断原因与排查步骤；未在 Unity 中验证。
- **待确认**：挂钟语义；活板门补丁是否批准。

---

## S2 · Ending B《夢灯籠》+ 音乐核心 + 标题同步（2026-11-25；未开 Unity；离线编译 6 程序集 0 错误；EditMode 611 过 / 8 败＝原 600 + 新 11，8 败同基线；FlowLint 6/6）
**审计**：①BGM 只有一处：Main 场景 BGM_Player（AudioSource + `StoryBgmController`，a/b 双声道交叉淡入），Main 永不卸载；6 个 cue 的 clip 全空，所以现在全程都是默认曲「米塔の小曲」，**Menu 没有自己的曲子**。②会改 BGM 的只有：cue 的起止信号、`resetSignals`（空）、死亡、任何场景卸载；`bgm:*` **没有 cue 订阅**，日夜切换原本不存在，Credits 装置只管自己的心跳 / 氛围源。③原时序：封门 → 停 1 s → 0.25 s 切黑 → 黑 4 s → 标题共 6 s → 滚动 → 终卡 4 + 2 s → 地窖（静默 10 s，等 20 + 20 s）→ 回家早餐。
**文档修正**：StoryMasterOutline「BGM 切换」行（原写 `bgm:*` 由 BGM_Player 订阅）；Ending B 现状改为 S2：Day3_Design、FarmSideNarrative、KuriCharacterBible、StoryMasterOutline、Systems/{Finale,EndingProgress}；SignalCatalog.md 重新导出。
**A 音乐核心**：新 `Story/Core/MusicLogic.cs`（`MusicArbiter` 层级 / 锁，`ExclusivePlayback` 完成判定）；`StoryBgmController` 加 `PlayExclusiveOnce(clip, lockId, volume=0.5)`、`IsExclusive`、`ExclusiveTimeSamples`、cue 的 `layer`（默认 Story）、`nightClip` / 时段（空 = 全天默认曲）。锁住时 cue / 死亡 / 场景卸载 / 日夜只记录不切换；上锁时清掉旧 cue，播完按"当前"重新判断再淡入。「区域 / 模式」选曲还没有数据，留给 S4 扩 `Daily()`。
**B 标题**：`CreditsConfig` 新增 `endingBSong`、`firstVocalSample`、`titleFadeIn` 0.3、`endingBSongVolume` 0.5；歌在切黑第一帧启动；4 s 后花瓣缓慢淡入；标题在 timeSamples ≥ firstVocalSample 的第一帧淡入，停 `endingBTitleSeconds`（不含淡入淡出）。无歌 = 旧计时；有歌但未标记 = 旧计时 + 一条警告。有歌时不放 `endingBAmbience`。新窗口 `Finale/Editor/SongCueMarkerWindow.cs`。
**C 流程**：地窖 4 s 静默、两句、15 s 一轮；第二句说的同时伸手，说话期间点击也算接受。早餐与两条心声已删；保底 300 → 60 s，任务没跑成时由 MenuSceneFlow 补发 `story:farm_life_begin`。移动从睁眼起就没锁（规则 7），说完再保证放开一次。地下室第二次起 = 新任务 `react_endb_cellar_door_again`（无字台词 `L_endb_cellar_door_quiet` "[sad]…" + 停顿）。**无新信号**。
**旧配音**：`L_endb_cellar_2` / `house_2` / `gate` 的 mp3 念的是旧句，已移到 `Audio/_RetiredVoice/`（没删；lines.csv 的 audio 清空），S7 前这三句只有字幕。`cellar_1`、`house_1`、`cellar_door` 文字没变、tone 变了，旧音频照放，下次批量会被判为需重生成。`cellar_3` / `_4` / `house_3` 的 mp3 已无引用。
**需你审英文**：`L_endb_cellar_2`、`L_endb_house_2`、`L_endb_gate`。
**★手动**：1. 开 Unity 等导入（歌曲导入设置保持 Preserve Sample Rate，否则采样号会失效）。2. `Menu/CreditsConfig.asset` → `endingBSong` 拖入「夢灯籠-RADWIMPS」。3. `FarmSide/Tools/Debug/Song Cue Marker`：听出第一个唱出的音节 → Set as firstVocalSample。4. Credits Rig 预制体**不用重建**，`Register Day 3 Scripts` 不用重跑（已注册过的话）。5. 头显走一遍（`Debug/Finale/Preview Ending B`）：Credits → 地窖 → 醒来，听歌是否不断、播完是否淡回日常曲。6. 看 Console `title shown at … delta … ms`。
**未验证 / 缺口**：①全部未实机。②timeSamples 按 DSP 块前进（当前 1024 @48 kHz ≈ 21 ms，比 72 fps 的一帧 13.9 ms 长），所以日志 delta 最坏可能约 1 块；要稳进 1 帧需把 DSP Buffer 调成 Best latency（ProjectSettings，没动）。③音频设备切换会让 Unity 停掉所有声源：歌停 1.5 s 后释放锁并回日常曲，不补播。④前奏花瓣的亮度 / 节奏、0.5 音量要听 / 看后再调。⑤名单总长短于歌曲时，歌会延续进 Farm Life（按设计）。

---

## S5 · Day1 / Day2 剧本 P0（V0.2；2026-11-25；未开 Unity；离线编译 6 程序集 0 错误；EditMode 631 过 / 8 败，8 败同基线；FlowLint 过）
**审计**：`Docs/Design/V02_Diff.md`（119 行：97 句 / 68 项 → 稳定 ID，冲突 8 条，需你审英文清单在 §5）。
**文档修正**：Day1_BeatSheet、Day2_BeatSheet（另改两处旧错：`clock jump 15`→12、`from=15`→12，收获等待改为 30 s×2→圆场）、StoryMasterOutline、Pacing_Plan（D2-03 11:00、D2-04 11:30→12:00）、KuriCharacterBible（§5.2 首次称呼、§32.1 寓言主角不一致标注）。
**文件**：`day1/day2.story`、`reactions.story`（只改 `L_seek_call`）、`lines.csv`（只动自己的 ID：改 27、新 24、删 28）；新 `Story/Core/SongClock.cs`、`Story/Runtime/StargazeSongClock.cs`、`Tests/EditMode/S5StoryTests.cs`；小改 Steps / StoryParser（`wait_player … must`、`look obj:<物体名>`）、SignalMemory（只读键 `song.time`，不存档）、TalkEstimate、FreeTime（注释）、NpcActor（`look obj:`、`waveleft` 兜底）、NPCPoseSetup（WaveLeft）、两个旧测试的断言。
**新信号**：无。新只读键 `song.time` = 观星 cue 那首歌的播放秒数（只读 `StoryBgmController.cues`，没改它）；cue 没挂 clip 时按帧时间走，不会卡住。
**称呼**：墓地前 0 处 Sunshine（有测试）。ending_b.story 里有 4 处（`cellar_1`、`house_1`、`gate`、`cellar_door`），未改。`MenuConfig` 的 "Ready, Sunshine?" 早于墓地 → S6 必须换成 M04。
**观星**：S02 0:07 … S08 1:10（晚于 1:12.5 跳过），1:19–1:33 无台词，S09 1:33.3、S10 1:36.4、S11 1:41、S12 1:44，1:47 `stargaze:end`；约 02:24 结束，`until=3` 已是 clamp。玩家不在 2.5 m 内时不开音乐，一直安静等；S6 的躺姿锚点接在 .story 里标了 `S6:` 的位置。
**镜子**：新反应 `d1_mirror_thanks`（当天泡茶前，或 Day 2 早上到收获前）；更晚放 = 壁炉开头补一句。**上菜**：90 s 没端也继续，不再说她自己端。
**旧配音**：41 个 mp3（改写 27 句 + 删除 14 句）移到 `Audio/_RetiredVoice/`，没删；改写 / 新增句现在只有字幕，等 S7。
**需你审英文**：见 V02_Diff §5（我自己拟的只有 `L_seek_call`、`L_d2_cook_wash`）。
**★手动**：1. 开 Unity 等导入。2. `FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator`（补 WaveLeft；会把 `X Bot@Waving.fbx` 从 Generic 改成 Humanoid），确认是左手。3. Main 的 BGM_Player → cue「stargaze」→ clip 拖 `First Step-Hans Zimmer`，**取消勾选 Loop**（S4 也可做）。4. Zijian 场景里两只羊物体名是否为 `Sheep_Clover` / `Sheep_Mallow`。5. 头显走：Day1 醒来 → 镜子早放 / 晚放 → 墓地 → 观星整首 → Day2 挥手 → 午餐 → 壁炉。
**未做 / 缺口**：P1 见下方「S5-P1」。VR 锚点、午餐 / 墓地 BGM 归 S6 / S4。
**待你定**：童谣旋律 `L_d1_stars_hum` 已删，首次出现放哪（其余两项已定，见「S5-P1」）。
**未验证**：全部未实机（WaveLeft 手感、歌曲对点、午餐 45–65 s 时长、配音后 S08 是否仍在 1:19 前）。

---

## V03-R · 共用 Routine / 危险茶 / 旧门挽留 / 追逐喊话 / 脚本改名（2026-11-25；未开 Unity；离线 6 程序集 0 错误；EditMode 631 过 / 8 败＝同批离线基线；FlowLint 6/6）
**文档修正**：Day3_Design（茶 30 s→10 s、honey 已落地、旧门分级、Ending B 共用 Routine）、StoryMasterOutline（同上两处）、KuriStateSystem（阶段表）、KuriCharacterBible §18（挽留分级）、Guides 2 份（脚本改名）。S0 记的「定稿 30 s」按本批要求作废；Decisions.md 没动（仍写 30 s）。
**改了什么**：①`SocialCoordinator`：Ending B 在 `endb.done` 之后也跑社交（找人 / 闲聊 / 委托 / 任务板；不尾随；check 只剩一句私人边界或轻描淡写），此前 Blocked 把整套关掉了＝Ending B 里她只剩 Routine；闲聊池改成「现有 id 全部 + 情境句」、300 s 内不重复，删了雨天句 `L_d3_chat_f_2` 与空泛夸奖 `L_d3_chat_c_6`（mp3 已移到 `Audio/_RetiredVoice`）。②新社交句（候选、未批准）：`L_d3_chat_g_1`（找到你）、`_chat_sheep`（刚照看完羊才说，"Look at her" 改成 "She's such a sweetheart"）、`_chat_fire`（d2.fireside_done + 亲近）、`L_d3_done_houseplant_2`（具体感谢，一半几率）、`L_d3_boundary_1`（仅 Ending B）、`L_d3_busy_1`（`react_click_busy`：free 模式她在做日程时被点击，90 s 冷却，放在 react_click 之前）。③危险茶：`L_d3_tea_sugar`→honey（id 沿用，旧 mp3 已移走，lines.csv 音频列清空）；脚本改成「伸手 → 说完邀请句 → `tea:offer`」，计时仍 10 s、仍由 TeaFlow 持有。④旧门：核心句 `L_d3_base_core` 全员；`OldDoorPlea`（Core/MainLine.cs）+ `MainLineCoordinator.TickPlea`：停留 4 s 后按 Affection≥67 二选一，再停留 5 s 按 Anxiety≥50 收尾，走开 6 m 外即停（已在说的句子不打断）；数值 `NpcStatsConfig > settings > oldDoorPlea`（**旧资产没有该字段，读 C# 默认值**）。旧 `L_d3_base_0/1/2` 已删。收刀顺序：`emit face_sad → warp basement_entrance onlyUnseen=true → release → goto`（原来是 release→warp onlyUnseen=false：刀掉在眼前后她当面消失）。⑤追逐喊话：`ChaseShoutRules.Pick`——没看见玩家（非 Chase 状态或无视线）只用不含"别跑 / 你去哪"的句子（0_1 0_3 1_3 1_4 2_1 2_2），同一句 45 s 内不重复；去掉 1_3、2_1 的 "again"（mp3 已移走），新增 `L_d3_shout_1_4` "Sunshine?! Answer me!"。⑥`d3_social.story`→`kuri_social.story`（.meta 一起改，guid 不变；任务 id `d3_social_find/check/hold` 不变；改了 D3Setup / 3 个测试 / lines.csv 来源列）。
**新信号**：`d3:plea_start`（d3_basement 核心句后发，已登记 SignalCatalog，`Docs/SignalCatalog.md` 已重新导出）。**新测试**：`V03RoutineTests`（喊话选句 / 旧门 / 脚本顺序 / 台词池，共 13 条）；改了 FlowLint 与 D3C 两个测试的预期。
**★手动**：1. 开 Unity 等导入（`kuri_social.story` 改名）。2. `Register Day 3 Scripts`**可不跑**（列表按 guid 引用；跑一次也幂等，用来确认没有空槽）。3. `Export TTS Script` → 重新生成：`L_d3_tea_sugar`、`L_d3_shout_1_3`、`L_d3_shout_2_1`（文字变了）+ 12 条新句（先小批量试听：核心句 / aff_high / anx_high 三条最要紧）。4. 试玩点：Day 3 茶（邀请句说完才开始数 10 s、走动不重置、超时说 honey）；旧门（只听核心句就进门 / 停留 4 s 听第二句 / 再停 5 s 听第三句 / 中途走开）与收刀（玩家看着她时她是否等到看不见才闪现）；追逐 Lost/Search 阶段喊话内容；Ending B 晨起后等 90–240 s 看她来找人、领委托、点击她看 busy 句、闲逛进地下室。
**缺口**：①`stayDistance` 6 m 与 4 s / 5 s、Affection 67、Anxiety 50 都是占位；旧门的核心句不再按 Anxiety 分三档（表演只能靠 tone，一条音频）。②`react_click_busy` 的"忙"判定只是 `activity != ""`，她正在走向活动点时点击也会说 "almost done"。③"小羊"句只在她刚做完 feed / tend_sheep 后说，没有新信号（Clover 命名仍等 Zijian）。④Ending B 的 check 不分 Control / Suspicion 档（那里它们都是 0）。⑤Decisions.md D-11 仍写 30 s，需要作者改。⑥`Export` 目录（tts_export.csv / tts_manifest.json）没手改，等你重新导出。⑦全部未实机。

---

## S5-P1 · Day1 / Day2 剧本 P1 + 作者两项决定（2026-11-25；未开 Unity；离线编译 0 错误；EditMode 636 过 / 8 败，8 败同基线；FlowLint 过）
**作者决定**：①寓言以三册书为准（主角小鹿、#2 刺猬）；②`P_d1_plants_reply`、`P_d2_wake_morning` 已删。
**文档修正**：Bible §32.1–32.2、FarmSideNarrative §5、Finale M7.1、Menu（五只涂鸦）、Day1 / Day2_BeatSheet、StoryMasterOutline、V02_Diff（120 行）；SignalCatalog.md 已重新导出。
**台词**：B03、B08（心声，镜子感谢后、清扫未完且卡片未解）、B13（新 `L_d1_free_clover`）、B15、B16（看向两只羊）、B17（新 `L_d2_harvest_bag`）、B18、B20、B22、B23、B24、B26、B27。B28 与 B24 二选一，没用。lines.csv 改 10、新 5、删 3。
**敲门（B20–B23）**：16:00 前进书房 = 别打扰的心声；16:00 起心声改为可以敲门，`knock:study` = 找到她 → 她起身走出来说 B22；没人敲，18:00 她来找玩家说 B23；只会走一个出口。硬闯仍被领出来。实现：`free_time` 新选项 `contact_on=<信号> contact_from=<小时>`（FreeTime.cs、StoryParser.cs；SignalCatalog 登记 `knock:`）。
**信号**：我方不发新信号；`knock:study`（含敲门音效）等 Yunfan R2 g 回传，没有它时点击 / 被看见 / 18:00 三种方式照常。
**菜单涂鸦**：`MenuM7Art` 的鹿改画成刺猬；新菜单 `Redraw Chalk Doodles` 原地重画贴图，不用重建场景。
**旧配音**：又有 9 句的旧 mp3 移到 `Audio/_RetiredVoice/`（S5 合计 50），等 S7。
**需你审英文**：V02_Diff §5「P1」行。我改 / 拟的：`L_d2_harvest_bag`（候选写 basket，场景里是 HARVEST BAG）、`L_d1_free_intro`（缩短，保留 come find me）、`P_d2_study_knock`（新提示，否则玩家不知道可以敲门）。
**★手动**：1. `FarmSide/Tools/Build/Menu/Redraw Chalk Doodles`，看菜单招牌左下那只。2. 调试面板发 `knock:study` 试两次：16:00 前无反应，16:00 后她走出来。3. 其余同 S5。
**缺口**：C25（honey 改成家庭回忆）rows 没给台词，没动；`L_d2_chat_basket` 仍说 basket；C53 / C61 / C67 / C68 是 QA，归 S8。全部未实机。

## V03-B 完成：BGM 槽位接线（未开 Unity；离线编译 0 错，EditMode 638 过 / 8 败 = 原 8 例原生调用，FlowLint 过）
**改了**：`StoryBgmController.cs`（Cue 新字段 `holdSeconds` 迟滞；`DefaultCues` 扩成 12 个）、`MusicLogic.cs`（纯逻辑 `CueHold`）、`StoryBgmMenu.cs`（Fill 补 layer/hold/loop/restore，只补缺）、`SignalCatalog.cs`（AddedSignals 8 条）、`day1.story` ×2 emit、`day2.story` ×1 emit、`MenuSceneFlow.Endings.cs` ×2 Raise、`S2MusicLockTests.cs` +2 例、`StoryMasterOutline.md` 一行（文档修正：BGM 行补新 cue 名）。
**新信号（story emit 共 3）**：`farm_work:start`（d1_field 到田后）、`cemetery_talk:start`（d1_graves 到墓地后）、`lunch:seated`（d2_lunch 坐定后）。代码 Raise 2：`ending_b:welcome` / `ending_b:blackout`（MenuSceneFlow）。其余全用现成信号：结束靠 `task_done:<任务>`（Director 自动发）。
**映射**：B03 `farm_work`（Daily 层，开始 = farm_work:start 或任一 tilled/sowed/fertilized/watered/harvested:plot_*，**45 s 迟滞**：每次锄地只续期不重播，田里安静 45 s 或 task_done:d1_field 才结束；Day2 收获、Day3 田间靠真实农活信号，没加 emit；`farm_work:end` 预留未发）· B05 `graves` · B06 `stargaze`（旧，已核实）· B07 `lunch` · B08 `fireside`（旧，已核实）· B09 `investigation`（fireside:end → task_done:d2_investigate / sfx:front_door）· B09-S `gramophone`（只订 study_gramophone:play/stop，clip 留空，Yunfan 自己放 AudioSource，没人发这两个信号前不会触发）· B10 `tea_danger`/`chase`（旧）· B11 `basement`（旧，gate_unlocked→finale_enter）· B12 `reunion`（短 cue，不循环、放完静音到黑幕）· B13 `finale` 未动 · B01 菜单沿用。空 clip = 不播（首次只打一条警告日志）。
**退场**：控制器本来就按"当前"时钟选日常曲（`Daily()`：白天 defaultClip / 夜晚 nightClip），退场不复播旧曲；"模式/区域"维度没做（最简：只看时钟）。
**★手动**：1. 选中 Main 的 BGM_Player 跑 `FarmSide/Tools/Build/Story/Fill Default BGM Cues`（补出 farm_work/graves/lunch/investigation/gramophone/reunion）。2. 把《稻香》拖进 `farm_work`，First Step 拖进 `stargaze`；其余 cue 留空；`gramophone` 不要拖。3. B02/B04 日常曲 = 控制器的 Default Clip / Night Clip。
**缺口**：`bgm:stargazing` / `bgm:fireside` 仍无人订阅（cue 订的是 stargaze:start / fireside:start）；Docs/SignalCatalog.md 台账未重生成（按规则不碰）；全部未实机。

---

## S6 · Menu M01–M15 + VR 锚点 + 星星加亮（2026-11-25；未开 Unity；离线 6 程序集 0 错误；EditMode 643 过 / 8 败＝同基线 8 败；SignalCatalog.md 已重新导出）
**文档修正**：Systems/Menu.md（欢迎句、新「V0.2 菜单台词」表、悬停默认静音、参数表）、FarmSideNarrative / KuriCharacterBible §13.2 / StoryMasterOutline §1（旧开场句 "Welcome to FarmSide…" 作者决定保留，M01–M03 仅作候选）、V02_Diff（M01–M15 已做）、StoryPoints（新 PlayerAnchors 段）、Day1 / Day2_BeatSheet、Pacing_Plan、TODO。
**Menu**：新字段在 `MenuConfig`「V0.2 Menu lines」（旧 `MenuConfig.asset` 没有它们，读 C# 默认值，所以不用改资产；旧资产里的悬停句和三句结局祝贺仍在，但悬停不再出声、祝贺同义）。首次入场保留旧句（`firstWelcome` 默认空；M01–M03 候选在 `CandidateFirstWelcome()`，填进去才带右手 Wave）；M04 点 Start / Restart：Wave + 一句，说完（≤8 s）才淡黑；M05 每次进菜单首点 Settings；M06 / M07+M08 首点 Credits（未通关 / 通关后，只管手动 Credits，Ending A 自动 Credits 不触发）；M09–M11 / M12–M13 首次碰 Quit（不阻拦）；M14 带 Wave + M15 = Ending A 祝贺。一次性标记每次进菜单清空。Wave 只挂接：`MenuKuriPresenter.PlayWave` 切到控制器里的 `Wave` 状态再回 Standing。
**VR 锚点**：新 `Story/Core/AnchorLogic.cs`（规则 + 测试 `S6Tests`）、`Story/Runtime/PlayerAnchorController.cs`（自建单例）。剧情 `emit anchor:enter:<stargaze|lunch|fireside>` → 点位缺失 / 未确认 / 玩家 >5 m / 无 XR rig 时跳过，否则淡黑 0.5 s → 平移 rig 让头到点位（**不转 HMD**）→ 锁 move / teleport（转向不锁）→ 淡回 → `anchor:ready:<名>`。释放：结束信号（`stargaze:end`、`task_done:d2_lunch`、`task_done:d2_fireside`）或 `anchor:release`（淡黑，站回原位）；追逐 / 抓到 / Finale 立刻站回；睡眠 / 醒来 / 死亡 / 场景卸载只解锁；看门狗 = 预计时长（125 / 120 / 240 s）+ 60 s。接线：day1 d1_stars（`wait_player` 之后、音乐之前）、day2 d2_lunch（`wait_player` 之后，说完谢谢后释放）、d2_fireside（**收音机之后**，点灯 / 点火要走动，谈话结束释放）。**新信号**：`anchor:enter:*` `anchor:ready:*` `anchor:release` `anchor:released`（已登记）。
**星星**：`StargazeTwinkle.stargazeStarBoost` = 1.8（字段默认；组件自建，要改就改代码默认值），`stargaze:start` 渐入、`end` 渐出；shader 没有大小 / 亮度属性且 _Shared 不能动，所以乘在 StarField 每帧写的 `_Fade` 上（亮核与光晕一起变大变亮）。
**★手动**：1. 开 Unity 等导入。2. `FarmSide/Tools/Build/Menu/Add Wave To Menu Kuri Controller (fill missing)`（给 MenuKuriIdle.controller 补 Wave 状态；会把 Waving.fbx 复制进 Menu/Generated 并设 Humanoid；确认是右手）。3. `FarmSide/Tools/Build/NPC/Add Player Anchors (fill missing)`，在 Shicheng_NPC 里把三个 `PlayerAnchor_*` 摆到**头的位置**（躺 ≈ 地上 0.3 m，坐 ≈ 1.15 m）→ Confirm Selected Story Points → 存场景。4. 头显：Menu 走一遍 M01–M15（Settings / Credits / Quit 各首次，Start 看 Wave 与淡黑；`PreviewEndingA`）；观星整首（躺下视角、摇杆无效、结束站回、星星加亮）；午餐 / 壁炉；中途触发追逐或睡觉看是否放人。5. 晕动请在 Quest 上测。
**已知缺口**：①午餐 / 壁炉座位等 Yunfan，没摆点位时这两处不吸附（跳过，不阻塞）；②「靠近触发」用的是剧情里已有的 `wait_player`，没有独立的触发盒；③M02「转头看摊位」没做，M06 只有表情；④星星「大小」是光晕效果，不是真放大；⑤看门狗 60 s 我解释为「预计时长之外的宽限」（观星整首 108 s，直接 60 s 会切断）；⑥M01–M15 全是候选稿、无配音；⑦全部未实机。

---

## S7 · TTS 样例 + BGM ducking（2026-11-25；未开 Unity；离线 6 程序集 0 错，EditMode 643 过 / 8 败＝同基线）
**文档修正**：无（Design 文档与代码 / 本页决策一致；V02_Diff 的 ID 映射已核对）。
**改了**：`Story/Core/Voice.cs`（新 `TtsScript.CacheKey(text, fishTone, 模型, 音色)`；旧 `Hash` 不动，manifest 不失效）、`Story/Runtime/StoryAudioConfig.cs`（新字段 `fishModelVersion`="s2"、`fishVoice`）、`Story/Editor/StoryVoiceTools.cs`（新菜单 `FarmSide/Tools/Build/Story/Export TTS Samples (audition)`）、`Story/Runtime/StoryBgmController.cs` + `NpcActor.cs`（ducking）。
**数据结构**：不新增字段——现有 `tone`（lines.csv 列）= fishTone，文字里的 `[joy]` 等 tag = expression，text = 去 tag 后英文；导出 `[tone] text` 即 Fish 输入。玩家心声（player_voice）本来就不导出；敲门 SFX 不是台词。
**样例**：只写 `Data/Export/Samples/tts_samples.csv/.txt`（列：id, speaker, expression, fishTone, text, fishText, cacheKey, status），不碰全量导出 / manifest / 音频；已有 clip 的行 status=`keep existing`（不覆盖）。12 句：G04 `L_d1_graves_today`、S08 `L_d1_stars_here`、S10 `L_d1_stars_glad`、L05 `L_d2_lunch_two`、F10 `L_d2_talk_didnt`、F18 `L_d2_talk_hill_night`、F24 `L_d2_talk_sentimental`、F25 `L_d2_talk_thanks`、`L_d3_base_core`、`L_endb_welcome_1`、`L_endb_house_2`，+ M07（无 story id，fish 提示取自 V02 json 的两段式，id 直接叫 `M07`）。**没有生成任何音频。**
**Ducking**：NpcActor 说话有 clip 时调 `StoryBgmController.DuckForVoice(clip.length)`，普通音乐压 `duckDb`=2 dB（Inspector 可调 0–6，0=关；淡入淡出 0.35 s）；Ending B 独占歌曲通道永不压（S2 的锁不动）。First Step 高潮段没有台词，所以不会被压；观星 01:33–01:41 段的句子会轻压 2 dB。
**★手动**：1. 菜单跑 `Export TTS Samples (audition)`，拿 .txt 去 Fish 试听（命名 `<id>.mp3` 放 StoryAudio 即可）。2. `L_endb_welcome_1` 已有 mp3：若要用新 tone 重听，先自己挪走旧 mp3。3. 想改音色 / 模型：改 `StoryAudioConfig.asset` 两个字段（缓存键随之变）。
**缺口**：缓存键目前只写进 samples.csv，没有存进 manifest / 不自动比对；ducking 只看 NpcActor 的句子（菜单 Kuri 的 M 系列若不走 NpcActor 则不压）；全部未实机。

---

## S8 · 回归 + 文档同步（2026-11-25；未开 Unity；离线 6 程序集 0 错误；EditMode 643 过 / 8 败＝同基线 8 败；FlowLint 过）
**文档修正**：①去掉全部【计划 V0.3 S4 / S6】标注：Day1_BeatSheet ×2、Day2_BeatSheet ×2、Pacing_Plan ×1，改为已实现；同时更正信号：`bgm:stargazing` / `bgm:fireside` 仍无人订阅，音乐实际由 `stargaze` / `fireside` cue 订 `stargaze:start` / `fireside:start`。②StoryPoints.md：场景实读 36 个点位（29 + 4 + 3 个 PlayerAnchor）全部 configured=1，已改数字并在 PlayerAnchors 段标注已序列化。其余 Design 文档已无【计划】。
**静态回归（能离线查的）**：Sunshine 墓地前 0 处（day1.story 仅 G04 起；Menu 欢迎仍是 "Welcome to FarmSide…"，旧 "Ready, Sunshine?" 悬停默认静音，"Welcome back, Sunshine." 只在通关后的 Revealed 菜单）；Ending B 歌只有一处 `PlayExclusiveOnce` 调用点（MenuSceneFlow.Endings），锁由 MusicArbiter 持有；观星估算 d1_stars ≈ 02:20 完成、`until=3` clamp（测试输出）；FlowLint 与全部 EditMode 无新增失败。
**未能离线验证 / 需头显**：Menu 各分支多次进入、夸奖对应真实信号、固定点解锁（死亡 / 追逐 / 跳过 / 重载）、"不看栗子 / 不敲门"推进、歌曲跨 Credits→地窖→醒来→Farm Life 不断且播完才恢复日常、标题偏差日志、Day3 与 Ending B Routine 一致——这些要在 Unity 里走一遍（见 S2 / S6 / V03-R 的 ★手动 清单）。
**队友项标 done**：**没有标**。`Docs/Handoff/` 里没有任何 `Return_R2_*.md`；场景里也查不到 Sheep_Clover / Sheep_Mallow、`knock:study`（只有 Zijian_Outdoor 里有 wood / stone 信号，是未提交改动，且无回传）。等 Yunfan / Zijian 回传后再标。
**缺口**：`bgm:*` 信号无订阅仍留着（只是死信号）；全部未实机。

---

## P1 · 音乐正式接线 + Ending B 歌曲提前启动（2026-11-25；未开 Unity；离线 6 程序集 0 错误；EditMode 655 过 / 8 败＝同基线 8 败；FlowLint 6/6；SignalCatalog.md 已重新导出）
**文档核对**：Finale / Menu / StoryMasterOutline / Day3_Design / FarmSideNarrative / KuriCharacterBible / EndingProgress 里"切黑起歌"的写法已改为"传送时启动歌曲"；Menu.md 补菜单曲；其余与代码一致。
**菜单** `FarmSide/Tools/Build/Story/Assign BGM Clips`（新 `StoryBgmAssignMenu.cs` + 纯逻辑 `Core/BgmSlots.cs`）：先跑 Fill Default BGM Cues，再按「文件名含关键词」填：日曲 `久遠寺邸で朝食を`=defaultClip（旧占位米塔会被换掉，AudioSource.clip 同步）· 夜曲 `帰り道`=nightClip · `MusicMenu`=新字段 menuClip · cue farm_work=稻香 / graves=Echo of Starsong / stargaze=First Step / investigation=Sleep（音量 0.6×）/ wake_box=Hoshi Ga Matataku / ending_a=米塔 · CreditsConfig.endingBSong=夢灯籠（资产里本来就是它，保留）。已有赋值一律不覆盖，找不到的只列出；Undo + 标脏场景。
**新东西**：菜单曲＝`MenuSceneFlow.Mode` 变 Menu 时置静态 `StoryBgmController.MenuMode`，点 Start 即换日夜曲；cue `wake_box`（Daily 层、优先级 20、淡出 3 s）；cue `ending_a`（Story 70；`ending_a:start` 进菜单场景后发，`ending_a:end` 回 Revealed 菜单 / 结局失败时发）；day1.story intro_wake 首行 `emit wake:start`；备用字段 farmWorkAlt / gramophoneClip。
**答复**：①`Carefree.mp3` 只进 `farmWorkAlt`，不播；稻香走 farm_work（45 s 迟滞，锄地只续期）。②米塔：Main.unity 引用的是 `米塔の小曲 mp3.mp3`（guid 6c79…），保留它；`Lighting Moment` 未被引用，没用。③起床八音盒：开始 = `wake:start`（Day1，新 emit）或 `player_awake`（Day2 起 / 死亡后新复制体）；淡出 = `player_out_of_bed`（Yunfan 的床，玩家真的离床才发）或 `task_done:intro_wake`（栗子开场三句完）/ `task_done:react_good_morning`，都没来则 40 s 迟滞兜底。④唱片机：cue gramophone 仍无 clip（给全局 BGM 播会变成 2D 外放），Catch You Now 只放进 gramophoneClip 字段；`study_gramophone:play/stop` 现在仍没有人发。
**Ending B（覆盖 S2）**：`TeleportTo` 成功即 `PlayExclusiveOnce`（同一锁、同一 AudioSource），切黑处不再起歌；欢迎三句 + 封门音效期间 `SetExclusiveDuck(3 dB)`（finally 里恢复，歌曲结束也复位）。封门前按歌曲进度算切黑时刻，晚于 firstVocal−1 s 则依次压：封门间隔 0.18→0.04 s、`endingBSealHold` →0.5 s、黑场心跳 4→1 s（纯逻辑 `EndingBPacing`，只压等待）。Rig 接手时歌已在播：Phase 0 按剩余前奏等到 firstVocalSample，花瓣 / 光尘按 `DustPlan`（切黑晚就立刻开始，早就心跳后慢淡入）；开发构建日志 `Ending B song timeline`（传送 / 切黑 / firstVocal，歌曲进度秒）。缺 clip / 缺 firstVocalSample = 旧行为。**注意**：第 ③ 步不移动切黑（有歌时黑场长度本来就不拖标题），所以压到第 ③ 步仍超时的秒数会写在日志 `STILL x s`，要你定；三句欢迎的实际时长离线算不出，要头显日志才知道。`firstVocalSample` 资产里已标 1035468。
**★手动**：1. 打开 Main，选中 BGM_Player，跑 Assign BGM Clips，保存 Main + 资产（CreditsConfig 也会标脏）。2. 头显走一遍 传送 → 三句 → 封门 → 标题 → 名单，看 Console 的 `Ending B song timeline` 与 `title shown at … delta`，确认标题与第一句歌声同帧、没有 STILL。3. 听：菜单曲、Ending A（米塔）→ 回菜单换菜单曲、起床八音盒（Day1 / Day2 / 死亡后）、稻香（Day1 农田 / Day2 收获 / Day3 田间）、墓地、深夜调查（音量 0.6×）起止。
**缺口**：B07 / B08 / B10 / B11 / B12 仍无 clip；`menuVolume` 默认 0.25（要大声就改 BGM_Player 上的值）；全部未实机。

## V0.3 P2 · 菜单音乐 / 菜单台词 menu.story / 菜单语音 / Farm Life 提示（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 659 过 / 8 败＝同基线 8 败；FlowLint 6/6）
**默认曲先响的原因**：BGM_Player 的 AudioSource 勾着 Play On Awake，且 `StoryBgmController.Start` 无条件播默认曲，Menu 模式要等 0.5 s 的日夜检查才换。**改**：Awake 关 Play On Awake 并停曲；Start 见 `MenuMode`（`StartMain` 在首个 Start 前设好）就不播默认曲，等菜单层给歌（4 s 兜底后才退回默认）。
**菜单层**（`StoryBgmController.SetMenuMusic` / `BeginMenuFadeOut`，不新建播放器）：`MenuConfig.menuMusicInitial` MakenCat / `menuMusicRevealed` 米塔の小曲 / 音量 0.5 / 淡入 1.5 s，选曲 `MenuLogic.PickMenuSong` 用现有 Revealed 标志（无新存档字段）；`MenuSceneFlow.ApplyMenuProgress` 每次菜单激活（含 Restart 回菜单、Ending A 返回）下发。Ending A 回菜单时同一 clip 已在播 → `SwitchTo` 只滑音量不重启不 seek。Start / Farm Life 点下时菜单曲与 eyeFadeOut 同步淡出，之后日夜 / 八音盒；Ending B 锁不受影响。回菜单时先下发菜单曲再卸农场，默认曲不闪。环境音上限 0.3（`Assign Menu Music` 压低旧值 0.55）。**米塔の小曲用 `米塔の小曲 mp3.mp3`**（Main.unity 已引用它的 guid；`Lighting Moment` 那份未用）；`Assign Menu Music` 按 Main 已引用的选，并在 Main 的 ending_a cue 与它不同时警告。
**台词搬进 `Story/Data/Scripts/menu.story`（27 句，单一来源）**：L_menu_welcome_initial / _revealed；m01_hello m02_goods m03_inside；m04_farewell m05_settings m06_credits_first m07/m08_credits_cleared_1/2 m09/m10/m11_quit_1..3 m12/m13_quit_cleared_1/2 m14/m15_ending_welcome_1/2；hover_initial_{start,settings,credits,quit}；hover_revealed_{start,settings,credits,quit,farmlife}；L_menu_farmlife_unlock。`MenuConfig.Line.id`（空则按槽位自动补）→ `MenuLineBook` 解析 FarmNpcContent 里的 menu.story（无 Director；`Register Day 3 Scripts` 已加 menu.story；编辑器里文件本身是后备）；找不到仍用 C# 同内容后备文本。**留在 C# 的**：全部 27 句的后备副本（保证旧场景 / 缺文件时菜单不坏，注释写了「改台词请改 menu.story」）；`initial.farmLife`（空，Initial 不提）。M01–M03 仍是候选（`firstWelcome` 空 = 不用），已在 menu.story 里有声明可直接配音。
**语音**：`voice` 空 → `Resources/StoryAudio/<id>` 自动取（`voice` 非空优先），`speech.Play(clip, text, id)` → 字幕 / 口型 / `DuckForVoice` 全沿用；TTS 导出自动含 menu.story（`LoadLibraryFromDisk` 扫全部 .story；去标签 + tone，adopt-existing 不变）。`Assign Menu Voices`（只补空）并给旧 Menu 场景补 uLipSync + LipSyncDriver；Builder 在已有任一菜单语音文件时也会生成口型。
**Farm Life**：`EndingProgress.farmLifeHinted`（同 json，旧文件读 false）；`CompleteEnding`（Credits 播完、Revealed Home 回来）后 `MenuController.RequestFarmLifeHint`：等对话间隙（不在表演 / 说话、在 Home 页、无待执行点击，再等 welcomeDelay）→ 头眼转向木牌说 `L_menu_farmlife_unlock`，每存档一次，仅 Revealed。悬停木牌 0.6 s（`farmLifeHoverDelay`）说 `L_menu_hover_revealed_farmlife`，同次悬停一次、8 s 冷却；其他按钮悬停仍静音。测试 `P2MenuTests`（选曲 / 一次性提示 / 间隙 / menu.story 形状）。
**★手动**：1. 打开 Main 与 Menu 场景，`Register Day 3 Scripts`（登记 menu.story）→ 保存 Shicheng_NPC 无需；跑 `FarmSide/Tools/Build/Menu/Assign Menu Music`，保存资产。2. `Export TTS Script` → 生成菜单语音放进 StoryAudio（`L_menu_*`）→ 跑 `Assign Menu Voices`（可选，补口型），保存 Menu 场景。3. Play 听：①启动先是菜单曲、无默认曲闪现；②Initial 是 MakenCat；③通关一次后每次进菜单是米塔（Ending A 回菜单不重启）；④Credits 后一次 Farm Life 提示（看向木牌）；⑤悬停 Farm Life 木牌有声音。**缺口**：全部未实机；`menuMusicVolume` 0.5 与 BGM 滑条 / 环境音的相对响度要耳朵调。


## N1 · 栗子过门 + 瞬移收口（2026-11-25，离线编译 0 错、测试 669 通过 / 8 失败（同旧 8 个）、未开 Unity）
1. **文档核对**：Design/、Systems/（StorySystem 只 grep）里门 / warp 的描述与旧代码一致，无需改错；新行为已补进 StorySystem 17.6 与 warp 指令表。
2. **最可能卡住原因（代码推断，未跑日志）**：旧流程在离门 2.86 m 就刹停、停到 hold 1.0 m，而 `NPCDoorSensor.range` 默认只有 1.2 m；停步剪辑实际滑行距离随播放速率（0.85–1.05）和被玩家 / 拐弯打断而变，她很容易停在 1.3–1.6 m 即 range 之外，门不开，只能等 nudge（站定 1.7 s）；来回走时门正在 Closing（只有 Closed 才会重开）又叠加一次。次要：门关着时门碰撞体若压到 NavMesh，路径会断。
3. **新流程**（`NpcDoorGate` 重写 + 新 `NpcDoorOpener` + 新 `NpcTeleport`）：路径经过门（0.8 m、在前方）且路径距离 ≤ D_open（`max(2 m, 速度×(开门时间+0.1)+0.5)`）→ **运行时把该门 sensor.range 抬到 D_open（公开字段，不改 _Shared），过门后还原**，不刹车；起步闸门最多 1 s；旧刹停只兜底锁门（门扇刚体 kinematic 且关着，是猜的判据）/ 被抓 / 追逐。新增 tuning 三项：doorPreOpenDistance 2、doorStartGateDistance 2.5、doorStartGateSeconds 1。**改了 range（仅运行时、可还原）。**
4. **诊断日志**（开发构建，一行一事件，带门名）：`[NpcDoorGate] 门名: preopen requested / hold engaged / start gate hold / released: opened|timedOut|skipped(…)`，含她离门叶 Center 的距离、range、门状态、等待秒数。
5. **Warp 调用表**（Shicheng NPC 相关）→ 全部走 `NpcTeleport.Warp(pos,rot,WarpReason)`：NpcActor.WarpTo / WarpToPoint（旧签名保留，另加带 reason 的重载）← WarpStep（day1=Day1Morning、day2=Day2Morning、d3_main 旧门=OldDoorFlash、reactions 死后=DeathReset，`.story` 加了 `reason=`）、OnstageStep=Onstage（机械）、NpcDirector Chase1 死亡=DeathReset、SleepController Tea 死亡=DeathReset、MenuSceneFlow.Endings bed_side 与地窖站位（原 SetPositionAndRotation）=EndingB；NpcDirector 读档=SaveLoad、AppearBehindPlayer=AppearBehind；NPCMotor 出生吸附 / 姿势结束 / ComeOnstage 贴回 NavMesh=Rebind。**不走（不是瞬移）**：根运动、ResolveOverlap 推开、Link 终点、姿势 SitOrLie / StandUp 的 0.5 s 滑动；Finale 机器人 Chaser 的出生 / 走出龛（不是栗子）。BeforeFinalRoom、FinaleReset 目前没有栗子调用点，只在白名单里。
6. **白名单**：题目的 7 个 + 我加的 4 个机械原因（SaveLoad / Onstage / AppearBehind / Rebind，不报错；不要可在 `WarpRules.IsMechanical` 里删）。非白名单（含没写 reason）开发构建 LogError 仍执行，发布静默。
7. **客厅→农场房间"闪现"**：没有找到唯一确证来源。三个候选里：开始任务时的位置 snap 只有 `warp` 步骤（Day1/Day2 早晨在卧室门、与客厅无关）；warp 超时回退是走路；朝向 snap（FinalTurn）只改 yaw、不动位置，都排除。最可疑的是 NavMesh 吸附：`Agent.nextPosition` 把一步夹到"最近的 NavMesh 点"，隔着薄墙 / 关着的门会被甩进隔壁房间（根运动与 ResolveOverlap 两处）。**已加保护**：夹出的位移比步长多 0.4 m 以上就拒绝这一步并打 warning；另在 NPCMotor 加开发期探测：一帧位移 > 1 m 且没走 NpcTeleport 就打 `[NpcTeleport] … moved … without NpcTeleport`，下次复现看 Console 即可定位。
8. **手动步骤**：不需要拖任何东西，也没新增场景 / prefab 组件（NpcDoorOpener 是纯 C# 对象，tuning 新字段旧 prefab 自动取默认值）。保存场景：无需保存。试玩：①卧室来回走 10 次不卡；②关着的门前起步（应 ≤ 1 s 内走）；③锁门 / 抓着门仍会门前等；④客厅→农场房间不再闪现（若还有，贴 Console 里 `[NpcTeleport]` 行）；⑤Day1 / Day2 早晨仍在卧室门瞬移（日志 `Day1Morning` / `Day2Morning`）。
9. 测试：新增 `N1DoorTeleportTests`（10 个纯逻辑：预开距离、路径距离、起步闸门 ≤ 1 s、白名单、`reason=` 解析与已发布脚本）。已知限制：门锁判据是猜的；二次进门时门正在 Closing 最多多等 ~1 s；未实机。


## N2 · NPC 坐下 / 躺下 / 拉椅子（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 676 过 / 8 败＝同基线 8 败；全部未实机）
1. **文档核对**：改错 1 处（Day1 观星领路点 `house_back` → `house_rear_right/left`）；Day1 / Day2 BeatSheet、StorySystem 17.2 补座位说明。未改：StoryPoints.md 与 day1.story 注释说 `stargazing_kuri` 蓝轴 = 头的方向，按 Laying Idle 剪辑实测（偏移 0）蓝轴其实是**脚**的方向，请你定。
2. **新文件**：`Scripts/NPC/SeatPoint.cs`、`NpcSeatController.cs`、`NpcChair.cs`、`Story/Core/SeatLogic.cs`（纯逻辑）、`Scripts/Editor/SeatPointsSetup.cs`、测试 `N2SeatTests`（7 个）。改：NPCMotor（锁定期把根运动交给座位）、NPCGaze（躺姿只动头、看天微动）、NpcActor(.Body)、BodySteps（有座位时不先走到点位、超时 45 s）、NPCPoseSetup（4 个状态）。没改 .story，时序 / 信号不变。
3. **关 agent 的方式**：沿用现有 `SetPoseLock`（agent 保持 enabled，updatePosition=false），解锁时贴 NavMesh。不依赖新的瞬移；打断时用 N1 的 `NpcTeleport.Warp(Rebind)`。
4. **MatchTarget 窗口**（离线解析 FBX 臀部曲线得到，字段在 NpcSeatController）：StandToSit 0.30–0.70 · SitToStand 0.35–0.75 · LieUp 0.20–0.55；LieDown 倒放 0.60→0.20。窗口外的残差由收敛插值补平，结束必在目标上；Console `[Seat] … after MatchTarget x m` 可看真实残差。
5. **躺下用 speed = −1**（状态 LieDown），没有生成 clip，所以没做 `Create Reversed Lie Clip` 菜单。MatchTarget 的窗口只支持时间向前，倒放段改用收敛插值对位。从 0.85 开始倒放（0.85–1 她只是站着）。
6. **★与题目不同，请确认**：`Standing Up` 第 0 帧**不是仰躺**，是伸直腿**坐在地上**（臀高 14 cm、头高 62 cm）。若停在最后一帧就是坐着。所以默认倒放结束后 1.2 s 融到已有的 `Laying Idle`（真仰躺），起身先融回再正放；要按原题停帧：NpcSeatController 取消勾 `restInLayingIdle`。眨眼沿用 BlinkController。
7. **椅子**：走近 1.5 m 内拉出 0.35 m / 0.6 s → 坐下动画 0.45 处推回；起身 0.30 处拉出，人离开 0.7 m 后推回（20 s 兜底）。离位期间带 carve 障碍，并对玩家 CharacterController 忽略碰撞（不挡、不推）。玩家椅子只在 Day 2 起拉（Day 1 泡茶同一座位不拉），玩家在 0.9 m 内不拉，等她起身后才推回。
8. **兜底（代码已有，是否触发要看实机）**：椅子找不到 / 背后无 NavMesh → 直接坐；approach 不在 NavMesh → 最近点 + 警告；走不到（> 2.5 m）→ 不坐、站着继续；动画状态没补 → 滑入 + 循环姿态；躺偏 > 0.3 m → 坐着看天（静态估算臀部偏差约 0.06 m，预计不触发）；座位没摆 → 旧 pose。
9. **★手动**：① `Add Poses To Locomotion Animator`（把 3 个新 FBX 从 Generic 改成 Humanoid，加 4 个状态）。② `Create Seat Points`，在 Shicheng_NPC 摆 `Seat_Lunch_Kuri` / `Seat_Sofa` / `Seat_Stargaze` 的 approach 与 seat（绿圈 = 站位，青球 = 臀部，蓝 = 朝向；坐姿 approach 在 seat 前约 0.3 m，躺姿两点重合；seat 的 Y = 地面，按坐面高低微调），保存场景。③ 椅子名不同：改 `Seat_Lunch_Kuri` 的 `Furniture Name` / `Player Chair Name`；关玩家椅子：同处 `pullPlayerChair`；挡人改 `playerPullDistance` 0.25（按 KitchenBuilder 里 Chair_N2 的坐标粗估，拉出 0.35 m 会到 `PlayerAnchor_Lunch` 附近；坐标系未核实，以场景为准）。
10. **测试清单**：①午餐拉椅 / 坐 / 起 / 推回；②走向座位、坐下中、坐着、起身中各打断一次（死亡重置 / 追逐），不卡坐姿；③壁炉沙发坐起；④观星躺 / 起与位置偏差；⑤椅子不挡入座、NavMesh 正常；⑥坐着时眼神仍跟玩家。
11. **限制**：approach 若被拉开的椅子 carve 掉，最后一段是原地滑步；Kuri 坐高与椅面差靠你摆 seat 的 Y；书房坐姿（study_room）没有座位，仍是旧方式。


## O1 · NPC 换装系统（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 680 过 / 8 败＝同基线 8 败；FlowLint 6/6；全部未实机）
1. **文档核对**：Design / Systems 里外观 / 表情 / 口型 / 视线的描述与代码一致；V041_Plan 改 3 处（Baker 核对结果、哪些组件不走 AvatarChanged、睡眠转场加了一处等待）。
2. **审计·结构**：VRM 实例是 NPC 根下第一层子物体，Animator / Avatar 在它身上（换模型＝换整个 Animator）。**重绑清单**：NPCMotor.animator + RootMotionRelay；NPCGaze 的 animator / relay 回调 / Vrm10Instance；NpcActor 左右手 HoldPoint（茶杯 / 刀 / 危险茶都挂在它下面）、坐躺状态、离场隐藏的 Renderer；Expression / Blink / LipSync（AvatarChanged）。不用重绑：NpcEyeGlow（自己重找）、字幕锚点、Voice、点击 Collider、NavMeshAgent（都跟根走）。
3. **审计·一致性**（离线解析 4 个 .vrm）：同为 VRM 1.0、54 个 Humanoid 骨、骨名与 14 个表情预设全一致，视线都是 bone 型。差异只有身高（头骨 1.453 / 1.455 / 1.456 / 观星 1.473 m，脚踝高 2 cm＝鞋跟）和裙发摆动链（17 / 41 / 14 / 32 条）。
4. **NPC_Baker**：贴图是黄色蕾丝围裙 + 巧克力糕点裙，是厨房服，请目视确认。
5. **⚠ 内存**：UniVRM 导入的贴图是未压缩 RGBA32 + mip。估算每套贴图：work 199 MB · kitchen 223 · sleepwear 236 · stargazing 251（合计约 909 MB，含每套 21 MB 缩略图）；导入时可读，打包后可能还有一份 CPU 副本（最坏 ×2，要 Profiler 实测）。网格估约 15 MB / 套（含 57 个脸部形变）。
6. **内存做法**：只留当前一套，`Resources.LoadAsync` 按需加载 `Story/Resources/NpcOutfits/<key>`，换完销毁旧模型 + `UnloadUnusedAssets`；没用"四套全挂"兜底。换的那一刻新旧两套并存（峰值约 450 MB 贴图，最坏 ×2）。建议以后把贴图压成 ASTC / 降到 1K，本批没做。
7. **与题目不同**：没有搬 VRM 进 Resources（MenuSceneBuilder / NPCSetup 按路径找 NPC_Farm），改成 Editor 工具生成引用 VRM 的薄 prefab，不动 meta。坐 / 躺时换不强制回 Idle，保持坐躺状态（站着才从 Idle 开始），否则姿势锁与动画会不一致。
8. **SetScreenBlack：没做，调用处 0**。全工程黑屏都走 ScreenFader，所以在它上面加了 `IsCovering` / 静态 `AnyCovering`（完全不透明且盖在玩家当前相机上；结局的白幕也算盖住）。Chase1 死亡没有黑屏，但 Day 3 前后都是 work，不受影响。
9. **窗口 A**：StoryZone `study` + `Indoor_Root/House/Study/StudyDoor` 的 NPCDoorSensor（只读）+ 头 / 髋 / 左脚三射线。她和房子同在 Default 层，层掩码排除不了她，所以按层级排除她 / 玩家 rig / 玩家手里的物品。按 prefab 坐标粗算，study_room 离门约 2.8 m，门会关（> 1.6 m 才关）。窗玻璃若有 Collider 会被当成遮挡（Yunfan m 项）。
10. **阶段**：只读 `day`、`d1.tea_done`、`d2.lunch_done`，没有新存档字段（`outfit:changed:*` 不记入 seen）。**动了转场**：SleepController 黑屏里最多多等 3 s（只在服装没加载完时）；NpcDirector.LoadGame 读档后直接按阶段换（F9 调试读档可能在玩家面前换，正式流程不走这里）。
11. **给 O2**：`outfit <key>` 要写在走到 study_room 之后、坐下之前。Day 2 若 20 s 内没换成，她会穿厨房服出来；下一次黑屏才补换。
12. **已知限制**：UnloadUnusedAssets 与实例化会有一次性卡顿（窗口 A 时玩家醒着）；Resources 会把 4 套 VRM 打进包；猜不到的只有真机内存和观感。
13. **★手动步骤**：① 跑 `FarmSide/Tools/Build/NPC/Setup Outfits`，保存 Shicheng_NPC；跑 `Validate Outfits` 看表格。② Play 里选中栗子，NpcOutfit 右键 Preview 逐套看：走路 / 站立 · 眼神与眨眼 · 说话口型 · 左手递茶杯 / 持刀 · 字幕位置 · 确认 NPC_Baker 是厨房服。③ Day 1 睡一觉：醒来第一眼是厨房服、不闪；Console 有 `[Outfit] … -> kitchen`。④ 头显 Profiler 看换装前后的贴图内存。

## O2 · 换装接线 + 墓地 Sora（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 686 过 / 8 败＝同基线 8 败；FlowLint 6/6；全部未实机）

1. **文档核对**：V041_Plan / Outfit / Day1·Day2 BeatSheet / StoryPoints 与磁盘上的 day1 / day2.story 一致；只补了 O2 相关的几行（beat sheet、StoryMasterOutline、StoryPoints、Outfit.md），SignalCatalog 已重新导出。
2. **C01（Day 1 茶后）**：在 `d1_graves` 开头（`clock jump 19.5` 之后、`lead cemetery` 之前）：`say L_d1_change` → `goto study_room` → `outfit stargazing` → `approach player` → `lead cemetery`。`d1_tea` 与 `L_d1_tea_somewhere` 没动。她不在场时没有 nudge、时钟 Fixed、睡前计时未开始；`goto.failed`（study_room 没摆 / 走不通）就跳过 `outfit`，免得站在玩家面前干等；最长 20 s 超时后保持原服装、故事继续、只记 Warning。
3. **墓地**：`family → [look obj:grave_sora_focus] → (可选 flowers) → sora → alone → tonight → today`，`L_d1_graves_today`（Sunshine 首次）一字没动。点没摆 / 没 Confirm 时 `look` 当作"没有这个物体"，不转头、直接说。新台词只多一句（flowers），开关 `var use_grave_flowers_line true`（**与题目不同**：黑板键必须小写，不能叫 `useGraveFlowersLine`）。
4. **新台词**：`L_d1_change`、`L_d1_graves_flowers` 已进 `lines.csv`（音频列留空、无 mp3），下次跑 **Export TTS Script** 会自动带上；我没手改 tts_export。
5. **点位**：`grave_sora_focus`（StoryAnchors，Points 29 → 30；Setup Story Points 补缺，初始 (0,0,0)，不动现有点）；Validate 检查它在 `cemetery` 6 m 内（没摆放只警告）；StoryPoints.md / StoryMasterOutline 表同步。不挂 NPCPoint（不是导航点），所以用 `look obj:` 而不是 `look <pointId>`。
6. **C02 / C04**：用的是 **O1 的阶段默认服装**（day 2 → 厨房、day 3 → 农活），没有加 `outfit` 命令；`SleepController` 在 `sleep:start` 预加载。Day 3 起 Routine 不换装（测试断言全部脚本只有两处换装请求）。死亡 / 重来 / 读档同样靠阶段表。
7. **C03（Day 2 下午）**：给 `free_time` 加了 `outfit=<key>` 选项（Parser 校验 key）：她**到达**书房之后才请求（不阻塞，每次从 reaction 恢复都再请求一次），所以三个出口出来都是睡衣。接触发生在她到达之前不换。**已知缺口**：那种情况下她会穿厨房服进壁炉长谈，直到下一次黑屏（壁炉的 `anchor:enter` 淡黑会按阶段表补换；PlayerAnchor_Fireside 没摆放就要等到睡觉）。
8. **代码**：`NpcActor.ResolveTarget` 的 `obj:` 把"没摆放 / 没 Confirm 的 StoryPoint"当缺失；`FakeActor` 实现了 `IOutfitActor`；新测试 `O2OutfitWiringTests`（6 个）。StoryPointsSetupTests（Editor 程序集）离线跑不了，已改成 30 并核对了两张文档表。
9. **★手动步骤**：① 跑 `Setup Story Points`，把 `grave_sora_focus` 摆到 Sora 主墓（等 Zijian 回传 `Grave_Sora`，没回传也能先跑）→ Confirm → Validate → 保存 Shicheng_NPC。② 审 `L_d1_change` 与 `L_d1_graves_flowers` 的英文。③ 测试顺序：Day 1 茶后换衣（玩家站书房门外怎么转头都看不到）→ 墓地 Sora 台词与 Sunshine 首次出现 → Day 2 早晨厨房服 → Day 2 下午三个出口都是睡衣 → Day 3 清晨农活服 → 死亡重来后服装正确。

## P3 · Yunfan R2 改名对齐 + 点位清理 + 出门卡门侧（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 687 过 / 8 败＝同基线 8 败；全部未实机）

1. **文档核对**（回传 §4、§10）：回传 §10 与 §4 一致，Docs 里只有 Handoff_README §8（活板门旧路径 `StairCover`）有误，已就地改；StorySystem 17.2 座位那行补了新路径（只 grep 过，没通读）。
2. **改名**：代码里旧名只剩 `TeammateBridge`（活板门路径 / 查找提示 `StairCover`）和 `TeammateIntegrationCheck`（`BedInteraction` → `Bed_Player`）；SeatPoint / NpcChair 本来就是 `Chair_Kuri` / `Chair_Player`，ItemCatalog、SleepController 里没有按名字找的物体。`.story` / csv 里没有旧名。找不到活板门：10 s 重试后只警告一次。
3. **活板门**：R2 在 `CellarHatch` 上挂了 NPCDoorSensor，它自己转门板；`TeammateBridge` 的合页马达会和它打架，所以现在**见到感应器就不介入**（IntegrationCheck 同步）。这是顺手的小改，不想要就告诉我。
4. **点位审计** → `Docs/D3/StoryPoints_Audit.md`：37 个点，在用 34、仅文档 1（`stargazing_player`）、无引用 1（`house_back`）、备用 1（`maze_entrance`，TODO 里还要摆）；疑似重复 2 组（客厅 `living_room`/`task_board_kuri` 0.79 m；厨房 `kitchen_stove`/`kitchen_counter`/`knife_rack`），都没合并。代码里没有动态拼点位 id。
5. **清理**：删 1 个 = `house_back`（只剩一行注释 + 测试点位名单）。`Points` 30 → 29，新常量 `RemovedPointIds`，新菜单 **FarmSide/Tools/Build/Story/Remove Unused Story Points**（列清单、确认框、Undo；删前重新扫描，仍有引用或有子物体就跳过）；Validate 对残留给警告。5 个测试里的点位名单去掉了它；StoryPointsSetupTests 改成 29 并断言 RemovedPointIds（Editor 程序集离线跑不了，用脚本核对了两张表）。顺手：StoryMasterOutline 的 POINTS 表和 StoryPoints.md 早就有 4 行不一致（该测试本来就会失败），已把 Outline 的表对齐到 StoryPoints.md。
6. **出门卡门侧（任务 3）**：`NpcDoorGate.UpdateApproach` + `DoorApproachMath` / `DoorStuckWatch`（`Story/Core/NpcDoorMath.cs`）。配置在 `NpcMoveTuning.doorApproachWaypoints`（默认 `FrontDoor → door_in`，每行有 `applyWhenEntering`，默认 false；只取点位 position）。她在 door_in 一侧、路径终点在另一侧且路径经过 FrontDoor（0.8 m）→ 先走 door_in，进入 0.7 m 就切回原目标（8 s 到不了也放弃）。兜底：配置里的门 1.5 m 内、想走但 2 s 位移 < 0.1 m → 再规划一次，每次出门只一次；仍不通沿用 N1 的 nudge / timedOut，没有瞬移。日志 `[NpcDoorGate] FrontDoor: via door_in (reason: path|stuck)`；door_in 找不到只警告、保持旧行为。
7. **简化 / 不确定**：①绕行期间当作 via 点处理（不刹车、不做到点转身），`NpcActor.IsClose` 绕行时返回 false（避免在 door_in 附近被当成"到了"）；②离 door_in 不足 1.2 m 就不插点（太近她本来就不会起步）；③兜底只对配置表里的门生效（"任意门"需要有对应的 door_in，别的门以后往表里加）；④同一目标重复下发不会取消绕行；⑤追逐模式不走这套。
8. **测试**：只加了 1 个 `P3DoorApproachTests`（插点规则 / 0.7 m / 兜底 2 s 条件）。
9. **文档**：StoryPoints.md 加「Yunfan R2 回传坐标」一节（椅子、沙发、暗门、挂钟、活板门、床的新路径）并更新 PlayerAnchor_Lunch / Fireside；只写文档，没改任何点位。
10. **★手动步骤**：先看 `Docs/D3/StoryPoints_Audit.md`，认可后跑 **Remove Unused Story Points**（会删 `house_back`），保存 Shicheng_NPC；在 Shicheng_NPC 里按新坐标重摆 `dining_table`、`PlayerAnchor_Lunch`、`Seat_Lunch_Kuri`（餐桌往北 0.3 m）；Play 测：客厅任务板旁出门不再卡门侧，Console 有 `via door_in` 日志；活板门别的方向 / 书房那些仍等 Yunfan 实测。

## Q1 · Day 1 音乐衔接：稻香拉长 + 观星曲放完再接夜晚曲（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 717 过 / 8 败＝同基线 8 败；全部未实机）

1. **文档核对**：Design / Systems 里 BGM / 观星 / 稻香 / First Step 的描述与代码一致，只改了 3 处过时说法：Day1_BeatSheet 的信号说明和 BGM 行、StoryMasterOutline 的 BGM 切换行；Music.md 加 §8（槽位 / 优先级 / 信号表）。SignalCatalog 的 farm_work 两条描述改了并重新导出。
2. **稻香**：`farm_work:start`（只有 day1 `d1_field` 发）起**续播**到 `stargaze:start`：不吃 `task_done:d1_field` / `farm_work:end` / 45 s 迟滞。墓地等更高 cue 盖过后留在表里，高 cue 结束**回到稻香**（`farmWorkResumeAfterOverride`，默认 true；关 = 被盖住就丢）。`stargaze:start` 释放，用 cue 的 fadeOut（缺省＝crossfade 1.5 s）淡出。Day 2/3 逻辑未动。循环设置沿用原 cue。
3. **观星曲**：`stargaze` cue 改成**只播一遍**，走独占锁 `stargaze_song`（淡入同 cue fadeIn，缺省 1.5 s），`stargaze:end` / `bgm:stargazing` 不再截断。自然结束后默认曲（夜晚《帰り道》）用 `afterSongFadeInSeconds`（2 s）淡入；它在播时默认曲不起播、普通 cue 只被记住；对白 Ducking 照常（`PlayExclusiveOnce` 新增 `fadeIn` / `duckForVoice` / `afterFadeIn` 参数，Ending B 调用不变）。
4. **丢弃**：`sleep:start` / `player_awake` 到来时，没放完的观星曲 `songDropFadeSeconds`（1.5 s）淡出并丢弃，稻香续播也一并清掉。S5 对时（`StargazeSongClock`、1:19–1:33 无台词）没动。
5. **做法 / 简化**：按 **cue 名字**（`farm_work` / `stargaze`）认，没加 Cue 序列化字段，所以**场景不用改、不用跑任何菜单**（新增 3 个控制器字段，老场景缺字段取代码默认值）。纯逻辑在 `MusicLogic.cs` 的 `Day1Music` / `CueSustain`；测试 1 个文件 `Q1MusicTests`（9 个）。
6. **⚠ 注意**：First Step 只有 107.77 s，而 `stargaze:end` 在 song.time ≥ 107，所以「继续播到自然结束」实际只多出不到 1 s 尾奏，**不可能覆盖领路回农舍和晚安**；要更长需换更长的曲子或把台词时间轴拉长（我没动 S5）。另外没有轮询 `day`，只认两个睡眠信号（测试场景直接 `set day 2` 不会丢掉观星曲）。
7. **★手动步骤**（Day 1 下午到夜晚走一遍）：①稻香从农田教学一直放到观星开始，中间没有掉回默认曲；②观星开始稻香淡出、观星曲起；③观星结束后观星曲继续到自然结束，再用 2 s 接夜晚曲；④墓地曲结束后回到稻香；⑤没放完就睡觉：Day 2 清晨不带观星曲。Console 有 `[BGM] exclusive 'First Step…' started / finished` 和 `stargazing song dropped`。

## Q2 · Day 1 / Day 2 夜晚之前，玩家身体不能进书房（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 724 过 / 8 败＝同基线 8 败；全部未实机）

1. **文档核对**：Pacing_Plan §4、StoryMasterOutline、Day2_BeatSheet（书房行）、reactions.story 注释里"只提示不阻挡 / never blocks"已过时，就地改成"心声 + 物理禁入"；StorySystem 19.5 末尾加了 Q2 一条（只 grep / 读了那一小段）。其余书房描述与代码、reactions.story 一致。
2. **任务 1（怎么进去的）**：门禁变量 = `d2.study_blocked`（只在 Day 2 壁炉谈话 18:00→22:00 她说晚安之前为 true）；旧 `StudyEntryBlocker` 只在这段生效，**Day 1 全天和 Day 2 其余时间一点没挡**，这是主因。`sleep.allowed` 只管床（SleepController），`study_walk_out` 只是下午的硬闯反应，都不是门禁。逐项：①平滑走进门洞——门板是 kinematic、关着时挡得住，但 `NPCDoorSensor` 在她走近时自己把门转开（Yunfan Q8：上锁也能开），开着的 1–2 s 跟进去 = **没挡**；②传送——全工程唯一的传送面是 Zijian 的 `OutdoorTeleportArea`（House 矩形被排除，室内没有传送面），理论上落不进去，现在仍加了拒绝兜底；③拉 / 推门——StudyDoor 与 SecretDoor 预制体都是 kinematic + `XRGrabInteractable` 关闭，直到 Yunfan 的 `KeyLock` / `Reveal` 放开，**已锁住**（读预制体验证，未实机）；④探身——**没挡**；⑤暗门——同③，safe_opened 之前推不开。
3. **解禁时刻**：Day 1 全天封；Day 2 封到 `seen.item_pickup.study_key`（拿到钥匙，约 23:20）或 `seen.task_done.safe_opened`（读档 / 跳转兜底）；Day 3 起不封。比旧的"22:00 她出门就解"晚，但那段门本来也锁着。
4. **实现**：纯逻辑 `Story/Core/StudyGate.cs`（封 / 解、传送拒绝、弹出点）；`StudyEntryBlocker` 扩展：①门洞实心盒（门宽 + 0.4、高 2.2、厚 0.3，门关着时量），只在封着且玩家在外面时开；对所有 `NpcActor` 的碰撞体 `Physics.IgnoreCollision`（盒子每次重新开启时重设，因为 Unity 禁用 / 启用碰撞体会丢忽略对），运行时创建所以不进 NavMesh；`NPCMotor.ResolveOverlapWithPlayer` 只比距离、不看这个盒子，不会推她。②所有 `BaseTeleportationInteractable` 每 3 s 扫一次挂选择过滤器，落点（脚 / 头高度）在 `study` 区域内就判无效，无提示。③头进 `study` 区域 = 0.3 s 淡黑 → `FinalePlayer.TeleportTo` 到门外 1.0 m（朝向门）→ 淡入，复用 `ScreenFader`，不加新台词。④菜单 `FarmSide/Tools/Debug/Unlock Study`（`Story/Editor/StudyDebugMenu.cs`，EditorPrefs，运行时代码只在 `#if UNITY_EDITOR` 读，打包无效）。
5. **简化 / 不确定**：①没找到门就**不做**"入口边"盒子，只靠第 3 点淡出兜底；②门被她开着时盒子推迟到门关上再创建（量门关着的包围盒）；③盒宽来自门板 renderer 包围盒 + 0.4，若门框比门板宽可能留缝（Console 找 `StudyEntryBlocker: box`，调 `WidthPad`）；④"门外"一侧用 `study` 区域中心判断，弹出点 y = 最近一次站在外面的脚高；⑤壁炉期间走近门的心声 `P_d2_study_blocked` 保留，其他时段没有新心声；⑥副作用：Day 2 下午她在书房时，玩家探头会立刻被带出，`study_walk_out`（她把你领出来）基本走不到，只剩 `react_study_resting` 的心声。
6. **测试**：`Q2StudyGateTests`（7 个：Day 1 / Day 2 解禁前后 / Day 3 / 调试解锁 / 传送拒绝 / 弹出 / 弹出点）。FlowLint 未受影响（只改了 reactions.story 的注释）。
7. **★手动步骤（不用拖任何东西）**，Play 里测：①Day 1、Day 2 夜晚前走向书房门，被挡住（壁炉期间还出 "Not now…" 心声）；②栗子进出书房不受影响（Day 1 茶后换装、Day 2 下午休息，看她不被卡在门口）；③传送射线指向书房里被拒（室内本来也没传送面，主要看不报错）；④探身只把头伸进去 → 淡出被带回门外约 1 m；⑤Day 2 夜晚拿到钥匙后正常进，Console 出 `study open (day 2)`；⑥勾上 `Unlock Study` 后 Day 1 也能进，取消勾选恢复。

## Q4 · 下午去羊圈，途经 farm_junction（2026-11-25；未开 Unity；EditMode 731 过 / 8 败＝同基线；未实机）

1. 改了 `day1.story` 的 `d1_afternoon` 那一行 `free_time`：`at=sheep_fence` → `at=sheep_pen via=farm_junction`，其余参数、Day 2 不动。
2. **via 是新增的**（free_time 原本没有）：`FreeTimeStep.Via` + 解析 `via=<pointId>`；Going 阶段先 `GoToPoint(via)`（带 `NextGoalIsVia`，不刹车），到达或距 via ≤ 1.5 m（`LeadStep.ViaRadius`）就直接 `GoToPoint(at)`，不停、不待机、不触发到达。
3. 15 s 不可达分段计时：via 段超时就跳过 via 直接去 at；终点段照旧。暂停后恢复会再走一次 via。
4. 测试：新增 `Q4FreeTimeViaTests`（1 个）；`R1ShippedTests` 里原断言 `sheep_fence` 改为 `sheep_pen`。注意 `sheep_pen` 点需已摆好（Day 2 上午已在用）。

## Q3 · 观星：她躺下 + 观星字幕进天空（2026-11-25）

1. **诊断 A**：剧本里其实有 `pose lie at=stargazing_kuri`（B2 起就在），Seat_Stargaze（LieDown、id 对、两点已绑）会被 `SeatPoint.Find` 找到 → `LieDownAt`；读代码没找到让她站着的分支（say / wait_player / anchor 都不会让她站起来，Animator 的 Lie 触发器、LieDown/LieUp 状态都在）。**离线确认不了真机原因**，所以改成"能自证"：开发构建日志 `[Pose]`（走座位 / 普通姿势及原因、**谁让她站起来**带调用栈）+ `[Seat]`（站位来源、走到没有、播哪段、躺偏兜底）。
2. **可疑点（请看）**：`Seat_Stargaze` 的 approach / seat 世界高度 **y = 0**，而 `stargazing_kuri` / `stargazing_player` 在 y = 1.26、`PlayerAnchor_Stargaze` 头在 1.56 —— 如果那里地面约 1.26 m，躺姿会被拉到地下。已加兜底：seat 离她站的 NavMesh 地面高差 > 0.5 m 时按地面高度躺（警告一次）；最好把两个子点手动贴到地面。
3. 起身：`pose stand` 超时 8 → **20 s**，到时直接瞬间站起（`IForceStandActor`），D1-09 领路在它之后才开始；顺序不变：说完 → 心声 sleepy → Let's go home → `stargaze:end` → LieUp → 领路。死亡 / 追逐 / 读档仍走 N2 的瞬间站起；躺偏 > 0.3 m 坐着看天的兜底保留。
4. **B 字幕**：没有另开窗口，直接把她自己的字幕画布放到天空（`NpcSubtitleAnchor.TrySky`），所以颜色 / 字体 / 大小 / 逐字弹出与平时完全一致（实测资产：`kuri` 色 (1, 0.66, 0.24)、Style_En fontSize 40、白→桃渐变、紫描边 0.22、画布 0.0015；SubtitleFontSet 两个字体槽为空 = 默认字体，心声也用同一套）。位置 = 句子开始时玩家头的朝向抬高 `skyPitch` 50°、距眼 1.4 m、上移 0.1 m，整句世界固定；心声在屏时再上移 `skyStagger` 0.3 m。心声本身（淡蓝）未改。
5. 切换：auto = 玩家被 `stargaze` 锚点固定时（新 `PlayerAnchorController.ActiveName`）进天空，锚点没摆 / 跳过 / `stargaze:end` 释放后回胸前；剧本覆盖 `subtitle auto|npc|sky`（新 `SubtitleStep`，错值 Validator 报错）。day1.story 只加了两行注释，没改步骤 / 台词 / BGM / 时钟 / 信号。
6. 文件：新 `Story/Core/StargazeView.cs`（规则 + 接口 + 步骤）、`Tests/EditMode/Q3StargazeTests.cs`（6 个）；改 StoryParser、BodySteps(PoseStep)、NpcActor.Body、NpcSeatController、SeatPoint(`Explain`)、NpcSubtitleAnchor、PlayerVoiceSubtitle(`Showing`)、PlayerAnchorController；文档 StorySystem 命令表 / 16.6 / 17.2、Day1_BeatSheet D1-08。
7. 测试：730 过 / 9 失败 = 老 8 个 + `R1ShippedTests.TheThreeFreeTimeBlocksMatchThePlan`（Q4 并行会话正在改 sheep_fence→sheep_pen，非本批）。
8. **★手动（Quest）**：①看 Console `[Pose]` / `[Seat]`：她走到位 → 躺下 → 躺着说完；若仍站着，日志里 "stand requested … from …" 就是元凶，发我；②字幕在仰头方向、颜色同平时；③说完起身再领路；④心声 sleepy 仍淡蓝；⑤可调：NPC 字幕画布上的 `NpcSubtitleAnchor` → `skyPitch`（50）/ `skyDistance`（1.4）/ `skyLift`（0.1）/ `skyStagger`（0.3）；躺偏看 NpcSeatController `maxLieError`（0.3），以及 Seat_Stargaze 两个子点是否贴地。

## R2 · 室外曲按天数 / Day 2 收菜做饭 / 壁炉只留一首 / 坐躺诊断 / 保险箱 / 书房地下室曲（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 749 过 / 8 败＝同基线 8 败；全部未实机）

1. **A 室外曲**：`StoryBgmController.outdoorByDay` 数据表（Day→clip→volume）：Day 1 = 稻香、Day 2 = 暂定 Cattails（取 `sheep_care` cue 的 clip；**没有找到确定的"农场守护曲"，候选：Cattails / Carefree / 稻香本身，请你定**）、Day 3+ = 原默认室外曲；稻香换版权只改 Day 1 那行。`stickyOutdoorDays`=2：Day 2 白天走到室外后回屋也继续放，到夜晚曲 / 次日为止；夜晚 / 观星 / 剧情 cue 优先级未动。场景不用改。
2. **B 收菜做饭**：`L_d2_harvest_water`、`L_d2_cook_stove`（及 nudge）步骤禁用、id 与 csv 行保留；新增 `L_d2_harvest_basket`（并入旧袋子提示，旧 `L_d2_harvest_bag` 也禁用）、`L_d2_cook_salt` / `L_d2_cook_nudge_salt`（搅拌前），三句 csv 标 pending、无 mp3。**外部信号**：收菜只等 Zijian 的 `task_done:harvest`（浇水不发信号）；做饭只等 Yunfan SoupPot 的 `task_done:cook_soup`——SoupPot 需要切好的菜下锅 + 撒盐（`PourSource` contentId=salt 满 1 s）才解锁搅拌，**完全不需要点火**；所以原来缺的是撒盐引导，没有 Shicheng 范围外的改动。
3. **C 壁炉长谈**：查清：收音机（Yunfan `Radio`，3 个电台是占位 sfx wav，开机即循环）和 BGM **不是同一首，而且同时在响**（fireside cue + 收音机 + 壁炉 / 蜡烛循环；夜晚曲被 cue 盖住不同时响）。现在 BGM 只由 `fireside` cue（I Know That…）播；新 `LivingRoomAmbience` 按层级路径关键词运行时找声源：壁炉 / 蜡烛 ×0.25（Yunfan 的 `FeedbackPlayer` 每帧改 volume，故 LateUpdate 按当帧值乘、结束精确还原）、收音机静音；找不到只 Warn 一次。**"收音机里第 2 段"我没法确定指哪首**：按 fireside cue 那首处理，若你指电台 / 别的曲子请告诉我。
4. **C3**：谈话前就开着的收音机，谈话后继续静音，直到玩家关了再开；玩家谈话后自己打开 → `StoryBgmController.ExternalMusic`，BGM 约 1 s 淡出（静音继续走），关掉后淡回。测试：谈话段 / 谈话后 / 开关收音机各状态下同时发声的音乐源 ≤ 1。**待云帆**：回传收音机 / 壁炉 / 蜡烛 AudioSource 的完整路径（现用 `FireLoop|EmberLoop|Fireplace`、`Candle`、`Radio` 关键词猜，字段在 `LivingRoomAmbience` 上可改），以及 `radio:on/off`（现在靠 `isPlaying` 判断，没有也能用）。
5. **D 坐 / 躺**：代码逐处读过：每处 `pose sit/lie` 都会执行到，`NpcSeatController` 在有 SeatPoint 时被调用，Animator 有 Sit/Lie 触发器与 StandToSit/LieDown 等状态；唯一会"绕过坐下"的代码是走到位兜底（`walkTimeout` 15 s 后离站位 > 2.5 m 就站着不坐，原来只有 Console 警告，现在也进 StoryLog）。**点位原因**（只报告，没改场景）：①午餐 / Day 1 茶 `Seat_Lunch_Kuri`：seat (4.76,0,-4.83) 对 Yunfan R2 椅心 (4.75,0,-4.25) 偏南 0.58 m、approach (4.76,0,-4.53) 落在拉出的椅位上——**R2 要求的"往北 0.3 m 重摆"还没做**；②壁炉 `Seat_Sofa`：绑定 / 朝向 / x 与 R2 沙发一致，approach (-4.45,0,-2.54) 在沙发前沿、茶几未参与烘焙，**是否在 NavMesh 上离线查不了**；③Day 2 下午书房休息（`free_time pose=sit at=study_room`、reactions 的 `pose sit at=study_room`）：**没有任何 SeatPoint 绑 `study_room`**，只走普通姿势；④观星 `Seat_Stargaze`：approach = seat = (17.27,0,0.10)，y=0（Q3 已报）。请带上 Console 里 `[Pose]` / `[Seat] … not reached` 几行给我，就能定位到具体哪一处。
6. **E 保险箱**：Yunfan `Keypad` 发 `task_done:safe_opened`（与剧本一致，一次性但 `seen.*` 已锁存）；`Reveal` 5 s 后另发 `anomaly:conspiracy_revealed`（剧本不用）。整串（"She's back…"心声 / 她从墓地回来）只存在于 **Day 2 夜**（`d2_investigate` → `d2_return`，`once`，要 `d2.left`），而 `d2_return` 要先 `d2.note_read`：它等 `clue:safe_note`，Yunfan 只在**放大镜读到地图小字**时发（`task_done:read_map` 的附带信号，不是开保险箱）——打开保险箱但没用放大镜读小字，整夜卡住。已改：`clue:safe_note` 或 `task_done:read_map` 都算，提示后再等 90 s 无论如何继续（`R2StoryTests`）。**Day 3 晚上书房没有任何任务监听保险箱**（`d3_*` 无此步），若你确实是在 Day 3 开的保险箱，请告诉我你是怎么到 Day 3 的（跳天？），信号名没有不一致。
7. **F 书房 / 地下室曲**：原因：`investigation`（书房）只在 Day 2 `fireside:end → task_done:d2_investigate` 间有；`basement_explore` 只在 `story:finale_enter` 后；`basement` cue 无 clip；唱片机 cue 无 clip（云帆的 Gramophone 还没放曲）→ Day 3 晚上两处都不会响。新 `ZoneBgm`：进 `basement` 区域任何一天播 Double Back（priority 35：高于危险茶、低于追逐 / Finale），进 `study` 区域播 Sleep（15；唱片机在放时让位），出区域按原优先级恢复；clip 取现有 cue 的，场景不用改。**前提**：`basement`、`study` 两个 StoryZone 已摆放并 Confirm，`basement_explore` / `investigation` 已绑 clip。测试 `R2MusicTests`（含"地下室进入在任意天数都触发 cue"）。
8. 文档：Music.md §9、Day2_BeatSheet（收菜 / 做饭台词）；新文件 `LivingRoomAmbience`（Core + Runtime）、`R2MusicTests`（15）、`R2StoryTests`（3）。

**R2 补充 · E 保险箱后的顺序（2026-11-25，覆盖上面第 6 条的"修法"）**：开保险箱后 6 s 内没读到小字 → 玩家心声 `L_d2_hint_magnifier`（"The print on this is tiny… maybe the magnifying glass on the desk would help."，仅字幕，待审英文）；玩家用放大镜读完（`clue:safe_note` 或 `task_done:read_map`）→ 同一刻 `sfx:front_door`（她开始往回走，同时结束书房潜行曲）→ 三件事（head / one / two / three）→ 心声 `L_d2_think_back`（文字改为 "She's back. I'd better not let her find me."，id 不变）→ `d2.note_read` → `d2_return`（不再重复开门声和那句心声，直接开始回场路线）。一直没读：提示后再等 120 s 也照常继续（跳过三件事）。旧 `L_d2_hint_note` 禁用（只留 csv 行）。EditMode 749 过 / 8 败＝同基线；`R2StoryTests` 校验了这个顺序。

## S · P0 坐躺回归 / 书房地下室区域与心声 / 音乐优先级 / Day 3 发呆（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 761 过 / 8 败＝同基线 8 败（+12 新测试）；全部未实机）

### A · 所有坐下 / 躺下失效（P0）

1. **排查过的提交**（N2 = `9d4a990` 之后，`git log/diff` 只读）：`e660a8e`（P3：NPCMotor 门口路点、NpcDoorGate、NpcActor `IsClose` 一行）、`5393bb8`（NpcActor 去掉 DuckForVoice 一行）、`7880a02`（Q3/Q4/R2：NpcSeatController 只加日志与座位高度兜底、SeatPoint `Explain`、NpcActor.Body 日志、FreeTime `via=`）、`f69130d` / `a782044` / `5308538`（只动场景点位 / 地下室区域）、Yunfan `27e0f5b`（室内重建：Chair_Kuri / Chair_Player / Sofa_Fireplace 预制体、House_NavMesh 重烘）。`NPC_Locomotion.controller` 在 N2 之后**没有再被改过**；离线解析控制器：StandToSit / SitToStand / LieDown（速度 -1）/ LieUp / Sit / Lie 六个状态和 Sit / Lie / Stand 触发器都在、clip 都能找到。N1 的 Warp 白名单只记录、不拦截（`NpcTeleport.Report` 违规也照样执行），挡不了 MatchTarget。换装（`NpcOutfit.Swap`）会把控制器拷给新模型、`NPCMotor.RebindAnimator`、`NpcActor.RebindModel`，座位代码每次都读 `motor.animator`，**换装本身不是根因**。
2. **根因（断点 = 第 0 步）**：`NpcSeatController` 是 N2 的 Create Seat Points 序列化在 Shicheng_NPC 的 NPC 上的，它在 `Awake` 里缓存 `actor = GetComponent<NpcActor>()`；但 **NpcActor 是运行时才加的**（`FarmNpcContent.Bind`：菜单流程在 `sceneLoaded` 里调、直接 Play 时 `SandboxAutoDirector` 等 3 帧后调），都晚于场景的 Awake → `actor` 永远是 null → `Enter` 第一行 `actor == null` 直接拒绝（日志 `[Seat] sit refused: … actor False`），PoseRoutine 结束、她站着继续下一步。所以午餐、沙发、观星、Day 2 每一处有 SeatPoint 的坐 / 躺都失效；没有 SeatPoint 的普通姿势（书房 `study_room`）不受影响。`NpcActor.UseSeat` 用 `TryGetComponent` 拿到的正是这个场景组件，所以运行时也不会再新建一个好的。
3. **修复**：`NpcSeatController` 改为懒解析（`Actor` / `Motor` / `Animator` 属性 + `EnsureRefs()`，每个入口都补），`NpcActor.UseSeat` 每次先 `seats.Bind(this, motor)`；`Play()` 每帧重读 `motor.animator`，换装发生在坐下动画中途也跟到新 Animator（原来拿的是旧的、已销毁的 Animator → 协程抛异常、座位状态永远 Busy）。换装拷贝抽成 `NpcOutfit.CopyAnimatorSetup`。纯逻辑 `SeatChecks.EntryProblem`（Core/SeatLogic.cs）给出拒绝原因。
4. **全链路日志**（编辑器 / 开发构建）：`[Story] … pose sit at=X: seat sequence / plain pose`（PoseStep，已有）→ `[Pose] SetPose … accepted / refused（无 motor / 无 Sit 触发器）/ already` → `[Pose] sit at 'X': seat 'Seat_…' -> NpcSeatController.SitAt`（或 plain pose + 原因）→ `[Seat] step 0 ok/FAIL`（SeatPoint 是否解析到、Animator / 控制器名）→ `step 1`（站位来源、离 approach 多远、要走多远）→ `step 2`（走路结束状态、离站位距离；`FAIL` = 被别的命令打断 / 没走到）→ `step 3`（到位、锁身体）→ `step 4`（播哪个状态、能否播）→ `<状态>: state switch ok after x s` 或 `FAIL the state never became current` → `step 5 FAIL`（动画被打断）→ `step 6 ok: seated, loop 'Sit' (in state: True)`。
5. **测试**：离线 `S_P0FixTests.SeatEntryNamesTheMissingBody`；Unity 内 EditMode（离线只编译、不跑）`Scripts/Editor/Tests/SeatBindingTests.cs` 4 个：座位组件先于 NpcActor 加上仍能找到它、`Bind`、**换装后 Animator 与控制器是新的且座位引用仍有效**、控制器仍有六个姿势状态 / 三个触发器且都有 clip。
6. **菜单** `FarmSide/Tools/Validate/Validate Seat Points`（`Scripts/Editor/SeatPointsValidate.cs`，只报告不改）：每个 SeatPoint 一行：approach 到 NavMesh 的距离（≤0.35 ok / ≤2.5 偏离 / 无）、从 `kitchen_stove` 和 `WakeSpawn` 到站位的 `CalculatePath` 状态与长度、站位是否落在椅子拉出 `pullDistance` 后的 NavMeshObstacle 盒内（按 NpcChair 运行时的建法：renderer 包围盒 + 0.25 m 代理半径）。要先打开 Shicheng_NPC 和带 NavMesh 的场景（Open All Scenes）。**点位离线读到的现状（只报告）**：Seat_Lunch_Kuri approach (5.72,0,-4.82) → seat (4.76,0,-4.83)，相距 0.96 m（N2 设计约 0.3 m，坐下时 MatchTarget 会拖动约 1 m）；Seat_Sofa approach (-4.99,0,-1.99) → seat (-4.15,0,-2.54)，相距 1.0 m；Seat_Stargaze approach (17.27,1.26,-1.21) / seat (17.28,1.26,-0.38)（Q3 报的 y=0 已被你改成 1.26）。是否在 NavMesh 上 / 是否被椅子挖掉，请跑一次菜单看表。

### B · 书房 / 地下室区域、心声、BGM

1. **StoryZones（离线解析 Shicheng_NPC）**：`study` 已 Confirm，盒 (5.03,0,2.92) 4.7×3×5.7；`basement` 已 Confirm，两个盒 (4.24,-2.8,-3.03) 5.6×2.8×6 + (2.0,-2.8,2.25) 1×2.8×4.7（楼梯）；`bedroom` 已 Confirm，(-4.6,0,2.96) 5.4×3×5.7；另有 `farmhouse` 16×10×12、`estate` 55×20×46。**没有一个是原点 1×1×1 的默认值，不需要你手摆**；只是地下室盒是否盖住整个地窖离线无法对照，进去时看 Console 有没有 `enter:basement`。
2. **`enter:study` 链路**：NpcDirector `TrackZones`（头位置、0.3 s 去抖）→ `enter:study`。①**被挡在外时的心声**：断点在 `StudyEntryBlocker` 只在 `d2.study_blocked`（Day 2 壁炉那段）才说话，Day 1 和 Day 2 白天被挡从来没有心声；②**书房 BGM** `zone_study`（Sleep，开始延迟 0.6 s）：Day 1 / Day 2 晚上之前书房是封的，头一进区域 0.3 s 去抖后就被 eject 淡出带走，`exit:study` 取消了还在等的 0.6 s 开始 → 这两天**按设计**放不出来；Day 2 夜里调查期间 `investigation` cue 本来就在放同一首；Day 3+ 进书房时 `StudyGramophoneTrigger` 先发 `study_gramophone:play`，`zone_study` 让位给唱片机（R2 设计）→ 所以书房 BGM 实际上只在"书房开放且唱片机不放"时出现。若你希望 Day 3 进书房也放 Sleep 而不是唱片机，告诉我；③**地下室 BGM** `zone_basement`（Double Back，优先级 35，Story 层）：链路代码完整（任何天、任何时刻；只会被追逐 40/45、Finale 50+ 或独占锁＝观星曲 / Ending B 盖住），离线找不到断点；现在每次切换 / 被拒都有 `[BGM]` 日志，进地下室没响请把那几行给我。
3. **书房规则（已实现）**：Day 1、Day 2（拿钥匙 / 开保险箱之前）封书房、身体被盒子挡住；**每次被挡都出玩家心声**（贴到盒子 ≤0.45 m，或在 1.2 m 内还往里走；被 eject 也算），冷却 8 s（`StudyGate.ThoughtCooldown`）；壁炉那段仍说原来的 `P_d2_study_blocked`，其余时候新句 `P_study_blocked`："It's her study… I shouldn't just walk in."（lines.csv 已加，**无 TTS**，audio 列空）。纯逻辑在 `StudyGate`（`BlockedThought` / `IsBlockedPush` / `ShouldThink`）。
4. **Day 3 起书房门上锁——不是 Shicheng 范围**：Day 3+ `StudyGate.IsSealed` 返回 false（Q2 设计，Blocker 不再挡）；门本身是 **Yunfan 的 `KeyLock`**（StudyDoor.prefab，`requiredTool: study_key`，`openEvent: anomaly:study_opened`）：门是 kinematic、抓取关闭，插钥匙开门后 `Release` 永久放开，**没有任何 `TaskTracker.NewDay` / `day_tick` 重新上锁的代码**。所以 Day 2 夜里开过门，Day 3 门一直开着。要"Day 3 起锁上"需要 Yunfan 在 KeyLock / StudyDoor 上加按天重锁（例如订阅 `day_tick:3`）；注意它和现有 Day 3 唱片机彩蛋（进书房才放）冲突，请先定哪个为准。
5. **地下室 BGM 任意天**：`ZoneBgm` 不看天数（R2），本批把它归为"场景专属曲"，夜里也合格；离开后按优先级恢复（夜里白天曲不会回来）。测试 `ZoneEntryStartsItsSceneSongOnAnyDayAndAtNight`（study / basement × Day 1–6 × 白天 / 夜晚）。

### C · 音乐优先级与交叠

1. **"晚上还在放稻香 / 白天曲"的具体原因**：①`farm_work` cue（稻香，Daily 层）的开始信号是 `farm_work:start|tilled:plot_*|sowed:plot_*|fertilized:plot_*|watered:plot_*|harvested:plot_*`，**任何一天、任何时刻**锄地 / 浇水 / 收菜都会把它拉起来（hold 45 s），而任何 cue 都高于"每日音乐"（夜晚曲就是每日音乐的夜晚档）→ 夜里一碰农田就放稻香；②`sheep_care`（Cattails，Day 2 守护曲，Story 层）从 `sheep_care:start` 放到 `task_done:d2_sheep`，羊圈没做完就会一直放进夜里；③Day 1 19:00–21:00 墓地前后的稻香是 Q1 的 sustain（`farm_work:start` → `stargaze:start`），这是你这次第 3 条要的，保留。
2. **实现**：纯逻辑 `MusicPriority`（Core/MusicLogic.cs）：三档 Scene（stargaze / fireside / zone_study / zone_basement / gramophone）> Story（其余 cue）> Daytime（farm_work / sheep_care）；夜晚（沿用 `nightFrom` 19 – `dayFrom` 6）`Eligible` 对 Daytime 一律 false，唯一例外是 Day 1 被 sustain 的稻香（到 `stargaze:start` 为止）。`StoryBgmController`：夜里白天 cue 不能开始；夜晚开始的那一刻正在放的白天 cue 被丢掉（`DropIneligible`，从仲裁表删除，所以夜里、第二天早上都不会"恢复"）；`MusicArbiter.Best(eligible)` 只在合格 cue 里选；观星曲结束后 → 夜晚曲。夜晚曲在白天曲之上、场景曲之下由这条规则自然成立。
3. **交叠**：`SwitchTo` 本来就是新曲淡入与旧曲淡出同时进行（两个声道），不是先静音再起；场景里 `crossfadeSeconds` = 1.5 s，现统一夹到 2–3 s（`MusicPriority.Crossfade`：cue 切换、昼夜 / 室内外切换 2.5 s、进入观星独占曲的淡出淡入）。cue 自己写了 fadeIn / fadeOut（≥0）的仍按它自己的；Ending B 的"0 s 满音量起"不变。
4. **日志**（开发构建）：每次切换一行 `[BGM] switch '旧' -> '新' (原因; tier, layer, priority, day/night, crossfade x s)`；另有 `cue … refused: a daytime song at night`、`cue … dropped`、`held back: the study gramophone plays`、`reset to the daily music: <原因>（含 scene 'X' unloaded / death）`。
5. **测试**：`DaytimeSongsAreNotEligibleAtNight`、`Day1DaoxiangLastsUntilTheStargazingStarts`（13:00 开始 → 19:00 入夜不断 → 墓地盖住后回来 → `stargaze:start` 交接 → 观星曲后是夜晚曲）、`SwitchesCrossfadeTwoToThreeSeconds`。

### D · Day 3 起她发呆

1. **查过**：`mode.free` = `StoryMode.Compute`（day ≥ 3）在 Day 3 为真；`DailyPlanner` 在 `ChooseRoutine` 里启动（`routineEnabled` 默认 true）；`d2_return` 在 `day >= 3` 后结束；日程点位：activities.csv / NpcStatsConfig 用到的 9 个点（cemetery、dining_table、farm_field、fireplace、kitchen_stove、living_room、sheep_pen、stargazing_kuri、study_room）在 Shicheng_NPC 里都有 NPCPoint + 已 Confirm 的 StoryPointPlacement（是否在 NavMesh 0.25 m 内离线查不了，缺的话 Console 有 `Routine skipped '<id>'`）。
2. **占着身体的元凶（代码确认）**：Day 3 醒来第一个是 `react_good_morning`（reaction、interrupt=story）：`goto bedroom_door` → `seek player`；seek 走不到玩家 15 s 后进入"原地等玩家走过来"，**这个等待没有任何出口**，reaction 一直占着身体，日常永远轮不到 → 她站在卧室门口不动，直到玩家走到 3 m 内。`react_good_night` 同样问题（夜里会一直不去睡）。
3. **第二个隐患**：`Director.StartTaskById` / 调试 `Jump To Task` 启动任何 `priority=routine` 的任务时把 `RoutineProvider` 置 null，**之后再也不恢复** → 调试跳过一次 routine 任务（如 d2_spotted / d2_goodnight_soft / routine_invite_*）后，整局包括 Day 3 都不会再有日常。另：用 debugStart 进的会话本来就关日常（面板 "Routine" 开关），这是原设计。
4. **修复**：seek 新增 `wait=<秒>`（等够就放弃、任务继续；不写 = 旧行为），`react_good_morning` / `react_good_night` 改为 `seek player wait=20`；Director 改为"暂存"provider，手动启动的 routine 任务结束（完成 / 中止 / 被替换）即恢复（`RoutineProviderParked`）。新增 `[Routine]` 开发日志：每当"她为什么（不）在日常"变化时一行（非自由模式 / 日常被关 / provider 暂存 / 被 hold 多少秒 / 哪个 story 或 reaction 任务占着身体及其等待原因 / 没事可做 / 当前活动），纯逻辑 `RoutineGate.Why`（Core/DailyRoutine.cs）。
5. **测试**：`AHandStartedRoutineTaskGivesTheDailyRoutineBack`、`SeekWaitGivesUpOnAnUnreachablePlayer`（有 wait= 20 s 内结束；无 wait= 120 s 仍在等）、`GoodMorningAndGoodNightCapTheirWait`（读真实 reactions.story）、`Day3IsFreeModeAndThePlannerPicksAnActivity`（真实 activities.csv，8:30 / 10 / 15 / 19 点都有活动）、`RoutineGateSaysWhoHoldsHer`。

### 文件 / 手动步骤

- 改：`Scripts/NPC/NpcSeatController.cs`、`Story/Runtime/{NpcActor.Body,NpcOutfit,StoryBgmController,StudyEntryBlocker,NpcDirector}.cs`、`Story/Core/{SeatLogic,StudyGate,MusicLogic,Director,FreeTime,StoryParser,DailyRoutine}.cs`、`Story/Data/reactions.story`、`Story/Data/lines.csv`（+1 行）。新：`Scripts/Editor/SeatPointsValidate.cs`、`Scripts/Editor/Tests/SeatBindingTests.cs`、`Story/Tests/EditMode/S_P0FixTests.cs`（三个新 .cs 的 .meta 由 Unity 打开时生成）。没动场景 / 预制体 / 队友目录 / git 状态；`Docs/Systems/StorySystem.md` 未改（只许 grep），seek 的 `wait=` 只写在代码注释和这里，需要时请让我补进命令表。
- **★手动（Unity）**：①Test Runner 跑 EditMode `SeatBindingTests`；②`Validate Seat Points` 看表；③Play：午餐 / 沙发 / 观星各坐躺一次，Console 应看到 `[Seat] step 0 ok … step 6 ok`，若断在某步把那几行发我；④Day 1 / Day 2 白天推书房门：每 8 s 最多一次心声；⑤夜里浇水 / 锄地：不再出稻香，`[BGM] cue 'farm_work' … refused`；Day 1 稻香到观星那一刻才交叉淡出；⑥进地下室任意天有 Double Back；⑦Day 3 醒来：`[Routine]` 日志从 `reaction 'react_good_morning' holds her` 变成 `routine: 'daily:…'`，玩家躲着不见她时最多约 35 s（15 s 寻找 + 20 s 等）后她去做事。

## U · 字幕俯仰 / 她看到钥匙 / 结局 B 一句 Forever / 观星高潮 / Debug 跳转同步时间（2026-11-25；未开 Unity；离线 6 程序集 0 错；EditMode 768 过 / 8 败＝同基线 8 败（+6 新测试）；全部未实机）

### A · NPC 字幕上下俯仰

- `NpcSubtitleAnchor` 新增 `tiltToHead`（默认开）/ `maxPitchUp` / `maxPitchDown`（各 25°）/ `pitchFollowSpeed`（6）。俯仰角 = 字幕到玩家头显的仰角（头在字幕上方 → 字幕脸朝上），夹在 [-maxDown, +maxUp]，指数平滑；每句开头 `Place()` 直接取值（不从上一句晃过来）。水平朝向（LockPerSentence / FollowAround）不变，只在其上叠俯仰；天空字幕（观星）不用；玩家心声 `PlayerVoiceSubtitle` 没动。
- 字幕字母沿倾斜的画布往下掉，`FloorOverride` 乘 `1/cos(俯仰)`，仍落到地面。纯数学 `Core/SubtitleTilt.cs`（`Elevation / Smooth / Rotation / FallCompensation`），测试 `SubtitleTiltTests`（1 个）。

### B · 她看到玩家拿着钥匙（仅自由模式）

- 纯逻辑 `Core/KeyWatch.cs`（`KeyWatchSettings` 在 NpcStatsConfig > settings > keyWatch；状态机 `KeyWatch`；规则 `KeyWatchRules`）+ `Runtime/KeyWatchCoordinator.cs`（`NpcDirector.KeyWatch`）+ `kuri_social.story` 的 `d3_key_hold`（占住 Story 层，`keywatch:done` 结束）。
- 触发：Day 3 起正式自由模式（`StatPhase.Free`），Farm Life / Sandbox（`Settled`，`allowSettled`）；不在追逐 / 危险茶 / Chase 1 循环 / `MainLineLogic.Blocked`（结局 B 完成、Finale）/ 结局 B 生活；她看得见玩家且 `held.<id>` 为真持续 `noticeSeconds`（0.8 s）。钥匙列表 `keyItems` = study_key、gate_key（old_door_key 没加）。进行中的 find / check / stalk 会让位（`SocialCoordinator.Yield`）。
- 分档（Control）：<40 询问并留在 2.2 m 内；40–69 明确要求、跟到 1.5 m；≥70 近距离 1.1 m，距离 > 3 m 时慢跑追。会话中 Control 升高则补说一次"要求"；档位不回落。
- 不放：每 `escalateSeconds`（20 s，她说话时不计）升一级（`maxLevel` 3）：suspicion +`suspicionPerLevel`（5）、一句更重的 `L_d3_key_press`，每升一级她也站得更近（`tightenPerLevel`，不小于 `minDistance`）。封顶后只是留在附近，**不锁玩家移动 / 视角**。
- 放下（item_drop → `held` 变假）：说一句 `L_d3_key_release` 再恢复日常；`cooldownSeconds`（20 s）内不再触发。她还没开口玩家就放下：静默结束。走不到玩家 45 s：放弃。
- 新台词 4 句（英文，tone，pending，lines.csv 音频列空）：`L_d3_key_ask` / `_demand` / `_press` / `_release`（id 带 `L_d3_` 前缀：`D3DSocialTests` 要求 kuri_social.story 的台词都以它开头）。新信号 `keywatch:done`（SignalCatalog 已登记并重新导出 SignalCatalog.md）。
- 测试 `KeyWatchTests`（3 个）：何时触发 / 何时升级 / 何时解除。

### C · 结局 B 加一句 Forever.

- `ending_b.story` 声明 `L_endb_forever`（"[joy]Forever."，tone：soft and slow, a smile with quiet pressure underneath）+ lines.csv 一行（pending）。`MenuSceneFlow.Endings.cs`：`L_endb_welcome_3` 播完 → `Realtime(1 s)` → `SayLine(L_endb_forever)` → 之后原有的封门 / 黑场 / 标题 / Credits，一行没动。它插在 `PlanSealing` 之前，所以 P1 的歌曲时间线（`EndingBPacing`）把这几秒当作"现在"来算；只会压缩已有的等待（封门间隔、封门停留、黑场心跳段），歌曲 / firstVocal 同步 / Credits 不变。总时长增加 ≈ 1 s 停顿 + 这句的字幕时长（无音频时按估计 ≈ 1–1.5 s；有语音后 = 语音长度）。

### D · 观星高潮：星空为你闪耀

- 纯逻辑 `Core/StargazeClimax.cs`：`StargazeClimaxSettings`（C# 默认值）/ `StargazeClimaxCurve`（smoothstep 上升 → 高潮帧闪 → 回落 → 缓降 → 回退曲线 / 涟漪延迟 / 流星时间）/ `StargazeClimaxTimeline`（状态机）/ `DialogueGate`。运行时 `Scripts/Comfort/StargazeClimaxRig.cs`（由 `StargazeTwinkle` 持有）+ 可选资产 `StargazeClimaxConfig`（`Resources/StargazeClimaxConfig`，只放两个采样点和调过的数）。
- 默认：`peakBoost` 2、`flashBoost` 3、`flashSeconds` 0.4、`settleSeconds` 20、落到 `settleBoost` 1.2、`maxBoost` 3.5（HDR 上限）；`riseStartSample` / `climaxSample` = -1（未设置）；运行时秒数 = 采样 / `clip.frequency`，没有写死的秒。
- 取数：`stargaze:start` 后每帧读 `StoryBgmController` 的观星独占曲（锁 `stargaze_song`）的 `timeSamples`。上升段 smoothstep 1 → 2；第一次 `timeSamples ≥ climaxSample` 的那一帧冲到 3 并 0.4 s 内回到 2，每个观星只一次（时间单调不回退）；之后 2 → 1.2（20 s），保持到 `stargaze:end`（原 1 s 淡出）。暂停 / 失焦：dt = 0、曲子不动，恢复后继续。**这条曲线替代 S6 的常量 1.8**（`StargazeTwinkle.stargazeStarBoost` 只在 `enabled` 关掉时用）。
- 涟漪 `rippleSeconds`（3，0 = 关）：星的延迟 = 3 s × 离天顶角度 / 90°。着色器只有全局 `_Fade`、顶点色不能超过 1，所以全局 `_Fade` 带最亮那颗的值，各星颜色按 `g_i / g_max` 往下缩；天空拉平后不再写粒子。
- 附加（配置里各有开关）：天空曝光 +15%（`skyExposure` / `skyExposureGain`，在 SkyController 之后乘；项目里没有单独的银河物体，所以只有程序天空曝光）；高潮后 10 s 内 3–5 颗慢流星（5 个 TrailRenderer 池、不带光源、`Sprites/Default` 材质、绝不进入视线正前方 30° 内——出生时检查整条路径，每帧再按夹角淡出）；高潮前后各 8 s（歌曲时间）NPC 台词被 `DialogueGate` 门控：`SayStep` 在门关着时**延后**（不跳过、不改脚本），门开才开口，最多等 40 s。
- 回退：缺 clip / 观星曲没在播 / 采样未设置 / 采样属于别的 clip → 从 `stargaze:start` 起 60 s 缓升到 `peakBoost`，无闪烁，Warn 一次（日志 `[StargazeClimax]`），不报错。`bindGraceSeconds`（6 s）内先等歌曲起播。
- 还原：`stargaze:end`、`sleep:start`、`player_awake`、300 s 保险、StarField 被销毁（重载）、Debug 跳转都会走 `Restore`：星点颜色、天空曝光、台词门、流星全部复位。舒适度：全局只有高潮那一次瞬间跳变（≤ 1 次，远低于 3 次 / s），其余全是平滑；只改亮度和大小，不动相机。
- 编辑器：Song Cue Marker 加两个按钮"Set as stargaze rise start / climax"，写回 `StargazeClimaxConfig`（第一次按会在 `Assets/Shicheng/Story/Resources/` 创建资产并记下 clip）。
- 测试 `StargazeClimaxTests`（1 个）：采样序列 → 上升段单调、高潮帧闪一次、回到 peakBoost、之后不低于 settleBoost；涟漪延迟；静音窗口；回退；暂停不重复闪。

### E · Story Debug Panel 跳转同步时间

- `Core/StoryNodeTime.cs`：每个节点的开始时间按 ①任务自己第一个设置时间的步骤（`clock jump H` 或 `free_time ... from=H`，DSL 里仅有的两种）②`when` 里的 `hour >= / >` 门槛 ③兜底表（Day 1 / 2 / 3+，见任务单）④不在表里的取同文件上一节点的开始时间。Day：day1 = 1、day2 = 2、d3_* / ending_b = 3（只升不降）；时钟模式 Day 1–2 Fixed、Day 3+ Flow；`kuri_social.story` 的任务是身体占位，不改时间。
- `NpcDirector.JumpToNode`（调试面板 / `StoryDebugController.JumpTo` 现在走它）：先停她的话、玩家心声、find / key-watch、观星 / 锚点、所有任务（锁和流动窗口随任务清掉）→ 写黑板 `day`、`GameClock.JumpTo(hour, 0)`、时钟模式（`Days.Resync` + state 不模拟跳过的小时）→ `Director.JumpToTask` → 衣服阶段 `SyncToStageNow`、日常 `Daily.Reset`、音乐 `StoryBgmController.ReevaluateAfterJump`（夜 > 室外 > 室内，不等 settle）。天空 / 光照每帧自己跟时钟。JumpTo 触发的那一次 `OnHourPassed` 在 NpcDirector 里被屏蔽（不自动存档、不记日程、不数 08:00）。
- 面板：下拉里每项前缀 "Day N hh:mm"，Jump 按钮旁显示 "→ Day N hh:mm · fixed/flow"。
- 测试 `JumpTimeTests`（1 个）。

### 文件 / 手动步骤

- 新：`Story/Core/{SubtitleTilt,KeyWatch,StargazeClimax,StoryNodeTime}.cs`、`Story/Runtime/KeyWatchCoordinator.cs`、`Scripts/Comfort/{StargazeClimaxRig,StargazeClimaxConfig}.cs`、Tests `{SubtitleTilt,KeyWatch,StargazeClimax,JumpTime}Tests.cs`。改：`Scripts/Performance/NpcSubtitleAnchor.cs`、`Scripts/Comfort/StargazeTwinkle.cs`、`Menu/Runtime/MenuSceneFlow.Endings.cs`、`Finale/Editor/SongCueMarkerWindow.cs`、`Story/Core/{NpcState,Steps,SignalCatalog}.cs`、`Story/Runtime/{NpcDirector,SocialCoordinator,StoryBgmController,StoryDebugController}.cs`、`Story/Editor/StorySignalPanel.cs`、`Story/Data/Scripts/{ending_b,kuri_social}.story`、`lines.csv`、`Docs/SignalCatalog.md`。
- **★手动（Unity）**：①打开项目让 Unity 给新文件生成 .meta；②Test Runner 跑 EditMode 全部（离线只能跑纯逻辑）；③**D**：`FarmSide/Tools/Debug/Song Cue Marker` → Song 选观星曲（Day 1 观星 cue 的 clip）→ 听到上升段起点点"Set as stargaze rise start"、高潮第一拍点"Set as stargaze climax"（会自动创建 `Resources/StargazeClimaxConfig.asset`）；没做之前走 60 s 缓升回退 + 一条 Warn；④**D**：Day 1 观星实机看：上升是否够慢够明显、闪光是否太亮（`flashBoost` / `maxBoost`）、涟漪、流星；⑤**B**：面板 Held 勾上 study_key，站在她视线里看她走过来 / 追 / 升级 / 放下；提高 Control（Shift+n 或面板）看分档；⑥**A**：站高处（台阶 / 坐下）看字幕是否朝向你、字母落地；⑦**C**：结局 B 听 / 看 Forever. 的停顿，确认标题仍落在首句人声上（日志里的 Ending B song timeline）；⑧**E**：面板 Jump 到各节点看时间 / 天空 / 音乐。

## U2 · 椅子坐下只推一半 / 星空高潮 5 倍版（2026-11-26；未开 Unity；离线 6 程序集 0 错；EditMode 769 过 / 8 败＝同基线 8 败；全部未实机）

- **椅子**：她拉开椅子坐下后，椅子只推回到离原位 `SeatPoint.seatedPullDistance`（默认 0.12 m，不超过 pullDistance，0 = 旧行为全推进去），留出坐的空间；坐着时椅子的 NavMeshObstacle 关掉（只是个道具，玩家碰撞照旧忽略）。起身时先把椅子再拉出到 pullDistance，等她和玩家都让开后完整推回原位（旧逻辑，没动）。对所有 Chair 类座位生效（午餐、Day 1 泡茶都是）。`NpcChair.SlideSeated`、`ChairRest.SeatedOffset`，测试 `ChairRestTests`。
- **星空高潮**（`StargazeClimaxSettings` 默认值）：`peakBoost` 5（从 riseStart 的 1 倍一路升到 climax 的 5 倍；riseStart 就标"她上一句话说完"的那一刻，climax 标最高点）、`flashBoost` 6.5、`flashSeconds` 0.5、之后 `settleSeconds` 24 s 缓降到 1.2、`maxBoost` 8（HDR 上限）。上升曲线 `riseExponent` 1.8：前慢后陡（仍单调）。
- **更震撼**（都在配置里，0 = 关）：星星本体变大 `sizeGrowth` 0.9（峰值时 +90%，光晕出不了面片，所以要靠粒子本身变大）；高峰时偏向暖白金色 `tint` / `tintStrength` 0.35；闪烁速度随亮度 +80%（`twinkleGain`）；涟漪 `rippleSeconds` 3.5，高潮那一闪变成从天顶向地平线扫过去的光环；天空曝光 `skyExposureGain` 0.3（闪的时候再高一点）；流星 5–8 颗、12 s 内、更宽更长的尾（池 8 个，仍不进正前方 30°）。
- 手动：Song Cue Marker 里 rise start 现在应标"她最后一句话结束"处；实机看 5 倍是否过曝（`peakBoost` / `flashBoost` / `maxBoost`、`sizeGrowth` 往下调）。

## U3 · 观星铺垫 / 调试跳转按正式规则 / 墓地曲续到观星 / 换衣服一句（2026-11-26；未开 Unity；EditMode 770 过 / 8 败＝同基线 8 败；全部未实机）

- **星空旧数值冻在资产里**：`StargazeClimaxConfig.asset` 创建时把当时的整套数值（2×、3×、曝光 0.15、流星 3–5……）序列化进去了，之后改 C# 默认值不生效。现在资产只提供两个采样点（`overrideSettings` 默认关），数值走 C# 默认值；想在 Inspector 里调就勾 `overrideSettings`。你的采样点（rise 3042900 / climax 3761730）保留。
- **铺垫**：观星开始到 riseStart 之间是平常夜空，闪烁幅度 / 速度都跟亮度走（速度 = 亮度能量的 4 次方，只有最高点几秒到 5 倍速）；原来的"一开始就强闪烁"在高潮开启时不再用。
- **调试面板跳转**：Sandbox 会话里 story 没有时钟控制权、也不自动接下一个任务，所以跳过去时间不流、任务自己演完就停。现在跳到剧情节点时按正式规则：关 `freeSession`、打开时钟控制（`Clock.ControlClock`）、`AutoRunStory`（后面的任务自动接上：墓地 → 观星 → 晚安 ……）；Day 3+ 节点同时打开日常。
- **墓地曲**：`graves` cue 和稻香一样被"持续"：从 `cemetery_talk:start` 起，不被 `task_done:d1_graves` 结束，一直到 `stargaze:start`（观星曲开始，之前她走到观星点、躺下、等你抬头都是墓地曲）；睡觉 / 醒来会丢掉。
- **台词**：`L_d1_outfit_ask`（d1_graves，换完衣服回到玩家面前、领路之前；英文 + tone，pending）。不叫名字（Sunshine 在墓地才第一次出现）。
- **流星诊断**：开始 / 高潮 / 每颗流星都有 `[StargazeClimax]` 日志；路径选择改成"取最远离视线的那条"，不再因为挑不到干净路径而丢流星（正前方 30° 内仍由逐帧淡出隐藏）。
- 文档：`Docs/Systems/StargazeClimax.md`。

## P2-10 · Day 1 墓地→观星走路台词补充（2026-11-26；未开 Unity、未跑测试；新台词均 pending，无 TTS）
- **估算**：NavMesh 不能离线算；用场景点位直线距离：cemetery→house_rear_right 14.1 m→house_rear_left 17.0 m→stargazing_kuri 12.4 m，共 ≈43.5 m，绕房/障碍按 ×1.2 ≈ 52 m；NPC.prefab walkSpeed 1.206 m/s → 约 43 s（取 45 s，落后等玩家会更长）。要求 ≥ 45/10 ≈ 5 句。
- **机制不变**：3 段 `lead … chat=L_d1_talk_stars_` 共用一个池（每句每次任务只说一次、8–12 s 一句）。池原来只有 `L_d1_talk_stars_night` 1 句；新增 5 句，池共 6。到达观星点那句 `L_d1_stars_lie` 与 `stars_follow` 没动。
- **新台词（英文，待审；day1.story + lines.csv 已加，audio 空）**：
  `L_d1_talk_stars_step` [think] "Mind the roots here. The path's a bit uneven in the dark." ·
  `L_d1_talk_stars_breeze` [shy] "Feel that breeze? It always smells like hay out here at night." ·
  `L_d1_talk_stars_memory` [think] "I fell asleep out here once. My family carried me home." ·
  `L_d1_talk_stars_hope` [shy] "I hope the sky's clear tonight. It's the best part of the farm." ·
  `L_d1_talk_stars_thanks` [joy] "Thank you for listening to me back there, Sunshine."（全池只此一句带 Sunshine）
- 测试 1 个：`P0Day1Tests.GravesToStargazeWalkHasEnoughChatLines`（池 ≥ 45/12 且 ≥5）。tts_export / manifest 未重生成。

## NpcFaceLightGuard · 栗子面部采光护栏（2026-11-26）
- 开工核对：四套 VRM 的 Face/Body `_SKIN` 使用 `VRM10/Universal Render Pipeline/MToon10` 的 `_Color`、`_ShadeColor`、`_EmissionColor`、`_EmissionMap`（原自发光贴图为黑）。URP 17.5 线性色彩，PC/Mobile 主光与附加灯均逐像素并支持阴影，资产附加灯上限均为 4。
- 每 0.5 秒按头部朝向估算 Y，叠加环境 SH、主方向光和附近点光／聚光，灯表每秒刷新。软膝与 0.5 秒指数平滑驱动皮肤材质槽的运行时属性，暗处用底色贴图做微量自发光，换装后重新绑定。
- 取包含栗子身体采样点的最小区域盒，玩家隔门看她时仍按她所在房间的灯光意图处理。无区域及未配置区域为 Auto，`basement` 默认 Off，采样到 Off 时立即恢复原材质属性，k=1。
- 运行 `FarmSide/Tools/Build/NPC/Setup Face Light Guard` 并保存 `Shicheng_NPC`，支持重复运行和 Undo。Play 中 F1 显示 Y、k、模式，`FarmSide/Tools/Debug/Log Face Light` 连续记录 10 秒。
- 头显里对照正午户外、室内转身和夜间的 Y。`FaceLightConfig` 默认区间 [0.35, 1.20]，k 为 [0.65, 1.15]。太亮先降上限，仍过亮再降 kMin。太暗先升下限，再小幅升 `liftStrength` 或 kMax。进地下室核对 Off。
- Y 是单点估算，省略遮挡、局部探针、灯光 Cookie 和后处理。实际 URP 附加灯筛选也会影响观感。区界切换最多等一次采样，皮肤材质槽的属性块可能影响 SRP 合批。
- 4 个程序集离线编译通过，1 个纯逻辑测试通过，覆盖单调、边界、平滑无超调和 Off。Unity 菜单与头显待验证。新台词 pending 清单为空。

## 台词分组导出与归档预览（2026-11-26）
- 分类读 `Assets/Shicheng/Story/Data/TtsGroups.csv`，从上到下取第一条命中的规则。可按台词 ID 前缀、任务 ID 前缀、来源脚本、任务优先级或教学习骤匹配。比如 `d1_stars` 归 `Stargazing`，午餐教做菜的步骤先归 `Teaching`，午餐剧情对话归 `Lunch`。
- Tier 1 有墓地（含 Sora）10 条、观星 20 条、菜单 27 条、午餐 12 条、壁炉长谈 25 条、结局 A 0 条、结局 B 10 条。
- Tier 2 有 Day 3 主线（危险茶、旧门挽留）7 条、追逐战 10 条、终局 0 条。Tier 3 有 Routine 29 条、Reaction 19 条、Social 62 条。Tier 4 教学 61 条。
- `Ungrouped`（53 条）收录未命中规则的台词。`L_d1_chores_done`、`L_d1_dress_better`、`L_d1_dress_clothes`、`L_d1_dress_follow`、`L_d1_dress_found`、`L_d1_dress_light`、`L_d1_echo_found`、`L_d1_echo_light`、`L_d1_echo_plants`、`L_d1_field_done`、`L_d1_field_sun`、`L_d1_free_clover`、`L_d1_free_intro`、`L_d1_free_list`、`L_d1_list_board`、`L_d1_list_help`、`L_d1_plants_talk`、`L_d1_sheep`、`L_d1_sheep_cute`、`L_d1_sheep_oops`、`L_d1_tea_ask`、`L_d1_tea_bring`、`L_d1_tea_home`、`L_d1_tea_honey`、`L_d1_tea_somewhere`、`L_d1_tea_taste`、`L_d1_wake_intro`、`L_d1_wake_morning`、`L_d1_wake_oh`、`L_d1_walk_go`、`L_d2_echo_both`、`L_d2_echo_found`、`L_d2_free_intro_am`、`L_d2_free_intro_pm`、`L_d2_free_list`、`L_d2_harvest_already`、`L_d2_harvest_bag`、`L_d2_harvest_basket`、`L_d2_harvest_first`、`L_d2_harvest_good`、`L_d2_harvest_kitchen`、`L_d2_harvest_later`、`L_d2_harvest_water`、`L_d2_leave_goodnight`、`L_d2_leave_graves`、`L_d2_sheep_call`、`L_d2_sheep_easy`、`L_d2_sheep_fav`、`L_d2_sheep_fetch`、`L_d2_sheep_field`、`L_d2_wake_clothes`、`L_d2_wake_morning`、`L_d2_wake_oh`。
- 台词原文写在 `Assets/Shicheng/Story/Data/lines.csv` 或同目录下 `Scripts/*.story`，新台词用英文、给稳定 ID，可加 tone。`Data/TtsManifest.csv` 当前有 345 条 `locked`、0 条 `pending`。本次未新增台词。
- 在 `FarmSide/Tools/Build/Story` 运行 `Export TTS Script`，从 `Assets/Shicheng/Story/Data/TTS_Export/index.csv` 找目标组，打开 `<tier>_<group>/script.txt`。脚本只含待配音且无现有音频的行，每行 `id|台词`。审过后在外部生成，按 `<id>.wav`、`<id>.mp3` 或 `<id>.ogg` 存入 `Assets/Shicheng/Story/Resources/StoryAudio/`，然后运行 `Sync Generation Status` 锁定。修改锁定行的文本或 tone 时，`Validate All Scripts` 会报错。
- 归档仍待确认。`L_d2_hint_note` 已被 `L_d2_hint_magnifier` 替换，无音频。`L_r_longing` 的旧反应已停用，注释注明留给未来 check-in，有同名 MP3。确认后 `Archive Retired Lines` 将台词行移到 `Data/lines_archive.csv`，专属音频移到 `Resources/StoryAudio/_Archive/<日期>/`。离线编译及两项纯逻辑测试通过，Unity 菜单未实测。

## 按场景导出与 Fetch TTS 分流（2026-11-26）
- 现有 8 个 `.story` 全在 `Assets/Shicheng/Story/Data/Scripts/`，含已迁入的 `reactions.story`。删除 `test_p1.story` 和 13 条仅供该样本使用的台词，另删已被 `L_d2_hint_magnifier` 替换的 `L_d2_hint_note`。`L_r_longing` 保留供未来 check-in。
- `Story/Data/Export/Category/` 已生成 15 个按 `<tier>_<group>` 命名的 TXT，每个开头有台词数、场景、简介。原总表移到 `Export/Legacy/`。分类按 `TtsGroups.csv` 首条匹配，简介可改 `TtsCategoryInfo.csv`。
- Tier 1：墓地 10、观星 20、菜单 27、午餐 12、壁炉长谈 25、结局 A 0、结局 B 10。Tier 2：Day 3 主线 7、追逐战 10、终局 0。Tier 3：Routine 29、Reaction 19、Social 62。Tier 4：Teaching 61。Ungrouped 53。
- 付费音频：打开目标 TXT，送出 `|` 后的提示与台词，按 `<id>.mp3`、`.wav` 或 `.ogg` 存到 `Story/Resources/StoryAudio/<tier>_<group>/`。345 个现有音频和 `.meta` 已按组迁移，播放按同一 ID 查找。
- 免费工具：在 `Tools~/FishTTS/fish_tts.json` 的 `skip_categories` 填 `"1_Stargazing"` 等重点组，或运行 `fish_tts.py --dry-run --skip-category 1_Stargazing`。略过的组仍查缺失、文本或 tone 变更、未锁定音频和重复文件。其余组只生成缺音的 `pending`，保留所有同 ID 已有音频。改完台词先重导出，放入音频后执行 `Sync Generation Status`。
- 删除的 23 个无现行引用音频 ID：`L_d1_graves_glad`、`L_d1_plants_leave`、`L_d1_talk_graves_land`、`L_d1_talk_stars_like`、`L_d2_cook_nudge_serve`、`L_d2_cook_serve`、`L_d2_fire_candle`、`L_d2_fire_cosy`、`L_d2_lunch_while`、`L_d2_radio_better`、`L_d2_talk_honey`、`L_d2_talk_lamb_night`、`L_d2_talk_list`、`L_d2_talk_radio_sleep`、`L_d2_talk_smiled`、`L_d2_talk_snow`、`L_d2_talk_stars`、`L_d2_talk_tea`、`L_d2_talk_winter`、`L_d2_wake_pen`、`L_endb_cellar_3`、`L_endb_cellar_4`、`L_endb_house_3`。
- 离线编译、两项纯逻辑测试、Fetch TTS dry-run 和模拟生成通过。当前 345 条已锁定，缺音、文本变化、重复和 pending 均为 0。本次未新增台词，未调用 TTS API，未在 Unity 实测。

## `@` 人工配音与自动更新（2026-11-26）
- 人工文件名用单字符 `@`，例如 `@L_d1_stars_come.mp3`，放在 `Story/Resources/StoryAudio/1_Stargazing/`。播放优先选择人工版，普通版可并存。
- Unity 拦截移动、重命名或删除 `@` 音频和包含它的目录。归档跳过对应台词和文件。
- Fetch TTS 默认扫描全部分类，补缺少的无前缀普通版。只有 `@` 版时也会补普通版，已有两种文件均保留，无需为人工版设置跳过。
- 改台本后运行 `FarmSide/Tools/Build/Story/Export TTS Script`。它自动重读、重新分类并刷新 `Story/Data/Export/Category/`。规则首条命中，未匹配进 `5_Ungrouped`；日常重导出无需运行 `Export Inline Lines To CSV`。
- 标记为脚本副本的 CSV 行跟随台本的文字和 tone，保留音频路径。台本删去且无引用的副本退出导出。锁定后的文字变更仍会在校验中报告。
- 已离线重导出并核对 345 条。模拟补普通版、重复执行、台本增删改及人工版归档检查通过。未运行 Unity 播放，未调用 TTS API。
