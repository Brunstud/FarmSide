using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using static Yunfan.EditorTools.BuildKit;
using UI = UnityEngine.UI;

namespace Yunfan.EditorTools
{
    public static class BedroomBuilder
    {
        const string ScenePath = "Assets/Yunfan/Sandbox/Yunfan_Bedroom.unity";
        const string PrefabPath = "Assets/Yunfan/Prefabs/Bedroom.prefab";
        const string KitchenPrefab = "Assets/Yunfan/Prefabs/Kitchen.prefab";
        const string DayGroup = "day1";
        const string ClueGroup = "clues";

        // Room interior: x -7.3..-1.9, z 0.1..5.8. Door in the east wall (x -1.8), z 2.4..3.6.
        const float WestX = -7.3f, EastX = -1.9f, SouthZ = 0.1f, NorthZ = 5.8f;
        static readonly Vector3 PlayerStart = new Vector3(-5.2f, 0f, 3.0f); // beside the bed, facing the dresser (+Z)

        static Transform bedroom;
        static GameObject bedModel;
        static Material matWood, matWoodDark, matCork, matPaper, matDenim, matDoor, matBrass, matWhite, matRed, matBulb, matStrap;

        [MenuItem("Tools/Yunfan/Build Bedroom Sandbox")]
        public static void Build()
        {
            Begin("[Bedroom]");
            CreateMaterials();

            var indoor = HouseGreyboxBuilder.CreateShell(PlayerStart, out bool rig, out bool sim);
            foreach (var n in new[] { "Temp_Lights/Light_Bedroom", "Temp_Lights/Light_Kitchen" })
            {
                var l = GameObject.Find(n);
                if (l != null) Object.DestroyImmediate(l);
            }

            // the kitchen too, so the whole of day 1 can be played here
            var kitchenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitchenPrefab);
            bool kitchenPlaced = kitchenPrefab != null;
            if (kitchenPlaced) ((GameObject)PrefabUtility.InstantiatePrefab(kitchenPrefab, indoor.scene)).transform.SetParent(indoor.transform, false);
            else Debug.LogError("[Bedroom] kitchen prefab not found: " + KitchenPrefab);

            bedroom = new GameObject("Bedroom").transform;
            bedroom.SetParent(indoor.transform, false);

            BuildFurniture();
            Physics.SyncTransforms();
            BuildBed();
            BuildDresser();
            BuildWardrobe();
            BuildClueBoard();
            BuildMusicBox();
            BuildLights();
            BuildDoor();
            BuildSettingsBoard();

            Finish(bedroom.gameObject);
            PrefabUtility.SaveAsPrefabAssetAndConnect(bedroom.gameObject, PrefabPath, InteractionMode.AutomatedAction);

            // Stands in for Main's clock and the outdoor part: indoor done -> night, sleep -> morning.
            var clockGo = new GameObject("Sandbox_Clock");
            var clock = clockGo.AddComponent<GameClock>();
            clock.hour = 7f;
            var rules = clockGo.AddComponent<TimeRules>();
            rules.rules = new[]
            {
                new TimeRules.Rule { eventId = "task_done:indoor_day1", jump = true, toHour = 20f, blendSeconds = 2f },
                new TimeRules.Rule { eventId = "task_done:sleep_day1", jump = true, toHour = 7f, blendSeconds = 2f },
            };

            var scene = indoor.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Bedroom] scene saved=" + saved + " path=" + ScenePath + " prefab=" + PrefabPath
                      + "\n[Bedroom] XR Origin placed=" + rig + " at " + PlayerStart + ", simulator placed=" + sim + ", kitchen placed=" + kitchenPlaced
                      + "\n[Bedroom] grabbables=" + bedroom.GetComponentsInChildren<XRGrabInteractable>(true).Length
                      + " simple interactables=" + bedroom.GetComponentsInChildren<XRSimpleInteractable>(true).Length
                      + " tutorials=" + bedroom.GetComponentsInChildren<TutorialPopup>(true).Length
                      + " colliders=" + bedroom.GetComponentsInChildren<Collider>(true).Length
                      + " joints=" + bedroom.GetComponentsInChildren<Joint>(true).Length
                      + "\n" + report);
        }

        // ------------------------------------------------------------ furniture

        static void BuildFurniture()
        {
            var g = Group("Furniture");
            // bed in the north-west corner, headboard against the north wall
            var bed = bedModel = FurnitureSized(g, "Bed", "bedSingle", new Vector3(WestX + 0.02f, 0f, NorthZ - 2.07f), new Vector3(1.0f, 0f, 2.05f));
            var names = new List<string>();
            foreach (var t in bed.GetComponentsInChildren<Transform>()) names.Add(t.name);
            report.AppendLine("[Bedroom] bed parts: " + string.Join(", ", names));

            FurnitureSized(g, "Nightstand", "sideTable", new Vector3(-6.2f, 0f, NorthZ - 0.47f), new Vector3(0.5f, 0.55f, 0.45f));
            FurnitureSized(g, "Rug", "rugRectangle", new Vector3(-5.6f, 0f, 1.7f), new Vector3(2.2f, 0f, 1.5f));
        }

        // ------------------------------------------------------------------ bed

        static void BuildBed()
        {
            var g = Group("BedInteraction");
            const float bx = WestX + 0.52f;     // middle of the bed
            float pz = NorthZ - 0.38f;
            float pillowY = SurfaceY("pillow", bx, pz);
            float mattressY = SurfaceY("mattress", bx, NorthZ - 1.1f);

            bool modelHasPillow = false;
            foreach (var t in bedModel.GetComponentsInChildren<Transform>())
                if (t.name.ToLower().Contains("pillow")) modelHasPillow = true;
            if (!modelHasPillow)
            {
                FurnitureSized(g, "Pillow", "pillow", new Vector3(bx - 0.28f, mattressY, pz - 0.18f), new Vector3(0.56f, 0.12f, 0.36f));
                pillowY = mattressY + 0.12f;
            }

            // grip the pillow to sleep
            var pillow = new GameObject("PillowSleep");
            pillow.transform.SetParent(g, false);
            pillow.transform.position = new Vector3(bx, pillowY - 0.06f, pz);
            var box = pillow.AddComponent<BoxCollider>();
            box.size = new Vector3(0.6f, 0.22f, 0.42f);
            pillow.AddComponent<XRSimpleInteractable>();
            var sleep = pillow.AddComponent<Bed>();
            sleep.sleepFeedback = Feedback(pillow.transform, "SleepFeedback", Vector3.zero, "sfx_done");
            Tutorial(pillow, "bed_sleep", "When the day's work is done and it is dark outside, grip the pillow to go to sleep.", new Vector3(0.3f, 0.35f, -0.2f));

            // bed, pillow and the spot beside it travel together
            var bedRoot = Root("Bed_Player", bedroom, new Vector3(bx, 0f, NorthZ - 1.05f), 0f);
            bedModel.transform.SetParent(bedRoot.transform, true);
            pillow.transform.SetParent(bedRoot.transform, true);
            Marker(bedRoot.transform, "BedSide", new Vector3(0.95f, 0f, 0f)).localRotation = Quaternion.Euler(0f, -90f, 0f);
            Prop(bedRoot);

            // carved on the west wall above the bed at standing eye height: readable only from straight in front
            float wz = NorthZ - 1.05f;
            var view = Marker(g, "ReadingViewpoint", Vector3.zero);
            view.position = new Vector3(WestX + 1.5f, 1.45f, wz);
            var writing = new GameObject("WallWriting");
            writing.transform.SetParent(g, false);
            writing.transform.position = new Vector3(WestX + 0.006f, 1.45f, wz);
            writing.transform.rotation = Quaternion.LookRotation(Vector3.left);
            var text = writing.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.6f, 0.12f);
            text.fontSize = 0.6f;
            text.fontStyle = FontStyles.Italic;
            text.characterSpacing = 6f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = new Color(0.22f, 0.16f, 0.12f, 0.85f);
            text.text = "DON'T DRINK THE TEA";
            // hidden by the shader unless seen square-on; from the side it fades out
            Vector3 readable = (view.position - writing.transform.position).normalized;
            text.fontSharedMaterial = InkMaterial("Bedroom_HiddenInk", Color.white, false, readable, 15f, 22f);
            var reveal = writing.AddComponent<ViewpointReveal>();
            reveal.viewpoint = view;
            reveal.maxAngle = 15f;
            reveal.maxDistance = 2.6f;
            reveal.taskGroup = ClueGroup;
            reveal.taskId = "clue_tea_warning";
            reveal.foundMessage = "Something is scratched into the wall... You found a clue.";
            reveal.foundFeedback = Feedback(writing.transform, "FoundFeedback", Vector3.zero, "sfx_ding");
            report.AppendLine("[Bedroom] pillow y=" + pillowY.ToString("F2") + " mattress y=" + mattressY.ToString("F2") + " model has pillow=" + modelHasPillow);
        }

        // -------------------------------------------------------------- dresser

        static void BuildDresser()
        {
            // Built from boxes so the top drawer has a real cavity. Front faces -Z, back on the north wall.
            var g = Group("Dresser");
            const float x0 = -4.7f, x1 = -3.7f, zf = 5.33f, zb = NorthZ - 0.02f;
            float cx = (x0 + x1) * 0.5f, w = x1 - x0, d = zb - zf, cz = (zf + zb) * 0.5f;
            var body = new GameObject("Body");
            body.transform.SetParent(g, false);
            Box(body.transform, "Plinth", new Vector3(cx, 0.025f, cz), new Vector3(w, 0.05f, d), matWoodDark);
            Box(body.transform, "SideL", new Vector3(x0 + 0.015f, 0.41f, cz), new Vector3(0.03f, 0.72f, d), matWood);
            Box(body.transform, "SideR", new Vector3(x1 - 0.015f, 0.41f, cz), new Vector3(0.03f, 0.72f, d), matWood);
            Box(body.transform, "Top", new Vector3(cx, 0.785f, cz - 0.01f), new Vector3(w + 0.04f, 0.03f, d + 0.02f), matWood);
            Box(body.transform, "Back", new Vector3(cx, 0.41f, zb - 0.01f), new Vector3(w - 0.06f, 0.72f, 0.02f), matWood);
            Box(body.transform, "Divider", new Vector3(cx, 0.56f, cz), new Vector3(w - 0.06f, 0.02f, d - 0.02f), matWood);
            // two fake drawers below
            Box(body.transform, "LowerFront", new Vector3(cx, 0.30f, zf + 0.01f), new Vector3(w - 0.06f, 0.50f, 0.02f), matWood);
            Box(body.transform, "Seam", new Vector3(cx, 0.30f, zf - 0.001f), new Vector3(w - 0.08f, 0.006f, 0.004f), matWoodDark, false);
            foreach (float ky in new[] { 0.425f, 0.175f })
                Prim(PrimitiveType.Sphere, "Knob", body.transform, new Vector3(cx, ky, zf - 0.015f), Vector3.one * 0.035f, matBrass, 0);
            SetStatic(body);

            // the working drawer: slides out along -Z on a ConfigurableJoint
            var drawer = Root("Drawer", bedroom, new Vector3(cx, 0.58f, 5.53f), 0f);
            var t = drawer.transform;
            Box(t, "Front", new Vector3(0f, 0.09f, -0.218f), new Vector3(0.93f, 0.185f, 0.025f), matWood, true, true);
            Box(t, "Bottom", new Vector3(0f, 0.005f, 0f), new Vector3(0.90f, 0.01f, 0.41f), matWoodDark, true, true);
            Box(t, "SideL", new Vector3(-0.455f, 0.07f, 0f), new Vector3(0.01f, 0.13f, 0.41f), matWoodDark, true, true);
            Box(t, "SideR", new Vector3(0.455f, 0.07f, 0f), new Vector3(0.01f, 0.13f, 0.41f), matWoodDark, true, true);
            Box(t, "Back", new Vector3(0f, 0.07f, 0.2f), new Vector3(0.90f, 0.13f, 0.01f), matWoodDark, true, true);
            Prim(PrimitiveType.Sphere, "Knob", t, new Vector3(0f, 0.09f, -0.24f), Vector3.one * 0.04f, matBrass, 1);
            var rb = drawer.AddComponent<Rigidbody>();
            rb.mass = 2f;
            rb.linearDamping = 3f;
            var joint = drawer.AddComponent<ConfigurableJoint>();
            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Limited;
            joint.angularXMotion = ConfigurableJointMotion.Locked;
            joint.angularYMotion = ConfigurableJointMotion.Locked;
            joint.angularZMotion = ConfigurableJointMotion.Locked;
            // the limit is symmetric, so centre it half way out: closed .. 0.36 m open
            const float travel = 0.36f;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = drawer.transform.position + Vector3.back * (travel * 0.5f);
            joint.linearLimit = new SoftJointLimit { limit = travel * 0.5f };
            var grab = drawer.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            Tutorial(drawer, "drawer", "Grab the drawer and pull it out.", new Vector3(0f, 0.38f, -0.25f), true);

            BuildDayList(new Vector3(cx - 0.12f, 0.596f, 5.5f));
        }

        static void BuildDayList(Vector3 pos)
        {
            var paper = Root("DayList", bedroom, pos, 0f);
            Prim(PrimitiveType.Cube, "Paper", paper.transform, Vector3.zero, new Vector3(0.21f, 0.004f, 0.28f), matPaper, 0);
            var box = paper.AddComponent<BoxCollider>();
            box.size = new Vector3(0.21f, 0.012f, 0.28f);
            Grabbable(paper, 0.03f);

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(paper.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0.0035f, 0f);
            textGo.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.19f, 0.26f);
            text.fontSize = 0.13f;
            text.color = new Color(0.12f, 0.10f, 0.08f);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = "<b>Day 1</b>";

            var tracker = paper.AddComponent<TaskTracker>();
            tracker.groupId = DayGroup;
            tracker.title = "Day 1 - Welcome!";
            tracker.tasks = new List<TaskEntry>
            {
                new TaskEntry { id = "read_list", label = "Find this list" },
                new TaskEntry { id = "get_dressed", label = "Put on your work clothes" },
                new TaskEntry { id = "sweep_dust", label = "Sweep up 3 dust piles" },
                new TaskEntry { id = "clean_window", label = "Clean the window" },
                new TaskEntry { id = "bedroom_light", label = "Light on (optional)", optional = true },
                new TaskEntry { id = "water_houseplant", label = "Water plant (optional)", optional = true },
            };
            tracker.allDoneEvent = "task_done:indoor_day1";
            tracker.allDoneMessage = "All done! Go and find her outside.";
            tracker.board = text;
            tracker.tick = Feedback(paper.transform, "TickFeedback", Vector3.zero, "sfx_done");

            var pick = paper.AddComponent<GrabReport>();
            pick.taskGroup = DayGroup;
            pick.taskId = "read_list";
        }

        // ------------------------------------------------------------- wardrobe

        static void BuildWardrobe()
        {
            // A closed bookcase with two doors, turned to face +Z against the south wall.
            var g = Group("Wardrobe");
            var body = FurnitureSized(g, "WardrobeBody", "bookcaseClosedDoors", new Vector3(-6.9f, 0f, SouthZ + 0.02f), new Vector3(1.1f, 2.0f, 0.55f), 180f);
            // doors: hinge on the outer edges (model x 0.4 and 3.6), slab 1.6 x 7.05 units
            var left = body.transform.Find("doorLeft");
            var right = body.transform.Find("doorRight");
            if (left == null || right == null)
            {
                Debug.LogError("[Bedroom] bookcaseClosedDoors has no doorLeft / doorRight");
                return;
            }
            Door(left, g, "WardrobeDoorL", 0.83f);
            Door(right, g, "WardrobeDoorR", -0.83f);
            Tutorial(left.gameObject, "wardrobe", "Grab a wardrobe door and swing it open.", new Vector3(0f, 1.25f, 0f), true);

            // folded work clothes on a shelf inside
            float y = SurfaceY("wardrobe shelf", -6.35f, 0.36f, 1.45f);
            var clothes = Root("WorkClothes", bedroom, new Vector3(-6.35f, y + 0.004f, 0.38f), 0f);
            Prim(PrimitiveType.Cube, "Folded", clothes.transform, new Vector3(0f, 0.035f, 0f), new Vector3(0.32f, 0.07f, 0.22f), matDenim, 1);
            Prim(PrimitiveType.Cube, "StrapL", clothes.transform, new Vector3(-0.07f, 0.072f, 0f), new Vector3(0.03f, 0.005f, 0.22f), matStrap, 0);
            Prim(PrimitiveType.Cube, "StrapR", clothes.transform, new Vector3(0.07f, 0.072f, 0f), new Vector3(0.03f, 0.005f, 0.22f), matStrap, 0);
            Grabbable(clothes, 0.4f);
            var take = clothes.AddComponent<GrabReport>();
            take.taskGroup = DayGroup;
            take.taskId = "get_dressed";
            take.consume = true;
            take.daily = true;
            take.message = "You put on your work clothes.";
            take.feedback = Feedback(clothes.transform, "DressFeedback", Vector3.zero, "sfx_done");
            Tutorial(clothes, "work_clothes", "Pick up your work clothes to get changed.", new Vector3(0f, 0.25f, 0.25f), true);
        }

        static void Door(Transform door, Transform parent, string name, float centerX)
        {
            door.SetParent(parent, true);
            door.name = name;
            // Furniture() made the whole model static with mesh colliders; a moving door needs neither
            foreach (var mc in door.GetComponentsInChildren<MeshCollider>()) Object.DestroyImmediate(mc);
            foreach (var t in door.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            var box = door.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(centerX, 3.525f, 0f);
            box.size = new Vector3(1.44f, 6.85f, 0.3f);   // a little short of the side, top and bottom panels
            var rb = door.gameObject.AddComponent<Rigidbody>();
            rb.mass = 3f;
            rb.useGravity = false;
            rb.angularDamping = 3f;
            var hinge = door.gameObject.AddComponent<HingeJoint>();
            // The doors sit between the side panels; turning about the middle of the slab
            // pushes its inner corner into the side panel and physics shoves it shut.
            // So hinge on the front face (model units, the slab is z -0.2..0.2).
            hinge.anchor = new Vector3(0f, 0f, -0.2f);
            hinge.axis = Vector3.up;
            hinge.useLimits = true;
            // both ways allowed: the body stops it swinging inwards, so a wrong sign cannot snap it shut
            hinge.limits = new JointLimits { min = -110f, max = 110f };
            var grab = door.gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
        }

        // ----------------------------------------------------------- clue board

        static void BuildClueBoard()
        {
            var board = new GameObject("ClueBoard");
            board.transform.SetParent(bedroom, false);
            board.transform.position = new Vector3(-4.2f, 1.6f, NorthZ - 0.03f);
            Prim(PrimitiveType.Cube, "Frame", board.transform, new Vector3(0f, 0f, 0.008f), new Vector3(0.84f, 0.64f, 0.02f), matWoodDark, 1);
            Prim(PrimitiveType.Cube, "Cork", board.transform, new Vector3(0f, 0f, -0.003f), new Vector3(0.78f, 0.58f, 0.004f), matCork, 0);
            SetStatic(board);

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(board.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.007f);
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.72f, 0.52f);
            text.fontSize = 0.28f;
            text.color = new Color(0.12f, 0.10f, 0.08f);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = "<b>Clues</b>";

            var tracker = board.AddComponent<TaskTracker>();
            tracker.groupId = ClueGroup;
            tracker.title = "Clues";
            tracker.hideUndone = true;
            tracker.tasks = new List<TaskEntry>
            {
                new TaskEntry { id = "clue_tea_warning", label = "Scratched above the bed: DON'T DRINK THE TEA" },
                new TaskEntry { id = "clue_mirror_note", label = "Mirror note: third shelf, the red book", signal = "clue:mirror_card" },
                new TaskEntry { id = "clue_diary", label = "The old diary" },
            };
            tracker.allDoneEvent = "task_done:clues_all";
            tracker.allDoneMessage = "They all point to her study...";
            tracker.board = text;
            tracker.tick = Feedback(board.transform, "PinFeedback", Vector3.zero, "sfx_ding");
        }

        // ------------------------------------------------------------ music box

        static void BuildMusicBox()
        {
            // On the dresser. The button is on the front; the study key pops out of it.
            var box = Root("MusicBox", bedroom, new Vector3(-3.95f, 0.80f, 5.56f), 0f);
            var t = box.transform;
            Prim(PrimitiveType.Cube, "Body", t, new Vector3(0f, 0.035f, 0f), new Vector3(0.18f, 0.07f, 0.13f), matWoodDark, 1);
            Prim(PrimitiveType.Cube, "Band", t, new Vector3(0f, 0.035f, -0.0655f), new Vector3(0.18f, 0.012f, 0.002f), matBrass, 0);
            var lid = Marker(t, "Lid", new Vector3(0f, 0.07f, 0.065f));
            Prim(PrimitiveType.Cube, "LidBoard", lid, new Vector3(0f, 0.006f, -0.065f), new Vector3(0.18f, 0.012f, 0.13f), matWood, 0);
            Prim(PrimitiveType.Cylinder, "Drum", t, new Vector3(0f, 0.074f, 0.01f), new Vector3(0.03f, 0.05f, 0.03f), matBrass, 0, Quaternion.Euler(0f, 0f, 90f));

            var key = Root("StudyKey", bedroom, new Vector3(-3.95f, 0.90f, 5.55f), 0f);
            var kt = key.transform;
            Prim(PrimitiveType.Cylinder, "Bow", kt, new Vector3(0f, 0f, -0.035f), new Vector3(0.03f, 0.003f, 0.03f), matBrass, 0);
            Prim(PrimitiveType.Cube, "Shaft", kt, new Vector3(0f, 0f, 0.01f), new Vector3(0.006f, 0.006f, 0.07f), matBrass, 0);
            Prim(PrimitiveType.Cube, "Bit", kt, new Vector3(0.008f, 0f, 0.038f), new Vector3(0.014f, 0.004f, 0.012f), matBrass, 0);
            key.AddComponent<BoxCollider>().size = new Vector3(0.035f, 0.012f, 0.1f);
            Grabbable(key, 0.05f);
            GripPose(key, new Vector3(0f, 0f, -0.035f), Vector3.zero);     // held by the bow, bit forward
            var tool = key.AddComponent<Tool>();
            tool.toolId = "study_key";
            tool.tip = Marker(kt, "Tip", new Vector3(0f, 0f, 0.045f));
            key.SetActive(false);

            var button = Button(t, "PlayButton", new Vector3(-3.95f, 0.835f, 5.495f), Quaternion.FromToRotation(Vector3.up, Vector3.back), true, matRed, "sfx_click");
            var mb = box.AddComponent<MusicBox>();
            mb.button = button;
            mb.lid = lid;
            mb.music = Source(box);
            mb.music.clip = PlaceholderSfx.Get("music_box");
            mb.music.volume = 0.6f;
            mb.key = key;
            mb.keyMessage = "A key jumped out of the music box.";
            mb.popFeedback = Feedback(t, "PopFeedback", new Vector3(0f, 0.1f, 0f), "sfx_ding");
            Tutorial(button.gameObject, "music_box", "A music box. Push the button on the front to play it.", new Vector3(0f, 0.22f, -0.05f));
        }

        // --------------------------------------------------------------- lights

        static void BuildLights()
        {
            var g = Group("Lighting");
            var lamp = new Vector3(-4.6f, 2.6f, 3.0f);
            Prim(PrimitiveType.Cylinder, "Cord", g, new Vector3(lamp.x, 2.9f, lamp.z), new Vector3(0.012f, 0.3f, 0.012f), matWoodDark, 0);
            var bulb = Prim(PrimitiveType.Sphere, "Bulb", g, lamp, Vector3.one * 0.14f, matBulb, 0);
            var ceiling = PointLight(g, "CeilingLight", lamp + Vector3.down * 0.12f, 9f, 6f);

            // east wall, north of the door; faces -X
            var button = Button(g, "LightSwitch", new Vector3(EastX, 1.25f, 4.1f), Quaternion.FromToRotation(Vector3.up, Vector3.left), false, matWhite, "sfx_switch");
            var sw = button.gameObject.AddComponent<LightSwitch>();
            sw.lamp = ceiling;
            sw.bulb = bulb.GetComponent<Renderer>();
            sw.taskGroup = DayGroup;
            sw.taskId = "bedroom_light";
            sw.onSignal = "light_on:bedroom";
            Tutorial(button.gameObject, "poke_switch", "Push the switch with your fingertip to turn on the light.", new Vector3(-0.12f, 0.2f, 0f));

            // bedside lamp on the nightstand, button on the table top beside it
            float tx = -5.95f, tz = NorthZ - 0.25f;
            float top = SurfaceY("nightstand", tx, tz);
            var lampModel = FurnitureSized(g, "BedsideLamp", "lampRoundTable", new Vector3(tx - 0.1f, top, tz - 0.1f), new Vector3(0.2f, 0f, 0.2f));
            var lb = BoundsOf(lampModel);
            report.AppendLine("[Bedroom] bedside lamp bounds " + lb.min.ToString("F2") + " .. " + lb.max.ToString("F2"));
            var shade = new Vector3(lb.center.x, lb.max.y - lb.size.y * 0.3f, lb.center.z);
            var lampBulb = Prim(PrimitiveType.Sphere, "LampBulb", g, shade, Vector3.one * 0.05f, matBulb, 0);
            var lampLight = PointLight(g, "LampLight", shade, 3.5f, 1.5f);
            var lampButton = Button(g, "LampButton", new Vector3(tx + 0.15f, top, tz - 0.1f), Quaternion.identity, true, matRed, "sfx_click");
            var ls = lampButton.gameObject.AddComponent<LightSwitch>();
            ls.lamp = lampLight;
            ls.bulb = lampBulb.GetComponent<Renderer>();
            ls.taskGroup = DayGroup;
            ls.taskId = "bedroom_light";
            ls.onSignal = "light_on:bedroom";
            Tutorial(lampButton.gameObject, "poke_button", "Push the red button with your fingertip to switch the lamp.", new Vector3(0.1f, 0.25f, -0.1f));
        }

        static Light PointLight(Transform parent, string name, Vector3 pos, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1f, 0.9f, 0.75f);
            light.shadows = LightShadows.None;
            return light;
        }

        // ----------------------------------------------------------------- door

        static void BuildDoor()
        {
            // Hinged on the south jamb, flush with the bedroom face of the wall; swings both ways.
            var door = Root("BedroomDoor", bedroom, new Vector3(EastX + 0.02f, 0.015f, 2.44f), 0f);
            var t = door.transform;
            const float width = 1.1f, height = 2.06f;
            Prim(PrimitiveType.Cube, "Leaf", t, new Vector3(0f, height * 0.5f, width * 0.5f), new Vector3(0.04f, height, width), matDoor, 1);
            foreach (float side in new[] { -1f, 1f })
                Prim(PrimitiveType.Sphere, "Knob", t, new Vector3(side * 0.045f, 1.0f, width - 0.08f), Vector3.one * 0.055f, matBrass, 0);
            // Frame strips that close the gaps around the leaf. No colliders: they only block the view.
            var frame = Group("DoorFrame");
            float wx0 = EastX, wx1 = EastX + 0.2f;
            Block(frame, "HingeSide", new Vector3(wx0, 0f, 2.4f), new Vector3(wx1, 2.1f, 2.445f), matWoodDark, false);
            Block(frame, "LatchSide", new Vector3(wx0, 0f, 3.548f), new Vector3(wx1, 2.1f, 3.6f), matWoodDark, false);
            Block(frame, "Head", new Vector3(wx0, 2.078f, 2.4f), new Vector3(wx1, 2.1f, 3.6f), matWoodDark, false);
            SetStatic(frame.gameObject);

            var rb = door.AddComponent<Rigidbody>();
            rb.mass = 12f;
            rb.useGravity = false;
            rb.angularDamping = 2f;
            var hinge = door.AddComponent<HingeJoint>();
            hinge.anchor = Vector3.zero;
            hinge.axis = Vector3.up;
            hinge.useLimits = true;
            hinge.limits = new JointLimits { min = -100f, max = 100f };
            var grab = door.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            door.AddComponent<NPCDoorSensor>();
            Prop(door);
            Tutorial(door, "room_door", "Grab the door and pull or push it open.", new Vector3(-0.2f, 1.45f, width - 0.1f), true);
        }

        // ------------------------------------------------------- settings board

        static readonly Color UiPanel = new Color(0.93f, 0.89f, 0.78f), UiInk = new Color(0.16f, 0.12f, 0.09f),
            UiAccent = new Color(0.12f, 0.45f, 0.42f), UiTrack = new Color(0.5f, 0.5f, 0.5f);
        static readonly List<UI.Graphic> uiPanels = new List<UI.Graphic>(), uiAccents = new List<UI.Graphic>(), uiLabels = new List<UI.Graphic>();

        static void BuildSettingsBoard()
        {
            // North wall, between the dresser and the east wall. A world-space canvas: 1 unit = 1 mm.
            // Worked by poking it or pointing the ray at it.
            const float w = 1100f, h = 860f;
            var centre = new Vector3(-2.8f, 1.38f, NorthZ - 0.025f);
            Block(bedroom, "SettingsFrame", new Vector3(centre.x - 0.58f, centre.y - 0.46f, NorthZ - 0.02f),
                new Vector3(centre.x + 0.58f, centre.y + 0.46f, NorthZ), matWoodDark, false).isStatic = true;

            var go = new GameObject("SettingsBoard");
            go.transform.SetParent(bedroom, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(w, h);
            rt.position = centre;
            rt.localScale = Vector3.one * 0.001f;

            uiPanels.Clear();
            uiAccents.Clear();
            uiLabels.Clear();
            uiPanels.Add(UiImage(UiRect(rt, "Panel", 0f, 0f, w, h), UiPanel));
            UiText(rt, "Title", 50f, 25f, 1000f, 90f, 70f, "<b>Settings</b>");

            var board = go.AddComponent<SettingsBoard>();
            board.mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/Yunfan/Audio/HouseMixer.mixer");
            board.handFont = HandFont();
            board.simpleFont = TMP_Settings.defaultFontAsset;
            board.music = UiSlider(rt, "Music", 0, 0f, 1f, 1f);
            board.sfx = UiSlider(rt, "Sound effects", 1, 0f, 1f, 1f);
            board.ambience = UiSlider(rt, "Ambience", 2, 0f, 1f, 1f);
            board.plainFont = UiToggle(rt, "Plain font", 3);
            board.textSize = UiSlider(rt, "Text size", 4, 0.8f, 1.5f, 1f);
            board.height = UiSlider(rt, "Player height", 5, -0.5f, 0.5f, 0f);
            board.highContrast = UiToggle(rt, "High contrast", 6);
            board.panels = uiPanels.ToArray();
            board.accents = uiAccents.ToArray();
            board.labels = uiLabels.ToArray();
            board.click = Feedback(go.transform, "ClickFeedback", Vector3.zero, "sfx_click");
        }

        // x, y from the top left corner of the parent
        static RectTransform UiRect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        static RectTransform UiFill(Transform parent, string name, float inset = 0f)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.one * inset;
            r.offsetMax = Vector2.one * -inset;
            return r;
        }

        static UI.Image UiImage(RectTransform r, Color color)
        {
            var image = r.gameObject.AddComponent<UI.Image>();
            image.color = color;
            return image;
        }

        static void UiText(Transform parent, string name, float x, float y, float w, float h, float size, string content)
        {
            var text = UiRect(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.color = UiInk;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            text.text = content;
            uiLabels.Add(text);
        }

        static float UiRow(Transform parent, string label, int row)
        {
            float y = 130f + row * 100f;
            UiText(parent, label + " Label", 50f, y, 440f, 100f, 52f, label);
            return y;
        }

        static UI.Slider UiSlider(Transform parent, string label, int row, float min, float max, float value)
        {
            var r = UiRect(parent, label, 520f, UiRow(parent, label, row) + 28f, 520f, 44f);
            UiImage(UiFill(r, "Background"), UiTrack);
            var fill = UiFill(UiFill(r, "Fill Area"), "Fill");
            uiAccents.Add(UiImage(fill, UiAccent));
            var area = UiFill(r, "Handle Slide Area");
            area.offsetMin = new Vector2(22f, 0f);
            area.offsetMax = new Vector2(-22f, 0f);
            var handle = UiFill(area, "Handle");
            handle.sizeDelta = new Vector2(44f, 30f);
            var knob = UiImage(handle, UiInk);
            uiLabels.Add(knob);

            var slider = r.gameObject.AddComponent<UI.Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.transition = UI.Selectable.Transition.None;
            slider.navigation = new UI.Navigation { mode = UI.Navigation.Mode.None };
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            return slider;
        }

        static UI.Toggle UiToggle(Transform parent, string label, int row)
        {
            var r = UiRect(parent, label, 520f, UiRow(parent, label, row) + 10f, 80f, 80f);
            var box = UiImage(r, UiInk);
            uiLabels.Add(box);
            var check = UiImage(UiFill(r, "Checkmark", 14f), UiPanel);
            uiPanels.Add(check);
            var toggle = r.gameObject.AddComponent<UI.Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.transition = UI.Selectable.Transition.None;
            toggle.navigation = new UI.Navigation { mode = UI.Navigation.Mode.None };
            toggle.isOn = false;
            return toggle;
        }

        // ============================================================== helpers

        static Transform Group(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bedroom, false);
            return go.transform;
        }

        // world-space box with a BoxCollider (or none)
        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = true, bool local = false)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, Vector3.zero, size, mat, collider ? 1 : 0);
            if (local) go.transform.localPosition = pos;
            else go.transform.position = pos;
            return go;
        }

        static void CreateMaterials()
        {
            matWood = Lit("Bedroom_Wood", new Color(0.55f, 0.38f, 0.24f), 0.3f, 0f);
            matWoodDark = Lit("Bedroom_WoodDark", new Color(0.33f, 0.22f, 0.14f), 0.3f, 0f);
            matCork = Lit("Bedroom_Cork", new Color(0.70f, 0.55f, 0.36f), 0.05f, 0f);
            matPaper = Lit("Bedroom_Paper", new Color(0.97f, 0.94f, 0.82f), 0.05f, 0f);
            matDenim = Lit("Bedroom_Denim", new Color(0.22f, 0.32f, 0.52f), 0.1f, 0f);
            matStrap = Lit("Bedroom_Strap", new Color(0.55f, 0.42f, 0.20f), 0.2f, 0f);
            matDoor = Lit("Bedroom_Door", new Color(0.62f, 0.47f, 0.32f), 0.25f, 0f);
            matBrass = Lit("Bedroom_Brass", new Color(0.80f, 0.65f, 0.30f), 0.7f, 0.9f);
            matWhite = Lit("Bedroom_White", new Color(0.92f, 0.92f, 0.90f), 0.4f, 0f);
            matRed = Lit("Bedroom_Red", new Color(0.80f, 0.15f, 0.12f), 0.5f, 0f);
            matBulb = Lit("Bedroom_Bulb", new Color(0.95f, 0.93f, 0.85f), 0.3f, 0f);
            matBulb.EnableKeyword("_EMISSION");
            matBulb.SetColor("_EmissionColor", Color.black);
            matBulb.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(matBulb);
        }
    }
}
