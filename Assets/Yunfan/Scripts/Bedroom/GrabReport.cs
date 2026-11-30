using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // The first grab reports a task. consume hides the object, daily brings it back.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class GrabReport : MonoBehaviour
    {
        public string taskGroup;
        public string taskId;
        public bool consume;
        public bool daily;
        public string message;
        public FeedbackPlayer feedback;

        XRGrabInteractable grab;
        bool reported, pendingConsume;
        Vector3 homePos;
        Quaternion homeRot;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.selectEntered.AddListener(_ => Grabbed());
            homePos = transform.localPosition;
            homeRot = transform.localRotation;
            if (daily) TaskTracker.NewDay += Restore;
        }

        void OnDestroy() { TaskTracker.NewDay -= Restore; }

        void Restore()
        {
            if (!reported) return;
            reported = false;
            transform.SetLocalPositionAndRotation(homePos, homeRot);
            gameObject.SetActive(true);
            TaskTracker.ResetTask(taskId);
        }

        void Grabbed()
        {
            if (reported) return;
            reported = true;
            if (!string.IsNullOrEmpty(message)) HintPanel.Toast(message, transform.position, false);
            if (feedback != null)
            {
                // the sound has to outlive this object
                feedback.transform.SetParent(transform.parent, true);
                feedback.Play();
            }
            TaskTracker.Report(taskGroup, taskId);
            pendingConsume = consume;
        }

        void Update()
        {
            if (!pendingConsume) return;
            pendingConsume = false;
            if (grab.isSelected) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            gameObject.SetActive(false);
        }
    }
}
