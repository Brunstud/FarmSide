using System;
using System.Collections.Generic;
using FarmSide.Story.Identity;

namespace FarmSide.Story
{
    /// <summary>D3-C: where the danger tea is (D-11/12). Pure logic; the scene side is MainLineCoordinator.</summary>
    public enum TeaStage
    {
        Idle,
        /// <summary>control_max came in; waiting for her to wake up (never wakes her).</summary>
        Pending,
        /// <summary>Walking to the stove, making tea, looking for the player.</summary>
        Brewing,
        /// <summary>Cup held out; the offer timer runs (real seconds, never restarted).</summary>
        Offering,
        /// <summary>The player took the cup: Die(Tea) was issued.</summary>
        Accepted,
        /// <summary>Not accepted in time: sugar line, cup back, knife.</summary>
        Hunting,
        /// <summary>The Tea chase runs.</summary>
        Chasing,
    }

    public enum TeaEvent { None, Expired }

    /// <summary>
    /// D3-C: the danger-tea stage machine with the offer timer. The timer starts when the cup is held out and is
    /// measured on the clock the caller passes in (the player's movement never touches it). Accept and expiry settle
    /// exactly once: whichever comes first wins, in the same frame or not.
    /// </summary>
    public sealed class TeaFlow
    {
        /// <summary>V0.2 B07: 10 real seconds (was 30). Batch V03-R: still 10 s; the timer starts once the cup is held out AND her invitation line has been said.</summary>
        public const float DefaultOfferSeconds = 10f;

        public float OfferSeconds = DefaultOfferSeconds;
        public TeaStage Stage { get; private set; } = TeaStage.Idle;
        public double OfferStart { get; private set; }
        public int Settled { get; private set; }

        public bool Active => Stage != TeaStage.Idle;
        /// <summary>control_max: Idle -&gt; Pending. False (ignored) when anything is already going on or a chase runs.</summary>
        public bool Trigger(bool chaseActive)
        {
            if (Stage != TeaStage.Idle || chaseActive) return false;
            Stage = TeaStage.Pending;
            Settled = 0;
            return true;
        }

        /// <summary>Pending -&gt; Brewing once she is awake.</summary>
        public bool BeginBrewing(bool herAsleep)
        {
            if (Stage != TeaStage.Pending || herAsleep) return false;
            Stage = TeaStage.Brewing;
            return true;
        }

        /// <summary>
        /// The cup is held out and the invitation line is finished (d3_tea.story emits tea:offer after the line): the timer
        /// starts. Only the first call counts; TeaFlow is the single owner, nothing the player or she does restarts it.
        /// </summary>
        public bool BeginOffer(double now)
        {
            if (Stage != TeaStage.Brewing) return false;
            Stage = TeaStage.Offering;
            OfferStart = now;
            return true;
        }

        public double OfferLeft(double now) => Stage == TeaStage.Offering ? System.Math.Max(0.0, OfferSeconds - (now - OfferStart)) : 0.0;

        bool TimeUp(double now) => now - OfferStart >= OfferSeconds;

        /// <summary>Offering and the time is up: Expired (once), Stage -&gt; Hunting.</summary>
        public TeaEvent Poll(double now)
        {
            if (Stage != TeaStage.Offering || !TimeUp(now)) return TeaEvent.None;
            Stage = TeaStage.Hunting;
            Settled++;
            return TeaEvent.Expired;
        }

        /// <summary>
        /// V0.2 B07: the debug panel sent tea:expired before the timer ran out: settle exactly like <see cref="Poll"/> at
        /// the time-out (once; ignored unless Offering, so it never settles after an accept or a second time).
        /// </summary>
        public TeaEvent ForceExpire()
        {
            if (Stage != TeaStage.Offering) return TeaEvent.None;
            Stage = TeaStage.Hunting;
            Settled++;
            return TeaEvent.Expired;
        }

        /// <summary>The player took the cup in time. True only for the one that settles the offer.</summary>
        public bool Accept(double now)
        {
            if (Stage != TeaStage.Offering || TimeUp(now)) return false;
            Stage = TeaStage.Accepted;
            Settled++;
            return true;
        }

        public void ChaseStarted()
        {
            if (Stage == TeaStage.Hunting) Stage = TeaStage.Chasing;
        }

        /// <summary>The alarm took over (or anything else ended the flow): back to Idle. True when a flow was running.</summary>
        public bool Cancel()
        {
            bool had = Stage != TeaStage.Idle;
            Stage = TeaStage.Idle;
            return had;
        }

        /// <summary>The flow is over (death / chase end / cleanup): Idle, so a later control_max can start again.</summary>
        public void Finish() => Stage = TeaStage.Idle;
    }

    public enum AlarmAction
    {
        /// <summary>Not handled: ending B done, released to the Finale, or the alarm already went off.</summary>
        Ignore,
        /// <summary>Wake her, take the knife, start Chase 1 from the checkpoint (a fresh chase: Prepare runs).</summary>
        StartChase1,
        /// <summary>A Tea chase is already running: change its cause to Chase1 in place (no new Prepare).</summary>
        UpgradeRunningChase,
    }

    public struct AlarmResult
    {
        public AlarmAction Action;
        /// <summary>A tea flow was running: the cup goes back at once (if still in her hand).</summary>
        public bool RecycleCup;
        /// <summary>The chase must run Prepare again (false for the in-place upgrade).</summary>
        public bool Prepare;
    }

    /// <summary>
    /// D3-C: the idempotency rules of the Day 3 main line, no Unity types: danger tea, the front-gate alarm (D-13),
    /// the Chase 1 restart after a capture and the old-door lock (D-14/15). Everything is ignored once ending B is done
    /// or after story:finale_enter (released to the Finale).
    /// </summary>
    public sealed class MainLineLogic
    {
        public readonly TeaFlow Tea = new TeaFlow();

        /// <summary>Ending B completed (read-only flag from the menu flow / director phase).</summary>
        public bool EndingBDone;
        /// <summary>story:finale_enter happened: the farm story is released, nothing here runs any more.</summary>
        public bool Released { get; private set; }
        /// <summary>did.alarm</summary>
        public bool AlarmHandled { get; private set; }
        /// <summary>did.chase1_done: the old door took its key.</summary>
        public bool Chase1Done { get; private set; }
        public bool GateUnlockedHandled { get; private set; }
        public DeathCause? Cause { get; private set; }
        public int RestartsIssued { get; private set; }

        bool restartPending;

        public bool Blocked => EndingBDone || Released;
        /// <summary>Alarm went off and the old door is not unlocked yet: the Chase 1 loop owns the world.</summary>
        public bool Chase1Loop => AlarmHandled && !Chase1Done;
        public bool RestartPending => restartPending;
        /// <summary>V0.2 B05: a restart is pending and may still run (not blocked, old door not done).</summary>
        public bool RestartAllowed => restartPending && !Blocked && !Chase1Done;

        /// <summary>Restore did.alarm / did.chase1_done after a load.</summary>
        public void Restore(bool alarmHandled, bool chase1Done)
        {
            AlarmHandled = alarmHandled;
            Chase1Done = chase1Done;
            GateUnlockedHandled = chase1Done;
        }

        /// <summary>control_max: start the danger tea (ignored while blocked, in the Chase 1 loop, or when a tea / chase is already running).</summary>
        public bool OnControlMax(bool chaseActive)
        {
            if (Blocked || Chase1Loop) return false;
            return Tea.Trigger(chaseActive);
        }

        /// <summary>gate_open:front. Only the first valid one is handled (did.alarm).</summary>
        public AlarmResult OnGateOpenFront(bool chaseActive)
        {
            if (Blocked || AlarmHandled || Chase1Done) return new AlarmResult { Action = AlarmAction.Ignore };
            AlarmHandled = true;
            bool teaRunning = Tea.Active;   // the cup (if still in her hand) goes back at once
            Tea.Cancel();
            Cause = DeathCause.Chase1;
            return new AlarmResult
            {
                Action = chaseActive ? AlarmAction.UpgradeRunningChase : AlarmAction.StartChase1,
                RecycleCup = teaRunning,
                Prepare = !chaseActive,
            };
        }

        /// <summary>chase1:reset (she was caught in Chase 1 and is at the stove): true = restart the chase (once per reset).</summary>
        public bool OnChase1Reset()
        {
            if (Blocked || !AlarmHandled || Chase1Done || restartPending) return false;
            restartPending = true;
            return true;
        }

        /// <summary>The restart was carried out (the wait in the kitchen is over and the chase starts). False if it must not run any more.</summary>
        public bool ConfirmRestart()
        {
            bool ok = restartPending && !Blocked && !Chase1Done;
            restartPending = false;
            if (ok) RestartsIssued++;
            return ok;
        }

        /// <summary>finale:gate_unlocked: stop the chase, start the basement scene. Once.</summary>
        public bool OnGateUnlocked()
        {
            if (Blocked || GateUnlockedHandled) return false;
            GateUnlockedHandled = true;
            Chase1Done = true;
            restartPending = false;
            Tea.Cancel();
            return true;
        }

        /// <summary>story:finale_enter: the farm story steps back for good. Once.</summary>
        public bool OnFinaleEnter()
        {
            if (Released) return false;
            Released = true;
            restartPending = false;
            Tea.Cancel();
            return true;
        }
    }

    /// <summary>
    /// Early-escape eligibility and formal-story gate shared by <see cref="MainLineCoordinator"/> and EditMode tests.
    /// Day 1 (day &lt; <see cref="EarlyEscapeDay"/>) and Day 2 daytime (before d2.left) remain ignored unless relaxed here.
    /// </summary>
    public static class EarlyEscapeRules
    {
        /// <summary>Only Day 2 night counts as early escape; change or widen to allow Day 1 later.</summary>
        public const int EarlyEscapeDay = 2;
        /// <summary>Keep false so Day 2 daytime (d2.left == false) does not trigger early escape.</summary>
        public const bool AllowBeforeNight = false;

        /// <summary>Formal story main-line scope: Day 3+ (Free) or Day 2 night early escape (Story with d2.escape).</summary>
        public static bool IsFormal(StatPhase phase, bool d2Escape) =>
            phase == StatPhase.Free || (phase == StatPhase.Story && d2Escape);

        /// <summary>True iff gate_open:front on a non-Formal state is a Day 2 night early escape.</summary>
        public static bool IsDay2NightEarlyEscape(StatPhase phase, int day, bool d2Left, bool d2Done, bool isSleeping) =>
            phase == StatPhase.Story && day == EarlyEscapeDay && (AllowBeforeNight || d2Left) && !d2Done && !isSleeping;
    }

    /// <summary>
    /// D3-C: the chase shouts (three Anxiety tiers, random interval). Pure rules; ChaseShouts plays them.
    /// Batch V03-R: lines that imply she sees the player are only used while she does (R08), and a line is not repeated
    /// within <see cref="RepeatSeconds"/> as long as another one is available.
    /// </summary>
    public static class ChaseShoutRules
    {
        public const float MinSeconds = 8f;
        public const float MaxSeconds = 15f;
        /// <summary>The same line is not said again within this many seconds (unless nothing else is left).</summary>
        public const float RepeatSeconds = 45f;
        /// <summary>Fallback cooldown (s) before a chase:burst signal can trigger an immediate shout.</summary>
        public const float BurstCooldownSeconds = 3f;
        /// <summary>Lines per tier: L_d3_shout_&lt;tier&gt;_1 .. _4 (missing ones are skipped).</summary>
        public const int PerTier = 4;
        public const string LinePrefix = "L_d3_shout_";

        /// <summary>True when enough time has passed since the previous shout for a burst to shout immediately.</summary>
        public static bool CanBurstShout(double now, double lastShoutAt, float cooldown) =>
            now - lastShoutAt >= Math.Max(0f, cooldown);

        /// <summary>0 = pleading (&lt; 34), 1 = frantic (34-66), 2 = sobbing (&gt; 66).</summary>
        public static int Tier(float anxiety) => anxiety < 34f ? 0 : anxiety <= 66f ? 1 : 2;

        /// <summary>She calls out while she hunts: Chase, Lost, Search and Patrol (not Prepare / Guard / Caught / Exit).</summary>
        public static bool Shouts(ChaseState state) =>
            state == ChaseState.Chase || state == ChaseState.Lost || state == ChaseState.Search || state == ChaseState.Patrol;

        public static string LineId(int tier, int n) => LinePrefix + tier + "_" + n;

        /// <summary>
        /// Lines that only make sense while she SEES the player ("don't run", "where are you going"): never said in Lost /
        /// Search / Patrol or when the line of sight is gone. None of the lines names a place (R08).
        /// </summary>
        public static bool NeedsSight(int tier, int n) =>
            (tier == 0 && n == 2) || (tier == 1 && (n == 1 || n == 2)) || (tier == 2 && n == 3);

        /// <summary>She sees the player: the Chase state and a clear line right now.</summary>
        public static bool Sees(ChaseState state, bool lineOfSight) => state == ChaseState.Chase && lineOfSight;

        /// <summary>
        /// Picks the line number (1..PerTier) or -1. Never the previous one; without sight only the ones that do not need it;
        /// first those not said within <see cref="RepeatSeconds"/>, else (nothing fresh left) any other.
        /// saidAt[n - 1] = when line n was last said (a very old time = never).
        /// </summary>
        public static int Pick(int tier, bool sees, int last, double[] saidAt, double now, Func<int, bool> exists, double rand01) =>
            PickFiltered(tier, sees, false, last, saidAt, now, exists, rand01);

        /// <summary>
        /// Picks only among lines that imply seeing the player (<see cref="NeedsSight"/>), preserving no-immediate-repeat
        /// and the <see cref="RepeatSeconds"/> freshness pass. Returns -1 when no eligible sight line is available.
        /// </summary>
        public static int PickSightOnly(int tier, int last, double[] saidAt, double now, Func<int, bool> exists, double rand01) =>
            PickFiltered(tier, true, true, last, saidAt, now, exists, rand01);

        static int PickFiltered(int tier, bool sees, bool sightOnly, int last, double[] saidAt, double now, Func<int, bool> exists, double rand01)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var candidates = new List<int>();
                for (int n = 1; n <= PerTier; n++)
                {
                    if (n == last || !exists(n)) continue;
                    if (sightOnly) { if (!NeedsSight(tier, n)) continue; }
                    else if (!sees && NeedsSight(tier, n)) continue;
                    if (pass == 0 && saidAt != null && n - 1 < saidAt.Length && now - saidAt[n - 1] < RepeatSeconds) continue;
                    candidates.Add(n);
                }
                if (candidates.Count > 0) return candidates[(int)(Math.Min(0.999999, Math.Max(0.0, rand01)) * candidates.Count)];
            }
            return -1;
        }
    }

    /// <summary>
    /// Batch V03-R: the old-door plea after finale:gate_unlocked. Every player hears the core line (the script says it). If the
    /// player STAYS near her afterwards she adds one line by Affection (high / other), and if they still stay, one closing
    /// line by Anxiety (high / low). Nothing locks the player's view or movement; the moment they walk away it stops for
    /// good. Pure rules; MainLineCoordinator feeds it every frame and speaks the line it returns.
    /// </summary>
    public sealed class OldDoorPlea
    {
        public const string CoreLine = "L_d3_base_core";
        public const string AffectionHigh = "L_d3_base_aff_high";
        public const string AffectionOther = "L_d3_base_aff_other";
        public const string AnxietyHigh = "L_d3_base_anx_high";
        public const string AnxietyLow = "L_d3_base_anx_low";

        public enum Stage { Off, WaitFirst, WaitSecond, Done }

        public Stage Current { get; private set; }
        public float Stayed { get; private set; }
        public bool Active => Current == Stage.WaitFirst || Current == Stage.WaitSecond;

        /// <summary>The core line is said: start watching.</summary>
        public void Begin() { Current = Stage.WaitFirst; Stayed = 0f; }

        /// <summary>The scene moved on (Finale, task gone): nothing more is said.</summary>
        public void Stop() { Current = Stage.Off; Stayed = 0f; }

        /// <summary>
        /// Every frame while active. near = the player is within the stay distance. speaking = she is talking (the timer waits).
        /// Returns the line to say now, or null.
        /// </summary>
        public string Tick(float dt, bool near, bool speaking, float affection, float anxiety, OldDoorPleaSettings s)
        {
            if (!Active) return null;
            if (!near) { Current = Stage.Done; return null; }   // the player left: it ends here
            if (speaking) return null;
            Stayed += Math.Max(0f, dt);
            if (Current == Stage.WaitFirst && Stayed >= s.firstStaySeconds)
            {
                Current = Stage.WaitSecond;
                Stayed = 0f;
                return affection >= s.affectionHigh ? AffectionHigh : AffectionOther;
            }
            if (Current == Stage.WaitSecond && Stayed >= s.secondStaySeconds)
            {
                Current = Stage.Done;
                return anxiety >= s.anxietyHigh ? AnxietyHigh : AnxietyLow;
            }
            return null;
        }
    }

    /// <summary>Batch V03-R: numbers of the old-door plea (NpcStatsConfig &gt; settings &gt; oldDoorPlea). Defaults are placeholders until playtests give real value spreads.</summary>
    [Serializable]
    public class OldDoorPleaSettings
    {
        [UnityEngine.Tooltip("The player counts as staying while they are within this distance of her (m).")] public float stayDistance = 6f;
        [UnityEngine.Tooltip("Real seconds the player must stay after the core line before the Affection line (s).")] public float firstStaySeconds = 4f;
        [UnityEngine.Tooltip("Real seconds the player must stay after that line before the Anxiety line (s).")] public float secondStaySeconds = 5f;
        [UnityEngine.Tooltip("Affection from which the first line is the 'we could go home' one (else the 'stay a little while' one). Default = the social close tier.")] public float affectionHigh = 67f;
        [UnityEngine.Tooltip("Anxiety from which the closing line is the 'don't know what I'll do' one (else 'I thought we were happy').")] public float anxietyHigh = 50f;
    }

    /// <summary>Pure filtering and selection for scene tea_cup candidates (no suction when grabbed or too far).</summary>
    public static class TeaCupCandidateLogic
    {
        public const float MaxNavDistance = 4f;

        public readonly struct Candidate
        {
            public readonly int Index;
            public readonly bool GrabbedByPlayer;
            public readonly float NavDistance;

            public Candidate(int index, bool grabbedByPlayer, float navDistance)
            {
                Index = index;
                GrabbedByPlayer = grabbedByPlayer;
                NavDistance = navDistance;
            }
        }

        public static bool IsEligible(bool grabbedByPlayer, float navDistance, float maxDistance = MaxNavDistance) =>
            !grabbedByPlayer && !float.IsNaN(navDistance) && !float.IsInfinity(navDistance) &&
            navDistance >= 0f && navDistance <= maxDistance;

        public static int PickBest(IReadOnlyList<Candidate> candidates, float maxDistance = MaxNavDistance)
        {
            int best = -1;
            float bestDist = float.PositiveInfinity;
            if (candidates == null) return -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!IsEligible(c.GrabbedByPlayer, c.NavDistance, maxDistance)) continue;
                if (c.NavDistance < bestDist)
                {
                    bestDist = c.NavDistance;
                    best = c.Index;
                }
            }
            return best;
        }
    }

    public enum TeaWatchdogAction { None, AdvanceStep, StopFollow }

    /// <summary>Stall evaluation for d3_tea_run while speed stays below 0.1 m/s on a movement step.</summary>
    public static class TeaMoveWatchdog
    {
        public const float DefaultStallSeconds = 6f;

        public static TeaWatchdogAction Evaluate(Step currentStep, bool isFollowing, float stallSeconds, float threshold = DefaultStallSeconds)
        {
            if (stallSeconds < threshold) return TeaWatchdogAction.None;
            if (currentStep is Steps.GotoStep || currentStep is Steps.SeekStep || currentStep is Steps.FollowStep)
                return TeaWatchdogAction.AdvanceStep;
            if (isFollowing) return TeaWatchdogAction.StopFollow;
            return TeaWatchdogAction.None;
        }
    }
}
