# P0 - Recon (Gemini 4 Hydrogen / Low). Edit nothing except `Docs/V05/V05_RECON.md`.

Goal: one short file (<= 70 lines) that later sessions read instead of re-exploring. Run from the project root.

1. `python Docs/V05/tools/check_hashes.py --root Assets/Shicheng --sources Docs/V05/V05_sources.json` -> table SAME/DIFF/MISSING.
2. `python Docs/V05/tools/apply_lines_patch.py --root Assets/Shicheng/Story --patch Docs/V05/V05_lines_patch.json` (dry run) -> keep only the MISSING / MULTIPLE / DRIFT / MULTI_FACE lines.
3. For each item below record: path + one-line finding (no code dumps).
   a. Menu: MenuConfig fields/defaults for the first welcome (m01-m03), revealed welcome, ending-A welcome (m14/m15); the code that plays them (MenuKuriPresenter / MenuSceneFlow*).
   b. Gaze: DSL commands for look/gaze/head (grep `look ` in Story/Core); StoryPoint ids containing sky|star|fire|radio|window|bookshelf.
   c. Click: the full chain KuriClickTarget (or equivalent) -> `npc:click` -> reactions.story (`react_click`, `react_click_busy`, `d2_fridge_hint`); is the signal raised for poke AND ray; what API exposes the current teach hint.
   d. SocialCoordinator (or equivalent): where `L_d3_check_req_1` and `L_d3_check_rem_2` are chosen; what context exists (zone vs held item, repeat count); Control range/thresholds and where configured.
   e. d3_tea: the tea timeout constant and when the timer starts relative to `L_d3_tea_offer`.
   f. Avatars: exact paths/case of player.vrm and plaxer.vrm; SunshineRegistry + name pool files; how basement predecessor models are chosen; what the save stores.
   g. d3_main / chase: ChaseShouts line-of-sight gate; `warp basement_entrance onlyUnseen`.
   h. How to compile/validate offline (grep Docs for "offline", "Validate All Scripts", FlowLint) - give the exact command or say none.
4. Write `V05_RECON.md` (Chinese headings, English identifiers). Finish with a 5-line risk list.
