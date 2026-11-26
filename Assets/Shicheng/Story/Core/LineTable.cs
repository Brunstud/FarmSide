using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>One row of lines.csv.</summary>
    public sealed class LineEntry
    {
        public string Id;
        public string Speaker;
        /// <summary>Text with NpcLinePlayer tags, e.g. "[joy][wave]你醒啦！".</summary>
        public string Text;
        /// <summary>Resources path of the voice clip (no extension), or empty for subtitles only.</summary>
        public string Audio;
        public string Note;
        public string File;
        public int Line;
        /// <summary>P3a: defined in a script (say &lt;id&gt; "text") rather than in lines.csv.</summary>
        public bool Inline;
        /// <summary>P3a: inline line without an id (say "text"); its generated id is not stable, so it cannot be voiced.</summary>
        public bool Draft;
        /// <summary>
        /// P0: delivery hint in English ("softly, holding back tears"), exported as the Fish Audio S2 prompt "[tone] text".
        /// lines.csv column "tone" (optional) or say ... tone="...". Empty = none.
        /// </summary>
        public string Tone = "";

        /// <summary>CSV copies retain audio metadata while their dialogue is authored in a script.</summary>
        public bool IsInlineCsvCopy
        {
            get
            {
                if (Inline || File != "lines.csv") return false;
                string note = (Note ?? "").TrimStart();
                return note.StartsWith("inline:", StringComparison.OrdinalIgnoreCase) ||
                    (note.StartsWith("pending:", StringComparison.OrdinalIgnoreCase) &&
                    note.IndexOf(".story", StringComparison.OrdinalIgnoreCase) >= 0);
            }
        }
    }

    /// <summary>
    /// Line table loaded from CSV with the header id,speaker,text,audio,note[,tone] (column order free,
    /// header names case-insensitive; only id and text are required; P0: tone is optional). Rows whose id starts with '#' are comments.
    /// </summary>
    public sealed class LineTable
    {
        /// <summary>P3a: speaker of inline lines.</summary>
        public const string DefaultSpeaker = "kuri";

        /// <summary>P0: speaker of the player's inner voice (think). These lines are captions only: never exported to TTS.</summary>
        public const string PlayerVoiceSpeaker = "player_voice";

        /// <summary>Lines eligible for a clip. Inner voice and explicitly silent beats are captions only.</summary>
        public static bool IsVoiced(LineEntry line) =>
            line != null && !string.Equals(line.Speaker, PlayerVoiceSpeaker, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(line.Tone?.Trim(), "silent", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// P3a: rule for line ids defined in scripts. Like blackboard keys, but upper case is allowed (L_ prefix) and
        /// '.' is not (the id is also the voice file name): [A-Za-z_][A-Za-z0-9_]*.
        /// </summary>
        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            char c0 = id[0];
            if (!((c0 >= 'a' && c0 <= 'z') || (c0 >= 'A' && c0 <= 'Z') || c0 == '_')) return false;
            foreach (char c in id)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }

        /// <summary>P3a: text comparison for inline vs. CSV conflicts (line endings and outer spaces ignored).</summary>
        public static string NormalizeText(string text) => (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();

        readonly Dictionary<string, LineEntry> map = new Dictionary<string, LineEntry>(StringComparer.Ordinal);
        readonly List<LineEntry> ordered = new List<LineEntry>();

        public int Count => ordered.Count;
        public IReadOnlyList<LineEntry> All => ordered;

        public bool Contains(string id) => id != null && map.ContainsKey(id);

        public bool TryGet(string id, out LineEntry entry)
        {
            entry = null;
            return id != null && map.TryGetValue(id, out entry);
        }

        /// <summary>Add (or ignore a duplicate of) one entry. Returns false for a duplicate id.</summary>
        public bool Add(LineEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Id) || map.ContainsKey(entry.Id)) return false;
            map.Add(entry.Id, entry);
            ordered.Add(entry);
            return true;
        }

        public static LineTable Parse(string csvText, string fileName, List<StoryError> errors)
        {
            var table = new LineTable();
            var records = Csv.Parse(csvText, out string csvError, out int csvErrorLine);
            if (csvError != null) errors?.Add(new StoryError(fileName, csvErrorLine, csvError));
            if (records.Count == 0)
            {
                errors?.Add(new StoryError(fileName, 1, "line table is empty", StorySeverity.Warning));
                return table;
            }

            var header = records[0];
            int idCol = -1, speakerCol = -1, textCol = -1, audioCol = -1, noteCol = -1, toneCol = -1;
            for (int c = 0; c < header.Fields.Count; c++)
            {
                switch (header.Fields[c].Trim().ToLowerInvariant())
                {
                    case "id": idCol = c; break;
                    case "speaker": speakerCol = c; break;
                    case "text": textCol = c; break;
                    case "audio": audioCol = c; break;
                    case "note": noteCol = c; break;
                    case "tone": toneCol = c; break;
                }
            }
            if (idCol < 0 || textCol < 0)
            {
                errors?.Add(new StoryError(fileName, header.Line, "header must contain 'id' and 'text' columns (id,speaker,text,audio,note)"));
                return table;
            }

            for (int r = 1; r < records.Count; r++)
            {
                var rec = records[r];
                string id = rec.Get(idCol).Trim();
                if (id.Length == 0)
                {
                    bool allEmpty = true;
                    foreach (var f in rec.Fields) if (f.Trim().Length > 0) { allEmpty = false; break; }
                    if (!allEmpty) errors?.Add(new StoryError(fileName, rec.Line, "row has no id"));
                    continue;
                }
                if (id.StartsWith("#", StringComparison.Ordinal)) continue;

                var entry = new LineEntry
                {
                    Id = id,
                    Speaker = rec.Get(speakerCol).Trim(),
                    Text = rec.Get(textCol),
                    Audio = rec.Get(audioCol).Trim(),
                    Note = rec.Get(noteCol),
                    File = fileName,
                    Line = rec.Line,
                    Tone = rec.Get(toneCol).Trim(),
                };
                if (!table.Add(entry))
                {
                    table.TryGet(id, out var first);
                    errors?.Add(new StoryError(fileName, rec.Line, $"duplicate line id '{id}' (first at line {first.Line})"));
                }
                if (string.IsNullOrWhiteSpace(entry.Text))
                    errors?.Add(new StoryError(fileName, rec.Line, $"line '{id}' has no text", StorySeverity.Warning));
            }
            return table;
        }
    }
}
