using System;

namespace KuriSubtitle
{
    // 这个文件是字幕的纯逻辑：缓动、时间线、每个字的状态机、下落积分。
    // 不引用 UnityEngine，可以和自检一起编成控制台程序在 Unity 之外运行。

    public enum LetterPhase
    {
        Hidden,     // 还没轮到
        Appearing,  // 入场中
        Stable,     // 站稳了
        Falling,    // 下落 / 落地后淡出
        Gone,       // 不再显示
    }

    /// <summary>一个字的全部状态。位置、角度都是相对它排版位置的偏移（像素、度）。</summary>
    public struct LetterState
    {
        public LetterPhase Phase;

        /// <summary>什么时候开始入场（绝对时间，秒）。</summary>
        public float AppearAt;

        /// <summary>什么时候开始下落；<see cref="float.PositiveInfinity"/> = 还没安排。</summary>
        public float FallAt;

        /// <summary>入场时的初始倾斜（度，带正负）。</summary>
        public float StartTilt;

        /// <summary>每个字固定的两个随机数（-1…1），下落的漂移和旋转方向用。</summary>
        public float RandomA, RandomB;

        public float X, Y, VelX, VelY;
        public float Angle, Spin;
        public float Scale, Alpha;

        /// <summary>地面相对这个字排版位置的高度（≤ 0）。</summary>
        public float Floor;

        /// <summary>落地后过了多久；&lt; 0 = 还在空中。</summary>
        public float LandedFor;

        public static LetterState Create(float appearAt, float startTilt, float randomA, float randomB)
        {
            return new LetterState
            {
                Phase = LetterPhase.Hidden,
                AppearAt = appearAt,
                FallAt = float.PositiveInfinity,
                StartTilt = startTilt,
                RandomA = randomA,
                RandomB = randomB,
                Scale = 1f,
                Alpha = 0f,
                LandedFor = -1f,
            };
        }
    }

    public struct EntranceParams
    {
        public float Duration, StartScale, StartAlpha, StartOffsetY, Overshoot;
    }

    public struct FallParams
    {
        public float Gravity, InitialSpin, HorizontalDrift, FadeSeconds;
    }

    /// <summary>
    /// 下落的实现（可替换）。默认是 <see cref="SimpleLetterFall"/> 的轻量积分；
    /// 以后 VR 版可以换成刚体版本：在 Begin 里生成刚体，在 Step 里把刚体的位姿写回 <see cref="LetterState"/>。
    /// </summary>
    public interface ILetterFall
    {
        /// <summary>这个字开始下落（Phase 已经是 Falling，位姿是它当时的样子）。</summary>
        void Begin(ref LetterState letter, in FallParams fall);

        /// <summary>推进 dt 秒。落地并淡出完之后把 Phase 设成 Gone。</summary>
        void Step(ref LetterState letter, in FallParams fall, float dt);
    }

    /// <summary>最简单的下落：重力 + 匀速横移 + 匀速旋转，碰到地面停住，然后淡出。</summary>
    public sealed class SimpleLetterFall : ILetterFall
    {
        public static readonly SimpleLetterFall Shared = new SimpleLetterFall();

        public void Begin(ref LetterState letter, in FallParams fall)
        {
            letter.VelX = fall.HorizontalDrift * letter.RandomA;
            letter.VelY = 0f;
            float direction = letter.RandomB >= 0f ? 1f : -1f;
            letter.Spin = fall.InitialSpin * direction * (0.5f + 0.5f * Math.Abs(letter.RandomB));
            letter.LandedFor = -1f;
        }

        public void Step(ref LetterState letter, in FallParams fall, float dt)
        {
            if (letter.LandedFor < 0f)
            {
                letter.VelY -= fall.Gravity * dt;
                letter.X += letter.VelX * dt;
                letter.Y += letter.VelY * dt;
                letter.Angle += letter.Spin * dt;

                // 没有重力就永远落不到地：直接当作已经落地，原地淡出。
                if (letter.Y <= letter.Floor || fall.Gravity <= 0f)
                {
                    if (fall.Gravity > 0f) letter.Y = letter.Floor;
                    letter.VelX = letter.VelY = letter.Spin = 0f;
                    letter.LandedFor = 0f;
                }

                return;
            }

            letter.LandedFor += dt;
            float left = fall.FadeSeconds > 0f ? 1f - letter.LandedFor / fall.FadeSeconds : 0f;
            if (left <= 0f)
            {
                letter.Alpha = 0f;
                letter.Phase = LetterPhase.Gone;
            }
            else if (left < letter.Alpha)
            {
                letter.Alpha = left;
            }
        }
    }

    public static class SubtitleMath
    {
        public static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;

        /// <summary>带过冲的缓出：0 → 0，1 → 1，中途会超过 1（overshoot 越大超得越多，0 = 不过冲）。</summary>
        public static float OutBack(float t, float overshoot)
        {
            float u = Clamp01(t) - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        /// <summary>相邻两个字出现的间隔：指定了整段时长就平均分配，否则用固定间隔。</summary>
        public static float CharInterval(int visibleCount, float charInterval, float? duration)
        {
            if (duration.HasValue && duration.Value > 0f && visibleCount > 0) return duration.Value / visibleCount;
            return charInterval < 0f ? 0f : charInterval;
        }

        /// <summary>入场进度（可以超过 1）对应的位姿：从倾斜、缩小、半透明回到正常。</summary>
        public static void ApplyEntrance(ref LetterState letter, float progress, in EntranceParams entrance)
        {
            float rest = 1f - progress;
            letter.Scale = entrance.StartScale + (1f - entrance.StartScale) * progress;
            letter.Alpha = Clamp01(entrance.StartAlpha + (1f - entrance.StartAlpha) * progress);
            letter.Angle = letter.StartTilt * rest;
            letter.X = 0f;
            letter.Y = entrance.StartOffsetY * rest;
        }

        /// <summary>
        /// 把一个字推进到 now（距上一次过了 dt 秒）：隐藏 → 入场 → 稳定 → 下落 → 消失。
        /// ease 把入场的时间进度（0–1）映射成曲线进度（0–1），null = 线性；过冲在它之后叠加。
        /// </summary>
        public static void Advance(ref LetterState letter, float now, float dt, in EntranceParams entrance,
            in FallParams fall, ILetterFall fallImpl, Func<float, float> ease)
        {
            switch (letter.Phase)
            {
                case LetterPhase.Gone:
                    return;

                case LetterPhase.Falling:
                    fallImpl.Step(ref letter, fall, dt);
                    return;

                case LetterPhase.Hidden:
                    if (now >= letter.FallAt)
                    {
                        letter.Phase = LetterPhase.Gone; // 还没出现就轮到下落：直接不要了
                        return;
                    }

                    if (now < letter.AppearAt) return;
                    letter.Phase = LetterPhase.Appearing;
                    goto case LetterPhase.Appearing;

                case LetterPhase.Appearing:
                    float t = entrance.Duration > 0f ? (now - letter.AppearAt) / entrance.Duration : 1f;
                    if (t >= 1f)
                    {
                        letter.Phase = LetterPhase.Stable;
                        ApplyEntrance(ref letter, 1f, entrance);
                    }
                    else
                    {
                        float eased = ease != null ? ease(Clamp01(t)) : Clamp01(t);
                        ApplyEntrance(ref letter, OutBack(eased, entrance.Overshoot), entrance);
                    }

                    break;
            }

            if (now >= letter.FallAt)
            {
                letter.Phase = LetterPhase.Falling;
                fallImpl.Begin(ref letter, fall);
            }
        }
    }
}
