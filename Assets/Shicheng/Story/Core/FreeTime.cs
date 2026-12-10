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
        /// <summary>Game minutes per real second while open (D3-A: StoryClock.FlowMinutesPerSecond, default 3).</summary>
        public float MinutesPerSecond = StoryClock.FlowMinutesPerSecond;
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

namespace FarmSide.Story
{
    /// <summary>
    /// R2-P1: optional body query for seek: her current talk distance in metres (KuriStateSystem, P1-a patch:
    /// d = 2.0 - 0.6·affection/100 - 0.4·max(0, control-40)/60, clamped 1.0-2.0; NpcDirector keeps it on the body every frame).
    /// NaN or &lt;= 0 = unknown (seek then stops at <see cref="Steps.SeekStep.DefaultDistance"/>).
    /// </summary>
    public interface ITalkDistanceActor
    {
        float TalkDistance { get; }
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// R1 / R2-P1: seek player [dist=&lt;m&gt;] [call=&lt;lineId&gt;] [timeout=&lt;s&gt;] (the old "seek player 2.5" still works)
    /// — she finds the player and stops where she can talk to them:
    ///   - walks along the NavMesh towards the player's current position (no sight check; the body re-paths every 0.3 s
    ///     and samples the nearest reachable NavMesh point, so a player in bed or behind furniture is met beside it);
    ///   - stops at the talk distance (<see cref="ITalkDistanceActor"/>; dist= overrides; 2.5 m without either) and faces
    ///     the player; the talk distance is re-read every tick (affection / control may change);
    ///   - no progress (path unreachable / standing still) for <see cref="CallAfter"/> s: she calls out once from where
    ///     she is (call=, default <see cref="DefaultCallLine"/> "Hello~? Over here!") and keeps trying;
    ///   - no progress for timeout= s (default the runner's unreachable timeout, 15 s): she stops and waits where she is,
    ///     facing the player (calling first if she has not yet), until the player comes within <see cref="WaitNear"/> m;
    ///   - S-D: wait=&lt;s&gt; caps that wait: after so many seconds of waiting the step ends anyway (she gives up and the task goes on).
    ///     Without wait= the wait has no end (the old behaviour). A reaction that holds her body (react_good_morning) must set it,
    ///     or the routine never comes back while the player cannot be reached.
    /// Never teleports the player, never warps her. Walk gait for the step (restored afterwards).
    /// TODO jog: use the Jog gait once R1-A #010 adds it (never Run here).
    /// </summary>
    public sealed class SeekStep : Step, IWalkStep
    {
        public bool IsWalkingNow(StepContext c) => c?.State is SeekRun run && run.Current == SeekRun.Phase.Seeking;
        public void OnWalkClick(StepContext c) { }
        public string WalkFollowLine => CallLine;
        /// <summary>Stop distance when neither dist= nor the body's talk distance is known.</summary>
        public const float DefaultDistance = 2.5f;
        /// <summary>Close enough even when the body has not reported the arrival yet.</summary>
        public const float ArriveMargin = 0.3f;
        /// <summary>Seconds without progress before she calls out.</summary>
        public const float CallAfter = 6f;
        public const string DefaultCallLine = "L_seek_call";
        /// <summary>After the time-out she waits in place until the player is this close.</summary>
        public const float WaitNear = 3f;

        /// <summary>dist=; negative = the talk distance.</summary>
        public float Distance = -1f;
        /// <summary>call=; null = <see cref="DefaultCallLine"/>.</summary>
        public string CallLine;
        /// <summary>timeout=; negative = the runner's unreachable timeout.</summary>
        public float Timeout = -1f;
        /// <summary>S-D: wait=; seconds she waits in place before giving up (negative = no limit).</summary>
        public float WaitLimit = -1f;
        /// <summary>max=; total seconds before seek stops and continues in place (negative = no limit).</summary>
        public float MaxSeconds = -1f;
        /// <summary>silent=true; do not speak the seek call-out line on timeout or unreachable.</summary>
        public bool Silent;

        public override StepStatus Enter(StepContext c)
        {
            var run = new SeekRun(Distance, CallLine, Timeout, WaitLimit, MaxSeconds, Silent);
            c.State = run;
            run.Begin(c);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            if (!(c.State is SeekRun run)) return StepStatus.Done;
            var result = run.Tick(c, this);
            if (result == SeekRun.Result.GaveUp) return StepStatus.Done;
            if (result != SeekRun.Result.Arrived) return StepStatus.Running;
            c.Actor.Face(TargetNames.Player);
            return StepStatus.Done;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (!(c.State is SeekRun run)) return;
            if (interrupted) c.Actor.StopMoving();
            run.End(c);
        }

        public override bool CanPauseNow(StepContext c) => !(c.State is SeekRun run) || !run.Speaking(c);

        public override void CollectRefs(StoryRefs refs)
        {
            if (CallLine != null) refs.Line(CallLine, this);
        }

        /// <summary>Phase of the running seek (debug / tests), or null.</summary>
        public static SeekRun.Phase? PhaseOf(StepContext c) => (c?.State as SeekRun)?.Current;

        /// <summary>Stop distance in use (debug / tests), or NaN.</summary>
        public static float StopOf(StepContext c) => c?.State is SeekRun run ? run.Stop : float.NaN;
    }

    /// <summary>The seek logic, shared by <see cref="SeekStep"/> and the time-out exit of free_time.</summary>
    public sealed class SeekRun
    {
        public enum Result { Moving, Waiting, Arrived, GaveUp }
        public enum Phase { Seeking, Waiting }

        readonly float requested;
        readonly string callLine;
        readonly float timeout;
        readonly float waitLimit;
        readonly float maxSeconds;
        readonly bool silent;
        double startedAt = -1;
        double waitingSince = -1;

        public Phase Current { get; private set; } = Phase.Seeking;
        public float Stop { get; private set; } = SeekStep.DefaultDistance;
        public bool Called { get; private set; }

        bool gaitSaved;
        NpcGait savedGait;
        float savedSpeed;
        double stuckSince = -1;
        int handle;

        public SeekRun(float distance, string callLine, float timeout, float waitLimit = -1f, float maxSeconds = -1f, bool silent = false)
        {
            requested = distance;
            this.callLine = string.IsNullOrEmpty(callLine) ? SeekStep.DefaultCallLine : callLine;
            this.timeout = timeout;
            this.waitLimit = waitLimit;
            this.maxSeconds = maxSeconds;
            this.silent = silent;
        }

        /// <summary>dist= when given, else the body's talk distance, else 2.5 m.</summary>
        public static float ResolveStop(INpcActor actor, float requested)
        {
            if (requested >= 0f) return requested;
            if (actor is ITalkDistanceActor talk)
            {
                float d = talk.TalkDistance;
                if (!float.IsNaN(d) && d > 0f) return d;
            }
            return SeekStep.DefaultDistance;
        }

        public void Begin(StepContext c)
        {
            startedAt = c.Now;
            if (c.Actor is IGaitActor body)
            {
                gaitSaved = true;
                savedGait = body.Gait;
                savedSpeed = body.GaitSpeed;
                // P1-05: actively looking for the player = Jog (the motor warns once and falls back if it has no Jog state).
                if (body.Gait != NpcGait.Jog) body.SetGait(NpcGait.Jog, -1f);
            }
            Stop = ResolveStop(c.Actor, requested);
            c.Actor.Approach(TargetNames.Player, Stop);
        }

        public bool Speaking(StepContext c) => handle != 0 && c.Actor.IsSpeaking(handle);

        public Result Tick(StepContext c, Step step)
        {
            float d = c.Actor.PlayerDistance;
            var status = c.Actor.MoveStatus;
            if (handle != 0 && !c.Actor.IsSpeaking(handle)) handle = 0;

            if (Current == Phase.Waiting)
            {
                if (d <= Math.Max(Stop + SeekStep.ArriveMargin, SeekStep.WaitNear) && handle == 0) return Result.Arrived;
                if (waitingSince < 0) waitingSince = c.Now;
                if (waitLimit >= 0f && c.Now - waitingSince >= waitLimit && handle == 0)
                {
                    StoryLog.Info($"[Story] {step.Location} seek: waited {waitLimit:0} s, the player did not come; she gives up (wait=).");
                    return Result.GaveUp;
                }
                c.WaitReason = $"seek: waiting where she is for the player to come ({Format(d)}, done within {SeekStep.WaitNear:0.#} m{(waitLimit >= 0f ? $", gives up after {waitLimit:0} s" : "")})";
                return Result.Waiting;
            }

            // The talk distance follows affection / control; re-aim when it moved noticeably.
            float stop = ResolveStop(c.Actor, requested);
            if (Math.Abs(stop - Stop) > 0.2f)
            {
                Stop = stop;
                c.Actor.Approach(TargetNames.Player, Stop);
            }

            if ((status == MoveStatus.Arrived || d <= Stop + SeekStep.ArriveMargin) && handle == 0)
            {
                if (status != MoveStatus.Arrived) c.Actor.StopMoving();
                return Result.Arrived;
            }

            if (startedAt < 0) startedAt = c.Now;
            if (maxSeconds >= 0f && c.Now - startedAt >= maxSeconds && handle == 0)
            {
                StoryLog.Info($"[Story] {step.Location} seek: reached max {maxSeconds:0.#} s; continuing in place.");
                c.Actor.StopMoving();
                c.Actor.Face(TargetNames.Player);
                return Result.GaveUp;
            }

            if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
            {
                if (stuckSince < 0) stuckSince = c.Now;
                double stuck = c.Now - stuckSince;
                if (!silent && !Called && stuck >= SeekStep.CallAfter) Call(c, step, "no way through yet");
                float limit = timeout >= 0f ? timeout : c.Runner.UnreachableTimeout;
                if (stuck >= limit)
                {
                    StoryLog.Warn($"[Story] {step.Location} seek: the player is not reachable for {limit:0} s; she waits where she is (no teleport).");
                    if (!silent && !Called) Call(c, step, "time-out");
                    c.Actor.StopMoving();
                    c.Actor.Face(TargetNames.Player);
                    Current = Phase.Waiting;
                    return Result.Waiting;
                }
            }
            else stuckSince = -1;

            c.WaitReason = float.IsInfinity(d)
                ? "seeking the player (no player)"
                : $"seeking the player ({Format(d)}, stops at {Stop.ToString("0.0#", CultureInfo.InvariantCulture)} m{(Called ? ", called out" : "")})";
            return Result.Moving;
        }

        void Call(StepContext c, Step step, string why)
        {
            Called = true;
            c.Actor.Face(TargetNames.Player);
            if (c.Actor.Say(callLine, out int h)) handle = h;
            StoryLog.Info($"[Story] {step.Location} seek: she calls out ({callLine}, {why}).");
        }

        public void End(StepContext c)
        {
            if (!gaitSaved || !(c.Actor is IGaitActor body)) return;
            gaitSaved = false;
            if (body.Gait != savedGait) body.SetGait(savedGait, savedSpeed);
        }

        static string Format(float d) => float.IsInfinity(d) ? "no player" : d.ToString("0.0", CultureInfo.InvariantCulture) + " m";
    }

    /// <summary>
    /// R1: free_time &lt;id&gt; from=&lt;h&gt; to=&lt;h&gt; at=&lt;point&gt; act=&lt;activity&gt; [pose=sit|lie] [on_contact=&lt;task&gt;]
    /// [on_timeout=&lt;task&gt;] [via=&lt;point&gt;] [contact=2.5] [seen=1] [no_contact_in=&lt;zoneId&gt;] [contact_on=&lt;signal&gt; [contact_from=&lt;h&gt;]] [blend=3] [outfit=&lt;key&gt;]
    ///
    /// A free-time block inside a story task (Pacing_Plan 1 / 6.2). Entering: the clock jumps to from (smooth blend, only
    /// when it is not there yet) and flows at the game's one flow speed (D3-A: StoryClock.FlowMinutesPerSecond, 3 game min/s) (<see cref="ClockWindow"/>); she walks to at and
    /// does act there (overhead label, optional pose) while the player roams. The story layer keeps her: reactions may
    /// still cut in (interrupt=story), the routine never takes over, no d1.* / d2.* key is touched and every signal is
    /// still recorded (seen.* / held.*). Two exits, both continue with the next step:
    ///   contact  the player is within contact= m and she sees them for seen= s (vision cone of the NPC state; not while
    ///            the player is inside no_contact_in=). Armed only once she is at her spot (doing act) and the player has
    ///            been more than contact= + <see cref="ArmMargin"/> m away at least once since the block started, so the
    ///            face-to-face talk that opens the block does not end it at once. Also npc:click (she was clicked, any
    ///            time), contact_on= (V0.2 B21: e.g. knock:study, only from the hour contact_from= on) or the debug request "contact":
    ///            she stops, faces the player and the clock is fixed again where it is; then call on_contact.
    ///   time-out the clock reaches to (or the debug request "timeout", which jumps the clock there): the clock is fixed
    ///            at to; she seeks the player (<see cref="SeekRun"/>: walk, talk distance, no sight check, call-out and
    ///            wait in place when unreachable), faces them, then call on_timeout.
    /// A pause (reaction) re-enters the step: the block resumes (no second jump) and she walks back to at.
    /// Blackboard: free.active = id while it runs (system key).
    /// O2 outfit=: once she has ARRIVED at her spot she asks for that outfit (non-blocking; NpcOutfit waits for the shut study door and
    /// keeps the old outfit after its time-out). Asked again after every resume. A contact before she arrives never changes clothes.
    /// </summary>
    public sealed class FreeTimeStep : Step, ISignalWait, IWalkStep
    {
        public bool IsWalkingNow(StepContext c) => c?.State is Run r && (r.Phase == Phase.Going || r.Phase == Phase.Seeking);
        public string WalkFollowLine => null;
        public void OnWalkClick(StepContext c)
        {
            if (c?.State is Run r && r.Phase == Phase.Going) r.LeadMode = true;
        }
        public static bool IsLeadMode(StepContext c) => c?.State is Run r && r.LeadMode;
        public static bool IsLeadWaiting(StepContext c) => c?.State is Run r && r.LeadWaiting;
        public const float DefaultContact = 2.5f, DefaultSeen = 1f, DefaultBlend = 3f;
        /// <summary>Contact arms after the player was this much farther than contact= at least once.</summary>
        public const float ArmMargin = 1.5f;

        public string Id;
        public float From, To;
        public string At;
        /// <summary>Q4: optional waypoint walked past (no stop, no idle) before heading to <see cref="At"/>; skipped when unreachable.</summary>
        public string Via;
        public string Activity;
        public NpcPose? Pose;
        public string OnContact, OnTimeout;
        public float ContactDistance = DefaultContact;
        public float SeenSeconds = DefaultSeen;
        public string NoContactZone;
        /// <summary>V0.2 B21: a signal that counts as finding her (a knock on the study door), from <see cref="ContactFrom"/> on.</summary>
        public string ContactOn;
        public float? ContactFrom;
        public float Blend = DefaultBlend;
        /// <summary>O2: outfit requested when she arrives at <see cref="At"/> (see the class summary), or null.</summary>
        public string OutfitKey;

        public string WaitPattern => ContactOn != null ? FreeTime.ClickSignal + "|" + ContactOn : FreeTime.ClickSignal;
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
            /// <summary>Q4: still walking to <see cref="Via"/>.</summary>
            public bool InVia;
            /// <summary>V0.5: clicked mid-walk -> behave as lead (wait if player lags behind, never stop on click).</summary>
            public bool LeadMode;
            public bool LeadWaiting;
            /// <summary>R2-P1: the time-out exit's search (talk distance, call-out, wait in place).</summary>
            public SeekRun Seek;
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
            if (Via != null)
            {
                R(c).InVia = true;
                if (c.Actor is IViaGoalActor viaBody) viaBody.NextGoalIsVia = true;
                c.Actor.GoToPoint(Via);
            }
            else c.Actor.GoToPoint(At);
            return Tick(c);
        }

        ClockWindow Open(StepContext c, StoryClock clock)
        {
            var w = new ClockWindow { Id = Id, MinutesPerSecond = StoryClock.FlowMinutesPerSecond, UntilHour = To };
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
                w.Total = StoryClock.Forward(From, To);   // real seconds at the flow speed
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
                var result = r.Seek.Tick(c, this);
                if (result != SeekRun.Result.Arrived)
                {
                    c.WaitReason = $"free time {Id}: time is up, " + c.WaitReason;
                    return StepStatus.Running;
                }
                r.Seek.End(c);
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
                if (r.LeadMode && WalkAsLead.TickWait(c, ref r.LeadWaiting, () =>
                {
                    if (r.InVia)
                    {
                        if (c.Actor is IViaGoalActor viaBody) viaBody.NextGoalIsVia = true;
                        c.Actor.GoToPoint(Via);
                    }
                    else c.Actor.GoToPoint(At);
                }))
                {
                    r.UnreachableSince = -1;
                    c.WaitReason = $"free time {Id}: {r.Window.DescribeLeft()}; walking to {At} (waiting for player)";
                    return StepStatus.Running;
                }
                var status = c.Actor.MoveStatus;
                if (r.InVia)
                {
                    // Q4: pass the waypoint without stopping; each leg has its own unreachable timer
                    bool passed = status == MoveStatus.Arrived || (c.Actor is IWaypointActor way && way.DistanceToPoint(Via) <= LeadStep.ViaRadius);
                    bool stuck = false;
                    if (!passed && (status == MoveStatus.Unreachable || status == MoveStatus.Idle))
                    {
                        if (r.UnreachableSince < 0) r.UnreachableSince = c.Now;
                        stuck = c.Now - r.UnreachableSince >= c.Runner.UnreachableTimeout;
                        if (stuck) StoryLog.Warn($"[Story] {Location} free time: via '{Via}' not reachable for {c.Runner.UnreachableTimeout:0} s; going straight to '{At}'.");
                    }
                    else r.UnreachableSince = -1;
                    if (passed || stuck)
                    {
                        r.InVia = false;
                        r.UnreachableSince = -1;
                        c.Actor.GoToPoint(At);
                    }
                    status = MoveStatus.Moving;
                }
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
            if (arrived && OutfitKey != null && c.Actor is IOutfitActor outfits) outfits.RequestOutfit(OutfitKey);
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
            r.Seek = new SeekRun(-1f, null, -1f);   // R2-P1: talk distance, call-out, wait in place (same as seek player)
            r.Seek.Begin(c);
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
            if (r == null || r.Phase == Phase.Seeking) return;
            // V0.5: while walking to her spot (Phase.Going), clicking her does not stop her (promoted to lead instead).
            // Once she arrives (Phase.Doing), normal click-to-find contact resumes.
            if (SignalPattern.Match(FreeTime.ClickSignal, signal))
            {
                if (r.Phase == Phase.Doing) r.Clicked = true;
            }
            else if (ContactOn != null && SignalPattern.Match(ContactOn, signal) && LateEnough(c, r)) r.Clicked = true;
        }

        bool LateEnough(StepContext c, Run r)
        {
            if (!ContactFrom.HasValue) return true;
            var clock = c.Runner.Clock;
            double passed = clock != null && clock.Available ? StoryClock.Forward(From, clock.Hour) : r.Window.Elapsed;
            return passed >= StoryClock.Forward(From, ContactFrom.Value) - ClockWindow.Epsilon && passed <= StoryClock.Forward(From, To) + 0.1;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (!interrupted) return;
            // Paused (or aborted): she stops; the window stays on the runner for the resume (the runner drops it on abort).
            c.Actor.StopMoving();
            c.Actor.EndActivity();
            R(c)?.Seek?.End(c);
        }

        public override void CollectRefs(StoryRefs refs)
        {
            refs.Point(At, this);
            if (OnContact != null) refs.Call(OnContact, this);
            if (OnTimeout != null) refs.Call(OnTimeout, this);
            refs.WaitSignal(FreeTime.ClickSignal, this);
            if (ContactOn != null) refs.WaitSignal(ContactOn, this);
            if (OutfitKey != null) refs.EmitSignal(OutfitKeys.SignalChangedPrefix + OutfitKey, this);
        }
    }
}
