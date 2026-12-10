# V0.5 T3 中断接手审计

## 已完成（保留不回退）
- 新增：`Director.Stages.cs`（`SeekToTime`/`EnterStage`）、`StageTimeline.cs`、`StageDependencies.cs`、`StageTimeline.csv`（25 行）、`StageTimelineGenerator.cs`、`NpcDirector.Stages.cs`、`StageDependencies.md`、`ShichengStageTimeline.asset`、`Story/Demo/`（`DemoOptions`+资产+菜单、`DemoStages.cs`、`DemoBedPanel.cs`）与 `StageTimelineTests.cs`（6 测试方法 / 11 用例）。
- 已有修改：`Director.cs`、`Blackboard.cs`、`Steps.cs`、`StorySave.cs`、`CheckpointLibrary.cs`、`NpcDirector.cs`、`SleepController.cs`、`StoryBus.cs`、`StorySignalPanel.cs`、`StoryDebugVrPanel.cs` 等；所有 `EnterStage(` / `SeekToTime(` 调用签名一致，无括号/引号失衡或重复定义。

## 缺失、损坏与待修复
1. `Director.SkipToNextMorning()` 未实现；两套调试面板缺少独立 `Skip Today` 按钮（需支持任意天且不受 `DemoOptions` 影响）。
2. 玩家可见中文违反英文规则：`StageTimeline.csv`（label/worldDeps）、`Director.Stages.cs`（精确/近似）、`NpcDirector.Stages.cs`（点位提示）、两套调试面板需全改英文。
3. `StageTimeline.csv` 中 `d3_new` 的 `taskId` 为空（与生成器 `react_good_morning` 不同步）；`Director.cs` L242 缩进异常。
4. `DemoBedPanel` 按钮为 `Skip to tomorrow` / `×` 且未调 `SkipToNextMorning()`；`StageTimelineTests.cs` 缺 `SkipToNextMorning` 与床面板条件单测。
5. 测试说明：本机无 `.NET SDK` 且沙箱不可访问 Unity 内置编译工具，已做完整静态审查；后续按序补全以上缺项。
