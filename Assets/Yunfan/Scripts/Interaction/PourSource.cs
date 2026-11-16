using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    /// <summary>
    /// A held container that pours when it is tilted far enough (kettle, salt shaker, watering can).
    /// The stream falls straight down from the spout; any <see cref="PourReceiver"/> below it is fed.
    /// </summary>
    public class PourSource : MonoBehaviour
    {
        [Tooltip("What comes out, e.g. hot_water, salt. Receivers decide what to do with it.")]
        public string contentId;
        public Transform spout;
        [Tooltip("Angle between this object's up axis and world up above which it pours.")]
        public float tiltAngle = 60f;
        [Tooltip("Only pours while it is held in a hand.")]
        public bool requireHeld = true;
        [Tooltip("Set to false by the owner when the container is empty.")]
        public bool hasContent = true;
        public LoopFeedback streamFeedback;

        /// <summary>Raised every frame while pouring, with the seconds poured.</summary>
        public event Action<float> Pouring;

        public bool IsPouring { get; private set; }
        public bool IsHeld => grab != null && grab.isSelected;
        /// <summary>True when tilted enough, whether or not anything comes out.</summary>
        public bool IsTilted { get; private set; }

        XRGrabInteractable grab;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            if (spout == null) spout = transform;
        }

        void Update()
        {
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            // A little hysteresis so the stream does not flicker at the threshold.
            IsTilted = tilt > (IsTilted ? tiltAngle - 6f : tiltAngle);
            bool pour = IsTilted && hasContent && (!requireHeld || IsHeld);
            if (pour != IsPouring)
            {
                IsPouring = pour;
                if (streamFeedback != null) streamFeedback.SetActive(pour);
                if (pour) TutorialPopup.CompleteFor(this);
            }
            if (!IsPouring) return;

            float dt = Time.deltaTime;
            Pouring?.Invoke(dt);
            Vector3 p = spout.position;
            for (int i = PourReceiver.All.Count - 1; i >= 0; i--)
            {
                var r = PourReceiver.All[i];
                if (r.transform.IsChildOf(transform)) continue;
                if (r.IsUnder(p)) r.Receive(this, dt);
            }
        }
    }
}
