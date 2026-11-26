# S3 - Predecessor avatars (was P6). Claude Opus 5.5 / Medium (fallback: Gemini 4 Carbon / High). Needs: P0 done. Independent of S1/S2 (different files); may run in parallel with S1. Optional: skip if time is short. Receipt: `receipts/V05_RECEIPT_S3.md`.

Design (author-approved):
- Four earlier Sunshines: 2 male + 2 female. The 4th, Sora, is female, died of old age, lies in the main grave on the flower hill, and is NOT one of the death models in the starting basement. So the basement starts with 3 predecessors: 2 male + 1 female.
- Models: `player.vrm` (male), `plaxer.vrm` (female) - verify the exact paths/case in Assets; never invent assets.
- From the 5th Sunshine on, every name in the name pool carries an explicit sex field (no guessing from spelling), drawn ~1:1. When a name is generated, `name + sex/model` is saved together; death models, photos, grave stones, name wall and later records read the same record across death, respawn, save and load.
- Do not swap the avatar structure of the player currently controlled; first check compatibility with the existing character system. Kuri is not sex-selective; no new dialogue or evidence about the Kuri/menu-Kuri identity.
Method (token-saving): 1) write a plan <= 30 lines in the receipt (files to touch, data format, save impact, tests) and implement it right away unless it conflicts with `_Shared` code (read-only: then stop and report); 2) pure-logic tests for the pool draw (balance, determinism, persistence round trip).
Receipt: data model, files changed, manual Unity steps (asset assignment), risks.