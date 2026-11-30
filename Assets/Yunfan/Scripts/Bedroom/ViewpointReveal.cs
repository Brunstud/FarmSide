using UnityEngine;

namespace Yunfan
{
    // Reports a find once the player has looked from the right direction. The shader does the hiding.
    public class ViewpointReveal : MonoBehaviour
    {
        public Transform viewpoint;
        public float maxAngle = 20f;
        public float maxDistance;
        public string taskGroup;
        public string taskId;
        public string foundMessage;
        public FeedbackPlayer foundFeedback;

        float readTime;
        bool found;

        void Update()
        {
            var cam = Camera.main;
            if (found || cam == null) return;
            Vector3 toEye = cam.transform.position - transform.position;
            bool view = Vector3.Angle(toEye, viewpoint.position - transform.position) < maxAngle
                        && Vector3.Angle(cam.transform.forward, -toEye) < 35f
                        && (maxDistance <= 0f || toEye.magnitude < maxDistance);
            readTime = view ? readTime + Time.deltaTime : 0f;
            if (readTime < 1f) return;
            found = true;
            if (foundFeedback != null) foundFeedback.Play();
            HintPanel.Toast(foundMessage, transform.position, false);
            TaskTracker.Report(taskGroup, taskId);
        }
    }
}
