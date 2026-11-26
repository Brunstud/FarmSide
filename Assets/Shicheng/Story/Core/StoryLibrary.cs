using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// Everything loaded for the story: tasks from all .story files, var declarations, and the line table.
    /// Parse problems are collected in <see cref="Issues"/> instead of thrown.
    /// </summary>
    public sealed class StoryLibrary
    {
        public readonly List<StoryTask> Tasks = new List<StoryTask>();
        public readonly List<VarDecl> Vars = new List<VarDecl>();
        public readonly List<StoryError> Issues = new List<StoryError>();
        public LineTable Lines { get; private set; } = new LineTable();

        /// <summary>
        /// P3a: lines defined in scripts (say &lt;id&gt; "text", drafts say "text"), in parse order. They are merged into
        /// <see cref="Lines"/>; a marked CSV copy follows its script, while other duplicate definitions must agree.
        /// </summary>
        public readonly List<LineEntry> InlineLines = new List<LineEntry>();

        readonly Dictionary<string, StoryTask> byId = new Dictionary<string, StoryTask>(StringComparer.Ordinal);
        readonly HashSet<string> reportedConflicts = new HashSet<string>(StringComparer.Ordinal);

        public bool HasErrors
        {
            get
            {
                foreach (var e in Issues) if (e.IsError) return true;
                return false;
            }
        }

        public StoryTask Find(string id) => id != null && byId.TryGetValue(id, out var t) ? t : null;

        /// <summary>Parse one .story file and add its tasks. Duplicate task ids are reported and the later one is dropped.</summary>
        public void AddScript(string fileName, string text)
        {
            var result = StoryParser.Parse(text, fileName);
            Issues.AddRange(result.Errors);
            foreach (var t in result.Tasks)
            {
                if (byId.TryGetValue(t.Id, out var first))
                {
                    Issues.Add(new StoryError(t.File, t.Line, $"duplicate task id '{t.Id}' (first defined at {first.Location})"));
                    continue;
                }
                byId.Add(t.Id, t);
                Tasks.Add(t);
            }
            Vars.AddRange(result.Vars);
            foreach (var line in result.InlineLines)
            {
                InlineLines.Add(line);
                MergeInline(line);
            }
        }

        /// <summary>Load (replace) the line table from CSV text. Inline lines from scripts are merged again.</summary>
        public void LoadLines(string csvText, string fileName)
        {
            Lines = LineTable.Parse(csvText, fileName, Issues);
            foreach (var line in InlineLines) MergeInline(line);
        }

        void MergeInline(LineEntry line)
        {
            if (!Lines.TryGet(line.Id, out var existing))
            {
                Lines.Add(line);
                return;
            }
            if (existing == line) return;
            if (existing.IsInlineCsvCopy)
            {
                existing.Text = line.Text;
                existing.Tone = line.Tone;
                existing.Speaker = line.Speaker;
                existing.File = line.File;
                existing.Line = line.Line;
                existing.Inline = true;
                existing.Draft = line.Draft;
                return;
            }
            if (LineTable.NormalizeText(existing.Text) == LineTable.NormalizeText(line.Text))
            {
                // Same text: the CSV row (with its audio and tone columns) wins. P0: report a different tone once.
                if (!string.IsNullOrEmpty(line.Tone) && (existing.Tone ?? "") != line.Tone &&
                    reportedConflicts.Add("tone:" + line.Id + "@" + line.File + ":" + line.Line))
                    Issues.Add(new StoryError(line.File, line.Line,
                        $"line '{line.Id}' has tone \"{line.Tone}\" but {existing.File}:{existing.Line} has \"{existing.Tone}\"; the first definition is used",
                        StorySeverity.Warning));
                return;
            }
            if (!reportedConflicts.Add(line.Id + "@" + line.File + ":" + line.Line)) return;
            Issues.Add(new StoryError(line.File, line.Line,
                $"line '{line.Id}' has a different text than {existing.File}:{existing.Line} (\"{LineTable.NormalizeText(existing.Text)}\"); " +
                "keep one definition or make the texts identical"));
        }

        /// <summary>Write var defaults for keys the blackboard does not have yet.</summary>
        public void ApplyDefaults(Blackboard board)
        {
            foreach (var v in Vars)
                if (!board.Has(v.Key)) board.Set(v.Key, v.Default);
        }
    }
}
