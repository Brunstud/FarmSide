using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>U-A: the NPC subtitle leans toward the player's head (pure maths of NpcSubtitleAnchor's pitch).</summary>
    public class SubtitleTiltTests
    {
        [Test]
        public void PitchFollowsTheHeadHeightWithinTheLimitsAndSmooths()
        {
            var text = new Vector3(0f, 1.1f, 0f);
            // head level with the text: upright
            Assert.AreEqual(0f, SubtitleTilt.Elevation(text, new Vector3(0f, 1.1f, 2f), 25f, 25f), 1e-4f);
            // head 1 m above at 1 m: 45 degrees, clamped to the upward limit
            Assert.AreEqual(25f, SubtitleTilt.Elevation(text, new Vector3(0f, 2.1f, 1f), 25f, 25f), 1e-4f);
            // a gentle rise: the exact elevation (tan = 0.5 / 2)
            Assert.AreEqual(Mathf.Atan2(0.5f, 2f) * Mathf.Rad2Deg, SubtitleTilt.Elevation(text, new Vector3(2f, 1.6f, 0f), 25f, 25f), 1e-3f);
            // head below the text: negative, own (smaller) downward limit
            Assert.AreEqual(-10f, SubtitleTilt.Elevation(text, new Vector3(0f, 0f, 1f), 10f, 25f), 1e-4f);
            // directly above: the limit, never NaN; same point: 0
            Assert.AreEqual(25f, SubtitleTilt.Elevation(text, text + Vector3.up * 3f, 25f, 25f), 1e-4f);
            Assert.AreEqual(0f, SubtitleTilt.Elevation(text, text, 25f, 25f));
            // limits of 0 keep it upright
            Assert.AreEqual(0f, SubtitleTilt.Elevation(text, new Vector3(0f, 3f, 1f), 0f, 0f));

            // smoothing: moves toward the target, never overshoots, snap jumps
            float p = 0f;
            for (int i = 0; i < 5; i++)
            {
                float next = SubtitleTilt.Smooth(p, 20f, 6f, 0.016f);
                Assert.Greater(next, p);
                Assert.LessOrEqual(next, 20f);
                p = next;
            }
            Assert.AreEqual(20f, SubtitleTilt.Smooth(0f, 20f, 6f, 0.016f, snap: true));

            // (Rotation() is Quaternion.Euler(pitch, yaw, 0): native, so not run offline.)
            Assert.Greater(SubtitleTilt.FallCompensation(25f), 1f);
        }
    }
}
