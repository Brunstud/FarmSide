using TMPro;
using UnityEngine;

namespace Yunfan
{
    // Safe keypad. The right code frees the safe door and raises the event the reveal listens for.
    public class Keypad : MonoBehaviour
    {
        public PressButton[] digits;    // index = the digit
        public PressButton clear;
        public string code = "4172";
        public TMP_Text display;
        public Rigidbody door;
        public Vector3 push;
        public Transform pushAt;
        public string wrongHint;
        public string openMessage;
        public string openEvent = "task_done:safe_opened";
        public FeedbackPlayer openFeedback;

        string entered = "";
        bool open;

        void Awake()
        {
            for (int i = 0; i < digits.Length; i++)
            {
                int digit = i;
                digits[i].Pressed += () => Press(digit);
            }
            clear.Pressed += () => { entered = ""; Show(); };
            Show();
        }

        void Press(int digit)
        {
            if (open) return;
            entered += digit;
            Show();
            if (entered.Length < code.Length) return;
            if (entered != code)
            {
                HintPanel.Toast(wrongHint, transform.position);
                entered = "";
                Show();
                return;
            }
            open = true;
            display.text = "OPEN";
            openFeedback.Play();
            HintPanel.Toast(openMessage, transform.position, false);
            KeyLock.Release(door, push, pushAt.position);
            GameEvents.Raise(openEvent);
        }

        void Show()
        {
            display.text = entered.PadRight(code.Length, '-');
        }
    }
}
