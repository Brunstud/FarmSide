using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Yunfan.EditorTools
{
    public static class IndoorSceneBuilder
    {
        const string ScenePath = "Assets/Yunfan/Scenes/Yunfan_Indoor.unity";
        static readonly string[] RoomPrefabs =
        {
            "Assets/Yunfan/Prefabs/Kitchen.prefab",
            "Assets/Yunfan/Prefabs/Bedroom.prefab",
            "Assets/Yunfan/Prefabs/LivingRoom.prefab",
        };

        // Regenerates every room and then this scene, in one Unity run.
        [MenuItem("Tools/Yunfan/Build All Rooms")]
        public static void BuildAll()
        {
            KitchenBuilder.Build();
            BedroomBuilder.Build();
            LivingRoomBuilder.Build();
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

            var root = HouseGreyboxBuilder.BuildShellInActiveScene();
            var lights = GameObject.Find("Temp_Lights");
            if (lights != null)
            {
                lights.transform.SetParent(root.transform, false);
                // these rooms bring their own switched lights
                foreach (var n in new[] { "Light_Kitchen", "Light_Bedroom", "Light_Living_West", "Light_Living_East" })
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
                instance.transform.SetParent(root.transform, false);
                rooms++;
            }

            root.transform.SetPositionAndRotation(position, rotation);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Indoor] scene saved=" + saved + " path=" + ScenePath + " rooms=" + rooms
                      + " other root objects kept=" + kept + " house position=" + position
                      + " colliders=" + root.GetComponentsInChildren<Collider>(true).Length
                      + " cameras=" + root.GetComponentsInChildren<Camera>(true).Length
                      + " directional lights=" + CountDirectional(root));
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
