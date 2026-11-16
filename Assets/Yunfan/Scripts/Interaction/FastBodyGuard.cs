using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    /// <summary>
    /// Keeps a grabbable from flying through walls, counters and shelves when it is thrown or dropped.
    /// While it moves freely the body uses Continuous Dynamic collision detection (swept, so fast
    /// motion cannot skip thin colliders). While it is held the grab makes the body kinematic, which
    /// only supports the speculative mode, so the mode is switched back for that time.
    /// Also caps the speed so a hard throw stays within what the sweep handles well.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FastBodyGuard : MonoBehaviour
    {
        [Tooltip("Fastest the body may travel when it is not held (m/s).")]
        public float maxSpeed = 8f;

        Rigidbody body;
        XRGrabInteractable grab;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            grab = GetComponent<XRGrabInteractable>();
            Apply();
        }

        void FixedUpdate()
        {
            Apply();
            if (!body.isKinematic && body.linearVelocity.sqrMagnitude > maxSpeed * maxSpeed)
                body.linearVelocity = body.linearVelocity.normalized * maxSpeed;
        }

        void Apply()
        {
            // The grab restores the body a moment after release, so the state is checked every step
            // instead of on the release event.
            bool free = !body.isKinematic && (grab == null || !grab.isSelected);
            var wanted = free ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.ContinuousSpeculative;
            if (body.collisionDetectionMode != wanted) body.collisionDetectionMode = wanted;
        }
    }
}
