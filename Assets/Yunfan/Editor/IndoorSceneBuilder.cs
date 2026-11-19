using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Yunfan.EditorTools
{
    public static class IndoorSceneBuilder
    {
        const string ScenePath = "Assets/Yunfan/Scenes/Yunfan_Indoor.unity";
        const string HousePrefab = "Assets/Yunfan/Prefabs/House.prefab";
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
            Debug.Log("[Indoor] scene saved=" + saved + " path=" + ScenePath + " rooms=" + rooms
                      + " other root objects kept=" + kept + " house position=" + position
                      + " colliders=" + root.GetComponentsInChildren<Collider>(true).Length
                      + " cameras=" + root.GetComponentsInChildren<Camera>(true).Length
                      + " directional lights=" + CountDirectional(root));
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
