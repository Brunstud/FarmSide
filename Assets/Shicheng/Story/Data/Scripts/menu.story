# menu.story — every line Kuri says in the MENU (V0.3 P2). One file, no code: edit a line here and play.
#
# The Menu scene has no Director, so these are only line declarations (no tasks). MenuKuriPresenter performs them BY ID (like the
# L_endb_welcome_* lines): MenuConfig.Line.id -> this file (text) and Resources/StoryAudio/<id> (voice). If this file is missing, or
# an id is not found here, the Menu falls back to the same text kept in MenuConfig.cs (Default*() / field values): keep both in step.
#
# Rules: English text; tone="..." is the Fish Audio S2 prompt (no brackets); the leading [tag]s ([joy] [shy] [fun] [sad] [neutral] ...)
# only drive the face and are NOT sent to TTS (Export TTS Script strips them, the voice gets "[tone] text"). Chinese reference after '#'.
# Registered by FarmSide > Tools > Build > Story > Register Day 3 Scripts (FarmNpcContent.scripts); voices: Export TTS Script.
#
# ID                              | When it plays
# --------------------------------+-------------------------------------------------------------------------------------------
# L_menu_welcome_initial          | Menu opens, Initial (never cleared Ending A) - used when M01-M03 below are not switched on
# L_menu_welcome_revealed         | Menu opens, Revealed - only when MenuConfig.playRevealedWelcome is on (default off)
# L_menu_m01_hello .. m03_inside  | Initial opening, 3 lines + right-hand wave (candidate: MenuConfig.firstWelcome empty = off, copy them in to use)
# L_menu_m04_farewell             | Start / Restart clicked (right-hand wave), then the eyes close
# L_menu_m05_settings             | first Settings click per Menu entry (FOV tip)
# L_menu_m06_credits_first        | first Credits click, Ending A not cleared
# L_menu_m07 / m08_credits_cleared| first Credits click, Revealed
# L_menu_m09 / m10 / m11_quit     | first touch of Quit, not cleared
# L_menu_m12 / m13_quit_cleared   | first touch of Quit, Revealed
# L_menu_m14 / m15_ending_welcome | Ending A arrival in the Menu (right-hand wave), before the credits
# L_menu_hover_<mode>_<button>    | hovering a button: ONLY the Farm Life plank speaks (hover lines of the others are off: speakHoverLines)
# L_menu_hover_revealed_farmlife  | the Farm Life plank is hovered (Revealed), once per hover, 8 s cooldown
# L_menu_farmlife_unlock          | once per save: after the FIRST Ending A credits, back in the Revealed Menu (waits for a gap)

# ---------------------------------------------------------------- welcome

line L_menu_welcome_initial "Welcome to FarmSide. I've been waiting for you so long." tone="warm, soft, a quiet hint of longing, unhurried"   # 欢迎来到 FarmSide。我等你好久了。
line L_menu_welcome_revealed "Welcome back, Sunshine." tone="warm, fond, quietly pleased"   # 欢迎回来，Sunshine。

# ---------------------------------------------------------------- M01-M03 first opening (candidates, off by default)

line L_menu_m01_hello "[joy]Oh! Hello there! Welcome to Sunshine Farm!" tone="bright, genuinely pleased, buoyant start, gentle landing on the farm name"   # 噢！你好呀！欢迎来到阳光庄园！（右手挥手，微微前倾）
line L_menu_m02_goods "[joy]These tomatoes and carrots are fresh from the field. And the milk and wool are from our animals!" tone="proud of ordinary farm work, playful lift on milk and wool, no sales pitch"   # 这些番茄和胡萝卜刚从田里收来。牛奶和羊毛也是我们养的小动物带来的哦！
line L_menu_m03_inside "[shy]There's so much to do inside. I've been looking forward to sharing it with you." tone="sincere anticipation, softer on the second sentence, inviting never needy"   # 庄园里有好多事情可以做。我一直很期待和你一起体验。

# ---------------------------------------------------------------- M04 / M05 buttons

line L_menu_m04_farewell "[joy]Ready? Then let's make a lovely day of it!" tone="light upward energy on Ready, a short happy exhale"   # 准备好了吗？那我们一起度过美好的一天吧！
line L_menu_m05_settings "[fun]Oh, the settings? If you're playing in VR, try turning the FOV up a little. It can feel much nicer that way~" tone="casual personal tip, brisk, a tiny smile at the end"   # 噢，要调整设置吗？如果你用的是VR，可以试着把FOV调高一点。体验可能会舒服很多哦～

# ---------------------------------------------------------------- M06-M08 credits

line L_menu_m06_credits_first "[shy]These are the people who helped me build this little farm. I couldn't have done it without them." tone="quiet pride and gratitude, stress on helped and without them"   # 这些是帮我一起建造这座小农场的人。没有他们，我可做不到。
line L_menu_m07_credits_cleared_1 "[neutral]These were the first people to visit our farm. I caught every single one of them." tone="first sentence fond; second flat, precise, matter-of-fact, not sinister"   # 这些是最早来到我们庄园的人。我把他们一个不落地全抓住了。
line L_menu_m08_credits_cleared_2 "[fun]...Hehe. I'm kidding! I didn't scare you, did I?" tone="a small natural giggle, teasing warmth returns quickly, not villainous"   # ……嘿嘿。开玩笑的啦！我没吓到你吧？

# ---------------------------------------------------------------- M09-M13 quit

line L_menu_m09_quit_1 "[neutral]Oh... leaving already?" tone="brightness drops at once, a short breath, low and unforced, not angry"   # 噢……这么快就要走了吗？
line L_menu_m10_quit_2 "[sad]I was hoping we'd have a little more time." tone="tender disappointment, no crying, no guilt-trip"   # 我还想着，我们能再多待一会儿呢。
line L_menu_m11_quit_3 "[shy]It's alright. I'll be right here." tone="quiet recovery, a faint smile, tiny weight on here, no ominous reverb"   # 没关系。我就在这里。
line L_menu_m12_quit_cleared_1 "[neutral]Going so soon, Sunshine?" tone="familiar, a small disappointed dip, no accusation"   # 这么快就要走了吗，Sunshine？
line L_menu_m13_quit_cleared_2 "[shy]Then... I'll see you again." tone="a small sincere promise rather than a threat, slow but not creepy"   # 那……我们下次再见。

# ---------------------------------------------------------------- M14 / M15 Ending A arrival

line L_menu_m14_ending_welcome_1 "[joy]You made it, Sunshine! I'm so proud of you." tone="real delighted relief, brighter than the ordinary welcome"   # 你做到了，Sunshine！我真为你骄傲。
line L_menu_m15_ending_welcome_2 "[shy]Welcome back." tone="soft, intimate, a small warm smile"   # 欢迎回来。

# ---------------------------------------------------------------- button hovers (only the Farm Life plank speaks; the rest stay silent by default)

line L_menu_hover_initial_start "Ready, Sunshine?" tone="bright, eager, a small smile"   # 准备好了吗，Sunshine？
line L_menu_hover_initial_settings "Take your time!" tone="relaxed, encouraging"   # 慢慢来！
line L_menu_hover_initial_credits "We made this with love." tone="shy, warm, a little proud"   # 我们是用心做的。
line L_menu_hover_initial_quit "Oh... leaving already?" tone="brightness drops, soft, low and unforced"   # 噢……这就要走了吗？
line L_menu_hover_revealed_start "Another day together?" tone="warm, hopeful, easy"   # 再一起过一天吗？
line L_menu_hover_revealed_settings "Make yourself comfortable." tone="calm, gentle, at ease"   # 随意一点，舒服最重要。
line L_menu_hover_revealed_credits "That was quite an adventure, wasn't it?" tone="proud, fond, reminiscing"   # 那可真是一场冒险，对吧？
line L_menu_hover_revealed_quit "Leaving again?" tone="quiet, serious, a little wistful"   # 又要走了吗？

# ---------------------------------------------------------------- Farm Life (Revealed only)

# Hovering the plank. Expression: joy -> shy -> fun.
line L_menu_hover_revealed_farmlife "[joy]The whole farm is yours! [shy]...Well, ours. [fun]Hehe~" tone="cheerful and welcoming at first; a tiny mischievous pause before ours; followed by a soft, genuine giggle"   # 整个农场都是你的啦！……好吧，是我们的。嘿嘿~

# Once per save, after the first Ending A credits, back in the Revealed Menu. She looks at the new plank. Expression: joy -> fun, a slight head tilt.
line L_menu_farmlife_unlock "[joy]Oh, and one more thing, Sunshine! I've saved a little something for you — [fun]Farm Life! A little peace and quiet. You've earned it~" tone="bright, playful, pleasantly excited; genuinely happy to offer the player something relaxing; a light smile at the end"   # 噢，对了，还有一件事，Sunshine！我给你留了一份小礼物——Farm Life！终于可以安安静静地休息一下啦。这可是你应得的哦~
