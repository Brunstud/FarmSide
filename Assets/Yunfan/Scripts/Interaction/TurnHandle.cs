using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Yunfan
{
    /// <summary>
    /// A handle that turns around one axis between two angles while it is held: a tap lever,
    /// a stove knob, a door handle. It is not driven by physics, so it cannot be knocked off.
    /// Lever mode follows the position of the hand around the axis; Twist mode follows the roll of the wrist.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class TurnHandle : MonoBehaviour
    {
        public enum Mode { Lever, Twist }

        public Mode mode = Mode.Lever;
        [Tooltip("Part that rotates. Defaults to this transform.")]
        public Transform pivot;
        [Tooltip("Rotation axis in the pivot's local space.")]
        public Vector3 localAxis = Vector3.up;
        public float minAngle = 0f;
        public float maxAngle = 90f;
        public float startAngle = 0f;
        [Tooltip("Value (0..1) above which the handle counts as on.")]
        [Range(0f, 1f)] public float onThreshold = 0.3f;
        public FeedbackPlayer toggleFeedback;

        /// <summary>Raised when the normalised value changes.</summary>
        public event Action<float> ValueChanged;
        /// <summary>Raised when the handle crosses the on threshold.</summary>
        public event Action<bool> Toggled;

        public float Angle { get; private set; }
        public float Value => Mathf.InverseLerp(minAngle, maxAngle, Angle);
        public bool IsOn { get; private set; }

        XRSimpleInteractable interactable;
        Quaternion restRotation;
        Transform hand;
        Vector3 handLocalRef;
        Vector3 previous;

        void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            if (pivot == null) pivot = transform;
            restRotation = pivot.localRotation;
            localAxis = localAxis.normalized;
            Angle = Mathf.Clamp(startAngle, minAngle, maxAngle);
            Apply();
            IsOn = Value >= onThreshold;
        }

        void OnEnable()
        {
            interactable.selectEntered.AddListener(OnSelectEntered);
            interactable.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            interactable.selectEntered.RemoveListener(OnSelectEntered);
            interactable.selectExited.RemoveListener(OnSelectExited);
            hand = null;
        }

        Vector3 WorldAxis => pivot.TransformDirection(localAxis).normalized;

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            IXRSelectInteractor interactor = args.interactorObject;
            hand = interactor.GetAttachTransform(interactable);
            if (hand == null) hand = interactor.transform;
            if (mode == Mode.Twist)
            {
                // Follow whichever hand axis is most perpendicular to the rotation axis.
                Vector3 axisInHand = hand.InverseTransformDirection(WorldAxis);
                float ax = Mathf.Abs(axisInHand.x), ay = Mathf.Abs(axisInHand.y), az = Mathf.Abs(axisInHand.z);
                handLocalRef = ax <= ay && ax <= az ? Vector3.right : (ay <= az ? Vector3.up : Vector3.forward);
            }
            previous = Sample();
            TutorialPopup.CompleteFor(this);
        }

        void OnSelectExited(SelectExitEventArgs _) { hand = null; }

        Vector3 Sample()
        {
            Vector3 axis = WorldAxis;
            Vector3 v = mode == Mode.Twist
                ? hand.TransformDirection(handLocalRef)
                : hand.position - pivot.position;
            return Vector3.ProjectOnPlane(v, axis);
        }

        void Update()
        {
            if (hand == null) return;
            Vector3 current = Sample();
            if (current.sqrMagnitude < 0.0001f || previous.sqrMagnitude < 0.0001f)
            {
                previous = current;
                return;
            }
            float delta = Vector3.SignedAngle(previous, current, WorldAxis);
            previous = current;
            if (Mathf.Abs(delta) < 0.01f) return;
            SetAngle(Angle + delta);
        }

        public void SetAngle(float angle)
        {
            angle = Mathf.Clamp(angle, minAngle, maxAngle);
            if (Mathf.Approximately(angle, Angle)) return;
            Angle = angle;
            Apply();
            ValueChanged?.Invoke(Value);
            bool on = Value >= onThreshold;
            if (on != IsOn)
            {
                IsOn = on;
                if (toggleFeedback != null) toggleFeedback.Play();
                Toggled?.Invoke(on);
            }
        }

        void Apply()
        {
            pivot.localRotation = restRotation * Quaternion.AngleAxis(Angle, localAxis);
        }
    }
}
