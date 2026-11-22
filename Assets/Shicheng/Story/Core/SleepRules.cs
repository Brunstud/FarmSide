namespace FarmSide.Story
{
    /// <summary>B2: what happens when the player gets into bed (or the story asks for sleep).</summary>
    public enum SleepDecision
    {
        /// <summary>Close the eyes, next morning.</summary>
        Sleep,
        /// <summary>bed_locked: the bed refuses (bed_refused; reactions.story thinks a line).</summary>
        Locked,
        /// <summary>Before 22:00 and the story did not allow it (bed_too_early). D3-A: Day 3+ outside the sleep window.</summary>
        TooEarly,
        /// <summary>A sleep transition is already running.</summary>
        Busy,
        /// <summary>P1-b: sleep.hold — the player may lie in bed but does not fall asleep until the story says so (D2-08).</summary>
        Held,
        /// <summary>D3-A (D-03): SleepBlocked (danger tea pending / running / chase): only the inner voice (bed_too_early).</summary>
        Blocked,
    }

    /// <summary>
    /// B2: sleep rules shared by the runtime SleepController and the tests.
    ///   player_in_bed: sleep when it is bedtime (22:00-06:00) or the story allows it (sleep.allowed = true); bed_locked
    ///   refuses first; P1-b: sleep.hold = true keeps the player lying awake (the story's good night comes first).
    ///   D3-A (D-03) / F2b, Day 3+ free mode: the player may stay up all night (nothing forces sleep); the bed sleeps inside
    ///   the window <see cref="FreeSleepFrom"/> &lt;= hour &lt; <see cref="FreeSleepUntil"/> (18:00-05:00; 05:00 itself is
    ///   outside); outside it, or while SleepBlocked, only the inner voice plays (bed_too_early). The window lives in these
    ///   two constants only. Whether the player may sleep is decided HERE, never by the bed: Yunfan's Bed only raises
    ///   player_in_bed[:day] on every click (F2b), no chores / time / once-only conditions on his side.
    ///   Idempotent: a repeated player_in_bed while the transition runs is Busy (nothing happens twice).
    ///   Day 1: Yunfan's old one-shot task_done:sleep_day1 may arrive as well as player_in_bed; we consume only
    ///   player_in_bed (task_done:sleep_day1 is ignored on purpose), so the two never sleep twice.
    ///   sleep:request (the story's bedtime constraint) always sleeps, even when locked, held or blocked.
    ///   Sleeping: sleep:start -> eyes close -> clock to the next 08:30 (the day service counts the 08:00 it passes),
    ///   player to WakeSpawn -> player_awake (still black, so a reaction can place her before the eyes open) -> eyes open.
    /// </summary>
    public static class SleepRules
    {
        public const float BedtimeHour = 22f;
        public const float NightEndHour = 6f;
        public const float WakeHour = 8.5f;

        /// <summary>F2b: Day 3+ bed window start (inclusive, game hour). The ONE place to change the window.</summary>
        public const float FreeSleepFrom = 18f;
        /// <summary>F2b: Day 3+ bed window end (exclusive: 05:00 sharp cannot sleep). Wraps past midnight.</summary>
        public const float FreeSleepUntil = 5f;
        /// <summary>"18:00-05:00" for logs and the debug panel, derived from the two constants above.</summary>
        public static string FreeWindowLabel => StoryClock.Format(FreeSleepFrom) + "-" + StoryClock.Format(FreeSleepUntil);

        public const string AllowedKey = "sleep.allowed";
        /// <summary>P1-b: script key. True = lying in bed does not start the sleep (no refusal either); sleep:request still does.</summary>
        public const string HoldKey = "sleep.hold";
        public const string LockedKey = "bed_locked";
        public const string DayKey = "day";

        public const string SignalRequest = "sleep:request";
        public const string SignalDrowsy = "vision:drowsy";
        public const string SignalRefused = "bed_refused";
        public const string SignalTooEarly = "bed_too_early";

        public static bool IsBedtime(float hour) => hour >= BedtimeHour || hour < NightEndHour;

        /// <summary>F2b: Day 3+ the bed works from <see cref="FreeSleepFrom"/> until just before <see cref="FreeSleepUntil"/> (18:00-05:00).</summary>
        public static bool InFreeSleepWindow(float hour) => NpcStatsSettings.InWindow(hour, FreeSleepFrom, FreeSleepUntil);

        /// <param name="freeMode">D3-A: Day 3+ free mode (the Day 3 sleep window and SleepBlocked apply).</param>
        /// <param name="sleepBlocked">D3-A: danger tea pending / running / chase (free mode only).</param>
        public static SleepDecision Decide(bool busy, bool forced, float hour, Blackboard board, bool freeMode = false, bool sleepBlocked = false)
        {
            if (busy) return SleepDecision.Busy;
            if (forced) return SleepDecision.Sleep;
            if (board != null && board.GetBool(LockedKey)) return SleepDecision.Locked;
            if (board != null && board.GetBool(HoldKey)) return SleepDecision.Held;
            if (freeMode)
            {
                if (sleepBlocked) return SleepDecision.Blocked;
                return InFreeSleepWindow(hour) ? SleepDecision.Sleep : SleepDecision.TooEarly;
            }
            if (IsBedtime(hour) || (board != null && board.GetBool(AllowedKey))) return SleepDecision.Sleep;
            return SleepDecision.TooEarly;
        }

        /// <summary>Day after sleeping (the day key starts at 1). D3-A: the runtime now counts days with <see cref="DayService"/>.</summary>
        public static int NextDay(Blackboard board) => (board != null ? board.GetInt(DayKey, 1) : 1) + 1;

        /// <summary>Game hours from <paramref name="hour"/> forward to the wake hour (always the next 08:30).</summary>
        public static float HoursUntilWake(float hour) => StoryClock.Forward(hour, WakeHour) < 1e-4f ? 24f : StoryClock.Forward(hour, WakeHour);
    }

    /// <summary>
    /// G: the entrance from Yunfan's real bed. His Bed raises player_in_bed:&lt;n&gt; on EVERY pillow grab (a held grip or a
    /// few quick grabs = a burst) and never player_out_of_bed; on Day 1 the same grab may also raise task_done:sleep_day1.
    ///   - only player_in_bed[:n] asks for sleep (task_done:sleep_day1 never does: one grab = at most one request);
    ///   - a repeat within <see cref="DebounceSeconds"/> real seconds of the last accepted one is ignored;
    ///   - a running sleep transition answers Busy anyway (SleepRules.Decide).
    /// Since the bed has no "got up" signal, a refused grab (locked / too early / blocked) does not leave the player "in
    /// bed": <see cref="ClearsInBed"/> tells the controller to reset player_in_bed; waking up resets it as before.
    /// </summary>
    public sealed class BedEntry
    {
        public const double DefaultDebounceSeconds = 1.0;

        public double DebounceSeconds = DefaultDebounceSeconds;
        double lastAccepted = double.NegativeInfinity;

        /// <summary>True when this signal should become one sleep request now.</summary>
        public bool Accept(string signal, double now)
        {
            if (SignalAliases.Canonical(signal) != SignalMemory.SignalInBed) return false;
            if (now - lastAccepted < DebounceSeconds) return false;
            lastAccepted = now;
            return true;
        }

        /// <summary>The grab was refused: the player is not lying in bed afterwards.</summary>
        public static bool ClearsInBed(SleepDecision decision) =>
            decision == SleepDecision.Locked || decision == SleepDecision.TooEarly || decision == SleepDecision.Blocked;
    }
}
