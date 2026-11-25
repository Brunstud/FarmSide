using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// B2: how an object in the scene is recognised as a story item without teammates adding components.
    /// A rule matches when the object's name (or one of its parents' names) contains one of the fragments
    /// (case-insensitive, spaces / '_' / '-' ignored) or its tag is one of the tags. Pure, so it is unit tested;
    /// the ScriptableObject <c>ItemCatalog</c> (Runtime) holds the rules.
    /// </summary>
    public static class ItemRules
    {
        /// <summary>"Tea Cup (1)" -&gt; "teacup1".</summary>
        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var chars = new List<char>(s.Length);
            foreach (char c in s)
                if (char.IsLetterOrDigit(c)) chars.Add(char.ToLowerInvariant(c));
            return new string(chars.ToArray());
        }

        /// <summary>True when any of the names contains a fragment, or the tag is listed.</summary>
        public static bool Matches(IEnumerable<string> names, string tag, IList<string> nameContains, IList<string> tags, IList<string> excludeContains = null)
        {
            if (tags != null && !string.IsNullOrEmpty(tag))
                foreach (var t in tags)
                    if (!string.IsNullOrEmpty(t) && string.Equals(t, tag, StringComparison.Ordinal)) return true;
            if (nameContains == null || names == null) return false;
            bool first = true;
            foreach (var raw in names)
            {
                string name = Normalize(raw);
                bool own = first;
                first = false;
                if (name.Length == 0) continue;
                bool excluded = false;
                if (excludeContains != null)
                    foreach (var x in excludeContains)
                    {
                        string nx = Normalize(x);
                        if (nx.Length > 0 && name.Contains(nx)) { excluded = true; break; }
                    }
                // G: an object whose OWN name is excluded never matches, not even through a parent's name
                // (GateKey_StandIn under the parent "GateKey", OldDoorKeySpot under OldDoorKeyPedestal).
                if (excluded && own) return false;
                if (excluded) continue;
                foreach (var fragment in nameContains)
                {
                    string f = Normalize(fragment);
                    if (f.Length > 0 && name.Contains(f)) return true;
                }
            }
            return false;
        }
    }
}
