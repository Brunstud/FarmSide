using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    internal sealed class TtsDisk
    {
        internal const string Root = "Assets/Shicheng";
        internal const string Data = Root + "/Story/Data";
        internal const string ScriptDirectory = Data + "/Scripts";
        internal const string LinesPath = Data + "/lines.csv";
        internal const string ArchivePath = Data + "/lines_archive.csv";
        internal const string ManifestPath = Data + "/TtsManifest.csv";
        internal const string GroupsPath = Data + "/TtsGroups.csv";
        internal const string CategoryInfoPath = Data + "/TtsCategoryInfo.csv";
        internal const string AudioConfigPath = Data + "/StoryAudioConfig.asset";
        internal const string ExportPath = StoryAudioPaths.ExportFolder + "/Category";
        internal const string FolderIndexPath = Root + "/Story/Resources/" + StoryAudioPaths.CategoryIndex + ".txt";
        internal const string ArchiveRoot = StoryAudioPaths.AssetFolder + "/_Archive";

        public readonly StoryLibrary Library;
        public readonly TtsReferences References;
        public readonly TtsGroupMap Groups;
        public readonly TtsGenerationManifest Manifest;

        readonly Dictionary<string, List<string>> clips = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, List<string>> clipsById = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public TtsDisk(StoryLibrary library)
        {
            Library = library;
            Groups = TtsGroupMap.Parse(File.ReadAllText(GroupsPath));
            Manifest = ReadManifest();
            References = new TtsReferences(library);
            foreach (string file in Directory.EnumerateFiles(Root, "*.cs", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (path.Contains("/Editor/") || path.Contains("/Tests/") || path.Contains("/EditorTests/")) continue;
                References.AddCodeReferences(Path.GetFileName(path), File.ReadAllText(path));
            }
            foreach (string path in AudioFiles().OrderBy(f => f, StringComparer.Ordinal))
            {
                int start = StoryAudioPaths.AssetFolder.Length;
                string resource = StoryAudioPaths.ResourcesFolder + path.Substring(start, path.Length - start - Path.GetExtension(path).Length);
                if (!clips.TryGetValue(resource, out var matches)) clips.Add(resource, matches = new List<string>());
                matches.Add(path);
                string id = Path.GetFileNameWithoutExtension(path);
                if (!clipsById.TryGetValue(id, out var idMatches)) clipsById.Add(id, idMatches = new List<string>());
                idMatches.Add(path);
            }
        }

        internal static IEnumerable<string> AudioFiles()
        {
            if (!Directory.Exists(StoryAudioPaths.AssetFolder)) yield break;
            foreach (string file in Directory.EnumerateFiles(StoryAudioPaths.AssetFolder, "*", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (!path.StartsWith(ArchiveRoot + "/", StringComparison.OrdinalIgnoreCase) &&
                    StoryAudioPaths.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                    yield return path;
            }
        }

        internal static TtsGenerationManifest ReadManifest() => TtsGenerationManifest.Parse(File.ReadAllText(ManifestPath));

        public TtsGroup GroupFor(LineEntry line) => Groups.Match(line, References);

        IEnumerable<string> ClipsAt(string resource) =>
            !string.IsNullOrEmpty(resource) && clips.TryGetValue(resource, out var matches) ? matches : Enumerable.Empty<string>();

        public IEnumerable<string> AudioFor(LineEntry line)
        {
            string alias = !string.IsNullOrEmpty(line.Audio) && line.Audio.StartsWith(StoryAudioPaths.ResourcesFolder + "/", StringComparison.OrdinalIgnoreCase)
                ? StoryAudioPaths.LineIdFromStem(Path.GetFileName(line.Audio)) : null;
            return AudioById(StoryAudioPaths.ManualPrefix + line.Id)
                .Concat(alias == null ? Enumerable.Empty<string>() : AudioById(StoryAudioPaths.ManualPrefix + alias))
                .Concat(ClipsAt(line.Audio)).Concat(AudioById(alias)).Concat(AudioById(line.Id))
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }

        IEnumerable<string> AudioById(string id) =>
            !string.IsNullOrEmpty(id) && clipsById.TryGetValue(id, out var matches) ? matches : Enumerable.Empty<string>();

        internal static bool IsManualAudioFile(string path) =>
            StoryAudioPaths.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) &&
            StoryAudioPaths.IsManualStem(Path.GetFileNameWithoutExtension(path));

        public void WriteFolderIndex()
        {
            string prefix = StoryAudioPaths.AssetFolder + "/";
            var discovered = clipsById.Values.SelectMany(paths => paths)
                .Select(path => Path.GetDirectoryName(path).Replace('\\', '/'))
                .Where(path => path.StartsWith(prefix, StringComparison.Ordinal))
                .Select(path => path.Substring(prefix.Length));
            string text = string.Join("\n", Groups.InPriorityOrder.Select(group => group.Folder)
                .Concat(discovered).Distinct(StringComparer.OrdinalIgnoreCase)) + "\n";
            if (!File.Exists(FolderIndexPath) || File.ReadAllText(FolderIndexPath) != text)
                File.WriteAllText(FolderIndexPath, text, new UTF8Encoding(false));
        }

        public TtsGenerationEntry Track(LineEntry line) => Manifest.Update(line, GroupFor(line));

        public IEnumerable<LineEntry> ExportableLines() => Library.Lines.All.Where(line =>
            TtsGenerationManifest.Tracks(line) && (!line.IsInlineCsvCopy || References.IsReferenced(line.Id)));

        public int Sync()
        {
            int locked = 0;
            foreach (var line in ExportableLines())
                if (Manifest.Lock(line, Track(line), AudioFor(line).FirstOrDefault())) locked++;
            return locked;
        }

        public List<LineEntry> ArchiveCandidates() => Library.Lines.All
            .Where(line => line.File == "lines.csv" && !References.IsReferenced(line.Id) && !AudioFor(line).Any(IsManualAudioFile))
            .OrderBy(line => line.Id, StringComparer.Ordinal).ToList();
    }

    internal static class TtsWorkflowMenus
    {
        const string MenuRoot = "FarmSide/Tools/Build/Story/";
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        static readonly UTF8Encoding Utf8Bom = new UTF8Encoding(true);

        public static void Export(StoryAudioConfig config)
        {
            const string title = "Export TTS Script";
            Run(title, disk =>
            {
                int count = WriteCategoryScripts(disk, config.fishModelVersion, config.fishVoice, config.PrefixFor);
                SaveManifest(disk);
                AssetDatabase.Refresh();
                string message = $"Exported {count} lines into category text files at {TtsDisk.ExportPath}.";
                Debug.Log("[Story] " + message);
                EditorUtility.DisplayDialog(title, message, "OK");
            });
        }

        internal static int WriteCategoryScripts(TtsDisk disk, string model, string voice, Func<string, string> prefixFor)
        {
            var details = Csv.Parse(File.ReadAllText(TtsDisk.CategoryInfoPath), out string error, out int errorLine);
            if (error != null || details.Count == 0 || !details[0].Fields.SequenceEqual(new[] { "group", "scene", "description" }))
                throw new FormatException($"Invalid TtsCategoryInfo.csv at line {errorLine}: {error}");
            var info = details.Skip(1).ToDictionary(row => row.Get(0), StringComparer.Ordinal);
            var current = disk.ExportableLines()
                .Select(line => (Line: line, Entry: disk.Track(line))).Where(pair => pair.Entry.Status != TtsGenerationEntry.Retired)
                .ToLookup(pair => (pair.Entry.Tier, pair.Entry.Group), pair => pair.Line);
            var index = new StringBuilder("tier,group,category,count,pending,generated,locked,retired,missing,manual,missingStandard,changed,scene,description\n");
            var catalog = new StringBuilder("id,category,status,textHash,audioHash,audioResource,cacheKey,promptHash,tone\n");
            int total = 0;
            Directory.CreateDirectory(TtsDisk.ExportPath);
            foreach (var group in disk.Groups.InPriorityOrder)
            {
                var lines = current[(group.Tier, group.Name)].ToDictionary(line => line.Id, StringComparer.Ordinal);
                var rows = TtsScript.BuildExport(lines.Values, null, null, true, prefixFor);
                info.TryGetValue(group.Name, out var detail);
                string scene = detail?.Get(1) ?? group.Name;
                string description = detail?.Get(2) ?? "";
                var text = new StringBuilder().Append("# ").Append(group.Folder).Append('\n')
                    .Append("# Lines: ").Append(Count(rows.Count)).Append('\n')
                    .Append("# Scene: ").Append(scene).Append('\n')
                    .Append("# ").Append(description).Append('\n');
                int missing = 0, manual = 0, missingStandard = 0, changed = 0, pending = 0, locked = 0, generated = 0;
                foreach (var row in rows)
                {
                    var line = lines[row.Id];
                    var entry = disk.Manifest.Find(row.Id);
                    string currentHash = TtsGenerationManifest.TextHash(line);
                    bool frozen = entry.Status == TtsGenerationEntry.Locked || entry.Status == TtsGenerationEntry.Generated;
                    string audioHash = frozen ? entry.TextHash : "";
                    var clips = disk.AudioFor(line).ToArray();
                    if (clips.Length == 0) missing++;
                    if (clips.Any(TtsDisk.IsManualAudioFile)) manual++;
                    if (clips.All(TtsDisk.IsManualAudioFile)) missingStandard++;
                    if (!string.IsNullOrEmpty(audioHash) && audioHash != currentHash) changed++;
                    if (entry.Status == TtsGenerationEntry.Pending) pending++;
                    if (entry.Status == TtsGenerationEntry.Locked) locked++;
                    if (entry.Status == TtsGenerationEntry.Generated) generated++;
                    string scriptLine = TtsScript.ToTxt(new[] { row });
                    string prompt = scriptLine.Substring(row.Id.Length + 1).TrimEnd('\n');
                    string keyText = row.Tone.Length == 0 ? row.Text : row.CleanText;
                    catalog.Append(Csv.Join(row.Id, group.Folder, entry.Status, currentHash, audioHash, line.Audio,
                        TtsScript.CacheKey(keyText, row.Tone, model, voice), Sha256(Utf8.GetBytes(prompt)), line.Tone ?? "")).Append('\n');
                    text.Append(scriptLine);
                }
                int retired = disk.Manifest.Entries.Count(entry => entry.Group == group.Name && entry.Tier == group.Tier &&
                    entry.Status == TtsGenerationEntry.Retired);
                index.Append(Csv.Join(Count(group.Tier), group.Name, group.Folder, Count(rows.Count), Count(pending),
                    Count(generated), Count(locked), Count(retired), Count(missing), Count(manual), Count(missingStandard),
                    Count(changed), scene, description)).Append('\n');
                ReplaceFile(TtsDisk.ExportPath + "/" + group.Folder + ".txt", Utf8.GetBytes(text.ToString()));
                total += rows.Count;
            }
            ReplaceFile(TtsDisk.ExportPath + "/index.csv", Utf8Bom.GetPreamble().Concat(Utf8.GetBytes(index.ToString())).ToArray());
            ReplaceFile(TtsDisk.ExportPath + "/tts_lines.csv", Utf8.GetBytes(catalog.ToString()));
            var sources = new StringBuilder("path,sha256\n");
            foreach (string file in Directory.GetFiles(TtsDisk.ScriptDirectory, "*.story").OrderBy(path => path, StringComparer.Ordinal)
                .Concat(new[] { TtsDisk.LinesPath, TtsDisk.GroupsPath, TtsDisk.CategoryInfoPath, TtsDisk.AudioConfigPath }))
            {
                string relative = file.Replace('\\', '/').Substring(TtsDisk.Data.Length + 1);
                sources.Append(Csv.Join(relative, Sha256(File.ReadAllBytes(file)))).Append('\n');
            }
            ReplaceFile(TtsDisk.ExportPath + "/sources.csv", Utf8.GetBytes(sources.ToString()));
            disk.WriteFolderIndex();
            return total;
        }

        static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

        static string Sha256(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        [MenuItem(MenuRoot + "Sync Generation Status", false, 1022)]
        static void SyncGenerationStatus()
        {
            const string title = "Sync Generation Status";
            Run(title, disk =>
            {
                int locked = disk.Sync();
                SaveManifest(disk);
                disk.WriteFolderIndex();
                AssetDatabase.Refresh();
                var issues = new List<StoryError>();
                disk.Manifest.Validate(disk.Library.Lines, disk.Library.InlineLines, issues);
                foreach (var issue in issues) Debug.LogError("[Story] " + issue);
                EditorUtility.DisplayDialog(title, $"Locked {locked} line(s).\n{issues.Count} manifest error(s). See the Console for details.", "OK");
            });
        }

        [MenuItem(MenuRoot + "Archive Retired Lines", false, 1023)]
        static void ArchiveRetiredLines()
        {
            const string title = "Archive Retired Lines";
            Run(title, disk =>
            {
                string folder = TtsDisk.ArchiveRoot + "/" + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var preview = new ArchivePlan(disk, folder);
                var report = $"{preview.Ids.Count} line(s) and {preview.Moves.Count} audio file(s) eligible for archive.";
                if (preview.Ids.Count == 0)
                {
                    EditorUtility.DisplayDialog(title, report, "Close");
                    return;
                }
                Debug.Log("[Story] " + title + " preview\n" + report + "\n" + preview.Description);
                if (EditorUtility.DisplayDialogComplex(title + " Preview",
                    report + "\n\n" + preview.Description.Substring(0, Math.Min(1600, preview.Description.Length)) +
                    "\n\nFull list in the Console.", "Close", "", "Archive…") != 2) return;
                if (!EditorUtility.DisplayDialog(title, $"Move the reviewed lines and audio to the archive?\n{folder}", "Move", "Cancel")) return;

                var current = new ArchivePlan(Load(), folder);
                if (!preview.Matches(current)) throw new InvalidOperationException("The archive preview changed. Run the menu again to review it.");
                current.Apply();
                Debug.Log("[Story] " + title + "\n" + report + "\n" + current.Description);
                EditorUtility.DisplayDialog(title, $"Archived {current.Ids.Count} line(s) and moved {current.Moves.Count} audio file(s).", "OK");
            });
        }

        static TtsDisk Load()
        {
            var library = StoryMenus.LoadLibraryFromDisk(true, new Dictionary<string, string>(), out int scriptCount);
            if (library.HasErrors || scriptCount == 0)
                throw new InvalidOperationException("Cannot read the story library. Run Validate All Scripts for details.");
            return new TtsDisk(library);
        }

        static void Run(string title, Action<TtsDisk> run)
        {
            try { run(Load()); }
            catch (Exception ex)
            {
                Debug.LogError($"[Story] {title}: {ex}");
                EditorUtility.DisplayDialog(title, ex.Message, "OK");
            }
        }

        static void SaveManifest(TtsDisk disk) => ReplaceFile(TtsDisk.ManifestPath, Utf8.GetBytes(disk.Manifest.ToCsv()));

        static void ReplaceFile(string path, byte[] bytes)
        {
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(bytes)) return;
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                if (!File.Exists(path)) File.Move(temporary, path);
                else
                {
                    try { File.Replace(temporary, path, null, true); }
                    catch (UnauthorizedAccessException) when (File.Exists(path) && File.Exists(temporary))
                    {
                        // Some workspace filesystems support renames but reject ReplaceFile.
                        string backup = temporary + ".backup";
                        File.Move(path, backup);
                        try { File.Move(temporary, path); }
                        catch
                        {
                            File.Move(backup, path);
                            throw;
                        }
                        File.Delete(backup);
                    }
                }
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        sealed class ArchivePlan
        {
            public readonly HashSet<string> Ids;
            public readonly List<(string Source, string Target)> Moves = new List<(string, string)>();
            public readonly string Description;
            readonly string folder;
            readonly byte[] linesBefore, archiveBefore, manifestBefore;
            readonly byte[] linesAfter, archiveAfter, manifestAfter;

            public ArchivePlan(TtsDisk disk, string folder)
            {
                this.folder = folder;
                var candidates = disk.ArchiveCandidates();
                Ids = new HashSet<string>(candidates.Select(line => line.Id), StringComparer.Ordinal);
                var protectedClips = new HashSet<string>(disk.Library.Lines.All.Where(line => !Ids.Contains(line.Id))
                    .SelectMany(disk.AudioFor), StringComparer.OrdinalIgnoreCase);
                var destinations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var description = new StringBuilder();

                foreach (var line in candidates)
                {
                    var archived = new List<string>();
                    var shared = new List<string>();
                    foreach (string clip in disk.AudioFor(line))
                    {
                        if (TtsDisk.IsManualAudioFile(clip) || protectedClips.Contains(clip) ||
                            disk.References.IsReferenced(Path.GetFileNameWithoutExtension(clip)))
                        {
                            shared.Add(clip);
                            continue;
                        }
                        if (!destinations.TryGetValue(clip, out string target))
                        {
                            target = folder + clip.Substring(StoryAudioPaths.AssetFolder.Length);
                            destinations.Add(clip, target);
                            Moves.Add((clip, target));
                        }
                        archived.Add(target);
                    }
                    disk.Manifest.Retire(line, disk.GroupFor(line), archived.FirstOrDefault() ?? shared.FirstOrDefault() ?? "");
                    description.Append(line.Id).Append(": no story, menu, finale or runtime reference");
                    if (!string.IsNullOrWhiteSpace(line.Note)) description.Append(" (").Append(line.Note).Append(')');
                    if (archived.Count > 0) description.Append("; move to ").Append(string.Join(", ", archived));
                    if (shared.Count > 0) description.Append("; keep shared audio ").Append(string.Join(", ", shared));
                    description.Append('\n');
                }
                Description = description.ToString();
                if (Ids.Count == 0) return;

                linesBefore = File.ReadAllBytes(TtsDisk.LinesPath);
                archiveBefore = File.Exists(TtsDisk.ArchivePath) ? File.ReadAllBytes(TtsDisk.ArchivePath) : null;
                manifestBefore = File.ReadAllBytes(TtsDisk.ManifestPath);
                string linesText = DecodeLines(linesBefore, TtsDisk.LinesPath);
                var lines = ParseLines(linesText, TtsDisk.LinesPath);
                string archiveText = linesText.Substring(lines[0].Start, lines[0].End - lines[0].Start);
                if (archiveBefore != null)
                {
                    archiveText = DecodeLines(archiveBefore, TtsDisk.ArchivePath);
                    var archive = ParseLines(archiveText, TtsDisk.ArchivePath);
                    if (!lines[0].Fields.SequenceEqual(archive[0].Fields))
                        throw new InvalidOperationException("lines_archive.csv must have the same columns as lines.csv.");
                    int archiveId = FindIdColumn(archive);
                    if (archive.Skip(1).Any(row => Ids.Contains(row.Get(archiveId).Trim())))
                        throw new InvalidOperationException("At least one candidate is already in lines_archive.csv.");
                }
                int idColumn = FindIdColumn(lines);
                var moved = lines.Skip(1).Where(row => Ids.Contains(row.Get(idColumn).Trim())).ToList();
                if (moved.Count != Ids.Count) throw new InvalidOperationException("The active line table changed. Run the preview again.");
                var remaining = new StringBuilder();
                var archivedRows = new StringBuilder(archiveText);
                string newline = archiveText.Contains("\r\n") ? "\r\n" : "\n";
                int offset = 0;
                foreach (var row in moved)
                {
                    remaining.Append(linesText, offset, row.Start - offset);
                    if (archivedRows.Length > 0 && archivedRows[archivedRows.Length - 1] != '\n' && archivedRows[archivedRows.Length - 1] != '\r')
                        archivedRows.Append(newline);
                    archivedRows.Append(linesText, row.Start, row.End - row.Start);
                    offset = row.End;
                }
                remaining.Append(linesText, offset, linesText.Length - offset);
                linesAfter = EncodeLines(remaining.ToString(), linesBefore);
                archiveAfter = EncodeLines(archivedRows.ToString(), archiveBefore ?? linesBefore);
                manifestAfter = Utf8.GetBytes(disk.Manifest.ToCsv());
            }

            static string DecodeLines(byte[] bytes, string path)
            {
                if (!TextEncodingCheck.IsValidUtf8(bytes)) throw new FormatException(path + ": " + TextEncodingCheck.Utf8Hint);
                return TextEncodingCheck.DecodeUtf8(bytes);
            }

            static List<Csv.Record> ParseLines(string csv, string path)
            {
                var rows = Csv.Parse(csv, out string error, out int line);
                if (error != null || rows.Count == 0) throw new FormatException($"{path}:{line}: {error ?? "missing header"}");
                if (FindIdColumn(rows) < 0) throw new FormatException(path + ": missing id column");
                return rows;
            }

            static int FindIdColumn(List<Csv.Record> rows) =>
                rows[0].Fields.FindIndex(value => string.Equals(value.Trim(), "id", StringComparison.OrdinalIgnoreCase));

            static byte[] EncodeLines(string text, byte[] original)
            {
                var bytes = Utf8.GetBytes(text);
                return TextEncodingCheck.HasBom(original) ? Utf8Bom.GetPreamble().Concat(bytes).ToArray() : bytes;
            }

            public bool Matches(ArchivePlan other) => Ids.SetEquals(other.Ids) && Moves.SequenceEqual(other.Moves) &&
                linesBefore.SequenceEqual(other.linesBefore) && (archiveBefore ?? Array.Empty<byte>()).SequenceEqual(other.archiveBefore ?? Array.Empty<byte>()) &&
                manifestBefore.SequenceEqual(other.manifestBefore) && manifestAfter.SequenceEqual(other.manifestAfter) &&
                Description == other.Description;

            public void Apply()
            {
                foreach (var move in Moves)
                    if (File.Exists(move.Target) || File.Exists(move.Target + ".meta"))
                        throw new IOException($"Archive destination already exists: {move.Target}");
                foreach (var move in Moves) Directory.CreateDirectory(Path.GetDirectoryName(move.Target));
                if (Moves.Count > 0) AssetDatabase.Refresh();
                foreach (var move in Moves)
                {
                    string error = AssetDatabase.ValidateMoveAsset(move.Source, move.Target);
                    if (!string.IsNullOrEmpty(error)) throw new IOException(error);
                }

                var undo = new Stack<Action>();
                try
                {
                    foreach (var move in Moves)
                    {
                        MoveAsset(move.Source, move.Target);
                        undo.Push(() => MoveAsset(move.Target, move.Source));
                    }
                    ReplaceFile(TtsDisk.LinesPath, linesAfter);
                    undo.Push(() => ReplaceFile(TtsDisk.LinesPath, linesBefore));
                    ReplaceFile(TtsDisk.ManifestPath, manifestAfter);
                    undo.Push(() => ReplaceFile(TtsDisk.ManifestPath, manifestBefore));
                    // Write the archive table last so rollback never needs to remove a newly created file.
                    ReplaceFile(TtsDisk.ArchivePath, archiveAfter);
                }
                catch (Exception failure)
                {
                    var failures = new List<Exception> { failure };
                    while (undo.Count > 0)
                    {
                        try { undo.Pop()(); }
                        catch (Exception rollbackFailure) { failures.Add(rollbackFailure); }
                    }
                    if (failures.Count > 1)
                        throw new AggregateException($"Could not fully roll back the archive. Check {folder} and the Console.", failures);
                    throw;
                }
                finally { AssetDatabase.Refresh(); }
            }

            static void MoveAsset(string source, string target)
            {
                string error = AssetDatabase.MoveAsset(source, target);
                if (!string.IsNullOrEmpty(error)) throw new IOException($"{source} → {target}: {error}");
            }
        }
    }

    internal sealed class ManualStoryAudioProtection : AssetModificationProcessor
    {
        static AssetDeleteResult OnWillDeleteAsset(string path, RemoveAssetOptions _) =>
            Reject(path) ? AssetDeleteResult.FailedDelete : AssetDeleteResult.DidNotDelete;

        static AssetMoveResult OnWillMoveAsset(string sourcePath, string _) =>
            Reject(sourcePath) ? AssetMoveResult.FailedMove : AssetMoveResult.DidNotMove;

        static bool Reject(string assetPath)
        {
            string path = assetPath.Replace('\\', '/').TrimEnd('/');
            string root = StoryAudioPaths.AssetFolder;
            if (!path.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(root, path, StringComparison.OrdinalIgnoreCase) &&
                    !root.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase)) return false;
                path = root;
            }

            bool protectedAudio = Directory.Exists(path)
                ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Any(TtsDisk.IsManualAudioFile)
                : TtsDisk.IsManualAudioFile(path);
            if (protectedAudio)
                Debug.LogWarning($"[Story] Cannot move or delete '{assetPath}': it is or contains protected '{StoryAudioPaths.ManualPrefix}' audio.");
            return protectedAudio;
        }
    }
}
