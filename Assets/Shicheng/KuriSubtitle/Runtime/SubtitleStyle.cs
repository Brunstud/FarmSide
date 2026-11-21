using System;
using System.Collections.Generic;
using UnityEngine;

namespace KuriSubtitle
{
    public enum SubtitleAlign
    {
        Left,
        Center,
        Right,
    }

    public enum SubtitleFallMode
    {
        /// <summary>下一句开始时落下（说完后没有下一句，就在 holdSeconds 之后落下）。</summary>
        OnNextLine,

        /// <summary>全部出现后停留 holdSeconds 就落下。</summary>
        AfterHold,
    }

    [Serializable]
    public struct SpeakerColor
    {
        [Tooltip("说话人 id（Show 的 speakerId，不分大小写）。")]
        public string id;

        [Tooltip("这个说话人的主色，会乘在竖向渐变上。")]
        public Color color;
    }

    /// <summary>
    /// 一套字幕样式。所有参数都可以在 Play 模式下直接改 Inspector：动画参数每帧读取，外观参数在 OnValidate 之后重新应用。
    /// 长度单位是画布像素（会再乘 SubtitlePlayer.Scale），角度是度，时间是秒。
    /// 代码里的默认值就是英文样式（Style_En）；中文样式见 <see cref="ApplyZhPreset"/>。
    /// </summary>
    [CreateAssetMenu(menuName = "KuriSubtitle/Style", fileName = "Style_New")]
    public sealed class SubtitleStyle : ScriptableObject
    {
        [Header("外观")]
        [Tooltip("字号（画布像素）。")]
        public float fontSize = 40f;

        [Tooltip("竖向渐变：字的上沿颜色。")]
        public Color topColor = new Color(1f, 1f, 1f, 1f);

        [Tooltip("竖向渐变：字的下沿颜色。")]
        public Color bottomColor = new Color(1f, 0.78f, 0.62f, 1f);

        [Tooltip("描边粗细（0–1，相对字形）。")]
        [Range(0f, 1f)] public float outlineWidth = 0.22f;

        [Tooltip("描边颜色。")]
        public Color outlineColor = new Color(0.24f, 0.11f, 0.33f, 1f);

        [Tooltip("外发光的范围（0 = 不发光）。需要 TMP 的 Distance Field 着色器。")]
        [Range(0f, 1f)] public float glowOuter = 0f;

        [Tooltip("外发光的颜色（alpha 是强度）。")]
        public Color glowColor = new Color(1f, 0.55f, 0.2f, 0.5f);

        [Tooltip("各说话人的主色；表里没有的说话人用白色（只显示渐变本身）。")]
        public List<SpeakerColor> speakerColors = new List<SpeakerColor>
        {
            new SpeakerColor { id = "kuri", color = new Color(1f, 0.66f, 0.24f, 1f) },  // 橙
            new SpeakerColor { id = "user", color = new Color(0.74f, 0.56f, 1f, 1f) },  // 紫
            new SpeakerColor { id = "player_voice", color = new Color(0.749f, 0.847f, 1f, 1f) },  // 淡蓝 #BFD8FF（玩家心声）
        };

        [Tooltip("一行最多多宽（画布像素），超过就换行。")]
        public float lineWidth = 520f;

        [Tooltip("对齐方式。")]
        public SubtitleAlign alignment = SubtitleAlign.Center;

        [Tooltip("额外字距（TMP 的 characterSpacing）。")]
        public float characterSpacing = 0f;

        [Header("打字")]
        [Tooltip("相邻两个字出现的间隔（秒 / 字）。外部指定了整段时长时不用它，按时长平均分配。")]
        public float charInterval = 0.04f;

        [Header("入场")]
        [Tooltip("一个字从出现到站稳的时间。")]
        public float appearDuration = 0.3f;

        [Tooltip("刚出现时的大小（1 = 正常大小）。")]
        public float startScale = 0.35f;

        [Tooltip("刚出现时的不透明度。")]
        [Range(0f, 1f)] public float startAlpha = 0.25f;

        [Tooltip("刚出现时倾斜角度的下限（度）。方向随机。")]
        public float startTiltDegMin = 10f;

        [Tooltip("刚出现时倾斜角度的上限（度）。")]
        public float startTiltDegMax = 25f;

        [Tooltip("刚出现时的竖向偏移（负数 = 从下面升上来）。")]
        public float startOffsetY = -12f;

        [Tooltip("回弹的过冲量（0 = 不过冲，1.7 ≈ 冲过 10%，3 ≈ 冲过 25%）。")]
        public float overshoot = 3f;

        [Tooltip("入场的时间曲线（横轴 0–1 是时间，纵轴 0–1 是进度）；过冲叠加在它之后。")]
        public AnimationCurve easing = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("下落")]
        [Tooltip("什么时候落：OnNextLine = 下一句开始时；AfterHold = 停留 holdSeconds 之后。")]
        public SubtitleFallMode fallMode = SubtitleFallMode.OnNextLine;

        [Tooltip("停留多久再落（AfterHold；以及说完之后没有下一句的时候）。")]
        public float holdSeconds = 2.5f;

        [Tooltip("逐字错开：每个字比前一个晚多少秒开始落。")]
        public float fallStagger = 0.02f;

        [Tooltip("重力（像素 / 秒²）。")]
        public float gravity = 1800f;

        [Tooltip("开始下落时的旋转速度（度 / 秒），方向随机。")]
        public float initialSpin = 260f;

        [Tooltip("横向漂移速度的上限（像素 / 秒），方向随机。")]
        public float horizontalDrift = 60f;

        [Tooltip("地面的位置：相对字幕区底部的像素（负数 = 在字幕下面）。")]
        public float floorY = -160f;

        [Tooltip("落地之后多久淡出完。")]
        public float fallFadeSeconds = 0.5f;

        /// <summary>每次在 Inspector 里改动就加一：SubtitlePlayer 据此重新应用外观。</summary>
        public int Version { get; private set; }

        public EntranceParams Entrance(float scale) => new EntranceParams
        {
            Duration = appearDuration,
            StartScale = startScale,
            StartAlpha = startAlpha,
            StartOffsetY = startOffsetY * scale,
            Overshoot = overshoot,
        };

        public FallParams Fall(float scale) => new FallParams
        {
            Gravity = gravity * scale,
            InitialSpin = initialSpin,
            HorizontalDrift = horizontalDrift * scale,
            FadeSeconds = fallFadeSeconds,
        };

        public Color SpeakerTint(string speakerId)
        {
            if (!string.IsNullOrEmpty(speakerId) && speakerColors != null)
            {
                foreach (SpeakerColor entry in speakerColors)
                {
                    if (string.Equals(entry.id, speakerId, StringComparison.OrdinalIgnoreCase)) return entry.color;
                }
            }

            return Color.white;
        }

        /// <summary>把当前值改成中文样式（Style_En 的基础上：字距稍大、倾斜稍小、出字稍慢）。</summary>
        public void ApplyZhPreset()
        {
            fontSize = 38f;
            characterSpacing = 6f;
            charInterval = 0.07f;
            startTiltDegMin = 6f;
            startTiltDegMax = 16f;
            overshoot = 2.4f;
        }

        private void OnValidate()
        {
            Version++;
        }
    }
}
