# FarmSide

![FarmSide artwork featuring Kuri in a straw hat beside a farm stand](PromoExports/FarmSide%20Bonor.png)

**A VR farm mystery with two endings** · [Visit FarmSide on itch.io](https://brunstud.itch.io/farmside)

You wake up at Sunshine Farm with only your name. Kuri shows you how to look after the crops, feed the animals and find your way around the farmhouse. By the third day, the most useful thing you've learned is when she'll be out of the house.

| Morning chores | A walk past the pens | Below the farmhouse |
| :---: | :---: | :---: |
| ![Kuri beside the kitchen stove](PromoExports/Farm_Day_01_06_itch_1080p.jpg) | ![Kuri by the farm tools and animal pens at dusk](PromoExports/Farm_Day_01_14_itch_1080p.jpg) | ![A distant figure among the cellar crates](PromoExports/Farm_Day_01_15_itch_1080p.jpg) |

## Life on the farm

- **Learn the routine.** Tend the fields, store your harvest and make soup in the farmhouse kitchen.
- **Watch Kuri.** She follows a daily schedule, reacts to where you go and can give chase. Look for clues in the rooms she keeps off limits.
- **Find a way out.** Restore power, track down keys and navigate the maze to reach the gate. One ending unlocks **Farm Life**, a free-roam mode.

## Team

| Developer | Contributions |
| --- | --- |
| Shicheng Hu | Kuri's character design and behavior, story scripting and runtime, dialogue audio, menu and finale |
| Yunfan Zhang | Farmhouse and cellar, cooking and cleaning interactions, power puzzles and sleep system |
| Zijian Zhong | Estate grounds, crop and animal care, harvest storage, maze, minecart and gates |

The team connected indoor and outdoor interactions to Kuri's behavior and story progression through shared gameplay events. [Follow the development timeline](DEVELOPMENT.md) from the first farm prototype to the integrated VR experience.

## Getting started

For the game page, see [FarmSide on itch.io](https://brunstud.itch.io/farmside). To run the project in the editor, use **Unity 6000.5.6f1** and an OpenXR setup with tracked controllers.

1. Install Git and Git LFS. Run `git lfs install`, clone the repository and run `git lfs pull` from its root. LFS stores the character models, textures and audio.
2. Open the project folder in Unity Hub. Let Unity resolve the [packages](Packages/manifest.json), including UniVRM and uLipSync from Git, and finish importing assets.
3. Choose **FarmSide → Open Menu Scenes** and press **Play**. This opens the shared scene and the title screen together.

For scene editing, **FarmSide → Open All Scenes** opens the farm directly. The [build configuration](ProjectSettings/EditorBuildSettings.asset) already lists all six scenes, with `Main` first. The Android XR settings target Meta Quest through OpenXR.

## How the project fits together

[Main.unity](Assets/Scenes/Main.unity) stays loaded while [MenuSceneFlow](Assets/Shicheng/Menu/Runtime/MenuSceneFlow.cs) switches between the menu and gameplay. Indoor, outdoor and NPC scenes load additively, so each can be edited independently.

| Under [Assets](Assets/) | What's inside |
| --- | --- |
| [_Shared](Assets/_Shared/) | Scene bootstrap, game clock, sky and shared events |
| [Shicheng](Assets/Shicheng/) | Kuri, menu, finale and the story runtime. [Story scripts](Assets/Shicheng/Story/Data/Scripts/) reference [dialogue](Assets/Shicheng/Story/Data/lines.csv) by ID. |
| [Yunfan](Assets/Yunfan/) | Indoor scene, room prefabs and household interactions |
| [Zijian](Assets/Zijian/) | Outdoor scene, farm systems and traversal |

[Edit Mode tests](Assets/Shicheng/Story/Tests/EditMode/) cover story validation, event registration and item handling.

---

FarmSide is an unofficial, non-commercial tribute to *MiSide*. See the [in-game credits](Assets/Shicheng/Menu/CreditsConfig.asset) for music, voice, character assets and other acknowledgments. Third-party assets remain subject to their respective licenses.

**DeskSide — Coming Soon** · An experiment with Kuri as a desktop companion.
