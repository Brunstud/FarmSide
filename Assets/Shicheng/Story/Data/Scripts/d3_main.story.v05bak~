# d3_main.story — Day 3 main line (D-13/14/15, Docs/D3/Decisions.md): fuse -> basement power -> front-gate key -> front-gate alarm
# -> Chase 1 -> old-door key -> basement old door -> Finale. No date / affection / commission / night gate: the order is the chain.
# Batch D3-C. The scene side (idempotency, alarm, restart after a capture, hand-over to the Finale) is MainLineCoordinator
# (Story/Runtime); the rules are MainLineLogic (Story/Core/MainLine.cs). This file holds what she says and does.
#
# Signals (source until the teammates deliver: Story Signal Panel > "Main Line"):
#   fuse_installed, item_pickup:gate_key, gate_open:front, item_pickup:old_door_key, finale:gate_unlocked, finale:gate_open,
#   story:finale_enter. gate_open:front (alarm) / finale:gate_unlocked / story:finale_enter are handled by the coordinator.
# F1: Yunfan's TaskTracker already raises task_done:restore_power (fuse in + breaker pulled) and task_done:get_gate_key
#   (first grab of the gate key); both count as the real sources next to the draft names.
# Tasks with "when d3.manual" are started BY ID from the coordinator (d3.manual is never true, so the director never auto-starts
# them): d3_chase1_go (alarm + restart after a capture), d3_basement (after the old door took its key).
# Parameters: restart wait in the kitchen 1.8 s (d3_chase1_go, "wait 1.8"); MainLineCoordinator restarts a stalled loop after 2 s; chase shouts every 8-15 s (ChaseShoutRules).
# Lines: English, tone="..." is the Fish Audio S2 prompt, Chinese reference after '#'.

var d3.manual false
var d3.active false
var d3.fuse false
var d3.gate_key false
var d3.old_key false
var d3.knife false
var d3.restart false
var did.alarm false
var did.chase1_done false

# ---------------------------------------------------------------- inner voice beats (reactions; formal story Day 3+ only)

task d3_fuse priority=reaction on=fuse_installed|task_done:restore_power once when d3.active
  think L_d3_think_fuse "…What's behind that door?"   # 心声：……那扇门后面是什么？
  set d3.fuse true
end

task d3_gate_key priority=reaction on=item_pickup:gate_key|task_done:get_gate_key once when d3.active
  # no story reaction: suspicious-item detection is handled by the existing P1/A logic
  set d3.gate_key true
end

task d3_old_key priority=reaction on=item_pickup:old_door_key once when d3.active
  set d3.old_key true
end

# ---------------------------------------------------------------- front-gate alarm: Chase 1 (D-13)
# Started by id from the coordinator: first time by the alarm (she was woken at once, even from sleep), again after every
# capture (chase1:reset: A put her at the kitchen stove and the player at Chase1_Checkpoint).

task d3_chase1_go priority=story cooldown=1 when d3.manual
  # d3.knife = the coordinator's live mirror of "the knife is in her left hand" (V0.2 B05), not a remembered flag
  if d3.restart
    # caught (or the watchdog): she stands in the kitchen for a moment, then goes out again; no knife-rack walk on a retry
    wait 1.8
    set d3.restart false
    if !d3.knife
      hold knife
    end
  else
    # first alarm: she fetches the knife from the rack
    if !d3.knife
      goto knife_rack
      hold knife
    end
  end
  emit d3:face_angry
  # she heads for the front gate first (Chase1_Checkpoint counts as the last-seen position); whoever she sees she chases
  chase start cause=Chase1 from=Chase1_Checkpoint
  wait_signal chase:end
end

# ---------------------------------------------------------------- basement (D-14/15): after finale:gate_unlocked
# The chase has stopped (the coordinator did "chase stop"). She appears at the basement entrance, takes her place, puts the
# knife away and begs. The player stays free (no lock, no forced turn): the flashlight, the way back, going in at once.
# She stays until story:finale_enter, then the farm story lets go of her (the Finale owns the body).
# V03-R plea: EVERY player hears the core line. If the player then STAYS near her (OldDoorPleaSettings.stayDistance) she adds one
# line by Affection (aff_high / aff_other) and, if they still stay, one closing line by Anxiety (anx_high / anx_low). MainLineCoordinator
# (OldDoorPlea) speaks those after d3:plea_start; walking away ends it. Thresholds: NpcStatsConfig > settings > oldDoorPlea.
# Order (V03-R): she warps first, while neither she nor the entrance is in the player's view (onlyUnseen: waits up to 5 s, then walks);
# only THEN the knife is put away, so the player never sees a knife hanging in the air or dropped in front of them followed by a vanish.

line L_d3_base_core "[sad]Please… it's dangerous out there. Don't go." tone="out of breath, voice trembling but trying to speak clearly, not theatrical crying"   # 求你……外面很危险。别走。
line L_d3_base_aff_high "[sad]We could go home. I'll light the fire… and we can just sit together." tone="fragile hope, remembering something warm, gentle sincere plea"   # 我们可以回家。我会把炉火生起来……然后我们可以坐在一起。
line L_d3_base_aff_other "[sad]Please, Sunshine. Just stay for a little while. We can talk." tone="careful, vulnerable pleading"   # 求你，Sunshine。再待一会儿就好。我们可以谈谈。
line L_d3_base_anx_high "[sad]I don't know what I'll do without you…" tone="quiet breaking voice, exhausted, near tears but not screaming"   # 要是没有你……我都不知道该怎么办了……
line L_d3_base_anx_low "[sad]I thought we were happy together…" tone="hurt and confused, restrained"   # 我还以为……我们在一起很开心呢……

task d3_basement priority=story cooldown=1 when d3.manual
  emit d3:face_sad
  warp basement_entrance onlyUnseen=true reason=OldDoorFlash
  release
  set d3.knife false
  goto ending_b_kuri_wait
  face player
  look player
  anim cry
  say L_d3_base_core
  emit d3:plea_start
  wait_signal story:finale_enter
end

# ---------------------------------------------------------------- chase shouts (ChaseShouts plays them, 8-15 s apart, by Anxiety tier)
# tier 0 (< 34) pleading but controlled, tier 1 (34-66) frantic, tier 2 (> 66) sobbing
# V03-R: a line is not repeated within 45 s while another is left (ChaseShoutRules.Pick). Lines that need her to SEE the player
# (0_2, 1_1, 1_2, 2_3: "don't run", "where are you going") are only used in the Chase state with a clear line; in Lost / Search /
# Patrol only the calls without a place or action (0_1, 0_3, 1_3, 1_4, 2_1, 2_2). No line names where the player is (R08), and none
# says "again" (she remembers the one before, but she does not know the current player is the same person).

line L_d3_shout_0_1 "[sad]Sunshine, come back. Please." tone="pleading, controlled"   # Sunshine，回来。求你了。
line L_d3_shout_0_2 "[sad]I only want to talk. Please, don't run." tone="soft, pleading, trying to stay calm"   # 我只是想谈谈。求你，别跑。
line L_d3_shout_0_3 "[sad]You'll get hurt out there. Come back to me." tone="gentle, worried, controlled"   # 外面会伤到你的。回到我身边来。
line L_d3_shout_1_1 "[angry]Where are you going?! SUNSHINE!" tone="frantic, shouting"   # 你要去哪儿？！SUNSHINE！
line L_d3_shout_1_2 "[angry]Stop! Why do you keep running from me?!" tone="frantic, voice breaking"   # 站住！你为什么总要躲着我？！
line L_d3_shout_1_3 "[sad]Don't leave me! Don't you dare!" tone="desperate, shouting"   # 别丢下我！你敢！（V03-R：去掉 again）
line L_d3_shout_1_4 "[angry]Sunshine?! Answer me!" tone="frantic, calling out, voice cracking"   # Sunshine？！回答我！（V03-R 新增：没看见玩家时也能喊）
line L_d3_shout_2_1 "[sad]Please… please don't go… I can't lose you…" tone="sobbing, voice breaking"   # 求你……别走……我不能失去你……（V03-R：去掉 again）
line L_d3_shout_2_2 "[sad]Sunshine! SUNSHINE! Why won't you listen to me?!" tone="sobbing, screaming, hoarse"   # Sunshine！SUNSHINE！你为什么不听我的？！
line L_d3_shout_2_3 "[sad]I'll do anything! Just stop, stop running!" tone="sobbing, hysterical"   # 我什么都愿意做！停下，别再跑了！
