# V0.5 侦察报告 (V05_RECON)

## 1. 源文件哈希校验 (`check_hashes.py`)
- 8 个 `.story` 全部 `SAME`（`menu`, `day1`, `day2`, `kuri_social`, `d3_tea`, `d3_main`, `ending_b`, `reactions`）。

## 2. 台词补丁预演 (`apply_lines_patch.py` dry-run)
- `MISSING: 0`, `MULTIPLE: 0`, `DRIFT: 0`, `APPLIED: 28`, `KEEP: 8`, `SPLIT: 4`, `OPTIONAL_SKIPPED: 4`。
- `MULTI_FACE (5)`: `L_d1_tea_honey` (joy→shy), `L_d1_stars_terrible` (fun→shy), `L_d3_key_release` (neutral→joy), `L_d3_cover_3` (surprised→fun), `L_menu_m14_ending_welcome_1` (surprised→joy)。

## 3. 代码与资源定位
### a. 菜单 (`Menu`)
- `Assets/Shicheng/Menu/Runtime/MenuConfig.cs`: `initialWelcome`, `firstWelcome` (m01-m03, 默认空), `playRevealedWelcome`, `revealedWelcome`, `endingAWelcome` (`DefaultEndingWelcome()`, 含 `M14`/`M15`)。
- `MenuSceneFlow.cs` 调度流程，`MenuKuriPresenter.cs` 播放菜单台词与语音。

### b. 视线与注视 (`Gaze`)
- `Assets/Shicheng/Story/Core/StoryParser.cs:556` (`case "look":`), `Stage.cs:226` (`wait_gaze`), `NpcState.cs:255` (`PlayerGazeProbe` -> `player:look_up`)。
- `StoryPoints.md` 匹配项：`PlayerAnchor_Fireside`, `PlayerAnchor_Stargaze`, `fireplace`, `stargaze_return`, `stargazing`, `stargazing_kuri`, `stargazing_player`（无 `sky`/`radio`/`window`/`bookshelf`）。

### c. 点击交互 (`Click`)
- `Assets/Shicheng/Story/Runtime/KuriClickTarget.cs`: `interactable.selectEntered`（同时支持 ray 与 near/poke）-> `StorySignalLog.RaiseAs(..., "npc:click")` -> `reactions.story` (`react_click`, `react_click_busy`, `d2_fridge_hint`)。

### d. 社交协调器 (`SocialCoordinator`)
- `Assets/Shicheng/Story/Runtime/SocialCoordinator.cs:427-428`: `Control >= 40f` 走 reminder (`L_d3_check_rem_2`)，否则走 request (`L_d3_check_req_1`)；`Control` 阈值 60-79/80-99 触发尾随，100 禁止委托。

### e. 第三天喝茶 (`d3_tea`)
- `Assets/Shicheng/Story/Data/Scripts/d3_tea.story:39,42`: `say L_d3_tea_offer` 后执行 `wait_signal tea:accepted|tea:expired`。

### f. 角色模型与档案 (`Avatars`)
- 路径（注意大小写）：`Assets/Shicheng/Characters/Player.vrm`、`Assets/Shicheng/Characters/Plaxer.vrm`。
- `SunshineRegistry` 与 `Story/Identity` 管理姓名池、前任模型选择与存档数据。

### g. 第三天主线与追逐 (`d3_main / chase`)
- `Assets/Shicheng/Story/Runtime/ChaseShouts.cs:84`: `ChaseShoutRules.Sees(state, director.SeesPlayerRaw)` 控制可见性台词门控。
- `Assets/Shicheng/Story/Data/Scripts/d3_main.story:86`: `warp basement_entrance onlyUnseen=true reason=OldDoorFlash`。

### h. 离线编译与校验
- `python cc.py all`（6 程序集 Roslyn 编译）、`sh rt.sh`（离线 EditMode，基线 8 个原生调用失败）、`FlowLintTests.cs`（6 例）、Unity 菜单 `Validate All Scripts`。

## 4. 风险清单 (5 行)
1. `MULTI_FACE` 5 条台词需在应用补丁时显式确认或处理面部标签变更。
2. `Player.vrm` / `Plaxer.vrm` 首字母大写，跨平台或脚本引用需严格匹配大小写。
3. `StoryPoints.md` 缺少 `sky`/`radio`/`window`/`bookshelf` 点位，相关剧情需依赖已有锚点或补充配置。
4. `d3_tea` 超时秒数（10s vs 30s）未定，切勿在脚本或代码中硬编码。
5. 离线测试无法覆盖 Unity 原生/XR 交互（基线 8 败），涉及场景/Prefab 改动须留给作者在 Unity 验证。
