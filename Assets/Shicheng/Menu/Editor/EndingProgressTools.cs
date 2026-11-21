using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Menu
{
    static class EndingProgressTools
    {
        const string Prefix = "FarmSide/Tools/Debug/Progress/";

        [MenuItem(Prefix + "Log Free Roam State", false, 1020)]
        static void LogState() => UnityEngine.Object.FindAnyObjectByType<MenuSceneFlow>()?.LogFreeRoamState();

        [MenuItem(Prefix + "Simulate Unlocked Menu", false, 1020)]
        static void Simulate() => UnityEngine.Object.FindAnyObjectByType<MenuSceneFlow>()?.ToggleSimulatedUnlock();

        [MenuItem(Prefix + "Log Free Roam State", true)]
        [MenuItem(Prefix + "Simulate Unlocked Menu", true)]
        static bool HasPlaySession() => Application.isPlaying &&
            UnityEngine.Object.FindAnyObjectByType<MenuSceneFlow>() != null;

        [MenuItem(Prefix + "Reset M6 Completion Records", false, 1020)]
        static void ResetRecords()
        {
            if (!EditorUtility.DisplayDialog("Reset FarmSide M6 Completion Records",
                "This deletes the Ending A/B completion file for this Editor project and relocks the Revealed Menu and Farm Life on the next launch. " +
                "Story and team saves stay intact.\n\n" + MenuSceneFlow.EndingProgressPath, "Delete M6 Records", "Cancel")) return;
            try
            {
                File.Delete(MenuSceneFlow.EndingProgressPath);
                File.Delete(MenuSceneFlow.EndingProgressPath + ".tmp");
                File.Delete(MenuSceneFlow.EndingProgressPath + ".bak");
                UnityEngine.Object.FindAnyObjectByType<MenuSceneFlow>()?.ReloadEndingProgress();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[FarmSide] Could not reset M6 completion records. " + error.Message);
            }
        }
    }
}
