# test_p2.story - P2 integration test (StoryTest scene, NpcDirector).
# Clock starts at 06:00 and flows 1 game minute per second (F6 = x10, F8 = next slot).
# At 09:15 the story task interrupts "till" (route field_a <-> field_b); afterwards she goes back to the route.
# (09:15 rather than 09:00 so you can see "till" running before it is interrupted.)

task test_p2_morning priority=story once
  when hour >= 9.25 and !p2_done
  approach player                                 # talk distance (shrinks with mask_crack)
  face player
  look player
  say L_p2_morning_1
  wait 1
  say L_p2_morning_2
  say L_test_inline "[joy]内联台词测试"           # P3a: inline line (Export Inline Lines To CSV copies it to lines.csv)
  wait_player 3 timeout=10 else=L_p2_nudge nudges=1
  set p2_done true
end

var p3a_go false
var p3a_free_go false

# P3a: signal buffer test. Start it with NpcDirector > Debug Start (startTask = test_p3a_wait) or right-click > Start Task.
# She sits at dining_chair facing the cellar. Walk into forbidden_cellar until she catches you (react_caught,
# interrupt=story); press 1 (watered:field_b) while she scolds you; after the reaction the wait is already satisfied.
# The clock stays frozen while this task is active (priority=story => time=frozen).
task test_p3a_wait priority=story once when p3a_go
  goto dining_chair
  look player
  say L_p3a_ask "[fun]帮我去把 field_b 浇一下吧（按 1）。"
  wait_signal watered:field_b timeout=120 else=L_p3a_nudge nudges=3
  say L_p3a_thanks "[joy]谢谢！今天的菜一定长得很好。"
  set p3a_done true
end

# P3a: time=free story task — the clock keeps its idle mode (flow) while she works.
task test_p3a_free priority=story once time=free when p3a_free_go
  goto field_a
  act water 20
  say L_p3a_free_done "[fun]浇完啦，时间过得真快。"
end

# Reaction: player stands still for 20 s (player_idle). trust < 30 so it does not overlap
# react_hungry_player in reactions.story (trust >= 30).
task test_p2_idle priority=reaction cooldown=60 when player_idle and trust < 30
  face player
  look player
  say L_p2_idle
  anim wave
end
