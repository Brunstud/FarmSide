using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-D (D-18): the world-space task board. A TextMeshPro text showing at most five lines (CommissionBoardText): the open
    /// commissions, done ones with a green check and strikethrough. SocialCoordinator pushes the lines whenever the board
    /// changes. Built by FarmSide/Tools/Build/Story/Add Task Board (prefab Prefabs/TaskBoard, placed at the StoryPoints
    /// "task_board" anchor). Without a board in the scene everything still works: she just hands commissions out by word.
    /// </summary>
    public sealed class TaskBoardView : MonoBehaviour
    {
        [SerializeField] TMP_Text text;

        public TMP_Text Text { get => text; set => text = value; }

        public void Show(IReadOnlyList<CommissionEntry> entries, int maxLines) => ShowText(CommissionBoardText.Format(entries, maxLines));

        /// <summary>I-C: the board text as it is (Day 1-2 fixed list: BoardTaskText).</summary>
        public void ShowText(string value)
        {
            if (text == null) text = GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = value;
        }
    }
}
