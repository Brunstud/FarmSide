using UnityEngine;

namespace Yunfan
{
    // Needs boiling water from the kettle. Swaps to the full cup model when done.
    [RequireComponent(typeof(PourReceiver))]
    public class TeaCup : MonoBehaviour
    {
        public float fillSeconds = 2f;
        public GameObject emptyVisual;
        public GameObject fullVisual;
        public FeedbackPlayer steam;
        public FeedbackPlayer doneFeedback;
        public string taskGroup;
        public string taskId;

        float fill;

        void Awake()
        {
            fullVisual.SetActive(false);
            GetComponent<PourReceiver>().Received += OnReceived;
        }

        void OnReceived(PourSource source, float seconds)
        {
            if (fill >= 1f) return;
            if (source.contentId == Kettle.ColdWater)
                HintPanel.Toast("The water is still cold. Boil it on the stove first.", transform.position);
            if (source.contentId != Kettle.HotWater) return;
            fill += seconds / fillSeconds;
            if (fill < 1f) return;
            SetFull(true);
            doneFeedback.Play();
            TaskTracker.Report(taskGroup, taskId);
        }

        // also for the story: show the cup full, or empty it so it can be filled again
        public void SetFull(bool full)
        {
            fill = full ? 1f : 0f;
            emptyVisual.SetActive(!full);
            fullVisual.SetActive(full);
            steam.SetLoop(full);
        }
    }
}
