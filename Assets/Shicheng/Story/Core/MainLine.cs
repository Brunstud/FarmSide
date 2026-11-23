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
        /// <summary>V0.2 B07: 10 real seconds (was 30).</summary>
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

        /// <summary>The cup is held out now: the timer starts. Only the first call counts.</summary>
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

    /// <summary>D3-C: the chase shouts (three Anxiety tiers, random interval). Pure rules; ChaseShouts plays them.</summary>
    public static class ChaseShoutRules
    {
        public const float MinSeconds = 8f;
        public const float MaxSeconds = 15f;
        public const string LinePrefix = "L_d3_shout_";

        /// <summary>0 = pleading (&lt; 34), 1 = frantic (34-66), 2 = sobbing (&gt; 66).</summary>
        public static int Tier(float anxiety) => anxiety < 34f ? 0 : anxiety <= 66f ? 1 : 2;

        /// <summary>She calls out while she hunts: Chase, Lost, Search and Patrol (not Prepare / Guard / Caught / Exit).</summary>
        public static bool Shouts(ChaseState state) =>
            state == ChaseState.Chase || state == ChaseState.Lost || state == ChaseState.Search || state == ChaseState.Patrol;

        public static string LineId(int tier, int n) => LinePrefix + tier + "_" + n;
    }
}
