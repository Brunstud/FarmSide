using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KuriSubtitle
{
    /// <summary>
    /// 字幕调参场景的控制条：一个输入框 + 语言切换 + 播放 / 重置 / 连续播放 3 段示例。
    /// 样式参数不在这里调 —— Play 模式下直接在 Inspector 里改 Style_En / Style_Zh 资产，立即生效。
    /// 界面用普通 uGUI 运行时生成（输入框是旧的 InputField，中文输入法没问题）。
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class SubtitleLab : MonoBehaviour
    {
        private static readonly string[] SamplesEn =
        {
            "Hey! You're finally back.",
            "I baked something sweet while you were away...",
            "Wanna try it? Just one bite!",
        };

        private static readonly string[] SamplesZh =
        {
            "你终于回来啦！",
            "你不在的时候，我烤了点甜的东西……",
            "要不要尝一口？就一口！",
        };

        private static readonly string[] LanguageNames = { "语言：自动", "语言：English", "语言：中文" };

        [SerializeField] private SubtitlePlayer player;

        private Font _font;
        private InputField _input;
        private Text _languageLabel;
        private int _language; // 0 自动，1 英文，2 中文
        private Coroutine _sequence;

        private void Awake()
        {
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Segoe UI", "Arial" }, 18);
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _input = CreateInput(new Vector2(0f, 76f), new Vector2(620f, 40f));
            _languageLabel = CreateButton(LanguageNames[0], -237f, CycleLanguage);
            CreateButton("播放", -79f, Play);
            CreateButton("重置", 79f, ResetAll);
            CreateButton("连播 3 段", 237f, PlaySequence);
        }

        private void Play()
        {
            if (player == null) return;
            StopSequence();
            string text = string.IsNullOrWhiteSpace(_input.text) ? Samples()[0] : _input.text;
            player.Show(text, "kuri", null);
        }

        private void ResetAll()
        {
            StopSequence();
            if (player != null) player.Clear();
        }

        private void PlaySequence()
        {
            if (player == null) return;
            StopSequence();
            _sequence = StartCoroutine(Sequence());
        }

        private IEnumerator Sequence()
        {
            string[] samples = Samples();
            for (int i = 0; i < samples.Length; i++)
            {
                // 「自动」时中间一段换成另一种语言，顺便看语言判定和说话人颜色。
                string text = _language == 0 && i == 1 ? SamplesZh[i] : samples[i];
                player.Show(text, i == 1 ? "user" : "kuri", null);
                yield return null;
                while (player.IsBusy) yield return null;
                yield return new WaitForSecondsRealtime(1.2f);
            }

            player.FinishCurrent();
            _sequence = null;
        }

        private void CycleLanguage()
        {
            _language = (_language + 1) % LanguageNames.Length;
            _languageLabel.text = LanguageNames[_language];
            if (player == null) return;
            player.ForcedLanguage = _language == 1 ? SubtitleLanguage.En
                : _language == 2 ? SubtitleLanguage.Zh
                : (SubtitleLanguage?)null;
        }

        private string[] Samples() => _language == 2 ? SamplesZh : SamplesEn;

        private void StopSequence()
        {
            if (_sequence != null) StopCoroutine(_sequence);
            _sequence = null;
        }

        // ------------------------------------------------------------------ UI

        private RectTransform CreateRect(string objectName, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private Text CreateText(Transform parent, string content, Color color, TextAnchor anchor)
        {
            RectTransform rect = CreateRect("Text", parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(10f, 4f);
            rect.offsetMax = new Vector2(-10f, -4f);

            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = 18;
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        private Text CreateButton(string label, float x, UnityAction onClick)
        {
            RectTransform rect = CreateRect("Button", transform, new Vector2(x, 24f), new Vector2(150f, 40f));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.32f, 0.22f, 0.45f, 1f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            return CreateText(rect, label, Color.white, TextAnchor.MiddleCenter);
        }

        private InputField CreateInput(Vector2 position, Vector2 size)
        {
            RectTransform rect = CreateRect("Input", transform, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.95f);

            var dark = new Color(0.15f, 0.12f, 0.2f, 1f);
            Text placeholder = CreateText(rect, "输入要播放的文字（留空 = 第一段示例），然后点「播放」", new Color(dark.r, dark.g, dark.b, 0.45f), TextAnchor.MiddleLeft);
            Text text = CreateText(rect, "", dark, TextAnchor.MiddleLeft);

            var field = rect.gameObject.AddComponent<InputField>();
            field.targetGraphic = image;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }
    }
}
