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

        readonly Dictionary<string, StoryTask> byId = new Dictionary<string, StoryTask>(StringComparer.Ordinal);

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
        }

        /// <summary>Load (replace) the line table from CSV text.</summary>
        public void LoadLines(string csvText, string fileName)
        {
            Lines = LineTable.Parse(csvText, fileName, Issues);
        }

        /// <summary>Write var defaults for keys the blackboard does not have yet.</summary>
        public void ApplyDefaults(Blackboard board)
        {
            foreach (var v in Vars)
                if (!board.Has(v.Key)) board.Set(v.Key, v.Default);
        }
    }
}
