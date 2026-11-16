using System.Text;
using TMPro;
using UnityEngine;

namespace Yunfan
{
    /// <summary>Writes the tasks of a <see cref="TaskTracker"/> and the done / total count onto a text.</summary>
    public class TaskBoard : MonoBehaviour
    {
        public TaskTracker tracker;
        public TMP_Text text;
        public FeedbackPlayer tickFeedback;

        void OnEnable()
        {
            if (tracker != null) tracker.Changed += OnChanged;
            Refresh();
        }

        void OnDisable()
        {
            if (tracker != null) tracker.Changed -= OnChanged;
        }

        void OnChanged()
        {
            Refresh();
            if (tickFeedback != null) tickFeedback.Play();
        }

        void Refresh()
        {
            if (tracker == null || text == null) return;
            var sb = new StringBuilder();
            sb.Append("<b>").Append(tracker.title).Append("</b>\n");
            foreach (var t in tracker.tasks)
            {
                if (t.done) sb.Append("<color=#3a7a3a><s>").Append(t.label).Append("</s>  done</color>\n");
                else sb.Append("- ").Append(t.label).Append('\n');
            }
            sb.Append("\n<b>").Append(tracker.DoneCount).Append(" / ").Append(tracker.Total).Append(" done</b>");
            if (tracker.AllDone && !string.IsNullOrEmpty(tracker.allDoneMessage))
                sb.Append("\n<color=#3a7a3a>").Append(tracker.allDoneMessage).Append("</color>");
            text.text = sb.ToString();
        }
    }
}
