using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Menu
{
    // Menu-only render tweaks for Kuri's VRM instance. Works on per-renderer material instances and
    // property blocks, so the imported VRM materials used by the farm scenes stay untouched.
    // - MToon outline pass off (defensive; the Quest renderer has no outline feature).
    // - Shadows on.
    // - Night fill: her renderers use their own ambient (scene ambient + a soft fill scaled by night),
    //   so she stays readable under MenuConfig.nightAmbient without adding a light source.
    [DefaultExecutionOrder(-50)]
    public sealed class MenuKuriLook : MonoBehaviour
    {
        const string OutlineMode = "_OutlineWidthMode";
        const string OutlinePass = "MToonOutline";
        static readonly int[] ShA = { Shader.PropertyToID("unity_SHAr"), Shader.PropertyToID("unity_SHAg"), Shader.PropertyToID("unity_SHAb") };
        static readonly int[] ShB = { Shader.PropertyToID("unity_SHBr"), Shader.PropertyToID("unity_SHBg"), Shader.PropertyToID("unity_SHBb") };
        static readonly int ShC = Shader.PropertyToID("unity_SHC");

        [SerializeField] bool disableOutline = true;
        [SerializeField] bool castShadows = true;
        [SerializeField] MenuAtmosphere atmosphere;
        [Tooltip("Fill added to Kuri's ambient at full night (sRGB colour).")]
        [SerializeField] Color nightFill = new(0.42f, 0.40f, 0.40f);

        Renderer[] bodies;
        MaterialPropertyBlock block;
        float appliedNight = -1f;
        Color appliedAmbient;

        public void Configure(bool outlineOff, bool shadows)
        {
            disableOutline = outlineOff;
            castShadows = shadows;
        }

        public void ConfigureNightFill(MenuAtmosphere source, Color fill)
        {
            atmosphere = source;
            nightFill = fill;
        }

        void Awake()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not SkinnedMeshRenderer && renderer is not MeshRenderer) continue;
                list.Add(renderer);
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (!disableOutline || !UsesMToon(renderer)) continue;
                // VRM expression bindings also use renderer.materials, so they receive these same instances.
                foreach (var material in renderer.materials)
                {
                    if (material == null || !material.HasProperty(OutlineMode)) continue;
                    material.SetFloat(OutlineMode, 0f);
                    material.DisableKeyword("_MTOON_OUTLINE_WORLD");
                    material.DisableKeyword("_MTOON_OUTLINE_SCREEN");
                    material.SetShaderPassEnabled(OutlinePass, false);
                }
            }
            bodies = list.ToArray();
            block = new MaterialPropertyBlock();
            if (atmosphere == null) return;
            foreach (var renderer in bodies) renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
        }

        void LateUpdate()
        {
            if (atmosphere == null || bodies == null) return;
            float night = atmosphere.Night;
            var ambient = RenderSettings.ambientLight;
            if (Mathf.Abs(night - appliedNight) < 0.005f && ambient == appliedAmbient) return;
            appliedNight = night;
            appliedAmbient = ambient;
            var probe = Ambient(night);
            foreach (var renderer in bodies)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(block);
                Pack(probe, block);
                renderer.SetPropertyBlock(block);
            }
        }

        /// <summary>The scene's ambient plus the night fill, as a probe for Kuri's renderers.</summary>
        public SphericalHarmonicsL2 Ambient(float night)
        {
            SphericalHarmonicsL2 probe;
            if (RenderSettings.ambientMode == AmbientMode.Flat)
            {
                probe = new SphericalHarmonicsL2();
                probe.AddAmbientLight(RenderSettings.ambientLight.linear);
            }
            else probe = RenderSettings.ambientProbe;
            return WithFill(probe, nightFill, night);
        }

        public static SphericalHarmonicsL2 WithFill(SphericalHarmonicsL2 probe, Color fill, float night)
        {
            if (night > 0f) probe.AddAmbientLight(fill.linear * Mathf.Clamp01(night));
            return probe;
        }

        // The shader constants Unity derives from an L2 probe (same layout as unity_SH* for light probes).
        static void Pack(SphericalHarmonicsL2 probe, MaterialPropertyBlock target)
        {
            for (int c = 0; c < 3; c++)
            {
                target.SetVector(ShA[c], new Vector4(probe[c, 3], probe[c, 1], probe[c, 2], probe[c, 0] - probe[c, 6]));
                target.SetVector(ShB[c], new Vector4(probe[c, 4], probe[c, 5], probe[c, 6] * 3f, probe[c, 7]));
            }
            target.SetVector(ShC, new Vector4(probe[0, 8], probe[1, 8], probe[2, 8], 1f));
        }

        static bool UsesMToon(Renderer renderer)
        {
            foreach (var material in renderer.sharedMaterials)
                if (material != null && material.HasProperty(OutlineMode)) return true;
            return false;
        }
    }
}
