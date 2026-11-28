# reactions.story - P2 reaction rules (priority=reaction).
# NpcDirector checks them every frame. A reaction pauses the routine (it resumes afterwards);
# it never interrupts a story task unless it says interrupt=story.
# Keys: the 8 stats / 8 flags mirrored by the NPC state (see Docs/StorySystem.md).
# P1 (KuriStateSystem v1.1): stats are energy hunger affection trust suspicion detection control anxiety; mood and
# control_tier are derived (read-only). longing and mask_crack were removed (-> anxiety / control).

# 1. Player idles and she trusts them: comes over and offers a snack.
#    P1: trust now starts at 70 (#5), so this would fire from the first minute; free mode only (Day 1-2 belong to the story).
task react_hungry_player priority=reaction cooldown=120 when mode.free and player_idle and trust >= 30 and !player_out_of_sight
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

# 4. (P2 placeholder) Missing the player. P1 removed longing; "she comes to find you" becomes the P2 check-in system
#    (KuriStateSystem 4: find-you timer from affection, check timer from P = 0.5 + (suspicion - trust) / 100, kuri:checkin).
#    The old line L_r_longing stays in lines.csv for that system.
# task react_longing priority=reaction cooldown=180 when longing > 70
#   approach player
#   face player
#   look player
#   say L_r_longing
#   wait 1
# end

# 5. A gift (gift:<itemId>). P3a: no trust change for now (rewards.csv has no gift row until hand interaction is done).
task react_gift priority=reaction cooldown=3 on=gift:*
  face player
  look player
  anim bow
  if affection >= 67
    say L_r_gift_close
  else
    say L_r_gift
  end
end

# 6. Caught: detection reached 100 (P1: the state writes suspicion by behaviour: study +10, basement +20, key item +10,
#    door +15, and emits story:caught). Interrupts story tasks. (P2 placeholder: the reply by control tier -
#    request / remind - replaces the old "add mask_crack 3"; control now grows from suspicion by itself.)
task react_caught priority=reaction interrupt=story cooldown=20 on=story:caught
  face player
  look player
  say L_r_caught
end

# V0.5 Part 2: KuriClickTarget sets these for ~0.5 s around every click. click.answered keeps react_click_busy quiet
# unless the click chose it; click.walking keeps react_click / react_click_busy from pausing a walking step. Written by C#.
var click.answered false
var click.walking false

# 6b. V0.2 B04: the player clicked her (KuriClickTarget raises npc:click; during the tea offer a click is the tea instead).
#     Non-verbal acknowledgement only: she turns to the player and looks at them. A story task that owns her body (free time,
#     Day 2 chopping, the tea, a chase) takes npc:click itself, so this ordinary reaction never interrupts one.
#     V03-R (R03/R04): while she is in the middle of her own routine (free mode: Day 3+, Farm Life, Ending B) the click gets one
#     short line instead of a silent look: she has things of her own to do. It must stay BEFORE react_click (the director takes the
#     first eligible task of a signal); its 90 s cooldown then hands the next clicks back to the plain react_click.
line L_d3_busy_1 "[fun]Just a moment, Sunshine. I'm almost done here." tone="busy yet happy to see the player, simple and direct"   # 稍等一下，Sunshine。我这里马上就做完了。（候选，未批准）
task react_click_busy priority=reaction cooldown=90 on=npc:click when mode.free and activity != "" and activity != "sleep" and !click.answered and !click.walking
  face player
  look player
  say L_d3_busy_1
  look none
end

task react_click priority=reaction cooldown=4 on=npc:click when !click.walking
  face player
  look player
  wait 1.5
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

# R2-P1: seek player calls this out once when she cannot get through to the player (6 s), then keeps trying; after the
# time-out she waits where she is. Shared by every seek (good morning / good night / end of free time).
# S5: no name: she also calls on Day 1, before the graves.
line L_seek_call "[fun]Hello~? Over here!" tone="calling out from a distance, warm, light"   # 喂~？这边！

# 9. Good morning: every time the player wakes up she comes in from the bedroom door (no knocking).
#    After a death the player opens their eyes and she is already standing by the bed, watching.
task react_good_morning priority=reaction interrupt=story cooldown=60 on=player_awake when mode.free
  set night.greeted false
  if wake.after_death
    # 死后的早晨：她已经站在床边看着你。玩家还在黑屏时直接瞬移到 bed_side（不检查视野），朝向玩家
    warp bed_side face=player onlyUnseen=false reason=DeathReset
    face player
    look player
    wait 1.5
    # B10: eyes are open now (the eye fade-in is 1.2 s after player_awake). The player's inner voice comes first, her greeting after it.
    # wake.after_death is only set by a Tea death, so ordinary mornings and Chase 1 deaths never get this line.
    think L_d3_wake_dream "…Was that a dream? What time is it…"   # 心声：……是梦吗？现在几点了…… tone: quiet, a little dazed
    wait 0.6
    say L_r_morning_after "[joy]Good morning, Sunshine." tone="warm, perfectly calm"   # 早上好，Sunshine。
    set wake.after_death false
  else
    # R2-P1：从卧室门进来后找到玩家（对话距离），不再一律走到 bed_side
    # S-D: wait=20 — a player she cannot reach no longer holds her at the door for good (the Day 3 routine comes back)
    goto bedroom_door
    seek player wait=20
    face player
    look player
    say L_r_morning "[joy][wave]Good morning, Sunshine!" tone="bright, cheerful"   # 早上好呀，Sunshine！
  end
  look none
end

# 10. Good night: when she goes to sleep and the player is still up, she finds them first.
#     R2-P1: she seeks the player (talk distance, calls out when she cannot get through, never teleports), says good night,
#     then the routine takes her to bed.
task react_good_night priority=reaction cooldown=600 when mode.free and activity == "sleep" and !player_asleep and !player_in_bed and !night.greeted
  # S-D: wait=20 — she gives up on an unreachable player and goes to bed (the routine is not held all night)
  seek player wait=20
  face player
  look player
  say L_r_goodnight "[shy]Good night, Sunshine. Don't stay up too late." tone="soft, sleepy, fond"   # 晚安，Sunshine。别熬太晚哦。
  set night.greeted true
  look none
end

# 11. The bed refuses (bed_locked, e.g. Day 2 late night before the safe note is read). The bed raises bed_refused.
#     P1-b: interrupt=story — Day 1-2 always have a story beat running (D2-07 waits for the clues), and the reaction is
#     only the player's inner voice (no body, so it may also run while she is offstage).
task react_bed_refused priority=reaction interrupt=story cooldown=10 on=bed_refused when bed_locked
  think L_r_think_bed_locked "I can't sleep… that mirror's still on my mind."   # 心声：我睡不着……那面镜子一直在我脑子里。
end

# 11b. B2: getting into bed before 22:00 (and the story did not set sleep.allowed): SleepController raises bed_too_early.
#      P1-b: interrupt=story for the same reason as 11 (inner voice only).
task react_bed_early priority=reaction interrupt=story cooldown=20 on=bed_too_early
  think L_r_think_not_sleepy "I'm not sleepy yet."   # 心声：我还不困。
end

# Bedtime constraint for Day 1-2 (0.4), called by both day scripts after her good night (priority=routine = call only):
# about 60 s without getting into bed -> inner voice + the view edges darken slowly; about 60 s more -> the eyes close
# (sleep transition, next day). Never a sudden black screen: the vignette always comes first.
# R2-P1: the count runs on the director (BedtimeCurfew, armed by bedtime:start), so a reaction that pauses this task
# never restarts it. Both times: NpcStatsConfig > Bedtime (bedtimeDrowsySeconds / bedtimeSleepSeconds); the curfew sets
# the read-only keys bedtime.drowsy / bedtime.sleep. Exempt while bed_locked / sleep.hold (Day 2 night investigation
# until the safe note; her return): the count stays at 0. Getting into bed (not locked) sleeps at once; already
# asleep = nothing to do. The visuals are requests (vision:drowsy, sleep:request) for the SleepController (B2).
task bedtime_drowsy priority=routine
  if !player_asleep
    emit bedtime:start
    wait_until player_asleep or (player_in_bed and !bed_locked) or bedtime.drowsy
    if !player_asleep and !player_in_bed
      think L_r_think_tired "We did so much today… I'm so tired."   # 心声：今天做了好多事……我好累。
      emit vision:drowsy
      wait_until player_asleep or (player_in_bed and !bed_locked) or bedtime.sleep
    end
    if !player_asleep
      emit sleep:request
    end
  end
end

# ---------------------------------------------------------------- P1: daily routine invitations (StoryMasterOutline 8)
# Called by the free-mode daily routine (DailyPlanner) before tea / stargaze when affection >= 67, half of the time
# (NpcStatsConfig.inviteAbove / inviteChance). priority=routine = call only. She invites, never commands (0.2).

task routine_invite_tea priority=routine
  approach player
  face player
  look player
  say L_r_invite_tea "[joy]I'm making tea by the fire, Sunshine. Want to sit with me for a bit?" tone="warm, hopeful"   # 我在壁炉边泡茶呢，Sunshine。要不要陪我坐一会儿？
  look none
end

task routine_invite_stargaze priority=routine
  approach player
  face player
  look player
  say L_r_invite_stargaze "[shy]The sky's so clear tonight… Want to look at the stars with me?" tone="soft, a little shy"   # 今晚的天好晴……要不要和我一起看星星？
  look none
end

# ---------------------------------------------------------------- R1: her study before the night investigation (Pacing_Plan 4)
# Walking into her study (StoryZone study, enter:study) shows the player's thought. Q2: the player's body is kept out of the
# study (StudyEntryBlocker: doorway box, teleport filter, head-inside eject) on Day 1 and on Day 2 until the night key is
# picked up, so enter:study now only happens for a head leaning in before the eject. Thoughts below: Day 1 and Day 2 until
# the fireside talk ends; never in free mode (Day 3+, Farm Life).
# interrupt=story for the same reason as react_bed_refused (Day 1-2 always have a story beat running); the thought needs
# no body. Day 2 afternoon (free time d2_afternoon) she rests in there: a different thought, and a player who stays in
# for 3 s is gently walked out (study_walk_out); the free time then goes on.

task react_study_private priority=reaction interrupt=story cooldown=60 on=enter:study when !mode.free and !d2.fireside_done and !d2.study_blocked and free.active != "d2_afternoon"
  think L_r_think_study_private "Walking into someone else's room doesn't feel right."   # 心声：随便进别人的房间，好像不太好。
end

# R2-P1: study.let_be = she gave up walking the player out (they did not follow for 20 s); no more walk-outs until the
# player has left the study once (react_study_left).
var study.let_be false

task react_study_resting priority=reaction interrupt=story cooldown=60 on=enter:study when !mode.free and free.active == "d2_afternoon" and !study.let_be
  # V0.2 B20: before 16:00 leave her alone; from 16:00 on the player may knock (knock:study ends the free time, see d2_afternoon)
  if hour < 16
    think L_r_think_study_resting "She's resting in the study. I'd better let her have some quiet."   # 心声：她正在书房里休息。还是让她安静待会儿吧。
  else
    think P_d2_study_knock "She might be awake by now. I could knock."   # 心声：她这会儿可能醒了。可以敲敲门。
  end
  wait_until !player.in.study timeout=3
  if player.in.study
    call study_walk_out
  end
end

# Back in again within the minute (the thought is cooling down): no second thought, the same gentle walk-out.
task react_study_intrude priority=reaction interrupt=story cooldown=10 when !mode.free and free.active == "d2_afternoon" and player.in.study and !study.let_be
  wait_until !player.in.study timeout=3
  if player.in.study
    call study_walk_out
  end
end

# R2-P1: the player left the study: the next visit gets the thought and the walk-out again.
task react_study_left priority=reaction interrupt=story cooldown=1 on=exit:study when study.let_be
  set study.let_be false
end

line L_r_study_this_way "[shy]Come on, this way~" tone="soft, gently guiding"   # 来，这边走~

# She sits at her desk (study_room: blue axis = the way she faces when seated), asks, then leads the player out.
# No suspicion. detection +10 (the smallest "seen" level of the state system: the study's severity 10); note that Day 1-2
# the state model keeps detection at 0, so this only shows up in the debug panel's recent rewards (see Progress_R1.md).
task study_walk_out priority=routine
  pose sit at=study_room
  face player
  look player
  say L_r_study_need "[surprised]Hm? Did you need something?" tone="mildly surprised, gentle, not annoyed"   # 嗯？你有什么事吗？
  reward detection 10
  pose stand
  # R2-P1：玩家 20 秒都没跟出来（一直不在 near 范围内）→ 她不勉强：说一句，自己回书房坐下（反应结束后自由时间接着走，剩余时间不变）
  lead living_room else=L_r_study_this_way catchup=L_r_study_this_way timeout=20
  face player
  if lead.gave_up
    say L_r_study_back "[shy]Well… I'll go back to my book." tone="soft, mild, a little wistful, not upset"   # 嗯……那我回去看书了。
    set study.let_be true
  else
    say L_r_study_rest "[shy]I'll rest a little longer. Make yourself at home." tone="soft, a little sleepy, warm"   # 我再休息一会儿。你就当在自己家一样。
  end
  look none
end
