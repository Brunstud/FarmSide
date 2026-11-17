using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // The first grab reports a task (pick up the list, put on the work clothes).
    // With consume ticked the object is used up and disappears.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class GrabReport : MonoBehaviour
    {
        public string taskGroup;
        public string taskId;
        public bool consume;
        public string message;
        public FeedbackPlayer feedback;

        XRGrabInteractable grab;
        bool reported, pendingConsume;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.selectEntered.AddListener(_ => Grabbed());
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
            // let go of it first, outside the select callback
            if (!pendingConsume) return;
            pendingConsume = false;
            if (grab.isSelected) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            gameObject.SetActive(false);
        }
    }
}
