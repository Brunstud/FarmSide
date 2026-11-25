# Fish TTS batch

1. Set your key (never commit it): `setx FISH_API_KEY "..."` (new terminal), and put her voice id in `fish_tts.json` > `reference_id`. `model` `s2.1-pro-free` = $0 for tests.
2. In Unity run FarmSide > Tools > Build > Story > Export TTS Script (refreshes `tts_export.csv`), then: `python .\Assets\Shicheng\Tools~\FishTTS\fish_tts.py --dry-run`
3. Try a few: `python fish_tts.py --only "L_d1_wake_*"` (listen first), then `--limit 10`, then `--day day1`, `--day day2`, `--day d3`.
4. `L_d3_shout_*` / `L_d3_base_*` are the chase / crying lines: audition the tone before generating them in bulk.
5. Output goes to `Story/Resources/StoryAudio/<id>.mp3` (cached in `manifest.json`; `--force` redoes). Flags: `--all` (think lines), `--source scripts`.
