using System.Collections.Generic;
using System.IO;
using System.Text;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Story.EditorTools
{
    /// <summary>FarmSide/Story menus: story script validation.</summary>
    public static class StoryMenus
    {
        const string SearchRoot = "Assets/Shicheng";
        const string DataFolder = "Assets/Shicheng/Story/Data";
        const string LinesPath = DataFolder + "/lines.csv";
        // P2
        const string SchedulePath = DataFolder + "/schedule.csv";
        const string RoutesPath = DataFolder + "/routes.csv";
        const string ActivitiesPath = DataFolder + "/activities.csv";
        const string ConfigPath = DataFolder + "/NpcStatsConfig.asset";
        // P3a
        internal const string RewardsPath = DataFolder + "/rewards.csv";
        internal const string ManifestPath = StoryAudioPaths.ExportFolder + "/tts_manifest.json";

        /// <summary>
        /// P3a: every .story under Assets/Shicheng (and lines.csv when withLines) read straight from disk.
        /// assetOf maps the file names used in messages to asset paths.
        /// </summary>
        internal static StoryLibrary LoadLibraryFromDisk(bool withLines, Dictionary<string, string> assetOf, out int scriptCount)
        {
            var lib = new StoryLibrary();
            if (withLines)
            {
                if (File.Exists(LinesPath))
                {
                    lib.LoadLines(File.ReadAllText(LinesPath), "lines.csv");
                    assetOf["lines.csv"] = LinesPath;
                }
                else
                {
                    lib.Issues.Add(new StoryError("lines.csv", 0, $"line table not found at {LinesPath}"));
                }
            }

            var files = Directory.GetFiles(SearchRoot, "*.story", SearchOption.AllDirectories);
            scriptCount = 0;
            foreach (var f in files)
            {
                string path = f.Replace('\\', '/');
                if (path.StartsWith("Assets/Shicheng/Story/Tests/", System.StringComparison.Ordinal)) continue;
                scriptCount++;
                string name = Path.GetFileName(path);
                if (assetOf.ContainsKey(name)) Debug.LogWarning($"[Story] Two scripts named {name}; messages will be ambiguous ({path}).");
                assetOf[name] = path;
                lib.AddScript(name, File.ReadAllText(path));
            }
            return lib;
        }

        /// <summary>P3a: ids (file names without extension) of the clips in Resources/StoryAudio.</summary>
        internal static HashSet<string> VoiceFileIds()
        {
            var set = new HashSet<string>();
            if (!Directory.Exists(StoryAudioPaths.AssetFolder)) return set;
            foreach (var f in Directory.GetFiles(StoryAudioPaths.AssetFolder))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (System.Array.IndexOf(StoryAudioPaths.Extensions, ext) >= 0) set.Add(Path.GetFileNameWithoutExtension(f));
            }
            return set;
        }

        /// <summary>P3a: does the line have a clip (audio column path under Resources, or StoryAudio/&lt;id&gt;)?</summary>
        internal static System.Func<LineEntry, bool> HasVoice(HashSet<string> voiceIds) => line =>
            voiceIds.Contains(line.Id) || (!string.IsNullOrEmpty(line.Audio) && Resources.Load<AudioClip>(line.Audio) != null);

        internal static TtsManifest LoadManifest() =>
            File.Exists(ManifestPath) ? TtsManifest.FromJson(File.ReadAllText(ManifestPath)) : new TtsManifest();

        // ------------------------------------------------------------------ Validate All Scripts

        [MenuItem("FarmSide/Tools/Validation/Story/Validate All Scripts", false, 1020)]
        public static void ValidateAllScripts()
        {
            var assetOf = new Dictionary<string, string>();   // file name in messages -> asset path (for Console pinging)
            var lib = LoadLibraryFromDisk(true, assetOf, out int scriptCount);

            var points = CollectPointIds();
            var issues = StoryValidator.Validate(lib, points.Count > 0 ? points : null, p => Resources.Load<AudioClip>(p) != null);

            // P2: routine tables
            var routine = LoadRoutine(issues, assetOf);
            var config = AssetDatabase.LoadAssetAtPath<NpcStatsConfig>(ConfigPath);
            routine.Validate(points.Count > 0 ? points : null, issues, config != null ? config.settings.sleepPoint : null);

            // P3a: rewards table, CSV encoding, voices
            if (File.Exists(RewardsPath))
            {
                RewardTable.Parse(File.ReadAllText(RewardsPath), "rewards.csv", issues);
                assetOf["rewards.csv"] = RewardsPath;
            }
            foreach (var f in Directory.GetFiles(DataFolder, "*.csv", SearchOption.AllDirectories))
            {
                string path = f.Replace('\\', '/');
                if (!TextEncodingCheck.IsValidUtf8(File.ReadAllBytes(path)))
                {
                    string name = Path.GetFileName(path);
                    assetOf[name] = path;
                    issues.Add(new StoryError(name, 0, TextEncodingCheck.Utf8Hint));
                }
            }
            var voiceIds = VoiceFileIds();
            issues.AddRange(VoiceCheck.Validate(lib.Lines, HasVoice(voiceIds), voiceIds, LoadManifest()));

            int errors = StoryValidator.CountErrors(issues);
            int warnings = issues.Count - errors;

            foreach (var e in issues)
            {
                Object context = assetOf.TryGetValue(e.File ?? "", out var assetPath) ? AssetDatabase.LoadMainAssetAtPath(assetPath) : null;
                if (e.IsError) Debug.LogError("[Story] " + e, context);
                else Debug.LogWarning("[Story] " + e, context);
            }

            var sb = new StringBuilder();
            sb.Append($"{scriptCount} script(s), {lib.Tasks.Count} task(s), {lib.Lines.Count} line(s) ({lib.InlineLines.Count} inline), " +
                      $"{routine.Schedule.Entries.Count} schedule slot(s), {voiceIds.Count} voice file(s)\n");
            sb.Append($"Errors: {errors}   Warnings: {warnings}\n");
            if (points.Count == 0) sb.Append("(NPCPoint check skipped: no NPCPoint in the open scenes)\n");
            else sb.Append($"(checked against {points.Count} NPCPoint(s) in the open scenes)\n");
            if (issues.Count > 0)
            {
                sb.Append('\n');
                int shown = 0;
                foreach (var e in issues)
                {
                    if (!e.IsError) continue;
                    if (shown++ >= 12) break;
                    sb.Append("✖ ").Append(e).Append('\n');
                }
                foreach (var e in issues)
                {
                    if (e.IsError) continue;
                    if (shown++ >= 12) break;
                    sb.Append("⚠ ").Append(e).Append('\n');
                }
                if (issues.Count > 12) sb.Append($"… {issues.Count - 12} more in the Console\n");
            }
            Debug.Log($"[Story] Validate All Scripts: {errors} error(s), {warnings} warning(s).");
            EditorUtility.DisplayDialog(errors == 0 ? "Story validation passed" : "Story validation failed", sb.ToString(), "OK");
        }

        static RoutineData LoadRoutine(List<StoryError> issues, Dictionary<string, string> assetOf)
        {
            var data = new RoutineData();
            if (File.Exists(SchedulePath)) { data.Schedule = Schedule.Parse(File.ReadAllText(SchedulePath), "schedule.csv", issues); assetOf["schedule.csv"] = SchedulePath; }
            if (File.Exists(RoutesPath)) { data.Routes = RouteTable.Parse(File.ReadAllText(RoutesPath), "routes.csv", issues); assetOf["routes.csv"] = RoutesPath; }
            if (File.Exists(ActivitiesPath)) { data.Activities = ActivityTable.Parse(File.ReadAllText(ActivitiesPath), "activities.csv", issues); assetOf["activities.csv"] = ActivitiesPath; }
            return data;
        }

        static HashSet<string> CollectPointIds()
        {
            var set = new HashSet<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var p in root.GetComponentsInChildren<NPCPoint>(true))
                        if (!string.IsNullOrEmpty(p.id)) set.Add(p.id);
            }
            return set;
        }

    }
}
