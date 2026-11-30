# day1.story — Day 1 "培养真实的情感" (StoryMasterOutline v0.3, D1-01 .. D1-09; beat sheet: Docs/Day1_BeatSheet.md).
# Entry: intro_wake (MenuSceneFlow -> NpcDirector.BeginDay1). Every beat is a once story task chained by d1.* keys.
# Lines: English, invite never command, say where things are, no pointing, no demonstrations (KuriCharacterBible 2.2 / 26 / 27).
# Each line is followed by a Chinese reference comment (中文对照).
# affection is the NPC state stat (P1, KuriStateSystem v1.1): it starts at 30 for #5 and 'reward affection N' adds to it
# (it only grows). Day 1-2 the story is its only writer.
# B2 (P0 wrap-up): pose sit|lie|stand [at=<point>] (tea, stargazing), receive <item> (she takes the tea cup from the
# player's hand and raises gift:tea_cup), release; the sleep transition (SleepController) subscribes to vision:drowsy /
# sleep:request, adds a day and raises player_awake.
# Placeholders that still do nothing (no Animator state yet): anim kneel / anim glance_watch / anim head_tilt
#   emit bgm:<id>       BGM_Player subscribes (P4)
#   (inner voice uses the think command: pale blue caption in front of the player, never voiced)
# Signals from teammates are listed in Docs/Day1_BeatSheet.md ("需要队友的信号").
# R1 pacing (Docs/Pacing_Plan.md, Progress_R1.md): the light and the indoor plants are optional; the walk goes
# sheep_fence (action point) -> farm_junction (waypoint, "lead ... via") -> farm_field; sowing one crop is enough; an
# afternoon free-time block 14:30 -> 17:30 (free_time; D3-A: the one flow speed, NpcStatsConfig freeClockMinPerSec =
# 3 game minutes per real second, about 1 real minute) follows the field lesson. Optional tasks get a one-line echo later
# (if seen.* / did.*).
# S5 (V0.2, Docs/Design/V02_Diff.md): she does not call the player Sunshine before the graves (G04 is the first time); "sunshine" is an
# ordinary word until then. The stargazing talk is cut to the song: wait_until song.time >= <seconds> (read-only key, StargazeSongClock:
# the playback time of the stargazing cue's clip since stargaze:start; no clip = the frame time).
# D3-A: the stargazing clock flows at the same speed (clock flow until=3, no speed of its own) from the moment the
# talk starts until she has finished; it stops at 03:00 at the latest (past midnight is fine; later it gets light), the talk goes on. At the
# good night the clock jumps to 23:30 only when it is still earlier. The walk home goes stargazing_kuri ->
# stargaze_return (waypoint) -> farmhouse_door (waypoint) -> bed_side. D1-03 ends with her mentioning the list of small
# daily things on the board by the door (task_board_kuri; the Day 3 task board, not built yet).

var day 1
var d1.wake false
var d1.dressed false
var d1.light_first false
var d1.chores_started false
var d1.mirror_done false
var d1.mirror_thanked false
var d1.chores_done false
var d1.tasklist_mentioned false
var d1.walk_done false
var d1.field_done false
var d1.afternoon_done false
var d1.tea_done false
var d1.graves_done false
var d1.stars_done false
var d1.goodnight false
var d1.done false
# R1: optional-task echoes
var did.sow_both false
var did.found_d1 false
# O2: constant switch for the optional flowers line before the Sora line at the graves (set false to drop L_d1_graves_flowers)
var use_grave_flowers_line true

# ---------------------------------------------------------------- shared lines (else= / chat= / catchup=)

line L_d1_lead_wait "[fun]Over here! Take your time~" tone="cheerful, calling softly"   # 这边哦！慢慢来~
line L_d1_lead_back "[joy]There you are! Let's go together." tone="relieved, warm"   # 你在这儿呀！我们一起走吧。
line L_d1_chat_step "[fun]Watch your step! The path gets a little bumpy here." tone="playful, caring"   # 小心脚下！这段路有点不平。
line L_d1_chat_lambs "[shy]The lambs were born this spring. You'll love them." tone="fond, a little proud"   # 小羊们是今年春天出生的。你会喜欢它们的。
line L_d1_chat_sun "[joy]Isn't the sun lovely today? Perfect weather to be outside." tone="bright, cheerful, relaxed"   # 今天阳光真好呀，正适合出来走走。
line L_d1_chat_soil "[fun]Wait till you see the garden beds — everything smells like fresh earth after the rain." tone="enthusiastic, light, welcoming"   # 等会儿你看到菜畦就知道了——雨后到处都是泥土的新鲜味道。
line L_d1_chat_pace "[shy]No rush at all — the farm isn't going anywhere." tone="playful, warm, reassuring"   # 一点都不急——农场又不会长腿跑掉。

# ---------------------------------------------------------------- D1-01 醒来 08:30

task intro_wake once when !d1.wake
  # P1: music box on waking up (StoryBgmController cue wake_box; later mornings / a death wake use player_awake)
  emit wake:start
  clock jump 8.5 0
  # 开场前把她瞬移到 bedroom_door 门外（只在她和门口都不在玩家视野里时；5 秒后还看得到就改成走过去），再走进房间
  warp bedroom_door reason=Day1Morning
  look player
  say L_d1_wake_oh "[surprised]Oh! You're awake!" tone="pleasantly surprised, bright"   # 噢！你醒啦！
  goto bed_side
  face player
  look player
  # B01 = L_d1_wake_oh + this one (no name yet)
  say L_d1_wake_morning "[joy]Good morning!" tone="pleased, warm, lightly surprised"   # 早上好！
  wait 1
  # 她看一眼玩家的手表，0.5 秒后笑着移开目光（待 B2：手表挂点）
  anim glance_watch
  wait 0.5
  say L_d1_wake_intro "[joy]I'm Kuri. This is my farm." tone="simple, proud, friendly, unforced"   # 我是栗子。这是我的农场。
  set d1.wake true
  reward affection 2
end

# ---------------------------------------------------------------- D1-02 开灯（可选）、换工作服（必须）

# R1: she suggests the light but never says where it is (two lamps, both raise light_on:bedroom; optional).
line L_d1_dress_nudge "[fun]Your work clothes are in the wardrobe, whenever you're ready~" tone="patient, light"   # 工作服在衣柜里，准备好了就换吧~
line L_d1_dress_nudge_wardrobe "[fun]Your work clothes are waiting in the wardrobe!" tone="encouraging, playful"   # 你的工作服在衣柜里等你呢！

task d1_dress once when d1.wake and !d1.dressed
  face player
  say L_d1_dress_light "[think]It's a little dim in here. Feel free to turn on a light." tone="optional helpful observation, no imposed task"   # 这里有点暗。想开灯的话就开吧。
  say L_d1_dress_clothes "[joy]And your work clothes are in the wardrobe. Want to change? We've got a fun day ahead!" tone="bright, inviting"   # 你的工作服在衣柜里。要换上吗？今天会很好玩的！
  # G：seen = 她开口前玩家已经开灯 / 换好衣服也算（Yunfan 的家务没有按天加锁）；已换好就直接夸
  wait_signal light_on:bedroom|task_done:get_dressed seen timeout=45 else=L_d1_dress_nudge nudges=2
  if seen.task_done.get_dressed
    say L_d1_dress_found "[surprised]Oh, you found them already!" tone="delighted, surprised"   # 噢，你已经找到啦！
  else
    if wait.matched == "light_on:bedroom"
      set d1.light_first true
      say L_d1_dress_better "[joy]Much better! Now, the wardrobe~" tone="pleased, playful"   # 好多了！接下来是衣柜~
    end
  end
  # 换衣服是必须的：提醒两次以后继续安静地等
  wait_until seen.task_done.get_dressed timeout=45 else=L_d1_dress_nudge_wardrobe nudges=2
  wait_until seen.task_done.get_dressed
  set d1.dressed true
  say L_d1_dress_follow "[joy]Perfect! Follow me~" tone="cheerful, upbeat"   # 完美！跟我来~
  lead living_room else=L_d1_lead_wait catchup=L_d1_lead_back
end

# 换好衣服以后才开灯：她说一句谢谢（打断剧情，说完继续）
task d1_light_thanks priority=reaction interrupt=story once on=light_on:bedroom when d1.dressed and !d1.light_first and !d1.chores_done
  face player
  say L_d1_light_thanks "[joy]Thanks!" tone="light, grateful"   # 谢谢！
end

# K-B: one short line for a run of already-done teaching steps (TeachStep all=). Generic on purpose: it fits any run, whole block or part.
line L_d1_all_done "[surprised]Oh, you've already done all of that!" tone="surprised, delighted"   # 噢，这些你都已经做完啦！
line L_d1_all_done_2 "[joy]You've been busy! That's all done already." tone="impressed, warm"   # 你一直没闲着！这些都已经做完了。

# ---------------------------------------------------------------- D1-03 室内清扫 09:30（不示范，口头说明）

line L_d1_sweep_nudge "[fun]Take your time! The broom's leaning by the door, whenever you're ready." tone="easygoing, warm"   # 慢慢来！扫帚就靠在门边，准备好了就开始吧。
line L_d1_windows_nudge "[fun]A spray of cleaner first, then the sponge~" tone="light, helpful"   # 先喷清洁喷雾，再用海绵~

line L_d1_sweep_intro "[joy]Let's start with the floor! The broom's leaning by the door. I'll take this side." tone="cheerful, energetic"   # 我们先扫地吧！扫帚靠在门边。我来扫这一边。
line L_d1_sweep_good "[joy]The floor's spotless! Not a speck left." tone="impressed, happy"   # 地板一尘不染！一点灰都没有了。
line L_d1_windows_intro "[fun]The windows next? Give them a spray of cleaner first, then wipe them with the sponge." tone="light, encouraging"   # 接下来擦窗户？先喷清洁喷雾，再用海绵擦。
line L_d1_windows_good "[surprised]Look how clear they are!" tone="impressed, delighted"   # 看，多透亮！
line L_d1_plants_hint "[shy]Oh, and the plants look a little thirsty… the watering can's by the window, if you feel like it." tone="casual, light, no pressure"   # 噢，植物好像有点渴了……水壶在窗边，你想浇的话。
line L_d1_plants_good "[joy]Look at them perk up! Thank you." tone="pleased, warm"   # 你看它们精神起来了！谢谢你。

task d1_chores once when d1.dressed and !d1.chores_done
  clock jump 9.5
  set d1.chores_started true
  goto living_room
  face player
  look player
  # R1 可选任务回响：开灯
  if seen.light_on.bedroom
    say L_d1_echo_light "[joy]You got the lights on first thing — I love a bright start to the day." tone="cheerful, appreciative"   # 你一起来就把灯打开了——我喜欢亮堂堂地开始一天。
  end
  # K-B: each beat skips its intro / nudge (and only praises) when the player already did it; two or more in a row get one short line.
  teach intro=L_d1_sweep_intro act=sweep:8 nudge=L_d1_sweep_nudge wait=task_done:sweep_dust praise=L_d1_sweep_good timeout=45 nudges=2 must all=L_d1_all_done
  teach intro=L_d1_windows_intro nudge=L_d1_windows_nudge wait=task_done:clean_window praise=L_d1_windows_good timeout=45 nudges=2 must all=L_d1_all_done
  # R1：浇植物可选。她顺口提一句，等 20 秒；浇了就夸，没浇也直接收尾（不提醒、不卡关）。已经浇过 = 直接夸，不再提
  teach intro=L_d1_plants_hint wait=task_done:water_houseplant praise=L_d1_plants_good timeout=20 nudges=0
  say L_d1_plants_talk "[think]I talk to them sometimes. Silly, I know… but I like to think they enjoy the company." tone="fond, softly amused, a small self-conscious smile, genuinely caring"   # 我有时候会跟它们说话。听起来有点傻吧……但我总觉得，它们也喜欢有人陪着。（I-A：合并 plants_leave）
  # 说完马上笑
  say L_d1_chores_done "[joy]Hehe. The field's waiting for us!" tone="bright, quickly cheerful again"   # 嘿嘿。田里在等我们啦！
  # R2-P1 任务列表：她顺口提一下门边板子上的日常小事清单（Day 3 起任务板的同一个 prefab 的入口；板子、任务内容和奖励等 Day 3 设计后补）。
  # task_board_kuri 已摆放就走过去停一下再说；没摆放（还在原点 / 没确认）就在原地说。不命令，只是"有空的话"。
  goto task_board_kuri optional
  face player
  look player
  # B04 / B05：具体内容由任务板自己显示
  say L_d1_list_board "[shy]I keep a little list on the board by the door. Just a few things that help around the farm." tone="gentle, practical introduction, not a full inventory readout"   # 门边的板子上有我列的一张小清单。都是些对农场有帮助的小事。
  say L_d1_list_help "[joy]If you find time to help with one or two, I'd really appreciate it." tone="grateful and inviting, no guilt"   # 如果你有空帮我做上一两件，我真的会很感激。
  set d1.tasklist_mentioned true
  look none
  reward affection 4
  set d1.chores_done true
end

# 扫地时找到手镜（item_found:hand_mirror）：她跑过来（打断剧情，结束后接着清扫）
# I-A: seen.* is the permanent latch (recorded for every signal at any beat, saved, never cleared by day or death): a mirror found / placed
# before this beat (even before the chores started) is not asked for again.
task d1_hand_mirror priority=reaction interrupt=story once when d1.chores_started and (seen.item_found.hand_mirror or seen.item_placed.hand_mirror.fireplace) and !d1.mirror_done
  approach player 1.5 run
  face player
  look player
  say L_d1_mirror_found "[surprised]My mirror! You found it! Oh, thank you!" tone="real sudden excitement, quick joyful breath"   # 我的镜子！你找到了！噢，太谢谢你啦！
  if !seen.item_placed.hand_mirror.fireplace
    say L_d1_mirror_place "[joy]Could you put it on the fireplace for now? We'll find it a proper home later." tone="sweet, asking a small favour"   # 能先把它放在壁炉上吗？之后我们再给它找个合适的地方。
  end
  reward affection 3
  set d1.mirror_done true
end

# S5 (B07): the mirror is on the mantel: thanked on its own, whenever it was put there (right away, later that day, the next morning).
# Not during the tea / graves / stars / lunch / fireside; put there later than that = d2_fireside says it at the start.
task d1_mirror_thanks priority=reaction interrupt=story once when d1.mirror_done and !d1.mirror_thanked and seen.item_placed.hand_mirror.fireplace and (!d1.afternoon_done or (d2.wake and !d2.harvest_done))
  approach player 2.5
  face player
  look fireplace_focus
  say L_d1_mirror_there "[joy]There it is, right on the mantel. Thank you so much!" tone="tender gratitude, a small touched pause after mantel"   # 你已经把它放在壁炉台上啦。真的太谢谢你了！
  look player
  set d1.mirror_thanked true
  # B08: a nudge towards the card, only while the cleaning is still going on and the card is not solved yet
  if !d1.chores_done and !seen.clue.mirror_card
    think P_d1_mirror_card "The writing on that card looks a little odd… I should finish cleaning first."   # 玩家心声（无语音）：那张卡上的字有点奇怪……不过还是先把打扫做完吧。
  end
end

# ---------------------------------------------------------------- D1-04 领路去田里 12:30（故意走错到羊圈）

# R1 #006：路线 屋内 → sheep_fence（行为点：停下看小羊）→ farm_junction（途经点，经过不停）→ farm_field；不再经过 farmhouse_door
task d1_walk once when d1.chores_done and !d1.walk_done
  clock jump 12.5
  face player
  say L_d1_walk_go "[joy]Come on, I'll show you the way!" tone="excited, inviting"   # 来，我给你带路！
  lead sheep_fence chat=L_d1_chat_ else=L_d1_lead_wait catchup=L_d1_lead_back
  # sheep_fence 的蓝轴面向小羊
  goto sheep_fence
  # S5 (B11): Zijian's objects Sheep_Clover / Sheep_Mallow; not there yet = only the line
  look obj:Sheep_Clover
  say L_d1_sheep "[joy]And these are Clover and Mallow!" tone="burst of fond recognition, like greeting pets"   # 这两只是 Clover 和 Mallow！
  look obj:Sheep_Mallow
  say L_d1_sheep_cute "[joy]The sheep are so cute!" tone="delighted, affectionate, a little giddy"   # 小羊好可爱！
  wait 1.5
  face player
  say L_d1_sheep_oops "[fun]…Oh wait, the field's the other way. Hehe." tone="sheepish, giggling"   # ……啊等等，田在另一边。嘿嘿。
  lead farm_junction via chat=L_d1_chat_ else=L_d1_lead_wait catchup=L_d1_lead_back
  lead farm_field chat=L_d1_chat_ else=L_d1_lead_wait catchup=L_d1_lead_back
  set d1.walk_done true
end

# ---------------------------------------------------------------- D1-05 田间教学 13:00（不示范）

line L_d1_till_nudge "[fun]The hoe's by the seed table. Just a few swings is plenty!" tone="encouraging, light"   # 锄头在种子台旁边。锄几下就够啦！
line L_d1_fert_nudge "[fun]The fertilizer's on the other side of the seed table~" tone="helpful, light"   # 肥料在种子台的另一边~
line L_d1_fert_untilled "[fun]Till it first~" tone="playful, gentle correction"   # 先翻地哦~（待队友：对没耕过的地施肥的信号，未定义）
line L_d1_sow_nudge "[joy]Carrots and tomatoes, both on the seed table. Which one would you like to try first?" tone="sweet, hopeful"   # 胡萝卜和番茄都在种子台上。你想先试着种哪一种？
line L_d1_water_nudge "[fun]Just toss some water onto the soil — that counts!" tone="playful, conspiratorial"   # 往土里泼点水就行——那就算浇过啦！

line L_d1_till "[joy]The hoe's right next to the seed table. Want to try tilling? It makes the soil nice and soft." tone="inviting, warm"   # 锄头就在种子台旁边。想试试翻地吗？这样土会变得松松软软的。
line L_d1_till_good "[joy]Look at that, nice and soft!" tone="pleased"   # 你看，松松软软的！
line L_d1_sow "[joy]We've got carrots and tomatoes here. Which one would you like to try first? I love them both!" tone="bright, inviting, genuinely curious, cheerful affection on both"   # 这里有胡萝卜和番茄。你想先试着种哪一种？我两种都喜欢！（喜好伏笔 1）
line L_d1_fert "[fun]The fertilizer's on the other side. A little goes a long way!" tone="light, cheerful"   # 肥料在另一边。一点点就很管用！
line L_d1_fert_sun "[fun]A little fertilizer helps them grow strong. And a good bit of sunshine, of course." tone="teaching, smiling, matter-of-fact; sunshine stressed naturally, no wink"   # 一点肥料能让它们长得更茁壮。当然啦，还得有充足的阳光。（B10）
line L_d1_water "[fun]The watering can's by the seed table too. Just toss it onto the soil — that counts!" tone="playful, matter-of-fact"   # 水壶也在种子台旁边。往土里一泼就行——那就算浇过啦！（第四面墙暗示）

task d1_field once when d1.walk_done and !d1.field_done
  clock jump 13
  goto farm_field
  # V03-B: B03 farm-work music starts (StoryBgmController cue farm_work; it ends with this task or when the field goes quiet)
  emit farm_work:start
  face player
  look player
  # B09: "sunshine" as an ordinary word, long before it is a name
  say L_d1_field_sun "[joy]Isn't the sunshine lovely today? The vegetables always look happier in it." tone="sunny casual delight, not a wink about a name"   # 今天阳光真好呀。蔬菜晒着太阳，看着都更精神了。
  # G：顺序 翻地 → 播种 → 施肥 → 浇水（Zijian：施过肥的作物一夜成熟，只浇水要两晚；肥要施在种了的地块上）。
  # K-B: each step is a "teach": already done (seen.* latch) = no intro, no nudge, just the praise; several in a row = one short line.
  # 没做到就提醒两次后照常继续（Day 2 收获有兜底）；播种一步不放弃（must），两种作物任选一种就算。
  teach intro=L_d1_till nudge=L_d1_till_nudge wait=tilled:plot_* praise=L_d1_till_good timeout=45 nudges=2 all=L_d1_all_done_2
  # R1：种一种就算完成（sowed:<plotId>:<crop> 也会记成 seen.sowed.<crop>）；两种都种了记 did.sow_both（D2-03 回响）
  teach intro=L_d1_sow nudge=L_d1_sow_nudge wait=sowed:plot_*:* timeout=60 nudges=2 must all=L_d1_all_done_2
  teach intro=L_d1_fert nudge=L_d1_fert_nudge wait=fertilized:plot_* praise=L_d1_fert_sun timeout=45 nudges=2 all=L_d1_all_done_2
  teach intro=L_d1_water nudge=L_d1_water_nudge wait=watered:plot_* timeout=45 nudges=2 all=L_d1_all_done_2
  face player
  say L_d1_field_done "[joy]Look! We did it. They'll be ready by tomorrow." tone="proud, beaming"   # 你看！我们做到了。明天就能收获啦。
  reward affection 5
  if seen.sowed.carrot and seen.sowed.tomato
    set did.sow_both true
  end
  set d1.field_done true
end

# ---------------------------------------------------------------- R1 下午自由时间 14:30 → 17:30（Flow，现实 3 分钟）
# 田间教学（名义 13:00）之后：她去栅栏旁照顾小羊，玩家随意。接触（她到栅栏后，玩家走开过再回来、2.5 m 内被她看见 1 s，
# 或点击她）→ d1_afternoon_found；到点 17:30 → 她走去找玩家 → d1_afternoon_invite。两个出口都接 D1-06 泡茶。

task d1_afternoon once when d1.field_done and !d1.afternoon_done
  face player
  look player
  say L_d1_free_intro "[joy]That's the main work done! Have a wander — and if you get bored, come find me~" tone="light, content, easygoing"   # 主要的活儿都干完啦！你随便逛逛——无聊了就来找我~
  say L_d1_free_clover "[joy]I'm going to look after Clover for a while. Maybe I'll introduce you properly tomorrow." tone="light affectionate promise, no big revelation"   # 我去照顾 Clover 一会儿。也许明天就能正式介绍你们认识啦。（B13）
  # R2-P1：顺口提一下板子上的清单（可选任务的入口，不催）
  say L_d1_free_list "[fun]The list on the board has a few small things, if you get bored." tone="light, offhand, easygoing"   # 板子上的清单有几件小事，无聊的话可以看看。
  look none
  free_time d1_afternoon from=14.5 to=17.5 at=sheep_pen via=farm_junction act=tend_sheep on_contact=d1_afternoon_found on_timeout=d1_afternoon_invite
  set d1.afternoon_done true
end

# 接触：她很高兴你来找她（affection +1，仅本块）
task d1_afternoon_found priority=routine
  face player
  look player
  say L_d1_free_found "[surprised]Oh! You came to find me~" tone="pleasantly surprised, happy"   # 噢！你来找我啦~
  reward affection 1
  set did.found_d1 true
end

# 到点：她照顾完小羊，走来找玩家，邀请回屋泡茶
task d1_afternoon_invite priority=routine
  face player
  look player
  say L_d1_free_invite "[joy]There you are! The sheep are all settled for the evening. Shall we head in for some tea?" tone="warm, cheerful, inviting"   # 你在这儿呀！小羊们都安顿好了。我们回屋泡杯茶吧？
end

# ---------------------------------------------------------------- D1-06 泡茶 17:30（一步一步教；情感反转）

line L_d1_tea_nudge_kettle "[fun]The kettle's sitting on the stove~" tone="patient, gentle"   # 水壶就在灶台上~
line L_d1_tea_nudge_fill "[fun]The tap's just by the stove. Hold the kettle under it~" tone="patient, gentle"   # 水龙头就在灶台旁边，把水壶放到下面~
line L_d1_tea_nudge_stove "[fun]The knob's on the front of the stove — turn it to the right~" tone="patient, gentle"   # 旋钮在灶台前面，向右拧~
line L_d1_tea_nudge_pour "[fun]The cups are on the table, right here with me~" tone="patient, gentle"   # 茶杯在桌上，就在我这儿~
line L_d1_tea_nudge_give "[shy]I'm right here at the table~" tone="soft, hopeful"   # 我就在桌边哦~

line L_d1_tea_kettle "[joy]The kettle's on the stove." tone="gentle, guiding"   # 水壶在灶台上。
line L_d1_tea_fill "[joy]Now let's fill it — the tap's right by the stove." tone="gentle, guiding"   # 现在接点水——水龙头就在灶台旁边。
line L_d1_tea_stove "[joy]Lovely. Back on the stove, then turn the knob to the right." tone="gentle, guiding"   # 很好。放回灶台，然后把旋钮向右拧。
line L_d1_tea_boil "[fun]Now we wait for it to boil. It sings when it's ready~" tone="cosy, playful"   # 现在等水烧开。好了它会唱歌哦~
line L_d1_tea_pour "[joy]Could you pour it into a cup? Careful, it's hot." tone="caring, soft"   # 能把水倒进茶杯吗？小心，很烫。

task d1_tea once when d1.afternoon_done and !d1.tea_done
  # R1：自由时间提前结束时平滑跳到 17:30（到点出口时已经是 17:30，跳转被跳过）
  clock jump 17.5 3
  # V1.0: BGM "午後の眠り" for the evening tea (StoryBgmController cue tea_evening; it ends with task_done:d1_tea)
  emit tea_evening:start
  face player
  # R1 可选任务回响：提前来找她
  if did.found_d1
    say L_d1_echo_found "[shy]I'm glad you came looking for me." tone="soft, quietly happy"   # 你来找我，我很开心。
  end
  say L_d1_tea_home "[think]The sun's getting low. Let's head back inside." tone="calm, content"   # 太阳快下山了。我们回屋吧。
  lead kitchen_stove chat=L_d1_chat_ else=L_d1_lead_wait catchup=L_d1_lead_back
  # R1 可选任务回响：浇过室内植物
  if seen.task_done.water_houseplant
    say L_d1_echo_plants "[joy]The plants by the window look so perky since you watered them." tone="fond, light"   # 你浇过水以后，窗边的植物都精神多了。
  end
  # 走到她的椅子，按 dining_table 的蓝轴对齐后坐下
  pose sit at=dining_table
  face player
  look player
  # 圣经 7.1 习惯一：提出请求前微微歪头（待 B2）
  anim head_tilt
  say L_d1_tea_ask "[shy]Would you… make me some tea? I'd really like that." tone="hesitant, hopeful, a little shy"   # 你能……给我泡杯茶吗？我会很开心的。
  # K-B: one teach per step; a step already done is skipped silently, a run of two or more gets one short line.
  teach intro=L_d1_tea_kettle nudge=L_d1_tea_nudge_kettle wait=item_pickup:kettle timeout=40 nudges=2 must all=L_d1_all_done
  teach intro=L_d1_tea_fill nudge=L_d1_tea_nudge_fill wait=kettle_filled timeout=40 nudges=2 must all=L_d1_all_done
  teach intro=L_d1_tea_stove nudge=L_d1_tea_nudge_stove wait=stove_on timeout=40 nudges=2 must all=L_d1_all_done
  teach intro=L_d1_tea_boil wait=kettle_boiled timeout=0 all=L_d1_all_done
  teach intro=L_d1_tea_pour nudge=L_d1_tea_nudge_pour wait=task_done:make_tea timeout=40 nudges=2 must all=L_d1_all_done
  say L_d1_tea_bring "[shy]Is that for me?" tone="shy, happy"   # 是给我的吗？
  # 她伸手接茶：玩家把茶杯递到她手边时自动松手、杯子挂到她手上，发出 gift:tea_cup；提醒两次后继续等（must）
  receive tea_cup timeout=40 else=L_d1_tea_nudge_give nudges=2 must
  # 停顿 → 表情（喝茶动作待补充）
  wait 1.5
  say L_d1_tea_taste "[surprised]…Oh! This is lovely." tone="genuinely moved, soft"   # ……噢！真好喝。
  say L_d1_tea_honey "[joy]You know what I love? A little honey in my tea! [shy]Hehe… but this is really good, too." tone="bright, playful, delighted by the thought of honey, then warmly appreciative"   # 你知道我最喜欢什么吗？茶里加一点蜂蜜！嘿嘿……不过这杯也真的很好喝。（喜好伏笔 2）
  wait 1.8
  reward affection 12
  # 把杯子放回桌上，起身
  release
  pose stand
  say L_d1_tea_somewhere "[joy]There's somewhere I'd like to show you." tone="warm, a little mysterious"   # 我想带你去一个地方。
  set d1.tea_done true
end

# ---------------------------------------------------------------- D1-07 扫墓 19:30【墓地待补充】（允许长时间沉默）

# 玩家看向某些墓时的台词：待墓碑与注视信号（尚未定义），先只定义不播放（L_d1_graves_sora 已在 d1_graves 里播放，O2）
line L_d1_graves_friends "[sad]…Friends. Good friends." tone="quiet, a little evasive"   # ……朋友。很好的朋友。（看向 #1–#3 的墓）
line L_d1_graves_sora "[sad]She stayed with me, right until the end. Even on the hardest days, she always knew how to make me smile." tone="quietly grieving, deeply affectionate, a faint smile at the memory, with restrained sadness underneath"   # 她一直陪着我，直到最后。即使在最难熬的日子里，她也总有办法让我笑起来。（Sora 的墓，重要伏笔）

# O2 (C01): she changes into the stargazing outfit before the walk; the English is waiting for the author's review (no audio yet)
line L_d1_change "[think]Just a moment. I'd like to get changed before we go." tone="gentle, a little shy, casual"   # 稍等一下，出发前我想换件衣服。
# O2: optional line before the Sora line (switch: var use_grave_flowers_line above; blackboard keys must be lowercase, so not camelCase); English waiting for review, no audio yet
line L_d1_graves_flowers "[sad]She loved these little blue flowers. I still bring her fresh ones." tone="soft, fond remembrance, steady and unforced; a small breath, no overt sobbing"   # 她很喜欢这些浅蓝色的小花。我现在还会给她带新鲜的花。

# P2-09: short walking lines per long route (lead chat=<prefix>); the lead step pauses them while the player lags and speaks each line once per task run (I-A)
line L_d1_talk_graves_farm "[think]It gets so peaceful out here after sunset." tone="easy, almost incidental walking chatter, no melancholy"   # 太阳下山以后，这里真安静呀。（B26）
line L_d1_talk_graves_lantern "[think]The lantern light looks warmer once the sky turns violet like this." tone="soft, observant, quiet evening warmth"   # 天变成这种紫红色的时候，灯笼的光显得更暖了。
line L_d1_talk_graves_breeze "[shy]It's just up the hill a little way. Thank you for coming with me." tone="gentle, grateful, unhurried"   # 就在前面一点点坡上。谢谢你陪我一起去。
line L_d1_talk_graves_quiet "[think]You can hear the crickets all the way from the fence at this hour." tone="easy, incidental walking chatter, calm"   # 这个点，从栅栏那边都能听见蟋蟀叫呢。

# S5 (V0.2 G01-G05): the only player thought left here is the one about the name (P_*, never voiced / not in the TTS export)
line L_d1_outfit_ask "[think]I haven't worn this in a while… It felt right for tonight." tone="soft, slightly nostalgic, a small private smile, thoughtful but not overtly sad"   # 我已经有一阵子没穿这身衣服了……不过今晚，我觉得应该穿上它。

task d1_graves once when d1.tea_done and !d1.graves_done
  clock jump 19.5
  # O2 (C01): before the walk she changes into the stargazing outfit in her study (window A of Docs/Systems/Outfit.md: door shut, player
  # cannot see her). The clock is fixed in this task and no nudge / bedtime timer runs; the longest she is away is the walk plus the
  # outfit request's own time-out (20 s), then the story goes on in whatever she wears. Never changed after "lead cemetery" starts.
  say L_d1_change
  goto study_room
  if !goto.failed
    outfit stargazing
  end
  approach player
  face player
  # U-F: the first thing she says in the new outfit; they are still near-strangers (the name Sunshine only comes at the grave), so no name here
  if !goto.failed
    say L_d1_outfit_ask
  end
  lead cemetery chat=L_d1_talk_graves_ else=L_d1_lead_wait catchup=L_d1_lead_back
  # cemetery 的蓝轴朝向 grave_memory（face 只支持 NPCPoint）
  goto cemetery
  # V03-B: B05 graves-talk music (cue "graves"; ends with this task)
  emit cemetery_talk:start
  # P1-03: no extra "look at the grave" state in Day 1 (the generic tend_graves activity stays for the Day 3+ routine); straight to the talk
  say L_d1_graves_family "[think]My family farmed here for ages. Now it's just me." tone="steady, quietly proud"   # 我的家人在这里种了很多很多年。现在只剩我了。
  wait 1.2
  # O2: she turns to Sora's main grave (gaze target = story point grave_sora_focus; not placed / confirmed yet = no head turn, she just speaks)
  look obj:grave_sora_focus
  if use_grave_flowers_line
    say L_d1_graves_flowers
    wait 0.8
  end
  say L_d1_graves_sora
  wait 1.2
  say L_d1_graves_alone "[sad]I like coming here. I feel less alone." tone="soft, wistful"   # 我喜欢来这里。我觉得没那么孤单。
  wait 1.8
  face player
  look player
  say L_d1_graves_tonight "[shy]But tonight feels different." tone="subtle brightness, as though she only just realized it"   # 但今晚，好像有点不一样。
  # G04: the first time she calls the player Sunshine
  say L_d1_graves_today "[shy]I'm glad you're here… Sunshine." tone="a sincere soft smile, a tiny shy hesitation before the name, said naturally, not ceremonially"   # 有你在，我很开心……Sunshine。
  think P_d1_graves_name "Sunshine… that's me?"   # 玩家心声（无语音）：Sunshine……是在叫我吗？ tone: quiet, unsure
  reward affection 10
  set d1.graves_done true
end

# ---------------------------------------------------------------- D1-08 看星星 21:00 ⭐ 剧情大高峰

line L_d1_stars_come "[shy]There's room right here next to me~" tone="soft, inviting"   # 我旁边还有位置哦~
line L_d1_stars_look "[shy]Look up… the sky's lovely tonight~" tone="soft, inviting, hushed"   # 抬头看看……今晚的天空很美~

line L_d1_talk_stars_night "[shy]There's a little spot behind the house where the stars look especially bright." tone="contained excitement, a small secret to share"   # 屋后有个小地方，从那里看星星格外清楚。（B27）
# P2-10: extra walking chat for the long cemetery -> stargazing route (pool shared by the 3 lead legs, each line once per run); English pending review, no audio yet
line L_d1_talk_stars_step "[think]Mind the roots here. The path's a bit uneven in the dark." tone="gentle, caring, an easy reminder, unhurried"   # 路上有树根，小心脚下。天黑了路不太平。
line L_d1_talk_stars_breeze "[shy]Feel that breeze? It always smells like hay out here at night." tone="relaxed, quietly content, enjoying the night air"   # 感觉到风了吗？夜里这里总有干草的味道。
line L_d1_talk_stars_memory "[think]I fell asleep out here once. My family carried me home." tone="fond, soft, a faint smile, wistful but light"   # 我有一次在这儿睡着了。家人把我抱回了家。
line L_d1_talk_stars_hope "[shy]I come out here whenever I want a little peace and quiet. I think you'll like it, too." tone="soft, fond, quietly excited, sharing a personal favorite place"   # 每当我想安静一会儿，就会来这里。我觉得你也会喜欢的。
line L_d1_talk_stars_thanks "[joy]Thank you for listening to me back there, Sunshine." tone="sincere, warm, a little shy"   # 谢谢你刚才听我说那些，Sunshine。

task d1_stars once when d1.graves_done and !d1.stars_done
  clock jump 21
  face player
  say L_d1_stars_follow "[shy]One more place. It's my favourite." tone="hushed, excited"   # 还有一个地方。是我最喜欢的。
  # P1-06: round the back of the house via two waypoints (no stop, no idle, no lines); house_back is no longer a stop on this route
  lead house_rear_right via chat=L_d1_talk_stars_ else=L_d1_lead_wait catchup=L_d1_lead_back
  lead house_rear_left via chat=L_d1_talk_stars_ else=L_d1_lead_wait catchup=L_d1_lead_back
  lead stargazing_kuri chat=L_d1_talk_stars_ else=L_d1_lead_wait catchup=L_d1_lead_back
  # 蓝轴是她躺下后头部的朝向；拍拍身边的草地（动作待补充）
  # Q3: Seat_Stargaze (LieDown) lists stargazing_kuri -> NpcSeatController.LieDownAt: approach -> LieDown -> Laying Idle; she stays
  # lying through every line below. While the player is on PlayerAnchor_Stargaze her subtitles go up into the sky (subtitle auto).
  pose lie at=stargazing_kuri
  say L_d1_stars_lie "[shy]Lie down with me?" tone="soft, inviting, a little shy"   # 和我一起躺下吧？
  # S5: the music starts only with the player really there (must = after two nudges she waits quietly).
  wait_player 2.5 timeout=30 else=L_d1_stars_come nudges=2 must
  # S6: VR anchor: the player's head goes to PlayerAnchor_Stargaze (fade, no walking; released by stargaze:end). Not placed / no XR rig /
  # too far = skipped and answered at once, so this wait never hangs; the music only starts after it.
  emit anchor:enter:stargaze
  wait_signal anchor:ready:stargaze timeout=8
  # 玩家抬头（俯仰角 ≥ 45° 持续 3 秒）时 PlayerGazeProbe 发出 player:look_up；45 秒没抬头就轻轻提醒（最多 2 次），之后照常继续
  wait_signal player:look_up timeout=45 else=L_d1_stars_look nudges=2
  emit bgm:stargazing
  # I-B: stars twinkle harder while she and the player stargaze (StargazeTwinkle subscribes; FOV restriction stays off meanwhile)
  emit stargaze:start
  # D3-A：对话开始时（玩家抬头之后）时钟以全游戏统一流速流动（NpcStatsConfig freeClockMinPerSec，默认 3 游戏分钟/秒），
  # 星空随时钟旋转（Main 的 StarField）。以她把话说完为准（最后是玩家心声 "…I'm getting sleepy."）；硬上限 03:00（会跨午夜，再晚天就亮了），
  # 到了就停住，对话照常说完。3 分钟/秒下 21:00→03:00 约 120 秒；First Step 107.77 秒 → 约 02:24 结束，until=3 就是上限，不会越过。
  # S5：台词卡在 First Step 的时间点上，由歌曲播放时间 song.time 驱动（不是固定停顿）。timeout 只是保底（没有 song.time 时大致按同样节奏走完）。
  # S08 在 1:10 开口、1:19 前说完；1:19–1:33 没有台词（音乐高潮）；S09 / S10 在 1:40 前；S11 心声和 S12 落在尾奏。太晚了就跳过 S07 / S08，不压高潮。
  clock flow until=3
  look sky
  wait_until song.time >= 7 timeout=11
  say L_d1_stars_names "[fun]See that bright one? I call it Biscuit. And the little one? Crumb." tone="playful half whisper, a smile on Biscuit and Crumb"   # 看到那颗亮亮的吗？我叫它饼干。旁边那颗小小的呢？叫饼干屑。
  wait_until song.time >= 18 timeout=14
  say L_d1_stars_terrible "[fun]Hehe. I named them when I was little. [shy]I guess the names just stuck." tone="playful at first, then fond and slightly nostalgic; smiling naturally, as if remembering a happy childhood habit"   # 嘿嘿。我小时候就给它们取了这些名字。结果一直叫到现在啦。
  wait_until song.time >= 28 timeout=13
  say L_d1_stars_light "[think]Did you know their light has been traveling for a long, long time?" tone="a quiet discovery she wants to share, gently curious, not teacherly"   # 你知道吗？那些星光已经在路上走了很久很久了。
  look player
  wait_until song.time >= 40 timeout=15
  say L_d1_stars_years "[think]Some of it took years to reach us. Some of it… hundreds." tone="slow enough to convey scale, a small pause before hundreds, low falling cadence"   # 有些光走了好多年才到这里。有些……甚至走了几百年。
  look sky
  wait_until song.time >= 52 timeout=15
  say L_d1_stars_past "[think]So when we look up, we're seeing little pieces of the past." tone="wonder, not melancholy; let past land softly"   # 所以我们抬头的时候，看见的其实是一小片一小片的过去。
  wait_until song.time >= 63 timeout=14
  if song.time < 66
    say L_d1_stars_distance "[think]All that light… crossing such a long distance." tone="hushed, nearly breathless, still intelligible"   # 那么多光……穿过了那么漫长的距离。
  end
  wait_until song.time >= 70 timeout=10
  if song.time < 72.5
    look player
    say L_d1_stars_here "[shy]And tonight, it reaches this little farm. Right here, with you and me." tone="builds warmth, closes in to an almost private voice for with you and me, not triumphal"   # 而今晚，它们抵达了这座小小的庄园。就在这里，和你、和我一起。
  end
  # 1:19 - 1:33: no lines, the music
  look sky
  wait_until song.time >= 93.3 timeout=26
  say L_d1_stars_wonderful "[shy]Isn't that… kind of wonderful?" tone="after a long instrumental breath, quietly delighted, almost asking herself"   # 这是不是……有点不可思议呀？
  look player
  wait_until song.time >= 96.4 timeout=6
  say L_d1_stars_glad "[shy]I'm glad we saw it together, Sunshine." tone="intimate, not loud; smile on together, the name warm at the end"   # 能和你一起看到这些，我很开心，Sunshine。
  look none
  # 心声（玩家的内心独白，淡蓝字幕，不配音）
  wait_until song.time >= 101 timeout=8
  think L_d1_think_sleepy "…I'm getting sleepy."   # ……我有点困了。
  wait_until song.time >= 104 timeout=6
  say L_d1_stars_home "[joy]Let's go home." tone="soft, content"   # 我们回家吧。
  # the last seconds of the song are nearly silent: end it (and the clock) there, not earlier
  wait_until song.time >= 107 timeout=6
  # R2-P1：说完就停在当前时刻（不再 clock jump 23）
  clock fixed
  emit stargaze:end
  # Q3: LieUp before the walk home (d1_goodnight leads only after this step); after 20 s she stands at once
  pose stand
  reward affection 15
  set d1.stars_done true
end

# ---------------------------------------------------------------- D1-09 晚安

line L_d1_talk_home_thanks "[shy]Thank you for helping today. It meant a lot." tone="sincere, soft"   # 谢谢你今天帮忙。这对我很重要。
# B24 (its alternative B28 "Mind the path here…" is not used: one of the two, not both)
line L_d1_talk_home_air "[think]The air's cooler now. I always like the walk back at night." tone="hushed, relaxed walking small-talk"   # 现在凉快多了。我一直挺喜欢晚上走回家的。
line L_d1_talk_home_tomorrow "[joy]I hope tomorrow we can do it all again, together." tone="warm, drowsy, hopeful"   # 希望明天我们还能一起做这些。
line L_d1_talk_home_porch "[shy]See the porch light? The house always looks extra cosy from out here." tone="soft, drowsy, fond and content"   # 看到门廊的灯了吗？从外面看，房子总是显得特别暖和。
line L_d1_talk_home_tea "[fun]If you're still chilly when we get inside, I can warm up a little milk." tone="warm, caring, gentle night hush"   # 进屋要是还觉得凉，我可以给你热一点牛奶。

task d1_goodnight once when d1.stars_done and !d1.goodnight
  # 观星最晚停在 03:00（可能已过午夜）。晚安时只有在 12:00–23:30 之间才跳到 23:30；过了午夜（0–3 点）不跳，否则会向前跳一整天。
  if hour >= 12 and hour < 23.5
    clock jump 23.5
  end
  # 返回路线：stargazing_kuri → stargaze_return（途经点，不停；避免沿屋角贴墙走）→ farmhouse_door（农舍入口，途经点）→ bed_side
  lead stargaze_return via chat=L_d1_talk_home_ else=L_d1_lead_wait catchup=L_d1_lead_back
  lead farmhouse_door via chat=L_d1_talk_home_ else=L_d1_lead_wait catchup=L_d1_lead_back
  lead bed_side chat=L_d1_talk_home_ else=L_d1_lead_wait catchup=L_d1_lead_back
  face player
  look player
  say L_d1_goodnight "[joy]Sleep well, Sunshine. See you in the morning~" tone="warm, a little sleepy"   # 睡个好觉，Sunshine。明天早上见~
  set d1.goodnight true
  look none
  # 她离开，回书房（她的夜间住处）
  goto study_room
end

# 睡前约束（总脉络 0.4）：60 秒内没上床 → 心声 + 视野边缘变暗；再过 60 秒 → 自动闭眼进入睡眠转场
task d1_bedtime once when d1.goodnight and !d1.done
  # 睡眠转场（SleepController）在黑屏时把 day 加 1 并发 player_awake。
  # 晚安时玩家已经上床睡着了（day 已经是 2）就不用再犯困。
  if day < 2
    # 共用的睡前约束在 reactions.story 的 bedtime_drowsy（心声 + vision:drowsy + sleep:request）
    call bedtime_drowsy
    wait_signal player_awake timeout=90
  end
  # 没有睡眠转场（测试场景）时兜底
  if day < 2
    set day 2
  end
  set d1.done true
end
