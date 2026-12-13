using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>Director layers, highest priority first.</summary>
    public enum Layer { None = -1, Story = 0, Reaction = 1, Routine = 2 }

    /// <summary>Debug: optional body capability for a forced, complete clean-up (stop, stand up, label, hands).</summary>
    public interface IDebugBodyActor
    {
        void ForceClearBody();
    }

    /// <summary>
    /// Preemption rules as pure functions (unit tested):
    ///   Story &gt; Reaction &gt; Routine, except a reaction with interrupt=story outranks the story layer.
    ///   Only one task per layer. A reaction does not start while a story runs unless it has interrupt=story.
    ///   An interrupt=story reaction replaces (aborts) a running ordinary reaction.
    /// </summary>
    public static class Arbiter
    {
        /// <summary>The layer that should own the body, given which layers have an active task.</summary>
        public static Layer Active(bool storyActive, bool reactionActive, bool reactionInterruptsStory, bool routineActive)
        {
            if (reactionActive && reactionInterruptsStory) return Layer.Reaction;
            if (storyActive) return Layer.Story;
            if (reactionActive) return Layer.Reaction;
            if (routineActive) return Layer.Routine;
            return Layer.None;
        }

        public enum ReactionDecision { Reject, Start, ReplaceCurrent }

        /// <summary>May a reaction candidate start now?</summary>
        public static ReactionDecision CanStartReaction(bool storyActive, bool reactionActive, bool runningInterruptsStory,
            bool candidateInterruptsStory)
        {
            if (reactionActive)
                return candidateInterruptsStory && !runningInterruptsStory ? ReactionDecision.ReplaceCurrent : ReactionDecision.Reject;
            if (storyActive && !candidateInterruptsStory) return ReactionDecision.Reject;
            return ReactionDecision.Start;
        }

        /// <summary>True if switching from 'current' to 'wanted' means 'current' must be paused first.</summary>
        public static bool MustPause(Layer current, Layer wanted) => current != Layer.None && current != wanted;
    }

    /// <summary>
    /// Three-layer director (Story / Reaction / Routine), one TaskRunner per layer, one body (INpcActor).
    ///
    /// Each Tick:
    ///   1. Start candidates: the first eligible story task (when / once / cooldown / on=) if the story layer is idle;
    ///      an eligible reaction if <see cref="Arbiter.CanStartReaction"/> allows it; the routine task chosen by
    ///      <see cref="RoutineProvider"/> (swapped when it changes).
    ///   2. Arbitrate the layer that owns the body. When it changes, the current owner is paused gracefully
    ///      (a line in progress may finish, max <see cref="PauseGrace"/> s), its body setup (follow / face / look)
    ///      is saved, and the new owner resumes (body restored, current step re-entered) or starts fresh (neutral body).
    ///   3. Tick the owner only.
    /// </summary>
    public sealed partial class Director
    {
        /// <summary>Task library (replaced by <see cref="Reload"/>).</summary>
        public StoryLibrary Library { get; private set; }
        public readonly Blackboard Board;
        public readonly INpcActor Actor;
        public readonly TaskRunner Story, Reaction, Routine;
        /// <summary>R2-P1: Day 1-2 bedtime constraint (counts outside the runners, so pauses never restart it).</summary>
        public readonly BedtimeCurfew Bedtime = new BedtimeCurfew();
        /// <summary>
        /// D3-B: the chase core. While active it holds the Story layer (no new story task auto-starts, ordinary reactions
        /// and the routine wait); it is ticked after the story runner whenever the Story layer owns the body.
        /// </summary>
        public readonly ChaseTask Chase;

        /// <summary>Returns the routine task that should run now (same instance while unchanged), or null.</summary>
        public Func<StoryTask> RoutineProvider;
        /// <summary>Called when a routine task finishes normally (ends an inserted meal etc.).</summary>
        public Action<StoryTask> RoutineFinished;

        /// <summary>Max seconds a line may continue after a pause was requested.</summary>
        public float PauseGrace = 3f;
        /// <summary>How long an on=&lt;signal&gt; trigger stays valid while the task cannot start yet.</summary>
        public float TriggerWindow = 10f;
        public bool AutoRunStory = true;

        /// <summary>B1 patch: the session is Farm Life / Sandbox (free mode from the start). Feeds the read-only key mode.free (see <see cref="StoryMode"/>).</summary>
        public bool FreeSession;
        public bool AutoRunReactions = true;
        /// <summary>P0: record every posted signal on the blackboard (seen.* / held.*, see <see cref="SignalMemory"/>).</summary>
        public bool RecordSignals = true;

        public Layer ActiveLayer { get; private set; } = Layer.None;
        /// <summary>Layer waiting for the current owner to finish pausing (None when not switching).</summary>
        public Layer SwitchingTo { get; private set; } = Layer.None;

        /// <summary>Script emits plus task_done:&lt;id&gt;.</summary>
        public event Action<string> Emitted;
        public event Action<Layer, Layer> LayerChanged;

        readonly HashSet<string> completed = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, double> lastEnded = new Dictionary<string, double>(StringComparer.Ordinal);
        readonly Dictionary<string, double> triggers = new Dictionary<string, double>(StringComparer.Ordinal);
        readonly Dictionary<Layer, object> savedBody = new Dictionary<Layer, object>();

        public IReadOnlyCollection<string> Completed => completed;

        public Director(StoryLibrary library, Blackboard board, INpcActor actor)
        {
            Library = library;
            Board = board;
            Actor = actor;
            Story = Make("story");
            Reaction = Make("reaction");
            Routine = Make("routine");
            // P3a: signals that arrive while a story / reaction task is paused are kept and delivered on resume.
            Story.BufferWhilePaused = true;
            Reaction.BufferWhilePaused = true;
            Chase = new ChaseTask(this);
        }

        StoryClock clock;
        RewardBook rewards;

        /// <summary>P3a: game clock rules (time=frozen, clock / wait_hour steps). Null = no clock control.</summary>
        public StoryClock Clock
        {
            get => clock;
            set { clock = value; Story.Clock = value; Reaction.Clock = value; Routine.Clock = value; }
        }

        /// <summary>P3a: reward log used by the reward step.</summary>
        public RewardBook Rewards
        {
            get => rewards;
            set { rewards = value; Story.Rewards = value; Reaction.Rewards = value; Routine.Rewards = value; }
        }

        /// <summary>P3a: id of the active task that freezes the clock (story first), or null.</summary>
        public string ClockFreezer
        {
            get
            {
                // R1: a free-time block / "clock flow until=" lets the clock flow inside the story task (also while paused).
                if (Story.IsActive && Story.Task != null && Story.Task.FreezesClock && !Story.ClockWindowFlowing) return Story.Task.Id;
                if (Reaction.IsActive && Reaction.Task != null && Reaction.Task.FreezesClock) return Reaction.Task.Id;
                if (Routine.IsActive && Routine.Task != null && Routine.Task.FreezesClock) return Routine.Task.Id;
                return null;
            }
        }

        TaskRunner Make(string name)
        {
            var r = new TaskRunner(Library, Board, Actor) { Name = name, Owner = this };
            r.Emitted += s =>
            {
                if (changingStage) return;
                Bedtime.OnSignal(s, Actor.Now, Board);   // R2-P1: armed in the same frame (the bus echo is ignored)
                Emitted?.Invoke(s);
            };
            r.TaskEnded += (task, state) => OnTaskEnded(r, task, state);
            return r;
        }

        /// <summary>D3-B: a signal sent by the director itself (the chase), the same way as a script emit.</summary>
        internal void EmitSystem(string signal)
        {
            if (changingStage) return;
            StoryLog.Info($"[Story]   emit {signal}");
            Bedtime.OnSignal(signal, Actor.Now, Board);
            Emitted?.Invoke(signal);
        }

        public TaskRunner RunnerOf(Layer layer)
        {
            switch (layer)
            {
                case Layer.Story: return Story;
                case Layer.Reaction: return Reaction;
                case Layer.Routine: return Routine;
                default: return null;
            }
        }

        public TaskRunner ActiveRunner => RunnerOf(ActiveLayer);

        public float UnreachableTimeout
        {
            set { Story.UnreachableTimeout = value; Reaction.UnreachableTimeout = value; Routine.UnreachableTimeout = value; }
        }

        void OnTaskEnded(TaskRunner runner, StoryTask task, RunnerState state)
        {
            lastEnded[task.Id] = Actor.Now;
            if (runner == Routine && task == handStartedRoutine) RestoreRoutineProvider($"hand-started routine task '{task.Id}' ended ({state})");
            Layer layer = runner == Story ? Layer.Story : runner == Reaction ? Layer.Reaction : Layer.Routine;
            savedBody.Remove(layer);
            if (state != RunnerState.Finished) return;
            if (task.Once) completed.Add(task.Id);
            if (runner == Routine) RoutineFinished?.Invoke(task);
            else if (!changingStage) Emitted?.Invoke("task_done:" + task.Id);
        }

        // ------------------------------------------------------------------ signals

        /// <summary>Deliver a signal to the running layers and record on=&lt;pattern&gt; triggers.</summary>
        public void PostSignal(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return;
            signal = SignalAliases.Canonical(signal);   // F2b: old names and "player_in_bed:<day>" become the story's name
            // P0: written before the layers see the signal, so a wait_until on seen.* / held.* sees it this tick.
            if (RecordSignals) SignalMemory.Record(Board, signal);
            Bedtime.OnSignal(signal, Actor.Now, Board);
            AbortStaleStoryOnAwake(signal);
            Story.PostSignal(signal);
            Reaction.PostSignal(signal);
            Routine.PostSignal(signal);
            foreach (var t in Library.Tasks)
                if (t.OnSignal != null && SignalPattern.Match(t.OnSignal, signal)) triggers[t.Id] = Actor.Now;
        }

        /// <summary>
        /// When waking up into Day 3+ (free mode), any Day 1-2 story task still mid-flight (such as d2_return / d2_bed_nag)
        /// must end immediately so it cannot resume after react_good_morning and block the Day 3 transition.
        /// </summary>
        void AbortStaleStoryOnAwake(string signal)
        {
            if (signal != SignalMemory.SignalAwake) return;
            int day = Board.GetInt(SleepRules.DayKey, 1);
            if (day < StoryMode.FreeFromDay) return;
            if (!Story.IsActive || Story.Task == null) return;
            int taskDay = StoryNodeTime.DayOfFile(Story.Task.File);
            if (taskDay != 1 && taskDay != 2) return;

            var stale = Story.Task;
            StoryLog.Info($"[Story] aborting '{stale.Id}' on {signal} (day {day}).");
            Story.Abort();
            if (stale.Once) completed.Add(stale.Id);
            if (stale.Id == "d2_return")
            {
                Board.Set("d2.done", true);
                Board.Set(SleepRules.HoldKey, false);
            }
            else if (stale.Id == "d1_bedtime")
            {
                Board.Set("d1.done", true);
            }
            if (ActiveLayer == Layer.Story && !Chase.IsActive)
            {
                ActiveLayer = Layer.None;
                SwitchingTo = Layer.None;
                Actor.ResetBody();
                LayerChanged?.Invoke(Layer.Story, Layer.None);
            }
            else if (SwitchingTo == Layer.Story)
            {
                SwitchingTo = Layer.None;
            }
        }

        // ------------------------------------------------------------------ eligibility

        public bool IsEligible(StoryTask t, TaskPriority layer)
        {
            if (t.Priority != layer) return false;
            if (DailyAfterSeek && StoryNodeTime.DayOfFile(t.File) is 1 or 2) return false;
            if (t.Once && completed.Contains(t.Id)) return false;
            double now = Actor.Now;
            if (t.Cooldown > 0 && lastEnded.TryGetValue(t.Id, out double end) && now - end < t.Cooldown) return false;
            if (t.OnSignal != null && !(triggers.TryGetValue(t.Id, out double at) && now - at <= TriggerWindow)) return false;
            return t.When == null || t.When.Evaluate(Board);
        }

        public StoryTask FindEligible(TaskPriority layer, Func<StoryTask, bool> filter = null)
        {
            foreach (var t in Library.Tasks)
                if (IsEligible(t, layer) && (filter == null || filter(t))) return t;
            return null;
        }

        public event Action<StoryTask> TaskStarting;
        public Func<string, bool> LoadCheckpoint;

        void StartTask(TaskRunner runner, StoryTask task)
        {
            triggers.Remove(task.Id);
            runner.Start(task);
            TaskStarting?.Invoke(task);
        }

        // ------------------------------------------------------------------ tick

        /// <summary>
        /// Debug (Follow Mode): while true no layer starts, ticks or arbitrates (the body belongs to the debug behaviour).
        /// Leaving it drops the signal triggers recorded meanwhile, so nothing fires late.
        /// </summary>
        public bool Suspended
        {
            get => suspended;
            set
            {
                if (suspended == value) return;
                suspended = value;
                if (!value) triggers.Clear();
            }
        }
        bool suspended;

        /// <summary>
        /// Debug: stop the routine activity at once (even mid-activity: sleeping, acting) and clean up the body when it
        /// owned it (walk stopped, pose stood up, label / hands cleared). A story / reaction that owns the body is not touched.
        /// Returns true when a routine task was running.
        /// </summary>
        public bool InterruptRoutine()
        {
            bool had = Routine.IsActive;
            Routine.Abort();
            savedBody.Remove(Layer.Routine);
            if (ActiveLayer == Layer.Routine)
            {
                ActiveLayer = Layer.None;
                SwitchingTo = Layer.None;
                if (Actor is IDebugBodyActor debugBody) debugBody.ForceClearBody();
                else Actor.ResetBody();
                LayerChanged?.Invoke(Layer.Routine, Layer.None);
            }
            else if (SwitchingTo == Layer.Routine) SwitchingTo = Layer.None;
            return had;
        }

        public void Tick()
        {
            if (!suspended)
            {
                TickLayers();
                Bedtime.Tick(Actor.Now, Board);   // R2-P1
            }
            // R1: count the story's flowing window first, so a window that just reached its end freezes the clock this frame.
            var window = Story.IsActive ? Story.ClockWindow : null;
            window?.Advance(Actor.Now, Clock);
            Clock?.Tick(Actor.Now, ClockFreezer, window);   // P3a: time=frozen while such a task is active
        }

        /// <summary>D3-B: a running chase counts as an active story (it owns the body on the Story layer). Read live.</summary>
        bool StoryOwnsBody => Story.IsActive || Chase.IsActive;

        void TickLayers()
        {
            StoryMode.Mirror(Board, FreeSession);   // mode.free: session flag or day >= 3 (before conditions are evaluated)
            Stage.Mirror(Board, Actor);             // P1-b: npc.offstage
            if (!Actor.IsReady) return;
            // P1-b: while she is offstage (hidden or about to hide) no routine runs and only reactions that need no body
            // (think / set / emit / wait ...) may start; the story layer decides when she comes back (onstage).
            bool offstage = Stage.IsOffstage(Actor);

            // 1. candidates
            if (AutoRunStory && !Story.IsActive && !Chase.IsActive)
            {
                var t = FindEligible(TaskPriority.Story);
                if (t != null) StartTask(Story, t);
            }

            if (AutoRunReactions)
            {
                bool running = Reaction.IsActive;
                bool runningInterrupts = running && Reaction.Task.InterruptStory;
                if (!running || !runningInterrupts)
                {
                    // An idle reaction layer takes any allowed candidate; a busy one only an interrupt=story one.
                    // F1 (D-01): a running chase owns her body outright: not even an interrupt=story reaction
                    // (react_caught, react_bed_early ...) may suspend it.
                    var t = FindEligible(TaskPriority.Reaction, c =>
                        Arbiter.CanStartReaction(StoryOwnsBody, running, runningInterrupts, c.InterruptStory) != Arbiter.ReactionDecision.Reject &&
                        !(Chase.IsActive && c.InterruptStory) &&
                        (!offstage || !NeedsBody(c)));
                    if (t != null)
                    {
                        var decision = Arbiter.CanStartReaction(StoryOwnsBody, running, runningInterrupts, t.InterruptStory);
                        if (decision == Arbiter.ReactionDecision.ReplaceCurrent)
                        {
                            StoryLog.Info($"[Story] reaction '{t.Id}' (interrupt=story) replaces '{Reaction.Task.Id}'");
                            Reaction.Abort();
                        }
                        StartTask(Reaction, t);
                    }
                }
            }

            // S-D: safety net: the hand-started routine task is gone without an end callback (replaced in the same frame)
            if (RoutineProvider == null && parkedRoutineProvider != null && (!Routine.IsActive || Routine.Task != handStartedRoutine))
                RestoreRoutineProvider("hand-started routine task no longer runs");
            if (offstage)
            {
                if (Routine.IsActive)
                {
                    StoryLog.Info($"[Story] routine '{Routine.Task.Id}' stopped: she is offstage.");
                    Routine.Abort();
                }
            }
            else if (RoutineProvider != null)
            {
                var want = RoutineProvider();
                if (want == null)
                {
                    if (Routine.IsActive) Routine.Abort();
                }
                else if (want != Routine.Task || !Routine.IsActive)
                {
                    // A different activity is due (or the last one finished): drop the old one, never replay the past.
                    StartTask(Routine, want);
                }
            }

            // 2. arbitration
            var wanted = Arbiter.Active(StoryOwnsBody, Reaction.IsActive, Reaction.IsActive && Reaction.Task.InterruptStory, Routine.IsActive);
            if (wanted == ActiveLayer)
            {
                // The reason to switch went away (e.g. the reaction ended while the owner was finishing its line).
                SwitchingTo = Layer.None;
                var owner = ActiveRunner;
                if (owner != null && owner.PausePending) owner.CancelPauseRequest();
                else if (owner != null && owner.State == RunnerState.Paused)
                {
                    if (savedBody.TryGetValue(ActiveLayer, out var body)) Actor.RestoreBody(body);
                    savedBody.Remove(ActiveLayer);
                    owner.Resume();
                }
            }
            else
            {
                var current = ActiveRunner;
                if (current != null && current.State == RunnerState.Running)
                {
                    SwitchingTo = wanted;
                    if (!current.PausePending) savedBody[ActiveLayer] = Actor.CaptureBody();
                    if (!current.RequestPause(PauseGrace))
                    {
                        current.Tick();   // let the line finish; the runner pauses itself at the step boundary
                        if (current.State == RunnerState.Running) return;
                    }
                }
                else if (current != null && current.State == RunnerState.Paused && !savedBody.ContainsKey(ActiveLayer))
                {
                    savedBody[ActiveLayer] = Actor.CaptureBody();
                }

                var previous = ActiveLayer;
                ActiveLayer = wanted;
                SwitchingTo = Layer.None;
                var next = ActiveRunner;
                if (next != null && next.State == RunnerState.Paused)
                {
                    if (savedBody.TryGetValue(wanted, out var body)) Actor.RestoreBody(body);
                    else Actor.ResetBody();
                    savedBody.Remove(wanted);
                    next.Resume();
                }
                else
                {
                    Actor.ResetBody();
                }
                StoryLog.Info($"[Story] director: {previous} -> {wanted}");
                LayerChanged?.Invoke(previous, wanted);
            }

            // 3. run the owner
            ActiveRunner?.Tick();

            // D3-B: the chase moves her body only while the Story layer owns it (an interrupt=story reaction suspends it).
            if (Chase.IsActive)
            {
                if (ActiveLayer == Layer.Story && SwitchingTo == Layer.None) Chase.Tick();
                else Chase.Suspend();
            }
        }

        // ------------------------------------------------------------------ P1-b: body use

        readonly Dictionary<StoryTask, bool> bodyUse = new Dictionary<StoryTask, bool>();

        /// <summary>
        /// P1-b: true when the task (or a task it calls) has a step that needs her body (<see cref="Step.UsesBody"/>).
        /// Offstage, only reactions that need no body may start (e.g. the bed-refused inner voice). Cached per task.
        /// </summary>
        public bool NeedsBody(StoryTask task) => NeedsBody(task, 0);

        bool NeedsBody(StoryTask task, int depth)
        {
            if (task == null) return false;
            if (bodyUse.TryGetValue(task, out bool cached)) return cached;
            bool uses = depth > 16;   // a call cycle: be safe
            if (!uses)
                foreach (var step in task.Steps)
                {
                    if (step is Steps.CallStep call)
                    {
                        if (NeedsBody(Library.Find(call.TaskId), depth + 1)) { uses = true; break; }
                    }
                    else if (step.UsesBody) { uses = true; break; }
                }
            bodyUse[task] = uses;
            return uses;
        }

        // ------------------------------------------------------------------ debug controls

        /// <summary>
        /// R1 (debug panel): end the running free-time block now — "contact" (as if the player found her) or "timeout"
        /// (the clock jumps to the end hour and she comes to find the player). False when no block runs.
        /// </summary>
        public bool RequestFreeTimeEnd(bool timeout)
        {
            if (Board.GetString(FreeTime.ActiveKey).Length == 0) return false;
            Board.SetSystem(FreeTime.RequestKey, StoryValue.From(timeout ? FreeTime.RequestTimeout : FreeTime.RequestContact));
            StoryLog.Info($"[Story] debug: free time '{Board.GetString(FreeTime.ActiveKey)}' -> {(timeout ? "time-out" : "contact")}");
            return true;
        }

        /// <summary>Skip the current step of the layer that owns the body.</summary>
        public bool SkipStep() => ActiveRunner != null && ActiveRunner.SkipStep();

        /// <summary>Restart the owner's current task from its first step.</summary>
        public bool RestartCurrent()
        {
            var r = ActiveRunner;
            if (r == null || r.Task == null) return false;
            completed.Remove(r.Task.Id);
            StartTask(r, r.Task);
            return true;
        }

        /// <summary>Abort the current story task (a once task counts as done) and force-start the next story task in order.</summary>
        public StoryTask NextStoryTask()
        {
            var cur = Story.Task;
            int index = cur != null ? Library.Tasks.IndexOf(cur) : -1;
            if (cur != null && Story.IsActive)
            {
                Story.Abort();
                if (cur.Once) completed.Add(cur.Id);
            }
            int n = Library.Tasks.Count;
            for (int k = 1; k <= n; k++)
            {
                var t = Library.Tasks[((index + k) % n + n) % n];
                if (t.Priority != TaskPriority.Story || (t.Once && completed.Contains(t.Id))) continue;
                StartTask(Story, t);
                return t;
            }
            StoryLog.Info("[Story] NextStoryTask: no more story tasks.");
            return null;
        }

        /// <summary>Start a task by id on its own layer now (ignores when / once / cooldown).</summary>
        public bool StartTaskById(string id)
        {
            var t = Library.Find(id);
            if (t == null) { StoryLog.Warn($"[Story] no task '{id}'."); return false; }
            var runner = t.Priority == TaskPriority.Story ? Story : t.Priority == TaskPriority.Reaction ? Reaction : Routine;
            if (runner == Routine) ParkRoutineProvider(t);   // a hand-started routine task would be replaced at once otherwise
            StartTask(runner, t);
            return true;
        }

        // ------------------------------------------------------------------ S-D: hand-started routine tasks

        Func<StoryTask> parkedRoutineProvider;
        StoryTask handStartedRoutine;

        /// <summary>S-D: the routine provider is parked while a routine task started by hand (debug jump / by id) runs.</summary>
        public bool RoutineProviderParked => parkedRoutineProvider != null;

        /// <summary>
        /// S-D (Day 3 "she just stands there"): a routine task started by hand used to set <see cref="RoutineProvider"/> to null for good,
        /// so after one debug jump to a routine-priority task the daily routine never ran again (Day 3+ included). Now the provider is
        /// parked and comes back as soon as that task ends (finished, aborted or replaced).
        /// </summary>
        void ParkRoutineProvider(StoryTask task)
        {
            if (RoutineProvider != null) parkedRoutineProvider = RoutineProvider;
            RoutineProvider = null;
            handStartedRoutine = task;
        }

        void RestoreRoutineProvider(string why)
        {
            handStartedRoutine = null;
            if (parkedRoutineProvider == null) return;
            if (RoutineProvider == null) RoutineProvider = parkedRoutineProvider;
            parkedRoutineProvider = null;
            StoryLog.Info($"[Story] routine provider back: {why}.");
        }

        /// <summary>
        /// P0 wrap-up (debug panel "Jump To Task"): abort every running task (TaskRunner rules: the current step exits as
        /// interrupted, the body is reset) and start the story task from its first step. With prepare:
        ///   1. tasks of the same file from the target on are no longer "done", and the bool keys their set steps write
        ///      go back to their var defaults (so jumping back replays the chain);
        ///   2. once story tasks of the same file before the target count as done (they do not start again); P1-b: so do
        ///      the once story tasks of files loaded before the target's file (earlier days: jumping into Day 2 must not
        ///      restart Day 1 beats afterwards);
        ///   3. the target's when condition is made true with the fewest bool key changes.
        /// Returns a one-line summary (null when the task does not exist).
        /// </summary>
        public string JumpToTask(string id, bool prepare = true)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (LoadCheckpoint?.Invoke(id) == true) return id + " · 精确快照";
#endif
            var target = Library.Find(id);
            if (target == null) { StoryLog.Warn($"[Story] jump: no task '{id}'."); return null; }
            AbortAll();
            var notes = new List<string>();
            if (prepare && target.Priority == TaskPriority.Story)
            {
                int at = Library.Tasks.IndexOf(target);
                // P1-b: file order = order of first appearance in the library (the scripts' load order).
                var fileOrder = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var t in Library.Tasks)
                    if (t.File != null && !fileOrder.ContainsKey(t.File)) fileOrder[t.File] = fileOrder.Count;
                int targetFile = target.File != null && fileOrder.TryGetValue(target.File, out int tf) ? tf : -1;
                var defaults = new Dictionary<string, StoryValue>(StringComparer.Ordinal);
                foreach (var v in Library.Vars) defaults[v.Key] = v.Default;
                int reset = 0, done = 0;
                for (int i = 0; i < Library.Tasks.Count; i++)
                {
                    var t = Library.Tasks[i];
                    if (t.Priority != TaskPriority.Story) continue;
                    if (t.File != target.File)
                    {
                        // P1-b: earlier files (earlier days) count as played.
                        if (t.Once && t.File != null && fileOrder.TryGetValue(t.File, out int fi) && fi < targetFile && completed.Add(t.Id)) done++;
                        continue;
                    }
                    if (i >= at)
                    {
                        completed.Remove(t.Id);
                        foreach (var s in t.Steps)
                            if (s is Steps.SetStep set && set.Value.Kind == StoryValueKind.Bool &&
                                defaults.TryGetValue(set.Key, out var d) && !Board.Get(set.Key).Equals(d))
                            {
                                Board.Set(set.Key, d);
                                reset++;
                            }
                    }
                    else if (t.Once && completed.Add(t.Id)) done++;
                }
                var flips = WaitInspector.SolveCondition(target.When, Board);
                if (flips != null)
                    foreach (var kv in flips)
                    {
                        var value = StoryValue.From(kv.Value);
                        if (SignalMemory.IsSystemKey(kv.Key)) Board.SetSystem(kv.Key, value);
                        else Board.Set(kv.Key, value);
                        notes.Add($"{kv.Key}={(kv.Value ? "true" : "false")}");
                    }
                else if (target.When != null) notes.Add($"when '{target.When}' left as is");
                notes.Insert(0, $"{done} earlier task(s) marked done, {reset} key(s) reset");
            }
            else
            {
                completed.Remove(target.Id);
            }
            var runner = RunnerOf(target.Priority == TaskPriority.Story ? Layer.Story : target.Priority == TaskPriority.Reaction ? Layer.Reaction : Layer.Routine);
            if (runner == Routine) ParkRoutineProvider(target);
            StartTask(runner, target);
            string summary = $"近似 · jump to '{target.Id}'" + (notes.Count > 0 ? ": " + string.Join(", ", notes) : "");
            StoryLog.Info("[Story] " + summary);
            return summary;
        }

        /// <summary>P3a (debugStart, P3b save): treat a once task as already done.</summary>
        public bool MarkCompleted(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            completed.Add(id);
            return Library.Find(id) != null;
        }

        /// <summary>
        /// P3a hot reload: abort every running task, switch to the new library and let the layers pick again.
        /// Blackboard, completed once tasks and cooldowns are kept.
        /// </summary>
        public void Reload(StoryLibrary library)
        {
            if (library == null) throw new ArgumentNullException(nameof(library));
            AbortAll();
            Library = library;
            bodyUse.Clear();
            Story.Library = library;
            Reaction.Library = library;
            Routine.Library = library;
            StoryLog.Info($"[Story] director: reloaded ({library.Tasks.Count} task(s)); completed once tasks kept: {completed.Count}");
        }

        /// <summary>
        /// P3b: abort every running task, drop pending triggers and saved bodies and give the body back
        /// (the layers pick their tasks again on the next Tick). Once / cooldown history is kept.
        /// </summary>
        public void AbortAll() => AbortAll(false);

        /// <summary>
        /// Variant used when an immediate unseen warp follows (e.g. Day 2 early escape while offstage):
        /// skips ComeOnstage when <paramref name="keepOffstage"/> is true so she does not pop visible before warping.
        /// </summary>
        public void AbortAll(bool keepOffstage)
        {
            Chase.Stop("director abort");   // D3-B
            Story.Abort();
            Reaction.Abort();
            Routine.Abort();
            // P1-b: a jump / load / reload starts from a visible body (an offstage beat hides her again itself).
            if (!keepOffstage && Actor is IStageActor stage && (stage.IsOffstage || stage.OffstagePending))
            {
                stage.ComeOnstage();
                StoryLog.Info("[Story] director: she comes back on stage (tasks aborted).");
            }
            triggers.Clear();
            savedBody.Clear();
            Bedtime.Stop(Board);   // R2-P1: a jump / load starts without a running bedtime count
            var previous = ActiveLayer;
            ActiveLayer = Layer.None;
            SwitchingTo = Layer.None;
            Actor.ResetBody();
            if (previous != Layer.None) LayerChanged?.Invoke(previous, Layer.None);
        }

        /// <summary>P3b (save): seconds left on every running cooldown (tasks with cooldown > 0 only).</summary>
        public Dictionary<string, double> CooldownsLeft()
        {
            var result = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var t in Library.Tasks)
            {
                double left = CooldownLeft(t);
                if (left > 0.01) result[t.Id] = left;
            }
            return result;
        }

        /// <summary>
        /// P3b (load): replace the once-completed set and the cooldowns. Running tasks are aborted first (call this
        /// before starting anything); cooldown remainders become "ended N seconds ago".
        /// </summary>
        public void RestoreProgress(IEnumerable<string> completedIds, IDictionary<string, double> cooldownLeft)
        {
            AbortAll();
            ApproximateStage = DailyAfterSeek = false;
            localRewardLedger.Clear();
            Board.ClearStageAssumptions();
            completed.Clear();
            lastEnded.Clear();
            if (completedIds != null)
                foreach (var id in completedIds)
                    if (!string.IsNullOrEmpty(id)) completed.Add(id);
            if (cooldownLeft == null) return;
            foreach (var kv in cooldownLeft)
            {
                var t = Library.Find(kv.Key);
                if (t == null || t.Cooldown <= 0 || kv.Value <= 0) continue;
                lastEnded[kv.Key] = Actor.Now - Math.Max(0.0, t.Cooldown - kv.Value);
            }
        }

        /// <summary>Seconds left on a task's cooldown (0 = ready).</summary>
        public double CooldownLeft(StoryTask t)
        {
            if (t.Cooldown <= 0 || !lastEnded.TryGetValue(t.Id, out double end)) return 0;
            return Math.Max(0, t.Cooldown - (Actor.Now - end));
        }
    }
}
