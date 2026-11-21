using FarmSide.Finale;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    static partial class MenuSceneBuilder
    {
        const string EndingSetPath = "Assets/Shicheng/Prefabs/EndingBSet.prefab";

        [MenuItem("FarmSide/Tools/Build/Finale/Setup Ending B Presentation", false, 1020)]
        static void SetupEndingPresentation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var finale = AssetDatabase.LoadAssetAtPath<FinaleConfig>("Assets/Shicheng/Finale/Data/FinaleConfig.asset");
            var menu = AssetDatabase.LoadAssetAtPath<MenuConfig>(ConfigPath);
            if (finale == null || menu == null || menu.credits == null)
                throw new System.InvalidOperationException("The existing FinaleConfig, MenuConfig and shared CreditsConfig are required.");
            if (finale.endingBSet != null) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EndingSetPath);
            if (prefab == null)
            {
                RequireUnusedPath(EndingSetPath);
                var scene = EditorSceneManager.NewPreviewScene();
                try
                {
                    var root = new GameObject("Ending B Set");
                    SceneManager.MoveGameObjectToScene(root, scene);
                    var source = root.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 1;
                    source.minDistance = 1;
                    source.maxDistance = 12;
                    var wood = Material("Finale_Wood");
                    var tape = Material("Finale_Hazard");
                    var nail = Material("Finale_DarkMetal");
                    float width = finale.entryDoorWidth, height = finale.entryDoorHeight;
                    // Negative local Z faces the cellar. Layer every strip in front of the closed leaf.
                    for (int i = 0; i < 13; i++)
                    {
                        float angle = (i % 2 == 0 ? 1 : -1) * (12 + i * 13 % 31);
                        float length = width * (1.02f + 0.05f * (i % 4));
                        var centre = new Vector3((i % 3 - 1) * width * 0.035f, height * (0.09f + i * 0.068f),
                            -finale.gateLeafDepth - i * 0.011f);
                        var rotation = Quaternion.Euler(0, 0, angle);
                        Strip("Rough board", centre, rotation, new Vector3(length, height * 0.07f, 0.045f), wood);
                        foreach (int side in new[] { -1, 1 })
                            Strip("Nail head", centre + rotation * new Vector3(side * length * 0.43f, 0, -0.027f),
                                rotation, new Vector3(0.022f, 0.022f, 0.012f), nail);
                    }
                    for (int i = 0; i < 7; i++)
                        Strip("Crossed seal", new Vector3((i % 3 - 1) * 0.03f, height * (0.15f + 0.113f * i),
                            -finale.gateLeafDepth - 0.19f - i * 0.003f), Quaternion.Euler(0, 0, (i % 2 == 0 ? 1 : -1) * (17 + i * 3)),
                            new Vector3(width * 1.22f, 0.045f, 0.006f), tape);
                    var board = Child(root.transform, "Basement Credits");
                    var player = BuildCredits(board, menu, 1.3f, 0.55f, -0.57f);
                    Strip("Credits backing", Vector3.zero, Quaternion.identity, new Vector3(1.24f, 1.05f, 0.025f), wood)
                        .SetParent(board, false);
                    player.transform.localPosition = new Vector3(0, 0, -0.02f);
                    board.gameObject.SetActive(false);
                    prefab = PrefabUtility.SaveAsPrefabAsset(root, EndingSetPath);
                    if (prefab == null) throw new System.InvalidOperationException("Could not save " + EndingSetPath);

                    Transform Strip(string label, Vector3 position, Quaternion rotation, Vector3 size, Material mat)
                    {
                        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        part.name = label;
                        part.transform.SetParent(root.transform, false);
                        part.transform.SetLocalPositionAndRotation(position, rotation);
                        part.transform.localScale = size;
                        part.GetComponent<Renderer>().sharedMaterial = mat;
                        Object.DestroyImmediate(part.GetComponent<Collider>());
                        return part.transform;
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            Undo.RecordObject(finale, "Assign Ending B presentation");
            finale.endingBSet = prefab;
            EditorUtility.SetDirty(finale);
            AssetDatabase.SaveAssetIfDirty(finale);
        }

        static Material Material(string name)
        {
            string path = $"Assets/Shicheng/Finale/Materials/{name}.mat";
            return AssetDatabase.LoadAssetAtPath<Material>(path) ?? throw new System.InvalidOperationException(path);
        }

        [MenuItem("FarmSide/Tools/Debug/Finale/Preview Ending A", false, 1020)]
        static void PreviewEndingA() => Object.FindAnyObjectByType<FinaleController>()?.PreviewEndingA();

        [MenuItem("FarmSide/Tools/Debug/Finale/Preview Ending B", false, 1020)]
        static void PreviewEndingB()
        {
            var finale = Object.FindAnyObjectByType<FinaleController>();
            var issue = finale != null ? finale.TryPreviewEnding(true) : "Load the Finale scene with FarmSide > Open All Scenes.";
            if (issue == null) return;
            Debug.LogWarning("[Finale] Preview Ending B: " + issue, finale);
            EditorUtility.DisplayDialog("Preview Ending B", issue, "OK");
        }

        [MenuItem("FarmSide/Tools/Debug/Finale/Preview Ending A", true)]
        [MenuItem("FarmSide/Tools/Debug/Finale/Preview Ending B", true)]
        static bool CanPreviewEnding() => Application.isPlaying && Object.FindAnyObjectByType<FinaleController>() != null;
    }
}
