using System.Text;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-C: scene side of the Day 3 main line. The rules (what counts, what is ignored, once-only) are in
    /// <see cref="MainLineLogic"/>; the choreography is in d3_tea.story / d3_main.story and is started BY ID from here.
    ///   control_max            -> danger tea: SleepBlocked at once, wait until she is awake, interrupt her routine, d3_tea_run
    ///   tea:offer (script)     -> the 30 s timer starts, the cup becomes grabbable (DangerousTeaCup)
    ///   tea:accepted           -> drank:tea -> DeathCoordinator.Die(Tea); 30 s without it -> tea:expired (script goes on to the knife)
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
        public const string KeyActive = "d3.active";
        public const string KeyAlarm = "did.alarm";
        public const string KeyChase1Done = "did.chase1_done";

        public NpcDirector director;
        /// <summary>The danger-tea state machine and the once-only rules (also read by the debug overlay / panel).</summary>
        public readonly MainLineLogic Logic = new MainLineLogic();

        DangerousTeaCup cup;
        GameObject fallbackCup;
        bool restored, sleepHeld, savedSleepBlocked, activeKnown, lastActive, routineHeld;

        public static MainLineCoordinator Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<MainLineCoordinator>(out var c)) c = director.gameObject.AddComponent<MainLineCoordinator>();
            c.director = director;
            ChaseShouts.Attach(director);
            NpcEyeGlow.Attach(director);   // red eyes while a chase runs (chase:start / chase:end)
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

        /// <summary>The formal story from Day 3 on (StatPhase.Free; Sandbox / Farm Life = Settled, ending B = EndingB never count).</summary>
        bool Formal => Ready && director.Phase == StatPhase.Free;

        NpcActor Actor => director.actor;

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
            if (Logic.RestartPending && !director.Core.Chase.IsActive) TickRestart();
            UpdateSleepBlock();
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
                case SignalGateOpenFront: OnGateOpenFront(); break;
                case NpcDirector.SignalChase1Reset: OnChase1Reset(); break;
                case SignalGateUnlocked: OnGateUnlocked(); break;
                case SignalFinaleEnter: OnFinaleEnter(); break;
                case SignalFaceAngry: SetFace("angry"); break;
                case SignalFaceSad: SetFace("sad"); break;
                case SignalFaceClear: SetFace(null); break;
                case ChaseTask.SignalStart:
                    if (director.Core.Chase.Cause == DeathCause.Tea) Logic.Tea.ChaseStarted();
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
            director.Board.Set("d3.tea_expired", false);
            director.Core.StartTaskById(TeaTask);
        }

        void OnOffer()
        {
            if (!Logic.Tea.BeginOffer(Now)) { Debug.Log($"[D3] {SignalOffer} ignored (tea stage {Logic.Tea.Stage}).", this); return; }
            director.Board.Set("d3.tea_expired", false);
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
            var point = Actor != null ? Actor.HoldPoint(NpcHand.Right) : null;
            if (point == null || Actor.HeldIn(NpcHand.Right) != DangerousTeaCup.ItemId) return null;
            Transform held = null;
            for (int i = 0; i < point.childCount && held == null; i++)
                if (ItemCatalog.Active.Is(point.GetChild(i).gameObject, DangerousTeaCup.ItemId)) held = point.GetChild(i);
            if (held == null && point.childCount > 0) held = point.GetChild(0);
            return held != null ? DangerousTeaCup.GetOrAdd(held.gameObject) : null;
        }

        /// <summary>No prop prefab yet (menu not run): the simplest cup is built here and put in her hand.</summary>
        DangerousTeaCup BuildFallbackCup()
        {
            var point = Actor != null ? Actor.HoldPoint(NpcHand.Right) : null;
            if (point == null) { Debug.LogWarning("[D3] no hand hold point: the cup cannot be held out (the panel's Accept Tea still works).", this); return null; }
            Debug.LogWarning("[D3] she holds no tea_cup (no scene object named like TeaCup?); using a runtime placeholder cup.", this);
            fallbackCup = DangerousTeaCup.CreatePlaceholder();
            fallbackCup.transform.SetParent(point, false);
            fallbackCup.transform.localPosition = Vector3.zero;
            return fallbackCup.GetComponent<DangerousTeaCup>();
        }

        void OnCupGrabbed() => StorySignalLog.RaiseSystem(SignalAccepted);

        void OnAccepted()
        {
            if (!Logic.Tea.Accept(Now))
            {
                Debug.Log($"[D3] {SignalAccepted} ignored (tea stage {Logic.Tea.Stage}; nothing is offered or it was already settled).", this);
                return;
            }
            Debug.Log("[D3] danger tea: accepted -> drank:tea -> Die(Tea).", this);
            StorySignalLog.RaiseSystem(SignalDrank);
            AbortStory(TeaTask);
            CleanupProps();
            DeathCoordinator.Die(DeathCause.Tea);
            Logic.Tea.Finish();
        }

        void OnExpired()
        {
            Debug.Log("[D3] danger tea: not taken in time -> expired (sugar, knife, Tea chase from where the player stands now).", this);
            director.Board.Set("d3.tea_expired", true);
            if (director.Chase != null && director.Chase.HasPlayer) director.Core.Chase.MarkLastSeen(director.Chase.PlayerPosition);
            if (cup != null) { cup.Arm(false); TeammateBridge.SetCupFull(cup.gameObject, false); }
            StorySignalLog.RaiseSystem(SignalExpired);
        }

        // ---- front gate alarm (D-13)

        void OnGateOpenFront()
        {
            if (!Formal) { Debug.Log("[D3] gate_open:front ignored: not the formal story from Day 3.", this); return; }
            var chase = director.Core.Chase;
            var result = Logic.OnGateOpenFront(chase.IsActive);
            if (result.Action == AlarmAction.Ignore)
            {
                Debug.Log($"[D3] gate_open:front ignored (alarm already handled {Logic.AlarmHandled}, ending B {Logic.EndingBDone}, old door done {Logic.Chase1Done}).", this);
                return;
            }
            director.Board.Set(KeyAlarm, true);
            if (result.RecycleCup) CleanupCup();
            // No alarm audio yet: placeholder signal + console note (an audio player may subscribe to alarm:on).
            Debug.LogWarning("[D3] ALARM (placeholder): no alarm audio asset yet — only the alarm:on signal is raised.", this);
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

        void StartChase1Task(bool restart)
        {
            if (director.Library == null || director.Library.Find(Chase1Task) == null)
            {
                Debug.LogError($"[D3] task '{Chase1Task}' is missing: register d3_main.story (FarmSide/Tools/Build/Story/Register Day 3 Scripts).", this);
                return;
            }
            // she may be asleep or in the middle of an activity: even sleep is broken (the only forced wake-up, D-13)
            director.Core.InterruptRoutine();
            director.Board.Set("d3.restart", restart);
            director.Board.Set("d3.knife", KnifeInHand());
            director.Core.StartTaskById(Chase1Task);
        }

        bool KnifeInHand() => Actor != null && Actor.HeldIn(NpcHand.Right) == "knife";

        void OnChase1Reset()
        {
            if (!Formal) return;
            if (Logic.OnChase1Reset()) Debug.Log("[D3] Chase 1: caught — she waits in the kitchen, then goes out again.", this);
        }

        /// <summary>chase1:reset came in and the old chase has finished: Chase 1 starts again (once per reset).</summary>
        void TickRestart()
        {
            if (!Logic.ConfirmRestart()) return;
            Debug.Log("[D3] Chase 1: restart.", this);
            StartChase1Task(true);
        }

        // ---- old door, basement, Finale

        void OnGateUnlocked()
        {
            if (!Formal) { Debug.Log("[D3] finale:gate_unlocked ignored: not the formal story from Day 3.", this); return; }
            if (!Logic.OnGateUnlocked()) { Debug.Log("[D3] finale:gate_unlocked ignored (already handled / blocked).", this); return; }
            director.Board.Set(KeyChase1Done, true);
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

        /// <summary>The cup goes away now (stove / alarm / old door): not grabbable, off her hand.</summary>
        void CleanupCup()
        {
            if (cup != null) { cup.Grabbed -= OnCupGrabbed; cup.Arm(false); TeammateBridge.SetCupFull(cup.gameObject, false); }
            cup = null;
            if (fallbackCup != null) Destroy(fallbackCup);
            fallbackCup = null;
            if (Actor != null && Actor.HeldIn(NpcHand.Right) == DangerousTeaCup.ItemId) Actor.Release(NpcHand.Right);
        }

        /// <summary>Cup, knife, face and label are cleared (idempotent).</summary>
        void CleanupProps()
        {
            CleanupCup();
            if (Actor != null)
            {
                Actor.Release(NpcHand.Right);
                Actor.Release(NpcHand.Left);
            }
            SetFace(null);
            director.Board.Set("d3.knife", false);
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
              .Append(" · restart ").Append(Logic.RestartPending ? "<color=#fc6>pending</color>" : "-")
              .Append(Logic.Released ? " · <color=#fc6>released to the Finale</color>" : "")
              .Append(Logic.EndingBDone ? " · <color=#fc6>ending B done: ignored</color>" : "");
            return sb.ToString();
        }
    }
}
