using System.IO;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    public static class CreateDemoOptions
    {
        [MenuItem("FarmSide/Story/Create or select DemoOptions")]
        static void Create()
        {
            const string folder = "Assets/Shicheng/Story/Demo/Resources";
            const string path = folder + "/DemoOptions.asset";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\','/'),"Resources");
            var options = AssetDatabase.LoadAssetAtPath<DemoOptions>(path);
            if (options == null)
            {
                options = ScriptableObject.CreateInstance<DemoOptions>();
                AssetDatabase.CreateAsset(options,path);
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = options;
        }
    }
}
