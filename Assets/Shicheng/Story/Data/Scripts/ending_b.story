# ending_b.story — Ending B (session E, S2): the reunion lines, the cellar after the credits, the morning after, and the two
# small Farm Life (captive) reactions.
#
# Flow (MenuSceneFlow.Endings, Docs/D3/Handoff.md "会话 E" + "S2"): sealing -> blackout (the Ending B song starts, one lock, plays to
# its own end across everything below) -> full-screen credits -> CELLAR (she is calm, eyes on the floor for 4 s, L_endb_cellar_1, then
# L_endb_cellar_2 with her left hand held out; accept = walk up to 1.3 m or click her; 15 s -> it goes on by itself) -> black -> HOME:
# next day 08:30, the player wakes at WakeSpawn, she stands at bed_side; ending_b_house below (two lines) -> Farm Life.
#
# The welcome and cellar lines are declared here and played BY ID from MenuSceneFlow (the director is retired during that
# part, so no task can run them). ending_b_house is started BY ID after the eyes open: endb.manual is never true, so the
# director never starts it by itself (the d3.manual pattern). The danger tea never starts here (MainLineLogic.Blocked).
# Lines: English, tone="..." is the Fish Audio S2 prompt, Chinese reference after '#'.

var endb.manual false
var endb.done false
var endb.cellar_said false

# ---------------------------------------------------------------- reunion (moved from the old inline strings, text unchanged)

line L_endb_welcome_1 "[surprised]You came back." tone="breathless, disbelieving, then soft"   # 你回来了。
line L_endb_welcome_2 "[fun]I'm so glad." tone="warm, relieved, a little shaky"   # 我好高兴。
line L_endb_welcome_3 "[joy]Let's live like this, together." tone="tender, quietly certain"   # 我们就这样一起生活吧。
line L_endb_forever "[joy]Forever." tone="genuinely happy, soft and affectionate, almost whispered; a tender sense of certainty, no sinister emphasis"   # 永远。（单独一句：welcome_3 之后停顿约 1 s 再说，MenuSceneFlow.Endings；之后才是封门 / 标题 / Credits）

# ---------------------------------------------------------------- the cellar, after the credits

line L_endb_cellar_1 "[joy]It's late, Sunshine. You must be tired." tone="warm, caring, matter of fact, not ominous"   # 很晚了，Sunshine。你一定累了吧。
line L_endb_cellar_2 "[joy]Come on. Let's go home." tone="gentle everyday invitation, normal voice"   # 走吧。我们回家。（左手 ReachOut）

# ---------------------------------------------------------------- the morning after: two lines, then Farm Life

task ending_b_house priority=story cooldown=1 when endb.manual
  face player
  look player
  say L_endb_house_1 "[joy]Good morning, Sunshine. Did you sleep well?" tone="naturally bright, familiar, not overly romantic"   # 早安，Sunshine。睡得好吗？
  say L_endb_house_2 "[shy]It's nice knowing we'll have mornings like this every day." tone="quietly happy, subtle stress on every day"   # 一想到我们以后每天早晨都能这样，真好。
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
  say L_endb_gate "[shy]Going somewhere, Sunshine? I was hoping we'd spend a little time together." tone="soft concern, restrained clinging"   # 要去哪儿呀，Sunshine？我还想着和你一起待会儿呢。
  look none
end

# The house cellar (StoryZone "basement", enter:basement is raised by the zone itself; no teammate signal needed).
# Spoken once per session; later visits only get a look and a pause (the line below has no words: no voice).
task react_endb_cellar_door priority=reaction cooldown=120 on=enter:basement when endb.done and !endb.cellar_said
  seek player timeout=20
  face player
  look player
  set endb.cellar_said true
  say L_endb_cellar_door "[sad]Nobody goes down there anymore, Sunshine." tone="quiet, settled, faintly wistful, not threatening"   # 再也没人去下面了，Sunshine。
  look none
end

task react_endb_cellar_door_again priority=reaction cooldown=120 on=enter:basement when endb.done and endb.cellar_said
  face player
  look player
  say L_endb_cellar_door_quiet "[sad]…" tone="silent"   # ……（无声：只有表情和停顿）
  wait 1.5
  look none
end
