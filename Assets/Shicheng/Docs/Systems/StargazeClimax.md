# 观星高潮：星空为你闪耀（Stargaze Climax）

> Day 1 观星（`d1_stars`）里，星空跟着《First Step》的情绪一起升到最高点，在高潮第一拍炸开，再慢慢落回来。这份文档是效果的创意说明、参数表和调试办法，方便以后回忆「当时为什么这样做」。
> 代码：`Story/Core/StargazeClimax.cs`（曲线 / 时间线 / 台词门，纯逻辑，有测试）· `Scripts/Comfort/StargazeClimaxRig.cs`（渲染）· `StargazeTwinkle.cs`（挂接）· 配置资产 `Story/Resources/StargazeClimaxConfig.asset`（只存两个采样点）。

## 1. 一句话

从她**上一句话说完**的那一刻（`riseStartSample`）起，星星亮度、大小、颜色、闪烁一起**前慢后陡**地从 1 倍推到 **5 倍**（`climaxSample`，歌曲最高点）；最高点那一拍炸一下（6.5 倍），一道光环从头顶天顶扫向地平线；之后 24 秒缓缓落回 1.2 倍，保持到观星结束。

## 2. 时间线

| 阶段 | 歌曲时间 | 星空 |
|---|---|---|
| 铺垫 | 观星开始 → riseStart | **完全是平常的夜空**（不加亮、不加速闪烁），安静地听她说话 |
| 上升 | riseStart → climax | 亮度 1× → 5×，曲线 `t^1.8`（开头几乎看不出，越到顶越陡）；星星本体变大、偏暖白金；闪烁幅度跟着长，闪烁**速度**按亮度的 4 次方长（只有最顶上的几秒才到 5 倍速） |
| 高潮 | climax 第一帧 | 瞬间 6.5×，0.5 s 回到 5×；每颗星按离天顶的角度延迟 0~3.5 s 才闪，形成扫过全天的光环；流星开始 |
| 回落 | climax → +24 s | 5× → 1.2×（smoothstep），闪烁速度很快掉回去；天空曝光同步回落 |
| 保持 | 之后 | 1.2×，观星结束时 1 s 淡出，一切还原 |

高潮前后各 8 秒（歌曲时间）NPC 台词被**门控**：不跳过、不改脚本，只是推迟到门开。

## 3. 创意清单（都在配置里，设 0 / 关即可去掉）

1. **前慢后陡的上升**（`riseExponent` 1.8）：和歌曲的堆叠感同形，不是线性。
2. **星星本体变大**（`sizeGrowth` 0.9）：着色器里光晕出不了面片，只加亮度看不出"变大"，所以直接放大粒子。
3. **暖白金色**（`tint` / `tintStrength`）：越亮越偏金，像一场金色星雨。
4. **闪烁加速**（`twinkleGain` 4 → 5 倍速，`twinkleExponent` 4）：只在最高点几秒达到，之前几乎无感。
5. **天顶→地平线的光环**（`rippleSeconds` 3.5）：每颗星有各自的延迟，高潮那一闪变成一圈扫过全天的波。
6. **天空曝光 +30%**（`skyExposureGain`）：天空底色一起亮，闪的时候再高一点。项目里没有单独的银河物体。
7. **流星雨**（5–8 颗、12 s 内、慢、长尾；池 8 个、无光源、绝不进入视线正前方 30°）。
8. **台词静音窗**（`quietSeconds` 8）：把最大的画面留给音乐。

## 4. 回退与安全

- 缺 clip / 观星曲没在播 / 采样没设 / 采样属于别的 clip：从 `stargaze:start` 起 60 s 缓升到 peak，无闪烁，Warn 一次。
- `stargaze:end`、睡着、醒来、300 s 保险、StarField 被销毁（重载）、Debug 面板跳转：全部还原（星点颜色 / 大小、曝光、台词门、流星）。
- 全局只有高潮那一次瞬间跳变（远低于 3 次 / 秒）；峰值有硬上限 `maxBoost` 8；只改亮度 / 大小 / 颜色，不动相机。

## 5. 怎么调

- **采样点**：`FarmSide/Tools/Debug/Song Cue Marker`，Song 选观星曲，听到「她上一句话说完」点 **Set as stargaze rise start**，听到最高点点 **Set as stargaze climax**。
- **数值**：改 `StargazeClimaxSettings` 的 C# 默认值即可（资产里的 `overrideSettings` 默认关：资产只提供两个采样点，不会再把旧数值冻住）。想在 Inspector 里试数，勾 `overrideSettings` 再改。
- **日志**：开始时 `[StargazeClimax] start: ...` 打印生效的数值和采样点；高潮时打印流星计划；每颗流星一行。没有流星先看这几行。
- **过曝**：先降 `peakBoost` / `flashBoost` / `sizeGrowth`，再降 `skyExposureGain`。
