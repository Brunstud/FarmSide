using UnityEngine;

namespace FarmSide.Menu
{
    // Menu-only render tweaks for Kuri's VRM instance. Works on per-renderer material instances,
    // so the imported VRM materials used by the farm scenes stay untouched.
    [DefaultExecutionOrder(-50)]
    public sealed class MenuKuriLook : MonoBehaviour
    {
        const string OutlineMode = "_OutlineWidthMode";
        const string OutlinePass = "MToonOutline";

        [SerializeField] bool disableOutline = true;
        [SerializeField] bool castShadows = true;

        public void Configure(bool outlineOff, bool shadows)
        {
            disableOutline = outlineOff;
            castShadows = shadows;
        }

        void Awake()
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not SkinnedMeshRenderer && renderer is not MeshRenderer) continue;
                renderer.shadowCastingMode = castShadows
                    ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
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
        }

        static bool UsesMToon(Renderer renderer)
        {
            foreach (var material in renderer.sharedMaterials)
                if (material != null && material.HasProperty(OutlineMode)) return true;
            return false;
        }
    }
}
