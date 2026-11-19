using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Finale
{
    public sealed class InnerVoice : MonoBehaviour
    {
        public const float DefaultDuration = 2.5f;

        public FinaleConfig config;

        static InnerVoice instance;
        FinaleConfig defaults;
        TextMeshPro label;
        Material overlayMaterial;
        Coroutine display;

        void OnEnable()
        {
            if (instance == null) instance = this;
        }

        void OnDisable()
        {
            if (instance == this) instance = null;
            if (display != null) StopCoroutine(display);
            display = null;
            if (label != null) label.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (overlayMaterial != null) Destroy(overlayMaterial);
            if (defaults != null) Destroy(defaults);
        }

        public static void Say(string text, float duration = DefaultDuration)
        {
            var camera = Camera.main;
            if (camera == null || string.IsNullOrWhiteSpace(text)) return;
            if (instance == null) instance = FindAnyObjectByType<InnerVoice>();
            if (instance == null)
            {
                var owner = FindAnyObjectByType<FinaleController>();
                var go = new GameObject("Inner Voice");
                if (owner != null) SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
                instance = go.AddComponent<InnerVoice>();
                if (owner != null) instance.config = owner.config;
            }
            instance.Show(camera, text, duration);
        }

        void Show(Camera camera, string text, float duration)
        {
            var settings = config;
            if (settings == null)
            {
                if (defaults == null) defaults = ScriptableObject.CreateInstance<FinaleConfig>();
                settings = defaults;
            }
            if (display != null) StopCoroutine(display);
            if (label == null)
            {
                label = FinaleText.Create(transform, "Line", settings, "", settings.innerVoiceFontSize,
                    settings.innerVoiceColor, false, TextAlignmentOptions.Center, settings.innerVoiceTextSize);
                label.fontStyle = FontStyles.Italic;
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.Normal;
                var shader = settings.innerVoiceShader != null ? settings.innerVoiceShader
                    : Shader.Find("TextMeshPro/Mobile/Distance Field Overlay");
                if (shader != null && label.fontSharedMaterial != null)
                {
                    // The line is positioned in world space and may lie behind the closed gate.
                    overlayMaterial = new Material(label.fontSharedMaterial) { shader = shader, renderQueue = -1 };
                    label.fontSharedMaterial = overlayMaterial;
                }
            }

            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude == 0f) forward = Vector3.forward;
            Vector3 eye = camera.transform.position;
            Vector3 position = eye + forward * settings.innerVoiceDistance + Vector3.up * settings.innerVoiceHeightOffset;
            label.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - eye, Vector3.up));
            label.text = text;
            label.alpha = 0f;
            label.gameObject.SetActive(true);
            display = StartCoroutine(Display(settings, Mathf.Max(0f, duration)));
        }

        IEnumerator Display(FinaleConfig settings, float duration)
        {
            yield return Fade(0f, settings.innerVoiceColor.a, settings.innerVoiceFadeIn);
            yield return new WaitForSecondsRealtime(duration);
            yield return Fade(settings.innerVoiceColor.a, 0f, settings.innerVoiceFadeOut);
            label.gameObject.SetActive(false);
            display = null;
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                label.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            label.alpha = to;
        }
    }
}

