using System.Collections.Generic;
using System.Text;

namespace FarmSide.Story
{
    /// <summary>
    /// Minimal RFC 4180 CSV reader: comma separated, fields may be quoted, "" inside quotes is a quote,
    /// commas and line breaks inside quotes are kept. Accepts LF or CRLF and a leading BOM.
    /// Completely empty lines are skipped.
    /// </summary>
    public static class Csv
    {
        public sealed class Record
        {
            /// <summary>1-based line where the record starts.</summary>
            public int Line;
            /// <summary>Offsets in the original text, including the record terminator when present.</summary>
            public int Start, End;
            public List<string> Fields = new List<string>();

            public string Get(int index) => index >= 0 && index < Fields.Count ? Fields[index] : "";
        }

        /// <summary>Parse the whole text. error is non-null when a quoted field is not closed.</summary>
        public static List<Record> Parse(string text, out string error, out int errorLine)
        {
            error = null;
            errorLine = 0;
            var records = new List<Record>();
            if (string.IsNullOrEmpty(text)) return records;

            int i = 0;
            if (text[0] == (char)0xFEFF) i = 1;   // byte order mark

            int line = 1;
            var field = new StringBuilder();
            var record = new Record { Line = 1, Start = i };
            bool inQuotes = false;
            bool fieldStarted = false;   // any character (or a quote) seen in this field
            int quoteLine = 0;

            void EndField()
            {
                record.Fields.Add(field.ToString());
                field.Clear();
                fieldStarted = false;
            }

            void EndRecord(int end)
            {
                record.End = end;
                bool empty = record.Fields.Count == 1 && record.Fields[0].Length == 0;
                if (!empty) records.Add(record);
                record = new Record { Line = line, Start = end };
            }

            while (i < text.Length)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i += 2; continue; }
                        inQuotes = false;
                        i++;
                        continue;
                    }
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') { i++; continue; }   // CRLF -> LF
                    if (c == '\n') line++;
                    field.Append(c);
                    i++;
                    continue;
                }

                if (c == '"' && !fieldStarted)
                {
                    inQuotes = true;
                    fieldStarted = true;
                    quoteLine = line;
                    i++;
                    continue;
                }
                if (c == ',')
                {
                    EndField();
                    i++;
                    continue;
                }
                if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    i++;
                    EndField();
                    line++;
                    EndRecord(i);
                    continue;
                }
                field.Append(c);
                fieldStarted = true;
                i++;
            }

            if (inQuotes)
            {
                error = "unterminated quoted field";
                errorLine = quoteLine;
            }
            if (fieldStarted || field.Length > 0 || record.Fields.Count > 0)
            {
                EndField();
                EndRecord(i);
            }
            return records;
        }

        /// <summary>P3a: one field for writing (quoted when it contains a comma, quote or line break).</summary>
        public static string Escape(string field)
        {
            field = field ?? "";
            if (field.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return field;
            return "\"" + field.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>P3a: one record line (no line break).</summary>
        public static string Join(params string[] fields)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(fields[i]));
            }
            return sb.ToString();
        }
    }
}
