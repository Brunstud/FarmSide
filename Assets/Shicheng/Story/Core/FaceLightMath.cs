using System;

namespace FarmSide.Story
{
    public enum FaceLightMode { Auto, Fixed, Off }

    public static class FaceLightMath
    {
        public static float TargetScale(FaceLightMode mode, float y, float lower, float upper,
            float kMin, float kMax, float fixedScale)
        {
            if (mode == FaceLightMode.Off) return 1f;
            if (mode == FaceLightMode.Fixed) return Math.Max(kMin, Math.Min(kMax, fixedScale));
            if (y < lower) return 1f + (kMax - 1f) * LowWeight(y, lower);
            if (y > upper) return 1f - (1f - kMin) * Knee(1f - upper / y);
            return 1f;
        }

        public static float LowWeight(float y, float lower) => lower > 0f ? Knee(1f - y / lower) : 0f;

        public static float Smooth(float current, float target, float deltaSeconds, float timeConstant)
        {
            if (deltaSeconds <= 0f) return current;
            if (timeConstant <= 0f) return target;
            float weight = 1f - (float)Math.Exp(-deltaSeconds / timeConstant);
            return current + (target - current) * weight;
        }

        static float Knee(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }
    }
}
