using System;
using System.Globalization;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// R2-P1: the Day 1-2 bedtime constraint (StoryMasterOutline 0.4, Playtest_R2 #2). The story arms it after her good
    /// night (reactions.story bedtime_drowsy: emit bedtime:start); from then on, while the player is not in bed:
    ///   after <see cref="DrowsySeconds"/>: bedtime.drowsy = true  -&gt; the script thinks the tired line, emits vision:drowsy
    ///                                                           (the view edges darken slowly: no sudden black);
    ///   <see cref="SleepSeconds"/> later:   bedtime.sleep = true   -&gt; the script emits sleep:request (eyes close, next day).
    /// It counts real seconds on the director, outside the story runner, so a reaction that pauses the story (study
    /// thoughts, bed refused ...) never restarts the count. Exempt while bed_locked or sleep.hold is true (Day 2 night
    /// investigation until the safe note; her return before she has looked in): the count stays at 0 and starts only when
    /// both are false again. sleep:start or player_awake switch it off (never twice for one night); a jump / load
    /// (Director.AbortAll) too. Both times live in NpcStatsConfig (Bedtime), clamped by <see cref="BedtimeLimits"/>.
    /// </summary>
    public sealed class BedtimeCurfew
    {
        public const string SignalStart = "bedtime:start";
        public const string SignalCancel = "bedtime:cancel";
        /// <summary>System key (read-only, not saved): the first stage is due (thought + darker view edges).</summary>
        public const string DrowsyKey = "bedtime.drowsy";
        /// <summary>System key (read-only, not saved): the eyes should close now.</summary>
        public const string SleepKey = "bedtime.sleep";

        public static bool IsKey(string key) => key == DrowsyKey || key == SleepKey;

        public enum Phase { Off, Counting, Drowsy, Sleep }

        public float DrowsySeconds = BedtimeLimits.DefaultDrowsySeconds;
        public float SleepSeconds = BedtimeLimits.DefaultSleepSeconds;

        public Phase Current { get; private set; } = Phase.Off;
        /// <summary>Seconds counted since it was armed (or since the last exemption ended).</summary>
        public double Elapsed { get; private set; }
        public bool Exempt { get; private set; }

        double last = double.NaN;

        float Drowsy => BedtimeLimits.ClampSeconds(DrowsySeconds);
        float Sleep => BedtimeLimits.ClampSeconds(SleepSeconds);

        /// <summary>Signals: bedtime:start arms (idempotent), bedtime:cancel / sleep:start / player_awake switch it off.</summary>
        public void OnSignal(string signal, double now, Blackboard board)
        {
            if (signal == SignalStart)
            {
                if (Current != Phase.Off) return;
                Current = Phase.Counting;
                Elapsed = 0;
                last = now;
                Write(board);
                StoryLog.Info($"[Story] bedtime: armed (drowsy after {Drowsy:0} s, eyes close {Sleep:0} s later).");
            }
            else if (signal == SignalCancel || signal == SignalMemory.SignalSleepStart || signal == SignalMemory.SignalAwake)
            {
                if (Current == Phase.Off) return;
                StoryLog.Info($"[Story] bedtime: off ({signal}).");
                Stop(board);
            }
        }

        public void Stop(Blackboard board)
        {
            Current = Phase.Off;
            Elapsed = 0;
            Exempt = false;
            last = double.NaN;
            Write(board);
        }

        /// <summary>Debug: jump to the next stage now.</summary>
        public void SkipStage(Blackboard board)
        {
            if (Current == Phase.Counting) Elapsed = Drowsy;
            else if (Current == Phase.Drowsy) Elapsed = Drowsy + Sleep;
        }

        public void Tick(double now, Blackboard board)
        {
            if (Current == Phase.Off) return;
            double dt = double.IsNaN(last) ? 0 : Math.Max(0, now - last);
            last = now;
            if (board != null && board.GetBool(SignalMemory.PlayerAsleepKey)) { Stop(board); return; }

            Exempt = board != null && (board.GetBool(SleepRules.LockedKey) || board.GetBool(SleepRules.HoldKey));
            if (Exempt)
            {
                Elapsed = 0;   // the count starts again once the exemption is over
                return;
            }
            Elapsed += dt;
            var next = Current;
            if (Current == Phase.Counting && Elapsed >= Drowsy) next = Phase.Drowsy;
            if (next == Phase.Drowsy && Elapsed >= Drowsy + Sleep) next = Phase.Sleep;
            if (next == Current) return;
            Current = next;
            StoryLog.Info($"[Story] bedtime: {(next == Phase.Drowsy ? "drowsy (tired thought, darker view edges)" : "eyes close (sleep:request)")} after {Elapsed:0} s.");
            Write(board);
        }

        void Write(Blackboard board)
        {
            if (board == null) return;
            board.SetSystem(DrowsyKey, StoryValue.From(Current == Phase.Drowsy || Current == Phase.Sleep));
            board.SetSystem(SleepKey, StoryValue.From(Current == Phase.Sleep));
        }

        /// <summary>Real seconds until the next stage, or -1 when off / done.</summary>
        public double SecondsToNext => Current == Phase.Counting ? Math.Max(0, Drowsy - Elapsed)
            : Current == Phase.Drowsy ? Math.Max(0, Drowsy + Sleep - Elapsed) : -1;

        /// <summary>"drowsy in 0:42" / "eyes close in 0:37" / "off" (debug panel).</summary>
        public string Describe()
        {
            switch (Current)
            {
                case Phase.Counting: return $"drowsy in {Clock(SecondsToNext)}{(Exempt ? " (exempt: bed_locked / sleep.hold, count held at 0)" : "")}";
                case Phase.Drowsy: return $"drowsy now · eyes close in {Clock(SecondsToNext)}{(Exempt ? " (exempt)" : "")}";
                case Phase.Sleep: return "eyes closing (sleep:request due)";
                default: return "off";
            }
        }

        static string Clock(double s)
        {
            int t = (int)Math.Ceiling(s);
            return $"{t / 60}:{(t % 60).ToString("00", CultureInfo.InvariantCulture)}";
        }
    }

    /// <summary>R2-P1: defaults and limits of the bedtime numbers in NpcStatsConfig (Bedtime).</summary>
    public static class BedtimeLimits
    {
        public const float DefaultDrowsySeconds = 60f, DefaultSleepSeconds = 60f;
        public const float MinSeconds = 10f, MaxSeconds = 600f;
        public const float DefaultVignetteStrength = 0.85f, MinVignetteStrength = 0.1f, MaxVignetteStrength = 0.95f;
        public const float DefaultVignetteSeconds = 25f, MinVignetteSeconds = 1f, MaxVignetteSeconds = 120f;

        public static float ClampSeconds(float s) => Mathf.Clamp(float.IsNaN(s) ? DefaultDrowsySeconds : s, MinSeconds, MaxSeconds);
        public static float ClampStrength(float s) => Mathf.Clamp(float.IsNaN(s) ? DefaultVignetteStrength : s, MinVignetteStrength, MaxVignetteStrength);
        public static float ClampVignetteSeconds(float s) => Mathf.Clamp(float.IsNaN(s) ? DefaultVignetteSeconds : s, MinVignetteSeconds, MaxVignetteSeconds);
    }
}
