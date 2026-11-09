using UnityEditor;
using UnityEditor.SceneManagement;

public static class OpenAllScenes
{
    [MenuItem("FarmSide/Open All Scenes")]
    static void Open()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene($"Assets/Scenes/{SceneBootstrap.MainScene}.unity", OpenSceneMode.Single);
        foreach (var s in SceneBootstrap.Scenes)
            EditorSceneManager.OpenScene($"Assets/Scenes/{s}.unity", OpenSceneMode.Additive);
    }
}