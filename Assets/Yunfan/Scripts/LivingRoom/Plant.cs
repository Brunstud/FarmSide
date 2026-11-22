using UnityEngine;

namespace Yunfan
{
    // House plant that slowly wilts until it gets watered.
    [RequireComponent(typeof(PourReceiver))]
    public class Plant : MonoBehaviour
    {
        public Transform leaves;
        public float wiltAfter = 45f;
        public float wiltSeconds = 30f;
        public float waterSeconds = 2.5f;
        public FeedbackPlayer dropLeaves;   // loop, runs while wilted
        public FeedbackPlayer doneFeedback;
        public string taskGroup;
        public string taskId;

        static readonly Color Dry = new Color(0.55f, 0.42f, 0.18f);

        Renderer[] parts;
        Vector3 baseScale;
        float wilt, water;
        bool watered;

        void Awake()
        {
            parts = leaves.GetComponentsInChildren<Renderer>();
            baseScale = leaves.localScale;
            GetComponent<PourReceiver>().Received += OnWater;
        }

        void OnEnable() { TaskTracker.NewDay += DryOut; }
        void OnDisable() { TaskTracker.NewDay -= DryOut; }

        // needs watering again every new day
        void DryOut()
        {
            watered = false;
            water = 0f;
            TaskTracker.ResetTask(taskId);
        }

        void OnWater(PourSource source, float seconds)
        {
            if (watered) return;
            water += seconds / waterSeconds;
            if (water < 1f) return;
            watered = true;
            doneFeedback.Play();
            TaskTracker.Report(taskGroup, taskId);
        }

        void Update()
        {
            float target = !watered && Time.timeSinceLevelLoad > wiltAfter ? 1f : 0f;
            float rate = watered ? 0.5f : 1f / wiltSeconds;
            if (wilt == target) return;
            wilt = Mathf.MoveTowards(wilt, target, Time.deltaTime * rate);
            dropLeaves.SetLoop(wilt > 0.5f && !watered);

            // sags and turns brown
            leaves.localScale = Vector3.Scale(baseScale, new Vector3(1f + 0.08f * wilt, 1f - 0.3f * wilt, 1f + 0.08f * wilt));
            var block = new MaterialPropertyBlock();
            foreach (var r in parts)
            {
                block.SetColor("_BaseColor", Color.Lerp(r.sharedMaterial.GetColor("_BaseColor"), Dry, wilt * 0.8f));
                r.SetPropertyBlock(block);
            }
        }
    }
}
