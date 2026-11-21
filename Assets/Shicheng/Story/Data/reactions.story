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

# ---------------------------------------------------------------- P0: daily morning / night (StoryMasterOutline 0.3, 0.4)
# Sleep-state signals come from the bed / sleep transition (B2): player_in_bed, player_out_of_bed, sleep:start,
# player_awake. The Director keeps the read-only keys player_in_bed and player_asleep (see StorySystem.md 16.7).
# Day 1 and Day 2 greet the player inside their own story beats, so these reactions only run in free mode: the read-only
# key mode.free (Day 3 onward, Farm Life, Sandbox; see StorySystem.md 16.9). bed_locked is a script key: set it and emit bed:locked / bed:unlocked for the bed.

var bed_locked false
var wake.after_death false
var night.greeted false

# 9. Good morning: every time the player wakes up she comes in from the bedroom door (no knocking).
#    After a death the player opens their eyes and she is already standing by the bed, watching.
task react_good_morning priority=reaction interrupt=story cooldown=60 on=player_awake when mode.free
  set night.greeted false
  if wake.after_death
    # 死后的早晨：她已经站在床边看着你。玩家还在黑屏时直接瞬移到 bed_side（不检查视野），朝向玩家
    warp bed_side face=player onlyUnseen=false
    face player
    look player
    wait 1.5
    say L_r_morning_after "[joy]Good morning, Sunshine." tone="warm, perfectly calm"   # 早上好，Sunshine。
    set wake.after_death false
  else
    goto bedroom_door
    goto bed_side
    face player
    look player
    say L_r_morning "[joy][wave]Good morning, Sunshine!" tone="bright, cheerful"   # 早上好呀，Sunshine！
  end
  look none
end

# 10. Good night: when she goes to sleep and the player is still up, she finds them first.
task react_good_night priority=reaction cooldown=600 when mode.free and activity == "sleep" and !player_asleep and !player_in_bed and !night.greeted
  approach player
  face player
  look player
  say L_r_goodnight "[shy]Good night, Sunshine. Don't stay up too late." tone="soft, sleepy, fond"   # 晚安，Sunshine。别熬太晚哦。
  set night.greeted true
  look none
end

# 11. The bed refuses (bed_locked, e.g. Day 2 late night before the safe note is read). The bed raises bed_refused.
task react_bed_refused priority=reaction cooldown=10 on=bed_refused when bed_locked
  think L_r_think_bed_locked "I can't sleep… that mirror's still on my mind."   # 心声：我睡不着……那面镜子一直在我脑子里。
end

# 11b. B2: getting into bed before 22:00 (and the story did not set sleep.allowed): SleepController raises bed_too_early.
task react_bed_early priority=reaction cooldown=20 on=bed_too_early
  think L_r_think_not_sleepy "I'm not sleepy yet."   # 心声：我还不困。
end

# Bedtime constraint for Day 1-2 (0.4), called by the day scripts after her good night (priority=routine = call only):
# 60 s without getting into bed -> inner voice + dim the view edges; 60 s more -> close the eyes (sleep transition).
# The drowsiness timing lives here; the visuals are requests (vision:drowsy, sleep:request) for VrEyeTransition (B2).
task bedtime_drowsy priority=routine
  wait_until player_in_bed timeout=60
  if !player_in_bed
    think L_r_think_tired "We did so much today… I'm so tired."   # 心声：今天做了好多事……我好累。
    emit vision:drowsy
    wait_until player_in_bed timeout=60
  end
  emit sleep:request
end
