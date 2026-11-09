
# FarmSide

> A VR farm-life sim that turns into an escape room. Inspired by *MiSide*.
> CS 417 final project · Unity + XR Interaction Toolkit

## Concept

You wake up on a quiet manor remembering nothing but your name. A kind farm girl takes care of you, teaching you chores and farm work. But small anomalies keep piling up, and you start to suspect her — until you find out she is the one keeping you here. Now you have to escape without her noticing.

| Act       | Gameplay                                 | She is…       |
| --------- | ---------------------------------------- | -------------- |
| Farm      | Chores, farming, exploring the manor     | A gentle guide |
| Suspicion | Anomalies, forbidden rooms, hidden notes | Watching you   |
| Escape    | Stealth, puzzles, reaching the gate      | Your captor    |

## Team

| Member   | Role                    | Folder               | Scene                    |
| -------- | ----------------------- | -------------------- | ------------------------ |
| Shicheng | NPC design and behavior | `Assets/Shicheng/` | `Shicheng_NPC.unity`   |
| Yunfan   | Indoor scene and tasks  | `Assets/Yunfan/`   | `Yunfan_Indoor.unity`  |
| Zijian   | Outdoor scene and tasks | `Assets/Zijian/`   | `Zijian_Outdoor.unity` |

## Project structure

```
Assets/
├── _Shared/     Shared scripts, settings (team-owned)
├── Shicheng/    NPC
├── Yunfan/      Indoor
├── Zijian/      Outdoor
└── Scenes/
    ├── Main.unity             XR rig, lighting, managers — loads the others additively
    ├── Shicheng_NPC.unity
    ├── Yunfan_Indoor.unity
    └── Zijian_Outdoor.unity
```

## Getting started

1. Clone the repo and open it in Unity Hub (use the Unity version in `ProjectSettings/ProjectVersion.txt`).
2. Open `Assets/Scenes/Main.unity` and press Play. Other scenes load automatically.
3. To edit with everything visible: menu **FarmSide → Open All Scenes**.

## Team rules

- Only save your own scene. Discard changes to others' scenes.
- Don't put the XR rig, main light, or skybox in your own scene — they live in `Main`.
- Pull before you start; check `git status` before you commit.
- Work on a branch and open a pull request into `main`.
