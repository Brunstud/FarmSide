using UnityEngine;

namespace Yunfan
{
    // Something that is only found from one direction (the writing read from the pillow,
    // the boarded doorway in the cellar). Hiding the writing is the HiddenInk shader's job;
    // this only notices the player looking from the right angle and reports the find.
    public class ViewpointReveal : MonoBehaviour
    {
        public Transform viewpoint;     // the eye has to be near the line from this object to here
        public float maxAngle = 20f;
        public float maxDistance;       // 0 = any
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
