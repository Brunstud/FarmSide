# V0.5 pack - how to run (Antigravity)

Folder: `Assets/Shicheng/Docs/V05/`. Each session: attach `V05_AGENT_RULES.md` + ONE session file. Nothing else.

| Session | File | Model / thinking | Notes |
|---|---|---|---|
| P0 | phases/P0_recon.md | Gemini 4 Hydrogen / Low | run first; writes V05_RECON.md |
| S1 | phases/S1_story_menu.md | Gemini 4 Hydrogen / High (fallback Gemini 4 Neon / Medium) | lines script + menu + fireside V4 + gaze |
| S2 | phases/S2_logic_qa.md | Claude Sonnet 5.5 / Medium (fallback Claude Opus 5.5 / Medium) | run AFTER S1; social/chase logic + click + QA + final receipt |
| S3 | phases/S3_avatar.md | Claude Opus 5.5 / Medium (fallback Gemini 4 Carbon / High) | optional; parallel with S1 |

Old P1-P7 files are stubs (merged). Tools: `tools/apply_lines_patch.py`, `tools/check_hashes.py`. Data: `V05_lines_patch.json`, `V05_fireside_v4.json`, `V05_sources.json`.
Avoid Gemini 4 Argon and Gemini 3.8 Flash (both leave on 2026-11-30).
