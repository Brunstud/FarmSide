using UnityEngine;

namespace FarmSide.Menu
{
    // C# port of the sky term of Unity's built-in "Skybox/Procedural" shader (two-sample scattering),
    // used to give the menu fog the colour the sky actually has just above the horizon, so fogged hills
    // meet the sky without a grey band. Linear colour space, like the project.
    public static class MenuSkyHorizon
    {
        const float OuterRadius = 1.025f, InnerRadius = 1f, CameraHeight = 0.0001f;
        const float Mie = 0.0010f, SunBrightness = 20f, MaxScatter = 50f;
        const float Scale = 1f / (OuterRadius - 1f), ScaleDepth = 0.25f, ScaleOverScaleDepth = Scale / ScaleDepth;
        const int Samples = 2;
        static readonly Vector3 DefaultWavelength = new(0.65f, 0.57f, 0.475f);
        const float WavelengthRange = 0.15f;

        /// <summary>Elevation of the sampled ray: where distant hills meet the sky (~1 degree).</summary>
        public const float HorizonRayY = 0.02f;

        static float ScaleCurve(float cosine)
        {
            float x = 1f - cosine;
            return 0.25f * Mathf.Exp(-0.00287f + x * (0.459f + x * (3.83f + x * (-6.80f + x * 5.25f))));
        }

        static Vector3 Exp(Vector3 v) => new(Mathf.Exp(v.x), Mathf.Exp(v.y), Mathf.Exp(v.z));

        /// <summary>Linear sky colour for an upward eye ray. <paramref name="skyTint"/> is the material colour as authored (sRGB).</summary>
        public static Color Sky(Color skyTint, float exposure, float atmosphereThickness, Vector3 toLight, Vector3 eyeRay)
        {
            eyeRay.y = Mathf.Max(0f, eyeRay.y);
            eyeRay.Normalize();
            toLight = toLight.sqrMagnitude > 1e-6f ? toLight.normalized : Vector3.back;

            float rayleigh = Mathf.Lerp(0f, 0.0025f, Mathf.Pow(Mathf.Max(0f, atmosphereThickness), 2.5f));
            var wavelength = new Vector3(
                Mathf.Lerp(DefaultWavelength.x - WavelengthRange, DefaultWavelength.x + WavelengthRange, 1f - skyTint.r),
                Mathf.Lerp(DefaultWavelength.y - WavelengthRange, DefaultWavelength.y + WavelengthRange, 1f - skyTint.g),
                Mathf.Lerp(DefaultWavelength.z - WavelengthRange, DefaultWavelength.z + WavelengthRange, 1f - skyTint.b));
            var inverseWave = new Vector3(1f / Mathf.Pow(wavelength.x, 4f), 1f / Mathf.Pow(wavelength.y, 4f), 1f / Mathf.Pow(wavelength.z, 4f));
            float krESun = rayleigh * SunBrightness, kr4Pi = rayleigh * 4f * Mathf.PI;
            float km4Pi = Mie * 4f * Mathf.PI;

            var camera = new Vector3(0f, InnerRadius + CameraHeight, 0f);
            float far = Mathf.Sqrt(OuterRadius * OuterRadius + InnerRadius * InnerRadius * eyeRay.y * eyeRay.y - InnerRadius * InnerRadius)
                - InnerRadius * eyeRay.y;
            float height = InnerRadius + CameraHeight;
            float depth = Mathf.Exp(ScaleOverScaleDepth * -CameraHeight);
            float startOffset = depth * ScaleCurve(Vector3.Dot(eyeRay, camera) / height);
            float sampleLength = far / Samples;
            float scaledLength = sampleLength * Scale;
            var sampleRay = eyeRay * sampleLength;
            var point = camera + sampleRay * 0.5f;
            var front = Vector3.zero;
            for (int i = 0; i < Samples; i++)
            {
                float h = point.magnitude;
                float d = Mathf.Exp(ScaleOverScaleDepth * (InnerRadius - h));
                float lightAngle = Vector3.Dot(toLight, point) / h;
                float cameraAngle = Vector3.Dot(eyeRay, point) / h;
                float scatter = Mathf.Clamp(startOffset + d * (ScaleCurve(lightAngle) - ScaleCurve(cameraAngle)), 0f, MaxScatter);
                var attenuate = Exp(-scatter * (inverseWave * kr4Pi + Vector3.one * km4Pi));
                front += attenuate * (d * scaledLength);
                point += sampleRay;
            }

            float eyeCos = Vector3.Dot(toLight, eyeRay);
            float phase = 0.75f * (1f + eyeCos * eyeCos);
            var colour = Vector3.Scale(front, inverseWave) * (krESun * phase * exposure);
            return new Color(colour.x, colour.y, colour.z, 1f);
        }

        /// <summary>Linear horizon colour averaged around the compass (fog is uniform in every direction).</summary>
        public static Color Horizon(Color skyTint, float exposure, float atmosphereThickness, Vector3 toLight, int directions = 8)
        {
            var sum = Color.clear;
            for (int i = 0; i < directions; i++)
            {
                float angle = i * Mathf.PI * 2f / directions;
                sum += Sky(skyTint, exposure, atmosphereThickness, toLight,
                    new Vector3(Mathf.Sin(angle), HorizonRayY, Mathf.Cos(angle)));
            }
            sum /= directions;
            sum.a = 1f;
            return sum;
        }

        /// <summary>Horizon colour of a procedural skybox material lit by <paramref name="sun"/> (null = Unity's default (0,0,-1)).</summary>
        public static bool TryHorizon(Material sky, Light sun, out Color linear)
        {
            linear = default;
            if (sky == null || !sky.HasProperty("_SkyTint") || !sky.HasProperty("_Exposure") || !sky.HasProperty("_AtmosphereThickness"))
                return false;
            var toLight = sun != null ? -sun.transform.forward : new Vector3(0f, 0f, -1f);
            linear = Horizon(sky.GetColor("_SkyTint"), sky.GetFloat("_Exposure"), sky.GetFloat("_AtmosphereThickness"), toLight);
            return true;
        }
    }
}
