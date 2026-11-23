# ending_b.story — Ending B (session E): the reunion lines, the cellar after the credits, the morning after, and the two
# small Farm Life (captive) reactions.
#
# Flow (MenuSceneFlow.Endings, Docs/D3/Handoff.md "会话 E"): sealing -> full-screen credits -> CELLAR (she is calm, eyes on the
# floor for 10 s, then L_endb_cellar_1/2 and her left hand held out; accept = walk up to 1.3 m or click her; 20 s ->
# L_endb_cellar_3, 20 s more -> it goes on by itself; L_endb_cellar_4) -> black -> HOME: next day 08:30, the player wakes at
# WakeSpawn, she stands at bed_side; ending_b_house below -> Farm Life (Routine + Reaction, the clock runs).
#
# The welcome and cellar lines are declared here and played BY ID from MenuSceneFlow (the director is retired during that
# part, so no task can run them). ending_b_house is started BY ID after the eyes open: endb.manual is never true, so the
# director never starts it by itself (the d3.manual pattern).
# Kuri is left-handed (V0.2 B04): "hold" without hand= uses her left hand. The tea cup here is the ordinary cup: nothing arms it
# and no tea:* signal is raised, so the danger tea never starts (it is also blocked for good in Ending B, MainLineLogic.Blocked).
# Sitting and drinking at once needs an upper-body Animator layer (B04: not built), so she drinks standing at the table.
# Lines: English, tone="..." is the Fish Audio S2 prompt, Chinese reference after '#'.

var endb.manual false
var endb.done false

# ---------------------------------------------------------------- reunion (moved from the old inline strings, text unchanged)

line L_endb_welcome_1 "[surprised]You came back." tone="breathless, disbelieving, then soft"   # 你回来了。
line L_endb_welcome_2 "[fun]I'm so glad." tone="warm, relieved, a little shaky"   # 我好高兴。
line L_endb_welcome_3 "[joy]Let's live like this, together." tone="tender, quietly certain"   # 我们就这样一起生活吧。

# ---------------------------------------------------------------- the cellar, after the credits

line L_endb_cellar_1 "[joy]It's late, Sunshine. You must be tired." tone="gentle, warm, but far too calm"   # 已经很晚了，Sunshine。你一定累了。
line L_endb_cellar_2 "[fun]Come. I made the bed warm for you." tone="soft, coaxing, too calm"   # 来吧。我把床铺焐暖了。
line L_endb_cellar_3 "[sad]Please… come home with me." tone="quiet, pleading, almost a whisper"   # 求你……跟我回家。
line L_endb_cellar_4 "[joy]Home is this way." tone="content, gentle, final"   # 家在这边。

# ---------------------------------------------------------------- the morning after: breakfast, then Farm Life

task ending_b_house priority=story cooldown=1 when endb.manual
  face player
  look player
  think L_endb_wake_think "…The door. It was locked."   # 心声：……那扇门。被锁上了。 tone: quiet, cold realisation
  say L_endb_house_1 "[joy]Good morning, Sunshine. Did you sleep well?" tone="bright, tender, perfectly normal"   # 早安，Sunshine。睡得好吗？
  say L_endb_house_2 "[fun]I made breakfast. Come, it's getting cold~" tone="playful, homely"   # 我做了早餐。来吧，要凉了~
  look none
  # the table where Day 1 tea / Day 2 lunch happen; she gives up waiting after 90 s and goes on where she is
  lead dining_table timeout=90 else=L_d1_lead_wait catchup=L_d1_lead_back
  face player
  hold tea_cup
  anim drink
  wait 2.5
  look player
  say L_endb_house_3 "[joy]Let's live like this, together. Every day." tone="warm, serene, a promise"   # 我们就这样生活下去吧，一起，每一天。
  think L_endb_house_think2 "…Every day."   # 心声：……每一天。 tone: hollow, quiet
  release
  look none
  emit story:farm_life_begin
  set endb.done true
end

# ---------------------------------------------------------------- Farm Life (captive): two small reactions, Ending B only

# The front gate no longer starts an alarm or a chase after Ending B (MainLineLogic.Blocked); she only asks the player to stay.
task react_endb_gate priority=reaction cooldown=120 on=gate_open:front when endb.done
  seek player timeout=20
  face player
  look player
  say L_endb_gate "[sad]Where are you going? It's dangerous out there. Stay with me." tone="worried, soft, clinging"   # 你要去哪儿？外面很危险。留在我身边。
  look none
end

# The house cellar (StoryZone "basement", enter:basement is raised by the zone itself; no teammate signal needed).
task react_endb_cellar_door priority=reaction cooldown=120 on=enter:basement when endb.done
  seek player timeout=20
  face player
  look player
  say L_endb_cellar_door "[sad]Nobody goes down there anymore, Sunshine." tone="quiet, sad, final"   # 没人再去那里了，Sunshine。
  look none
end
