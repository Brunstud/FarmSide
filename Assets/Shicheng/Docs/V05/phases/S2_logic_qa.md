# S2 - Social/chase logic + Click + Export/QA (merged P4+P5+P7). Claude Sonnet 5.5 / Medium (fallback: Claude Opus 5.5 / Medium). Needs: P0 done AND S1 finished (S1 already applied the line texts; this session is logic only).

One session, three parts. Receipt: `receipts/V05_RECEIPT_S2.md` (<= 25 lines), then the final all-decisions receipt in Part 3. If S3 (avatar) is not finished yet, mark #avatar as pending in the final receipt.

## Part 1 - Day 2/3 conditions, social routing, chase/old-door checks
Text for most of these is already applied in P1. This phase is logic only. Control thresholds go in config (NpcStatsConfig or the existing equivalent), not hardcoded; first report the real Control range.
1. #10 `L_d2_wake_clothes`: speak only if the player is not yet in work clothes (reuse the existing outfit/work-clothes signal or key; do not add a forced change). Skip silently otherwise.
2. #16 split: `L_d3_check_req_1_zone` (forbidden zone) vs `L_d3_check_req_1_item` (holding a suspicious item, e.g. keys). Route by context in the coordinator; unknown context falls back to the zone line. Fix any reference to the old `L_d3_check_req_1`; no dangling ids; once unreferenced, retire/delete the old id (retire rule). Add the two split lines to the story file (text/tone in `V05_lines_patch.json`, kind=split).
3. #17 two tiers: `L_d3_check_rem_2` for Control 40-59 (and first reminders); `L_d3_check_rem_2_high` for Control >= 60, preferred on repeated violations. Thresholds configurable.
4. #19 `L_d3_cover_3`: ~0.5 s expression hold when caught, then the greeting; only after tailing (follow-without-being-seen), never in Ending B/peace mode.
5. #25 tea: the invitation line `L_d3_tea_offer` must finish before the tea timer starts. Report the actual timeout constant; do not change it.
6. #26-#32 verify only (report, change only if clearly wrong): shout lines that need sight of the player play only with line-of-sight; old door: the core line "Please… it's dangerous out there. Don't go." always plays, then at most one affection follow-up (`aff_high` / `aff_other`), then one anxiety follow-up (`anx_high` / `anx_low`), and the optional follow-ups stop if the player walks away; `warp basement_entrance onlyUnseen=true` and knife order (move first, then put away) in the real C#.
7. #30: confirm `L_endb_forever` plays alone ~1 s after the previous line and before the title/credits.
8. Up to 2 pure-logic tests (zone-vs-item routing; control tier selection). Note manual steps for the receipt.

## Part 2 - Clicking Kuri must answer
Problem: `react_click` only turns/looks for 1.5 s, so a click on Kuri is silent. Fix the chain without adding paid TTS.
1. Verify the whole chain: click target -> `npc:click` is actually raised (VR poke and ray, Editor), reaches the director, is not swallowed by another task.
2. Response priority: (1) the hint of the current main-line task (reuse the existing teach/hint source) > (2) an existing Day 3+ commission hint > (3) a short busy reply when she is doing an activity (`react_click_busy` already exists and must stay BEFORE `react_click`, 90 s cooldown) > (4) a random line from the existing social pool (no new voiced lines).
3. Never interrupt: dangerous tea, knife chase, the stargaze music lock, the fixed fireside performance. Rapid clicks give only face/look, with a cooldown and no repeated voiced lines.
4. Keep Day 1-2 scripted flows intact (e.g. `d2_fridge_hint` on click during chopping).
5. One pure-logic test for the priority order. Note for the receipt: what was broken (if the event was missing, where), what changed, manual test steps for the author.

## Part 3 - TTS-export check, static QA, final receipt
1. Exporter check (mid-text face tags were added/confirmed in S1): confirm the Fish export strips ALL `[face]` tags, including mid-text ones, and uses `tone=` as the Fish prompt; test on the 5 mixed-face lines (#5, #9, #18, #19, #33). Fix any bug.
2. `Docs/V05/V05_changed_ids.csv`: id, file, status (changed/new/retired-unused), tier (1 = Menu, graves, stargaze, fireside, chase, old door, Ending B; 2 = other Day 3; 3 = daily; 4 = teaching), needs_audio (yes/no). Do NOT start any TTS.
3. Static QA: every id in `V05_lines_patch.json` (non-keep, non-optional) and `V05_fireside_v4.json` is declared exactly once; no `say`/`teach`/`nudge` reference to a missing id; no face tag inside any `tone=`; no "Sora" in the 16 fireside texts. Run the project's offline validator if RECON found one; otherwise say so.
4. Fill `V05_RECEIPT_TEMPLATE.md` into `receipts/V05_RECEIPT_ALL.md` from the S1/S2/S3 receipts: for each #1-#36: done / partly / not done, files, audio needed, regression status (tested / not tested), conflicts with older designs (V0.5 won; say what was changed).
5. Final retire sweep: ids replaced by V0.5 and now unreferenced (split old ids etc.) -> delete per the retire rule; check `V05_RETIRED_LINES.md` is complete. `V05_changed_ids.csv` marks them `retired`.
6. Final list "What the author must do in Unity" (merge the manual steps of all receipts, deduplicated).
