using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Pull the trigger while holding it to spray. Wets any Cleanable in front of the nozzle.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class SprayBottle : MonoBehaviour
    {
        public Transform nozzle;    // sprays along its forward
        public float range = 0.9f;
        public FeedbackPlayer spray;

        void Awake()
        {
            GetComponent<XRGrabInteractable>().activated.AddListener(_ => Spray());
        }

        void Spray()
        {
            spray.Play();
            TutorialPopup.CompleteFor(this);
            var hits = Physics.SphereCastAll(nozzle.position, 0.12f, nozzle.forward, range, ~0, QueryTriggerInteraction.Collide);
            foreach (var hit in hits)
            {
                var target = hit.collider.GetComponentInParent<Cleanable>();
                if (target != null) target.Wet();
            }
        }
    }
}
