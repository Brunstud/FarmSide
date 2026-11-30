# kuri_social.story (was d3_social.story; task ids d3_social_find / _check / _hold stay, V03-R S05) — Day 3+ free mode: her "active social" behaviour (D-17 / D-18 / D-19, Docs/D3/Decisions.md). Batch D3-D.
# The rules (timers, tiers, stalk, task board) are in Core/SocialLogic.cs; SocialCoordinator (Runtime) starts the three body
# tasks below BY ID and speaks the chat / check / cover / commission lines itself (it picks one at random, never the last one).
# The tasks only hold the Story layer so no reaction or routine takes the body while she walks over and talks:
#   d3_social_find   seek player (talk distance) -> social:arrived -> the coordinator talks -> social:done
#   d3_social_check  seek player to ~5 m          -> social:arrived -> the coordinator looks / talks -> social:done
#   d3_social_hold   nothing; the coordinator walks her (stalk: behind the player, outside the view cone) until social:done
# d3_hm is a real reaction: detection reached 50 (kuri:hm) -> she stops, looks at the player for 1.5 s, "Hm?", goes on.
#   Cooldown 10 s = the cooldown= below. It never starts over a story task, a chase or the tea (director rules for reactions).
# Parameters: NpcStatsConfig > settings > social (intervals, stalk, board, rewards).
# V03-R: the same file and the same SocialCoordinator also run the Ending B Farm Life (after endb.done): finds, chat, task board and
# commissions; no stalk, and a check there only says the one soft boundary line (L_d3_boundary_1) or a light remark.
# Lines: English, tone="..." is the Fish Audio S2 prompt, Chinese reference after '#'.

# ---- Hm? (detection >= 50)
line L_d3_hm "[surprised]Hm?" tone="curious, wary"   # 嗯？

# ---- chat when she comes to find you: close (affection >= closeAffection)
line L_d3_chat_c_1 "[joy]I was just thinking about you, Sunshine." tone="warm, soft"   # 我刚好在想你，Sunshine。
line L_d3_chat_c_2 "[shy]Is it silly that I walked all this way just to say hi?" tone="shy, soft laugh"   # 我专门走过来就为了打声招呼，是不是有点傻？
line L_d3_chat_c_3 "[joy]The house feels warmer when you're around, you know." tone="tender, quiet"   # 你在的时候，房子都显得暖和些，你知道吗。
line L_d3_chat_c_4 "[fun]I made a little list of things I want to do with you. Don't laugh." tone="playful, bashful"   # 我列了张小清单，都是想和你一起做的事。别笑。
line L_d3_chat_c_5 "[shy]Stay close for a bit, okay? Just a little while." tone="soft, a little needy"   # 靠近我待一会儿，好吗？就一小会儿。

# ---- chat when she comes to find you: familiar (below closeAffection)
line L_d3_chat_f_1 "[joy]Oh, hi there. Enjoying the farm?" tone="friendly, casual"   # 哦，你好呀。喜欢这座农场吗？
line L_d3_chat_f_3 "[neutral]I was passing by. Need anything, Sunshine?" tone="polite, easy"   # 我路过而已。需要什么吗，Sunshine？
line L_d3_chat_f_4 "[joy]The sheep are in a good mood today. You could visit them." tone="cheerful, light"   # 今天小羊心情不错。你可以去看看它们。
line L_d3_chat_f_5 "[fun]Just checking you're still in one piece!" tone="light, teasing"   # 就是看看你还完好无损！
line L_d3_chat_f_6 "[joy]Work hard, rest well. That's the farm way." tone="warm, easygoing"   # 好好干活，好好休息。这就是农场的节奏。

# ---- V03-R chat additions (only existing signals / keys; V03 section 3 candidates, NOT approved lines: listen before paid TTS)
# R03/R05: the empty "good days" praise and the rain line are gone (the sky is always clear); these name something that really happened.
line L_d3_chat_g_1 "[joy]Oh, there you are! Everything alright?" tone="relieved but casual, natural helpfulness"   # 噢，你在这儿呀！一切还好吗？（找到玩家；亲近 / 普通池都用）
line L_d3_chat_sheep "[fun]Clover's been following me around all day. She's such a sweetheart!" tone="fond, playful, matter-of-fact"   # Clover 一整天都跟着我呢。它真是个小可爱！（只在她刚照看完小羊——routine feed / tend_sheep——之后说；原候选 "Look at her!" 她在走向玩家，改了）
line L_d3_chat_fire "[shy]I still think about that evening by the fire sometimes." tone="soft nostalgia, honest not sentimental"   # 我偶尔还会想起那个在壁炉旁的晚上。（只在 d2.fireside_done 且亲近时说，15 分钟内不重复）

# ---- V03-R: she is busy with her own routine and the player clicks her (react_click_busy in reactions.story)
# (the line itself is declared in reactions.story next to the reaction)

# ---- check on the player: something is wrong, Control 20-39 (request) / 40+ (remind)
line L_d3_check_req_1 "[shy]Could you not...? For me?" tone="soft, pleading, trying to smile"   # 能不能别……为了我？
line L_d3_check_req_2 "[sad]I'd feel better if you stayed away from there. Please?" tone="gentle, worried"   # 你要是离那里远一点，我会安心些。好吗？
line L_d3_check_req_3 "[shy]Hey... could you put that down? It makes me nervous." tone="soft, uneasy"   # 嘿……能把那个放下吗？我会紧张。
line L_d3_check_rem_1 "[neutral]Sunshine. I asked you nicely. Don't make me ask again." tone="calm, firm, an edge underneath"   # Sunshine。我好好说过了。别让我再说一遍。
line L_d3_check_rem_2 "[sad]Why do you keep doing that? You know it hurts me." tone="low, hurt, tight"   # 你为什么总是这样？你知道我会难受。
line L_d3_check_rem_3 "[neutral]That isn't yours to touch. Come away from there." tone="flat, controlled"   # 那不是你该碰的。离开那里。

# ---- check on the player: nothing wrong (a light remark, or she just leaves)
line L_d3_check_ok_1 "[joy]Just making sure you're alright. Carry on!" tone="light, easy"   # 只是看看你好不好。继续吧！
line L_d3_check_ok_2 "[fun]Don't mind me. I'm only looking." tone="playful, relaxed"   # 别在意我。我只是看看。
line L_d3_check_ok_3 "[joy]All good here? Good." tone="relaxed, pleased"   # 这儿一切都好吧？那就好。

# ---- Ending B only: her one soft private boundary (a check session sees the player in a forbidden zone; never the Day 3 request / reminder ladder)
line L_d3_boundary_1 "[neutral]I'd rather you didn't go in there, Sunshine." tone="soft boundary, quietly definite"   # 我还是希望你不要进去，Sunshine。（只在 Ending B 的 check 里说，15 分钟冷却）

# ---- stalk busted: the player saw her; she walks up as if she had been looking for them all along
line L_d3_cover_1 "[joy]Oh! There you are, Sunshine." tone="bright, covering, a little too quick"   # 哦！原来你在这儿，Sunshine。
line L_d3_cover_2 "[surprised]Oh! I was just looking for you!" tone="bright, flustered, covering"   # 哦！我正在找你呢！
line L_d3_cover_3 "[joy]Ah, Sunshine! There you are. I've been all over." tone="cheerful, overly casual, covering"   # 啊，Sunshine！你在这儿。我到处找你呢。

# ---- commissions: she hands one out (two variants each)
line L_d3_post_water_1 "[joy]Could you water the field today? The plants look thirsty." tone="warm, asking"   # 今天能浇一下田吗？作物看起来渴了。
line L_d3_post_water_2 "[shy]If you have a moment, the crops could use some water." tone="soft, hopeful"   # 要是有空，作物需要浇点水。
line L_d3_post_sweep_1 "[joy]The floors could use a sweep, if you feel like it." tone="light, asking"   # 地板该扫一扫了，你要是愿意的话。
line L_d3_post_sweep_2 "[fun]Dust everywhere! Would you mind sweeping up a little?" tone="playful, asking"   # 到处是灰！你介意扫一扫吗？
line L_d3_post_tea_1 "[shy]Would you make me a cup of tea sometime? I'd love that." tone="shy, sweet"   # 你什么时候给我泡杯茶好吗？我会很开心。
line L_d3_post_tea_2 "[joy]I've been craving tea. Maybe you could make me some?" tone="warm, hopeful"   # 我一直想喝茶。也许你能给我泡一杯？
line L_d3_post_dish_1 "[joy]Maybe you could cook something for us? I'd love to taste it." tone="warm, curious"   # 你要不要给我们做点吃的？我想尝尝。
line L_d3_post_dish_2 "[fun]I'm curious what you'd make for dinner. Care to try a dish?" tone="playful, curious"   # 我好奇你会做什么晚饭。试做一道菜？
line L_d3_post_harvest_1 "[joy]The vegetables look ready. Could you bring in the harvest?" tone="warm, asking"   # 菜看起来熟了。你能去收一下吗？
line L_d3_post_harvest_2 "[fun]The field is full of ripe things. Harvest day, maybe?" tone="cheerful, light"   # 田里全是熟透的东西。也许该收菜了？
line L_d3_post_sheep_1 "[joy]The sheep might be hungry. Would you feed them for me?" tone="warm, asking"   # 小羊可能饿了。你能帮我喂喂它们吗？
line L_d3_post_sheep_2 "[shy]The little ones would love some food from you." tone="soft, fond"   # 小家伙们会喜欢你给的食物的。
# G：新委托（全部是队友的真实信号：挤奶 milked:cow、翻地 tilled:*、剪毛 sheared:sheep 由 Zijian 发；浇盆栽 task_done:water_houseplant 由 Yunfan 发）
line L_d3_post_milk_1 "[joy]The cow's ready for milking. Would you give it a try?" tone="warm, asking"   # 奶牛该挤奶了。你要不要试试？
line L_d3_post_milk_2 "[fun]Fresh milk would be lovely today, if you have a moment~" tone="playful, hopeful"   # 今天要是有新鲜牛奶就好了，你有空的话~
line L_d3_post_till_1 "[joy]Could you till a bed in the field? The soil's gone hard again." tone="warm, asking"   # 能帮我翻一块田吗？土又变硬了。
line L_d3_post_till_2 "[fun]The hoe misses you. Maybe turn over a bed or two?" tone="playful, light"   # 锄头想你了。翻一两块田怎么样？
line L_d3_post_shear_1 "[joy]One of the sheep is getting so woolly. Would you shear her?" tone="fond, asking"   # 有只小羊毛长得好厚了。你能帮它剪剪吗？
line L_d3_post_shear_2 "[shy]A little trim would keep them cool. Only if you like~" tone="soft, no pressure"   # 剪一剪毛它们会凉快些。你愿意的话~
line L_d3_post_houseplant_1 "[shy]The plant by the window looks thirsty again. Could you water it?" tone="soft, asking"   # 窗边的盆栽好像又渴了。你能浇一下吗？
line L_d3_post_houseplant_2 "[joy]Would you give the house plant a drink? It perks up for you." tone="warm, light"   # 能给盆栽浇点水吗？你一浇它就精神了。

# ---- commissions: her reply when one is done (one each)
line L_d3_done_water "[joy]The field looks so green. Thank you, Sunshine!" tone="bright, grateful"   # 田里绿油油的。谢谢你，Sunshine！
line L_d3_done_sweep "[joy]It's so clean in here now. Thank you!" tone="warm, pleased"   # 现在屋里真干净。谢谢你！
line L_d3_done_tea "[shy]Oh, tea for me? You're so sweet." tone="shy, touched"   # 哦，给我的茶？你真贴心。
line L_d3_done_dish "[joy]That smells wonderful. Thank you for cooking!" tone="delighted, warm"   # 闻起来真香。谢谢你做饭！
line L_d3_done_harvest "[joy]What a haul! You did great." tone="cheerful, proud"   # 收获真多！你做得太棒了。
line L_d3_done_sheep "[fun]The sheep are happy. So am I." tone="soft, content"   # 小羊很开心。我也是。
line L_d3_done_milk "[joy]Fresh milk! You're a natural, Sunshine." tone="delighted, warm"   # 新鲜牛奶！你天生就会，Sunshine。
line L_d3_done_till "[joy]Nice and soft again. Thank you for the hard work!" tone="pleased, grateful"   # 又变得松松软软了。辛苦你啦！
line L_d3_done_shear "[fun]She looks so light now. I think she's smiling." tone="playful, fond"   # 它现在看起来好轻快。我觉得它在笑呢。
line L_d3_done_houseplant "[shy]Look at it perk up. Thank you for remembering." tone="soft, touched"   # 你看它精神起来了。谢谢你还记得。
line L_d3_done_houseplant_2 "[joy]You remembered to water the little plant. Thank you!" tone="genuinely grateful, specific praise"   # 你还记得给小盆栽浇水呀。谢谢你！（V03-R 具体感谢；DoneLine 一半几率用这句）

# ---- U-B: she sees the player holding a key (study_key / gate_key; Day 3+ free mode only, KeyWatchCoordinator + Core/KeyWatch.cs)
# Low Control: she walks over, asks what it is for and stays near until item_drop. Control up: she asks outright and follows close
# (the top tier jogs after the player). Still held after escalateSeconds: Suspicion up and the heavier line (L_d3_key_press), capped by maxLevel.
# Put down: one soothing line (L_d3_key_release), then her routine. Nothing ever holds the player. Numbers: NpcStatsConfig > settings > keyWatch.
# New lines, English only, pending (no TTS yet); Chinese reference after '#'.
line L_d3_key_ask "[neutral]Oh, Sunshine... what are you going to do with that?" tone="light, curious, friendly on the surface, careful underneath"   # 噢，Sunshine……你拿着那个是要做什么呀？（低档：走过来问，Sunshine 语气）
line L_d3_key_demand "[sad]Put it down, Sunshine. Please. Right now." tone="quiet, firm, controlled, a thin edge of pleading"   # 把它放下，Sunshine。拜托。现在就放下。（control 升高：明确要求）
line L_d3_key_press "[neutral]I said put it down. Don't make me ask again." tone="low, flat, patient on the surface, heavier than before, an edge underneath"   # 我说了，放下。别让我再说一遍。（一直不放：每升一级说一次，suspicion 同时增加）
line L_d3_key_release "[joy]There. Thank you, Sunshine. See? That wasn't so hard." tone="soft relief, warm, the smile coming back, easing the tension"   # 好了。谢谢你，Sunshine。看，也没那么难吧。（放下后：缓和）

# ---- body tasks (started by id from SocialCoordinator; d3.manual is never true, so the director never starts them itself)
task d3_social_find priority=story cooldown=2 when d3.manual
  seek player timeout=40
  look player
  emit social:arrived
  wait_signal social:done
end

task d3_social_check priority=story cooldown=2 when d3.manual
  seek player dist=5 timeout=40
  look player
  emit social:arrived
  wait_signal social:done
end

task d3_social_hold priority=story cooldown=2 when d3.manual
  wait_signal social:done
end

# U-B: holds the Story layer while KeyWatchCoordinator walks her to the player and speaks the L_key_* lines; keywatch:done ends it.
task d3_key_hold priority=story cooldown=2 when d3.manual
  wait_signal keywatch:done
end

# ---- "Hm?" (kuri:hm: detection reached 50). Reaction layer: the routine pauses and resumes by itself.
task d3_hm priority=reaction cooldown=10 on=kuri:hm
  look player
  say L_d3_hm nowait
  wait 1.5
  look none
end
