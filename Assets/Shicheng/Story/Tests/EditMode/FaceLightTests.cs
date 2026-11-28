using System.Collections.Generic;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public sealed class FaceLightTests
    {
        sealed class RecordingPropertySink : IFaceLightPropertySink
        {
            public readonly Dictionary<string, FaceLightRgba> Colors = new Dictionary<string, FaceLightRgba>();
            public bool BoundBaseMapAsEmission;

            public void SetLinearColor(string propertyName, FaceLightRgba linearColor) => Colors[propertyName] = linearColor;
            public void BindBaseMapAsEmission() => BoundBaseMapAsEmission = true;
        }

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

        [Test]
        public void CeilingClampsHighLuminanceBelowKMinAndPreservesLowLight()
        {
            const float lower = 0.35f, upper = 1.2f, min = 0.65f, max = 1.15f, ceiling = 1.0f;

            // Moderate / low luminance stays within [min, max] and is not over-clamped.
            float lowScale = FaceLightMath.TargetScale(FaceLightMode.Auto, 0.1f, lower, upper, min, max, 1f, ceiling);
            Assert.That(lowScale, Is.GreaterThan(1f).And.AtMost(max));
            Assert.That(FaceLightMath.TargetScale(FaceLightMode.Auto, 0.8f, lower, upper, min, max, 1f, ceiling), Is.EqualTo(1f));

            // Bright noon / indoor additional lights push Y > ceiling: scale clamps so Y * k <= ceiling (and below kMin when Y > ceiling / kMin).
            float moderateBright = FaceLightMath.TargetScale(FaceLightMode.Auto, 1.5f, lower, upper, min, max, 1f, ceiling);
            Assert.That(1.5f * moderateBright, Is.LessThanOrEqualTo(ceiling + 1e-5f));
            foreach (float y in new[] { 2.5f, 5.0f, 12.0f })
            {
                float clamped = FaceLightMath.TargetScale(FaceLightMode.Auto, y, lower, upper, min, max, 1f, ceiling);
                Assert.That(clamped, Is.LessThan(min));
                Assert.That(y * clamped, Is.LessThanOrEqualTo(ceiling + 1e-5f));
            }

            // Extreme luminance bottoms out safely at CeilingMinScale instead of zero.
            float extreme = FaceLightMath.TargetScale(FaceLightMode.Auto, 100f, lower, upper, min, max, 1f, ceiling);
            Assert.That(extreme, Is.EqualTo(FaceLightMath.CeilingMinScale));

            // Fixed mode also respects ceiling, while Off remains neutral 1.0.
            float fixedClamped = FaceLightMath.TargetScale(FaceLightMode.Fixed, 4f, lower, upper, min, max, 1f, ceiling);
            Assert.That(fixedClamped, Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(FaceLightMath.TargetScale(FaceLightMode.Off, 10f, lower, upper, min, max, 1f, ceiling), Is.EqualTo(1f));
        }

        [Test]
        public void PropertyWriterScalesColorsAddsLiftAndSkipsNeutral()
        {
            var baseLinear = new FaceLightRgba(0.8f, 0.6f, 0.5f, 0.9f);
            var shadeLinear = new FaceLightRgba(0.7f, 0.5f, 0.4f, 1f);
            var blackEmission = new FaceLightRgba(0f, 0f, 0f, 1f);

            var neutralSink = new RecordingPropertySink();
            Assert.That(FaceLightMath.TryWriteProperties(neutralSink, baseLinear, shadeLinear, blackEmission, 1f, 0f), Is.False);
            Assert.That(neutralSink.Colors, Is.Empty);

            var brightSink = new RecordingPropertySink();
            Assert.That(FaceLightMath.TryWriteProperties(brightSink, baseLinear, shadeLinear, blackEmission, 0.4f, 0f), Is.True);
            Assert.That(brightSink.BoundBaseMapAsEmission, Is.False);
            Assert.That(brightSink.Colors[FaceLightMath.ColorProperty].R, Is.EqualTo(0.32f).Within(1e-5f));
            Assert.That(brightSink.Colors[FaceLightMath.ColorProperty].A, Is.EqualTo(0.9f).Within(1e-5f));
            Assert.That(brightSink.Colors[FaceLightMath.ShadeColorProperty].G, Is.EqualTo(0.20f).Within(1e-5f));
            Assert.That(brightSink.Colors[FaceLightMath.EmissionColorProperty].R, Is.EqualTo(0f).Within(1e-5f));

            var darkSink = new RecordingPropertySink();
            Assert.That(FaceLightMath.TryWriteProperties(darkSink, baseLinear, shadeLinear, blackEmission, 1.1f, 0.05f), Is.True);
            Assert.That(darkSink.BoundBaseMapAsEmission, Is.True);
            Assert.That(darkSink.Colors[FaceLightMath.EmissionColorProperty].R, Is.EqualTo(0.05f).Within(1e-5f));
            Assert.That(darkSink.Colors[FaceLightMath.EmissionColorProperty].G, Is.EqualTo(0.05f).Within(1e-5f));
            Assert.That(darkSink.Colors[FaceLightMath.EmissionColorProperty].B, Is.EqualTo(0.05f).Within(1e-5f));
        }
    }
}
