using System;

namespace FarmSide.Story
{
    public enum FaceLightMode { Auto, Fixed, Off }

    public readonly struct FaceLightRgba
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;

        public FaceLightRgba(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public float MaxRgb => Math.Max(R, Math.Max(G, B));
    }

    public interface IFaceLightPropertySink
    {
        void SetLinearColor(string propertyName, FaceLightRgba linearColor);
        void BindBaseMapAsEmission();
    }

    public static class FaceLightMath
    {
        public const float DefaultMaxFaceLuminance = 1.0f;
        public const float CeilingMinScale = 0.05f;
        public const float NeutralTolerance = 0.0001f;

        public const string ColorProperty = "_Color";
        public const string ShadeColorProperty = "_ShadeColor";
        public const string EmissionColorProperty = "_EmissionColor";
        public const string EmissionMapProperty = "_EmissionMap";
        public const string BaseMapProperty = "_MainTex";

        public static float TargetScale(FaceLightMode mode, float y, float lower, float upper,
            float kMin, float kMax, float fixedScale)
        {
            if (mode == FaceLightMode.Off) return 1f;
            if (mode == FaceLightMode.Fixed) return Math.Max(kMin, Math.Min(kMax, fixedScale));
            if (y < lower) return 1f + (kMax - 1f) * LowWeight(y, lower);
            if (y > upper) return 1f - (1f - kMin) * Knee(1f - upper / y);
            return 1f;
        }

        public static float TargetScale(FaceLightMode mode, float y, float lower, float upper,
            float kMin, float kMax, float fixedScale, float maxLuminance)
        {
            float scale = TargetScale(mode, y, lower, upper, kMin, kMax, fixedScale);
            return mode == FaceLightMode.Off ? scale : ClampByCeiling(scale, y, maxLuminance);
        }

        public static float ClampByCeiling(float scale, float y, float maxLuminance, float minScale = CeilingMinScale)
        {
            if (maxLuminance <= 0f || y <= 0f) return scale;
            float ceilingScale = maxLuminance / y;
            if (scale <= ceilingScale) return scale;
            return Math.Max(minScale, ceilingScale);
        }

        public static float EffectiveFacing(float dot) => Math.Max(0f, Math.Min(1f, 0.5f * dot + 0.5f));

        public static bool IsNeutral(float k, float lift) =>
            Math.Abs(k - 1f) <= NeutralTolerance && lift <= NeutralTolerance;

        public static bool TryWriteProperties(IFaceLightPropertySink sink, FaceLightRgba baseLinear,
            FaceLightRgba shadeLinear, FaceLightRgba emissionLinear, float k, float lift)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            if (IsNeutral(k, lift)) return false;

            sink.SetLinearColor(ColorProperty, new FaceLightRgba(baseLinear.R * k, baseLinear.G * k, baseLinear.B * k, baseLinear.A));
            sink.SetLinearColor(ShadeColorProperty, new FaceLightRgba(shadeLinear.R * k, shadeLinear.G * k, shadeLinear.B * k, shadeLinear.A));
            if (lift > 0f && emissionLinear.MaxRgb <= 0f)
                sink.BindBaseMapAsEmission();
            sink.SetLinearColor(EmissionColorProperty, new FaceLightRgba(
                emissionLinear.R + lift, emissionLinear.G + lift, emissionLinear.B + lift, emissionLinear.A));
            return true;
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
