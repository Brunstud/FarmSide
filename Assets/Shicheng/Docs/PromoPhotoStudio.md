# FarmSide 宣传摄影工作室

在 Unity 的 Edit Mode 打开 **FarmSide → Promo Photo Studio**。可以在农场实景构图、摆栗子的姿势和表情，并一次导出原图和 itch.io 版本。整个拍摄流程都在编辑器里完成。

## 加载农场和选择栗子

1. 点击 **Load Farm Scenes**。工具以 Additive 方式打开 `Main`、`Yunfan_Indoor`、`Zijian_Outdoor` 和 `Shicheng_NPC`，并将 `Main` 设为活动场景。已经打开的场景会继续使用当前的编辑内容。
2. 想拍其他关卡时，在 **Game Scene** 里选择 Project 中的场景，再点击 **Open Scene Additively**。相机会拍摄当前加载的场景组合。点击 **Make Active** 可采用所选场景的天空和环境设置。若额外场景的布景出现在画面里，可以在 Hierarchy 中卸载该场景，或改用合适的构图。
3. 点击 **Find Farm Kuri**。也可以把 Hierarchy 中的栗子 `NPC` 拖到 **NPC GameObject**，或选中它后点击 **Use Scene Selection**。窗口会显示识别到的 Animator 和 Humanoid Avatar。只拍环境时可以把角色栏留空。

## 选择动作和表情

1. 在 **Browse Farm Humanoid Clips** 中选择 `Idle`、`Waving` 等动作。若栗子的控制器中有 `Idle`，选中她时会先预览该动作。也可以把 Project 中 FBX 展开后，将动画子资源拖到 **Humanoid Clip**。
2. 拖动 **Normalized Time**。0 是开头，0.5 是中段，1 是末尾。滑块旁显示实际秒数。用 **Play Preview** 浏览动作，用 **Freeze Pose** 停在当前姿势。**Reset Pose** 让副本回到场景角色的原姿势，保留当前表情、上半身覆盖和拍摄位置。
3. 需要「下半身一个动作 + 上半身另一个动作」（例如坐姿挥手）时，在 **Upper Body Override** 中选择 **Upper Body Clip**（或点 **Browse Upper Body Clips**）：
   - **Upper Body Time**：单独调节上半身动作的时间点（0–1）。
   - **Upper Body Weight**：控制上半身动作的覆盖权重（0–1）。
   - **Include Torso (Spine/Chest)**：开启时脊柱/胸腔一起采用上半身动作；若坐姿时腰部偏移，关闭它只覆盖头部与双臂即可。
   - **Clear Upper Body**：清除上半身覆盖，恢复全身使用基础动作。
4. 在 **Expression** 中可快速单选表情。栗子的农场模型包含 **Neutral、Happy、Sad、Angry、Surprised、Relaxed**，也有 **Aa、Ih、Ou、Ee、Oh** 口型和 **Blink、Blink Left、Blink Right**。**Model Default** 或 **Restore Default Expression** 将摄影表情权重清零。换用其他服装模型时，选项会按该模型的实际表情键更新。
5. 在 **Facial Expression Mixer** 中可以独立混合 **Emotion / Mouth / Left Eye / Right Eye**（每项 0–1 权重滑块），并实时刷新 **Camera Preview**（导出的 4K PNG 和 itch.io JPG 与预览完全一致）：
   - **Wink + Smile**：一键设为左眼眨眼（`Blink Left = 1.0`）、右眼睁开（`Blink Right = 0`）、嘴部纯微笑（`Smile (Mouth Only · Joy) = 0.85`）、Emotion 清零，避免全脸 `Happy`（`Fcl_ALL_Joy`）把右眼也眯起来。
   - **Left Eye / Right Eye**：除标准 VRM `Blink Left / Right` 外，在栗子模型上也可切换为单眼弯月笑眼 `Smile Wink Left (Joy_L)` / `Smile Wink Right (Joy_R)`。
   - **Reset All**：清空全部通道权重并恢复模型默认表情。
   - **Expression Presets**：输入名称后点 **Save Preset** 保存当前表情混合配置（仅保存在本地编辑器 `EditorPrefs`，不改动任何项目资产），并可随时 **Load** 或 **Delete**。
6. 需要挪动角色时，用 **Preview NPC Position / Rotation**。**Reset NPC Placement** 回到原模型在场景中的位置。姿势、表情和位置都在工作室的 **Camera Preview** 中查看。

## 摆放相机

如果已经有专门的摄影场景，先用 **Open Scene Additively** 加载它，并保持农场场景加载。将 Hierarchy 里挂有 Camera 组件的对象拖到工作室的 **Scene Camera** 栏，工作室会创建自己的 **Render Camera**，并跟随源相机的位置、旋转、FOV 或正交大小以及近远裁剪面。直接在 Hierarchy 或 Inspector 调整源相机，预览会跟着更新。普通透视和正交构图使用工作室选定的输出比例。清空 **Scene Camera** 后可以从当前构图继续手动微调或重新对齐 Scene View。

1. 在 Scene 视图里浏览场景，找到大致角度。想先定位栗子时，可以在 Hierarchy 选中她，把鼠标移到 Scene 视图并按 `F`。点击 **Create Promo Camera**，或直接点击 **Align Promo Camera to Scene View** 以创建相机并同步角度。之后可随时再次对齐。
2. 在窗口内用 **World Position / Rotation** 微调。**Vertical FOV** 控制透视视野，**Near Clip / Far Clip** 控制最近和最远可见距离。可用 **Select Promo Camera** 选中临时相机。
3. 选 **16:9 Screenshot** 或 **315:250 Cover**。封面使用同一台相机收窄横向视野，预览显示实际封面取景。主图始终是 16:9。改动场景中的灯光或物件后，可以点 **Refresh Camera Preview**。

## 导出两张图

填写 **Shot Name** 后点击 **Capture Both Versions**。默认目录是项目根目录的 `PromoExports/`。**Browse…** 可以改目录，**Open Export Folder** 可定位输出。成功时窗口显示两个文件路径及 JPG 的质量和字节数。

| 拍摄模式 | Master | itch.io 版本 |
| --- | --- | --- |
| Screenshot | 3840 × 2160 PNG · `_Master_4K.png` | 1920 × 1080 JPG · `_itch_1080p.jpg` |
| Cover | 3840 × 2160 PNG · `_Master_4K.png` | 1260 × 1000 JPG · `_itch_1260x1000.jpg` |

两张图均由 Promo Camera 按对应比例渲染。PNG 保存完整的无损 RGB 画面，JPG 使用 sRGB 输出。默认 JPG 目标是 2,500,000 字节，可在 **JPG Limit (bytes)** 中调整。超过目标时，工具逐步降低质量直到成功或到达 **Minimum JPG Quality**。最低质量仍超限时，本次导出报错。重复使用同一拍摄名称时，一对文件使用相同的下一个序号。

## 恢复与排查

- **恢复编辑**。点 **Reset / Restore Preview** 或关闭窗口，临时相机、角色副本、动画和预览纹理会清理。按需卸载这次手动打开的 Additive 场景。加载场景和拍摄都没有保存场景的步骤。
- **找不到栗子**。先检查 `Shicheng_NPC` 已加载，角色处于激活状态，然后从 Hierarchy 选取真正的 `NPC` 或其 VRM 模型子物件。
- **动作不能选或仍像 T-Pose**。展开 FBX 选其中的动画，确认导入设置的 Rig 是 **Humanoid**。试用控制器里的 `Idle`。工具接受骨骼和 Blend Shape 动画。带物件引用或材质等其他曲线的 Clip 会提示改选。
- **表情没变化**。在 **Camera Preview** 中观察面部，靠近一点再切换 **Happy** 或 **Angry**。**Model Default** 是模型初始状态，**Neutral** 是模型提供的表情键。其他服装的可选表情可能不同。
- **Console 提示 `Vrm10Runtime expects runtime behaviour`**。这是 UniVRM 在 Edit Mode 初始化摄影副本表情时发出的提示，副本仍可应用表情。
- **画面太暗或少了效果**。确认 `Main` 是活动场景，检查 URP 后处理开关、灯光和相机位置，再刷新预览。工作室使用项目当前 URP Renderer、灯光、阴影和可用 Volume，并使用 SMAA。活动质量档的渲染比例低于 1 时，URP 会放大到目标尺寸。剧情灯光、运行时天气、服装切换、角色脚底 IK、注视和物理等 Play Mode 效果取决于游戏运行状态。
- **JPG 超限**。可降低 **Minimum JPG Quality** 或提高 **JPG Limit (bytes)**，然后重新拍摄。窗口提示会给出最低质量下的实际大小。
- **窗口显示需要图形设备**。请在有可用显卡的 Unity 编辑器运行。无图形设备的批处理能运行纯逻辑测试，截图需要图形设备。
- **第一次预览或拍摄稍慢**。Unity 会先编译当前视角需要的着色器。导出完成后才会显示两张图的路径。

## 项目接入

FarmSide 使用 Unity 6000.5.6f1、URP 17.5.0、XR Interaction Toolkit 3.5.1 和 UniVRM 0.131.4。正式栗子来自 `NPC.prefab`，模型是 `NPC_Farm.vrm`，运行时 Animator 使用该 VRM 导入的 Humanoid Avatar 和 `NPC_Locomotion.controller`。例如 `Idle` 来自 `X Bot@Idle.fbx` 的 Mixamo Humanoid 动画子资源。

工作室在临时 Preview Scene 中使用同一个 Avatar 和手动推进的 `AnimationClipPlayable`。角色根位置由摄影构图控制。VRM 表情使用模型自身的键和 UniVRM 合成逻辑，作用于摄影副本的网格和材质。摄影相机渲染期间暂时排除原模型的渲染器，随后恢复。工具和 EditMode 测试分别位于只编译给 Editor 的程序集。

在 Test Runner 的 EditMode 页签可以运行 `PromoPhotoStudioTests`。测试覆盖栗子 Idle 的骨骼重定向、表情隔离、双图尺寸、方向、封面裁切、JPG 限制和重复命名。有图形设备时才会运行截图测试。
