using System;
using System.Diagnostics;

namespace FarmSide.Story
{
    /// <summary>
    /// V0.5 Part 2 (click must answer): the channel between a click on Kuri and the teach / nudge step that is waiting right now.
    /// A wait step that has a nudge line (teach nudge= / wait_signal else=) calls <see cref="MarkReady"/> every tick; the click
    /// responder asks <see cref="MainHintReady"/> and, if it is, <see cref="Request"/>s the hint; the step takes the request on its next
    /// tick and says its own nudge line right away (the "hint of the current main-line task", no new voiced line). The hint does not
    /// count as one of the step's timed nudges. Real time (Stopwatch), so a paused story never looks ready.
    /// </summary>
    public static class ClickHints
    {
        const long ReadyWindowMs = 300;
        const long RequestWindowMs = 1500;
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static long lastReady = -100000, requestedAt = -100000;

        static long Now => Clock.ElapsedMilliseconds;

        /// <summary>A nudge-capable wait step is running (called every tick by the step).</summary>
        public static void MarkReady() => lastReady = Now;

        public static bool MainHintReady => Now - lastReady <= ReadyWindowMs;

        public static void Request() => requestedAt = Now;

        /// <summary>The waiting step takes the pending request (once). False when none or when it is stale.</summary>
        public static bool TryTake()
        {
            if (Now - requestedAt > RequestWindowMs) return false;
            requestedAt = -100000;
            return true;
        }

        public static void Reset() { lastReady = requestedAt = -100000; }
    }

    public enum ClickReplyKind { FaceOnly, MainHint, Commission, Busy, Pool }

    /// <summary>What the responder knows when Kuri is clicked (all plain values; filled by KuriClickTarget).</summary>
    public struct ClickContext
    {
        /// <summary>Dangerous tea, knife chase, the stargaze music lock, the fixed fireside performance.</summary>
        public bool Protected;
        /// <summary>The previous click was answered (voiced) a moment ago: this one only turns / looks.</summary>
        public bool Rapid;
        public bool MainHintReady;
        /// <summary>A story task owns her (it takes npc:click itself: free time, d2_fridge_hint, ...).</summary>
        public bool StoryActive;
        /// <summary>Id of the line that repeats an open Day 3+ commission, or null.</summary>
        public string CommissionLine;
        /// <summary>She is in the middle of an activity (react_click_busy's condition).</summary>
        public bool BusyActivity;
        /// <summary>react_click_busy is off its 90 s cooldown.</summary>
        public bool BusyReady;
        /// <summary>A line of the existing social pool, or null.</summary>
        public string PoolLine;
    }

    public static class ClickReplyPlanner
    {
        /// <summary>
        /// Priority: (1) the hint of the current main-line task, (2) an open commission hint, (3) the short busy reply while she works
        /// (react_click_busy, spoken by the story reaction), (4) a random line of the social pool. Protected states and rapid clicks
        /// get nothing but the face / look. A story task that owns her is never talked over.
        /// </summary>
        public static ClickReplyKind Decide(in ClickContext c, out string line)
        {
            line = null;
            if (c.Protected || c.Rapid) return ClickReplyKind.FaceOnly;
            if (c.MainHintReady) return ClickReplyKind.MainHint;
            if (c.StoryActive) return ClickReplyKind.FaceOnly;
            if (!string.IsNullOrEmpty(c.CommissionLine)) { line = c.CommissionLine; return ClickReplyKind.Commission; }
            if (c.BusyActivity && c.BusyReady) return ClickReplyKind.Busy;
            if (!string.IsNullOrEmpty(c.PoolLine)) { line = c.PoolLine; return ClickReplyKind.Pool; }
            return ClickReplyKind.FaceOnly;
        }
    }
}
