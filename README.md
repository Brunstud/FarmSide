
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

## Outdoor progress (Zijian)

### What works

- **Farming and care.** Till a bed and plant carrots or tomatoes. A normal crop needs two watered nights. A fertilized crop ripens the next day. Pick it by hand to put kitchen-ready vegetables on the shelf. The meadow starts with 20 scattered logs and five mineable outcrops. Each shelter repair spends one log and one stone and restores a third of the roof.
- **Harvest bag.** The canvas bag beside the garden supply shelf has four pockets. Each holds one carrot or tomato. Hold the bag while harvesting to fill available pockets, or drop a loose farm vegetable into the opening. At **FULL 4/4**, freshly harvested extras go to the shelf and loose vegetables stay outside. Select a pocket and then a second pocket to move or swap their contents. In the kitchen, select a pocket and squeeze the trigger to unpack that vegetable, or just squeeze to take the first occupied pocket.
- **Outdoor item recovery.** Select **Return Items** beside the roadside day display, or click it with the simulator mouse. The hoe, watering can and remaining seed packets and fertilizer return to their original places. The bag returns to its stand with its contents. Loose whole farm vegetables return to the harvest shelf as space opens. Held items stay in hand. Dropped farm items also return automatically if they fall 30 metres below the farm. The button preserves day, crop progress and stock, including supplies already spent.
- **Learning and feedback.** The first successful till unlocks planting, the first planting unlocks watering, and the first harvest unlocks repair. The roadside calendar shows progress from 0/3 to 3/3. Eight first-use hints introduce the actions. Short recovery hints explain mistakes, spatial sounds confirm successful actions, and wood or stone chips mark collection.
- **Tools and exploration.** The farm wrist palette equips the hoe or watering can. Teleport previews show valid meadow landings. The maze leads to a return minecart and an outside-only gate latch. Till the bottom-left plot (Planting Bed 01) to uncover a paper clue. Pick it up and tilt its front about 45 degrees to read “Kuri like the soup”.
- **Animal pen.** Two cows and two sheep wander independently. Ring the brass bell at the paddock gate once to call all four animals. Each newly called animal answers with a moo or baa from its position, switches from wandering to finding a route to its own spot near the player at the gate, waits six seconds after arriving, and resumes wandering. A blocked animal retries. Each animal can be milked or sheared once per farm day. The NPC can enter and leave through the paddock gate when starting in the meadow. The fences, sheep and moving cow constrain her route. [Outdoor changes in PR #13](https://github.com/Brunstud/FarmSide/pull/13)

### Farm achievements

Facing the farmhouse, a 15 × 12 m communal burial ground on the left matches the house footprint. Sora and three predecessors have permanent graves. Each run reserves 20 adult-sized plots from 25 eligible cells. When those plots fill, the memorial lists the 12 most recent overflow names. On the right, a grassy hill has a level crest and a woven blanket with room for two to lie side by side and watch the sky. The achievement table stands in the meadow in front of the house. All three labeled trophies start dark. Earning one restores its colors and lights its gold trim. Progress lasts for the loaded farm and carries across day changes and **Return Items**.

| Trophy | How to earn it | Reward or feedback |
| --- | --- | --- |
| Farmer Master | Pick three ripe plants in any combination of carrots and tomatoes. Each plant counts once. | The first three plants yield two vegetables each. Starting with the fourth, each plant yields four and returns one matching seed packet. |
| Friend of Cow | Milk cows twice in total. Each cow can be milked once per farm day, so milking both cows on the same day qualifies. | Each successful milking produces pink hearts and a spatial moo. |
| Friend of Sheep | Select sheep to shear them twice in total. Each sheep can be sheared once per day. | Each successful shearing produces pink hearts and a spatial baa. Shearing both sheep on the same day qualifies. |

#### Cemetery integration for Shicheng

In `Zijian_Outdoor`, the root is `Outdoor Structure/Communal burial ground`, at approximately world `(-17, 0, -4)`. The NPC destination is `NPCPoint.All["CemeterySora"]`, at approximately `(-17, 0, -1.5)`, facing Sora. A 2 × 2 m visiting area connects to the farmhouse via the central aisle.

The headstones are `Assets/Zijian/Prefabs/Gravestone_Main.prefab` and `Assets/Zijian/Prefabs/Gravestone_Small.prefab`. After registration or a new run, call `Reset(seed)`, then `SetFixedNames("Sora", predecessors)`, then replay deaths in order with `AddGrave(name)`. The outdoor scene receives all names from the identity system. Use **FarmSide > Zijian > Validate cemetery in Play Mode** to check seeded replay, the memorial, grave carving, and the route to Sora.

### Zijian’s outdoor gameplay scorecard

**48 estimated gameplay points toward the 50-point goal** (37 required + 11 Alpha). This includes 2 for Visible Flag. The estimate reaches **50** if the four animal flags earn the 2 Flag Content points. The expanded feature list has 56 possible points. One completed shelter practice challenge earns a proposed **1/3** for Sandbox Content. The planting and watering practice challenges were dropped. The four-pocket bag works in-game, but both inventory stories require Sortable Inventory, which was removed from the plan. If the grader accepts both stories independently, they add **4 points** to either estimate. These are implementation estimates pending demonstration and grading. [Course rubric](https://docs.google.com/document/d/1dzsFIvbw9Ud6iVRgnJbwS36znMiE4pegiSFGF2dhDVA/edit)

#### Required gameplay

| Area | Rubric item | Points counted | What to demonstrate |
| --- | --- | ---: | --- |
| Farming and care | Statted Instances / Stat Content | 3 | Show eight changing stats: crop growth (height), moisture (soil colour), vitality (leaf posture), cultivation (furrows), fertility (compost flecks), timber remaining (visible logs), stone remaining (outcrop size) and shelter integrity (roof coverage). |
| Farming and care | Player Resource / Resource Content | 2 | Show five resource types changing: seeds, harvested crops, wood, stone and fertilizer. |
| Farming and care | Harvesting Content | 1 | Pick a ripe plant, collect a fallen log and mine an outcrop. Show each yield. |
| Farming and care | Caretaking Content | 1 | Water a wilted crop, fertilize a plot and repair the shelter. Each has a visible state change. |
| Farming and care | Death | 1 | Mine an outcrop three times. The depleted rock and its colliders disappear. |
| VR tools and movement | Affordance by Hitting / Hitbox Verb Content | 2 | Demonstrate five held-object contacts: hoe to soil, seed packet to bed, watering spout to soil, compost to bed and key to front lock. |
| VR tools and movement | Hotswap Modal | 2 | Open the normally hidden wrist palette and equip either the hoe or watering can. |
| VR tools and movement | Copier | 1 | Harvesting produces new grabbable vegetables with rigidbodies. |
| VR tools and movement | Teleportation | 1 | Aim at a valid meadow landing, see its preview and release to teleport. |
| Feedback and recovery | Direct Feedback / Confirmation Content | 4 | Show sound and a visible result for 11 actions: till, plant, water, fertilize, harvest, collect timber, mine, repair, equip a tool, unlock the front gate and slide the side latch. |
| Feedback and recovery | Multimodal Feedback | 2 | Show three modalities: spatial sound, particle bursts and eased gate motion. |
| Feedback and recovery | Error Tolerant Lessons / Error Content | 3 | Show recovery hints for planting before tilling, watering before tilling, planting occupied soil, watering wet soil, fertilizing twice, harvesting early, repairing without materials and repairing an already complete roof. |
| Learning | Pop-up Tutorials / Pop-up Content | 3 | Show the eight first-use hints for timber, mining, tilling, planting, watering, harvesting, repair and paper inspection. |
| Learning | Mastery Thresholding / Threshold Content | 3 | The first till unlocks planting, the first planting unlocks watering and the first harvest unlocks repair. |
| Learning | Unlock Reveal / Reveal Content | 2 | Capture the three introductions explaining how to plant, water and start shelter repair when each becomes available. |
| Learning | Progress Scoreboard | 1 | The roadside calendar tracks the three farm skill unlocks from 0/3 to 3/3. |
| Clues | Secrets | 1 | Till the bottom-left plot, Planting Bed 01, to uncover the buried sheet. |
| Clues | Invisible Writing | 2 | Tilt the front of the sheet about 45° to reveal “Kuri like the soup”. |
| World generation | Procedural Generation | 2 | Compare two scene starts. The scatter algorithm chooses distinct meadow positions and varies log rotation. |
| | **Required subtotal** | **37** | **Farming 8 + VR 6 + feedback 9 + learning 9 + clues 3 + generation 2.** |

#### Alpha gameplay

| Rubric item | Counted / planned | What to demonstrate or why credit is withheld |
| --- | ---: | --- |
| Path Following | 2/2 | Ride the return minecart along its authored route and around its turns. |
| Wild Instances | 1/1 | Twenty collectible logs appear at startup in randomized positions. This shares the scatter system with Procedural Generation. |
| Path Planning | 3/3 | Ring the paddock bell, block the cow’s route and show it reaching the same feeding spot by a detour. |
| Bag of Holding | 0/2 | Store a physical carrot or tomato, carry the bag into the kitchen and unload the same quantity. The required wrist quick-slot sorting feature is outside the revised scope. |
| Spatial Inventory | 0/2 | Move or swap produce among four pockets and show the **FULL 4/4** sign. The rubric requires Sortable Inventory and drag-to-rearrange. This implementation uses two selections and one pocket per vegetable. |
| Sandbox Feedback / Sandbox Content | 1/3 | After the first harvest unlocks repair, restore all three roof sections. Each costs one wood and one stone. Reaching 100 integrity on the third repair triggers one gold sparkle burst and a completion message. Later selections and day changes do not repeat the burst. Planting and watering practice each contribute zero. |
| Achievements / Achievement Content | 2/2 | Show the Farmer Master, Friend of Cow and Friend of Sheep trophies lighting up as their separate conditions are met. |
| Visible Flag | 2/2 | Ring the gate bell once. Each animal switches from wandering to finding a path to the gate, then resumes wandering after its feeding wait. Path Following is demonstrated by the minecart. |
| Flag Content | 2/2 proposed | One bell sets four per-animal flags. Each animal answers from its position, walks to its own feeding spot, and clears its flag after its own wait. The extra 2 points depend on whether four instances sharing a trigger qualify. |
| **Alpha subtotal** | **11/19** | **11 counted + 2 conditional flag points + 4 dependent inventory points + 2 omitted practice points = 19 possible.** |

**Other scoring assumptions.** The 48-point estimate counts both log stories. If the grader awards only Wild Instances for that shared system, subtract the 2 Procedural Generation points, bringing the base estimate to **46 points**. Outdoor item recovery and basic feeding carry no separate point claim. Code Review is a separate potential collaboration point, excluded from all gameplay totals until qualifying review evidence is verified.

### Final demonstration

Before the final build, coordinate the house-to-pen route with the indoor and NPC owners. In the combined-scene test, the NPC could traverse the pen from the meadow but could not find a NavMesh at her indoor spawn. Record the farming, tool, teleport and clue interactions on a headset.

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
