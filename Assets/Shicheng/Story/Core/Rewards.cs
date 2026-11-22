using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FarmSide.Story
{
    /// <summary>One row of rewards.csv: signal,affection,trust,suspicion,once,note (P1; the P3a columns are still read).</summary>
    public sealed class RewardRule
    {
        /// <summary>Signal pattern, wildcards allowed (lesson_done:*, task_done:indoor_*).</summary>
        public string Pattern;
        public float Affection;
        public float Trust;
        public float Suspicion;
        /// <summary>Each concrete signal is rewarded only once (remembered in <see cref="RewardBook.OnceGiven"/>).</summary>
        public bool Once;
        public string Note;
        public string File;
        public int Line;

        public override string ToString() =>
            $"{Pattern} (affection {Affection:+0.##;-0.##;0}, trust {Trust:+0.##;-0.##;0}, suspicion {Suspicion:+0.##;-0.##;0}{(Once ? ", once" : "")})";
    }

    /// <summary>
    /// P3a: rewards.csv — fixed stat changes for finished tasks, chores and gifts, driven by signals.
    /// P1: columns signal,affection,trust,suspicion,once,note. The P3a header (signal,trust,suspicion,longing,once,note)
    /// still loads: longing is ignored with a warning (the stat was removed), affection reads as 0.
    /// Note: trust, suspicion and the other one-way stats cannot go down, so negative values are refused by the state.
    /// </summary>
    public sealed class RewardTable
    {
        public static readonly string[] Columns = { "signal", "affection", "trust", "suspicion", "once", "note" };

        public readonly List<RewardRule> Rules = new List<RewardRule>();

        /// <summary>The file used the P3a columns (no affection column).</summary>
        public bool LegacyColumns { get; private set; }

        public static RewardTable Parse(string csv, string file, List<StoryError> errors)
        {
            var table = new RewardTable();
            var header = Header(csv);
            bool hasAffection = header.Contains("affection");
            bool hasLonging = header.Contains("longing");
            if (header.Count > 0 && !hasAffection)
            {
                table.LegacyColumns = true;
                errors?.Add(new StoryError(file, 1,
                    "old rewards.csv columns: use signal,affection,trust,suspicion,once,note" + (hasLonging ? " (the longing column is ignored: longing was removed)" : ""),
                    StorySeverity.Warning));
            }
            else if (hasLonging)
            {
                errors?.Add(new StoryError(file, 1, "the longing column is ignored (longing was removed; use affection)", StorySeverity.Warning));
            }

            foreach (var row in RoutineCsv.Rows(csv, file, errors, "signal", "affection?", "trust", "suspicion", "once", "note"))
            {
                string pattern = row.Get(0);
                if (pattern.Length == 0) { errors?.Add(row.Error("signal is empty")); continue; }
                var rule = new RewardRule { Pattern = pattern, Note = row.Get(5), File = file, Line = row.Line, Once = RoutineCsv.Bool(row.Get(4)) };
                bool ok = Number(row, 1, out rule.Affection, errors) & Number(row, 2, out rule.Trust, errors) & Number(row, 3, out rule.Suspicion, errors);
                string once = row.Get(4);
                if (once.Length > 0 && !RoutineCsv.Bool(once) && !string.Equals(once, "false", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(once, "no", StringComparison.OrdinalIgnoreCase) && once != "0")
                    errors?.Add(row.Error($"once must be true or false (got '{once}')"));
                if (ok) table.Rules.Add(rule);
            }
            return table;
        }

        static HashSet<string> Header(string csv)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var records = Csv.Parse(csv ?? "", out _, out _);
            if (records.Count > 0)
                foreach (var f in records[0].Fields) set.Add(f.Trim());
            return set;
        }

        static bool Number(RoutineCsv.Row row, int column, out float value, List<StoryError> errors)
        {
            value = 0f;
            string s = row.Get(column);
            if (s.Length == 0) return true;
            if (RoutineCsv.TryFloat(s, out value)) return true;
            errors?.Add(row.Error($"bad number '{s}'"));
            return false;
        }

        /// <summary>True if any rule matches the signal.</summary>
        public bool Covers(string signal)
        {
            foreach (var r in Rules) if (SignalPattern.Match(r.Pattern, signal)) return true;
            return false;
        }
    }

    /// <summary>
    /// P3a: applies <see cref="RewardTable"/> to incoming signals and keeps the "recent rewards" list for the debug
    /// panel. Several matching rows add up; once rows are remembered per concrete signal in <see cref="OnceGiven"/>
    /// (saved since P3b). The DSL "reward key n" step is recorded here too.
    /// </summary>
    public sealed class RewardBook
    {
        public sealed class Entry
        {
            public double Time;
            /// <summary>Signal, or "script:&lt;task&gt;" for the reward step.</summary>
            public string Source;
            /// <summary>"affection +2, trust +5".</summary>
            public string Change;
            public override string ToString() => $"{Source} -> {Change}";
        }

        public const int RecentCapacity = 5;

        public RewardTable Table;

        /// <summary>Applies a change, e.g. (key, delta) =&gt; board.Add(key, delta) (the NPC state intercepts stats).</summary>
        public Action<string, double> Apply;

        /// <summary>Keys "&lt;pattern&gt;|&lt;signal&gt;" of once rows already given.</summary>
        public readonly HashSet<string> OnceGiven = new HashSet<string>(StringComparer.Ordinal);

        readonly List<Entry> recent = new List<Entry>();

        /// <summary>Newest last.</summary>
        public IReadOnlyList<Entry> Recent => recent;

        public RewardBook(RewardTable table, Action<string, double> apply = null)
        {
            Table = table ?? new RewardTable();
            Apply = apply;
        }

        /// <summary>Apply every matching row. Returns the number of rows applied.</summary>
        public int OnSignal(string signal, double now)
        {
            if (string.IsNullOrEmpty(signal) || Table == null) return 0;
            float affection = 0f, trust = 0f, suspicion = 0f;
            int applied = 0;
            foreach (var rule in Table.Rules)
            {
                if (!SignalPattern.Match(rule.Pattern, signal)) continue;
                if (rule.Once && !OnceGiven.Add(rule.Pattern + "|" + signal)) continue;
                affection += rule.Affection;
                trust += rule.Trust;
                suspicion += rule.Suspicion;
                applied++;
            }
            if (applied == 0) return 0;

            var change = new StringBuilder();
            Change(change, "affection", affection);
            Change(change, "trust", trust);
            Change(change, "suspicion", suspicion);
            if (change.Length == 0) change.Append("no change");
            AddRecent(new Entry { Time = now, Source = signal, Change = change.ToString() });
            StoryLog.Info($"[Story] reward: {signal} -> {change}");
            return applied;
        }

        /// <summary>Record a change made elsewhere (the reward step already applied it).</summary>
        public void Record(string source, string key, double amount, double now)
        {
            AddRecent(new Entry { Time = now, Source = source, Change = key + " " + Signed(amount) });
            StoryLog.Info($"[Story] reward: {source} -> {key} {Signed(amount)}");
        }

        void Change(StringBuilder sb, string key, float delta)
        {
            if (Math.Abs(delta) < 1e-6f) return;
            Apply?.Invoke(key, delta);
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(key).Append(' ').Append(Signed(delta));
        }

        static string Signed(double v) => (v >= 0 ? "+" : "") + v.ToString("0.##", CultureInfo.InvariantCulture);

        void AddRecent(Entry e)
        {
            recent.Add(e);
            if (recent.Count > RecentCapacity) recent.RemoveAt(0);
        }
    }
}
