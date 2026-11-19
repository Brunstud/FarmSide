using TMPro;
using UnityEngine;

namespace Yunfan
{
    // World-space text bubble that faces the player. Used by tutorials and by Toast().
    public class HintPanel : MonoBehaviour
    {
        // for the settings board
        public static bool HighContrast;
        public static float TextScale = 1f;
        public static TMP_FontAsset Font;
        public static UnityEngine.Audio.AudioMixerGroup SfxGroup;
        public static readonly Color Yellow = new Color(1f, 0.9f, 0.1f);

        static readonly Color Dark = new Color(0.07f, 0.09f, 0.13f, 0.88f);
        static readonly Color Red = new Color(0.50f, 0.10f, 0.08f, 0.92f);
        static readonly Color Green = new Color(0.10f, 0.30f, 0.16f, 0.90f);

        static HintPanel toast;
        static string lastMessage;
        static float lastTime;

        TextMeshPro label;
        Transform background;
        Renderer backgroundRenderer;
        AudioSource audioSource;
        float size, hideAt;

        public bool Visible { get; private set; }

        public static HintPanel Create(string name)
        {
            return new GameObject(name).AddComponent<HintPanel>();
        }

        // Message that pops up at a spot and goes away by itself.
        public static void Toast(string message, Vector3 position, bool error = true, float seconds = 3.5f)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (message == lastMessage && Time.time - lastTime < 2.5f) return;
            lastMessage = message;
            lastTime = Time.time;

            if (toast == null)
            {
                toast = Create("HintToast");
                toast.audioSource = toast.gameObject.AddComponent<AudioSource>();
                toast.audioSource.spatialBlend = 1f;
            }
            // pull it a bit towards the player so furniture doesn't cover it
            position += Vector3.up * 0.18f;
            if (Camera.main != null) position = Vector3.MoveTowards(position, Camera.main.transform.position, 0.12f);
            toast.audioSource.outputAudioMixerGroup = SfxGroup;
            toast.transform.position = position;
            toast.Show(message, error ? Red : Green);
            toast.hideAt = Time.time + seconds;
            var clip = Resources.Load<AudioClip>(error ? "Yunfan/sfx_error" : "Yunfan/sfx_info");
            if (clip != null) toast.audioSource.PlayOneShot(clip, 0.7f);
        }

        void Awake()
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            background = quad.transform;
            background.SetParent(transform, false);
            backgroundRenderer = quad.GetComponent<Renderer>();
            backgroundRenderer.sharedMaterial = Resources.Load<Material>("Yunfan/PanelBackground");

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            label = textGo.AddComponent<TextMeshPro>();
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.rectTransform.sizeDelta = new Vector2(0.5f, 0.3f);
            label.sortingOrder = 1;
            transform.localScale = Vector3.zero;
        }

        public void Show(string message) { Show(message, Dark); }

        void Show(string message, Color color)
        {
            if (Font != null && label.font != Font) label.font = Font;
            label.fontSize = 0.32f * TextScale;
            label.color = HighContrast ? Yellow : Color.white;
            label.text = message;
            label.ForceMeshUpdate();
            background.localScale = new Vector3(Mathf.Min(label.preferredWidth, 0.5f) + 0.06f, label.preferredHeight + 0.06f, 1f);
            if (HighContrast) color = Color.black;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            backgroundRenderer.SetPropertyBlock(block);
            Visible = true;
            hideAt = 0f;
        }

        public void Hide() { Visible = false; }

        void LateUpdate()
        {
            if (hideAt > 0f && Time.time > hideAt) Visible = false;
            size = Mathf.MoveTowards(size, Visible ? 1f : 0f, Time.deltaTime * 4f);
            transform.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, size);
            if (size > 0f && Camera.main != null)
                transform.rotation = Quaternion.LookRotation(transform.position - Camera.main.transform.position);
        }
    }
}
