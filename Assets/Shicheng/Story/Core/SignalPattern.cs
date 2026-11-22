namespace FarmSide.Story
{
    /// <summary>
    /// Signal matching with wildcards: '*' matches any run of characters (including none), '?' exactly one.
    /// Case-sensitive. Example: "enter:field_*" matches "enter:field_a" and "enter:field_".
    /// P0: '|' separates alternatives ("light_on:bedroom|outfit:work" matches either signal).
    /// </summary>
    public static class SignalPattern
    {
        public const char Separator = '|';

        public static bool HasWildcard(string pattern) => pattern != null && (pattern.IndexOf('*') >= 0 || pattern.IndexOf('?') >= 0);

        /// <summary>P0: the alternatives of a pattern ("a|b" -&gt; a, b; empty parts dropped).</summary>
        public static string[] Alternatives(string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return new string[0];
            if (pattern.IndexOf(Separator) < 0) return new[] { pattern };
            var parts = new System.Collections.Generic.List<string>();
            foreach (var part in pattern.Split(Separator))
                if (part.Length > 0) parts.Add(part);
            return parts.ToArray();
        }

        /// <summary>P3a (debug F11): a concrete signal matching the pattern ('*' -&gt; "test", '?' -&gt; "x"; P0: first alternative).</summary>
        public static string Example(string pattern)
        {
            var alternatives = Alternatives(pattern);
            return (alternatives.Length > 0 ? alternatives[0] : "").Replace("*", "test").Replace("?", "x");
        }

        /// <summary>
        /// F2b: a pattern written with a former name still matches the renamed signal (SignalAliases), so old scripts keep working:
        /// the signal is tried as given, then as its canonical name, then under every former name of that canonical name.
        /// </summary>
        public static bool Match(string pattern, string signal)
        {
            if (pattern == null || signal == null) return false;
            if (MatchPattern(pattern, signal)) return true;
            string canonical = SignalAliases.Canonical(signal);
            if (canonical != signal && MatchPattern(pattern, canonical)) return true;
            foreach (var old in SignalAliases.OldNamesOf(canonical))
                if (old != signal && MatchPattern(pattern, old)) return true;
            return false;
        }

        static bool MatchPattern(string pattern, string signal)
        {
            if (pattern.IndexOf(Separator) < 0) return MatchOne(pattern, signal);
            foreach (var part in pattern.Split(Separator))
                if (part.Length > 0 && MatchOne(part, signal)) return true;
            return false;
        }

        static bool MatchOne(string pattern, string signal)
        {
            int p = 0, s = 0, starP = -1, starS = 0;
            while (s < signal.Length)
            {
                if (p < pattern.Length && (pattern[p] == '?' || pattern[p] == signal[s]))
                {
                    p++;
                    s++;
                }
                else if (p < pattern.Length && pattern[p] == '*')
                {
                    starP = p++;
                    starS = s;
                }
                else if (starP >= 0)
                {
                    p = starP + 1;
                    s = ++starS;
                }
                else
                {
                    return false;
                }
            }
            while (p < pattern.Length && pattern[p] == '*') p++;
            return p == pattern.Length;
        }
    }
}
