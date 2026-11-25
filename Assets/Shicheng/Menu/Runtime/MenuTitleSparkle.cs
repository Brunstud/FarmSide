using UnityEngine;

namespace FarmSide.Menu
{
    // A small four-point star next to the Revealed title. Breathes slowly between two scales (period well above
    // 1 s, never a strobe) and turns a few degrees. Lives under MenuRevealedProps.revealedOnly, so it only runs
    // while the menu is Revealed.
    public sealed class MenuTitleSparkle : MonoBehaviour
    {
        [Min(1.2f)] public float period = 2.8f;
        [Tooltip("Seconds of delay so the stars do not pulse together.")]
        public float phase;
        [Range(0.2f, 1f)] public float minScale = 0.45f;
        [Tooltip("Rotation swing in degrees.")]
        public float swing = 8f;

        Quaternion baseRotation;
        Vector3 baseScale = Vector3.one;
        bool captured;

        // The authored scale and rotation are the star's full size and resting pose.
        void Capture()
        {
            if (captured) return;
            captured = true;
            baseRotation = transform.localRotation;
            baseScale = transform.localScale;
        }

        void Awake() => Capture();

        void OnDisable()
        {
            if (!captured) return;
            transform.localScale = baseScale;
            transform.localRotation = baseRotation;
        }

        void Update()
        {
            Capture();
            float wave = 0.5f - 0.5f * Mathf.Cos((Time.unscaledTime + phase) * Mathf.PI * 2f / Mathf.Max(1.2f, period));
            transform.localScale = baseScale * Mathf.Lerp(minScale, 1f, wave);
            transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, (wave - 0.5f) * swing);
        }
    }
}
