using System;
using System.Collections.Generic;
using DeskSide.Voice;
using UnityEngine;
using UniVRM10;

namespace DeskSide.Avatar
{
    /// <summary>
    /// 口型同步：把正在播放的语音分析成五个元音（uLipSync），写进 <see cref="ExpressionController.SetMouth"/>。
    ///
    /// <para><b>数据从哪来</b>（<see cref="SourceMode"/>）：</para>
    /// <list type="bullet">
    /// <item><b>ClipLookahead（默认）</b>：每帧按 AudioSource 的播放位置，直接从 AudioClip 里取采样喂给 uLipSync
    /// （<c>uLipSync.OnDataReceived</c>，和 uLipSync 自己在 WebGL 上的做法一样）。好处是可以「预读」：
    /// <see cref="mouthDelayMs"/> 为负数时取的是播放位置之后的数据，口型就能比声音早；而且不受播放音量影响。</item>
    /// <item><b>AudioFilter</b>：uLipSync 的标准接法 —— AudioSource 所在节点上的 <c>uLipSyncAudioSource</c> 在音频线程把数据转给 uLipSync。
    /// 这种方式只能把口型推后，不能提前；而且音量调得很小时口型也会变小。留作退路。</item>
    /// </list>
    ///
    /// <para><b>没有 Profile 时</b>（uLipSync 组件的 profile 为空）：自动退回「音量模式」，只按音量大小开合 aa。</para>
    ///
    /// <para><b>处理步骤</b>：主元音（uLipSync 认出的 A/I/U/E/O，认成 "-" 就是闭嘴）→ 五个通道各自平滑；
    /// 音量（对数）→ 开合程度，上升快、下降慢；两者相乘 × 总增益，低于阈值的归零；
    /// 笑眼（happy）时按 <see cref="ExpressionController.EyeClosure"/> 压低，避免和笑的嘴型叠加后穿模。</para>
    ///
    /// <para>语音结束 / 被打断（AudioSource 不在播了）、换模型时嘴立即闭合。</para>
    ///
    /// <para>执行顺序排在 uLipSync 之前：这一帧喂的数据，uLipSync 当帧就能排进分析任务，下一帧出结果。</para>
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    public sealed class LipSyncDriver : MonoBehaviour
    {
        /// <summary>口型分析用的音频数据从哪来。</summary>
        public enum SourceMode
        {
            /// <summary>按播放位置从 AudioClip 里取（可以预读）。</summary>
            ClipLookahead = 0,

            /// <summary>uLipSync 标准方式：音频线程的 OnAudioFilterRead。</summary>
            AudioFilter = 1,
        }

        private const int ChannelCount = 5;       // aa ih ou ee oh
        private const int FeedChunk = 256;        // 每次喂给 uLipSync 的采样数（输出采样率下约 5 ms）
        private const double WindowSeconds = 0.064; // uLipSync 的分析窗：1024 点 @ 16 kHz
        private const double MaxCatchUpSeconds = 0.25;
        private const int StaleFramesAfterStart = 2;

        [Header("引用（由 SceneBuilder 连线）")]
        [SerializeField] private AvatarLoader avatarLoader;
        [SerializeField] private ExpressionController expressionController;
        [SerializeField] private SpeechPlayer speechPlayer;
        [SerializeField] private uLipSync.uLipSync lipSync;
        [SerializeField] private uLipSync.uLipSyncAudioSource audioSourceProxy;

        [Header("对齐")]
        [Tooltip("口型分析的数据来源。ClipLookahead：从 AudioClip 预读（默认，延迟可正可负）。AudioFilter：uLipSync 标准方式（只能推后）。")]
        [SerializeField] private SourceMode sourceMode = SourceMode.ClipLookahead;

        [Tooltip("口型延迟（毫秒）。正数 = 口型比声音晚；负数 = 口型比声音早。觉得嘴慢半拍就往负的方向调，每次 20 左右。")]
        [Range(-200f, 200f)]
        [SerializeField] private float mouthDelayMs = -40f;

        [Header("开合")]
        [Tooltip("总增益：嘴张得不够大就调大。")]
        [Range(0f, 3f)]
        [SerializeField] private float gain = 1f;

        [Tooltip("音量下限（RMS 的 log10）。低于它嘴完全闭上。-2.3 ≈ 0.005。")]
        [SerializeField] private float minVolume = -2.3f;

        [Tooltip("音量上限（RMS 的 log10）。高于它嘴张到最大。-1.1 ≈ 0.08。")]
        [SerializeField] private float maxVolume = -1.1f;

        [Tooltip("阈值：算出来的口型权重低于它就当作 0，免得嘴一直微微张着。")]
        [Range(0f, 0.3f)]
        [SerializeField] private float weightThreshold = 0.03f;

        [Header("平滑")]
        [Tooltip("张嘴的时间常数（秒）。小 = 跟得紧。")]
        [Range(0.005f, 0.3f)]
        [SerializeField] private float attackSeconds = 0.04f;

        [Tooltip("闭嘴的时间常数（秒）。比张嘴慢一点，嘴不会抖。")]
        [Range(0.005f, 0.5f)]
        [SerializeField] private float releaseSeconds = 0.10f;

        [Tooltip("元音之间切换的时间常数（秒）。")]
        [Range(0.005f, 0.3f)]
        [SerializeField] private float vowelBlendSeconds = 0.05f;

        [Header("和表情的配合")]
        [Tooltip("笑眼（happy）完全生效时，口型被压低的比例。0 = 不压，1 = 笑的时候嘴不动。")]
        [Range(0f, 1f)]
        [SerializeField] private float happyMouthDamp = 0.5f;

        // uLipSync Profile 里的音素名 → 通道下标（aa ih ou ee oh）。
        private static readonly string[] PhonemeNames = { "A", "I", "U", "E", "O" };

        private readonly float[] _vowel = new float[ChannelCount];  // 元音混合（平滑后）
        private readonly float[] _output = new float[ChannelCount]; // 最后写进 SetMouth 的值
        private float _openness;
        private bool _mouthDirty;

        // ClipLookahead：喂数据的状态
        private readonly float[] _chunk = new float[FeedChunk];
        private float[] _clipBuffer = new float[4096];
        private AudioClip _fedClip;
        private double _fedPosition;   // 已经喂到 clip 的哪个采样（clip 采样率下，可以是负数 / 小数）
        private float _feedRms;        // 这一帧喂进去的数据的 RMS（音量模式用）
        private int _staleFrames;

        // AudioFilter：延迟队列
        private struct Sample
        {
            public float Time;
            public int Vowel;
            public float Openness;
        }

        private readonly Queue<Sample> _delayQueue = new Queue<Sample>();
        private Sample _delayed;
        private readonly float[] _outputData = new float[256];

        private SourceMode _appliedMode = (SourceMode)(-1);
        private bool _wasPlaying;
        private bool _warnedNoLipSync;

        /// <summary>是否在用元音分析（uLipSync 有 Profile）。false = 音量模式，只开合 aa。</summary>
        public bool IsVowelMode => lipSync != null && lipSync.profile != null;

        /// <summary>当前的数据来源。</summary>
        public SourceMode Mode => sourceMode;

        /// <summary>口型延迟（毫秒）。正数 = 口型晚，负数 = 口型早。运行时可以改。</summary>
        public float MouthDelayMs
        {
            get => mouthDelayMs;
            set => mouthDelayMs = Mathf.Clamp(value, -200f, 200f);
        }

        /// <summary>当前输出的口型权重（0–1）。下标：0 aa，1 ih，2 ou，3 ee，4 oh。</summary>
        public float GetWeight(int channel)
        {
            return channel >= 0 && channel < ChannelCount ? _output[channel] : 0f;
        }

        private void OnEnable()
        {
            if (avatarLoader != null) avatarLoader.AvatarChanged += OnAvatarChanged;
        }

        private void OnDisable()
        {
            if (avatarLoader != null) avatarLoader.AvatarChanged -= OnAvatarChanged;
            CloseMouth();
        }

        private void Start()
        {
            if (lipSync == null)
            {
                Debug.LogWarning("[DeskSide] LipSyncDriver 没有连上 uLipSync 组件，口型用音量模式。请重新执行 DeskSide/Build Scene。");
            }
            else if (lipSync.profile == null)
            {
                Debug.LogWarning("[DeskSide] uLipSync 没有 Profile，口型退回音量模式（只按音量开合）。校准方法见 docs/STEP3_TEST.md。");
            }
            else
            {
                Debug.Log($"[DeskSide] 口型：uLipSync Profile = {lipSync.profile.name}，来源 = {sourceMode}，延迟 = {mouthDelayMs:0} ms");
            }

            ApplySourceMode();
        }

        /// <summary>嘴立即闭合，并清掉平滑和延迟的状态（打断、换模型时用）。</summary>
        public void CloseMouth()
        {
            Array.Clear(_vowel, 0, ChannelCount);
            Array.Clear(_output, 0, ChannelCount);
            _openness = 0f;
            _delayQueue.Clear();
            _delayed = default;
            _staleFrames = StaleFramesAfterStart;
            if (expressionController != null) expressionController.SetMouth(0f, 0f, 0f, 0f, 0f);
            _mouthDirty = false;
        }

        private void OnAvatarChanged(Vrm10Instance instance)
        {
            // 新模型从闭嘴开始；正在说话的话，下一帧起会重新张开。
            CloseMouth();
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (_appliedMode != sourceMode) ApplySourceMode();

            _feedRms = 0f;
            AudioSource source = speechPlayer != null ? speechPlayer.Source : null;
            bool playing = source != null && source.isPlaying && source.clip != null;

            if (!playing)
            {
                _fedClip = null;
                return;
            }

            if (sourceMode == SourceMode.ClipLookahead) FeedFromClip(source);
        }

        private void LateUpdate()
        {
            AudioSource source = speechPlayer != null ? speechPlayer.Source : null;
            bool playing = source != null && source.isPlaying && source.clip != null;

            if (!playing)
            {
                // 播完 / 被打断：立即闭嘴，不走平滑。
                if (_wasPlaying || _mouthDirty) CloseMouth();
                _wasPlaying = false;
                return;
            }

            if (!_wasPlaying)
            {
                _wasPlaying = true;
                _staleFrames = StaleFramesAfterStart;
                _delayQueue.Clear();
                _delayed = default;
            }

            // 这一帧的目标：主元音 + 开合程度。
            int vowel = -1;
            float openness = 0f;
            if (_staleFrames > 0)
            {
                // 刚开始播：uLipSync 手里还是上一句末尾的结果，先不用。
                _staleFrames--;
            }
            else
            {
                ReadAnalysis(source, out vowel, out openness);
            }

            if (sourceMode == SourceMode.AudioFilter && mouthDelayMs > 0.5f)
            {
                ApplyDelay(ref vowel, ref openness);
            }

            float dt = Time.unscaledDeltaTime;

            // 元音混合：往「主元音 = 1，其余 = 0」靠。
            float blend = Smoothing(dt, vowelBlendSeconds);
            for (int i = 0; i < ChannelCount; i++)
            {
                float target = i == vowel ? 1f : 0f;
                _vowel[i] += (target - _vowel[i]) * blend;
            }

            // 开合：张得快，闭得慢。
            _openness += (openness - _openness) * Smoothing(dt, openness > _openness ? attackSeconds : releaseSeconds);

            float scale = Mathf.Max(0f, gain);
            if (expressionController != null)
            {
                scale *= 1f - Mathf.Clamp01(happyMouthDamp) * Mathf.Clamp01(expressionController.EyeClosure);
            }

            for (int i = 0; i < ChannelCount; i++)
            {
                float weight = Mathf.Clamp01(_vowel[i] * _openness * scale);
                _output[i] = weight < weightThreshold ? 0f : weight;
            }

            if (expressionController != null)
            {
                expressionController.SetMouth(_output[0], _output[1], _output[2], _output[3], _output[4]);
                _mouthDirty = true;
            }
        }

        /// <summary>取这一帧的分析结果：主元音（-1 = 没有 / 闭嘴）和开合程度（0–1）。</summary>
        private void ReadAnalysis(AudioSource source, out int vowel, out float openness)
        {
            vowel = -1;
            openness = 0f;

            if (IsVowelMode)
            {
                uLipSync.LipSyncInfo info = lipSync.result;
                openness = NormalizeVolume(info.rawVolume);
                vowel = openness > 0f ? IndexOfPhoneme(info.phoneme) : -1;
                return;
            }

            // 音量模式：只开合 aa。
            float rms = sourceMode == SourceMode.ClipLookahead ? _feedRms : OutputRms(source);
            openness = NormalizeVolume(rms);
            vowel = openness > 0f ? 0 : -1;
        }

        /// <summary>AudioFilter 模式下把口型推后 mouthDelayMs：结果先进队列，到时间再拿出来用。</summary>
        private void ApplyDelay(ref int vowel, ref float openness)
        {
            float now = Time.unscaledTime;
            _delayQueue.Enqueue(new Sample { Time = now, Vowel = vowel, Openness = openness });

            float due = now - mouthDelayMs * 0.001f;
            while (_delayQueue.Count > 0 && _delayQueue.Peek().Time <= due)
            {
                _delayed = _delayQueue.Dequeue();
            }

            vowel = _delayed.Openness > 0f ? _delayed.Vowel : -1;
            openness = _delayed.Openness;
        }

        // ------------------------------------------------------------------ feeding (ClipLookahead)

        /// <summary>
        /// 把 clip 里「上次喂到的位置 → 播放位置 + 预读量」这一段重采样到输出采样率，分成小块喂给 uLipSync。
        /// 超出 clip 两头的部分按静音处理。
        /// </summary>
        private void FeedFromClip(AudioSource source)
        {
            AudioClip clip = source.clip;
            int clipRate = clip.frequency;
            int outRate = AudioSettings.outputSampleRate;
            if (clipRate <= 0 || outRate <= 0 || clip.channels != 1) return;

            // 负的延迟 = 预读：分析的是「还没播到」的数据。
            double target = source.timeSamples - mouthDelayMs * 0.001 * clipRate;

            if (clip != _fedClip)
            {
                // 新的一句：从目标位置往前一个分析窗开始喂，把 uLipSync 缓冲里上一句的尾巴冲掉。
                _fedClip = clip;
                _fedPosition = target - WindowSeconds * clipRate;
            }

            if (target - _fedPosition > MaxCatchUpSeconds * clipRate)
            {
                // 卡了一下：中间的不补了，只要最近的一个分析窗。
                _fedPosition = target - WindowSeconds * clipRate;
            }

            double step = (double)clipRate / outRate; // 每个输出采样对应多少个 clip 采样
            int chunks = (int)((target - _fedPosition) / (step * FeedChunk));
            if (chunks <= 0) return;

            // 一次把这一段要用的 clip 数据读出来（只读 clip 范围内的部分，范围外当作 0）。
            double end = _fedPosition + chunks * FeedChunk * step;
            int readStart = Mathf.Max(0, (int)Math.Floor(_fedPosition));
            int readEnd = Mathf.Min(clip.samples, (int)Math.Ceiling(end) + 2);
            int readCount = readEnd - readStart;
            if (readCount > 0)
            {
                if (_clipBuffer.Length < readCount) _clipBuffer = new float[Mathf.NextPowerOfTwo(readCount)];
                // GetData 会把整个数组填满（超出 clip 末尾的部分从头绕回来）；下面只用 readCount 以内的。
                if (!clip.GetData(_clipBuffer, readStart)) readCount = 0;
            }

            double sumSquares = 0.0;
            bool vowelMode = IsVowelMode;
            for (int c = 0; c < chunks; c++)
            {
                for (int i = 0; i < FeedChunk; i++)
                {
                    double position = _fedPosition + i * step;
                    int index = (int)Math.Floor(position);
                    float fraction = (float)(position - index);
                    float a = SampleAt(index - readStart, readCount);
                    float b = SampleAt(index + 1 - readStart, readCount);
                    float value = a + (b - a) * fraction;
                    _chunk[i] = value;
                    sumSquares += value * value;
                }

                _fedPosition += FeedChunk * step;
                if (vowelMode) lipSync.OnDataReceived(_chunk, 1);
            }

            _feedRms = Mathf.Sqrt((float)(sumSquares / (chunks * FeedChunk)));
        }

        private float SampleAt(int index, int count)
        {
            return index >= 0 && index < count ? _clipBuffer[index] : 0f;
        }

        /// <summary>
        /// 切换数据来源。ClipLookahead 时把 uLipSync 的代理停用并摘掉监听，保证音频线程不会同时往里喂数据；
        /// AudioFilter 时恢复。uLipSync.audioSourceProxy 一直指着代理，所以它自己的 OnAudioFilterRead 始终不生效。
        /// </summary>
        private void ApplySourceMode()
        {
            _appliedMode = sourceMode;
            _fedClip = null;
            _delayQueue.Clear();
            _delayed = default;

            if (lipSync == null || audioSourceProxy == null)
            {
                if (!_warnedNoLipSync && sourceMode == SourceMode.AudioFilter)
                {
                    _warnedNoLipSync = true;
                    Debug.LogWarning("[DeskSide] LipSyncDriver 缺少 uLipSync 或 uLipSyncAudioSource 引用，AudioFilter 模式用不了。");
                }

                return;
            }

            if (lipSync.audioSourceProxy != audioSourceProxy) lipSync.audioSourceProxy = audioSourceProxy;

            bool useFilter = sourceMode == SourceMode.AudioFilter;
            // 先摘再加：不管 uLipSync 自己有没有加过监听，结果都是「恰好一个」或「没有」。
            audioSourceProxy.onAudioFilterRead.RemoveListener(lipSync.OnDataReceived);
            if (useFilter) audioSourceProxy.onAudioFilterRead.AddListener(lipSync.OnDataReceived);
            audioSourceProxy.enabled = useFilter;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>RMS → 0–1 的开合程度（对数刻度，和 uLipSync 的做法一致）。</summary>
        private float NormalizeVolume(float rms)
        {
            if (rms <= 1e-6f) return 0f;
            float range = Mathf.Max(maxVolume - minVolume, 1e-3f);
            return Mathf.Clamp01((Mathf.Log10(rms) - minVolume) / range);
        }

        private float OutputRms(AudioSource source)
        {
            source.GetOutputData(_outputData, 0);
            float sum = 0f;
            for (int i = 0; i < _outputData.Length; i++)
            {
                sum += _outputData[i] * _outputData[i];
            }

            return Mathf.Sqrt(sum / _outputData.Length);
        }

        private static int IndexOfPhoneme(string phoneme)
        {
            if (string.IsNullOrEmpty(phoneme)) return -1;
            for (int i = 0; i < PhonemeNames.Length; i++)
            {
                if (string.Equals(phoneme, PhonemeNames[i], StringComparison.OrdinalIgnoreCase)) return i;
            }

            return -1; // "-"（无声 / 噪声）和其他自定义音素：闭嘴
        }

        /// <summary>一阶平滑在 dt 时间里该走的比例（和帧率无关）。</summary>
        private static float Smoothing(float dt, float timeConstant)
        {
            return timeConstant <= 1e-4f ? 1f : 1f - Mathf.Exp(-dt / timeConstant);
        }
    }
}
