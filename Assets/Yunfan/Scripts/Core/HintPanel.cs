using TMPro;
using UnityEngine;

namespace Yunfan
{
    public enum HintStyle { Tutorial, Info, Error }

    /// <summary>
    /// A small world-space text panel that faces the player. Builds its own text and background at
    /// runtime, so anything can create one without scene references. Used by tutorials and hints.
    /// </summary>
    public class HintPanel : MonoBehaviour
    {
        /// <summary>Set by the accessibility options: stronger colours for every panel.</summary>
        public static bool HighContrast;
        /// <summary>Set by the accessibility options: multiplies the text size of every panel.</summary>
        public static float TextScale = 1f;

        const float BaseFontSize = 0.32f;
        const float MaxWidth = 0.5f;
        const float Padding = 0.03f;
        const float AnimTime = 0.25f;

        TextMeshPro label;
        Transform background;
        Renderer backgroundRenderer;
        MaterialPropertyBlock block;
        float visible;      // 0 hidden .. 1 shown
        bool target;

        public bool IsShown => target;

        public static HintPanel Create(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<HintPanel>();
        }

        void Awake()
        {
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "Background";
            Destroy(bg.GetComponent<Collider>());
            background = bg.transform;
            background.SetParent(transform, false);
            backgroundRenderer = bg.GetComponent<Renderer>();
            var mat = Resources.Load<Material>("Yunfan/PanelBackground");
            if (mat != null) backgroundRenderer.sharedMaterial = mat;
            backgroundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            block = new MaterialPropertyBlock();

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            label = textGo.AddComponent<TextMeshPro>();
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.rectTransform.sizeDelta = new Vector2(MaxWidth, 0.3f);
            label.sortingOrder = 1;

            transform.localScale = Vector3.zero;
        }

        public void Show(string message, HintStyle style)
        {
            label.fontSize = BaseFontSize * TextScale;
            label.text = message;
            label.color = Color.white;
            label.ForceMeshUpdate();
            float w = Mathf.Min(label.preferredWidth, MaxWidth) + Padding * 2f;
            float h = label.preferredHeight + Padding * 2f;
            background.localScale = new Vector3(w, h, 1f);

            Color c;
            switch (style)
            {
                case HintStyle.Error: c = HighContrast ? new Color(0.6f, 0f, 0f, 1f) : new Color(0.50f, 0.10f, 0.08f, 0.92f); break;
                case HintStyle.Info: c = HighContrast ? new Color(0f, 0.25f, 0f, 1f) : new Color(0.10f, 0.30f, 0.16f, 0.90f); break;
                default: c = HighContrast ? Color.black : new Color(0.07f, 0.09f, 0.13f, 0.88f); break;
            }
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            backgroundRenderer.SetPropertyBlock(block);
            target = true;
        }

        public void Hide()
        {
            target = false;
        }

        void LateUpdate()
        {
            visible = Mathf.MoveTowards(visible, target ? 1f : 0f, Time.deltaTime / AnimTime);
            float s = target ? Ease.OutBack(visible) : Ease.OutCubic(visible);
            transform.localScale = Vector3.one * Mathf.Max(0f, s);

            var cam = Camera.main;
            if (cam == null || visible <= 0f) return;
            Vector3 away = transform.position - cam.transform.position;
            if (away.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
