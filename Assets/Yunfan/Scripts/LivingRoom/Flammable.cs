using UnityEngine;

namespace Yunfan
{
    // Fireplace logs and candle wicks: a burning Match that touches the trigger lights them.
    // With burnDownAfter set, the fire sinks to embers after a while and has to be lit again.
    public class Flammable : MonoBehaviour
    {
        public FeedbackPlayer flame;
        public FeedbackPlayer embers;
        public FeedbackPlayer igniteFeedback;
        public float burnDownAfter;     // seconds, 0 = keeps burning
        public string burnDownHint;
        public string taskGroup;
        public string taskId;
        public string litSignal;        // raised the first time it's lit

        public bool IsLit { get; private set; }

        float litAt;
        bool signalled;

        public bool daily;              // out again every new day (candles)

        void OnEnable() { if (daily) TaskTracker.NewDay += PutOut; }
        void OnDisable() { TaskTracker.NewDay -= PutOut; }

        void PutOut()
        {
            if (!IsLit) return;
            IsLit = false;
            flame.SetLoop(false);
        }

        public void Ignite()
        {
            IsLit = true;
            litAt = Time.time;
            flame.SetLoop(true);
            if (embers != null) embers.SetLoop(false);
            igniteFeedback.Play();
            TutorialPopup.CompleteFor(this);
            TaskTracker.Report(taskGroup, taskId);
            if (signalled || string.IsNullOrEmpty(litSignal)) return;
            signalled = true;
            GameEvents.Raise(litSignal);
        }

        void Update()
        {
            if (!IsLit || burnDownAfter <= 0f || Time.time - litAt < burnDownAfter) return;
            IsLit = false;
            flame.SetLoop(false);
            embers.SetLoop(true);
            HintPanel.Toast(burnDownHint, transform.position, false);
        }
    }
}
