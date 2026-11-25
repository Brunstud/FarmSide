using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Yunfan.EditorTools.BuildKit;

namespace Yunfan.EditorTools
{
    public static class KitchenBuilder
    {
        const string ScenePath = "Assets/Yunfan/Sandbox/Yunfan_Kitchen.unity";
        const string PrefabPath = "Assets/Yunfan/Prefabs/Kitchen.prefab";
        const string TaskGroup = "day1_kitchen";
        static SoupPot soupPot;
        const float TableZ = -4.15f;            // south edge of the dining table
        static float playerSeatX;

        static readonly Vector3 PlayerStart = new Vector3(2.9f, 0f, -2.0f); // facing the counters (+Z)

        // Counter units: asset-pack models are about 4.3 x 4.5 x 4.5 units with the pivot at the
        // minimum corner and the front facing -Z.
        static readonly Vector3 CounterScale = new Vector3(0.14f, 0.2f, 0.14f); // 0.60 x 0.90 x 0.63 m
        const float UnitW = 0.602f;
        const float WallZ = -0.1f;
        const float CounterZ = WallZ - 0.63f;   // front face of the counters
        const float XA = 1.45f;                 // cabinet with the dirty plate and the sponge
        const float XSink = XA + UnitW;
        const float XB = XSink + UnitW;         // cabinet with the cutting board
        const float XStove = XB + UnitW;
        const float XC = XStove + UnitW;        // cabinet with salt, spoon and cup
        const float XFridge = 4.6f;
        static readonly Vector3 FridgeScale = new Vector3(0.16f, 0.2f, 0.22f); // 0.69 x 1.84 x 0.62 m

        static Transform kitchen;
        static Material matRed, matWhite, matPaper, matSponge, matSpongeTop,
            matCarrot, matSoup, matSoupStreak, matDirt, matBulb, matKettle, matBlack;

        [MenuItem("Tools/Yunfan/Build Kitchen Sandbox")]
        public static void Build()
        {
            Begin("[Kitchen]");
            var indoor = HouseGreyboxBuilder.CreateShell(PlayerStart, out bool rig, out bool sim);
            var greyLight = GameObject.Find("Temp_Lights/Light_Kitchen");
            if (greyLight != null) Object.DestroyImmediate(greyLight);

            CreateMaterials();

            kitchen = new GameObject("Kitchen").transform;
            kitchen.SetParent(indoor.transform, false);

            BuildFurniture();
            Physics.SyncTransforms();

            BuildTasks();
            BuildSink();
            BuildStove();
            BuildFridge();
            BuildPrepArea();
            BuildSeasoningAndTea();
            BuildServing();
            BuildDishes();
            BuildLight();
            BuildUpperUnits();

            Finish(kitchen.gameObject);
            PrefabUtility.SaveAsPrefabAssetAndConnect(kitchen.gameObject, PrefabPath, InteractionMode.AutomatedAction);
            var scene = indoor.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Kitchen] scene saved=" + saved + " path=" + ScenePath + " prefab=" + PrefabPath
                      + "\n[Kitchen] XR Origin placed=" + rig + " at " + PlayerStart + ", simulator placed=" + sim
                      + "\n[Kitchen] Interactable layer index=" + interactableLayer + (interactableLayer < 0 ? " (missing, grabbables stay on Default)" : "")
                      + "\n[Kitchen] grabbables=" + kitchen.GetComponentsInChildren<XRGrabInteractable>(true).Length
                      + " simple interactables=" + kitchen.GetComponentsInChildren<XRSimpleInteractable>(true).Length
                      + " tutorials=" + kitchen.GetComponentsInChildren<TutorialPopup>(true).Length
                      + " colliders=" + kitchen.GetComponentsInChildren<Collider>(true).Length
                      + "\n" + report);
        }

        // ------------------------------------------------------------ furniture

        static void BuildFurniture()
        {
            var g = Group("Furniture");
            Furniture(g, "Cabinet_A", "kitchenCabinet", new Vector3(XA, 0f, CounterZ), CounterScale);
            Furniture(g, "Sink", "kitchenSink", new Vector3(XSink, 0f, CounterZ), CounterScale);
            Furniture(g, "Cabinet_B", "kitchenCabinetDrawer", new Vector3(XB, 0f, CounterZ), CounterScale);
            Furniture(g, "Stove", "kitchenStove", new Vector3(XStove, 0f, CounterZ), CounterScale);
            Furniture(g, "Cabinet_C", "kitchenCabinet", new Vector3(XC, 0f, CounterZ), CounterScale);

            // Dining table with four chairs in the south half of the room.
            Furniture(g, "Table", "tableCloth", new Vector3(3.6f, 0f, TableZ), new Vector3(0.19f, 0.23f, 0.2f));
            var chair = new Vector3(0.2f, 0.2f, 0.2f);
            Furniture(g, "Chair_N1", "chair", new Vector3(3.9f, 0f, TableZ + 0.8f), chair);
            var north = Furniture(g, "Chair_N2", "chair", new Vector3(4.55f, 0f, TableZ + 0.8f), chair);
            Furniture(g, "Chair_S1", "chair", new Vector3(3.9f, 0f, TableZ - 0.3f), chair, 180f);
            var south = Furniture(g, "Chair_S2", "chair", new Vector3(4.55f, 0f, TableZ - 0.3f), chair, 180f);
            // the two seats used at lunch: she takes the one in the far corner, the player sits opposite
            playerSeatX = Seat("Chair_Player", north, 180f).transform.position.x;
            Seat("Chair_Kuri", south, 0f);
        }

        // A chair the NPC pulls out: pivot in the middle of the seat, +Z towards the table, not static,
        // left out of the NavMesh.
        static GameObject Seat(string name, GameObject model, float yaw)
        {
            var b = BoundsOf(model);
            var root = Root(name, kitchen, new Vector3(b.center.x, 0f, b.center.z), yaw);
            model.transform.SetParent(root.transform, true);
            model.name = "Model";
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            NavIgnore(root, true);
            Prop(root);
            report.AppendLine("[Kitchen] " + name + " seat centre " + root.transform.position.ToString("F2") + " yaw " + yaw
                              + " bounds " + b.min.ToString("F2") + " .. " + b.max.ToString("F2"));
            return root;
        }

        static void BuildUpperUnits()
        {
            // Created last so the surface raycasts above the counters are not blocked.
            var g = Group("Furniture_Upper");
            var s = new Vector3(0.14f, 0.18f, 0.16f);
            float z = WallZ - 2.2f * s.z;
            Furniture(g, "Upper_A", "kitchenCabinetUpper", new Vector3(XA, 1.55f, z), s);
            Furniture(g, "Upper_B", "kitchenCabinetUpperDouble", new Vector3(XB, 1.55f, z), s);
            Furniture(g, "Upper_C", "kitchenCabinetUpper", new Vector3(XC, 1.55f, z), s);
            var h = new Vector3(0.14f, 0.14f, 0.16f);
            Furniture(g, "Hood", "hoodLarge", new Vector3(XStove, 1.7f, WallZ - 2.849f * h.z), h);
        }

        // ---------------------------------------------------------------- tasks

        static void BuildTasks()
        {
            var note = new GameObject("TaskNote");
            note.transform.SetParent(kitchen, false);
            note.transform.position = new Vector3(XFridge + 0.344f, 1.6f, WallZ - 0.62f - 0.03f);
            var tracker = note.AddComponent<TaskTracker>();
            tracker.groupId = TaskGroup;
            tracker.title = "Kitchen";
            tracker.tasks = new List<TaskEntry>
            {
                new TaskEntry { id = "make_tea", label = "Day 1: boil water, pour her tea" },
                new TaskEntry { id = "cook_soup", label = "Day 2: cook the soup" },
                new TaskEntry { id = "wash_dishes", label = "Day 2: wash both plates" },
                new TaskEntry { id = "serve_dish", label = "Day 2: soup on the table" },
            };
            tracker.allDoneEvent = "task_done:kitchen_day1";
            tracker.allDoneMessage = "Kitchen done!";

            // stuck on the freezer door (the upper one, it does not move)
            Prim(PrimitiveType.Quad, "Paper", note.transform, Vector3.zero, new Vector3(0.34f, 0.34f, 1f), matPaper, 0);
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(note.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.003f);
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.30f, 0.30f);
            text.fontSize = 0.2f;
            text.color = new Color(0.12f, 0.10f, 0.08f);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = "<b>Kitchen</b>";
            tracker.board = text;
            tracker.tick = Feedback(note.transform, "TickFeedback", Vector3.zero, "sfx_done");
        }

        // ----------------------------------------------------------------- sink

        static void BuildSink()
        {
            var g = Group("SinkTap");
            // The sink model has a fixed tap at the back centre; the lever next to it is ours.
            float leverX = XSink + 0.168f, leverZ = CounterZ + 0.532f;
            float y = SurfaceY("tap lever", leverX, leverZ);
            Prim(PrimitiveType.Cylinder, "LeverBase", g, new Vector3(leverX, y + 0.008f, leverZ), new Vector3(0.036f, 0.008f, 0.036f), matMetal, 0);

            var lever = new GameObject("TapLever");
            lever.transform.SetParent(g, false);
            lever.transform.position = new Vector3(leverX, y + 0.016f, leverZ);
            Prim(PrimitiveType.Cylinder, "Stem", lever.transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.016f, 0.015f, 0.016f), matMetal, 0);
            Prim(PrimitiveType.Cube, "Arm", lever.transform, new Vector3(0f, 0.034f, -0.045f), new Vector3(0.018f, 0.014f, 0.10f), matMetal, 0);
            Prim(PrimitiveType.Sphere, "Knob", lever.transform, new Vector3(0f, 0.034f, -0.097f), Vector3.one * 0.03f, matRed, 0);
            var box = lever.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.03f, -0.05f);
            box.size = new Vector3(0.06f, 0.06f, 0.13f);
            lever.AddComponent<XRSimpleInteractable>();
            var handle = lever.AddComponent<TurnHandle>();
            handle.mode = TurnHandle.Mode.Lever;
            handle.axis = Vector3.up;
            handle.minAngle = 0f;
            handle.maxAngle = 90f;
            handle.onThreshold = 0.3f;
            handle.toggleFeedback = Feedback(lever.transform, "ClickFeedback", Vector3.zero, "sfx_click");
            Tutorial(lever, "tap_lever", "Grab the lever and swing it sideways to run the water.", new Vector3(0f, 0.3f, 0f));

            var tip = new GameObject("Faucet");
            tip.transform.SetParent(g, false);
            tip.transform.position = new Vector3(XSink + 0.301f, 0.92f, CounterZ + 0.42f);
            var stream = Particles("WaterStream", tip.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), psSoft, false,
                90f, 0.28f, 1.0f, 0.018f, new Color(0.65f, 0.85f, 1f, 0.75f), 0.3f, 1f, 0.004f);
            var faucet = tip.AddComponent<Faucet>();
            faucet.lever = handle;
            faucet.water = Loop(tip.transform, "WaterLoop", Vector3.zero, "loop_water", 0.5f, stream);
        }

        // ---------------------------------------------------------------- stove

        static void BuildStove()
        {
            var g = Group("StoveControls");
            // Front-left burner is the interactive one; the soup pot stands on the front-right burner.
            float bx = XStove + 0.18f, bz = CounterZ + 0.28f;
            float by = SurfaceY("burner", bx, bz);
            float kx = XStove + 0.18f, ix = XStove + 0.31f, cz = CounterZ + 0.09f;
            float ky = SurfaceY("stove knob", kx, cz);
            float iy = SurfaceY("igniter", ix, cz);

            var knob = new GameObject("StoveKnob");
            knob.transform.SetParent(g, false);
            knob.transform.position = new Vector3(kx, ky, cz);
            Prim(PrimitiveType.Cylinder, "Dial", knob.transform, new Vector3(0f, 0.013f, 0f), new Vector3(0.046f, 0.013f, 0.046f), matBlack, 0);
            Prim(PrimitiveType.Cube, "Pointer", knob.transform, new Vector3(0f, 0.028f, -0.012f), new Vector3(0.007f, 0.006f, 0.022f), matWhite, 0);
            var kb = knob.AddComponent<BoxCollider>();
            kb.center = new Vector3(0f, 0.02f, 0f);
            kb.size = new Vector3(0.07f, 0.05f, 0.07f);
            knob.AddComponent<XRSimpleInteractable>();
            var turn = knob.AddComponent<TurnHandle>();
            turn.mode = TurnHandle.Mode.Twist;
            turn.axis = Vector3.up;
            turn.minAngle = 0f;
            turn.maxAngle = 120f;
            turn.onThreshold = 0.35f;
            turn.toggleFeedback = Feedback(knob.transform, "ClickFeedback", Vector3.zero, "sfx_click");
            Tutorial(knob, "stove_knob", "Grip the knob and twist your wrist to open the gas.", new Vector3(-0.12f, 0.28f, 0f));

            var igniter = Button(g, "IgniterButton", new Vector3(ix, iy, cz), Quaternion.identity, true, matRed, "sfx_click");
            Tutorial(igniter.gameObject, "poke_button", "Push the red button with your fingertip to light the burner.", new Vector3(0.14f, 0.28f, 0f));

            var burner = new GameObject("Burner");
            burner.transform.SetParent(g, false);
            burner.transform.position = new Vector3(bx, by, bz);
            var flame = Particles("Flame", burner.transform, new Vector3(0f, 0.005f, 0f), Quaternion.Euler(-90f, 0f, 0f), psAdd, false,
                45f, 0.3f, 0.35f, 0.05f, new Color(1f, 0.55f, 0.15f, 0.8f), -0.1f, 14f, 0.035f);
            var glowGo = new GameObject("FlameGlow");
            glowGo.transform.SetParent(burner.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.6f, 0.25f);
            glow.range = 1.2f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            var flameLoop = Loop(burner.transform, "FlameLoop", Vector3.zero, "loop_flame", 0.5f, flame);
            flameLoop.glow = glow;
            flameLoop.glowIntensity = 1.5f;
            var sb = burner.AddComponent<StoveBurner>();
            sb.knob = turn;
            sb.igniter = igniter;
            sb.flame = flameLoop;
            sb.igniteFeedback = Feedback(burner.transform, "IgniteFeedback", Vector3.zero, "sfx_ignite");

            BuildKettle(new Vector3(bx, by + 0.004f, bz));
            float px = XStove + 0.42f;
            BuildSoupPot(new Vector3(px, SurfaceY("soup pot", px, bz), bz));
        }

        static void BuildKettle(Vector3 pos)
        {
            var root = Root("Kettle", kitchen, pos, 180f); // spout away from the soup pot
            var t = root.transform;
            Prim(PrimitiveType.Cylinder, "Body", t, new Vector3(0f, 0.06f, 0f), new Vector3(0.15f, 0.06f, 0.15f), matKettle, 2);
            Prim(PrimitiveType.Sphere, "Lid", t, new Vector3(0f, 0.12f, 0f), new Vector3(0.13f, 0.045f, 0.13f), matKettle, 0);
            Prim(PrimitiveType.Sphere, "LidKnob", t, new Vector3(0f, 0.146f, 0f), Vector3.one * 0.024f, matBlack, 0);
            Prim(PrimitiveType.Cylinder, "Spout", t, new Vector3(0.095f, 0.095f, 0f), new Vector3(0.024f, 0.04f, 0.024f), matKettle, 0, Quaternion.Euler(0f, 0f, -45f));
            Prim(PrimitiveType.Cube, "HandlePostA", t, new Vector3(0.05f, 0.155f, 0f), new Vector3(0.012f, 0.07f, 0.02f), matBlack, 0);
            Prim(PrimitiveType.Cube, "HandlePostB", t, new Vector3(-0.05f, 0.155f, 0f), new Vector3(0.012f, 0.07f, 0.02f), matBlack, 0);
            Prim(PrimitiveType.Cube, "HandleBar", t, new Vector3(0f, 0.195f, 0f), new Vector3(0.124f, 0.016f, 0.024f), matBlack, 1);

            var spout = new GameObject("SpoutTip");
            spout.transform.SetParent(t, false);
            spout.transform.localPosition = new Vector3(0.125f, 0.125f, 0f);
            spout.transform.localRotation = Quaternion.LookRotation(new Vector3(1f, 0.5f, 0f));

            Grabbable(root, 0.6f);
            GripPose(root, new Vector3(0f, 0.195f, 0f), new Vector3(0f, 90f, 0f));     // by the top handle, spout forward
            var stream = Particles("PourStream", spout.transform, Vector3.zero, Quaternion.identity, psSoft, false,
                70f, 0.5f, 0.35f, 0.016f, new Color(0.7f, 0.88f, 1f, 0.8f), 1f, 2f, 0.003f);
            var pour = root.AddComponent<PourSource>();
            pour.contentId = Kettle.ColdWater;
            pour.spout = spout.transform;
            pour.tiltAngle = 55f;
            pour.stream = Loop(spout.transform, "PourLoop", Vector3.zero, "loop_pour", 0.45f, stream);

            var jet = Particles("WhistleJet", spout.transform, Vector3.zero, Quaternion.identity, psSoft, false,
                30f, 0.5f, 0.7f, 0.045f, new Color(1f, 1f, 1f, 0.5f), -0.05f, 6f, 0.004f);
            var kettle = root.AddComponent<Kettle>();
            Prop(root);
            kettle.whistle = Loop(t, "WhistleLoop", new Vector3(0f, 0.12f, 0f), "loop_whistle", 0.45f, jet);
            kettle.fullFeedback = Feedback(t, "FullFeedback", new Vector3(0f, 0.1f, 0f), "sfx_ding");
            Tutorial(root, "kettle", "Fill the kettle at the running tap, stand it on the lit burner and wait for the whistle. Then tilt it over the cup.", new Vector3(0f, 0.36f, 0f));
        }

        static void BuildSoupPot(Vector3 pos)
        {
            var root = Root("SoupPot", kitchen, pos, 0f);
            var t = root.transform;
            Visual(root, Food, "pot", 0.35f, Vector3.zero, Vector3.zero, 1); // hollow collider, the spoon goes inside
            var content = root.AddComponent<BoxCollider>();
            content.isTrigger = true;
            content.center = new Vector3(0f, 0.06f, 0f);
            content.size = new Vector3(0.15f, 0.07f, 0.15f);
            var touch = root.AddComponent<XRSimpleInteractable>();

            var disc = Prim(PrimitiveType.Cylinder, "Soup", t, new Vector3(0f, 0.085f, 0f), new Vector3(0.165f, 0.002f, 0.165f), matSoup, 0);

            var stirGo = new GameObject("StirZone");
            stirGo.transform.SetParent(t, false);
            stirGo.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            var stirBox = stirGo.AddComponent<BoxCollider>();
            stirBox.isTrigger = true;
            stirBox.size = new Vector3(0.17f, 0.12f, 0.17f);
            var stir = stirGo.AddComponent<ToolTarget>();
            stir.requiredTool = "spoon";
            stir.mode = ToolTarget.Mode.Rub;
            stir.rubDistance = 1.5f;
            stir.wrongToolHint = "That is not for stirring. Use the cooking spoon.";
            stir.emptyHandHint = "Do not stir with your hand. Use the cooking spoon.";
            stir.touchInteractable = touch;
            stir.tutorialKey = "spoon_stir";
            var drops = Particles("StirDrops", t, new Vector3(0f, 0.1f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, true,
                0f, 0.4f, 0.6f, 0.012f, new Color(0.9f, 0.6f, 0.3f, 0.9f), 1f, 35f, 0.03f);
            stir.stepFeedback = Feedback(t, "StirFeedback", new Vector3(0f, 0.1f, 0f), "sfx_stir", drops, 4);
            stir.doneFeedback = Feedback(t, "SoupDoneFeedback", new Vector3(0f, 0.1f, 0f), "sfx_done");

            var saltGo = new GameObject("SaltReceiver");
            saltGo.transform.SetParent(t, false);
            saltGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            var salt = saltGo.AddComponent<PourReceiver>();
            salt.radius = 0.11f;

            var splash = Particles("Splash", t, new Vector3(0f, 0.1f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, true,
                0f, 0.5f, 0.9f, 0.016f, new Color(0.9f, 0.75f, 0.5f, 0.9f), 1f, 30f, 0.03f);
            var vapour = Particles("Steam", t, new Vector3(0f, 0.13f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, false,
                8f, 1.3f, 0.14f, 0.09f, new Color(1f, 1f, 1f, 0.35f), -0.02f, 12f, 0.05f);
            var pot = root.AddComponent<SoupPot>();
            pot.saltReceiver = salt;
            pot.stirZone = stir;
            pot.soup = disc.GetComponent<Renderer>();
            pot.splashFeedback = Feedback(t, "SplashFeedback", new Vector3(0f, 0.1f, 0f), "sfx_splash", splash, 10);
            pot.saltFeedback = Feedback(t, "SaltFeedback", new Vector3(0f, 0.1f, 0f), "sfx_ding");
            pot.steam = Loop(t, "SteamLoop", new Vector3(0f, 0.13f, 0f), null, 0f, vapour);
            pot.taskGroup = TaskGroup;
            pot.taskId = "cook_soup";
            soupPot = pot;
        }

        // The cooked soup shows up in a bowl on the counter; putting it on the table mat serves it.
        static void BuildServing()
        {
            float bx = XC + 0.12f, bz = CounterZ + 0.5f;
            var bowl = Root("SoupBowl", kitchen, new Vector3(bx, SurfaceY("soup bowl", bx, bz) + 0.004f, bz), 0f);
            Visual(bowl, Food, "bowl-soup", 0.3f, Vector3.zero, Vector3.zero, 2);
            var rb = Grabbable(bowl, 0.3f);
            soupPot.bowl = bowl;

            float mx = playerSeatX, mz = TableZ + 0.45f;
            var mat = Root("PlaceMat", kitchen, new Vector3(mx, SurfaceY("place mat", mx, mz), mz), 0f);
            Prim(PrimitiveType.Cube, "Cloth", mat.transform, new Vector3(0f, 0.002f, 0f), new Vector3(0.36f, 0.004f, 0.28f), matPaper, 0);
            var zone = mat.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, 0.08f, 0f);
            zone.size = new Vector3(0.36f, 0.16f, 0.28f);
            var spot = mat.AddComponent<PlaceSpot>();
            spot.item = rb;
            spot.signal = "served:dish";
            spot.taskGroup = TaskGroup;
            spot.taskId = "serve_dish";
            spot.message = "Lunch is served.";
            spot.feedback = Feedback(mat.transform, "ServedFeedback", Vector3.zero, "sfx_done");
            spot.daily = true;
            bowl.SetActive(false);
        }

        // --------------------------------------------------------------- fridge

        static void BuildFridge()
        {
            var g = Group("Fridge");
            var fridge = Model(Furn, "kitchenFridge", "FridgeBody", g);
            fridge.transform.localScale = FridgeScale;
            // The body spans model z 0.2..2.819; its back goes against the north wall.
            fridge.transform.position = new Vector3(XFridge, 0f, WallZ - 2.819f * FridgeScale.z);

            // The lower door becomes a separate physical door, so it is not skewed by the body's scale.
            var door = fridge.transform.Find("doorFridge");
            if (door == null)
            {
                Debug.LogError("[Kitchen] fridge model has no child 'doorFridge'");
                return;
            }
            door.SetParent(g, true);
            door.name = "FridgeDoor";

                        foreach (var mf in fridge.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            SetStatic(fridge);

            // Two shelves inside the cavity (model cavity: z 0.2..2.5, the door's inner rack reaches z 0.9).
            float cx = XFridge + 0.344f, cz = fridge.transform.position.z + 0.38f;
            foreach (float sy in new[] { 0.62f, 1.02f })
            {
                var shelf = Prim(PrimitiveType.Cube, "Shelf", g, new Vector3(cx, sy - 0.01f, cz), new Vector3(0.58f, 0.02f, 0.32f), matWhite, 1);
                SetStatic(shelf);
            }

            // Door: pivot is on the hinge edge (model-local x 0..3.76, y 0..6.17). Collider covers the slab and handle only.
            var box = door.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(2.032f, 3.083f, -0.21f);
            box.size = new Vector3(3.464f, 6.166f, 0.28f);
            var rb = door.gameObject.AddComponent<Rigidbody>();
            rb.mass = 4f;
            rb.useGravity = false;
            rb.angularDamping = 3f;
            var hinge = door.gameObject.AddComponent<HingeJoint>();
            hinge.anchor = Vector3.zero;
            hinge.axis = Vector3.up;
            hinge.useLimits = true;
            hinge.limits = new JointLimits { min = 0f, max = 110f, bounciness = 0f };
            var grab = door.gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            Tutorial(door.gameObject, "fridge_door", "Grab the fridge door and pull it open.", new Vector3(0.3f, 1.05f, -0.2f), true);

            // Vegetables on the upper shelf.
            // a note left by someone before, on the lower shelf
            Note(kitchen, "Note_SaveSoup", new Vector3(cx, 0.623f, cz - 0.02f), Quaternion.identity, new Vector2(0.2f, 0.09f), 0.08f,
                "<i>Kuri forgets to eat when she's busy. Save her some soup. \u2014 S.</i>",
                new Color(0.86f, 0.80f, 0.62f), new Color(0.22f, 0.16f, 0.12f), true);

            BuildCarrot(new Vector3(cx - 0.12f, 1.03f, cz));
            BuildTomato(new Vector3(cx + 0.16f, 1.03f, cz));
        }

        static void BuildCarrot(Vector3 pos)
        {
            var root = Root("Carrot", kitchen, pos, 0f);
            // The model stands upright (0.72 tall); lay it along X, centred on the root.
            Visual(root, Food, "carrot", 0.4f, new Vector3(0.143f, 0.03f, 0f), new Vector3(0f, 0f, 90f), 2);
            var rb = Grabbable(root, 0.3f);
            rb.linearDamping = 1f;
            rb.angularDamping = 2f;
            var ing = root.AddComponent<Ingredient>();
            ing.ingredientId = "carrot";
            var pieces = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                var p = Root("CarrotPiece_" + i, root.transform, Vector3.zero, 0f);
                p.transform.localPosition = new Vector3(-0.09f + 0.06f * i, 0.03f, 0f);
                Prim(PrimitiveType.Cylinder, "Coin", p.transform, Vector3.zero, new Vector3(0.042f, 0.013f, 0.042f), matCarrot, 2);
                Grabbable(p, 0.03f);
                var pi = p.AddComponent<Ingredient>();
                pi.ingredientId = "carrot";
                pi.chopped = true;
                p.SetActive(false);
                pieces.Add(p);
            }
            MakeChoppable(root, new Vector3(0f, 0.03f, 0f), new Vector3(0.32f, 0.11f, 0.11f), 4, pieces, new Color(1f, 0.55f, 0.1f, 1f));
        }

        static void BuildTomato(Vector3 pos)
        {
            var root = Root("Tomato", kitchen, pos, 0f);
            Visual(root, Food, "tomato", 0.5f, Vector3.zero, Vector3.zero, 2);
            var rb = Grabbable(root, 0.3f);
            rb.linearDamping = 1f;
            rb.angularDamping = 2f;
            var ing = root.AddComponent<Ingredient>();
            ing.ingredientId = "tomato";
            var pieces = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                var p = Root("TomatoSlice_" + i, root.transform, Vector3.zero, 0f);
                p.transform.localPosition = new Vector3(-0.045f + 0.03f * i, 0.005f + 0.018f * i, 0f);
                Visual(p, Food, "tomato-slice", 0.45f, Vector3.zero, Vector3.zero, 2);
                Grabbable(p, 0.03f);
                var pi = p.AddComponent<Ingredient>();
                pi.ingredientId = "tomato";
                pi.chopped = true;
                p.SetActive(false);
                pieces.Add(p);
            }
            MakeChoppable(root, new Vector3(0f, 0.035f, 0f), new Vector3(0.13f, 0.11f, 0.13f), 3, pieces, new Color(0.9f, 0.15f, 0.1f, 1f));
        }

        static void MakeChoppable(GameObject root, Vector3 zoneCenter, Vector3 zoneSize, int hits, List<GameObject> pieces, Color bitColor)
        {
            var zoneGo = new GameObject("CutZone");
            zoneGo.transform.SetParent(root.transform, false);
            zoneGo.transform.localPosition = zoneCenter;
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = zoneSize;
            var zone = zoneGo.AddComponent<ToolTarget>();
            zone.requiredTool = "knife";
            zone.mode = ToolTarget.Mode.Hit;
            zone.hitsNeeded = hits;
            zone.minHitSpeed = 0.15f;
            zone.wrongToolHint = "That will not cut it. Use the knife.";
            zone.tutorialKey = "knife_chop";
            var bits = Particles("Bits", root.transform, zoneCenter, Quaternion.Euler(-90f, 0f, 0f), psSoft, true,
                0f, 0.45f, 0.8f, 0.012f, bitColor, 1f, 40f, 0.02f);
            zone.stepFeedback = Feedback(root.transform, "ChopFeedback", zoneCenter, "sfx_chop", bits, 6);
            var chop = root.GetComponent<Ingredient>();
            chop.cutZone = zone;
            chop.pieces = pieces.ToArray();
            chop.choppedFeedback = Feedback(root.transform, "ChoppedFeedback", zoneCenter, "sfx_ding");
            SetLayer(root);
        }

        // ------------------------------------------------------- counter props

        static void BuildPrepArea()
        {
            float bx = XB + 0.2f, bz = CounterZ + 0.3f;
            float y = SurfaceY("cabinet B", bx, bz);
            // recipe card at the back of the counter
            Note(kitchen, "Note_Recipe", new Vector3(XB + 0.3f, SurfaceY("recipe card", XB + 0.3f, CounterZ + 0.53f) + 0.002f, CounterZ + 0.53f),
                Quaternion.identity, new Vector2(0.32f, 0.11f), 0.09f,
                "Tomato & carrot soup: simmer gently. Taste before serving.\nTea: a little honey makes it perfect. \u2014 Kuri",
                new Color(0.97f, 0.94f, 0.82f), new Color(0.15f, 0.10f, 0.08f), false);

            var board = Root("CuttingBoard", kitchen, new Vector3(bx, y, bz), 0f);
            Visual(board, Food, "cutting-board", 0.42f, Vector3.zero, Vector3.zero, 2);
            SetStatic(board);

            // Handle towards the player (model: handle at -X, blade at +X).
            var knife = Root("Knife", kitchen, new Vector3(XB + 0.46f, y + 0.004f, bz), -90f);
            Visual(knife, Food, "cooking-knife", 0.38f, Vector3.zero, Vector3.zero, 2);
            Grabbable(knife, 0.15f);
            GripPose(knife, new Vector3(-0.08f, 0.008f, 0f), new Vector3(0f, 90f, -90f));   // blade forward, edge down
            var tool = knife.AddComponent<Tool>();
            tool.toolId = "knife";
            tool.tip = Marker(knife.transform, "BladeTip", new Vector3(0.046f, 0.008f, 0.008f));
            Tutorial(knife, "knife_chop", "Hold the knife and chop the carrot and the tomato with quick strokes. They are in the fridge.", new Vector3(0f, 0.28f, 0f));
        }

        static void BuildSeasoningAndTea()
        {
            float z = CounterZ + 0.24f;
            float y = SurfaceY("cabinet C", XC + 0.3f, z);

            var salt = Root("SaltShaker", kitchen, new Vector3(XC + 0.11f, y + 0.004f, z + 0.12f), 0f);
            Visual(salt, Food, "shaker-salt", 0.5f, Vector3.zero, Vector3.zero, 2);
            Grabbable(salt, 0.1f);
            GripPose(salt, new Vector3(0f, 0.05f, 0f), new Vector3(-45f, 0f, 0f));     // top tipped half way forward
            var top = Marker(salt.transform, "Holes", new Vector3(0f, 0.1f, 0f));
            top.localRotation = Quaternion.LookRotation(Vector3.up);
            var grains = Particles("SaltGrains", top, Vector3.zero, Quaternion.identity, psSoft, false,
                70f, 0.5f, 0.2f, 0.006f, Color.white, 1f, 8f, 0.01f);
            var pour = salt.AddComponent<PourSource>();
            pour.contentId = "salt";
            pour.spout = top;
            pour.tiltAngle = 100f;
            pour.stream = Loop(top, "SaltLoop", Vector3.zero, "loop_salt", 0.5f, grains);
            Tutorial(salt, "salt", "Turn the shaker upside down over the pot to add salt.", new Vector3(0f, 0.26f, 0f));

            var spoon = Root("CookingSpoon", kitchen, new Vector3(XC + 0.27f, y + 0.004f, z), -90f);
            Visual(spoon, Food, "cooking-spoon", 0.42f, Vector3.zero, Vector3.zero, 2);
            Grabbable(spoon, 0.1f);
            GripPose(spoon, new Vector3(-0.09f, 0.005f, 0f), new Vector3(-45f, 90f, 0f));   // bowl forward and down
            var tool = spoon.AddComponent<Tool>();
            tool.toolId = "spoon";
            tool.tip = Marker(spoon.transform, "Bowl", new Vector3(0.105f, 0.004f, 0f));
            Tutorial(spoon, "spoon_stir", "Hold the spoon and stir it round inside the pot.", new Vector3(0f, 0.28f, 0f));

            var cupPos = new Vector3(XC + 0.46f, y, z);
            var saucer = Root("Saucer", kitchen, cupPos, 0f);
            Visual(saucer, Food, "cup-saucer", 0.35f, Vector3.zero, Vector3.zero, 2);
            SetStatic(saucer);

            var cup = Root("TeaCup", kitchen, cupPos + Vector3.up * 0.018f, 0f);
            var empty = VisualFitHeight(cup, Food, "cup", 0.075f, 0);
            var full = VisualFitHeight(cup, Food, "cup-tea", 0.075f, 0);
            // collider on the root, not on the models: one of the two models is always switched off
            var cupBounds = BoundsOf(empty);
            var cupBox = cup.AddComponent<BoxCollider>();
            cupBox.center = cupBounds.center - cup.transform.position;
            cupBox.size = cupBounds.size;
            Grabbable(cup, 0.15f);
            var receiver = cup.AddComponent<PourReceiver>();
            receiver.radius = 0.07f;
            var vapour = Particles("Steam", cup.transform, new Vector3(0f, 0.08f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, false,
                5f, 1.2f, 0.1f, 0.05f, new Color(1f, 1f, 1f, 0.35f), -0.02f, 8f, 0.015f);
            var tea = cup.AddComponent<TeaCup>();
            tea.emptyVisual = empty;
            tea.fullVisual = full;
            tea.steam = Loop(cup.transform, "SteamLoop", new Vector3(0f, 0.08f, 0f), null, 0f, vapour);
            tea.doneFeedback = Feedback(cup.transform, "DoneFeedback", new Vector3(0f, 0.05f, 0f), "sfx_done");
            tea.taskGroup = TaskGroup;
            tea.taskId = "make_tea";
            Prop(cup);
        }

        static void BuildDishes()
        {
            float z = CounterZ + 0.3f;
            float y = SurfaceY("cabinet A", XA + 0.3f, z);
            BuildPlate("DirtyPlate_Counter", "washed:plate_2", new Vector3(XA + 0.2f, y + 0.004f, z));
            BuildPlate("DirtyPlate_Table", "washed:plate_1", new Vector3(4.05f, SurfaceY("table", 4.05f, TableZ + 0.45f) + 0.004f, TableZ + 0.45f));

            var sponge = Root("Sponge", kitchen, new Vector3(XA + 0.46f, y + 0.004f, z - 0.08f), 20f);
            Prim(PrimitiveType.Cube, "Foam", sponge.transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.10f, 0.03f, 0.065f), matSponge, 1);
            Prim(PrimitiveType.Cube, "Scourer", sponge.transform, new Vector3(0f, 0.034f, 0f), new Vector3(0.10f, 0.008f, 0.065f), matSpongeTop, 0);
            Grabbable(sponge, 0.05f);
            var tool = sponge.AddComponent<Tool>();
            tool.toolId = "sponge";
            Tutorial(sponge, "sponge", "Hold the sponge and rub it over the dirty plates until they shine.", new Vector3(0f, 0.26f, 0f));
        }

        static void BuildPlate(string name, string signal, Vector3 pos)
        {
            var root = Root(name, kitchen, pos, 0f);
            var visual = Visual(root, Food, "plate", 0.3f, Vector3.zero, Vector3.zero, 2);
            Grabbable(root, 0.25f);
            var dirt = Prim(PrimitiveType.Cylinder, "Dirt", root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.15f, 0.0008f, 0.15f), matDirt, 0);

            var zoneGo = new GameObject("ScrubZone");
            zoneGo.transform.SetParent(root.transform, false);
            zoneGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.25f, 0.07f, 0.25f);
            var zone = zoneGo.AddComponent<ToolTarget>();
            zone.requiredTool = "sponge";
            zone.mode = ToolTarget.Mode.Rub;
            zone.rubDistance = 1.0f;
            zone.wrongToolHint = "That will not clean it. Use the sponge.";
            zone.tutorialKey = "sponge";
            var bubbles = Particles("Bubbles", root.transform, new Vector3(0f, 0.03f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, true,
                0f, 0.6f, 0.25f, 0.02f, new Color(1f, 1f, 1f, 0.8f), -0.05f, 40f, 0.03f);
            zone.stepFeedback = Feedback(root.transform, "ScrubFeedback", new Vector3(0f, 0.03f, 0f), "sfx_scrub", bubbles, 3);
            var sparkle = Particles("Sparkle", root.transform, new Vector3(0f, 0.04f, 0f), Quaternion.Euler(-90f, 0f, 0f), psAdd, true,
                0f, 0.7f, 0.6f, 0.03f, new Color(1f, 0.95f, 0.6f, 1f), 0f, 60f, 0.06f);
            var done = Feedback(root.transform, "CleanFeedback", new Vector3(0f, 0.04f, 0f), "sfx_sparkle", sparkle, 24);
            done.punchTarget = visual.transform;
            done.punchAmount = 0.2f;
            zone.doneFeedback = done;

            var plate = root.AddComponent<Cleanable>();
            plate.scrubZone = zone;
            plate.dirt = dirt.GetComponent<Renderer>();
            plate.taskGroup = TaskGroup;
            plate.taskId = "wash_dishes";
            plate.doneSignal = signal;
        }

        // ---------------------------------------------------------------- light

        static void BuildLight()
        {
            var g = Group("Lighting");
            var lamp = new Vector3(4.3f, 2.6f, -2.95f);
            Prim(PrimitiveType.Cylinder, "Cord", g, new Vector3(lamp.x, 2.9f, lamp.z), new Vector3(0.012f, 0.3f, 0.012f), matBlack, 0);
            var bulb = Prim(PrimitiveType.Sphere, "Bulb", g, lamp, Vector3.one * 0.14f, matBulb, 0);
            var lightGo = new GameObject("KitchenLight");
            lightGo.transform.SetParent(g, false);
            lightGo.transform.position = lamp + Vector3.down * 0.12f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 11f;
            light.intensity = 8f;
            light.color = new Color(1f, 0.95f, 0.85f);
            light.shadows = LightShadows.None;

            // On the west wall, north of the doorway to the living room; the button faces +X.
            var button = Button(g, "LightSwitch", new Vector3(1.35f, 1.25f, -2.1f), Quaternion.FromToRotation(Vector3.up, Vector3.right), false, matWhite, "sfx_switch");
            var sw = button.gameObject.AddComponent<LightSwitch>();
            sw.lamp = light;
            sw.bulb = bulb.GetComponent<Renderer>();
            sw.startOn = false;
            sw.taskId = "";
            Tutorial(button.gameObject, "poke_switch", "Push the switch with your fingertip to turn on the light.", new Vector3(0.12f, 0.2f, 0f));
        }

        static Transform Group(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(kitchen, false);
            return go.transform;
        }

        // ------------------------------------------------------------ materials

        static void CreateMaterials()
        {
            matKettle = Lit("Kitchen_Kettle", new Color(0.62f, 0.16f, 0.14f), 0.6f, 0.3f);
            matBlack = Lit("Kitchen_Black", new Color(0.08f, 0.08f, 0.08f), 0.4f, 0f);
            matRed = Lit("Kitchen_Red", new Color(0.85f, 0.12f, 0.10f), 0.5f, 0f);
            matWhite = Lit("Kitchen_White", new Color(0.92f, 0.92f, 0.90f), 0.4f, 0f);
            matPaper = Lit("Kitchen_Paper", new Color(0.97f, 0.94f, 0.82f), 0.05f, 0f);
            matSponge = Lit("Kitchen_Sponge", new Color(0.98f, 0.85f, 0.25f), 0.05f, 0f);
            matSpongeTop = Lit("Kitchen_SpongeTop", new Color(0.20f, 0.55f, 0.25f), 0.05f, 0f);
            matCarrot = Lit("Kitchen_CarrotPiece", new Color(0.95f, 0.50f, 0.12f), 0.2f, 0f);
            matSoup = Lit("Kitchen_Soup", new Color(0.75f, 0.70f, 0.55f), 0.7f, 0f);
            matSoupStreak = Lit("Kitchen_SoupStreak", new Color(0.95f, 0.88f, 0.70f), 0.7f, 0f);
            matDirt = Lit("Kitchen_Dirt", new Color(0.35f, 0.22f, 0.10f, 0.9f), 0.1f, 0f);
            MakeTransparent(matDirt, false);
            matBulb = Lit("Kitchen_Bulb", new Color(0.95f, 0.93f, 0.85f), 0.3f, 0f);
            matBulb.EnableKeyword("_EMISSION");
            matBulb.SetColor("_EmissionColor", Color.black);
            matBulb.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(matBulb);

        }
    }
}
