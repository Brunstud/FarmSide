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
        public string id;
        public string label;
        public bool optional;
        public string signal;
        [NonSerialized] public bool done;
    }

    // One group of tasks and the note that lists them. Report(group, id) marks one done.
    public class TaskTracker : MonoBehaviour
    {
        public string groupId;
        public string title;
        public List<TaskEntry> tasks = new List<TaskEntry>();
        public string allDoneEvent;
        public string allDoneMessage;
        public TMP_Text board;
        public FeedbackPlayer tick;
        public bool hideUndone;
        public Renderer paper;

        static readonly Dictionary<string, TaskTracker> groups = new Dictionary<string, TaskTracker>();
        Color ink;

        // from day_tick:<n>
        public static int Day { get; private set; } = 1;
        public static event Action NewDay;
        static int awakeFrame = -1;

        void Awake()
        {
            if (awakeFrame != Time.frameCount) { awakeFrame = Time.frameCount; Day = 1; }
            groups[groupId] = this;
            if (board != null) ink = board.color;
            Refresh();
        }

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        public static void Report(string groupId, string taskId)
        {
            if (groups.TryGetValue(groupId, out var tracker) && tracker != null) tracker.Complete(taskId);
        }

        void OnGameEvent(string id)
        {
            if (id.StartsWith("day_tick:"))
            {
                if (!int.TryParse(id.Substring(9), out int n) || n <= Day) return;
                Day = n;
                NewDay?.Invoke();
                return;
            }
            var task = tasks.Find(t => "task_done:" + t.id == id);
            if (task != null && !task.done) MarkDone(task, false);
        }

        public static void ResetTask(string taskId)
        {
            foreach (var tracker in groups.Values)
            {
                if (tracker == null) continue;
                var task = tracker.tasks.Find(t => t.id == taskId);
                if (task == null || !task.done) continue;
                task.done = false;
                tracker.Refresh();
            }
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
            if (raise && !string.IsNullOrEmpty(task.signal)) GameEvents.Raise(task.signal);
            if (tick != null) tick.Play();
            if (tasks.TrueForAll(t => t.done || t.optional) && allDoneEvent != "") GameEvents.Raise(allDoneEvent);
            Refresh();
        }

        public void Refresh()
        {
            if (board == null) return;
            bool contrast = HintPanel.HighContrast && paper != null;
            board.color = contrast ? Color.white : ink;
            if (paper != null)
            {
                var block = new MaterialPropertyBlock();
                if (contrast) block.SetColor("_BaseColor", Color.black);
                paper.SetPropertyBlock(block);
            }
            string found = contrast ? "<color=#ffe61a>" : "<color=#7a2a1a>";
            string green = contrast ? "<color=#ffe61a>" : "<color=#3a7a3a>";
            int count = 0;
            var sb = new StringBuilder("<b>" + title + "</b>\n");
            foreach (var t in tasks)
            {
                if (t.done) count++;
                if (hideUndone) sb.Append(t.done ? found + t.label + "</color>\n" : "- ???\n");
                else sb.Append(t.done ? green + "<s>" + t.label + "</s>  done</color>\n" : "- " + t.label + "\n");
            }
            sb.Append("\n<b>" + count + " / " + tasks.Count + (hideUndone ? " found" : " done") + "</b>");
            if (tasks.TrueForAll(t => t.done || t.optional)) sb.Append("\n" + green + allDoneMessage + "</color>");
            board.text = sb.ToString();
        }
    }
}
