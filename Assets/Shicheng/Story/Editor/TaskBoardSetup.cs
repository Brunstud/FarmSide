using System.Linq;
using FarmSide.Menu;
using FarmSide.Story.Runtime;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// D3-D (D-18): FarmSide/Tools/Build/Story/Add Task Board. Idempotent, fill-missing only (nothing is removed or moved):
    ///   1. Prefabs/TaskBoard.prefab (dark panel + TextMeshPro text + TaskBoardView) is created when the file does not exist.
    ///   2. When the open / loaded Shicheng_NPC scene has no TaskBoardView yet and the StoryPoints "task_board" anchor is placed and
    ///      confirmed, one board is instantiated there (the anchor's blue axis = the side the text faces). An existing board, hand-placed
    ///      or not, is left exactly as it is. Undo-able; the scene is marked dirty, not saved.
    /// No reusable checklist UI exists in the teammates' folders (Yunfan's is a prop label inside Study.prefab), so this is the minimal TMP board.
    /// </summary>
    public static class TaskBoardSetup
    {
        const string PrefabFolder = "Assets/Shicheng/Prefabs";
        const string PrefabPath = PrefabFolder + "/TaskBoard.prefab";
        const string MaterialPath = PrefabFolder + "/TaskBoard.mat";
        const string PointId = "task_board";

        [MenuItem("FarmSide/Tools/Build/Story/Add Task Board", true)]
        static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("FarmSide/Tools/Build/Story/Add Task Board", false, 1024)]
        static void Run()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Shicheng", "Prefabs");
            var prefab = EnsurePrefab();
            if (prefab == null) return;

            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);

            var existing = Object.FindObjectsByType<TaskBoardView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (existing.Length > 0)
            {
                Debug.Log($"[TaskBoard] A task board is already in the scene ('{existing[0].name}' in {existing[0].gameObject.scene.name}); nothing changed.", existing[0]);
                return;
            }

            var marker = Object.FindObjectsByType<StoryPointPlacement>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p.PointId == PointId && p.gameObject.scene == scene);
            if (marker == null || !marker.Configured)
            {
                Debug.LogWarning($"[TaskBoard] Prefab {PrefabPath} is ready, but the StoryPoints '{PointId}' anchor " +
                                 (marker == null ? "is not in Shicheng_NPC (run Setup Story Points)." : "is not placed / confirmed yet: put it on an indoor wall (blue axis = text side, ~1.4 m high), Confirm Selected Story Points, then run this command again."));
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Add Task Board");
            instance.transform.SetPositionAndRotation(marker.transform.position, marker.transform.rotation);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[TaskBoard] Task board placed at '{PointId}'. Save the scene Shicheng_NPC.", instance);
        }

        static GameObject EnsurePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) return existing;

            var root = new GameObject("TaskBoard");
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localRotation = Quaternion.Euler(0f, 180f, 0f);   // Quad / TMP read from -Z: turn them so the text faces the anchor's +Z

            var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = "Panel";
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.transform.SetParent(visual, false);
            panel.transform.localScale = new Vector3(0.9f, 0.55f, 1f);
            var material = EnsureMaterial();
            if (material != null) panel.GetComponent<MeshRenderer>().sharedMaterial = material;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(visual, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.004f);   // in front of the panel (toward the reader)
            var text = textGo.AddComponent<TextMeshPro>();
            text.fontSize = 0.5f;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = new Color(0.95f, 0.93f, 0.85f);
            text.rectTransform.sizeDelta = new Vector2(0.82f, 0.48f);
            text.text = CommissionBoardText.Format(null);

            var view = root.AddComponent<TaskBoardView>();
            var so = new SerializedObject(view);
            so.FindProperty("text").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[TaskBoard] Created prefab {PrefabPath} (TMP text, up to 5 lines, green check + strikethrough for done lines).", prefab);
            return prefab;
        }

        static Material EnsureMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (existing != null) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;
            var color = new Color(0.16f, 0.12f, 0.09f);
            var material = new Material(shader) { name = "TaskBoard", color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }
    }
}
