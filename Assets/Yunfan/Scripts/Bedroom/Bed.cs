using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Grip the pillow: every time it raises player_in_bed:<day>, the story decides whether you sleep.
    // The old day 1 event is still raised once, at night after the indoor chores.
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
            if (sleepFeedback != null) sleepFeedback.Play();
            GameEvents.Raise("player_in_bed:" + TaskTracker.Day);
            if (slept || !choresDone || !IsNight()) return;
            slept = true;
            GameEvents.Raise(sleepEvent);
        }
    }
}
