using System.Globalization;

namespace FarmSide.Story.Steps
{
    // ====================================================================== movement

    /// <summary>Shared tick for steps that wait on <see cref="INpcActor.MoveStatus"/>.</summary>
    static class MoveWait
    {
        public static StepStatus Tick(StepContext c, Step step, string what)
        {
            var status = c.Actor.MoveStatus;
            if (status == MoveStatus.Arrived) return StepStatus.Done;

            if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
            {
                if (c.TimerStart < 0) c.TimerStart = c.Now;
                double waited = c.Now - c.TimerStart;
                float limit = c.Runner.UnreachableTimeout;
                c.WaitReason = $"{what}: unreachable ({waited:0.0}/{limit:0} s)";
                if (waited >= limit)
                {
                    StoryLog.Warn($"[Story] {step.Location} '{step.Source}': target not reachable for {limit:0} s, skipping the step.");
                    c.Actor.StopMoving();
                    return StepStatus.Done;
                }
                return StepStatus.Running;
            }

            c.TimerStart = -1;
            c.WaitReason = what;
            return StepStatus.Running;
        }
    }

    /// <summary>
    /// P0: "run" option of goto / approach: run for this step only, then restore the gait she had before
    /// (also when the step is interrupted). Bodies without <see cref="IGaitActor"/> walk (warned once).
    /// </summary>
    static class StepGait
    {
        public sealed class Saved
        {
            public NpcGait Gait;
            public float Speed;
        }

        static bool warned;

        public static Saved Save(INpcActor actor, bool run, string location)
        {
            if (!run) return null;
            if (!(actor is IGaitActor body))
            {
                if (!warned) StoryLog.Warn($"[Story] {location} 'run': this NPC body cannot run (no IGaitActor); walking.");
                warned = true;
                return null;
            }
            var saved = new Saved { Gait = body.Gait, Speed = body.GaitSpeed };
            body.SetGait(NpcGait.Run, body.GaitSpeed);
            return saved;
        }

        public static void Restore(INpcActor actor, Saved saved)
        {
            if (saved == null || !(actor is IGaitActor body)) return;
            body.SetGait(saved.Gait, saved.Speed);
        }

        public static void Begin(StepContext c, bool run, string location)
        {
            var saved = Save(c.Actor, run, location);
            if (saved != null) c.State = saved;
        }

        public static void End(StepContext c)
        {
            if (!(c.State is Saved saved)) return;
            c.State = null;
            Restore(c.Actor, saved);
        }
    }

    /// <summary>goto &lt;pointId&gt; [run] [on_see=&lt;taskId&gt;]</summary>
    public sealed class GotoStep : Step, IWalkStep
    {
        public string PointId;
        /// <summary>P0: run to the point (gait restored afterwards).</summary>
        public bool Run;
        /// <summary>
        /// P1-b: while walking, the moment she sees the player (vision cone, see <see cref="SightWatch"/>) she stops and
        /// calls this task; the goto ends there (the script continues after it when the task returns). Null = off.
        /// </summary>
        public string OnSee;
        /// <summary>R2-P1: "optional" — skip the walk (she stays where she is) when the point is not placed yet
        /// (<see cref="IPointQuery"/>; bodies without it always walk).</summary>
        public bool Optional;
        /// <summary>P0-02: system key (read-only, not saved): the last goto was skipped because the point was missing or unreachable,
        /// so a script can skip the performance that belongs to that place (e.g. feeding the sheep) instead of doing it where she stands.</summary>
        public const string FailedKey = "goto.failed";

        sealed class GotoRun
        {
            public StepGait.Saved Gait;
            public bool LeadMode;
            public bool LeadWaiting;
        }

        public bool IsWalkingNow(StepContext c) => c?.State is GotoRun;
        public string WalkFollowLine => null;

        public void OnWalkClick(StepContext c)
        {
            if (c?.State is GotoRun r) r.LeadMode = true;
        }

        public static bool IsLeadMode(StepContext c) => c?.State is GotoRun r && r.LeadMode;
        public static bool IsLeadWaiting(StepContext c) => c?.State is GotoRun r && r.LeadWaiting;

        public override StepStatus Enter(StepContext c)
        {
            c.Board.SetSystem(FailedKey, StoryValue.From(false));
            if (Optional && c.Actor is IPointQuery points && !points.IsPointPlaced(PointId))
            {
                StoryLog.Info($"[Story] {Location} goto {PointId} optional: the point is not placed yet; she stays where she is.");
                return StepStatus.Done;
            }
            var run = new GotoRun { Gait = StepGait.Save(c.Actor, Run, Location) };
            c.State = run;
            if (SightWatch.Fire(c, this, OnSee)) return StepStatus.Done;
            c.Actor.GoToPoint(PointId);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            if (SightWatch.Fire(c, this, OnSee)) return StepStatus.Done;
            if (c.State is GotoRun run && run.LeadMode)
            {
                if (WalkAsLead.TickWait(c, ref run.LeadWaiting, () => c.Actor.GoToPoint(PointId)))
                {
                    c.TimerStart = -1;
                    c.WaitReason = $"walking to {PointId} (waiting for player)";
                    return StepStatus.Running;
                }
            }
            var st = MoveWait.Tick(c, this, (Run ? "running to " : "walking to ") + PointId + (OnSee != null ? " (watching for the player)" : ""));
            if (st == StepStatus.Done && c.Actor.MoveStatus != MoveStatus.Arrived) c.Board.SetSystem(FailedKey, StoryValue.From(true));
            return st;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted) c.Actor.StopMoving();
            if (c.State is GotoRun run)
            {
                if (run.LeadWaiting) c.Actor.Face(TargetNames.None);
                StepGait.Restore(c.Actor, run.Gait);
                c.State = null;
            }
        }

        public override void CollectRefs(StoryRefs refs)
        {
            refs.Point(PointId, this);
            if (OnSee != null) refs.Call(OnSee, this);
        }
    }

    /// <summary>approach player [distance] [run] [on_see=&lt;taskId&gt;]</summary>
    public sealed class ApproachStep : Step, IWalkStep
    {
        public bool IsWalkingNow(StepContext c) => true;
        public void OnWalkClick(StepContext c) { }
        public string WalkFollowLine => null;
        public string Target = "player";
        /// <summary>Stop distance; negative = the NPC's current talk distance (NpcStatsConfig.talkDistance; P2 will shrink it by control tier).</summary>
        public float Distance = -1f;
        /// <summary>P0: run (gait restored afterwards).</summary>
        public bool Run;
        /// <summary>P1-b: same as <see cref="GotoStep.OnSee"/> (she goes looking for the player and reacts when she sees them).</summary>
        public string OnSee;

        public override StepStatus Enter(StepContext c)
        {
            StepGait.Begin(c, Run, Location);
            if (SightWatch.Fire(c, this, OnSee)) return StepStatus.Done;
            c.Actor.Approach(Target, Distance);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            if (SightWatch.Fire(c, this, OnSee)) return StepStatus.Done;
            return MoveWait.Tick(c, this, Distance < 0
                ? $"approaching {Target} (talk distance)"
                : $"approaching {Target} ({Distance.ToString("0.##", CultureInfo.InvariantCulture)} m)");
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted) c.Actor.StopMoving();
            StepGait.End(c);
        }

        public override void CollectRefs(StoryRefs refs)
        {
            if (OnSee != null) refs.Call(OnSee, this);
        }
    }

    /// <summary>P0: gait run|walk [speed] — sets the gait until changed (speed = run playback multiplier 0.8–1.25).</summary>
    public sealed class GaitStep : Step
    {
        public NpcGait Gait;
        /// <summary>Run multiplier; &lt;= 0 keeps the current one.</summary>
        public float Speed = -1f;

        static bool warned;

        public override StepStatus Enter(StepContext c)
        {
            if (c.Actor is IGaitActor body) body.SetGait(Gait, Speed);
            else
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} gait: this NPC body has no gait control (no IGaitActor); ignored.");
                warned = true;
            }
            return StepStatus.Done;
        }
    }

    /// <summary>face player | none | &lt;pointId&gt;</summary>
    public sealed class FaceStep : Step
    {
        public string Target;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.Face(Target);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs)
        {
            if (!TargetNames.IsSpecial(Target)) refs.Point(Target, this);
        }
    }

    /// <summary>look player | none | &lt;pointId&gt;</summary>
    public sealed class LookStep : Step
    {
        public string Target;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.Look(Target);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs)
        {
            if (!TargetNames.IsSpecial(Target)) refs.Point(Target, this);
        }
    }

    public static class TargetNames
    {
        public const string Player = "player";
        public const string None = "none";
        /// <summary>S5: "look obj:Sheep_Clover" = a scene object by name (no NPCPoint); ignored when the object is not there.</summary>
        public const string ObjectPrefix = "obj:";
        public static bool IsSpecial(string t) => t == Player || t == None || t.StartsWith(ObjectPrefix, System.StringComparison.Ordinal);
    }

    // ====================================================================== speech / waiting

    /// <summary>say &lt;lineId&gt; [nowait]; P3a: say &lt;lineId&gt; "text" [nowait] (inline) and say "text" [nowait] (draft).</summary>
    public sealed class SayStep : Step
    {
        public string LineId;
        public bool NoWait;
        /// <summary>P3a: text defined in the script (merged into the line table by StoryLibrary), or null.</summary>
        public string InlineText;
        /// <summary>P3a: written without an id; LineId is generated (draft_&lt;file&gt;_&lt;task&gt;_&lt;n&gt;).</summary>
        public bool Draft;
        /// <summary>P0: tone="..." of an inline line (Fish Audio S2 prompt; stored in the line table), or null.</summary>
        public string Tone;

        public override StepStatus Enter(StepContext c)
        {
            // U-D: the Day 1 stargazing climax keeps every NPC line quiet around its first beat: the line is HELD (not cut, not skipped)
            // and starts when the gate opens (or after DialogueGate.MaxHoldSeconds, so a stuck gate never hangs the story).
            if (DialogueGate.Closed)
            {
                c.Flag = true;
                c.TimerStart = c.Now;
                c.WaitReason = $"held ({DialogueGate.Reason}) {LineId}";
                return StepStatus.Running;
            }
            return Begin(c);
        }

        StepStatus Begin(StepContext c)
        {
            if (!c.Actor.Say(LineId, out int handle))
            {
                StoryLog.Warn($"[Story] {Location} could not say '{LineId}', continuing.");
                return StepStatus.Done;
            }
            c.Handle = handle;
            if (NoWait) return StepStatus.Done;
            c.WaitReason = "speaking " + LineId;
            return StepStatus.Running;
        }

        public override StepStatus Tick(StepContext c)
        {
            if (c.Flag)   // held by the dialogue gate
            {
                if (DialogueGate.Closed && c.Now - c.TimerStart < DialogueGate.MaxHoldSeconds) return StepStatus.Running;
                c.Flag = false;
                return Begin(c);
            }
            return c.Actor.IsSpeaking(c.Handle) ? StepStatus.Running : StepStatus.Done;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted && !NoWait && c.Handle != 0 && c.Actor.IsSpeaking(c.Handle)) c.Actor.StopSpeaking();
        }

        // Let the line finish before a graceful pause (P2).
        public override bool CanPauseNow(StepContext c) => NoWait || c.Handle == 0 || !c.Actor.IsSpeaking(c.Handle);

        // P3a: a line said again after a resume keeps the paused-signal buffer for the following wait.
        public override bool KeepsSignalBuffer => true;

        public override void CollectRefs(StoryRefs refs) => refs.Line(LineId, this);
    }

    /// <summary>
    /// P0: think &lt;lineId&gt; ["text"] [nowait] — the player's inner voice (pale blue caption in front of the player,
    /// not voiced). Waits until the caption has been shown unless nowait. Bodies without <see cref="IInnerVoice"/>
    /// only log the line.
    /// </summary>
    public sealed class ThinkStep : Step
    {
        public override bool UsesBody => false;

        public string LineId;
        public bool NoWait;
        public string InlineText;
        public bool Draft;

        static bool warned;

        public override StepStatus Enter(StepContext c)
        {
            if (!(c.Actor is IInnerVoice voice))
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} think: this NPC body cannot show the player's inner voice (no IInnerVoice); logging it.");
                warned = true;
                string text = c.Library != null && c.Library.Lines.TryGet(LineId, out var line) ? line.Text : LineId;
                StoryLog.Info($"[Story]   think {LineId}: {text}");
                return StepStatus.Done;
            }
            if (!voice.Think(LineId, out int handle))
            {
                StoryLog.Warn($"[Story] {Location} could not think '{LineId}', continuing.");
                return StepStatus.Done;
            }
            c.Handle = handle;
            if (NoWait) return StepStatus.Done;
            c.WaitReason = "thinking " + LineId;
            return StepStatus.Running;
        }

        public override StepStatus Tick(StepContext c) =>
            c.Actor is IInnerVoice voice && voice.IsThinking(c.Handle) ? StepStatus.Running : StepStatus.Done;

        // The caption is the player's, not her body: a pause may cut in at once (the caption simply falls on its own).
        public override bool KeepsSignalBuffer => true;

        public override void CollectRefs(StoryRefs refs) => refs.Line(LineId, this);
    }

    /// <summary>wait &lt;seconds&gt;</summary>
    public sealed class WaitStep : Step
    {
        public override bool UsesBody => false;

        public float Seconds;

        public override StepStatus Enter(StepContext c) => Seconds <= 0 ? StepStatus.Done : Tick(c);

        public override StepStatus Tick(StepContext c)
        {
            double left = Seconds - (c.Now - c.StartTime);
            c.WaitReason = $"wait {left:0.0} s";
            return left <= 0 ? StepStatus.Done : StepStatus.Running;
        }
    }

    /// <summary>
    /// Base of wait_player / wait_signal with timeout=, else= and nudges=.
    /// On timeout: with an else line, say it and start waiting again (the timer restarts after the line ends);
    /// after <see cref="MaxNudges"/> nudges the next timeout continues the task. Without an else line the first
    /// timeout continues. timeout=0 (default) waits forever.
    /// </summary>
    public abstract class NudgeWaitStep : Step
    {
        /// <summary>P1-b: a wait needs her body only to say its nudge line.</summary>
        public override bool UsesBody => !string.IsNullOrEmpty(ElseLine);

        public float Timeout;
        public string ElseLine;
        public int MaxNudges = 2;

        protected abstract bool Satisfied(StepContext c);
        protected abstract string Describe(StepContext c);
        /// <summary>B2: after the last nudge keep waiting instead of continuing (receive ... must).</summary>
        protected virtual bool KeepWaitingAfterNudges => false;

        /// <summary>V0.5 Part 2: the wait answers a click on Kuri with its nudge line (teach / wait_signal / wait_until). Not wait_gaze / wait_player / receive.</summary>
        protected virtual bool AnswersClicks => false;

        public override StepStatus Enter(StepContext c)
        {
            c.TimerStart = c.Now;
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            if (Satisfied(c)) return StepStatus.Done;

            if (c.Handle != 0)
            {
                // A nudge line is playing: the timer restarts when it ends.
                if (c.Actor.IsSpeaking(c.Handle))
                {
                    c.WaitReason = $"{Describe(c)} (nudge {c.Counter}/{MaxNudges} speaking)";
                    return StepStatus.Running;
                }
                c.Handle = 0;
                c.TimerStart = c.Now;
            }

            // V0.5 Part 2: a click on Kuri while this wait runs = its nudge line now (the hint of the current task). Not a timed nudge.
            if (AnswersClicks && !string.IsNullOrEmpty(ElseLine))
            {
                string hint = PickElseLine(c);
                ClickHints.MarkReady(hint);
                if (ClickHints.TryTake())
                {
                    StoryLog.Info($"[Story] {Location} clicked: hint {hint}");
                    if (c.Actor.Say(hint, out int hintHandle)) { c.Handle = hintHandle; return StepStatus.Running; }
                }
            }

            if (Timeout > 0 && c.Now - c.TimerStart >= Timeout)
            {
                if ((string.IsNullOrEmpty(ElseLine) || c.Counter >= MaxNudges) && KeepWaitingAfterNudges)
                {
                    // B2 "must": the nudges are used up, keep waiting quietly.
                    c.WaitReason = $"{Describe(c)} (nudges {c.Counter}/{MaxNudges} used, waiting)";
                    return StepStatus.Running;
                }
                if (string.IsNullOrEmpty(ElseLine) || c.Counter >= MaxNudges)
                {
                    StoryLog.Info($"[Story] {Location} timeout after {Timeout:0.#} s ({c.Counter} nudges), continuing.");
                    return StepStatus.Done;
                }
                c.Counter++;
                string line = PickElseLine(c);
                StoryLog.Info($"[Story] {Location} timeout, nudge {c.Counter}/{MaxNudges}: {line}");
                if (c.Actor.Say(line, out int handle)) c.Handle = handle;
                else c.TimerStart = c.Now;
            }

            c.WaitReason = Timeout > 0
                ? $"{Describe(c)} ({c.Now - c.TimerStart:0.0}/{Timeout:0.#} s, nudges {c.Counter}/{MaxNudges})"
                : Describe(c);
            return StepStatus.Running;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted && c.Handle != 0 && c.Actor.IsSpeaking(c.Handle)) c.Actor.StopSpeaking();
        }

        // Let a nudge line finish before a graceful pause (P2).
        public override bool CanPauseNow(StepContext c) => c.Handle == 0 || !c.Actor.IsSpeaking(c.Handle);

        /// <summary>Key and threshold for impatient nudges (P2; P1: longing was replaced by anxiety): above it uses "&lt;else&gt;_impatient" if that line exists.</summary>
        public static string ImpatienceKey = "anxiety";
        public static float ImpatienceThreshold = 70f;
        public const string ImpatientSuffix = "_impatient";

        string PickElseLine(StepContext c)
        {
            if (c.Board == null || c.Library == null || c.Board.GetFloat(ImpatienceKey) <= ImpatienceThreshold) return ElseLine;
            string impatient = ElseLine + ImpatientSuffix;
            return c.Library.Lines.Contains(impatient) ? impatient : ElseLine;
        }

        public override void CollectRefs(StoryRefs refs)
        {
            if (!string.IsNullOrEmpty(ElseLine)) refs.Line(ElseLine, this);
        }
    }

    /// <summary>wait_player &lt;distance&gt; [timeout=s] [else=lineId] [nudges=n] [must]</summary>
    public sealed class WaitPlayerStep : NudgeWaitStep
    {
        public float Distance;
        /// <summary>S5: after the nudges keep waiting quietly (the stargazing music may only start with the player there).</summary>
        public bool Must;

        protected override bool KeepWaitingAfterNudges => Must;
        protected override bool AnswersClicks => true;

        protected override bool Satisfied(StepContext c) => c.Actor.PlayerDistance <= Distance;

        protected override string Describe(StepContext c)
        {
            float d = c.Actor.PlayerDistance;
            string dist = float.IsInfinity(d) ? "no player" : d.ToString("0.0", CultureInfo.InvariantCulture) + " m";
            return $"wait player within {Distance:0.#} m (now {dist})";
        }
    }

    /// <summary>P3a: a step that waits for a signal pattern (debug F11 raises a matching signal; Integration Check lists it).</summary>
    public interface ISignalWait
    {
        string WaitPattern { get; }
    }

    /// <summary>
    /// wait_signal &lt;pattern&gt; [timeout=s] [else=lineId] [nudges=n]. Only signals raised after the step starts count
    /// (P3a: plus signals buffered while the task was paused, delivered on resume).
    /// </summary>
    public sealed class WaitSignalStep : NudgeWaitStep, ISignalWait
    {
        public string Pattern;
        /// <summary>
        /// G: "wait_signal ... seen" — a matching signal recorded before this step (seen.*) also counts, checked when the
        /// step starts. For beats the player may finish before she asks (chores have no day lock).
        /// </summary>
        public bool AcceptSeen;

        public string WaitPattern => Pattern;

        public override bool WantsSignals => true;

        protected override bool AnswersClicks => true;

        protected override bool Satisfied(StepContext c) => c.Flag;

        public override StepStatus Enter(StepContext c)
        {
            if (AcceptSeen && !c.Flag && SignalMemory.AnySeen(c.Board, Pattern, out string matched))
            {
                c.Flag = true;
                c.Board?.SetSystem(SignalMemory.WaitMatchedKey, StoryValue.From(matched));
                StoryLog.Info($"[Story] {Location} '{matched}' already happened: the wait passes at once.");
            }
            return base.Enter(c);
        }

        public override void CollectRefs(StoryRefs refs)
        {
            base.CollectRefs(refs);
            refs.WaitSignal(Pattern, this);
        }

        protected override string Describe(StepContext c) => "wait signal " + Pattern;

        public override void OnSignal(StepContext c, string signal)
        {
            if (!c.Flag && SignalPattern.Match(Pattern, signal))
            {
                c.Flag = true;
                // P0: which signal finished the wait (useful for "a|b").
                c.Board?.SetSystem(SignalMemory.WaitMatchedKey, StoryValue.From(signal));
                StoryLog.Info($"[Story] {Location} got signal '{signal}'.");
            }
        }
    }

    /// <summary>
    /// P0: wait_until &lt;condition&gt; [timeout=s] [else=lineId] [nudges=n] — waits until the condition holds
    /// (checked every tick; e.g. seen.* / held.* keys written by the Director). Same timeout / else / nudges rules as wait_signal.
    /// </summary>
    public sealed class WaitUntilStep : NudgeWaitStep
    {
        public Condition Condition;

        protected override bool AnswersClicks => true;

        protected override bool Satisfied(StepContext c) => Condition == null || Condition.Evaluate(c.Board);


        protected override string Describe(StepContext c) => "wait until " + Condition;

        public override void CollectRefs(StoryRefs refs)
        {
            base.CollectRefs(refs);
            refs.Read(Condition, File, Line);
        }
    }

    // ====================================================================== body actions

    /// <summary>anim &lt;tag&gt;</summary>
    public sealed class AnimStep : Step
    {
        public string Tag;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.PlayAction(Tag);
            return StepStatus.Done;
        }
    }

    /// <summary>act &lt;name&gt; &lt;seconds&gt; — activity placeholder (overhead label), finished after the duration.</summary>
    public sealed class ActStep : Step
    {
        public string Activity;
        public float Seconds;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.BeginActivity(Activity, Seconds);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            double left = Seconds - (c.Now - c.StartTime);
            c.WaitReason = $"act {Activity} {left:0.0} s";
            return left <= 0 ? StepStatus.Done : StepStatus.Running;
        }

        public override void Exit(StepContext c, bool interrupted) => c.Actor.EndActivity();
    }

    /// <summary>
    /// P2 routine step (built from schedule.csv, not written in scripts): show the activity label and keep doing the
    /// activity until the director replaces the routine task (next schedule slot, need, ...).
    /// </summary>
    public sealed class HoldActivityStep : Step
    {
        public string Activity;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.BeginActivity(Activity, 0f);
            c.WaitReason = "doing " + Activity;
            return StepStatus.Running;
        }

        public override StepStatus Tick(StepContext c) => StepStatus.Running;

        public override void Exit(StepContext c, bool interrupted) => c.Actor.EndActivity();
    }

    /// <summary>follow on | off</summary>
    public sealed class FollowStep : Step
    {
        public bool On;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.SetFollow(On);
            return StepStatus.Done;
        }
    }

    // ====================================================================== state / signals

    /// <summary>set &lt;key&gt; &lt;value&gt;</summary>
    public sealed class SetStep : Step
    {
        public override bool UsesBody => false;

        public string Key;
        public StoryValue Value;

        public override StepStatus Enter(StepContext c)
        {
            c.Board.Set(Key, Value);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.Write(Key, this);
    }

    /// <summary>add &lt;key&gt; &lt;number&gt;</summary>
    public sealed class AddStep : Step
    {
        public override bool UsesBody => false;

        public string Key;
        public double Amount;

        public override StepStatus Enter(StepContext c)
        {
            c.Board.Add(Key, Amount);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.Write(Key, this);
    }

    /// <summary>emit &lt;signal&gt;; also used for "unlock x" (emits unlock:x) and "hint text" (emits hint:text).</summary>
    public sealed class EmitStep : Step
    {
        public override bool UsesBody => false;

        public string Signal;
        /// <summary>Extra log line (hint text).</summary>
        public string LogMessage;

        public override StepStatus Enter(StepContext c)
        {
            if (!string.IsNullOrEmpty(LogMessage)) StoryLog.Info(LogMessage);
            c.Runner.Emit(Signal);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.EmitSignal(Signal, this);
    }

    /// <summary>
    /// P3a: reward &lt;key&gt; &lt;number&gt; — like add, but the change is listed under "recent rewards" in the debug panel.
    /// </summary>
    public sealed class RewardStep : Step
    {
        public override bool UsesBody => false;

        public string Key;
        public double Amount;
        internal string OnceToken(StoryTask task) => "stage-reward|" + task.Id + "|" + task.Steps.IndexOf(this);

        public override StepStatus Enter(StepContext c)
        {
            var task = c.Runner.Task;
            if (task != null && task.Once && task.Priority == TaskPriority.Story && task.Steps.Contains(this) &&
                c.Runner.Owner != null && !c.Runner.Owner.AcceptStageReward(task,this)) return StepStatus.Done;
            c.Board.Add(Key, Amount);
            var rewards = c.Runner.Rewards;
            if (rewards != null)
                rewards.Record("script:" + (c.Runner.Task != null ? c.Runner.Task.Id : "?"), Key, Amount, c.Now);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.Write(Key, this);
    }

    // ====================================================================== P3a: game clock

    /// <summary>
    /// clock jump &lt;hour&gt; [blendSeconds=4] | clock flow [minutesPerSecond] [until=&lt;hour&gt;] | clock fixed.
    /// Goes through the director's <see cref="StoryClock"/> (GameClock API only). Without a clock: warned once, skipped.
    /// R1: a jump to an hour the clock has just passed (up to 2 h behind) is skipped instead of wrapping a day.
    /// R1: "clock flow ... until=&lt;hour&gt;" opens a <see cref="ClockWindow"/> on this run: inside a story task the clock
    /// flows (although the task freezes time) until that hour, then stops there; "clock fixed" closes it. Without
    /// until= flow / fixed only change the idle mode (applied once no time=frozen task runs).
    /// </summary>
    public sealed class ClockStep : Step
    {
        public override bool UsesBody => false;

        public enum Kind { Jump, Flow, Fixed }

        public const float DefaultBlend = 4f;

        public Kind Mode;
        public float Hour;
        public float Blend = DefaultBlend;
        /// <summary>clock flow speed; &lt;= 0 keeps the current idle speed.</summary>
        public float MinutesPerSecond = -1f;
        /// <summary>R1: clock flow until=&lt;hour&gt; (a flow window inside this task), or null.</summary>
        public float? Until;

        public override StepStatus Enter(StepContext c)
        {
            var clock = c.Runner.Clock;
            // R1: windows live on the runner, so they work (in real seconds) even without a story clock.
            if (Mode == Kind.Flow && Until.HasValue) { OpenWindow(c, clock); return StepStatus.Done; }
            if (Mode == Kind.Fixed) CloseWindow(c);
            if (clock == null)
            {
                StoryClock.WarnNoClockOnce(Source);
                return StepStatus.Done;
            }
            switch (Mode)
            {
                case Kind.Jump: clock.Jump(Hour, Blend); break;
                case Kind.Flow: clock.SetIdleMode(IdleClockMode.Flow, MinutesPerSecond > 0 ? MinutesPerSecond : (float?)null); break;
                default: clock.SetIdleMode(IdleClockMode.Fixed); break;
            }
            return StepStatus.Done;
        }

        void OpenWindow(StepContext c, StoryClock clock)
        {
            CloseWindow(c);
            var w = new ClockWindow
            {
                Id = c.Runner.Task != null ? c.Runner.Task.Id : "clock",
                // D3-A: no speed given = the game's one flow speed (NpcStatsConfig freeClockMinPerSec).
                MinutesPerSecond = MinutesPerSecond > 0 ? MinutesPerSecond : StoryClock.FlowMinutesPerSecond,
                UntilHour = Until.Value,
            };
            if (clock != null && clock.Available)
            {
                float ahead = StoryClock.Forward(clock.Hour, Until.Value);
                w.Total = ahead >= StoryClock.BehindLimit ? 0 : ahead;
            }
            else
            {
                if (clock == null) StoryClock.WarnNoClockOnce(Source);
                else clock.CheckAvailable(Source);
                w.Total = 0;   // no clock: nothing to flow
            }
            w.Advance(c.Now, clock);
            c.Runner.ClockWindow = w;
            StoryLog.Info($"[Story] {Location} clock flows {w.MinutesPerSecond:0.##} min/s until {StoryClock.Format(Until.Value)} ({w.Total:0.##} h).");
        }

        static void CloseWindow(StepContext c)
        {
            var w = c.Runner.ClockWindow;
            if (w == null) return;
            w.Closed = true;
            c.Runner.ClockWindow = null;
            StoryLog.Info($"[Story] clock: flow window '{w.Id}' closed (clock fixed).");
        }
    }

    /// <summary>
    /// wait_hour &lt;hour&gt; [timeout=s]: wait until the game clock reaches the hour, always moving forward
    /// (at 23:00, "wait_hour 6" waits for 06:00 tomorrow; at the exact hour it finishes at once).
    /// Without a clock: warned once, skipped.
    /// </summary>
    public sealed class WaitHourStep : Step
    {
        public override bool UsesBody => false;

        public float Hour;
        public float Timeout;

        // ValueA = last seen hour, ValueB = game hours to go at Enter; Counter unused; progress kept in TimerStart.
        public override StepStatus Enter(StepContext c)
        {
            var clock = c.Runner.Clock;
            if (clock == null || !clock.Available)
            {
                if (clock == null) StoryClock.WarnNoClockOnce(Source);
                else clock.CheckAvailable(Source);
                return StepStatus.Done;
            }
            c.ValueA = clock.Hour;
            c.ValueB = StoryClock.Forward(clock.Hour, Hour);
            c.TimerStart = 0;   // game hours passed since Enter
            if (c.ValueB < 1e-4) return StepStatus.Done;
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            var clock = c.Runner.Clock;
            if (clock == null || !clock.Available) return StepStatus.Done;
            float h = clock.Hour;
            c.TimerStart += StoryClock.Forward((float)c.ValueA, h);
            c.ValueA = h;
            if (c.TimerStart >= c.ValueB - 1e-4) return StepStatus.Done;

            if (Timeout > 0 && c.Now - c.StartTime >= Timeout)
            {
                StoryLog.Info($"[Story] {Location} wait_hour {Hour:0.##}: timeout after {Timeout:0.#} s, continuing.");
                return StepStatus.Done;
            }
            c.WaitReason = $"wait hour {StoryClock.Format(Hour)} (now {StoryClock.Format(h)}, {c.ValueB - c.TimerStart:0.0} h left" +
                           (Timeout > 0 ? $", timeout {c.Now - c.StartTime:0}/{Timeout:0} s)" : ")");
            return StepStatus.Running;
        }
    }

    // ====================================================================== control flow

    /// <summary>if &lt;condition&gt;: jumps to ElseIndex when false.</summary>
    public sealed class IfStep : Step
    {
        public override bool UsesBody => false;

        public Condition Condition;
        public int ElseIndex = -1;

        public override StepStatus Enter(StepContext c)
        {
            bool ok = Condition.Evaluate(c.Board);
            StoryLog.Info($"[Story]   if {Condition} -> {(ok ? "true" : "false")}");
            if (!ok) c.JumpTo = ElseIndex;
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.Read(Condition, File, Line);
    }

    /// <summary>Unconditional jump (end of a then-branch, over the else-branch).</summary>
    public sealed class JumpStep : Step
    {
        public override bool UsesBody => false;

        public int Target = -1;

        public override bool IsControlFlow => true;

        public override StepStatus Enter(StepContext c)
        {
            c.JumpTo = Target;
            return StepStatus.Done;
        }
    }

    /// <summary>call &lt;taskId&gt;: runs another task's steps (ignoring its when / once), then returns.</summary>
    public sealed class CallStep : Step
    {
        public override bool UsesBody => false;

        public string TaskId;

        public override StepStatus Enter(StepContext c)
        {
            var task = c.Library != null ? c.Library.Find(TaskId) : null;
            if (task == null) StoryLog.Warn($"[Story] {Location} call: task '{TaskId}' not found, skipping.");
            else c.CallTask = task;
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.Call(TaskId, this);
    }
}
