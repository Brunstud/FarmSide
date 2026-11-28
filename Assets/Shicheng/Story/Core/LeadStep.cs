using System;
using System.Collections.Generic;
using System.Globalization;

namespace FarmSide.Story
{
    /// <summary>
    /// P0: optional body query used by lead (NpcActor; tests: FakeActor). Without it lead simply does not detect a
    /// player walking the wrong way (the distance rules still work).
    /// </summary>
    public interface ILeadActor
    {
        /// <summary>Walking (NavMesh path) distance from the player to an NPCPoint; +Infinity when unknown.</summary>
        float PlayerPathDistanceTo(string pointId);
    }

    /// <summary>
    /// R1: optional body query for waypoints ("lead ... via"): her horizontal distance to an NPCPoint (+Infinity when
    /// unknown). Without it a via point ends when the body reports the arrival.
    /// </summary>
    public interface IWaypointActor
    {
        float DistanceToPoint(string pointId);
    }

    /// <summary>
    /// R2-P1: optional body query for "goto &lt;point&gt; optional": false while the point is missing or not placed yet
    /// (still at the origin, or its placement not confirmed). Without it every point counts as placed.
    /// </summary>
    public interface IPointQuery
    {
        bool IsPointPlaced(string pointId);
    }

    /// <summary>
    /// M1-lite (#009): optional body hook for "lead ... via". Set NextGoalIsVia just before GoToPoint: the body then passes
    /// that waypoint without braking or stopping (and without the final turn). The body clears it when it takes the goal.
    /// </summary>
    public interface IViaGoalActor
    {
        bool NextGoalIsVia { get; set; }
    }

    /// <summary>
    /// Patch J + V0.5: optional body hooks for configurable lead tolerance distances, personal space and walk chatter timing
    /// (NPCMotor.tuning). Without it (EditMode logic tests) lead falls back to <see cref="Steps.LeadStep"/> defaults.
    /// </summary>
    public interface ILeadTuningActor
    {
        float LeadWaitDistance { get; }
        float LeadResumeDistance { get; }
        float LeadMinPersonalSpace { get; }
        float LeadChatFirstDelay { get; }
        float LeadChatMinSeconds { get; }
        float LeadChatMaxSeconds { get; }
        float LeadChatMinRouteSeconds { get; }
    }

    /// <summary>
    /// V0.5: optional body query so lead never stops or turns back while she is inside or actively crossing a doorway.
    /// </summary>
    public interface IDoorTraversalActor
    {
        bool IsTraversingDoorway { get; }
    }

    /// <summary>
    /// V0.5: optional body query estimating travel time (s) for a lead route (including chained via legs) so short routes
    /// (&lt; 6 s) skip walking chatter. Return NaN / +Infinity when unknown.
    /// </summary>
    public interface ILeadRouteEstimator
    {
        float EstimateLeadSeconds(IReadOnlyList<string> pointIds, bool run);
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// P0 + V0.5: lead &lt;pointId&gt; [near=3.5] [wait=6.5] [back=12] [chat=&lt;lineId prefix | id,id,...&gt;] [require=&lt;condition&gt;]
    ///                    [else=lineId] [catchup=lineId] [run]
    /// She walks ahead to the point while the player follows. States (d = her walking distance to the player):
    ///   Advance  d &lt;= near (or still within wait while already advancing): walk to the point; on routes estimated &gt;= 6 s,
    ///            first chat line within ~1 s of starting, then every 8-12 s (configurable). While crossing a doorway
    ///            (<see cref="IDoorTraversalActor.IsTraversingDoorway"/>) she clears the doorway before waiting for the player.
    ///   Wait     d &gt; wait, or require is false: stop, face the player; after 3 s (require: 0.5 s) say else= once per wait.
    ///            Back to Advance when d &lt;= near (hysteresis, default 3.5 m) and require holds.
    ///   CatchUp  d &gt; back, or d &gt; wait and the player's own path distance to the point kept growing for 3 s: run back to
    ///            outside talk distance and personal space (&gt;= 1.5 m, default 2.5 m), say catchup= (default: else=), then Advance.
    ///            Stops immediately if the player walks within that gap. Unreachable for UnreachableTimeout: Wait.
    ///   Arrived  at the point: stand, face the player, finish when d &lt;= near and require holds.
    /// R1 "via": the point is a waypoint (Playtest #006): while advancing, the step finishes as soon as she is within
    /// <see cref="ViaRadius"/> m of it (or arrived), without stopping, turning or waiting, so the next lead / goto takes
    /// over the walk. Falling behind still makes her wait / come back as usual. Default (no via) = an action point.
    /// R2-P1 "timeout=&lt;s&gt;": she gives up on a player who does not follow — once the player has not been within near= m for
    /// that many seconds (the count restarts whenever they are), the step ends where she is and the system key
    /// lead.gave_up is true (false when a lead step finishes normally). Without timeout= she waits as long as it takes.
    /// I-A: each chat line is spoken once per task run (<see cref="TaskRunner.LeadChatPlayed"/>); when the pool is used up she is quiet.
    /// Pausing (director) exits the step like any other: she stops, the line in progress may finish first, the gait is
    /// restored; on resume the step starts again in Advance. While advancing, an unreachable point for
    /// UnreachableTimeout skips the step (same rule as goto).
    /// </summary>
    public sealed class LeadStep : Step, IWalkStep
    {
        public bool IsWalkingNow(StepContext c) => c?.State is LeadRun r && r.Phase != Phase.Arrived;
        public void OnWalkClick(StepContext c) { }
        public string WalkFollowLine => ElseLine;
        public const float DefaultNear = 3.5f, DefaultWait = 6.5f, DefaultBack = 12f;
        public const float CatchUpDistance = 2.5f;
        public const float MinPersonalSpace = 1.5f;
        public const float FirstChatDelay = 0.8f;
        public const float ChatMinSeconds = 8f, ChatMaxSeconds = 12f;
        public const float MinChatRouteSeconds = 6f;
        public const float DefaultWalkSpeed = 1.2f;
        public const float WaitElseDelay = 3f, RequireElseDelay = 0.5f;
        public const float WrongWaySeconds = 3f, WrongWayMargin = 0.5f;
        /// <summary>No new catch-up for this long after one ended.</summary>
        public const float CatchUpCooldown = 4f;

        public string PointId;
        public float Back = DefaultBack;
        float nearOverride = float.NaN;
        float waitOverride = float.NaN;
        /// <summary>near= from the script (setting it makes it an override); without one: the fallback constant. At runtime use <see cref="EffectiveNear"/>.</summary>
        public float Near { get => float.IsNaN(nearOverride) ? DefaultNear : nearOverride; set => nearOverride = value; }
        /// <summary>True when the script gave near= (it beats the global default).</summary>
        public bool HasNearOverride => !float.IsNaN(nearOverride);
        /// <summary>wait= from the script (setting it makes it an override); without one: the fallback constant. At runtime use <see cref="EffectiveWait"/>.</summary>
        public float Wait { get => float.IsNaN(waitOverride) ? DefaultWait : waitOverride; set => waitOverride = value; }
        /// <summary>True when the script gave wait= (it beats the global default).</summary>
        public bool HasWaitOverride => !float.IsNaN(waitOverride);

        /// <summary>
        /// Patch J + V0.5: the wait distance in force: the script's wait= if any, else the body's global default
        /// (NPCMotor.tuning.leadWaitDistance, default 6.5 m), else the constant. Never above Back.
        /// </summary>
        public float EffectiveWait(INpcActor actor)
        {
            float w = HasWaitOverride ? waitOverride
                    : actor is ILeadTuningActor t && t.LeadWaitDistance >= 1f ? t.LeadWaitDistance : DefaultWait;
            float n = HasNearOverride ? nearOverride
                    : actor is ILeadTuningActor tn && tn.LeadResumeDistance >= 1f ? tn.LeadResumeDistance : DefaultNear;
            return Math.Max(n, Math.Min(w, Back - 0.1f));
        }

        /// <summary>
        /// V0.5: hysteresis resume distance: the script's near= if any, else NPCMotor.tuning.leadResumeDistance (default 3.5 m),
        /// else DefaultNear. Never exceeds EffectiveWait.
        /// </summary>
        public float EffectiveNear(INpcActor actor)
        {
            float n = HasNearOverride ? nearOverride
                    : actor is ILeadTuningActor t && t.LeadResumeDistance >= 1f ? t.LeadResumeDistance : DefaultNear;
            return Math.Min(n, EffectiveWait(actor));
        }

        /// <summary>
        /// V0.5: stop distance when catching up or waiting near the player — always outside talk distance and personal space (>= 1.5 m).
        /// </summary>
        public static float EffectiveCatchUpStop(INpcActor actor)
        {
            float minSpace = MinPersonalSpace;
            if (actor is ILeadTuningActor lt && lt.LeadMinPersonalSpace > minSpace) minSpace = lt.LeadMinPersonalSpace;
            float talk = actor is ITalkDistanceActor td && !float.IsNaN(td.TalkDistance) && td.TalkDistance > 0f
                ? td.TalkDistance + 0.25f : 0f;
            return Math.Max(CatchUpDistance, Math.Max(minSpace, talk));
        }

        static float EffectiveFirstChatDelay(INpcActor actor) =>
            actor is ILeadTuningActor lt && lt.LeadChatFirstDelay >= 0f ? lt.LeadChatFirstDelay : FirstChatDelay;

        static void EffectiveChatInterval(INpcActor actor, out float minS, out float maxS)
        {
            minS = actor is ILeadTuningActor lt && lt.LeadChatMinSeconds >= 1f ? lt.LeadChatMinSeconds : ChatMinSeconds;
            maxS = actor is ILeadTuningActor lt2 && lt2.LeadChatMaxSeconds >= minS ? lt2.LeadChatMaxSeconds : Math.Max(minS, ChatMaxSeconds);
        }

        static float EffectiveMinChatRouteSeconds(INpcActor actor) =>
            actor is ILeadTuningActor lt && lt.LeadChatMinRouteSeconds >= 0f ? lt.LeadChatMinRouteSeconds : MinChatRouteSeconds;
        /// <summary>Explicit chat line ids (chat=a,b,c), or null.</summary>
        public List<string> ChatIds;
        /// <summary>chat=&lt;prefix&gt;: every line id starting with it, or null.</summary>
        public string ChatPrefix;
        public Condition Require;
        public string ElseLine;
        public string CatchUpLine;
        /// <summary>P1-b: missing=&lt;lineId&gt; — said instead of else= while waiting because require= is false (null = else=).</summary>
        public string MissingLine;
        /// <summary>Lead at a run (catch-up always runs).</summary>
        public bool Run;
        /// <summary>R1: waypoint — pass through without stopping (see the class summary).</summary>
        public bool Via;
        /// <summary>R1: a via point counts as passed within this horizontal distance.</summary>
        public const float ViaRadius = 1.5f;
        /// <summary>R2-P1: timeout= seconds (&lt;= 0 = none).</summary>
        public float Timeout;
        /// <summary>R2-P1: system key (read-only, not saved): the last lead step gave up (timeout=).</summary>
        public const string GaveUpKey = "lead.gave_up";

        /// <summary>Random source for chat lines and intervals (tests replace it for determinism).</summary>
        public static Random Random = new Random();

        public enum Phase { Advance, Wait, CatchUp, CatchUpTalk, Arrived }

        sealed class LeadRun
        {
            public Phase Phase;
            public double PhaseStart;
            public double NextChat;
            public bool ChatSuppressed;
            public string LastChat;
            public bool ElseSaid;
            public bool WaitForRequire;
            public int Handle;
            public bool Issued;
            public double UnreachableSince = -1;
            public double LastCatchUpEnd = -1e9;
            public float RefDistance = float.PositiveInfinity;
            public double RefTime;
            public bool GaitSaved;
            public NpcGait SavedGait;
            public float SavedSpeed;
            /// <summary>R2-P1: since when the player has not been within near (timeout=).</summary>
            public double AwaySince = -1;
            public double Now;
        }

        static LeadRun Run_(StepContext c) => c.State as LeadRun;

        public override StepStatus Enter(StepContext c)
        {
            var r = new LeadRun { RefTime = c.Now };
            c.State = r;
            c.Board.SetSystem(GaveUpKey, StoryValue.From(false));
            if (c.Actor is IGaitActor body)
            {
                r.GaitSaved = true;
                r.SavedGait = body.Gait;
                r.SavedSpeed = body.GaitSpeed;
                if (Run) body.SetGait(NpcGait.Run, body.GaitSpeed);
            }
            r.ChatSuppressed = !IsRouteLongEnoughForChat(c);
            if (!r.ChatSuppressed)
            {
                if (c.Runner != null && c.Runner.LeadChatNextAt > c.Now)
                    r.NextChat = c.Runner.LeadChatNextAt;
                else
                    r.NextChat = c.Now + EffectiveFirstChatDelay(c.Actor);
            }
            EnterAdvance(c, r, initial: true);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            var r = Run_(c);
            if (r == null) return StepStatus.Done;
            if (r.Handle != 0 && !c.Actor.IsSpeaking(r.Handle)) r.Handle = 0;

            float d = c.Actor.PlayerPathDistance;
            float near = EffectiveNear(c.Actor);
            float wait = EffectiveWait(c.Actor);
            bool required = Require == null || Require.Evaluate(c.Board);
            bool inDoorway = c.Actor is IDoorTraversalActor door && door.IsTraversingDoorway;
            double now = c.Now;

            if (Timeout > 0f)
            {
                if (d <= near) r.AwaySince = -1;
                else if (r.AwaySince < 0) r.AwaySince = now;
                if (r.AwaySince >= 0 && now - r.AwaySince >= Timeout && r.Handle == 0)
                {
                    StoryLog.Info($"[Story] {Location} lead {PointId}: the player has not followed for {Timeout:0} s; she gives up (lead.gave_up).");
                    c.Actor.StopMoving();
                    c.Board.SetSystem(GaveUpKey, StoryValue.From(true));
                    return StepStatus.Done;
                }
            }

            switch (r.Phase)
            {
                case Phase.Advance:
                {
                    if (!inDoorway)
                    {
                        if (!required) { EnterWait(c, r, true); break; }
                        if (ShouldCatchUp(c, r, d, wait)) { EnterCatchUp(c, r); break; }
                        if (d > wait) { EnterWait(c, r, false); break; }
                    }

                    var status = c.Actor.MoveStatus;
                    if (Via && (status == MoveStatus.Arrived ||
                                (c.Actor is IWaypointActor way && way.DistanceToPoint(PointId) <= ViaRadius)))
                    {
                        StoryLog.Info($"[Story] {Location} lead: passed '{PointId}' (via).");
                        return StepStatus.Done;
                    }
                    if (status == MoveStatus.Arrived) { EnterArrived(c, r); break; }
                    if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
                    {
                        if (r.UnreachableSince < 0) r.UnreachableSince = now;
                        if (now - r.UnreachableSince >= c.Runner.UnreachableTimeout)
                        {
                            StoryLog.Warn($"[Story] {Location} '{Source}': '{PointId}' not reachable for {c.Runner.UnreachableTimeout:0} s, skipping the step.");
                            c.Actor.StopMoving();
                            return StepStatus.Done;
                        }
                    }
                    else r.UnreachableSince = -1;

                    if (!r.ChatSuppressed && now >= r.NextChat && r.Handle == 0) Chat(c, r);
                    break;
                }

                case Phase.Wait:
                {
                    if (ShouldCatchUp(c, r, d, wait)) { EnterCatchUp(c, r); break; }
                    if (required && d <= near) { EnterAdvance(c, r); break; }
                    r.WaitForRequire = !required;
                    float delay = r.WaitForRequire ? RequireElseDelay : WaitElseDelay;
                    if (!r.ElseSaid && now - r.PhaseStart >= delay && r.Handle == 0)
                    {
                        r.ElseSaid = true;
                        Say(c, r, r.WaitForRequire && MissingLine != null ? MissingLine : ElseLine);
                    }
                    break;
                }

                case Phase.CatchUp:
                {
                    var status = c.Actor.MoveStatus;
                    float catchStop = EffectiveCatchUpStop(c.Actor);
                    float straight = c.Actor.PlayerDistance;
                    bool withinSafeGap = !float.IsInfinity(straight) && straight <= catchStop + 0.05f;
                    if (status == MoveStatus.Arrived || withinSafeGap)
                    {
                        if (status != MoveStatus.Arrived) c.Actor.StopMoving();
                        RestoreGait(c, r, Run);
                        c.Actor.Face(TargetNames.Player);
                        r.Phase = Phase.CatchUpTalk;
                        r.PhaseStart = now;
                        Say(c, r, CatchUpLine ?? ElseLine);
                        break;
                    }
                    if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
                    {
                        if (r.UnreachableSince < 0) r.UnreachableSince = now;
                        if (now - r.UnreachableSince >= c.Runner.UnreachableTimeout)
                        {
                            StoryLog.Warn($"[Story] {Location} lead: cannot reach the player for {c.Runner.UnreachableTimeout:0} s, waiting instead.");
                            RestoreGait(c, r, Run);
                            r.LastCatchUpEnd = now;
                            EnterWait(c, r, !required);
                            break;
                        }
                    }
                    else r.UnreachableSince = -1;
                    break;
                }

                case Phase.CatchUpTalk:
                    if (r.Handle == 0)
                    {
                        r.LastCatchUpEnd = now;
                        ResetWrongWay(c, r);
                        EnterAdvance(c, r);
                    }
                    break;

                case Phase.Arrived:
                    if (required && d <= near) return StepStatus.Done;
                    if (!required && !r.ElseSaid && now - r.PhaseStart >= RequireElseDelay && r.Handle == 0)
                    {
                        r.ElseSaid = true;
                        Say(c, r, MissingLine ?? ElseLine);
                    }
                    break;
            }
            r.Now = now;
            c.WaitReason = Describe(r, d, required);
            return StepStatus.Running;
        }

        string Describe(LeadRun r, float d, bool required)
        {
            string text = DescribePhase(r, d, required);
            if (Timeout > 0f && r.AwaySince >= 0) text += $" · gives up in {Math.Max(0, Timeout - (r.Now - r.AwaySince)):0} s";
            return text;
        }

        string DescribePhase(LeadRun r, float d, bool required)
        {
            switch (r.Phase)
            {
                case Phase.Advance: return $"lead {PointId}{(Via ? " (via)" : "")}: advancing (player {Format(d)})";
                case Phase.Wait: return $"lead {PointId}: waiting ({(required ? "player " + Format(d) : "require " + Require)})";
                case Phase.CatchUp: return $"lead {PointId}: running back to the player ({Format(d)})";
                case Phase.CatchUpTalk: return $"lead {PointId}: talking after catching up";
                default: return $"lead {PointId}: arrived, waiting for the player ({(required ? Format(d) : "require " + Require)})";
            }
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            var r = Run_(c);
            if (interrupted)
            {
                c.Actor.StopMoving();
                if (r != null && r.Handle != 0 && c.Actor.IsSpeaking(r.Handle)) c.Actor.StopSpeaking();
            }
            if (r != null) RestoreGait(c, r, false);
        }

        // Let a line finish before a graceful pause (P2 rule).
        public override bool CanPauseNow(StepContext c)
        {
            var r = Run_(c);
            return r == null || r.Handle == 0 || !c.Actor.IsSpeaking(r.Handle);
        }

        public override void CollectRefs(StoryRefs refs)
        {
            refs.Point(PointId, this);
            if (!string.IsNullOrEmpty(ElseLine)) refs.Line(ElseLine, this);
            if (!string.IsNullOrEmpty(CatchUpLine)) refs.Line(CatchUpLine, this);
            if (!string.IsNullOrEmpty(MissingLine)) refs.Line(MissingLine, this);
            if (ChatIds != null) foreach (var id in ChatIds) refs.Line(id, this);
            refs.Read(Require, File, Line);
        }

        // ------------------------------------------------------------------ phases

        void EnterAdvance(StepContext c, LeadRun r, bool initial = false)
        {
            r.Phase = Phase.Advance;
            r.PhaseStart = c.Now;
            r.UnreachableSince = -1;
            c.Actor.Face(TargetNames.None);
            if (c.Actor is IViaGoalActor viaBody) viaBody.NextGoalIsVia = Via;   // a via point is passed, not stopped at
            c.Actor.GoToPoint(PointId);
            if (!initial && !r.ChatSuppressed && c.Now >= r.NextChat) ScheduleChat(c, r);
        }

        void EnterWait(StepContext c, LeadRun r, bool forRequire)
        {
            r.Phase = Phase.Wait;
            r.PhaseStart = c.Now;
            r.ElseSaid = false;
            r.WaitForRequire = forRequire;
            c.Actor.StopMoving();
            c.Actor.Face(TargetNames.Player);
            StoryLog.Info($"[Story] {Location} lead: waiting for the player ({(forRequire ? "require " + Require : "too far")}).");
        }

        void EnterCatchUp(StepContext c, LeadRun r)
        {
            r.Phase = Phase.CatchUp;
            r.PhaseStart = c.Now;
            r.UnreachableSince = -1;
            if (c.Actor is IGaitActor body) body.SetGait(NpcGait.Run, body.GaitSpeed);
            c.Actor.Approach(TargetNames.Player, EffectiveCatchUpStop(c.Actor));
            StoryLog.Info($"[Story] {Location} lead: running back to the player.");
        }

        void EnterArrived(StepContext c, LeadRun r)
        {
            r.Phase = Phase.Arrived;
            r.PhaseStart = c.Now;
            r.ElseSaid = false;
            c.Actor.Face(TargetNames.Player);
            StoryLog.Info($"[Story] {Location} lead: arrived at '{PointId}', waiting for the player.");
        }

        bool ShouldCatchUp(StepContext c, LeadRun r, float d, float wait)
        {
            if (c.Now - r.LastCatchUpEnd < CatchUpCooldown) return false;
            if (d > Back && !float.IsInfinity(d)) return true;
            // V0.5: never turn back while the player is within the tolerance distance (<= wait).
            if (d <= wait) { ResetWrongWay(c, r); return false; }
            if (!(c.Actor is ILeadActor nav)) return false;
            float toTarget = nav.PlayerPathDistanceTo(PointId);
            if (float.IsInfinity(toTarget) || float.IsNaN(toTarget)) return false;
            if (toTarget <= r.RefDistance)
            {
                r.RefDistance = toTarget;
                r.RefTime = c.Now;
                return false;
            }
            return toTarget > r.RefDistance + WrongWayMargin && c.Now - r.RefTime >= WrongWaySeconds;
        }

        static void ResetWrongWay(StepContext c, LeadRun r)
        {
            r.RefDistance = float.PositiveInfinity;
            r.RefTime = c.Now;
        }

        void RestoreGait(StepContext c, LeadRun r, bool keepRun)
        {
            if (!r.GaitSaved || !(c.Actor is IGaitActor body)) return;
            if (keepRun) body.SetGait(NpcGait.Run, r.SavedSpeed);
            else body.SetGait(r.SavedGait, r.SavedSpeed);
        }

        // ------------------------------------------------------------------ lines

        bool IsRouteLongEnoughForChat(StepContext c)
        {
            float minSeconds = EffectiveMinChatRouteSeconds(c.Actor);
            if (minSeconds <= 0f) return true;
            var points = CollectChainedRoutePoints(c);
            if (c.Actor is ILeadRouteEstimator est)
            {
                float sec = est.EstimateLeadSeconds(points, Run);
                if (!float.IsNaN(sec) && !float.IsInfinity(sec)) return sec >= minSeconds;
            }
            if (points.Count == 1 && c.Actor is IWaypointActor way)
            {
                float dist = way.DistanceToPoint(PointId);
                if (!float.IsNaN(dist) && !float.IsInfinity(dist))
                    return dist / DefaultWalkSpeed >= minSeconds;
            }
            return true;
        }

        List<string> CollectChainedRoutePoints(StepContext c)
        {
            var points = new List<string> { PointId };
            if (!Via || c.Runner?.Top == null) return points;
            var top = c.Runner.Top;
            var steps = top.Task?.Steps;
            if (steps == null) return points;
            for (int i = top.Index + 1; i < steps.Count; i++)
            {
                if (!(steps[i] is LeadStep next)) break;
                points.Add(next.PointId);
                if (!next.Via) break;
            }
            return points;
        }

        void ScheduleChat(StepContext c, LeadRun r)
        {
            EffectiveChatInterval(c.Actor, out float minS, out float maxS);
            double span;
            lock (Random) span = minS + Random.NextDouble() * (maxS - minS);
            r.NextChat = c.Now + span;
            if (c.Runner != null) c.Runner.LeadChatNextAt = r.NextChat;
        }

        void Chat(StepContext c, LeadRun r)
        {
            var pool = ChatPool(c);
            ScheduleChat(c, r);
            // I-A: every chat line is spoken once per task run (never again after a pause / resume or on the next leg)
            var played = c.Runner?.LeadChatPlayed;
            if (played != null) pool.RemoveAll(played.Contains);
            if (pool.Count == 0) return;
            if (pool.Count > 1 && r.LastChat != null) pool.Remove(r.LastChat);
            string id;
            lock (Random) id = pool[Random.Next(pool.Count)];
            r.LastChat = id;
            if (Say(c, r, id)) played?.Add(id);
        }

        /// <summary>Chat lines available now (explicit ids, or every line whose id starts with the prefix).</summary>
        public List<string> ChatPool(StepContext c)
        {
            var pool = new List<string>();
            if (ChatIds != null) pool.AddRange(ChatIds);
            else if (!string.IsNullOrEmpty(ChatPrefix) && c.Library != null)
                foreach (var line in c.Library.Lines.All)
                    if (line.Id.StartsWith(ChatPrefix, StringComparison.Ordinal)) pool.Add(line.Id);
            return pool;
        }

        static bool Say(StepContext c, LeadRun r, string lineId)
        {
            if (string.IsNullOrEmpty(lineId)) return false;
            if (!c.Actor.Say(lineId, out int handle)) return false;
            r.Handle = handle;
            return true;
        }

        static string Format(float d) => float.IsInfinity(d) ? "no player" : d.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        /// <summary>Current phase (debug / tests), or null when the step is not running.</summary>
        public static Phase? PhaseOf(StepContext c) => (c.State as LeadRun)?.Phase;
    }
}
