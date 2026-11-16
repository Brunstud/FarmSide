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

namespace Yunfan.EditorTools
{
    /// <summary>
    /// Builds the kitchen (furniture, props and the day-1 chore interactions) into a sandbox scene
    /// on top of the greybox shell, and saves the kitchen as a prefab.
    /// Kitchen interior: x 1.35..7.3, z -5.8..-0.1. Counters run along the north wall (z = -0.1).
    /// All positions are in house coordinates; the Kitchen root sits at the house origin.
    /// </summary>
    public static class KitchenBuilder
    {
        const string ScenePath = "Assets/Yunfan/Sandbox/Yunfan_Kitchen.unity";
        const string PrefabPath = "Assets/Yunfan/Prefabs/Kitchen.prefab";
        const string MaterialFolder = "Assets/Yunfan/Materials";
        const string Furn = "Assets/Yunfan/Models/KenneyFurniture/";
        const string Food = "Assets/Yunfan/Models/KenneyFood/";
        const string TaskGroup = "day1_kitchen";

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
        static int interactableLayer;
        static Material matMetal, matMetalDark, matRed, matWhite, matPaper, matSponge, matSpongeTop,
            matCarrot, matSoup, matSoupStreak, matDirt, matBulb, matKettle, matBlack;
        static Material psSoft, psAdd;
        static readonly StringBuilder report = new StringBuilder();

        [MenuItem("Tools/Yunfan/Build Kitchen Sandbox")]
        public static void Build()
        {
            report.Length = 0;
            EnsureFolder("Assets/Yunfan", "Prefabs");
            EnsureFolder("Assets/Yunfan", "Audio");
            EnsureFolder("Assets/Yunfan", "Textures");
            EnsureFolder("Assets/Yunfan", "Resources");
            EnsureFolder("Assets/Yunfan/Resources", "Yunfan");

            var indoor = HouseGreyboxBuilder.CreateShell(PlayerStart, out bool rig, out bool sim);
            var greyLight = GameObject.Find("Temp_Lights/Light_Kitchen");
            if (greyLight != null) Object.DestroyImmediate(greyLight);

            interactableLayer = LayerMask.NameToLayer("Interactable");
            CreateMaterials();
            PlaceholderSfx.Get("sfx_error");
            PlaceholderSfx.Get("sfx_info");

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
            BuildDishes();
            BuildLight();
            BuildUpperUnits();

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
            Furniture(g, "Table", "tableCloth", new Vector3(3.6f, 0f, -4.45f), new Vector3(0.19f, 0.23f, 0.2f));
            var chair = new Vector3(0.2f, 0.2f, 0.2f);
            Furniture(g, "Chair_N1", "chair", new Vector3(3.9f, 0f, -3.65f), chair);
            Furniture(g, "Chair_N2", "chair", new Vector3(4.55f, 0f, -3.65f), chair);
            Furniture(g, "Chair_S1", "chair", new Vector3(3.9f, 0f, -4.75f), chair, 180f);
            Furniture(g, "Chair_S2", "chair", new Vector3(4.55f, 0f, -4.75f), chair, 180f);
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
            var go = new GameObject("Tasks_Day1Kitchen");
            go.transform.SetParent(kitchen, false);
            var tracker = go.AddComponent<TaskTracker>();
            tracker.groupId = TaskGroup;
            tracker.title = "Day 1 - Kitchen";
            tracker.tasks = new List<TaskEntry>
            {
                new TaskEntry { id = "kitchen_light", label = "Turn on the light" },
                new TaskEntry { id = "make_tea", label = "Boil water, pour the tea" },
                new TaskEntry { id = "cook_soup", label = "Cook the soup" },
                new TaskEntry { id = "wash_dishes", label = "Wash the dirty plates" },
            };
            tracker.allDoneEvent = "task_done:indoor_day1";
            tracker.allDoneMessage = "All done! Go and find her outside.";

            // Task note stuck on the freezer door (the upper, fixed door of the fridge).
            var note = new GameObject("TaskNote");
            note.transform.SetParent(kitchen, false);
            note.transform.position = new Vector3(XFridge + 0.344f, 1.6f, WallZ - 0.62f - 0.03f);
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
            text.text = "<b>Day 1 - Kitchen</b>";
            var board = note.AddComponent<TaskBoard>();
            board.tracker = tracker;
            board.text = text;
            board.tickFeedback = Feedback(note.transform, "TickFeedback", Vector3.zero, "sfx_done");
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
            handle.localAxis = Vector3.up;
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
            faucet.spoutTip = tip.transform;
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
            turn.localAxis = Vector3.up;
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
            sb.heatPoint = burner.transform;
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
            var stream = Particles("PourStream", spout.transform, Vector3.zero, Quaternion.identity, psSoft, false,
                70f, 0.5f, 0.35f, 0.016f, new Color(0.7f, 0.88f, 1f, 0.8f), 1f, 2f, 0.003f);
            var pour = root.AddComponent<PourSource>();
            pour.contentId = Kettle.ColdWater;
            pour.spout = spout.transform;
            pour.tiltAngle = 55f;
            pour.streamFeedback = Loop(spout.transform, "PourLoop", Vector3.zero, "loop_pour", 0.45f, stream);

            var jet = Particles("WhistleJet", spout.transform, Vector3.zero, Quaternion.identity, psSoft, false,
                30f, 0.5f, 0.7f, 0.045f, new Color(1f, 1f, 1f, 0.5f), -0.05f, 6f, 0.004f);
            var vapour = Particles("Steam", t, new Vector3(0f, 0.16f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, false,
                6f, 1.2f, 0.12f, 0.07f, new Color(1f, 1f, 1f, 0.35f), -0.02f, 10f, 0.02f);
            var kettle = root.AddComponent<Kettle>();
            kettle.whistle = Loop(t, "WhistleLoop", new Vector3(0f, 0.12f, 0f), "loop_whistle", 0.45f, jet);
            kettle.steam = Loop(t, "SteamLoop", new Vector3(0f, 0.12f, 0f), null, 0f, vapour);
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

            var surface = new GameObject("SoupSurface");
            surface.transform.SetParent(t, false);
            surface.transform.localPosition = new Vector3(0f, 0.085f, 0f);
            var disc = Prim(PrimitiveType.Cylinder, "Soup", surface.transform, Vector3.zero, new Vector3(0.165f, 0.002f, 0.165f), matSoup, 0);
            Prim(PrimitiveType.Cube, "StreakA", surface.transform, new Vector3(0.02f, 0.003f, 0.03f), new Vector3(0.08f, 0.002f, 0.012f), matSoupStreak, 0);
            Prim(PrimitiveType.Cube, "StreakB", surface.transform, new Vector3(-0.03f, 0.003f, -0.02f), new Vector3(0.06f, 0.002f, 0.01f), matSoupStreak, 0, Quaternion.Euler(0f, 70f, 0f));

            var stirGo = new GameObject("StirZone");
            stirGo.transform.SetParent(t, false);
            stirGo.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            var stirBox = stirGo.AddComponent<BoxCollider>();
            stirBox.isTrigger = true;
            stirBox.size = new Vector3(0.17f, 0.12f, 0.17f);
            var stir = stirGo.AddComponent<ToolTarget>();
            stir.requiredTool = "spoon";
            stir.mode = ToolTarget.Mode.Rub;
            stir.rubDistanceNeeded = 1.5f;
            stir.wrongToolHint = "That is not for stirring. Use the cooking spoon.";
            stir.emptyHandHint = "Do not stir with your hand. Use the cooking spoon.";
            stir.touchInteractable = touch;
            stir.tutorialKey = "spoon_stir";
            var drops = Particles("StirDrops", t, new Vector3(0f, 0.1f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, true,
                0f, 0.4f, 0.6f, 0.012f, new Color(0.9f, 0.6f, 0.3f, 0.9f), 1f, 35f, 0.03f);
            stir.stepFeedback = Feedback(t, "StirFeedback", new Vector3(0f, 0.1f, 0f), "sfx_stir", drops, 4);
            stir.completeFeedback = Feedback(t, "SoupDoneFeedback", new Vector3(0f, 0.1f, 0f), "sfx_done");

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
            pot.soupSurface = surface.transform;
            pot.soupRenderer = disc.GetComponent<Renderer>();
            pot.splashFeedback = Feedback(t, "SplashFeedback", new Vector3(0f, 0.1f, 0f), "sfx_splash", splash, 10);
            pot.saltFeedback = Feedback(t, "SaltFeedback", new Vector3(0f, 0.1f, 0f), "sfx_ding");
            pot.steam = Loop(t, "SteamLoop", new Vector3(0f, 0.13f, 0f), null, 0f, vapour);
            pot.taskGroup = TaskGroup;
            pot.taskId = "cook_soup";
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

            var frame = new List<Collider>();
            foreach (var mf in fridge.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                frame.Add(mc);
            }
            SetStatic(fridge);

            // Two shelves inside the cavity (model cavity: z 0.2..2.5, the door's inner rack reaches z 0.9).
            float cx = XFridge + 0.344f, cz = fridge.transform.position.z + 0.38f;
            foreach (float sy in new[] { 0.62f, 1.02f })
            {
                var shelf = Prim(PrimitiveType.Cube, "Shelf", g, new Vector3(cx, sy - 0.01f, cz), new Vector3(0.58f, 0.02f, 0.32f), matWhite, 1);
                SetStatic(shelf);
                frame.Add(shelf.GetComponent<Collider>());
            }

            // Door: pivot is on the hinge edge (model-local x 0..3.76, y 0..6.17). Collider covers the slab and handle only.
            var box = door.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(1.882f, 3.083f, -0.2f);
            box.size = new Vector3(3.764f, 6.166f, 0.3f);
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
            var hd = door.gameObject.AddComponent<HingedDoor>();
            hd.frameColliders = frame.ToArray();
            hd.openFeedback = Feedback(door, "OpenFeedback", new Vector3(1.9f, 3f, 0f), "sfx_door");
            hd.closeFeedback = Feedback(door, "CloseFeedback", new Vector3(1.9f, 3f, 0f), "sfx_door");
            Tutorial(door.gameObject, "fridge_door", "Grab the fridge door and pull it open.", new Vector3(0.3f, 1.05f, -0.2f));

            // Vegetables on the upper shelf.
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
            var chop = root.AddComponent<Choppable>();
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
            var board = Root("CuttingBoard", kitchen, new Vector3(bx, y, bz), 0f);
            Visual(board, Food, "cutting-board", 0.42f, Vector3.zero, Vector3.zero, 2);
            SetStatic(board);

            // Handle towards the player (model: handle at -X, blade at +X).
            var knife = Root("Knife", kitchen, new Vector3(XB + 0.46f, y + 0.004f, bz), -90f);
            Visual(knife, Food, "cooking-knife", 0.38f, Vector3.zero, Vector3.zero, 2);
            Grabbable(knife, 0.15f);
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
            var top = Marker(salt.transform, "Holes", new Vector3(0f, 0.1f, 0f));
            top.localRotation = Quaternion.LookRotation(Vector3.up);
            var grains = Particles("SaltGrains", top, Vector3.zero, Quaternion.identity, psSoft, false,
                70f, 0.5f, 0.2f, 0.006f, Color.white, 1f, 8f, 0.01f);
            var pour = salt.AddComponent<PourSource>();
            pour.contentId = "salt";
            pour.spout = top;
            pour.tiltAngle = 100f;
            pour.streamFeedback = Loop(top, "SaltLoop", Vector3.zero, "loop_salt", 0.5f, grains);
            Tutorial(salt, "salt", "Turn the shaker upside down over the pot to add salt.", new Vector3(0f, 0.26f, 0f));

            var spoon = Root("CookingSpoon", kitchen, new Vector3(XC + 0.27f, y + 0.004f, z), -90f);
            Visual(spoon, Food, "cooking-spoon", 0.42f, Vector3.zero, Vector3.zero, 2);
            Grabbable(spoon, 0.1f);
            var tool = spoon.AddComponent<Tool>();
            tool.toolId = "spoon";
            tool.tip = Marker(spoon.transform, "Bowl", new Vector3(0.105f, 0.004f, 0f));
            Tutorial(spoon, "spoon_stir", "Hold the spoon and stir it round inside the pot.", new Vector3(0f, 0.28f, 0f));

            var cupPos = new Vector3(XC + 0.46f, y, z);
            var saucer = Root("Saucer", kitchen, cupPos, 0f);
            Visual(saucer, Food, "cup-saucer", 0.35f, Vector3.zero, Vector3.zero, 2);
            SetStatic(saucer);

            var cup = Root("TeaCup", kitchen, cupPos + Vector3.up * 0.018f, 0f);
            var empty = VisualFitHeight(cup, Food, "cup", 0.075f, 2);
            var full = VisualFitHeight(cup, Food, "cup-tea", 0.075f, 0);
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
        }

        static void BuildDishes()
        {
            float z = CounterZ + 0.3f;
            float y = SurfaceY("cabinet A", XA + 0.3f, z);
            BuildPlate("DirtyPlate_Counter", new Vector3(XA + 0.2f, y + 0.004f, z));
            BuildPlate("DirtyPlate_Table", new Vector3(4.05f, SurfaceY("table", 4.05f, -4.0f) + 0.004f, -4.0f));

            var sponge = Root("Sponge", kitchen, new Vector3(XA + 0.46f, y + 0.004f, z - 0.08f), 20f);
            Prim(PrimitiveType.Cube, "Foam", sponge.transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.10f, 0.03f, 0.065f), matSponge, 1);
            Prim(PrimitiveType.Cube, "Scourer", sponge.transform, new Vector3(0f, 0.034f, 0f), new Vector3(0.10f, 0.008f, 0.065f), matSpongeTop, 0);
            Grabbable(sponge, 0.05f);
            var tool = sponge.AddComponent<Tool>();
            tool.toolId = "sponge";
            Tutorial(sponge, "sponge", "Hold the sponge and rub it over the dirty plates until they shine.", new Vector3(0f, 0.26f, 0f));
        }

        static void BuildPlate(string name, Vector3 pos)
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
            zone.rubDistanceNeeded = 1.0f;
            zone.rubFeedbackEvery = 0.15f;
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
            zone.completeFeedback = done;

            var plate = root.AddComponent<DirtyPlate>();
            plate.scrubZone = zone;
            plate.dirt = dirt.GetComponent<Renderer>();
            plate.taskGroup = TaskGroup;
            plate.taskId = "wash_dishes";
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
            sw.lights = new[] { light };
            sw.glowRenderers = new[] { bulb.GetComponent<Renderer>() };
            sw.startOn = false;
            sw.taskGroup = TaskGroup;
            sw.taskId = "kitchen_light";
            Tutorial(button.gameObject, "poke_switch", "Push the switch with your fingertip to turn on the light.", new Vector3(0.12f, 0.2f, 0f));
        }

        // ============================================================== helpers

        static Transform Group(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(kitchen, false);
            return go.transform;
        }

        static GameObject Root(string name, Transform parent, Vector3 worldPos, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        static Transform Marker(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        /// <summary>Unpacked instance of an asset-pack model.</summary>
        static GameObject Model(string folder, string model, string name, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(folder + model + ".fbx");
            if (prefab == null)
            {
                Debug.LogError("[Kitchen] model not found: " + folder + model);
                return new GameObject(name + "_MISSING");
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Static piece of furniture placed by the minimum corner of its bounds, with mesh colliders.</summary>
        static GameObject Furniture(Transform parent, string name, string model, Vector3 minCorner, Vector3 scale, float yaw = 0f)
        {
            var go = Model(Furn, model, name, parent);
            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.position = Vector3.zero;
            var b = BoundsOf(go);
            go.transform.position = minCorner - b.min;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            SetStatic(go);
            return go;
        }

        /// <summary>colliderMode: 0 none, 1 exact mesh (static only), 2 convex mesh.</summary>
        static GameObject Visual(GameObject root, string folder, string model, float scale, Vector3 localPos, Vector3 euler, int colliderMode)
        {
            var go = Model(folder, model, "Visual_" + model, root.transform);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = Vector3.one * scale;
            AddMeshColliders(go, colliderMode);
            return go;
        }

        static GameObject VisualFitHeight(GameObject root, string folder, string model, float height, int colliderMode)
        {
            var go = Model(folder, model, "Visual_" + model, root.transform);
            go.transform.localPosition = Vector3.zero;
            float h = BoundsOf(go).size.y;
            go.transform.localScale = Vector3.one * (h > 0.0001f ? height / h : 1f);
            AddMeshColliders(go, colliderMode);
            return go;
        }

        static void AddMeshColliders(GameObject go, int colliderMode)
        {
            if (colliderMode == 0) return;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = colliderMode == 2;
            }
        }

        /// <summary>colliderMode: 0 none, 1 the primitive's own collider, 2 convex mesh of the primitive.</summary>
        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, int colliderMode, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (colliderMode != 1) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (colliderMode == 2)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                mc.convex = true;
            }
            return go;
        }

        static Rigidbody Grabbable(GameObject root, float mass)
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var grab = root.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            root.AddComponent<FastBodyGuard>(); // swept collision detection whenever the object is not held
            SetLayer(root);
            return rb;
        }

        /// <summary>
        /// Push button: poked with a fingertip along its local -Y, or selected from a distance.
        /// </summary>
        static PressButton Button(Transform parent, string name, Vector3 worldPos, Quaternion rotation, bool round, Material capMat, string sfx)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = rotation;
            GameObject cap;
            var box = go.AddComponent<BoxCollider>();
            if (round)
            {
                Prim(PrimitiveType.Cylinder, "Base", go.transform, new Vector3(0f, 0.003f, 0f), new Vector3(0.046f, 0.003f, 0.046f), matMetalDark, 0);
                cap = Prim(PrimitiveType.Cylinder, "Cap", go.transform, new Vector3(0f, 0.014f, 0f), new Vector3(0.034f, 0.008f, 0.034f), capMat, 0);
                box.center = new Vector3(0f, 0.013f, 0f);
                box.size = new Vector3(0.05f, 0.03f, 0.05f);
            }
            else
            {
                Prim(PrimitiveType.Cube, "Plate", go.transform, new Vector3(0f, 0.004f, 0f), new Vector3(0.12f, 0.008f, 0.08f), matMetal, 0);
                cap = Prim(PrimitiveType.Cube, "Cap", go.transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.07f, 0.014f, 0.045f), capMat, 0);
                box.center = new Vector3(0f, 0.013f, 0f);
                box.size = new Vector3(0.09f, 0.03f, 0.06f);
            }
            go.AddComponent<XRSimpleInteractable>();
            var filter = go.AddComponent<XRPokeFilter>();
            var so = new SerializedObject(filter);
            SetProp(so, "m_PokeCollider", p => p.objectReferenceValue = box);
            SetProp(so, "m_PokeConfiguration.m_UseConstant", p => p.boolValue = true);
            SetProp(so, "m_PokeConfiguration.m_ConstantValue.m_PokeDirection", p => p.intValue = 5); // negative Y
            SetProp(so, "m_PokeConfiguration.m_ConstantValue.m_EnablePokeAngleThreshold", p => p.boolValue = true);
            SetProp(so, "m_PokeConfiguration.m_ConstantValue.m_PokeAngleThreshold", p => p.floatValue = 60f);
            so.ApplyModifiedPropertiesWithoutUndo();

            var button = go.AddComponent<PressButton>();
            button.cap = cap.transform;
            button.feedback = Feedback(go.transform, "PressFeedback", Vector3.zero, sfx);
            return button;
        }

        static void SetProp(SerializedObject so, string path, System.Action<SerializedProperty> set)
        {
            var p = so.FindProperty(path);
            if (p == null) report.AppendLine("[Kitchen] WARNING poke filter property not found: " + path);
            else set(p);
        }

        static void Tutorial(GameObject go, string key, string message, Vector3 offset)
        {
            var t = go.AddComponent<TutorialPopup>();
            t.key = key;
            t.message = message;
            t.worldOffset = offset;
        }

        static FeedbackPlayer Feedback(Transform parent, string name, Vector3 localPos, string sfx, ParticleSystem burst = null, int count = 10)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var fb = go.AddComponent<FeedbackPlayer>();
            fb.source = Source(go);
            var clip = PlaceholderSfx.Get(sfx);
            fb.clips = clip != null ? new[] { clip } : new AudioClip[0];
            fb.particles = burst;
            fb.burstCount = count;
            return fb;
        }

        static LoopFeedback Loop(Transform parent, string name, Vector3 localPos, string sfx, float volume, params ParticleSystem[] particles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var loop = go.AddComponent<LoopFeedback>();
            if (sfx != null)
            {
                loop.source = Source(go);
                loop.source.clip = PlaceholderSfx.Get(sfx);
                loop.source.loop = true;
            }
            loop.volume = volume;
            loop.particles = particles;
            return loop;
        }

        static AudioSource Source(GameObject go)
        {
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 0.4f;
            s.maxDistance = 8f;
            return s;
        }

        /// <summary>
        /// Particle system. Burst systems idle with no emission and are fired with Emit();
        /// loop systems are started and stopped by a LoopFeedback. The cone points along local +Z.
        /// </summary>
        static ParticleSystem Particles(string name, Transform parent, Vector3 localPos, Quaternion localRot, Material mat, bool burst,
            float rate, float life, float speed, float size, Color color, float gravity, float coneAngle, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = burst;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = ps.emission;
            emission.rateOverTime = burst ? 0f : rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = radius;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>Height of the topmost collider surface below 1.4 m at a point, found by raycast.</summary>
        static float SurfaceY(string what, float x, float z)
        {
            Physics.SyncTransforms();
            if (Physics.Raycast(new Vector3(x, 1.4f, z), Vector3.down, out var hit, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                report.AppendLine("[Kitchen] surface under " + what + " (" + x.ToString("F2") + ", " + z.ToString("F2") + ") y=" + hit.point.y.ToString("F3") + " on " + hit.collider.name);
                return hit.point.y;
            }
            report.AppendLine("[Kitchen] WARNING no surface found under " + what + ", using 0.9");
            return 0.9f;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void SetStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        }

        static void SetLayer(GameObject go)
        {
            if (interactableLayer < 0) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = interactableLayer;
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
                AssetDatabase.CreateFolder(parent, child);
        }

        // ------------------------------------------------------------ materials

        static void CreateMaterials()
        {
            matMetal = Lit("Kitchen_Metal", new Color(0.72f, 0.74f, 0.76f), 0.6f, 0.8f);
            matMetalDark = Lit("Kitchen_MetalDark", new Color(0.25f, 0.26f, 0.28f), 0.5f, 0.6f);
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

            var tex = SoftParticleTexture();
            psSoft = ParticleMaterial("Particle_Soft", tex, false);
            psAdd = ParticleMaterial("Particle_Additive", tex, true);

            // Background of hint panels, loaded by name at runtime.
            string path = PlaceholderSfx.ResourceFolder + "/PanelBackground.mat";
            var panel = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (panel == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                panel = new Material(shader);
                AssetDatabase.CreateAsset(panel, path);
            }
            var c = new Color(0.07f, 0.09f, 0.13f, 0.88f);
            panel.color = c;
            if (panel.HasProperty("_BaseColor")) panel.SetColor("_BaseColor", c);
            MakeTransparent(panel, false);
        }

        static Material Lit(string name, Color color, float smoothness, float metallic)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material ParticleMaterial(string name, Texture2D tex, bool additive)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null)
                {
                    report.AppendLine("[Kitchen] WARNING URP particle shader not found, using Sprites/Default");
                    shader = Shader.Find("Sprites/Default");
                }
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            MakeTransparent(mat, additive);
            return mat;
        }

        static void MakeTransparent(Material m, bool additive)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
        }

        static Texture2D SoftParticleTexture()
        {
            const string path = "Assets/Yunfan/Textures/SoftParticle.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
