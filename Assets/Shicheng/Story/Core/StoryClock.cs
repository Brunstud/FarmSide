using System;
using System.Globalization;

namespace FarmSide.Story
{
    /// <summary>
    /// P3a: the parts of the shared GameClock the story uses (hour, flowing, gameMinutesPerSecond, JumpTo,
    /// StartFlow, StopFlow). The Runtime adapts GameClock (GameClockDevice); tests use a fake.
    /// The story never keeps its own time: this interface is the only way it reads or writes the clock.
    /// </summary>
    public interface IClockDevice
    {
        /// <summary>False when the scene has no GameClock.</summary>
        bool Available { get; }
        float Hour { get; }
        bool Flowing { get; }
        float MinutesPerSecond { get; }
        void JumpTo(float hour, float seconds);
        void StartFlow(float minutesPerSecond);
        void StopFlow();
    }

    /// <summary>What the clock does while no time=frozen task is active.</summary>
    public enum IdleClockMode
    {
        /// <summary>Does not flow; only scripts move it (clock jump). Tutorial / opening.</summary>
        Fixed,
        /// <summary>Flows at <see cref="StoryClock.IdleMinutesPerSecond"/>.</summary>
        Flow,
    }

    /// <summary>
    /// P3a time rules on top of the shared GameClock:
    ///   - idle mode (fixed / flow) applies whenever no time=frozen task is active;
    ///   - while a time=frozen task is active (running or paused) the clock is stopped; if anything else starts it
    ///     again (e.g. TimeRules), it is stopped again every frame and a warning is printed once;
    ///   - when the frozen task ends or is aborted, the idle mode is applied again;
    ///   - clock jump / flow / fixed come from scripts; with <see cref="ControlClock"/> off the story only reads.
    /// The director calls <see cref="Tick"/> every frame with the id of the task that freezes time (or null).
    /// Without a GameClock every time command is skipped (one warning).
    /// </summary>
    public sealed class StoryClock
    {
        public readonly IClockDevice Device;

        /// <summary>false = read only: no StopFlow / StartFlow / JumpTo from the story.</summary>
        public bool ControlClock = true;

        /// <summary>Speed of the "flow" idle mode (game minutes per real second).</summary>
        public float IdleMinutesPerSecond = 0.5f;

        public IdleClockMode IdleMode { get; private set; } = IdleClockMode.Fixed;

        /// <summary>Id of the task that currently freezes the clock, or null.</summary>
        public string FrozenBy { get; private set; }
        public bool IsFrozen => FrozenBy != null;

        public bool Available => Device != null && Device.Available;
        public float Hour => Available ? Device.Hour : 12f;

        /// <summary>Last action, for the debug panel.</summary>
        public string LastAction { get; private set; } = "-";

        bool warnedMissing, warnedExternal;
        double now, reapplyAt = -1;
        static bool warnedNoClockStatic;

        public StoryClock(IClockDevice device)
        {
            Device = device;
        }

        /// <summary>True when the GameClock exists; otherwise warns once and returns false.</summary>
        public bool CheckAvailable(string what)
        {
            if (Available) return true;
            if (!warnedMissing)
            {
                warnedMissing = true;
                StoryLog.Warn($"[Story] no GameClock in the scene: time commands are skipped (first: {what}).");
            }
            return false;
        }

        /// <summary>For runners without a StoryClock (P1 StoryRunner, tests): one warning per session.</summary>
        public static void WarnNoClockOnce(string what)
        {
            if (warnedNoClockStatic) return;
            warnedNoClockStatic = true;
            StoryLog.Warn($"[Story] no story clock (NpcDirector) for time commands; skipped (first: {what}).");
        }

        bool CanWrite(string what)
        {
            if (!CheckAvailable(what)) return false;
            if (ControlClock) return true;
            StoryLog.Info($"[Story] clock: controlClock is off, '{what}' not applied.");
            return false;
        }

        // ------------------------------------------------------------------ commands

        /// <summary>Change the idle mode (and optionally its speed). Applied at once unless a frozen task runs.</summary>
        public void SetIdleMode(IdleClockMode mode, float? minutesPerSecond = null)
        {
            IdleMode = mode;
            if (minutesPerSecond.HasValue && minutesPerSecond.Value > 0f) IdleMinutesPerSecond = minutesPerSecond.Value;
            LastAction = mode == IdleClockMode.Flow ? $"idle flow {IdleMinutesPerSecond:0.##} min/s" : "idle fixed";
            StoryLog.Info($"[Story] clock: {LastAction}{(IsFrozen ? $" (applies when '{FrozenBy}' ends)" : "")}");
            if (!IsFrozen) ApplyIdle();
        }

        /// <summary>Stop or start the GameClock according to the idle mode.</summary>
        public void ApplyIdle()
        {
            if (!CanWrite("idle mode")) return;
            if (IdleMode == IdleClockMode.Flow) Device.StartFlow(IdleMinutesPerSecond);
            else Device.StopFlow();
        }

        /// <summary>clock jump: GameClock.JumpTo (forward only, wraps past midnight).</summary>
        public void Jump(float hour, float blendSeconds)
        {
            if (!CanWrite("clock jump")) return;
            LastAction = $"jump {Format(Device.Hour)} -> {Format(hour)} ({blendSeconds:0.#} s)";
            StoryLog.Info("[Story] clock: " + LastAction);
            Device.JumpTo(hour, Math.Max(0f, blendSeconds));
            // GameClock restores its own 'flowing' at the end of a blend; re-apply the idle mode afterwards
            // in case it changed during the blend.
            reapplyAt = now + Math.Max(0f, blendSeconds) + 0.1;
        }

        // ------------------------------------------------------------------ per frame

        /// <param name="frozenBy">Id of the active task with time=frozen (story tasks by default), or null.</param>
        public void Tick(double time, string frozenBy)
        {
            now = time;
            if (frozenBy != FrozenBy)
            {
                string previous = FrozenBy;
                FrozenBy = frozenBy;
                warnedExternal = false;
                if (frozenBy != null)
                {
                    StoryLog.Info($"[Story] clock: frozen by '{frozenBy}'");
                    if (ControlClock && CheckAvailable("time=frozen")) Device.StopFlow();
                }
                else
                {
                    StoryLog.Info($"[Story] clock: '{previous}' ended, idle mode {IdleMode.ToString().ToLowerInvariant()}");
                    ApplyIdle();
                }
            }
            else if (IsFrozen && ControlClock && Available && Device.Flowing)
            {
                Device.StopFlow();
                if (!warnedExternal)
                {
                    warnedExternal = true;
                    StoryLog.Warn($"[Story] clock: something restarted the GameClock while '{FrozenBy}' (time=frozen) runs; " +
                                  "stopping it again every frame until the task ends.");
                }
            }

            if (reapplyAt >= 0 && now >= reapplyAt)
            {
                reapplyAt = -1;
                if (!IsFrozen && ControlClock && Available)
                {
                    bool wantFlow = IdleMode == IdleClockMode.Flow;
                    if (Device.Flowing != wantFlow) ApplyIdle();
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Game hours from 'from' forward to 'to' (0 to &lt; 24), wrapping past midnight.</summary>
        public static float Forward(float from, float to) => (((to - from) % 24f) + 24f) % 24f;

        /// <summary>"HH:MM".</summary>
        public static string Format(float hour)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            int h = (int)hour;
            int m = (int)((hour - h) * 60f);
            return h.ToString("00", CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture);
        }

        public string Describe()
        {
            if (!Available) return "no GameClock";
            string mode = IdleMode == IdleClockMode.Flow ? $"flow {IdleMinutesPerSecond:0.##} min/s" : "fixed";
            string frozen = IsFrozen ? $"FROZEN by {FrozenBy}" : "not frozen";
            return $"idle {mode} · {frozen}{(ControlClock ? "" : " · read only")}";
        }
    }
}
