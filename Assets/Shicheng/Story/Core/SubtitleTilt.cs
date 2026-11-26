using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// U-A: pure maths of the NPC subtitle pitch. The horizontal facing of NpcSubtitleAnchor is unchanged; on top of it the canvas
    /// tips up or down so a player standing above / below the text still reads it face-on. Angles are degrees; positive = the head is
    /// ABOVE the text (the canvas leans back, its face turns up toward the eyes). Tested in SubtitleTiltTests.
    /// </summary>
    public static class SubtitleTilt
    {
        public const float DefaultMaxUp = 25f;
        public const float DefaultMaxDown = 25f;
        public const float DefaultFollowSpeed = 6f;

        /// <summary>
        /// Elevation (degrees) of <paramref name="head"/> seen from <paramref name="subtitle"/>, clamped to [-maxDown, +maxUp].
        /// Straight above / below (no horizontal distance) gives the limit on that side; identical points give 0.
        /// </summary>
        public static float Elevation(Vector3 subtitle, Vector3 head, float maxDown, float maxUp)
        {
            maxUp = Mathf.Max(0f, maxUp);
            maxDown = Mathf.Max(0f, maxDown);
            float dy = head.y - subtitle.y;
            float dx = head.x - subtitle.x, dz = head.z - subtitle.z;
            float flat = Mathf.Sqrt(dx * dx + dz * dz);
            if (flat < 1e-4f && Mathf.Abs(dy) < 1e-4f) return 0f;
            float angle = Mathf.Atan2(dy, flat) * Mathf.Rad2Deg;
            return Mathf.Clamp(angle, -maxDown, maxUp);
        }

        /// <summary>Frame-rate independent smoothing toward the target (speed in 1/s; speed <= 0 or snap = jump).</summary>
        public static float Smooth(float current, float target, float speed, float dt, bool snap = false)
        {
            if (snap || speed <= 0f) return target;
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * Mathf.Max(0f, dt)));
        }

        /// <summary>
        /// The canvas rotation: the given heading (degrees about Y; the canvas faces AWAY from the viewer, as before) with
        /// the pitch applied. A canvas that faces away tips its forward DOWN when the head is above, i.e. +X euler = +pitch.
        /// </summary>
        public static Quaternion Rotation(float yawDegrees, float pitchDegrees) => Quaternion.Euler(pitchDegrees, yawDegrees, 0f);

        /// <summary>Letters fall along the tilted canvas: the vertical drop of one canvas unit is cos(pitch), so the fall length is divided by it.</summary>
        public static float FallCompensation(float pitchDegrees) => 1f / Mathf.Max(0.5f, Mathf.Cos(pitchDegrees * Mathf.Deg2Rad));
    }
}
