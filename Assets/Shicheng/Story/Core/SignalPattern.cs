namespace FarmSide.Story
{
    /// <summary>
    /// Signal matching with wildcards: '*' matches any run of characters (including none), '?' exactly one.
    /// Case-sensitive. Example: "enter:field_*" matches "enter:field_a" and "enter:field_".
    /// </summary>
    public static class SignalPattern
    {
        public static bool HasWildcard(string pattern) => pattern != null && (pattern.IndexOf('*') >= 0 || pattern.IndexOf('?') >= 0);

        /// <summary>P3a (debug F11): a concrete signal matching the pattern ('*' -&gt; "test", '?' -&gt; "x").</summary>
        public static string Example(string pattern) => (pattern ?? "").Replace("*", "test").Replace("?", "x");

        public static bool Match(string pattern, string signal)
        {
            if (pattern == null || signal == null) return false;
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
