using UnityEngine;

namespace Yunfan
{
    // Panel that slides away when the right book is tipped out. Until the clue has been
    // read the book does nothing.
    public class SecretPanel : MonoBehaviour
    {
        public TurnHandle book;
        public Vector3 slide;
        public float seconds = 1.5f;
        public string requiredEvent = "task_done:clue_mirror_note";
        public string lockedHint;
        public string openMessage;
        public string openEvent = "anomaly:secret_opened";
        public string clueEvent = "clue:red_book";
        public FeedbackPlayer openFeedback;

        Vector3 closed;
        bool unlocked, open;
        float t;

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        void OnGameEvent(string id)
        {
            if (id == requiredEvent) unlocked = true;
        }

        void Awake()
        {
            closed = transform.localPosition;
            book.Toggled += OnBook;
        }

        void OnBook(bool tipped)
        {
            if (!tipped || open) return;
            if (!unlocked)
            {
                HintPanel.Toast(lockedHint, book.transform.position, false);
                return;
            }
            open = true;
            openFeedback.Play();
            HintPanel.Toast(openMessage, transform.position, false);
            GameEvents.Raise(openEvent);
            if (clueEvent != "") GameEvents.Raise(clueEvent);
        }

        void Update()
        {
            if (!open || t >= 1f) return;
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            transform.localPosition = closed + slide * Mathf.SmoothStep(0f, 1f, t);
        }
    }
}
