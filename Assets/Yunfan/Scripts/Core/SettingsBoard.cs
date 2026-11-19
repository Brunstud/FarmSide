using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace Yunfan
{
    // Accessibility board on the bedroom wall: volumes, plain font, text size, player height, high contrast.
    // The values are static, so they survive the board being unloaded and apply to things loaded later.
    public class SettingsBoard : MonoBehaviour
    {
        public AudioMixer mixer;
        public Slider music, sfx, ambience, textSize, height;
        public Toggle plainFont, highContrast;
        public TMP_FontAsset handFont, simpleFont;
        public Graphic[] panels;    // go black in high contrast
        public Graphic[] accents;   // go yellow
        public Graphic[] labels;    // go white
        public FeedbackPlayer click;

        static readonly float[] volumes = { 1f, 1f, 1f };
        static readonly string[] volumeNames = { "MusicVolume", "SfxVolume", "AmbienceVolume" };
        static bool simplified;
        static float heightOffset;
        static Transform offsetNode;
        static float baseY, lastY;
        // font size each text was built with
        static readonly Dictionary<TMP_Text, float> baseSizes = new Dictionary<TMP_Text, float>();

        Color[] panelColors, accentColors, labelColors;
        float nextScan, lastClick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            volumes[0] = volumes[1] = volumes[2] = 1f;
            simplified = false;
            heightOffset = 0f;
            offsetNode = null;
            baseSizes.Clear();
            HintPanel.HighContrast = false;
            HintPanel.TextScale = 1f;
            HintPanel.Font = null;
            HintPanel.SfxGroup = null;
        }

        void Start()
        {
            panelColors = System.Array.ConvertAll(panels, g => g.color);
            accentColors = System.Array.ConvertAll(accents, g => g.color);
            labelColors = System.Array.ConvertAll(labels, t => t.color);
            HintPanel.SfxGroup = mixer.FindMatchingGroups("SFX")[0];

            music.SetValueWithoutNotify(volumes[0]);
            sfx.SetValueWithoutNotify(volumes[1]);
            ambience.SetValueWithoutNotify(volumes[2]);
            textSize.SetValueWithoutNotify(HintPanel.TextScale);
            height.SetValueWithoutNotify(heightOffset);
            plainFont.SetIsOnWithoutNotify(simplified);
            highContrast.SetIsOnWithoutNotify(HintPanel.HighContrast);

            music.onValueChanged.AddListener(v => SetVolume(0, v));
            // the click lets you hear the effects level while dragging
            sfx.onValueChanged.AddListener(v => { SetVolume(1, v); Click(); });
            ambience.onValueChanged.AddListener(v => SetVolume(2, v));
            textSize.onValueChanged.AddListener(v => { HintPanel.TextScale = v; ApplyText(); });
            height.onValueChanged.AddListener(v => { heightOffset = v; ApplyHeight(); });
            plainFont.onValueChanged.AddListener(v => { simplified = v; Click(); ApplyText(); });
            highContrast.onValueChanged.AddListener(v => { HintPanel.HighContrast = v; Click(); ApplyContrast(); });

            for (int i = 0; i < 3; i++) SetVolume(i, volumes[i]);
            ApplyContrast();
        }

        void Update()
        {
            // things loaded after the board still pick the settings up
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.5f;
            var canvas = GetComponent<Canvas>();
            if (canvas.worldCamera == null) canvas.worldCamera = Camera.main;
            ApplyText();
            ApplyHeight();
        }

        void SetVolume(int i, float v)
        {
            volumes[i] = v;
            mixer.SetFloat(volumeNames[i], v < 0.001f ? -80f : Mathf.Log10(v) * 20f);
        }

        // Only text that was built with the handwriting font is ours to change.
        void ApplyText()
        {
            var font = simplified ? simpleFont : handFont;
            HintPanel.Font = font;
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // hint panels size themselves when they show
                if (t.GetComponentInParent<HintPanel>() != null)
                {
                    if (t.font != font) t.font = font;
                    continue;
                }
                if (!baseSizes.TryGetValue(t, out float size))
                {
                    if (t.font != handFont) continue;
                    baseSizes[t] = size = t.fontSize;
                }
                if (t.font != font) t.font = font;
                // the board keeps its own size so the rows don't run into each other
                float s = size * (t.transform.IsChildOf(transform) ? 1f : HintPanel.TextScale);
                if (!Mathf.Approximately(t.fontSize, s)) t.fontSize = s;
            }
        }

        void Click()
        {
            if (Time.unscaledTime - lastClick < 0.15f) return;
            lastClick = Time.unscaledTime;
            click.Play();
        }

        // Moves the rig's camera offset node; the rig itself is not changed.
        void ApplyHeight()
        {
            if (offsetNode == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin == null || origin.CameraFloorOffsetObject == null) return;
                offsetNode = origin.CameraFloorOffsetObject.transform;
                baseY = lastY = offsetNode.localPosition.y;
            }
            var p = offsetNode.localPosition;
            // the rig moves this node itself once tracking starts (to 0 on a headset); follow it
            if (!Mathf.Approximately(p.y, lastY)) baseY = p.y;
            lastY = p.y = baseY + heightOffset;
            offsetNode.localPosition = p;
        }

        void ApplyContrast()
        {
            bool on = HintPanel.HighContrast;
            for (int i = 0; i < panels.Length; i++) panels[i].color = on ? Color.black : panelColors[i];
            for (int i = 0; i < accents.Length; i++) accents[i].color = on ? HintPanel.Yellow : accentColors[i];
            for (int i = 0; i < labels.Length; i++) labels[i].color = on ? Color.white : labelColors[i];
            foreach (var t in FindObjectsByType<TaskTracker>(FindObjectsSortMode.None)) t.Refresh();
        }
    }
}
