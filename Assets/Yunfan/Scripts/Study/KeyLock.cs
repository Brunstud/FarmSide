using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // A slot that needs one object (key in the door lock, fuse in the fuse box) before its
    // handle does anything. Sits on the slot's trigger collider.
    public class KeyLock : MonoBehaviour
    {
        public string requiredTool;
        public GameObject placed;       // the key or fuse shown in the slot once it's in
        public TurnHandle handle;
        public Rigidbody door;          // set free when opened
        public Vector3 push;            // world impulse on the door, applied at pushAt
        public Transform pushAt;
        public GameObject[] switchOn;
        public GameObject[] switchOff;  // e.g. the false wall over the cellar doorway
        public string missingHint;
        public string insertedMessage;
        public string openMessage;
        public string taskGroup;
        public string taskId;
        public string openEvent;
        public string tamperEvent;      // raised when the handle is tried without the key
        public FeedbackPlayer insertFeedback;
        public FeedbackPlayer openFeedback;

        bool inserted, open;
        XRGrabInteractable used;

        void Awake()
        {
            handle.Toggled += on => { if (on) TryOpen(); };
        }

        void OnTriggerEnter(Collider other)
        {
            var tool = other.GetComponentInParent<Tool>();
            if (inserted || tool == null || !tool.IsHeld || tool.toolId != requiredTool) return;
            inserted = true;
            used = tool.GetComponent<XRGrabInteractable>();
            placed.SetActive(true);
            insertFeedback.Play();
            if (handle.IsOn) TryOpen();
            else HintPanel.Toast(insertedMessage, transform.position, false);
        }

        void Update()
        {
            // take it out of the hand, outside the trigger callback
            if (used == null) return;
            if (used.isSelected) used.interactionManager.CancelInteractableSelection((IXRSelectInteractable)used);
            used.gameObject.SetActive(false);
            used = null;
        }

        void TryOpen()
        {
            if (open) return;
            if (!inserted)
            {
                HintPanel.Toast(missingHint, handle.transform.position);
                if (!string.IsNullOrEmpty(tamperEvent)) GameEvents.Raise(tamperEvent);
                return;
            }
            open = true;
            openFeedback.Play();
            HintPanel.Toast(openMessage, handle.transform.position, false);
            TutorialPopup.CompleteFor(this);
            if (door != null) Release(door, push, pushAt.position);
            foreach (var go in switchOn) go.SetActive(true);
            foreach (var go in switchOff) go.SetActive(false);
            if (taskId != "") TaskTracker.Report(taskGroup, taskId);
            if (openEvent != "") GameEvents.Raise(openEvent);
        }

        // A locked door is a kinematic body with its grab switched off.
        public static void Release(Rigidbody door, Vector3 push, Vector3 at)
        {
            door.isKinematic = false;
            door.GetComponent<XRGrabInteractable>().enabled = true;
            var tip = door.GetComponent<TutorialPopup>();
            if (tip != null) tip.enabled = true;
            door.AddForceAtPosition(push, at, ForceMode.Impulse);
        }
    }
}
