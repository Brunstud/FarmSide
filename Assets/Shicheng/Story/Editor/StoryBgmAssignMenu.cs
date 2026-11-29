using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// P1 / V1.0: FarmSide/Tools/Audio/Rebind BGM — puts the music of Assets/Shicheng/Audio/BGM into the slots of Main's BGM_Player
    /// (StoryBgmController) and the Ending B song into CreditsConfig. Files are found by "file name contains keyword" (<see cref="BgmSlots"/>),
    /// never by a hard-coded full name, and only here in the Editor: the runtime uses the serialized clip references (no file search in a build).
    ///   - Idempotent and Undo-able. A second run changes nothing.
    ///   - Fills only what is empty. A slot that already holds the right clip is "same". A slot that holds ANOTHER clip is a conflict: kept (the
    ///     Inspector choice wins) and listed; the "(Overwrite Conflicts)" command replaces it, but only when the new file is unambiguous.
    ///   - A keyword that matches several files is never guessed: unless one of them is already bound to that very slot it is listed as ambiguous.
    ///   - A missing file is listed, never replaced by another song. Cues missing on the controller are added first (Fill Default BGM Cues logic).
    ///   - The report also lists: unused files, the house zone, the study gramophone source, import settings of long clips, duplicate controllers.
    /// Save Main (and the Assets) afterwards (the scene is marked dirty).
    /// </summary>
    public static class StoryBgmAssignMenu
    {
        const string Command = "FarmSide/Tools/Audio/Rebind BGM";
        const string OverwriteCommand = "FarmSide/Tools/Audio/Rebind BGM (Overwrite Conflicts)";
        const string StreamingCommand = "FarmSide/Tools/Audio/Set Long BGM To Streaming (Quest)";
        const string LegacyCommand = "FarmSide/Tools/Build/Story/Assign BGM Clips";
        const string Folder = "Assets/Shicheng/Audio/BGM";
        const string GramophonePrefab = "Assets/Yunfan/Prefabs/Props/Gramophone.prefab";
        /// <summary>Clips longer than this (seconds) that still decompress on load are reported (a 3-4 minute song is tens of MB in memory).</summary>
        const float StreamingSeconds = 20f;
        /// <summary>The volume the existing cues use; a freshly bound cue gets this x its slot scale.</summary>
        const float CueBaseVolume = 0.25f;
        static readonly string[] Extensions = { ".mp3", ".ogg", ".wav" };

        [MenuItem(Command, false, 1111)]
        static void RunFill() => Run(false);

        [MenuItem(OverwriteCommand, false, 1112)]
        static void RunOverwrite()
        {
            if (!EditorUtility.DisplayDialog("Rebind BGM (Overwrite Conflicts)",
                    "Slots that hold a different clip than the one the music list names are replaced (only when the new file is unambiguous). " +
                    "Cue signals of the default cues are reset to the defaults. Undo (Ctrl+Z) reverts it.", "Overwrite", "Cancel")) return;
            Run(true);
        }

        [MenuItem(LegacyCommand, false, 1113)]
        static void RunLegacy() => Run(false);

        static void Run(bool overwrite)
        {
            var controller = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<StoryBgmController>() : null;
            if (controller == null) controller = Object.FindFirstObjectByType<StoryBgmController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                EditorUtility.DisplayDialog("Rebind BGM", "Open Main.unity (BGM_Player has the StoryBgmController) and try again.", "OK");
                return;
            }
            string report = Assign(controller, overwrite);
            Debug.Log("[BGM] Rebind BGM" + (overwrite ? " (overwrite)" : "") + ":\n" + report, controller);
        }

        [MenuItem(StreamingCommand, false, 1114)]
        static void SetStreaming()
        {
            var changes = new List<(string Path, AudioImporter Importer)>();
            foreach (string path in ScanFolder(out _))
            {
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (importer == null || clip == null || clip.length <= StreamingSeconds) continue;
                if (importer.defaultSampleSettings.loadType != AudioClipLoadType.Streaming) changes.Add((path, importer));
            }
            if (changes.Count == 0) { Debug.Log("[BGM] Long BGM streaming: every clip longer than " + StreamingSeconds + " s already streams."); return; }
            if (!EditorUtility.DisplayDialog("Long BGM to Streaming",
                    changes.Count + " clip(s) longer than " + StreamingSeconds + " s are set to Load Type = Streaming (the files are not re-encoded; only their import settings change):\n\n" +
                    string.Join("\n", changes.Select(c => Path.GetFileName(c.Path))) + "\n\nThe Quest build then reads them from disk instead of holding them decompressed in memory.", "Apply", "Cancel")) return;
            foreach (var (path, importer) in changes)
            {
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.Streaming;
                settings.preloadAudioData = false;
                importer.defaultSampleSettings = settings;
                if (importer.ContainsSampleSettingsOverride("Android"))
                {
                    var android = importer.GetOverrideSampleSettings("Android");
                    android.loadType = AudioClipLoadType.Streaming;
                    android.preloadAudioData = false;
                    importer.SetOverrideSampleSettings("Android", android);
                }
                importer.SaveAndReimport();
            }
            Debug.Log("[BGM] Long BGM streaming: " + changes.Count + " clip(s) set to Streaming. Commit the .meta files with the audio.");
        }

        // ------------------------------------------------------------------ the rebinding

        sealed class Report
        {
            public readonly List<string> Bound = new List<string>(), Same = new List<string>(), Conflict = new List<string>(),
                Ambiguous = new List<string>(), Missing = new List<string>(), Notes = new List<string>(), Todo = new List<string>();
            public readonly HashSet<string> Used = new HashSet<string>();
        }

        /// <summary>The assignment itself. Returns the report text.</summary>
        public static string Assign(StoryBgmController controller, bool overwrite = false)
        {
            AssetDatabase.Refresh();
            var paths = ScanFolder(out var notImported);
            var rep = new Report();
            var source = controller.GetComponent<AudioSource>();

            Undo.RecordObject(controller, "Rebind BGM");
            if (source != null) Undo.RecordObject(source, "Rebind BGM");
            var fillNotes = new List<string>();
            StoryBgmMenu.Fill(controller, out _, fillNotes, overwrite);
            rep.Notes.AddRange(fillNotes);

            // ---- controller fields
            string placeholderFile = FileOf(controller.defaultClip);
            bool defaultIsPlaceholder = placeholderFile != null && BgmSlots.FileName(placeholderFile).IndexOf(BgmSlots.EndingAPlaceholder, System.StringComparison.OrdinalIgnoreCase) >= 0;
            var day = Bind(rep, paths, "B02 day indoors", "defaultClip", BgmSlots.DefaultDay, ref controller.defaultClip, overwrite, defaultIsPlaceholder);
            if (day != null && source != null && (source.clip == null || BgmSlots.FileName(AssetDatabase.GetAssetPath(source.clip)).IndexOf(BgmSlots.EndingAPlaceholder, System.StringComparison.OrdinalIgnoreCase) >= 0))
                source.clip = day;
            Bind(rep, paths, "B04 night", "nightClip", BgmSlots.Night, ref controller.nightClip, overwrite);
            Bind(rep, paths, "B01 menu", "menuClip", BgmSlots.Menu, ref controller.menuClip, overwrite);
            Bind(rep, paths, "Farm guide spare (Carefree)", "farmWorkAlt", BgmSlots.FarmWorkAlt, ref controller.farmWorkAlt, overwrite);
            Bind(rep, paths, "Study gramophone (Catch You Now)", "gramophoneClip", BgmSlots.Gramophone, ref controller.gramophoneClip, overwrite);
            foreach (string look in BgmSlots.GramophoneLookalikes)
                if (paths.Any(p => BgmSlots.FileName(p).IndexOf(look, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    rep.Ambiguous.Add("a file named like '" + look + "' exists: NOT bound (the list says 'Catch You Now'); tell me if it is the same song");

            // ---- cue slots
            foreach (var slot in BgmSlots.Cues)
            {
                var cue = controller.cues.Find(c => c != null && c.name == slot.Cue);
                if (cue == null) { rep.Missing.Add("cue '" + slot.Cue + "' (Fill Default BGM Cues did not create it)"); continue; }
                string keyword = slot.Cue == "farm_work" && controller.outdoorUsesAlt ? BgmSlots.FarmWorkAlt : slot.Keyword;
                bool fresh = cue.clip == null;
                var clip = Bind(rep, paths, "cue " + slot.Cue, "cues[" + slot.Cue + "].clip", keyword, ref cue.clip, overwrite);
                if (clip == null || cue.clip != clip) continue;
                if (fresh || overwrite)
                {
                    // a volume nobody tuned (the Fill default or the base) follows the slot; a tuned one is kept
                    if (Mathf.Approximately(cue.volume, controller.defaultVolume) || Mathf.Approximately(cue.volume, CueBaseVolume))
                        cue.volume = Mathf.Clamp01(CueBaseVolume * slot.VolumeScale);
                    if (slot.FadeIn >= 0f && cue.fadeIn < 0f) cue.fadeIn = slot.FadeIn;
                    if (slot.FadeOut >= 0f && cue.fadeOut < 0f) cue.fadeOut = slot.FadeOut;
                }
            }

            // ---- daytime outdoors = the farm-guide song (no second copy of the audio: the same clip)
            var farm = controller.cues.Find(c => c != null && c.name == "farm_work");
            AudioClip outdoorWanted = controller.outdoorUsesAlt ? controller.farmWorkAlt : (farm != null ? farm.clip : null);
            if (outdoorWanted == null) rep.Missing.Add("outdoor (daytime) song: neither the farm_work cue nor farmWorkAlt has a clip");
            else
            {
                bool fresh = controller.outdoorClip == null;
                var action = BgmSlots.Decide(fresh, controller.outdoorClip == outdoorWanted, overwrite);
                Record(rep, action, "Daytime outdoors", "outdoorClip", outdoorWanted, controller.outdoorClip);
                if (action == BgmSlots.SlotAction.Fill || action == BgmSlots.SlotAction.Overwrite)
                {
                    controller.outdoorClip = outdoorWanted;
                    if (farm != null && !controller.outdoorUsesAlt) controller.outdoorVolume = Mathf.Clamp01(farm.volume);
                }
            }

            // ---- Ending B song (CreditsConfig is in the Menu assembly: touched through SerializedObject)
            foreach (string guid in AssetDatabase.FindAssets("t:CreditsConfig"))
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                var prop = so.FindProperty("endingBSong");
                if (prop == null) continue;
                var current = prop.objectReferenceValue as AudioClip;
                var m = Resolve(rep, paths, "Ending B song (" + asset.name + ")", "endingBSong", BgmSlots.EndingB, current, overwrite, out var clip);
                if (clip == null) continue;
                var action = BgmSlots.Decide(current == null, current == clip, overwrite);
                Record(rep, action, "Ending B song", asset.name + ".endingBSong", clip, current);
                if (action == BgmSlots.SlotAction.Fill || action == BgmSlots.SlotAction.Overwrite)
                {
                    prop.objectReferenceValue = clip;
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(asset);
                }
            }

            // ---- dialogue ducking: 4-6 dB (the old default was 2 dB)
            if (controller.duckDb < 4f || controller.duckDb > 6f)
            {
                rep.Notes.Add("duckDb was " + controller.duckDb.ToString("0.#") + " dB -> 5 dB (target 4-6 dB while an NPC speaks)");
                controller.duckDb = 5f;
            }

            EditorUtility.SetDirty(controller);
            if (source != null) EditorUtility.SetDirty(source);
            if (controller.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);

            Checks(rep, controller, paths, notImported);
            return Format(rep);
        }

        static string Format(Report r)
        {
            var sb = new StringBuilder();
            void Section(string title, List<string> lines)
            {
                if (lines.Count == 0) return;
                sb.AppendLine(title + " (" + lines.Count + ")");
                foreach (string l in lines) sb.AppendLine("  " + l);
            }
            Section("BOUND now", r.Bound);
            Section("ALREADY RIGHT (unchanged)", r.Same);
            Section("CONFLICT: a different clip is bound, kept (use Overwrite Conflicts to replace)", r.Conflict);
            Section("AMBIGUOUS: several files match, nothing bound", r.Ambiguous);
            Section("NOT FOUND in " + Folder, r.Missing);
            Section("NOTES", r.Notes);
            Section("TO DO BY HAND", r.Todo);
            if (sb.Length == 0) sb.AppendLine("(nothing to change)");
            sb.Append("Save Main (and the Assets) now. Licence: commercial / game / film tracks are wired for production only; distribution rights are NOT verified.");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ slot helpers

        static AudioClip Bind(Report rep, List<string> paths, string label, string field, string keyword, ref AudioClip target, bool overwrite, bool targetIsPlaceholder = false)
        {
            var current = targetIsPlaceholder ? null : target;
            var m = Resolve(rep, paths, label, field, keyword, current, overwrite, out var clip);
            if (clip == null) return null;
            var action = BgmSlots.Decide(current == null, current == clip, overwrite);
            Record(rep, action, label, field, clip, current);
            if (action == BgmSlots.SlotAction.Fill || action == BgmSlots.SlotAction.Overwrite) target = clip;
            return clip;
        }

        static BgmSlots.Match Resolve(Report rep, List<string> paths, string label, string field, string keyword, AudioClip current, bool overwrite, out AudioClip clip)
        {
            clip = null;
            var referenced = new HashSet<string>();
            string own = FileOf(current);
            if (own != null) referenced.Add(own);
            var m = BgmSlots.Resolve(paths, keyword, referenced);
            switch (m.Kind)
            {
                case BgmSlots.MatchKind.None:
                    rep.Missing.Add(label + " -> " + field + ": no file contains '" + keyword + "'");
                    break;
                case BgmSlots.MatchKind.Ambiguous:
                    rep.Ambiguous.Add(label + " -> " + field + ": '" + keyword + "' matches " + string.Join(" | ", m.Candidates.Select(c => Path.GetFileName(c))));
                    break;
                default:
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(m.Path);
                    if (clip == null) rep.Missing.Add(label + " -> " + field + ": '" + m.Path + "' is not imported as an AudioClip yet (focus Unity / Assets > Refresh, run again)");
                    else rep.Used.Add(m.Path);
                    break;
            }
            return m;
        }

        static void Record(Report rep, BgmSlots.SlotAction action, string label, string field, AudioClip wanted, AudioClip current)
        {
            string line = label + " -> " + field + ": " + AssetDatabase.GetAssetPath(wanted);
            switch (action)
            {
                case BgmSlots.SlotAction.Fill: rep.Bound.Add(line); break;
                case BgmSlots.SlotAction.Overwrite: rep.Bound.Add(line + "   (replaced '" + (current != null ? current.name : "?") + "')"); break;
                case BgmSlots.SlotAction.Same: rep.Same.Add(line); break;
                default: rep.Conflict.Add(label + " -> " + field + ": holds '" + (current != null ? current.name : "?") + "', the list says '" + wanted.name + "'"); break;
            }
        }

        static string FileOf(Object asset) => asset == null ? null : AssetDatabase.GetAssetPath(asset);

        static List<string> ScanFolder(out List<string> notImported)
        {
            var paths = new List<string>();
            notImported = new List<string>();
            if (!AssetDatabase.IsValidFolder(Folder)) return paths;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }))
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            if (Directory.Exists(Folder))
                foreach (string file in Directory.GetFiles(Folder))
                {
                    string unified = file.Replace('\\', '/');
                    if (Extensions.Contains(Path.GetExtension(unified).ToLowerInvariant()) && !paths.Contains(unified)) notImported.Add(unified);
                }
            paths.Sort(System.StringComparer.Ordinal);
            return paths;
        }

        // ------------------------------------------------------------------ checks (reported, never changed)

        static void Checks(Report rep, StoryBgmController controller, List<string> paths, List<string> notImported)
        {
            foreach (string f in notImported) rep.Missing.Add("'" + Path.GetFileName(f) + "' is in the folder but not imported yet (Assets > Refresh, then run again)");

            int controllers = Object.FindObjectsByType<StoryBgmController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            if (controllers > 1) rep.Notes.Add("WARNING: " + controllers + " StoryBgmController objects in the open scenes (there must be exactly one: Main > BGM_Player)");
            if (controller.GetComponents<AudioSource>().Length > 1) rep.Notes.Add("WARNING: BGM_Player has several AudioSources (the second channel 'StoryBgm_B' is created at runtime; delete any extra one here)");

            foreach (var cue in controller.cues)
                if (cue != null && cue.clip == null && !string.IsNullOrEmpty(cue.startSignal) && cue.name != "gramophone" && cue.name != "reunion" && cue.name != "basement")
                    rep.Notes.Add("cue '" + cue.name + "' has no clip: it stays silent (the daily music plays there)");

            var unused = paths.Where(p => !rep.Used.Contains(p)).Select(p => Path.GetFileName(p)).ToList();
            if (unused.Count > 0) rep.Notes.Add("files not wired to any slot: " + string.Join(", ", unused) + "  (Spare list: " + string.Join(", ", BgmSlots.Spares) + ")");
            foreach (string spare in BgmSlots.Spares)
                if (!paths.Any(p => BgmSlots.FileName(p).IndexOf(spare, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    rep.Notes.Add("spare '" + spare + "' is not in the folder (not needed by any slot)");

            // import settings of the clips that are used
            var heavy = new List<string>();
            foreach (string path in rep.Used)
            {
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (importer == null || clip == null) continue;
                if (clip.length > StreamingSeconds && importer.defaultSampleSettings.loadType == AudioClipLoadType.DecompressOnLoad)
                    heavy.Add(Path.GetFileName(path) + " (" + clip.length.ToString("0") + " s, ~" + (clip.samples * (long)clip.channels * 2 / (1024 * 1024)) + " MB decompressed)");
            }
            if (heavy.Count > 0)
                rep.Todo.Add("Quest memory: " + heavy.Count + " long clip(s) decompress on load: " + string.Join("; ", heavy) + ". Run Set Long BGM To Streaming (Quest) after checking them. Check every looping song's first/last seconds for a gap (MP3 encoders add padding).");

            // the house zone (indoor / outdoor music)
            var house = Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(z => z.ZoneId != null && z.ZoneId.Trim() == controller.houseZoneId.Trim());
            if (house == null) rep.Todo.Add("Indoor / outdoor music needs the '" + controller.houseZoneId + "' StoryZone (not in the open scenes): open Shicheng_NPC, run FarmSide/Tools/Build/NPC/Add Farmhouse Zone (Indoor BGM), size its boxes over EVERY room of the house (floor to ceiling), Confirm Selected Story Zones, save. Until then the indoor song plays everywhere.");
            else if (!house.Configured) rep.Todo.Add("'" + controller.houseZoneId + "' exists but is not confirmed: size it over the whole farmhouse, select it, run Confirm Selected Story Zones, save Shicheng_NPC (the music ignores it until then).");

            // Yunfan's gramophone (reported only: his prefab / scene object)
            var sourceClip = GramophoneClip();
            if (controller.gramophoneClip != null && sourceClip != null && sourceClip != controller.gramophoneClip)
                rep.Todo.Add("Yunfan's Gramophone AudioSource holds '" + sourceClip.name + "', not '" + controller.gramophoneClip.name + "' (his object: ask first)");
            else if (sourceClip == null)
                rep.Todo.Add("Yunfan's Gramophone AudioSource has no clip: drag '" + (controller.gramophoneClip != null ? controller.gramophoneClip.name : "Catch You Now") + "' onto it (his prefab " + GramophonePrefab + " or the scene object); StudyGramophoneTrigger only raises study_gramophone:play / stop.");
        }

        static AudioClip GramophoneClip()
        {
            foreach (var g in Object.FindObjectsByType<Yunfan.Gramophone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var s = g.GetComponent<AudioSource>();
                if (s != null && s.clip != null) return s.clip;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GramophonePrefab);
            var ps = prefab != null ? prefab.GetComponentInChildren<AudioSource>(true) : null;
            return ps != null ? ps.clip : null;
        }
    }
}
