using System.Collections.Generic;

namespace FarmSide.Story
{
    public enum TaskPriority { Story, Reaction, Routine }

    /// <summary>P3a "time=" task option. Default: story tasks freeze the clock, reactions / routines leave it alone.</summary>
    public enum TaskTime { Default, Frozen, Free }

    /// <summary>A parsed "task ... end" block.</summary>
    public sealed class StoryTask
    {
        public string Id;
        public string File;
        public int Line;
        public TaskPriority Priority = TaskPriority.Story;
        /// <summary>Run at most once per session (completed tasks are skipped by the scheduler).</summary>
        public bool Once;
        /// <summary>Seconds after the task ends before the scheduler may start it again.</summary>
        public float Cooldown;
        /// <summary>Start condition (null = always).</summary>
        public Condition When;
        public int WhenLine;
        /// <summary>P2: reaction that may interrupt a running story task ("interrupt=story").</summary>
        public bool InterruptStory;
        /// <summary>P2: signal pattern that triggers this task ("on=gift:*"); null = condition only.</summary>
        public string OnSignal;
        /// <summary>P3a: "time=frozen|free" (Default = frozen for priority=story, free otherwise).</summary>
        public TaskTime Time = TaskTime.Default;
        /// <summary>P3b: compiled from a "lesson ... end" block (an ordinary task otherwise).</summary>
        public bool IsLesson;
        public readonly List<Step> Steps = new List<Step>();

        /// <summary>P3a: while this task is active (running or paused) the game clock must not flow.</summary>
        public bool FreezesClock => Time == TaskTime.Frozen || (Time == TaskTime.Default && Priority == TaskPriority.Story);

        public string Location => $"{File}:{Line}";
        public override string ToString() => Id;
    }

    /// <summary>Top-level "var key value": declares a blackboard key and its default value.</summary>
    public sealed class VarDecl
    {
        public string Key;
        public StoryValue Default;
        public string File;
        public int Line;
    }

    public enum StepStatus { Running, Done }

    /// <summary>
    /// One instruction of a task. Steps are immutable definitions shared by every run; per-run state lives in
    /// the <see cref="StepContext"/>, which is reset on every Enter. That makes every step re-entrant:
    /// after Pause / Resume the current step simply starts again from Enter.
    /// </summary>
    public abstract class Step
    {
        public string File;
        public int Line;
        /// <summary>Source text of the line (comment stripped), used in logs and the overlay.</summary>
        public string Source;

        /// <summary>Start the step. Return Done for instant steps.</summary>
        public virtual StepStatus Enter(StepContext c) => StepStatus.Done;

        /// <summary>Called every runner tick while the step is running.</summary>
        public virtual StepStatus Tick(StepContext c) => StepStatus.Done;

        /// <summary>Always called once after Enter. interrupted = skipped / paused / aborted rather than finished.</summary>
        public virtual void Exit(StepContext c, bool interrupted) { }

        /// <summary>A signal arrived while this step is running.</summary>
        public virtual void OnSignal(StepContext c, string signal) { }

        /// <summary>
        /// P2: false while the step should not be cut by a graceful pause (e.g. a line is being spoken).
        /// TaskRunner.RequestPause waits for true (or the grace time) before pausing.
        /// </summary>
        public virtual bool CanPauseNow(StepContext c) => true;

        /// <summary>Report referenced ids and keys for validation.</summary>
        public virtual void CollectRefs(StoryRefs refs) { }

        /// <summary>True for if/else bookkeeping steps that are not worth a log line.</summary>
        public virtual bool IsControlFlow => false;

        /// <summary>P3a: the step reacts to signals (gets the signals buffered while its task was paused).</summary>
        public virtual bool WantsSignals => false;

        /// <summary>
        /// P3a: a running step that passes the paused-signal buffer on to the next step instead of dropping it
        /// (a line cut by the interruption and said again on resume).
        /// </summary>
        public virtual bool KeepsSignalBuffer => false;

        /// <summary>
        /// P1-b: the step needs her body (moves, speaks, animates, ...). False for pure bookkeeping / timing / inner-voice
        /// steps. While she is offstage the Director only starts reactions whose steps (and calls) need no body.
        /// </summary>
        public virtual bool UsesBody => true;

        public string Location => $"{File}:{Line}";
        public override string ToString() => Source;
    }

    /// <summary>Per-run state of the current step. Reset before each Enter.</summary>
    public sealed class StepContext
    {
        public TaskRunner Runner;
        public INpcActor Actor;
        public Blackboard Board;
        public StoryLibrary Library;

        public double Now => Actor.Now;

        // Scratch state for the running step (reset on Enter).
        public double StartTime;
        public double TimerStart;
        public int Counter;
        public int Handle;
        public bool Flag;
        /// <summary>P3a: numeric scratch values (e.g. wait_hour progress).</summary>
        public double ValueA, ValueB;
        /// <summary>P3b: per-run scratch object of a step (reset to null on Enter).</summary>
        public object State;
        /// <summary>Human-readable reason the step is waiting (overlay).</summary>
        public string WaitReason;

        // Control flow requests, read by the runner when the step finishes.
        public int? JumpTo;
        public StoryTask CallTask;

        internal void Reset()
        {
            StartTime = Actor != null ? Actor.Now : 0;
            TimerStart = -1;
            Counter = 0;
            Handle = 0;
            Flag = false;
            ValueA = 0;
            ValueB = 0;
            State = null;
            WaitReason = null;
            JumpTo = null;
            CallTask = null;
        }
    }

    /// <summary>Collects the ids and keys a script refers to (filled by Step.CollectRefs).</summary>
    public sealed class StoryRefs
    {
        public struct Ref
        {
            public string Id;
            public string File;
            public int Line;
        }

        public readonly List<Ref> Lines = new List<Ref>();
        public readonly List<Ref> Points = new List<Ref>();
        public readonly List<Ref> Calls = new List<Ref>();
        public readonly List<Ref> KeysRead = new List<Ref>();
        public readonly List<Ref> KeysWritten = new List<Ref>();
        /// <summary>P3a: signal patterns the scripts wait for (wait_signal; P3b expect).</summary>
        public readonly List<Ref> SignalsWaited = new List<Ref>();
        /// <summary>P3a: signals the scripts emit (emit / unlock / hint).</summary>
        public readonly List<Ref> SignalsEmitted = new List<Ref>();

        public void WaitSignal(string pattern, Step s)
        {
            // P0: "a|b" waits for either; each alternative is a signal teammates must raise.
            foreach (var alternative in SignalPattern.Alternatives(pattern))
                SignalsWaited.Add(new Ref { Id = alternative, File = s.File, Line = s.Line });
        }
        public void EmitSignal(string signal, Step s) => SignalsEmitted.Add(new Ref { Id = signal, File = s.File, Line = s.Line });
        public void Line(string id, Step s) => Lines.Add(new Ref { Id = id, File = s.File, Line = s.Line });
        public void Point(string id, Step s) => Points.Add(new Ref { Id = id, File = s.File, Line = s.Line });
        public void Call(string id, Step s) => Calls.Add(new Ref { Id = id, File = s.File, Line = s.Line });
        public void Write(string key, Step s) => KeysWritten.Add(new Ref { Id = key, File = s.File, Line = s.Line });

        public void Read(Condition c, string file, int line)
        {
            if (c == null) return;
            foreach (var k in c.Keys) KeysRead.Add(new Ref { Id = k, File = file, Line = line });
        }
    }
}
