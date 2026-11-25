# FarmSide · 剧情与角色吸引力 / Fish TTS / 交接包（讨论稿 V0.2）

> **交接给 Claude / Codex 的第一要求：先阅读本文件第0章和第1章的角色吸引力矩阵，不得直接拿台词去批量 TTS。**

**文档性质：** V0.2是当前用户指示更新后的**设计与实施交接稿**，包括未获逐句批准的英语候选台词，不代表已改入工程。`day1(2).story` 和 `day2(2).story` 才是当前上传的实际脚本。另附原始音乐时长分析与配音建议。

## 0. 最高优先级的角色设计决定：让玩家感到“她在为我着想”

**核心情感策略：** 玩家喜欢栗子（Kuri），并非因为NPC在强迫玩家同情、夸奖玩家或让玩家承诺陪伴；而是因为她像真正的人一样，有独立生活和个人视角，能看见玩家努力，并为玩家的实际体验提供帮助。她的细心是真实的；后期控制欲也是真实的。不要把前期的关怀全部演成伪装。

**重要程度：** 关心玩家真实体验（尤其 Menu 的 VR FOV 建议）被作者列为**最高优先级**的人物吸引点。体贴不仅写在台词里，还要在实际可用设置、明确任务提示、等待玩家跟上、夜路提醒、自然尊重玩家选择中体现。

**角色核心情绪进程：** Menu 被照顾与受欢迎 → 墓地被信任 → 观星惊艳于独特视角 → 午餐努力被看见与短暂分别 → 壁炉了解她的过往并自发珍惜陪伴。**观星让玩家喜欢她看待世界的方式，壁炉让玩家珍惜两个人的共同生活关系。**

### 0.1 五个主场景＋支撑互动的“吸引力矩阵”（给导演/实现人员）

| 场景 | 玩家为什么会喜欢栗子 | 具体如何表现 | 预期感受 | 不应发生 | 验收点 |
|---|---|---|---|---|---|
| 01 Menu | 她不只热情迎宾，还主动关心VR使用舒适度 | 右手欢迎→介绍真实收获→首次Settings推荐已实现的FOV调节；Quit时失落但尊重退出 | 他/她注意我的体验，而不只是卖农产品 | 过分殷勤、像客服念手册或立即称Sunshine | 首入不使用Sunshine称呼；FOV按钮存在且提示一次；退出永远可执行 |
| 02 Day1 墓地 | 她分享真正的私人记忆，不要求玩家安慰 | 墓碑前安静说家人→承认孤独→自然唤玩家Sunshine；不逼迫玩家回应 | 她愿意在我面前展露真实感情 | 过度哭诉、命令式称呼、在白天提前用昵称 | Sunshine第一次作为玩家名字出现在墓地；玩家仅客观确认称呼 |
| 03 Day1 观星 | 她看到美的方式令人意外，并愿意和玩家共享 | 给星星起幼稚小名→分享遥远星光的时间→把“在庄园相遇”说给玩家听→音乐高潮沉默 | 她不是普通任务NPC，有独特的想象力与浪漫 | 冗长科普、哲学术语、高潮时一直说话 | 108秒演出能保持可听性；玩家可侧头，不用说话也能全程完成 |
| 04 Day2 午餐 | 她会具体肯定玩家做出的成果并共享普通幸福 | 看汤的颜色→第一口真实反应→说出胡萝卜甜与番茄酸→简短感叹两人共餐→感谢→去书房 | 我做的事情对她有意义；短暂分别产生自然反差 | 无理由夸赞、重复说汤很好、突然封厨房、心声强行说想她 | 赞美仅在做完菜后；公共厨房开放；离场去study_room；不强加失落心声 |
| 05 Day2 壁炉 | 她珍惜日常，主动倾诉，但不要求承诺留下 | 两只茶杯→小鹿两只碗→曾有人陪伴→今晚火光与广播→真诚愿望→羞涩恢复 | 她真实需要陪伴，我愿意自行决定如何回应 | 流水账、玩家每段回应、提前暗示猎杀或故意愧疚绑架 | 壁炉固定点可自由看；删主观玩家心声；关键三句保留；不透露完整寓言 |
| D1 教学与手镜 | 善于观察玩家做了什么，表扬具体动作 | 扫干净了/镜子真的送回壁炉/田里完成某一步时给实质赞扬；合理提醒物品位置 | 我不是工具人，她真正注意到我的行动 | 虚假夸奖、主线做完前重复催促 | 台词播出前检查seen/task_done；镜子放好后独立感谢 |
| D1 路线与小羊 | 她会走错路、真心喜欢自己养的小羊、也留意玩家安全 | “Oh wait…”保留；Clover/Mallow介绍；夜间说Mind the path | 她是住在这里的人，不只是任务发布器 | 每5秒聊天、两只羊的名字错误或提前揭秘 | 测算真实领路时间；夜路提醒不与剧情抢声 |
| D2 下午书房 | 她有自己的休息需求，玩家也可以自由安排时间 | 午餐后去书房休息；门口中立提醒；16–18点可敲门；不敲她会来邀请 | 她有自己的生活，也愿意主动来找我 | 强制玩家思念、堵门像程序Bug、书房过早透露 | 敲门/未敲分支互斥，夜间解禁；门口信息明确且不过分 |

### 0.2 关怀感的可操作标准

1. **真实有用：** UI/关卡真的支持说出的动作（已经实现的FOV调节可推荐；尚不存在的篮子操作不得提前播）。
2. **不会绑架：** 提建议是协助玩家，不惩罚玩家不做可选任务；Quit能正常退出；NPC可以真实失落但不会威胁。
3. **反馈具体：** 只在实际完成扫地、找回镜子、种出植物、做好汤等信号后表扬；夸具体结果而不是泛泛说“You’re amazing”。
4. **尊重玩家身份：** 不让系统代替玩家说“我爱你／我好难过／我一定留下”；头部转动和行动也是回应。
5. **有自己的人生：** 栗子懂农活、热爱小羊、有家族记忆、懂得欣赏星光，会疲倦并去书房休息。玩家不是她世界唯一活动。
6. **真挚语音：** 关心要像自然聊天，带生活经验；不要像教程机器人，也不要过度表演甜腻。

### 0.3 五场情绪曲线与叙事功能

| 场景 | 情感功能 | 核心证据 | 推荐语音策略 |
|---|---|---|---|
| Menu | 安全、好玩、受到照顾 | VR FOV有用建议与右手挥手 | 活泼但有实用性；Quit短暂降温 |
| 墓地 | 被信任与第一次被单独命名 | 家人独白；Sunshine首次昵称 | 平静真诚、克制、最后软化 |
| 观星 | 惊喜与浪漫：她眼中的宇宙 | 星光穿过时间恰好来到Sunshine Farm | 俏皮→惊叹→亲近；高潮让音乐说话 |
| 午餐 | 具体成果与共同生活的满足 | 真实食物细节；两人共餐；去书房休息 | 美味反应具体、短促，少量真情透露 |
| 壁炉 | 理解她的过去与想留下的自主愿望 | 两只杯子→两只碗→forever | 讲故事自然，不恐吓，不让玩家自言自语 |

### 0.4 用户明确修正：Day2午餐后去书房，绝对不是厨房

当前上传的 `day2(2).story` 的 `d2_afternoon` 已写 `free_time ... at=study_room ...`，台词也是 “I think I’ll rest in my study for a while.” **原脚本这一点本身是对的。** V0.1里L09“去厨房”和“玩家不能进入厨房”是讨论稿错误，V0.2彻底撤回。正确实现：午餐结束→她说去书房休息→起身离开→书房暂时不可进入→玩家可自由探索开放厨房及其他区域。失落靠角色离场、房间安静与玩家自己的体验，不要自动出现“It’s quiet without her.”。以后16:00–18:00敲门 / 未敲到点主动邀请，壁炉重逢。

### 0.5 玩家回应与心声政策（无配音）

| 场景 | 操作决策 | 理由/形式 | 必须注意 |
|---|---|---|---|
| D1 醒来 | 旧心声可删除 | 不替玩家回答自己是否习惯此地 | 无；剧情保持正常运作 |
| D1 植物互动 | 旧心声可删除 | 玩家实际浇水/照料即是回应 | 无；不影响可选任务 |
| D1 墓地 | 只保留一条中立心声 | Sunshine… that’s me? | 玩家内心字幕；无声；第一次命名之后 |
| D1 观星 | 删除感叹型自动回答 | 不要强制玩家觉得“美丽”或“不确定” | 侧头观看/纯音乐；困倦为必要过渡可保留；不强制等待玩家看向角色 |
| D2 早晨 | 删除必要性不高的心声 | 行为回应即可 | 换衣/到羊圈；没有提前情感承诺 |
| D2 午餐 | 删除两句主观心声 | “It’s really good.” / “I’m glad I’m here.”不自动替玩家决定 | 玩家吃饭的动作与栗子看向玩家；特别删除“It’s quiet without her.” |
| D2 壁炉 | 原6句主观回应原则上删除 | Me too / Thank you for telling me / That sounds lonely / What happened to her / It’s alright / I’m here | NPC自然停顿、短暂视线确认，不冻结时间等待；是否保留1条客观发现由导演复审 |
| D2 深夜调查 | 保留功能性心声 | 谜题、危险、线索的客观信息确认 | 无声UI提示；不误送Fish TTS |

### 0.6 完整寓言拆为书房三册

| 册 | 书名 | 段落 | 内容 | 情绪 |
|---|---|---|---|---|
| 上册 | 小鹿的两只碗 | P1–P3 | 森林、小鹿、两只碗、兔子、刺猬 | 温暖亲切、略有淡淡离别 |
| 中册 | 森林尽头的门 | P4–P6 | 狐狸向往外界、急促脚步、白猫过旧门再返回并老去 | 忧伤、开始不安 |
| 下册 | 下一位朋友 | P7–P9 | 小鹿始终年轻、永不离开的朋友、小羊到来 | 悄然由温柔变为寒意 |

**书房呈现规则：** 三册都可被发现，适合VR分页阅读；不是新的必需谜题、不得取代原红书。壁炉仅讲小鹿与两只小碗，完整狐狸/白猫/小羊后半段留给夜间主动阅读。第二任改刺猬仍属候选，作者未最终确认。

## 1. 自V0.1起累计修改与实施清单（必须逐项验收）

01. **[P0][全局]** Kuri 英文名固定；语音识别误识别的其他名称不采用（脚本/人设；不改原名）
02. **[P0][全局]** Menu栗子右撇子、庄园栗子左撇子；仅用惯用手差异作为身份猜想线索（动作/人设；禁止追加证实身份差异的对白/道具）
03. **[P0][全局]** Menu知道Start/Quit与玩家游戏身份，但仍扮演温柔菜单引导；庄园栗子对玩家身份的意识程度需更新原圣经12.1/6.2（人设；原圣经允许庄园栗子理解Avatar，存在冲突，标记待定）
04. **[P0][全局]** Day1墓地之前，庄园所有口播不以Sunshine称呼玩家（台词/剧情检索；包括共用lead、反应、镜子、任务夸奖）
05. **[P0][全局]** Sunshine作为自然名词：菜单标题、天气、阳光、植物→墓地首次正式称呼→Day1晚安/Day2日常（台词；不通过“我给你取名”硬解释）
06. **[P0][全局]** 表情标签与FishAudio S2语气标签分离；逐句指定tone与Fish内联提示，保留稳定台词ID（声音管线；Fish提示不可误入演员表情系统）
07. **[P0][全局]** 每次夸奖要对应玩家真实动作；未发生条件不得播；整体减少流水账与重复催促（剧情逻辑；防止虚假回响）
08. **[P0][全局]** 英文台词先定稿再付费生成TTS；建立ID版本/音频哈希/复用缓存与试听验收（制作管线；重点场景先小规模试生成）
09. **[P0][Menu]** 菜单场景采用山顶农产品摊；展示番茄、胡萝卜、牛奶、羊毛，远景风车/庄园（场景布置；与实际可生产物一致）
10. **[P0][Menu]** 首次Menu欢迎与商品介绍，不以Sunshine称呼玩家（台词；表面像温柔普通NPC）
11. **[P0][Menu]** 制作Menu栗子右手挥手动画，首次欢迎及Start/通关祝贺可调用（动作；作者说目前尚未加，要提醒）
12. **[P0][Menu]** Start响应与入睡淡黑转场，切回Day1醒来（脚本/演出；不直接讲解游戏外身份）
13. **[P0][Menu]** Settings首次点击FOV增大建议，已确认真实存在该设置（台词/触发；每次Menu访问只触发一次）
14. **[P0][Menu]** Credits未通关先感谢一起建造庄园的人；通关后首次点击改为抓住他们的冷笑话→否认（台词/触发；避免结局自动Credits与手动点击冲突）
15. **[P0][Menu]** Quit第一次触碰笑容立刻消失，克制失望，不威胁、不阻止退出（表情/台词；每次Menu访问去重）
16. **[P0][Menu]** 结局A返回Menu允许Sunshine；称赞玩家、Welcome back，标题Sunshine Farm→FarmSide（台词/场景；维持结局A的多重解释，不证实两栗子不同）
17. **[P0][Day1]** 醒来只Good morning及I’m Kuri. This is my farm；删强制安全保证、主动命名（台词；不安排现实主义到访理由）
18. **[P1][Day1]** 开灯继续可选，表达为环境提示；工作服仍必做（台词/任务；不改既有教学顺序）
19. **[P1][Day1]** 任务板简要介绍，改为若帮忙会很感激；保留Day1任务实际内容相符（台词；去掉Only if you feel like it）
20. **[P1][Day1]** 找到手镜时真实兴奋；放到mantel时无论早放/晚放都能感谢（台词/事件；当前后置wait分支无独立放好感谢）
21. **[P1][Day1]** 手镜与壁炉卡片引发可选短玩家心声，但不要提前说明完整解谜（剧情反应；若已破解/没有机会不播）
22. **[P1][Day1]** 出门/耕田处自然引入sunshine普通词，施肥段再回响，逐步过渡（台词；不可在墓地前变为称呼）
23. **[P1][Day1]** 从室内到羊圈/农田保留原走错路台词及领路聊天，增两只小羊名字（台词/场景；暂拟Clover/Mallow；动物对象映射）
24. **[P1][Day1]** 下午自由时间提明天介绍小羊、引导可选任务板，其他优秀原句保留（台词；保证不与现有台词重复）
25. **[P1][Day1]** 喝茶的honey改为自然家庭回忆，和Day2壁炉呼应（台词；不增加蜂蜜实体交互）
26. **[P0][Day1墓地]** 保持简短的人生感叹；临别第一次柔和地叫Sunshine，玩家心声确认（台词/演出；深情但无泪奔）
27. **[P0][Day1观星]** 以107.77秒实际First Step规划：开头俏皮、星光来自过去、庄园相遇、高潮留给音乐（BGM/台词；主线台词结束约01:40）
28. **[P0][Day1观星]** 配乐前确认玩家已在观星姿态；字幕心声与音乐尾奏协调；放弃过长多段等待（时间/演出；游戏时钟Flow仍遵循目前脚本规则）
29. **[P1][Day1观星]** 墓地→观星及观星→农舍长距离领路加少量闲聊，使用距离/时间防止挤在一起（台词/导航；待Codex实际估算路径秒数）
30. **[P0][VR定点]** 观星玩家仰躺看天、可侧头看栗子；午餐对坐；壁炉在旁边沙发坐（空间交互；全程允许自由转头/头部六自由度的小幅真实运动）
31. **[P0][VR定点]** 走近触发区后淡黑吸附到锚点，锁定平移/摇杆位移，结束安全恢复（VR工程；不要硬旋转HMD，不要眩晕；尊重安全边界）
32. **[P1][VR定点]** 制作三个PlayerAnchor与Kuri坐/卧点，退出/中断/死亡/跳过时正确解锁（场景/工程；确保恢复起身和碰撞器）
33. **[P1][Day2]** Good morning, Sunshine作为晨间常用问候，清单新增任务继续提醒（台词/任务；与D1命名发生之后的时间顺序一致）
34. **[P1][Day2]** 两只羊名字和性格在见羊时回收；剪羊毛仍可选（台词/场景；两只羊分别绑定正确对象）
35. **[P1][Day2]** 收获成功提示篮子运输，失败统一说fridge中的蔬菜备用（台词/场景；篮子真实可交互时再上线）
36. **[P1][Day2午餐]** 撤销No rush—I’ll carry it over myself；改为提示放到餐桌前方餐垫（台词/任务；不能写不存在的NPC端菜动作）
37. **[P0][Day2午餐]** 将You made a real lunch换为具体夸赞；饭中简短讨论菜味与共餐珍贵（台词/TTS；设计约45–65秒的小情绪高峰）
38. **[P0][Day2午餐]** 设置BGM、固定玩家对面椅子视角、离席起身恢复（BGM/VR工程；时序需跟NPC动画同步）
39. **[P0][Day2午餐]** 午餐后栗子直接去书房休息；厨房始终开放，不新增厨房门禁；用短暂分离与安静建立情绪落差（剧情/导航/门禁；最新 day2.story 的 d2_afternoon 已去 study_room；这里是纠正旧讨论稿而非新增厨房转场）
40. **[P1][Day2书房]** 下午16:00前靠近书房只给心声别打扰；16:00–18:00改为敲门声/可选择敲门（剧情/声音；门阻挡机制继续有效）
41. **[P1][Day2书房]** 敲门分支栗子走出说“你来叫我了”；未敲门到点栗子主动找玩家，均进入壁炉（剧情/演出；两个分支避免同时触发）
42. **[P0][Day2壁炉]** 点蜡烛/壁炉/收音机，保留失踪新闻及换台，再进入长谈（声画脚本；BGM在电台换台后开始/淡入，避免混响掩盖人声）
43. **[P0][Day2壁炉]** 重写为午餐回响→两只杯子→小鹿短故事→旧友→当下→forever，取消流水账（台词/TTS；最核心的角色演出，留足呼吸但防拖沓）
44. **[P0][Day2壁炉]** 必须保留If only it could stay like this forever / The fire’s making me sentimental / Thank you for tonight, Sunshine（台词；表情由真诚渴望回到微笑，不演邪恶）
45. **[P1][Day2壁炉]** 定点谈话中可侧头、凝视决定微小停顿，不强迫玩家看栗子（VR工程；原wait_gaze要设最大超时，不能卡长）
46. **[P1][Day2离场]** 壁炉后去山坡墓地道晚安；解除study blocker，让玩家独立调查（剧情/工程；与原D2后半段流程相容）
47. **[P0][寓言]** 小妖精主角改小鹿；第二任原本也是小鹿，需改为小刺猬等不同动物（世界观/道具；保持前任身份映射，不要出现两个同象征小鹿）
48. **[P0][寓言]** 壁炉只讲小鹿与两只碗；寓言全文拆成书房上中下三册，夜间可自由阅读（非强制解谜）（道具/台词；上 P1-P3 / 中 P4-P6 / 下 P7-P9；与原红书及现有解谜流程分离）
49. **[P1][书房]** 书房摆三册可阅读寓言与独立音乐设备；保留原红书解谜，读寓言不作为主线门槛（场景/声音；重返未来1999 Jessica EP Catch You Now仅待授权或原创替代；不得默认可商用）
50. **[P1][书房]** 从Jessica借鉴“对友谊的渴望与控制误区”的主题，不复制故事/唱词/视听资产（创作；保留FarmSide原创鹿寓言）
51. **[P1][音频]** First Step及Catch You Now商用发布需单独落实同步/录音使用等授权或替代音乐（版权/制作；仅研究配乐不等于拥有发行权）
52. **[P1][工程]** 补BGM ducking、逐句TTS时长、动画转场及声音触发次数测试（工程/测试；音频缓存以文本+Fish提示+模型版本为键）
53. **[P1][工程]** 脚本所有原stable ID重新映射；新增语音统一中英旁注与tone提示，未配音心声独立（数据/QA；生成后才能最后实施原脚本）
54. **[P0][人物吸引力]** 为每个核心场景标注【吸引玩家的具体理由→可观察行动→玩家感受→失败风险→验收】（叙事设计/QA；必须在新操作者实施前阅读“角色吸引力矩阵”；不能只说可爱/孤独）
55. **[P0][人物吸引力]** 玩家照顾优先：Kuri确实关心玩家是否舒适、是否迷路、是否知道下一步怎样操作（全局角色原则；实际FOV提示、实用指路、适时提示；情感关怀是真实的，不是全部表演）
56. **[P0][Menu]** Settings已确认存在FOV调节：在首次点击时给出非命令式增大FOV建议（功能与对白；避免承诺其他不存在的设置或写成VR教学讲座）
57. **[P0][Day1]** 用玩家动作对应的具体夸奖建立“我被注意和重视”的感受（角色/任务系统；完成清扫/种植/送还手镜才夸；未完成不播放）
58. **[P0][Day1观星]** 栗子的独特视角是吸引力核心：从孩子气起名到星光来自过去与此地相遇（剧情/表演；表演像分享秘密而不是背科普；约01:19–01:33留给音乐）
59. **[P0][Day2午餐]** 午餐离场直接去书房，不去厨房；删除“厨房不可进入”和“她不在我很失落”的强加心声（剧情/门禁/心声；书房根据现有规则限制进入，厨房保持公共空间；不要让UI说玩家一定悲伤）
60. **[P0][玩家回应]** 删除或改写Day1/2自动替玩家宣称喜欢、同情、承诺留下的主观心声（脚本审稿；优先清理壁炉6条、午餐2条；保留地图/谜题与客观信息心声）
61. **[P1][玩家回应]** 五个核心场景中玩家自由转头/完成操作即可形成回应；极少量中立内心字幕无需强制情绪（VR/表演；墓地仅保留Sunshine名称确认；观星及午餐不要求玩家说话；壁炉最多留一次事实性观察）
62. **[P0][书房寓言]** 寓言拆三册：上《小鹿的两只碗》(P1-P3)／中《森林尽头的门》(P4-P6)／下《下一位朋友》(P7-P9)（剧情道具；三册不设为主线必读；夜间书房可找到；提前不会泄露壁炉后的剧情）
63. **[P1][书房寓言]** 三册封面、摆放、翻页UI与VR可读性单独验收；阅读后保留记忆状态但不阻断逃亡（美术/交互；不与原红书任务混同；字体、分页、交互距离适合头显）
64. **[P0][壁炉]** “两只杯子↔两只碗”产生呼应，但不强制玩家替Kuri承诺永远留下（人物/剧本；沉默及眼神形成互动；forever必须真诚而非阴森）
65. **[P1][音频]** 按“玩家利益优先”审查台词的声音表现：有用的建议像关怀，不像教程播报（Fish Audio TTS；FOV/解谜提醒/旅途照顾语速清楚，避免冷漠与过度兴奋）
66. **[P0][交接]** 明确原脚本仍未改；V0.2全部新台词仍为候选；禁止直接批量TTS付费生成（版本管理；先逐句批准，再Codex/Claude规划实现，最后配音）
67. **[P1][QA]** 用双视角测试：玩家愿意听/觉得被照顾，与玩家不喜欢Kuri/不看她时都能无障碍推进（测试；不能让NPC反应擅自解读玩家的爱意或承诺）
68. **[P1][QA]** 核验Day2午餐的既有 d2_afternoon 直接去书房；与任何新台词避免重复（回归测试；公共厨房、书房休息、16:00敲门、18:00邀请、夜间解锁都必须通过）


## 2. 音乐精读：上传的 First Step（107.77 秒）

本方案的时间基准是实际上传的 `/mnt/data/First Step-Hans Zimmer.mp3`，不是从网络曲目长度猜测。分析采用0.5秒RMS响度曲线与逐段听感；响度只帮助确定乐段强弱，不等于精确乐谱、和弦或小节。**在约01:19–01:33的音乐峰值间尽量不说话**；把“抵达农场”安排在峰值前，把安静的情感回应放在峰值后。

![First Step 动态参考](FarmSide_FirstStep_动态与台词落点.png)

| 时段 | 音乐层次/声强 | 剧情处理 | 配音/混音提醒 |
|---|---|---|---|
| 00:00–00:13 | 极轻的键盘/铺底，响度约-30dBFS | 入位与抬头，S02首句开始，不大量信息 | 让音乐打开空间，不先讲哲学 |
| 00:13–00:28 | 和声逐渐明朗，音量稍上升 | S03俏皮收束→S04引入星光的远行 | 从好玩转向好奇 |
| 00:28–00:52 | 旋律和持续音铺开，情绪渐深 | S04-S05讲星光经历的岁月 | 避免每拍都说话；留细碎空隙 |
| 00:52–01:10 | 弦乐层次与低频加重，持续推进 | S06-S07：我们看到过去、光的漫长旅行 | 把语速放缓但不做科普讲座 |
| 01:10–01:19 | 音乐将进入峰值，张力上升 | S08“抵达我们的农场”务必在峰值前完成 | 说完即留出空白 |
| 01:19–01:33 | 全曲主要响度峰区，1:24–1:32尤为突出 | 不放台词，让玩家看天和栗子，音乐完整表达 | 允许玩家自主转头；关键画面缓慢推进 |
| 01:33–01:41 | 强奏转为尾声，情绪开始回落 | S09-S10用极轻声线落回两人 | 这段可适度duck 1-3dB，避免遮字 |
| 01:41–01:47.77 | 快速衰减，最后几秒接近静音 | S11心声困倦，S12回家轻声落在尾奏，解锁移动 | 尾奏保留；不突兀截断音乐 |

**计时注意：** 现有脚本的观星 `clock flow` 按3游戏分钟/真实秒推进。若这一幕真实用时约108秒，游戏钟将从21:00前进约5小时24分，到次日约02:24，仍在03:00上限之内，但已经跨越午夜。因此旧脚本里“晚安是否强跳时钟”“Day2睡眠/天空更新”必须回归测试。若最终缩短成100秒，则是约02:00。建议实际把音乐音轨开始视为T=0，玩家必须先完成躺下与抬头状态；看星星口播主体尽量在T=01:40前结束；尾奏约7–8秒可留给困意心声和离场，不延长固定视角的表演。

## 3. 五个重点场景的台词（英文｜中文｜演员表情｜Fish语气｜触发与时间）

这些是**可供讨论的候选稿**。`M/G/S/L/F` 是评审用临时编号，实施时要映射原脚本稳定 `L_d1_* / L_d2_*` ID，不建议直接改旧ID。原脚本的教学辅助台词、超时提醒与可选条件台词继续保留，待整批逐句审稿时统合。

### 01 Menu

| 代号/落点 | English（逐字稿） | 中文对照 | 表情 | Fish Audio 表演提示 |
|---|---|---|---|---|
| M01 · 首次进入 | Oh! Hello there! Welcome to Sunshine Farm! | 噢！你好呀！欢迎来到阳光庄园！ | `[joy][wave]` | Bright, genuinely pleased; smile in the voice; buoyant beginning, gentle landing on the farm name. |
| M02 | These tomatoes and carrots are fresh from the field. And the milk and wool are from our animals! | 这些番茄和胡萝卜刚从田里收来。牛奶和羊毛也是我们养的小动物带来的哦！ | `[joy]` | Proud of ordinary farm work; playful lift on milk and wool, no sales-pitch energy. |
| M03 | There’s so much to do inside. I’ve been looking forward to sharing it with you. | 庄园里有好多事情可以做。我一直很期待和你一起体验。 | `[shy]` | Sincere anticipation, slightly softer on the second sentence; inviting, never needy. |
| M04 | Ready? Then let’s make a lovely day of it! | 准备好了吗？那我们一起度过美好的一天吧！ | `[joy]` | Light upward energy on Ready; short happy exhale before the transition. |
| M05 | Oh, the settings? If you’re playing in VR, try turning the FOV up a little. It can feel much nicer that way~ | 噢，要调整设置吗？如果你用的是VR，可以试着把FOV调高一点。体验可能会舒服很多哦～ | `[fun]` | Casual personal tip, brisk and practical; a tiny warm smile on the final phrase. |
| M06 | These are the people who helped me build this little farm. I couldn’t have done it without them. | 这些是帮我一起建造这座小农场的人。没有他们，我可做不到。 | `[shy]` | Quiet pride and gratitude, not an announcer reading credits; stress helped and without them. |
| M07 | These were the first people to visit our farm. I caught every single one of them. | 这些是最早来到我们庄园的人。我把他们一个不落地全抓住了。 | `[neutral]` | First sentence fond and normal. Second sentence unexpectedly flat, precise, almost matter-of-fact; no sinister acting. |
| M08 | …Hehe. I’m kidding! I didn’t scare you, did I? | ……嘿嘿。开玩笑的啦！我没吓到你吧？ | `[fun]` | Let a small natural giggle break the stillness; teasing warmth returns very quickly; not villainous laughter. |
| M09 | Oh… leaving already? | 噢……这么快就要走了吗？ | `[neutral]` | Immediate loss of brightness; a short breath and low, unforced question; not angry. |
| M10 | I was hoping we’d have a little more time. | 我还想着，我们能再多待一会儿呢。 | `[sad]` | Tender disappointment under the words; do not cry or guilt-trip. |
| M11 | It’s alright. I’ll be right here. | 没关系。我就在这里。 | `[shy]` | Quiet recovery and a faint smile; tiny weight on here, no ominous reverb. |
| M12 | Going so soon, Sunshine? | 这么快就要走了吗，Sunshine？ | `[neutral]` | Familiarity on Sunshine, small disappointed dip; no accusation. |
| M13 | Then… I’ll see you again. | 那……我们下次再见。 | `[shy]` | A small sincere promise rather than threat; slowly but not creepy. |
| M14 | You made it, Sunshine! I’m so proud of you. | 你做到了，Sunshine！我真为你骄傲。 | `[joy]` | Real delighted relief; brighter than the ordinary welcome, no insincerity. |
| M15 | Welcome back. | 欢迎回来。 | `[shy]` | Soft, intimate after the initial celebration; small warm smile. |

**相应触发/动作与配音补充：**

- **M01**：首次入场；右手挥手，身体前倾一点。Sunshine Farm是菜单标题，不是把Sunshine当昵称。
- **M02**：首次进入后；右手自然掠过摊位或指向商品。不必新做指向动画，可通过转头看摊位代替。
- **M03**：首次进入后；笑容柔和、稍稍歪头。不直接说“我知道你在玩游戏”。
- **M04**：点击 Start / Restart；注视玩家、右手轻挥告别。之后切入淡黑与Day1卧室。
- **M05**：每次进入菜单首次点 Settings；抬眼看设置选项，轻轻点头。FOV选项已由作者确认存在。
- **M06**：未通关首次点 Credits；右手轻放胸前。Menu栗子以游戏引导者口吻介绍制作名单。
- **M07**：通关后返回菜单首次点 Credits；笑容不变，目光专注，没有红眼。刻意保留是玩笑还是真话的双重理解。
- **M08**：紧接M07；重新笑起来、稍歪头。不用硬切恐怖音效。
- **M09**：未通关首次触碰 Quit；立刻收笑容，身体动作减少。只触发一次，不阻止退出。
- **M10**：接M09；视线微微移开。呈现失落，不是威胁。
- **M11**：接M10；恢复淡淡笑容。Quit仍可正常退出。
- **M12**：通关后 Quit 首次反应；安静注视玩家。通关后Menu允许称呼Sunshine。
- **M13**：接M12；短暂微笑。不要加身份差异第二线索。
- **M14**：Ending A返回菜单的自动祝贺；右手抬起、自然向玩家挥手。与原结束演出自动Credits要区分，不要重复播放。
- **M15**：接M14；轻轻歪头。可以配合标题变FarmSide。

### 02 Day1 墓地

| 代号/落点 | English（逐字稿） | 中文对照 | 表情 | Fish Audio 表演提示 |
|---|---|---|---|---|
| G01 · 19:30 主线 | My family farmed here for ages. Now it’s just me. | 我的家人在这里耕作了很多很多年。现在只剩我了。 | `[think]` | First clause steady and proud, second low and almost casual; no overt crying. |
| G02 | I like coming here. I feel less alone. | 我喜欢来这里。会觉得自己没那么孤单。 | `[sad]` | Private confession, almost to herself; slight audible breath between sentences. |
| G03 | But tonight feels different. | 但今晚，好像有点不一样。 | `[shy]` | Subtle brightness, as though she has only just realized the difference. |
| G04 | I’m glad you’re here… Sunshine. | 有你在，我很开心……Sunshine。 | `[shy]` | A sincere soft smile; tiny shy hesitation before Sunshine, but say the name naturally, not ceremonially. |
| G05 | Sunshine… that’s me? | Sunshine……是在叫我吗？ | `[玩家心声]` | NO AUDIO / subtitle only |

**相应触发/动作与配音补充：**

- **G01**：走到墓地后；面朝墓碑，未必看玩家。保留你高度认可的核心台词。
- **G02**：G01后；视线留在墓碑。不要拉长成哭诉。
- **G03**：G02后；慢慢转头看玩家。为名字留空间。
- **G04**：G03后；第一次以称呼意义说Sunshine。必须是庄园内首次以名字称呼。
- **G05**：G04后玩家心声；淡蓝字幕。不送Fish TTS。

### 03 Day1 观星

| 代号/落点 | English（逐字稿） | 中文对照 | 表情 | Fish Audio 表演提示 |
|---|---|---|---|---|
| S00 · BGM前 | One more place. It’s my favourite. | 还有一个地方。是我最喜欢的。 | `[shy]` | A secret, contained excitement; spoken during the walk, not over music. |
| S01 · BGM前 | Lie down with me? | 和我一起躺下吧？ | `[shy]` | Simple intimate invitation; no theatrical breathiness. |
| S02 · 00:07 | See that bright one? I call it Biscuit. And the little one? Crumb. | 看到那颗亮亮的吗？我叫它饼干。旁边那颗小小的呢？叫饼干屑。 | `[fun]` | Playful half whisper, let a smile show on Biscuit and Crumb; no stage-laugh SFX. |
| S03 · 00:18 | Hehe. I know. They’re terrible names. | 嘿嘿。我知道。名字起得很糟糕吧。 | `[fun]` | Very small embarrassed giggle, quickly moving on. |
| S04 · 00:28 | Did you know their light has been traveling for a long, long time? | 你知道吗？那些星光已经在路上走了很久很久了。 | `[think]` | A quiet discovery she wants to share, gently curious rather than teacherly. |
| S05 · 00:40 | Some of it took years to reach us. Some of it… hundreds. | 有些光走了好多年才到这里。有些……甚至走了几百年。 | `[think]` | Slow enough to convey scale; a small pause before hundreds, then a low falling cadence. |
| S06 · 00:52 | So when we look up, we’re seeing little pieces of the past. | 所以我们抬头的时候，看见的其实是一小片一小片的过去。 | `[think]` | Wonder, not melancholy; let past land softly, with no extra pause afterward. |
| S07 · 01:03 | All that light… crossing such a long distance. | 那么多光……穿过了那么漫长的距离。 | `[think]` | Feel the distance physically, hushed and nearly breathless but still intelligible. |
| S08 · 01:11 | And tonight, it reaches this little farm. Right here, with you and me. | 而今晚，它们抵达了这座小小的庄园。就在这里，和你、和我一起。 | `[shy]` | Build warmth across first sentence, close in to an almost private voice for with you and me; no triumphal delivery. |
| S09 · 01:34 | Isn’t that… kind of wonderful? | 这是不是……有点不可思议呀？ | `[shy]` | After a long instrumental breath, quietly delighted; almost asking herself. |
| S10 · 01:37 | I’m glad we saw it together, Sunshine. | 能和你一起看到这些，我很开心，Sunshine。 | `[shy]` | The emotional culmination is intimate, not loud. Smile on together, warm name at end. |
| S11 · 01:41–01:43 | …I’m getting sleepy. | ……我有点困了。 | `[玩家心声]` | NO AUDIO / subtitle only |
| S12 · 约01:44 / 音乐尾奏 | Let’s go home. | 我们回家吧。 | `[joy]` | Soft, drowsy and content; feels like a shared home already. |

**相应触发/动作与配音补充：**

- **S00**：从墓地出发；领路，仍给玩家转头自由。与脚本原句基本一致。
- **S01**：到观星点；坐/卧姿转换后确认玩家已入位。音乐必须在玩家实际到位后开始。
- **S02**：固定观星镜头已入位；面向天，间歇向玩家侧头。保留原脚本“Biscuit / Crumb”的独特可爱感。
- **S03**：接S02；轻轻笑。避免加长停顿。
- **S04**：背景音乐渐铺；目光从玩家回到星空。不用说“我在教你天文学”。
- **S05**：接S04；看着更远处星光。天文描述为可能，不指具体未测量星距。
- **S06**：接S05；停顿后渐转向玩家。核心观念第一层。
- **S07**：音乐渐强；保持视线向上。允许弦乐开始占据空间。
- **S08**：音乐高潮前；可转头与玩家对视短暂一秒。这句话应在约01:20前说完，之后让音乐表达。
- **S09**：强奏后才说；轻微看向玩家。音乐01:19–01:33不安排密集人声。
- **S10**：接S09；侧头看玩家；手不必碰玩家。尽量在01:40之前结束，最后的音乐尾奏可带入离场。
- **S11**：观星尾声；短暂字幕。由玩家无声心声引出回家；必要时与S10时序微调。
- **S12**：进入返回路径；平稳起身恢复位移。不必抢在音乐最后高潮中说。

### 04 Day2 午餐

| 代号/落点 | English（逐字稿） | 中文对照 | 表情 | Fish Audio 表演提示 |
|---|---|---|---|---|
| L01 | Oh, look at that! It turned out wonderful. I can’t wait to try it! | 噢，你看！做得真不错。我已经等不及想尝尝啦！ | `[surprised]` | Specific genuine praise, delighted but not shouting. |
| L02 | Come sit with me. I saved you a place. | 过来和我一起坐吧。我给你留了位置呢。 | `[shy]` | Small anticipatory smile, no need to overemphasize saved. |
| L03 | Mmm… That’s really good! | 嗯……真的好好吃！ | `[joy]` | Real tasting reaction with a mouthful smile, not exaggerated eating sounds. |
| L04 | The carrots are sweet, and the tomatoes give it just the right little tang. | 胡萝卜甜甜的，番茄又带一点刚刚好的酸味。 | `[joy]` | Savouring sensory detail; brighter on sweet, delighted tiny lift on tang. |
| L05 | I haven’t had lunch like this with someone in a long time. | 我已经很久没有像这样，和别人一起吃午饭了。 | `[think]` | A tiny unplanned admission; soft trailing edge, no crying. |
| L06 | I’d almost forgotten how nice it feels. | 我都快忘了，这样有多好了。 | `[shy]` | A little surprised at her own honesty; then a genuinely warm smile. |
| L07 | Hehe. Listen to me, getting sentimental over soup. | 嘿嘿。听听我说的，居然为了汤多愁善感起来了。 | `[fun]` | Light self-conscious chuckle, release tension without erasing sincerity. |
| L08 | Thank you for making lunch with me, Sunshine. Really. | 谢谢你和我一起做这顿午饭，Sunshine。真的。 | `[shy]` | Lower volume on Really, grateful, no theatrical sentiment. |
| L09 | Mm… I think I’ll rest in my study for a little while. I had a lovely time, Sunshine. | 嗯……我想去书房稍微休息一会儿。今天中午真的很开心，Sunshine。 | `[shy]` | Warm, a little sleepy, sincerely appreciative; no ominous disappearance. |

**相应触发/动作与配音补充：**

- **L01**：烹饪完成；朝菜看一眼再看玩家。用户认可的修订候选。
- **L02**：靠近餐桌/自动落座；玩家自动吸附到对面座位。触发自动吸附时请有视觉淡入淡出。
- **L03**：第一口后；微微闭眼享受。句首的Mmm由Fish自然生成，注意评估失真。
- **L04**：接L03；看汤、对玩家露出满意笑容。依据具体菜品夸赞，不夸“做出了真正的午饭”。
- **L05**：饭吃到一半；目光落在桌上片刻。为下午的离开铺垫，不直接描述前任。
- **L06**：接L05；抬眼看玩家。她自己发现此刻很珍贵。
- **L07**：情绪收束；笑容恢复。和壁炉的sentimental形成轻巧预告，但不必使用同一语调。
- **L08**：午餐将结束；看玩家一眼。用名字确认Day1关系延续。
- **L09**：午餐结束后；离席、直接去书房（study_room），书房限制进入；厨房是公共空间，始终开放。与现有 `L_d2_free_intro_pm` 二选一或合并，不能重复说一遍“去书房”。
- **L10 已删除**：不再自动出现 `It’s quiet without her.`，不得替玩家宣告失落；此处只通过离场、空间变化与背景声变化传达短暂分离。

### 05 Day2 壁炉

| 代号/落点 | English（逐字稿） | 中文对照 | 表情 | Fish Audio 表演提示 |
|---|---|---|---|---|
| F01 | The sun’s gone down already. Where did the day go? | 太阳都已经下山啦。今天怎么过得这么快？ | `[think]` | Softly surprised by the time; warmly present, unhurried. |
| F02 | Could you light the candle? And the fire, too? | 可以帮我点上蜡烛吗？还有壁炉里的火？ | `[shy]` | Small hopeful request; keep ordinary farm-life tone, not too coy. |
| F03 | There. That’s much better. Shall we have the radio on? | 好啦，这下舒服多了。再把收音机打开，好吗？ | `[joy]` | Relaxation on better, small inviting lift at end. |
| F04 | Oh… not this one. | 噢……不要听这个。 | `[neutral]` | Brief understated discomfort; low, careful, then quickly move on. |
| F05 | Do you hear that? The radio makes the whole room feel warmer. | 你听。开着收音机，好像整个房间都更暖和了。 | `[shy]` | Gentle conversational opening; relax into the rhythm of the room. |
| F06 | These two days have been… really nice. | 这两天……真的很美好。 | `[shy]` | A little courage needed to say it; tiny vulnerability, not a confessional speech yet. |
| F07 | This afternoon, I kept thinking about our lunch. | 今天下午，我一直在想我们中午一起吃饭的事。 | `[think]` | Simple everyday recollection, like surprising herself. |
| F08 | When I was little, tea was always far too sweet. My family loved honey. | 我小时候，茶总是甜得过头。我的家人特别喜欢放蜂蜜。 | `[fun]` | Brief sunny family memory, a faint smile; no tonal crash after the fable. |
| F09 | I used to set out two cups for tea… then quietly put one away. | 以前我常常不自觉地摆上两只茶杯……然后悄悄收回一只。 | `[think]` | Warm memory turning gently hollow; pause after tea, fall on away, no sobbing. |
| F10 | Today, I didn’t have to. | 但今天，我不用了。 | `[shy]` | A whisper of happy realization; a tiny breath afterward, allow eye contact. |
| F11 | There’s a story I loved when I was little. About a deer who lived in a chestnut forest. | 我小时候特别喜欢一个故事。讲的是一只住在栗子森林里的小鹿。 | `[think]` | Gentle nostalgia, slightly brighter at deer; bedtime-story invitation, natural voice. |
| F12 | She kept two little bowls by her door. One for herself… and one for whoever might come by. | 她在门边放着两只小碗。一只给自己……另一只，给可能来做客的朋友。 | `[think]` | Soft storybook cadence without childish affectation; gentle emphasis on one for whoever. |
| F13 | She met all sorts of animals. And even when the forest was quiet, she kept that second bowl ready. | 她认识了各种各样的小动物。即使森林里很安静，她也始终把第二只碗准备好。 | `[shy]` | Warm on friends, more private and lower at quiet; no menace in second bowl. |
| F14 | I think I liked that part best. | 我想，我最喜欢的就是这一段。 | `[shy]` | Almost a confession, small self-conscious smile. |
| F15 | Someone once stayed here with me for a very long time. | 以前有一个人，在这里陪了我很久很久。 | `[think]` | Lower register, quiet tenderness, words weighed carefully; no dramatic whisper. |
| F16 | She could have gone anywhere, you know. But she stayed. | 你知道吗，她本来可以去任何地方。可她选择留下了。 | `[think]` | Pride and gratitude on stayed, not possessive triumph. |
| F17 | She’s up on the hill now. With the flowers. | 她现在在山坡上。和花儿在一起。 | `[sad]` | Very gentle grief, composed; “with the flowers” should be tender not frightening. |
| F18 | I still go up there to say goodnight. | 我现在还是会去那里，和她说声晚安。 | `[think]` | Habitual affection, not a revelation or confession. |
| F19 | Some evenings, this house feels a little too big. | 有些傍晚，我会觉得这栋房子有点太大了。 | `[neutral]` | Understatement is key; calm with a faint hollow note. |
| F20 | But then you came. | 但后来，你来了。 | `[joy]` | A clean lift out of sadness; genuine spontaneous warmth. |
| F21 | You make even the little everyday things feel important. | 你会让那些再普通不过的小事，也变得很重要。 | `[shy]` | Admiration for their attentive company; gentle intimate tone, avoid manipulation in vocal delivery. |
| F22 | The fire. The radio. You, right here. | 炉火。收音机。还有你，就在这里。 | `[think]` | Every phrase slightly closer, slower but not stretched; nearly still at right here. |
| F23 | If only it could stay like this forever. | 要是能永远这样就好了。 | `[shy]` | The real emotional peak: almost involuntary, loving, vulnerable, NO sinister emphasis on forever. |
| F24 | …Hehe. The fire’s making me sentimental. | ……嘿嘿。都是炉火，把我弄得这么多愁善感。 | `[joy]` | Tiny embarrassed laugh, quick recovery of bright habitual warmth; natural defensive smile. |
| F25 | Thank you for tonight, Sunshine. | 谢谢你今晚陪我，Sunshine。 | `[shy]` | No extra sigh, no whispered theatrical ending; one soft sincere thank-you. |
| F26 | Mm… I’m going to visit the graves on the hill. You go on to bed, okay? | 嗯……我要去山上看看那些墓。你先去睡吧，好吗？ | `[joy]` | Soft, a little tired, but still naturally familiar. |
| F27 | I like to say goodnight to them. Don’t wait up~ | 我喜欢去跟他们道声晚安。你不用等我哦～ | `[shy]` | Fond affection and gentle reassurance; no sinister wink. |

**相应触发/动作与配音补充：**

- **F01**：壁炉邀请时；栗子望向窗外。可复用旧台词思路。
- **F02**：点火前；歪头请求。点火任务仍需玩家操作。
- **F03**：点火后；舒舒服服坐下。广播新闻仍须保留。
- **F04**：听到失踪新闻后；眼神移开一瞬。保留收音机自动换台的行为。
- **F05**：收音机换台后；看火焰，不必一直直视玩家。开场即立足此刻而不是流水账。
- **F06**：接F05；微微低头。保留原句。
- **F07**：接F06；短暂微笑。把午餐分离后的失落回弹到壁炉。
- **F08**：可选：仅Day1喝茶触发；想起家人，笑出一点气音。Day1蜂蜜伏笔回应；可在F10前调整更自然。
- **F09**：接F07；眼神落向茶杯。回收Day1泡茶的杯子，也暗示旧友。
- **F10**：接F08；望向玩家、停一秒。首个微高潮，别用煽情配乐强推。
- **F11**：开始小鹿寓言；视线转向火焰。只透露书中的开头；完整稿放书房。
- **F12**：接F10；手不必比划。两只碗与两只杯子互文。
- **F13**：接F11；缓慢看火。为深夜书本藏下“等待”主题。
- **F14**：接F12；不经意看向玩家。不主动揭露朋友的去向。
- **F15**：小鹿故事之后；目光落到火边。保留原“曾经有人留下来”的重要信息。
- **F16**：接F15；笑容很轻。这里不提Sora名字。
- **F17**：接F16；看向窗外山坡方向。与Day1墓地形成回环。
- **F18**：接F17；微微呼气。为即将去墓地的离场做准备。
- **F19**：接F18；侧头看房间。不直说“你必须留下”。
- **F20**：接F19；转头望玩家。保留原句。
- **F21**：接F20；短暂移开视线、浅笑。不罗列任务；只抽象赞赏玩家的投入。
- **F22**：谈话近尾声；注视火焰，再轻轻看向玩家。保留原句。
- **F23**：高潮；眨眼稍慢，凝视玩家后移开。“forever”的歧义留给二刷。
- **F24**：F23后留1.5-2.5秒；明显恢复微笑。保留你喜欢的台词与习惯三。
- **F25**：接F24；看玩家一眼，轻轻低头。保留原句。
- **F26**：谈话结束起身；伸懒腰、收回手臂。保持书房第二天深夜调查流程。
- **F27**：出门前；自然走向门口。保留原句。

### 06 衔接与修补

| 代号/落点 | English（逐字稿） | 中文对照 | 表情 | Fish Audio 表演提示 |
|---|---|---|---|---|
| B01 | Oh! You’re awake! Good morning! | 噢！你醒啦！早上好！ | `[surprised]` | Pleased, lightly surprised; no named address. |
| B02 | I’m Kuri. This is my farm. | 我是Kuri。这是我的农场。 | `[joy]` | Simple proud introduction, friendly, unforced. |
| B03 | It’s a little dim in here. Feel free to turn on a light. | 这里有点暗。想开灯的话就开吧。 | `[think]` | Optional helpful observation, no imposed task. |
| B04 | I keep a little list on the board by the door. Just a few things that help around the farm. | 门边的板子上有我列的一张小清单。都是些对农场有帮助的小事。 | `[shy]` | Gentle practical introduction, not a full inventory readout. |
| B05 | If you find time to help with one or two, I’d really appreciate it. | 如果你有空帮我做上一两件，我真的会很感激。 | `[joy]` | Grateful and inviting, without guilt or low-pressure disclaimer. |
| B06 | My mirror! You found it! Oh, thank you! | 我的镜子！你找到了！噢，太谢谢你啦！ | `[surprised]` | Real sudden excitement, quick joyful breath; no Sunshine before graves. |
| B07 | There it is, right on the mantel. Thank you so much! | 你已经把它放在壁炉台上啦。真的太谢谢你了！ | `[joy]` | Tender gratitude, a small touched pause after mantel. |
| B08 | The writing on that card looks a little odd… I should finish cleaning first. | 那张卡上的字有点奇怪……不过还是先把打扫做完吧。 | `[玩家心声]` | NO AUDIO / subtitle only |
| B09 | Isn’t the sunshine lovely today? The vegetables always look happier in it. | 今天天气真好呀，阳光这么明媚。蔬菜晒着太阳看着都更精神了。 | `[joy]` | Sunny casual delight, not a neon sign about a nickname. |
| B10 | A little fertilizer helps them grow strong. And a good bit of sunshine, of course. | 一点肥料能让它们长得更茁壮。当然啦，还得有充足的阳光。 | `[fun]` | Teaching, smiling, matter-of-fact; sunshine naturally stressed but not winked. |
| B11 | And these are Clover and Mallow! | 这两只是Clover和Mallow！ | `[joy]` | Burst of fond recognition like greeting pets; no player-name hint. |
| B12 | …Oh wait, the field’s the other way. Hehe. | ……啊等等，田在另一边。嘿嘿。 | `[fun]` | Original sheepish, giggling sound preserved as much as possible. |
| B13 | I’m going to look after Clover for a while. Maybe I’ll introduce you properly tomorrow. | 我去照顾Clover一会儿。也许明天就能正式介绍你们认识啦。 | `[joy]` | Light affectionate promise, no big revelation. |
| B14 | Good morning, Sunshine! Did you sleep well? | 早上好，Sunshine！睡得好吗？ | `[joy][wave]` | Warm familiar greeting, a little more intimate than Day1. |
| B15 | Come find me at the pen. Clover and Mallow are waiting to meet you! | 来羊圈找我吧。Clover和Mallow正等着认识你呢！ | `[joy]` | Eager, affectionate, slightly playful. |
| B16 | This is Clover. She follows me everywhere. And Mallow’s the quiet one. | 这只是Clover。她走到哪儿都爱跟着我。Mallow就安静多啦。 | `[joy]` | Fond introductions, characterful contrast. |
| B17 | You can carry the vegetables to the kitchen in that basket, if you like. | 想的话，可以用那个篮子把蔬菜装到厨房去哦。 | `[fun]` | Practical, useful prompt, not a command. |
| B18 | Hmm, they might need one more night. We can use the vegetables in the fridge instead. | 嗯，它们可能还得再长一晚。我们先用冰箱里的蔬菜做饭吧。 | `[fun]` | No disappointment; smoothly reassuring. |
| B19 | The placemat’s right in front of you. That’s where the dish goes~ | 餐垫就在你面前。把菜放到那儿就好啦～ | `[fun]` | Patient concrete reminder, not an action promise. |
| B20 | She’s resting in the study. I’d better let her have some quiet. | 她正在书房里休息。还是让她安静待会儿吧。 | `[玩家心声]` | NO AUDIO / subtitle only |
| B21 | Knock, knock. | 咚咚。（敲门声） | `[玩家交互提示]` | NO AUDIO / played as knock SFX |
| B22 | Oh! You came to get me? Hehe… I must have lost track of time. | 噢！你是来叫我的吗？嘿嘿……我都忘了时间了。 | `[surprised]` | Genuine delighted surprise, light sleepy embarrassment. |
| B23 | There you are~ I rested longer than I meant to. Come sit by the fire with me? | 你在这儿呀～我好像休息得比想的久。来壁炉边陪我坐坐，好吗？ | `[shy]` | Soft affectionate relief, one invitation only. |
| B24 | The air’s cooler now. I always like the walk back at night. | 现在凉快多了。我一直挺喜欢晚上走回家的。 | `[think]` | Hushed, relaxed walking small-talk. |
| B25 | Sleep well, Sunshine. See you in the morning~ | 睡个好觉，Sunshine。明天早上见哦～ | `[shy]` | Warm, sleepy, near whisper but clear. |
| B26 | It gets so peaceful out here after sunset. | 太阳下山以后，这里真安静呀。 | `[think]` | Easy, almost incidental walking chatter; no melancholy emphasis. |
| B27 | There’s a little spot behind the house where the stars look especially bright. | 屋后有个小地方，从那里看星星格外清楚。 | `[shy]` | Contained excitement, a small secret to share. |
| B28 | Mind the path here. It’s easy to miss a step in the dark. | 小心这段路哦。天黑了很容易踩空。 | `[shy]` | Instinctive practical care, warm without fussing. |

**相应触发/动作与配音补充：**

- **B01**：Day1醒来；从门口到床边。删除Day1开场Sunshine称呼。
- **B02**：Day1自我介绍；面向玩家。删除You’re safe here与“叫你Sunshine”。
- **B03**：Day1换衣前；看屋内环境。开灯仍为可选。
- **B04**：Day1清扫完；看向任务板。对照具体任务类型由现有任务板决定。
- **B05**：接B04；看玩家微笑。替换“Only if you feel like it”。
- **B06**：Day1找到手镜；靠近玩家。建议镜子放置后再单独感谢。
- **B07**：镜子已放好后；目光看向壁炉台。新增镜子“放置完成”独立回调；修复当前延迟分支缺少感谢。
- **B08**：镜子放好且清扫未完；淡蓝短字幕。若玩家已破解卡片/已完成清扫则不触发。
- **B09**：Day1出门见到田地；自然看天空。首次在庄园剧情里使用sunshine作为普通名词。
- **B10**：Day1施肥；田间口头教学。Sunshine此时仍只是普通词汇。
- **B11**：Day1路过羊圈；看向两只羊。命名暂定；需作者最终确认名字拼写。
- **B12**：Day1故意绕错路；转向玩家略尴尬。完全保留原句逻辑。
- **B13**：Day1下午自由时间；走向羊圈。回收Day2见羊情节。
- **B14**：Day2开始；庄园栗子左手挥手。这里开始称呼已自然成为日常。
- **B15**：Day2上午自由时间；先走去羊圈。与Day1介绍一致。
- **B16**：Day2见羊；分别面向两只羊。需验收羊对象与性格锚点。
- **B17**：Day2田间收获后；看向篮子。篮子在场景已实现才可播。
- **B18**：Day2收获不成功；自然转向厨房。统一pantry/fridge。
- **B19**：Day2上桌超时；看向玩家和餐垫。替换No rush—I’ll carry it over myself。
- **B20**：Day2下午16:00前靠近书房；淡蓝字幕。不暴露秘密。
- **B21**：Day2下午16:00–18:00主动敲门；播放敲门SFX，不配成台词。避免把“咚咚”送TTS。
- **B22**：Day2下午敲门后；栗子开门、理头发。主动找她分支。
- **B23**：Day2下午到点自动寻找；走近玩家。未敲门分支。
- **B24**：Day1观星后回家领路；沿途偶发。实际时长以Codex测距为准。
- **B25**：Day1晚安；卧室床边。保留原句。
- **B26**：Day1泡茶后去墓地领路；途中偶发一句。不在已经抵达墓地后抢正式台词。
- **B27**：Day1从墓地去观星点的领路；路过house_rear_right附近。候选替换原随行聊天，别在短路段重复。
- **B28**：Day1观星之后回家的领路；经过屋后拐角。可与B24二选一避免连环插话。

## 4. Fish Audio S2 送审文本样例及原则

Fish S2 系列允许在句子前和句中使用 `[soft, sincere]` 等自然语言标签；但模型表情用的 `[shy]` 不应复用为Fish的表情驱动。完整、逐句的Fish输入预案见电子表格“重点对白”列。重点样例：

- **M07**：`[pleasant reminiscence] These were the first people to visit our farm. [suddenly quiet, matter-of-fact] I caught every single one of them. These were the first people to visit our farm. I caught every single one of them.`
- **G04**：`[gentle and heartfelt] I’m glad you’re here… [a little shy, warmly] Sunshine. I’m glad you’re here… Sunshine.`
- **S08**：`[wonder growing into warmth] And tonight, it reaches this little farm. [soft and personal] Right here, with you and me. And tonight, it reaches this little farm. Right here, with you and me.`
- **S10**：`[intimate, deeply sincere, a little sleepy] I’m glad we saw it together, Sunshine.`
- **L05**：`[quiet, a little wistful, very sincere] I haven’t had lunch like this with someone in a long time.`
- **F10**：`[quietly happy, relieved, sincere] Today, I didn’t have to.`
- **F18**：`[quiet, tender, matter-of-fact] I still go up there to say goodnight.`
- **F24**：`[small embarrassed giggle] Hehe. [light, smiling, self-conscious] The fire’s making me sentimental. …Hehe. The fire’s making me sentimental.`
- **F25**：`[warm, quiet, heartfelt] Thank you for tonight, Sunshine.`

**成本控制：** 先用同一参考音色对9句样例做小样；检查名字Sunshine、语速、气音与轻笑是否自然，再统一批量生成；每句保留无标签原文、声线标签、完整提示及模型版本。音乐起伏较大，先保证人声可懂，再做1–3dB短时自动duck；01:19–01:33完全无需配音也应避免过大音效。

## 5. 书房可发现的完整寓言：小鹿与栗子森林（候选）

**V0.2修改：完整寓言不再做成一本长书，而是三册短书；以下9段逐字内容仍为候选，P1-P3上册，P4-P6中册，P7-P9下册。三册独立摆在书房，非主线必读，不能替换原红书谜题。**

**写法原则：** 小鹿象征Kuri，兔子/#1、小刺猬/#2、狐狸/#3、白猫Sora/#4、小羊玩家/#5；当前书面中文正文与英文游戏版如下。壁炉只讲小鹿与第二只碗，不讲门、老去或“从未真正离开”；这些后半段必须由玩家夜间读书发现。第二任由旧版小鹿改为小刺猬，需待作者确认。

### 上册《小鹿的两只碗》——P1–P3

**P1 中文**：在一片飘着栗子香气的森林里，住着一只小鹿。她喜欢清晨的阳光、门前的野花，还有交朋友。森林里的小路弯弯曲曲，她总担心有谁第一次来时会迷路。于是，她在门口放了两只小碗：一只给自己，另一只留给可能到来的朋友。

**P1 English**: In a forest that smelled of chestnuts lived a little deer. She loved the morning sunlight, the wildflowers by her door, and making friends. The forest paths twisted and turned, and she worried that a first-time visitor might get lost. So she kept two little bowls beside her door: one for herself, and one for whoever might come along.

**P2 中文**：一天，小兔子来了。她蹦蹦跳跳，喜欢甜甜的胡萝卜。小鹿和她一起找最鲜嫩的叶子，晚上还留了一盏灯。等森林安静下来，小兔子便在柔软的草地上睡着了。小鹿轻轻收好了她用过的小碗。

**P2 English**: One day, a rabbit arrived, hopping along in search of sweet carrots. The deer showed her where the tenderest leaves grew and left a little light burning after dark. When the forest grew quiet, the rabbit fell asleep in the soft grass. The deer gently put away the bowl her friend had used.

**P3 中文**：后来，小刺猬来了。她有些怕生，总把自己缩成一个小球。小鹿每天给她讲故事，直到她愿意舒展开来。再后来，小刺猬也不再跑到林间的小路上玩了。小鹿把她喜欢的小石子留在了窗边。

**P3 English**: Later came a hedgehog. She was shy and often curled herself into a little ball. The deer told her stories each day until she dared to uncurl. In time, the hedgehog stopped coming out to play on the forest path. The deer kept her favorite little pebble by the window.

### 中册《森林尽头的门》——P4–P6

**P4 中文**：再后来，一只狐狸顺着晚风走来。他喜欢远山，常常问森林外面是什么样子。小鹿告诉他每一条小路该怎么走，也记得他最爱听的歌。直到一个没有月亮的夜晚，森林里响起急促的脚步声。天亮以后，小路又安静了。

**P4 English**: After that, a fox followed the evening wind into the woods. He loved distant mountains and often asked what lay beyond the trees. The deer knew every path and remembered the song he liked best. Then, on a moonless night, hurried footsteps echoed through the forest. By morning, the path had fallen silent again.

**P5 中文**：后来呀，一只小白猫来了。她走过浓浓的雾，找到森林尽头的一扇旧门。门外吹来很远很远的风。小白猫站在那里想了许久，最后转身，沿着小路回到了小鹿身边。小鹿什么也没问，只是悄悄把第二只小碗洗得干干净净。

**P5 English**: Then one day, a white cat arrived. She crossed the thick mist and found an old door at the edge of the forest. A wind from somewhere far away blew through it. The cat stood there a long while. At last, she turned back and followed the path to the little deer. The deer asked no questions. She simply washed the second bowl until it shone.

**P6 中文**：春去秋来，花开花落。小白猫的步子慢慢变轻，白色的毛发也渐渐失去了光泽。她最后安睡在开满鲜花的小山坡上。小鹿给她种下最喜欢的花。岁月在森林里走过了一圈又一圈，小鹿看起来却还是从前的模样。

**P6 English**: Spring followed winter, and blossoms came and went. The white cat’s steps grew slower, and her fur lost some of its shine. At last, she rested on a hill covered in flowers. The deer planted her favorite blooms there. Seasons passed through the forest again and again, yet the deer looked much as she always had.

### 下册《下一位朋友》——P7–P9

**P7 中文**：每天早晨，小鹿依旧擦亮两只小碗，坐在门前，望着那条弯弯曲曲的小路。她想，今天会有谁来呢？有时候，风把很久以前的歌送回来，她就轻轻跟着哼。

**P7 English**: Each morning, the deer polished the two little bowls and sat by her door, looking down the winding path. Who might come today? Sometimes the wind carried an old song back through the trees, and she hummed along.

**P8 中文**：你瞧，多美丽的森林呀。来过这里的朋友，似乎都留下了点什么。小鹿总记得他们的喜好，也总记得为下一位朋友摆好碗。森林里的朋友来了一只又一只，却从来没有一只真正离开过。

**P8 English**: What a beautiful forest it was. Every friend who came seemed to leave something behind. The deer remembered what each one loved, and she always set a bowl for the next visitor. Friends came to the forest, one after another. Yet somehow, not one of them had ever truly left.

**P9 中文**：嘘。你听，树叶又响了。小路那头，一只小羊正探出脑袋，好奇地望着那间亮着灯的小屋。

**P9 English**: Shh. Listen. The leaves are rustling again. At the far end of the path, a little lamb peeks out from behind the trees, curious about the cottage with the light still on.

## 6. 制作与验收待办（给Codex/美术/声音）

**场景/动作：** Menu右手挥手与结局右手挥手；庄园左手递杯/持刀/招手继续检查；草地躺姿、饭桌对坐、壁炉沙发坐姿与起身；镜子落位感谢；羊的名字对应两个具体NPC；手镜卡片提示/书房书页；书房唱片机/播放器。

**VR工程：** 预置 `PlayerAnchor_Stargaze`（仰望天）、`PlayerAnchor_Lunch`（朝栗子）、`PlayerAnchor_Fireside`（坐栗子旁），靠近触发时先用安全淡黑/遮罩过渡再瞬移玩家rig原点，保持真实头部姿态，不强行旋转HMD；锁摇杆位移与传送，保留真实头部转向。结束后解锁与站立回位；中断、追逐、跳关、重载时释放锁，避免玩家永久卡死。所有体验在VR中逐一验收晕动风险。

**剧情工程：** Menu每次入场清除按钮语音一次性标记，首次与通关后独立条件；结束A自动Credits和手动Credits冷笑话不得互相重复；Day1墓地前全局禁Sunshine称呼检索；Day2午餐上菜只提醒placemat，不执行NPC端菜；午餐后书房按既有逻辑限制进入；厨房开放且无需新门禁；书房16:00前心声、16:00–18:00敲门、到点NPC主动找玩家的分支互斥；Day2夜晚解除study block。

**声音工程：** 为Fish音频的文本、情绪标签和表情标签设独立字段；各 `.story` say 的英文、中文注释、tone保持一一映射；导出器校验tone是否真的送进Fish；TTS文件按音频ID和版本名缓存。观星按BGM播放时间而不是固定位移时长锁进度；可暂停/可跳过时确保安全过渡。音乐许可独立解决：上传的《First Step》与《重返未来：1999》Jessica EP《Catch You Now》不因购买或上传音频而自动获得游戏商用发行权；可选择取得授权或改用原创音乐。

**验收重点：** 分支快进/提前完成/没有完成任务；不同菜单访问次数；玩家不看NPC/迟到/离开VR边界；声线在低声时仍可懂；1:19–1:33高潮无台词干扰；结束Day1不越过3:00硬上限；玩家阅读寓言前不会知道小鹿的全部秘密。

## 7. 关于 Jessica 的外部参考与授权

Jessica是《重返未来：1999》中与森林、鹿意象、强烈陪伴愿望和诡异童话气质相关的角色。可借鉴的是**“渴望友谊的天真”和“不能容忍关系失控的阴影”**这一创作张力，而不是复制其角色对白或歌歌词。EP官方英文名是 **Catch You Now**，不是 Catch Me Now。参考资料： https://uttu.merui.net/profiles/jessica/ 与 https://dotgg.gg/reverse-1999/jessica-ep-catch-you-now-lyrics/ 及Fish S2官方文档 https://fish.audio/blog/fish-audio-s2-fine-grained-ai-voice-control-at-the-word-level/ 。


## 8. 给下一个操作者的执行顺序与禁止事项

**建议阶段 A（Claude规划）：** 先输出脚本节点与稳定台词ID映射图、五场吸引力目标与播放器/BGM触发、VR三种玩家Anchor生命周期、书房门禁和三册书的资源接口；核对既有实现，再估工。

**阶段 B（作者批准）：** 审核每条新英文/中文，确定 Menu、墓地、观星、午餐、壁炉的最终对白；确认Clover/Mallow与刺猬象征，指定实际午餐/壁炉BGM；再确定配音。

**阶段 C（程序/动画）：** 优先修菜单手势（右手）、VR固定视角吸附/安全退出、午餐去书房既有逻辑的演出、三册书的VR界面与晚间书房开门、敲门声及Kuri走出。

**阶段 D（音频）：** Fish Audio先小样后批量；仅向TTS发送Fish提示+英文，不发送角色表情或玩家心声；根据音频实际时长调整观星时间轴；对BGM人声ducking验收。

**阶段 E（回归）：** 首次Menu与通关后菜单多次操作、Sunshine首次命名全局检索、所有实际动作对应的夸奖/提示、VR转头与固定点解锁、书房晚间揭密、壁炉长谈在“玩家不看NPC”情况下也能推进。

**严格禁止：** 在未核对原 `.story` 的情况下替换其逻辑；把候选台词当成已发布的游戏实际台词；把Menu左右手差异解释成官方确认的两个独立NPC；给不存在的厨房门禁编程；让玩家自动承诺爱或留下；因用户上传了音乐而假定发行授权已取得。

**外部交接必看材料：** 本MD／本Excel（场景吸引力、逐句TTS、完整清单）／音乐PNG／机器可读JSON；有工程权限时仍需阅读全文和 `.story`，以实际脚本确认实现情况。
