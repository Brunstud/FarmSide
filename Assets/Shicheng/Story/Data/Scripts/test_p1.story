# test_p1.story - P1 integration test: one task that uses every command.
# Scene: FarmSide/Story/Create Story Test Scene, then Play.
# Player = TestPlayer (WASD to walk, hold right mouse to look). F1 = story panel.

var trust 40
var day 1

task test_p1 priority=story once
  when !p1_done
  look none
  goto bed_side                                  # walk to the bed, turn to the point's arrow
  face player
  look player
  say L_p1_wake
  say L_p1_come nowait
  wait 1.5
  wait_player 3 timeout=12 else=L_p1_nudge       # walk up to her; 12 s idle -> nudge (max 2), then go on
  anim nod
  if trust >= 30
    say L_p1_warm
  else
    say L_p1_cold
  end
  say L_p1_kitchen
  look none
  goto kitchen_stove
  act cook 5                                     # overhead "[做饭]" for 5 s
  approach player 1.6                            # come back to the player (path distance)
  face player
  look player
  call p1_breakfast
  say L_p1_go_field
  follow on                                      # NPCFollowPlayer takes over while waiting
  wait_signal enter:field_a timeout=45 else=L_p1_hurry
  follow off
  face player
  look player
  say L_p1_field
  set p1_done true
  add day 1
  add trust 5
  unlock door_cellar                             # emits unlock:door_cellar
  hint "去地窖门口看看"                            # emits hint:去地窖门口看看
  emit story:p1_done
  say L_p1_done
end

# Sub-task used by "call". priority=routine: never auto-started in P1.
task p1_breakfast priority=routine
  say L_p1_cook_done
  anim clap
end
