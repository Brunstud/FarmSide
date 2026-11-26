using System;
using System.Text;

namespace FarmSide.Story
{
    /// <summary>
    /// P0: automatic blackboard record of received signals (written by the Director, read-only for scripts).
    ///   seen.&lt;signal&gt; = true for every signal ("sowed:plot_1:carrot" -&gt; seen.sowed.plot_1.carrot);
    ///   held.&lt;item&gt;  = true on item_pickup:&lt;item&gt;, false on item_drop:&lt;item&gt;;
    ///   wait.matched     = the signal that finished the last wait_signal (string, written by the step).
    /// A signal with three or more ':' parts also records its first and last part ("sowed:plot_1:carrot" -&gt;
    /// seen.sowed.carrot as well), so a script can ask "carrots sown on any plot" (wait_until seen.sowed.carrot).
    /// P0 sleep state (signals from the bed / sleep transition, B2):
    ///   player_in_bed -&gt; player_in_bed = true;  player_out_of_bed -&gt; player_in_bed = false;
    ///   sleep:start   -&gt; player_asleep = true;   player_awake -&gt; player_asleep = false, player_in_bed = false.
    /// Both keys are read-only for scripts and not saved (a loaded game starts awake, out of bed).
    /// B1 patch: mode.free (read-only, derived, not saved) is true in free mode: Day 3 onward, Farm Life, Sandbox.
    /// Key conversion: ASCII letters are lower-cased, ':' and any character outside [a-z0-9_] become '.', repeated dots
    /// collapse and outer dots are trimmed. seen.* is saved, held.* is not (what the player holds is not restored).
    /// P1-a patch: player.in.&lt;zoneId&gt; (StoryZones, written by the NPC state) is read-only and not saved either.
    /// P1-b: npc.offstage (Director) and debug.sees_player (debug panel, consumed by on_see) are read-only and not saved.
    /// R2-P1: bedtime.drowsy / bedtime.sleep (BedtimeCurfew) and lead.gave_up (lead ... timeout=) are read-only and not saved.
    /// </summary>
    public static class SignalMemory
    {
        public const string SeenPrefix = "seen.";
        public const string HeldPrefix = "held.";
        public const string WaitMatchedKey = "wait.matched";
        public const string PickupPrefix = "item_pickup:";
        public const string DropPrefix = "item_drop:";
        /// <summary>Longer keys are not recorded.</summary>
        public const int MaxKeyLength = 96;

        /// <summary>Signals not recorded under seen.* (free text).</summary>
        static readonly string[] Unrecorded = { "hint:", OutfitKeys.SignalChangedPrefix };   // O1: would also read as seen.outfit.work

        public const string PlayerInBedKey = "player_in_bed";
        public const string PlayerAsleepKey = "player_asleep";
        /// <summary>B1 patch: read-only, derived, not saved. True in free mode (see <see cref="StoryMode"/>).</summary>
        public const string ModeFreeKey = StoryMode.FreeKey;
        public const string SignalInBed = "player_in_bed";
        public const string SignalOutOfBed = "player_out_of_bed";
        public const string SignalSleepStart = "sleep:start";
        public const string SignalAwake = "player_awake";

        /// <summary>P0: signal -&gt; (key, value) writes of the sleep state.</summary>
        static readonly (string Signal, string Key, bool Value)[] StateSignals =
        {
            (SignalInBed, PlayerInBedKey, true),
            (SignalOutOfBed, PlayerInBedKey, false),
            (SignalSleepStart, PlayerAsleepKey, true),
            (SignalAwake, PlayerAsleepKey, false),
            (SignalAwake, PlayerInBedKey, false),
        };

        /// <summary>True for keys only the system writes (seen.*, held.*, player_in_bed, player_asleep).</summary>
        public static bool IsSystemKey(string key) => key != null &&
            (key.StartsWith(SeenPrefix, StringComparison.Ordinal) || key.StartsWith(HeldPrefix, StringComparison.Ordinal) ||
             key.StartsWith(StoryZoneCatalog.PlayerInPrefix, StringComparison.Ordinal) ||
             key == PlayerInBedKey || key == PlayerAsleepKey || key == ModeFreeKey ||
             key == Stage.OffstageKey || key == SightWatch.DebugKey || FreeTime.IsKey(key) || BedtimeCurfew.IsKey(key) || SongClock.IsKey(key) || key == Steps.LeadStep.GaveUpKey || key == Steps.GotoStep.FailedKey);

        /// <summary>False for system keys that a save file must not keep (held.*, the sleep state).</summary>
        public static bool IsSaved(string key) => key == null ||
            (!key.StartsWith(HeldPrefix, StringComparison.Ordinal) && !key.StartsWith(StoryZoneCatalog.PlayerInPrefix, StringComparison.Ordinal) &&
             key != PlayerInBedKey && key != PlayerAsleepKey && key != ModeFreeKey &&
             key != Stage.OffstageKey && key != SightWatch.DebugKey && !FreeTime.IsKey(key) && !BedtimeCurfew.IsKey(key) && !SongClock.IsKey(key) && key != Steps.LeadStep.GaveUpKey && key != Steps.GotoStep.FailedKey);

        /// <summary>Keys scripts may read without declaring them (seen.*, held.*, wait.matched).</summary>
        public static bool IsKnownReadKey(string key) => IsSystemKey(key) || key == WaitMatchedKey;

        /// <summary>"sowed:plot_1:carrot" -&gt; "sowed.plot_1.carrot"; null when nothing usable is left.</summary>
        public static string ToKeyPart(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var sb = new StringBuilder(text.Length);
            foreach (char raw in text)
            {
                char c = raw >= 'A' && raw <= 'Z' ? (char)(raw + 32) : raw;
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
                if (ok) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '.') sb.Append('.');
            }
            while (sb.Length > 0 && sb[sb.Length - 1] == '.') sb.Length--;
            return sb.Length > 0 ? sb.ToString() : null;
        }

        /// <summary>Blackboard key for a seen signal, or null when it is not recorded.</summary>
        public static string SeenKey(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return null;
            foreach (var prefix in Unrecorded)
                if (signal.StartsWith(prefix, StringComparison.Ordinal)) return null;
            return Compose(SeenPrefix, signal);
        }

        /// <summary>Blackboard key for a held item ("study_key" -&gt; held.study_key), or null.</summary>
        public static string HeldKey(string itemId) => Compose(HeldPrefix, itemId);

        static string Compose(string prefix, string text)
        {
            string part = ToKeyPart(text);
            if (part == null) return null;
            string key = prefix + part;
            return key.Length <= MaxKeyLength && Blackboard.IsValidKey(key) ? key : null;
        }

        /// <summary>"sowed:plot_1:carrot" -&gt; seen.sowed.carrot (signals with 3+ ':' parts), otherwise null.</summary>
        public static string SummaryKey(string signal)
        {
            if (SeenKey(signal) == null) return null;
            var parts = signal.Split(':');
            if (parts.Length < 3) return null;
            string first = ToKeyPart(parts[0]), last = ToKeyPart(parts[parts.Length - 1]);
            if (first == null || last == null) return null;
            return Compose(SeenPrefix, first + "." + last);
        }

        /// <summary>
        /// G: the seen key pattern of a signal pattern ("tilled:plot_*" -&gt; "seen.tilled.plot_*"; '*' / '?' are kept),
        /// or null. Same conversion as <see cref="ToKeyPart"/> otherwise.
        /// </summary>
        public static string SeenKeyPattern(string signalPattern)
        {
            if (string.IsNullOrEmpty(signalPattern)) return null;
            var sb = new StringBuilder(signalPattern.Length);
            foreach (char raw in signalPattern)
            {
                char c = raw >= 'A' && raw <= 'Z' ? (char)(raw + 32) : raw;
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '*' || c == '?';
                if (ok) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '.') sb.Append('.');
            }
            while (sb.Length > 0 && sb[sb.Length - 1] == '.') sb.Length--;
            return sb.Length > 0 ? SeenPrefix + sb : null;
        }

        /// <summary>
        /// G ("wait_signal ... seen"): has a signal matching the pattern already been recorded under seen.*? Each '|' alternative
        /// is tried in order (also under its canonical name); <paramref name="matched"/> = that alternative (the concrete
        /// signal when it has no wildcard). Lets a beat pass when the player did the thing before she asked.
        /// </summary>
        public static bool AnySeen(Blackboard board, string signalPattern, out string matched)
        {
            matched = null;
            if (board == null || string.IsNullOrEmpty(signalPattern)) return false;
            foreach (var alternative in SignalPattern.Alternatives(signalPattern))
            {
                foreach (var form in new[] { alternative, SignalAliases.Canonical(alternative) })
                {
                    string keyPattern = SeenKeyPattern(form);
                    if (keyPattern == null) continue;
                    if (!SignalPattern.HasWildcard(keyPattern))
                    {
                        if (board.GetBool(keyPattern)) { matched = alternative; return true; }
                        continue;
                    }
                    foreach (var key in board.Keys)
                        if (key.StartsWith(SeenPrefix, StringComparison.Ordinal) && SignalPattern.Match(keyPattern, key) && board.GetBool(key))
                        {
                            matched = alternative;
                            return true;
                        }
                }
            }
            return false;
        }

        /// <summary>Write seen.* / held.* for one signal (system writes). Returns true when something was recorded.</summary>
        public static bool Record(Blackboard board, string signal)
        {
            if (board == null || string.IsNullOrEmpty(signal)) return false;
            signal = SignalAliases.Canonical(signal);
            bool any = false;
            string seen = SeenKey(signal);
            if (seen != null)
            {
                board.SetSystem(seen, StoryValue.From(true));
                any = true;
                // F2b: a condition written with the old name (seen.task_done.indoor_sweep) keeps working
                foreach (var old in SignalAliases.OldNamesOf(signal))
                {
                    string oldKey = SeenKey(old);
                    if (oldKey != null) board.SetSystem(oldKey, StoryValue.From(true));
                }
            }
            string summary = SummaryKey(signal);
            if (summary != null && summary != seen) board.SetSystem(summary, StoryValue.From(true));
            string held = null;
            bool holding = false;
            if (signal.StartsWith(PickupPrefix, StringComparison.Ordinal))
            {
                held = HeldKey(signal.Substring(PickupPrefix.Length));
                holding = true;
            }
            else if (signal.StartsWith(DropPrefix, StringComparison.Ordinal))
            {
                held = HeldKey(signal.Substring(DropPrefix.Length));
            }
            if (held != null)
            {
                board.SetSystem(held, StoryValue.From(holding));
                any = true;
            }
            foreach (var state in StateSignals)
                if (signal == state.Signal)
                {
                    board.SetSystem(state.Key, StoryValue.From(state.Value));
                    any = true;
                }
            return any;
        }
    }
}

namespace FarmSide.Story
{
    /// <summary>
    /// B1 patch: the read-only blackboard key <c>mode.free</c> — "she lives by her routine, no fixed story beat is running".
    /// True in Farm Life and Sandbox (the entrances call <c>NpcDirector.SetFreeSession(true)</c>) and from Day 3 on in the
    /// story (the day scripts write <c>day</c>; Day 1-2 stay false so their own beats say good morning / good night).
    /// Daily reactions (good morning / good night) use it instead of <c>day &gt;= 3</c>.
    /// </summary>
    public static class StoryMode
    {
        public const string FreeKey = "mode.free";
        /// <summary>First story day that is free mode.</summary>
        public const int FreeFromDay = 3;

        public static bool Compute(bool freeSession, Blackboard board) =>
            freeSession || (board != null && board.GetInt("day", 1) >= FreeFromDay);

        /// <summary>Write mode.free (system write; the key is read-only for scripts).</summary>
        public static void Mirror(Blackboard board, bool freeSession)
        {
            if (board == null) return;
            bool free = Compute(freeSession, board);
            if (!board.TryGet(FreeKey, out var current) || current.AsBool != free)
                board.SetSystem(FreeKey, StoryValue.From(free));
        }
    }
}
