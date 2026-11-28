using System;
using System.Diagnostics;

namespace FarmSide.Story
{
    /// <summary>
    /// V0.5: implemented by movement steps (lead, goto, seek, approach, free_time while walking) so a mid-walk click
    /// never stops Kuri, plays a non-interrupting overlay line, and promotes plain walks to lead-style waiting until arrival.
    /// </summary>
    public interface IWalkStep
    {
        bool IsWalkingNow(StepContext c);
        void OnWalkClick(StepContext c);
        string WalkFollowLine { get; }
    }

    /// <summary>
    /// V0.5: shared lead-style follow tolerance for a plain walk (goto / free_time Going) promoted by a mid-walk click.
    /// Keeps her walking while the player is within leadWaitDistance (default 6.5 m); waits (after clearing any doorway)
    /// when the player falls behind, and resumes once they catch up to leadResumeDistance (default 3.5 m).
    /// </summary>
    public static class WalkAsLead
    {
        public static float EffectiveWait(INpcActor actor)
        {
            float w = actor is ILeadTuningActor t && t.LeadWaitDistance >= 1f ? t.LeadWaitDistance : Steps.LeadStep.DefaultWait;
            float n = actor is ILeadTuningActor tn && tn.LeadResumeDistance >= 1f ? tn.LeadResumeDistance : Steps.LeadStep.DefaultNear;
            return Math.Max(n, w);
        }

        public static float EffectiveNear(INpcActor actor)
        {
            float n = actor is ILeadTuningActor t && t.LeadResumeDistance >= 1f ? t.LeadResumeDistance : Steps.LeadStep.DefaultNear;
            return Math.Min(n, EffectiveWait(actor));
        }

        /// <summary>Returns true while she is paused waiting for the lagging player to catch up.</summary>
        public static bool TickWait(StepContext c, ref bool waiting, Action resumeMove)
        {
            float d = c.Actor.PlayerPathDistance;
            float wait = EffectiveWait(c.Actor);
            float near = EffectiveNear(c.Actor);
            bool inDoorway = c.Actor is IDoorTraversalActor door && door.IsTraversingDoorway;

            if (!waiting)
            {
                if (!inDoorway && !float.IsInfinity(d) && d > wait)
                {
                    waiting = true;
                    c.Actor.StopMoving();
                    c.Actor.Face(Steps.TargetNames.Player);
                    return true;
                }
                return false;
            }

            if (float.IsInfinity(d) || d <= near)
            {
                waiting = false;
                c.Actor.Face(Steps.TargetNames.None);
                resumeMove?.Invoke();
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// V0.5 Part 2 (click must answer): the channel between a click on Kuri and the teach / nudge step that is waiting right now.
    /// A wait step that has a nudge line (teach nudge= / wait_signal else= / receive else= / wait_player else=) calls
    /// <see cref="MarkReady"/> every tick; the click responder asks <see cref="MainHintReady"/> and, if it is, <see cref="Request"/>s
    /// the hint; the step takes the request on its next tick and says its own nudge line right away (the "hint of the current
    /// main-line task", no new voiced line). The hint does not count as one of the step's timed nudges. Real time (Stopwatch),
    /// so a paused story never looks ready.
    /// </summary>
    public static class ClickHints
    {
        const long ReadyWindowMs = 300;
        const long RequestWindowMs = 1500;
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static long lastReady = -100000, requestedAt = -100000;
        static string currentLine;

        static long Now => Clock.ElapsedMilliseconds;

        /// <summary>A nudge-capable wait step is running (called every tick by the step).</summary>
        public static void MarkReady(string lineId = null)
        {
            lastReady = Now;
            currentLine = lineId;
        }

        public static bool MainHintReady => Now - lastReady <= ReadyWindowMs;

        public static string CurrentHintLine => MainHintReady ? currentLine : null;

        public static void Request() => requestedAt = Now;

        /// <summary>The waiting step takes the pending request (once). False when none or when it is stale.</summary>
        public static bool TryTake()
        {
            if (Now - requestedAt > RequestWindowMs) return false;
            requestedAt = -100000;
            return true;
        }

        public static void Reset() { lastReady = requestedAt = -100000; currentLine = null; }
    }

    public enum ClickReplyKind { FaceOnly, WalkOverlay, MainHint, Commission, Busy, Pool }

    /// <summary>What the responder knows when Kuri is clicked (all plain values; filled by KuriClickTarget).</summary>
    public struct ClickContext
    {
        /// <summary>Dangerous tea, knife chase, the stargaze music lock, the fixed fireside performance.</summary>
        public bool Protected;
        /// <summary>The previous click was answered (voiced) a moment ago: this one only turns / looks.</summary>
        public bool Rapid;
        /// <summary>She is currently in a walking / leading / goto / seek step: never stop her; play an overlay line and treat as lead.</summary>
        public bool Walking;
        public bool MainHintReady;
        /// <summary>Line id of the current main-line task hint (if any), also preferred for mid-walk overlay.</summary>
        public string MainHintLine;
        /// <summary>Existing "follow me" line id used when clicked mid-walk with no main-line hint.</summary>
        public string WalkFollowLine;
        /// <summary>A scripted Day 1-2 flow owns npc:click right now (d2_fridge_hint, arrived free_time contact, or cutscene dialogue).</summary>
        public bool ScriptedClickOwner;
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
        /// Priority:
        ///   - Protected states and rapid clicks: FaceOnly (never interrupt).
        ///   - Mid-walk (walk / lead / goto / seek): WalkOverlay (never stop her; main hint if any, else existing follow-me line; promote to lead).
        ///   - Scripted click owner (d2_fridge_hint, arrived free_time, active cutscene beat): FaceOnly here so the script handles it.
        ///   - Otherwise: (1) current main-line task hint, (2) open Day 3+ commission hint, (3) busy reply while she works
        ///     (react_click_busy, 90 s cooldown, kept BEFORE react_click), (4) random line of the existing social chat pool.
        /// </summary>
        public static ClickReplyKind Decide(in ClickContext c, out string line)
        {
            line = null;
            if (c.Protected || c.Rapid) return ClickReplyKind.FaceOnly;
            if (c.Walking)
            {
                line = !string.IsNullOrEmpty(c.MainHintLine) ? c.MainHintLine : c.WalkFollowLine;
                return ClickReplyKind.WalkOverlay;
            }
            if (c.ScriptedClickOwner) return ClickReplyKind.FaceOnly;
            if (c.MainHintReady) { line = c.MainHintLine; return ClickReplyKind.MainHint; }
            if (!string.IsNullOrEmpty(c.CommissionLine)) { line = c.CommissionLine; return ClickReplyKind.Commission; }
            if (c.BusyActivity && c.BusyReady) return ClickReplyKind.Busy;
            if (!string.IsNullOrEmpty(c.PoolLine)) { line = c.PoolLine; return ClickReplyKind.Pool; }
            return ClickReplyKind.FaceOnly;
        }
    }
}
