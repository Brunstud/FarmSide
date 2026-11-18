using System;
using System.Collections.Generic;

namespace FarmSide.Story.Steps
{
    /// <summary>P3b: blackboard keys of a lesson (declared automatically with "var" defaults by the parser).</summary>
    public static class LessonKeys
    {
        public static string Done(string id) => "lesson." + id + ".done";
        public static string Hints(string id) => "lesson." + id + ".hints";
        public static string Wrong(string id) => "lesson." + id + ".wrong";
        public static string Seconds(string id) => "lesson." + id + ".seconds";
        public static string Helped(string id) => "lesson." + id + ".helped";
    }

    /// <summary>P3b: "on_wrong &lt;pattern&gt; say=&lt;lineId&gt;": a mistake during expect. She corrects gently and keeps waiting.</summary>
    public sealed class WrongRule
    {
        public string Pattern;
        public string LineId;
        public int Line;
    }

    /// <summary>First step of a compiled lesson: resets the lesson's keys (hints, wrong, seconds, helped, done).</summary>
    public sealed class LessonBeginStep : Step
    {
        public string LessonId;

        public override StepStatus Enter(StepContext c)
        {
            c.Board.Set(LessonKeys.Hints(LessonId), 0);
            c.Board.Set(LessonKeys.Wrong(LessonId), 0);
            c.Board.Set(LessonKeys.Seconds(LessonId), StoryValue.From(0.0));
            c.Board.Set(LessonKeys.Helped(LessonId), false);
            c.Board.Set(LessonKeys.Done(LessonId), false);
            return StepStatus.Done;
        }
    }

    /// <summary>Last step of a compiled lesson: lesson.&lt;id&gt;.done = true and emit lesson_done:&lt;id&gt; (rewards.csv).</summary>
    public sealed class LessonDoneStep : Step
    {
        public string LessonId;

        public override StepStatus Enter(StepContext c)
        {
            c.Board.Set(LessonKeys.Done(LessonId), true);
            c.Runner.Emit("lesson_done:" + LessonId);
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.EmitSignal("lesson_done:" + LessonId, this);
    }

    /// <summary>
    /// P3b: the waiting part of a lesson.
    ///   expect &lt;signal&gt; [timeout=30] [hint=lineId] [max_hints=3]
    /// Success (the expected signal) is checked before the on_wrong rules. A wrong signal makes her say its line and
    /// keep waiting (never a failure). Every <c>timeout</c> seconds without success she says the hint line, up to
    /// <c>max_hints</c> times; when the hints are used up and the time runs out once more, lesson.&lt;id&gt;.helped becomes
    /// true and the step ends (the lesson's fail_soft branch then helps and the story goes on, never stuck).
    /// stay_near: while waiting she walks to the player when the walking distance exceeds the range, without
    /// restarting anything. Counters live in the blackboard (lesson.&lt;id&gt;.hints / .wrong / .seconds), so an interruption
    /// and resume keeps the progress; only the hint timer restarts.
    /// </summary>
    public sealed class LessonExpectStep : Step, ISignalWait
    {
        public const float DefaultTimeout = 30f;
        /// <summary>The player must be this much farther than the stay_near range before she walks over (avoids jitter).</summary>
        public const float FollowMargin = 0.25f;

        public string LessonId;
        public string Pattern;
        public float Timeout = DefaultTimeout;
        public string HintLine;
        public int MaxHints = 3;
        /// <summary>stay_near range in metres (walking distance); &lt;= 0 = off.</summary>
        public float StayNear = -1f;
        public readonly List<WrongRule> Wrongs = new List<WrongRule>();

        public string WaitPattern => Pattern;
        public override bool WantsSignals => true;

        sealed class Run
        {
            public readonly Queue<WrongRule> Pending = new Queue<WrongRule>();
            public double Timer;
            public bool Following;
            public double NextFollow;
        }

        public override StepStatus Enter(StepContext c)
        {
            c.State = new Run { Timer = c.Now };
            c.Actor.Face("player");
            c.Actor.Look("player");
            return Tick(c);
        }

        public override StepStatus Tick(StepContext c)
        {
            var run = (Run)c.State;
            if (c.Flag) return StepStatus.Done;

            UpdateStayNear(c, run);

            if (c.Handle != 0)
            {
                // A hint / correction is playing: the timer restarts when it ends.
                if (c.Actor.IsSpeaking(c.Handle))
                {
                    c.WaitReason = Describe(c, run) + " · speaking";
                    return StepStatus.Running;
                }
                c.Handle = 0;
                run.Timer = c.Now;
            }

            if (run.Pending.Count > 0)
            {
                var wrong = run.Pending.Dequeue();
                int n = c.Board.GetInt(LessonKeys.Wrong(LessonId)) + 1;
                c.Board.Set(LessonKeys.Wrong(LessonId), n);
                StoryLog.Info($"[Story] {Location} wrong #{n} ({wrong.Pattern}), correcting with {wrong.LineId}");
                if (c.Actor.Say(wrong.LineId, out int handle)) c.Handle = handle;
                else run.Timer = c.Now;
                c.WaitReason = Describe(c, run);
                return StepStatus.Running;
            }

            if (Timeout > 0 && c.Now - run.Timer >= Timeout)
            {
                int hints = c.Board.GetInt(LessonKeys.Hints(LessonId));
                if (hints < EffectiveMaxHints)
                {
                    c.Board.Set(LessonKeys.Hints(LessonId), hints + 1);
                    StoryLog.Info($"[Story] {Location} hint {hints + 1}/{EffectiveMaxHints}: {HintLine}");
                    if (c.Actor.Say(HintLine, out int handle)) c.Handle = handle;
                    else run.Timer = c.Now;
                    c.WaitReason = Describe(c, run);
                    return StepStatus.Running;
                }

                c.Board.Set(LessonKeys.Helped(LessonId), true);
                StoryLog.Info($"[Story] {Location} no more hints: she helps (lesson.{LessonId}.helped = true), the story goes on.");
                return StepStatus.Done;
            }

            c.WaitReason = Describe(c, run);
            return StepStatus.Running;
        }

        int EffectiveMaxHints => string.IsNullOrEmpty(HintLine) ? 0 : MaxHints;

        string Describe(StepContext c, Run run)
        {
            var b = c.Board;
            string near = StayNear > 0 ? $", stay_near {StayNear:0.#} m{(run.Following ? " (walking)" : "")}" : "";
            return $"expect {Pattern} ({c.Now - run.Timer:0}/{Timeout:0} s, hints {b.GetInt(LessonKeys.Hints(LessonId))}/{EffectiveMaxHints}, " +
                   $"wrong {b.GetInt(LessonKeys.Wrong(LessonId))}{near})";
        }

        void UpdateStayNear(StepContext c, Run run)
        {
            if (StayNear <= 0f) return;
            var actor = c.Actor;

            if (run.Following)
            {
                var status = actor.MoveStatus;
                if (status == MoveStatus.Arrived)
                {
                    run.Following = false;
                    actor.Face("player");
                    actor.Look("player");
                }
                else if (status == MoveStatus.Unreachable || status == MoveStatus.Idle)
                {
                    run.Following = false;
                    actor.StopMoving();
                    run.NextFollow = c.Now + 2.0;   // do not retry every frame
                }
                return;
            }

            if (c.Now < run.NextFollow) return;
            if (actor.PlayerPathDistance > StayNear + FollowMargin)
            {
                actor.Approach(TargetNames.Player, Math.Max(1f, StayNear - 1f));
                run.Following = true;
            }
        }

        public override void OnSignal(StepContext c, string signal)
        {
            if (c.Flag) return;
            if (SignalPattern.Match(Pattern, signal))
            {
                c.Flag = true;
                StoryLog.Info($"[Story] {Location} got the expected signal '{signal}'.");
                return;
            }
            if (!(c.State is Run run)) return;
            foreach (var w in Wrongs)
            {
                if (!SignalPattern.Match(w.Pattern, signal)) continue;
                if (run.Pending.Count < 3) run.Pending.Enqueue(w);
                return;
            }
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            // Time spent waiting (all visits) accumulates in lesson.<id>.seconds.
            string key = LessonKeys.Seconds(LessonId);
            c.Board.Set(key, StoryValue.From(Math.Round(c.Board.GetFloat(key) + (c.Now - c.StartTime), 2)));

            if (c.State is Run run && run.Following) c.Actor.StopMoving();
            if (interrupted && c.Handle != 0 && c.Actor.IsSpeaking(c.Handle)) c.Actor.StopSpeaking();
        }

        // Let a hint finish before a graceful pause.
        public override bool CanPauseNow(StepContext c) => c.Handle == 0 || !c.Actor.IsSpeaking(c.Handle);

        public override void CollectRefs(StoryRefs refs)
        {
            refs.WaitSignal(Pattern, this);
            if (!string.IsNullOrEmpty(HintLine)) refs.Line(HintLine, this);
            foreach (var w in Wrongs) refs.Line(w.LineId, this);
        }
    }

    /// <summary>P3b: appear behind player [meters] — she is suddenly standing behind the player (uncanny beat).</summary>
    public sealed class AppearStep : Step
    {
        public const float DefaultDistance = 1.2f;
        public float Distance = DefaultDistance;

        public override StepStatus Enter(StepContext c)
        {
            if (!c.Actor.AppearBehindPlayer(Distance))
                StoryLog.Warn($"[Story] {Location} could not appear behind the player (no player / no NavMesh spot), continuing.");
            return StepStatus.Done;
        }
    }
}
