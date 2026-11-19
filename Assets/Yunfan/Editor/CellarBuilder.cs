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
        // Boarded doorway, a stand-in until the tunnel's real place is agreed. On the east wall for now.
        static readonly Vector3 TunnelCentre = new Vector3(MaxX, FloorY, -2.85f);
        static readonly Vector3 TunnelOut = Vector3.left;       // from the wall into the room

        static Transform cellar;

        public static Transform Build(Transform indoor)
        {
            cellar = new GameObject("Cellar").transform;
            cellar.SetParent(indoor, false);

            BuildHatch();
            BuildStorage();
            var lightsOn = BuildLightsAndTunnel();
            BuildFuseBox(lightsOn);

            Finish(cellar.gameObject);
            PrefabUtility.SaveAsPrefabAssetAndConnect(cellar.gameObject, PrefabPath, InteractionMode.AutomatedAction);
            report.AppendLine("[Cellar] prefab=" + PrefabPath + " tunnel stand-in at " + TunnelCentre);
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

            HingedDoor(hatch, Vector3.zero, Vector3.back, 0f, 90f, 15f, false, slab.GetComponent<Collider>(), gc);
            var obstacle = hatch.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(-width * 0.5f, 0f, 0f);
            obstacle.size = new Vector3(width, 0.2f, length);
            obstacle.carving = true;
            Tutorial(hatch, "trapdoor", "A cellar hatch. Grab the ring and lift it up towards the wall.", new Vector3(hx, 0.7f, hz), true);
            hatch.GetComponent<TutorialPopup>().distance = 2.5f;
        }

        // -------------------------------------------------------------- storage

        static void BuildStorage()
        {
            var g = Group(cellar, "Storage");
            FurnitureSized(g, "ShelfA", "bookcaseOpen", new Vector3(3.2f, FloorY, MinZ + 0.02f), new Vector3(1.2f, 1.8f, 0.4f), 180f);
            FurnitureSized(g, "ShelfB", "bookcaseOpen", new Vector3(4.5f, FloorY, MinZ + 0.02f), new Vector3(1.2f, 1.8f, 0.4f), 180f);
            FurnitureSized(g, "CrateA", "cardboardBoxClosed", new Vector3(5.6f, FloorY, -1.0f), new Vector3(0.7f, 0.6f, 0.7f));
            FurnitureSized(g, "CrateB", "cardboardBoxClosed", new Vector3(6.3f, FloorY, -0.9f), new Vector3(0.6f, 0.5f, 0.6f));
            FurnitureSized(g, "CrateC", "cardboardBoxOpen", new Vector3(1.6f, FloorY, MinZ + 0.1f), new Vector3(0.7f, 0.5f, 0.7f));
            FurnitureSized(g, "CrateD", "cardboardBoxClosed", new Vector3(3.6f, FloorY, -3.2f), new Vector3(0.8f, 0.7f, 0.8f));
            FurnitureSized(g, "Barrel", "trashcan", new Vector3(6.3f, FloorY, MinZ + 0.1f), new Vector3(0.5f, 0.8f, 0.5f));

            // the boarded doorway is always there; in the dark it is just hard to see
            var door = new GameObject("TunnelEntrance_Placeholder").transform;
            door.SetParent(cellar, false);
            door.position = TunnelCentre;
            door.rotation = Quaternion.LookRotation(TunnelOut);
            Prim(PrimitiveType.Cube, "Opening", door, new Vector3(0f, 1.05f, 0.025f), new Vector3(1.2f, 2.1f, 0.05f), matSoot, 1);
            float[] heights = { 0.35f, 0.8f, 1.25f, 1.7f };
            for (int i = 0; i < heights.Length; i++)
                Prim(PrimitiveType.Cube, "Board", door, new Vector3(0f, heights[i], 0.065f), new Vector3(1.4f, 0.16f, 0.03f), matPlank, 0,
                    Quaternion.Euler(0f, 0f, i % 2 == 0 ? 4f : -5f));
            SetStatic(door.gameObject);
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

            // finding the doorway only counts once the lights are on
            var spot = new GameObject("TunnelSpot");
            spot.transform.SetParent(on.transform, false);
            spot.transform.position = TunnelCentre + Vector3.up * 1.05f + TunnelOut * 0.1f;
            var find = spot.AddComponent<ViewpointReveal>();
            find.viewpoint = Marker(spot.transform, "Viewpoint", Vector3.zero);
            find.viewpoint.position = spot.transform.position + TunnelOut * 1.5f + Vector3.up * 0.5f;
            find.maxAngle = 45f;
            find.maxDistance = 2.5f;
            find.taskGroup = EscapeGroup;
            find.taskId = "find_tunnel";
            find.foundMessage = "Boards nailed over a doorway... This must be the tunnel on the map.";
            find.foundFeedback = Feedback(spot.transform, "FoundFeedback", Vector3.zero, "sfx_ding");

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
            keyLock.missingHint = "Nothing happens. The fuse box is empty.";
            keyLock.insertedMessage = "The fuse is in. Now pull the breaker.";
            keyLock.openMessage = "The lights hum back on.";
            keyLock.taskGroup = EscapeGroup;
            keyLock.taskId = "restore_power";
            keyLock.openEvent = "";
            keyLock.insertFeedback = Feedback(slot.transform, "FuseFeedback", Vector3.zero, "sfx_click");
            keyLock.openFeedback = Feedback(slot.transform, "PowerFeedback", Vector3.zero, "sfx_power");
            Tutorial(slot, "fuse_box", "The fuse box is empty. A fuse has to go between the clips.", new Vector3(0f, 0.4f, -0.1f));
        }
    }
}
