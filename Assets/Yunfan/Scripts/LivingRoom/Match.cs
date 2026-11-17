using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Strike it on the side of the matchbox, then touch something Flammable.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Match : MonoBehaviour
    {
        public Transform head;
        public FeedbackPlayer flame;
        public FeedbackPlayer strikeFeedback;
        public float strikeSpeed = 0.15f;
        public float burnSeconds = 25f;

        public bool IsLit { get; private set; }

        XRGrabInteractable grab;
        Vector3 last;
        float speed, timer;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            last = head.position;
        }

        void Update()
        {
            if (Time.deltaTime <= 0f) return;
            speed = Mathf.Lerp(speed, (head.position - last).magnitude / Time.deltaTime, 0.5f);
            last = head.position;

            // burnt down, or dropped and left lying around
            if (IsLit || !grab.isSelected) timer += Time.deltaTime;
            else timer = 0f;
            if (timer > burnSeconds) Destroy(gameObject);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!grab.isSelected || !other.isTrigger) return;
            if (other.GetComponentInParent<MatchBox>() != null)
            {
                if (!IsLit && speed >= strikeSpeed) Light();
                return;
            }
            var target = other.GetComponentInParent<Flammable>();
            if (target == null || target.IsLit) return;
            if (IsLit) target.Ignite();
            else HintPanel.Toast("The match isn't lit. Strike it on the side of the matchbox first.", transform.position);
        }

        void Light()
        {
            IsLit = true;
            timer = 0f;
            flame.SetLoop(true);
            strikeFeedback.Play();
        }
    }
}
