# 栗子换装系统（O1，2026-11-25）

代码：`Story/Runtime/NpcOutfit.cs`（换模型、遮挡判定）· `NpcActor.Outfit.cs`（手持挂点 / 坐姿 / 离场重绑）· `Story/Core/Outfit.cs`（纯逻辑 + DSL 步骤）· `Scripts/Editor/OutfitSetup.cs`（菜单）。菜单场景的栗子是另一套，不受影响。

## 服装表

| key | VRM（`Characters/`） | 按需加载的 prefab（Setup Outfits 生成） |
|---|---|---|
| `work` | NPC_Farm（NPC.prefab 自带，开局就穿） | `Story/Resources/NpcOutfits/work` |
| `stargazing` | NPC_Stargaze | `…/stargazing` |
| `kitchen` | NPC_Baker | `…/kitchen` |
| `sleepwear` | NPC_Sleepwear | `…/sleepwear` |

VRM 文件不搬家（Menu / NPC 工具按路径找 NPC_Farm）；Resources 里只是引用 VRM 的薄 prefab。内存里只留当前一套：`Resources.LoadAsync` 加载新的 → 换 → 销毁旧模型 → `Resources.UnloadUnusedAssets`（换的那一刻两套并存）。

## 只在两个窗口里换（`CanSwapNow()`）

- **窗口 A**：她在 StoryZone `study` 内，且 `Indoor_Root/House/Study/StudyDoor` 的 `NPCDoorSensor` 为 Closed、没被抓着，且玩家头到她头 / 髋 / 脚三条射线都被挡（`sightMask`；触发器、她自己、玩家 rig、玩家手里的东西不算遮挡）。
- **窗口 B**：`ScreenFader.AnyCovering`（任一 ScreenFader 完全盖住玩家相机）。睡眠闭眼、Tea 死亡、进庄园、结局转场、观星吸附都走 ScreenFader，所以没有另设 `SetScreenBlack`。

都不满足就等，最长 `requestTimeout`（20 s 游戏时间）→ LogWarning（写明卡在哪一条）、保持原服装、剧情继续。门离她 1.6 m 以上、约 2 s 才会关，`outfit` 要放在走到 `study_room` 之后。

## 阶段默认服装（`NpcOutfitSchedule`，只读现有黑板键，最后一条匹配的生效）

| 条件 | 服装 |
|---|---|
| day 1 | work |
| day 1 且 `d1.tea_done` | stargazing |
| day 2 | kitchen |
| day 2 且 `d2.lunch_done`（午餐后即下午休息） | sleepwear |
| day ≥ 3 / Sandbox / Farm Life / Ending B | work |

黑屏时没有待处理的请求、而当前服装与此表不符，就用窗口 B 换成表里的。`sleep:start` 时预加载次日服装；没加载完时 `SleepController` 最多多黑 3 s。场景第一帧与读档（F9）直接按表换，不等窗口。

## API / DSL / 信号

- `NpcOutfit`：`Current`、`Request(key)`（幂等）、`IsReady` / `IsPending`、`CanSwapNow()`、事件 `OutfitChanged(key)`、`SyncToStageNow()`。
- DSL：`outfit <key>`，阻塞到换好 / 超时 / 失败；已穿着立刻过；未知 key 由 StoryValidator 报错。
- 信号：`outfit:changed:<key>`，真的换了才发；不记入 `seen.*`，不进存档。

## 换模型后重绑什么

NPCMotor.animator + RootMotionRelay（`RebindAnimator`）· NPCGaze 的 IK 与眼睛（`Rebind`）· NpcActor 左右手挂点（左手仍是左手，原局部偏移，手里的东西跟着走）· 坐 / 躺状态、离场隐藏的 Renderer · Expression / Blink / LipSync（`AvatarLoader.AvatarChanged`）· NpcEyeGlow（发现 Animator 变了会自己重找）。不动：根对象、NavMeshAgent、点击 Collider、Voice、字幕锚点（都跟根对象走）。

## stargazing 的头发材质（白雾）

NPC_Stargaze 的头饰（`HAIR_05/07/08`，带自发光）有大量零切线顶点（UniGLTF 导入时 `RecalculateTangents` 留下的，HAIR_08 约 460 个，外加 24 个零面积三角形）。MToon10 在 `_NORMALMAP` 开启时会 normalize 切线，部分 GPU/驱动上得到 NaN，Bloom 把它放大成白雾。VRM 文件不改，`Swap` 在 `vrm.Runtime` 建好之后给 stargazing 模型加 `Scripts/NPC/VrmNormalMapStripper`，把这三个材质的 `_NORMALMAP` 关掉、`_BumpMap` 清空（只动运行时的材质副本）。相机的 `Stop NaNs`（Main.unity 里的 `UniversalAdditionalCameraData`）作为兜底也打开了。其他三套服装的头发没有这个问题，不加。

## 剧情接线（O2）

- C01：`day1.story` `d1_graves` 开头 `say L_d1_change` → `goto study_room` → `outfit stargazing`（`goto.failed` 时跳过）→ `approach player` → `lead cemetery`。
- C03：`day2.story` `d2_afternoon` 的 `free_time … outfit=sleepwear`：她**到达**书房后才请求（不阻塞，每次恢复都会再请求一次）；接触发生在她到达之前就不换。
- C02 / C04：只靠上面的阶段表（黑屏窗口 B），脚本里没有 `outfit`。Day 3 起 Routine 不换装；死亡 / 重来 / 读档由阶段表保证。
- 测试：`O2OutfitWiringTests`（脚本里的 outfit 命令与阶段表一致、顺序、free_time 的到达后请求）。

## 工具

`FarmSide/Tools/Build/NPC/Setup Outfits`（只补缺）· `Validate Outfits`（表格）· Play 里 NpcOutfit 右键 `Preview work / stargazing / kitchen / sleepwear`（绕过窗口、不发信号，下次黑屏会换回阶段服装）。测试 `O1OutfitTests`。
