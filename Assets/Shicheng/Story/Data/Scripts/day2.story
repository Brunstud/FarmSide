# day2.story — Day 2 "共同生活，然后第一次发现真相" (StoryMasterOutline v0.3, D2-01 .. D2-08; beat sheet: Docs/Day2_BeatSheet.md).
# Entry: d2_wake, started by the chain after Day 1's sleep transition (d1.done; SleepController already set day = 2).
# Every beat is a once story task chained by d2.* keys. Story beats are Fixed: each beat (and each step of the night
# investigation) jumps the clock (StoryMasterOutline 0.1).
# R1 pacing (Docs/Pacing_Plan.md, Progress_R1.md): two free-time blocks (free_time, the one flow speed: NpcStatsConfig freeClockMinPerSec = 3 game minutes per real second):
# morning 08:30 -> 10:30 at the sheep pen, afternoon 12:00 -> 18:00 resting in her study (D3-A). Nominal hours: D2-01 08:30,
# D2-02 10:30, D2-03 11:00, D2-04 11:30 -> 12:00, D2-05 18:00. Harvest / cooking / serving wait for one summary signal
# each (task_done:harvest, task_done:cook_soup, served:dish). D2-01 raises day_start:2 (Yunfan decides which room items reset).
# S5 (V0.2, Docs/Design/V02_Diff.md): lunch and fireside talks rewritten; the player's feelings are never spoken for them.
# Lines: English, invite never command, say where things are, no pointing, no demonstrations (KuriCharacterBible 2.2 / 26 / 27).
# Each line is followed by a Chinese reference comment (中文对照). tone="..." is the Fish Audio S2 prompt.
# affection: D2-04 +8, D2-05 +20 (the story is its only writer on Day 1-2). suspicion: D2-08 only (+5 hallway / +25 study; +5 per ignored plea in d2_bed_nag, three pleas = +15 at most).
# P1-b commands used here: offstage / onstage <point> (she leaves and comes back unseen), goto|approach ... on_see=<task>
# (the moment she sees the player she stops and calls the task), wait_gaze (the fireside silences end when the player
# looks at her), lead ... missing=<line> (said when require= is not met), sleep.hold (in bed but not asleep yet).
# Placeholders: anim head_tilt / anim stretch (no Animator state yet), emit bgm:fireside (BGM_Player, P4),
# emit sfx:front_door (door sound, 新增 signal), emit radio:switch (Yunfan's radio changes the station).
# Signals from teammates are listed in Docs/Day2_BeatSheet.md ("需要队友的信号") and Docs/SignalCatalog.md.

var d2.wake false
var d2.dressed false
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
# worried bedtime persuasion (d2_bed_nag): she showed the drowsy vignette herself / already asked for sleep:request herself
var d2.nag_drowsy false
var d2.nag_slept false
var d2.done false
var d2.escape false
var sleep.hold false
# R1: optional-task echoes; d2.chopping = the chop step waits (a click then gets the fridge hint)
var did.found_d2_am false
var did.found_d2_pm false
var d2.chopping false

# ---------------------------------------------------------------- shared lines (chat= / else= / catchup=)

line L_d2_chat_morning "[joy]Smell that? The grass is still wet with dew." tone="light, breathing in the morning air"   # 闻到了吗？草上还带着露水呢。
line L_d2_chat_basket "[fun]I'd carry the basket, but I think you'd beat me there anyway~" tone="playful, teasing"   # 我本来想拎篮子的，不过你大概还是会比我先到吧~
line L_d2_chat_birds "[shy]The birds are loud today. I think they're happy you're here too." tone="soft, a little shy"   # 今天的鸟叫得好响。我想它们也很高兴你在这儿。
line L_d2_chat_soup "[joy]Fresh carrots and tomatoes make the best soup — wait till you smell it simmering." tone="warm, eager, lightly teasing"   # 新鲜的胡萝卜和番茄炖汤最香了——等会儿闻到锅里的味道你就知道了。
line L_d2_chat_familiar "[shy]You're already walking around here like you know every corner of the yard." tone="soft, fond, quietly pleased"   # 你走起路来，已经像熟悉院子里每个角落一样啦。

# ---------------------------------------------------------------- D2-01 早安 08:30

line L_d2_wake_oh "[surprised]Oh! You're up already!" tone="pleasantly surprised, bright"   # 噢！你已经醒啦！

# V0.5 #10: remembers that the player already changed today (the wardrobe's daily task_done:get_dressed); read by d2_wake below.
task d2_player_dressed priority=reaction on=task_done:get_dressed when d1.done and !d2.wake
  set d2.dressed true
end

task d2_wake once when d1.done and !d2.wake
  if day < 2
    set day 2
  end
  clock jump 8.5 0
  # R1 #008：新的一天开始。Yunfan 订阅它并决定重置哪些环境物品；剧情自己不重置任何物品，也不清任何 d1.* 状态
  emit day_start:2
  # 和 Day 1 一样从门外进来（她和门口都不在玩家视野里时瞬移；5 秒后还看得到就改成走过去）；不做敲门
  warp bedroom_door reason=Day2Morning
  look player
  say L_d2_wake_oh
  # R2-P1：Day 2 起不再一律走到 bed_side：找到玩家（对话距离停下、面向玩家；玩家在床上 = 床边最近的可走处）再打招呼
  seek player
  face player
  look player
  # S5 (B14): the farm's Kuri waves with her left hand (state WaveLeft = the right-hand wave mirrored; missing = a nod if any + her smile)
  anim waveleft
  say L_d2_wake_morning "[joy][wave]Good morning, Sunshine! Did you sleep well?" tone="warm, cheerful, a little sing-song"   # 早上好呀，Sunshine！睡得好吗？
  wait 0.5
  # V0.5 #10: only while the player has not put the work clothes on yet today (d2.dressed, set by d2_player_dressed from the existing
  # task_done:get_dressed signal; seen.task_done.get_dressed is latched from Day 1 so it cannot be used). Skipped silently otherwise.
  if !d2.dressed
    say L_d2_wake_clothes "[fun]Oh, and your work clothes! Can't have you tending sheep in your pajamas~!" tone="playful, lightly teasing, bright and affectionate, with a smile"   # 噢，还有工作服！总不能穿着睡衣去照顾小羊吧～！
  end
  say L_d2_free_intro_am "[joy]Come find me at the pen. Clover and Mallow are waiting to meet you!" tone="eager, affectionate, slightly playful"   # 来羊圈找我吧。Clover 和 Mallow 正等着认识你呢！（B15）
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
  # V1.0: BGM "Cattails" while the sheep are tended (StoryBgmController cue sheep_care; it ends with task_done:d2_sheep)
  emit sheep_care:start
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
  look obj:Sheep_Clover
  say L_d2_sheep_fav "[joy]This is Clover. She follows me everywhere. And Mallow's the quiet one." tone="fond introductions, characterful contrast"   # 这只是 Clover。她走到哪儿都爱跟着我。Mallow 就安静多啦。（B16）
  look obj:Sheep_Mallow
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
# R2-B: DISABLED steps (ids kept so the lines.csv rows and the voice file stay valid; nothing plays them):
#   L_d2_harvest_water = the "water them a little more" step (watering is no longer part of the lesson);
#   L_d2_harvest_bag   = the old bag hint, merged into the one basket hint below.
line L_d2_harvest_water "[fun]Give them a little water first, then see if they're ready to come up~" tone="encouraging, hopeful"   # 先给它们浇点水，再看看能不能收了~（R2-B 已禁用）
line L_d2_harvest_bag "[fun]You can carry the vegetables to the kitchen in that bag, if you like." tone="practical, useful prompt, not a command"   # 想的话，可以用那个袋子把蔬菜带到厨房去哦。（R2-B 已禁用，并入下一句）
# R2-B (pending: no voice yet): the one merged hint after the harvest
line L_d2_harvest_basket "[fun]The vegetables on the table can go into the basket, so you can carry them back." tone="practical, useful prompt, not a command"   # 桌上收获的菜可以用篮子装起来带回去。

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
    # R2-B: the "give them a little water" step is disabled (L_d2_harvest_water is only declared above); she goes straight to waiting for the harvest.
    # G：Zijian 的规则——施过肥一夜成熟，只浇水要两晚，未浇未施肥会萎蔫，所以作物可能还没熟。
    # 兜底（参数：下面的 timeout=30 × 3 段 ≈ 90 s 没有 task_done:harvest）：她圆场一句，改用厨房现成的食材继续（做饭不依赖收获）。
    wait_until seen.task_done.harvest timeout=30 else=L_d2_harvest_nudge nudges=2
    if seen.task_done.harvest
      say L_d2_harvest_good "[surprised]Look at the size of them! You grew these, Sunshine." tone="delighted, genuinely impressed"   # 你看它们多大！这是你种出来的，Sunshine。
      # B17 / R2-B: the one merged hint (basket; Zijian's object is the grabbable HARVEST BAG beside the field, no bag signal: a hint only)
      say L_d2_harvest_basket
    else
      set d2.harvest_skipped true
      say L_d2_harvest_later "[fun]Hmm, they might need one more night. We can use the vegetables in the fridge instead." tone="no disappointment, smoothly reassuring"   # 嗯，它们可能还得再长一晚。我们先用冰箱里的蔬菜做饭吧。（B18）
    end
  end
  if !d2.harvest_skipped
    say L_d2_harvest_kitchen "[joy]Let's take them to the kitchen!" tone="bright, eager"   # 我们把它们拿去厨房吧！
  end
  lead kitchen_counter chat=L_d2_chat_ else=L_d1_lead_wait catchup=L_d1_lead_back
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
# R2-B: DISABLED guidance "turn on the stove" (L_d2_cook_stove / L_d2_cook_nudge_stove stay declared, nothing plays them): Yunfan's SoupPot
# only needs the chopped ingredients, the salt and the stir; the stove is not part of it.
# R2-B (pending: no voice yet): the new "salt first" guidance, between putting it in the pot and the stir
line L_d2_cook_salt "[joy]Next, a little salt. The shaker's in the cabinet beside the stove." tone="gentle, guiding"   # 接着撒一点盐。盐罐在灶台旁边的柜子里。
line L_d2_cook_nudge_salt "[fun]Just a sprinkle of salt over the pot before you stir~" tone="patient, gentle"   # 搅之前先往锅里撒一点盐~
line L_d2_cook_wash "[joy]Could you rinse two plates for us first? They're by the sink." tone="gentle, asking a small favour"   # 能先帮我们冲两个盘子吗？就在水池边。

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
  # 2 烹饪：口头说明下锅、开火、搅拌，只等「菜做好了」（task_done:cook_soup）；提醒依次用三句旧提示。
  # S5 (L01)：must = 走到下一行时菜一定已经做好了，所以夸奖只会在做完菜之后说
  teach intro=L_d2_cook_pot|L_d2_cook_salt|L_d2_cook_stir nudge=L_d2_cook_nudge_pot|L_d2_cook_nudge_salt|L_d2_cook_nudge_stir wait=task_done:cook_soup timeout=45 nudges=3 must all=L_d2_all_done
  face player
  say L_d2_cook_done "[surprised]Oh, look at that! It turned out wonderful. I can't wait to try it!" tone="specific genuine praise, delighted but not shouting"   # 噢，你看！做得真不错。我已经等不及想尝尝啦！
  # 3 洗盘子（两个：plate_1、plate_2）
  teach intro=L_d2_cook_wash nudge=L_d2_cook_nudge_wash wait=washed:plate_1&washed:plate_2 timeout=45 nudges=2 must all=L_d2_all_done
  # 4 I-C: 两个盘子都洗完后她才提示"把菜端到桌上"，只等「上桌完成」（served:dish）。
  # 玩家提前放好了（seen.served.dish 已锁存）就不再提示；迟迟不放：30 s 提醒一次，60 s 提示餐垫（S5 B19：她不说自己端），90 s 照常继续（不卡关）。
  if !seen.served.dish
    say L_d2_cook_table "[joy]Now let's put it on the table — the placemat's all set~" tone="gentle, inviting, a little proud of the setup"   # 现在把菜端到桌上吧——餐垫都摆好啦~
    wait_until seen.served.dish timeout=30 else=L_d2_cook_nudge_table nudges=1
    if !seen.served.dish
      say L_d2_cook_table_skip "[fun]The placemat's right in front of you. That's where the dish goes~" tone="patient concrete reminder, not an action promise"   # 餐垫就在你面前。把菜放到那儿就好啦～
      wait_until seen.served.dish timeout=30
    end
  end
  # 两人在餐桌坐下吃饭
  pose sit at=dining_table
  face player
  look player
  say L_d2_lunch_sit "[shy]Come sit with me. I saved you a place." tone="small anticipatory smile, saved not overemphasized"   # 过来和我一起坐吧。我给你留了位置呢。
  wait_player 2.5 timeout=30 else=L_d2_lunch_come nudges=2
  # S6: VR anchor: PlayerAnchor_Lunch (the opposite chair, facing her); released at the end of the meal (anchor:release below)
  emit anchor:enter:lunch
  wait_signal anchor:ready:lunch timeout=8
  # V03-B: B07 lunch music (cue "lunch"; ends with this task)
  emit lunch:seated
  act eat 6
  # S5 (L03-L08)：约 45–65 秒的小高峰；不替玩家说感受
  say L_d2_lunch_taste "[joy]Mmm… That's really good!" tone="real tasting reaction with a mouthful smile, no exaggerated eating sounds"   # 嗯……真的好好吃！
  say L_d2_lunch_sweet "[joy]The carrots are sweet, and the tomatoes give it just the right little tang." tone="savouring, brighter on sweet, a tiny delighted lift on tang"   # 胡萝卜甜甜的，番茄又带一点刚刚好的酸味。
  act eat 8
  look none
  say L_d2_lunch_two "[think]I haven't had lunch like this with someone in a long time." tone="a tiny unplanned admission, soft trailing edge, no crying"   # 我已经很久没有像这样，和别人一起吃午饭了。
  wait 1.5
  look player
  say L_d2_lunch_nice "[shy]I'd almost forgotten how nice it feels." tone="a little surprised at her own honesty, then a warm smile"   # 我都快忘了，这样有多好了。
  wait 2
  # 习惯三：迅速重新微笑
  say L_d2_lunch_more "[fun]Hehe. Listen to me, getting sentimental over soup." tone="light self-conscious chuckle, releases the tension without erasing the sincerity"   # 嘿嘿。听听我说的，居然为了汤多愁善感起来了。
  act eat 8
  say L_d2_lunch_thanks "[shy]Thank you for making lunch with me, Sunshine. Really." tone="grateful, lower volume on Really"   # 谢谢你和我一起做这顿午饭，Sunshine。真的。
  reward affection 8
  emit anchor:release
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
# 在书房里不算「找到她」（no_contact_in=study）；在门口等处被她看见、点击她、或 16:00 后敲书房门（knock:study，Yunfan R2 g 待回传；
# 没有这个信号时其余方式照常）= 找到她；18:00 没人来 = 她自己来找玩家。两个出口只会走一个，都接 D2-05。

# O2 (C03): outfit=sleepwear = once she has sat down in the study she asks for her sleepwear (window A: door shut, out of sight), so all three
# exits (knock / 18:00 invite / early contact) find her already in it. A contact before she has arrived in the study changes nothing.
task d2_afternoon once when d2.lunch_done and !d2.afternoon_done
  face player
  look player
  # S5 (L09)：午餐后直接去书房；厨房始终开放
  say L_d2_free_intro_pm "[shy]Mm… I think I'll rest in my study for a little while. I had a lovely time, Sunshine." tone="lightly tired after a happy meal, appreciative, casual leave-taking"   # 嗯……我想去书房稍微休息一会儿。今天中午真的很开心，Sunshine。
  look none
  free_time d2_afternoon from=12 to=18 at=study_room act=rest pose=sit no_contact_in=study contact_on=knock:study contact_from=16 outfit=sleepwear on_contact=d2_afternoon_found on_timeout=d2_afternoon_invite
  set d2.afternoon_done true
end

task d2_afternoon_found priority=routine
  # she comes out to the player (already close = nothing to walk)
  pose stand
  approach player 2
  face player
  look player
  say L_d2_free_found_pm "[surprised]Oh! You came to get me? Hehe… I must have lost track of time." tone="genuine delighted surprise, light sleepy embarrassment"   # 噢！你是来叫我的吗？嘿嘿……我都忘了时间了。（B22）
  reward affection 1
  set did.found_d2_pm true
end

task d2_afternoon_invite priority=routine
  face player
  look player
  say L_d2_free_invite_pm "[shy]There you are~ I rested longer than I meant to. Come sit by the fire with me?" tone="soft affectionate relief, one invitation only"   # 你在这儿呀～我好像休息得比想的久。来壁炉边陪我坐坐，好吗？（B23）
end

# ---------------------------------------------------------------- D2-05 壁炉长谈 18:00 ⭐⭐ 全篇最大的高峰
# 节奏：点蜡烛 → 点壁炉 → 开收音机（BGM）→ 新闻插播，她轻声一句，收音机自己换台 → 六段长谈。
# 每段之后沉默 5–10 秒（共 6 次，最后一次在 "forever" 之后）：先 wait 5，再 wait_gaze timeout=5（玩家看向她就提前结束 = "用视线回应"）。
# S5：沉默缩到 wait 1.5 + wait_gaze 3。没有玩家心声；不说 Sora 的名字，不暴露囚禁真相（圣经 26.6、29）。

line L_d2_fire_come "[shy]Come sit by the fire with me?" tone="soft, inviting"   # 来壁炉边陪我坐坐吧？
line L_d2_fire_nudge_candle "[shy]There's a candle on the mantel, and matches right beside it~" tone="soft, patient"   # 壁炉台上有蜡烛，火柴就在旁边~
line L_d2_fire_nudge_fire "[shy]The fireplace too, if you don't mind? The logs are already in~" tone="soft, patient"   # 壁炉也点上好吗？木柴已经放好了~
line L_d2_fire_nudge_radio "[shy]The radio, too? It's just over there on the shelf~" tone="soft, patient"   # 收音机也打开吧？就在那边的架子上~

line L_d2_fire_ask "[shy]Could you light the candle? And the fire, too?" tone="small hopeful request, ordinary farm-life tone, not too coy"   # 可以帮我点上蜡烛吗？还有壁炉里的火？
line L_d2_fire_radio "[joy]There. That's much better. Shall we have the radio on?" tone="relaxation on better, small inviting lift at the end"   # 好啦，这下舒服多了。再把收音机打开，好吗？

task d2_fireside once when d2.afternoon_done and !d2.fireside_done
  if day < 2
    set day 2
  end
  # I-A: the study is closed to the player while she talks (cleared in d2_leave; StudyEntryBlocker also clears it if this task dies)
  set d2.study_blocked true
  clock jump 18
  face player
  say L_d2_fire_evening "[think]The sun's gone down already. Where did the day go?" tone="softly surprised by the time, warmly present, unhurried"   # 太阳都已经下山啦。今天怎么过得这么快？
  lead fireplace else=L_d1_lead_wait catchup=L_d1_lead_back
  pose sit at=fireplace
  face player
  look player
  # S5 (B07): the mirror was put on the mantel too late for d1_mirror_thanks
  if d1.mirror_done and seen.item_placed.hand_mirror.fireplace and !d1.mirror_thanked
    say L_d1_mirror_there
    set d1.mirror_thanked true
  end
  wait_player 3 timeout=30 else=L_d2_fire_come nudges=2
  # 圣经 7.1 习惯一：请求前微微歪头（待动画）
  anim head_tilt
  # K-B: teach (skips itself when done); candle -> fireplace -> radio. Nudges as before.
  teach intro=L_d2_fire_ask nudge=L_d2_fire_nudge_candle wait=candle_lit:* timeout=40 nudges=2 all=L_d2_all_done_2
  teach nudge=L_d2_fire_nudge_fire wait=task_done:light_fire timeout=40 nudges=2 must all=L_d2_all_done_2
  # I-A: "Mm. Lovely." and "There. Isn't that cosy?" merged into the radio request
  teach intro=L_d2_fire_radio nudge=L_d2_fire_nudge_radio wait=radio_on timeout=40 nudges=2 must all=L_d2_all_done_2
  # S6: VR anchor: the chores are done (they need walking), so now the player sits beside her (PlayerAnchor_Fireside) for the talk;
  # released at the end of this task (anchor:release below)
  emit anchor:enter:fireside
  wait_signal anchor:ready:fireside timeout=8
  # 收音机音乐（BGM_Player 订阅，P4 占位）
  emit bgm:fireside
  # I-C: StoryBgmController's fireside cue (start here, end when she leaves in d2_leave)
  emit fireside:start
  # 新闻插播："…still no word on the missing—"（收音机自己的音频，Yunfan）。她不用走过去，收音机自己换台
  wait 4
  say L_d2_radio_notthis "[neutral]Oh… not this one." tone="brief understated discomfort, low, careful, then quickly moving on"   # 噢……不要听这个。
  emit radio:switch
  wait 0.6

  # V0.5 Fireside V4 (16 lines) + dynamic gaze
  # ── ① 午餐与当下
  look radio
  say L_d2_talk_warmer "[shy]Do you hear that? The radio makes the whole room feel warmer." tone="gentle conversational opening, relaxing into the rhythm of the room"   # 你听。开着收音机，好像整个房间都更暖和了。
  look player
  wait 0.8
  say L_d2_talk_nice "[shy]These past two days have been… wonderful." tone="gently amazed at her own happiness, sincere, a little shy, not sentimental"   # 过去这两天……真的很美好。
  say L_d2_talk_lunch "[think]I kept thinking about our lunch this afternoon. [shy]Having you across the table just made me happy." tone="conversational, fond and slightly bashful, smiling at the concrete memory"   # 今天下午，我一直在想我们一起吃午饭的事。有你坐在对面，真的让我很开心。
  wait 1.2
  wait_gaze timeout=3

  # ── ② 旧友回忆
  look fireplace_focus
  say L_d2_talk_someone "[think]It reminded me of someone who used to live here." tone="gentle recollection, slightly lower and intimate, no ominous hint"   # 这让我想起了一个以前住在这里的人。
  say L_d2_talk_fence "[think]We used to fix the sheep fence together. Every spring, something would break again." tone="fondly reminiscing, a genuine smile, lightly amused by the memory"   # 我们以前总是一起修羊圈。每到春天，总有哪里又坏掉。
  say L_d2_talk_sheep_joke "[shy]She'd laugh and say the sheep were just giving us an excuse to spend more time together." tone="warm smile while quoting her, genuinely happy memory"   # 她会笑着说，小羊不过是在找借口，让我们能够多待在一起。
  look none
  say L_d2_talk_hear_her "[sad]I can almost hear her saying it." tone="softly, voice catching with grief, a faint tremble, trying not to cry, deeply affectionate"   # 我现在仿佛还能听见她这么说。
  wait 1.2
  look player

  # ── ③ 当前 Sunshine
  say L_d2_talk_sheep_morning "[joy]And this morning… I couldn't wait to show you Clover and Mallow! Funny, isn't it? I see them every day." tone="a genuine smile returning after sadness, light self-amusement, quietly excited"   # 然后今天早上……我居然迫不及待地想带你认识 Clover 和 Mallow！是不是很好笑？明明我每天都会见到它们。
  say L_d2_talk_careful "[think]I guess sharing something you love with someone else makes it feel a little more special." tone="reflective discovery, warmly sincere, a small unforced realization"   # 我想，大概是因为能把自己喜欢的东西分享给别人，它们才会变得更加特别吧。
  wait 1.2
  wait_gaze timeout=3

  # ── ④ 寓言→陪伴
  look bookshelf
  say L_d2_talk_deer_1 "[think]Maybe that's why I've always loved this little story. It's about a deer who lived in a chestnut forest." tone="light storybook warmth, thoughtful and personal, no ominous intonation"   # 或许这就是我一直喜欢那个小故事的原因吧。故事里，有一只住在栗子森林里的小鹿。
  say L_d2_talk_deer_2 "[think]She kept two little bowls by her door. One for herself… and one for whoever might come by." tone="soft storybook cadence without childish affectation, gentle emphasis on whoever"   # 她在门边放着两只小碗。一只给自己……另一只，留给任何可能来做客的人。
  look fireplace_focus
  say L_d2_talk_deer_insight "[shy]I used to think the second bowl was the best part. Now… I think it's the moment someone finally sits down." tone="tender, thoughtful, gradually personal, a little pause on Now, truly sincere"   # 我以前总觉得，第二只碗才是故事里最美好的部分。现在……我觉得是终于有人坐下来的那一刻。
  look player
  wait 1.2
  wait_gaze timeout=3

  # ── ⑤ 此刻与永远
  look fireplace_focus
  wait 0.4
  look radio
  say L_d2_talk_this "[think]The fire. The radio. You, right here." tone="slow, savouring each word"   # 炉火。收音机。还有你，就在这里。
  look player
  say L_d2_talk_forever "[shy]If only it could stay like this forever." tone="soft, longing, completely sincere, intimate without menace"   # 要是能永远这样就好了。
  # 这句之后的沉默最重要（1.5–2.5 秒）：玩家看向她，就是回答
  wait 1.5
  wait_gaze timeout=1
  # 习惯三：轻移视线再微笑看回
  look none
  say L_d2_talk_sentimental "[joy]…Hehe. The fire's making me sentimental." tone="light again, a little embarrassed, recovering from a vulnerable admission"   # ……嘿嘿。都是炉火让我变得多愁善感了。
  look player
  say L_d2_talk_thanks "[shy]Thank you for tonight, Sunshine." tone="warm, quiet, heartfelt"   # 谢谢你今晚陪我，Sunshine。
  reward affection 20
  emit anchor:release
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
  # R2-E: after the safe opens the player's inner voice points at the tiny print (the magnifier on the desk); Yunfan raises clue:safe_note together
  # with task_done:read_map when the magnifier reads the print on the map (TaskTracker signal), either one counts. Only THEN the three things
  # are thought and she starts back (door sound at the same moment), followed by "she's back, don't let her find me". If the print is never
  # read she still comes back after the hint + 120 s (no soft lock: the bed stays locked and the whole night used to hang here).
  wait_until seen.clue.safe_note or seen.task_done.read_map timeout=6
  if !seen.clue.safe_note and !seen.task_done.read_map
    think L_d2_hint_magnifier "The print on this is tiny… maybe the magnifying glass on the desk would help."   # 这上面的字太小了……也许桌上的放大镜能派上用场。
  end
  wait_until seen.clue.safe_note or seen.task_done.read_map timeout=120
  # she starts back now (distant front door; this also ends the investigation music)
  emit sfx:front_door
  if seen.clue.safe_note or seen.task_done.read_map
    # 玩家在心里读纸条（字幕不支持粗体：第三条单独一句、停顿来强调；粗体在纸条道具上）
    think L_d2_note_head "There are three things you need to do:"   # 你需要做三件事：
    think L_d2_note_one "One. Keep what you found in the study a secret."   # 一、对你在书房里发现的东西保密。
    think L_d2_note_two "Two. Put the fuse back in the cellar."   # 二、把保险丝装回地下室。
    wait 1.5
    think L_d2_note_three "Three. Suspect Kuri. But never make her your enemy."   # 三、怀疑栗子。但永远不要和她为敌。
    wait 1
  end
  think L_d2_think_back "She's back. I'd better not let her find me."   # 她回来了。我最好别让她发现。
  set d2.note_read true
end

# R2-E: L_d2_hint_magnifier cues the next investigation step.

# ---------------------------------------------------------------- D2-08 她回来（00:10）
# 路线 cemetery → farmhouse_door → bed_side（先看一眼玩家）→ study_room。路上一直看（goto … on_see=d2_spotted）：
# 看到玩家就停下、按玩家所在的地方处理（d2_spotted）；只是警告，不回检查点。

task d2_return once when d2.note_read and !d2.done
  if day < 2
    set day 2
  end
  # R2-E: the distant door (sfx:front_door) and "She's back…" (L_d2_think_back) now come at the end of d2_investigate, right after the three things.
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
  # 睡前约束同 0.4（已经在床上 = 立刻入睡）
  set sleep.hold false
  # 玩家不在床上：她担心地跟着玩家、一句比一句重地劝睡（d2_bed_nag），期间睡前约束同时计时；劝不动，约束到点照样闭眼
  if day < 3 and !player_asleep
    call d2_bed_nag
  end
  if !d2.nag_slept and day < 3 and !player_asleep
    call bedtime_drowsy
  end
  # 睡眠转场在黑屏中把 day 加 1（→ 3），然后发 player_awake；mode.free 随 day >= 3 变 true，早安由 react_good_morning 负责
  if day < 3
    wait_until day >= 3 timeout=90
  end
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
        # (she no longer walks off to the study here: d2_bed_nag follows if the player does not lie down)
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

# ---------------------------------------------------------------- D2-08b 担心地劝睡（玩家看到她以后还没上床）
# Called by d2_return after d2_spotted. She switches from "waiting" to a worried escort: she walks up to the player again every
# round (closer and then hurrying), says a heavier plea each time, and stays at it until the player lies down or the eyes close.
# It is NOT the chase (no knife, no shouting, no Chase 1 logic) and not a Day 3 control tier (stalk / blink are free mode only):
# on Day 2 the mask holds, she is only afraid something happens to the player at night. Same shape as the Day 3 key watch
# (KeyWatchCoordinator: ask -> demand -> press, suspicion +5 per level, max 3 levels), written as a story task because it is one beat.
# Numbers: pleas at about 8 s, 22 s, 36 s, 50 s ... ; distance 1.9 -> 1.5 -> 1.2 -> 1.1 m (she hurries from the fourth plea on);
# suspicion +5 on pleas 2, 3, 4 (= +15, like keyWatch maxLevel 3 x suspicionPerLevel 5; anxiety grows by itself while she is near);
# trust / affection never drop. The bedtime curfew (NpcStatsConfig > Bedtime, 60 s + 60 s) is armed at the start: the view darkens
# after about 60 s (the player's own tired thought, the same line as bedtime_drowsy) and the eyes close after about 120 s, so
# the night can never hang here. Lying down at any moment ends it with one soft line and the usual goodnight.

line L_d2_nag_2 "[sad]Sunshine, please. It's really late. You need your rest." tone="soft, worried, gently pleading"   # Sunshine，求你了。真的很晚了。你需要休息。
line L_d2_nag_3 "[sad]It isn't safe to wander around at night. Come and lie down, for me?" tone="anxious but gentle, a slight unsteadiness in the voice"   # 晚上到处走动不安全。过来躺下吧，就当是为了我，好吗？
line L_d2_nag_4 "[sad]I'm not going anywhere until you're in bed. Please don't make me worry." tone="quiet, firm under the softness, worried, a thin edge beneath"   # 你上床之前我哪儿也不去。求你别让我担心。
line L_d2_nag_5 "[neutral]Bed, Sunshine. Please. Now." tone="low, flat, patient on the surface, an edge underneath"   # 上床，Sunshine。拜托。现在。
line L_d2_nag_6 "[sad]Why won't you listen to me…? I only want you safe." tone="wounded, confused, struggling to keep her voice gentle"   # 你为什么就是不肯听我的……？我只是想让你平安。
line L_d2_nag_relief "[joy]Thank you, Sunshine. [shy]That's all I wanted." tone="soft relief, warm, quietly certain, a gentle smile"   # 谢谢你，Sunshine。我要的就只是这个。

task d2_bed_nag priority=routine
  if !player_asleep and !player_in_bed and day < 3
    emit bedtime:start
    face player
    look player
    # 第一句劝（d2_spotted 或回房时那一句）之后，先给玩家 8 秒自己上床
    wait_until player_in_bed or player_asleep or bedtime.sleep or day >= 3 timeout=8

    # 第二次：走到玩家身边
    if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
      approach player 1.9
      if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
        face player
        look player
        say L_d2_nag_2
        reward suspicion 5
        wait_until player_in_bed or player_asleep or bedtime.sleep or day >= 3 timeout=10
      end
    end
    # 第三次：靠得更近
    if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
      approach player 1.5
      if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
        face player
        look player
        say L_d2_nag_3
        reward suspicion 5
        wait_until player_in_bed or player_asleep or bedtime.sleep or day >= 3 timeout=10
      end
    end
    # 第四次：小跑着追上来，语气发紧
    if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
      approach player 1.2 run
      if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
        face player
        look player
        say L_d2_nag_4
        reward suspicion 5
        wait_until player_in_bed or player_asleep or bedtime.sleep or day >= 3 timeout=10
      end
    end
    # 约 60 秒：玩家自己的困意（和 bedtime_drowsy 同一句、同一个变暗），然后她继续劝
    if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
      wait_until player_in_bed or player_asleep or bedtime.drowsy or day >= 3 timeout=15
      if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
        think L_r_think_tired
        emit vision:drowsy
        set d2.nag_drowsy true
      end
    end
    # 第五、第六次：不再加 suspicion（封顶 3 次），只是更重、更无助
    if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
      approach player 1.1 run
      if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
        face player
        look player
        say L_d2_nag_5
        wait_until player_in_bed or player_asleep or bedtime.sleep or day >= 3 timeout=12
      end
    end
    if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
      approach player 1.1
      if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
        face player
        look player
        say L_d2_nag_6
      end
    end
    # 约束到点之前继续陪着；上床 / 闭眼立即结束
    if !player_in_bed and !player_asleep and !bedtime.sleep and day < 3
      wait_until player_in_bed or player_asleep or bedtime.sleep or day >= 3 timeout=45
    end

    if day < 3
      if player_in_bed and !player_asleep
        # 躺下了：一句放松的话，然后照旧去床边道晚安
        face player
        look player
        say L_d2_nag_relief
        call d2_goodnight_soft
      else
        if !player_asleep and !player_in_bed
          # 一直没上床：睡前约束到点，眼睛闭上（和 bedtime_drowsy 末尾一样），她停下
          look none
          emit sleep:request
          set d2.nag_slept true
        end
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
