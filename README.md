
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

| Member   | Role                    | Folder               | Scene                                  |
| -------- | ----------------------- | -------------------- | -------------------------------------- |
| Shicheng | NPC design and behavior | `Assets/Shicheng/` | `Shicheng/Scenes/Shicheng_NPC.unity` |
| Yunfan   | Indoor scene and tasks  | `Assets/Yunfan/`   | `Yunfan/Scenes/Yunfan_Indoor.unity`  |
| Zijian   | Outdoor scene and tasks | `Assets/Zijian/`   | `Zijian/Scenes/Zijian_Outdoor.unity` |

## Project structure

```
Assets/
├── _Shared/        Shared scripts, XR rig, settings (team-owned)
├── Scenes/
│   └── Main.unity  XR rig, lighting, managers — loads the member scenes additively
├── Shicheng/       NPC
│   ├── Scenes/     Shicheng_NPC.unity (+ its baked data)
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

1. Clone the repo and open it in Unity Hub (use the Unity version in `ProjectSettings/ProjectVersion.txt`).
2. Open `Assets/Scenes/Main.unity` and press Play. Other scenes load automatically.
3. To edit with everything visible: menu **FarmSide → Open All Scenes**.

## Team rules

- Only save your own scene. Discard changes to others' scenes.
- Bake NavMesh only in Indoor and Outdoor scenes. Test floors go in your `Sandbox/`.
- Don't put the XR rig, main light, or skybox in your own scene — they live in `Main`.
- Pull before you start; check `git status` before you commit.
- Work on a branch and open a pull request into `main`.
