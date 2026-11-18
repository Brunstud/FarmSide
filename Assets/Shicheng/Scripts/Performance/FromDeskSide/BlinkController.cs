using UnityEngine;
using UniVRM10;

namespace DeskSide.Avatar
{
    /// <summary>
    /// 自动眨眼：每隔 3–6 秒（随机）眨一次，一次约 0.15 秒，通过 VRM 1.0 的 blink 表情实现。
    /// <para>当前表情本身已经闭眼时（joy 的笑眼），眨眼权重会按 ExpressionController.EyeClosure 压低。</para>
    /// <para><see cref="SetEnabled"/> 用来整体开关（以后的翻转模式等场景会关掉它）。</para>
    /// <para><see cref="SetHeldClosed"/>（任务 1）：把眼睛慢慢闭上并一直保持，睡觉时用；放开后睁眼并恢复自动眨眼。换装不影响它。</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BlinkController : MonoBehaviour
    {
        private enum Phase
        {
            Waiting,
            Closing,
            Closed,
            Opening,
        }

        [SerializeField] private AvatarLoader avatarLoader;
        [Tooltip("可选：用来在笑眼时压低眨眼")]
        [SerializeField] private ExpressionController expressionController;

        [Header("Timing (seconds)")]
        [SerializeField] private float minInterval = 3f;
        [SerializeField] private float maxInterval = 6f;
        [SerializeField] private float closeDuration = 0.06f;
        [SerializeField] private float closedDuration = 0.03f;
        [SerializeField] private float openDuration = 0.06f;
        [Tooltip("SetHeldClosed(true)：用多少秒把眼睛闭上")]
        [SerializeField] private float heldCloseDuration = 0.8f;
        [Tooltip("SetHeldClosed(false)：用多少秒把眼睛睁开")]
        [SerializeField] private float heldOpenDuration = 0.3f;

        private Vrm10Instance _instance;
        private bool _blinkEnabled = true;
        private Phase _phase = Phase.Waiting;
        private float _timer;
        private float _lastWritten = -1f;
        private bool _heldClosed;
        private float _heldWeight;

        /// <summary>自动眨眼是否开启。</summary>
        public bool IsEnabled => _blinkEnabled;

        /// <summary>眼睛是否被要求一直闭着（<see cref="SetHeldClosed"/>）。</summary>
        public bool IsHeldClosed => _heldClosed;

        private void OnEnable()
        {
            ScheduleNext();
            if (avatarLoader == null) return;
            avatarLoader.AvatarChanged += Bind;
            if (avatarLoader.Current != null) Bind(avatarLoader.Current);
        }

        private void OnDisable()
        {
            if (avatarLoader != null) avatarLoader.AvatarChanged -= Bind;
            Write(0f);
        }

        /// <summary>绑定到（新的）模型。换装后由 AvatarLoader.AvatarChanged 触发。</summary>
        public void Bind(Vrm10Instance instance)
        {
            _instance = instance;
            _lastWritten = -1f;
            ScheduleNext();
        }

        /// <summary>
        /// 开关自动眨眼。关闭时立刻睁眼，并且不再写 blink 权重（其他系统可以接管 blink）。
        /// </summary>
        public void SetEnabled(bool value)
        {
            if (_blinkEnabled == value) return;
            _blinkEnabled = value;
            if (value)
            {
                ScheduleNext();
            }
            else
            {
                _phase = Phase.Waiting;
                Write(0f);
            }
        }

        /// <summary>
        /// 闭眼并保持（睡觉）。true = 慢慢闭上，之后一直闭着，期间不眨眼；false = 睁开，恢复自动眨眼。
        /// 和 <see cref="SetEnabled"/> 无关：自动眨眼关着的时候也能闭眼保持。换装后新模型的眼睛同样是闭着的。
        /// </summary>
        public void SetHeldClosed(bool value)
        {
            if (_heldClosed == value) return;
            _heldClosed = value;
            if (!value) ScheduleNext(); // 睁开之后隔一会儿再眨
        }

        private void Update()
        {
            if (_instance == null) return;

            // 闭眼保持（以及放开之后睁眼的那一小段）优先于自动眨眼。
            if (_heldClosed || _heldWeight > 0f)
            {
                float duration = _heldClosed ? heldCloseDuration : heldOpenDuration;
                float step = duration <= 0f ? 1f : Time.deltaTime / duration;
                _heldWeight = Mathf.MoveTowards(_heldWeight, _heldClosed ? 1f : 0f, step);

                float held = _heldWeight;
                if (expressionController != null) held *= 1f - Mathf.Clamp01(expressionController.EyeClosure);
                Write(held);
                return;
            }

            if (!_blinkEnabled) return;

            _timer -= Time.deltaTime;
            float weight = 0f;

            switch (_phase)
            {
                case Phase.Waiting:
                    if (_timer <= 0f) Enter(Phase.Closing, closeDuration);
                    break;

                case Phase.Closing:
                    weight = 1f - Progress(closeDuration);
                    if (_timer <= 0f) Enter(Phase.Closed, closedDuration);
                    break;

                case Phase.Closed:
                    weight = 1f;
                    if (_timer <= 0f) Enter(Phase.Opening, openDuration);
                    break;

                case Phase.Opening:
                    weight = Progress(openDuration);
                    if (_timer <= 0f) ScheduleNext();
                    break;
            }

            if (expressionController != null)
            {
                weight *= 1f - Mathf.Clamp01(expressionController.EyeClosure);
            }

            Write(weight);
        }

        /// <summary>当前阶段还剩多少（1 → 0）。</summary>
        private float Progress(float duration)
        {
            return duration <= 0f ? 0f : Mathf.Clamp01(_timer / duration);
        }

        private void Enter(Phase phase, float duration)
        {
            _phase = phase;
            _timer = duration;
        }

        private void ScheduleNext()
        {
            _phase = Phase.Waiting;
            _timer = Random.Range(Mathf.Min(minInterval, maxInterval), Mathf.Max(minInterval, maxInterval));
        }

        private void Write(float weight)
        {
            if (_instance == null) return;
            if (Mathf.Approximately(weight, _lastWritten)) return;

            Vrm10RuntimeExpression expression = _instance.Runtime?.Expression;
            if (expression == null) return;

            expression.SetWeight(ExpressionKey.Blink, weight);
            _lastWritten = weight;
        }
    }
}
