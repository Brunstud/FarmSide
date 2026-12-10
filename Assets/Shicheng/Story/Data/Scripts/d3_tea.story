# d3_tea.story — Day 3 danger tea (D-11/12, Docs/D3/Decisions.md). Batch D3-C, V0.2 B04 / B07, V03-R.
# Trigger: A's control_max (Control reaches 100). MainLineCoordinator decides whether it counts (ignored when ending B is done,
# when a tea / chase is already running, or in the Chase 1 loop), blocks the normal bed at once (SleepBlocked), waits for her to
# wake up if she is asleep (never wakes her), interrupts her routine activity, then starts d3_tea_run by id.
# Kuri is left-handed (V0.2 B04): "hold" without hand= uses her left hand (NpcHands.Dominant), the cup and the knife too.
# Flow: stove (make tea ~6 s, label "Making tea...", cup in the left hand) -> seek the player -> "anim reachout" (Reaching Out,
# plays once and holds its last frame) -> she says the invitation line with the arm out -> tea:offer: the 10 s offer timer starts
# (V03-R: only AFTER the line is finished; real seconds, owned by TeaFlow, never restarted by the player's movement or turning)
# and she follows the player (whenever she stands still again the coordinator holds the arm out again).
#   * the player clicks Kuri or the cup (click = drink, DangerousTeaCup) = tea:accepted: the coordinator stops this task, the cup
#     shrinks away (0.8 s, arm still held out), then drank:tea -> DeathCoordinator.Die(Tea) (A: eyes close, 08:30, bed side).
#     Debug panel: "Accept Tea" (tea:accepted) or npc:click.
#   * 10 s without taking it: tea:expired (the panel's "Tea Expire" is settled the same way, once). The honey line (no honey
#     interaction: it is only her excuse), the cup is set down where she stands (it stays there, an ordinary cup again), knife
#     from knife_rack, fierce face, then chase start cause=Tea from=marked (marked = where the player was when the 10 s ran out).
#     Caught = Die(Tea), no forced feeding.
# Parameters: brew time = "act make_tea 6" below; offer time = TeaFlow.OfferSeconds (10 s); chase numbers = NpcStatsConfig > Chase.
# Items: tea_cup = the one scene cup ("TeaCup", the same item as the Day 1 tea; MainLineCoordinator adds DangerousTeaCup to it);
#        knife = ItemCatalog entry (prefab filled in by FarmSide/Tools/Build/Story/Add Day 3 Props if empty).
# d3.knife is a mirror written by the coordinator every frame (is the knife in her left hand now?), not a flag the script owns.
# Lines: English, tone="..." is the Fish Audio S2 prompt, Chinese reference after '#'.

var d3.tea_expired false

line L_d3_tea_offer "[joy]Sunshine! I made you some tea. Would you like some?" tone="warm, genuinely caring, softly inviting, a familiar cheerful smile; no sinister undertone"   # Sunshine！我给你泡了杯茶。要不要喝一点呀？
line L_d3_tea_sugar "[fun]Oh! I forgot the honey. Just a moment, Sunshine~" tone="quick natural realization, smiling reassurance; after the line she goes silent and serious"   # 噢！我忘记加蜂蜜了。等我一下，Sunshine~（V03 S01；只是借口，不加蜂蜜交互；id 沿用 sugar）

task d3_tea_run priority=story cooldown=2 when d3.manual
  set d3.tea_expired false
  goto kitchen_stove
  act make_tea 6
  hold tea_cup
  emit tea:cup_ready
  seek player max=6 silent=true
  face player
  look player
  anim reachout
  # V03-R: the invitation is said with the arm out; the offer timer (tea:offer) starts when she has finished speaking
  say L_d3_tea_offer
  emit tea:offer
  follow on
  wait_signal tea:accepted|tea:expired
  follow off
  if d3.tea_expired
    face player
    look player
    say L_d3_tea_sugar
    # the cup stays here: set down straight below her hand (floor / table), no longer dangerous
    release
    goto knife_rack
    hold knife
    emit d3:face_angry
    chase start cause=Tea from=marked
    wait_signal chase:end
  end
  # the Tea chase may have become Chase 1 (front gate opened): then the knife and the face stay for d3_chase1_go
  if !did.alarm
    release
    emit d3:face_clear
  end
end
