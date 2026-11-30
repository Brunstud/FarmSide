using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    public enum RunnerState { Idle, Running, Paused, Finished, Aborted }

    /// <summary>
    /// Runs one task instance at a time as a step state machine (Enter / Tick / Exit), without coroutines,
    /// so it can be paused and resumed at step boundaries.
    ///
    /// Position = call stack of frames (task, step index). "call" pushes a frame; reaching the end of a
    /// called task pops it. Instant steps chain within one Tick (up to <see cref="MaxStepsPerTick"/>).
    ///
    /// Pause() exits the current step (interrupted) and keeps the stack; Resume() re-enters the same step.
    /// Abort() exits the current step and clears everything. Signals posted while running are queued and
    /// delivered to the current step at the start of the next Tick.
    ///
    /// P3a signal buffer: with <see cref="BufferWhilePaused"/>, signals posted while paused are kept (max
    /// <see cref="MaxBufferedSignals"/>, oldest dropped with a warning). After Resume they are handed to the first
    /// waiting step that wants signals (wait_signal; P3b expect), which then ticks at once. A line said again on
    /// resume passes the buffer on; another waiting step (goto, wait, ...) drops it.
    /// </summary>
    public sealed class TaskRunner
    {
        public sealed class Frame
        {
            public StoryTask Task;
            public int Index;

            public Step Step => Index >= 0 && Index < Task.Steps.Count ? Task.Steps[Index] : null;
        }

        public const int MaxCallDepth = 16;
        public const int MaxStepsPerTick = 256;
        /// <summary>P3a: capacity of the paused-signal buffer.</summary>
        public const int MaxBufferedSignals = 32;

        /// <summary>P3a: keep signals that arrive while paused (Director: story and reaction layers).</summary>
        public bool BufferWhilePaused;

        /// <summary>P3a: game clock for clock / wait_hour steps (set by the Director; null = no clock).</summary>
        public StoryClock Clock { get; set; }

        /// <summary>P3a: reward log for the reward step (set by the Director; null = plain add).</summary>
        public RewardBook Rewards { get; set; }

        /// <summary>
        /// R1: flowing time inside this run (free_time / clock flow until=), kept across a pause and dropped when the run
        /// starts, finishes or is aborted (see the ClockWindow class).
        /// </summary>
        public ClockWindow ClockWindow { get; set; }

        /// <summary>R1: true while this run has a window that should make the clock flow.</summary>
        public bool ClockWindowFlowing => ClockWindow != null && ClockWindow.Flowing;

        void DropClockWindow()
        {
            if (ClockWindow == null) return;
            ClockWindow.Closed = true;
            ClockWindow = null;
            if (ctx.Board.GetString(FreeTime.ActiveKey).Length > 0) ctx.Board.SetSystem(FreeTime.ActiveKey, StoryValue.From(""));
        }

        /// <summary>Task library used by call (replaced on hot reload).</summary>
        public StoryLibrary Library
        {
            get => ctx.Library;
            set => ctx.Library = value;
        }

        /// <summary>P3a: signals waiting in the paused buffer.</summary>
        public int BufferedSignalCount => pausedSignals.Count;

        /// <summary>Seconds a movement step may stay unreachable before it is skipped.</summary>
        public float UnreachableTimeout = 15f;

        /// <summary>Label for logs and the overlay (P2: "story" / "reaction" / "routine").</summary>
        public string Name = "runner";

        /// <summary>D3-B: the director this runner belongs to (null for a standalone runner); the chase step uses it.</summary>
        public Director Owner { get; internal set; }

        /// <summary>P2: a graceful pause was requested and waits for the current step (e.g. a line) to finish.</summary>
        public bool PausePending { get; private set; }
        double pauseDeadline;

        public RunnerState State { get; private set; } = RunnerState.Idle;
        public bool IsActive => State == RunnerState.Running || State == RunnerState.Paused;

        /// <summary>The root task of the current (or last) run.</summary>
        public StoryTask Task { get; private set; }

        public IReadOnlyList<Frame> CallStack => stack;
        public Frame Top => stack.Count > 0 ? stack[stack.Count - 1] : null;

        /// <summary>The step being executed, or the one that will be entered next.</summary>
        public Step CurrentStep => entered ? current : Top?.Step;

        /// <summary>Why the current step is waiting (null when not waiting).</summary>
        public string WaitReason => entered ? ctx.WaitReason : null;

        /// <summary>P0 wrap-up (debug panel): the running step's context (null when no step is entered).</summary>
        public StepContext CurrentContext => entered ? ctx : null;

        /// <summary>P0 wrap-up (debug panel): number of step entries so far (tells a re-entered step from the last visit).</summary>
        public int EnterCount { get; private set; }

        public INpcActor Actor => ctx.Actor;
        public Blackboard Board => ctx.Board;

        /// <summary>
        /// I-A: ids of the "lead ... chat=" lines already spoken during this task run. It lives here (not in the lead step) so a
        /// line is not repeated after a pause / resume (the step is re-entered) or by the next leg of the same walk (each leg
        /// is its own lead step with the same chat prefix). Cleared by <see cref="Start"/>.
        /// </summary>
        public readonly HashSet<string> LeadChatPlayed = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>V0.5: next allowed walk-chatter time across chained via lead legs in the same task run. Cleared by <see cref="Start"/>.</summary>
        public double LeadChatNextAt = double.NegativeInfinity;

        /// <summary>K-B: teach steps already passed by an earlier step's merged praise (see TeachStep). Cleared by <see cref="Start"/>.</summary>
        public readonly HashSet<Step> TeachSkip = new HashSet<Step>();
        /// <summary>K-B: teach steps whose intro was said during this run, so a pause / resume does not say it again. Cleared by <see cref="Start"/>.</summary>
        public readonly HashSet<Step> TeachIntroDone = new HashSet<Step>();

        /// <summary>Signals emitted by the script (emit / unlock / hint). The Runtime forwards them to GameEvents.</summary>
        public event Action<string> Emitted;
        /// <summary>Raised when a run ends: Finished (normally) or Aborted.</summary>
        public event Action<StoryTask, RunnerState> TaskEnded;
        /// <summary>Raised whenever a step is entered (also on re-entry after Resume).</summary>
        public event Action<Step> StepEntered;

        readonly List<Frame> stack = new List<Frame>();
        readonly Queue<string> pendingSignals = new Queue<string>();
        readonly Queue<string> pausedSignals = new Queue<string>();
        readonly StepContext ctx;
        Step current;
        bool entered;
        bool deliverBuffered;
        int droppedSignals;

        public TaskRunner(StoryLibrary library, Blackboard board, INpcActor actor)
        {
            ctx = new StepContext
            {
                Runner = this,
                Library = library,
                Board = board ?? throw new ArgumentNullException(nameof(board)),
                Actor = actor ?? throw new ArgumentNullException(nameof(actor)),
            };
        }

        /// <summary>Start a task from its first step (aborting any current run). Runs on the next Tick.</summary>
        public void Start(StoryTask task)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));
            if (IsActive) Abort();
            PausePending = false;
            DropClockWindow();
            stack.Clear();
            pendingSignals.Clear();
            ClearBuffer();
            LeadChatPlayed.Clear();
            LeadChatNextAt = double.NegativeInfinity;
            TeachSkip.Clear();
            TeachIntroDone.Clear();
            stack.Add(new Frame { Task = task, Index = 0 });
            Task = task;
            State = RunnerState.Running;
            StoryLog.Info($"[Story] start task '{task.Id}' ({task.Location})");
        }

        public void Tick()
        {
            if (State != RunnerState.Running) return;

            // Graceful pause, part 1: the grace time is over (the line is cut) or no step is running.
            if (PausePending && (!entered || ctx.Actor.Now >= pauseDeadline))
            {
                Pause();
                return;
            }

            while (pendingSignals.Count > 0)
            {
                string s = pendingSignals.Dequeue();
                if (!entered) continue;
                try { current.OnSignal(ctx, s); }
                catch (Exception e) { StoryLog.Error($"[Story] {current.Location} OnSignal threw: {e}"); }
            }

            Advance();

            // Graceful pause, part 2: a step that finished its line pauses at the boundary inside Advance;
            // a step that keeps running (e.g. a wait after its nudge line) pauses as soon as it allows it.
            if (State == RunnerState.Running && PausePending && entered && current.CanPauseNow(ctx)) Pause();
        }

        /// <summary>Queue a signal for the current step (running), or buffer it (paused with <see cref="BufferWhilePaused"/>).</summary>
        public void PostSignal(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return;
            if (State == RunnerState.Running) pendingSignals.Enqueue(signal);
            else if (State == RunnerState.Paused && BufferWhilePaused) BufferSignal(signal);
        }

        void BufferSignal(string signal)
        {
            if (pausedSignals.Count >= MaxBufferedSignals)
            {
                string dropped = pausedSignals.Dequeue();
                if (droppedSignals++ == 0)
                    StoryLog.Warn($"[Story] {Name}: more than {MaxBufferedSignals} signals while '{Task?.Id}' is paused; dropping the oldest ('{dropped}' first).");
            }
            pausedSignals.Enqueue(signal);
        }

        void ClearBuffer()
        {
            pausedSignals.Clear();
            deliverBuffered = false;
            droppedSignals = 0;
        }

        /// <summary>Hand the paused buffer to the current step (after its Enter).</summary>
        void DeliverBuffered()
        {
            deliverBuffered = false;
            StoryLog.Info($"[Story] {Name}: delivering {pausedSignals.Count} signal(s) received while paused to {current.Location}");
            while (pausedSignals.Count > 0 && entered)
            {
                string s = pausedSignals.Dequeue();
                try { current.OnSignal(ctx, s); }
                catch (Exception e) { StoryLog.Error($"[Story] {current.Location} OnSignal threw: {e}"); }
            }
            pausedSignals.Clear();
        }

        /// <summary>Called by steps to emit a signal.</summary>
        public void Emit(string signal)
        {
            StoryLog.Info($"[Story]   emit {signal}");
            Emitted?.Invoke(signal);
        }

        /// <summary>
        /// P2: pause at the next safe point. If the current step is speaking it may finish its line (up to
        /// graceSeconds), and the next step is not entered; then the runner pauses like <see cref="Pause"/>.
        /// Returns true once the runner is paused (immediately when the step allows it).
        /// </summary>
        public bool RequestPause(float graceSeconds)
        {
            if (State == RunnerState.Paused) return true;
            if (State != RunnerState.Running) return false;
            if (PausePending) return false;   // already waiting: Tick pauses at the step boundary / grace end
            if (!entered || current.CanPauseNow(ctx)) return Pause();
            PausePending = true;
            pauseDeadline = ctx.Actor.Now + graceSeconds;
            StoryLog.Info($"[Story] {Name}: pause requested, letting '{current.Source}' finish (max {graceSeconds:0.#} s)");
            return false;
        }

        /// <summary>Drop a pending graceful pause (the runner simply keeps running).</summary>
        public void CancelPauseRequest()
        {
            if (!PausePending) return;
            PausePending = false;
            StoryLog.Info($"[Story] {Name}: pause request cancelled");
        }

        public bool Pause()
        {
            if (State != RunnerState.Running) return false;
            PausePending = false;
            ExitCurrent(true);
            // Signals queued for the step this frame arrived while it was running: keep them in the buffer (P3a).
            // A buffer not yet delivered (paused again before reaching a waiting step) is kept as well.
            if (BufferWhilePaused)
                while (pendingSignals.Count > 0) BufferSignal(pendingSignals.Dequeue());
            pendingSignals.Clear();
            State = RunnerState.Paused;
            StoryLog.Info($"[Story] pause '{Task.Id}' at {Describe(Top)}");
            return true;
        }

        public bool Resume()
        {
            if (State != RunnerState.Paused) return false;
            PausePending = false;
            State = RunnerState.Running;
            deliverBuffered = pausedSignals.Count > 0;
            string buffered = pausedSignals.Count > 0
                ? $" ({pausedSignals.Count} buffered signal(s){(droppedSignals > 0 ? $", {droppedSignals} dropped" : "")})"
                : "";
            droppedSignals = 0;
            StoryLog.Info($"[Story] resume '{Task.Id}' at {Describe(Top)}{buffered}");
            return true;
        }

        public void Abort()
        {
            if (!IsActive) return;
            PausePending = false;
            ExitCurrent(true);
            DropClockWindow();
            stack.Clear();
            pendingSignals.Clear();
            ClearBuffer();
            State = RunnerState.Aborted;
            StoryLog.Info($"[Story] abort task '{Task.Id}'");
            TaskEnded?.Invoke(Task, RunnerState.Aborted);
        }

        /// <summary>Interrupt the current step and move to the next one (debug F2).</summary>
        public bool SkipStep()
        {
            if (!IsActive || stack.Count == 0) return false;
            var top = Top;
            StoryLog.Info($"[Story] skip {Describe(top)}");
            ExitCurrent(true);
            top.Index++;
            return true;
        }

        void ExitCurrent(bool interrupted)
        {
            if (!entered) return;
            entered = false;
            var step = current;
            current = null;
            try { step.Exit(ctx, interrupted); }
            catch (Exception e) { StoryLog.Error($"[Story] {step.Location} Exit threw: {e}"); }
        }

        void Advance()
        {
            for (int guard = 0; guard < MaxStepsPerTick; guard++)
            {
                if (State != RunnerState.Running) return;

                StepStatus status;
                if (!entered)
                {
                    if (stack.Count == 0) { Finish(); return; }
                    if (PausePending && Top.Index < Top.Task.Steps.Count) { Pause(); return; }   // stop at the step boundary
                    var top = Top;
                    if (top.Index >= top.Task.Steps.Count)
                    {
                        stack.RemoveAt(stack.Count - 1);
                        if (stack.Count == 0) { Finish(); return; }
                        StoryLog.Info($"[Story]   return from '{top.Task.Id}' to '{Top.Task.Id}'");
                        continue;
                    }

                    current = top.Task.Steps[top.Index];
                    ctx.Reset();
                    entered = true;
                    EnterCount++;
                    if (!current.IsControlFlow) StoryLog.Info($"[Story] {Describe(top)}");
                    StepEntered?.Invoke(current);
                    status = SafeEnter(current);

                    // P3a: after a resume, the first waiting step that wants signals gets the paused buffer and ticks
                    // at once. A line said again passes it on; any other waiting step drops it (stale signals).
                    if (deliverBuffered && status == StepStatus.Running && entered && State == RunnerState.Running)
                    {
                        if (current.WantsSignals)
                        {
                            DeliverBuffered();
                            if (entered) status = SafeTick(current);
                        }
                        else if (!current.KeepsSignalBuffer)
                        {
                            StoryLog.Info($"[Story] {Name}: {pausedSignals.Count} signal(s) received while paused dropped ({current.Location} does not wait for signals)");
                            ClearBuffer();
                        }
                    }
                }
                else
                {
                    status = SafeTick(current);
                }

                if (status == StepStatus.Running) return;
                if (!entered) continue;   // the step was interrupted from inside (e.g. Abort in a callback)

                int? jump = ctx.JumpTo;
                var call = ctx.CallTask;
                ExitCurrent(false);
                if (stack.Count == 0) return;
                var frame = Top;
                frame.Index = jump ?? frame.Index + 1;

                if (call != null)
                {
                    if (stack.Count >= MaxCallDepth)
                    {
                        StoryLog.Error($"[Story] call depth over {MaxCallDepth} (recursive call to '{call.Id}?'), aborting '{Task.Id}'.");
                        Abort();
                        return;
                    }
                    stack.Add(new Frame { Task = call, Index = 0 });
                    StoryLog.Info($"[Story]   call '{call.Id}'");
                }
            }
            StoryLog.Warn($"[Story] more than {MaxStepsPerTick} instant steps in one tick in '{Task?.Id}'; continuing next frame.");
        }

        StepStatus SafeEnter(Step step)
        {
            try { return step.Enter(ctx); }
            catch (Exception e)
            {
                StoryLog.Error($"[Story] {step.Location} '{step.Source}' threw on Enter, skipping: {e}");
                return StepStatus.Done;
            }
        }

        StepStatus SafeTick(Step step)
        {
            try { return step.Tick(ctx); }
            catch (Exception e)
            {
                StoryLog.Error($"[Story] {step.Location} '{step.Source}' threw on Tick, skipping: {e}");
                return StepStatus.Done;
            }
        }

        void Finish()
        {
            PausePending = false;
            entered = false;
            current = null;
            DropClockWindow();
            State = RunnerState.Finished;
            StoryLog.Info($"[Story] task '{Task.Id}' finished");
            TaskEnded?.Invoke(Task, RunnerState.Finished);
        }

        /// <summary>"task/step#n (file:line) source" for logs and the overlay.</summary>
        public string Describe(Frame f)
        {
            if (f == null) return "-";
            var step = f.Step;
            string root = Task != null && Task != f.Task ? Task.Id + ">" : "";
            return step == null
                ? $"{root}{f.Task.Id}#end"
                : $"{root}{f.Task.Id}#{f.Index} ({step.Location}) {step.Source}";
        }
    }
}
