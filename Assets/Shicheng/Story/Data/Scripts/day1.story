# day1.story - P3b: the first day on the farm.
#
# The idle clock mode starts as Fixed (NpcDirector > Idle Mode), GameClock starts at 06:00, and every beat moves
# the time by itself with `clock jump`. Story tasks freeze the clock while they run (time=frozen is the default).
#
#   intro_wake -> lesson water_crops -> lesson feed_chickens -> chores_together -> dinner -> anomaly_cellar
#
# Each task waits for the previous one through its `when`. In the gaps the schedule (routine) and the reactions in
# reactions.story run as usual. Every line is inline with a stable id (L_d1_*), so Export TTS Script can voice it.
# Gentle on the surface; the small wrong notes are on purpose (she knows the name before she was told, ...).
# The player's name is a placeholder: 小禾 (search for it to replace it).
#
# Signals from teammates: watered:field_b (Zijian), fed:chicken_* (Zijian), task_done:indoor_* (Yunfan),
# enter:door_cellar / enter:forbidden_cellar (AreaTrigger). Test keys: 1-6 and Ctrl+1-6, or F11 (satisfy the wait).

var intro_done false
var chores_done false
var dinner_done false
var anomaly_done false

# Reminder lines used by else= (a line can be defined without playing it).
line L_d1_wake_nudge "[sad]别站那么远嘛……过来，让我看看你有没有发烧。"
line L_d1_chore_nudge "[think]厨房在这边哦……碗都快凉了。"
line L_d1_chore_hurry "[fun]不着急，慢慢洗。我就在旁边等你。"

# ----------------------------------------------------------------------------------------------- 1. waking up
task intro_wake priority=story once when !intro_done
  clock jump 7 3
  goto bed_side
  look player
  wait_player 5 timeout=20 else=L_d1_wake_nudge nudges=1
  say L_d1_wake_1 "[joy][wave]啊，你醒啦！早上好，小禾。"
  say L_d1_wake_2 "[shy]别这样看着我……我是说，你昨晚睡得还好吗？"
  say L_d1_wake_3 "[think]你还记得自己是怎么来到农场的吗？不记得也没关系，慢慢来。"
  say L_d1_wake_4 "[fun]你叫小禾。这个名字，我一直记得很清楚。"
  say L_d1_wake_5 "[joy]先去洗把脸吧，今天有好多事要教你呢。"
  say L_d1_wake_6 "[neutral]……不用问我是怎么知道的。你只管安心待在这里就好。"
  set intro_done true
end

# ----------------------------------------------------------------------------------------------- 2. lesson: water
lesson water_crops when intro_done and !lesson.water_crops.done
  clock jump 8 3
  intro L_d1_water_intro "[fun]来，我教你浇水。看好了，水要浇在根上，不是叶子上。"
  demo water field_a 4
  stay_near player 3
  expect watered:field_b timeout=30 hint=L_d1_water_hint "[think]旁边那块地，field_b，试着浇一浇？水壶就在你手边。" max_hints=3
  on_wrong watered:field_a say=L_d1_water_wrong "[sad]啊，这块我已经浇过啦。去隔壁那块吧，别担心，水不会白费的。"
  on_wrong item_drop:watering_can say=L_d1_water_drop "[think]水壶掉了呀。捡起来再试一次，不着急。"
  praise L_d1_water_good "[joy][clap]对，就是这样！你学得真快……好像本来就会一样。"
  fail_soft L_d1_water_skip "[fun]没关系，这次我来。你看着就好，下次再试。"
end

# ----------------------------------------------------------------------------------------------- 3. lesson: chickens
lesson feed_chickens when lesson.water_crops.done and !lesson.feed_chickens.done
  clock jump 10 3
  intro L_d1_feed_intro "[joy]接下来是喂鸡。它们每天这个时候都饿得咕咕叫。"
  demo feed coop 4
  stay_near player 3
  expect fed:chicken_* timeout=30 hint=L_d1_feed_hint "[fun]去鸡舍那边撒点饲料吧，小鸡会自己围过来的。" max_hints=3
  on_wrong fed:rooster say=L_d1_feed_wrong "[surprised]呀，那是公鸡，它可不吃这一份……换小鸡来，好不好？"
  praise L_d1_feed_good "[joy]真棒！你看，它们都喜欢你。"
  fail_soft L_d1_feed_skip "[think]好吧，今天我来……可是下次，你一定要自己试试哦。"
end

# ----------------------------------------------------------------------------------------------- 4. chores together
task chores_together priority=story once when lesson.feed_chickens.done and !chores_done
  clock jump 16 3
  say L_d1_chore_intro "[joy]累了吧？跟我来厨房，我们一起把碗洗了。"
  goto kitchen_stove
  look player
  wait_player 3 timeout=25 else=L_d1_chore_nudge nudges=2
  say L_d1_chore_start "[fun]你来洗，我来擦。两个人一起做的话，一下子就做完啦。"
  wait_signal task_done:indoor_* timeout=60 else=L_d1_chore_hurry nudges=2
  say L_d1_chore_done "[shy]谢谢你。有人陪着，连洗碗都不觉得无聊了。"
  reward trust 3
  set chores_done true
end

# ----------------------------------------------------------------------------------------------- 5. dinner
# trust >= 30: the warm line, otherwise the plain one. Afterwards the clock starts to flow slowly (idle mode flow).
task dinner priority=story once when chores_done and !dinner_done
  clock jump 18 3
  goto dining_chair
  look player
  say L_d1_dinner_sit "[joy]坐吧，今天的晚饭是我最拿手的炖菜。"
  act eat 12
  if trust >= 30
    say L_d1_dinner_warm "[shy]你知道吗，我好久没有和谁一起吃过晚饭了……真好。"
  else
    say L_d1_dinner_plain "[neutral]多吃点。你今天辛苦了。"
  end
  say L_d1_dinner_end "[think]对了，晚上不要去地窖那边。里面又乱又冷……听话，好不好？"
  set dinner_done true
  clock flow
end

# ----------------------------------------------------------------------------------------------- 6. the cellar
# The scene is shared; two triggers lead to it: in the forbidden zone after 22:00, or at the cellar door.
task anomaly_scene priority=routine
  appear behind player 1.2
  face player
  look player
  wait 1.5
  say L_d1_crack_1 "[neutral]……你在这里做什么？"
  wait 0.8
  say L_d1_crack_2 "[neutral]那扇门后面什么都没有。真的……什么都没有。"
  say L_d1_crack_3 "[angry]我明明说过的，不要过来。"
  add mask_crack 10
  wait 1
  say L_d1_crack_4 "[joy]……啊，抱歉，吓到你了吧？我只是担心你。天晚了，我陪你回去睡觉。"
  add suspicion 15
  set anomaly_done true
end

task anomaly_cellar priority=story once when dinner_done and !anomaly_done and hour >= 22 and in_forbidden_zone
  call anomaly_scene
end

task anomaly_cellar_door priority=story once on=enter:door_cellar when dinner_done and !anomaly_done
  call anomaly_scene
end
