using System;
using System.Collections.Generic;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// D3-B: what the chase needs from the scene (NpcDirector's ChaseWorld in the Runtime). Vision always goes through a
    /// real line of sight (D-08): the player's position is never read through walls.
    /// </summary>
    public interface IChaseWorld
    {
        ChaseSettings Settings { get; }
        bool HasPlayer { get; }
        /// <summary>The player's feet (ground under the head). Only read while she sees the player (or at the start).</summary>
        Vector3 PlayerPosition { get; }
        /// <summary>Horizontal distance from her to the player's head (m).</summary>
        float PlayerDistance { get; }
        Vector3 NpcPosition { get; }
        Vector3 NpcForward { get; }
        /// <summary>Vision cone (range, full angle) plus an unobstructed ray from her eyes to the player's head.</summary>
        bool CanSeePlayer(float range, float fovDegrees);
        /// <summary>Nothing between her and the player (ray only, no cone): the catch condition.</summary>
        bool ClearLineToPlayer();
        /// <summary>Debounced player.in.&lt;estate&gt; (true when the scene has no estate zone; warned once).</summary>
        bool PlayerInEstate { get; }
        /// <summary>A ground position inside the estate zone (true when there is no estate zone).</summary>
        bool InEstate(Vector3 groundPosition);
        float Anxiety { get; }
        /// <summary>A StoryPoint that exists, is placed (not at the origin) and is reachable. Warns once per id otherwise.</summary>
        bool TryReachablePoint(string pointId, out Vector3 position);
        /// <summary>Walk toward a moving goal (not a behaviour point: no braking turn, re-issued often).</summary>
        void GoToMoving(Vector3 position, float stopDistance);
        /// <summary>Gait and target speed (m/s; &lt;= 0 = the normal walk).</summary>
        void ApplyGait(NpcGait gait, float targetSpeed);
        /// <summary>Filtered real horizontal speed (m/s).</summary>
        float MeasuredSpeed { get; }
        /// <summary>Body and head turn toward a world point (look-around).</summary>
        void LookAt(Vector3 worldPoint);
        void ClearLook();
        /// <summary>Chase body on: door chase mode, slower turns, SleepBlocked (previous value kept).</summary>
        void Begin();
        /// <summary>Chase body off: everything <see cref="Begin"/> changed goes back.</summary>
        void End();
    }

    /// <summary>
    /// V0.2 B06: optional extras of the chase world (NpcDirector's ChaseWorld implements it; test worlds need not).
    /// Without it the catch is distance + clear line only and the stab goes through the Animator trigger.
    /// </summary>
    public interface IChaseCatchWorld
    {
        /// <summary>Reachable for a catch: |height difference| &lt;= maxHeight and a NavMesh path no longer than maxPath (no path = false).</summary>
        bool CatchReachable(float maxHeight, float maxPath, out string why);
        /// <summary>The capture: hard stop (no stop clip, no root motion) and straight from Run / Jog into Stabbing.</summary>
        void Strike();
    }

    /// <summary>
    /// D3-B (D-08..D-10, simplified): the one chase core shared by the danger tea and Chase 1. Owned by the
    /// <see cref="Director"/>; while active it holds the Story layer (ordinary reactions and the routine cannot take her
    /// body; an interrupt=story reaction suspends it and it picks up again afterwards).
    ///   Prepare (0.5 s placeholder) -&gt; Chase -&gt; (6 s unseen) Lost: to the last-seen position
    ///   -&gt; Search: circle there for a few seconds -&gt; Patrol (random StoryPoints, jog at the tier speed, look around at each).
    ///   Player outside the estate while she cannot see them (Lost / Search / Patrol) -&gt; Guard (nearest guard point, holds);
    ///   back inside while she guards -&gt; Lost at the entry position, then circle, then patrol.
    ///   Any state that sees the player -&gt; Chase. Catch: 1 m, 0.15 s, clear line, |dy| &lt;= 1.2 m, NavMesh path &lt;= 1.6 m
    ///   (V0.2 B06) -&gt; Caught (hard stop, Run / Jog -&gt; Stabbing, chase:caught, after caughtDelay DeathCoordinator.Die(cause)
    ///   once) -&gt; Exit.
    /// Signals: chase:start, chase:state:&lt;state&gt; (every change), chase:lost, chase:caught, chase:end.
    /// Not here (later): ambush, re-entry search, pressure curve, noise.
    /// </summary>
    public sealed class ChaseTask
    {
        public const string SignalStart = "chase:start";
        public const string SignalStatePrefix = "chase:state:";
        public const string SignalLost = "chase:lost";
        public const string SignalCaught = "chase:caught";
        public const string SignalEnd = "chase:end";
        public const string FromSeen = "seen";
        /// <summary>D3-C: from=marked = the position stored with <see cref="MarkLastSeen"/> (the danger tea's time-out moment).</summary>
        public const string FromMarked = "marked";

        enum Leg { None, Moving, Point, Position }
        enum LegStatus { Moving, Done, Failed }

        readonly Director director;
        readonly LostSightTimer lostTimer = new LostSightTimer();
        readonly CatchTimer catchTimer = new CatchTimer();
        readonly NoRepeatPicker picker = new NoRepeatPicker(Environment.TickCount);
        readonly ChasePacer pacer = new ChasePacer(Environment.TickCount ^ 0x5eed);

        public ChaseTask(Director director) { this.director = director; }

        /// <summary>Scene access (set by NpcDirector). Without it the chase cannot start.</summary>
        public IChaseWorld World { get; set; }

        public ChaseState State { get; private set; } = ChaseState.None;
        public bool IsActive => State != ChaseState.None;
        public DeathCause Cause { get; private set; }
        public Vector3 LastSeenPos { get; private set; }
        public bool HasLastSeen { get; private set; }
        public bool SeesPlayer { get; private set; }
        public int Tier { get; private set; }
        public NpcGait Gait { get; private set; }
        public float TargetSpeed { get; private set; }
        /// <summary>What she is walking to now (debug): "player", "last seen", "search 2/3", a point id, "-".</summary>
        public string TargetLabel { get; private set; } = "-";
        public Vector3 TargetPosition { get; private set; }
        public bool Looking => looking;
        public double CatchHeld => catchTimer.Held(Now);
        /// <summary>Effective catch hold (s): catchHoldSeconds, raised by the Demo preset.</summary>
        public float CatchHold => catchTimer.Hold;
        /// <summary>Dynamic pacing (debug): mode, ratio, near time, next burst.</summary>
        public ChasePacer Pacer => pacer;
        public float NextBurstIn => pacer.NextBurstIn(Now);
        public bool Pacing => World != null && S.pacing != null && S.pacing.enabled;
        public double Unseen => lostTimer.Unseen(Now);
        public float StateSeconds => (float)(Now - stateSince);

        double Now => director.Actor.Now;
        INpcActor Actor => director.Actor;
        ChaseSettings S => World.Settings;

        double stateSince, nextSight, legStart, unreachableSince = double.NaN, caughtAt, lookStart, retryAt, mercyLookResumeAt = double.NaN;
        float lookSeconds, lookBaseYaw, lookTurns = 1f;
        bool looking, suspended, hasMark, deathIssued;
        string lastCatchBlock;
        Vector3 mark;
        Leg leg;
        string legPoint;
        Vector3 legPosition;
        float legStop;
        bool legIssued;
        Vector3 lastSeenVelocity;
        bool predictOnLost;

        // ------------------------------------------------------------------ control

        /// <summary>
        /// Start a chase. from = "seen" / null: she knows where the player is now (the trigger moment); a point id: she
        /// first heads there (treated as the last-seen position). False when already running or no scene access.
        /// </summary>
        public bool Start(DeathCause cause, string from = null)
        {
            if (World == null) { StoryLog.Warn("[Chase] no chase world (NpcDirector not ready); chase start ignored."); return false; }
            if (IsActive) { StoryLog.Warn($"[Chase] already running ({State}, cause {Cause}); chase start ignored."); return false; }
            Cause = cause;
            HasLastSeen = false;
            var s = S;
            lostTimer.LoseAfter = Mathf.Max(0.1f, s.loseSightSeconds);
            catchTimer.Distance = s.catchDistance;
            catchTimer.Hold = Mathf.Max(s.catchHoldSeconds, s.pacing != null && s.pacing.enabled ? s.pacing.MinCatchHold : 0f);
            catchTimer.Reset();
            picker.Forget();
            if (s.pacing != null) pacer.Reset(Now, s.pacing);
            lastSeenVelocity = Vector3.zero;
            predictOnLost = false;
            mercyLookResumeAt = double.NaN;
            if (from == FromMarked)
            {
                if (hasMark) { LastSeenPos = mark; HasLastSeen = true; }
                else StoryLog.Warn("[Chase] from=marked: no marked position; starting from the player's position.");
                hasMark = false;
            }
            else if (!string.IsNullOrEmpty(from) && from != FromSeen)
            {
                if (World.TryReachablePoint(from, out var p)) { LastSeenPos = p; HasLastSeen = true; }
                else StoryLog.Warn($"[Chase] from={from}: point missing / unplaced / unreachable; starting from the player's position.");
            }
            if (!HasLastSeen && World.HasPlayer) { LastSeenPos = World.PlayerPosition; HasLastSeen = true; }
            if (!HasLastSeen) LastSeenPos = World.NpcPosition;

            director.InterruptRoutine();   // Debug-lite entry: stop the activity at once (pose, label, props)
            World.Begin();
            StoryLog.Info($"[Chase] start cause={cause} from={(string.IsNullOrEmpty(from) ? FromSeen : from)}");
            director.EmitSystem(SignalStart);
            Enter(ChaseState.Prepare);
            return true;
        }

        /// <summary>D3-C: remember where the player is now; a later "chase start ... from=marked" treats it as the last-seen position.</summary>
        public void MarkLastSeen(Vector3 position) { mark = position; hasMark = true; }

        /// <summary>
        /// D3-C: change the cause of the running chase in place (the Tea chase becomes Chase 1 when the front gate opens):
        /// no new Prepare, no restart, the same state. False when no chase runs.
        /// </summary>
        public bool SetCause(DeathCause cause)
        {
            if (!IsActive) return false;
            if (Cause != cause) StoryLog.Info($"[Chase] cause {Cause} -> {cause} (running chase, no new Prepare)");
            Cause = cause;
            return true;
        }

        /// <summary>End the chase now (chase stop, director abort, debug). Emits chase:state:exit and chase:end.</summary>
        public void Stop(string why)
        {
            if (!IsActive) return;
            StoryLog.Info($"[Chase] stop ({why})");
            Actor.StopMoving();
            Finish();
        }

        /// <summary>The director gave the body to another layer this frame: re-issue movement when it comes back.</summary>
        public void Suspend()
        {
            if (!IsActive || suspended) return;
            suspended = true;
            mercyLookResumeAt = double.NaN;
            World?.ClearLook();
        }

        // ------------------------------------------------------------------ tick

        public void Tick()
        {
            if (!IsActive || World == null) return;
            var s = S;
            double now = Now;
            if (suspended)
            {
                suspended = false;
                legIssued = false;
                if (looking) lookStart = now;
                if (State == ChaseState.Chase) Actor.Look("player");
            }

            bool senses = State != ChaseState.Prepare && State != ChaseState.Caught && State != ChaseState.Exit;
            SeesPlayer = senses && World.HasPlayer && World.CanSeePlayer(s.visionRange, s.visionAngle);
            if (SeesPlayer) lostTimer.Seen(now);
            var next = ChaseRules.OnSight(State, SeesPlayer);
            if (next != State) Enter(next);
            else if (senses) WatchEstate();

            UpdateGait();

            switch (State)
            {
                case ChaseState.Prepare: TickPrepare(now); break;
                case ChaseState.Chase: TickChase(now); break;
                case ChaseState.Lost: TickLost(); break;
                case ChaseState.Search: TickSearch(); break;
                case ChaseState.Patrol: TickPatrol(now); break;
                case ChaseState.Guard: TickGuard(); break;
                case ChaseState.Caught: TickCaught(now); break;
            }
        }

        void Enter(ChaseState state)
        {
            State = state;
            stateSince = Now;
            looking = false;
            leg = Leg.None;
            legIssued = false;
            mercyLookResumeAt = double.NaN;
            World.ClearLook();
            StoryLog.Info($"[Chase] -> {state}");
            director.EmitSystem(SignalStatePrefix + state.ToString().ToLowerInvariant());

            switch (state)
            {
                case ChaseState.Prepare:
                    Actor.StopMoving();
                    Actor.EndActivity();
                    Actor.Face("player");
                    break;
                case ChaseState.Chase:
                    lostTimer.Reset(Now);
                    catchTimer.Reset();
                    nextSight = 0;
                    Actor.Face("none");
                    Actor.Look("player");
                    SetLeg(Leg.Moving, null, LastSeenPos, S.approachStop, "player");
                    break;
                case ChaseState.Lost:
                    director.EmitSystem(SignalLost);
                    Actor.Look("none");
                    if (predictOnLost && TryPredict(out var guess)) SetLeg(Leg.Position, null, guess, 0.4f, "predicted (last seen + run direction)");
                    else SetLeg(Leg.Position, null, LastSeenPos, 0.4f, "last seen");
                    predictOnLost = false;
                    break;
                case ChaseState.Search:
                    // D-09 (simplified): circle on the spot at the last-seen position, then patrol.
                    TargetLabel = "last seen (circling)";
                    BeginLook(S.spinWaitSeconds, S.spinWaitSeconds / Mathf.Max(0.5f, S.spinSecondsPerTurn));
                    break;
                case ChaseState.Patrol:
                    retryAt = 0;
                    NextPatrolLeg();
                    break;
                case ChaseState.Guard:
                    StartGuard();
                    break;
                case ChaseState.Caught:
                    caughtAt = Now;
                    deathIssued = false;
                    if (World is IChaseCatchWorld strike)
                    {
                        // B06: no StopMoving brake (that plays Walk Stop): hard stop + cross-fade Run / Jog -> Stabbing
                        strike.Strike();
                        Actor.Look("player");
                    }
                    else
                    {
                        Actor.StopMoving();
                        Actor.Face("player");
                        Actor.Look("player");
                        Actor.PlayAction("stab");   // Animator trigger Stab (NPCPoseSetup); without it she just stands
                    }
                    director.EmitSystem(SignalCaught);
                    break;
            }
        }

        void Finish()
        {
            State = ChaseState.Exit;
            director.EmitSystem(SignalStatePrefix + "exit");
            looking = false;
            mercyLookResumeAt = double.NaN;
            World.ClearLook();
            Actor.Look("none");
            Actor.Face("none");
            World.End();
            State = ChaseState.None;
            TargetLabel = "-";
            director.EmitSystem(SignalEnd);
        }

        void UpdateGait()
        {
            var s = S;
            Tier = ChaseGaitTable.Tier(World.Anxiety, s.anxietyTierFrom);
            // B09: Patrol jogs at the tier speed like the chase itself; Search (circling on the spot), Prepare and Caught stay walk
            bool walk = State == ChaseState.Search || State == ChaseState.Prepare || State == ChaseState.Caught;
            if (s.pacing != null && s.pacing.enabled)
            {
                // Dynamic pacing: distance band + bursts + mercy + stall punishment (ChasePacing.cs)
                var motion = World as IChasePlayerMotion;
                var input = new ChasePaceInput
                {
                    Now = Now,
                    State = State,   // Prepare / Search / Caught -> the pacer walks
                    Sees = SeesPlayer,
                    Distance = World.PlayerDistance,
                    PlayerSpeed = motion != null ? motion.PlayerSpeed : s.playerRefSpeed,
                    Tier = Tier,
                    PlayerRefSpeed = s.playerRefSpeed,
                };
                string signal = pacer.Step(input, s.pacing);
                if (signal != null) director.EmitSystem(signal);
                if (signal == ChasePacer.SignalMercy && s.pacing.mercyLookAwaySeconds > 0f)
                {
                    Actor.Look("none");
                    mercyLookResumeAt = Now + s.pacing.mercyLookAwaySeconds;
                }
                Gait = pacer.Gait;
                TargetSpeed = pacer.Speed;
            }
            else
            {
                Gait = walk ? NpcGait.Walk : ChaseGaitTable.GaitOf(Tier);
                TargetSpeed = walk ? 0f : ChaseGaitTable.TargetSpeed(Tier, s.playerRefSpeed, s.tierSpeedRatio);
            }
            if (!double.IsNaN(mercyLookResumeAt) && Now >= mercyLookResumeAt)
            {
                mercyLookResumeAt = double.NaN;
                if (State == ChaseState.Chase) Actor.Look("player");
            }
            World.ApplyGait(Gait, TargetSpeed);
        }

        // ------------------------------------------------------------------ states

        void TickPrepare(double now)
        {
            if (now - stateSince >= S.prepareSeconds) Enter(ChaseState.Chase);
        }

        void TickChase(double now)
        {
            var s = S;
            if (SeesPlayer && now >= nextSight)
            {
                // D-08: only inside a real line of sight is the exact position read.
                LastSeenPos = World.PlayerPosition;
                HasLastSeen = true;
                if (World is IChasePlayerMotion motion) lastSeenVelocity = motion.PlayerVelocity;
                nextSight = now + Mathf.Max(0.05f, s.sightUpdateInterval);
                if (leg == Leg.Moving)
                {
                    legPosition = TargetPosition = LastSeenPos;
                    IssueLeg();
                }
                else SetLeg(Leg.Moving, null, LastSeenPos, s.approachStop, "player");
            }
            else if (!SeesPlayer && Pacing && World.HasPlayer && lostTimer.Unseen(now) <= s.pacing.trackAfterLossSeconds && now >= nextSight)
            {
                // Pacing: for a moment after sight breaks she still follows the real position ("heard the footsteps"),
                // so a single corner does not shake her off. The catch still needs a clear line.
                LastSeenPos = World.PlayerPosition;
                if (World is IChasePlayerMotion motion) lastSeenVelocity = motion.PlayerVelocity;
                nextSight = now + Mathf.Max(0.05f, s.sightUpdateInterval);
                if (leg == Leg.Moving) { legPosition = TargetPosition = LastSeenPos; TargetLabel = "player (heard)"; IssueLeg(); }
            }
            if (!legIssued) IssueLeg();

            float d = World.PlayerDistance;
            bool clear = d <= s.catchDistance && World.ClearLineToPlayer() && CatchReachable(s);
            if (catchTimer.Step(now, d, clear))
            {
                Enter(ChaseState.Caught);
                return;
            }
            if (Actor.MoveStatus == MoveStatus.Unreachable)
            {
                if (double.IsNaN(unreachableSince)) unreachableSince = now;
                if (now - unreachableSince >= 2.0) { Actor.StopMoving(); Enter(ChaseState.Lost); return; }
            }
            else unreachableSince = double.NaN;
            if (!SeesPlayer && lostTimer.IsLost(now))
            {
                predictOnLost = Pacing;
                Enter(ChaseState.Lost);
            }
        }

        /// <summary>Pacing: last-seen position pushed predictDistance along the player's last run direction, on the NavMesh.</summary>
        bool TryPredict(out Vector3 guess)
        {
            guess = LastSeenPos;
            var p = S.pacing;
            if (p == null || p.predictDistance <= 0.01f || !(World is IChasePlayerMotion motion)) return false;
            Vector3 v = lastSeenVelocity;
            v.y = 0f;
            if (v.magnitude < 0.5f) return false;   // standing: no direction to extrapolate
            Vector3 dir = v.normalized;
            // try the full distance, then shorter (walls)
            for (float f = 1f; f > 0.2f; f -= 0.25f)
                if (motion.TryReachablePosition(LastSeenPos + dir * p.predictDistance * f, out guess)) return true;
            guess = LastSeenPos;
            return false;
        }

        void TickLost()
        {
            if (TickLeg() != LegStatus.Moving) Enter(ChaseState.Search);
        }

        void TickSearch()
        {
            // The estate monitor sends her to Guard when the player is outside, so here the player is inside: patrol next.
            if (TickLook()) Enter(ChaseState.Patrol);
        }

        void TickPatrol(double now)
        {
            if (looking)
            {
                if (TickLook()) NextPatrolLeg();
                return;
            }
            if (leg == Leg.None)
            {
                if (now >= retryAt) NextPatrolLeg();
                return;
            }
            var status = TickLeg();
            if (status == LegStatus.Done) BeginLook(picker.Range(S.lookAroundMin, Mathf.Max(S.lookAroundMin, S.lookAroundMax)), 1f);
            else if (status == LegStatus.Failed) NextPatrolLeg();
        }

        void TickGuard()
        {
            // D-09: guard holds until she sees the player again or the chase is stopped.
            if (leg != Leg.None && TickLeg() != LegStatus.Moving)
            {
                leg = Leg.None;
                TargetLabel += " (holding)";
            }
        }

        /// <summary>B06: height and NavMesh path checks (only asked when already within catchDistance with a clear line).</summary>
        bool CatchReachable(ChaseSettings s)
        {
            if (!(World is IChaseCatchWorld probe)) return true;
            bool ok = probe.CatchReachable(Mathf.Max(0.1f, s.catchMaxHeight), s.catchDistance * Mathf.Max(1f, s.catchPathFactor), out string why);
            string block = ok ? null : why;
            if (block != lastCatchBlock && block != null) StoryLog.Info($"[Chase] in reach but no catch: {block}");
            lastCatchBlock = block;
            return ok;
        }

        void TickCaught(double now)
        {
            // B06: one capture = one death; the state never re-enters Caught (only TickChase enters it)
            if (deathIssued || now - caughtAt < S.caughtDelay) return;
            deathIssued = true;
            var cause = Cause;
            StoryLog.Info($"[Chase] caught -> DeathCoordinator.Die({cause})");
            try { DeathCoordinator.Die(cause); }
            finally { Finish(); }   // a throwing Died listener must not leave the chase stuck in Caught
        }

        // ------------------------------------------------------------------ search / patrol / guard

        /// <summary>
        /// D-09: where the player is relative to the estate decides what she does when she cannot see them.
        /// Outside (e.g. in the maze): Lost / Search / Patrol -> Guard at the maze exit. Back inside while she guards:
        /// she goes to the place they came in (the player's position at that moment), circles there, then patrols.
        /// </summary>
        void WatchEstate()
        {
            bool inEstate = World.PlayerInEstate;
            switch (State)
            {
                case ChaseState.Lost:
                case ChaseState.Search:
                case ChaseState.Patrol:
                    if (!inEstate) Enter(ChaseState.Guard);
                    break;
                case ChaseState.Guard:
                    if (inEstate)
                    {
                        LastSeenPos = World.PlayerPosition;
                        HasLastSeen = true;
                        StoryLog.Info("[Chase] the player came back into the estate: going to where they entered.");
                        Enter(ChaseState.Lost);
                    }
                    break;
            }
        }

        void NextPatrolLeg()
        {
            var ids = S.patrolPoints ?? new string[0];
            var positions = new Vector3[ids.Length];
            int i = picker.Next(ids.Length, k => !string.IsNullOrWhiteSpace(ids[k]) && World.TryReachablePoint(ids[k], out positions[k]));
            if (i < 0)
            {
                leg = Leg.None;
                TargetLabel = "no patrol point (standing)";
                Actor.StopMoving();
                retryAt = Now + 5.0;
                return;
            }
            SetLeg(Leg.Point, ids[i], positions[i], 0.1f, ids[i]);
        }

        void StartGuard()
        {
            string best = null;
            Vector3 bestPos = default;
            float bestDist = float.PositiveInfinity;
            foreach (var id in S.guardPoints ?? new string[0])
            {
                if (string.IsNullOrWhiteSpace(id) || !World.TryReachablePoint(id, out var p)) continue;
                float d = Vector3.Distance(World.NpcPosition, p);
                if (d < bestDist) { best = id; bestPos = p; bestDist = d; }
            }
            if (best == null)
            {
                leg = Leg.None;
                TargetLabel = "no guard point (standing here)";
                Actor.StopMoving();
                return;
            }
            SetLeg(Leg.Point, best, bestPos, 0.1f, best);
        }

        // ------------------------------------------------------------------ legs and look-around

        void SetLeg(Leg kind, string pointId, Vector3 position, float stop, string label)
        {
            leg = kind;
            legPoint = pointId;
            legPosition = position;
            legStop = stop;
            legIssued = false;
            legStart = Now;
            unreachableSince = double.NaN;
            TargetLabel = label;
            TargetPosition = position;
            IssueLeg();
        }

        void IssueLeg()
        {
            legIssued = true;
            switch (leg)
            {
                case Leg.Moving: World.GoToMoving(legPosition, legStop); break;
                case Leg.Point: Actor.GoToPoint(legPoint); break;
                case Leg.Position: Actor.GoToPosition(legPosition, legStop); break;
            }
        }

        LegStatus TickLeg()
        {
            if (leg == Leg.None) return LegStatus.Done;
            if (!legIssued) IssueLeg();
            var status = Actor.MoveStatus;
            if (status == MoveStatus.Arrived || status == MoveStatus.Idle) return LegStatus.Done;
            if (status == MoveStatus.Unreachable)
            {
                if (double.IsNaN(unreachableSince)) unreachableSince = Now;
                if (Now - unreachableSince > 2.0) return Fail("unreachable");
            }
            else unreachableSince = double.NaN;
            if (Now - legStart > S.legTimeout) return Fail("timeout");
            return LegStatus.Moving;
        }

        LegStatus Fail(string why)
        {
            StoryLog.Info($"[Chase] {TargetLabel}: {why}, skipped.");
            Actor.StopMoving();
            return LegStatus.Failed;
        }

        void BeginLook(float seconds, float turns)
        {
            leg = Leg.None;
            looking = true;
            lookStart = Now;
            lookSeconds = seconds;
            lookTurns = Mathf.Max(0.25f, turns);
            Vector3 f = World.NpcForward;
            lookBaseYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        /// <summary>One full turn of the look target around her. True when done.</summary>
        bool TickLook()
        {
            float t = lookSeconds > 0.01f ? (float)((Now - lookStart) / lookSeconds) : 1f;
            if (t >= 1f)
            {
                looking = false;
                World.ClearLook();
                return true;
            }
            float yaw = (lookBaseYaw + 360f * lookTurns * t) * Mathf.Deg2Rad;
            World.LookAt(World.NpcPosition + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f + Vector3.up * 1.5f);
            return false;
        }
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// D3-B: chase start cause=Tea|Chase1 [from=seen|&lt;pointId&gt;]  /  chase stop. Instant: the chase runs in the
    /// director (it holds the Story layer); the script waits with e.g. wait_signal chase:end (or chase:caught).
    /// </summary>
    public sealed class ChaseStep : Step
    {
        public bool Begin;
        public DeathCause Cause;
        /// <summary>null / "seen" or a StoryPoint id.</summary>
        public string From;

        public override bool UsesBody => Begin;

        public override StepStatus Enter(StepContext c)
        {
            var chase = c.Runner.Owner?.Chase;
            if (chase == null)
            {
                StoryLog.Warn($"[Story] {Location} '{Source}': no director owns this runner; skipped.");
                return StepStatus.Done;
            }
            if (Begin) chase.Start(Cause, From);
            else chase.Stop("chase stop at " + Location);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs)
        {
            if (Begin && !string.IsNullOrEmpty(From) && From != ChaseTask.FromSeen && From != ChaseTask.FromMarked) refs.Point(From, this);
        }
    }
}
