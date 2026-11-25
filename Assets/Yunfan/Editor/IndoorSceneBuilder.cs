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
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab);
            if (prefab == null) { Debug.LogError("[HouseSandbox] build the house first: " + HousePrefab); return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(prefab, scene);

            // grass round the house; none under it, the cellar is down there
            var ground = new GameObject("Sandbox_Ground").transform;
            var grass = BuildKit.Lit("Sandbox_Grass", new Color(0.36f, 0.48f, 0.25f), 0.05f, 0f);
            float hx = HouseGreyboxBuilder.HalfX, hz = HouseGreyboxBuilder.HalfZ;
            BuildKit.Block(ground, "West", new Vector3(-40f, -0.2f, -45f), new Vector3(-hx, 0f, 25f), grass);
            BuildKit.Block(ground, "East", new Vector3(hx, -0.2f, -45f), new Vector3(40f, 0f, 25f), grass);
            BuildKit.Block(ground, "South", new Vector3(-hx, -0.2f, -45f), new Vector3(hx, 0f, -hz), grass);
            BuildKit.Block(ground, "North", new Vector3(-hx, -0.2f, hz), new Vector3(hx, 0f, 25f), grass);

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

            bool saved = EditorSceneManager.SaveScene(scene, HouseScene);
            AssetDatabase.SaveAssets();
            Debug.Log("[HouseSandbox] scene saved=" + saved + " path=" + HouseScene + " XR Origin placed=" + rig + " at " + start + " simulator placed=" + sim);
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
                sb.AppendLine("[NavMesh] kitchen -> study through the secret door: " + path.status + " length=" + length.ToString("F2") + " m (straight is 1.5)");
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
