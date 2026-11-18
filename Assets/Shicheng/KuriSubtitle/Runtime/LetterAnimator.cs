using System;
using TMPro;
using UnityEngine;

namespace KuriSubtitle
{
    /// <summary>
    /// 挂在一个 TextMeshProUGUI 上，逐字做入场和下落动画。不给每个字建子物体：直接改写 TMP 网格里每个字的四个顶点和颜色。
    /// <para>排版交给 TMP（整段文字一开始就排好，没轮到的字只是透明），每个字的状态和运动在
    /// <see cref="SubtitleMath.Advance"/>（纯逻辑）里算，这里只负责把结果写进网格。</para>
    /// <para>TMP 每次重新生成网格（文字、字号、图集变化）都会在上传之前回调 OnPreRenderText，
    /// 在那里重新记下原始顶点并立刻写回动画结果，所以不会闪出一帧完整的文字。</para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class LetterAnimator : MonoBehaviour
    {
        private TextMeshProUGUI _tmp;
        private LetterState[] _letters = new LetterState[64];
        private int _count;
        private TMP_MeshInfo[] _source;      // TMP 排好的原始顶点 / 颜色
        private Func<float, float> _ease;

        private float? _pendingDuration;     // 下一批新字用这个总时长平均分配
        private float _nextAppearAt;
        private float _typingEndsAt;
        private bool _animating;
        private bool _allGone = true;
        private bool _fallScheduled;
        private float _fallStartsAt;

        public SubtitleStyle Style { get; set; }

        /// <summary>整体缩放：样式里的像素量（偏移、重力、漂移、地面）都乘它。</summary>
        public float Scale { get; set; } = 1f;

        /// <summary>地面相对字幕区底部的位置（已经是画布像素，不再乘 Scale）；null = 用样式的 floorY。</summary>
        public float? FloorOverride { get; set; }

        public ILetterFall Fall { get; set; } = SimpleLetterFall.Shared;

        /// <summary>还有字没出现完。</summary>
        public bool IsTyping => Time.unscaledTime < _typingEndsAt;

        /// <summary>已经开始往下掉了。</summary>
        public bool HasStartedFalling => _fallScheduled && Time.unscaledTime >= _fallStartsAt;

        /// <summary>没有任何字还在显示。</summary>
        public bool IsDone => _allGone;

        private void Awake()
        {
            _tmp = GetComponent<TextMeshProUGUI>();
            _ease = t => Style != null && Style.easing != null ? Style.easing.Evaluate(t) : t;
        }

        private void OnEnable()
        {
            _tmp.OnPreRenderText += OnPreRenderText;
        }

        private void OnDisable()
        {
            _tmp.OnPreRenderText -= OnPreRenderText;
        }

        /// <summary>换一段新文字，从第一个字开始逐个出现。duration 有值时在这段时间内平均出完，否则按样式的 charInterval。</summary>
        public void Begin(string text, float? duration)
        {
            _count = 0;
            _source = null;
            _fallScheduled = false;
            _allGone = true;
            _typingEndsAt = 0f;
            _nextAppearAt = Time.unscaledTime;
            _pendingDuration = duration;
            _tmp.text = text;
            _tmp.ForceMeshUpdate(); // → OnPreRenderText → 建立每个字的状态
        }

        /// <summary>流式追加：新的字接在后面继续逐个出现，已有的字不受影响。</summary>
        public void Append(string chunk)
        {
            _pendingDuration = null;
            _tmp.text += chunk;
            _tmp.ForceMeshUpdate();
        }

        /// <summary>
        /// 安排下落。dropHidden = false：等字全部出现后再过 delay 秒开始落；
        /// dropHidden = true（被打断 / 下一句来了）：现在就落，还没出现的字直接不要了。
        /// </summary>
        public void ScheduleFall(float delay, bool dropHidden)
        {
            if (_count == 0 || Style == null) return;

            float now = Time.unscaledTime;
            float startsAt = dropHidden ? now : Mathf.Max(now, _typingEndsAt) + Mathf.Max(0f, delay);
            if (_fallScheduled && startsAt >= _fallStartsAt) return; // 已经安排了更早的

            _fallScheduled = true;
            _fallStartsAt = startsAt;
            int ordinal = 0;
            for (int i = 0; i < _count; i++)
            {
                ref LetterState letter = ref _letters[i];
                if (letter.Phase == LetterPhase.Gone || letter.Phase == LetterPhase.Falling) continue;
                if (dropHidden && letter.Phase == LetterPhase.Hidden)
                {
                    letter.Phase = LetterPhase.Gone;
                    continue;
                }

                letter.FallAt = startsAt + ordinal * Mathf.Max(0f, Style.fallStagger);
                ordinal++;
            }

            if (dropHidden) _typingEndsAt = 0f;
            _animating = true;
        }

        /// <summary>取消还没开始的下落（流式追加时用）。</summary>
        public void CancelFall()
        {
            if (!_fallScheduled || HasStartedFalling) return;

            _fallScheduled = false;
            for (int i = 0; i < _count; i++) _letters[i].FallAt = float.PositiveInfinity;
        }

        public void Clear()
        {
            _count = 0;
            _source = null;
            _fallScheduled = false;
            _allGone = true;
            _typingEndsAt = 0f;
            _animating = false;
            _tmp.text = "";
        }

        private void LateUpdate()
        {
            if (!_animating || _count == 0 || _source == null || Style == null) return;

            TMP_TextInfo info = _tmp.textInfo;
            Simulate(info, Time.unscaledTime, Time.unscaledDeltaTime);
            Write(info);
            _tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        private void OnPreRenderText(TMP_TextInfo info)
        {
            if (Style == null) return;

            AddNewLetters(info);
            _source = info.CopyMeshInfoVertexData();
            Write(info); // TMP 紧接着会把 meshInfo 上传，不用自己 UpdateVertexData
        }

        /// <summary>TMP 里比已有状态多出来的字（Begin / Append 之后）：排出现时间，定随机量。</summary>
        private void AddNewLetters(TMP_TextInfo info)
        {
            int total = info.characterCount;
            if (total < _count) _count = total;
            if (total == _count) return;

            int visible = 0;
            for (int i = _count; i < total; i++)
            {
                if (info.characterInfo[i].isVisible) visible++;
            }

            if (_letters.Length < total) Array.Resize(ref _letters, Mathf.Max(total, _letters.Length * 2));

            float interval = SubtitleMath.CharInterval(visible, Style.charInterval, _pendingDuration);
            float at = Mathf.Max(Time.unscaledTime, _nextAppearAt);
            for (int i = _count; i < total; i++)
            {
                if (!info.characterInfo[i].isVisible)
                {
                    _letters[i] = new LetterState { Phase = LetterPhase.Gone }; // 空格、换行：没有可画的
                    continue;
                }

                float tilt = UnityEngine.Random.Range(Style.startTiltDegMin, Style.startTiltDegMax)
                    * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
                _letters[i] = LetterState.Create(at, tilt, UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f));
                _typingEndsAt = at + Mathf.Max(0f, Style.appearDuration);
                at += interval;
            }

            _nextAppearAt = at;
            _pendingDuration = null;
            _count = total;
            if (visible > 0)
            {
                _allGone = false;
                _animating = true;
            }
        }

        private void Simulate(TMP_TextInfo info, float now, float dt)
        {
            EntranceParams entrance = Style.Entrance(Scale);
            FallParams fall = Style.Fall(Scale);
            float floorLine = _tmp.rectTransform.rect.yMin + (FloorOverride ?? Style.floorY * Scale);
            ILetterFall fallImpl = Fall ?? SimpleLetterFall.Shared;
            int limit = Mathf.Min(_count, info.characterCount);

            bool animating = false;
            bool allGone = true;
            for (int i = 0; i < limit; i++)
            {
                ref LetterState letter = ref _letters[i];
                if (letter.Phase == LetterPhase.Gone) continue;

                if (letter.Phase != LetterPhase.Falling)
                {
                    letter.Floor = Mathf.Min(0f, floorLine - info.characterInfo[i].bottomLeft.y);
                }

                SubtitleMath.Advance(ref letter, now, dt, entrance, fall, fallImpl, _ease);

                if (letter.Phase != LetterPhase.Gone) allGone = false;
                if (letter.Phase != LetterPhase.Stable || !float.IsPositiveInfinity(letter.FallAt)) animating = true;
            }

            _allGone = allGone;
            _animating = animating; // 全部站稳、又没安排下落：之后不用每帧改网格
        }

        /// <summary>把每个字的状态写进 TMP 的网格：绕字的中心缩放、旋转，再平移；颜色只改 alpha。</summary>
        private void Write(TMP_TextInfo info)
        {
            int limit = Mathf.Min(_count, info.characterCount);
            for (int i = 0; i < limit; i++)
            {
                TMP_CharacterInfo character = info.characterInfo[i];
                if (!character.isVisible) continue;

                int material = character.materialReferenceIndex;
                int v = character.vertexIndex;
                if (material >= _source.Length || material >= info.meshInfo.Length) continue;

                Vector3[] from = _source[material].vertices;
                Color32[] fromColors = _source[material].colors32;
                Vector3[] to = info.meshInfo[material].vertices;
                Color32[] toColors = info.meshInfo[material].colors32;
                if (from == null || to == null || v + 3 >= from.Length || v + 3 >= to.Length) continue;

                ref LetterState letter = ref _letters[i];
                bool shown = letter.Phase != LetterPhase.Hidden && letter.Phase != LetterPhase.Gone && letter.Alpha > 0f;
                float alpha = shown ? Mathf.Clamp01(letter.Alpha) : 0f;

                Vector3 center = (from[v] + from[v + 2]) * 0.5f;
                float radians = letter.Angle * Mathf.Deg2Rad;
                float cos = Mathf.Cos(radians);
                float sin = Mathf.Sin(radians);
                for (int k = 0; k < 4; k++)
                {
                    if (shown)
                    {
                        Vector3 d = (from[v + k] - center) * letter.Scale;
                        to[v + k] = new Vector3(
                            center.x + d.x * cos - d.y * sin + letter.X,
                            center.y + d.x * sin + d.y * cos + letter.Y,
                            center.z);
                    }
                    else
                    {
                        to[v + k] = from[v + k];
                    }

                    Color32 color = fromColors[v + k];
                    color.a = (byte)(color.a * alpha);
                    toColors[v + k] = color;
                }
            }
        }
    }
}
