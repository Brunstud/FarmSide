using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Trigger zone that waits for one object to be put down in it (soup bowl on the table,
    // hand mirror on the mantel). A daily one sends the object home every new day.
    public class PlaceSpot : MonoBehaviour
    {
        public Rigidbody item;
        public string signal;
        public string taskGroup;
        public string taskId;
        public string message;
        public FeedbackPlayer feedback;
        public bool daily;

        bool done;
        Vector3 homePos;
        Quaternion homeRot;

        void Awake()
        {
            homePos = item.transform.position;
            homeRot = item.transform.rotation;
        }

        void OnEnable() { if (daily) TaskTracker.NewDay += SendHome; }
        void OnDisable() { TaskTracker.NewDay -= SendHome; }

        void OnTriggerStay(Collider other)
        {
            if (done || other.attachedRigidbody != item) return;
            var grab = item.GetComponent<XRGrabInteractable>();
            if (grab != null && grab.isSelected) return;
            done = true;
            if (feedback != null) feedback.Play();
            if (!string.IsNullOrEmpty(message)) HintPanel.Toast(message, transform.position, false);
            if (!string.IsNullOrEmpty(signal)) GameEvents.Raise(signal);
            TaskTracker.Report(taskGroup, taskId);
        }

        void SendHome()
        {
            if (!done) return;
            done = false;
            item.linearVelocity = Vector3.zero;
            item.angularVelocity = Vector3.zero;
            item.transform.SetPositionAndRotation(homePos, homeRot);
            TaskTracker.ResetTask(taskId);
        }
    }
}
