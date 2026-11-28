using System;
using System.Collections.Generic;
using DeskSide.Avatar;
using UniVRM10;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    [DisallowMultipleComponent]
    public sealed class NpcFaceLightGuard : MonoBehaviour
    {
        const double SampleInterval = 0.5;
        const double LightRefreshInterval = 1.0;
        const string FaceSkin = "N00_000_00_Face_00_SKIN";
        const string BodySkin = "N00_000_00_Body_00_SKIN";
        static readonly int BaseColor = Shader.PropertyToID(FaceLightMath.ColorProperty);
        static readonly int ShadeColor = Shader.PropertyToID(FaceLightMath.ShadeColorProperty);
        static readonly int EmissionColor = Shader.PropertyToID(FaceLightMath.EmissionColorProperty);
        static readonly int EmissionMap = Shader.PropertyToID(FaceLightMath.EmissionMapProperty);
        static readonly int BaseMap = Shader.PropertyToID(FaceLightMath.BaseMapProperty);

        [SerializeField] FaceLightConfig config;

        readonly List<SkinSlot> skin = new List<SkinSlot>();
        readonly Vector3[] shDirections = new Vector3[3];
        readonly Color[] shColors = new Color[3];
        MaterialPropertyBlock working;
        Light[] lights = Array.Empty<Light>();
        AvatarLoader avatarLoader;
        NPCMotor motor;
        Transform head;
        Renderer faceRenderer;
        double nextSample, nextLightRefresh;
        float targetScale = 1f, targetLift, lift;
        bool warned;
        string zoneId;

        public float Y { get; private set; } = float.NaN;
        public float K { get; private set; } = 1f;
        public FaceLightMode Mode { get; private set; } = FaceLightMode.Off;
        public string DebugStatus => isActiveAndEnabled
            ? $"Face light: Y {(float.IsNaN(Y) ? "-" : Y.ToString("0.00"))} · k {K:0.00} · {Mode} ({zoneId ?? "no zone"})"
            : "Face light: inactive";

        void OnEnable()
        {
            working ??= new MaterialPropertyBlock();
            avatarLoader = GetComponent<AvatarLoader>();
            motor = GetComponent<NPCMotor>();
            if (avatarLoader != null) avatarLoader.AvatarChanged += BindModel;
            nextSample = nextLightRefresh = 0.0;
        }

        void OnDisable()
        {
            if (avatarLoader != null) avatarLoader.AvatarChanged -= BindModel;
            ClearModel();
            lights = Array.Empty<Light>();
            Y = float.NaN;
            Mode = FaceLightMode.Off;
            zoneId = null;
            K = targetScale = 1f;
            lift = targetLift = 0f;
#if UNITY_EDITOR
            logUntil = 0.0;
#endif
        }

        void LateUpdate()
        {
            if (config == null) { StopWithWarning("Assign a FaceLightConfig. Guard disabled."); return; }
            if (faceRenderer == null)
                BindModel(avatarLoader != null ? avatarLoader.Current : GetComponentInChildren<Vrm10Instance>(true));
            if (!isActiveAndEnabled) return;

            double now = Time.unscaledTimeAsDouble;
            bool sampled = now >= nextSample;
            if (sampled)
            {
                nextSample = now + SampleInterval;
                if (now >= nextLightRefresh)
                {
                    lights = FindObjectsByType<Light>();
                    nextLightRefresh = now + LightRefreshInterval;
                }
                Sample();
            }

            if (Mode == FaceLightMode.Off)
            {
                K = 1f;
                lift = 0f;
            }
            else
            {
                float delta = Time.unscaledDeltaTime;
                float minBound = Mathf.Min(config.kMin, targetScale);
                K = Mathf.Clamp(FaceLightMath.Smooth(K, targetScale, delta, config.smoothingSeconds), minBound, config.kMax);
                lift = FaceLightMath.Smooth(lift, targetLift, delta, config.smoothingSeconds);
            }

            foreach (var slot in skin)
                if (FaceLightMath.IsNeutral(K, lift)) slot.Restore();
                else slot.Apply(working, K, lift);

#if UNITY_EDITOR
            if (sampled && now < logUntil) Debug.Log("[FaceLight] " + DebugStatus, this);
#endif
        }

#if UNITY_EDITOR
        double logUntil;

        public void LogForTenSeconds()
        {
            logUntil = Time.unscaledTimeAsDouble + 10.0;
            nextSample = 0.0;
        }
#endif

        void Sample()
        {
            Vector3 normal = head != null ? head.forward : transform.forward;
            Vector3 position = head != null ? head.position + 0.08f * normal : transform.position + Vector3.up * 1.5f;
            Y = EstimateLuminance(position, normal);

            // Follow the NPC's body through room volumes, even when the player watches from another room.
            zoneId = ZoneAt(transform.position + Vector3.up * 0.9f);
            var settings = config.Resolve(zoneId);
            Mode = settings.mode;
            targetScale = FaceLightMath.TargetScale(Mode, Y, config.lowerLuminance, config.upperLuminance,
                config.kMin, config.kMax, settings.fixedScale, config.maxFaceLuminance);
            targetLift = Mode == FaceLightMode.Auto ? config.liftStrength * FaceLightMath.LowWeight(Y, config.lowerLuminance) : 0f;
        }

        float EstimateLuminance(Vector3 position, Vector3 normal)
        {
            shDirections[0] = normal;
            shDirections[1] = Vector3.up;
            shDirections[2] = Vector3.down;
            RenderSettings.ambientProbe.Evaluate(shDirections, shColors);
            float shNormal = Luminance(shColors[0]);
            float shEqualized = 0.5f * (Luminance(shColors[1]) + Luminance(shColors[2]));
            float y = Mathf.Max(shNormal, shEqualized);
            var sun = RenderSettings.sun;
            bool hasSun = IsRealtime(sun) && sun.type == LightType.Directional;
            var main = hasSun ? sun : null;
            int layer = 1 << faceRenderer.gameObject.layer;

            foreach (var light in lights)
            {
                if (!IsRealtime(light)) continue;
                if (light.type == LightType.Directional)
                {
                    if (!hasSun && (main == null || light.intensity > main.intensity)) main = light;
                    continue;
                }
                if ((light.cullingMask & layer) == 0 || (light.type != LightType.Point && light.type != LightType.Spot)) continue;
                Vector3 toLight = light.transform.position - position;
                float distanceSq = toLight.sqrMagnitude;
                float rangeSq = light.range * light.range;
                if (distanceSq >= rangeSq || distanceSq <= 0.000001f) continue;
                Vector3 direction = toLight / Mathf.Sqrt(distanceSq);
                float facing = FaceLightMath.EffectiveFacing(Vector3.Dot(normal, direction));
                if (facing <= 0f) continue;

                // URP's inverse-square attenuation with a smooth cutoff at the range.
                float ratio = distanceSq / rangeSq;
                float fade = 1f - ratio * ratio;
                float attenuation = fade * fade / Mathf.Max(0.01f, distanceSq);
                if (light.type == LightType.Spot)
                {
                    float outer = Mathf.Cos(0.5f * light.spotAngle * Mathf.Deg2Rad);
                    float inner = Mathf.Cos(0.5f * light.innerSpotAngle * Mathf.Deg2Rad);
                    float cone = Mathf.Clamp01((Vector3.Dot(light.transform.forward, -direction) - outer) / Mathf.Max(0.001f, inner - outer));
                    attenuation *= cone * cone;
                }
                y += LightLuminance(light) * facing * attenuation;
            }

            if (main != null && (main.cullingMask & layer) != 0)
                y += LightLuminance(main) * FaceLightMath.EffectiveFacing(Vector3.Dot(normal, -main.transform.forward));
            return y;
        }

        static bool IsRealtime(Light light) => light != null && light.isActiveAndEnabled && light.bakingOutput.lightmapBakeType != LightmapBakeType.Baked;
        static float LightLuminance(Light light) => Luminance(light.color.linear) * Mathf.Max(0f, light.intensity);
        static float Luminance(Color rgb) => 0.2126f * Mathf.Max(0f, rgb.r) + 0.7152f * Mathf.Max(0f, rgb.g) + 0.0722f * Mathf.Max(0f, rgb.b);

        static string ZoneAt(Vector3 position)
        {
            string best = null;
            float smallestVolume = float.PositiveInfinity;
            foreach (var zone in StoryZone.Active)
            {
                if (zone == null || string.IsNullOrWhiteSpace(zone.ZoneId)) continue;
                foreach (var box in zone.Boxes)
                {
                    if (box == null || !StoryZone.InsideBox(box, position)) continue;
                    Vector3 size = box.size;
                    float volume = size.x * size.y * size.z * Mathf.Abs(box.transform.localToWorldMatrix.determinant);
                    if (volume >= smallestVolume) continue;
                    smallestVolume = volume;
                    best = zone.ZoneId.Trim();
                }
            }
            return best;
        }

        void BindModel(Vrm10Instance model)
        {
            ClearModel();
            bool hasBody = false;
            if (model != null)
            {
                var animator = motor != null ? motor.animator : null;
                if (animator == null || !animator.transform.IsChildOf(model.transform))
                    animator = model.GetComponentInChildren<Animator>(true);
                if (animator != null && animator.isHuman) head = animator.GetBoneTransform(HumanBodyBones.Head);

                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var material = materials[i];
                        if (material == null || !IsMToon(material) || !material.HasProperty(BaseColor) ||
                            !material.HasProperty(ShadeColor) || !material.HasProperty(EmissionColor) || !material.HasProperty(EmissionMap)) continue;
                        bool face = Matches(material.name, FaceSkin);
                        bool body = Matches(material.name, BodySkin);
                        if (!face && !body) continue;
                        skin.Add(new SkinSlot(renderer, i, material));
                        if (face) faceRenderer = renderer;
                        if (body) hasBody = true;
                    }
                }
            }
            if (faceRenderer == null || !hasBody) StopWithWarning("Expected MToon10 face and body skin materials were not found. Guard disabled.");
            nextSample = 0.0;
        }

        static bool Matches(string name, string skinName) => name == skinName || name.StartsWith(skinName + " (", StringComparison.Ordinal);
        static bool IsMToon(Material material) => material.shader.name == "VRM10/Universal Render Pipeline/MToon10" || material.shader.name == "VRM10/MToon10";

        void ClearModel()
        {
            foreach (var slot in skin) slot.Restore();
            skin.Clear();
            head = null;
            faceRenderer = null;
        }

        void StopWithWarning(string message)
        {
            if (!warned) Debug.LogWarning("[FaceLight] " + message, this);
            warned = true;
            enabled = false;
        }

        sealed class SkinSlot : IFaceLightPropertySink
        {
            readonly Renderer renderer;
            readonly int index;
            readonly Material material;
            readonly MaterialPropertyBlock saved = new MaterialPropertyBlock();
            Color baseColor, shadeColor, emission;
            MaterialPropertyBlock activeBlock;
            float lastScale, lastLift;
            bool applied;

            public SkinSlot(Renderer renderer, int index, Material material)
            {
                this.renderer = renderer;
                this.index = index;
                this.material = material;
            }

            public void Apply(MaterialPropertyBlock block, float k, float lift)
            {
                if (renderer == null) return;
                if (applied && Mathf.Abs(lastScale - k) <= FaceLightMath.NeutralTolerance &&
                    Mathf.Abs(lastLift - lift) <= FaceLightMath.NeutralTolerance) return;
                renderer.GetPropertyBlock(block, index);
                if (!applied)
                {
                    renderer.GetPropertyBlock(saved, index);
                    if (saved.isEmpty) renderer.GetPropertyBlock(block);
                    baseColor = ReadColor(block, BaseColor);
                    shadeColor = ReadColor(block, ShadeColor);
                    emission = ReadColor(block, EmissionColor);
                    applied = true;
                }

                activeBlock = block;
                if (!FaceLightMath.TryWriteProperties(this, ToLinear(baseColor), ToLinear(shadeColor), ToLinear(emission), k, lift))
                {
                    activeBlock = null;
                    Restore();
                    return;
                }
                activeBlock = null;
                renderer.SetPropertyBlock(block, index);
                lastScale = k;
                lastLift = lift;
            }

            void IFaceLightPropertySink.SetLinearColor(string propertyName, FaceLightRgba linearColor)
            {
                int id = propertyName switch
                {
                    FaceLightMath.ColorProperty => BaseColor,
                    FaceLightMath.ShadeColorProperty => ShadeColor,
                    FaceLightMath.EmissionColorProperty => EmissionColor,
                    _ => Shader.PropertyToID(propertyName),
                };
                activeBlock.SetColor(id, new Color(linearColor.R, linearColor.G, linearColor.B, linearColor.A).gamma);
            }

            void IFaceLightPropertySink.BindBaseMapAsEmission()
            {
                // Kuri's stock emission map is black. Use the skin texture to retain facial detail in the lift.
                var texture = activeBlock.HasTexture(BaseMap) ? activeBlock.GetTexture(BaseMap) : material.GetTexture(BaseMap);
                activeBlock.SetTexture(EmissionMap, texture != null ? texture : Texture2D.whiteTexture);
            }

            Color ReadColor(MaterialPropertyBlock block, int id) => block.HasColor(id) ? block.GetColor(id) : material.GetColor(id);

            static FaceLightRgba ToLinear(Color color)
            {
                Color linear = color.linear;
                return new FaceLightRgba(linear.r, linear.g, linear.b, color.a);
            }

            public void Restore()
            {
                if (!applied) return;
                if (renderer != null) renderer.SetPropertyBlock(saved.isEmpty ? null : saved, index);
                applied = false;
            }
        }
    }
}
