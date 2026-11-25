using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Yunfan.EditorTools.BuildKit;

namespace Yunfan.EditorTools
{
    public static class LivingRoomBuilder
    {
        const string ScenePath = "Assets/Yunfan/Sandbox/Yunfan_LivingRoom.unity";
        const string PrefabPath = "Assets/Yunfan/Prefabs/LivingRoom.prefab";
        const string PortraitTexture = "Assets/Yunfan/Textures/Portrait.jpg";
        static readonly string[] OtherRooms = { "Assets/Yunfan/Prefabs/Kitchen.prefab", "Assets/Yunfan/Prefabs/Bedroom.prefab" };
        const string DayGroup = "day2";
        const string ChoreGroup = "day1";   // the list in the bedroom drawer
        const string ClueGroup = "clues";

        // Room interior: x -7.3..1.15, z -5.8..-0.1. Front door at x 0 (south), kitchen door at z -3 (east),
        // hallway door at x -0.3 (north).
        const float WestX = -7.3f, EastX = 1.15f, SouthZ = -5.8f, NorthZ = -0.1f;
        const float FireZ = -2.95f;         // fireplace centre on the west wall
        const float MantelY = 1.21f;
        const float MantelX = -6.83f;       // items stand on the strip in front of the chimney breast
        static readonly Vector3 PlayerStart = new Vector3(-2f, 0f, -3.2f);

        // Eyes on the portrait canvas: metres from its centre (x towards the viewer's left) and eye width.
        // Listed in pairs, the viewer's left eye of each face first.
        // Measured on the painting (1101 x 1200 px shown 0.862 x 0.94 m): the mother, then the child.
        static readonly Vector3[] PortraitEyes =
        {
            new Vector3(0.036f, 0.250f, 0.031f), new Vector3(-0.018f, 0.251f, 0.031f),
            new Vector3(0.236f, 0.092f, 0.028f), new Vector3(0.178f, 0.091f, 0.028f),
        };

        static Transform living;
        static Transform noteTarget;
        static Material matBrick, matStone, matSoot, matIron, matLog, matWood, matWoodDark, matBrass, matPaper, matRed, matWhite,
            matWax, matMatchbox, matStriker, matMatchHead, matStraw, matDust, matFog, matGlass, matCloth, matCan, matBottle,
            matBulb, matCanvas, matEyeWhite, matPupil, matMirror;
        static Material[] bookMats;

        [MenuItem("Tools/Yunfan/Build Living Room Sandbox")]
        public static void Build()
        {
            Begin("[Living]");
            CreateMaterials();

            var indoor = HouseGreyboxBuilder.CreateShell(PlayerStart, out bool rig, out bool sim);
            foreach (var n in new[] { "Light_Living_West", "Light_Living_East", "Light_Kitchen", "Light_Bedroom" })
            {
                var l = GameObject.Find("Temp_Lights/" + n);
                if (l != null) Object.DestroyImmediate(l);
            }
            int rooms = 0;
            foreach (var path in OtherRooms)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { Debug.LogError("[Living] room prefab not found: " + path); continue; }
                ((GameObject)PrefabUtility.InstantiatePrefab(prefab, indoor.scene)).transform.SetParent(indoor.transform, false);
                rooms++;
            }

            living = new GameObject("LivingRoom").transform;
            living.SetParent(indoor.transform, false);

            BuildFurniture();
            BuildFireplace();
            Physics.SyncTransforms();
            BuildMantel();
            BuildPortrait();
            BuildSweeping();
            BuildWindow();
            BuildPlant();
            BuildRadio();
            BuildBookshelf();
            BuildClock();
            BuildTasksAndLight();

            Finish(living.gameObject);
            PrefabUtility.SaveAsPrefabAssetAndConnect(living.gameObject, PrefabPath, InteractionMode.AutomatedAction);

            // Stands in for Main's clock and the outdoor part.
            var clockGo = new GameObject("Sandbox_Clock");
            var clock = clockGo.AddComponent<GameClock>();
            clock.hour = 7f;
            var rules = clockGo.AddComponent<TimeRules>();
            rules.rules = new[]
            {
                new TimeRules.Rule { eventId = "task_done:indoor_day1", jump = true, toHour = 20f, blendSeconds = 2f },
                new TimeRules.Rule { eventId = "task_done:sleep_day1", jump = true, toHour = 7f, blendSeconds = 2f },
                new TimeRules.Rule { eventId = "task_done:indoor_day2", jump = true, toHour = 20f, blendSeconds = 2f },
            };

            var scene = indoor.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Living] scene saved=" + saved + " path=" + ScenePath + " prefab=" + PrefabPath
                      + "\n[Living] XR Origin placed=" + rig + " at " + PlayerStart + ", simulator placed=" + sim + ", other rooms placed=" + rooms
                      + "\n[Living] grabbables=" + living.GetComponentsInChildren<XRGrabInteractable>(true).Length
                      + " simple interactables=" + living.GetComponentsInChildren<XRSimpleInteractable>(true).Length
                      + " tutorials=" + living.GetComponentsInChildren<TutorialPopup>(true).Length
                      + " colliders=" + living.GetComponentsInChildren<Collider>(true).Length
                      + " renderers=" + living.GetComponentsInChildren<Renderer>(true).Length
                      + "\n" + report);
        }

        // ------------------------------------------------------------ furniture

        static void BuildFurniture()
        {
            var g = Group("Furniture");
            // seating around the fireplace; the low bookcase behind the sofa is cover at night
            FurnitureSized(g, "Rug", "rugRectangle", new Vector3(-6.35f, 0f, -4.0f), new Vector3(1.9f, 0f, 2.1f));
            // the table is left out of the NavMesh so the NPC can reach the front of the sofa
            NavIgnore(FurnitureSized(g, "CoffeeTable", "tableCoffee", new Vector3(-5.6f, 0f, -3.5f), new Vector3(0.6f, 0.42f, 1.1f)), true);
            Prop(FurnitureSized(g, "Sofa_Fireplace", "loungeSofa", new Vector3(-4.4f, 0f, -4.0f), new Vector3(2.1f, 0.85f, 0.9f), 90f));
            FurnitureSized(g, "LowBookcase", "bookcaseOpenLow", new Vector3(-3.45f, 0f, -3.9f), new Vector3(1.9f, 0.9f, 0.35f), -90f);

            FurnitureSized(g, "Armchair", "loungeChair", new Vector3(-7.25f, 0f, -0.95f), new Vector3(0.8f, 0.85f, 0.8f));
            FurnitureSized(g, "RadioStand", "sideTableDrawers", new Vector3(-7.27f, 0f, -1.75f), new Vector3(0.45f, 0.75f, 0.45f));
            FurnitureSized(g, "FloorLamp", "lampRoundFloor", new Vector3(-4.5f, 0f, -0.45f), new Vector3(0.3f, 1.6f, 0.3f));
            FurnitureSized(g, "WindowTable", "table", new Vector3(-5.85f, 0f, -5.75f), new Vector3(0.9f, 0.75f, 0.5f));

            FurnitureSized(g, "TvCabinet", "cabinetTelevision", new Vector3(0.7f, 0f, -5.3f), new Vector3(1.2f, 0.55f, 0.43f), 90f);
            FurnitureSized(g, "Bench", "bench", new Vector3(0.7f, 0f, -1.9f), new Vector3(1.2f, 0.85f, 0.4f), 90f);
            FurnitureSized(g, "CoatRack", "coatRackStanding", new Vector3(0.8f, 0f, -5.72f), new Vector3(0.3f, 1.7f, 0.3f));
            FurnitureSized(g, "Doormat", "rugDoormat", new Vector3(-0.45f, 0f, -5.6f), new Vector3(0.9f, 0f, 0.5f));

            Physics.SyncTransforms();
            float y = SurfaceY("tv cabinet", 0.9f, -4.7f);
            FurnitureSized(g, "Television", "televisionVintage", new Vector3(0.74f, y, -5.0f), new Vector3(0.6f, 0f, 0.33f), 90f);
            y = SurfaceY("low bookcase", -3.28f, -2.5f);
            FurnitureSized(g, "SmallPlant", "plantSmall1", new Vector3(-3.38f, y, -2.6f), new Vector3(0.2f, 0f, 0.2f));
            y = SurfaceY("coffee table", -5.3f, -3.1f);
            NavIgnore(FurnitureSized(g, "TableBooks", "books", new Vector3(-5.45f, y, -3.2f), new Vector3(0.28f, 0f, 0.2f)), true);

            // two cups kept out on the low bookcase behind the sofa, with her note
            y = SurfaceY("cup shelf", -3.28f, -3.4f);
            foreach (float z in new[] { -3.55f, -3.35f })
            {
                var china = Root("China", g, new Vector3(-3.28f, y, z), 0f);
                Visual(china, Food, "cup-saucer", 0.35f, Vector3.zero, Vector3.zero, 0).name = "Saucer";
                VisualFitHeight(china, Food, "cup", 0.075f, 0).name = "Bowl";
                china.transform.Find("Bowl").localPosition = new Vector3(0f, 0.018f, 0f);
                SetStatic(china);
            }
            Note(g, "Note_SecondCup", new Vector3(-3.26f, y + 0.002f, -3.12f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.22f, 0.07f), 0.075f,
                "Please leave the second cup out. I like having one ready. \u2014 Kuri",
                new Color(0.97f, 0.94f, 0.82f), new Color(0.15f, 0.10f, 0.08f), false);

            // a cushion mended many times, on the armchair
            float sy = SurfaceY("armchair seat", -6.85f, -0.7f);
            var cushion = Root("Cushion_Patched", g, new Vector3(-6.85f, sy, -0.68f), 12f);
            var ct = cushion.transform;
            Prim(PrimitiveType.Cube, "Pad", ct, new Vector3(0f, 0.035f, 0f), new Vector3(0.38f, 0.07f, 0.36f), Lit("Living_CushionOld", new Color(0.62f, 0.44f, 0.42f), 0.05f, 0f), 0);
            var patchA = Lit("Living_CushionPatchA", new Color(0.42f, 0.52f, 0.60f), 0.05f, 0f);
            var patchB = Lit("Living_CushionPatchB", new Color(0.72f, 0.66f, 0.48f), 0.05f, 0f);
            Prim(PrimitiveType.Cube, "Patch", ct, new Vector3(-0.08f, 0.071f, 0.06f), new Vector3(0.11f, 0.002f, 0.09f), patchA, 0, Quaternion.Euler(0f, 14f, 0f));
            Prim(PrimitiveType.Cube, "Patch", ct, new Vector3(0.09f, 0.071f, -0.07f), new Vector3(0.09f, 0.002f, 0.12f), patchB, 0, Quaternion.Euler(0f, -9f, 0f));
            Prim(PrimitiveType.Cube, "Patch", ct, new Vector3(0.1f, 0.071f, 0.1f), new Vector3(0.07f, 0.002f, 0.06f), patchA, 0, Quaternion.Euler(0f, 30f, 0f));
            foreach (float s in new[] { -0.03f, 0f, 0.03f })
                Prim(PrimitiveType.Cube, "Stitch", ct, new Vector3(-0.08f + s, 0.0725f, 0.108f), new Vector3(0.004f, 0.001f, 0.016f), matIron, 0);
        }

        // ------------------------------------------------------------ fireplace

        static void BuildFireplace()
        {
            var g = Group("Fireplace");
            var s = new GameObject("Structure").transform;
            s.SetParent(g, false);
            Block(s, "Hearth", new Vector3(WestX, 0f, FireZ - 0.9f), new Vector3(-6.5f, 0.06f, FireZ + 0.9f), matStone);
            Block(s, "PierL", new Vector3(WestX, 0.06f, FireZ - 0.8f), new Vector3(-6.8f, 1.15f, FireZ - 0.5f), matBrick);
            Block(s, "PierR", new Vector3(WestX, 0.06f, FireZ + 0.5f), new Vector3(-6.8f, 1.15f, FireZ + 0.8f), matBrick);
            Block(s, "FireBack", new Vector3(WestX, 0.06f, FireZ - 0.5f), new Vector3(-7.2f, 0.9f, FireZ + 0.5f), matSoot);
            Block(s, "Lintel", new Vector3(WestX, 0.9f, FireZ - 0.5f), new Vector3(-6.8f, 1.15f, FireZ + 0.5f), matBrick);
            Block(s, "Mantel", new Vector3(WestX, 1.15f, FireZ - 0.9f), new Vector3(-6.7f, MantelY, FireZ + 0.9f), matWoodDark);
            Block(s, "ChimneyBreast", new Vector3(WestX, MantelY, FireZ - 0.65f), new Vector3(-6.95f, 3.2f, FireZ + 0.65f), matBrick);
            Block(s, "Grate", new Vector3(-7.15f, 0.2f, FireZ - 0.35f), new Vector3(-6.85f, 0.23f, FireZ + 0.35f), matIron);
            foreach (float dx in new[] { -0.08f, 0.06f })
                Prim(PrimitiveType.Cylinder, "Log", s, new Vector3(-7.0f + dx, 0.28f, FireZ), new Vector3(0.1f, 0.3f, 0.1f), matLog, 0, Quaternion.Euler(90f, 0f, 0f));
            Prim(PrimitiveType.Cylinder, "Log", s, new Vector3(-7.0f, 0.36f, FireZ), new Vector3(0.09f, 0.26f, 0.09f), matLog, 0, Quaternion.Euler(90f, 12f, 0f));
            SetStatic(s.gameObject);

            var fire = new GameObject("Fire");
            fire.transform.SetParent(g, false);
            fire.transform.position = new Vector3(-7.0f, 0.32f, FireZ);
            var zone = fire.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0.1f, 0.15f, 0f);
            zone.size = new Vector3(0.6f, 0.7f, 0.95f);

            var flames = Particles("Flames", fire.transform, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), psAdd, false,
                50f, 0.7f, 0.7f, 0.22f, new Color(1f, 0.5f, 0.12f, 0.8f), -0.15f, 10f, 0.2f);
            var loop = Loop(fire.transform, "FireLoop", Vector3.zero, "loop_flame", 0.8f, flames);
            loop.glow = Glow(fire.transform, "FireGlow", new Vector3(0.2f, 0.3f, 0f), 5f);
            loop.glowIntensity = 3f;
            var sparks = Particles("Embers", fire.transform, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), psAdd, false,
                6f, 1.2f, 0.25f, 0.03f, new Color(1f, 0.3f, 0.05f, 0.9f), -0.05f, 20f, 0.2f);
            var embers = Loop(fire.transform, "EmberLoop", Vector3.zero, "loop_embers", 0.6f, sparks);
            embers.glow = Glow(fire.transform, "EmberGlow", new Vector3(0.1f, 0.1f, 0f), 1.5f);
            embers.glowIntensity = 0.8f;

            var f = fire.AddComponent<Flammable>();
            f.flame = loop;
            f.embers = embers;
            f.igniteFeedback = Feedback(fire.transform, "IgniteFeedback", Vector3.zero, "sfx_ignite");
            f.burnDownAfter = 120f;
            f.burnDownHint = "The fire is dying down. Light it again with a match.";
            f.taskGroup = DayGroup;
            f.taskId = "light_fire";
            Tutorial(fire, "fireplace", "Touch the logs with a burning match to light the fire.", new Vector3(0.5f, 0.75f, 0f));
            fire.GetComponent<TutorialPopup>().distance = 2.5f;
        }

        static Light Glow(Transform parent, string name, Vector3 localPos, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.6f, 0.25f);
            glow.range = range;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            return glow;
        }

        // --------------------------------------------- matchbox, candles, note

        static void BuildMantel()
        {
            // The box is long along Z; its striker strip faces the room (+X).
            var box = Root("MatchBox", living, new Vector3(MantelX, MantelY, FireZ - 0.42f), 0f);
            Prim(PrimitiveType.Cube, "Sleeve", box.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.07f, 0.04f, 0.11f), matMatchbox, 0);
            Prim(PrimitiveType.Cube, "StrikerStrip", box.transform, new Vector3(0.0355f, 0.02f, 0f), new Vector3(0.002f, 0.03f, 0.1f), matStriker, 0);
            var body = box.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.025f, 0f);
            body.size = new Vector3(0.09f, 0.06f, 0.13f);
            var simple = box.AddComponent<XRSimpleInteractable>();
            simple.colliders.Add(body);     // keeps the striker trigger out of the grab colliders

            var striker = new GameObject("Striker");
            striker.transform.SetParent(box.transform, false);
            striker.transform.localPosition = new Vector3(0.075f, 0.03f, 0f);
            var strike = striker.AddComponent<BoxCollider>();
            strike.isTrigger = true;
            strike.size = new Vector3(0.07f, 0.1f, 0.13f);

            var match = Root("Match", box.transform, Vector3.zero, 0f);
            match.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            Prim(PrimitiveType.Cube, "Stick", match.transform, Vector3.zero, new Vector3(0.006f, 0.006f, 0.1f), matWood, 0);
            var head = Prim(PrimitiveType.Sphere, "Head", match.transform, new Vector3(0f, 0f, 0.05f), Vector3.one * 0.014f, matMatchHead, 0);
            var stick = match.AddComponent<BoxCollider>();
            stick.size = new Vector3(0.014f, 0.014f, 0.115f);
            Grabbable(match, 0.02f);
            GripPose(match, new Vector3(0f, 0f, -0.035f), Vector3.zero);      // held by the tail, head forward
            var tiny = Particles("Flame", head.transform, Vector3.zero, Quaternion.identity, psAdd, false,
                25f, 0.25f, 0.12f, 0.03f, new Color(1f, 0.6f, 0.15f, 0.9f), -0.2f, 6f, 0.003f);
            tiny.transform.localScale = Vector3.one / 0.014f;
            var m = match.AddComponent<Match>();
            m.head = head.transform;
            m.flame = Loop(match.transform, "FlameLoop", new Vector3(0f, 0f, 0.05f), "loop_flame", 0.25f, tiny);
            m.flame.glow = Glow(match.transform, "MatchGlow", new Vector3(0f, 0.02f, 0.05f), 1.2f);
            m.flame.glowIntensity = 0.8f;
            m.strikeFeedback = Feedback(match.transform, "StrikeFeedback", new Vector3(0f, 0f, 0.05f), "sfx_strike");
            match.SetActive(false);

            var mb = box.AddComponent<MatchBox>();
            mb.matchTemplate = match;
            mb.feedback = Feedback(box.transform, "TakeFeedback", Vector3.zero, "sfx_click");
            Tutorial(box, "matchbox", "Grab the matchbox to pull out a match, then strike the match down the rough side of the box.", new Vector3(0.1f, 0.28f, 0f), true);

            Candle("Candle_A", "candle_lit:candle_1", new Vector3(MantelX, MantelY, FireZ - 0.15f));
            Candle("Candle_B", "candle_lit:candle_2", new Vector3(MantelX, MantelY, FireZ + 0.5f));

            // Written backwards, leaning on the chimney breast. Only the hand mirror makes sense of it.
            var note = new GameObject("MirrorNote");
            note.transform.SetParent(living, false);
            note.transform.position = new Vector3(-6.925f, MantelY + 0.085f, FireZ + 0.2f);
            note.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, -0.22f, 0f));
            Prim(PrimitiveType.Quad, "Paper", note.transform, Vector3.zero, new Vector3(0.22f, 0.16f, 1f), matPaper, 0);
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(note.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            textGo.transform.localScale = new Vector3(-1f, 1f, 1f);
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.2f, 0.14f);
            text.fontSize = 0.22f;
            text.fontStyle = FontStyles.Italic;
            text.color = new Color(0.15f, 0.10f, 0.08f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = "Third shelf,\nthe red book.";
            noteTarget = note.transform;
        }

        static void Candle(string name, string signal, Vector3 pos)
        {
            var c = Root(name, living, pos, 0f);
            Prim(PrimitiveType.Cylinder, "Holder", c.transform, new Vector3(0f, 0.004f, 0f), new Vector3(0.075f, 0.004f, 0.075f), matBrass, 0);
            Prim(PrimitiveType.Cylinder, "Wax", c.transform, new Vector3(0f, 0.078f, 0f), new Vector3(0.028f, 0.07f, 0.028f), matWax, 1);
            Prim(PrimitiveType.Cylinder, "WickStub", c.transform, new Vector3(0f, 0.153f, 0f), new Vector3(0.003f, 0.006f, 0.003f), matIron, 0);

            var wick = new GameObject("Wick");
            wick.transform.SetParent(c.transform, false);
            wick.transform.localPosition = new Vector3(0f, 0.165f, 0f);
            var zone = wick.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = 0.07f;
            var flame = Particles("Flame", wick.transform, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), psAdd, false,
                20f, 0.3f, 0.1f, 0.035f, new Color(1f, 0.7f, 0.25f, 0.9f), -0.1f, 4f, 0.003f);
            var f = wick.AddComponent<Flammable>();
            f.flame = Loop(wick.transform, "FlameLoop", Vector3.zero, null, 0f, flame);
            f.flame.glow = Glow(wick.transform, "CandleGlow", new Vector3(0f, 0.03f, 0.05f), 2f);
            f.flame.glowIntensity = 1.2f;
            f.igniteFeedback = Feedback(wick.transform, "IgniteFeedback", Vector3.zero, "sfx_ignite");
            f.taskGroup = DayGroup;
            f.taskId = "light_candle";
            f.litSignal = signal;
            f.daily = true;
        }

        // ------------------------------------------------------------- portrait

        static void BuildPortrait()
        {
            // On the chimney breast, facing the room. Local +Z points out of the canvas.
            var p = new GameObject("Portrait");
            p.transform.SetParent(living, false);
            p.transform.position = new Vector3(-6.948f, 2.0f, FireZ);
            p.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Prim(PrimitiveType.Cube, "Frame", p.transform, new Vector3(0f, 0f, 0.012f), new Vector3(0.96f, 1.04f, 0.024f), matWoodDark, 0);
            var canvas = Prim(PrimitiveType.Quad, "Canvas", p.transform, new Vector3(0f, 0f, 0.026f), new Vector3(0.862f, 0.94f, 1f), matCanvas, 0, Quaternion.Euler(0f, 180f, 0f));

            var pupils = new List<Transform>();
            var brows = new List<Transform>();
            var tilt = new List<float>();
            for (int i = 0; i < PortraitEyes.Length; i++)
            {
                float w = PortraitEyes[i].z;
                var eye = Marker(p.transform, "Eye_" + i, new Vector3(PortraitEyes[i].x, PortraitEyes[i].y, 0.028f));
                Prim(PrimitiveType.Sphere, "White", eye, Vector3.zero, new Vector3(w, w * 0.6f, 0.002f), matEyeWhite, 0);
                pupils.Add(Prim(PrimitiveType.Sphere, "Pupil", eye, new Vector3(0f, 0f, 0.002f), new Vector3(w * 0.45f, w * 0.45f, 0.002f), matPupil, 0).transform);
                brows.Add(Prim(PrimitiveType.Cube, "Brow", eye, new Vector3(0f, w * 0.55f, 0.003f), new Vector3(w * 1.3f, w * 0.14f, 0.002f), matPupil, 0).transform);
                tilt.Add(i % 2 == 0 ? 25f : -25f);  // inner ends come down
            }
            var portrait = p.AddComponent<Portrait>();
            portrait.pupils = pupils.ToArray();
            portrait.pupilRange = PortraitEyes[0].z * 0.25f;
            portrait.brows = brows.ToArray();
            portrait.browTilt = tilt.ToArray();
            portrait.browDrop = PortraitEyes[0].z * 0.15f;
            portrait.picture = canvas.GetComponent<Renderer>();
            portrait.moodEvents = new[] { "task_done:clue_mirror_note", "task_done:clues_all", "task_done:safe_opened" };
        }

        // ------------------------------------------- broom, dust, hand mirror

        static void BuildSweeping()
        {
            // Leans on the south wall between two pegs.
            var broom = Root("Broom", living, new Vector3(-1.35f, 0.005f, SouthZ + 0.15f), 0f);
            broom.transform.rotation = Quaternion.Euler(-5f, 0f, 0f);
            var t = broom.transform;
            Prim(PrimitiveType.Cube, "Bristles", t, new Vector3(0f, 0.07f, 0f), new Vector3(0.30f, 0.14f, 0.05f), matStraw, 1);
            Prim(PrimitiveType.Cube, "HeadBar", t, new Vector3(0f, 0.155f, 0f), new Vector3(0.32f, 0.03f, 0.06f), matWoodDark, 1);
            Prim(PrimitiveType.Cylinder, "Handle", t, new Vector3(0f, 0.79f, 0f), new Vector3(0.028f, 0.62f, 0.028f), matWood, 1);
            Grabbable(broom, 0.5f);
            GripPose(broom, new Vector3(0f, 0.95f, 0f), new Vector3(30f, 0f, 0f));    // bristles forward and down
            var tool = broom.AddComponent<Tool>();
            tool.toolId = "broom";
            tool.tip = Marker(t, "BristleTip", new Vector3(0f, 0.02f, 0f));
            Tutorial(broom, "broom", "Hold the broom and sweep it back and forth over the dust piles.", new Vector3(0f, 1.5f, 0.1f));
            broom.GetComponent<TutorialPopup>().distance = 2.5f;
            var pegs = Group("BroomPegs");
            foreach (float side in new[] { -0.04f, 0.04f })
                Block(pegs, "Peg", new Vector3(-1.35f + side - 0.008f, 1.2f, SouthZ), new Vector3(-1.35f + side + 0.008f, 1.22f, SouthZ + 0.08f), matIron);
            SetStatic(pegs.gameObject);

            // Reversed-note reader, hidden under the dust at the end of the sofa.
            var mirror = Root("HandMirror", living, new Vector3(-3.95f, 0.025f, -4.28f), 0f);
            mirror.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);    // glass up
            var mt = mirror.transform;
            Prim(PrimitiveType.Cube, "Frame", mt, new Vector3(0f, 0f, -0.006f), new Vector3(0.14f, 0.18f, 0.012f), matBrass, 1);
            Prim(PrimitiveType.Cylinder, "Handle", mt, new Vector3(0f, -0.15f, -0.006f), new Vector3(0.022f, 0.06f, 0.022f), matBrass, 1);
            var glass = Prim(PrimitiveType.Quad, "Glass", mt, new Vector3(0f, 0f, 0.001f), new Vector3(0.12f, 0.16f, 1f), matMirror, 0, Quaternion.Euler(0f, 180f, 0f));
            Grabbable(mirror, 0.2f);
            GripPose(mirror, new Vector3(0f, -0.15f, -0.006f), new Vector3(0f, 180f, 0f));    // glass towards the player
            var hm = mirror.AddComponent<HandMirror>();
            hm.glass = glass.GetComponent<Renderer>();
            hm.glassHeight = 0.16f;
            hm.note = noteTarget;
            hm.taskGroup = ClueGroup;
            hm.taskId = "clue_mirror_note";
            hm.foundMessage = "In the mirror it reads: \"Third shelf, the red book.\" You found a clue.";
            hm.foundFeedback = Feedback(mt, "FoundFeedback", Vector3.zero, "sfx_ding");
            Tutorial(mirror, "hand_mirror", "A hand mirror. Hold it so you can see backwards writing in the glass.", new Vector3(0f, 0.3f, 0f));
            mirror.GetComponent<TutorialPopup>().distance = 2.5f;

            // putting the mirror on the mantel
            var shelf = new GameObject("MirrorSpot");
            shelf.transform.SetParent(living, false);
            shelf.transform.position = new Vector3(-6.825f, MantelY + 0.15f, FireZ);
            var shelfBox = shelf.AddComponent<BoxCollider>();
            shelfBox.isTrigger = true;
            shelfBox.size = new Vector3(0.25f, 0.3f, 1.8f);
            var spot = shelf.AddComponent<PlaceSpot>();
            spot.item = mirror.GetComponent<Rigidbody>();
            spot.signal = "item_placed:hand_mirror@fireplace";
            spot.taskGroup = "";
            spot.taskId = "";
            Prop(mirror);
            mirror.SetActive(false);

            Dust("Dust_Clock", new Vector3(-2.0f, 0f, -1.3f), null);
            Dust("Dust_Door", new Vector3(-2.2f, 0f, -4.7f), null);
            Dust("Dust_Sofa", new Vector3(-3.95f, 0f, -4.28f), mirror);
        }

        static void Dust(string name, Vector3 pos, GameObject reveal)
        {
            var root = Root(name, living, pos, 0f);
            var mound = Prim(PrimitiveType.Sphere, "Mound", root.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.5f, 0.05f, 0.5f), matDust, 0);

            var zoneGo = new GameObject("SweepZone");
            zoneGo.transform.SetParent(root.transform, false);
            zoneGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.6f, 0.3f, 0.6f);
            var zone = zoneGo.AddComponent<ToolTarget>();
            zone.requiredTool = "broom";
            zone.mode = ToolTarget.Mode.Rub;
            zone.rubDistance = 2f;
            zone.wrongToolHint = "That won't sweep it up. Use the broom.";
            zone.tutorialKey = "broom";
            var puff = Particles("Puff", root.transform, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(-90f, 0f, 0f), psSoft, true,
                0f, 0.9f, 0.5f, 0.09f, new Color(0.7f, 0.66f, 0.6f, 0.5f), -0.02f, 45f, 0.15f);
            zone.stepFeedback = Feedback(root.transform, "SweepFeedback", new Vector3(0f, 0.05f, 0f), "sfx_sweep", puff, 5);
            zone.doneFeedback = Feedback(root.transform, "CleanFeedback", new Vector3(0f, 0.05f, 0f), "sfx_sparkle");

            var c = root.AddComponent<Cleanable>();
            c.scrubZone = zone;
            c.dirt = mound.GetComponent<Renderer>();
            c.taskGroup = ChoreGroup;
            c.taskId = "sweep_dust";
            c.daily = true;
            c.reveal = reveal;
            c.revealSignal = "item_found:hand_mirror";
            c.revealMessage = "Something was lying under the dust...";
        }

        // --------------------------------------------- window, spray, cloth

        static void BuildWindow()
        {
            float wx = HouseGreyboxBuilder.WindowX, w = HouseGreyboxBuilder.WindowW;
            float y0 = HouseGreyboxBuilder.WindowSill, y1 = HouseGreyboxBuilder.WindowTop, cy = (y0 + y1) * 0.5f;
            float x0 = wx - w * 0.5f, x1 = wx + w * 0.5f;
            var g = Group("Window");
            var f = new GameObject("Frame").transform;
            f.SetParent(g, false);
            Block(f, "Sill", new Vector3(x0 - 0.05f, y0 - 0.03f, SouthZ - 0.2f), new Vector3(x1 + 0.05f, y0 + 0.02f, SouthZ + 0.06f), matWood);
            Block(f, "Top", new Vector3(x0, y1 - 0.05f, SouthZ - 0.2f), new Vector3(x1, y1, SouthZ), matWood);
            Block(f, "Left", new Vector3(x0, y0, SouthZ - 0.2f), new Vector3(x0 + 0.05f, y1, SouthZ), matWood);
            Block(f, "Right", new Vector3(x1 - 0.05f, y0, SouthZ - 0.2f), new Vector3(x1, y1, SouthZ), matWood);
            Block(f, "BarV", new Vector3(wx - 0.015f, y0, SouthZ - 0.12f), new Vector3(wx + 0.015f, y1, SouthZ - 0.08f), matWood, false);
            Block(f, "BarH", new Vector3(x0, cy - 0.015f, SouthZ - 0.12f), new Vector3(x1, cy + 0.015f, SouthZ - 0.08f), matWood, false);
            Block(f, "Glass", new Vector3(x0, y0, SouthZ - 0.105f), new Vector3(x1, y1, SouthZ - 0.095f), matGlass);
            SetStatic(f.gameObject);

            var pane = Root("FoggyPane", g, new Vector3(wx, cy, SouthZ - 0.06f), 0f);
            var fog = Prim(PrimitiveType.Quad, "Fog", pane.transform, Vector3.zero, new Vector3(w - 0.1f, y1 - y0 - 0.07f, 1f), matFog, 0, Quaternion.Euler(0f, 180f, 0f));
            var zoneGo = new GameObject("WipeZone");
            zoneGo.transform.SetParent(pane.transform, false);
            zoneGo.transform.localPosition = new Vector3(0f, 0f, 0.13f);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(w, y1 - y0, 0.3f);
            var zone = zoneGo.AddComponent<ToolTarget>();
            zone.requiredTool = "cloth";
            zone.mode = ToolTarget.Mode.Rub;
            zone.rubDistance = 2.5f;
            zone.locked = true;
            zone.lockedHint = "The glass is dry. Spray it with the bottle first.";
            zone.wrongToolHint = "That won't clean the glass. Use the cloth.";
            zone.tutorialKey = "cloth";
            var drops = Particles("Drops", pane.transform, new Vector3(0f, 0f, 0.05f), Quaternion.identity, psSoft, true,
                0f, 0.5f, 0.3f, 0.015f, new Color(0.8f, 0.92f, 1f, 0.8f), 1f, 30f, 0.03f);
            zone.stepFeedback = Feedback(pane.transform, "WipeFeedback", Vector3.zero, "sfx_scrub", drops, 3);
            var sparkle = Particles("Sparkle", pane.transform, new Vector3(0f, 0f, 0.05f), Quaternion.identity, psAdd, true,
                0f, 0.7f, 0.6f, 0.03f, new Color(1f, 0.95f, 0.6f, 1f), 0f, 60f, 0.1f);
            zone.doneFeedback = Feedback(pane.transform, "CleanFeedback", Vector3.zero, "sfx_sparkle", sparkle, 24);
            var c = pane.AddComponent<Cleanable>();
            c.scrubZone = zone;
            c.dirt = fog.GetComponent<Renderer>();
            c.taskGroup = ChoreGroup;
            c.taskId = "clean_window";
            c.wetMessage = "The glass is wet. Now wipe it with the cloth.";

            // cleaning things on the table beside the window
            float y = SurfaceY("window table", -5.4f, -5.5f);
            var bottle = Root("SprayBottle", living, new Vector3(-5.68f, y + 0.004f, -5.5f), 90f);
            var bt = bottle.transform;
            Prim(PrimitiveType.Cylinder, "Body", bt, new Vector3(0f, 0.06f, 0f), new Vector3(0.07f, 0.06f, 0.07f), matBottle, 2);
            Prim(PrimitiveType.Cylinder, "Neck", bt, new Vector3(0f, 0.14f, 0f), new Vector3(0.03f, 0.02f, 0.03f), matWhite, 0);
            Prim(PrimitiveType.Cube, "Head", bt, new Vector3(0f, 0.175f, 0.015f), new Vector3(0.035f, 0.035f, 0.08f), matWhite, 1);
            Prim(PrimitiveType.Cube, "Trigger", bt, new Vector3(0f, 0.14f, 0.035f), new Vector3(0.012f, 0.04f, 0.012f), matRed, 0);
            Grabbable(bottle, 0.3f);
            GripPose(bottle, new Vector3(0f, 0.12f, 0f), Vector3.zero);       // nozzle along the pointing direction
            var nozzle = Marker(bt, "Nozzle", new Vector3(0f, 0.175f, 0.06f));
            var mist = Particles("Mist", nozzle, Vector3.zero, Quaternion.identity, psSoft, true,
                0f, 0.4f, 2.2f, 0.04f, new Color(0.85f, 0.95f, 1f, 0.6f), 0.2f, 14f, 0.005f);
            var spray = bottle.AddComponent<SprayBottle>();
            spray.nozzle = nozzle;
            spray.spray = Feedback(nozzle, "SprayFeedback", Vector3.zero, "sfx_spray", mist, 18);
            Tutorial(bottle, "spray", "Hold the bottle, point it at the window and pull the trigger to spray.", new Vector3(0f, 0.3f, 0f));

            var cloth = Root("Cloth", living, new Vector3(-5.4f, y + 0.004f, -5.5f), 15f);
            Prim(PrimitiveType.Cube, "Rag", cloth.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.16f, 0.02f, 0.12f), matCloth, 1);
            Grabbable(cloth, 0.05f);
            cloth.AddComponent<Tool>().toolId = "cloth";
            Tutorial(cloth, "cloth", "Once the glass is wet, rub the cloth over it until it is clear.", new Vector3(0f, 0.25f, 0f));

            var can = Root("WateringCan", living, new Vector3(-5.12f, y + 0.004f, -5.5f), 180f);
            var ct = can.transform;
            Prim(PrimitiveType.Cylinder, "Body", ct, new Vector3(0f, 0.08f, 0f), new Vector3(0.13f, 0.08f, 0.13f), matCan, 2);
            Prim(PrimitiveType.Cylinder, "Spout", ct, new Vector3(0.115f, 0.115f, 0f), new Vector3(0.022f, 0.075f, 0.022f), matCan, 0, Quaternion.Euler(0f, 0f, -50f));
            Prim(PrimitiveType.Cube, "Handle", ct, new Vector3(-0.085f, 0.1f, 0f), new Vector3(0.015f, 0.13f, 0.03f), matCan, 1);
            var spout = Marker(ct, "SpoutTip", new Vector3(0.175f, 0.165f, 0f));
            spout.localRotation = Quaternion.LookRotation(new Vector3(1f, 0.5f, 0f));
            Grabbable(can, 0.5f);
            GripPose(can, new Vector3(-0.085f, 0.1f, 0f), new Vector3(0f, 90f, 0f));  // by the handle, spout forward
            var stream = Particles("PourStream", spout, Vector3.zero, Quaternion.identity, psSoft, false,
                70f, 0.6f, 0.35f, 0.016f, new Color(0.7f, 0.88f, 1f, 0.8f), 1f, 3f, 0.004f);
            var pour = can.AddComponent<PourSource>();
            pour.contentId = "water";
            pour.spout = spout;
            pour.tiltAngle = 45f;
            pour.stream = Loop(spout, "PourLoop", Vector3.zero, "loop_pour", 0.45f, stream);
            Tutorial(can, "watering_can", "Tilt the watering can over the big plant in the corner.", new Vector3(0f, 0.32f, 0f));
        }

        // ---------------------------------------------------------------- plant

        static void BuildPlant()
        {
            var model = FurnitureSized(living, "PottedPlant", "pottedPlant", new Vector3(-7.2f, 0f, -5.7f), new Vector3(0.5f, 1.2f, 0.5f));
            foreach (var tr in model.GetComponentsInChildren<Transform>()) tr.gameObject.isStatic = false;  // the leaves change shape
            Transform leaves = null;
            foreach (var tr in model.GetComponentsInChildren<Transform>())
                if (tr.name == "plant") leaves = tr;
            if (leaves == null)
            {
                Debug.LogError("[Living] pottedPlant has no child 'plant'");
                leaves = model.transform;
            }
            foreach (var mc in leaves.GetComponents<MeshCollider>()) Object.DestroyImmediate(mc);
            var b = BoundsOf(model);
            report.AppendLine("[Living] potted plant bounds " + b.min.ToString("F2") + " .. " + b.max.ToString("F2"));

            var soil = new GameObject("Soil");
            soil.transform.SetParent(living, false);
            soil.transform.position = new Vector3(b.center.x, Mathf.Max(0.3f, b.max.y - 0.4f), b.center.z);
            var receiver = soil.AddComponent<PourReceiver>();
            receiver.radius = 0.32f;
            var falling = Particles("FallingLeaves", soil.transform, new Vector3(0f, 0.3f, 0f), Quaternion.Euler(90f, 0f, 0f), psSoft, false,
                1.5f, 1.6f, 0.15f, 0.04f, new Color(0.55f, 0.42f, 0.18f, 1f), 0.15f, 25f, 0.2f);
            var plant = soil.AddComponent<Plant>();
            plant.leaves = leaves;
            plant.dropLeaves = Loop(soil.transform, "WiltLoop", Vector3.zero, null, 0f, falling);
            plant.doneFeedback = Feedback(soil.transform, "WateredFeedback", Vector3.zero, "sfx_done");
            plant.taskGroup = ChoreGroup;
            plant.taskId = "water_houseplant";
        }

        // ---------------------------------------------------------------- radio

        static void BuildRadio()
        {
            var g = Group("Radio");
            float top = SurfaceY("radio stand", -7.05f, -1.52f);
            // model front faces -Z; turned to face the room (+X)
            var model = FurnitureSized(g, "RadioBody", "radio", new Vector3(-7.18f, top, -1.7f), new Vector3(0.34f, 0f, 0.17f), -90f);
            var b = BoundsOf(model);
            Physics.SyncTransforms();
            report.AppendLine("[Living] radio bounds " + b.min.ToString("F2") + " .. " + b.max.ToString("F2"));

            var radio = model.AddComponent<Radio>();
            radio.speaker = Source(model);
            radio.speaker.volume = 0.5f;
            radio.stations = new[] { PlaceholderSfx.Get("radio_tune_a"), PlaceholderSfx.Get("radio_tune_b"), PlaceholderSfx.Get("radio_static") };
            radio.eerieStation = 2;
            float pz = b.center.z + 0.09f, tz = b.center.z - 0.09f;
            radio.power = Button(g, "PowerButton", new Vector3(b.center.x, SurfaceY("radio top", b.center.x, pz, b.max.y + 0.3f), pz), Quaternion.identity, true, matRed, "sfx_click");
            radio.tune = Button(g, "TuneButton", new Vector3(b.center.x, SurfaceY("radio top", b.center.x, tz, b.max.y + 0.3f), tz), Quaternion.identity, true, matWhite, "sfx_click");
            radio.dial = Prim(PrimitiveType.Sphere, "DialLight", g, new Vector3(b.max.x + 0.002f, b.max.y - 0.03f, b.center.z), Vector3.one * 0.018f, matBulb, 0).GetComponent<Renderer>();
            radio.taskGroup = DayGroup;
            radio.taskId = "tune_radio";
            Prop(g.gameObject);
            Tutorial(radio.power.gameObject, "radio", "Push the red button to switch the radio on. The white one changes the station.", new Vector3(0.15f, 0.3f, 0f));
        }

        // ------------------------------------------------- bookshelf and secret

        static void BuildBookshelf()
        {
            // Built from boxes so the base can hide a compartment. Front faces -Z, back on the north wall.
            var g = Group("Bookshelf");
            const float x0 = -6.2f, x1 = -4.6f, zf = -0.5f, zb = NorthZ - 0.01f, mid = -5.4f;
            float[] rows = { 0.9f, 1.3f, 1.7f };
            var body = new GameObject("Body").transform;
            body.SetParent(g, false);
            Block(body, "Plinth", new Vector3(x0, 0f, zf), new Vector3(x1, 0.05f, zb), matWoodDark);
            Block(body, "SideL", new Vector3(x0, 0.05f, zf), new Vector3(x0 + 0.03f, 2.1f, zb), matWood);
            Block(body, "SideR", new Vector3(x1 - 0.03f, 0.05f, zf), new Vector3(x1, 2.1f, zb), matWood);
            Block(body, "Back", new Vector3(x0 + 0.03f, 0.05f, zb - 0.02f), new Vector3(x1 - 0.03f, 2.1f, zb), matWood);
            Block(body, "Top", new Vector3(x0 - 0.02f, 2.1f, zf - 0.02f), new Vector3(x1 + 0.02f, 2.13f, zb), matWoodDark);
            foreach (float y in rows)
                Block(body, "Shelf", new Vector3(x0 + 0.03f, y - 0.03f, zf), new Vector3(x1 - 0.03f, y, zb - 0.02f), matWood);
            // base: fixed panels, with the sliding one on the upper right
            Block(body, "LowerPanel", new Vector3(x0 + 0.03f, 0.05f, zf), new Vector3(x1 - 0.03f, 0.45f, zf + 0.02f), matWoodDark);
            Block(body, "UpperPanelL", new Vector3(x0 + 0.03f, 0.45f, zf), new Vector3(mid, 0.87f, zf + 0.02f), matWoodDark);
            Block(body, "CompartmentFloor", new Vector3(x0 + 0.03f, 0.43f, zf + 0.02f), new Vector3(x1 - 0.03f, 0.45f, zb - 0.02f), matWood);
            Block(body, "CompartmentWall", new Vector3(mid - 0.02f, 0.45f, zf + 0.02f), new Vector3(mid, 0.87f, zb - 0.02f), matWood);
            Block(body, "Seam", new Vector3(x0 + 0.03f, 0.445f, zf - 0.002f), new Vector3(x1 - 0.03f, 0.455f, zf), matWood, false);

            // books: plain boxes, one collider per row
            var rng = new System.Random(417);
            const float redX = -4.95f;
            for (int r = 0; r < rows.Length; r++)
            {
                bool secretRow = r == 2;
                float x = x0 + 0.05f;
                while (x < x1 - 0.1f)
                {
                    float w = 0.03f + (float)rng.NextDouble() * 0.03f;
                    float h = 0.2f + (float)rng.NextDouble() * 0.1f;
                    float d = 0.16f + (float)rng.NextDouble() * 0.05f;
                    // leave the slot for the red book, with a little room to tip it
                    if (secretRow && x + w > redX - 0.035f && x < redX + 0.035f) { x = redX + 0.035f; continue; }
                    var mat = bookMats[rng.Next(bookMats.Length)];
                    Block(body, "Book", new Vector3(x, rows[r], zf + 0.03f), new Vector3(x + w, rows[r] + h, zf + 0.03f + d), mat, false);
                    x += w + 0.002f;
                }
                if (secretRow)
                {
                    RowCollider(body, x0 + 0.05f, redX - 0.035f, rows[r], zf);
                    RowCollider(body, redX + 0.035f, x1 - 0.05f, rows[r], zf);
                }
                else RowCollider(body, x0 + 0.05f, x1 - 0.05f, rows[r], zf);
            }
            SetStatic(body.gameObject);

            // the red book tips out towards the room around its bottom edge
            var book = Root("RedBook", g, new Vector3(redX, rows[2], zf + 0.12f), 0f);
            Prim(PrimitiveType.Cube, "Cover", book.transform, new Vector3(0f, 0.13f, 0f), new Vector3(0.045f, 0.26f, 0.18f), matRed, 0);
            var bc = book.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.13f, 0f);
            bc.size = new Vector3(0.05f, 0.26f, 0.18f);
            book.AddComponent<XRSimpleInteractable>();
            var turn = book.AddComponent<TurnHandle>();
            turn.mode = TurnHandle.Mode.Lever;
            turn.axis = Vector3.left;
            turn.minAngle = 0f;
            turn.maxAngle = 40f;
            turn.onThreshold = 0.6f;
            turn.toggleFeedback = Feedback(book.transform, "ClickFeedback", Vector3.zero, "sfx_click");

            var panel = Block(g, "SecretPanel", new Vector3(mid, 0.45f, zf - 0.022f), new Vector3(x1 - 0.03f, 0.87f, zf - 0.002f), matWoodDark);
            panel.isStatic = false;
            var secret = panel.AddComponent<SecretPanel>();
            secret.book = turn;
            secret.slide = new Vector3(-(x1 - 0.03f - mid), 0f, 0f);
            secret.lockedHint = "Just an old book.";
            secret.openMessage = "Something slid open at the bottom of the bookshelf...";
            var slideFeedback = new GameObject("SlideFeedback");
            slideFeedback.transform.SetParent(g, false);
            slideFeedback.transform.position = new Vector3((mid + x1) * 0.5f, 0.66f, zf);
            secret.openFeedback = Feedback(slideFeedback.transform, "Sound", Vector3.zero, "sfx_slide");

            // clue 3
            var diary = Root("Diary", living, new Vector3(-5.0f, 0.455f, -0.3f), 20f);
            Prim(PrimitiveType.Cube, "Cover", diary.transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.14f, 0.03f, 0.2f), matLog, 1);
            Prim(PrimitiveType.Cube, "Pages", diary.transform, new Vector3(0.004f, 0.015f, 0f), new Vector3(0.136f, 0.022f, 0.19f), matPaper, 0);
            var label = new GameObject("Text");
            label.transform.SetParent(diary.transform, false);
            label.transform.localPosition = new Vector3(0f, 0.0305f, 0f);
            label.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var text = label.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.13f, 0.19f);
            text.fontSize = 0.11f;
            text.fontStyle = FontStyles.Italic;
            text.color = new Color(0.93f, 0.88f, 0.75f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = "The key is hidden in the box that sings.";
            Grabbable(diary, 0.3f);
            var found = diary.AddComponent<GrabReport>();
            found.taskGroup = ClueGroup;
            found.taskId = "clue_diary";
            found.message = "An old diary: \"The key is hidden in the box that sings.\" You found a clue.";
            found.feedback = Feedback(diary.transform, "FoundFeedback", Vector3.zero, "sfx_ding");
        }

        static void RowCollider(Transform parent, float xa, float xb, float y, float zf)
        {
            var go = new GameObject("BookRow");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((xa + xb) * 0.5f, y + 0.12f, zf + 0.13f);
            go.AddComponent<BoxCollider>().size = new Vector3(xb - xa, 0.24f, 0.2f);
        }

        // ---------------------------------------------------------------- clock

        static void BuildClock()
        {
            var g = Group("WallClock");
            const float cx = -3.3f, zf = -0.5f, zb = NorthZ - 0.01f;
            var body = new GameObject("Body").transform;
            body.SetParent(g, false);
            Block(body, "Base", new Vector3(cx - 0.3f, 0f, zf), new Vector3(cx + 0.3f, 0.5f, zb), matWoodDark);
            Block(body, "TrunkBack", new Vector3(cx - 0.25f, 0.5f, zb - 0.06f), new Vector3(cx + 0.25f, 1.6f, zb), matWood, false);
            Block(body, "TrunkL", new Vector3(cx - 0.25f, 0.5f, zf + 0.05f), new Vector3(cx - 0.22f, 1.6f, zb), matWoodDark, false);
            Block(body, "TrunkR", new Vector3(cx + 0.22f, 0.5f, zf + 0.05f), new Vector3(cx + 0.25f, 1.6f, zb), matWoodDark, false);
            Block(body, "Head", new Vector3(cx - 0.32f, 1.6f, zf), new Vector3(cx + 0.32f, 2.15f, zb), matWoodDark);
            Prim(PrimitiveType.Cylinder, "Face", body, new Vector3(cx, 1.88f, zf - 0.004f), new Vector3(0.42f, 0.004f, 0.42f), matWhite, 0, Quaternion.Euler(90f, 0f, 0f));
            // hands turn on pivots at the centre of the face
            var hour = Marker(g, "HourHand", new Vector3(cx, 1.88f, zf - 0.01f));
            Prim(PrimitiveType.Cube, "Bar", hour, new Vector3(0f, 0.045f, 0f), new Vector3(0.016f, 0.1f, 0.004f), matIron, 0);
            var minute = Marker(g, "MinuteHand", new Vector3(cx, 1.88f, zf - 0.015f));
            Prim(PrimitiveType.Cube, "Bar", minute, new Vector3(0f, 0.075f, 0f), new Vector3(0.01f, 0.16f, 0.004f), matIron, 0);
            var trunk = new GameObject("TrunkCollider");
            trunk.transform.SetParent(body, false);
            trunk.transform.position = new Vector3(cx, 1.05f, (zf + 0.05f + zb) * 0.5f);
            trunk.AddComponent<BoxCollider>().size = new Vector3(0.5f, 1.1f, zb - zf - 0.05f);
            SetStatic(body.gameObject);

            var pendulum = Marker(g, "Pendulum", new Vector3(cx, 1.58f, zf + 0.2f));
            Prim(PrimitiveType.Cube, "Rod", pendulum, new Vector3(0f, -0.4f, 0f), new Vector3(0.012f, 0.8f, 0.012f), matBrass, 0);
            Prim(PrimitiveType.Cylinder, "Bob", pendulum, new Vector3(0f, -0.8f, 0f), new Vector3(0.15f, 0.01f, 0.15f), matBrass, 0, Quaternion.Euler(90f, 0f, 0f));

            var clock = g.gameObject.AddComponent<ClockChime>();
            clock.pendulum = pendulum;
            clock.hourHand = hour;
            clock.minuteHand = minute;
            Prop(g.gameObject);
            var bell = Marker(g, "Bell", new Vector3(cx, 1.88f, zf));
            clock.chime = Feedback(bell, "ChimeFeedback", Vector3.zero, "sfx_chime");
            clock.chime.source.maxDistance = 16f;
        }

        // ------------------------------------------------------- tasks, light

        static void BuildTasksAndLight()
        {
            var note = new GameObject("TaskNote");
            note.transform.SetParent(living, false);
            note.transform.position = new Vector3(-1.75f, 1.5f, NorthZ - 0.004f);
            Prim(PrimitiveType.Quad, "Paper", note.transform, Vector3.zero, new Vector3(0.36f, 0.42f, 1f), matPaper, 0);
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(note.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.003f);
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.32f, 0.38f);
            text.fontSize = 0.2f;
            text.color = new Color(0.12f, 0.10f, 0.08f);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = "<b>Day 2 - Evening</b>";
            var tracker = note.AddComponent<TaskTracker>();
            tracker.groupId = DayGroup;
            tracker.title = "Day 2 - Evening";
            tracker.tasks = new List<TaskEntry>
            {
                new TaskEntry { id = "light_candle", label = "Light a candle on the mantel" },
                new TaskEntry { id = "light_fire", label = "Light the fireplace" },
                new TaskEntry { id = "tune_radio", label = "Put the radio on" },
            };
            tracker.allDoneEvent = "task_done:indoor_day2";
            tracker.allDoneMessage = "All done. Sit with her by the fire.";
            tracker.board = text;
            tracker.tick = Feedback(note.transform, "TickFeedback", Vector3.zero, "sfx_done");

            var g = Group("Lighting");
            var lamp = new Vector3(-3.4f, 2.6f, -2.95f);
            Prim(PrimitiveType.Cylinder, "Cord", g, new Vector3(lamp.x, 2.9f, lamp.z), new Vector3(0.012f, 0.3f, 0.012f), matIron, 0);
            var bulb = Prim(PrimitiveType.Sphere, "Bulb", g, lamp, Vector3.one * 0.14f, matBulb, 0);
            var lightGo = new GameObject("LivingLight");
            lightGo.transform.SetParent(g, false);
            lightGo.transform.position = lamp + Vector3.down * 0.12f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 13f;
            light.intensity = 9f;
            light.color = new Color(1f, 0.93f, 0.8f);
            light.shadows = LightShadows.None;

            // north wall, west of the hallway door; faces -Z
            var button = Button(g, "LightSwitch", new Vector3(-1.2f, 1.25f, NorthZ), Quaternion.FromToRotation(Vector3.up, Vector3.back), false, matWhite, "sfx_switch");
            var sw = button.gameObject.AddComponent<LightSwitch>();
            sw.lamp = light;
            sw.bulb = bulb.GetComponent<Renderer>();
            sw.startOn = true;
            sw.taskId = "";
        }

        // ============================================================== helpers

        static Transform Group(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(living, false);
            return go.transform;
        }

        static void CreateMaterials()
        {
            matBrick = Lit("Living_Brick", new Color(0.52f, 0.27f, 0.20f), 0.1f, 0f);
            matStone = Lit("Living_Stone", new Color(0.45f, 0.44f, 0.42f), 0.2f, 0f);
            matSoot = Lit("Living_Soot", new Color(0.10f, 0.09f, 0.09f), 0.05f, 0f);
            matIron = Lit("Living_Iron", new Color(0.13f, 0.13f, 0.14f), 0.4f, 0.6f);
            matLog = Lit("Living_Log", new Color(0.30f, 0.19f, 0.11f), 0.1f, 0f);
            matWood = Lit("Living_Wood", new Color(0.55f, 0.38f, 0.24f), 0.3f, 0f);
            matWoodDark = Lit("Living_WoodDark", new Color(0.30f, 0.19f, 0.12f), 0.3f, 0f);
            matBrass = Lit("Living_Brass", new Color(0.80f, 0.65f, 0.30f), 0.7f, 0.9f);
            matPaper = Lit("Living_Paper", new Color(0.97f, 0.94f, 0.82f), 0.05f, 0f);
            matRed = Lit("Living_Red", new Color(0.78f, 0.10f, 0.08f), 0.4f, 0f);
            matWhite = Lit("Living_White", new Color(0.92f, 0.92f, 0.90f), 0.4f, 0f);
            matWax = Lit("Living_Wax", new Color(0.95f, 0.92f, 0.80f), 0.5f, 0f);
            matMatchbox = Lit("Living_Matchbox", new Color(0.85f, 0.65f, 0.15f), 0.2f, 0f);
            matStriker = Lit("Living_Striker", new Color(0.25f, 0.12f, 0.10f), 0.05f, 0f);
            matMatchHead = Lit("Living_MatchHead", new Color(0.70f, 0.12f, 0.10f), 0.2f, 0f);
            matStraw = Lit("Living_Straw", new Color(0.80f, 0.68f, 0.35f), 0.1f, 0f);
            matCloth = Lit("Living_Cloth", new Color(0.45f, 0.65f, 0.85f), 0.05f, 0f);
            matCan = Lit("Living_Can", new Color(0.30f, 0.50f, 0.38f), 0.5f, 0.4f);
            matBottle = Lit("Living_Bottle", new Color(0.35f, 0.60f, 0.90f), 0.6f, 0f);
            matEyeWhite = Lit("Living_EyeWhite", new Color(0.95f, 0.94f, 0.90f), 0.6f, 0f);
            matPupil = Lit("Living_Pupil", new Color(0.06f, 0.04f, 0.03f), 0.7f, 0f);
            matDust = Lit("Living_Dust", new Color(0.50f, 0.47f, 0.43f, 0.95f), 0.02f, 0f);
            MakeTransparent(matDust, false);
            matFog = Lit("Living_Fog", new Color(0.88f, 0.90f, 0.92f, 0.85f), 0.1f, 0f);
            MakeTransparent(matFog, false);
            matGlass = Lit("Living_Glass", new Color(0.75f, 0.88f, 0.95f, 0.12f), 0.95f, 0f);
            MakeTransparent(matGlass, false);
            matBulb = Lit("Living_Bulb", new Color(0.95f, 0.93f, 0.85f), 0.3f, 0f);
            matBulb.EnableKeyword("_EMISSION");
            matBulb.SetColor("_EmissionColor", Color.black);
            matBulb.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(matBulb);

            // the painting, if one has been put in the project; otherwise a dark blank canvas
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(PortraitTexture);
            matCanvas = Unlit("Living_Canvas", picture != null ? Color.white : new Color(0.20f, 0.17f, 0.15f), picture);
            matMirror = Unlit("Living_Mirror", new Color(0.75f, 0.80f, 0.85f), null);
            report.AppendLine("[Living] portrait texture found=" + (picture != null));

            var colors = new[]
            {
                new Color(0.25f, 0.33f, 0.24f), new Color(0.22f, 0.27f, 0.40f), new Color(0.42f, 0.30f, 0.18f),
                new Color(0.55f, 0.50f, 0.38f), new Color(0.20f, 0.20f, 0.22f), new Color(0.38f, 0.26f, 0.36f),
            };
            bookMats = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++) bookMats[i] = Lit("Living_Book" + i, colors[i], 0.2f, 0f);
        }
    }
}
