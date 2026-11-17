using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Held container that pours when tilted (kettle, salt shaker).
    public class PourSource : MonoBehaviour
    {
        public string contentId;
        public Transform spout;
        public float tiltAngle = 60f;
        public bool hasContent = true;
        public FeedbackPlayer stream;

        public bool IsPouring { get; private set; }

        XRGrabInteractable grab;

        void Awake() { grab = GetComponent<XRGrabInteractable>(); }

        void Update()
        {
            bool pour = hasContent && grab.isSelected && Vector3.Angle(transform.up, Vector3.up) > tiltAngle;
            if (pour != IsPouring)
            {
                IsPouring = pour;
                stream.SetLoop(pour);
                if (pour) TutorialPopup.CompleteFor(this);
            }
            if (!pour) return;
            foreach (var r in PourReceiver.All)
                if (r.IsUnder(spout.position)) r.Receive(this, Time.deltaTime);
        }
    }
}
