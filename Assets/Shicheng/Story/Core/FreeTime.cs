using System;
using System.Globalization;

namespace FarmSide.Story
{
    /// <summary>
    /// R1 (Pacing_Plan): a stretch of flowing game time inside a story task. Opened by "free_time" (a free-time block)
    /// or "clock flow &lt;mps&gt; until=&lt;hour&gt;" (e.g. the stargazing on Day 1) and kept on the story runner
    /// (<see cref="TaskRunner.ClockWindow"/>), so it survives a pause by an interrupt=story reaction (the clock keeps
    /// flowing meanwhile) and is dropped when the task finishes or is aborted (jump / load / reload).
    ///
    /// While it flows the director does not freeze the clock for the story task (<see cref="Director.ClockFreezer"/>)
    /// and <see cref="StoryClock"/> keeps the GameClock flowing at <see cref="MinutesPerSecond"/>. Progress is counted in
    /// game hours from the clock (or from real seconds without a GameClock), so a pause or a blend never loses time.
    /// When <see cref="Total"/> hours have passed the window is <see cref="Reached"/>: the clock stops at the end hour.
    /// </summary>
    public sealed class ClockWindow
    {
        /// <summary>Progress below this many game hours counts as reached (about two game seconds).</summary>
        public const double Epsilon = 1.0 / 2000.0;

        /// <summary>Block id (free_time) or task id (clock flow until=).</summary>
        public string Id;
        /// <summary>Game minutes per real second while open (Pacing_Plan: always 1).</summary>
        public float MinutesPerSecond = 1f;
        /// <summary>End hour (0-24).</summary>
        public float UntilHour;
        /// <summary>Game hours to flow from the moment the window opened (after its start jump).</summary>
        public double Total;
        /// <summary>Game hours flowed so far.</summary>
        public double Elapsed;
        /// <summary>Real time (Actor.Now) until which the start jump is still blending: no counting, no flow.</summary>
        public double BlendUntil;
        /// <summary>Closed by "clock fixed", by the end of the free-time block, or by the runner (task over).</summary>
        public bool Closed;

        double lastNow = double.NaN;
        float lastHour = float.NaN;

        public bool Reached => Elapsed >= Total - Epsilon;
        /// <summary>True while the clock should flow for it.</summary>
        public bool Flowing => !Closed && !Reached;
        public double HoursLeft => Math.Max(0.0, Total - Elapsed);
        /// <summary>Real seconds left at the window speed.</summary>
        public double SecondsLeft => MinutesPerSecond > 0f ? HoursLeft * 60.0 / MinutesPerSecond : 0.0;

        /// <summary>
        /// Count the time passed since the last call. With a GameClock: forward game hours (a jump by someone else counts
        /// too, a tiny step backwards does not); without one: real seconds at <see cref="MinutesPerSecond"/>. Safe to call
        /// several times per frame (the director and the step both do).
        /// </summary>
        public void Advance(double now, StoryClock clock)
        {
            if (Closed) return;
            if (clock != null && clock.Available)
            {
                float h = clock.Hour;
                if (now < BlendUntil || float.IsNaN(lastHour)) { lastHour = h; lastNow = now; return; }
                float passed = StoryClock.Forward(lastHour, h);
                if (passed > 20f) passed = 0f;   // float noise just below the last value
                Elapsed += passed;
                lastHour = h;
                lastNow = now;
                return;
            }
            if (now < BlendUntil || double.IsNaN(lastNow)) { lastNow = now; return; }
            double dt = now - lastNow;
            if (dt > 0) Elapsed += dt * MinutesPerSecond / 60.0;
            lastNow = now;
        }

        /// <summary>"02:13 left (→ 17:30)" in real minutes:seconds.</summary>
        public string DescribeLeft()
        {
            int s = (int)Math.Ceiling(SecondsLeft);
            return $"{s / 60}:{(s % 60).ToString("00", CultureInfo.InvariantCulture)} left (→ {StoryClock.Format(UntilHour)})";
        }

        public override string ToString() =>
            $"{Id} {(Closed ? "closed" : Reached ? "reached" : "flowing")} {DescribeLeft()}";
    }

    /// <summary>R1: blackboard keys of the free-time blocks (system keys: read-only for scripts, not saved).</summary>
    public static class FreeTime
    {
        /// <summary>Id of the free-time block running now ("" when none). Read by reactions (e.g. the study thoughts).</summary>
        public const string ActiveKey = "free.active";
        /// <summary>Debug panel: "contact" ends the block as if the player found her, "timeout" as if the time ran out.</summary>
        public const string RequestKey = "free.request";
        public const string RequestContact = "contact";
        public const string RequestTimeout = "timeout";

        /// <summary>Signal for "the player clicked her" (#005 click entry; until it exists the debug panel raises it).</summary>
        public const string ClickSignal = "npc:click";

        public static bool IsKey(string key) => key == ActiveKey || key == RequestKey;
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// R1: seek player [distance=2.5] — she walks straight to the player along the NavMesh (no sight check; the target
    /// follows the player, NpcActor re-paths every 0.3 s), stops <see cref="Distance"/> m away and faces the player. Never
    /// teleports the player. Walk gait for the step (restored afterwards).
    /// TODO jog: use the Jog gait once R1-A #010 adds it (never Run here).
    /// </summary>
    public sealed class SeekStep : Step
    {
        public const float DefaultDistance = 2.5f;
        /// <summary>Close enough even when the body has not reported the arrival yet.</summary>
        public const float ArriveMargin = 0.3f;

        public float Distance = DefaultDistance;

        public override StepStatus Enter(StepContext c)
        {
            Seek.Begin(c, Distance);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            var result = Seek.Tick(c, this, Distance);
            if (result == Seek.Result.Moving) return StepStatus.Running;
            c.Actor.Face(TargetNames.Player);
            return StepStatus.Done;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted) c.Actor.StopMoving();
            Seek.End(c);
        }
    }

    /// <summary>Shared by seek and the time-out exit of free_time.</summary>
    static class Seek
    {
        public enum Result { Moving, Arrived, GaveUp }

        sealed class Saved
        {
            public NpcGait Gait;
            public float Speed;
        }

        // The saved gait lives in c.ValueA / ValueB (State may belong to the caller).
        public static void Begin(StepContext c, float distance)
        {
            if (c.Actor is IGaitActor body)
            {
                c.ValueA = 1 + (int)body.Gait;
                c.ValueB = body.GaitSpeed;
                // TODO jog: NpcGait.Jog once it exists (R1-A #010); walk until then.
                if (body.Gait != NpcGait.Walk) body.SetGait(NpcGait.Walk, body.GaitSpeed);
            }
            c.TimerStart = -1;
            c.Actor.Approach(TargetNames.Player, distance);
        }

        public static Result Tick(StepContext c, Step step, float distance)
        {
            float d = c.Actor.PlayerDistance;
            var status = c.Actor.MoveStatus;
            if (status == MoveStatus.Arrived || d <= distance + SeekStep.ArriveMargin)
            {
                if (status != MoveStatus.Arrived) c.Actor.StopMoving();
                return Result.Arrived;
            }
            if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
            {
                if (c.TimerStart < 0) c.TimerStart = c.Now;
                if (c.Now - c.TimerStart >= c.Runner.UnreachableTimeout)
                {
                    StoryLog.Warn($"[Story] {step.Location} seek: the player is not reachable for {c.Runner.UnreachableTimeout:0} s, giving up.");
                    c.Actor.StopMoving();
                    return Result.GaveUp;
                }
            }
            else c.TimerStart = -1;
            c.WaitReason = float.IsInfinity(d)
                ? "seeking the player (no player)"
                : $"seeking the player ({d.ToString("0.0", CultureInfo.InvariantCulture)} m, stops at {distance.ToString("0.#", CultureInfo.InvariantCulture)} m)";
            return Result.Moving;
        }

        public static void End(StepContext c)
        {
            if (c.ValueA < 0.5 || !(c.Actor is IGaitActor body)) return;
            var gait = (NpcGait)(int)(c.ValueA - 1);
            c.ValueA = 0;
            if (body.Gait != gait) body.SetGait(gait, (float)c.ValueB);
        }
    }

    /// <summary>
    /// R1: free_time &lt;id&gt; from=&lt;h&gt; to=&lt;h&gt; at=&lt;point&gt; act=&lt;activity&gt; [pose=sit|lie] [on_contact=&lt;task&gt;]
    /// [on_timeout=&lt;task&gt;] [contact=2.5] [seen=1] [no_contact_in=&lt;zoneId&gt;] [blend=3]
    ///
    /// A free-time block inside a story task (Pacing_Plan 1 / 6.2). Entering: the clock jumps to from (smooth blend, only
    /// when it is not there yet) and flows at 1 game minute per second (<see cref="ClockWindow"/>); she walks to at and
    /// does act there (overhead label, optional pose) while the player roams. The story layer keeps her: reactions may
    /// still cut in (interrupt=story), the routine never takes over, no d1.* / d2.* key is touched and every signal is
    /// still recorded (seen.* / held.*). Two exits, both continue with the next step:
    ///   contact  the player is within contact= m and she sees them for seen= s (vision cone of the NPC state; not while
    ///            the player is inside no_contact_in=). Armed only once she is at her spot (doing act) and the player has
    ///            been more than contact= + <see cref="ArmMargin"/> m away at least once since the block started, so the
    ///            face-to-face talk that opens the block does not end it at once. Also npc:click (she was clicked, any
    ///            time) or the debug request "contact":
    ///            she stops, faces the player and the clock is fixed again where it is; then call on_contact.
    ///   time-out the clock reaches to (or the debug request "timeout", which jumps the clock there): the clock is fixed
    ///            at to; she seeks the player (walk, 2.5 m, no sight check), faces them, then call on_timeout.
    /// A pause (reaction) re-enters the step: the block resumes (no second jump) and she walks back to at.
    /// Blackboard: free.active = id while it runs (system key).
    /// </summary>
    public sealed class FreeTimeStep : Step, ISignalWait
    {
        public const float DefaultContact = 2.5f, DefaultSeen = 1f, DefaultBlend = 3f;
        /// <summary>Contact arms after the player was this much farther than contact= at least once.</summary>
        public const float ArmMargin = 1.5f;

        public string Id;
        public float From, To;
        public string At;
        public string Activity;
        public NpcPose? Pose;
        public string OnContact, OnTimeout;
        public float ContactDistance = DefaultContact;
        public float SeenSeconds = DefaultSeen;
        public string NoContactZone;
        public float Blend = DefaultBlend;

        public string WaitPattern => FreeTime.ClickSignal;
        public override bool WantsSignals => true;

        public enum Phase { Going, Doing, Seeking }

        sealed class Run
        {
            public Phase Phase;
            public ClockWindow Window;
            public double SeenSince = -1;
            public bool Clicked;
            /// <summary>The player has been out of range once (see the class summary).</summary>
            public bool Armed;
            public double UnreachableSince = -1;
        }

        static Run R(StepContext c) => c.State as Run;

        /// <summary>Phase of the running step (debug panel / tests), or null.</summary>
        public static Phase? PhaseOf(StepContext c) => (c?.State as Run)?.Phase;

        /// <summary>The window of the running step (debug panel / tests), or null.</summary>
        public static ClockWindow WindowOf(StepContext c) => (c?.State as Run)?.Window;

        public override StepStatus Enter(StepContext c)
        {
            var runner = c.Runner;
            var clock = runner.Clock;
            var window = runner.ClockWindow;
            // Same block still on the runner = a resume after a pause (closed = it was already seeking the player).
            bool resume = window != null && window.Id == Id;
            if (!resume)
            {
                window = Open(c, clock);
                runner.ClockWindow = window;
                c.Board.SetSystem(FreeTime.RequestKey, StoryValue.None);
                StoryLog.Info($"[Story] {Location} free time '{Id}' {StoryClock.Format(From)} → {StoryClock.Format(To)}: she goes to {At} ({Activity}).");
            }
            else StoryLog.Info($"[Story] {Location} free time '{Id}' resumes ({window.DescribeLeft()}).");
            c.Board.SetSystem(FreeTime.ActiveKey, StoryValue.From(Id));
            c.State = new Run { Window = window, Phase = Phase.Going };
            if (window.Closed || window.Reached) return EnterSeeking(c, R(c), "time is up");
            c.Actor.GoToPoint(At);
            return Tick(c);
        }

        ClockWindow Open(StepContext c, StoryClock clock)
        {
            var w = new ClockWindow { Id = Id, MinutesPerSecond = 1f, UntilHour = To };
            if (clock != null && clock.Available)
            {
                float h = clock.Hour;
                float toFrom = StoryClock.Forward(h, From);
                if (toFrom > 1f / 120f && toFrom < StoryClock.BehindLimit)
                {
                    clock.Jump(From, Blend);
                    w.BlendUntil = c.Now + Blend + 0.1;
                    w.Total = StoryClock.Forward(From, To);
                }
                else
                {
                    // Already at from (or up to two hours past it): count from now; past to = the time is up at once.
                    float toTo = StoryClock.Forward(h, To);
                    w.Total = toTo >= StoryClock.BehindLimit ? 0 : toTo;
                }
            }
            else
            {
                if (clock == null) StoryClock.WarnNoClockOnce(Source);
                else clock.CheckAvailable(Source);
                w.Total = StoryClock.Forward(From, To);   // real seconds at 1 min/s
            }
            w.Advance(c.Now, clock);
            return w;
        }

        public override StepStatus Tick(StepContext c)
        {
            var r = R(c);
            if (r == null) return StepStatus.Done;
            var clock = c.Runner.Clock;
            r.Window.Advance(c.Now, clock);

            if (r.Phase == Phase.Seeking)
            {
                var result = Seek.Tick(c, this, SeekStep.DefaultDistance);
                if (result == Seek.Result.Moving)
                {
                    c.WaitReason = $"free time {Id}: time is up, " + c.WaitReason;
                    return StepStatus.Running;
                }
                Seek.End(c);
                c.Actor.Face(TargetNames.Player);
                return Finish(c, OnTimeout, "time-out");
            }

            // Debug requests (panel buttons).
            string request = c.Board.GetString(FreeTime.RequestKey);
            if (request.Length > 0) c.Board.SetSystem(FreeTime.RequestKey, StoryValue.None);
            if (request == FreeTime.RequestContact) r.Clicked = true;
            else if (request == FreeTime.RequestTimeout)
            {
                r.Window.Closed = true;
                if (clock != null && clock.Available) clock.Jump(To, 1f);
                return EnterSeeking(c, r, "debug: jump to the end");
            }

            if (r.Clicked || Contact(c, r)) return EndByContact(c, r);
            if (r.Window.Reached) return EnterSeeking(c, r, "time is up");

            if (r.Phase == Phase.Going)
            {
                var status = c.Actor.MoveStatus;
                if (status == MoveStatus.Arrived) StartActivity(c, r);
                else if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
                {
                    if (r.UnreachableSince < 0) r.UnreachableSince = c.Now;
                    if (c.Now - r.UnreachableSince >= c.Runner.UnreachableTimeout)
                    {
                        StoryLog.Warn($"[Story] {Location} free time: '{At}' not reachable for {c.Runner.UnreachableTimeout:0} s; {Activity} where she stands.");
                        c.Actor.StopMoving();
                        StartActivity(c, r, false);
                    }
                }
                else r.UnreachableSince = -1;
            }

            c.WaitReason = $"free time {Id}: {r.Window.DescribeLeft()}; {(r.Phase == Phase.Going ? "walking to " + At : Activity + " at " + At)}" +
                           $"; contact = within {ContactDistance.ToString("0.#", CultureInfo.InvariantCulture)} m and seen " +
                           $"{SeenSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s{(NoContactZone != null ? ", not in " + NoContactZone : "")}" +
                           (r.Armed ? "" : " (armed once the player has stepped away)") +
                           (r.SeenSince >= 0 ? $" (seen {c.Now - r.SeenSince:0.0} s)" : "");
            return StepStatus.Running;
        }

        void StartActivity(StepContext c, Run r, bool arrived = true)
        {
            r.Phase = Phase.Doing;
            if (Pose.HasValue && c.Actor is IPoseActor body && !body.SetPose(Pose.Value, arrived ? At : null))
                StoryLog.Warn($"[Story] {Location} free time: pose {PoseStep.Tag(Pose.Value)} refused, standing.");
            c.Actor.BeginActivity(Activity, 0f);
        }

        bool Contact(StepContext c, Run r)
        {
            float d = c.Actor.PlayerDistance;
            if (!r.Armed && d > ContactDistance + ArmMargin && !float.IsInfinity(d)) r.Armed = true;
            bool blocked = NoContactZone != null && c.Board.GetBool(StoryZoneCatalog.PlayerInKey(NoContactZone));
            bool now = r.Armed && r.Phase == Phase.Doing && !blocked && d <= ContactDistance && SightWatch.Sees(c.Board, c.Actor);
            if (!now) { r.SeenSince = -1; return false; }
            if (r.SeenSince < 0) r.SeenSince = c.Now;
            return c.Now - r.SeenSince >= SeenSeconds - 1e-6;
        }

        StepStatus EndByContact(StepContext c, Run r)
        {
            r.Window.Closed = true;   // the story task freezes the clock again where it is
            c.Actor.StopMoving();
            c.Actor.EndActivity();
            c.Actor.Face(TargetNames.Player);
            return Finish(c, OnContact, r.Clicked ? "contact (click / debug)" : "contact");
        }

        StepStatus EnterSeeking(StepContext c, Run r, string why)
        {
            r.Window.Closed = true;   // the clock stops at the end hour
            r.Phase = Phase.Seeking;
            c.Actor.EndActivity();
            StoryLog.Info($"[Story] {Location} free time '{Id}': {why}; she goes to find the player.");
            Seek.Begin(c, SeekStep.DefaultDistance);
            return Tick(c);
        }

        StepStatus Finish(StepContext c, string taskId, string how)
        {
            c.Board.SetSystem(FreeTime.ActiveKey, StoryValue.From(""));
            c.Runner.ClockWindow = null;
            StoryLog.Info($"[Story] {Location} free time '{Id}' ended by {how}{(taskId != null ? " -> call '" + taskId + "'" : "")}.");
            if (taskId == null) return StepStatus.Done;
            var task = c.Library != null ? c.Library.Find(taskId) : null;
            if (task == null) StoryLog.Warn($"[Story] {Location} free time: task '{taskId}' not found.");
            else c.CallTask = task;
            return StepStatus.Done;
        }

        public override void OnSignal(StepContext c, string signal)
        {
            var r = R(c);
            if (r != null && r.Phase != Phase.Seeking && SignalPattern.Match(FreeTime.ClickSignal, signal)) r.Clicked = true;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (!interrupted) return;
            // Paused (or aborted): she stops; the window stays on the runner for the resume (the runner drops it on abort).
            c.Actor.StopMoving();
            c.Actor.EndActivity();
            if (R(c)?.Phase == Phase.Seeking) Seek.End(c);
        }

        public override void CollectRefs(StoryRefs refs)
        {
            refs.Point(At, this);
            if (OnContact != null) refs.Call(OnContact, this);
            if (OnTimeout != null) refs.Call(OnTimeout, this);
            refs.WaitSignal(FreeTime.ClickSignal, this);
        }
    }
}
