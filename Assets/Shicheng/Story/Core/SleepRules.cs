namespace FarmSide.Story
{
    /// <summary>B2: what happens when the player gets into bed (or the story asks for sleep).</summary>
    public enum SleepDecision
    {
        /// <summary>Close the eyes, next morning.</summary>
        Sleep,
        /// <summary>bed_locked: the bed refuses (bed_refused; reactions.story thinks a line).</summary>
        Locked,
        /// <summary>Before 22:00 and the story did not allow it (bed_too_early).</summary>
        TooEarly,
        /// <summary>A sleep transition is already running.</summary>
        Busy,
        /// <summary>P1-b: sleep.hold — the player may lie in bed but does not fall asleep until the story says so (D2-08).</summary>
        Held,
    }

    /// <summary>
    /// B2: sleep rules shared by the runtime SleepController and the tests.
    ///   player_in_bed: sleep when it is bedtime (22:00-06:00) or the story allows it (sleep.allowed = true); bed_locked
    ///   refuses first; P1-b: sleep.hold = true keeps the player lying awake (the story's good night comes first).
    ///   sleep:request (the story's bedtime constraint) always sleeps, even when locked or held.
    ///   Sleeping: sleep:start -> eyes close -> clock to the next 08:30, day + 1, player to WakeSpawn -> player_awake
    ///   (still black, so a reaction can place her before the eyes open) -> eyes open.
    /// </summary>
    public static class SleepRules
    {
        public const float BedtimeHour = 22f;
        public const float NightEndHour = 6f;
        public const float WakeHour = 8.5f;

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

        public static SleepDecision Decide(bool busy, bool forced, float hour, Blackboard board)
        {
            if (busy) return SleepDecision.Busy;
            if (forced) return SleepDecision.Sleep;
            if (board != null && board.GetBool(LockedKey)) return SleepDecision.Locked;
            if (board != null && board.GetBool(HoldKey)) return SleepDecision.Held;
            if (IsBedtime(hour) || (board != null && board.GetBool(AllowedKey))) return SleepDecision.Sleep;
            return SleepDecision.TooEarly;
        }

        /// <summary>Day after sleeping (the day key starts at 1).</summary>
        public static int NextDay(Blackboard board) => (board != null ? board.GetInt(DayKey, 1) : 1) + 1;

        /// <summary>Game hours from <paramref name="hour"/> forward to the wake hour (always the next 08:30).</summary>
        public static float HoursUntilWake(float hour) => StoryClock.Forward(hour, WakeHour) < 1e-4f ? 24f : StoryClock.Forward(hour, WakeHour);
    }
}
