using TMPro;
using UnityEngine;

namespace Yunfan
{
    // Writing that can only be read from one spot (e.g. lying on the bed).
    // Fades in while the head is near the viewpoint and looking at it; counts as a clue once read.
    public class ViewpointReveal : MonoBehaviour
    {
        public Transform viewpoint;
        public float radius = 0.55f;
        public float maxAngle = 35f;
        public TMP_Text text;
        public string taskGroup;
        public string taskId;
        public string foundMessage;
        public FeedbackPlayer foundFeedback;

        Color color;
        float alpha, readTime;
        bool found;

        void Awake()
        {
            color = text.color;
            Apply();
        }

        void Update()
        {
            var cam = Camera.main;
            bool view = cam != null
                        && (cam.transform.position - viewpoint.position).magnitude < radius
                        && Vector3.Angle(cam.transform.forward, transform.position - cam.transform.position) < maxAngle;
            alpha = Mathf.MoveTowards(alpha, view ? 1f : 0f, Time.deltaTime * 1.5f);
            Apply();
            if (found || alpha < 1f) return;
            readTime += Time.deltaTime;
            if (readTime < 1f) return;
            found = true;
            if (foundFeedback != null) foundFeedback.Play();
            HintPanel.Toast(foundMessage, transform.position, false);
            TaskTracker.Report(taskGroup, taskId);
        }

        void Apply()
        {
            var c = color;
            c.a *= alpha;
            text.color = c;
        }
    }
}
