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
  wait_player 3 timeout=10 else=L_p2_nudge nudges=1
  set p2_done true
end

# Reaction: player stands still for 20 s (player_idle). trust < 30 so it does not overlap
# react_hungry_player in reactions.story (trust >= 30).
task test_p2_idle priority=reaction cooldown=60 when player_idle and trust < 30
  face player
  look player
  say L_p2_idle
  anim wave
end
