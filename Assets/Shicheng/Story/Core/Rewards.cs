using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FarmSide.Story
{
    /// <summary>One row of rewards.csv: signal,trust,suspicion,longing,once,note.</summary>
    public sealed class RewardRule
    {
        /// <summary>Signal pattern, wildcards allowed (lesson_done:*, task_done:indoor_*).</summary>
        public string Pattern;
        public float Trust;
        public float Suspicion;
        public float Longing;
        /// <summary>Each concrete signal is rewarded only once (remembered in <see cref="RewardBook.OnceGiven"/>).</summary>
        public bool Once;
        public string Note;
        public string File;
        public int Line;

        public override string ToString() => $"{Pattern} (trust {Trust:+0.##;-0.##;0}, suspicion {Suspicion:+0.##;-0.##;0}, longing {Longing:+0.##;-0.##;0}{(Once ? ", once" : "")})";
    }

    /// <summary>P3a: rewards.csv — fixed stat changes for finished tasks and chores, driven by signals.</summary>
    public sealed class RewardTable
    {
        public readonly List<RewardRule> Rules = new List<RewardRule>();

        public static RewardTable Parse(string csv, string file, List<StoryError> errors)
        {
            var table = new RewardTable();
            foreach (var row in RoutineCsv.Rows(csv, file, errors, "signal", "trust", "suspicion", "longing", "once", "note"))
            {
                string pattern = row.Get(0);
                if (pattern.Length == 0) { errors?.Add(row.Error("signal is empty")); continue; }
                var rule = new RewardRule { Pattern = pattern, Note = row.Get(5), File = file, Line = row.Line, Once = RoutineCsv.Bool(row.Get(4)) };
                bool ok = Number(row, 1, out rule.Trust, errors) & Number(row, 2, out rule.Suspicion, errors) & Number(row, 3, out rule.Longing, errors);
                string once = row.Get(4);
                if (once.Length > 0 && !RoutineCsv.Bool(once) && !string.Equals(once, "false", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(once, "no", StringComparison.OrdinalIgnoreCase) && once != "0")
                    errors?.Add(row.Error($"once must be true or false (got '{once}')"));
                if (ok) table.Rules.Add(rule);
            }
            return table;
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
    /// (to be saved in P3b). The DSL "reward key n" step is recorded here too.
    /// </summary>
    public sealed class RewardBook
    {
        public sealed class Entry
        {
            public double Time;
            /// <summary>Signal, or "script:&lt;task&gt;" for the reward step.</summary>
            public string Source;
            /// <summary>"trust +5, suspicion -3".</summary>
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
            float trust = 0f, suspicion = 0f, longing = 0f;
            int applied = 0;
            foreach (var rule in Table.Rules)
            {
                if (!SignalPattern.Match(rule.Pattern, signal)) continue;
                if (rule.Once && !OnceGiven.Add(rule.Pattern + "|" + signal)) continue;
                trust += rule.Trust;
                suspicion += rule.Suspicion;
                longing += rule.Longing;
                applied++;
            }
            if (applied == 0) return 0;

            var change = new StringBuilder();
            Change(change, "trust", trust);
            Change(change, "suspicion", suspicion);
            Change(change, "longing", longing);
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
