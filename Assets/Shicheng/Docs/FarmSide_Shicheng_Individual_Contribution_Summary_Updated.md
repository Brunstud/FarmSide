# FarmSide — Individual Design Contributions Summary

**Individual Contributor’s Name:** Shicheng Hu  
**Game:** FarmSide  
**Team Name / Number:** OP Team 3  
**Team Members:** Shicheng Hu, Yunfan Zhang, Zijian Zhong  
**GitHub Repository Link:** https://github.com/Brunstud/FarmSide  
**Development Branch (audit reference):** `feature/npc`  
**Team itch.io Build Link:** https://brunstud.itch.io/farmside  
**Individual Demo:** *FarmSide - Shicheng's individual part demo.mp4*  
**Source Recording Duration:** 08:59 (timestamps below refer to this recording)

## Contributions to FarmSide

I designed and implemented the narrative framework, Kuri's three-layer Story/Routine/Reaction direction, the NPC's player-responsive behaviors, gaze and expression integration, data-driven story flags and numerical stats, activity-dependent time dynamics, narrative unlocks and task guidance, the in-world VR menu and its input/comfort integrations, and systems for the Finale investigation and chase. My teammates implemented substantial environment and gameplay functionality: **Yunfan Zhang** contributed indoor tools and interactions, and **Zijian Zhong** contributed outdoor farming, crop, and animal systems. Where those actions appear as stimuli for my work, my personal claim is their **NPC/dialogue response, story integration, feedback and progression logic**, rather than the teammate-authored underlying gameplay action.

Because the walkthrough has limited time, it shows representative examples of the implemented systems rather than every instance of every count-based feature. The submitted team APK allows the remaining interactions and narrative paths to be explored. An unintended Finale ending shortened the investigation-room demonstration. The scenes and timestamps below correspond to the original recording.

## Video Timeline — Original 08:59 Recording

- **00:00–00:39** — Main Menu: menu board, startup environment, principal buttons and player-facing presentation
- **00:40–01:32** — Menu Settings: interface interactions and FOV comfort control; return to menu; Credits UI
- **01:32–02:16** — Entering farm gameplay and Day 1 Kuri introduction; NPC face/voice and player proximity
- **02:16–03:40** — NPC scripting/story debug and state/task/threshold UI; Kuri behavior in interior
- **03:40–04:12** — Kuri continuing indoor narrative; reposition and preparation for outdoor route
- **04:12–05:35** — Kuri leading outdoors, field/animal area and task guidance/interaction
- **05:35–06:21** — Dark Finale room, flashlight and clue search; UV writing area
- **06:21–07:18** — Hidden messages/final room interaction, warning/gated spaces, door/escape decisions
- **07:18–07:49** — Premature ending sequence with narrative overlaid text
- **07:49–08:59** — Return to menu, Credits roll, closing notes

## Feature Stories Contributed — 64 Points (29 Rubric Stories)

The following sections state the feature stories and point tiers requested under the current course rubric. Brief video segments demonstrate representative behavior; each counted interaction or system is listed under its corresponding feature.

### 1. Poke Verb Content — 4 points

**Video timestamps:** 00:06–01:36; 07:55–08:33.

**Video demonstration:** Start, Settings, Credits, Quit, and settings controls on the in-world menu board.

**Implementation and player-facing effect:** 13 separate affordances: Start/Restart; Settings; Credits; Quit; Farm Life; Credits pause/resume; Back; Music volume; SFX volume; Ambience volume; Master volume; Player height; FOV restriction. The counted affordances are wired for VR hand interactions.

**Thirteen menu affordances:**

1. Start / Restart

2. Settings

3. Credits

4. Quit

5. Farm Life

6. Credits pause/resume

7. Back

8. Music slider

9. SFX slider

10. Ambience slider

11. Master slider

12. Player height slider

13. FOV restriction slider

### 2. Prop Verb Content — 2 points

**Video timestamps:** 05:34–07:04.

**Video demonstration:** The flashlight is held and used while investigating the Finale room.

**Implementation and player-facing effect:** Five held-flashlight actions: on/off, UV mode, focus, flash, beam-width adjustment; valid only while held.

**Counted held-prop verbs (five actions, enabled only while gripping the flashlight):**

1. Held-hand trigger / activate: turn the flashlight on or off.
2. Primary button while holding: switch white light and UV modes.
3. Hold Secondary while holding: focus beam angle, reach, and intensity.
4. Flash control while holding: emit a stun flash in white-light mode when cooldown permits.
5. Held-hand joystick Y: adjust beam width.

### 3. Confirmation Content — 5 points

**Video timestamps:** 00:25–01:36; 01:45–03:00; 04:16–05:26.

**Video demonstration:** Menu press responses and representative Kuri dialogue. The Day 3 commission responses listed below require a separate gameplay capture.

**Implementation and player-facing effect:** Ten distinct spoken NPC responses to completed gameplay actions, plus six direct menu confirmations. All sixteen are identified below. The task-trigger implementations belong to teammates where applicable; the commission-to-Kuri feedback and quest-response integration are my contribution.

**Sixteen direct-feedback instances:**

1. Watering — Kuri says: “The field looks so green. Thank you, Sunshine!”

2. Sweeping — Kuri says: “It's so clean in here now. Thank you!”

3. Giving tea — Kuri says: “Oh, tea for me? You're so sweet.”

4. Serving a dish — Kuri says: “That smells wonderful. Thank you for cooking!”

5. Harvesting — Kuri says: “What a haul! You did great.”

6. Feeding sheep — Kuri says: “The sheep are happy. So am I.”

7. Milking cow — Kuri says: “Fresh milk! You're a natural, Sunshine.”

8. Tilling — Kuri says: “Nice and soft again. Thank you for the hard work!”

9. Shearing sheep — Kuri says: “She looks so light now. I think she's smiling.”

10. Watering a houseplant — Kuri says: “Look at it perk up. Thank you for remembering.”

11. Start/Restart press sound and transition.

12. Settings press and page open.

13. Credits press and page open.

14. Farm Life press and mode change.

15. Credits pause/resume press and scroll control.

16. Back press and page restore.

### 4. Highlight Content — 3 points

**Video timestamps:** 01:49–04:00; 04:18–05:25.

**Video demonstration:** NPC reactions and story cues respond to changing world and routine state.

**Implementation and player-facing effect:** Seven separate system-driven cues, including timed Kuri routines and story state changes, draw player attention without being a direct response to the player pressing a control.

**Counted ambient cues (seven independent asynchronous state changes):**

1. Routine tea invitation: routine_invite_tea.

2. Routine stargazing invitation: routine_invite_stargaze.

3. NPC auto-sleep good-night reaction: react_good_night.

4. Timed player-search social event: FindDue.

5. Timed NPC condition check: CheckDue.

6. Control-threshold-driven automatic tea offer: d3_tea_run.

7. Tea offer auto-expiration and threat transition: d3.tea_expired.

### 5. Multimodal Feedback — 1 point

**Video timestamps:** 01:45–05:25.

**Video demonstration:** Character movement and audible responses during the NPC interactions.

**Implementation and player-facing effect:** Two officially recognized feedback modalities: spatialized sound and script-driven motion easing. Spoken dialogue/subtitle color are not extra categories.

**Qualifying modalities:**

1. Spatialized sound effects: player-relative sound source position, including Kuri's dialogue source.
2. Script-driven motion easing: smooth door movement communicating a gated-state change.

### 6. Expressive Face — 2 points

**Video timestamps:** 01:50–03:00; 04:23–04:55.

**Video demonstration:** Close views of Kuri during the Day 1 conversation and outdoor guidance show character expression and player-relative behavior.

**Implementation and player-facing effect:** VRM gaze follows the player; emotional responses driven by player progress and NPC state.

### 7. Outline Shaders — 1 point

**Video timestamps:** 05:45–06:50.

**Video demonstration:** Finale prop and clue interactions in the investigation environment.

**Implementation and player-facing effect:** Custom vertex-extruded outline shader applied automatically to story-critical objects; inspector or screenshot with outline toggled is stronger evidence.

### 8. Toon Shaders — 2 points

**Video timestamps:** 01:50–03:00; 04:20–05:15.

**Video demonstration:** Kuri’s stylized VRM character shading in gameplay.

**Implementation and player-facing effect:** Actual MToon material on the VRM model with stepped light response; technology applied, not authored from scratch.

### 9. FOV Restriction Slider — 1 point

**Video timestamps:** 00:45–01:22.

**Video demonstration:** The menu provides a comfort/FOV control.

**Implementation and player-facing effect:** FOV slider changes strength of artificial-motion vignette.

### 10. Prefab Content — 1 point

**Video timestamps:** 01:50–05:20; 05:35–07:10.

**Video demonstration:** Kuri and the Finale interaction objects appear in the corresponding gameplay segments.

**Implementation and player-facing effect:** Three stateful gameplay prefabs—NPC, Flashlight, and Chaser—change their visible behavior through multiple player interactions or spatial dynamics.

**Counted prefabs (at least three qualifying effects per prefab):**

1. **NPC (farm, Days 1–3):** Energy, Hunger and relationship stats change its activity and expression; conversation, gifts and player proximity affect its responses.
2. **Flashlight (Finale entrance):** Beam width, focus and flash cooldown change the visible beam; activation, UV switching, focus, flash and width adjustment affect it.
3. **Chaser (Finale investigation room):** Speed and stun time change pursuit and animation; player proximity, beam illumination and flash stun affect it.

### 11. Stat Content — 3 points

**Video timestamps:** 02:32–03:20 (debug/state UI), 04:20–05:25.

**Video demonstration:** The NPC story/state panel and Kuri’s responses show the state-driven character system.

**Implementation and player-facing effect:** Eight distinct NPC stats: Energy, Hunger, Affection, Trust, Suspicion, Detection, Control, Anxiety; separate from Boolean Flags.

**Counted distinct numerical stat names:**

1. Energy; 2. Hunger; 3. Affection; 4. Trust; 5. Suspicion; 6. Detection; 7. Control; 8. Anxiety.

### 12. Wild Instances — 1 point

**Video timestamps:** 00:00–00:30 (menu grass environment).

**Video demonstration:** The menu opens amid generated grass and flowers.

**Implementation and player-facing effect:** Menu GPU-instanced random grass/flowers upon launch; instructor must accept GPU instances as “Instances.”

### 13. Intermittent Instances — 1 point

**Video timestamps:** 06:40–07:20.

**Video demonstration:** The late-game investigation environment is presented.

**Implementation and player-facing effect:** Chaser instances spawned at randomized times during Finale; depends on Wild Instances acceptance.

### 14. Passive Dynamics — 4 points

**Video timestamps:** 02:32–03:20; 04:23–05:24 (NPC activity/state contexts).

**Video demonstration:** NPC routine behavior and the state/debug interface provide representative state changes.

**Implementation and player-facing effect:** 13 rate-based dynamics listed below; implementation uses value += rate × deltaTime. Each separately activated activity uses a configured per-time rate; the same Energy stat is affected in several contexts.

**Counted continuous dynamics (13 activity-/condition-specific rates; several modify Energy):**

1. Awake / moving Energy: −5 per game hour

2. Sleep Energy: +11/game hour

3. Cook Energy: −6/game hour

4. Eat Energy: −2/game hour

5. Till Energy: −8/game hour

6. Feed Energy: −6/game hour

7. Sweep Energy: −6/game hour

8. Read Energy: −3/game hour

9. Tea Energy: −2/game hour

10. Tend graves Energy: −4/game hour

11. Stargaze Energy: −2/game hour

12. Hunger: +6/game hour during regular flow

13. Affection: +0.02/real second with NPC near player outside Story

### 15. FOV Restriction — 1 point

**Video timestamps:** 00:45–01:22.

**Video demonstration:** Comfort settings and FOV strength controls in the in-world menu.

**Implementation and player-facing effect:** Camera vignette narrows on XR Origin artificial movement/turning and opens after stopping.

### 16. Path Following (2 points) + Path Planning (3 points)

**Video timestamps:** 04:13–05:30.

**Video demonstration:** Kuri leads the player outdoors along the farmhouse → sheep fence → farm junction → field route, following designer-authored waypoints. She uses navigation to move around farm geometry.

**Path Following (2 points):** A designed non-straight sequence of waypoints is used for story-led movement. Additional routes include the cemetery and stargazing destinations.

**Path Planning (3 points):** Unity NavMesh sampling, destination calculation, and planned pathfinding support navigation around obstacles. This is separately defined by the rubric and requires Path Following.

### 17. Visible Flag — 2 points

**Video timestamps:** 02:05–03:10; 04:13–05:28; 07:03–07:35.

**Video demonstration:** Completing story tasks changes Kuri’s behavior and navigation targets.

**Implementation and player-facing effect:** Player actions set boolean flags that redirect Kuri navigation/behavior.

### 18. Flag Content — 3 points

**Video timestamps:** 02:05–03:10; 04:13–05:28; 07:03–07:35.

**Video demonstration:** The NPC responds to selected narrative conditions and changes behavior or destination.

**Implementation and player-facing effect:** Eight independently cued flags: d1.dressed; d1.chores_done; d1.tea_done; d1.graves_done; d2.spotted; did.alarm; did.chase1_done; Chaser.IsLit. Some are mutually exclusive in a single playthrough.

**Counted Boolean flags (eight independently cued pathing/behavior chains):**

1. d1.dressed

2. d1.chores_done

3. d1.tea_done

4. d1.graves_done

5. d2.spotted

6. did.alarm

7. did.chase1_done

8. Chaser.IsLit

### 19. Threshold Content — 7 points

**Video timestamps:** 02:02–03:40; 04:10–05:34; 05:39–07:39.

**Video demonstration:** Story progression, new task prompts, gated spaces, and Finale access.

**Implementation and player-facing effect:** Twenty-one distinct prerequisite-to-new-content transitions unlock NPC guidance, objectives, investigation sequences, and Finale access.

**Counted content-release conditions (21 unique milestone-to-content gates):**

1. d1.wake → dress/light tutorial

2. d1.dressed → indoor chores

3. d1.chores_done → field guidance

4. d1.walk_done → field teaching

5. d1.field_done → afternoon free time

6. d1.afternoon_done → tea-making sequence

7. d1.tea_done → cemetery sequence

8. d1.graves_done → stargazing

9. d1.stars_done → return home

10. d1.goodnight → bedtime/sleep

11. d1.done → Day 2 wake

12. d2.wake → morning sheep context

13. d2.morning_done → shearing tutorial

14. d2.sheep_done → harvest tutorial

15. d2.harvest_done → cooking/lunch

16. d2.lunch_done → study/afternoon

17. d2.afternoon_done → fireside narrative

18. d2.fireside_done → Kuri's departure and the study-key search

19. d2.left → nighttime clue chain

20. d2.note_read → NPC finds player

21. did.chase1_done → basement/Finale access

### 20. Error Content — 1 point

**Video timestamps:** 05:42–07:00 (Finale darkness context; the study-door response is not assigned a timestamp).

**Player-facing effect:** Three failed entry attempts receive distinct corrective feedback:

1. Entering the Finale dark area without a flashlight: “It's too dark. I need a flashlight.”
2. Entering the same area while holding an unlit flashlight: “I should turn on the flashlight first.”
3. Attempting to enter Kuri's sealed study on Day 1 or before obtaining the study key on Day 2: the player's visible inner voice says, “It's her study… I shouldn't just walk in.”

### 21. Lure Content — 4 points

**Video timestamps:** 02:03–03:30; 04:14–05:33.

**Video demonstration:** Kuri’s instructions guide players from indoor tasks to outdoor goals.

**Implementation and player-facing effect:** Thirteen sequential next-goal cues are introduced following preceding story milestones.

**Counted lures (13 distinct next-goal messages after earlier milestones):**

1. Wake → dress/light prompt

2. Dressed → Follow me / chores

3. Chores done → head outdoors

4. Field arrival → till soil

5. Till complete → sow seeds

6. Sow complete → fertilize

7. Fertilize complete → water crops

8. Afternoon complete → make tea

9. Tea complete → cemetery invitation

10. Graves complete → stargazing invitation

11. Stargazing complete → go home

12. Day 2 morning → shear sheep

13. Sheep complete → harvest

### 22. Music Scoring — 1 point

**Video demonstration:** Phase changes and their accompanying music are present in the original recording.

**Player-facing effect:** Story phase signals switch the background music, including distinct stargazing, fireside, dangerous-tea and chase cues. The controller is connected to the main scene's music player with assigned clips, and the phase changes are audible in gameplay.

### 23. Secrets — 1 point

**Video timestamps:** 05:47–06:56.

**Video demonstration:** The player searches for concealed writing and interactive clues in the Finale investigation room.

**Implementation and player-facing effect:** My personal Secrets contribution is limited specifically to the concealed clue/reveal interactions inside the **Finale investigation room**. This does not claim teammate-authored study/indoor secrets, hand mirror interactions, or other environmental puzzles.

### 24. Procedural Generation — 2 points

**Video timestamps:** 00:00–00:30; 06:40–07:15.

**Video demonstration:** Procedurally arranged menu vegetation and the Finale environment are visible.

**Implementation and player-facing effect:** Semi-random grass/flower instance distribution and Finale Chaser placement algorithm.

### 25. Restart Option — 1 point

**Video timestamps:** 07:20–08:14.

**Video demonstration:** The Finale ending returns the player to the menu, where the replay flow is accessible.

**Implementation and player-facing effect:** Menu Start becomes Restart after reveal, plus Finale recovery/return-to-safe-point flow.

### 26. Quit Option — 1 point

**Video timestamps:** 00:28–00:38; 08:10–08:36.

**Video demonstration:** The main menu displays a Quit control.

**Implementation and player-facing effect:** A functional Quit action calls Application.Quit in Player.

### 27. Invisible Writing — 2 points

**Video timestamps:** 06:10–06:59 (hidden writing sequence).

**Video demonstration:** Hidden inscriptions in the Finale investigation sequence.

**Implementation and player-facing effect:** Angle-dependent text fragment shader on Finale_FloorWriting; different from UV note.

### 28. Blacklight — 2 points

**Video timestamps:** 05:40–07:00.

**Video demonstration:** A handheld light is used to reveal obscured clues in the Finale room.

**Implementation and player-facing effect:** Flashlight UV beam direction controls hidden writing shader and UV note legibility.

## Point Tally

**64 individual Feature Story points across 29 rubric items** (including the two separately scored Path Following / Path Planning items above). The report lists the individual gameplay interactions and the relevant video intervals; the team APK includes additional playable routes and responses that could not all fit in the walkthrough. No team-size multiplier is applied.
