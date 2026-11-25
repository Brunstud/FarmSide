using System.Collections.Generic;
using System.IO;
using System.Text;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// P1: FarmSide/Tools/Build/Story/Assign BGM Clips — puts the music of Assets/Shicheng/Audio/BGM into the slots of Main's BGM_Player
    /// (StoryBgmController) and the Ending B song into CreditsConfig. Files are found by "file name contains keyword" (<see cref="BgmSlots"/>),
    /// never by a hard-coded full name. Idempotent, Undo-able, fills only what is empty (the old placeholder default clip is replaced by the
    /// day music); a missing file is only listed. Cues missing on the controller are added first (same logic as Fill Default BGM Cues).
    /// Save Main afterwards (the scene is marked dirty).
    /// </summary>
    public static class StoryBgmAssignMenu
    {
        const string Command = "FarmSide/Tools/Build/Story/Assign BGM Clips";
        const string Folder = "Assets/Shicheng/Audio/BGM";

        [MenuItem(Command, false, 1111)]
        static void Run()
        {
            var controller = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<StoryBgmController>() : null;
            if (controller == null) controller = Object.FindFirstObjectByType<StoryBgmController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                EditorUtility.DisplayDialog("Assign BGM Clips", "Open Main.unity (BGM_Player has the StoryBgmController) and try again.", "OK");
                return;
            }
            string report = Assign(controller);
            Debug.Log("[BGM] Assign BGM Clips:\n" + report, controller);
        }

        /// <summary>The assignment itself. Returns the report text (what was set, what was kept, what is missing).</summary>
        public static string Assign(StoryBgmController controller)
        {
            var paths = new List<string>();
            if (Directory.Exists(Folder))
                foreach (string file in Directory.GetFiles(Folder))
                    if (!file.EndsWith(".meta")) paths.Add(file.Replace('\\', '/'));

            var done = new StringBuilder();
            var missing = new List<string>();
            var source = controller.GetComponent<AudioSource>();

            // what Main refers to now (decides between the two 米塔 files)
            var referenced = new HashSet<string>();
            AddPath(referenced, controller.defaultClip);
            if (source != null) AddPath(referenced, source.clip);
            foreach (var c in controller.cues) if (c != null) AddPath(referenced, c.clip);

            Undo.RecordObject(controller, "Assign BGM Clips");
            if (source != null) Undo.RecordObject(source, "Assign BGM Clips");
            StoryBgmMenu.Fill(controller, out _);

            // B02 day / B04 night / B01 menu / spare clips
            string placeholder = BgmSlots.Pick(paths, BgmSlots.EndingAPlaceholder, referenced, "Lighting Moment");
            bool oldDefault = controller.defaultClip == null || (placeholder != null && AssetDatabase.GetAssetPath(controller.defaultClip) == placeholder);
            var day = Find(paths, BgmSlots.DefaultDay, missing);
            if (day != null && BgmSlots.MayAssign(controller.defaultClip == null, oldDefault, true))
            {
                if (controller.defaultClip != day) done.AppendLine("  B02 day (defaultClip) = " + day.name);
                controller.defaultClip = day;
                if (source != null && (source.clip == null || AssetDatabase.GetAssetPath(source.clip) == placeholder)) source.clip = day;
            }
            Set(ref controller.nightClip, Find(paths, BgmSlots.Night, missing), "B04 night (nightClip)", done);
            Set(ref controller.menuClip, Find(paths, BgmSlots.Menu, missing), "B01 menu (menuClip)", done);
            Set(ref controller.farmWorkAlt, Find(paths, BgmSlots.FarmWorkAlt, missing), "farmWorkAlt (spare)", done);
            Set(ref controller.gramophoneClip, Find(paths, BgmSlots.Gramophone, missing), "gramophoneClip (spare, no cue plays it)", done);

            // cue slots
            foreach (var slot in BgmSlots.Cues)
            {
                var cue = controller.cues.Find(c => c != null && c.name == slot.Cue);
                if (cue == null) { missing.Add("cue '" + slot.Cue + "' (Fill Default BGM Cues did not create it)"); continue; }
                if (cue.clip != null) { done.AppendLine($"  {slot.Cue}: already has '{cue.clip.name}', kept"); continue; }
                var clip = Find(paths, slot.Keyword, missing, referenced, slot.Fallback);
                if (clip == null) continue;
                cue.clip = clip;
                cue.volume = Mathf.Clamp01(controller.defaultVolume * slot.VolumeScale);
                if (slot.FadeIn >= 0f && cue.fadeIn < 0f) cue.fadeIn = slot.FadeIn;
                if (slot.FadeOut >= 0f && cue.fadeOut < 0f) cue.fadeOut = slot.FadeOut;
                done.AppendLine($"  {slot.Cue} = {clip.name} (volume {cue.volume:0.##})");
            }

            // Ending B song (CreditsConfig is in the Menu assembly: touched through SerializedObject)
            var song = Find(paths, BgmSlots.EndingB, missing);
            foreach (string guid in AssetDatabase.FindAssets("t:CreditsConfig"))
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null || song == null) continue;
                var so = new SerializedObject(asset);
                var prop = so.FindProperty("endingBSong");
                if (prop == null || prop.objectReferenceValue != null) { done.AppendLine("  Ending B song: already set in " + asset.name + ", kept"); continue; }
                prop.objectReferenceValue = song;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(asset);
                done.AppendLine("  Ending B song (" + asset.name + ".endingBSong) = " + song.name);
            }

            EditorUtility.SetDirty(controller);
            if (source != null) EditorUtility.SetDirty(source);
            if (controller.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);

            var report = new StringBuilder();
            report.AppendLine(done.Length > 0 ? done.ToString().TrimEnd() : "  (nothing to change)");
            if (missing.Count > 0)
            {
                report.AppendLine("  NOT FOUND in " + Folder + ":");
                foreach (string m in missing) report.AppendLine("    - " + m);
            }
            report.Append("  Save Main (and the Assets) now.");
            return report.ToString();
        }

        static AudioClip Find(List<string> paths, string keyword, List<string> missing, ICollection<string> referenced = null, string fallback = null)
        {
            string path = BgmSlots.Pick(paths, keyword, referenced, fallback);
            var clip = path != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(path) : null;
            if (clip == null) missing.Add("'" + keyword + "'");
            return clip;
        }

        static void Set(ref AudioClip field, AudioClip clip, string what, StringBuilder done)
        {
            if (clip == null) return;
            if (!BgmSlots.MayAssign(field == null, false, false)) { done.AppendLine("  " + what + ": already set, kept"); return; }
            field = clip;
            done.AppendLine("  " + what + " = " + clip.name);
        }

        static void AddPath(HashSet<string> set, Object asset)
        {
            if (asset == null) return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path)) set.Add(path);
        }
    }
}
