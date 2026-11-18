using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Handle that turns around one axis while held (tap lever, stove knob).
    // Lever follows where the hand is around the axis, Twist follows the wrist roll.
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class TurnHandle : MonoBehaviour
    {
        public enum Mode { Lever, Twist }

        public Mode mode;
        public Vector3 axis = Vector3.up;   // local
        public float minAngle = 0f;
        public float maxAngle = 90f;
        [Range(0f, 1f)] public float onThreshold = 0.3f;
        public FeedbackPlayer toggleFeedback;

        public event Action<bool> Toggled;
        public bool IsOn { get; private set; }

        XRSimpleInteractable interactable;
        Quaternion rest;
        Transform hand;
        Vector3 handAxis, previous;
        float angle;

        void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            rest = transform.localRotation;
            angle = minAngle;
            interactable.selectEntered.AddListener(OnGrab);
            interactable.selectExited.AddListener(_ => hand = null);
        }

        void OnGrab(SelectEnterEventArgs args)
        {
            hand = args.interactorObject.GetAttachTransform(interactable);
            if (mode == Mode.Twist)
            {
                // track whichever hand axis is most sideways to the knob axis
                Vector3 a = hand.InverseTransformDirection(transform.TransformDirection(axis));
                a = new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z));
                handAxis = a.x <= a.y && a.x <= a.z ? Vector3.right : (a.y <= a.z ? Vector3.up : Vector3.forward);
            }
            previous = Sample();
            TutorialPopup.CompleteFor(this);
        }

        Vector3 Sample()
        {
            Vector3 v = mode == Mode.Twist ? hand.TransformDirection(handAxis) : hand.position - transform.position;
            return Vector3.ProjectOnPlane(v, transform.TransformDirection(axis));
        }

        void Update()
        {
            if (hand == null) return;
            Vector3 current = Sample();
            if (current.sqrMagnitude > 0.0001f && previous.sqrMagnitude > 0.0001f)
            {
                float delta = Vector3.SignedAngle(previous, current, transform.TransformDirection(axis));
                angle = Mathf.Clamp(angle + delta, minAngle, maxAngle);
                transform.localRotation = rest * Quaternion.AngleAxis(angle, axis);
            }
            previous = current;

            bool on = Mathf.InverseLerp(minAngle, maxAngle, angle) >= onThreshold;
            if (on == IsOn) return;
            IsOn = on;
            if (toggleFeedback != null) toggleFeedback.Play();
            Toggled?.Invoke(on);
        }
    }
}
