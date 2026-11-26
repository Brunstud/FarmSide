using FarmSide.Story.Runtime;
using UnityEditor;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// Q2: FarmSide/Tools/Debug/Unlock Study. A toggle (EditorPrefs) that opens the study to the player's body even on Day 1 / Day 2
    /// before the night key, for testing the Day 2 night content. Read by StudyEntryBlocker only in the Editor (a build ignores it).
    /// </summary>
    static class StudyDebugMenu
    {
        const string Path = "FarmSide/Tools/Debug/Unlock Study";

        [MenuItem(Path, false, 1050)]
        static void Toggle() => EditorPrefs.SetBool(StudyEntryBlocker.DebugPref, !EditorPrefs.GetBool(StudyEntryBlocker.DebugPref, false));

        [MenuItem(Path, true)]
        static bool Validate()
        {
            UnityEditor.Menu.SetChecked(Path, EditorPrefs.GetBool(StudyEntryBlocker.DebugPref, false));
            return true;
        }
    }
}
