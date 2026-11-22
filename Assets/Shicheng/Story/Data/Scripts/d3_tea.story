# d3_tea.story — Day 3 danger tea (D-11/12, Docs/D3/Decisions.md). Batch D3-C.
# Trigger: A's control_max (Control reaches 100). MainLineCoordinator decides whether it counts (ignored when ending B is done,
# when a tea / chase is already running, or in the Chase 1 loop), blocks the normal bed at once (SleepBlocked), waits for her to
# wake up if she is asleep (never wakes her), interrupts her routine activity, then starts d3_tea_run by id.
# Flow: stove (make tea ~6 s, label "Making tea...", cup in hand) -> seek the player -> hold the cup out: the 30 s offer timer
# starts (real seconds, owned by TeaFlow, never restarted by the player's movement) and she follows the player.
#   * the player grabs the cup (DangerousTeaCup, XRGrabInteractable) = drinks: tea:accepted -> drank:tea -> DeathCoordinator.Die(Tea)
#     (A: eyes close, 08:30, bed side). Debug panel button "Accept Tea" sends tea:accepted too.
#   * 30 s without taking it: tea:expired. Sugar line, cup back at the stove, knife from knife_rack, fierce face, then
#     chase start cause=Tea from=marked (marked = where the player was when the 30 s ran out). Caught = Die(Tea), no forced feeding.
# Parameters: brew time = "act make_tea 6" below; offer time = TeaFlow.OfferSeconds (30 s); chase numbers = NpcStatsConfig > Chase.
# Items: tea_cup = the one scene cup ("TeaCup", the same item as the Day 1 tea; MainLineCoordinator adds DangerousTeaCup to it);
#        knife = ItemCatalog entry (prefab filled in by FarmSide/Tools/Build/Story/Add Day 3 Props if empty).
# Lines: English, tone="..." is the Fish Audio S2 prompt, Chinese reference after '#'.

var d3.tea_expired false

line L_d3_tea_offer "[joy]You look tired, Sunshine. I made you some tea." tone="sweet, soft"   # 你看起来累了，Sunshine。我给你泡了杯茶。
line L_d3_tea_sugar "[fun]Hmm? Not sweet enough? Let me add some sugar~" tone="playful, sweet"   # 嗯？不够甜吗？我再给你加点糖~

task d3_tea_run priority=story cooldown=2 when d3.manual
  set d3.tea_expired false
  goto kitchen_stove
  act make_tea 6
  hold tea_cup
  emit tea:cup_ready
  seek player
  face player
  look player
  # no dedicated hand-out animation yet: she faces the player with the cup held forward
  anim give
  emit tea:offer
  say L_d3_tea_offer
  follow on
  wait_signal tea:accepted|tea:expired
  follow off
  if d3.tea_expired
    face player
    look player
    say L_d3_tea_sugar
    goto kitchen_stove
    release
    goto knife_rack
    hold knife
    set d3.knife true
    emit d3:face_angry
    chase start cause=Tea from=marked
    wait_signal chase:end
  end
  # the Tea chase may have become Chase 1 (front gate opened): then the knife and the face stay for d3_chase1_go
  if !did.alarm
    release
    set d3.knife false
    emit d3:face_clear
  end
end
