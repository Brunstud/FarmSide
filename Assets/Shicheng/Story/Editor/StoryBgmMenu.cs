using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// I-C: FarmSide/Tools/Build/Story/Fill Default BGM Cues — fills the default cue names and start / end signals on the selected
    /// StoryBgmController (the one on Main's BGM_Player). Only fills what is missing: cues that already exist (by name) keep
    /// everything you set; empty start / end signals of an existing cue are filled. Clips are never assigned (drag them in yourself).
    /// </summary>
    public static class StoryBgmMenu
    {
        const string Command = "FarmSide/Tools/Build/Story/Fill Default BGM Cues";

        [MenuItem(Command, false, 1110)]
        static void Fill()
        {
            var controller = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<StoryBgmController>() : null;
            if (controller == null)
            {
                EditorUtility.DisplayDialog("Fill Default BGM Cues", "Select the object with a StoryBgmController (Main > BGM_Player) first.", "OK");
                return;
            }
            int added = Fill(controller, out int filled);
            Debug.Log($"[BGM] Fill Default BGM Cues: {added} cue(s) added, {filled} empty signal field(s) filled on '{controller.name}'. Assign a clip to every cue.", controller);
        }

        [MenuItem(Command, true)]
        static bool CanFill() => Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<StoryBgmController>() != null;

        /// <summary>The fill itself (Undo-able). Returns the number of cues added; <paramref name="filled"/> counts the empty fields filled in existing cues.</summary>
        public static int Fill(StoryBgmController controller, out int filled)
        {
            Undo.RecordObject(controller, "Fill Default BGM Cues");
            int added = 0;
            filled = 0;
            foreach (var d in StoryBgmController.DefaultCues)
            {
                var cue = controller.cues.Find(c => c != null && c.name == d.Name);
                if (cue == null)
                {
                    controller.cues.Add(new StoryBgmController.Cue
                    {
                        name = d.Name,
                        startSignal = d.Start,
                        endSignal = d.End,
                        priority = d.Priority,
                        layer = d.Layer,
                        holdSeconds = d.Hold,
                        loop = d.Loop,
                        restoreDefaultOnEnd = d.Restore,
                        volume = controller.defaultVolume,
                    });
                    added++;
                    continue;
                }
                if (cue.holdSeconds <= 0f && d.Hold > 0f) { cue.holdSeconds = d.Hold; filled++; }
                if (string.IsNullOrEmpty(cue.startSignal)) { cue.startSignal = d.Start; filled++; }
                if (string.IsNullOrEmpty(cue.endSignal)) { cue.endSignal = d.End; filled++; }
            }
            EditorUtility.SetDirty(controller);
            return added;
        }
    }
}
