# Fetch TTS by category

In Unity, run **FarmSide → Tools → Build → Story → Export TTS Script** to read the current scripts and automatically classify lines. Open `Story/Data/Export/Category/index.csv` to find a scene and its matching TXT. For your paid generator, copy the prompt after `|` and save the result as `@<id>.mp3`, `@<id>.wav`, or `@<id>.ogg` under `Story/Resources/StoryAudio/<tier>_<group>/`. Unity plays the manual clip first when both versions exist.

Run Fetch TTS over the full export, or use `--category` to limit it to a selection:

```powershell
python .\Assets\Shicheng\Tools~\FishTTS\fish_tts.py --dry-run
python .\Assets\Shicheng\Tools~\FishTTS\fish_tts.py --category 3_Routine --limit 5
```

Fetch TTS reads the category TXT files and their export metadata. It reports missing audio, missing standard audio, manual overrides, text or tone changes, unverified clips, and duplicates. Group names such as `Stargazing`, folder names such as `1_Stargazing`, and patterns such as `1_*` are accepted. `--only` and `--day` further narrow the work. Existing `skip_categories` settings and `--skip-category` remain optional audit-only filters.

A generation run requires `FISH_API_KEY` in the environment and `reference_id` in the config. Fetch TTS fills missing unprefixed audio, including lines that already have an `@` override. It preserves both existing versions. Generated clips use unprefixed filenames in their category folders. Run **Sync Generation Status** to record imported audio and lock matching lines.

To regenerate an existing Fish Audio clip after a text or tone change, preview the replacements and then run the same command without `--dry-run`:

```powershell
python .\Assets\Shicheng\Tools~\FishTTS\fish_tts.py --changed --dry-run
python .\Assets\Shicheng\Tools~\FishTTS\fish_tts.py --changed
```

`--changed` replaces each matching standard clip at its existing path and updates its Unity generation record after synthesis. It skips lines with manual `@` audio, shared clips, multiple matches, or no matching recorded clip. The same category, line ID, day, and limit filters apply.

After editing a story, the line table, or grouping rules, rerun **Export TTS Script** to refresh the audit and the generated prompts.
