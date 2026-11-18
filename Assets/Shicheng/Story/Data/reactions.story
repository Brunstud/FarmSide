# reactions.story - P2 reaction rules (priority=reaction).
# NpcDirector checks them every frame. A reaction pauses the routine (it resumes afterwards);
# it never interrupts a story task unless it says interrupt=story.
# Keys: the 8 stats / 8 flags mirrored by the NPC state (see Docs/StorySystem.md).

# 1. Player idles and she trusts them: comes over and offers a snack.
task react_hungry_player priority=reaction cooldown=120 when player_idle and trust >= 30 and !player_out_of_sight
  approach player
  face player
  look player
  say L_r_idle_warm
  anim wave
end

# 2. Player in a forbidden zone and she sees it: gentle the first time, cold when suspicious.
task react_forbidden priority=reaction cooldown=45 when in_forbidden_zone and !player_out_of_sight
  face player
  look player
  if suspicion >= 40
    say L_r_forbid_cold
  else
    if forbid_warned
      say L_r_forbid_again
    else
      say L_r_forbid_gentle
      set forbid_warned true
    end
  end
end

# 3. A noise.
task react_noise priority=reaction cooldown=30 when noise_made
  face player
  look player
  say L_r_noise
end

# 4. Missing the player: walks over, says one line, then the routine takes her away again.
task react_longing priority=reaction cooldown=180 when longing > 70
  approach player
  face player
  look player
  say L_r_longing
  wait 1
end

# 5. A gift (gift:<itemId>). P3a: no trust change for now (rewards.csv has no gift row until hand interaction is done).
task react_gift priority=reaction cooldown=3 on=gift:*
  face player
  look player
  anim bow
  if trust >= 60
    say L_r_gift_close
  else
    say L_r_gift
  end
end

# 6. Caught: detection reached 100 (state emits story:caught; rewards.csv: suspicion +30, trust -10). Interrupts story tasks.
task react_caught priority=reaction interrupt=story cooldown=20 on=story:caught
  face player
  look player
  say L_r_caught
  add mask_crack 3
end

# 7. Someone tampered with a door.
task react_door priority=reaction cooldown=60 when door_tampered
  face player
  look player
  say L_r_door
  set door_tampered false
end

# 8. Player near the exit gate.
task react_exit priority=reaction cooldown=90 when near_exit and !player_out_of_sight
  look player
  say L_r_exit
end
