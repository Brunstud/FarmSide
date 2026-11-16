using UnityEngine;

namespace Yunfan
{
    /// <summary>Small set of easing curves used by the feedback and UI animations (input and output 0..1).</summary>
    public static class Ease
    {
        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        /// <summary>Overshoots slightly past 1 before settling.</summary>
        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        /// <summary>0 -> 1 -> 0 bump, fast up and slow down. Used for "punch" scale effects.</summary>
        public static float Punch(float t)
        {
            t = Mathf.Clamp01(t);
            return Mathf.Sin(t * Mathf.PI) * (1f - t);
        }
    }
}
