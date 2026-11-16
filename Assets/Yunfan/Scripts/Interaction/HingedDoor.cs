using System;
using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// A physical door on a HingeJoint (fridge, wardrobe, room door) that the player pulls open by
    /// grabbing it. Ignores collisions with its own frame and reports when it opens and closes.
    /// </summary>
    [RequireComponent(typeof(HingeJoint))]
    public class HingedDoor : MonoBehaviour
    {
        [Tooltip("Colliders of the frame the door is mounted in; the door passes through them.")]
        public Collider[] frameColliders;
        [Tooltip("Angle from the closed position above which the door counts as open.")]
        public float openAngle = 25f;
        public FeedbackPlayer openFeedback;
        public FeedbackPlayer closeFeedback;

        public event Action<bool> OpenChanged;

        public bool IsOpen { get; private set; }
        public float AbsAngle => Mathf.Abs(joint.angle);

        HingeJoint joint;

        void Awake()
        {
            joint = GetComponent<HingeJoint>();
        }

        void Start()
        {
            if (frameColliders == null) return;
            var own = GetComponentsInChildren<Collider>();
            foreach (var f in frameColliders)
            {
                if (f == null) continue;
                foreach (var c in own) Physics.IgnoreCollision(c, f, true);
            }
        }

        void Update()
        {
            float a = AbsAngle;
            bool open = IsOpen ? a > openAngle * 0.4f : a > openAngle;
            if (open == IsOpen) return;
            IsOpen = open;
            var fb = open ? openFeedback : closeFeedback;
            if (fb != null) fb.Play();
            if (open) TutorialPopup.CompleteFor(this);
            OpenChanged?.Invoke(open);
        }
    }
}
