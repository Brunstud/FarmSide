using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    [Serializable]
    public class TaskEntry
    {
        [Tooltip("Lower-case id. Completing the task raises the event task_done:<id>.")]
        public string id;
        [Tooltip("Text shown on the task board.")]
        public string label;
        [NonSerialized] public bool done;
    }

    /// <summary>
    /// Progress of one group of tasks (for example the kitchen chores of day 1).
    /// Interactions report a finished task with <see cref="Report"/>; the tracker raises
    /// task_done:&lt;id&gt; on the shared event bus, and <see cref="allDoneEvent"/> once every task is done.
    /// </summary>
    public class TaskTracker : MonoBehaviour
    {
        public string groupId;
        public string title;
        public List<TaskEntry> tasks = new List<TaskEntry>();
        [Tooltip("Full event id raised when every task in the group is done, e.g. task_done:indoor_day1.")]
        public string allDoneEvent;
        [Tooltip("Line shown on the task board once everything is done.")]
        public string allDoneMessage;

        static readonly Dictionary<string, TaskTracker> groups = new Dictionary<string, TaskTracker>();

        /// <summary>Raised whenever a task of this group changes.</summary>
        public event Action Changed;

        public int DoneCount { get; private set; }
        public int Total => tasks.Count;
        public bool AllDone => Total > 0 && DoneCount >= Total;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { groups.Clear(); }

        public static TaskTracker Find(string groupId)
        {
            groups.TryGetValue(groupId ?? "", out var t);
            return t;
        }

        /// <summary>Marks a task as done. Safe to call more than once and when no tracker exists.</summary>
        public static void Report(string groupId, string taskId)
        {
            var tracker = Find(groupId);
            if (tracker != null) tracker.Complete(taskId);
            else Debug.LogWarning("[Tasks] no tracker for group '" + groupId + "' (task " + taskId + ")");
        }

        void Awake()
        {
            if (!string.IsNullOrEmpty(groupId)) groups[groupId] = this;
        }

        void OnDestroy()
        {
            if (Find(groupId) == this) groups.Remove(groupId);
        }

        public bool IsDone(string taskId)
        {
            foreach (var t in tasks)
                if (t.id == taskId) return t.done;
            return false;
        }

        public void Complete(string taskId)
        {
            foreach (var t in tasks)
            {
                if (t.id != taskId) continue;
                if (t.done) return;
                t.done = true;
                DoneCount++;
                GameEvents.Raise("task_done:" + t.id);
                Changed?.Invoke();
                if (AllDone && !string.IsNullOrEmpty(allDoneEvent)) GameEvents.Raise(allDoneEvent);
                return;
            }
            Debug.LogWarning("[Tasks] group '" + groupId + "' has no task '" + taskId + "'");
        }
    }
}
