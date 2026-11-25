using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Yunfan.EditorTools.BuildKit;
using static Yunfan.EditorTools.StudyBuilder;

namespace Yunfan.EditorTools
{
    // Cellar under the kitchen and the hatch over its stair. Called by StudyBuilder, which owns the scene.
    public static class CellarBuilder
    {
        const string PrefabPath = "Assets/Yunfan/Prefabs/Cellar.prefab";

        // Cellar interior: x 1.5..7.0, z -5.6..-0.1, floor at -2.8, ceiling at -0.2.
        // The stair comes down along the west wall and lands at z -0.1, x 1.5..2.5.
        const float FloorY = -2.8f, MinX = 1.5f, MaxX = 7.0f, MinZ = -5.6f, MaxZ = -0.1f;
        // Stair opening in the hallway floor.
        const float HoleMinX = 1.5f, HoleMaxX = 2.5f, HoleMinZ = 0.1f, HoleMaxZ = 4.6f;
        const float HatchMinZ = 1.2f;       // south of this the opening is boarded over (2 m headroom below)
        // The doorway in the south wall into the finale basement is cut by the shell builder.
        const float KeyZ = -2.85f;          // gate key shelf on the east wall

        static Transform cellar;
        static GameObject falseWall;

        public static Transform Build(Transform indoor)
        {
            cellar = new GameObject("Cellar").transform;
            cellar.SetParent(indoor, false);

            BuildHatch();
            BuildStorage();
            BuildGateKey();
            var lightsOn = BuildLightsAndTunnel();
            BuildFuseBox(lightsOn);

            Finish(cellar.gameObject);
            PrefabUtility.SaveAsPrefabAssetAndConnect(cellar.gameObject, PrefabPath, InteractionMode.AutomatedAction);
            report.AppendLine("[Cellar] prefab=" + PrefabPath + " gate key shelf at z=" + KeyZ);
            return cellar;
        }

        // ---------------------------------------------------------------- hatch

        static void BuildHatch()
        {
            var g = Group(cellar, "StairCover");
            var boards = Block(g, "FixedBoards", new Vector3(HoleMinX, -0.04f, HoleMinZ), new Vector3(HoleMaxX, 0f, HatchMinZ), matPlank);
            boards.isStatic = true;

            // Flat hatch over the rest of the opening. Hinged along its top east edge, lifts up against the wall.
            float length = HoleMaxZ - HatchMinZ - 0.02f, width = HoleMaxX - HoleMinX - 0.04f;
            var hatch = Root("CellarHatch", cellar, new Vector3(HoleMaxX - 0.02f, 0.04f, (HatchMinZ + HoleMaxZ) * 0.5f), 0f);
            var t = hatch.transform;
            var slab = Prim(PrimitiveType.Cube, "Slab", t, new Vector3(-width * 0.5f, -0.02f, 0f), new Vector3(width, 0.04f, length), matPlank, 1);
            for (int i = 1; i < 6; i++)
                Prim(PrimitiveType.Cube, "Seam", t, new Vector3(-width * i / 6f, 0.0005f, 0f), new Vector3(0.006f, 0.001f, length), matSoot, 0);
            foreach (float z in new[] { -1.2f, 1.2f })
                Prim(PrimitiveType.Cube, "Brace", t, new Vector3(-width * 0.5f, 0.006f, z), new Vector3(width, 0.012f, 0.08f), matWoodDark, 0);
            // Pull ring near the landing, on the edge away from the hinge. Kept low: the top of the
            // hatch ends up facing the wall, so anything tall on it would stop it opening.
            float hx = -width + 0.1f, hz = length * 0.5f - 0.2f;
            foreach (float end in new[] { -0.07f, 0.07f })
                Prim(PrimitiveType.Cube, "RingPost", t, new Vector3(hx, 0.015f, hz + end), new Vector3(0.02f, 0.03f, 0.02f), matSteel, 0);
            Prim(PrimitiveType.Cube, "RingBar", t, new Vector3(hx, 0.035f, hz), new Vector3(0.02f, 0.02f, 0.16f), matSteel, 0);
            var grip = new GameObject("RingCollider");
            grip.transform.SetParent(t, false);
            grip.transform.localPosition = new Vector3(hx, 0.025f, hz);
            var gc = grip.AddComponent<BoxCollider>();
            gc.size = new Vector3(0.06f, 0.05f, 0.2f);

            // Rail along the hinge. It also lifts the middle of the hatch's bounds above the hinge line,
            // which is what makes the door sensor swing it up and not down.
            Prim(PrimitiveType.Cube, "HingeRail", t, new Vector3(-0.02f, 0.03f, 0f), new Vector3(0.03f, 0.06f, length), matWoodDark, 0);

            HingedDoor(hatch, Vector3.zero, Vector3.back, 0f, 90f, 15f, false, slab.GetComponent<Collider>(), gc);
            var sensor = hatch.AddComponent<NPCDoorSensor>();
            sensor.hingeAxis = Vector3.back;
            sensor.openAngle = 88f;
            Prop(hatch);
            Tutorial(hatch, "trapdoor", "A cellar hatch. Grab the ring and lift it up towards the wall.", new Vector3(hx, 0.7f, hz), true);
            hatch.GetComponent<TutorialPopup>().distance = 2.5f;
        }

        // -------------------------------------------------------------- storage

        static void BuildStorage()
        {
            var g = Group(cellar, "Storage");
            FurnitureSized(g, "ShelfA", "bookcaseOpen", new Vector3(2.5f, FloorY, MinZ + 0.02f), new Vector3(1.2f, 1.8f, 0.4f), 180f);
            FurnitureSized(g, "ShelfB", "bookcaseOpen", new Vector3(3.8f, FloorY, MinZ + 0.02f), new Vector3(1.2f, 1.8f, 0.4f), 180f);
            FurnitureSized(g, "CrateA", "cardboardBoxClosed", new Vector3(5.6f, FloorY, -1.0f), new Vector3(0.7f, 0.6f, 0.7f));
            FurnitureSized(g, "CrateB", "cardboardBoxClosed", new Vector3(6.3f, FloorY, -0.9f), new Vector3(0.6f, 0.5f, 0.6f));
            FurnitureSized(g, "CrateC", "cardboardBoxOpen", new Vector3(1.6f, FloorY, MinZ + 0.1f), new Vector3(0.7f, 0.5f, 0.7f));
            FurnitureSized(g, "CrateD", "cardboardBoxClosed", new Vector3(3.6f, FloorY, -3.2f), new Vector3(0.8f, 0.7f, 0.8f));
            FurnitureSized(g, "Barrel", "trashcan", new Vector3(6.4f, FloorY, -4.4f), new Vector3(0.5f, 0.8f, 0.5f));
        }

        // ------------------------------------------------------------- gate key

        // Small shelf on the east wall where the key to the farm's front gate lies.
        static void BuildGateKey()
        {
            var g = Group(cellar, "GateKey");
            float y = FloorY + 1.05f;
            var shelf = Block(g, "KeyShelf", new Vector3(MaxX - 0.26f, y - 0.03f, KeyZ - 0.3f), new Vector3(MaxX, y, KeyZ + 0.3f), matPlank);
            shelf.isStatic = true;
            foreach (float z in new[] { KeyZ - 0.24f, KeyZ + 0.24f })
                Block(g, "Bracket", new Vector3(MaxX - 0.2f, y - 0.2f, z - 0.015f), new Vector3(MaxX, y - 0.03f, z + 0.015f), matWoodDark, false);
            Block(g, "Plate", new Vector3(MaxX - 0.012f, y + 0.3f, KeyZ - 0.16f), new Vector3(MaxX, y + 0.4f, KeyZ + 0.16f), matBrass, false);
            Label(g, "PlateText", new Vector3(MaxX - 0.014f, y + 0.35f, KeyZ), Quaternion.LookRotation(Vector3.right), new Vector2(0.3f, 0.09f), 0.55f,
                new Color(0.12f, 0.08f, 0.04f), "FRONT GATE", TMPro.TextAlignmentOptions.Center);

            // lying flat along the shelf
            var spot = Root("GateKeySpot", g, new Vector3(MaxX - 0.13f, y + 0.04f, KeyZ), 0f);
            spot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var key = Root("GateKey_StandIn", g, spot.transform.position, 0f);
            key.transform.rotation = spot.transform.rotation;
            var t = key.transform;
            Prim(PrimitiveType.Cube, "Stem", t, new Vector3(0f, -0.1f, 0f), new Vector3(0.025f, 0.23f, 0.025f), matBrass, 0);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "RingSide", t, new Vector3(s * 0.06f, 0.075f, 0f), new Vector3(0.025f, 0.15f, 0.025f), matBrass, 0);
                Prim(PrimitiveType.Cube, "RingBar", t, new Vector3(0f, 0.075f + s * 0.0625f, 0f), new Vector3(0.145f, 0.025f, 0.025f), matBrass, 0);
            }
            foreach (float ty in new[] { -0.13f, -0.19f })
                Prim(PrimitiveType.Cube, "Tooth", t, new Vector3(0.025f, ty, 0f), new Vector3(0.06f, 0.025f, 0.025f), matBrass, 0);
            var box = key.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.04f, 0f);
            box.size = new Vector3(0.19f, 0.36f, 0.07f);
            Grabbable(key, 0.15f);

            var keySpot = spot.AddComponent<GateKeySpot>();
            keySpot.standIn = key.GetComponent<XRGrabInteractable>();
            keySpot.taskGroup = EscapeGroup;
            keySpot.taskId = "get_gate_key";
            keySpot.foundMessage = "The key to the front gate. The gate is south of the house, at the end of the path.";
            keySpot.foundFeedback = Feedback(spot.transform, "FoundFeedback", Vector3.zero, "sfx_ding");
        }

        // --------------------------------------------------- lights and tunnel

        static GameObject BuildLightsAndTunnel()
        {
            var g = Group(cellar, "Lighting");
            var on = new GameObject("LightsOn");
            on.transform.SetParent(g, false);
            foreach (var p in new[] { new Vector3(3.2f, -0.75f, -2.0f), new Vector3(5.6f, -0.75f, -3.9f) })
            {
                Prim(PrimitiveType.Cylinder, "Cord", g, new Vector3(p.x, -0.45f, p.z), new Vector3(0.012f, 0.25f, 0.012f), matSoot, 0);
                Prim(PrimitiveType.Sphere, "Bulb", g, p, Vector3.one * 0.12f, matBulbOff, 0);
                Prim(PrimitiveType.Sphere, "BulbLit", on.transform, p, Vector3.one * 0.125f, matBulbOn, 0);
                RoomLight(on.transform, "CellarLight", p + Vector3.down * 0.1f, 8f, 5f).enabled = true;
            }

            // The doorway to the finale basement looks like plain wall until the power comes back.
            float tl = HouseGreyboxBuilder.TunnelX - HouseGreyboxBuilder.TunnelW * 0.5f, tr = tl + HouseGreyboxBuilder.TunnelW;
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Greybox_Wall.mat");
            falseWall = Block(g, "FalseWall", new Vector3(tl, FloorY, MinZ - HouseGreyboxBuilder.T), new Vector3(tr, FloorY + HouseGreyboxBuilder.TunnelH, MinZ), wallMat);
            NavIgnore(falseWall, true);

            on.SetActive(false);
            return on;
        }

        // ------------------------------------------------- fuse box and breaker

        static void BuildFuseBox(GameObject lightsOn)
        {
            // On the north wall beside the foot of the stair, facing south.
            var g = Group(cellar, "FuseBox");
            const float bx = 3.2f, by = FloorY + 1.35f, wz = MaxZ;
            var box = new GameObject("Box").transform;
            box.SetParent(g, false);
            Block(box, "Back", new Vector3(bx - 0.18f, by - 0.22f, wz - 0.02f), new Vector3(bx + 0.18f, by + 0.22f, wz), matSteel);
            Block(box, "Left", new Vector3(bx - 0.18f, by - 0.22f, wz - 0.09f), new Vector3(bx - 0.165f, by + 0.22f, wz - 0.02f), matSteel, false);
            Block(box, "Right", new Vector3(bx + 0.165f, by - 0.22f, wz - 0.09f), new Vector3(bx + 0.18f, by + 0.22f, wz - 0.02f), matSteel, false);
            Block(box, "Top", new Vector3(bx - 0.18f, by + 0.205f, wz - 0.09f), new Vector3(bx + 0.18f, by + 0.22f, wz - 0.02f), matSteel, false);
            Block(box, "Bottom", new Vector3(bx - 0.18f, by - 0.22f, wz - 0.09f), new Vector3(bx + 0.18f, by - 0.205f, wz - 0.02f), matSteel, false);
            foreach (float side in new[] { -0.045f, 0.045f })
                Block(box, "Clip", new Vector3(bx + side - 0.008f, by - 0.025f, wz - 0.05f), new Vector3(bx + side + 0.008f, by + 0.025f, wz - 0.02f), matBrass, false);
            Label(box, "Sign", new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector2(0.3f, 0.06f), 0.35f, new Color(0.9f, 0.8f, 0.2f), "FUSE", TMPro.TextAlignmentOptions.Center)
                .transform.position = new Vector3(bx, by + 0.15f, wz - 0.022f);
            // maintenance plate under the box
            Note(g, "Plate_Maintenance", new Vector3(bx + 0.2f, by - 0.32f, wz - 0.004f), Quaternion.LookRotation(Vector3.up, Vector3.back),
                new Vector2(0.5f, 0.07f), 0.085f, "Cellar lights: replace the fuse, then reset the breaker. \u2014 Maintenance",
                new Color(0.78f, 0.78f, 0.74f), new Color(0.08f, 0.08f, 0.08f), false);
            // plate behind the breaker
            Block(box, "BreakerPlate", new Vector3(bx + 0.42f, by - 0.16f, wz - 0.02f), new Vector3(bx + 0.58f, by + 0.16f, wz), matSteel, false);
            SetStatic(box.gameObject);

            // breaker: a knife switch, pulled out and down around the wall's X axis
            var lever = Root("Breaker", cellar, new Vector3(bx + 0.5f, by - 0.05f, wz - 0.03f), 0f);
            var tilt = Quaternion.Euler(-30f, 0f, 0f);
            Prim(PrimitiveType.Cube, "Arm", lever.transform, tilt * new Vector3(0f, 0.1f, 0f), new Vector3(0.025f, 0.2f, 0.025f), matBrass, 0, tilt);
            Prim(PrimitiveType.Sphere, "Grip", lever.transform, tilt * new Vector3(0f, 0.2f, 0f), Vector3.one * 0.06f, matRed, 0);
            var lc = lever.AddComponent<BoxCollider>();
            lc.center = new Vector3(0f, 0.1f, -0.06f);
            lc.size = new Vector3(0.08f, 0.26f, 0.18f);
            lever.AddComponent<XRSimpleInteractable>();
            var turn = lever.AddComponent<TurnHandle>();
            turn.mode = TurnHandle.Mode.Lever;
            turn.axis = Vector3.left;
            turn.minAngle = 0f;
            turn.maxAngle = 120f;
            turn.onThreshold = 0.6f;
            turn.toggleFeedback = Feedback(lever.transform, "ClunkFeedback", Vector3.zero, "sfx_switch");
            Tutorial(lever, "breaker", "The breaker. Grab the red grip and pull it down.", new Vector3(0.1f, 0.4f, -0.1f));

            // the fuse goes between the clips
            var slot = new GameObject("FuseSlot");
            slot.transform.SetParent(cellar, false);
            slot.transform.position = new Vector3(bx, by, wz - 0.1f);
            var zone = slot.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = 0.09f;
            var placed = new GameObject("FuseInBox");
            placed.transform.SetParent(cellar, false);
            placed.transform.position = new Vector3(bx, by, wz - 0.045f);
            FuseShape(placed.transform);
            placed.SetActive(false);

            var keyLock = slot.AddComponent<KeyLock>();
            keyLock.requiredTool = "fuse";
            keyLock.placed = placed;
            keyLock.handle = turn;
            keyLock.switchOn = new[] { lightsOn };
            keyLock.switchOff = new[] { falseWall };
            keyLock.missingHint = "Nothing happens. The fuse box is empty.";
            keyLock.insertedMessage = "The fuse is in. Now pull the breaker.";
            keyLock.openMessage = "The lights hum back on. Something in the south wall slides away.";
            keyLock.taskGroup = EscapeGroup;
            keyLock.taskId = "restore_power";
            keyLock.openEvent = "";
            keyLock.insertFeedback = Feedback(slot.transform, "FuseFeedback", Vector3.zero, "sfx_click");
            keyLock.openFeedback = Feedback(slot.transform, "PowerFeedback", Vector3.zero, "sfx_power");
            Tutorial(slot, "fuse_box", "The fuse box is empty. A fuse has to go between the clips.", new Vector3(0f, 0.4f, -0.1f));
        }
    }
}
