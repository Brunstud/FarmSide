using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

namespace DeskSide.Avatar
{
    /// <summary>
    /// 表情控制（VRM 1.0 Expression）。
    /// <para>情绪标签 → VRM 预设：neutral→neutral，joy→happy，fun→relaxed，sad→sad，angry→angry，
    /// surprised→surprised，shy→happy×0.5，think→neutral。</para>
    /// <para>同一时刻只有一个情绪生效，切换时旧的淡出、新的淡入（线性）。
    /// 口型（aa/ih/ou/ee/oh）和眨眼（blink）是独立通道，互不覆盖：口型由 <see cref="SetMouth"/> 写入，
    /// 眨眼由 BlinkController 写入。情绪和口型用的是不同的 ExpressionKey，SetExpression 不会动口型的权重，
    /// SetMouth 也不会动情绪的权重；VRM 运行时把它们叠加到网格上（这批模型的表情没有设置 overrideMouth）。</para>
    /// <para>叠加的副作用（笑的嘴型 + 张大嘴会穿模）由口型一侧处理：LipSyncDriver 按 <see cref="EyeClosure"/> 压低口型，
    /// 这里另外提供一个总的口型权重缩放 <see cref="MouthWeightScale"/>。</para>
    /// <para>权重在 Update 里写进 Vrm10Runtime.Expression，Vrm10Instance 在 LateUpdate 统一结算到网格。</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExpressionController : MonoBehaviour
    {
        /// <summary>支持的情绪标签（小写，不带方括号）。</summary>
        public static readonly string[] Tags =
        {
            "neutral", "joy", "fun", "sad", "angry", "surprised", "shy", "think",
        };

        // 由本组件管理的情绪预设。口型和眨眼不在这里。
        private static readonly ExpressionPreset[] EmotionPresets =
        {
            ExpressionPreset.neutral,
            ExpressionPreset.happy,
            ExpressionPreset.relaxed,
            ExpressionPreset.sad,
            ExpressionPreset.angry,
            ExpressionPreset.surprised,
        };

        [SerializeField] private AvatarLoader avatarLoader;

        [Tooltip("口型权重的总缩放：SetMouth 传进来的值乘上它再写到模型上。嘴张得太夸张就调小。")]
        [Range(0f, 1f)]
        [SerializeField] private float mouthWeightScale = 1f;

        private readonly ExpressionKey[] _emotionKeys = new ExpressionKey[EmotionPresets.Length];
        private readonly float[] _current = new float[EmotionPresets.Length];
        private readonly float[] _target = new float[EmotionPresets.Length];
        private readonly float[] _speed = new float[EmotionPresets.Length];

        private readonly ExpressionKey[] _mouthKeys =
        {
            ExpressionKey.Aa, ExpressionKey.Ih, ExpressionKey.Ou, ExpressionKey.Ee, ExpressionKey.Oh,
        };

        private readonly float[] _mouth = new float[5];

        private Vrm10Instance _instance;

        /// <summary>最近一次 SetExpression 的标签。</summary>
        public string CurrentTag { get; private set; } = "neutral";

        /// <summary>
        /// 当前表情让眼睛闭合的程度（0–1）。目前只有 happy（joy / shy）会闭眼。
        /// BlinkController 用它来压低眨眼权重，避免「笑眼 + 眨眼」叠加导致眼皮穿模。
        /// </summary>
        public float EyeClosure => _current[IndexOf(ExpressionPreset.happy)];

        private void Awake()
        {
            for (int i = 0; i < EmotionPresets.Length; i++)
            {
                _emotionKeys[i] = ExpressionKey.CreateFromPreset(EmotionPresets[i]);
            }
        }

        private void OnEnable()
        {
            if (avatarLoader == null) return;
            avatarLoader.AvatarChanged += Bind;
            if (avatarLoader.Current != null) Bind(avatarLoader.Current);
        }

        private void OnDisable()
        {
            if (avatarLoader != null) avatarLoader.AvatarChanged -= Bind;
        }

        /// <summary>
        /// 绑定到（新的）模型，并把当前的表情和口型立刻应用上去。换装后由 AvatarLoader.AvatarChanged 触发。
        /// </summary>
        public void Bind(Vrm10Instance instance)
        {
            _instance = instance;
            Apply();
        }

        /// <summary>
        /// 切换情绪。
        /// </summary>
        /// <param name="tag">情绪标签，见 <see cref="Tags"/>；可以带方括号，不区分大小写。</param>
        /// <param name="weight">强度 0–1（shy 会再乘 0.5）。</param>
        /// <param name="fadeSeconds">过渡时间（秒）；≤0 表示立刻切换。</param>
        /// <returns>false = 不认识的标签（表情保持不变）。</returns>
        public bool SetExpression(string tag, float weight = 1f, float fadeSeconds = 0.25f)
        {
            if (!TryMapTag(tag, out string normalized, out ExpressionPreset preset, out float scale))
            {
                Debug.LogWarning($"[DeskSide] 未知的表情标签：{tag}");
                return false;
            }

            CurrentTag = normalized;
            float goal = Mathf.Clamp01(weight) * scale;
            int active = IndexOf(preset);

            for (int i = 0; i < _target.Length; i++)
            {
                _target[i] = i == active ? goal : 0f;
                if (fadeSeconds <= 0f)
                {
                    _current[i] = _target[i];
                    _speed[i] = 0f;
                }
                else
                {
                    // 每个通道都用同样的时间走完各自的距离，新旧表情同时到位。
                    _speed[i] = Mathf.Abs(_target[i] - _current[i]) / fadeSeconds;
                }
            }

            if (fadeSeconds <= 0f) Apply();
            return true;
        }

        /// <summary>口型权重的总缩放（0–1）。<see cref="SetMouth"/> 的值乘上它再写到模型上。</summary>
        public float MouthWeightScale
        {
            get => mouthWeightScale;
            set
            {
                mouthWeightScale = Mathf.Clamp01(value);
                ApplyMouth();
            }
        }

        /// <summary>
        /// 当前写到模型上的口型权重（已经乘过 <see cref="MouthWeightScale"/>）。下标：0 aa，1 ih，2 ou，3 ee，4 oh。
        /// </summary>
        public float GetMouthWeight(int channel)
        {
            return channel >= 0 && channel < _mouth.Length ? _mouth[channel] * Mathf.Clamp01(mouthWeightScale) : 0f;
        }

        /// <summary>
        /// 设置五个元音口型的权重（0–1）。由 LipSyncDriver 每帧调用；说完话后传全 0。
        /// 只写口型的五个通道，不影响情绪和眨眼。
        /// </summary>
        public void SetMouth(float aa, float ih, float ou, float ee, float oh)
        {
            _mouth[0] = Mathf.Clamp01(aa);
            _mouth[1] = Mathf.Clamp01(ih);
            _mouth[2] = Mathf.Clamp01(ou);
            _mouth[3] = Mathf.Clamp01(ee);
            _mouth[4] = Mathf.Clamp01(oh);
            ApplyMouth();
        }

        /// <summary>
        /// 标签 → (规范化标签, VRM 预设, 强度系数)。
        /// </summary>
        public static bool TryMapTag(string tag, out string normalized, out ExpressionPreset preset, out float scale)
        {
            normalized = null;
            preset = ExpressionPreset.neutral;
            scale = 1f;
            if (string.IsNullOrWhiteSpace(tag)) return false;

            normalized = tag.Trim().Trim('[', ']').ToLowerInvariant();
            switch (normalized)
            {
                case "neutral": preset = ExpressionPreset.neutral; return true;
                case "joy": preset = ExpressionPreset.happy; return true;
                case "fun": preset = ExpressionPreset.relaxed; return true;
                case "sad": preset = ExpressionPreset.sad; return true;
                case "angry": preset = ExpressionPreset.angry; return true;
                case "surprised": preset = ExpressionPreset.surprised; return true;
                case "shy": preset = ExpressionPreset.happy; scale = 0.5f; return true;
                case "think": preset = ExpressionPreset.neutral; return true;
                default: normalized = null; return false;
            }
        }

        private void Update()
        {
            bool changed = false;
            float dt = Time.deltaTime;
            for (int i = 0; i < _current.Length; i++)
            {
                if (Mathf.Approximately(_current[i], _target[i])) continue;
                _current[i] = Mathf.MoveTowards(_current[i], _target[i], _speed[i] * dt);
                changed = true;
            }

            if (changed) ApplyEmotions();
        }

        private void Apply()
        {
            ApplyEmotions();
            ApplyMouth();
        }

        private void ApplyEmotions()
        {
            Vrm10RuntimeExpression expression = RuntimeExpression();
            if (expression == null) return;
            for (int i = 0; i < _emotionKeys.Length; i++)
            {
                expression.SetWeight(_emotionKeys[i], _current[i]);
            }
        }

        private void ApplyMouth()
        {
            Vrm10RuntimeExpression expression = RuntimeExpression();
            if (expression == null) return;
            float scale = Mathf.Clamp01(mouthWeightScale);
            for (int i = 0; i < _mouthKeys.Length; i++)
            {
                expression.SetWeight(_mouthKeys[i], _mouth[i] * scale);
            }
        }

        private Vrm10RuntimeExpression RuntimeExpression()
        {
            // 模型被销毁后 Unity 的 == null 为 true。
            if (_instance == null) return null;
            return _instance.Runtime?.Expression;
        }

        private static int IndexOf(ExpressionPreset preset)
        {
            int index = Array.IndexOf(EmotionPresets, preset);
            return index < 0 ? 0 : index;
        }
    }
}
