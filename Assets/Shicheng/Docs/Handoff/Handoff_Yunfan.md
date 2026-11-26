# 给 Yunfan 的对接清单 R3（待扩充）

状态：**草稿，尚未发给 Yunfan**。R2 清单已完成并归档到 [../_Archive/Handoff_R2/Handoff_Yunfan.md](../_Archive/Handoff_R2/Handoff_Yunfan.md)；她的 R2 回传见 [../_Archive/Handoff_R2/Return_R2_Yunfan.md](../_Archive/Handoff_R2/Return_R2_Yunfan.md)。
本文件只放**新增**任务，已完成的不再重复。条目由 Shicheng 陆续补充；发出前再整理成最终版。
回传：复制 Handoff_Return_Template.md，填好命名 **`Return_R3_Yunfan.md`**，放 `Docs/Handoff/`，然后通知 Shicheng。

## A. 新任务

### a) 去掉书房 `Reveal` 里的背景音乐（P0）

- **现象**：Play 时一直有一首循环的背景声，不是八音盒也不是我们放的。来源是 `Indoor_Root/House/Study/Reveal/MusicCalm`（`music_calm`，循环、Play On Awake、2D、音量 0.3），以及同级的 `MusicTense`（`music_tense`，音量 0，也在播）。
- **为什么要去掉**：游戏的背景音乐统一由 Shicheng 这边的音乐系统控制，Day 2 深夜调查有自己的曲子；你的这两首会一开场就响，打开保险箱后还会渐变成 `music_tense`，和我们的音乐叠在一起。
- **做法**：
  1. `MusicCalm`、`MusicTense` 两个 AudioSource 都关掉 Play On Awake，不要让它们响。
  2. **不要只把这两个对象删掉**：`Reveal.cs` 的 `Run()` 里直接用了 `calm.volume`、`tense.volume`，没有判空；对象被删后，打开保险箱时会抛空引用，后面的**灯光闪烁、暗门松动（`KeyLock.Release`）、`anomaly:conspiracy_revealed` 信号**都不会执行。请二选一：
     - 保留这两个 AudioSource，只关 Play On Awake，并把 `Reveal` 的 `musicVolume` 设为 0；或
     - 删掉对象，同时在 `Reveal.cs` 里给 `calm`、`tense` 加判空，渐变那几行跳过。
  3. `Reveal` 的其余行为（灯光闪烁、暗门松动、提示文字、`anomaly:conspiracy_revealed`）**保持不变**。
  4. 重新生成书房 prefab，保存 `Yunfan_Indoor`。
- **验收**：Play 进来时书房没有任何循环背景声；Day 2 深夜打开保险箱后，灯光照常闪烁、暗门照常松动、`[Event] anomaly:conspiracy_revealed` 照常出现，没有 NullReference。
- **回传**：写明用了哪种做法。
- **优先级**：P0
