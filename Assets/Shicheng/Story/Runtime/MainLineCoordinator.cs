using System.Text;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-C: scene side of the Day 3 main line. The rules (what counts, what is ignored, once-only) are in
    /// <see cref="MainLineLogic"/>; the choreography is in d3_tea.story / d3_main.story and is started BY ID from here.
    ///   control_max            -> danger tea: SleepBlocked at once, wait until she is awake, interrupt her routine, d3_tea_run
    ///   tea:offer (script)     -> sent when the arm is out AND her invitation line is finished (V03-R); the 10 s timer starts then
    ///                             (V0.2 B07, TeaFlow owns it), the cup becomes takeable (DangerousTeaCup); she keeps the
    ///                             left arm held out (ReachOut) whenever she stands still while following
    ///   tea:accepted           -> (click on Kuri / the cup = drink, B04) the cup shrinks away 0.8 s -> drank:tea -> Die(Tea);
    ///                             10 s without it -> tea:expired (the panel's tea:expired settles the same way, once)
    ///                             -> sugar line, the cup is set down where she stands, knife, Tea chase
    ///   gate_open:front        -> alarm (once): wake her, knife, Chase 1 from Chase1_Checkpoint; a running Tea chase is upgraded in place
    ///   chase1:reset           -> after a capture she waits in the kitchen, then Chase 1 again (until the old door takes its key)
    ///   finale:gate_unlocked   -> chase stop, basement scene (d3_basement)
    ///   story:finale_enter     -> everything stops, the Finale owns her body
    /// Only the formal story from Day 3 (StatPhase.Free) takes part; Sandbox / Farm Life / Menu sessions and ending B are ignored.
    /// Signal sources: real = the cup grab; everything else is the Story Signal Panel "Main Line" group until teammates deliver.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class MainLineCoordinator : MonoBehaviour
    {
        public const string TeaTask = "d3_tea_run";
        public const string Chase1Task = "d3_chase1_go";
        public const string BasementTask = "d3_basement";

        public const string SignalAccepted = "tea:accepted";
        public const string SignalOffer = "tea:offer";
        public const string SignalExpired = "tea:expired";
        public const string SignalDrank = "drank:tea";
        public const string SignalAlarmOn = "alarm:on";
        public const string SignalGateOpenFront = "gate_open:front";
        public const string SignalGateUnlocked = "finale:gate_unlocked";
        public const string SignalFinaleEnter = "story:finale_enter";
        public const string SignalFaceAngry = "d3:face_angry";
        public const string SignalFaceSad = "d3:face_sad";
        public const string SignalFaceClear = "d3:face_clear";
        /// <summary>V03-R: d3_basement emits it right after the core plea line; from then on <see cref="Plea"/> watches whether the player stays.</summary>
        public const string SignalPleaStart = "d3:plea_start";
        public const string KeyActive = "d3.active";
        public const string KeyAlarm = "did.alarm";
        public const string KeyChase1Done = "did.chase1_done";
        public const string KeyD2Escape = "d2.escape";
        public const string KeyD2EscapeWarp = "d2.escape_warp";
        const string KeyD2Left = "d2.left";
        const string KeyD2NoteRead = "d2.note_read";
        const string KeyD2Done = "d2.done";
        const string CemeteryPointId = "cemetery";
        const float CemeteryRadius = 15f;

        public NpcDirector director;
        /// <summary>The danger-tea state machine and the once-only rules (also read by the debug overlay / panel).</summary>
        public MainLineLogic Logic { get; private set; } = new MainLineLogic();
        /// <summary>V03-R: the old-door plea follow-ups (stay -> Affection line -> stay -> Anxiety line). Numbers: NpcStatsConfig &gt; settings &gt; oldDoorPlea.</summary>
        public readonly OldDoorPlea Plea = new OldDoorPlea();

        public const string KeyKnife = "d3.knife";
        public const string KeyTeaExpired = "d3.tea_expired";
        /// <summary>V0.2 B04: Animator trigger / state of the held-out arm ("anim reachout" in scripts).</summary>
        public const string ReachState = "ReachOut";
        /// <summary>V0.2 B04: seconds the accepted cup takes to shrink away before drank:tea / Die(Tea).</summary>
        public const float DrinkSeconds = 0.8f;
        /// <summary>V0.2 B05: Chase 1 loop with no chase, no restart and no d3_chase1_go for this long = stalled, restart.</summary>
        public const float StallSeconds = 2f;
        public const int MaxWatchdogRestarts = 3;

        DangerousTeaCup cup;
        GameObject fallbackCup;
        bool restored, sleepHeld, savedSleepBlocked, activeKnown, lastActive, routineHeld;
        // B04 drink / hold-out, B05 restart / watchdog
        Coroutine drinkRoutine;
        float reachStillSince = -1f, nextReach;
        bool reachMissing;
        float stallSince = -1f;
        int restartFailures, watchdogRestarts;
        bool watchdogGaveUp;

        public static MainLineCoordinator Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<MainLineCoordinator>(out var c)) c = director.gameObject.AddComponent<MainLineCoordinator>();
            c.director = director;
            ChaseShouts.Attach(director);
            NpcEyeGlow.Attach(director);   // red eyes while a chase runs (chase:start / chase:end)
            AlarmPlayer.Attach(director);  // front-gate alarm loop (alarm:on, B01)
            StudyGramophoneTrigger.Attach(director);   // V1.0: study gramophone easter egg (Day 3+ ordinary life / Farm Life only)
            KuriClickTarget.Attach(director);   // V0.2 B04: clicking her (npc:click; during the tea offer = drink)
            LivingRoomAmbience.Attach(director);   // R2-C: fire / candle quieter and the radio muted during the Day 2 fireside talk
            return c;
        }

        static double Now => Time.realtimeSinceStartupAsDouble;

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            ReleaseSleepBlock();
        }

        // ------------------------------------------------------------------ gates

        bool Ready => director != null && director.isActiveAndEnabled && director.Core != null && director.State != null && director.Board != null;

        /// <summary>The formal story from Day 3 on (StatPhase.Free) or Day 2 night early escape (StatPhase.Story with d2.escape); Sandbox / Farm Life = Settled, ending B = EndingB never count.</summary>
        bool Formal => Ready && EarlyEscapeRules.IsFormal(director.Phase, director.Board.GetBool(KeyD2Escape));
        internal bool IsFormal => Formal;

        NpcActor Actor => director.actor;

        internal void RestoreCheckpoint(string task)
        {
            if (drinkRoutine != null) { StopCoroutine(drinkRoutine); drinkRoutine = null; }
            Plea.Stop();
            CleanupProps();
            ReleaseSleepBlock();
            director.HoldRoutine(0f);
            routineHeld = false;
            restored = activeKnown = false;
            Logic = new MainLineLogic();
            UpdateGates();
            if (task == TeaTask)
            {
                Logic.OnControlMax(false);
                Logic.Tea.BeginBrewing(false);
            }
        }

        void UpdateGates()
        {
            if (!Ready) return;
            // Ending B done = the director phase EndingB (set when the ending B hand-over returns Kuri to this director).
            Logic.EndingBDone = director.Phase == StatPhase.EndingB;
            if (!restored)
            {
                restored = true;
                Logic.Restore(director.Board.GetBool(KeyAlarm), director.Board.GetBool(KeyChase1Done));
                // loaded in the middle of Chase 1: she picks it up again from the kitchen like after a capture
                if (Formal && Logic.Chase1Loop) Logic.OnChase1Reset();
            }
            bool active = Formal && !Logic.Blocked;
            if (!activeKnown || active != lastActive) director.Board.Set(KeyActive, active);   // the d3 reactions' "when d3.active"
            activeKnown = true;
            lastActive = active;
        }

        // ------------------------------------------------------------------ tick

        void Update()
        {
            if (director != null && director.GameplayPaused) return;
            if (!Ready) return;
            UpdateGates();
            var tea = Logic.Tea;

            // after story:finale_enter her routine was held; once ending B hands her back (phase EndingB) the daily routine may run again
            if (routineHeld && director.Phase == StatPhase.EndingB)
            {
                routineHeld = false;
                director.HoldRoutine(0f);
            }

            if (tea.Stage == TeaStage.Pending && !director.Core.Chase.IsActive && tea.BeginBrewing(HerAsleep())) StartTea();
            if (tea.Poll(Now) == TeaEvent.Expired) OnExpired();
            // F1 watchdog: d3_tea_run was aborted from outside (load, debug jump, follow mode) while the flow still ran:
            // without this the flow would stay active (SleepBlocked on, social timers paused, control_max ignored) for good.
            if ((tea.Stage == TeaStage.Brewing || tea.Stage == TeaStage.Offering || tea.Stage == TeaStage.Hunting) &&
                !director.Core.Chase.IsActive && !StoryRuns(TeaTask))
            {
                Debug.LogWarning($"[D3] danger tea: '{TeaTask}' is no longer running (stage {tea.Stage}); the flow is reset.", this);
                tea.Finish();
                CleanupProps();
            }
            if (tea.Stage == TeaStage.Offering) KeepHoldingOut();
            WatchTeaMove();
            TickPlea();
            MirrorKnife();
            if (Logic.RestartPending && !director.Core.Chase.IsActive) TickRestart();
            WatchChase1();
            UpdateSleepBlock();
        }

        void WatchTeaMove()
        {
            if (!StoryRuns(TeaTask) || Actor == null || Actor.motor == null) return;
            var motor = Actor.motor;
            var step = director.Core.Story.CurrentStep;
            var action = TeaMoveWatchdog.Evaluate(step, Actor.IsFollowing, motor.LowSpeedStallSeconds);
            if (action == TeaWatchdogAction.None) return;
            Debug.LogWarning(motor.DescribeStuckState("D3TeaWatchdog"), this);
            motor.ClearLowSpeedStall();
            if (action == TeaWatchdogAction.AdvanceStep)
            {
                Actor.StopMoving();
                director.Core.Story.SkipStep();
            }
            else if (action == TeaWatchdogAction.StopFollow)
            {
                Actor.SetFollow(false);
                Actor.StopMoving();
            }
        }

        /// <summary>
        /// B05: d3.knife is only a mirror for the scripts' "if !d3.knife"; the truth is what her dominant hand holds now
        /// (a reset / a released prop can no longer leave a stale "true" behind).
        /// </summary>
        void MirrorKnife()
        {
            bool knife = KnifeInHand();
            if (director.Board.GetBool(KeyKnife) != knife) director.Board.Set(KeyKnife, knife);
        }

        /// <summary>
        /// V03-R: after the core plea (d3_basement) she says one more line if the player stays near, and a closing one if they
        /// still stay. Nothing is locked; the player walking away ends it. A line already running is never cut off.
        /// </summary>
        void TickPlea()
        {
            if (!Plea.Active) return;
            if (Logic.Blocked || !StoryRuns(BasementTask) || Actor == null || director.Settings == null) { Plea.Stop(); return; }
            var s = director.Settings.oldDoorPlea;
            bool near = Actor.PlayerDistance <= s.stayDistance;
            string line = Plea.Tick(Time.unscaledDeltaTime, near, Actor.IsSpeakingNow,
                director.State.Get(NpcStat.Affection), director.State.Get(NpcStat.Anxiety), s);
            if (line == null) return;
            if (director.Library != null && director.Library.Lines.Contains(line)) Actor.Say(line, out _);
            Debug.Log($"[D3] old door plea: the player stays -> {line}.", this);
        }

        /// <summary>
        /// B04: while the cup is offered she follows the player; whenever she stands still again (0.6 s) the left arm goes
        /// out again (ReachOut holds its last frame; walking ends it through IsMoving). Needs Add Poses To Locomotion Animator.
        /// </summary>
        void KeepHoldingOut()
        {
            var motor = Actor != null ? Actor.motor : null;
            if (motor == null || reachMissing || Time.time < nextReach) return;
            if (motor.IsMoving || motor.CurrentSpeed > 0.15f || Actor.InAnimState(ReachState)) { reachStillSince = -1f; return; }
            if (reachStillSince < 0f) { reachStillSince = Time.time; return; }
            if (Time.time - reachStillSince < 0.6f) return;
            reachStillSince = -1f;
            nextReach = Time.time + 1f;
            if (!Actor.CrossFadeState(ReachState, 0.25f))
            {
                reachMissing = true;
                Debug.LogWarning($"[D3] the Animator has no '{ReachState}' state: run FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator (after Unity imported 'X Bot@Reaching Out.fbx').", this);
            }
        }

        /// <summary>
        /// B05 watchdog: in the Chase 1 loop (formal story) there must always be a chase, a pending restart or d3_chase1_go.
        /// Nothing of that for <see cref="StallSeconds"/> = she is stuck (e.g. standing at the stove after a capture): restart
        /// once more (logged). At most <see cref="MaxWatchdogRestarts"/> times until a Chase 1 really starts again.
        /// </summary>
        void WatchChase1()
        {
            var core = director.Core;
            bool stalled = Formal && Logic.Chase1Loop && !Logic.Blocked && !core.Suspended && !core.Chase.IsActive &&
                           !Logic.RestartPending && drinkRoutine == null &&
                           !StoryRuns(Chase1Task) && !StoryRuns(BasementTask) && !StoryRuns(TeaTask);
            if (!stalled) { stallSince = -1f; return; }
            if (stallSince < 0f) { stallSince = Time.time; return; }
            if (Time.time - stallSince < StallSeconds) return;
            stallSince = -1f;
            if (watchdogRestarts >= MaxWatchdogRestarts)
            {
                if (!watchdogGaveUp) Debug.LogError($"[D3·B05] watchdog: Chase 1 still not running after {MaxWatchdogRestarts} forced restarts; giving up. {DescribeChase1()}", this);
                watchdogGaveUp = true;
                return;
            }
            watchdogRestarts++;
            Debug.LogWarning($"[D3·B05] watchdog: Chase 1 loop stalled for {StallSeconds:0} s (no chase, no restart, '{Chase1Task}' not running) -> restart #{watchdogRestarts}. {DescribeChase1()}", this);
            Logic.OnChase1Reset();
        }

        string DescribeChase1()
        {
            var core = director.Core;
            var story = core.Story;
            return $"[layer {core.ActiveLayer}{(core.SwitchingTo != Layer.None ? " -> " + core.SwitchingTo : "")}, story {(story.Task != null ? story.Task.Id : "-")} {story.State}, " +
                   $"chase {core.Chase.State}, knife {(KnifeInHand() ? "in hand" : "no")}, restart pending {Logic.RestartPending}, " +
                   $"held L '{Actor?.HeldIn(NpcHand.Left) ?? "-"}' R '{Actor?.HeldIn(NpcHand.Right) ?? "-"}']";
        }

        /// <summary>She is in bed / sleeping (she is never woken for the tea: it waits for the natural wake-up).</summary>
        bool HerAsleep() => Actor != null && (Actor.CurrentActivity == "sleep" || Actor.Pose == NpcPose.Lie);

        void UpdateSleepBlock()
        {
            // D-03: no ordinary sleep while the tea is pending / running or in the Chase 1 loop. ChaseWorld keeps its own copy.
            bool want = !Logic.Blocked && (Logic.Tea.Active || Logic.Chase1Loop);
            if (want && !sleepHeld)
            {
                savedSleepBlocked = director.SleepBlocked;
                director.SleepBlocked = true;
                sleepHeld = true;
            }
            else if (!want && sleepHeld) ReleaseSleepBlock();
        }

        void ReleaseSleepBlock()
        {
            if (!sleepHeld) return;
            sleepHeld = false;
            if (director != null) director.SleepBlocked = savedSleepBlocked;
        }

        // ------------------------------------------------------------------ signals

        void OnSignal(string signal)
        {
            if (!Ready || string.IsNullOrEmpty(signal)) return;
            UpdateGates();
            switch (signal)
            {
                case NpcStateModel.SignalControlMax: OnControlMax(); break;
                case SignalOffer: OnOffer(); break;
                case SignalAccepted: OnAccepted(); break;
                case SignalExpired: OnExpiredSignal(); break;
                case FreeTime.ClickSignal: TryAcceptByClick(); break;   // panel npc:click while offering = the same as clicking her
                case SignalGateOpenFront: OnGateOpenFront(); break;
                case NpcDirector.SignalChase1Reset: OnChase1Reset(); break;
                case SignalGateUnlocked: OnGateUnlocked(); break;
                case SignalFinaleEnter: OnFinaleEnter(); break;
                case SignalFaceAngry: SetFace("angry"); break;
                case SignalFaceSad: SetFace("sad"); break;
                case SignalFaceClear: SetFace(null); break;
                case SignalPleaStart: if (Formal && !Logic.Blocked) Plea.Begin(); break;
                case ChaseTask.SignalStart:
                    if (director.Core.Chase.Cause == DeathCause.Tea) Logic.Tea.ChaseStarted();
                    if (director.Core.Chase.Cause == DeathCause.Chase1)
                    {
                        if (watchdogRestarts > 0) StoryLog.Info($"[D3·B05] Chase 1 runs again (after {watchdogRestarts} watchdog restart(s)).");
                        watchdogRestarts = 0;
                        watchdogGaveUp = false;
                    }
                    break;
                case ChaseTask.SignalEnd: OnChaseEnd(); break;
            }
        }

        void SetFace(string tag)
        {
            if (director.Face != null) director.Face.Override = tag;
        }

        // ---- danger tea

        void OnControlMax()
        {
            if (!Formal) { Debug.Log("[D3] control_max ignored: not the formal story from Day 3.", this); return; }
            if (!Logic.OnControlMax(director.Core.Chase.IsActive))
            {
                Debug.Log($"[D3] control_max ignored (ending B done {Logic.EndingBDone}, Chase 1 loop {Logic.Chase1Loop}, tea {Logic.Tea.Stage}, chase {director.Core.Chase.IsActive}).", this);
                return;
            }
            Debug.Log("[D3] danger tea: pending (SleepBlocked on" + (HerAsleep() ? "; she is asleep, waiting for her to wake up" : "") + ").", this);
            UpdateSleepBlock();   // the bed refuses at once, before she even starts
        }

        void StartTea()
        {
            if (director.Library == null || director.Library.Find(TeaTask) == null)
            {
                Debug.LogError($"[D3] task '{TeaTask}' is missing: register d3_tea.story (FarmSide/Tools/Build/Story/Register Day 3 Scripts).", this);
                Logic.Tea.Cancel();
                return;
            }
            Debug.Log("[D3] danger tea: she is awake — interrupt the routine, go to the stove.", this);
            director.Core.InterruptRoutine();
            director.Board.Set(KeyTeaExpired, false);
            director.Core.StartTaskById(TeaTask);
        }

        void OnOffer()
        {
            if (!Logic.Tea.BeginOffer(Now)) { Debug.Log($"[D3] {SignalOffer} ignored (tea stage {Logic.Tea.Stage}).", this); return; }
            director.Board.Set(KeyTeaExpired, false);
            reachStillSince = -1f;
            nextReach = 0f;
            cup = FindCup();
            if (cup == null) cup = BuildFallbackCup();
            if (cup != null)
            {
                cup.Grabbed -= OnCupGrabbed;
                cup.Grabbed += OnCupGrabbed;
                cup.Arm(true, Actor != null ? Actor.transform : null);
                TeammateBridge.SetCupFull(cup.gameObject, true);   // G: Yunfan's TeaCup.SetFull (SendMessage, no compile dependency)
            }
            Debug.Log($"[D3] danger tea: cup held out, {Logic.Tea.OfferSeconds:0} s timer started.", this);
        }

        DangerousTeaCup FindCup()
        {
            // the cup she holds is the scene's TeaCup (hold tea_cup): the component is added to it when it is missing
            var point = Actor != null ? Actor.HoldPoint(NpcHands.Dominant) : null;
            if (point == null || Actor.HeldIn(NpcHands.Dominant) != DangerousTeaCup.ItemId) return null;
            Transform held = null;
            for (int i = 0; i < point.childCount && held == null; i++)
                if (ItemCatalog.Active.Is(point.GetChild(i).gameObject, DangerousTeaCup.ItemId)) held = point.GetChild(i);
            if (held == null && point.childCount > 0) held = point.GetChild(0);
            return held != null ? DangerousTeaCup.GetOrAdd(held.gameObject) : null;
        }

        /// <summary>No prop prefab yet (menu not run): the simplest cup is built here and put in her hand.</summary>
        DangerousTeaCup BuildFallbackCup()
        {
            var point = Actor != null ? Actor.HoldPoint(NpcHands.Dominant) : null;
            if (point == null) { Debug.LogWarning("[D3] no hand hold point: the cup cannot be held out (clicking her / the panel's Accept Tea still work).", this); return null; }
            Debug.Log("[D3] cup source=fallback", this);
            Debug.LogWarning("[D3] she holds no tea_cup (no scene object named like TeaCup?); using a runtime placeholder cup.", this);
            fallbackCup = DangerousTeaCup.CreatePlaceholder();
            fallbackCup.transform.SetParent(point, false);
            fallbackCup.transform.localPosition = Vector3.zero;
            return fallbackCup.GetComponent<DangerousTeaCup>();
        }

        void OnCupGrabbed() => StorySignalLog.RaiseSystem(SignalAccepted);

        /// <summary>
        /// V0.2 B04: a click on Kuri (KuriClickTarget) or the panel's npc:click while the cup is held out = take the tea and
        /// drink it: the same tea:accepted as grabbing the cup (TeaFlow.Accept settles once). False when nothing is offered,
        /// so the click is an ordinary npc:click.
        /// </summary>
        public bool TryAcceptByClick()
        {
            if (!Ready || Logic.Tea.Stage != TeaStage.Offering) return false;
            StorySignalLog.RaiseSystem(SignalAccepted);
            return true;
        }

        void OnAccepted()
        {
            if (!Logic.Tea.Accept(Now))
            {
                Debug.Log($"[D3] {SignalAccepted} ignored (tea stage {Logic.Tea.Stage}; nothing is offered or it was already settled).", this);
                return;
            }
            // the offer timer is over: Stage = Accepted, Poll never expires it any more
            Debug.Log($"[D3] danger tea: accepted -> the cup is drunk ({DrinkSeconds:0.0} s) -> drank:tea -> Die(Tea).", this);
            AbortStory(TeaTask);                     // the script must not react to tea:accepted (it would release the cup)
            director.HoldRoutine(DrinkSeconds + 2f); // nothing walks her off while the cup empties
            if (Actor != null) Actor.StopMoving();
            if (cup != null) cup.Grabbed -= OnCupGrabbed;
            if (drinkRoutine != null) StopCoroutine(drinkRoutine);
            drinkRoutine = StartCoroutine(DrinkThenDie(cup));
        }

        /// <summary>B04: she keeps the arm held out (ReachOut last frame) while the cup shrinks away, then the Tea death.</summary>
        System.Collections.IEnumerator DrinkThenDie(DangerousTeaCup drunk)
        {
            if (drunk != null && Actor != null)
            {
                var point = Actor.HoldPoint(NpcHands.Dominant);
                var entry = ItemCatalog.Active.Find(DangerousTeaCup.ItemId);
                Vector3 position = Vector3.zero;
                Quaternion rotation = Quaternion.identity;
                if (entry != null) entry.HoldPose(NpcHands.Dominant, out position, out rotation);
                yield return drunk.DrinkAway(DrinkSeconds, point, position, rotation);
            }
            else yield return new WaitForSeconds(DrinkSeconds);
            drinkRoutine = null;
            StorySignalLog.RaiseSystem(SignalDrank);
            DeathCoordinator.Die(DeathCause.Tea);
            CleanupProps();   // the empty cup is set down under her hand (eyes are closing), the arm comes down
            Logic.Tea.Finish();
        }

        /// <summary>
        /// B07: tea:expired from outside (the panel's Tea Expire button) = the time-out, settled once through TeaFlow: while
        /// Offering it is handled exactly like the automatic expiry (d3.tea_expired = true before the script goes on). Our own
        /// tea:expired (Stage already Hunting) and late / double ones are ignored; it never settles after an accept.
        /// </summary>
        void OnExpiredSignal()
        {
            if (Logic.Tea.ForceExpire() != TeaEvent.Expired) return;
            Debug.Log("[D3] danger tea: tea:expired from outside (panel) -> settled as the time-out.", this);
            OnExpired(false);
        }

        void OnExpired(bool raise = true)
        {
            Debug.Log("[D3] danger tea: not taken in time -> expired (sugar, cup set down, knife, Tea chase from where the player stands now).", this);
            director.Board.Set(KeyTeaExpired, true);
            if (director.Chase != null && director.Chase.HasPlayer) director.Core.Chase.MarkLastSeen(director.Chase.PlayerPosition);
            if (cup != null) { cup.Grabbed -= OnCupGrabbed; cup.Arm(false); TeammateBridge.SetCupFull(cup.gameObject, false); }
            if (Actor != null) Actor.EndHoldOut();   // the arm comes down for the sugar line
            if (raise) StorySignalLog.RaiseSystem(SignalExpired);
        }

        // ---- front gate alarm (D-13)

        void OnGateOpenFront()
        {
            if (!Formal)
            {
                int day = director.Board.GetInt(SleepRules.DayKey, 1);
                bool d2Left = director.Board.GetBool(KeyD2Left);
                bool d2Done = director.Board.GetBool(KeyD2Done);
                var sleep = director.GetComponent<SleepController>();
                bool sleeping = sleep != null && sleep.IsSleeping;
                // Day 1 (day < EarlyEscapeDay) and Day 2 daytime (!d2.left) do not trigger; relax in EarlyEscapeRules if needed later.
                if (!EarlyEscapeRules.IsDay2NightEarlyEscape(director.Phase, day, d2Left, d2Done, sleeping))
                {
                    Debug.Log("[D3] gate_open:front ignored: not the formal story from Day 3.", this);
                    return;
                }
                PrepareDay2EarlyEscape(sleep);
            }
            var chase = director.Core.Chase;
            var result = Logic.OnGateOpenFront(chase.IsActive);
            if (result.Action == AlarmAction.Ignore)
            {
                Debug.Log($"[D3] gate_open:front ignored (alarm already handled {Logic.AlarmHandled}, ending B {Logic.EndingBDone}, old door done {Logic.Chase1Done}).", this);
                return;
            }
            director.Board.Set(KeyAlarm, true);
            if (result.RecycleCup) CleanupCup();
            Debug.Log("[D3] ALARM: front gate opened -> alarm:on (AlarmPlayer loops the clip until the old door unlocks).", this);
            StorySignalLog.RaiseSystem(SignalAlarmOn);

            if (result.Action == AlarmAction.UpgradeRunningChase)
            {
                chase.SetCause(DeathCause.Chase1);   // same chase, no new Prepare; the running tea script keeps waiting for chase:end
                Debug.Log("[D3] alarm during the Tea chase: cause is now Chase1 (no new Prepare, knife kept).", this);
                return;
            }
            Debug.Log("[D3] alarm: she wakes at once, takes the knife and goes for the front gate (Chase 1).", this);
            StartChase1Task(false);
        }

        void PrepareDay2EarlyEscape(SleepController sleep)
        {
            bool offstage = Actor is IStageActor stage && (stage.IsOffstage || stage.OffstagePending);
            bool needWarp = offstage || IsNearCemetery();
            director.Core.AbortAll(keepOffstage: needWarp);
            director.Board.Set(SleepRules.LockedKey, false);
            director.Board.Set(SleepRules.HoldKey, false);
            director.Board.Set(KeyD2Left, true);
            director.Board.Set(KeyD2NoteRead, true);
            director.Board.Set(KeyD2Done, true);
            director.Board.Set(KeyD2Escape, true);
            if (needWarp) director.Board.Set(KeyD2EscapeWarp, true);
            if (sleep != null) sleep.ClearDrowsy();
            UpdateGates();
            Debug.Log("[D2] early escape: gate_open:front at Day 2 night -> Chase 1.", this);
        }

        bool IsNearCemetery()
        {
            if (Actor == null) return false;
            var point = StoryPointPlacement.ResolvePoint(CemeteryPointId);
            return point != null && Vector3.Distance(Actor.transform.position, point.position) <= CemeteryRadius;
        }

        /// <summary>
        /// Start d3_chase1_go now. restart = after a capture / the watchdog: the script waits 1.8 s, takes the knife at once
        /// if her hand is empty (no walk to the knife rack) and chases from Chase1_Checkpoint. True only when the task really
        /// runs on the Story layer afterwards (B05: checked, never silent).
        /// </summary>
        bool StartChase1Task(bool restart)
        {
            if (director.Library == null || director.Library.Find(Chase1Task) == null)
            {
                Debug.LogError($"[D3] task '{Chase1Task}' is missing: register d3_main.story (FarmSide/Tools/Build/Story/Register Day 3 Scripts).", this);
                return false;
            }
            // she may be asleep or in the middle of an activity: even sleep is broken (the only forced wake-up, D-13)
            director.Core.InterruptRoutine();
            director.Board.Set("d3.restart", restart);
            director.Board.Set(KeyKnife, KnifeInHand());
            bool started = director.Core.StartTaskById(Chase1Task) && StoryRuns(Chase1Task);
            StoryLog.Info($"[D3·B05] start '{Chase1Task}' (restart {restart}): {(started ? "running" : "FAILED")} {DescribeChase1()}");
            return started;
        }

        /// <summary>B04 / B05: the truth about the knife: her dominant (left) hand holds it now.</summary>
        bool KnifeInHand() => Actor != null && Actor.HeldIn(NpcHands.Dominant) == "knife";

        void OnChase1Reset()
        {
            if (!Formal) { StoryLog.Info("[D3·B05] chase1:reset ignored: not the formal story."); return; }
            if (Logic.OnChase1Reset()) Debug.Log("[D3] Chase 1: caught — she waits in the kitchen, then goes out again.", this);
            else StoryLog.Info($"[D3·B05] chase1:reset not taken (alarm {Logic.AlarmHandled}, old door {Logic.Chase1Done}, blocked {Logic.Blocked}, already pending {Logic.RestartPending}).");
        }

        /// <summary>
        /// chase1:reset came in and the old chase has finished: Chase 1 starts again (once per reset). B05: the pending
        /// restart is only consumed once d3_chase1_go really runs; a failed start is retried next frame (10 tries, then the
        /// watchdog takes over).
        /// </summary>
        void TickRestart()
        {
            if (!Logic.RestartAllowed) { Logic.ConfirmRestart(); return; }   // blocked / old door done meanwhile: drop it
            if (StartChase1Task(true))
            {
                Logic.ConfirmRestart();
                restartFailures = 0;
                Debug.Log("[D3] Chase 1: restart.", this);
                return;
            }
            if (++restartFailures < 10) return;
            Debug.LogError($"[D3·B05] Chase 1 restart failed 10 times; the watchdog will try again. {DescribeChase1()}", this);
            restartFailures = 0;
            Logic.ConfirmRestart();
        }

        // ---- old door, basement, Finale

        void OnGateUnlocked()
        {
            if (!Formal) { Debug.Log("[D3] finale:gate_unlocked ignored: not the formal story from Day 3.", this); return; }
            if (!Logic.OnGateUnlocked()) { Debug.Log("[D3] finale:gate_unlocked ignored (already handled / blocked).", this); return; }
            director.Board.Set(KeyChase1Done, true);
            Plea.Stop();
            Debug.Log("[D3] old door unlocked: chase stop, basement scene.", this);
            director.Core.Chase.Stop("old door unlocked");
            CleanupCup();
            if (director.Library == null || director.Library.Find(BasementTask) == null)
            {
                Debug.LogError($"[D3] task '{BasementTask}' is missing: register d3_main.story.", this);
                return;
            }
            director.Core.InterruptRoutine();
            director.Core.StartTaskById(BasementTask);   // aborts whatever story task was running
        }

        void OnFinaleEnter()
        {
            if (!Logic.OnFinaleEnter()) return;
            if (drinkRoutine != null) { StopCoroutine(drinkRoutine); drinkRoutine = null; }
            Plea.Stop();
            Debug.Log("[D3] story:finale_enter: the farm story lets go of her (Finale owns the body).", this);
            director.Core.AbortAll();   // chase stop + every layer; body reset
            CleanupProps();
            director.HoldRoutine(86400f);   // she stays where she is; no daily routine walks her off (released again in Update at ending B)
            routineHeld = true;
            director.Board.Set(KeyActive, false);
            ReleaseSleepBlock();
        }

        void OnChaseEnd()
        {
            if (Logic.Tea.Stage == TeaStage.Chasing || Logic.Tea.Stage == TeaStage.Hunting) Logic.Tea.Finish();
            // props / face go away unless Chase 1 still needs them (a restart or the next chase is coming)
            if (!Logic.Chase1Loop && !Logic.Tea.Active) CleanupProps();
        }

        // ------------------------------------------------------------------ props

        void AbortStory(string taskId)
        {
            if (StoryRuns(taskId)) director.Core.Story.Abort();
        }

        bool StoryRuns(string taskId)
        {
            var runner = director.Core.Story;
            return runner.IsActive && runner.Task != null && runner.Task.Id == taskId;
        }

        /// <summary>
        /// The cup leaves her hand now (drunk / alarm / old door / clean-up): disarmed, full size again, and set down where she
        /// stands (NpcActor.PlaceHeldProp: straight down onto the floor / table, never left floating); a placeholder is removed.
        /// </summary>
        void CleanupCup()
        {
            if (cup != null) { cup.Grabbed -= OnCupGrabbed; cup.RestoreAfterDrink(); cup.Arm(false); TeammateBridge.SetCupFull(cup.gameObject, false); }
            cup = null;
            if (Actor != null)
                foreach (var hand in new[] { NpcHand.Left, NpcHand.Right })
                    if (Actor.HeldIn(hand) == DangerousTeaCup.ItemId) Actor.PlaceHeldProp(hand);
            if (fallbackCup != null) Destroy(fallbackCup);
            fallbackCup = null;
        }

        /// <summary>Cup, knife, face, held-out arm and label are cleared (idempotent).</summary>
        void CleanupProps()
        {
            CleanupCup();
            if (Actor != null)
            {
                Actor.PlaceHeldProp(NpcHand.Right);
                Actor.PlaceHeldProp(NpcHand.Left);
                Actor.EndHoldOut();
            }
            SetFace(null);
            director.Board.Set(KeyKnife, false);
        }

        // ------------------------------------------------------------------ debug text (F1 overlay / panel)

        public string Describe()
        {
            var sb = new StringBuilder();
            var tea = Logic.Tea;
            sb.Append("tea <b>").Append(tea.Stage).Append("</b>");
            if (tea.Stage == TeaStage.Offering)
                sb.Append(" <color=#fc6>").Append(tea.OfferLeft(Now).ToString("0.0")).Append(" / ").Append(tea.OfferSeconds.ToString("0")).Append(" s left</color>");
            sb.Append(" · did.alarm ").Append(Logic.AlarmHandled ? "<color=#8f8>yes</color>" : "no")
              .Append(" · did.chase1_done ").Append(Logic.Chase1Done ? "<color=#8f8>yes</color>" : "no")
              .Append(director != null && director.Board != null && director.Board.GetBool(KeyD2Escape) ? " · <color=#fc6>d2.escape</color>" : "")
              .Append(" · restart ").Append(Logic.RestartPending ? "<color=#fc6>pending</color>" : "-")
              .Append(Logic.Released ? " · <color=#fc6>released to the Finale</color>" : "")
              .Append(Logic.EndingBDone ? " · <color=#fc6>ending B done: ignored</color>" : "");
            return sb.ToString();
        }
    }
}
