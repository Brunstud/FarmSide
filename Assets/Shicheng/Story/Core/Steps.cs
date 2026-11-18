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

    /// <summary>goto &lt;pointId&gt;</summary>
    public sealed class GotoStep : Step
    {
        public string PointId;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.GoToPoint(PointId);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c) => MoveWait.Tick(c, this, "walking to " + PointId);

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted) c.Actor.StopMoving();
        }

        public override void CollectRefs(StoryRefs refs) => refs.Point(PointId, this);
    }

    /// <summary>approach player &lt;distance&gt;</summary>
    public sealed class ApproachStep : Step
    {
        public string Target = "player";
        /// <summary>Stop distance; negative = the NPC's current talk distance (P2: shrinks with mask_crack).</summary>
        public float Distance = -1f;

        public override StepStatus Enter(StepContext c)
        {
            c.Actor.Approach(Target, Distance);
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c) =>
            MoveWait.Tick(c, this, Distance < 0
                ? $"approaching {Target} (talk distance)"
                : $"approaching {Target} ({Distance.ToString("0.##", CultureInfo.InvariantCulture)} m)");

        public override void Exit(StepContext c, bool interrupted)
        {
            if (interrupted) c.Actor.StopMoving();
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
        public static bool IsSpecial(string t) => t == Player || t == None;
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

        public override StepStatus Enter(StepContext c)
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

        public override StepStatus Tick(StepContext c) => c.Actor.IsSpeaking(c.Handle) ? StepStatus.Running : StepStatus.Done;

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

    /// <summary>wait &lt;seconds&gt;</summary>
    public sealed class WaitStep : Step
    {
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
        public float Timeout;
        public string ElseLine;
        public int MaxNudges = 2;

        protected abstract bool Satisfied(StepContext c);
        protected abstract string Describe(StepContext c);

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

            if (Timeout > 0 && c.Now - c.TimerStart >= Timeout)
            {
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

        /// <summary>Key and threshold for impatient nudges (P2): longing above it uses "&lt;else&gt;_impatient" if that line exists.</summary>
        public static string ImpatienceKey = "longing";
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

    /// <summary>wait_player &lt;distance&gt; [timeout=s] [else=lineId] [nudges=n]</summary>
    public sealed class WaitPlayerStep : NudgeWaitStep
    {
        public float Distance;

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

        public string WaitPattern => Pattern;

        public override bool WantsSignals => true;

        protected override bool Satisfied(StepContext c) => c.Flag;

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
                StoryLog.Info($"[Story] {Location} got signal '{signal}'.");
            }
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
        public string Key;
        public double Amount;

        public override StepStatus Enter(StepContext c)
        {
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
    /// clock jump &lt;hour&gt; [blendSeconds=4] | clock flow [minutesPerSecond] | clock fixed.
    /// Goes through the director's <see cref="StoryClock"/> (GameClock API only). Without a clock: warned once, skipped.
    /// </summary>
    public sealed class ClockStep : Step
    {
        public enum Kind { Jump, Flow, Fixed }

        public const float DefaultBlend = 4f;

        public Kind Mode;
        public float Hour;
        public float Blend = DefaultBlend;
        /// <summary>clock flow speed; &lt;= 0 keeps the current idle speed.</summary>
        public float MinutesPerSecond = -1f;

        public override StepStatus Enter(StepContext c)
        {
            var clock = c.Runner.Clock;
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
    }

    /// <summary>
    /// wait_hour &lt;hour&gt; [timeout=s]: wait until the game clock reaches the hour, always moving forward
    /// (at 23:00, "wait_hour 6" waits for 06:00 tomorrow; at the exact hour it finishes at once).
    /// Without a clock: warned once, skipped.
    /// </summary>
    public sealed class WaitHourStep : Step
    {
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
