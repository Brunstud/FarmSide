using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Yunfan.EditorTools.BuildKit;

namespace Yunfan.EditorTools
{
    // Builds the study and (through CellarBuilder) the cellar, and the sandbox scene for both.
    public static class StudyBuilder
    {
        const string ScenePath = "Assets/Yunfan/Sandbox/Yunfan_Study.unity";
        const string PrefabPath = "Assets/Yunfan/Prefabs/Study.prefab";
        static readonly string[] OtherRooms =
        {
            "Assets/Yunfan/Prefabs/Kitchen.prefab", "Assets/Yunfan/Prefabs/Bedroom.prefab", "Assets/Yunfan/Prefabs/LivingRoom.prefab",
        };
        public const string EscapeGroup = "escape";
        const string SafeCode = "4172";

        // Room interior: x 2.7..7.3, z 0.1..5.8. Door in the west wall, z 4.6..5.8, onto the stair landing.
        // Hidden door to the kitchen in the south wall, x 6.1..7.3.
        const float WestX = 2.7f, EastX = 7.3f, SouthZ = 0.1f, NorthZ = 5.8f;
        const float PanelX = 6.9f;                              // face of the panelling that holds the safe
        const float SafeZ0 = 2.95f, SafeZ1 = 3.45f, SafeY0 = 1.2f, SafeY1 = 1.7f;
        static readonly Vector3 PlayerStart = new Vector3(0.5f, 0f, 4.2f);     // hallway, by the landing

        static Transform study;
        static Transform smallPrint;
        static readonly List<Light> revealLights = new List<Light>();
        internal static Material matWood, matWoodDark, matPanel, matPaper, matBrass, matSteel, matRed, matWhite, matLedger, matTorch,
            matUv, matLampLens, matLens, matCanvas, matPhoto, matCabinet, matDoor, matPlank, matSoot, matBulbOff, matBulbOn, matGlassTube;
        static Material[] bookMats;

        [MenuItem("Tools/Yunfan/Build Study and Cellar Sandbox")]
        public static void Build()
        {
            Begin("[Study]");
            CreateMaterials();
            revealLights.Clear();

            var indoor = HouseGreyboxBuilder.CreateShell(PlayerStart, out bool rig, out bool sim);
            foreach (var n in new[] { "Light_Living_West", "Light_Living_East", "Light_Kitchen", "Light_Bedroom", "Light_Study", "Light_Cellar" })
            {
                var l = GameObject.Find("Temp_Lights/" + n);
                if (l != null) Object.DestroyImmediate(l);
            }
            int rooms = 0;
            foreach (var path in OtherRooms)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { Debug.LogError("[Study] room prefab not found: " + path); continue; }
                ((GameObject)PrefabUtility.InstantiatePrefab(prefab, indoor.scene)).transform.SetParent(indoor.transform, false);
                rooms++;
            }

            study = new GameObject("Study").transform;
            study.SetParent(indoor.transform, false);

            BuildFurniture();
            BuildDoor();
            BuildDesk();
            BuildSafeWall();
            Physics.SyncTransforms();
            BuildDeskItems();
            var secretDoor = BuildBookcases();
            BuildKeepsakes(secretDoor.transform);
            BuildReveal(secretDoor);

            Finish(study.gameObject);
            PrefabUtility.SaveAsPrefabAssetAndConnect(study.gameObject, PrefabPath, InteractionMode.AutomatedAction);
            var cellar = CellarBuilder.Build(indoor.transform);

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

            Debug.Log("[Study] scene saved=" + saved + " path=" + ScenePath + " prefab=" + PrefabPath
                      + "\n[Study] XR Origin placed=" + rig + " at " + PlayerStart + ", simulator placed=" + sim + ", other rooms placed=" + rooms
                      + "\n[Study] study: " + Count(study) + "\n[Study] cellar: " + Count(cellar)
                      + "\n" + report);
        }

        static string Count(Transform root)
        {
            return "grabbables=" + root.GetComponentsInChildren<XRGrabInteractable>(true).Length
                   + " simple interactables=" + root.GetComponentsInChildren<XRSimpleInteractable>(true).Length
                   + " tutorials=" + root.GetComponentsInChildren<TutorialPopup>(true).Length
                   + " colliders=" + root.GetComponentsInChildren<Collider>(true).Length
                   + " joints=" + root.GetComponentsInChildren<Joint>(true).Length
                   + " lights=" + root.GetComponentsInChildren<Light>(true).Length;
        }

        // ------------------------------------------------------------ furniture

        static void BuildFurniture()
        {
            var g = Group(study, "Furniture");
            FurnitureSized(g, "Rug", "rugRectangle", new Vector3(3.6f, 0f, 1.9f), new Vector3(2.4f, 0f, 1.7f));
            FurnitureSized(g, "Armchair", "loungeChair", new Vector3(2.75f, 0f, 0.5f), new Vector3(0.8f, 0.85f, 0.8f), 90f);
            FurnitureSized(g, "SideTable", "sideTable", new Vector3(2.75f, 0f, 1.45f), new Vector3(0.5f, 0.55f, 0.45f));
            FurnitureSized(g, "DeskChair", "chairDesk", new Vector3(4.1f, 0f, 4.4f), new Vector3(0.5f, 0.9f, 0.5f), 180f);
        }

        // ----------------------------------------------------------- study door

        static void BuildDoor()
        {
            // Hinged on the north jamb, near the landing face of the wall. Locked until the key is in
            // and the handle is pushed down.
            const float width = 1.1f, height = 2.06f, edge = -width + 0.1f;
            var door = Root("StudyDoor", study, new Vector3(WestX - 0.18f, 0.015f, NorthZ - 0.04f), 0f);
            var t = door.transform;
            var leaf = Prim(PrimitiveType.Cube, "Leaf", t, new Vector3(0f, height * 0.5f, -width * 0.5f), new Vector3(0.04f, height, width), matDoor, 1);
            Prim(PrimitiveType.Sphere, "KnobInside", t, new Vector3(0.045f, 1.0f, edge), Vector3.one * 0.055f, matBrass, 0);
            Prim(PrimitiveType.Cube, "LockPlate", t, new Vector3(-0.022f, 0.93f, edge), new Vector3(0.004f, 0.26f, 0.05f), matSteel, 0);
            Prim(PrimitiveType.Cube, "KeyholeMark", t, new Vector3(-0.025f, 0.86f, edge), new Vector3(0.002f, 0.022f, 0.008f), matSoot, 0);

            // lever handle on the landing side, pushed down around the door's normal
            var handle = new GameObject("Handle");
            handle.transform.SetParent(t, false);
            handle.transform.localPosition = new Vector3(-0.024f, 1.0f, edge);
            Prim(PrimitiveType.Cylinder, "Spindle", handle.transform, new Vector3(-0.015f, 0f, 0f), new Vector3(0.02f, 0.015f, 0.02f), matBrass, 0, Quaternion.Euler(0f, 0f, 90f));
            Prim(PrimitiveType.Cube, "Bar", handle.transform, new Vector3(-0.03f, 0f, 0.06f), new Vector3(0.015f, 0.02f, 0.13f), matBrass, 0);
            var hc = handle.AddComponent<BoxCollider>();
            hc.center = new Vector3(-0.03f, 0f, 0.055f);
            hc.size = new Vector3(0.05f, 0.05f, 0.15f);
            handle.AddComponent<XRSimpleInteractable>();
            var turn = handle.AddComponent<TurnHandle>();
            turn.mode = TurnHandle.Mode.Lever;
            turn.axis = Vector3.right;
            turn.minAngle = 0f;
            turn.maxAngle = 45f;
            turn.onThreshold = 0.6f;
            turn.toggleFeedback = Feedback(handle.transform, "ClickFeedback", Vector3.zero, "sfx_click");

            var keyhole = new GameObject("Keyhole");
            keyhole.transform.SetParent(t, false);
            keyhole.transform.localPosition = new Vector3(-0.06f, 0.86f, edge);
            var zone = keyhole.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = 0.07f;
            var placed = new GameObject("KeyInLock");
            placed.transform.SetParent(t, false);
            placed.transform.localPosition = new Vector3(-0.03f, 0.86f, edge);
            Prim(PrimitiveType.Cube, "Shaft", placed.transform, new Vector3(-0.012f, 0f, 0f), new Vector3(0.03f, 0.006f, 0.006f), matBrass, 0);
            Prim(PrimitiveType.Cylinder, "Bow", placed.transform, new Vector3(-0.04f, 0f, 0f), new Vector3(0.03f, 0.003f, 0.03f), matBrass, 0, Quaternion.Euler(90f, 0f, 0f));
            placed.SetActive(false);

            // Frame strips that close the gaps around the leaf. No colliders: the leaf needs the
            // room to turn, the strips only block the view.
            var frame = Group(study, "DoorFrame");
            float wx0 = WestX - 0.2f, dz0 = NorthZ - 1.2f;
            Block(frame, "HingeSide", new Vector3(wx0, 0f, NorthZ - 0.045f), new Vector3(WestX, 2.1f, NorthZ), matWoodDark, false);
            Block(frame, "LatchSide", new Vector3(wx0, 0f, dz0), new Vector3(WestX, 2.1f, dz0 + 0.052f), matWoodDark, false);
            Block(frame, "Head", new Vector3(wx0, 2.078f, dz0), new Vector3(WestX, 2.1f, NorthZ), matWoodDark, false);
            SetStatic(frame.gameObject);

            var rb = HingedDoor(door, Vector3.zero, Vector3.up, -100f, 100f, 12f, true, leaf.GetComponent<Collider>());

            var keyLock = keyhole.AddComponent<KeyLock>();
            keyLock.requiredTool = "study_key";
            keyLock.placed = placed;
            keyLock.handle = turn;
            keyLock.door = rb;
            keyLock.push = Vector3.right * 3f;       // swings into the study
            keyLock.pushAt = Marker(t, "PushPoint", new Vector3(0f, 1.0f, -width + 0.05f));
            keyLock.switchOn = new GameObject[0];
            keyLock.switchOff = new GameObject[0];
            keyLock.missingHint = "The door is locked. Maybe the key is hidden somewhere.";
            keyLock.insertedMessage = "The key fits. Now push the handle down.";
            keyLock.openMessage = "The study door is open.";
            keyLock.taskGroup = "";
            keyLock.taskId = "";
            keyLock.openEvent = "anomaly:study_opened";
            keyLock.tamperEvent = "door_tamper:study_door";
            // she lets herself in even while it's locked for the player
            door.AddComponent<NPCDoorSensor>();
            var knock = door.AddComponent<DoorKnock>();
            knock.centre = new Vector3(0f, height * 0.5f, -width * 0.5f);
            knock.size = new Vector3(0.16f, height, width);
            knock.knock = Feedback(t, "KnockFeedback", new Vector3(0f, 1.2f, -width * 0.5f), "sfx_knock");
            Prop(door);
            keyLock.insertFeedback = Feedback(keyhole.transform, "KeyFeedback", Vector3.zero, "sfx_click");
            keyLock.openFeedback = Feedback(keyhole.transform, "UnlockFeedback", Vector3.zero, "sfx_unlock");
            Tutorial(keyhole, "study_lock", "Locked. Touch the keyhole with the key, then push the handle down.", new Vector3(-0.25f, 0.35f, 0f));
        }

        // ----------------------------------------------------------------- desk

        static void BuildDesk()
        {
            // Built from boxes so the drawer has a real cavity. Front faces -Z, back on the north wall.
            var g = Group(study, "Desk");
            const float x0 = 4.0f, x1 = 5.4f, zf = 5.13f, zb = NorthZ - 0.02f, mid = 4.75f;
            var body = new GameObject("Body").transform;
            body.SetParent(g, false);
            Block(body, "SideL", new Vector3(x0, 0f, zf), new Vector3(x0 + 0.03f, 0.77f, zb), matWood);
            Block(body, "SideR", new Vector3(x1 - 0.03f, 0f, zf), new Vector3(x1, 0.77f, zb), matWood);
            Block(body, "Partition", new Vector3(mid - 0.03f, 0f, zf), new Vector3(mid, 0.77f, zb), matWood);
            Block(body, "Top", new Vector3(x0 - 0.02f, 0.77f, zf - 0.02f), new Vector3(x1 + 0.02f, 0.80f, zb), matWoodDark);
            Block(body, "Back", new Vector3(x0 + 0.03f, 0.3f, zb - 0.02f), new Vector3(x1 - 0.03f, 0.77f, zb), matWood);
            Block(body, "Apron", new Vector3(x0 + 0.03f, 0.64f, zf), new Vector3(mid - 0.03f, 0.77f, zf + 0.02f), matWood);
            Block(body, "Divider", new Vector3(mid, 0.55f, zf), new Vector3(x1 - 0.03f, 0.57f, zb - 0.02f), matWood);
            Block(body, "LowerFront", new Vector3(mid, 0.05f, zf), new Vector3(x1 - 0.03f, 0.55f, zf + 0.02f), matWood);
            Prim(PrimitiveType.Sphere, "Knob", body, new Vector3((mid + x1) * 0.5f, 0.3f, zf - 0.015f), Vector3.one * 0.035f, matBrass, 0);
            SetStatic(body.gameObject);

            // the working drawer: slides out along -Z on a ConfigurableJoint
            float cx = (mid + x1 - 0.03f) * 0.5f;
            var drawer = Root("DeskDrawer", study, new Vector3(cx, 0.58f, zf + 0.2f), 0f);
            var t = drawer.transform;
            Prim(PrimitiveType.Cube, "Front", t, new Vector3(0f, 0.09f, -0.218f), new Vector3(0.60f, 0.185f, 0.025f), matWood, 1);
            Prim(PrimitiveType.Cube, "Bottom", t, new Vector3(0f, 0.005f, 0f), new Vector3(0.57f, 0.01f, 0.41f), matWoodDark, 1);
            Prim(PrimitiveType.Cube, "SideL", t, new Vector3(-0.28f, 0.07f, 0f), new Vector3(0.01f, 0.13f, 0.41f), matWoodDark, 1);
            Prim(PrimitiveType.Cube, "SideR", t, new Vector3(0.28f, 0.07f, 0f), new Vector3(0.01f, 0.13f, 0.41f), matWoodDark, 1);
            Prim(PrimitiveType.Cube, "Back", t, new Vector3(0f, 0.07f, 0.2f), new Vector3(0.57f, 0.13f, 0.01f), matWoodDark, 1);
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

            // torch in the drawer, lying along X
            var torch = HandLamp("Torch", new Vector3(cx, 0.62f, zf + 0.2f), 90f, matTorch, new Color(1f, 0.95f, 0.8f), 45f, 9f, 20f, false);
            var light = torch.GetComponent<HandLight>();
            light.taskGroup = EscapeGroup;
            light.taskId = "get_flashlight";
            // a folded page at the back of the drawer
            Note(study, "Note_LastCup", new Vector3(cx, 0.596f, zf + 0.33f), Quaternion.identity, new Vector2(0.22f, 0.1f), 0.075f,
                "<i>I told her I wanted to leave. She didn't argue. She just asked if I'd have one last cup of tea with her.</i>",
                new Color(0.90f, 0.86f, 0.70f), new Color(0.30f, 0.18f, 0.10f), true);

            Tutorial(torch, "flashlight", "A torch. Hold it and pull the trigger to switch it on.", new Vector3(0f, 0.3f, 0f));
        }

        // Torch-shaped prop that shines along its local +Z.
        static GameObject HandLamp(string name, Vector3 pos, float yaw, Material bodyMat, Color color, float angle, float range, float intensity, bool uv)
        {
            var lamp = Root(name, study, pos, yaw);
            var t = lamp.transform;
            var side = Quaternion.Euler(90f, 0f, 0f);
            Prim(PrimitiveType.Cylinder, "Body", t, new Vector3(0f, 0f, -0.02f), new Vector3(0.036f, 0.065f, 0.036f), bodyMat, 0, side);
            Prim(PrimitiveType.Cylinder, "Head", t, new Vector3(0f, 0f, 0.06f), new Vector3(0.05f, 0.02f, 0.05f), matMetalDark, 0, side);
            var lens = Prim(PrimitiveType.Cylinder, "Lens", t, new Vector3(0f, 0f, 0.081f), new Vector3(0.042f, 0.001f, 0.042f), matLampLens, 0, side);
            var box = lamp.AddComponent<BoxCollider>();
            box.size = new Vector3(0.05f, 0.05f, 0.18f);
            Grabbable(lamp, 0.25f);
            GripPose(lamp, new Vector3(0f, 0f, -0.03f), Vector3.zero);

            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(t, false);
            beamGo.transform.localPosition = new Vector3(0f, 0f, 0.085f);
            var beam = beamGo.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.spotAngle = angle;
            beam.innerSpotAngle = angle * 0.6f;
            beam.range = range;
            beam.intensity = intensity;
            beam.color = color;
            beam.shadows = LightShadows.None;

            var hl = lamp.AddComponent<HandLight>();
            hl.beam = beam;
            hl.lens = lens.GetComponent<Renderer>();
            hl.glow = color;
            hl.ultraviolet = uv;
            hl.click = Feedback(t, "ClickFeedback", Vector3.zero, "sfx_switch");
            hl.taskGroup = "";
            hl.taskId = "";
            return lamp;
        }

        // ------------------------------------------------- picture, safe, map

        static void BuildSafeWall()
        {
            // Panelling on the east wall with a niche for the safe; the picture hangs over the niche.
            var g = Group(study, "SafeWall");
            const float z0 = 1.9f, z1 = 4.3f;
            var wall = new GameObject("Panelling").transform;
            wall.SetParent(g, false);
            Block(wall, "Below", new Vector3(PanelX, 0f, z0), new Vector3(EastX, SafeY0, z1), matPanel);
            Block(wall, "Above", new Vector3(PanelX, SafeY1, z0), new Vector3(EastX, 3.2f, z1), matPanel);
            Block(wall, "South", new Vector3(PanelX, SafeY0, z0), new Vector3(EastX, SafeY1, SafeZ0), matPanel);
            Block(wall, "North", new Vector3(PanelX, SafeY0, SafeZ1), new Vector3(EastX, SafeY1, z1), matPanel);
            Block(wall, "SafeBack", new Vector3(EastX - 0.02f, SafeY0, SafeZ0), new Vector3(EastX, SafeY1, SafeZ1), matSteel, false);
            Block(wall, "Skirting", new Vector3(PanelX - 0.015f, 0f, z0), new Vector3(PanelX, 0.1f, z1), matWoodDark, false);
            SetStatic(wall.gameObject);

            // contracts of the workers before you, pinned to the back of the safe
            var facing = Quaternion.LookRotation(Vector3.right);
            float cy = (SafeY0 + SafeY1) * 0.5f + 0.04f;
            string[] names = { "No. 1", "No. 2", "No. 3" };
            for (int i = 0; i < 3; i++)
            {
                var card = new GameObject("Contract_" + i).transform;
                card.SetParent(wall, false);
                card.position = new Vector3(EastX - 0.022f, cy, SafeZ0 + 0.1f + i * 0.15f);
                card.rotation = facing;
                Prim(PrimitiveType.Quad, "Paper", card, Vector3.zero, new Vector3(0.13f, 0.2f, 1f), matPaper, 0);
                Prim(PrimitiveType.Quad, "Photo", card, new Vector3(0f, 0.05f, -0.001f), new Vector3(0.07f, 0.07f, 1f), matPhoto, 0);
                Label(card, "Text", new Vector3(0f, -0.045f, -0.002f), Quaternion.identity, new Vector2(0.12f, 0.1f), 0.07f, new Color(0.12f, 0.10f, 0.08f),
                    "CONTRACT " + names[i] + "\nTerm:\n<color=#a01010><b>PERMANENT</b></color>", TextAlignmentOptions.Center);
            }

            // safe door, set a little back in the niche; hinged on the front face of its north edge
            var door = Root("SafeDoor", study, new Vector3(PanelX + 0.02f, SafeY0 + 0.01f, SafeZ1 - 0.03f), 0f);
            var t = door.transform;
            var leaf = Prim(PrimitiveType.Cube, "Leaf", t, new Vector3(0.01f, 0.24f, -0.22f), new Vector3(0.02f, 0.48f, 0.44f), matSteel, 1);
            var display = Label(t, "Display", new Vector3(-0.002f, 0.44f, -0.22f), facing, new Vector2(0.2f, 0.05f), 0.4f, new Color(0.4f, 1f, 0.5f), "----", TextAlignmentOptions.Center);
            display.characterSpacing = 20f;
            Prim(PrimitiveType.Cube, "DisplayPlate", t, new Vector3(-0.0005f, 0.44f, -0.22f), new Vector3(0.001f, 0.055f, 0.2f), matSoot, 0);

            // keys: 1 2 3 / 4 5 6 / 7 8 9 / C 0, seen from the room (left is +Z)
            var face = Quaternion.FromToRotation(Vector3.up, Vector3.left);
            var digits = new PressButton[10];
            PressButton clear = null;
            string[] layout = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0" };
            for (int i = 0; i < layout.Length; i++)
            {
                int row = i / 3, col = i % 3;
                var pos = t.position + new Vector3(0f, 0.37f - row * 0.06f, -0.22f + (1 - col) * 0.06f);
                var key = Button(t, "Key_" + layout[i], pos, face, true, layout[i] == "C" ? matRed : matWhite, "sfx_beep");
                Label(key.transform, "Text", new Vector3(0f, 0.0195f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.right), new Vector2(0.03f, 0.03f), 0.2f,
                    new Color(0.1f, 0.1f, 0.1f), layout[i], TextAlignmentOptions.Center);
                if (layout[i] == "C") clear = key;
                else digits[int.Parse(layout[i])] = key;
            }

            // steel rim that closes the gaps around the safe door (view only, no colliders)
            var rim = Group(g, "SafeRim");
            float rx0 = PanelX, rx1 = PanelX + 0.045f;
            Block(rim, "South", new Vector3(rx0, SafeY0, SafeZ0), new Vector3(rx1, SafeY1, SafeZ0 + 0.032f), matSteel, false);
            Block(rim, "North", new Vector3(rx0, SafeY0, SafeZ1 - 0.032f), new Vector3(rx1, SafeY1, SafeZ1), matSteel, false);
            Block(rim, "Bottom", new Vector3(rx0, SafeY0, SafeZ0), new Vector3(rx1, SafeY0 + 0.012f, SafeZ1), matSteel, false);
            Block(rim, "Top", new Vector3(rx0, SafeY1 - 0.012f, SafeZ0), new Vector3(rx1, SafeY1, SafeZ1), matSteel, false);
            SetStatic(rim.gameObject);

            var rb = HingedDoor(door, Vector3.zero, Vector3.up, 0f, 120f, 3f, true, leaf.GetComponent<Collider>());
            var pad = door.AddComponent<Keypad>();
            pad.digits = digits;
            pad.clear = clear;
            pad.code = SafeCode;
            pad.display = display;
            pad.door = rb;
            pad.push = Vector3.left * 0.7f;
            pad.pushAt = Marker(t, "PushPoint", new Vector3(0f, 0.24f, -0.42f));
            pad.wrongHint = "Wrong code. Maybe something can show hidden writing.";
            pad.openMessage = "Contracts. Every worker before you: PERMANENT.";
            pad.openFeedback = Feedback(t, "OpenFeedback", new Vector3(0f, 0.24f, -0.22f), "sfx_unlock");
            Tutorial(door, "keypad", "A safe. Push the keys with your fingertip to enter the 4-digit code.", new Vector3(-0.25f, 0.6f, -0.22f));

            // picture: hangs on one nail at its top south corner and swings down out of the way
            var frame = new GameObject("Picture");
            frame.transform.SetParent(study, false);
            frame.transform.position = new Vector3(PanelX - 0.045f, SafeY1 + 0.15f, SafeZ0 - 0.1f);
            frame.transform.rotation = Quaternion.LookRotation(Vector3.left);   // local +Z into the room, +X to the north
            var ft = frame.transform;
            Prim(PrimitiveType.Cube, "Frame", ft, new Vector3(0.35f, -0.4f, 0f), new Vector3(0.7f, 0.8f, 0.03f), matWoodDark, 0);
            Prim(PrimitiveType.Quad, "Canvas", ft, new Vector3(0.35f, -0.4f, 0.016f), new Vector3(0.6f, 0.7f, 1f), matCanvas, 0, Quaternion.Euler(0f, 180f, 0f));
            Label(ft, "Text", new Vector3(0.35f, -0.4f, 0.018f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.55f, 0.6f), 0.9f, new Color(0.45f, 0.10f, 0.08f),
                "Home\nSweet\nHome", TextAlignmentOptions.Center).fontStyle = FontStyles.Italic;
            Prim(PrimitiveType.Sphere, "Nail", ft, new Vector3(0f, 0f, 0.016f), Vector3.one * 0.02f, matSteel, 0);
            var fc = frame.AddComponent<BoxCollider>();
            fc.center = new Vector3(0.35f, -0.4f, 0f);
            fc.size = new Vector3(0.7f, 0.8f, 0.04f);
            frame.AddComponent<XRSimpleInteractable>();
            var swing = frame.AddComponent<TurnHandle>();
            swing.mode = TurnHandle.Mode.Lever;
            swing.axis = Vector3.back;
            swing.minAngle = 0f;
            swing.maxAngle = 90f;
            swing.onThreshold = 0.7f;
            swing.toggleFeedback = Feedback(ft, "SwingFeedback", new Vector3(0.35f, -0.4f, 0f), "sfx_slide");
            Tutorial(frame, "picture_frame", "This picture hangs on one nail. Grab it and swing it aside.", new Vector3(-0.25f, 0.2f, 0.35f));

            BuildSafeContents();
        }

        static void BuildSafeContents()
        {
            float floorY = SafeY0;
            float midZ = (SafeZ0 + SafeZ1) * 0.5f;

            // Farm map with the escape checklist in its margin. Turned so its top points into the safe.
            var map = Root("FarmMap", study, new Vector3(PanelX + 0.20f, floorY + 0.004f, midZ - 0.03f), 90f);
            var t = map.transform;
            Prim(PrimitiveType.Cube, "Paper", t, Vector3.zero, new Vector3(0.30f, 0.004f, 0.22f), matPaper, 0);
            map.AddComponent<BoxCollider>().size = new Vector3(0.30f, 0.012f, 0.22f);
            Grabbable(map, 0.03f);
            // held by the bottom right corner, tilted up to face the player like a sheet being read
            GripPose(map, new Vector3(0.13f, 0f, -0.10f), new Vector3(45f, 0f, 0f));
            var flat = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var drawing = Unlit("Study_Map", Color.white, MapTexture());
            Prim(PrimitiveType.Quad, "Drawing", t, new Vector3(MapQuadX, 0.0026f, 0f), new Vector3(MapQuadW, MapQuadH, 1f), drawing, 0, flat);
            Color mapInk = new Color(0.20f, 0.12f, 0.08f), mapRed = new Color(0.55f, 0.08f, 0.06f);
            var names = new (string, float, float, Color)[]
            {
                ("House", 0f, 8.6f, mapInk), ("Garden", -14f, -10.6f, mapInk), ("Animals", 14.7f, -21f, mapInk),
                ("Front gate", 10.5f, -33f, mapRed), ("Key: cellar", 14f, -1.5f, mapRed), ("No way out", 22.5f, -6.5f, mapInk),
            };
            foreach (var (text, x, z, colour) in names)
                Label(t, "Name_" + text, OnMap(x, z), flat, new Vector2(0.06f, 0.012f), 0.055f, colour, text, TextAlignmentOptions.Center);
            // written on the back
            var backText = Label(t, "BackNote", new Vector3(0f, -0.0026f, 0f), Quaternion.LookRotation(Vector3.up, Vector3.forward), new Vector2(0.26f, 0.1f), 0.09f,
                new Color(0.35f, 0.08f, 0.06f), "<b>She said the gate should stay shut. Tonight, I'm opening it.</b>", TextAlignmentOptions.Center);
            backText.enableAutoSizing = true;
            backText.fontSizeMax = 0.09f;
            backText.fontSizeMin = 0.06f;
            var print = Label(t, "SmallPrint", OnMap(-13f, 23.5f), flat, new Vector2(0.11f, 0.02f), 0.03f, new Color(0.15f, 0.08f, 0.05f),
                "The front gate is locked. Its key lies in the cellar.\nNo light down there. Take the spare fuse.", TextAlignmentOptions.Center);
            smallPrint = print.transform;
            var board = Label(t, "Checklist", new Vector3(0.09f, 0.0032f, 0f), flat, new Vector2(0.105f, 0.2f), 0.075f, new Color(0.12f, 0.10f, 0.08f), "<b>Way out</b>");

            var tracker = map.AddComponent<TaskTracker>();
            tracker.groupId = EscapeGroup;
            tracker.title = "Way out";
            tracker.tasks = new List<TaskEntry>
            {
                new TaskEntry { id = "read_map", label = "Read the small print", signal = "clue:safe_note" },
                new TaskEntry { id = "restore_power", label = "Fuse in, lights on" },
                new TaskEntry { id = "get_gate_key", label = "Take the gate key" },
            };
            tracker.allDoneEvent = "task_done:escape_ready";
            tracker.allDoneMessage = "Go. Out the front door, south to the gate.";
            tracker.board = board;
            tracker.tick = Feedback(t, "TickFeedback", Vector3.zero, "sfx_done");

            // spare fuse for the cellar
            var fuse = Root("Fuse", study, new Vector3(PanelX + 0.2f, floorY + 0.018f, SafeZ1 - 0.05f), 0f);
            FuseShape(fuse.transform);
            fuse.AddComponent<BoxCollider>().size = new Vector3(0.075f, 0.03f, 0.03f);
            Grabbable(fuse, 0.05f);
            fuse.AddComponent<Tool>().toolId = "fuse";
            Tutorial(fuse, "fuse", "A spare fuse. It belongs in a fuse box somewhere.", new Vector3(-0.1f, 0.2f, 0f), true);
        }

        // glass tube with metal caps, lying along X
        internal static void FuseShape(Transform parent)
        {
            var side = Quaternion.Euler(0f, 0f, 90f);
            Prim(PrimitiveType.Cylinder, "Glass", parent, Vector3.zero, new Vector3(0.022f, 0.025f, 0.022f), matGlassTube, 0, side);
            Prim(PrimitiveType.Cylinder, "CapL", parent, new Vector3(-0.03f, 0f, 0f), new Vector3(0.026f, 0.007f, 0.026f), matMetal, 0, side);
            Prim(PrimitiveType.Cylinder, "CapR", parent, new Vector3(0.03f, 0f, 0f), new Vector3(0.026f, 0.007f, 0.026f), matMetal, 0, side);
        }

        // Map sheet: world x -32..32, z -47.5..27.5.
        const int MapW = 512, MapH = 600;
        const float MapScale = 8f, MapMinX = -32f, MapMinZ = -47.5f;
        const float MapQuadW = 0.17f, MapQuadH = 0.20f, MapQuadX = -0.058f;

        // world position -> position on the map sheet (local to the map object)
        static Vector3 OnMap(float x, float z)
        {
            return new Vector3(MapQuadX + ((x - MapMinX) * MapScale / MapW - 0.5f) * MapQuadW, 0.0032f,
                               ((z - MapMinZ) * MapScale / MapH - 0.5f) * MapQuadH);
        }

        static Texture2D MapTexture()
        {
            const string path = "Assets/Yunfan/Textures/FarmMap.png";
            // Drawn from the real layout: house at the origin, farm to the south, 8 pixels to the metre, north up.
            const int w = MapW, h = MapH;
            var px = new Color[w * h];
            void Fill(int x0, int y0, int x1, int y1, Color c)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++) px[y * w + x] = c;
            }
            // rectangle in world metres
            void W(float x0, float z0, float x1, float z1, Color c)
            {
                Fill(Mathf.RoundToInt((x0 - MapMinX) * MapScale), Mathf.RoundToInt((z0 - MapMinZ) * MapScale),
                     Mathf.RoundToInt((x1 - MapMinX) * MapScale), Mathf.RoundToInt((z1 - MapMinZ) * MapScale), c);
            }
            Color parchment = new Color(0.90f, 0.84f, 0.68f), ink = new Color(0.25f, 0.16f, 0.10f), red = new Color(0.66f, 0.12f, 0.10f);
            Color rock = new Color(0.72f, 0.64f, 0.48f), rockDark = new Color(0.58f, 0.50f, 0.36f), track = new Color(0.78f, 0.68f, 0.48f);
            Color green = new Color(0.36f, 0.52f, 0.25f), soil = new Color(0.62f, 0.48f, 0.32f), grass = new Color(0.80f, 0.82f, 0.58f);

            // mountains all round, with a scatter of peaks
            Fill(0, 0, w, h, rock);
            for (int y = 8; y < h; y += 22)
                for (int x = (y / 22 % 2) * 14 + 6; x < w; x += 28) { Fill(x, y, x + 10, y + 2, rockDark); Fill(x + 3, y + 2, x + 7, y + 5, rockDark); }
            // the valley
            W(-30.4f, -36.4f, 30.4f, 16.4f, ink); W(-30f, -36f, 30f, 16f, parchment);
            // paths: the way south through the mountain, the farm path, the two side paths, the east trail
            W(-2.5f, MapMinZ, 2.5f, -36f, track); W(-1.5f, -36f, 1.5f, -6f, track);
            W(-19f, -24f, 0f, -22f, track); W(0f, -25.6f, 19f, -23.6f, track);
            W(7.5f, -11.5f, MapMinX + MapW / MapScale, -8.5f, track);
            // garden: six beds
            W(-19f, -21f, -9f, -13f, soil);
            foreach (float bx in new[] { -17f, -14f, -11f })
                foreach (float bz in new[] { -19f, -15f }) W(bx - 0.7f, bz - 1.35f, bx + 0.7f, bz + 1.35f, green);
            // animal yard: fence, shelter, two troughs
            W(2.7f, -23.3f, 26.7f, -13.3f, ink); W(3f, -23f, 26.4f, -13.6f, grass);
            W(11.3f, -18.5f, 16.7f, -15.1f, red); W(11.7f, -18.1f, 16.3f, -15.5f, new Color(0.78f, 0.36f, 0.28f));
            W(22.2f, -17.7f, 23.2f, -15.5f, new Color(0.25f, 0.40f, 0.60f)); W(5.6f, -17.8f, 6.6f, -15.6f, soil);
            // house with its rooms, porch and chimney
            W(-1.7f, -7.7f, 1.7f, -6f, soil);
            W(-7.5f, -6f, 7.5f, 6f, ink); W(-7.2f, -5.7f, 7.2f, 5.7f, new Color(0.74f, 0.62f, 0.46f));
            W(-7.2f, -0.15f, 7.2f, 0.15f, ink); W(1.1f, -5.7f, 1.4f, 0f, ink); W(-1.95f, 0f, -1.65f, 5.7f, ink); W(2.45f, 0f, 2.75f, 5.7f, ink);
            W(-0.6f, -6f, 0.6f, -5.7f, parchment); W(-8.2f, -3.5f, -7.5f, -2.4f, red);
            // the cellar under the kitchen, and where the key lies
            for (float x = 1.6f; x < 6.9f; x += 0.9f) { W(x, -5.55f, x + 0.5f, -5.3f, red); W(x, -0.55f, x + 0.5f, -0.3f, red); }
            for (float z = -5.3f; z < -0.6f; z += 0.9f) { W(1.6f, z, 1.85f, z + 0.5f, red); W(6.65f, z, 6.9f, z + 0.5f, red); }
            W(5.3f, -3.4f, 6.4f, -2.3f, red); W(5.6f, -3.1f, 6.1f, -2.6f, parchment); W(3.6f, -3.0f, 5.3f, -2.7f, red);
            W(3.9f, -3.4f, 4.2f, -3.0f, red); W(4.5f, -3.4f, 4.8f, -3.0f, red);
            // gates: the front one takes the key, the east one only opens from outside
            W(-3f, -33.5f, 3f, -32.5f, red); W(-0.35f, -33.9f, 0.35f, -32.1f, ink);
            W(27.6f, -12.5f, 28.4f, -7.5f, ink);
            for (int i = -6; i <= 6; i++)
            {
                int cx = Mathf.RoundToInt((28f - MapMinX) * MapScale), cy = Mathf.RoundToInt((-10f - MapMinZ) * MapScale);
                Fill(cx + i * 2 - 1, cy + i * 2 - 1, cx + i * 2 + 2, cy + i * 2 + 2, red); Fill(cx + i * 2 - 1, cy - i * 2 - 1, cx + i * 2 + 2, cy - i * 2 + 2, red);
            }
            // the way out: dots from the front door down the path, an arrow through the gate
            for (float z = -8.5f; z > -31.5f; z -= 2f) W(-0.4f, z - 0.8f, 0.4f, z, red);
            for (int i = 0; i < 6; i++) W(-1.5f + i * 0.25f, -36.5f - i * 0.3f, 1.5f - i * 0.25f, -36.2f - i * 0.3f, red);
            W(-0.4f, -36.3f, 0.4f, -34.5f, red);
            // north arrow
            W(-27.3f, 9f, -26.7f, 13f, ink);
            for (int i = 0; i < 5; i++) W(-28.2f + i * 0.3f, 13f + i * 0.3f, -25.8f - i * 0.3f, 13.3f + i * 0.3f, ink);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------- ledger, blacklight, magnifier, lamp

        static void BuildDeskItems()
        {
            var g = Group(study, "DeskItems");
            float top = SurfaceY("desk", 4.7f, 5.45f);
            var flat = Quaternion.LookRotation(Vector3.down, Vector3.forward);

            // The ledger looks like plain accounts; the safe code only shows where the blacklight points.
            var ledger = new GameObject("Ledger").transform;
            ledger.SetParent(g, false);
            ledger.position = new Vector3(4.7f, top, 5.45f);
            Prim(PrimitiveType.Cube, "Cover", ledger, new Vector3(0f, 0.008f, 0f), new Vector3(0.38f, 0.016f, 0.27f), matLedger, 1);
            Prim(PrimitiveType.Cube, "Pages", ledger, new Vector3(0f, 0.018f, 0f), new Vector3(0.36f, 0.006f, 0.25f), matPaper, 0);
            Prim(PrimitiveType.Cube, "Spine", ledger, new Vector3(0f, 0.0215f, 0f), new Vector3(0.004f, 0.001f, 0.25f), matWoodDark, 0);
            Label(ledger, "Accounts", new Vector3(0f, 0.0215f, 0f), flat, new Vector2(0.33f, 0.22f), 0.085f, new Color(0.15f, 0.12f, 0.20f),
                "<b>Accounts</b>\nFeed ............ 12.40\nSeed ............. 8.15\nLamp oil ......... 2.30\nRope and locks ... 6.75\nNew hand, week 1 . 0.00\nNew hand, week 2 . 0.00");
            var hidden = Label(ledger, "HiddenCode", new Vector3(0f, 0.0222f, -0.02f), flat, new Vector2(0.34f, 0.2f), 0.75f, Color.white,
                string.Join("  ", SafeCode.ToCharArray()), TextAlignmentOptions.Center);
            hidden.fontSharedMaterial = InkMaterial("Study_BlacklightInk", new Color(0.80f, 0.62f, 1f), true, Vector3.up, 15f, 15.1f);
            SetStatic(ledger.Find("Cover").gameObject);

            // blacklight on the side table by the armchair
            float tableY = SurfaceY("side table", 3.0f, 1.67f);
            var uv = HandLamp("Blacklight", new Vector3(3.0f, tableY + 0.03f, 1.67f), 0f, matUv, new Color(0.55f, 0.30f, 1f), 40f, 2f, 8f, true);
            Tutorial(uv, "blacklight", "A blacklight. Hold it, pull the trigger and point it at paper to show hidden ink.", new Vector3(0f, 0.3f, 0f));

            // reading glass, lens up on the desk
            var glassGo = Root("Magnifier", study, new Vector3(5.15f, top + 0.008f, 5.4f), 0f);
            glassGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var mt = glassGo.transform;
            Prim(PrimitiveType.Cube, "Frame", mt, Vector3.zero, new Vector3(0.11f, 0.14f, 0.012f), matBrass, 1);
            Prim(PrimitiveType.Cylinder, "Handle", mt, new Vector3(0f, -0.12f, 0f), new Vector3(0.02f, 0.05f, 0.02f), matWoodDark, 1);
            var front = Prim(PrimitiveType.Quad, "LensFront", mt, new Vector3(0f, 0f, 0.0065f), new Vector3(0.09f, 0.12f, 1f), matLens, 0, Quaternion.Euler(0f, 180f, 0f));
            var back = Prim(PrimitiveType.Quad, "LensBack", mt, new Vector3(0f, 0f, -0.0065f), new Vector3(0.09f, 0.12f, 1f), matLens, 0);
            Grabbable(glassGo, 0.15f);
            GripPose(glassGo, new Vector3(0f, -0.12f, 0f), new Vector3(0f, 180f, 0f));
            var lens = glassGo.AddComponent<HandMirror>();
            lens.glass = front.GetComponent<Renderer>();
            lens.glassBack = back.GetComponent<Renderer>();
            lens.magnifier = true;
            lens.lensFov = 14f;
            lens.messageSeconds = 10f;
            lens.note = smallPrint;
            lens.noteRange = 0.35f;
            lens.taskGroup = EscapeGroup;
            lens.taskId = "read_map";
            lens.foundMessage = "The small print: the front gate is locked and its key lies in the cellar. No light down there, so take the spare fuse.";
            lens.foundFeedback = Feedback(mt, "FoundFeedback", Vector3.zero, "sfx_ding");
            Tutorial(glassGo, "magnifier", "A magnifying glass. Hold it over small print to read it.", new Vector3(0f, 0.3f, 0f));

            // desk lamp and ceiling light: dead until the reveal makes them flicker
            var lampModel = FurnitureSized(g, "DeskLamp", "lampSquareTable", new Vector3(4.1f, top, 5.45f), new Vector3(0.2f, 0f, 0.2f));
            var lb = BoundsOf(lampModel);
            revealLights.Add(RoomLight(g, "DeskLampLight", new Vector3(lb.center.x, lb.max.y - lb.size.y * 0.3f, lb.center.z - 0.05f), 4f, 2.5f));
            var ceiling = new Vector3(5.0f, 2.6f, 2.95f);
            Prim(PrimitiveType.Cylinder, "Cord", g, new Vector3(ceiling.x, 2.9f, ceiling.z), new Vector3(0.012f, 0.3f, 0.012f), matSoot, 0);
            Prim(PrimitiveType.Sphere, "Bulb", g, ceiling, Vector3.one * 0.14f, matBulbOff, 0);
            revealLights.Add(RoomLight(g, "CeilingLight", ceiling + Vector3.down * 0.12f, 9f, 5f));
        }

        internal static Light RoomLight(Transform parent, string name, Vector3 pos, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1f, 0.88f, 0.72f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        // ------------------------------------------- bookcases and hidden door

        static Rigidbody BuildBookcases()
        {
            var g = Group(study, "Bookcases");
            var rng = new System.Random(417);
            const float zb = SouthZ + 0.01f, zf = zb + 0.30f;
            foreach (float x in new[] { 3.7f, 4.905f })
            {
                var unit = new GameObject("Bookcase").transform;
                unit.SetParent(g, false);
                Bookcase(unit, x, x + 1.195f, zb, zf, rng);
                ColliderBox(unit, new Vector3(x, 0f, zb), new Vector3(x + 1.195f, 2.05f, zf));
                SetStatic(unit.gameObject);
            }

            // The east unit is the door to the kitchen: bookcase on this side, cupboard front on the other.
            // Hinged on the front west corner so the deep body clears the bookcase next to it.
            const float x0 = 6.13f, x1 = 7.24f, px1 = 7.14f;
            var door = Root("SecretDoor", study, new Vector3(x0 - 0.01f, 0f, zf), 0f);
            var t = door.transform;
            Bookcase(t, x0, x1, zb, zf, rng);
            var c1 = ColliderBox(t, new Vector3(x0, 0.02f, zb), new Vector3(x1, 2.05f, zf));     // clear of the floor
            float kz = -SouthZ;      // kitchen face of the wall
            Block(t, "CupboardFront", new Vector3(x0, 0.02f, kz), new Vector3(px1, 2.08f, kz + 0.02f), matCabinet, false);
            Block(t, "CupboardSeam", new Vector3((x0 + px1) * 0.5f - 0.004f, 0.05f, kz - 0.002f), new Vector3((x0 + px1) * 0.5f + 0.004f, 2.05f, kz), matSoot, false);
            foreach (float side in new[] { -0.06f, 0.06f })
                Prim(PrimitiveType.Sphere, "CupboardKnob", t, new Vector3((x0 + px1) * 0.5f + side - t.position.x, 1.05f, kz - 0.015f - t.position.z), Vector3.one * 0.035f, matBrass, 0);
            var c2 = ColliderBox(t, new Vector3(x0, 0.02f, kz), new Vector3(px1, 2.08f, kz + 0.02f));

            var rb = HingedDoor(door, Vector3.zero, Vector3.up, -175f, 0f, 20f, true, c1, c2);
            Prop(door);
            Tutorial(door, "secret_door", "The bookcase has come loose. Grab it and pull it open.", new Vector3(0.55f, 1.5f, 0.25f), true);
            door.GetComponent<TutorialPopup>().enabled = false;
            door.GetComponent<TutorialPopup>().distance = 2.5f;

            // strip that closes the gap beside the cupboard front on the kitchen side
            // (no collider: with one the doorway is too narrow for the NavMesh)
            var trim = Block(g, "KitchenTrim", new Vector3(px1, 0f, kz - 0.035f), new Vector3(EastX, 2.1f, kz - 0.005f), matCabinet, false);
            trim.isStatic = true;
            return rb;
        }

        // ------------------------------- fable books, old pages, gramophone, crown

        static void BuildKeepsakes(Transform secretDoor)
        {
            var g = Group(study, "Keepsakes");
            Color cream = new Color(0.97f, 0.94f, 0.82f), old = new Color(0.86f, 0.80f, 0.62f), ink = new Color(0.15f, 0.10f, 0.08f);

            // sideboard on the west wall: the three books and the gramophone
            var board = Block(g, "Sideboard", new Vector3(WestX + 0.02f, 0f, 2.5f), new Vector3(WestX + 0.44f, 0.75f, 4.2f), matWood);
            Block(g, "SideboardTop", new Vector3(WestX + 0.01f, 0.75f, 2.48f), new Vector3(WestX + 0.46f, 0.78f, 4.22f), matWoodDark, false);
            board.isStatic = true;
            float bx = WestX + 0.235f, by = 0.782f;
            string h1 = "<b><size=85%>The Little Deer's Two Bowls</size></b>\n", h2 = "<b><size=85%>The Door at the Forest's Edge</size></b>\n",
                h3 = "<b><size=85%>The Next Friend</size></b>\n";
            Prop(BookProp(study, "Book_Up", new Vector3(bx, by, 2.72f), -90f, new[]
            {
                h1 + "In a forest that smelled of chestnuts lived a little deer. She loved the morning sunlight, the wildflowers by her door, and making friends. The forest paths twisted and turned, and she worried that a first-time visitor might get lost. So she kept two little bowls beside her door: one for herself, and one for whoever might come along.",
                h1 + "One day, a rabbit arrived, hopping along in search of sweet carrots. The deer showed her where the tenderest leaves grew and left a little light burning after dark. When the forest grew quiet, the rabbit fell asleep in the soft grass. The deer gently put away the bowl her friend had used.",
                h1 + "Later came a hedgehog. She was shy and often curled herself into a little ball. The deer told her stories each day until she dared to uncurl. In time, the hedgehog stopped coming out to play on the forest path. The deer kept her favorite little pebble by the window.",
            }, bookMats[0], "book_read:up").gameObject);
            Prop(BookProp(study, "Book_Mid", new Vector3(bx, by, 2.98f), -90f, new[]
            {
                h2 + "After that, a fox followed the evening wind into the woods. He loved distant mountains and often asked what lay beyond the trees. The deer knew every path and remembered the song he liked best. Then, on a moonless night, hurried footsteps echoed through the forest. By morning, the path had fallen silent again.",
                h2 + "Then one day, a white cat arrived. She crossed the thick mist and found an old door at the edge of the forest. A wind from somewhere far away blew through it. The cat stood there a long while. At last, she turned back and followed the path to the little deer. The deer asked no questions. She simply washed the second bowl until it shone.",
                h2 + "Spring followed winter, and blossoms came and went. The white cat's steps grew slower, and her fur lost some of its shine. At last, she rested on a hill covered in flowers. The deer planted her favorite blooms there. Seasons passed through the forest again and again, yet the deer looked much as she always had.",
            }, bookMats[1 % bookMats.Length], "book_read:mid").gameObject);
            Prop(BookProp(study, "Book_Down", new Vector3(bx, by, 3.24f), -90f, new[]
            {
                h3 + "Each morning, the deer polished the two little bowls and sat by her door, looking down the winding path. Who might come today? Sometimes the wind carried an old song back through the trees, and she hummed along.",
                h3 + "What a beautiful forest it was. Every friend who came seemed to leave something behind. The deer remembered what each one loved, and she always set a bowl for the next visitor. Friends came to the forest, one after another. Yet somehow, not one of them had ever truly left.",
                h3 + "Shh. Listen. The leaves are rustling again. At the far end of the path, a little lamb peeks out from behind the trees, curious about the cottage with the light still on.",
            }, bookMats[2 % bookMats.Length], "book_read:down").gameObject);

            // the farm book on the desk: her page first, then three older ones in another hand
            float top = SurfaceY("farm book", 5.27f, 5.62f);
            var farm = BookProp(study, "FarmBook", new Vector3(5.27f, top, 5.62f), 0f, new[]
            {
                "The harvest keeps the stall stocked. But I think I keep planting because it's nice to have something to care for tomorrow. \u2014 Kuri",
                "<i>We fixed the sheep fence again today. I can't even remember how many times we've done it together.</i>",
                "<i>I can't carry the heavy baskets anymore. Kuri noticed before I said a word. She carries them for me now.</i>",
                "<i>There was a day when I could have left. I chose to come back. I wonder if she knows how much that meant to me, too.</i>",
            }, Lit("Study_FarmBook", new Color(0.36f, 0.25f, 0.14f), 0.3f, 0f), "");
            Color sora = new Color(0.20f, 0.20f, 0.32f);
            farm.inks = new[] { ink, sora, sora, sora };
            farm.papers = new[] { new Color(0.93f, 0.89f, 0.76f), new Color(0.84f, 0.77f, 0.58f), new Color(0.80f, 0.72f, 0.52f), new Color(0.76f, 0.67f, 0.47f) };
            // a pressed flower kept between two of the old pages
            var pressed = new GameObject("PressedFlower");
            pressed.transform.SetParent(farm.transform, false);
            pressed.transform.localPosition = new Vector3(0.05f, 0.0162f, -0.085f);
            var petal = Unlit("Study_PressedPetal", new Color(0.60f, 0.52f, 0.66f), null);
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Cylinder, "Petal", pressed.transform, Quaternion.Euler(0f, i * 72f, 0f) * new Vector3(0f, 0f, 0.011f), new Vector3(0.013f, 0.0002f, 0.02f), petal, 0, Quaternion.Euler(0f, i * 72f, 0f));
            Prim(PrimitiveType.Cylinder, "Heart", pressed.transform, new Vector3(0f, 0.0002f, 0f), new Vector3(0.008f, 0.0002f, 0.008f), Unlit("Study_PressedHeart", new Color(0.70f, 0.60f, 0.30f), null), 0);
            Prim(PrimitiveType.Cube, "Stem", pressed.transform, new Vector3(0.004f, 0f, -0.03f), new Vector3(0.002f, 0.0003f, 0.04f), Unlit("Study_PressedStem", new Color(0.42f, 0.44f, 0.26f), null), 0, Quaternion.Euler(0f, -8f, 0f));
            farm.extras = new GameObject[] { null, null, pressed, null };

            // an old clipboard on the north wall, east of the desk
            Block(g, "Clipboard", new Vector3(5.63f, 1.24f, NorthZ - 0.012f), new Vector3(5.87f, 1.56f, NorthZ), matWoodDark, false);
            Block(g, "ClipboardClip", new Vector3(5.71f, 1.52f, NorthZ - 0.022f), new Vector3(5.79f, 1.55f, NorthZ - 0.012f), matSteel, false);
            Note(g, "Note_TeaAgain", new Vector3(5.75f, 1.40f, NorthZ - 0.014f), Quaternion.LookRotation(Vector3.up, Vector3.back), new Vector2(0.21f, 0.13f), 0.085f,
                "Kuri made me tea again. She's always so thoughtful. I think I'll turn in early tonight.", cream, new Color(0.10f, 0.14f, 0.26f), false);

            // gramophone at the north end of the sideboard; the story starts and stops it
            var gram = Root("Gramophone", study, new Vector3(bx, by, 3.9f), 90f);
            var gt = gram.transform;
            Prim(PrimitiveType.Cube, "Case", gt, new Vector3(0f, 0.05f, 0f), new Vector3(0.3f, 0.1f, 0.3f), matWoodDark, 0);
            Prim(PrimitiveType.Cylinder, "Platter", gt, new Vector3(0f, 0.104f, 0f), new Vector3(0.24f, 0.004f, 0.24f), matSteel, 0);
            var record = Prim(PrimitiveType.Cylinder, "Record", gt, new Vector3(0f, 0.11f, 0f), new Vector3(0.22f, 0.002f, 0.22f), matSoot, 0);
            Prim(PrimitiveType.Cylinder, "RecordLabel", record.transform, new Vector3(0.12f, 0.6f, 0f), new Vector3(0.18f, 0.5f, 0.18f), matRed, 0);
            // horn: a neck and widening rings, rising from the back corner and opening forwards
            var horn = Marker(gt, "Horn", new Vector3(-0.11f, 0.1f, 0.11f));
            horn.localRotation = Quaternion.Euler(-55f, 135f, 0f);
            Prim(PrimitiveType.Cylinder, "Neck", horn, new Vector3(0f, 0.09f, 0f), new Vector3(0.02f, 0.09f, 0.02f), matBrass, 0);
            float[] radius = { 0.04f, 0.07f, 0.11f, 0.16f, 0.22f };
            for (int i = 0; i < radius.Length; i++)
                Prim(PrimitiveType.Cylinder, "Ring", horn, new Vector3(0f, 0.19f + i * 0.035f, 0f), new Vector3(radius[i], 0.018f, radius[i]), matBrass, 0);
            gram.AddComponent<BoxCollider>().center = new Vector3(0f, 0.05f, 0f);
            gram.GetComponent<BoxCollider>().size = new Vector3(0.3f, 0.1f, 0.3f);
            var speaker = Source(gram);
            speaker.loop = true;
            speaker.maxDistance = 14f;
            gram.AddComponent<AudioLowPassFilter>().cutoffFrequency = 22000f;
            var player = gram.AddComponent<Gramophone>();
            player.doors = new[] { study.Find("StudyDoor"), secretDoor };
            player.roomCentre = new Vector3((WestX + EastX) * 0.5f, 1.5f, (SouthZ + NorthZ) * 0.5f);
            player.roomSize = new Vector3(EastX - WestX + 0.2f, 3.4f, NorthZ - SouthZ + 0.2f);
            player.record = record.transform;
            Prop(gram);

            // memorial crown on a stand in the north-east corner; nothing written on it
            var stand = Block(g, "CrownStand", new Vector3(6.82f, 0f, 5.32f), new Vector3(7.2f, 0.9f, 5.7f), matWoodDark);
            stand.isStatic = true;
            Block(g, "CrownCloth", new Vector3(6.85f, 0.9f, 5.35f), new Vector3(7.17f, 0.92f, 5.67f), Lit("Study_CrownCloth", new Color(0.16f, 0.18f, 0.30f), 0.1f, 0f), false);
            var crown = Root("Crown_Memorial", study, new Vector3(7.01f, 0.925f, 5.51f), -35f);
            var cr = crown.transform;
            var gold = Lit("Study_CrownGold", new Color(0.70f, 0.60f, 0.34f), 0.5f, 0.7f);
            var blue = Lit("Study_CrownBlue", new Color(0.60f, 0.74f, 0.80f), 0.2f, 0f);
            var white = Lit("Study_CrownWhite", new Color(0.88f, 0.87f, 0.80f), 0.2f, 0f);
            var tassel = Lit("Study_CrownTassel", new Color(0.40f, 0.52f, 0.68f), 0.2f, 0f);
            const float ring = 0.085f;
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Sin(a) * ring, 0.012f, Mathf.Cos(a) * ring);
                Prim(PrimitiveType.Cube, "Twig", cr, p, new Vector3(0.021f, 0.004f, 0.004f), gold, 0, Quaternion.Euler(0f, a * Mathf.Rad2Deg, i % 2 == 0 ? 8f : -8f));
            }
            // blossoms: thick over the front right, thinning out round the back
            var rng = new System.Random(417);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)(rng.NextDouble() * rng.NextDouble()) * Mathf.PI * 1.7f - 0.5f;
                float r = ring + (float)rng.NextDouble() * 0.012f - 0.004f;
                float s = 0.012f + (float)rng.NextDouble() * 0.012f;
                Prim(PrimitiveType.Sphere, "Blossom", cr, new Vector3(Mathf.Sin(a) * r, 0.014f + (float)rng.NextDouble() * 0.014f, Mathf.Cos(a) * r),
                    new Vector3(s, s * 0.7f, s), rng.NextDouble() < 0.55 ? blue : white, 0);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "Tassel", cr, new Vector3(side * (ring + 0.03f), 0.004f, -0.01f), new Vector3(0.07f, 0.003f, 0.004f), tassel, 0, Quaternion.Euler(0f, side * 20f, 0f));
                Prim(PrimitiveType.Sphere, "TasselEnd", cr, new Vector3(side * (ring + 0.066f), 0.005f, -0.022f), Vector3.one * 0.01f, tassel, 0);
            }
        }

        // Open bookcase facing +Z. Boxes only; the caller adds the collider.
        static void Bookcase(Transform parent, float x0, float x1, float zb, float zf, System.Random rng)
        {
            const float top = 2.05f;
            Block(parent, "Plinth", new Vector3(x0, 0f, zb), new Vector3(x1, 0.06f, zf), matWoodDark, false);
            Block(parent, "SideL", new Vector3(x0, 0.06f, zb), new Vector3(x0 + 0.03f, top, zf), matWood, false);
            Block(parent, "SideR", new Vector3(x1 - 0.03f, 0.06f, zb), new Vector3(x1, top, zf), matWood, false);
            Block(parent, "Back", new Vector3(x0 + 0.03f, 0.06f, zb), new Vector3(x1 - 0.03f, top, zb + 0.02f), matWood, false);
            Block(parent, "Top", new Vector3(x0, top - 0.03f, zb), new Vector3(x1, top, zf), matWoodDark, false);
            foreach (float y in new[] { 0.06f, 0.45f, 0.85f, 1.25f, 1.65f })
            {
                if (y > 0.1f) Block(parent, "Shelf", new Vector3(x0 + 0.03f, y - 0.025f, zb + 0.02f), new Vector3(x1 - 0.03f, y, zf), matWood, false);
                float x = x0 + 0.05f;
                while (x < x1 - 0.1f)
                {
                    float w = 0.03f + (float)rng.NextDouble() * 0.03f;
                    float h = 0.2f + (float)rng.NextDouble() * 0.1f;
                    float d = 0.16f + (float)rng.NextDouble() * 0.05f;
                    if (rng.NextDouble() < 0.12) { x += 0.08f; continue; }      // a gap now and then
                    Block(parent, "Book", new Vector3(x, y, zf - 0.03f - d), new Vector3(x + w, y + h, zf - 0.03f), bookMats[rng.Next(bookMats.Length)], false);
                    x += w + 0.002f;
                }
            }
        }

        internal static BoxCollider ColliderBox(Transform parent, Vector3 min, Vector3 max)
        {
            var go = new GameObject("Collider");
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            var box = go.AddComponent<BoxCollider>();
            box.size = max - min;
            return box;
        }

        // --------------------------------------------------------------- reveal

        static void BuildReveal(Rigidbody secretDoor)
        {
            var go = new GameObject("Reveal");
            go.transform.SetParent(study, false);
            go.transform.position = new Vector3(5f, 1.5f, 3f);
            var reveal = go.AddComponent<Reveal>();
            reveal.calm = Music(go.transform, "MusicCalm", "music_calm", reveal.musicVolume);
            reveal.tense = Music(go.transform, "MusicTense", "music_tense", 0f);
            reveal.lights = revealLights.ToArray();
            reveal.door = secretDoor;
            reveal.push = Vector3.forward * 5f;
            reveal.pushAt = Marker(secretDoor.transform, "PushPoint", new Vector3(1.05f, 1.0f, -0.15f));
            reveal.doorFeedback = Feedback(reveal.pushAt, "CreakFeedback", Vector3.zero, "sfx_creak");
            reveal.doorMessage = "Something clicked behind the bookcase...";
        }

        // background music: not positioned in the room
        static AudioSource Music(Transform parent, string name, string clip, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = PlaceholderSfx.Get(clip);
            s.loop = true;
            s.playOnAwake = true;
            s.spatialBlend = 0f;
            s.volume = volume;
            return s;
        }

        // ============================================================== helpers

        internal static Transform Group(Transform root, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            return go.transform;
        }

        static void CreateMaterials()
        {
            matWood = Lit("Study_Wood", new Color(0.45f, 0.29f, 0.18f), 0.35f, 0f);
            matWoodDark = Lit("Study_WoodDark", new Color(0.26f, 0.16f, 0.10f), 0.35f, 0f);
            matPanel = Lit("Study_Panel", new Color(0.36f, 0.27f, 0.20f), 0.2f, 0f);
            matPaper = Lit("Study_Paper", new Color(0.97f, 0.94f, 0.82f), 0.05f, 0f);
            matBrass = Lit("Study_Brass", new Color(0.80f, 0.65f, 0.30f), 0.7f, 0.9f);
            matSteel = Lit("Study_Steel", new Color(0.22f, 0.24f, 0.27f), 0.6f, 0.8f);
            matRed = Lit("Study_Red", new Color(0.78f, 0.12f, 0.10f), 0.4f, 0f);
            matWhite = Lit("Study_White", new Color(0.92f, 0.92f, 0.90f), 0.4f, 0f);
            matLedger = Lit("Study_Ledger", new Color(0.14f, 0.26f, 0.20f), 0.3f, 0f);
            matTorch = Lit("Study_Torch", new Color(0.70f, 0.55f, 0.12f), 0.5f, 0.3f);
            matUv = Lit("Study_Uv", new Color(0.28f, 0.14f, 0.45f), 0.5f, 0.3f);
            matCanvas = Lit("Study_Canvas", new Color(0.88f, 0.84f, 0.72f), 0.05f, 0f);
            matPhoto = Lit("Study_Photo", new Color(0.55f, 0.52f, 0.48f), 0.3f, 0f);
            matCabinet = Lit("Study_Cabinet", new Color(0.90f, 0.90f, 0.88f), 0.3f, 0f);
            matDoor = Lit("Study_Door", new Color(0.36f, 0.24f, 0.16f), 0.3f, 0f);
            matPlank = Lit("Study_Plank", new Color(0.50f, 0.40f, 0.28f), 0.15f, 0f);
            matSoot = Lit("Study_Soot", new Color(0.08f, 0.08f, 0.08f), 0.1f, 0f);
            matGlassTube = Lit("Study_GlassTube", new Color(0.85f, 0.92f, 0.95f), 0.9f, 0f);
            matLampLens = Glowing("Study_LampLens", new Color(0.9f, 0.9f, 0.85f), Color.black);
            matBulbOff = Glowing("Study_BulbOff", new Color(0.80f, 0.78f, 0.72f), Color.black);
            matBulbOn = Glowing("Study_BulbOn", new Color(0.95f, 0.93f, 0.85f), new Color(2f, 1.8f, 1.2f));
            matLens = Unlit("Study_Lens", new Color(0.85f, 0.88f, 0.90f), null);
            var colors = new[]
            {
                new Color(0.30f, 0.18f, 0.16f), new Color(0.18f, 0.24f, 0.30f), new Color(0.40f, 0.32f, 0.20f),
                new Color(0.22f, 0.28f, 0.20f), new Color(0.16f, 0.16f, 0.18f),
            };
            bookMats = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++) bookMats[i] = Lit("Study_Book" + i, colors[i], 0.2f, 0f);
        }
    }
}
