using System.Collections.Generic;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// I-C / V1.0: FarmSide/Tools/Build/Story/Fill Default BGM Cues — fills the default cue names and start / end signals on the selected
    /// StoryBgmController (the one on Main's BGM_Player). Only fills what is missing: cues that already exist (by name) keep
    /// everything you set; empty start / end signals of an existing cue are filled. Clips are never assigned here (Rebind BGM does that).
    /// A cue that still has the OLD default signals of an earlier version (<see cref="Legacy"/>) is migrated to the new defaults.
    /// With <c>overwrite</c> (Rebind BGM, Overwrite Conflicts) every default cue gets the default signals / priority / layer again.
    /// </summary>
    public static class StoryBgmMenu
    {
        const string Command = "FarmSide/Tools/Build/Story/Fill Default BGM Cues";

        /// <summary>Cues whose default signals changed: (cue, old start, old end). An untouched old default is replaced by the new one.</summary>
        static readonly (string Cue, string Start, string End)[] Legacy =
        {
            // V1.0: the Finale music has two halves now; "finale" (Nightmare Assembly Line) starts at finale:deep and give-up no longer ends it
            ("finale", "story:finale_enter", "story:finale_escaped|story:finale_returned|finale:give_up"),
        };

        [MenuItem(Command, false, 1110)]
        static void Fill()
        {
            var controller = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<StoryBgmController>() : null;
            if (controller == null)
            {
                EditorUtility.DisplayDialog("Fill Default BGM Cues", "Select the object with a StoryBgmController (Main > BGM_Player) first.", "OK");
                return;
            }
            var notes = new List<string>();
            int added = Fill(controller, out int filled, notes);
            Debug.Log($"[BGM] Fill Default BGM Cues: {added} cue(s) added, {filled} empty signal field(s) filled on '{controller.name}'. Assign a clip to every cue (Rebind BGM).\n" +
                      string.Join("\n", notes), controller);
        }

        [MenuItem(Command, true)]
        static bool CanFill() => Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<StoryBgmController>() != null;

        /// <summary>The fill itself (Undo-able). Returns the number of cues added; <paramref name="filled"/> counts the empty fields filled in existing cues.</summary>
        public static int Fill(StoryBgmController controller, out int filled, List<string> notes = null, bool overwrite = false)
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
                        startDelay = d.Delay,
                        volume = controller.defaultVolume,
                    });
                    notes?.Add("cue '" + d.Name + "' added");
                    added++;
                    continue;
                }
                bool legacy = false;
                foreach (var old in Legacy)
                    if (old.Cue == d.Name && cue.startSignal == old.Start && cue.endSignal == old.End) legacy = true;
                if (legacy || overwrite)
                {
                    bool differs = cue.startSignal != d.Start || cue.endSignal != d.End || cue.priority != d.Priority || cue.layer != d.Layer ||
                                   cue.holdSeconds != d.Hold || cue.loop != d.Loop || cue.restoreDefaultOnEnd != d.Restore || cue.startDelay != d.Delay;
                    if (differs)
                    {
                        cue.startSignal = d.Start;
                        cue.endSignal = d.End;
                        cue.priority = d.Priority;
                        cue.layer = d.Layer;
                        cue.holdSeconds = d.Hold;
                        cue.loop = d.Loop;
                        cue.restoreDefaultOnEnd = d.Restore;
                        cue.startDelay = d.Delay;
                        notes?.Add("cue '" + d.Name + "': signals reset to the defaults" + (legacy ? " (old default of an earlier version)" : ""));
                        filled++;
                    }
                    continue;
                }
                if (cue.holdSeconds <= 0f && d.Hold > 0f) { cue.holdSeconds = d.Hold; filled++; }
                if (cue.startDelay <= 0f && d.Delay > 0f) { cue.startDelay = d.Delay; filled++; }
                if (string.IsNullOrEmpty(cue.startSignal)) { cue.startSignal = d.Start; filled++; }
                if (string.IsNullOrEmpty(cue.endSignal)) { cue.endSignal = d.End; filled++; }
            }
            EditorUtility.SetDirty(controller);
            return added;
        }
    }
}
