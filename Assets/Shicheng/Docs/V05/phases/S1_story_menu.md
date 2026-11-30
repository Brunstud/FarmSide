# S1 - Lines + Menu + Fireside/Gaze (merged P1+P2+P3). Gemini 4 Hydrogen / High (fallback: Gemini 4 Neon / Medium). Needs: P0 done (V05_RECON.md exists).

One session, three parts in order. One receipt only: `receipts/V05_RECEIPT_S1.md` (Chinese, <= 25 lines). Re-read nothing twice: use V05_RECON.md for locations.

## Part 1 - Apply the line decisions
Mechanical work is done by the script; do not retype lines by hand.
1. `python Docs/V05/tools/apply_lines_patch.py --root Assets/Shicheng/Story --patch Docs/V05/V05_lines_patch.json` -> read the dry run. V0.5 wins: for DRIFT use `--accept-drift` (log each drifted id in one receipt line). For MISSING/MULTIPLE find the intended line by meaning/neighbours and apply by hand; if truly absent, report it.
2. Re-run with `--apply --accept-drift`; run once more -> must report 0 APPLIED.
3. Hand work, only these:
   - MULTI_FACE lines (#5 L_d1_tea_honey, #9 L_d1_stars_terrible, #18 L_d3_key_release, #19 L_d3_cover_3, #33 L_menu_m14_ending_welcome_1): the script applied the FIRST face; the second face (see `face` A->B and `notes` in `V05_lines_patch.json`) goes at the sentence boundary. Step 1: check whether mid-text face tags are supported (grep the line parser / StoryRunner / face-expression code for tag handling; look for an existing line with two `[tag]` groups). Step 2: if supported, just insert the second tag. If NOT supported, implement it minimally in `Assets/Shicheng/Story/**`: parse `[tag]` inside the text as a face-switch marker; the switch fires when the voice/subtitle reaches that text position (relative character position x clip length, or the subtitle reveal position if there is no clip); remove ALL tags from subtitle text and from the TTS text (Fish export must strip mid-text tags too, `tone=` untouched); lines with a single leading tag must behave exactly as before. Add 1 pure-logic test (parse -> segments; strip -> clean text). Step 3: insert the second tags into these 5 lines.
   - #3: `L_d1_sow_nudge` still says "I'd love to have both!" while the approved `L_d1_sow` lets the player pick ONE. V0.5 wins: change the nudge minimally so it fits picking one crop (no author OK needed), and confirm the teach wait (`sowed:plot_*:*`) accepts one crop.
   - Optional minor-polish rows stay skipped.
4. #1/#33 trigger logic = Part 2; #12 fireside + gaze = Part 3; #10/#16/#17/#19 routing = session S2 (do not touch).
5. Note for the receipt: list applied IDs (count), drift/missing, multi-face outcome, manual step for author: Unity menu "Export Inline Lines" then "Validate All Scripts".

## Part 2 - Menu welcome logic
Decisions: #1, #33, #34.
1. First visit (Initial menu): switch ON the three-line welcome `L_menu_m01_hello` -> `m02_goods` -> `m03_inside` with the right-hand wave on the first line. The first line says FarmSide and never "Sunshine". Remove the old single `L_menu_welcome_initial` from the flow and delete it (retire rule in the rules file) once unreferenced. The menu.story header says the trigger is `MenuConfig.firstWelcome` (empty = off); set the default in C# (old assets lack the field) and tell the author if a serialized asset also needs the value.
2. Back from Ending A: play ONLY `L_menu_m14_ending_welcome_1` (right-hand wave), do NOT play `L_menu_m15_ending_welcome_2` (delete its declaration once unreferenced; retire rule). Make sure `L_menu_welcome_revealed` ("Welcome back, Sunshine.") does not play right after m14 as a duplicate welcome. Credits then start as before.
3. #34: verify `L_menu_m07/m08` (credits, cleared only) are untouched and only play after a cleared run. No new sound effects.
4. One pure-logic test: Initial -> [m01,m02,m03]; Ending A return -> [m14] only; first line has no "Sunshine".
5. Note for the receipt: manual steps for the author (asset fields, quick in-Editor menu preview).

## Part 3 - Fireside V4 + gaze
## A. Day 2 fireside V4 (#12) in `day2.story`, task `d2_fireside`
Source of truth: `V05_fireside_v4.json` (16 lines in order: id, en, face, tone, stage).
- KEEP untouched: everything before the first talk line (study block, candle/fire/radio teaching, `anchor:enter/ready:fireside`, `bgm:fireside`, `fireside:start`, `L_d2_radio_notthis` + `radio:switch` + missing-person news), and everything after `L_d2_talk_thanks` (`set d2.fireside_done true`). `d2_leave` and its two lines are NOT changed.
- REPLACE the talk body (currently from `L_d2_talk_warmer` to `L_d2_talk_thanks`) with exactly the 16 V4 lines in order. Ids starting with `NEW_` -> create: NEW_FIRESIDE_FENCE=L_d2_talk_fence, NEW_FIRESIDE_SHEEP_JOKE=L_d2_talk_sheep_joke, NEW_FIRESIDE_HEAR_HER=L_d2_talk_hear_her, NEW_FIRESIDE_SHEEP_MORNING=L_d2_talk_sheep_morning, NEW_FIRESIDE_DEER_INSIGHT=L_d2_talk_deer_insight. Existing ids keep their id with the new text/tone/face (`line` declaration + `say`).
- Old fireside ids no longer used (teatime, cups, didnt, deer_3, deer_4, stayed, hill, hill_night, toobig, then_you): grep references; remove them from the flow and DELETE their declarations when unreferenced (retire rule: log to V05_RETIRED_LINES.md). No "Sora" in any spoken text.
- Pauses: ~1.0-1.5 s after `L_d2_talk_hear_her` (the only audible crying); ~1.5-2.5 s after `L_d2_talk_forever`. Keep the existing silence/`wait_gaze` pattern if present; do not add long waits.
- No new waits on the player's emotions or gaze.

## B. Dynamic gaze (stargaze + fireside)
Use the existing look/gaze DSL (see RECON). Targets: sky, fireplace, radio, player. Hard limits: never rotate or force the player's HMD; never wait for the player to look back; no endless staring; if a needed look target point is missing, skip that look, and list the point ids to add in "Manual steps for author" (StoryPoints are placed by the author in Unity).
Day 1 stargaze (`day1.story`): naming stars (Biscuit/Crumb, `L_d1_stars_terrible`) -> sky; starlight-travel lines -> sky, an occasional side glance at the player; "Right here, with you and me." -> player; the music-only climax (First Step ~1:19-1:33) -> sky, no speech; final "together, Sunshine" -> natural side glance at the player.
Day 2 fireside (V4 order): 1-3 fire/radio then player; 4-6 fire; 7 head down, breath, then player; 8-9 player; 10-11 fire/bookshelf; 12 fire then player at "Now…"; 13 fire -> radio -> player; 14 player; 15 glance away then smile; 16 player.
Also verify only (do not move music): `L_d1_stars_terrible` should start near First Step 0:18 and not overlap the 1:19-1:33 solo; report the measured/expected position.

## C. Retire cleanup (end of S1)
For every id that S1 replaced or removed from flow (old fireside ids, `L_menu_welcome_initial`, `L_menu_m15_ending_welcome_2`, any id that became unreferenced): apply the retire rule from the rules file. Never delete protected lines or `L_menu_m07/m08`. Do not delete audio.

Note for the receipt: fireside lines count, retired ids (count), gaze steps added, mid-text face support (existed / implemented), missing look targets (manual), anything uncertain.
