using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Yunfan.EditorTools
{
    public static class IndoorSceneBuilder
    {
        const string ScenePath = "Assets/Yunfan/Scenes/Yunfan_Indoor.unity";
        const string HousePrefab = "Assets/Yunfan/Prefabs/House.prefab";
        const string HouseScene = "Assets/Yunfan/Sandbox/Yunfan_House.unity";
        const string HouseOutdoorScene = "Assets/Yunfan/Sandbox/Yunfan_House_Outdoor.unity";
        const string NavMeshPath ="Assets/Yunfan/Prefabs/House_NavMesh.asset";
        static readonly string[] RoomPrefabs =
        {
            "Assets/Yunfan/Prefabs/Kitchen.prefab",
            "Assets/Yunfan/Prefabs/Bedroom.prefab",
            "Assets/Yunfan/Prefabs/LivingRoom.prefab",
            "Assets/Yunfan/Prefabs/Study.prefab",
            "Assets/Yunfan/Prefabs/Cellar.prefab",
        };

        // Regenerates every room and then this scene, in one Unity run.
        [MenuItem("Tools/Yunfan/Build All Rooms")]
        public static void BuildAll()
        {
            KitchenBuilder.Build();
            BedroomBuilder.Build();
            LivingRoomBuilder.Build();
            StudyBuilder.Build();
            Build();
            BuildHouseSandbox();
        }

        // The finished house on its own, ready to play: rig, simulator, a stand-in clock, ground and a sun.
        [MenuItem("Tools/Yunfan/Build House Sandbox")]
        public static void BuildHouseSandbox()
        {
            HouseSandbox(HouseScene, false);
            HouseSandbox(HouseOutdoorScene, true);
        }

        // withOutdoor: no stand-in grass; the outdoor scene is loaded next to the house when play starts
        static void HouseSandbox(string scenePath, bool withOutdoor)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab);
            if (prefab == null) { Debug.LogError("[HouseSandbox] build the house first: " + HousePrefab); return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(prefab, scene);

            if (!withOutdoor)
            {
                // grass round the house; none under it, the cellar is down there
                var ground = new GameObject("Sandbox_Ground").transform;
                var grass = BuildKit.Lit("Sandbox_Grass", new Color(0.36f, 0.48f, 0.25f), 0.05f, 0f);
                float hx = HouseGreyboxBuilder.HalfX, hz = HouseGreyboxBuilder.HalfZ;
                BuildKit.Block(ground, "West", new Vector3(-40f, -0.2f, -45f), new Vector3(-hx, 0f, 25f), grass);
                BuildKit.Block(ground, "East", new Vector3(hx, -0.2f, -45f), new Vector3(40f, 0f, 25f), grass);
                BuildKit.Block(ground, "South", new Vector3(-hx, -0.2f, -45f), new Vector3(hx, 0f, -hz), grass);
                BuildKit.Block(ground, "North", new Vector3(-hx, -0.2f, hz), new Vector3(hx, 0f, 25f), grass);
            }

            var sun = new GameObject("Sandbox_Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.42f);

            // hallway: bedroom door to the west, study and cellar stair to the north-east
            var start = new Vector3(-0.3f, 0f, 2.5f);
            bool rig = HouseGreyboxBuilder.PlacePrefab(HouseGreyboxBuilder.XrOriginPrefab, start);
            bool sim = HouseGreyboxBuilder.PlacePrefab(HouseGreyboxBuilder.XrSimulatorPrefab, null);

            // stands in for Main's clock and the outdoor part
            var clockGo = new GameObject("Sandbox_Clock");
            clockGo.AddComponent<GameClock>().hour = 7f;
            clockGo.AddComponent<TimeRules>().rules = new[]
            {
                new TimeRules.Rule { eventId = "task_done:indoor_day1", jump = true, toHour = 20f, blendSeconds = 2f },
                new TimeRules.Rule { eventId = "task_done:sleep_day1", jump = true, toHour = 7f, blendSeconds = 2f },
                new TimeRules.Rule { eventId = "task_done:indoor_day2", jump = true, toHour = 20f, blendSeconds = 2f },
            };

            // Test panel on the hallway's north wall: what the story systems would normally send.
            BuildKit.Begin("[HouseSandbox]");
            var panel = new GameObject("Sandbox_Panel").transform;
            const float wallZ = 5.8f, py = 1.27f;
            BuildKit.Block(panel, "Board", new Vector3(-1.02f, 1.15f, wallZ - 0.03f), new Vector3(-0.18f, 1.56f, wallZ),
                BuildKit.Lit("Sandbox_Board", new Color(0.16f, 0.18f, 0.22f), 0.2f, 0f));
            var cap = BuildKit.Lit("Sandbox_Button", new Color(0.85f, 0.55f, 0.15f), 0.3f, 0f);
            var outOfWall = Quaternion.FromToRotation(Vector3.up, Vector3.back);
            string[] names = { "Next day", "Time", "Gramo", "Radio" };
            var buttons = new PressButton[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                float x = -0.87f + i * 0.18f;
                buttons[i] = BuildKit.Button(panel, "Button_" + names[i].Replace(" ", ""), new Vector3(x, py, wallZ - 0.03f), outOfWall, true, cap, "sfx_click");
                BuildKit.Label(panel, "Label_" + i, new Vector3(x, py + 0.09f, wallZ - 0.032f), Quaternion.identity, new Vector2(0.17f, 0.05f), 0.24f,
                    Color.white, names[i], TMPro.TextAlignmentOptions.Center);
            }
            var status = BuildKit.Label(panel, "Status", new Vector3(-0.6f, 1.49f, wallZ - 0.032f), Quaternion.identity, new Vector2(0.8f, 0.07f), 0.45f,
                new Color(1f, 0.9f, 0.3f), "Day 1   07:00", TMPro.TextAlignmentOptions.Center);
            var driver = clockGo.AddComponent<SandboxDriver>();
            driver.nextDay = buttons[0];
            driver.nextTime = buttons[1];
            driver.gramophone = buttons[2];
            driver.radio = buttons[3];
            driver.status = status;
            // Unseen walls. The cellar doorway leads nowhere without the finale scene; with the outdoor
            // scene loaded the player may step onto the porch and look, but not walk off into the farm.
            var barrier = new GameObject("Sandbox_Barrier").transform;
            float tx = HouseGreyboxBuilder.TunnelX, tw = HouseGreyboxBuilder.TunnelW;
            Wall(barrier, "TunnelEnd", new Vector3(tx - tw * 0.5f - 0.2f, -2.8f, -6.2f), new Vector3(tx + tw * 0.5f + 0.2f, -0.2f, -6.097f));
            if (withOutdoor)
            {
                float hz = HouseGreyboxBuilder.HalfZ;
                Wall(barrier, "PorchSouth", new Vector3(-1.8f, 0f, -hz - 1.8f), new Vector3(1.8f, 3f, -hz - 1.7f));
                Wall(barrier, "PorchWest", new Vector3(-1.8f, 0f, -hz - 1.7f), new Vector3(-1.7f, 3f, -hz));
                Wall(barrier, "PorchEast", new Vector3(1.7f, 0f, -hz - 1.7f), new Vector3(1.8f, 3f, -hz));
                driver.alsoLoad = new[] { "Zijian_Outdoor" };

                // the farm girl's model only, idling inside the front door; none of her behaviour
                var girl = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Shicheng/Characters/NPC_Farm.vrm");
                if (girl != null)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(girl, scene);
                    g.name = "Sandbox_Girl";
                    g.transform.SetPositionAndRotation(new Vector3(0f, 0f, -4.4f), Quaternion.identity);
                    var anim = g.GetComponentInChildren<Animator>(true);
                    if (anim != null)
                    {
                        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Shicheng/Menu/Generated/MenuKuriIdle.controller");
                        anim.applyRootMotion = false;
                    }
                    Debug.Log("[HouseSandbox] girl placed, animator=" + (anim != null) + " idle=" + (anim != null && anim.runtimeAnimatorController != null));
                }
                else Debug.LogWarning("[HouseSandbox] girl model not found");
            }

            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[HouseSandbox] scene saved=" + saved + " path=" + scenePath + " loads=" + string.Join(",", driver.alsoLoad) + " test buttons=" + buttons.Length + " XR Origin placed=" + rig + " at " + start + " simulator placed=" + sim);
        }

        [MenuItem("Tools/Yunfan/Build Indoor Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Remove what an earlier run generated; anything else in the scene is kept.
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            int kept = 0;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "Indoor_Root")
                {
                    // Keep where the house was placed by hand.
                    position = go.transform.position;
                    rotation = go.transform.rotation;
                    Object.DestroyImmediate(go);
                }
                else if (go.name == "Temp_Lights") Object.DestroyImmediate(go);
                else kept++;
            }

            // The whole house is one prefab; the scene holds a single instance of it under Indoor_Root.
            var house = HouseGreyboxBuilder.BuildShellInActiveScene();
            house.name = "House";
            var lights = GameObject.Find("Temp_Lights");
            if (lights != null)
            {
                lights.transform.SetParent(house.transform, false);
                // these rooms bring their own switched lights
                foreach (var n in new[] { "Light_Kitchen", "Light_Bedroom", "Light_Living_West", "Light_Living_East", "Light_Study", "Light_Cellar" })
                {
                    var l = lights.transform.Find(n);
                    if (l != null) Object.DestroyImmediate(l.gameObject);
                }
            }

            int rooms = 0;
            foreach (var path in RoomPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogError("[Indoor] room prefab not found: " + path);
                    continue;
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.transform.SetParent(house.transform, false);
                rooms++;
            }
            HouseExteriorBuilder.Build(house.transform);
            var ceiling = house.transform.Find("Ceiling");
            if (ceiling != null) BuildKit.NavIgnore(ceiling.gameObject, true);

            // Anchors the NPC walks to; blue arrow = the way she faces on arrival.
            var points = new GameObject("NPCPoints").transform;
            points.SetParent(house.transform, false);
            NpcPoint(points, "door_in", new Vector3(0f, 0f, -5f), 0f);
            NpcPoint(points, "kitchen_stove", new Vector3(3.56f, 0f, -1.45f), 0f);

            // The NPC must not use the secret door between study and kitchen: no NavMesh in that doorway.
            var block = new GameObject("NavBlock_SecretDoor");
            block.transform.SetParent(house.transform, false);
            block.transform.position = new Vector3(6.7f, 1.2f, 0f);
            var volume = block.AddComponent<NavMeshModifierVolume>();
            volume.size = new Vector3(1.6f, 2.6f, 0.5f);
            volume.center = Vector3.zero;
            volume.area = 1;    // built-in "Not Walkable"
            Debug.Log("[NavMesh] secret door block: area=" + volume.area + " (by name " + NavMesh.GetAreaFromName("Not Walkable") + ") enabled=" + volume.isActiveAndEnabled
                      + " size=" + volume.size + " volumes under house=" + house.GetComponentsInChildren<NavMeshModifierVolume>().Length);

            string nav = BakeNavMesh(house);
            PrefabUtility.SaveAsPrefabAssetAndConnect(house, HousePrefab, InteractionMode.AutomatedAction);

            var root = new GameObject("Indoor_Root");
            house.transform.SetParent(root.transform, false);
            root.transform.SetPositionAndRotation(position, rotation);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            var saved2 = AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab);
            Debug.Log("[Indoor] house prefab saved=" + (saved2 != null) + " path=" + HousePrefab
                      + " missing meshes=" + MissingMeshes(root));
            Debug.Log(nav);
            Debug.Log("[Indoor] scene saved=" + saved + " path=" + ScenePath + " rooms=" + rooms
                      + " other root objects kept=" + kept + " house position=" + position
                      + " colliders=" + root.GetComponentsInChildren<Collider>(true).Length
                      + " cameras=" + root.GetComponentsInChildren<Camera>(true).Length
                      + " directional lights=" + CountDirectional(root));
        }

        static void Wall(Transform parent, string name, Vector3 min, Vector3 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            go.AddComponent<BoxCollider>().size = max - min;
        }

        static void NpcPoint(Transform parent, string id, Vector3 pos, float yaw)
        {
            var go = new GameObject("NPCPoint_" + id);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<NPCPoint>().id = id;
        }

        // The surface sits on the prefab root, so the mesh follows the house wherever an instance is placed.
        static string BakeNavMesh(GameObject house)
        {
            var surface = house.AddComponent<NavMeshSurface>();
            surface.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;   // Humanoid
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            int layer = LayerMask.NameToLayer("Interactable");
            surface.layerMask = layer >= 0 ? ~(1 << layer) : ~0;
            surface.minRegionArea = 1f;     // drops the scraps on table tops and shelves
            // doors carry no obstacle: the NPC walks straight through them, open or shut
            var obstacles = house.GetComponentsInChildren<NavMeshObstacle>(true);
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);

            // Can the NPC get from the front door to each place?
            var sb = new System.Text.StringBuilder("[NavMesh] data=" + NavMeshPath
                + " vertices=" + NavMesh.CalculateTriangulation().vertices.Length + "\n");
            var from = new Vector3(0f, 0f, -5f);
            var places = new (string, Vector3)[]
            {
                ("porch", new Vector3(0f, 0f, -7f)), ("living", new Vector3(-3f, 0f, -3f)), ("kitchen", new Vector3(4.5f, 0f, -3f)),
                ("kitchen_stove", new Vector3(3.56f, 0f, -1.45f)), ("hallway", new Vector3(-0.5f, 0f, 2f)),
                ("bedroom", new Vector3(-4.5f, 0f, 2f)), ("study", new Vector3(4.5f, 0f, 2.5f)),
                ("stair landing", new Vector3(2f, 0f, 5.2f)), ("cellar", new Vector3(4f, -2.8f, -2.5f)),
                ("tunnel doorway", new Vector3(5.97f, -2.8f, -5.9f)),
            };
            bool start = NavMesh.SamplePosition(from, out var a, 1f, NavMesh.AllAreas);
            foreach (var (name, p) in places)
            {
                string result = "no mesh near it";
                if (start && NavMesh.SamplePosition(p, out var b, 1f, NavMesh.AllAreas))
                {
                    var path = new NavMeshPath();
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
                    result = path.status.ToString();
                }
                sb.AppendLine("[NavMesh] door_in -> " + name + ": " + result);
            }
            // exact spots the NPC has to stand on
            var spots = new (string, Vector3)[]
            {
                ("front of the sofa", new Vector3(-5.2f, 0f, -2.95f)), ("behind Chair_Kuri", new Vector3(4.75f, 0f, -4.85f)),
                ("secret doorway", new Vector3(6.65f, 0f, 0f)), ("study side of the secret door", new Vector3(6.65f, 0f, 0.8f)),
                ("kitchen side of the secret door", new Vector3(6.65f, 0f, -0.7f)), ("under the hatch, top of the stair", new Vector3(2f, 0f, 4.3f)),
            };
            foreach (var (name, p) in spots)
            {
                bool on = NavMesh.SamplePosition(p, out var hit, 0.3f, NavMesh.AllAreas);
                sb.AppendLine("[NavMesh] spot " + name + " " + p + ": " + (on ? "on the mesh, nearest " + hit.position.ToString("F2") : "OFF the mesh"));
            }
            if (NavMesh.SamplePosition(new Vector3(6.65f, 0f, -0.7f), out var k, 1f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(new Vector3(6.65f, 0f, 0.8f), out var s2, 1f, NavMesh.AllAreas))
            {
                var path = new NavMeshPath();
                NavMesh.CalculatePath(k.position, s2.position, NavMesh.AllAreas, path);
                float length = 0f;
                for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                sb.AppendLine("[NavMesh] kitchen -> study, secret door closed to her: " + path.status + " length=" + length.ToString("F2") + " m (through the door it would be 1.5)");
            }
            sb.AppendLine("[NavMesh] door obstacles=" + obstacles.Length);
            return sb.ToString();
        }

        static int MissingMeshes(GameObject root)
        {
            int n = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh == null) n++;
            return n;
        }

        static int CountDirectional(GameObject root)
        {
            int n = 0;
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Directional) n++;
            return n;
        }
    }
}
