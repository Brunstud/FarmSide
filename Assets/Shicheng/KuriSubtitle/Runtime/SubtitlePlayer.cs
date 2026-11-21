using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace KuriSubtitle
{
    /// <summary>
    /// 字幕的对外门面。挂在一个 RectTransform 上：它的轴心就是字幕区的底边中点，文字从这里往上排。
    /// <list type="bullet">
    /// <item><see cref="Show"/>：显示一段新的话（上一段立刻落下）。按文字的语言自动选样式和字体。</item>
    /// <item><see cref="Append"/>：流式追加到当前这段后面。</item>
    /// <item><see cref="FinishCurrent"/>：这段说完了，开始下落计时；immediate = true 时马上落（被打断）。</item>
    /// </list>
    /// 同时在场的可能有好几行（一行正在出字，前几行正在往下掉），每行是一个 TextMeshProUGUI + <see cref="LetterAnimator"/>，用完回收。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SubtitlePlayer : MonoBehaviour
    {
        private const string SdfShaderName = "TextMeshPro/Distance Field"; // 完整版 SDF：描边不靠关键字，支持外发光

        [SerializeField] private SubtitleStyle styleEn;
        [SerializeField] private SubtitleStyle styleZh;
        [SerializeField] private SubtitleFontSet fontSet;

        private sealed class Line
        {
            public TextMeshProUGUI Tmp;
            public LetterAnimator Animator;
            public SubtitleStyle Style;
            public SubtitleLanguage Language;
            public string Speaker;
            public string Text;
            public int AppliedVersion;
            public float AppliedScale;
        }

        private readonly List<Line> _lines = new List<Line>();
        private Line _current;
        private string _lastSpeaker;
        private Shader _sdfShader;

        /// <summary>强制用某种语言的样式和字体；null = 按文字自动判定。</summary>
        public SubtitleLanguage? ForcedLanguage { get; set; }

        /// <summary>整体缩放（字号、行宽、动画里的像素量）。</summary>
        public float Scale { get; set; } = 1f;

        /// <summary>地面相对字幕区底部的位置（画布像素，负数 = 在下面）；null = 用样式的 floorY。</summary>
        public float? FloorOverride { get; set; }

        /// <summary>下落的实现，默认是轻量积分。</summary>
        public ILetterFall Fall { get; set; } = SimpleLetterFall.Shared;

        /// <summary>当前这段还有字没出现完。</summary>
        public bool IsBusy => _current != null && _current.Animator.IsTyping;

        /// <summary>有一段话正停在那里（还没开始往下掉）。</summary>
        public bool HasCurrent => _current != null;

        public Color? SpeakerTintOverride { get; set; }

        /// <summary>字体集（P0：心声字幕复用同一套字体）。</summary>
        public SubtitleFontSet FontSet => fontSet;

        public void ConfigureEnglish(SubtitleStyle style, SubtitleFontSet fonts)
        {
            styleEn = style;
            fontSet = fonts;
        }

        public SubtitleStyle StyleFor(SubtitleLanguage language)
        {
            if (language == SubtitleLanguage.Zh)
            {
                if (styleZh == null)
                {
                    styleZh = ScriptableObject.CreateInstance<SubtitleStyle>();
                    styleZh.ApplyZhPreset();
                }

                return styleZh;
            }

            if (styleEn == null) styleEn = ScriptableObject.CreateInstance<SubtitleStyle>();
            return styleEn;
        }

        /// <summary>显示一段话。duration 有值时字在这段时间内平均出完（和语音对齐），否则按样式的 charInterval。</summary>
        public void Show(string text, string speakerId, float? duration)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            DropCurrent();
            Line line = Acquire();
            line.Speaker = speakerId;
            line.Text = text.Trim();
            _lastSpeaker = speakerId;
            Configure(line);
            line.Animator.Begin(line.Text, duration);
            if (line.Style.fallMode == SubtitleFallMode.AfterHold) line.Animator.ScheduleFall(line.Style.holdSeconds, false);
            _current = line;
        }

        /// <summary>流式追加。当前没有正在显示的段（或者它已经开始掉了）时，相当于用上一次的说话人 Show 一段新的。</summary>
        public void Append(string chunk)
        {
            if (string.IsNullOrEmpty(chunk)) return;
            if (_current == null || _current.Animator.HasStartedFalling)
            {
                Show(chunk, _lastSpeaker, null);
                return;
            }

            _current.Animator.CancelFall();
            _current.Text += chunk;
            if ((ForcedLanguage ?? LanguageDetector.Detect(_current.Text)) != _current.Language) Configure(_current);
            _current.Animator.Append(chunk);
            if (_current.Style.fallMode == SubtitleFallMode.AfterHold) _current.Animator.ScheduleFall(_current.Style.holdSeconds, false);
        }

        /// <summary>
        /// 当前这段说完了：字全部出现后再停留 holdSeconds 就落下。
        /// immediate = true（被打断）：已经出现的字马上落下，还没出现的不要了。
        /// </summary>
        public void FinishCurrent(bool immediate = false)
        {
            if (_current == null) return;
            if (immediate) DropCurrent();
            else _current.Animator.ScheduleFall(_current.Style.holdSeconds, false);
        }

        /// <summary>立刻清掉所有字（包括正在往下掉的）。</summary>
        public void Clear()
        {
            foreach (Line line in _lines)
            {
                line.Animator.Clear();
                line.Tmp.gameObject.SetActive(false);
            }

            _current = null;
        }

        private void Update()
        {
            foreach (Line line in _lines)
            {
                if (!line.Tmp.gameObject.activeSelf) continue;

                if (line != _current && line.Animator.IsDone)
                {
                    line.Animator.Clear();
                    line.Tmp.gameObject.SetActive(false);
                    continue;
                }

                line.Animator.Scale = Scale;
                line.Animator.FloorOverride = FloorOverride;
                line.Animator.Fall = Fall;

                // 样式在 Inspector 里被改了（或者缩放变了）：重新应用外观。动画参数是每帧现读的，不用管。
                if (line.AppliedVersion != line.Style.Version || !Mathf.Approximately(line.AppliedScale, Scale)) Apply(line);
            }

            if (_current != null && (_current.Animator.HasStartedFalling || _current.Animator.IsDone)) _current = null;
        }

        private void DropCurrent()
        {
            if (_current == null) return;
            _current.Animator.ScheduleFall(0f, true);
            _current = null;
        }

        private Line Acquire()
        {
            Line line = null;
            foreach (Line candidate in _lines)
            {
                if (!candidate.Tmp.gameObject.activeSelf)
                {
                    line = candidate;
                    break;
                }
            }

            if (line == null)
            {
                var go = new GameObject("Line", typeof(RectTransform));
                go.layer = gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = Vector2.zero;

                var tmp = go.AddComponent<TextMeshProUGUI>();
                tmp.raycastTarget = false; // 字幕不接收射线：不挡点击
                tmp.richText = false;
                tmp.textWrappingMode = TextWrappingModes.Normal;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.enableVertexGradient = true;

                line = new Line { Tmp = tmp, Animator = go.AddComponent<LetterAnimator>() };
                _lines.Add(line);
            }

            line.Tmp.gameObject.SetActive(true);
            line.Tmp.transform.SetAsLastSibling();
            return line;
        }

        /// <summary>按文字的语言定样式和字体，然后应用外观。</summary>
        private void Configure(Line line)
        {
            line.Language = ForcedLanguage ?? LanguageDetector.Detect(line.Text);
            line.Style = StyleFor(line.Language);
            line.Animator.Style = line.Style;
            line.Animator.Scale = Scale;
            line.Animator.FloorOverride = FloorOverride;
            line.Animator.Fall = Fall;

            TMP_FontAsset font = SubtitleFontSet.Resolve(fontSet, line.Language);
            if (font != null && line.Tmp.font != font) line.Tmp.font = font;
            Apply(line);
        }

        private void Apply(Line line)
        {
            SubtitleStyle style = line.Style;
            TextMeshProUGUI tmp = line.Tmp;
            line.AppliedVersion = style.Version;
            line.AppliedScale = Scale;

            tmp.fontSize = style.fontSize * Scale;
            tmp.color = SpeakerTintOverride ?? style.SpeakerTint(line.Speaker);
            tmp.colorGradient = new VertexGradient(style.topColor, style.topColor, style.bottomColor, style.bottomColor);
            tmp.characterSpacing = style.characterSpacing;
            tmp.alignment = style.alignment == SubtitleAlign.Left ? TextAlignmentOptions.BottomLeft
                : style.alignment == SubtitleAlign.Right ? TextAlignmentOptions.BottomRight
                : TextAlignmentOptions.Bottom;
            tmp.rectTransform.sizeDelta = new Vector2(style.lineWidth * Scale, 0f);

            // 描边和外发光直接写在这一行自己的材质实例上（换字体后 TMP 会换材质，所以每次都重新写）。
            Material material = tmp.fontMaterial;
            if (material == null) return;

            if (_sdfShader == null) _sdfShader = Shader.Find(SdfShaderName);
            if (_sdfShader != null && material.shader != _sdfShader) material.shader = _sdfShader;

            material.SetFloat(ShaderUtilities.ID_OutlineWidth, style.outlineWidth);
            material.SetColor(ShaderUtilities.ID_OutlineColor, style.outlineColor);
            SetKeyword(material, ShaderUtilities.Keyword_Outline, style.outlineWidth > 0f); // 只有 Mobile 着色器需要
            material.SetFloat(ShaderUtilities.ID_GlowOuter, style.glowOuter);
            material.SetFloat(ShaderUtilities.ID_GlowInner, 0f);
            material.SetFloat(ShaderUtilities.ID_GlowOffset, 0f);
            material.SetColor(ShaderUtilities.ID_GlowColor, style.glowColor);
            SetKeyword(material, ShaderUtilities.Keyword_Glow, style.glowOuter > 0f);

            tmp.UpdateMeshPadding(); // 描边 / 发光变宽了，字的四边形要跟着变大
            tmp.SetVerticesDirty();
        }

        private static void SetKeyword(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }
    }
}
