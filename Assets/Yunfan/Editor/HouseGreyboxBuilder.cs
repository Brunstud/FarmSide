using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Yunfan.EditorTools
{
    public static class HouseGreyboxBuilder
    {
        const string ScenePath = "Assets/Yunfan/Sandbox/Yunfan_Greybox.unity";
        const string MaterialFolder = "Assets/Yunfan/Materials";

        // Player rig for testing in the sandbox scene. Both prefabs are placed as-is.
        public const string XrOriginPrefab ="Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        public const string XrSimulatorPrefab ="Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator.prefab";
        static readonly Vector3 PlayerStart = new Vector3(0f, 0f, -4.5f); // living room, just inside the front door, facing +Z

        // Footprint and shared sizes (metres).
        public const float HalfX = 7.5f; // 15 m along X
        public const float HalfZ = 6f;   // 12 m along Z
        public const float T = 0.2f;     // wall and slab thickness
        public const float H = 3.2f;     // clear height of the ground floor
        public const float DoorW = 1.2f;
        public const float DoorH = 2.1f;

        // Partition centre lines.
        const float SplitZ = 0f;         // front row (living, kitchen) | back row
        const float KitchenX = 1.25f;    // living | kitchen
        const float BedroomX = -1.8f;    // bedroom | hallway
        const float StudyX = 2.6f;       // hallway | study

        // Door centres.
        public const float FrontDoorX = 0f;
        const float HallDoorX = -0.3f;   // living <-> hallway, clear of the stair opening
        const float KitchenDoorZ = -3f;
        const float BedroomDoorZ = 3f;
        const float StudyDoorZ = 5.2f;   // opens onto the landing at the top of the stair
        const float SecretDoorX = 6.7f;  // hidden door study <-> kitchen, at the east end of the partition

        // Living room window in the south wall, as wide as a door.
        public const float WindowX = -4f;
        public const float WindowW = DoorW;
        public const float WindowSill = 0.9f;
        public const float WindowTop = 2.0f;

        // Stair: one straight flight along the east wall of the hallway, running south
        // and passing under the front/back partition into the cellar.
        const float StairMinX = 1.5f, StairMaxX = 2.5f;
        const float StairTopZ = 4.6f;
        const float StairBottomZ = -0.1f;
        const float RailHeight = 1f;
        const float RailT = 0.1f;

        // Cellar (under the kitchen). Inner faces.
        const float CellarFloorY = -2.8f;
        const float CellarMinX = 1.5f, CellarMaxX = 7f, CellarMinZ = -5.6f, CellarMaxZ = -0.1f;

        // Opening in the cellar's south wall into the finale basement (measured from its saved scene).
        public const float TunnelX = 5.97f;
        public const float TunnelW = 1.54f;
        public const float TunnelH = 2.39f;
        const float TunnelFarZ = -6.097f;    // near face of the finale's entrance wall; a short sleeve closes the gap

        static Material floorMat, wallMat, ceilingMat, stairMat;

        [MenuItem("Tools/Yunfan/Build House Greybox")]
        public static void Build()
        {
            var root = CreateShell(PlayerStart, out bool rigPlaced, out bool simPlaced);
            var scene = root.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(BuildReport(root, saved)
                      + "[Greybox] XR Origin placed=" + rigPlaced + " at " + PlayerStart
                      + ", XR Device Simulator placed=" + simPlaced);
        }

        public static GameObject CreateShell(Vector3 playerStart, out bool rigPlaced, out bool simPlaced)
        {
            EnsureFolder("Assets/Yunfan", "Sandbox");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = BuildShellInActiveScene();
            rigPlaced = PlacePrefab(XrOriginPrefab, playerStart);
            simPlaced = PlacePrefab(XrSimulatorPrefab, null);

            // Flat ambient so the shell is readable without a sky or a sun.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.42f);
            return root;
        }

        public static GameObject BuildShellInActiveScene()
        {
            EnsureFolder("Assets/Yunfan", "Materials");
            floorMat = GetMaterial("Greybox_Floor", new Color(0.45f, 0.40f, 0.34f));
            wallMat = GetMaterial("Greybox_Wall", new Color(0.78f, 0.76f, 0.72f));
            ceilingMat = GetMaterial("Greybox_Ceiling", new Color(0.92f, 0.92f, 0.92f));
            stairMat = GetMaterial("Greybox_Stair", new Color(0.55f, 0.45f, 0.30f));

            var root = new GameObject("Indoor_Root");
            BuildFloor(Group(root, "Floor"));
            BuildCeiling(Group(root, "Ceiling"));
            BuildOuterWalls(Group(root, "Walls_Outer"));
            BuildInnerWalls(Group(root, "Walls_Inner"));
            BuildCellar(Group(root, "Cellar"));
            BuildStairs(Group(root, "Stairs"));
            BuildLights();
            return root;
        }

        public static bool PlacePrefab(string path, Vector3? position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("[Greybox] prefab not found: " + path);
                return false;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (position.HasValue) instance.transform.position = position.Value;
            return true;
        }

        // ---------------------------------------------------------------- floor

        static void BuildFloor(Transform p)
        {
            float y0 = -T, y1 = 0f;
            float holeMinZ = SplitZ + T * 0.5f; // the slab under the partition stays
            // The ground slab is split around the stair opening in the hallway.
            Box("Floor_West", p, new Vector3(-HalfX, y0, -HalfZ), new Vector3(StairMinX, y1, HalfZ), floorMat);
            Box("Floor_East", p, new Vector3(StairMaxX, y0, -HalfZ), new Vector3(HalfX, y1, HalfZ), floorMat);
            Box("Floor_StairSouth", p, new Vector3(StairMinX, y0, -HalfZ), new Vector3(StairMaxX, y1, holeMinZ), floorMat);
            Box("Floor_StairLanding", p, new Vector3(StairMinX, y0, StairTopZ), new Vector3(StairMaxX, y1, HalfZ), floorMat);
            // Ground outside the front door, 0.5 m out, level with the interior.
            Box("Floor_FrontDoorApron", p, new Vector3(FrontDoorX - 1.1f, y0, -HalfZ - 0.5f), new Vector3(FrontDoorX + 1.1f, y1, -HalfZ), floorMat);
        }

        static void BuildCeiling(Transform p)
        {
            Box("Ceiling", p, new Vector3(-HalfX, H, -HalfZ), new Vector3(HalfX, H + T, HalfZ), ceilingMat);
        }

        // ---------------------------------------------------------------- walls

        static void BuildOuterWalls(Transform p)
        {
            float southZ = -HalfZ + T * 0.5f;
            WallAlongX("Wall_South", p, southZ, -HalfX, HalfX, 0f, H, new[] { FrontDoorX, WindowX });
            // the window is cut like a door, then closed again below the sill
            Box("Wall_South_Sill", p, new Vector3(WindowX - WindowW * 0.5f, 0f, -HalfZ), new Vector3(WindowX + WindowW * 0.5f, WindowSill, -HalfZ + T), wallMat);
            Box("Wall_South_WindowTop", p, new Vector3(WindowX - WindowW * 0.5f, WindowTop, -HalfZ), new Vector3(WindowX + WindowW * 0.5f, DoorH, -HalfZ + T), wallMat);
            WallAlongX("Wall_North", p, HalfZ - T * 0.5f, -HalfX, HalfX, 0f, H, null);
            WallAlongZ("Wall_West", p, -HalfX + T * 0.5f, -HalfZ + T, HalfZ - T, 0f, H, null);
            WallAlongZ("Wall_East", p, HalfX - T * 0.5f, -HalfZ + T, HalfZ - T, 0f, H, null);
        }

        static void BuildInnerWalls(Transform p)
        {
            float inMinX = -HalfX + T, inMaxX = HalfX - T, inMinZ = -HalfZ + T, inMaxZ = HalfZ - T;
            WallAlongX("Wall_FrontBack", p, SplitZ, inMinX, inMaxX, 0f, H, new[] { HallDoorX, SecretDoorX });
            WallAlongZ("Wall_LivingKitchen", p, KitchenX, inMinZ, SplitZ - T * 0.5f, 0f, H, new[] { KitchenDoorZ });
            WallAlongZ("Wall_BedroomHall", p, BedroomX, SplitZ + T * 0.5f, inMaxZ, 0f, H, new[] { BedroomDoorZ });
            WallAlongZ("Wall_HallStudy", p, StudyX, SplitZ + T * 0.5f, inMaxZ, 0f, H, new[] { StudyDoorZ });
        }

        // --------------------------------------------------------------- cellar

        static void BuildCellar(Transform p)
        {
            float top = -T; // underside of the ground slab
            float y = CellarFloorY;
            float shaftNorth = StairTopZ + T; // outer face of the wall closing the stair shaft

            Box("Cellar_Floor", p, new Vector3(CellarMinX - T, y - T, CellarMinZ - T), new Vector3(CellarMaxX + T, y, CellarMaxZ + T), floorMat);
            // south wall, open towards the finale basement
            float tl = TunnelX - TunnelW * 0.5f, tr = TunnelX + TunnelW * 0.5f, tt = y + TunnelH;
            float sIn = CellarMinZ, sOut = CellarMinZ - T;
            Box("Cellar_Wall_South_0", p, new Vector3(CellarMinX - T, y, sOut), new Vector3(tl, top, sIn), wallMat);
            Box("Cellar_Wall_South_1", p, new Vector3(tr, y, sOut), new Vector3(CellarMaxX + T, top, sIn), wallMat);
            Box("Cellar_Wall_South_Lintel", p, new Vector3(tl, tt, sOut), new Vector3(tr, top, sIn), wallMat);
            Box("Tunnel_Floor", p, new Vector3(tl - T, y - T, TunnelFarZ), new Vector3(tr + T, y, sOut), floorMat);
            Box("Tunnel_Side_W", p, new Vector3(tl - T, y, TunnelFarZ), new Vector3(tl, tt, sOut), wallMat);
            Box("Tunnel_Side_E", p, new Vector3(tr, y, TunnelFarZ), new Vector3(tr + T, tt, sOut), wallMat);
            Box("Tunnel_Top", p, new Vector3(tl - T, tt, TunnelFarZ), new Vector3(tr + T, tt + T, sOut), wallMat);
            WallAlongZ("Cellar_Wall_East", p, CellarMaxX + T * 0.5f, CellarMinZ, CellarMaxZ + T, y, top, null);
            // West wall continues north as the west side of the stair shaft.
            WallAlongZ("Cellar_Wall_West", p, CellarMinX - T * 0.5f, CellarMinZ, shaftNorth, y, top, null);
            // North wall leaves the stair strip open.
            WallAlongX("Cellar_Wall_North", p, CellarMaxZ + T * 0.5f, StairMaxX, CellarMaxX, y, top, null);
            WallAlongZ("Shaft_Wall_East", p, StairMaxX + T * 0.5f, CellarMaxZ + T, shaftNorth, y, top, null);
            WallAlongX("Shaft_Wall_North", p, StairTopZ + T * 0.5f, StairMinX, StairMaxX, y, top, null);
        }

        static void BuildStairs(Transform p)
        {
            float midX = (StairMinX + StairMaxX) * 0.5f;
            Ramp("Stair_Flight", p, new Vector3(midX, 0f, StairTopZ), new Vector3(midX, CellarFloorY, StairBottomZ), StairMaxX - StairMinX);
            // Low wall guarding the open west side of the stair opening.
            Box("Stair_Rail", p, new Vector3(StairMinX - RailT, 0f, SplitZ + T * 0.5f), new Vector3(StairMinX, RailHeight, StairTopZ), wallMat);
        }

        // --------------------------------------------------------------- lights

        static void BuildLights()
        {
            var root = new GameObject("Temp_Lights");
            float y = H - 0.4f;
            PointLight(root.transform, "Light_Living_West", new Vector3(-5.2f, y, -2.95f), 10f);
            PointLight(root.transform, "Light_Living_East", new Vector3(-1f, y, -2.95f), 10f);
            PointLight(root.transform, "Light_Kitchen", new Vector3(4.3f, y, -2.95f), 11f);
            PointLight(root.transform, "Light_Bedroom", new Vector3(-4.6f, y, 2.95f), 11f);
            PointLight(root.transform, "Light_Hallway", new Vector3(-0.2f, y, 2.95f), 10f);
            PointLight(root.transform, "Light_Study", new Vector3(5f, y, 2.95f), 11f);
            PointLight(root.transform, "Light_Cellar", new Vector3(4.25f, -0.7f, -2.85f), 11f);
        }

        static void PointLight(Transform parent, string name, Vector3 pos, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = 6f;
            l.shadows = LightShadows.None;
            l.color = new Color(1f, 0.96f, 0.88f);
        }

        // -------------------------------------------------------------- helpers

        static Transform Group(GameObject root, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go.transform;
        }

        static GameObject Box(string name, Transform parent, Vector3 min, Vector3 max, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); // comes with a BoxCollider
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            go.transform.localScale = max - min;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        static void WallAlongX(string name, Transform parent, float centerZ, float x0, float x1, float y0, float y1, float[] doors)
        {
            float z0 = centerZ - T * 0.5f, z1 = centerZ + T * 0.5f;
            int i = 0;
            foreach (var seg in Split(x0, x1, doors))
                Box(name + "_" + (i++), parent, new Vector3(seg.x, y0, z0), new Vector3(seg.y, y1, z1), wallMat);
            if (doors == null) return;
            foreach (float d in doors)
                Box(name + "_Lintel", parent, new Vector3(d - DoorW * 0.5f, y0 + DoorH, z0), new Vector3(d + DoorW * 0.5f, y1, z1), wallMat);
        }

        static void WallAlongZ(string name, Transform parent, float centerX, float z0, float z1, float y0, float y1, float[] doors)
        {
            float x0 = centerX - T * 0.5f, x1 = centerX + T * 0.5f;
            int i = 0;
            foreach (var seg in Split(z0, z1, doors))
                Box(name + "_" + (i++), parent, new Vector3(x0, y0, seg.x), new Vector3(x1, y1, seg.y), wallMat);
            if (doors == null) return;
            foreach (float d in doors)
                Box(name + "_Lintel", parent, new Vector3(x0, y0 + DoorH, d - DoorW * 0.5f), new Vector3(x1, y1, d + DoorW * 0.5f), wallMat);
        }

        static List<Vector2> Split(float a, float b, float[] doors)
        {
            var result = new List<Vector2>();
            float cursor = a;
            if (doors != null)
            {
                var sorted = new List<float>(doors);
                sorted.Sort();
                foreach (float d in sorted)
                {
                    float d0 = d - DoorW * 0.5f, d1 = d + DoorW * 0.5f;
                    if (d0 - cursor > 0.001f) result.Add(new Vector2(cursor, d0));
                    cursor = d1;
                }
            }
            if (b - cursor > 0.001f) result.Add(new Vector2(cursor, b));
            return result;
        }

        static void Ramp(string name, Transform parent, Vector3 top, Vector3 bottom, float width)
        {
            Vector3 dir = (bottom - top).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 normal = Vector3.Cross(dir, side).normalized;
            if (normal.y < 0f) normal = -normal;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(dir, normal);
            go.transform.localScale = new Vector3(width, T, Vector3.Distance(top, bottom));
            go.transform.position = (top + bottom) * 0.5f - normal * (T * 0.5f);
            go.GetComponent<MeshRenderer>().sharedMaterial = stairMat;
            go.isStatic = true;
        }

        static Material GetMaterial(string name, Color color)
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
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
                AssetDatabase.CreateFolder(parent, child);
        }

        static string BuildReport(GameObject root, bool saved)
        {
            int boxes = root.GetComponentsInChildren<BoxCollider>().Length;
            int renderers = root.GetComponentsInChildren<MeshRenderer>().Length;
            float h = T * 0.5f;
            float inMinX = -HalfX + T, inMaxX = HalfX - T, inMinZ = -HalfZ + T, inMaxZ = HalfZ - T;
            var sb = new StringBuilder();
            sb.AppendLine("[Greybox] scene saved=" + saved + " path=" + ScenePath);
            sb.AppendLine("[Greybox] objects with renderer=" + renderers + " with BoxCollider=" + boxes);
            sb.AppendLine(Room("Living", inMinX, KitchenX - h, inMinZ, SplitZ - h));
            sb.AppendLine(Room("Kitchen", KitchenX + h, inMaxX, inMinZ, SplitZ - h));
            sb.AppendLine(Room("Bedroom", inMinX, BedroomX - h, SplitZ + h, inMaxZ));
            sb.AppendLine(Room("Hallway", BedroomX + h, StudyX - h, SplitZ + h, inMaxZ)
                          + " walkway width=" + (StairMinX - RailT - (BedroomX + h)).ToString("F1"));
            sb.AppendLine(Room("Study", StudyX + h, inMaxX, SplitZ + h, inMaxZ));
            sb.AppendLine(Room("Cellar", CellarMinX, CellarMaxX, CellarMinZ, CellarMaxZ)
                          + " floorY=" + CellarFloorY + " clearHeight=" + (-T - CellarFloorY));
            sb.AppendLine("[Greybox] secret door study<->kitchen: x " + (SecretDoorX - DoorW * 0.5f).ToString("F1")
                          + ".." + (SecretDoorX + DoorW * 0.5f).ToString("F1") + " on wall z=" + SplitZ.ToString("F1"));
            float run = StairTopZ - StairBottomZ;
            float headroom = -T - CellarFloorY * ((SplitZ + h - StairTopZ) / (StairBottomZ - StairTopZ));
            sb.AppendLine("[Greybox] stair run=" + run.ToString("F1")
                          + " slope=" + (Mathf.Atan2(-CellarFloorY, run) * Mathf.Rad2Deg).ToString("F1")
                          + " headroom under partition=" + headroom.ToString("F2"));
            return sb.ToString();
        }

        static string Room(string name, float x0, float x1, float z0, float z1)
        {
            return "[Greybox] " + name + ": x " + x0.ToString("F1") + ".." + x1.ToString("F1")
                   + ", z " + z0.ToString("F1") + ".." + z1.ToString("F1")
                   + " => " + (x1 - x0).ToString("F1") + " x " + (z1 - z0).ToString("F1") + " m";
        }
    }
}
