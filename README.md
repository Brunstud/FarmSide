# FarmSide

> Codename. A VR farm-life sim that turns into an escape room. Inspired by *MiSide*.
> CS 417 final project · Unity + XR Interaction Toolkit

## Concept

You wake up on a quiet manor remembering nothing but your name. A kind farm girl takes care of you, teaching you chores and farm work. But small anomalies keep piling up, and you start to suspect her — until you find out she is the one keeping you here. Now you have to escape without her noticing.

| Act       | Gameplay                                 | She is…       |
| --------- | ---------------------------------------- | -------------- |
| Farm      | Chores, farming, exploring the manor     | A gentle guide |
| Suspicion | Anomalies, forbidden rooms, hidden notes | Watching you   |
| Escape    | Stealth, puzzles, reaching the gate      | Your captor    |

## Team

| Member   | Role                                  | Folder             | Scenes                                                      | Main deliverables |
| -------- | ------------------------------------- | ------------------ | ----------------------------------------------------------- | ----------------- |
| Shicheng | NPC design and behavior, story system | `Assets/Shicheng/` | `Shicheng_NPC.unity`, `Shicheng_Finale.unity`, `Shicheng_Menu.unity` | Kuri NPC (state system, daily routine, story DSL, chase, death/respawn), Day 1–3 story, Finale and two endings, Menu, BGM/TTS, debug tools etc. |
| Yunfan   | Indoor scene and tasks                | `Assets/Yunfan/`   | `Yunfan/Scenes/Yunfan_Indoor.unity`                         | Farmhouse interior, indoor tasks (cleaning, cooking, lights, radio), bed/sleep, cellar etc. |
| Zijian   | Outdoor scene and tasks               | `Assets/Zijian/`   | `Zijian/Scenes/Zijian_Outdoor.unity`                        | Estate grounds, farm, animals, maze, gate/keys, outdoor tasks etc. |

## Project structure

```
Assets/
├── _Shared/        Shared scripts, XR rig, settings (team-owned)
├── Scenes/
│   └── Main.unity  XR rig, lighting, managers — loads the member scenes additively
├── Shicheng/       NPC
│   ├── Scenes/     Shicheng_NPC.unity etc.
│   └── Sandbox/    Personal test scenes
├── Yunfan/         Indoor
│   ├── Scenes/     Yunfan_Indoor.unity
│   └── Sandbox/
└── Zijian/         Outdoor
    ├── Scenes/     Zijian_Outdoor.unity
    └── Sandbox/
```

Each member owns everything under their own folder, including the scene and its baked NavMesh and lighting data.

## Getting started

1. Install **Git LFS**, then clone the repo and run `git lfs pull` (the `.vrm` models and audio are LFS files; without this the import fails with shader/null errors).
2. Open the project in Unity Hub with the version in `ProjectSettings/ProjectVersion.txt`.
3. **To play (normal flow):** menu **FarmSide → Open Mrnu Scenes** and press Play. The game starts from the menu, and the Main scene and member scenes are loaded additively.
4. **To edit with everything visible:** menu **FarmSide → Open All Scenes**. A debug Director is attached automatically, and the Story Signal Panel is available in the editor..
5. **Quest build:** Android, IL2CPP, ARM64, OpenXR (Meta Quest). Add the scenes to Build Settings, including `Main` `Shicheng_Menu` `Shicheng_NPC` `Yunfan_Indoor` `Zijian_Outdoor` `Shicheng_Finale`. Delete the saved ending progress (`farm_side_ending_progress.json`) before a fresh run.

## Team rules

- Only save your own scene. Discard changes to others' scenes.
- Bake NavMesh only in Indoor and Outdoor scenes. Test floors go in your `Sandbox/`.
- Don't put the XR rig, main light, or skybox in your own scene — they live in `Main`.
- Pull before you start; check `git status` before you commit.
- Work on a branch and open a pull request into `main`.

## TODO

- [ ] Story interaction polish: dialogue length and pacing, player replies, click-on-NPC reminders per task
- [ ] BGM setup: source tracks, assign clips to the BGM player, tune per-story cues and transitions
- [ ] NPC pathfinding: arrival and turning, door sequence, follow distance, farm-field NavMesh
- [ ] NPC animation: jogging and running, left-handed actions (stab, tea), transitions between states
- [ ] NPC outfit switching (planned, not started)
- [ ] Cross-scene integration: replace debug signals with real events from the indoor and outdoor scenes (wood, stone, basket, keys, gate, cellar hatch)
- [ ] Full playthrough on Quest, performance pass (robot count, VRM size, outline shader)
- [ ] Design Vision Doc, Technical Design Doc and Story Points evidence