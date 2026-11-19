using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// P1 scheduler: one NPC, one task at a time. When the runner is idle it starts the first priority=story task
    /// (in file / declaration order) whose 'when' holds, that is not a completed 'once' task, and whose cooldown
    /// has passed. Reaction / routine tasks are not auto-started yet (P2); they can still be called or started by hand.
    /// Raises "task_done:&lt;id&gt;" through <see cref="Emitted"/> whenever a task finishes normally.
    /// </summary>
    public sealed class StoryScheduler
    {
        public readonly StoryLibrary Library;
        public readonly Blackboard Board;
        public readonly INpcActor Actor;
        public readonly TaskRunner Runner;

        /// <summary>Start eligible story tasks automatically when idle.</summary>
        public bool AutoRun = true;

        /// <summary>Script emits plus task_done:&lt;id&gt;.</summary>
        public event Action<string> Emitted;

        readonly HashSet<string> completed = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, double> lastEnded = new Dictionary<string, double>(StringComparer.Ordinal);

        public IReadOnlyCollection<string> Completed => completed;

        public StoryScheduler(StoryLibrary library, Blackboard board, INpcActor actor)
        {
            Library = library;
            Board = board;
            Actor = actor;
            Runner = new TaskRunner(library, board, actor);
            Runner.Emitted += s => Emitted?.Invoke(s);
            Runner.TaskEnded += OnTaskEnded;
        }

        void OnTaskEnded(StoryTask task, RunnerState state)
        {
            lastEnded[task.Id] = Actor.Now;
            if (state != RunnerState.Finished) return;
            if (task.Once) completed.Add(task.Id);
            Emitted?.Invoke("task_done:" + task.Id);
        }

        public void Tick()
        {
            if (!Runner.IsActive && AutoRun && Actor.IsReady)
            {
                var next = FindEligible();
                if (next != null) Runner.Start(next);
            }
            Runner.Tick();
        }

        public bool IsEligible(StoryTask t)
        {
            if (t.Priority != TaskPriority.Story) return false;
            if (t.Once && completed.Contains(t.Id)) return false;
            if (t.Cooldown > 0 && lastEnded.TryGetValue(t.Id, out double end) && Actor.Now - end < t.Cooldown) return false;
            return t.When == null || t.When.Evaluate(Board);
        }

        public StoryTask FindEligible()
        {
            foreach (var t in Library.Tasks)
                if (IsEligible(t)) return t;
            return null;
        }

        /// <summary>Start a task by id now, ignoring its when / once / cooldown. Aborts the current task.</summary>
        public bool StartTask(string id)
        {
            var t = Library.Find(id);
            if (t == null)
            {
                StoryLog.Warn($"[Story] StartTask: no task '{id}'.");
                return false;
            }
            Runner.Start(t);
            return true;
        }

        /// <summary>Restart the current (or last) task from its first step.</summary>
        public bool RestartCurrent()
        {
            var t = Runner.Task;
            if (t == null) return false;
            completed.Remove(t.Id);
            Runner.Start(t);
            return true;
        }

        /// <summary>
        /// Debug "next task": abort the current task (a 'once' task counts as completed), then force-start the next
        /// story task in declaration order that is not a completed 'once' task, ignoring 'when'.
        /// </summary>
        public StoryTask NextTask()
        {
            var cur = Runner.Task;
            int index = cur != null ? Library.Tasks.IndexOf(cur) : -1;
            if (cur != null && Runner.IsActive)
            {
                Runner.Abort();
                if (cur.Once) completed.Add(cur.Id);
            }

            int n = Library.Tasks.Count;
            for (int k = 1; k <= n; k++)
            {
                var t = Library.Tasks[((index + k) % n + n) % n];
                if (t.Priority != TaskPriority.Story) continue;
                if (t.Once && completed.Contains(t.Id)) continue;
                Runner.Start(t);
                return t;
            }
            StoryLog.Info("[Story] NextTask: no more story tasks.");
            return null;
        }

        /// <summary>Forget completed / cooldown history (e.g. after loading a save or for a fresh test run).</summary>
        public void ResetHistory()
        {
            completed.Clear();
            lastEnded.Clear();
        }
    }
}
