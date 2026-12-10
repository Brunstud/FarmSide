using System.Collections.Generic;
using UnityEngine;

// Switches the normal map off on VRM materials picked by name.
//
// Why: Unity's Mesh.RecalculateTangents (UniGLTF runs it on every imported mesh) leaves zero tangents on vertices whose
// triangles have collapsed UVs or zero area. MToon10 normalizes the tangent when _NORMALMAP is on, so on some GPUs / drivers
// (Android, some desktop drivers) that is a NaN, and URP Bloom spreads the NaN into a white haze. Without _NORMALMAP the
// tangent is never read, so the NaN path is gone. Hair normal maps are hardly visible in a toon shader anyway.
// Found in NPC_Stargaze: HAIR_05 / HAIR_07 / HAIR_08 (Docs/Systems/Outfit.md).
//
// Works on per-renderer material copies (Renderer.materials), never on the imported assets.
// Run it on a VRM that is already in the scene: Awake covers a model that is saved in the scene or in a prefab, and a model
// that is created at run time gets the component with AddComponent (Awake runs at once).
[DisallowMultipleComponent]
public sealed class VrmNormalMapStripper : MonoBehaviour
{
    public const string NormalMapKeyword = "_NORMALMAP";
    public const string BumpMapProperty = "_BumpMap";

    [SerializeField, Tooltip("A material is stripped when its name contains one of these (ordinal, case-sensitive).")]
    string[] materialNameContains = { "HAIR_05", "HAIR_07", "HAIR_08" };

    static readonly int BumpMapId = Shader.PropertyToID(BumpMapProperty);

    void Awake() => Apply();

    /// <summary>Strips every matching material below this object. Returns how many material slots were changed.</summary>
    public int Apply()
    {
        int stripped = 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var names = new List<string>();
#endif
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is not SkinnedMeshRenderer && r is not MeshRenderer) continue;

            // Look at the shared materials first, so renderers without a match do not get material copies.
            var shared = r.sharedMaterials;
            var matches = new bool[shared.Length];
            bool any = false;
            for (int i = 0; i < shared.Length; i++)
            {
                matches[i] = shared[i] != null && Matches(shared[i].name);
                any |= matches[i];
            }
            if (!any) continue;

            var originalNames = new string[shared.Length];
            for (int i = 0; i < shared.Length; i++) originalNames[i] = shared[i] != null ? shared[i].name : null;

            var materials = r.materials;   // per-renderer copies (the ones Vrm10Runtime made, when it already ran)
            for (int i = 0; i < materials.Length && i < matches.Length; i++)
            {
                var m = materials[i];
                if (m == null) continue;
                // Renderer.materials appends " (Instance)"; Vrm10 finds the materials of an expression by the original name.
                if (originalNames[i] != null && m.name != originalNames[i]) m.name = originalNames[i];
                if (!matches[i]) continue;

                m.DisableKeyword(NormalMapKeyword);
                if (m.HasProperty(BumpMapId)) m.SetTexture(BumpMapId, null);
                stripped++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                names.Add(originalNames[i]);
#endif
            }
            r.materials = materials;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (stripped > 0)
            Debug.Log($"[VrmNormalMapStripper] {name}: {NormalMapKeyword} off on {stripped} material(s): {string.Join(", ", names)}", this);
        else
            Debug.LogWarning($"[VrmNormalMapStripper] {name}: no material name contains any of [{string.Join(", ", materialNameContains ?? new string[0])}]; nothing stripped.", this);
#endif
        return stripped;
    }

    bool Matches(string materialName)
    {
        if (materialNameContains == null) return false;
        foreach (var part in materialNameContains)
            if (!string.IsNullOrEmpty(part) && materialName.Contains(part, System.StringComparison.Ordinal)) return true;
        return false;
    }
}
