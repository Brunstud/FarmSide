# day2.story — Day 2 "共同生活，然后第一次发现真相" (StoryMasterOutline v0.3, D2-01 .. D2-08; beat sheet: Docs/Day2_BeatSheet.md).
# Entry: d2_wake, started by the chain after Day 1's sleep transition (d1.done; SleepController already set day = 2).
# Every beat is a once story task chained by d2.* keys. Story beats are Fixed: each beat (and each step of the night
# investigation) jumps the clock (StoryMasterOutline 0.1).
# R1 pacing (Docs/Pacing_Plan.md, Progress_R1.md): two free-time blocks (free_time, the one flow speed: NpcStatsConfig freeClockMinPerSec = 3 game minutes per real second):
# morning 08:30 -> 10:30 at the sheep pen, afternoon 12:00 -> 18:00 resting in her study (D3-A). Nominal hours: D2-01 08:30,
# D2-02 10:30, D2-03 11:00, D2-04 11:30 -> 12:00, D2-05 18:00. Harvest / cooking / serving wait for one summary signal
# each (task_done:harvest, task_done:cook_soup, served:dish). D2-01 raises day_start:2 (Yunfan decides which room items reset).
# From D2-05 on nothing changes except the fireside echo reading seen.task_done.harvest.
# Lines: English, invite never command, say where things are, no pointing, no demonstrations (KuriCharacterBible 2.2 / 26 / 27).
# Each line is followed by a Chinese reference comment (中文对照). tone="..." is the Fish Audio S2 prompt.
# affection: D2-04 +8, D2-05 +20 (the story is its only writer on Day 1-2). suspicion: D2-08 only (+5 hallway / +25 study).
# P1-b commands used here: offstage / onstage <point> (she leaves and comes back unseen), goto|approach ... on_see=<task>
# (the moment she sees the player she stops and calls the task), wait_gaze (the fireside silences end when the player
# looks at her), lead ... missing=<line> (said when require= is not met), sleep.hold (in bed but not asleep yet).
# Placeholders: anim head_tilt / anim stretch (no Animator state yet), emit bgm:fireside (BGM_Player, P4),
# emit sfx:front_door (door sound, 新增 signal), emit radio:switch (Yunfan's radio changes the station).
# Signals from teammates are listed in Docs/Day2_BeatSheet.md ("需要队友的信号") and Docs/SignalCatalog.md.

var d2.wake false
var d2.morning_done false
var d2.sheep_done false
var d2.harvest_done false
# G：Day 2 收获兜底触发过（作物还没熟，用厨房的食材做饭）
var d2.harvest_skipped false
var d2.lunch_done false
var d2.afternoon_done false
var d2.fireside_done false
var d2.left false
# I-A: the player may not enter her study from the start of the fireside talk until she leaves (StudyEntryBlocker reads it)
var d2.study_blocked false
var d2.note_read false
var d2.spotted false
var d2.caught_hall false
var d2.caught_study false
var d2.done false
var sleep.hold false
# R1: optional-task echoes; d2.chopping = the chop step waits (a click then gets the fridge hint)
var did.found_d2_am false
var did.found_d2_pm false
var d2.chopping false

# ---------------------------------------------------------------- shared lines (chat= / else= / catchup=)

line L_d2_chat_morning "[joy]Smell that? The grass is still wet with dew." tone="light, breathing in the morning air"   # 闻到了吗？草上还带着露水呢。
line L_d2_chat_basket "[fun]I'd carry the basket, but I think you'd beat me there anyway~" tone="playful, teasing"   # 我本来想拎篮子的，不过你大概还是会比我先到吧~
line L_d2_chat_birds "[shy]The birds are loud today. I think they're happy you're here too." tone="soft, a little shy"   # 今天的鸟叫得好响。我想它们也很高兴你在这儿。

# ---------------------------------------------------------------- D2-01 早安 08:30

line L_d2_wake_oh "[surprised]Oh! You're up already!" tone="pleasantly surprised, bright"   # 噢！你已经醒啦！

task d2_wake once when d1.done and !d2.wake
  if day < 2
    set day 2
  end
  clock jump 8.5 0
  # R1 #008：新的一天开始。Yunfan 订阅它并决定重置哪些环境物品；剧情自己不重置任何物品，也不清任何 d1.* 状态
  emit day_start:2
  # 和 Day 1 一样从门外进来（她和门口都不在玩家视野里时瞬移；5 秒后还看得到就改成走过去）；不做敲门
  warp bedroom_door
  look player
  say L_d2_wake_oh
  # R2-P1：Day 2 起不再一律走到 bed_side：找到玩家（对话距离停下、面向玩家；玩家在床上 = 床边最近的可走处）再打招呼
  seek player
  face player
  look player
  say L_d2_wake_morning "[joy][wave]Good morning, Sunshine! Did you sleep well?" tone="warm, cheerful, a little sing-song"   # 早上好呀，Sunshine！睡得好吗？
  think P_d2_wake_morning "Morning. I slept well."   # 玩家回应（无语音）：早。睡得很好。 tone: warm, a little sleepy
  wait 0.5
  say L_d2_wake_clothes "[fun]Clothes!" tone="playful reminder, bright"   # 衣服！
  say L_d2_free_intro_am "[joy]Today I'll show you the sheep! Come find me at the pen." tone="bright, easygoing, trusting"   # 今天带你认识小羊！来羊圈找我吧。（I-A：合并 wake_pen）
  # R2-P1：板子上的清单（可选任务）今天有新的小事
  say L_d2_free_list "[shy]There are a few new things on the list today, if you feel like it." tone="light, gentle, no pressure"   # 今天清单上有几件新的小事，你想做的话。
  set d2.wake true
  look none
end

# ---------------------------------------------------------------- R1 上午自由时间 08:30 → 10:30（Flow，3 游戏分钟/秒，现实约 40 秒）
# 不领路：她自己先去羊圈（放手让玩家自己行动，本身就是信任）。提前到羊圈找她 → 立即开始照顾小羊（D2-02）；
# 10:30 还没来 → 她走来找玩家，温柔地邀请一起去看小羊。不瞬移玩家，不连续催促。

task d2_morning once when d2.wake and !d2.morning_done
  free_time d2_morning from=8.5 to=10.5 at=sheep_pen act=feed on_contact=d2_morning_found on_timeout=d2_morning_invite
  set d2.morning_done true
end

task d2_morning_found priority=routine
  face player
  look player
  say L_d2_free_found_am "[joy]Oh, you came! The lambs were wondering where you were~" tone="happy, warm, a little teasing"   # 噢，你来啦！小羊们刚才还在想你去哪儿了呢~
  reward affection 1
  set did.found_d2_am true
end

task d2_morning_invite priority=routine
  face player
  look player
  say L_d2_free_invite_am "[shy]There you are~ The lambs are so sweet this morning. Come and see them with me?" tone="soft, gentle, inviting"   # 你在这儿呀~ 今天早上小羊们特别可爱。和我一起去看看吧？
end

# ---------------------------------------------------------------- D2-02 小羊 10:30【养殖区待补充】

line L_d2_sheep_call "[fun]Over here, Sunshine! By the sheep pen~" tone="calling cheerfully across the yard"   # 这边，Sunshine！在羊圈这儿~
line L_d2_shear_nudge "[fun]Take your time — just pick whichever one is closest~" tone="patient, gentle"   # 不急——挑离你最近的那只就好~
line L_d2_sheep_fetch "[joy]There you are! Come on, they're waiting for you." tone="relieved, warm"   # 你在这儿呀！来，它们在等你呢。

task d2_sheep once when d2.morning_done and !d2.sheep_done
  # R1：名义时刻 10:30（自由时间提前结束时平滑跳过去；到点出口时已经是 10:30，跳转被跳过）
  clock jump 10.5 3
  # R1 可选任务回响：提前来找她（「看过小羊」没有现成的判定键，省略）
  if did.found_d2_am
    face player
    say L_d2_echo_found "[shy]I hoped you'd come early. The lambs did too~" tone="soft, pleased"   # 我就希望你早点来。小羊们也是~
  end
  goto sheep_pen
  # 喂羊：头顶显示 "Feeding the sheep…"（养殖任务做好前只有标签和台词）
  # P0-02: goto.failed = the point is missing / unreachable (warned in the Console); skip the feeding instead of doing it where she stands
  if !goto.failed
    act feed 5
  end
  wait_player 4 timeout=60 else=L_d2_sheep_call nudges=2
  # 玩家一直没来：她走过去接（已经在 4 米内时这两步立即完成）
  approach player 4
  lead sheep_pen near=4 back=14 else=L_d1_lead_wait catchup=L_d2_sheep_fetch
  goto sheep_pen
  if !goto.failed
    act feed 4
  end
  say L_d2_sheep_fav "[joy]This one's my favorite. She follows me everywhere." tone="fond, beaming"   # 这只是我最喜欢的。我走到哪儿她就跟到哪儿。
  wait 1.2
  # 圣经 9.1：小羊 = 被温柔照顾、命运由人安排；说得像一句再平常不过的话
  say L_d2_sheep_easy "[shy]Sheep are easy to love. They never wander off." tone="soft, content, almost dreamy"   # 小羊很容易让人爱上。它们从来不会走丢。
  wait 1.2
  face player
  look player
  # I-C: shear one sheep (Zijian's sheared:sheep, once per sheep per day; the first one completes it).
  # Already sheared earlier (latched seen.*) -> skip with an echo. No shears are mentioned: Zijian's sheep is simply selected.
  # Not done: nudge at 30 s and 60 s, at 90 s (parameter) she covers and the story goes on.
  if seen.sheared.sheep
    say L_d2_shear_already "[surprised]Oh, you've already sheared one? Look how soft that wool is~" tone="pleased, a little surprised"   # 噢，你已经剪过一只啦？这羊毛好软~
    reward affection 2
  else
    say L_d2_shear_ask "[shy]Would you like to shear one? Any of them will do~" tone="shy, inviting"   # 想不想剪一只？哪只都可以~
    wait_until seen.sheared.sheep timeout=30 else=L_d2_shear_nudge nudges=2
    if seen.sheared.sheep
      say L_d2_shear_done "[joy]Oh, look how soft! Thank you~" tone="delighted, warm"   # 噢，你看多软！谢谢你~
      reward affection 2
    else
      say L_d2_shear_later "[fun]Maybe later~" tone="easy, covering gracefully"   # 那就等会儿吧~
    end
  end
  say L_d2_sheep_field "[joy]Now — our field! I bet the carrots are ready." tone="excited, eager"   # 好啦——去我们的田里！胡萝卜肯定已经熟了。
  look none
  set d2.sheep_done true
end

# ---------------------------------------------------------------- D2-03 收获 11:00
# R1：只依赖一个汇总信号 task_done:harvest（Zijian 的农田）。玩家可能在自由时间里就收完了：先检查，已完成就跳过教学。
# 不再要求两样都拿在手上（玩家可以带自己收的菜，也可以用冰箱里的），去厨房的 lead 没有 require。

line L_d2_harvest_nudge "[fun]Just grab them by the leaves and give a little tug~ Carrots and tomatoes!" tone="encouraging, light"   # 抓住叶子轻轻一拔就好~ 胡萝卜和番茄！

task d2_harvest once when d2.sheep_done and !d2.harvest_done
  clock jump 11 3
  if seen.task_done.harvest
    # R1 可选任务回响：自由时间里已经收好了
    face player
    look player
    say L_d2_harvest_already "[surprised]You've already brought the harvest in? Look at you, Sunshine!" tone="delighted, impressed, a little proud"   # 你已经把菜收好啦？真了不起，Sunshine！
  else
    lead farm_field chat=L_d2_chat_ else=L_d1_lead_wait catchup=L_d1_lead_back
    face player
    look player
    say L_d2_harvest_first "[joy]Our first harvest!" tone="excited, proud, a little breathless"   # 我们的第一次收获！
    # R1 可选任务回响：两样都种了
    if did.sow_both
      say L_d2_echo_both "[joy]Carrots and tomatoes, side by side… I've been dreaming about both since yesterday!" tone="excited, specific, eager"   # 胡萝卜和番茄并排长着……我从昨天就一直惦记着它们俩！
    end
    say L_d2_harvest_water "[fun]Give them a little water first, then see if they're ready to come up~" tone="encouraging, hopeful"   # 先给它们浇点水，再看看能不能收了~
    # G：Zijian 的规则——施过肥一夜成熟，只浇水要两晚，未浇未施肥会萎蔫，所以作物可能还没熟。
    # 兜底（参数：下面的 timeout=30 × 3 段 ≈ 90 s 没有 task_done:harvest）：她圆场一句，改用厨房现成的食材继续（做饭不依赖收获）。
    wait_until seen.task_done.harvest timeout=30 else=L_d2_harvest_nudge nudges=2
    if seen.task_done.harvest
      say L_d2_harvest_good "[surprised]Look at the size of them! You grew these, Sunshine." tone="delighted, genuinely impressed"   # 你看它们多大！这是你种出来的，Sunshine。
    else
      set d2.harvest_skipped true
      say L_d2_harvest_later "[fun]Hmm, they need another night. Let's cook with what's in the pantry." tone="light, reassuring"   # 嗯，它们还要再长一晚。我们用储藏柜里的菜来做吧。
    end
  end
  if !d2.harvest_skipped
    say L_d2_harvest_kitchen "[joy]Let's take them to the kitchen!" tone="bright, eager"   # 我们把它们拿去厨房吧！
    # I-C: Zijian's grabbable "Harvest bag" (Harvest bag stand prefab, label HARVEST BAG) holds harvested carrots / tomatoes; there is no bag signal, so a hint only (once: this task is once)
    think P_d2_harvest_bag "…I could carry these back in the bag."   # 玩家心声（无语音）：……我可以用包把它们带回去。 tone: practical, light
  end
  lead kitchen_counter else=L_d1_lead_wait catchup=L_d1_lead_back
  set d2.harvest_done true
end

# K-B: one short line for a run of already-done teaching steps (TeachStep all=).
line L_d2_all_done "[surprised]Oh, you got ahead of me — that's all done!" tone="delighted, a little sheepish"   # 噢，你比我还快——这些都做完啦！
line L_d2_all_done_2 "[shy]You've even got the room all cosy already." tone="soft, pleasantly surprised"   # 你连房间都布置得暖暖的了。

# ---------------------------------------------------------------- D2-04 做饭、吃饭 11:30 → 12:00（口头一步一步指导，不示范）
# R1：切菜（chopped:carrot / chopped:tomato）→ 烹饪只等 task_done:cook_soup → 洗两只盘子 → 上桌只等 served:dish → 共进午餐（原样）。
# 真实的烹饪互动（下锅、开火、搅拌）照旧由厨房提供，剧情只是不逐步等待。

line L_d2_cook_nudge_chop "[fun]The knife's right beside the board~" tone="patient, gentle"   # 刀就在切菜板旁边~
line L_d2_cook_nudge_pot "[fun]Into the pot on the stove — both of them~" tone="patient, gentle"   # 都放进灶台上的锅里~
line L_d2_cook_nudge_stir "[fun]Just a few slow circles with the ladle~" tone="patient, gentle"   # 用汤勺慢慢搅几圈就好~
line L_d2_cook_nudge_stove "[fun]The knob on the front of the stove — to the right, like yesterday~" tone="patient, gentle"   # 灶台前面的旋钮——向右拧，和昨天一样~
line L_d2_cook_nudge_wash "[fun]Two plates, by the sink. A quick rinse is plenty~" tone="patient, gentle"   # 两个盘子，在水池边。冲一下就够啦~
line L_d2_cook_nudge_table "[shy]The bowl by the stove — the placemat's just there on the table~" tone="soft, hopeful"   # 灶台边那碗——餐垫就在桌上~
line L_d2_lunch_come "[shy]Come sit with me? The food's getting cold~" tone="soft, inviting"   # 来和我坐一起吧？饭菜要凉啦~
line L_d2_cook_fridge "[fun]There's carrot and tomato in the fridge too~" tone="helpful, light"   # 冰箱里也有胡萝卜和番茄哦~

line L_d2_cook_chop "[joy]Let's start by chopping them on the board here. Little pieces, so they cook fast." tone="gentle, guiding"   # 先在这块板上把它们切开。切小块，熟得快。
line L_d2_cook_chop_good "[joy]Oh, nice and even!" tone="pleased"   # 噢，切得好均匀！
line L_d2_cook_pot "[joy]Now into the pot — it's on the stove." tone="gentle, guiding"   # 现在下锅——锅在灶台上。
line L_d2_cook_stove "[joy]Then the knob to the right, just like the tea yesterday." tone="warm, remembering"   # 然后把旋钮向右拧，就像昨天泡茶那样。
line L_d2_cook_stir "[fun]Give it a little stir? The ladle's hanging right by the pot." tone="light, guiding"   # 搅一搅？汤勺就挂在锅边。
line L_d2_cook_simmer "[fun]Now we let it bubble. Smells good already~" tone="cosy, happy"   # 现在让它咕嘟一会儿。已经好香了~
line L_d2_cook_wash "[joy]While it cooks — could you rinse two plates for us? They're by the sink." tone="gentle, asking a small favour"   # 趁它在煮——能帮我们冲两个盘子吗？就在水池边。

task d2_lunch once when d2.harvest_done and !d2.lunch_done
  clock jump 11.5 3
  goto kitchen_counter
  face player
  look player
  say L_d2_cook_intro "[joy]Lunch! I'll tell you each step — you do the cooking, and I'll be your assistant." tone="playful, warm"   # 做午饭啦！我一步一步告诉你——你来做，我给你当助手。
  # K-B: teach = intro (skipped when already done) + nudges + praise; a run of already-done steps gets one short line.
  # 1 切菜（胡萝卜和番茄都切）。迟迟不切：第一次提醒冰箱里也有，第二次提醒刀；切菜期间点击她也提示冰箱（d2_fridge_hint）
  set d2.chopping true
  teach intro=L_d2_cook_chop nudge=L_d2_cook_fridge|L_d2_cook_nudge_chop wait=chopped:carrot&chopped:tomato praise=L_d2_cook_chop_good timeout=45 nudges=2 must all=L_d2_all_done
  set d2.chopping false
  # 2 烹饪：口头说明下锅、开火、搅拌，只等「菜做好了」（task_done:cook_soup）；提醒依次用三句旧提示
  teach intro=L_d2_cook_pot|L_d2_cook_stove|L_d2_cook_stir nudge=L_d2_cook_nudge_pot|L_d2_cook_nudge_stove|L_d2_cook_nudge_stir wait=task_done:cook_soup praise=L_d2_cook_simmer timeout=45 nudges=3 must all=L_d2_all_done
  # 3 洗盘子（两个：plate_1、plate_2）
  teach intro=L_d2_cook_wash nudge=L_d2_cook_nudge_wash wait=washed:plate_1&washed:plate_2 timeout=45 nudges=2 must all=L_d2_all_done
  # 4 I-C: 两个盘子都洗完后她才提示"把菜端到桌上"，只等「上桌完成」（served:dish）。
  # 玩家提前放好了（seen.served.dish 已锁存）就不再提示；迟迟不放：30 s 提醒一次，再 30 s 仍没放（共 60 s，参数）她自己圆场并继续。
  if !seen.served.dish
    say L_d2_cook_table "[joy]Now let's put it on the table — the placemat's all set~" tone="gentle, inviting, a little proud of the setup"   # 现在把菜端到桌上吧——餐垫都摆好啦~
    wait_until seen.served.dish timeout=30 else=L_d2_cook_nudge_table nudges=1
    if !seen.served.dish
      say L_d2_cook_table_skip "[fun]No rush — I'll carry it over myself~" tone="easy, covering gracefully"   # 不急——我自己端过去吧~
    end
  end
  say L_d2_cook_done "[surprised]Look at that! You made a real lunch, Sunshine." tone="delighted, proud of them"   # 你看！你做了一顿真正的午饭，Sunshine。
  # 两人在餐桌坐下吃饭
  pose sit at=dining_table
  face player
  look player
  wait_player 2.5 timeout=30 else=L_d2_lunch_come nudges=2
  act eat 6
  say L_d2_lunch_taste "[joy]Mm! The carrots are so sweet. I think they liked you." tone="happy, mouth half full"   # 嗯！胡萝卜好甜。我觉得它们喜欢你。
  think P_d2_lunch_good "It's really good."   # 玩家回应（无语音）：真好吃。 tone: warm, honest
  wait 0.9
  say L_d2_lunch_two "[think]I haven't cooked for two in a while." tone="wistful, almost to herself, a small pause before 'a while'"   # 我有一阵子没有做两个人的饭了。（合并 lunch_while）
  think P_d2_lunch_glad "I'm glad I'm here."   # 玩家回应（无语音）：我很高兴在这儿。 tone: gentle, sincere
  wait 0.5
  # 习惯三：迅速重新微笑
  say L_d2_lunch_more "[joy]Hehe. Eat up! There's plenty more in the pot." tone="bright again, quickly cheerful"   # 嘿嘿。多吃点！锅里还有好多。
  act eat 6
  reward affection 8
  # D3-A：午餐结束 12:00（不再占 13:00–15:00）
  clock jump 12 3
  pose stand
  set d2.lunch_done true
end

# 切菜时玩家点击她（#005 点击入口；现在用调试面板的 npc:click）：提示冰箱里也有
task d2_fridge_hint priority=reaction interrupt=story cooldown=20 on=npc:click when d2.chopping
  face player
  say L_d2_cook_fridge
end

# ---------------------------------------------------------------- R1 下午自由时间 12:00 → 18:00（Flow，3 游戏分钟/秒，现实 2 分钟）
# 她有点累，去书房坐着休息；玩家独处，可以整理房屋、浇花、探索，有机会注意到异常。进书房 = 心声；3 秒后还在里面 = 硬闯，
# 她温和地把玩家领出来（reactions.story：react_study_resting / react_study_intrude / study_walk_out），自由时间继续。
# 在书房里不算「找到她」（no_contact_in=study）；在门口等处被她看见、或点击她 = 找到她。两个出口都接 D2-05。

task d2_afternoon once when d2.lunch_done and !d2.afternoon_done
  face player
  look player
  say L_d2_free_intro_pm "[shy]Mm… I'm a little tired. I think I'll rest in my study for a while. Make yourself at home~" tone="soft, a little sleepy, content"   # 嗯……我有点累了。我去书房休息一会儿。你随意哦~
  look none
  free_time d2_afternoon from=12 to=18 at=study_room act=rest pose=sit no_contact_in=study on_contact=d2_afternoon_found on_timeout=d2_afternoon_invite
  set d2.afternoon_done true
end

task d2_afternoon_found priority=routine
  face player
  look player
  say L_d2_free_found_pm "[shy]Oh — you came to get me? Hehe, I must have dozed off." tone="sleepy, pleasantly surprised, warm"   # 噢——你来叫我啦？嘿嘿，我好像打了个盹。
  reward affection 1
  set did.found_d2_pm true
end

task d2_afternoon_invite priority=routine
  face player
  look player
  say L_d2_free_invite_pm "[shy]There you are~ I rested longer than I meant to. Will you sit by the fire with me for a while?" tone="soft, warm, gently inviting"   # 你在这儿呀~ 我休息得比想的久了点。陪我在壁炉边坐一会儿好吗？
end

# ---------------------------------------------------------------- D2-05 壁炉长谈 18:00 ⭐⭐ 全篇最大的高峰
# 节奏：点蜡烛 → 点壁炉 → 开收音机（BGM）→ 新闻插播，她轻声一句，收音机自己换台 → 六段长谈。
# 每段之后沉默 5–10 秒（共 6 次，最后一次在 "forever" 之后）：先 wait 5，再 wait_gaze timeout=5（玩家看向她就提前结束 = "用视线回应"）。
# 第一段只提真实发生过的事（seen.* / d1.*）。不说 Sora 的名字，不暴露囚禁真相（圣经 26.6、29）。

line L_d2_fire_come "[shy]Come sit by the fire with me?" tone="soft, inviting"   # 来壁炉边陪我坐坐吧？
line L_d2_fire_nudge_candle "[shy]There's a candle on the mantel, and matches right beside it~" tone="soft, patient"   # 壁炉台上有蜡烛，火柴就在旁边~
line L_d2_fire_nudge_fire "[shy]The fireplace too, if you don't mind? The logs are already in~" tone="soft, patient"   # 壁炉也点上好吗？木柴已经放好了~
line L_d2_fire_nudge_radio "[shy]The radio, too? It's just over there on the shelf~" tone="soft, patient"   # 收音机也打开吧？就在那边的架子上~

line L_d2_fire_ask "[shy]Could you light a candle? And the fireplace, too?" tone="hesitant, hopeful, a little shy"   # 能点一支蜡烛吗？壁炉也点上？
line L_d2_fire_radio "[joy]There. Isn't that cosy? Could you turn on the radio too?" tone="warm, settling in, asking a small favour"   # 好了。是不是很温暖？能把收音机也打开吗？

task d2_fireside once when d2.afternoon_done and !d2.fireside_done
  if day < 2
    set day 2
  end
  # I-A: the study is closed to the player while she talks (cleared in d2_leave; StudyEntryBlocker also clears it if this task dies)
  set d2.study_blocked true
  clock jump 18
  face player
  say L_d2_fire_evening "[think]The sun's going down already. Where does the day go?" tone="soft, a little wistful"   # 太阳已经要下山了。一天怎么过得这么快？
  lead fireplace else=L_d1_lead_wait catchup=L_d1_lead_back
  pose sit at=fireplace
  face player
  look player
  wait_player 3 timeout=30 else=L_d2_fire_come nudges=2
  # 圣经 7.1 习惯一：请求前微微歪头（待动画）
  anim head_tilt
  # K-B: teach (skips itself when done); candle -> fireplace -> radio. Nudges as before.
  teach intro=L_d2_fire_ask nudge=L_d2_fire_nudge_candle wait=candle_lit:* timeout=40 nudges=2 all=L_d2_all_done_2
  teach nudge=L_d2_fire_nudge_fire wait=task_done:light_fire timeout=40 nudges=2 must all=L_d2_all_done_2
  # I-A: "Mm. Lovely." and "There. Isn't that cosy?" merged into the radio request
  teach intro=L_d2_fire_radio nudge=L_d2_fire_nudge_radio wait=radio_on timeout=40 nudges=2 must all=L_d2_all_done_2
  # 收音机音乐（BGM_Player 订阅，P4 占位）
  emit bgm:fireside
  # I-C: StoryBgmController's fireside cue (start here, end when she leaves in d2_leave)
  emit fireside:start
  # 新闻插播："…still no word on the missing—"（收音机自己的音频，Yunfan）。她不用走过去，收音机自己换台
  wait 4
  say L_d2_radio_notthis "[neutral]Oh, not this one…" tone="quiet, soft, a little tired"   # 噢，不要这个……
  emit radio:switch
  wait 0.6

  # ── ① 回顾这两天（只说真实发生过的事；I-A：手镜台词按"放没放"二选一）
  say L_d2_talk_nice "[shy]These two days have been… really nice." tone="soft, a little nervous, sincere"   # 这两天……真的很好。
  if seen.item_placed.hand_mirror.fireplace
    say L_d2_talk_mirror_mantel "[joy]And my mirror — right on the mantel where you put it." tone="warm, pleased"   # 还有我的镜子——就在你放的壁炉台上。
  else
    if seen.item_found.hand_mirror
      say L_d2_talk_mirror "[fun]You found my mirror on your first morning. I'd given up on it." tone="fond, gently amused"   # 你第一天早上就找到了我的镜子。我本来都放弃了。
    end
  end
  if seen.sowed.carrot
    if seen.task_done.harvest
      say L_d2_talk_carrots "[joy]We planted carrots, and today we ate them. It's never been so fast." tone="delighted, a little wondering"   # 我们种下胡萝卜，今天就吃到了。以前从来没有这么快。
    else
      say L_d2_talk_planted "[joy]We planted carrots together. I keep thinking of them growing in the dark." tone="dreamy, happy"   # 我们一起种了胡萝卜。我老想着它们在黑暗里长大。
    end
  end
  think P_d2_fire_metoo "…Me too."   # 玩家回应（无语音）：……我也是。 tone: soft, sincere
  wait 1.5
  wait_gaze timeout=3

  # ── ② 她的回忆（圣经 10.2：下午茶、小羊第一次站起来）
  say L_d2_talk_teatime "[think]When I was little, we had tea here every afternoon. Always too much honey." tone="remembering, slow, warm, smiling at the memory"   # 我小时候，每天下午都在这儿喝茶。蜂蜜总是放太多。（合并 talk_honey）
  say L_d2_talk_lamb "[joy]My first lamb couldn't stand. I sat with her all night, and by morning she did." tone="tender, storytelling"   # 我的第一只小羊站不起来。我陪了她一整夜，早上她就站起来了。（合并 talk_lamb_night）
  say L_d2_talk_lamb_always "[think]That's when I decided I'd always look after things. So no one's alone." tone="thoughtful, gentle, certain"   # 就是那时候我决定要一直照顾好身边的一切。这样就没有谁会孤单。
  think P_d2_fire_thanks "Thank you for telling me."   # 玩家回应（无语音）：谢谢你告诉我。 tone: gentle, grateful
  wait 1.5
  wait_gaze timeout=3

  # ── ③ 孤独（I-A：winter / snow 删除，留下两只杯子）
  say L_d2_talk_cups "[think]Some days I set out two cups without thinking… then put one back." tone="quiet, a small self-conscious laugh"   # 有时候我会不自觉地摆出两只杯子……然后再放回一只。
  say L_d2_talk_used "[neutral]You get used to it. …Mostly." tone="light on the surface, sad underneath"   # 会习惯的。……大部分时候。
  think P_d2_fire_lonely "…That sounds lonely."   # 玩家回应（无语音）：……听起来好孤单。 tone: soft, sympathetic
  wait 1.5
  wait_gaze timeout=3

  # ── ④ 曾经有人陪过她（暗指 Sora，不说名字；radio_sleep 删除）
  say L_d2_talk_someone "[think]Someone stayed with me once. For a very long time." tone="slow, careful, tender"   # 曾经有个人陪过我。很久很久。
  say L_d2_talk_stayed "[think]She could have gone anywhere, you know. But she stayed." tone="quiet, proud, holding on to it"   # 你知道吗，她本来可以去任何地方的。但她留下来了。
  say L_d2_talk_hill "[sad]She's up on the hill now. With the flowers." tone="very soft, calm, not crying"   # 她现在在山坡上。和花在一起。
  think P_d2_fire_what "…What happened to her?"   # 玩家回应（无语音）：……她后来怎么了？ tone: gentle, curious
  wait 1.5
  wait_gaze timeout=3

  # ── ⑤ 欣赏玩家，害羞地移开视线（圣经 7.3；smiled 删除）
  say L_d2_talk_then_you "[joy]But then you came." tone="warm, the mood lifting"   # 可是后来，你来了。
  say L_d2_talk_careful "[shy]You do the little things I ask so carefully. Like they matter." tone="sincere, admiring"   # 我请你做的小事，你都做得那么认真。好像它们很重要一样。
  # 害羞：短暂移开视线，再看回来
  look none
  wait 0.8
  say L_d2_talk_strange "[shy]…Sorry. That was a strange thing to say." tone="embarrassed, a small laugh"   # ……对不起。这话说得有点奇怪。
  look player
  think P_d2_fire_alright "It's alright."   # 玩家回应（无语音）：没关系。 tone: warm, reassuring
  wait 1.5
  wait_gaze timeout=3

  # ── ⑥ "永远"
  say L_d2_talk_this "[think]The fire. The radio. You, right here." tone="slow, savouring each word"   # 炉火。收音机。还有你，就在这里。
  say L_d2_talk_forever "[shy]If only it could stay like this forever." tone="soft, longing, completely sincere"   # 要是能永远这样就好了。
  # 这句之后的沉默最重要：玩家看向她，就是回答（I-A：再加一句极短的字幕回应）
  think P_d2_fire_here "…I'm here."   # 玩家回应（无语音）：……我在这儿。 tone: quiet, tender
  wait 1.5
  wait_gaze timeout=3
  # 习惯三：迅速重新微笑
  say L_d2_talk_sentimental "[joy]…Hehe. The fire's making me sentimental." tone="light again, a little embarrassed"   # ……嘿嘿。都是炉火让我变得多愁善感了。
  say L_d2_talk_thanks "[shy]Thank you for tonight, Sunshine." tone="warm, quiet, heartfelt"   # 谢谢你今晚陪我，Sunshine。
  reward affection 20
  set d2.fireside_done true
end

# ---------------------------------------------------------------- D2-06 她离开 22:00

task d2_leave once when d2.fireside_done and !d2.left
  wait 1.2
  clock jump 22
  pose stand
  # 伸懒腰（待动画）
  anim stretch
  face player
  look player
  say L_d2_leave_graves "[joy]Mm… I'm going to visit the graves on the hill. You go on to bed, okay?" tone="sleepy, gentle, matter-of-fact"   # 嗯……我要去山上看看那些墓。你先去睡吧，好吗？
  say L_d2_leave_goodnight "[shy]I like to say goodnight to them. Don't wait up~" tone="soft, fond"   # 我喜欢去跟他们道个晚安。不用等我~
  # I-A: she is leaving: the study is open again (the key and the safe come later at night)
  set d2.study_blocked false
  emit fireside:end
  # 深夜：纸条读到之前，床不能用来睡觉（点床时 react_bed_refused 的心声）
  set bed_locked true
  emit bed:locked
  look none
  goto farmhouse_door
  # 玩家的心声（她出门的时候）
  # I-A: latched seen.* — a player who already used the mirror on the card does not get the pointer again
  if !seen.clue.mirror_card
    think L_d2_think_mirror "…That mirror. And the card on the fireplace." nowait   # ……那面镜子。还有壁炉上的卡片。
  end
  set d2.left true
  goto cemetery
  # 离场：到了墓地，在玩家看不见时隐藏（不阻塞，调查马上开始）
  offstage
end

# ---------------------------------------------------------------- D2-07 深夜调查（玩家独立行动；Fixed，每推进一步跳一次时间）
# 每步卡住时给一句心声提示作为保底（think，不用她的声音：她不在）。线索的具体摆放【待补充】，提示措辞到时再对。

task d2_investigate once when d2.left and !d2.note_read
  if day < 2
    set day 2
  end
  # 跳转 / 读档进来时她可能还在场：先走到墓地再离场
  if !npc.offstage
    goto cemetery
    offstage
  end
  set bed_locked true
  emit bed:locked
  set d2.study_blocked false
  # I-A: every step below reads the latched seen.* keys, so anything the player already did is skipped without waiting
  # 1 用手镜照壁炉卡片
  wait_until seen.clue.mirror_card timeout=90
  if !seen.clue.mirror_card
    think L_d2_hint_mirror "That card on the fireplace… the writing looks backwards. And her mirror's right there."   # 壁炉上那张卡片……字好像是反的。她的镜子就在旁边。
  end
  wait_until seen.clue.mirror_card
  clock jump 22.5 2
  # 2 抽出红书
  wait_until seen.clue.red_book timeout=90
  if !seen.clue.red_book
    think L_d2_hint_book "A red book… there was one on the shelf, wasn't there?"   # 一本红色的书……书架上好像有一本？
  end
  wait_until seen.clue.red_book
  clock jump 23 2
  # 3 回卧室关上八音盒，弹出书房钥匙
  wait_until seen.item_pickup.study_key timeout=90
  if !seen.item_pickup.study_key
    think L_d2_hint_musicbox "The music box in my room… it's still playing."   # 我房间里的八音盒……还在响。
  end
  wait_until seen.item_pickup.study_key
  clock jump 23.33 2
  # 4 进入书房（StoryZone study：enter:study，player.in.study；玩家在里面才算）
  wait_until player.in.study or seen.task_done.safe_opened timeout=90
  if !player.in.study and !seen.task_done.safe_opened
    think L_d2_hint_study "This key… it has to be for her study."   # 这把钥匙……一定是她书房的。
  end
  wait_until player.in.study or seen.task_done.safe_opened
  # 心声要委婉，不能让玩家太早起疑（保险箱已经开过就不再说）
  if !seen.task_done.safe_opened
    think L_d2_think_study "It's getting late… she'll be back soon. I shouldn't be poking around her room. Just a quick look."   # 已经很晚了……她快回来了。我不该在她房间里乱翻的。就看一眼。
  end
  clock jump 23.67 2
  # 5 解谜，打开保险箱
  wait_until seen.task_done.safe_opened timeout=120
  if !seen.task_done.safe_opened
    think L_d2_hint_safe "A safe… the numbers must be written down somewhere in here."   # 一个保险箱……密码一定写在这房间的某个地方。
  end
  wait_until seen.task_done.safe_opened
  clock jump 0 2
  # 6 读到纸条（保险箱里：前任们的照片、终身合同、逃生地图和前任留下的纸条；纸条道具上第三条加粗）
  wait_until seen.clue.safe_note timeout=60
  if !seen.clue.safe_note
    think L_d2_hint_note "There's a folded note under the photos."   # 照片下面压着一张折起来的纸条。
  end
  wait_until seen.clue.safe_note
  # 玩家在心里读纸条（字幕不支持粗体：第三条单独一句、停顿来强调；粗体在纸条道具上）
  think L_d2_note_head "There are three things you need to do:"   # 你需要做三件事：
  think L_d2_note_one "One. Keep what you found in the study a secret."   # 一、对你在书房里发现的东西保密。
  think L_d2_note_two "Two. Put the fuse back in the cellar."   # 二、把保险丝装回地下室。
  wait 1.5
  think L_d2_note_three "Three. Suspect Kuri. But never make her your enemy."   # 三、怀疑栗子。但永远不要和她为敌。
  set d2.note_read true
end

# ---------------------------------------------------------------- D2-08 她回来（00:10）
# 路线 cemetery → farmhouse_door → bed_side（先看一眼玩家）→ study_room。路上一直看（goto … on_see=d2_spotted）：
# 看到玩家就停下、按玩家所在的地方处理（d2_spotted）；只是警告，不回检查点。

task d2_return once when d2.note_read and !d2.done
  if day < 2
    set day 2
  end
  # 远处的开门声（占位音效，新增信号 sfx:front_door）
  emit sfx:front_door
  think L_d2_think_back "She's back. I need to get to my room — now." nowait   # 她回来了。我得马上回房间——现在。
  # 床可以用了；但躺下以后先不睡着，等她来看过（sleep.hold）
  set bed_locked false
  emit bed:unlocked
  set sleep.hold true
  clock jump 0.17 2
  # 回场：在玩家看不见时出现在墓地
  onstage cemetery
  goto farmhouse_door on_see=d2_spotted
  if !d2.spotted
    goto bed_side on_see=d2_spotted
  end
  if !d2.spotted
    # 到了床边还没看到玩家：玩家在床上就轻声晚安；不在就去找
    if player_in_bed
      call d2_goodnight_soft
    else
      approach player 2 on_see=d2_spotted
      if !d2.spotted
        call d2_spotted
      end
    end
  end
  # 被看到以后：话变少、一直注视玩家，但仍劝睡（她站在原地看着你去睡）
  if d2.caught_hall or d2.caught_study
    face player
    look player
  end
  # 睡前约束同 0.4（已经在床上 = 立刻入睡）
  set sleep.hold false
  call bedtime_drowsy
  # 睡眠转场在黑屏中把 day 加 1（→ 3），然后发 player_awake；mode.free 随 day >= 3 变 true，早安由 react_good_morning 负责
  wait_until day >= 3 timeout=90
  if day < 3
    set day 3
  end
  # Day 3 入口：D3-A 起时间流速由代码设置——进入自由模式（day >= 3）时 NpcDirector 以 NpcStatsConfig 的 freeClockMinPerSec（3 游戏分钟/秒）开始流动，这里不再写死。
  # TODO(P2)：D3-00 早安后第一次领路到任务板（task_board_kuri）
  set d2.done true
end

# 回场途中看到玩家（on_see 调用；priority=routine = 只能被 call）。按玩家在哪里分支。
task d2_spotted priority=routine
  set d2.spotted true
  if player.in.study
    # 书房里：突然安静（圣经 7.1 习惯二），1 秒后才开口；表情严肃
    face player
    look player
    wait 1
    say L_d2_caught_what "[neutral]…What are you doing in here?" tone="very quiet, flat, completely still"   # ……你在这里做什么？
    wait 1.2
    say L_d2_caught_late "[neutral]It's late. You should be asleep." tone="calm, serious, no smile at all"   # 很晚了。你应该在睡觉。
    reward suspicion 25
    set d2.caught_study true
  else
    if player_in_bed
      call d2_goodnight_soft
    else
      if player.in.bedroom
        # 已经回到自己房间，只是还没躺下：不算可疑
        face player
        look player
        say L_d2_return_room "[fun]Oh — still up? Into bed with you, sleepyhead~" tone="soft, sleepy, teasing"   # 噢——还没睡呀？快上床吧，小瞌睡虫~
        look none
        goto study_room
      else
        # 走廊或卧室外：温和地催睡
        face player
        look player
        say L_d2_caught_hall "[surprised]Sunshine? It's so late. Off to bed, okay?" tone="gentle, a little surprised, soft"   # Sunshine？已经这么晚了。快去睡吧，好吗？
        wait 1
        say L_d2_caught_watch "[neutral]Go on. I'll wait." tone="soft but flat, watching closely"   # 去吧。我等着。
        reward suspicion 5
        set d2.caught_hall true
      end
    end
  end
end

# 玩家已经在床上：走到床边，轻声晚安，然后回书房
task d2_goodnight_soft priority=routine
  goto bed_side
  face player
  look player
  wait 1
  say L_d2_goodnight_soft "[shy]Goodnight, Sunshine." tone="whispering, tender, careful not to wake them"   # 晚安，Sunshine。
  wait 1
  look none
  set sleep.hold false
  goto study_room
end
