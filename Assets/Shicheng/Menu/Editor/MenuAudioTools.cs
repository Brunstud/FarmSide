using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DeskSide.Avatar;
using DeskSide.Voice;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmSide.Menu
{
    /// <summary>
    /// V0.3 P2: FarmSide/Tools/Build/Menu/Assign Menu Music and Assign Menu Voices. Both only fill what is empty, are Undo-able and
    /// idempotent; a missing file is only a warning. Save the Menu scene (and the assets) afterwards.
    /// </summary>
    public static class MenuAudioTools
    {
        const string BgmFolder = "Assets/Shicheng/Audio/BGM";
        const string MainScene = "Assets/Scenes/Main.unity";
        /// <summary>Ambience stays clearly quieter than the Menu song (the M7 default 0.55 was authored before there was a Menu song).</summary>
        const float AmbienceCeiling = 0.3f;

        static IEnumerable<MenuConfig> Configs() =>
            AssetDatabase.FindAssets("t:MenuConfig").Select(g => AssetDatabase.LoadAssetAtPath<MenuConfig>(AssetDatabase.GUIDToAssetPath(g))).Where(c => c != null);

        // ------------------------------------------------------------------ Assign Menu Music

        [MenuItem("FarmSide/Tools/Build/Menu/Assign Menu Music", false, 1043)]
        static void AssignMusic()
        {
            var report = new StringBuilder();
            var paths = Directory.Exists(BgmFolder)
                ? Directory.GetFiles(BgmFolder).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToList() : new List<string>();
            var referenced = ReferencedByMain(paths);

            string initialPath = BgmSlots.Pick(paths, BgmSlots.Menu);
            // the SAME file as Main's ending_a cue: the one Main already references, else the "Lighting Moment" file
            string revealedPath = BgmSlots.Pick(paths, BgmSlots.EndingAPlaceholder, referenced, "Lighting Moment");
            var initial = initialPath != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(initialPath) : null;
            var revealed = revealedPath != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(revealedPath) : null;
            if (initial == null) Debug.LogWarning($"[Menu] No file with '{BgmSlots.Menu}' in its name under {BgmFolder}: menuMusicInitial stays empty.");
            if (revealed == null) Debug.LogWarning($"[Menu] No file with '{BgmSlots.EndingAPlaceholder}' in its name under {BgmFolder}: menuMusicRevealed stays empty.");

            int configs = 0;
            foreach (var config in Configs())
            {
                configs++;
                Undo.RecordObject(config, "Assign Menu Music");
                if (config.menuMusicInitial == null && initial != null) { config.menuMusicInitial = initial; report.AppendLine($"  {config.name}.menuMusicInitial = {initial.name}"); }
                if (config.menuMusicRevealed == null && revealed != null) { config.menuMusicRevealed = revealed; report.AppendLine($"  {config.name}.menuMusicRevealed = {revealed.name} ({revealedPath})"); }
                if (config.ambienceVolume > AmbienceCeiling)
                {
                    report.AppendLine($"  {config.name}.ambienceVolume {config.ambienceVolume:0.##} -> {AmbienceCeiling:0.##} (ambience stays under the Menu song)");
                    config.ambienceVolume = AmbienceCeiling;
                }
                EditorUtility.SetDirty(config);
            }
            AssetDatabase.SaveAssets();

            // the open Main's ending_a cue must hold the same clip, otherwise the hand-over restarts
            foreach (var controller in Object.FindObjectsByType<StoryBgmController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var cue = controller.cues.Find(c => c != null && c.name == "ending_a");
                if (cue == null || cue.clip == null || revealed == null || cue.clip == revealed) continue;
                Debug.LogWarning($"[Menu] Main's ending_a cue plays '{cue.clip.name}' but the Revealed Menu song is '{revealed.name}': the hand-over would restart. Use the same clip in both.", controller);
            }

            if (configs == 0) report.AppendLine("  No MenuConfig asset found.");
            else if (report.Length == 0) report.AppendLine("  (nothing to change)");
            Debug.Log("[Menu] Assign Menu Music:\n" + report + $"  Ending A / Revealed song file: {revealedPath ?? "(none)"}\n  Save the assets now.");
        }

        /// <summary>Files of the candidate list that Main already refers to (open controller, else the Main.unity text).</summary>
        static HashSet<string> ReferencedByMain(List<string> paths)
        {
            var set = new HashSet<string>();
            foreach (var controller in Object.FindObjectsByType<StoryBgmController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Add(set, controller.defaultClip);
                var source = controller.GetComponent<AudioSource>();
                if (source != null) Add(set, source.clip);
                foreach (var cue in controller.cues) if (cue != null) Add(set, cue.clip);
            }
            if (set.Count == 0 && File.Exists(MainScene))
            {
                string yaml = File.ReadAllText(MainScene);
                foreach (string path in paths)
                {
                    string guid = AssetDatabase.AssetPathToGUID(path);
                    if (!string.IsNullOrEmpty(guid) && yaml.Contains("guid: " + guid)) set.Add(path);
                }
            }
            return set;
        }

        static void Add(HashSet<string> set, Object asset)
        {
            if (asset == null) return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path)) set.Add(path);
        }

        // ------------------------------------------------------------------ Assign Menu Voices

        [MenuItem("FarmSide/Tools/Build/Menu/Assign Menu Voices", false, 1044)]
        static void AssignVoices()
        {
            var report = new StringBuilder();
            int assigned = 0, missing = 0, total = 0;
            foreach (var config in Configs())
            {
                Undo.RecordObject(config, "Assign Menu Voices");
                foreach (var line in config.AllLines())
                {
                    if (string.IsNullOrEmpty(line.id)) continue;
                    total++;
                    if (line.voice != null) continue;
                    var clip = FindVoice(line.id);
                    if (clip == null) { missing++; continue; }
                    line.voice = clip;
                    assigned++;
                    report.AppendLine($"  {line.id} <- {clip.name}");
                }
                EditorUtility.SetDirty(config);
            }
            AssetDatabase.SaveAssets();

            string lip = EnsureLipSync();
            Debug.Log($"[Menu] Assign Menu Voices: {assigned} assigned, {missing} of {total} lines have no voice file yet (they use subtitles only; export with Export TTS Script).\n{report}{lip}\n  Save the Menu scene and the assets now.");
        }

        static AudioClip FindVoice(string id)
        {
            foreach (string ext in StoryAudioPaths.Extensions)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(StoryAudioPaths.AssetFolder + "/" + id + ext);
                if (clip != null) return clip;
            }
            return null;
        }

        /// <summary>
        /// Lip sync (uLipSync + LipSyncDriver on the Menu voice source) is only built when a line has a voice; scenes generated before the
        /// voices existed lack it. Adds it to the open Menu scene when any Menu voice file exists and it is missing.
        /// </summary>
        static string EnsureLipSync()
        {
            if (!MenuIds().Any(id => FindVoice(id) != null)) return "  Lip sync: no Menu voice file yet, nothing to add.";
            var players = Object.FindObjectsByType<MenuKuriPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(p => p.GetComponentInChildren<NpcLinePlayer>(true) ?? p.GetComponentInParent<NpcLinePlayer>(true)).Where(p => p != null).ToList();
            if (players.Count == 0) return "  Lip sync: open Shicheng_Menu and run this again to check the lip sync.";
            var sb = new StringBuilder();
            foreach (var player in players)
            {
                var voice = player.speech != null ? player.speech.gameObject : null;
                if (voice == null) { sb.AppendLine("  Lip sync: the Menu line player has no voice source."); continue; }
                if (voice.GetComponent<LipSyncDriver>() != null) { sb.AppendLine("  Lip sync: already present."); continue; }
                var profile = AssetDatabase.LoadAssetAtPath<uLipSync.Profile>(
                    "Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample-Female.asset");
                if (profile == null) { sb.AppendLine("  Lip sync: the uLipSync profile is missing, voice and subtitles still play."); continue; }
                var lip = Undo.AddComponent<uLipSync.uLipSync>(voice);
                lip.profile = profile;
                var driver = Undo.AddComponent<LipSyncDriver>(voice);
                var so = new SerializedObject(driver);
                so.FindProperty("expressionController").objectReferenceValue = player.expressions;
                so.FindProperty("speechPlayer").objectReferenceValue = player.speech;
                so.FindProperty("lipSync").objectReferenceValue = lip;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(voice.scene);
                sb.AppendLine("  Lip sync: added to " + voice.name);
            }
            return sb.ToString().TrimEnd();
        }

        static IEnumerable<string> MenuIds() => MenuLineIds.All;

        /// <summary>For the scene builder: does any Menu line have a generated voice file (so lip sync is needed)?</summary>
        internal static bool AnyMenuVoiceFile() => MenuIds().Any(id => FindVoice(id) != null);
    }
}
