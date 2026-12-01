using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Yunfan.EditorTools
{
    // Android build of the house demo: the house test scene plus the outdoor scene it loads.
    // The scene list is given here, so the project's shared Build Settings are left alone.
    public static class DemoBuild
    {
        const string Output = "../Builds/FarmSide_HouseDemo.apk";
        static readonly string[] Scenes =
        {
            "Assets/Yunfan/Sandbox/Yunfan_House_Outdoor.unity",   // first = the scene the app starts in
            "Assets/Zijian/Scenes/Zijian_Outdoor.unity",
        };

        [MenuItem("Tools/Yunfan/Build Demo APK")]
        public static void Apk()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Output,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log("[DemoBuild] result=" + s.result + " errors=" + s.totalErrors + " warnings=" + s.totalWarnings
                      + " size=" + (s.totalSize / (1024f * 1024f)).ToString("F1") + " MB output=" + s.outputPath);
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
