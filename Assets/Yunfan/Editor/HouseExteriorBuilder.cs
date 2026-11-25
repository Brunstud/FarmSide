using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using static Yunfan.EditorTools.BuildKit;

namespace Yunfan.EditorTools
{
    // Outside of the house: roof, gables, siding, front door, porch, chimney, shuttered windows.
    public static class HouseExteriorBuilder
    {
        const string GableMeshPath = "Assets/Yunfan/Models/House_Gable.asset";

        const float HX = HouseGreyboxBuilder.HalfX, HZ = HouseGreyboxBuilder.HalfZ;
        const float WallTop = HouseGreyboxBuilder.H + HouseGreyboxBuilder.T;
        const float Skin = 0.05f;        // siding thickness
        const float PlinthTop = 0.35f;
        const float Pitch = 30f;
        const float Overhang = 0.5f;
        const float RoofT = 0.15f;
        const float DeckTop = 0.02f;     // porch sits just above the ground so it does not flicker against it

        // Shuttered windows: position along the wall.
        static readonly float[] SouthShutters = { 3f, 5.5f };
        static readonly float[] NorthShutters = { -5.5f, -3f, 4f, 6f };
        static readonly float[] WestShutters = { -4.8f, -1.1f, 3f };
        static readonly float[] EastShutters = { -3f, 3f };
        const float SillY = HouseGreyboxBuilder.WindowSill, HeadY = HouseGreyboxBuilder.WindowTop, WinW = HouseGreyboxBuilder.WindowW;

        static Material siding, trim, roof, stone, shutter, doorMat, deck, brick, brass;

        public static Transform Build(Transform house)
        {
            Begin("[House]");
            siding = Lit("House_Siding", new Color(0.93f, 0.90f, 0.80f), 0.1f, 0f);
            trim = Lit("House_Trim", new Color(0.97f, 0.97f, 0.95f), 0.2f, 0f);
            roof = Lit("House_Roof", new Color(0.40f, 0.17f, 0.14f), 0.15f, 0f);
            stone = Lit("House_Stone", new Color(0.50f, 0.50f, 0.47f), 0.1f, 0f);
            shutter = Lit("House_Shutter", new Color(0.19f, 0.33f, 0.28f), 0.2f, 0f);
            doorMat = Lit("House_Door", new Color(0.36f, 0.22f, 0.13f), 0.25f, 0f);
            deck = Lit("House_Deck", new Color(0.50f, 0.38f, 0.25f), 0.15f, 0f);
            brick = Lit("House_Brick", new Color(0.55f, 0.27f, 0.20f), 0.1f, 0f);
            brass = Lit("House_Brass", new Color(0.80f, 0.62f, 0.25f), 0.6f, 0.8f);

            var g = new GameObject("Exterior").transform;
            g.SetParent(house, false);
            var fixedParts = new GameObject("Static").transform;
            fixedParts.SetParent(g, false);

            Roof(fixedParts);
            Siding(fixedParts);
            Porch(fixedParts);
            Chimney(fixedParts);
            foreach (float x in SouthShutters) ShutWindow(fixedParts, new Vector3(x, 0f, -HZ - Skin), 180f);
            foreach (float x in NorthShutters) ShutWindow(fixedParts, new Vector3(x, 0f, HZ + Skin), 0f);
            foreach (float z in WestShutters) ShutWindow(fixedParts, new Vector3(-HX - Skin, 0f, z), -90f);
            foreach (float z in EastShutters) ShutWindow(fixedParts, new Vector3(HX + Skin, 0f, z), 90f);
            SetStatic(fixedParts.gameObject);
            // nobody walks on the roof
            foreach (Transform t in fixedParts)
                if (t.name.StartsWith("Roof_") || t.name.StartsWith("Gable_") || t.name == "Porch_Roof" || t.name == "Porch_Beam" || t.name.StartsWith("Chimney"))
                    NavIgnore(t.gameObject, true);

            FrontDoor(g);

            float rise = HZ * Mathf.Tan(Pitch * Mathf.Deg2Rad);
            Debug.Log("[House] exterior parts=" + g.GetComponentsInChildren<MeshRenderer>().Length
                      + " colliders=" + g.GetComponentsInChildren<Collider>().Length
                      + " ridge height=" + (WallTop + rise + RoofT / Mathf.Cos(Pitch * Mathf.Deg2Rad)).ToString("F2")
                      + " roof footprint=" + ((HX + Overhang) * 2f).ToString("F1") + " x " + ((HZ + Overhang) * 2f).ToString("F1"));
            return g;
        }

        // ----------------------------------------------------------------- roof

        static void Roof(Transform p)
        {
            float tan = Mathf.Tan(Pitch * Mathf.Deg2Rad), lift = RoofT / Mathf.Cos(Pitch * Mathf.Deg2Rad);
            float ridgeY = WallTop + HZ * tan + lift;
            float eaveY = WallTop - Overhang * tan + lift;
            float width = (HX + Overhang) * 2f;
            Slab(p, "Roof_South", new Vector3(0f, ridgeY, 0f), new Vector3(0f, eaveY, -HZ - Overhang), width, RoofT, roof);
            Slab(p, "Roof_North", new Vector3(0f, ridgeY, 0f), new Vector3(0f, eaveY, HZ + Overhang), width, RoofT, roof);
            Block(p, "Roof_Ridge", new Vector3(-HX - Overhang, ridgeY - 0.12f, -0.14f), new Vector3(HX + Overhang, ridgeY + 0.05f, 0.14f), trim, false);

            var mesh = GableMesh();
            float rise = HZ * tan;
            foreach (float side in new[] { -1f, 1f })
            {
                var go = new GameObject(side < 0f ? "Gable_West" : "Gable_East");
                go.transform.SetParent(p, false);
                // unit prism: 1 wide along z, 1 high, 1 thick along x
                go.transform.position = new Vector3(side * (HX - HouseGreyboxBuilder.T * 0.5f + Skin * 0.5f), WallTop, 0f);
                go.transform.localScale = new Vector3(HouseGreyboxBuilder.T + Skin, rise, HZ * 2f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = siding;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = true;
                // round attic vent
                Prim(PrimitiveType.Cylinder, "Vent", p, new Vector3(side * (HX + Skin), WallTop + rise * 0.45f, 0f), new Vector3(0.7f, 0.02f, 0.7f), shutter, 0, Quaternion.Euler(0f, 0f, 90f));
            }
        }

        // Triangular prism saved as an asset so the prefab can reference it.
        static Mesh GableMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(GableMeshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "House_Gable" };
                AssetDatabase.CreateAsset(mesh, GableMeshPath);
            }
            mesh.Clear();
            Vector3 a = new Vector3(-0.5f, 0f, -0.5f), b = new Vector3(-0.5f, 0f, 0.5f), c = new Vector3(-0.5f, 1f, 0f);
            Vector3 d = new Vector3(0.5f, 0f, -0.5f), e = new Vector3(0.5f, 0f, 0.5f), f = new Vector3(0.5f, 1f, 0f);
            // every face has its own vertices so the shading stays flat
            mesh.vertices = new[] { a, b, c, d, f, e, a, c, f, d, b, e, f, c, a, d, e, b };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 6, 8, 9, 10, 11, 12, 10, 12, 13, 14, 15, 16, 14, 16, 17 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // --------------------------------------------------------------- siding

        static void Siding(Transform p)
        {
            float x0 = -HX - Skin, x1 = HX + Skin, zs = -HZ - Skin, zn = HZ + Skin;
            float dl = HouseGreyboxBuilder.FrontDoorX - HouseGreyboxBuilder.DoorW * 0.5f, dr = dl + HouseGreyboxBuilder.DoorW;
            float wl = HouseGreyboxBuilder.WindowX - WinW * 0.5f, wr = wl + WinW;

            // south face, cut around the living room window and the front door
            Block(p, "Siding_S0", new Vector3(x0, PlinthTop, zs), new Vector3(wl, WallTop, -HZ), siding, false);
            Block(p, "Siding_S1", new Vector3(wl, PlinthTop, zs), new Vector3(wr, SillY, -HZ), siding, false);
            Block(p, "Siding_S2", new Vector3(wl, HeadY, zs), new Vector3(wr, WallTop, -HZ), siding, false);
            Block(p, "Siding_S3", new Vector3(wr, PlinthTop, zs), new Vector3(dl, WallTop, -HZ), siding, false);
            Block(p, "Siding_S4", new Vector3(dl, HouseGreyboxBuilder.DoorH, zs), new Vector3(dr, WallTop, -HZ), siding, false);
            Block(p, "Siding_S5", new Vector3(dr, PlinthTop, zs), new Vector3(x1, WallTop, -HZ), siding, false);
            Block(p, "Siding_N", new Vector3(x0, PlinthTop, HZ), new Vector3(x1, WallTop, zn), siding, false);
            Block(p, "Siding_W", new Vector3(x0, PlinthTop, -HZ), new Vector3(-HX, WallTop, HZ), siding, false);
            Block(p, "Siding_E", new Vector3(HX, PlinthTop, -HZ), new Vector3(x1, WallTop, HZ), siding, false);

            // stone base, a little proud of the siding
            float b = Skin + 0.03f;
            Block(p, "Plinth_S0", new Vector3(-HX - b, 0f, -HZ - b), new Vector3(dl, PlinthTop, -HZ), stone, false);
            Block(p, "Plinth_S1", new Vector3(dr, 0f, -HZ - b), new Vector3(HX + b, PlinthTop, -HZ), stone, false);
            Block(p, "Plinth_N", new Vector3(-HX - b, 0f, HZ), new Vector3(HX + b, PlinthTop, HZ + b), stone, false);
            Block(p, "Plinth_W", new Vector3(-HX - b, 0f, -HZ), new Vector3(-HX, PlinthTop, HZ), stone, false);
            Block(p, "Plinth_E", new Vector3(HX, 0f, -HZ), new Vector3(HX + b, PlinthTop, HZ), stone, false);

            // corner boards
            float c = 0.12f;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    var corner = new Vector3(sx * (HX + Skin), 0f, sz * (HZ + Skin));
                    Block(p, "Corner", new Vector3(corner.x - c * 0.5f + sx * 0.02f, PlinthTop, corner.z - c * 0.5f + sz * 0.02f),
                        new Vector3(corner.x + c * 0.5f + sx * 0.02f, WallTop, corner.z + c * 0.5f + sz * 0.02f), trim, false);
                }

            // trim round the living room window and the front door; the door trim stays clear of the swinging leaf
            float t = 0.09f, zt = zs - 0.03f;
            Block(p, "WindowTrim_L", new Vector3(wl - t, SillY - t, zt), new Vector3(wl, HeadY + t, zs), trim, false);
            Block(p, "WindowTrim_R", new Vector3(wr, SillY - t, zt), new Vector3(wr + t, HeadY + t, zs), trim, false);
            Block(p, "WindowTrim_Top", new Vector3(wl, HeadY, zt), new Vector3(wr, HeadY + t, zs), trim, false);
            Block(p, "WindowTrim_Sill", new Vector3(wl - t - 0.03f, SillY - t, zt - 0.05f), new Vector3(wr + t + 0.03f, SillY - 0.03f, zs), trim, false);
            float dt = 0.12f, gap = 0.06f;
            Block(p, "DoorTrim_L", new Vector3(dl - gap - dt, 0f, zt), new Vector3(dl - gap, HouseGreyboxBuilder.DoorH + dt, zs), trim, false);
            Block(p, "DoorTrim_R", new Vector3(dr + gap, 0f, zt), new Vector3(dr + gap + dt, HouseGreyboxBuilder.DoorH + dt, zs), trim, false);
            Block(p, "DoorTrim_Top", new Vector3(dl - gap, HouseGreyboxBuilder.DoorH + 0.01f, zt), new Vector3(dr + gap, HouseGreyboxBuilder.DoorH + dt, zs), trim, false);
        }

        // ---------------------------------------------------------------- porch

        static void Porch(Transform p)
        {
            float cx = HouseGreyboxBuilder.FrontDoorX, half = 1.7f, front = -HZ - 1.7f;
            Block(p, "Porch_Deck", new Vector3(cx - half, 0f, front), new Vector3(cx + half, DeckTop, -HZ), deck);
            float topAtWall = 2.95f, topAtFront = 2.55f, t = 0.1f;
            Slab(p, "Porch_Roof", new Vector3(cx, topAtWall, -HZ - Skin), new Vector3(cx, topAtFront, front - 0.15f), half * 2f + 0.2f, t, roof);
            foreach (float s in new[] { -1f, 1f })
            {
                float px = cx + s * (half - 0.15f), pz = front + 0.15f;
                Block(p, "Porch_Post", new Vector3(px - 0.06f, DeckTop, pz - 0.06f), new Vector3(px + 0.06f, topAtFront - 0.05f, pz + 0.06f), trim);
            }
            Block(p, "Porch_Beam", new Vector3(cx - half, topAtFront - 0.17f, front + 0.09f), new Vector3(cx + half, topAtFront - 0.05f, front + 0.21f), trim, false);
        }

        // -------------------------------------------------------------- chimney

        static void Chimney(Transform p)
        {
            // outside the west wall, behind the living room fireplace
            float z = -2.95f, w = 0.6f, x0 = -HX - 0.7f, x1 = -HX - Skin;
            float top = WallTop + HZ * Mathf.Tan(Pitch * Mathf.Deg2Rad) + 0.4f;
            Block(p, "Chimney", new Vector3(x0, 0f, z - w), new Vector3(x1, top, z + w), brick);
            Block(p, "Chimney_Cap", new Vector3(x0 - 0.06f, top, z - w - 0.06f), new Vector3(x1 + 0.06f, top + 0.12f, z + w + 0.06f), stone, false);
        }

        // ------------------------------------------------------ shuttered window

        // wallPoint is on the outside face at ground level; yaw turns local +Z to point away from the house.
        static void ShutWindow(Transform p, Vector3 wallPoint, float yaw)
        {
            var g = Root("ShutWindow", p, wallPoint, yaw).transform;
            float w = WinW, h = HeadY - SillY, cy = (SillY + HeadY) * 0.5f, t = 0.08f;
            Prim(PrimitiveType.Cube, "Frame", g, new Vector3(0f, cy, 0.015f), new Vector3(w + t * 2f, h + t * 2f, 0.03f), trim, 0);
            Prim(PrimitiveType.Cube, "Sill", g, new Vector3(0f, SillY - t, 0.04f), new Vector3(w + t * 2f + 0.06f, 0.05f, 0.08f), trim, 0);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "Shutter", g, new Vector3(s * w * 0.25f, cy, 0.04f), new Vector3(w * 0.5f - 0.01f, h, 0.03f), shutter, 0);
                // two rails per leaf so it reads as a shutter and not a plain board
                foreach (float ry in new[] { cy - h * 0.3f, cy + h * 0.3f })
                    Prim(PrimitiveType.Cube, "Rail", g, new Vector3(s * w * 0.25f, ry, 0.06f), new Vector3(w * 0.5f - 0.06f, 0.06f, 0.015f), trim, 0);
            }
        }

        // ----------------------------------------------------------- front door

        static void FrontDoor(Transform p)
        {
            // The hinge sits inside the opening with room to spare, or the leaf would cut into the wall when it swings.
            float width = 1.12f, height = 2.03f, thick = 0.04f;
            float hingeX = HouseGreyboxBuilder.FrontDoorX - HouseGreyboxBuilder.DoorW * 0.5f + 0.05f;
            var door = Root("FrontDoor", p, new Vector3(hingeX, 0f, -HZ + HouseGreyboxBuilder.T * 0.5f), 0f);
            var leaf = Prim(PrimitiveType.Cube, "Leaf", door.transform, new Vector3(width * 0.5f, 0.05f + height * 0.5f, 0f), new Vector3(width, height, thick), doorMat, 1);
            foreach (float py in new[] { 0.55f, 1.45f })
                foreach (float sz in new[] { -1f, 1f })
                    Prim(PrimitiveType.Cube, "Panel", door.transform, new Vector3(width * 0.5f, py, sz * (thick * 0.5f + 0.004f)), new Vector3(width - 0.28f, 0.62f, 0.008f), deck, 0);
            foreach (float sz in new[] { -1f, 1f })
                Prim(PrimitiveType.Sphere, "Knob", door.transform, new Vector3(width - 0.1f, 1.02f, sz * (thick * 0.5f + 0.035f)), Vector3.one * 0.07f, brass, 0);

            HingedDoor(door, Vector3.zero, Vector3.up, -100f, 100f, 12f, false, leaf.GetComponent<Collider>());
            NavIgnore(door, true);
            door.AddComponent<NPCDoorSensor>();
            Tutorial(door, "room_door", "Grab the door and pull or push it open.", new Vector3(width - 0.1f, 1.45f, 0.2f), true);
            SaveProp(door);
        }

        // ---------------------------------------------------------------- helper

        // Sloped slab whose top face runs from top down to bottom.
        static void Slab(Transform p, string name, Vector3 top, Vector3 bottom, float width, float thick, Material mat)
        {
            Vector3 dir = (bottom - top).normalized;
            Vector3 normal = Vector3.Cross(dir, Vector3.Cross(Vector3.up, dir)).normalized;
            if (normal.y < 0f) normal = -normal;
            var go = Prim(PrimitiveType.Cube, name, p, Vector3.zero, new Vector3(width, thick, Vector3.Distance(top, bottom)), mat, 1, Quaternion.LookRotation(dir, normal));
            go.transform.position = (top + bottom) * 0.5f - normal * (thick * 0.5f);
        }
    }
}
