using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmSide.Menu
{
    static class OpenMenuScenes
    {
        const string Command = "FarmSide/Open Menu Scenes";

        [InitializeOnLoadMethod]
        static void TrackPlayIntent() => EditorApplication.playModeStateChanged += RecordPlayIntent;

        static void RecordPlayIntent(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;
            // The shared Open All Scenes command is identified by its scene setup.
            var menu = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(MenuSceneFlow.MenuPath);
            SavePlayIntent(menu.isLoaded ? FarmRunMode.Menu : FarmRunMode.SandboxGameplay);
        }

        static void SavePlayIntent(FarmRunMode mode) => SessionState.SetInt(MenuSceneFlow.PlayIntentKey, (int)mode);

        [MenuItem(Command, true)]
        static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        // Keep both scene commands in the same group, above the default tool priority of 1000.
        [MenuItem(Command, false, 988)]
        static void Open()
        {
            var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuSceneFlow.MenuPath);
            if (menu == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuSceneFlow.MainPath) == null)
            {
                Debug.LogError("[Menu] Main or Shicheng_Menu is missing. The open scenes were left unchanged.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EditorSceneManager.OpenScene(MenuSceneFlow.MainPath, OpenSceneMode.Single);
            var scene = EditorSceneManager.OpenScene(MenuSceneFlow.MenuPath, OpenSceneMode.Additive);
            SavePlayIntent(FarmRunMode.Menu);
            // Leave Main active in Edit Mode so its ExecuteAlways sky previews only Main.
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent<MenuController>(out _)) continue;
                Selection.activeGameObject = root;
                break;
            }
        }
    }
}
