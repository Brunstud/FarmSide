using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Grip the pillow to sleep. Only works at night after the day's indoor chores;
    // otherwise it explains why. We only raise the event, Main's TimeRules moves the clock.
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class Bed : MonoBehaviour
    {
        public string requiredEvent = "task_done:indoor_day1";
        public string sleepEvent = "task_done:sleep_day1";
        public float nightFrom = 18f;
        public float nightTo = 5f;
        public FeedbackPlayer sleepFeedback;

        bool choresDone, slept;

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        void OnGameEvent(string id)
        {
            if (id == requiredEvent) choresDone = true;
        }

        void Awake()
        {
            GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => TrySleep());
        }

        bool IsNight()
        {
            if (GameClock.I == null) return false;
            float h = GameClock.I.hour;
            return h >= nightFrom || h < nightTo;
        }

        void TrySleep()
        {
            TutorialPopup.CompleteFor(this);
            if (slept)
            {
                HintPanel.Toast("You can't get back to sleep now.", transform.position);
                return;
            }
            if (!choresDone)
                HintPanel.Toast("You can't sleep yet. Today's list is in the dresser drawer.", transform.position);
            else if (!IsNight())
                HintPanel.Toast("It's still daytime. Go and help her outside first.", transform.position);
            else
            {
                slept = true;
                if (sleepFeedback != null) sleepFeedback.Play();
                HintPanel.Toast("Good night...", transform.position, false);
                GameEvents.Raise(sleepEvent);
            }
        }
    }
}
