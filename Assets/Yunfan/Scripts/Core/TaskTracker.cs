using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace Yunfan
{
    [Serializable]
    public class TaskEntry
    {
        public string id;       // raises task_done:<id>
        public string label;
        [NonSerialized] public bool done;
    }

    // One group of tasks (e.g. the day 1 kitchen chores) and the note that lists them.
    // Anything can call TaskTracker.Report(group, id) when a task is finished.
    public class TaskTracker : MonoBehaviour
    {
        public string groupId;
        public string title;
        public List<TaskEntry> tasks = new List<TaskEntry>();
        public string allDoneEvent;
        public string allDoneMessage;
        public TMP_Text board;
        public FeedbackPlayer tick;
        public bool hideUndone;     // clue board: entries not found yet show as ???

        static readonly Dictionary<string, TaskTracker> groups = new Dictionary<string, TaskTracker>();

        void Awake()
        {
            groups[groupId] = this;
            Refresh();
        }

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        public static void Report(string groupId, string taskId)
        {
            if (groups.TryGetValue(groupId, out var tracker) && tracker != null) tracker.Complete(taskId);
        }

        // a line can stand for work finished elsewhere, e.g. the whole kitchen list on the day list
        void OnGameEvent(string id)
        {
            var task = tasks.Find(t => "task_done:" + t.id == id);
            if (task != null && !task.done) MarkDone(task, false);
        }

        void Complete(string taskId)
        {
            var task = tasks.Find(t => t.id == taskId);
            if (task != null && !task.done) MarkDone(task, true);
        }

        void MarkDone(TaskEntry task, bool raise)
        {
            task.done = true;
            if (raise) GameEvents.Raise("task_done:" + task.id);
            if (tick != null) tick.Play();
            if (tasks.TrueForAll(t => t.done) && allDoneEvent != "") GameEvents.Raise(allDoneEvent);
            Refresh();
        }

        void Refresh()
        {
            if (board == null) return;
            int count = 0;
            var sb = new StringBuilder("<b>" + title + "</b>\n");
            foreach (var t in tasks)
            {
                if (t.done) count++;
                if (hideUndone) sb.Append(t.done ? "<color=#7a2a1a>" + t.label + "</color>\n" : "- ???\n");
                else sb.Append(t.done ? "<color=#3a7a3a><s>" + t.label + "</s>  done</color>\n" : "- " + t.label + "\n");
            }
            sb.Append("\n<b>" + count + " / " + tasks.Count + (hideUndone ? " found" : " done") + "</b>");
            if (count == tasks.Count) sb.Append("\n<color=#3a7a3a>" + allDoneMessage + "</color>");
            board.text = sb.ToString();
        }
    }
}
