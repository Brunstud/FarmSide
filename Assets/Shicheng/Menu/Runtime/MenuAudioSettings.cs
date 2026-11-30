using System;
using System.Collections.Generic;
using TMPro;
using FarmSide.Comfort;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Yunfan;

namespace FarmSide.Menu
{
    [DefaultExecutionOrder(50)]
    public sealed class MenuAudioSettings : MonoBehaviour
    {
        const string MasterVolume = "MasterVolume";
        static readonly Color PanelColor = new(0.08f, 0.17f, 0.14f);
        static readonly Color TrackColor = new(0.26f, 0.42f, 0.35f);
        // Settings Back reads as a small wooden plank on the M7 signboard.
        static readonly Color PlankColor = new(0.45f, 0.30f, 0.17f);

        [SerializeField] AudioMixer mixer;
        [SerializeField] Canvas canvas;
        [SerializeField] FeedbackPlayer feedback;

        readonly List<Graphic> labels = new();
        readonly List<Graphic> accents = new();
        readonly List<Action> refreshValues = new();
        MenuController menu;
        MenuConfig config;
        SettingsBoard board;
        Slider master, fov;
        TMP_Text masterValue, preview;
        bool initialized;
        readonly ProgressReset.Prompt resetPrompt = new();
        Image resetPlank;
        TMP_Text resetLabel;

        public void Configure(AudioMixer source, Canvas panel, FeedbackPlayer click)
        {
            mixer = source;
            canvas = panel;
            feedback = click;
        }

        void Awake()
        {
            menu = GetComponentInParent<MenuController>();
            config = menu.Config;
            var raycaster = GetComponent<TrackedDeviceGraphicRaycaster>();
            raycaster.ignoreReversedGraphics = true;
            raycaster.checkFor2DOcclusion = false;
            raycaster.checkFor3DOcclusion = false;
            canvas.sortingOrder = 1;

            // Upgrade the generated M3 scene in place so it works before an Editor rebuild.
            foreach (Transform child in transform)
            {
                if (child == feedback.transform) continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            foreach (var legacyBack in transform.parent.GetComponentsInChildren<MenuButton>(true))
                if (legacyBack.ButtonCommand == MenuButton.Command.Back)
                    legacyBack.gameObject.SetActive(false);

            var area = (RectTransform)transform;
            float width = area.sizeDelta.x;
            float height = area.sizeDelta.y;
            float column = (width - 48f) * 0.5f;
            float x = (column + 16f) * 0.5f;
            float row = (height - 62f) / 4f;
            // I-B: the Accessibility column has five rows now (FOV Restriction); the Audio column keeps its four.
            float rowA = (height - 62f) / 5f;
            float top = height * 0.5f - 50f;
            var background = Image(area, "Panel", Vector2.zero, area.sizeDelta, PanelColor);
            Label(area, "Audio", new Vector2(-x, top + 24f), new Vector2(column, 34f), 32f);
            Label(area, "Accessibility", new Vector2(x, top + 24f), new Vector2(column, 34f), 32f);

            // The same component used in the bedroom owns the session state and applies the settings.
            board = gameObject.AddComponent<SettingsBoard>();
            board.mixer = mixer;
            board.handFont = config.settingsHandFont != null ? config.settingsHandFont : config.font;
            board.simpleFont = TMP_Settings.defaultFontAsset != null ? TMP_Settings.defaultFontAsset : config.font;
            board.click = feedback;

            board.music = AddSlider(area, "Music", -x, top, column, row, 0f, 1f, 1f);
            board.sfx = AddSlider(area, "Sound Effects", -x, top - row, column, row, 0f, 1f, 1f);
            board.ambience = AddSlider(area, "Ambience", -x, top - row * 2f, column, row, 0f, 1f, 1f);
            master = AddSlider(area, "Master Volume", -x, top - row * 3f, column, row, 0f, 1f, 1f, true);
            board.plainFont = AddToggle(area, "Plain Font", x, top, column, rowA);
            board.textSize = AddSlider(area, "Text Size", x, top - rowA, column, rowA, 0.8f, 1.5f, 1f);
            board.height = AddSlider(area, "Player Height", x, top - rowA * 2f, column, rowA, -0.5f, 0.5f, 0f);
            // Same slider class, drag handling, styling and High Contrast colouring as Player Height; stored in PlayerPrefs.
            fov = AddSlider(area, "FOV Restriction", x, top - rowA * 3f, column, rowA, 0f, 1f,
                ComfortSettings.FovRestriction, false, ComfortSettings.Label);
            board.highContrast = AddToggle(area, "High Contrast", x, top - rowA * 4f, column, rowA);

            float footerY = -height * 0.5f - 32f;
            preview = Label(area, "Text Preview", new Vector2(-x, footerY), new Vector2(column, 54f), 29f);
            preview.alignment = TextAlignmentOptions.Center;
            preview.font = board.handFont;

            // The right footer column is shared: Reset Progress (wide, left) and Back (narrow, right).
            float backWidth = column * 0.34f;
            float resetWidth = column - backWidth - 12f;
            float left = x - column * 0.5f;
            var back = Image(area, "Back", new Vector2(left + column - backWidth * 0.5f, footerY), new Vector2(backWidth, 54f), PlankColor, true);
            var backButton = back.gameObject.AddComponent<Button>();
            Style(backButton, back);
            backButton.onClick.AddListener(menu.CloseSettings);
            Label(back.rectTransform, "Back", Vector2.zero, back.rectTransform.sizeDelta, 35f).alignment =
                TextAlignmentOptions.Center;

            resetPlank = Image(area, "Reset Progress", new Vector2(left + resetWidth * 0.5f, footerY), new Vector2(resetWidth, 54f), PlankColor, true);
            var resetButton = resetPlank.gameObject.AddComponent<Button>();
            Style(resetButton, resetPlank);
            resetButton.onClick.AddListener(OnResetClicked);
            resetLabel = Label(resetPlank.rectTransform, ProgressReset.IdleLabel, Vector2.zero, resetPlank.rectTransform.sizeDelta, 30f);
            resetLabel.alignment = TextAlignmentOptions.Center;
            resetLabel.enableAutoSizing = true;
            resetLabel.fontSizeMin = 16f;
            resetLabel.fontSizeMax = 30f;
            resetPlank.gameObject.SetActive(false);

            board.panels = new Graphic[] { background, back, resetPlank };
            board.labels = labels.ToArray();
            board.accents = accents.ToArray();
        }

        void OnEnable()
        {
            resetPrompt.Cancel();   // a half-confirmed reset never survives leaving the page
            canvas.worldCamera = Camera.main;
            if (initialized) Refresh();
        }

        void Start()
        {
            master.onValueChanged.AddListener(SetMaster);
            fov.onValueChanged.AddListener(v => ComfortSettings.FovRestriction = v);   // applies live; saved when the page closes
            board.plainFont.onValueChanged.AddListener(_ => UpdatePreview());
            board.textSize.onValueChanged.AddListener(_ => UpdatePreview());
            initialized = true;
            Refresh();
        }

        void OnDisable() => ComfortSettings.Save();

        void Update()
        {
            if (resetPlank == null) return;
            bool available = menu.CanResetProgress;
            if (resetPlank.gameObject.activeSelf != available) resetPlank.gameObject.SetActive(available);
            if (!available) { resetPrompt.Cancel(); return; }
            resetPrompt.Tick(Time.unscaledTime);
            if (resetLabel.text != resetPrompt.Label) resetLabel.text = resetPrompt.Label;
        }

        void OnResetClicked()
        {
            if (!menu.CanResetProgress) return;
            bool run = resetPrompt.Tap(Time.unscaledTime);
            if (feedback != null) feedback.Play();   // the same wooden knock as every other Settings control
            if (run && !menu.TryResetProgress(out _)) resetPrompt.Cancel();
            resetLabel.text = resetPrompt.Label;
        }

        void Refresh()
        {
            fov.SetValueWithoutNotify(ComfortSettings.FovRestriction);
            // SettingsBoard initializes with SetValueWithoutNotify, so update the display from its controls.
            foreach (var refresh in refreshValues) refresh();
            ReadMaster();
            UpdatePreview();
        }

        void UpdatePreview()
        {
            preview.font = board.plainFont.isOn ? board.simpleFont : board.handFont;
            preview.fontSize = 29f * HintPanel.TextScale;
        }

        void SetMaster(float volume)
        {
            if (!mixer.SetFloat(MasterVolume, volume < 0.001f ? -80f : 20f * Mathf.Log10(volume)))
                Debug.LogWarning("[Menu] Could not set HouseMixer MasterVolume.", this);
            ReadMaster();
        }

        void ReadMaster()
        {
            master.interactable = mixer.GetFloat(MasterVolume, out float decibels);
            float volume = decibels <= -79.9f ? 0f : Mathf.Pow(10f, decibels / 20f);
            master.SetValueWithoutNotify(volume);
            masterValue.text = master.interactable ? Percent(master.value) : "Unavailable";
        }

        Slider AddSlider(RectTransform area, string name, float x, float top, float width, float row,
            float min, float max, float initial, bool isMaster = false, Func<float, string> format = null)
        {
            const float ValueWidth = 102f;
            const float HandleWidth = 30f;
            Label(area, name, new Vector2(x - ValueWidth * 0.5f, top - 16f),
                new Vector2(width - ValueWidth, 33f), 32f);
            var value = Label(area, "", new Vector2(x + (width - ValueWidth) * 0.5f, top - 16f),
                new Vector2(ValueWidth, 33f), 29f);
            value.alignment = TextAlignmentOptions.MidlineRight;

            var hit = Image(area, name + " Slider", new Vector2(x, top - row * 0.67f),
                new Vector2(width, row * 0.57f), new Color(1f, 1f, 1f, 0.02f), true);
            var track = Image(hit.rectTransform, "Track", Vector2.zero,
                new Vector2(width - HandleWidth, 10f), TrackColor);
            var travel = Rect(hit.rectTransform, "Handle Area", Vector2.zero,
                new Vector2(track.rectTransform.sizeDelta.x, hit.rectTransform.sizeDelta.y));
            var handle = Image(travel, "Handle", Vector2.zero, new Vector2(HandleWidth, 35f), config.chalk, true);
            accents.Add(handle);

            var slider = hit.gameObject.AddComponent<MenuSettingsSlider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(initial);
            slider.handleRect = handle.rectTransform;
            Style(slider, handle);
            if (isMaster) masterValue = value;
            else
            {
                void Display(float v) =>
                    value.text = format != null ? format(v) : min < 0f ? FormattableString.Invariant($"{v:+0.00;-0.00;0.00} m") : Percent(v);
                slider.onValueChanged.AddListener(Display);
                refreshValues.Add(() => Display(slider.value));
            }
            return slider;
        }

        Toggle AddToggle(RectTransform area, string name, float x, float top, float width, float row)
        {
            float hitHeight = row * 0.75f;
            var hit = Image(area, name + " Toggle", new Vector2(x, top - row * 0.44f),
                new Vector2(width, hitHeight), TrackColor, true);
            Label(hit.rectTransform, name, new Vector2(-30f, 0f), new Vector2(width - 86f, hitHeight), 32f);
            var indicator = Image(hit.rectTransform, "On Indicator", new Vector2(width * 0.5f - 25f, 0f),
                new Vector2(26f, 26f), config.chalk);
            var value = Label(hit.rectTransform, "", new Vector2(width * 0.5f - 62f, 0f), new Vector2(50f, hitHeight), 26f);
            value.alignment = TextAlignmentOptions.MidlineRight;
            accents.Add(indicator);

            var toggle = hit.gameObject.AddComponent<Toggle>();
            toggle.graphic = indicator;
            toggle.SetIsOnWithoutNotify(false);
            Style(toggle, hit);
            void Display(bool on) => value.text = on ? "On" : "Off";
            toggle.onValueChanged.AddListener(Display);
            refreshValues.Add(() => Display(toggle.isOn));
            return toggle;
        }

        static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

        static void Style(Selectable control, Graphic target)
        {
            control.targetGraphic = target;
            control.transition = Selectable.Transition.ColorTint;
            control.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        TextMeshProUGUI Label(RectTransform parent, string text, Vector2 position, Vector2 size, float fontSize)
        {
            var label = Rect(parent, text, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = config.font;
            label.fontSize = fontSize;
            label.color = config.chalk;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.text = text;
            labels.Add(label);
            return label;
        }

        static Image Image(RectTransform parent, string name, Vector2 position, Vector2 size, Color color, bool hit = false)
        {
            var image = Rect(parent, name, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = hit;
            return image;
        }

        static RectTransform Rect(RectTransform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
