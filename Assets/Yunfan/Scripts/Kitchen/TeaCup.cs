using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// Cup that has to be filled with boiling water from the kettle. Cold water is refused with a hint.
    /// When full the empty-cup model is swapped for the full one and the task is reported.
    /// </summary>
    [RequireComponent(typeof(PourReceiver))]
    public class TeaCup : MonoBehaviour
    {
        public float fillSeconds = 2f;
        public GameObject emptyVisual;
        public GameObject fullVisual;
        public LoopFeedback steam;
        public FeedbackPlayer doneFeedback;
        public string taskGroup;
        public string taskId;

        public bool IsFull { get; private set; }

        PourReceiver receiver;
        float fill;

        void Awake()
        {
            receiver = GetComponent<PourReceiver>();
            if (fullVisual != null) fullVisual.SetActive(false);
        }

        void OnEnable() { receiver.Received += OnReceived; }
        void OnDisable() { receiver.Received -= OnReceived; }

        void OnReceived(PourSource source, float seconds)
        {
            if (IsFull) return;
            if (source.contentId == Kettle.ColdWater)
            {
                HintToast.Error("The water is still cold. Boil it on the stove first.", transform.position);
                return;
            }
            if (source.contentId != Kettle.HotWater) return;
            fill += seconds / fillSeconds;
            if (fill < 1f) return;
            IsFull = true;
            if (emptyVisual != null) emptyVisual.SetActive(false);
            if (fullVisual != null) fullVisual.SetActive(true);
            if (steam != null) steam.SetActive(true);
            if (doneFeedback != null) doneFeedback.Play();
            TaskTracker.Report(taskGroup, taskId);
        }
    }
}
