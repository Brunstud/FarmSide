using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale
{
    /// <summary>
    /// Full-screen fade (black or white) for VR: a large quad parented to Camera.main, a little in front of it
    /// (FinaleConfig.fadeDistance, kept above the near clip plane), drawn last (render queue 5000, no depth test / write).
    /// Both eyes see it because it is real geometry in front of the head. The material comes from Build Finale Scene
    /// (Finale_Fade.mat, URP Unlit transparent); without it a runtime copy of the same shader is made.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        public FinaleConfig config;
        [Tooltip("Transparent unlit material (Assets/Shicheng/Finale/Materials/Finale_Fade.mat).")]
        public Material fadeMaterial;

        /// <summary>0 = clear, 1 = fully covered.</summary>
        public float Alpha { get; private set; }
        public bool IsFading { get; private set; }

        // O1: every fade to black in the project is one of these, so "the view is fully covered" is asked here.
        static readonly List<ScreenFader> faders = new List<ScreenFader>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFaders() => faders.Clear();

        void OnEnable() => faders.Add(this);
        void OnDisable() => faders.Remove(this);

        /// <summary>O1: the opaque cover is in front of the camera the player looks through.</summary>
        public bool IsCovering => Alpha >= 0.999f && quad != null && quad.activeInHierarchy && attachedTo != null && attachedTo == FinalePlayer.Camera;

        /// <summary>O1: some fader covers the whole view right now (sleep, menu, anchor and ending transitions).</summary>
        public static bool AnyCovering
        {
            get
            {
                foreach (var f in faders) if (f != null && f.IsCovering) return true;
                return false;
            }
        }

        /// <summary>The quad's normal render queue (the last thing drawn).</summary>
        public const int CoverQueue = 5000;
        /// <summary>
        /// Session E: the queue the cover drops to while Ending B's full-screen credits play. 5000 is Unity's maximum, so the
        /// credits (ZTest Always, queues 4991-5000) can only be drawn over the opaque cover when the cover moves down; its
        /// alpha stays 1 the whole time, so the cellar is never visible. Restore with <see cref="RestoreCoverQueue"/>.
        /// </summary>
        public const int UnderOverlayQueue = 4990;
        int coverQueue = CoverQueue;

        /// <summary>Session E: draw the cover at this queue (overlays above it stay visible). Kept across quad rebuilds.</summary>
        public void SetCoverQueue(int queue)
        {
            coverQueue = Mathf.Clamp(queue, 2501, CoverQueue);
            if (instance != null) instance.renderQueue = coverQueue;
        }

        public void RestoreCoverQueue() => SetCoverQueue(CoverQueue);

        GameObject quad;
        Material instance;
        Camera attachedTo;
        Color color = Color.black;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Fade from the current alpha to 1 in the given colour.</summary>
        public IEnumerator FadeOut(Color target, float seconds) => Run(target, 1f, seconds);

        /// <summary>Fade from the current alpha back to 0 (keeps the colour).</summary>
        public IEnumerator FadeIn(float seconds) => Run(color, 0f, seconds);

        IEnumerator Run(Color target, float toAlpha, float seconds)
        {
            if (!EnsureQuad()) yield break;
            IsFading = true;
            color = target;
            float from = Alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(Mathf.Lerp(from, toAlpha, seconds > 0f ? t / seconds : 1f));
                yield return null;
            }
            SetAlpha(toAlpha);
            IsFading = false;
        }

        void SetAlpha(float a)
        {
            Alpha = Mathf.Clamp01(a);
            if (quad == null) return;
            var c = color;
            c.a = Alpha;
            if (instance.HasProperty(BaseColorId)) instance.SetColor(BaseColorId, c);
            if (instance.HasProperty(ColorId)) instance.SetColor(ColorId, c);
            quad.SetActive(Alpha > 0.001f);
        }

        bool EnsureQuad()
        {
            var cam = FinalePlayer.Camera;
            if (cam == null)
            {
                Debug.LogWarning("[Finale] ScreenFader: no Camera.main.", this);
                return false;
            }
            if (quad != null && attachedTo == cam) return true;
            if (quad != null) Destroy(quad);

            if (instance == null)
            {
                if (fadeMaterial != null) instance = new Material(fadeMaterial);
                else
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit");
                    instance = new Material(shader);
                    MakeTransparent(instance);
                    Debug.LogWarning("[Finale] ScreenFader has no fade material; using a runtime URP Unlit copy (assign Finale_Fade.mat).", this);
                }
                instance.renderQueue = coverQueue;
            }

            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FinaleFade";
            Destroy(quad.GetComponent<Collider>());
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = instance;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            quad.transform.SetParent(cam.transform, false);
            float d = Mathf.Max(config != null ? config.fadeDistance : 0.1f, cam.nearClipPlane + 0.02f);
            quad.transform.localPosition = new Vector3(0f, 0f, d);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(d * 20f, d * 20f, 1f);   // ~84 degrees each side
            attachedTo = cam;
            SetAlpha(Alpha);
            return true;
        }

        /// <summary>URP Unlit set up as alpha-blended, drawn on top of everything (also used by the editor menu).</summary>
        public static void MakeTransparent(Material m)
        {
            if (m == null) return;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_ZTest")) m.SetFloat("_ZTest", (float)CompareFunction.Always);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 5000;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
        }

        // Both components use Main's camera. Transfer the already opaque quad before Finale unloads.
        internal void TakeCover(ScreenFader source)
        {
            if (quad != null) Destroy(quad);
            if (instance != null) Destroy(instance);
            quad = source.quad;
            instance = source.instance;
            color = source.color;
            attachedTo = source.attachedTo;
            Alpha = source.Alpha;
            coverQueue = source.coverQueue;
            source.quad = null;
            source.instance = null;
            source.Alpha = 0f;
        }

        void OnDestroy()
        {
            if (quad != null) Destroy(quad);
            if (instance != null) Destroy(instance);
        }
    }
}
