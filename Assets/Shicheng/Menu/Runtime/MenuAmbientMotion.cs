using UnityEngine;

namespace FarmSide.Menu
{
    // Cheap looping motion for menu set dressing: the windmill sails spin, the swing sways.
    public sealed class MenuAmbientMotion : MonoBehaviour
    {
        public enum Mode { Spin, Sway }

        [SerializeField] Mode mode = Mode.Sway;
        [SerializeField] Vector3 localAxis = Vector3.right;
        [Tooltip("Spin: degrees per second. Sway: peak angle in degrees.")]
        [SerializeField] float amount = 7f;
        [Tooltip("Sway period in seconds.")]
        [SerializeField, Min(0.1f)] float period = 3.4f;

        Quaternion rest;
        float phase;

        public void Configure(Mode motion, Vector3 axis, float degrees, float seconds)
        {
            mode = motion;
            localAxis = axis;
            amount = degrees;
            period = seconds;
        }

        void Awake()
        {
            rest = transform.localRotation;
            phase = Random.value * period;
        }

        void Update()
        {
            float t = Time.time + phase;
            float angle = mode == Mode.Spin
                ? t * amount % 360f
                // A pushed swing: one main swing plus a slow drift in its height.
                : Mathf.Sin(t * 2f * Mathf.PI / period) * amount * (0.8f + 0.2f * Mathf.Sin(t * 0.21f));
            transform.localRotation = rest * Quaternion.AngleAxis(angle, localAxis);
        }
    }
}
