using KuriSubtitle;
using TMPro;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Overhead label for activities, e.g. "Cooking…" (P1: English text without brackets, subtitle font). World-space
    /// TextMeshPro that always faces the player camera. Created on demand by NpcActor; can also be placed by hand.
    /// </summary>
    public class ActivityLabel : MonoBehaviour
    {
        [Tooltip("Empty = the subtitle system's English font (KuriSubtitle SubtitleFontSet, falls back to its CJK font).")]
        public TMP_FontAsset font;
        public float fontSize = 2.4f;
        public Color color = new Color(1f, 0.92f, 0.55f);

        TextMeshPro text;
        float hideAt = -1f;

        public bool Visible => text != null && text.gameObject.activeSelf;

        void EnsureText()
        {
            if (text != null) return;
            text = GetComponentInChildren<TextMeshPro>(true);
            if (text == null)
            {
                var go = new GameObject("Text");
                go.transform.SetParent(transform, false);
                text = go.AddComponent<TextMeshPro>();
            }
            var f = font != null ? font : SubtitleFontSet.Resolve(null, SubtitleLanguage.En);
            if (f != null) text.font = f;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            text.outlineWidth = 0.2f;
            text.outlineColor = new Color32(0, 0, 0, 200);
            text.gameObject.SetActive(false);
        }

        /// <summary>Show text; seconds &lt;= 0 keeps it until <see cref="Hide"/>.</summary>
        public void Show(string label, float seconds = 0f)
        {
            EnsureText();
            text.text = label;
            text.gameObject.SetActive(true);
            hideAt = seconds > 0f ? Time.time + seconds : -1f;
        }

        /// <summary>Change the text of a visible label without touching its hide timer (P2: humming note).</summary>
        public void SetText(string label)
        {
            EnsureText();
            text.text = label;
        }

        public void Hide()
        {
            if (text != null) text.gameObject.SetActive(false);
            hideAt = -1f;
        }

        void LateUpdate()
        {
            if (text == null || !text.gameObject.activeSelf) return;
            if (hideAt > 0f && Time.time >= hideAt) { Hide(); return; }
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 away = transform.position - cam.transform.position;
            if (away.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
