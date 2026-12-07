using System;

namespace FarmSide.Story
{
    /// <summary>
    /// D3-A: the logical day. A new day starts when the game clock passes <see cref="DayStartHour"/> (08:00), by natural
    /// flow or by a jump over it (sleep, clock jump, death). Each logical day is settled once: the caller writes the
    /// returned day into the blackboard 'day' and raises "day_tick:&lt;day&gt;".
    ///   - The crossing is detected from the last observed hour (forward only, wraps past midnight), so a second call in
    ///     the same frame (the sleep transition right after its jump, then the director's per-frame call) finds nothing;
    ///     <see cref="LastTickDay"/> additionally never lets one logical day tick twice.
    ///   - <see cref="SettledDay"/> follows the blackboard day when someone else changed it (scripts, debug panel).
    ///   - count = false (Day 1-2 outside a sleep): the crossing is only noted, the day does not change (Day 1-2 story /
    ///     debug jumps must never add a day; there only the sleep transition starts the next day).
    /// Pure logic: NpcDirector observes the GameClock every frame; tests call <see cref="Observe"/> directly.
    /// </summary>
    public sealed class DayService
    {
        public const float DayStartHour = 8f;
        public const string SignalPrefix = "day_tick:";
        /// <summary>A forward step longer than this (game hours) is a tiny step backwards (float noise), ignored.</summary>
        public const float NoiseSpan = 23.999f;

        /// <summary>The last logical day whose 08:00 has been settled (or the blackboard day it follows).</summary>
        public int SettledDay { get; private set; }
        /// <summary>The last day a tick was returned for (never twice for one day).</summary>
        public int LastTickDay { get; private set; }

        float lastHour = float.NaN;

        public float LastHour => lastHour;

        /// <summary>Returns the new day when 08:00 was passed since the last call and counting is on, else 0.</summary>
        /// <param name="currentDay">The blackboard 'day' now (&lt;= 0 = unknown).</param>
        public int Observe(float hour, int currentDay, bool count = true)
        {
            if (float.IsNaN(hour)) return 0;
            if (currentDay > 0 && currentDay != SettledDay)
            {
                // A script or the debug panel moved the day: follow it (both ways).
                SettledDay = currentDay;
                if (LastTickDay > currentDay) LastTickDay = currentDay;
            }
            if (float.IsNaN(lastHour)) { lastHour = hour; return 0; }
            // Float noise just below the last value (the clock only moves forward): not a whole day.
            if (StoryClock.Forward(lastHour, hour) > NoiseSpan) return 0;
            bool crossed = NpcStateModel.Crossed(lastHour, hour, DayStartHour);
            lastHour = hour;
            if (!crossed || !count) return 0;
            int day = Math.Max(1, SettledDay + 1);
            if (day <= LastTickDay) return 0;   // this logical day was already settled
            SettledDay = day;
            LastTickDay = day;
            return day;
        }

        /// <summary>Forget the last hour (the next call only records it).</summary>
        public void Restore(int day)
        {
            SettledDay = LastTickDay = Math.Max(1, day);
            LastAnnounced = Math.Min(LastAnnounced, SettledDay);
            Resync();
        }

        public void Resync() => lastHour = float.NaN;

        /// <summary>G: the last day announced to the teammates (day_tick:&lt;n&gt;). Day 1 needs no tick.</summary>
        public int LastAnnounced { get; private set; } = 1;

        /// <summary>
        /// G: the teammates' day (Zijian's FarmCare.BeginDay, Yunfan's TaskTracker.Day) only moves on day_tick:&lt;n&gt;. When the
        /// blackboard day got ahead of the last announced one without a tick (a script "set day 2/3" fallback, a jump into a
        /// later beat, a loaded save), announce it once: returns the day to raise, else 0. Following a lower day back (debug)
        /// lets a later rise be announced again; the teammates ignore days they already have (n &lt;= their day).
        /// Call <see cref="NoteAnnounced"/> for ticks raised by <see cref="Observe"/>.
        /// </summary>
        public int Announce(int boardDay)
        {
            if (boardDay <= 0) return 0;
            if (boardDay < LastAnnounced) { LastAnnounced = boardDay; return 0; }
            if (boardDay == LastAnnounced) return 0;
            LastAnnounced = boardDay;
            return boardDay;
        }

        /// <summary>G: a day_tick:&lt;day&gt; went out (the normal 08:00 path).</summary>
        public void NoteAnnounced(int day)
        {
            if (day > LastAnnounced) LastAnnounced = day;
        }
    }
}
