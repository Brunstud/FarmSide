# FarmSide · V0.3 后半段剧情、长期生活与全游戏音乐控制交接
**状态：用户已授权打包；V0.3 为交接/待实施方案，不代表所有台词逐字终稿。**
**交付关系：本包只包含 V0.3 增量，须与已交 Claude 的 V0.2 五场情感剧情/TTS 包合并。禁止在没有复核工程前覆盖原有 `.story` 或替换 V0.2 内容。**

## 0. 读我：最终确定与未确定的边界
- 上传的 RADWIMPS《夢灯籠》音频长度：**128.36 秒**。这是当前上传文件的时长，不是 Assets 中已核实的运行时 Clip 长度。
- **确定的音乐选择**：田间劳动《稻香》；观星《First Step》；书房 Jessica EP（用户口述 Catch me now，前文核对为 **Catch You Now**，请以 Assets 资源文件为准）；Ending B 黑幕《夢灯籠》。Menu Music 是既有菜单槽，**歌曲具体资源名待工程核查**。
- **最关键的音乐导演决定**：《夢灯籠》从 Ending B 黑幕/衔接段开始只播放一次；FarmSide 大标题与首句歌唱的第一个可听人声同步；音乐跨 Credits、Cellar、黑屏、次日醒来以及 Farm Life 原封不动持续；歌曲的自然尾奏播放完，才恢复日常配乐。**不能因为场景变换、时间流逝、Credits 长度或 Farm Life 已开启而切歌/重播。**
- **标题人声的精确时点尚未定稿**：响度分析只能定位“开头器乐转入歌唱”的参考区间，不能等同于声源分离。请在最终 Assets 音频中**人工听音定位第一个唱出的音节**，记录 PCM 采样索引或精确秒数，运行时用音频 DSP 时基调度标题。图中高亮是候选查找区域，不得作为程序硬编码秒数。
- 尚未选定：普通白天/晚上、墓地、午餐、壁炉、深夜调查、追逐、旧门、重逢、一般 Finale 的具体曲目；也未决定可变 Credits 的最终时长与文字名单。
- 不把《稻香》《夢灯籠》等有版权的原始商业 MP3 放进交接 ZIP；工程 Assets 的正式发行许可另行核实。

## 1. 本轮十三条变更状态
| ID | 状态 | 模块 | 变更决定 | 实现边界 |
|---|---|---|---|---|
| S01 | 已认可 | 危险茶超时借口 | L_d3_tea_sugar -> honey | 不增加取蜂蜜交互；她说完走向刀架，微笑收敛；现有 10 秒和设计 30 秒冲突；建议采用 30 秒但仍待最后确认；计时应在语音完成后开始 |
| S02 | 已认可 | 旧门挽留分级 | Anxiety 演绎；Affection 内容 | 只控制可选后续台词；不得锁玩家视角/移动；阈值配置待试玩，不宣称定值 |
| S03 | 已认可 | Ending B 第二天早晨 | 删除茶和早餐领路 | 晨起两句后进入 Farm Life；必须出现 every day，台词措辞为候选 |
| S04 | 已认可 | 持续 Farm Life | 复用 Day3 Routine | Farm Life 并非无监管的纯恋爱；保留对正门/地下室的温和限制 |
| S05 | 已认可 | 社交脚本命名 | d3_social.story -> kuri_social.story（规划） | 迁移加载路径和引用；保持任务 ID 的兼容，慎重评估迁移时机 |
| S06 | 已替换 | 全局BGM槽位 | 取消微粒度 M01-M20 | 大多数日常动作不单独选曲；首日/次日/第三天/ending B 统一管理 |
| S07 | 已确定曲目 | 田间劳动 | 周杰伦《稻香》 | 由农田教学/开始劳动的稳定事件启动，离开工作段时交回日常BGM；不能每次锄地都重新播放 |
| S08 | 已确定曲目 | 第一天观星 | Hans Zimmer《First Step》 | 需沿用 V0.2 的细致音乐与台词同步；不在本包重写 |
| S09 | 已确定曲目 | 书房唱片机 | 杰西卡《Catch You Now》（用户口述 Catch me now，按 Assets 实际核实） | 不是所有调查阶段都循环这首，避免过早通过音乐提示秘密位置；版权须确认 |
| S10 | 已确定曲目 | Ending B 黑幕全曲 | RADWIMPS《夢灯籠》 | 整曲播放完为最高音乐优先级；跨 Credits/地下室/睡醒/Farm Life 不重启/切歌 |
| S11 | 资源待核对 | 主菜单 | Menu Music | 未提供当前菜单音乐资源路径/曲名，Claude 在 Assets 查找，不擅自替换 |
| S12 | 待选曲 | 其余BGM | B02/B04/B05/B07/B08/B09/B10/B11/B12/B13 | 用户后续提供音源后再做细化；B13 Finale 保留现有控制器 |
| S13 | 强制约束 | 版权与分发 | 现成商业歌曲仅为指定/占位素材 | 正式公开发行通常要取得录音和作品许可；可用授权/原创替代，逻辑不依赖某首商业音源 |

## 2. 后半段人物、剧情与台词设计
### 2.1 危险茶：Honey 而不是 Sugar
- `d3_tea(1).story` 当前 `L_d3_tea_sugar` 仍写着 sugar；改稿后使用 **“Oh! I forgot the honey. Just a moment, Sunshine~”**。她说话时仍自然关心，转过身之后才停止微笑，借口去厨房取刀。**不新增蜂蜜道具交互**。
- 当前脚本注释与 TeaFlow 仍标注 10 秒；Day3_Design 标注 30 秒。建议按设计稿改为 30 个真实秒（**此数值仍待用户最后确认**），并从**递茶到位且邀请台词播完**后开始倒计时。时间所有权要由同一协调器维护，移动/转身不能偷偷重置倒计时。
### 2.2 追逐台词：场景信息与 Anxiety 分工
- 保留 d3_main 的三档 Anxiety 作为配音强度基础；另加“刚目击玩家/丢失视线/局部搜索/巡逻”的情境约束。重复台词要冷却，避免迷宫中每 8–15 秒固定机械地喊叫。
- 使用真实位置/最后目击点驱动空间化语音；没有看到玩家，不得凭语音把玩家所在拐角说破。减少 “again” 暗示当前玩家就是旧 Sunshine 的风险；“她记得前任”与“她知道当前玩家就是前任”不能混淆。
- 正门警报和危险茶转追逐共用底层巡逻/搜索规则，但开场语境不同；不要为每条候选句都额外创建新动作。
### 2.3 旧门挽留：Anxiety 管表演，Affection 管细节
- 所有玩家先听到 `Please… it’s dangerous out there. Don’t go.`；这一句保留她可能真知道门外危险的解释。
- 高 Affection 停留：`We could go home. I’ll light the fire… and we can just sit together.`；普通 Affection 停留：`Please, Sunshine. Just stay for a little while. We can talk.` 具体阈值待统计实际数值分布。
- 若仍停留，根据 Anxiety 再给一次可选的情绪收尾：高 `I don’t know what I’ll do without you…`；较低 `I thought we were happy together…`。玩家直接离开即停止；不锁移动或转头。
- `d3_main(1).story` 当前 `release` → `warp basement_entrance onlyUnseen=false`，需复核收刀/移位的视觉顺序，避免玩家看见不符合设定的瞬移。
### 2.4 Ending B 重逢与 Farm Life
- 重逢三句原文保留：`You came back.` → `I’m so glad.` → `Let’s live like this, together.`；演出按不敢相信、真诚喜悦、左手邀请递进，绝不是“邪恶胜利”。
- Credits 后的 Cellar 演出建议缩短：`It’s late, Sunshine. You must be tired.` / `Come on. Let’s go home.`；删除不必要的长等待/重复强制二次选择（确切修改由 MenuSceneFlow 所有者检查）。
- 次晨只保留两句：`Good morning, Sunshine. Did you sleep well?` / `It’s nice knowing we’ll have mornings like this every day.`，然后立即释放玩家移动并发 `story:farm_life_begin`。删除早餐、举茶杯、喝茶、去餐桌领路以及主观“门锁了”和“Every day”心声。
- 前门生活化：`Going somewhere, Sunshine? I was hoping we’d spend a little time together.`；地下室保留 `Nobody goes down there anymore, Sunshine.`，第一回有声、后续低频或改用表情，感受是真实关怀与边界共存。
### 2.5 Day 3 + Ending B 共用 Routine
- `d3_social(1).story` 当前内容是社交/委托/反应的线声明和少量由 SocialCoordinator 按 ID 启动的任务，并不是 DailyPlanner 本身。将文件名规划为 `kuri_social.story` 更准确；运行时依然用 DailyPlanner 控制日程、SocialCoordinator 控制社交。
- Ending B 关闭危险茶、警报、Chase1，但不关闭农活、任务板、正常休息、探访墓地/书房、对小羊的喜爱和亲密聊天。普通模式与 Farm Life 复用生活行为，不能把栗子清空成只会站在玩家身边的 NPC。
- 核心魅力：**她在为玩家着想**，须体现在具体事实：给出可用提示、记住劳动成果、关心操作体验、允许玩家独处、自己有日程和短暂私人空间。避免“好日子就是好日子”等泛泛之词。

## 3. 台词对照与 Fish Audio 待审样例
**注意：英文句子为 V0.3 已认可结构或候选，不能不经逐句审批就发往付费 TTS。** `[joy]/[sad]` 表示表情模型，Fish 语气由单独的 `tone` 字段控制。
| 场景/ID | English | 中文 | 表情 | Fish 语气 | 状态 |
|---|---|---|---|---|---|
| 危险茶超时 `L_d3_tea_sugar` | Oh! I forgot the honey. Just a moment, Sunshine~ | 噢！我忘记加蜂蜜了。等我一下，Sunshine~ | [surprised]→[fun] | quick natural realization; smiling reassurance; after line becomes silent/serious | 已认可改动（句子候选） |
| 旧门固定核心 `new L_d3_base_core` | Please… it’s dangerous out there. Don’t go. | 求你……外面很危险。别走。 | [sad] | out of breath; voice trembling, but trying to speak clearly; not theatrical crying | 已认可结构（句子待试听） |
| 旧门高Affection `new L_d3_base_aff_high` | We could go home. I’ll light the fire… and we can just sit together. | 我们可以回家。我会把炉火生起来……然后我们可以坐在一起。 | [sad] | fragile hope, remembering something warm; gentle sincere plea | 候选 |
| 旧门普通Affection `new L_d3_base_aff_other` | Please, Sunshine. Just stay for a little while. We can talk. | 求你，Sunshine。再待一会儿就好。我们可以谈谈。 | [sad] | careful, vulnerable pleading | 候选 |
| 旧门高Anxiety `new L_d3_base_anx_high` | I don’t know what I’ll do without you… | 要是没有你……我都不知道该怎么办了…… | [sad] | quiet breaking voice; exhausted; near tears but not screaming | 候选 |
| 旧门低Anxiety `new L_d3_base_anx_low` | I thought we were happy together… | 我还以为……我们在一起很开心呢…… | [sad] | hurt and confused, restrained | 候选 |
| Ending B返回 `L_endb_welcome_1` | You came back. | 你回来了。 | [surprised] | breath catches; disbelieving; soft | 原文保留 |
| Ending B返回 `L_endb_welcome_2` | I’m so glad. | 我真的好开心。 | [fun] | warm relieved, a little shaky | 原文保留 |
| Ending B返回 `L_endb_welcome_3` | Let’s live like this, together. | 我们就这样一起生活吧。 | [joy] | tender, quietly certain; not victorious | 原文保留 |
| Credits后回家 `L_endb_cellar_1` | It’s late, Sunshine. You must be tired. | 很晚了，Sunshine。你一定累了吧。 | [joy] | warm, caring, matter of fact, not ominous | 候选保留 |
| Credits后回家 `L_endb_cellar_2` | Come on. Let’s go home. | 走吧。我们回家。 | [joy] | gentle everyday invitation, normal voice | 候选改写 |
| Ending B晨起 `L_endb_house_1` | Good morning, Sunshine. Did you sleep well? | 早安，Sunshine。睡得好吗？ | [joy] | naturally bright, familiar; not overly romantic | 已认可结构（原文保留） |
| Ending B晨起 `L_endb_house_2_new` | It’s nice knowing we’ll have mornings like this every day. | 一想到我们以后每天早晨都能这样，真好。 | [shy] | quietly happy; subtle stress on every day | 已认可结构（措辞候选） |
| Ending B正门 `L_endb_gate` | Going somewhere, Sunshine? I was hoping we’d spend a little time together. | 要去哪儿呀，Sunshine？我还想着和你一起待会儿呢。 | [shy] | soft concern, restrained clinging | 候选 |
| Ending B地下室 `L_endb_cellar_door` | Nobody goes down there anymore, Sunshine. | 再也没人去下面了，Sunshine。 | [sad] | quiet, settled, faintly wistful, not threatening | 原文保留 |
| Routine 找到玩家 `new Kuri social candidate` | Oh, there you are! Everything alright? | 噢，你在这儿呀！一切还好吗？ | [joy] | relieved but casual; natural helpfulness | 候选 |
| Routine 具体感谢 `new Kuri social candidate` | You remembered to water the little plant. Thank you! | 你还记得给小盆栽浇水呀。谢谢你！ | [joy] | genuinely grateful; specific praise | 候选 |
| Routine 自己有事 `new Kuri social candidate` | Just a moment, Sunshine. I’m almost done here. | 稍等一下，Sunshine。我这里马上就做完了。 | [fun] | busy yet happy to see player; simple and direct | 候选 |
| Routine 小羊兴趣 `new Kuri social candidate` | Clover’s been following me around all morning. Look at her! | Clover 今天早上一直跟着我呢。你看它！ | [fun] | fond, playful, matter-of-fact | 候选 |
| Routine 记忆呼应 `new Kuri social candidate` | I still think about that evening by the fire sometimes. | 我偶尔还会想起那个在壁炉旁的晚上。 | [shy] | soft nostalgia, honest not sentimental performance | 候选 |
| Routine 私人边界 `new Kuri social candidate` | I’d rather you didn’t go in there, Sunshine. | 我还是希望你不要进去，Sunshine。 | [neutral] | soft boundary, quietly definite | 候选 |

## 4. 关键节点 BGM 槽位（非每个小动作一首）
| 槽 | 场景/区间 | 音乐 | 当前状态 | 切换控制 |
|---|---|---|---|---|
| B01 | Menu — 菜单进入→Start/退出 | Menu Music（既有槽位） | 现有音源路径待查 | Menu scene state; start clicked→fade out |
| B02 | 通用白天 — Day1醒来、Day2自由白天、Day3和B结局白天 | 待选 | 日常Loop | Clock/Mode; 若无更高优先级 cue 启用 |
| B03 | 农场劳动 — Day1到达农田开始教学；Day2收获；Day3田间劳动 | 周杰伦《稻香》 | 曲目已指定；具体资产路径待查 | farm_work:start / farm_work:end（建议，不是已有） |
| B04 | 通用夜间 — 傍晚回家、夜间路程、Day3/Ending B 夜晚 | 待选 | 日常Loop | Clock boundary/Mode; 晚间任务不抢高优先级 |
| B05 | Day1墓地 — 到达墓地开启谈话→谈话完成离开 | 待选 | 剧情Cue | d1_graves enter/exit（新增映射） |
| B06 | Day1观星 — 躺姿准备完成/动画正式开始→第一步尾奏完成 | Hans Zimmer《First Step》 | 已上传/Assets | emit bgm:stargazing + stargaze:start/end（已有，核实接线） |
| B07 | Day2午餐 — 玩家坐定，第一口汤→告别并起身去书房 | 待选 | 剧情Cue | d2_lunch seated→lunch exit（新增映射） |
| B08 | Day2壁炉 — 失踪新闻与收音机换台后→栗子离开 | 待选 | 剧情Cue | emit bgm:fireside, fireside:start/end（已有，核实接线） |
| B09 | 深夜调查氛围 — Day2 Kuri离开→调查结束 | 待选 | 氛围Loop或环境音 | d2_leave confirmed→investigation end（新增） |
| B09-S | 书房留声机 — 书房有权进入/播放器实际工作→播放器停止或远离 | 杰西卡《Catch You Now》 | 指定歌曲；核实 Assets 文件名 | study_gramophone:play/stop（建议） |
| B10 | Day3危险与追逐 — 茶失败转刀/警报追逐→死亡或追逐完成 | 待选 | 剧情Cue可分层 | Chase Coordinator start/stop（已存在底层状态，需接音频） |
| B11 | 旧门哭诉 — 旧门开锁Chase停止→进入Finale黑暗区域 | 待选 | 剧情Cue | finale:gate_unlocked→story:finale_enter（已有） |
| B12 | Ending B重逢 — 玩家返回、Kuri见到玩家→黑幕前 | 待选 | 短剧情Cue | MenuSceneFlow Endings (需接同步事件) |
| B13 | Finale/非B通用结局 — Finale接管→结局控制器交回 | 待核对现有音频 | 已有流程 | Finale controller owns stage |
| B14 | Ending B黑幕、FarmSide标题与后续 — Ending B黑幕/过场开始→《夢灯籠》完整结束 | RADWIMPS《夢灯籠》 | 已上传；128.39秒；具体 Assets 资源名待查 | startSong once; titleReveal at firstVocalCue; songCompleted resumes mode music |

### 4.1 《夢灯籠》音频结构与黑幕方案（参考，不是歌词精确对时）
- 当前音频时长 **128.36s（约 02:08.39）**。响度曲线显示：前约 0–22s 较克制；约 22–50s 层次展开；约 50–64s 首次显著响度上升；约 64–82s 相对回收；约 82–124s 后半段较强、持续推进；约 124s 后快速收尾。**这些区间来自上传MP3的幅度特征，音乐段落与歌唱起点需人工复核。**
- **标题同步**：音乐开始前或开场黑幕时预载 FarmSide 字样；实际 Clip 的第一人声样本点 `firstVocalSample` 作为独立配置。`DSP song position = firstVocalSample / clip.frequency` 那一刻令标题显现。不要将它写死为本讨论中的某个“约多少秒”。
- **导演参考**：器乐序奏 = 叙事余韵与悬念；人声首次出现 = FarmSide 标题突然出现；首次能量跃升 = 可开始滚动/突出 Credits；中后段高扬 = 人物回顾、地下室重逢后回家的情绪延长；末尾余音 = Farm Life 渐归日常。真正的名单多长不确定，具体哪一个画面与音乐高潮对应保持可调整。
- **避免长黑屏空转**：如果器乐序奏时长约二十余秒，允许前一场演出/渐暗/细微视觉过渡占用前奏，别为了标题同步强迫玩家盯纯黑 20 秒；具体镜头设计需导演决定。
- **Music Lock 生命周期**：`EndBBlackoutStart` 时一次启动；`MenuSceneFlow → Credits → Cellar → HOME → Routine` 不重置同一播放器/时基；即便 `story:farm_life_begin` 已经执行，B02/B04 仅进入“待恢复”状态；整首播放完才解除锁并淡入适用的日常音乐。
- `Time.timeScale`、Scene 切换、玩家姿态锚点和 Credits 动画不能成为歌曲播放进度来源。推荐持久化音乐控制器 + DSP 时钟 + 原始音轨长度状态；跨场景不要调用重复的 `Play()`。为暂停/系统失焦另设可恢复规则，不能以“必须播完”为由禁止玩家主动退出游戏。
- 目前无法依赖曲线确定**第一人声音节的采样级位置**。在最终 Assets 曲目中人工试听、测量并保存 cue，随后用自动化回放验证“标题出现帧”与声乐起点的偏差；建议检查误差是否在一个显示帧之内。

## 5. 建议的音乐事件映射与恢复规则
| ID | 触发 | 操作 | 解除/交接 | 状态 |
|---|---|---|---|---|
| C01 | 主菜单进入：MenuScene entered | music.setTheme(B01) | Start pressed / menu closed | 已有轨道待核对 |
| C02 | 第一天清晨：intro_wake | resumeAmbient(day) | field work start | 新增映射 |
| C03 | 农田进入：首次进入农田工作段 | music.push(B03) | 工作段结束/专属剧情接管 | 建议新增 |
| C04 | 墓地谈话：d1_graves 到达 cemetery 且话题开始 | music.push(B05) | d1.graves_done | 建议新增 |
| C05 | 观星：stargaze:start / emit bgm:stargazing | music.push(B06) + sync dialogue | stargaze:end | 已有信号；检查实际BgmPlayer |
| C06 | 第二天午餐：d2_lunch 进入坐定阶段 | music.push(B07) | d2.lunch_done 或离席 | 建议新增 |
| C07 | 壁炉：fireside:start / bgm:fireside | music.push(B08) | fireside:end | 已有信号；检查实际BgmPlayer |
| C08 | 调查开始：Kuri d2_leave后不再在屋内 | music.push(B09 ambient) | day2 investigation complete | 建议新增 |
| C09 | 书房音源：留声机播放、可交互进入书房 | localAudio.play(B09-S) | 留声机结束/关闭 | 建议新增 |
| C10 | Day3自由：story:day3 begin | ambient music from clock/region | danger/chase/ending cue override | 由现有系统核对 |
| C11 | 危险茶：茶超时取刀/Chase active | music.push(B10) | chase:end or death | 需对接 coordinator |
| C12 | 正门警报：gate_open:front | music.push(B10) | chase:end/old door | 现有门信号 |
| C13 | 旧门：finale:gate_unlocked | music.push(B11) | story:finale_enter | 现有信号 |
| C14 | Ending B重逢：玩家决定回来并返回Kuri | music.push(B12 if selected) | EndingB blackout begin | 现有 MenuSceneFlow 需核对 |
| C15 | 梦灯笼启动：Ending B blackout begins | MusicDirector.playOnceExclusive(B14) and lock | full song completed ~128.39s | 建议明确接口 |
| C16 | 标题精确同步：final MP3 first sung syllable at manually authored cue | show FarmSide title against black on DSP cue | title hold duration TBD | 必须人工标样本 |
| C17 | Credits变长/变短：B14 ongoing | credits layout changes only; do not alter song timeline | credits ends naturally | 仍待最终Credits名单 |
| C18 | 结局后转场：Cellar -> black -> next morning -> Farm Life | B14 same AudioSource persists, no seek/restart/duck beyond intent | song completed | 现有 ending_b.house and story:farm_life_begin |
| C19 | 音乐锁结束：AudioSource reaches actual clip end | release B14 music lock; fade to B02 or B04 by clock | leave Farm Life / menu | 新音乐驱动器 |

**优先级**：B14 Ending B 整曲锁定 > 正式 Finale/Chase/固定剧情 BGM > 白天/夜晚/劳动默认 BGM；书房留声机是局部空间音源，可与极弱调查氛围分层，但注意总响度与门的遮挡逻辑。剧情退场后根据**当前** Clock/Mode/Zone 决定日常音乐，不复播进入剧情前的旧时间段曲目。

## 6. 日程与反应的 QA 方向
| ID | 性格与系统目标 | 具体检查点 | 适用模式 |
|---|---|---|---|
| R01 | 正常作息独立性 | 玩家不在时也执行；不要永远等待玩家 | Day3 + EndingB |
| R02 | 真实关怀 | 建议有用而非无意义殷勤；不得擅自知道现实玩家状态 | 两模式 |
| R03 | 具体肯定 | 不完成不夸；具体说明玩家做对哪里 | 两模式 |
| R04 | 亲近有距离 | 不要无意义等待或突然 teleport 到玩家身边 | 两模式 |
| R05 | 情境化闲聊 | 删除与永远晴天冲突的雨天台词和空泛夸奖 | 两模式 |
| R06 | 对过去有记忆 | 不反复吟诵同一段情话；不要求玩家做情感回应 | 两模式 |
| R07 | 控制欲逐层呈现 | 不得仅靠affection判定是否发怒 | Day3 |
| R08 | 不能凭空追踪 | 不可隔墙点名玩家具体位置 | Day3 |
| R09 | EndingB人格不重置 | 关闭危险事件；保留轻微私人边界 | EndingB |
| R10 | EndingB正门 | 不喊抓人、不触发Chase1 | EndingB |
| R11 | EndingB地下室 | 不能每次重复同一句造成机械感 | EndingB |
| R12 | 委托系统复用 | 避免新造同功能委托系统；继续检查已完成信号 | 两模式 |
| R13 | 语音采样成本 | 避免每句话又演绎亲密/悬疑；先小批量试听 | 两模式 |
| R14 | 脚本命名迁移 | 不可只是重命名文件导致social任务找不到 | 两模式 |

## 7. 程序、动画、音乐、TTS 实施清单
| 优先级 | 工作项 | 验收 | 责任 |
|---|---|---|---|
| P0 | MusicDirector | 先核对已有 StoryBgmController / BGM_Player，避免双系统 | 音频工程 |
| P0 | 梦灯笼独占 | 一次启动、同一AudioSource跨场景、禁止重播与抢占 | 音频工程 |
| P0 | 标题与第一人声同步 | 使用AudioSettings.dspTime/PlayScheduled/样本时基同步标题 | 动画/音乐 |
| P0 | 转场连续 | 不要在scene.Load、StoryDirector retire、timescale变更时停止B14 | 音乐/主线 |
| P0 | 曲目结束才切 | 不强制等待Credits长度；玩家可正常手动退出游戏 | 音乐/QA |
| P0 | 标题黑幕节奏 | 不要机械保持20多秒纯黑无变化；视觉方案待美术决定 | 导演/美术 |
| P0 | Credits可变 | Credits早完正常转场，B14跨段播；太长自然延长Credits | 剧情/音乐 |
| P0 | 旧门 | 映射旧三档台词，核心句全玩家可听、其他按停留/分支 | 剧本/剧情 |
| P0 | 旧门收刀 | 检查 release -> warp onlyUnseen=false 现状 | 动画/剧情 |
| P0 | 危险茶 | 旧文件10s与设计30s冲突，建议30s但待确认；计时从台词结束且递茶到位起 | 剧情/QA |
| P0 | EndingB晨起 | 完成后立即 story:farm_life_begin | 剧情/动画 |
| P0 | Routine共享 | 禁用EndingB危险茶/逃亡，不禁用任务板 | 运行时/QA |
| P0 | 音乐槽事件 | 以实际节点为准：d1_graves,stargaze,start,d2_lunch,fireside,finale | 程序/音频 |
| P1 | 田间稻香 | Day1田间、Day2收获、自由农活同一逻辑 | 音乐/程序 |
| P1 | 书房音乐 | 可选择留声机局部音源；进入条件符合书房限制 | 音频/场景 |
| P1 | Menu music | 不能把B14覆盖的Music lock转为MenuBGM | 程序/音频 |
| P1 | 所有其他BGM | 这次不定曲，不再细分成逐动作20槽 | 音乐 |
| P1 | Routine社交台词 | 参考R01-R14与现有 d3_social lines | 剧本/TTS |
| P1 | 社会脚本改名 | 维持d3_social_find/check/hold的稳定ID；不要破坏已有存档 | 程序/QA |
| P1 | Fish Audio | 旧门/EndingB做样例试听，正式付费前逐句审批 | 配音 |
| P1 | 旧名未确认 | 本包使用Catch You Now作为参考，不改变文件实际名称 | 音频 |
| P0 | 版权 | 发布时确认商业录音/词曲授权或替换授权曲 | 法务/发行 |
| P0 | 合并边界 | 不重写V0.2五场重点逐字稿，不直接修改原story文件 | Claude交接 |

## 8. 来源与内容边界
- 逐项核对了当前上传的 `d3_main(1).story`、`d3_tea(1).story`、`d3_social(1).story`、`ending_b.story`，并对照 `day1(2).story`、`day2(2).story` 的现有事件名。**`day2.story` 本来就是午餐后去 `study_room`；不要再引入厨房门禁。**
- 角色圣经、Day 3 设计稿与 V0.2 已交付的全部前两天台词仍是主参考。本 V0.3 只说明本轮新增或改变的设计。
- 需要另一个操作者核对的内容：MenuSceneFlow 黑幕精确时机、Ending B Credits 及 Cellar 顺序、实际 Unity AudioDirector、第一声歌唱样本 cue、Assets 现有音乐文件名、C# 日程参数和真实触发信号。当前仅上传 `.story` 和部分策划稿，不能声称这些 Unity 实现已经存在。
- **歌曲仅用于制作参考**：本包不含任何商业音乐源文件，也不假设已获得发行授权。

## 9. 给 Claude 的合并命令建议
> 将此 V0.3 作为“后半段剧情、长期 Routine 与音乐控制”的增量，与我已提供的 V0.2 五场剧情/TTS 方案合并；请先核对工程现状，输出差异实施计划、文件修改点、事件/音频接口、场景与TTS验收用例。保留 V0.2 已确认的人设和 Day1/Day2 方案，不重写旧台词；未确定的歌曲全部以 TBD 槽位实现；《夢灯籠》的完整播放与第一声人声标题同步为最高优先级。
