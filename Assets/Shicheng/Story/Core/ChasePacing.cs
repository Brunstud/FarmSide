using System;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>Chase difficulty preset. Demo = for recording (slower, longer catch hold, mercy even when standing still).</summary>
    public enum ChaseDifficulty { Demo, Normal, Hard }

    /// <summary>What the pacer is doing right now (debug / signals).</summary>
    public enum ChasePaceMode { Walk, Steady, Burst, Mercy, Stalled, Unseen, Lost, Patrol }

    /// <summary>
    /// Dynamic chase speed ("rubber band" + tension beats), replacing the fixed per-tier speed while chasing.
    /// All ratios are shares of ChaseSettings.playerRefSpeed (the player's top continuous move speed).
    ///   Steady: speed depends on distance: nearRatio (&lt; 1, she drops back) at nearDistance .. farRatio (&gt; 1, she
    ///           closes in) at farDistance. A player running straight settles at the distance where the ratio is 1
    ///           (about 8 m on Normal): always visible, never caught by pure speed.
    ///   Stalled: the player stands / dawdles -&gt; she speeds up. Mistakes (stopping, dead ends, doors) get you caught.
    ///   Burst: every 7-12 s (and on re-sighting the player) a short lunge (Run) from farther than burstMinDistance.
    ///   Mercy: after mercyAfter s continuously inside nearDistance she falters for mercySeconds (then a cooldown).
    ///   Unseen / Lost / Patrol: fixed ratios (hunting at a believable pace, slower patrol = stealth window).
    /// Speed changes are acceleration-limited; Jog / Run switch with hysteresis. Pure (seeded System.Random).
    /// </summary>
    [Serializable]
    public class ChasePacingSettings
    {
        [Tooltip("Off = the old fixed speed per Anxiety tier (tierSpeedRatio).")]
        public bool enabled = true;
        public ChaseDifficulty difficulty = ChaseDifficulty.Normal;

        [Header("Distance band (seen, chasing)")]
        [Tooltip("At or inside this distance (m) she runs at nearRatio.")]
        public float nearDistance = 4f;
        [Tooltip("At or beyond this distance (m) she runs at farRatio.")]
        public float farDistance = 14f;
        [Tooltip("Speed share when close. Below 1 so a player who keeps running pulls away slowly.")]
        public float nearRatio = 0.88f;
        [Tooltip("Speed share when far. Above 1 so she never falls out of the picture.")]
        public float farRatio = 1.15f;

        [Header("Stalled player (stopping is punished)")]
        [Tooltip("Player speed (m/s) under which the player counts as stalled.")]
        public float stalledPlayerSpeed = 0.6f;
        [Tooltip("Seconds stalled before she speeds up.")]
        public float stalledAfter = 0.6f;
        public float stalledRatio = 1.05f;

        [Header("Burst (lunge)")]
        public float burstIntervalMin = 7f;
        public float burstIntervalMax = 12f;
        public float burstSeconds = 1.2f;
        public float burstRatio = 1.45f;
        [Tooltip("A burst only starts when she is at least this far (m).")]
        public float burstMinDistance = 4f;
        [Tooltip("A burst ends early once she is this close (m): it should scare, not catch.")]
        public float burstEndDistance = 2.5f;
        [Tooltip("Burst length when she spots the player again (Lost / Search / Patrol / Guard -> Chase). 0 = none.")]
        public float resightBurstSeconds = 1.5f;
        [Tooltip("Minimum seconds since the last chase shout before a burst triggers an immediate sight-only shout.")]
        public float burstShoutCooldown = 3f;

        [Header("Mercy (near miss)")]
        [Tooltip("Continuous seconds inside nearDistance before she falters.")]
        public float mercyAfter = 3.5f;
        public float mercySeconds = 1.5f;
        public float mercyRatio = 0.7f;
        [Tooltip("No new mercy for this long after one ends (s).")]
        public float mercyCooldown = 6f;
        [Tooltip("Seconds she drops her gaze from the player when mercy triggers ('catching her breath'). 0 = off.")]
        public float mercyLookAwaySeconds = 0.6f;

        [Header("Not seeing the player")]
        [Tooltip("Chase state, sight just broken (before loseSightSeconds).")]
        public float unseenRatio = 1.0f;
        [Tooltip("For this long after sight breaks she still gets the player's real position ('heard the footsteps'), s.")]
        public float trackAfterLossSeconds = 1.0f;
        [Tooltip("Lost: she heads this far (m) past the last-seen position along the player's last direction.")]
        public float predictDistance = 4f;
        [Tooltip("Lost (walk to the predicted spot) and Guard.")]
        public float lostRatio = 0.95f;
        [Tooltip("Patrol: slower, a window to sneak.")]
        public float patrolRatio = 0.7f;

        [Header("Smoothing and gait")]
        [Tooltip("Speed-up limit (m/s^2).")]
        public float accel = 4f;
        [Tooltip("Slow-down limit (m/s^2).")]
        public float decel = 3f;
        [Tooltip("Jog -> Run at or above this speed (m/s).")]
        public float runAboveSpeed = 2.6f;
        [Tooltip("Run -> Jog below this speed (m/s).")]
        public float runBelowSpeed = 2.3f;
        [Tooltip("Anxiety tier 1-4 multiplies every ratio (small: Anxiety flavours, the band decides).")]
        public float[] tierScale = { 0.96f, 1.0f, 1.03f, 1.06f };

        /// <summary>Multiplier on every ratio for the preset.</summary>
        public float DifficultyScale => difficulty == ChaseDifficulty.Demo ? 0.93f : difficulty == ChaseDifficulty.Hard ? 1.07f : 1f;

        /// <summary>Catch hold floor for the preset (s): Demo is more forgiving.</summary>
        public float MinCatchHold => difficulty == ChaseDifficulty.Demo ? 0.45f : 0f;

        [Tooltip("While steady (or unseen) and inside nearDistance her final ratio never exceeds this, whatever the tier / preset: a player who keeps running is never caught by speed alone.")]
        public float nearCap = 0.97f;

        /// <summary>Seconds inside nearDistance before mercy (Demo: at most 1.5 s).</summary>
        public float MercyAfter => difficulty == ChaseDifficulty.Demo ? Mathf.Min(mercyAfter, 1.5f) : mercyAfter;

        /// <summary>Hard has no mercy.</summary>
        public bool MercyOn => difficulty != ChaseDifficulty.Hard && mercySeconds > 0f;

        /// <summary>Demo: mercy also saves a stalled player.</summary>
        public bool MercyBeatsStall => difficulty == ChaseDifficulty.Demo;

        public float TierScale(int tier)
        {
            if (tierScale == null || tierScale.Length < 4) return 1f;
            return tierScale[Mathf.Clamp(tier, 0, 3)];
        }

        /// <summary>Steady ratio for a distance (linear between the band ends).</summary>
        public float BandRatio(float distance)
        {
            float span = Mathf.Max(0.01f, farDistance - nearDistance);
            float t = Mathf.Clamp01((distance - nearDistance) / span);
            return Mathf.Lerp(nearRatio, farRatio, t);
        }
    }

    /// <summary>One sample of what the pacer needs.</summary>
    public struct ChasePaceInput
    {
        public double Now;
        public ChaseState State;
        public bool Sees;
        /// <summary>Horizontal distance to the player (m).</summary>
        public float Distance;
        /// <summary>Measured player speed (m/s).</summary>
        public float PlayerSpeed;
        public int Tier;
        public float PlayerRefSpeed;
    }

    /// <summary>See <see cref="ChasePacingSettings"/>. One instance per chase core.</summary>
    public sealed class ChasePacer
    {
        public const string SignalBurst = "chase:burst";
        public const string SignalMercy = "chase:mercy";

        readonly System.Random random;
        double lastNow = double.NaN, nextBurstAt, burstUntil, mercyUntil, mercyReadyAt;
        float nearTime, stallTime;
        ChaseState lastState = ChaseState.None;

        public ChasePacer(int seed) { random = new System.Random(seed); }

        public ChasePaceMode Mode { get; private set; } = ChasePaceMode.Walk;
        /// <summary>Smoothed target speed (m/s); 0 = walk.</summary>
        public float Speed { get; private set; }
        /// <summary>Unsmoothed target ratio of this step (debug).</summary>
        public float Ratio { get; private set; }
        public NpcGait Gait { get; private set; } = NpcGait.Walk;
        /// <summary>Seconds continuously inside nearDistance (debug).</summary>
        public float NearTime => nearTime;
        public float NextBurstIn(double now) => (float)Math.Max(0, nextBurstAt - now);

        public void Reset(double now, ChasePacingSettings p)
        {
            lastNow = now;
            nearTime = stallTime = 0f;
            burstUntil = mercyUntil = 0;
            mercyReadyAt = now;
            ScheduleBurst(now, p);
            lastState = ChaseState.None;
            Mode = ChasePaceMode.Walk;
            Speed = 0f;
            Ratio = 0f;
            Gait = NpcGait.Walk;
        }

        void ScheduleBurst(double now, ChasePacingSettings p)
        {
            float min = Mathf.Max(1f, p.burstIntervalMin), max = Mathf.Max(min, p.burstIntervalMax);
            nextBurstAt = now + min + random.NextDouble() * (max - min);
        }

        /// <summary>One step. Returns a signal to emit (<see cref="SignalBurst"/> / <see cref="SignalMercy"/>) or null.</summary>
        public string Step(ChasePaceInput i, ChasePacingSettings p)
        {
            double now = i.Now;
            float dt = double.IsNaN(lastNow) ? 0f : Mathf.Clamp((float)(now - lastNow), 0f, 0.25f);
            lastNow = now;
            string signal = null;

            bool resight = i.State == ChaseState.Chase && (lastState == ChaseState.Lost || lastState == ChaseState.Search ||
                                                          lastState == ChaseState.Patrol || lastState == ChaseState.Guard);
            lastState = i.State;

            float ratio;
            switch (i.State)
            {
                case ChaseState.Patrol:
                    ratio = p.patrolRatio; Mode = ChasePaceMode.Patrol; break;
                case ChaseState.Lost:
                case ChaseState.Guard:
                    ratio = p.lostRatio; Mode = ChasePaceMode.Lost; break;
                case ChaseState.Chase:
                    ratio = ChaseRatio(i, p, dt, resight, ref signal); break;
                default:
                    ratio = 0f; Mode = ChasePaceMode.Walk; break;
            }

            if (ratio <= 0f)
            {
                Ratio = 0f;
                Speed = 0f;
                Gait = NpcGait.Walk;
                return signal;
            }

            ratio *= p.DifficultyScale * p.TierScale(i.Tier);
            if ((Mode == ChasePaceMode.Steady || Mode == ChasePaceMode.Unseen) && i.Distance <= p.nearDistance)
                ratio = Mathf.Min(ratio, p.nearCap);
            Ratio = ratio;
            float target = Mathf.Max(0.1f, i.PlayerRefSpeed) * ratio;
            if (Speed <= 0f || dt <= 0f) Speed = Mathf.Max(Speed, Mathf.Min(target, Mathf.Max(0.1f, i.PlayerRefSpeed) * 0.8f));
            float limit = (target > Speed ? Mathf.Max(0.1f, p.accel) : Mathf.Max(0.1f, p.decel)) * dt;
            Speed = Mathf.MoveTowards(Speed, target, limit);

            if (Gait != NpcGait.Run && Speed >= p.runAboveSpeed) Gait = NpcGait.Run;
            else if (Gait == NpcGait.Run && Speed < p.runBelowSpeed) Gait = NpcGait.Jog;
            else if (Gait == NpcGait.Walk) Gait = NpcGait.Jog;
            return signal;
        }

        float ChaseRatio(ChasePaceInput i, ChasePacingSettings p, float dt, bool resight, ref string signal)
        {
            double now = i.Now;
            bool near = i.Distance <= p.nearDistance;
            stallTime = i.PlayerSpeed < p.stalledPlayerSpeed ? stallTime + dt : 0f;
            nearTime = i.Sees && near ? nearTime + dt : 0f;

            if (!i.Sees)
            {
                burstUntil = 0;   // no lunge at someone she cannot see
                if (now < mercyUntil) { Mode = ChasePaceMode.Mercy; return p.mercyRatio; }
                Mode = ChasePaceMode.Unseen;
                return p.unseenRatio;
            }

            if (resight && p.resightBurstSeconds > 0f && i.Distance > p.burstEndDistance)
            {
                burstUntil = now + p.resightBurstSeconds;
                ScheduleBurst(now, p);
                signal = ChasePacer.SignalBurst;
            }

            // a running mercy
            if (now < mercyUntil) { Mode = ChasePaceMode.Mercy; return p.mercyRatio; }

            // a running burst (ends early when close)
            if (now < burstUntil)
            {
                if (i.Distance > p.burstEndDistance) { Mode = ChasePaceMode.Burst; return p.burstRatio; }
                burstUntil = 0;
            }

            bool stalled = stallTime >= p.stalledAfter;
            bool mercyDue = p.MercyOn && nearTime >= p.MercyAfter && now >= mercyReadyAt;
            if (mercyDue && (!stalled || p.MercyBeatsStall))
            {
                mercyUntil = now + p.mercySeconds;
                mercyReadyAt = mercyUntil + p.mercyCooldown;
                nearTime = 0f;
                signal = ChasePacer.SignalMercy;
                Mode = ChasePaceMode.Mercy;
                return p.mercyRatio;
            }
            if (stalled) { Mode = ChasePaceMode.Stalled; return Mathf.Max(p.stalledRatio, p.BandRatio(i.Distance)); }

            if (now >= nextBurstAt)
            {
                if (i.Distance >= p.burstMinDistance)
                {
                    burstUntil = now + p.burstSeconds;
                    ScheduleBurst(now, p);
                    signal = ChasePacer.SignalBurst;
                    Mode = ChasePaceMode.Burst;
                    return p.burstRatio;
                }
                // too close for a lunge: try again soon
                nextBurstAt = now + 2.0;
            }

            Mode = ChasePaceMode.Steady;
            return p.BandRatio(i.Distance);
        }
    }

    /// <summary>Optional extras of the chase world: the player's measured motion and a NavMesh probe (ChaseWorld implements it).</summary>
    public interface IChasePlayerMotion
    {
        /// <summary>Filtered horizontal player speed (m/s).</summary>
        float PlayerSpeed { get; }
        /// <summary>Filtered horizontal player velocity (m/s).</summary>
        Vector3 PlayerVelocity { get; }
        /// <summary>Nearest reachable NavMesh position near <paramref name="position"/>; false when none.</summary>
        bool TryReachablePosition(Vector3 position, out Vector3 onMesh);
    }
}
