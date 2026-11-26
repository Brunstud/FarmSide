using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public sealed class FaceLightTests
    {
        [Test]
        public void SoftKneeIsMonotonicBoundedAndOffIsNeutral()
        {
            const float lower = 0.35f, upper = 1.2f, min = 0.65f, max = 1.15f;
            float Auto(float y) => FaceLightMath.TargetScale(FaceLightMode.Auto, y, lower, upper, min, max, 1f);

            float previous = Auto(0f);
            Assert.That(previous, Is.EqualTo(max));
            Assert.That(Auto(lower), Is.EqualTo(1f));
            Assert.That(Auto(upper), Is.EqualTo(1f));
            for (int i = 1; i <= 600; i++)
            {
                float y = i * 0.01f;
                float k = Auto(y);
                Assert.That(k, Is.InRange(min, previous));
                Assert.That(FaceLightMath.TargetScale(FaceLightMode.Off, y, lower, upper, min, max, max), Is.EqualTo(1f));
                previous = k;
            }
            Assert.That(FaceLightMath.TargetScale(FaceLightMode.Fixed, 0f, lower, upper, min, max, 3f), Is.EqualTo(max));

            float value = min;
            for (int i = 0; i < 20; i++)
            {
                float next = FaceLightMath.Smooth(value, max, 0.1f, 0.5f);
                Assert.That(next, Is.InRange(value, max));
                value = next;
            }
            for (int i = 0; i < 20; i++)
            {
                float next = FaceLightMath.Smooth(value, min, 0.1f, 0.5f);
                Assert.That(next, Is.InRange(min, value));
                value = next;
            }
        }
    }
}
