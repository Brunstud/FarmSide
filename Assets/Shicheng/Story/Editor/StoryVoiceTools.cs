using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// P3a voice workflow:
    ///   write lines (inline say L_x "..." or lines.csv) -> Export TTS Script -> batch-generate with Fish Audio and
    ///   name the files &lt;id&gt;.wav / .mp3 -> put them into Assets/Shicheng/Story/Resources/StoryAudio -> Validate.
    /// P1-a patch: Export TTS Script always writes everything: it first deletes every old file in the export folder
    /// (tts_export.csv / .txt, tts_manifest.json and anything else there except .gitkeep), then exports all voiced lines
    /// and a fresh manifest. There is no "changed only" export any more.
    /// Also: Export Inline Lines To CSV (append inline lines with an id to lines.csv).
    /// </summary>
    public static class StoryVoiceTools
    {
        const string LinesPath = "Assets/Shicheng/Story/Data/lines.csv";
        const string AudioConfigPath = "Assets/Shicheng/Story/Data/StoryAudioConfig.asset";
        const string ExportCsv = StoryAudioPaths.ExportFolder + "/tts_export.csv";
        const string ExportTxt = StoryAudioPaths.ExportFolder + "/tts_export.txt";

        // ------------------------------------------------------------------ Export Inline Lines To CSV

        [MenuItem("FarmSide/Tools/Build/Story/Export Inline Lines To CSV", false, 1020)]
        public static void ExportInlineLines()
        {
            if (!File.Exists(LinesPath))
            {
                EditorUtility.DisplayDialog("Story", $"{LinesPath} not found.", "OK");
                return;
            }

            byte[] bytes = File.ReadAllBytes(LinesPath);
            if (!TextEncodingCheck.IsValidUtf8(bytes))
            {
                EditorUtility.DisplayDialog("Story", "lines.csv " + TextEncodingCheck.Utf8Hint, "OK");
                return;
            }
            bool bom = TextEncodingCheck.HasBom(bytes);
            string csv = TextEncodingCheck.DecodeUtf8(bytes);
            string newline = csv.Contains("\r\n") ? "\r\n" : "\n";

            var parseErrors = new List<StoryError>();
            var table = LineTable.Parse(csv, "lines.csv", parseErrors);
            var records = Csv.Parse(csv, out _, out _);
            if (records.Count == 0)
            {
                EditorUtility.DisplayDialog("Story", "lines.csv has no header.", "OK");
                return;
            }
            var header = new List<string>(records[0].Fields);

            var assetOf = new Dictionary<string, string>();
            var lib = StoryMenus.LoadLibraryFromDisk(false, assetOf, out _);

            // P0: make sure the tone column exists when an exported line has a tone (appended to the header line).
            bool hasTone = header.Exists(h => h.Trim().ToLowerInvariant() == "tone");
            bool addTone = !hasTone && lib.InlineLines.Exists(l => !l.Draft && !string.IsNullOrEmpty(l.Tone) && !table.Contains(l.Id));
            if (addTone)
            {
                int end = csv.IndexOf('\n');
                if (end < 0) end = csv.Length;
                int cut = end > 0 && csv[end - 1] == '\r' ? end - 1 : end;
                csv = csv.Substring(0, cut) + ",tone" + csv.Substring(cut);
                header.Add("tone");
            }

            var added = new List<string>();
            var skipped = new List<string>();
            var drafts = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (var line in lib.InlineLines)
            {
                if (line.Draft) { drafts.Add($"{line.Id} ({line.File}:{line.Line})"); continue; }
                if (!seen.Add(line.Id)) continue;
                if (table.Contains(line.Id)) { skipped.Add(line.Id); continue; }

                var fields = new string[header.Count];
                for (int c = 0; c < header.Count; c++)
                {
                    switch (header[c].Trim().ToLowerInvariant())
                    {
                        case "id": fields[c] = line.Id; break;
                        case "speaker": fields[c] = line.Speaker; break;
                        case "text": fields[c] = line.Text; break;
                        case "note": fields[c] = $"inline: {line.File}:{line.Line}"; break;
                        case "tone": fields[c] = line.Tone ?? ""; break;
                        default: fields[c] = ""; break;
                    }
                }
                sb.Append(Csv.Join(fields)).Append(newline);
                added.Add(line.Id);
            }

            if (added.Count > 0 || addTone)
            {
                string text = csv;
                if (text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal)) text += newline;
                text += sb.ToString();
                File.WriteAllText(LinesPath, text, new UTF8Encoding(bom));
                AssetDatabase.ImportAsset(LinesPath);
            }

            string report = $"Added {added.Count} line(s) to lines.csv.\n" +
                            (addTone ? "Added the 'tone' column to the header.\n" : "") +
                            (added.Count > 0 ? "  " + string.Join("\n  ", added) + "\n" : "") +
                            $"\nAlready in lines.csv (skipped): {skipped.Count}\n" +
                            (skipped.Count > 0 ? "  " + string.Join("\n  ", skipped) + "\n" : "") +
                            (drafts.Count > 0 ? $"\nDrafts without an id (not exported): {drafts.Count}\n  " + string.Join("\n  ", drafts) + "\n" : "");
            Debug.Log("[Story] Export Inline Lines To CSV\n" + report);
            EditorUtility.DisplayDialog("Export Inline Lines To CSV", Trim(report), "OK");
        }

        // ------------------------------------------------------------------ Export TTS Script

        [MenuItem("FarmSide/Tools/Build/Story/Export TTS Script", false, 1020)]
        public static void ExportTts()
        {
            var assetOf = new Dictionary<string, string>();
            var lib = StoryMenus.LoadLibraryFromDisk(true, assetOf, out _);
            int parseErrors = StoryValidator.CountErrors(lib.Issues);
            if (parseErrors > 0 && !EditorUtility.DisplayDialog("Export TTS Script",
                    $"The scripts / lines.csv have {parseErrors} error(s) (see Validate All Scripts). Export anyway?", "Export", "Cancel"))
                return;

            var config = GetAudioConfig();
            var voiceIds = StoryMenus.VoiceFileIds();
            var rows = TtsScript.BuildExport(lib.Lines.All, StoryMenus.HasVoice(voiceIds), new TtsManifest(), true, config.PrefixFor);

            EnsureFolder(StoryAudioPaths.ExportFolder);
            EnsureFolder(StoryAudioPaths.AssetFolder);
            var removed = ClearExportFolder();
            var manifest = new TtsManifest();   // fresh: every exported line is stamped now
            File.WriteAllText(ExportCsv, TtsScript.ToCsv(rows), new UTF8Encoding(true));   // BOM: Excel shows Chinese correctly
            File.WriteAllText(ExportTxt, TtsScript.ToTxt(rows), new UTF8Encoding(false));

            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            foreach (var r in rows) manifest.Set(r.Id, r.Hash, r.CleanText, stamp);
            manifest.lines.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            File.WriteAllText(StoryMenus.ManifestPath, manifest.ToJson(), new UTF8Encoding(false));
            AssetDatabase.Refresh();

            int noVoice = 0;
            var hasVoice = StoryMenus.HasVoice(voiceIds);
            foreach (var r in rows)
                if (lib.Lines.TryGet(r.Id, out var line) && !hasVoice(line)) noVoice++;
            string what = $"{rows.Count} line(s) (all; {noVoice} without a voice file yet)";
            string cleared = removed.Count > 0 ? $"Deleted the old export files first: {string.Join(", ", removed)}.\n\n" : "";
            string msg = $"Exported {what}.\n\n{cleared}{ExportCsv}\n{ExportTxt}\n{StoryMenus.ManifestPath}\n\n" +
                         "Next: generate the voices (e.g. Fish Audio batch), name each file <id>.wav / .mp3, put them into\n" +
                         StoryAudioPaths.AssetFolder + "\nthen run Validate All Scripts.";
            Debug.Log("[Story] Export TTS Script: " + what + (removed.Count > 0 ? " · deleted old: " + string.Join(", ", removed) : ""));
            EditorUtility.DisplayDialog("Export TTS Script", msg, "OK");
            var asset = AssetDatabase.LoadMainAssetAtPath(ExportCsv);
            if (asset != null) EditorGUIUtility.PingObject(asset);
        }

        /// <summary>
        /// Delete every file in the export folder except .gitkeep (assets through the AssetDatabase so their .meta goes too).
        /// Returns the deleted file names. Sub-folders are left alone.
        /// </summary>
        static List<string> ClearExportFolder()
        {
            var removed = new List<string>();
            string folder = StoryAudioPaths.ExportFolder;
            if (!Directory.Exists(folder)) return removed;
            foreach (string file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(file);
                if (name == ".gitkeep" || name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string path = (folder + "/" + name).Replace('\\', '/');
                if (!AssetDatabase.DeleteAsset(path) && File.Exists(file)) File.Delete(file);
                removed.Add(name);
            }
            // Orphaned .meta files (their asset is gone).
            foreach (string meta in Directory.GetFiles(folder, "*.meta"))
                if (!File.Exists(meta.Substring(0, meta.Length - 5)) && !Directory.Exists(meta.Substring(0, meta.Length - 5)) &&
                    Path.GetFileName(meta) != ".gitkeep.meta")
                    File.Delete(meta);
            AssetDatabase.Refresh();
            return removed;
        }

        static StoryAudioConfig GetAudioConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<StoryAudioConfig>(AudioConfigPath);
            if (config != null) return config;
            config = ScriptableObject.CreateInstance<StoryAudioConfig>();
            AssetDatabase.CreateAsset(config, AudioConfigPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Story] Created {AudioConfigPath} (emotion -> TTS prefix table, all empty).");
            return config;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static string Trim(string s) => s.Length <= 1800 ? s : s.Substring(0, 1800) + "\n… (full list in the Console)";
    }

    /// <summary>
    /// P3a: import settings for voice clips in Assets/Shicheng/Story/Resources/StoryAudio:
    /// Quest friendly (H Part 2): Force To Mono, Vorbis quality 0.5, no Load In Background, Preload Audio Data.
    /// Decompress On Load (not Compressed In Memory) on purpose: LipSyncDriver reads the samples with AudioClip.GetData every frame.
    /// </summary>
    public class StoryAudioPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPreprocessAudio()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(StoryAudioPaths.AssetFolder + "/", StringComparison.OrdinalIgnoreCase)) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.5f;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
            importer.loadInBackground = false;
        }
    }
}
