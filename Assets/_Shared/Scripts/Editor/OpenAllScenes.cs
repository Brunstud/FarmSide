using UnityEditor;
using UnityEditor.SceneManagement;

public static class OpenAllScenes
{
    static readonly string[] Names = { "Main", "Shicheng_NPC", "Yunfan_Indoor", "Zijian_Outdoor", "Shicheng_Finale" };

    [MenuItem("FarmSide/Open All Scenes", false, 989)]
    static void Open()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        for (int i = 0; i < Names.Length; i++)
        {
            string path = FindScene(Names[i]);
            if (path == null) { UnityEngine.Debug.LogWarning($"Scene {Names[i]} not found"); continue; }
            EditorSceneManager.OpenScene(path, i == 0 ? OpenSceneMode.Single : OpenSceneMode.Additive);
        }
    }

    static string FindScene(string name)
    {
        foreach (var guid in AssetDatabase.FindAssets($"{name} t:Scene"))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == name) return p;
        }
        return null;
    }
}
