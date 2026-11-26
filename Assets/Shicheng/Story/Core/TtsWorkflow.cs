using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    public sealed class TtsGroup
    {
        public static readonly TtsGroup Ungrouped = new TtsGroup("Ungrouped", 5);
        public readonly string Name;
        public readonly int Tier;
        public string Folder => Tier.ToString(CultureInfo.InvariantCulture) + "_" + Name;

        public TtsGroup(string name, int tier)
        {
            Name = name;
            Tier = tier;
        }
    }

    public sealed class TtsReferences
    {
        internal sealed class Origin
        {
            public string Source;
            public StoryTask Task;
            public bool Teaching;
        }

        readonly Dictionary<string, List<Origin>> exact = new Dictionary<string, List<Origin>>(StringComparer.Ordinal);
        readonly List<(string Prefix, Origin Origin)> prefixes = new List<(string, Origin)>();

        public TtsReferences(StoryLibrary library)
        {
            foreach (var task in library.Tasks)
            {
                foreach (var step in task.Steps)
                {
                    var origin = new Origin { Source = task.File, Task = task, Teaching = task.IsLesson || step is TeachStep };
                    var refs = new StoryRefs();
                    step.CollectRefs(refs);
                    foreach (var line in refs.Lines) Add(line.Id, origin);
                    if (step is LeadStep lead && !string.IsNullOrEmpty(lead.ChatPrefix))
                        prefixes.Add((lead.ChatPrefix, origin));
                    if (step is NudgeWaitStep wait && !string.IsNullOrEmpty(wait.ElseLine))
                        Add(wait.ElseLine + NudgeWaitStep.ImpatientSuffix, origin);
                }
            }
            // A definition remains live in the library even if its CSV copy is removed.
            foreach (var line in library.InlineLines)
                if (!line.Draft) Add(line.Id, new Origin { Source = line.File });
        }

        // Runtime code also names lines and constructs pools from string prefixes.
        // Keep matches even if their containing branch cannot be statically resolved.
        static readonly Regex CodeId = new Regex(@"""(?:StoryAudio/)?(?<id>[A-Za-z_][A-Za-z0-9_]*)""");

        public void AddCodeReferences(string source, string code)
        {
            var origin = new Origin { Source = source };
            foreach (Match match in CodeId.Matches(code))
            {
                string id = match.Groups["id"].Value;
                Add(id, origin);
                if (id.EndsWith("_", StringComparison.Ordinal)) prefixes.Add((id, origin));
            }
        }

        void Add(string id, Origin origin)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!exact.TryGetValue(id, out var origins)) exact.Add(id, origins = new List<Origin>());
            origins.Add(origin);
        }

        internal IEnumerable<Origin> Origins(string id)
        {
            if (exact.TryGetValue(id, out var origins))
                foreach (var origin in origins) yield return origin;
            foreach (var prefix in prefixes)
                if (id.StartsWith(prefix.Prefix, StringComparison.Ordinal)) yield return prefix.Origin;
        }

        public bool IsReferenced(string id) => Origins(id).Any();
    }

    public sealed class TtsGroupMap
    {
        readonly List<(string Kind, string Match, TtsGroup Group)> rules = new List<(string, string, TtsGroup)>();
        readonly Dictionary<string, TtsGroup> groups = new Dictionary<string, TtsGroup>(StringComparer.OrdinalIgnoreCase);

        public IEnumerable<TtsGroup> InPriorityOrder => groups.Values.OrderBy(g => g.Tier).ThenBy(g => g.Name, StringComparer.Ordinal);

        public static TtsGroupMap Parse(string csv)
        {
            var map = new TtsGroupMap();
            map.groups.Add(TtsGroup.Ungrouped.Name, TtsGroup.Ungrouped);
            foreach (var row in TtsCsv.Read(csv, "TtsGroups.csv", "kind", "match", "group", "tier").Skip(1))
            {
                string kind = row.Get(0).Trim(), match = row.Get(1).Trim(), name = row.Get(2).Trim();
                if (row.Fields.Count != 4 || !LineTable.IsValidId(name) ||
                    string.Equals(name, TtsGroup.Ungrouped.Name, StringComparison.OrdinalIgnoreCase) ||
                    !int.TryParse(row.Get(3), NumberStyles.None, CultureInfo.InvariantCulture, out int tier) || tier < 1 || tier > 4)
                    throw new FormatException($"TtsGroups.csv:{row.Line}: invalid group or tier");
                if (kind != "id" && kind != "task" && kind != "source" && kind != "priority" && kind != "teaching")
                    throw new FormatException($"TtsGroups.csv:{row.Line}: unknown match kind '{kind}'");
                if (match.Length == 0 && kind != "teaching")
                    throw new FormatException($"TtsGroups.csv:{row.Line}: match cannot be empty");
                if (!map.groups.TryGetValue(name, out var group)) map.groups.Add(name, group = new TtsGroup(name, tier));
                if (group.Tier != tier || group.Name != name)
                    throw new FormatException($"TtsGroups.csv:{row.Line}: inconsistent group name or tier for '{name}'");
                map.rules.Add((kind, match, group));
            }
            return map;
        }

        public TtsGroup Match(LineEntry line, TtsReferences references)
        {
            var origins = references.Origins(line.Id).ToArray();
            foreach (var rule in rules)
            {
                bool matches;
                switch (rule.Kind)
                {
                    case "id": matches = line.Id.StartsWith(rule.Match, StringComparison.Ordinal); break;
                    case "task": matches = origins.Any(o => o.Task != null && o.Task.Id.StartsWith(rule.Match, StringComparison.Ordinal)); break;
                    case "source": matches = line.File == rule.Match || origins.Any(o => o.Source == rule.Match); break;
                    case "priority": matches = origins.Any(o => o.Task != null && o.Task.Priority.ToString() == rule.Match); break;
                    default: matches = origins.Any(o => o.Teaching); break;
                }
                if (matches) return rule.Group;
            }
            return TtsGroup.Ungrouped;
        }
    }

    public sealed class TtsGenerationEntry
    {
        public const string Pending = "pending", Generated = "generated", Locked = "locked", Retired = "retired";
        public string Id, Group, Status, TextHash, Tone, AudioPath;
        public int Tier;
    }

    public sealed class TtsGenerationManifest
    {
        static readonly string[] Header = { "id", "group", "tier", "status", "textHash", "tone", "audioPath" };
        readonly Dictionary<string, TtsGenerationEntry> entries = new Dictionary<string, TtsGenerationEntry>(StringComparer.Ordinal);

        public IEnumerable<TtsGenerationEntry> Entries => entries.Values.OrderBy(e => e.Id, StringComparer.Ordinal);
        public TtsGenerationEntry Find(string id) => entries.TryGetValue(id, out var entry) ? entry : null;

        public static TtsGenerationManifest Parse(string csv)
        {
            var manifest = new TtsGenerationManifest();
            foreach (var row in TtsCsv.Read(csv, "TtsManifest.csv", Header).Skip(1))
            {
                string id = row.Get(0), status = row.Get(3);
                if (row.Fields.Count != Header.Length || !LineTable.IsValidId(id) || !LineTable.IsValidId(row.Get(1)) ||
                    !int.TryParse(row.Get(2), NumberStyles.None, CultureInfo.InvariantCulture, out int tier) || tier < 1 || tier > 5 ||
                    (status != TtsGenerationEntry.Pending && status != TtsGenerationEntry.Generated &&
                     status != TtsGenerationEntry.Locked && status != TtsGenerationEntry.Retired) ||
                    (status == TtsGenerationEntry.Locked && (row.Get(4).Length == 0 || row.Get(6).Length == 0)) ||
                    manifest.entries.ContainsKey(id))
                    throw new FormatException($"TtsManifest.csv:{row.Line}: invalid or duplicate entry '{id}'");
                manifest.entries.Add(id, new TtsGenerationEntry
                {
                    Id = id, Group = row.Get(1), Tier = tier, Status = status, TextHash = row.Get(4), Tone = row.Get(5), AudioPath = row.Get(6)
                });
            }
            return manifest;
        }

        public static bool Tracks(LineEntry line) => !line.Draft && LineTable.IsVoiced(line);

        public TtsGenerationEntry Update(LineEntry line, TtsGroup group)
        {
            if (!entries.TryGetValue(line.Id, out var entry))
                entries.Add(line.Id, entry = new TtsGenerationEntry { Id = line.Id, Status = TtsGenerationEntry.Pending });
            if (entry.Status == TtsGenerationEntry.Retired) return entry;
            entry.Group = group.Name;
            entry.Tier = group.Tier;
            if (entry.Status == TtsGenerationEntry.Pending)
            {
                entry.TextHash = TextHash(line);
                entry.Tone = line.Tone ?? "";
            }
            return entry;
        }

        public bool Lock(LineEntry line, TtsGenerationEntry entry, string audioPath)
        {
            if (string.IsNullOrEmpty(audioPath) || entry.Status == TtsGenerationEntry.Retired) return false;
            if (entry.Status == TtsGenerationEntry.Locked)
            {
                entry.AudioPath = audioPath;
                return false;
            }
            // Preserve a recorded generation baseline if one is already available.
            if (entry.Status == TtsGenerationEntry.Pending || string.IsNullOrEmpty(entry.TextHash))
            {
                entry.TextHash = TextHash(line);
                entry.Tone = line.Tone ?? "";
            }
            entry.AudioPath = audioPath;
            entry.Status = TtsGenerationEntry.Locked;
            return true;
        }

        public void Retire(LineEntry line, TtsGroup group, string audioPath)
        {
            var entry = Update(line, group);
            entry.Status = TtsGenerationEntry.Retired;
            entry.AudioPath = audioPath;
        }

        public static string TextHash(LineEntry line)
        {
            using (var sha = SHA256.Create())
            {
                string content = Csv.Join(LineTable.NormalizeText(line.Text), (line.Tone ?? "").Trim());
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(content))).Replace("-", "").ToLowerInvariant();
            }
        }

        public void Validate(LineTable lines, IEnumerable<LineEntry> inlineLines, List<StoryError> issues)
        {
            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in lines.All.Concat(inlineLines))
            {
                var entry = Find(line.Id);
                if (entry == null || reported.Contains(line.Id)) continue;
                if (entry.Status == TtsGenerationEntry.Locked && entry.TextHash != TextHash(line))
                {
                    issues.Add(new StoryError(line.File, line.Line, $"text changed after audio generated: {line.Id}"));
                    reported.Add(line.Id);
                }
                else if (entry.Status == TtsGenerationEntry.Retired)
                {
                    issues.Add(new StoryError(line.File, line.Line, $"retired line is still active: {line.Id}"));
                    reported.Add(line.Id);
                }
            }
        }

        public string ToCsv()
        {
            var text = new StringBuilder(Csv.Join(Header)).Append('\n');
            foreach (var entry in Entries)
                text.Append(Csv.Join(entry.Id, entry.Group, entry.Tier.ToString(CultureInfo.InvariantCulture),
                    entry.Status, entry.TextHash, entry.Tone, entry.AudioPath)).Append('\n');
            return text.ToString();
        }
    }

    internal static class TtsCsv
    {
        public static List<Csv.Record> Read(string csv, string file, params string[] header)
        {
            var rows = Csv.Parse(csv, out string error, out int line);
            if (error != null) throw new FormatException($"{file}:{line}: {error}");
            if (rows.Count == 0 || !rows[0].Fields.Select(field => field.Trim()).SequenceEqual(header))
                throw new FormatException($"{file}: expected header {Csv.Join(header)}");
            return rows;
        }
    }
}
