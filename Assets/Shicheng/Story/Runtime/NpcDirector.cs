using System;
using System.Collections.Generic;
using System.Text;
using FarmSide.Menu;
using DeskSide.Avatar;
using FarmSide.Story.Identity;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P2 scene entry point (replaces StoryRunner): three-layer director (Story &gt; Reaction &gt; Routine) plus the
    /// NPC state model (8 stats, 8 flags) and the daily routine (schedule.csv / routes.csv / activities.csv).
    ///
    /// Each frame: read the scene (player, vision, clock, activity) -> NpcStateModel.Tick -> mirror into the
    /// blackboard (read-only keys) -> apply effects (talk distance, face, humming) -> Director.Tick.
    /// Signals: GameEvents -> StoryBus -> state model + rewards + director; emits (scripts, state) -> GameEvents.
    ///
    /// P3a: StoryClock (time rules over the shared GameClock: idle mode fixed / flow, time=frozen tasks),
    /// rewards.csv, F10 hot reload (Editor), debugStart (Editor / Development Build), F11 "satisfy the current wait".
    /// P1: KuriStateSystem v1.1 state (phase per session / day, game-hour energy, identity reset on
    /// SunshineRegistry.OnIdentityChanged), the free-mode daily routine (<see cref="DailyPlanner"/>; Day 1-2 of the
    /// story have no routine) and the identity in the save.
    /// Right-click the component header for debug actions.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public partial class NpcDirector : MonoBehaviour
    {
        public enum IdleModeOverride { NoChange, Fixed, Flow }

        /// <summary>P3a: applied first on Play (Editor and Development Builds only).</summary>
        [Serializable]
        public class DebugStartOptions
        {
            public bool enabled;
            [Tooltip("Task started right away (any layer, ignores when / once). Empty = none.")]
            public string startTask = "";
            [Tooltip("GameClock hour to jump to at once; -1 = keep.")]
            public float startHour = -1f;
            public IdleModeOverride idleMode = IdleModeOverride.NoChange;
            [Tooltip("One key=value per line, e.g. trust=40 / intro_done=true / name=\"Ann\".")]
            [TextArea(2, 6)] public string blackboard = "";
            [Tooltip("Once tasks to mark as already completed, one id per line.")]
            [TextArea(2, 6)] public string completedOnce = "";
        }

        [Header("Content")]
        public NpcActor actor;
        [Tooltip(".story files: story / reaction tasks (routine tasks come from the schedule).")]
        public TextAsset[] scripts;
        public TextAsset lines;
        [Tooltip("P1: Data/rewards.csv (signal,affection,trust,suspicion,once,note).")]
        public TextAsset rewards;

        [Header("Routine")]
        public TextAsset schedule;
        public TextAsset routes;
        public TextAsset activities;
        public NpcStatsConfig config;
        public bool routineEnabled = true;

        [Header("Run")]
        public bool autoRunStory = true;
        public bool autoRunReactions = true;
        public float unreachableTimeout = 15f;
        [Tooltip("Seconds a line may continue when a higher layer interrupts.")]
        public float pauseGrace = 3f;
        public bool verboseLog = true;
        [Tooltip("Extra blackboard keys written by code (suppresses 'never set' warnings).")]
        public string[] externalKeys = new string[0];

        [Header("Clock (P3a, via the shared GameClock)")]
        [Tooltip("true: the story stops / starts / jumps the GameClock (idle mode, time=frozen, clock commands). false: read only.")]
        public bool controlClock = true;
        [Tooltip("Idle mode at start: Fixed = time only moves by script (clock jump); Flow = freeClockMinPerSec from NpcStatsConfig.")]
        public IdleClockMode idleMode = IdleClockMode.Fixed;

        [Header("Clock (legacy P2: only used when controlClock is off)")]
        [Tooltip("On Start, make GameClock flow at clockMinutesPerSecond (1 = one game hour per real minute).")]
        public bool startClockFlow;
        public float clockMinutesPerSecond = 1f;

        [Header("Save (P3b)")]
        [Tooltip("Load the unified story checkpoint when Play starts (standalone debug scenes).")]
        public bool loadOnStart;
        [Tooltip("Save before each story task and on idle day/hour changes (F5 / F9 / Shift+F9 in the debug panel).")]
        public bool autoSave = true;

        [Header("Player (B2)")]
        [Tooltip("Sleep transition: player_in_bed / sleep:request -> next 08:30, day + 1, WakeSpawn; vision:drowsy darkens the view edges.")]
        public bool sleepTransition = true;
        [Tooltip("R2-P1: make sure the player wears the wrist band (hour-hand dial over the name, Finale WristTag). Uses the " +
                 "Finale scene's band when it is loaded; otherwise one ambient band. The old separate watch is gone.")]
        [UnityEngine.Serialization.FormerlySerializedAs("wristWatch")]
        public bool wristBand = true;
        [Tooltip("R2-P1: look of the ambient band when the Finale scene is not loaded (Sandbox / test scenes). Optional: " +
                 "Assets/Shicheng/Finale/Data/FinaleConfig.asset; empty = plain runtime materials.")]
        public FarmSide.Finale.FinaleConfig wristBandConfig;
        [Tooltip("P1-a patch: read what the player's XR interactors hold (ItemCatalog) -> held.<id>, item_pickup / item_drop.")]
        public bool trackHeldItems = true;

        [Header("Debug")]
        public string startTask = "";
        [Tooltip("P3a: applied first on Play (Editor / Development Build).")]
        public DebugStartOptions debugStart = new DebugStartOptions();

        public Blackboard Board { get; private set; }
        public StoryLibrary Library { get; private set; }
        public Director Core { get; private set; }
        public NpcStateModel State { get; private set; }
        public RoutineData Routine { get; private set; }
        public RoutinePlanner Planner { get; private set; }
        /// <summary>P1: free-mode daily routine (StoryMasterOutline section 8).</summary>
        public DailyPlanner Daily { get; private set; }
        /// <summary>P1: which state rules run now (KuriStateSystem section 5).</summary>
        public StatPhase Phase => State != null ? State.Phase : StatPhase.Story;
        /// <summary>P1: the routine in use now: "daily", "schedule" (legacy test scenes) or "off" (Day 1-2 of the story).</summary>
        public string RoutineMode { get; private set; } = "-";
        public NpcFaceDriver Face { get; private set; }
        public NpcStatsSettings Settings { get; private set; }
        /// <summary>P3a: time rules over GameClock.</summary>
        public StoryClock Clock { get; private set; }
        /// <summary>P3a: rewards.csv + recent rewards.</summary>
        public RewardBook Rewards { get; private set; }
        public IReadOnlyList<StoryError> Issues => issues;
        /// <summary>Last vision result (before overrides).</summary>
        public bool SeesPlayerRaw { get; private set; }
        /// <summary>P1: she is inside the player's view cone (with SeesPlayerRaw: visible to each other).</summary>
        public bool PlayerSeesNpc { get; private set; }
        /// <summary>P1-a patch: items the player's XR interactors hold now (ItemCatalog ids).</summary>
        public IReadOnlyCollection<string> HeldItems => heldTracker.Held;
        /// <summary>P1-a patch: StoryZones the head camera is in (debounced).</summary>
        public IEnumerable<string> ZonesInside => zoneTracker.Inside;
        /// <summary>D3-A: logical days (08:00 crossings -&gt; blackboard day + day_tick:&lt;n&gt;).</summary>
        public DayService Days { get; } = new DayService();
        /// <summary>
        /// D3-A (D-03): input for the danger tea pending / running / chase (later batches). While true the bed only plays
        /// the inner voice (Day 3+). Debug panel: Sleep Blocked toggle.
        /// </summary>
        public bool SleepBlocked { get; set; }
        /// <summary>D3-B: scene side of the chase (vision, estate, speeds); null before Start.</summary>
        public ChaseWorld Chase { get; private set; }
        /// <summary>D3-C: the Day 3 main line (danger tea, front-gate alarm, Chase 1 loop, basement hand-over); null before Start.</summary>
        public MainLineCoordinator MainLine { get; private set; }
        /// <summary>D3-D: her active social behaviour (find / check / stalk) and the task board (Day 3+ free mode); null before Start.</summary>
        public SocialCoordinator Social { get; private set; }
        /// <summary>U-B: "she sees the player holding a key" (Day 3+ free mode).</summary>
        public KeyWatchCoordinator KeyWatch { get; private set; }

        List<StoryError> issues = new List<StoryError>();
        readonly RaycastHit[] hits = new RaycastHit[16];
        Transform playerHead;
        CharacterController playerRig;
        bool managedFarmSession, farmStoryStarted;
        readonly HashSet<string> reportedRoutinePoints = new();

        bool postEndingControl;
        NavMeshPath postEndingPath;
        float lastClockHour = float.NaN;

        bool CanNavigateRoutine(string id)
        {
            if (postEndingControl && !actor.motor.CanNavigate) return false;
            if (NPCPoint.All.TryGetValue(id, out var point) && point != null && point.isActiveAndEnabled &&
                point.gameObject.scene.path == MenuFarmSpawn.NpcScenePath &&
                point.TryGetComponent<StoryPointPlacement>(out var placement) && placement.Configured &&
                placement.PointId == id && NavMesh.SamplePosition(point.transform.position, out var hit, 0.25f, NavMesh.AllAreas) &&
                (!postEndingControl || (actor.motor.Agent.CalculatePath(hit.position, postEndingPath ??= new NavMeshPath()) &&
                    postEndingPath.status == NavMeshPathStatus.PathComplete)))
                return true;

            if (reportedRoutinePoints.Add(id))
                Debug.LogWarning($"[Story] Routine skipped '{id}'. Configure its StoryPoints marker on the farm NavMesh.", this);
            return false;
        }

        bool freeSession;

        /// <summary>B1 patch: Farm Life / Sandbox sessions are free mode (blackboard key mode.free); a story session is free from Day 3 on.</summary>
        public void SetFreeSession(bool free)
        {
            freeSession = free;
            if (Core != null) Core.FreeSession = free;
        }

        internal void ConfigureFarmSession(bool freeMode, bool debugLiteRoutine = true)
        {
            managedFarmSession = true;
            SetFreeSession(freeMode);   // StoryGameplay = false; SandboxGameplay / Farm Life / free roam = true
            autoRunStory = false;
            controlClock = !freeMode;
            idleMode = freeMode ? IdleClockMode.Flow : IdleClockMode.Fixed;
            if (freeMode)
            {
                startClockFlow = false;
                autoSave = false;
                if (debugLiteRoutine)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    routineEnabled = false;   // Debug-lite: a sandbox starts without the daily routine (panel toggle "Routine")
#endif
                }
                else
                {
                    routineEnabled = true;
                    Debug.Log("[FarmLife] routine ON, clock flowing", this);
                }
            }
        }

        internal bool ReturningToMenu { get; set; }
        internal bool SessionReady => isActiveAndEnabled && Core != null && !loading && !postEndingControl && !ReturningToMenu &&
            (resumeTransition == null || !resumeTransition.IsRunning) &&
            (!managedFarmSession || (farmStoryStarted && !freeSession));
        const string DeathWakeTask = "react_good_morning";
        bool DeathWakeRunning => Core.Reaction.IsActive && Core.Reaction.Task.Id == DeathWakeTask &&
            taskStart?.currentStory == DeathWakeTask;
        internal bool StoryBusy => Core.Story.IsActive || Core.Chase.IsActive || DeathWakeRunning;
        internal bool GameplayPaused => uiPaused || (resumeTransition != null && resumeTransition.IsRunning);
        StorySaveData taskStart;
        internal void ForgetCheckpoint() => taskStart = null;
        VrEyeTransition resumeTransition;
        bool restoreFlowAfterFade;
        bool uiPaused, uiFrozeTime;
        TaskRunner pausedRunner;
        object pausedBody;
        bool clockWasFlowing;
        float clockRate, uiTimeScale;

        public void SetPausedForUi(bool pause, bool freezeTime = true)
        {
            if (uiPaused == pause || Core == null) return;
            uiPaused = pause;
            if (pause)
            {
                uiFrozeTime = freezeTime;
                if (freezeTime)
                {
                    uiTimeScale = Time.timeScale;
                    Time.timeScale = 0f;
                }
                var runner = Core.ActiveRunner;
                if (runner != null && runner.State == RunnerState.Running)
                {
                    pausedBody = actor.CaptureBody();
                    runner.Pause();
                    pausedRunner = runner;
                }
                var clock = GameClock.I;
                clockWasFlowing = clock != null && clock.flowing;
                if (clock != null) { clockRate = clock.gameMinutesPerSecond; clock.StopFlow(); }
                actor.StopMoving();
                actor.ResetBody();
            }
            else
            {
                if (uiFrozeTime)
                {
                    Time.timeScale = uiTimeScale;
                    uiFrozeTime = false;
                }
                if (pausedRunner != null && pausedRunner.Resume()) actor.RestoreBody(pausedBody);
                pausedRunner = null;
                pausedBody = null;
                if (clockWasFlowing && GameClock.I != null) GameClock.I.StartFlow(clockRate);
            }
        }

        float routineHoldUntil;

        /// <summary>Debug: no routine task is chosen for this many seconds (after "Interrupt Routine").</summary>
        public void HoldRoutine(float seconds) => routineHoldUntil = Time.time + seconds;

        internal void ResetNewRunStats()
        {
            State.Set(NpcStat.Affection, Settings.Start(NpcStat.Affection), true);
            State.ResetForIdentity(SunshineRegistry.CurrentIndex);
            State.WriteTo(Board);
        }

        internal StoryTask Day1Intro => Library?.Find("intro_wake");

        internal bool TryBeginContinue(Action placeLegacyPlayer)
        {
            if (!StoryGameplay.TakeContinue()) return false;
            if (!ProgressService.Store.TryRead(out var progress) || progress.story == null)
            {
                Debug.LogWarning("[Story] Continue unavailable. Starting Day 1.", this);
                return false;
            }
            if (!progress.story.hasPlayer) placeLegacyPlayer?.Invoke();
            if (!ApplySnapshot(progress.story))
            {
                Debug.LogWarning("[Story] Continue unavailable. Starting Day 1.", this);
                return false;
            }
            farmStoryStarted = true;
            Core.AutoRunStory = autoRunStory = true;
            foreach (var eye in FindObjectsByType<VrEyeTransition>(FindObjectsSortMode.None))
                if (eye.IsRunning) { resumeTransition = eye; break; }
            if (resumeTransition != null && GameClock.I != null && GameClock.I.flowing)
            {
                GameClock.I.StopFlow();
                restoreFlowAfterFade = true;
            }
            return true;
        }

        internal bool BeginDay1()
        {
            var intro = Day1Intro;
            if (!managedFarmSession || !controlClock || Core == null || !actor.IsReady || farmStoryStarted ||
                intro == null || intro.Priority != TaskPriority.Story)
                return false;

            farmStoryStarted = true;
            if (!Core.StartTaskById(intro.Id)) { farmStoryStarted = false; return false; }
            Core.AutoRunStory = autoRunStory = true;
            return true;
        }

        // ------------------------------------------------------------------ content (Start and F10)

        sealed class Content
        {
            public StoryLibrary Library = new StoryLibrary();
            public RoutineData Routine = new RoutineData();
            public RewardTable Rewards = new RewardTable();
            public List<StoryError> Issues = new List<StoryError>();
            /// <summary>Errors from parsing (scripts, tables, encoding) — a hot reload is refused when &gt; 0.</summary>
            public int ParseErrors;
        }

        /// <summary>Text of a TextAsset: imported text, or (hot reload in the Editor) the file on disk.</summary>
        static string ReadText(TextAsset asset, bool fromDisk, string label, bool checkUtf8, List<StoryError> errors)
        {
            byte[] bytes = null;
            string text = null;
#if UNITY_EDITOR
            if (fromDisk)
            {
                string path = UnityEditor.AssetDatabase.GetAssetPath(asset);
                if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                {
                    bytes = System.IO.File.ReadAllBytes(path);
                    text = TextEncodingCheck.DecodeUtf8(bytes);
                }
            }
#endif
            if (text == null)
            {
                text = asset.text;
                if (checkUtf8) bytes = asset.bytes;
            }
            if (checkUtf8 && !TextEncodingCheck.IsValidUtf8(bytes))
                errors.Add(new StoryError(label, 0, TextEncodingCheck.Utf8Hint));
            return text;
        }

        Content BuildContent(bool fromDisk)
        {
            var c = new Content();
            var tableIssues = new List<StoryError>();

            if (lines != null) c.Library.LoadLines(ReadText(lines, fromDisk, lines.name + ".csv", true, tableIssues), lines.name + ".csv");
            if (scripts != null)
                foreach (var s in scripts)
                    if (s != null) c.Library.AddScript(s.name + ".story", ReadText(s, fromDisk, s.name + ".story", false, tableIssues));

            if (schedule != null) c.Routine.Schedule = Schedule.Parse(ReadText(schedule, fromDisk, schedule.name + ".csv", true, tableIssues), schedule.name + ".csv", tableIssues);
            if (routes != null) c.Routine.Routes = RouteTable.Parse(ReadText(routes, fromDisk, routes.name + ".csv", true, tableIssues), routes.name + ".csv", tableIssues);
            if (activities != null) c.Routine.Activities = ActivityTable.Parse(ReadText(activities, fromDisk, activities.name + ".csv", true, tableIssues), activities.name + ".csv", tableIssues);
            if (rewards != null) c.Rewards = RewardTable.Parse(ReadText(rewards, fromDisk, rewards.name + ".csv", true, tableIssues), rewards.name + ".csv", tableIssues);

            c.ParseErrors = StoryValidator.CountErrors(c.Library.Issues) + StoryValidator.CountErrors(tableIssues);

            var knownPoints = StoryPointPlacement.KnownPointIds();
            ICollection<string> points = knownPoints ?? (managedFarmSession ? (ICollection<string>)Array.Empty<string>() : null);
            c.Issues = StoryValidator.Validate(c.Library, points, p => StoryAudioPaths.LoadResource(p) != null, externalKeys);
            c.Issues.AddRange(tableIssues);
            c.Routine.Validate(managedFarmSession ? null : points, c.Issues, Settings.sleepPoint);
            return c;
        }

        void LogIssues(string what)
        {
            int errors = StoryValidator.CountErrors(issues);
            foreach (var e in issues)
            {
                if (e.IsError) Debug.LogError("[Story] " + e, this);
                else Debug.LogWarning("[Story] " + e, this);
            }
            Debug.Log($"[Story] {what}: {Library.Tasks.Count} task(s), {Library.Lines.Count} line(s), " +
                      $"{Routine.Schedule.Entries.Count} schedule slot(s), {Rewards.Table.Rules.Count} reward row(s); " +
                      $"{errors} error(s), {issues.Count - errors} warning(s).", this);
        }

        // ------------------------------------------------------------------ setup

        void Start()
        {
            StoryLog.Verbose = verboseLog;
            if (actor == null) actor = FindAnyObjectByType<NpcActor>();
            if (actor == null)
            {
                Debug.LogError("[Story] NpcDirector: no NpcActor in the scene. Add NpcActor to the NPC root.", this);
                enabled = false;
                return;
            }

            Settings = config != null ? config.settings : new NpcStatsSettings();
            if (config == null) Debug.LogWarning("[Story] NpcDirector: no NpcStatsConfig assigned, using defaults.", this);
            // D3-A (D-02): the one flow speed (free_time, stargazing, clock flow, Day 3+ free mode).
            if (Settings.freeClockMinPerSec > 0f) StoryClock.FlowMinutesPerSecond = Settings.freeClockMinPerSec;
            DialoguePacing.Current = Settings.dialoguePacing ?? new DialoguePacing();

            // Scripts, lines, routine tables, rewards
            var content = BuildContent(false);
            Library = content.Library;
            Routine = content.Routine;
            Planner = new RoutinePlanner(Routine, Settings, managedFarmSession ? CanNavigateRoutine : null);
            Daily = NewDailyPlanner();

            // State + blackboard (P1: start values of the current identity, KuriStateSystem 6)
            State = new NpcStateModel(Settings, Environment.TickCount);
            State.AttachAffectionMemory(AffectionMemory.Run);   // P1-a patch: affection survives the whole run
            var run = SunshineRegistry.Instance;
            State.ResetForIdentity(run.CurrentIndex, run.TeaDeaths);
            State.Phase = ComputePhase();
            Board = new Blackboard();
            Library.ApplyDefaults(Board);
            Board.WriteInterceptor = (key, value) => State.HandleScriptWrite(key, value, Board);
            State.WriteTo(Board);
            MirrorClock();
            Steps.NudgeWaitStep.ImpatienceThreshold = Settings.impatientAbove;

            // Rewards (P3a): stats go straight into the state model (the mirror may be a frame old: story:caught is
            // emitted inside State.Tick); other keys through the blackboard. The table applies story:caught when it has such a row.
            Rewards = new RewardBook(content.Rewards, ApplyReward);

            issues = content.Issues;
            LogIssues("director");

            // Body + director
            actor.Lines = Library.Lines;
            actor.Activities = Routine.Activities;
            Face = new NpcFaceDriver(actor.GetComponent<ExpressionController>(), Settings);

            Clock = new StoryClock(new GameClockDevice())
            {
                ControlClock = controlClock,
                IdleMinutesPerSecond = StoryClock.FlowMinutesPerSecond,
            };

            Core = new Director(Library, Board, actor)
            {
                AutoRunStory = autoRunStory,
                AutoRunReactions = autoRunReactions,
                FreeSession = freeSession,
                PauseGrace = pauseGrace,
                RoutineProvider = ChooseRoutine,
                RoutineFinished = RoutineTaskFinished,
                Clock = Clock,
                Rewards = Rewards,
            };
            Core.Timeline = StageTimelineReference.Read();
            Core.StageClock = SetStageClock;
            Core.StagePlacement = PlaceStage;
            Core.StageTransition = BeginEndStage;
            Core.UnreachableTimeout = unreachableTimeout;
            Chase = new ChaseWorld(this);   // D3-B
            Core.Chase.World = Chase;
            // P0 wrap-up: emits go out through StorySignalLog so the debug panel can tell them from scene signals.
            Core.Emitted += StorySignalLog.RaiseSystem;
            Core.TaskStarting += OnStoryStarting;
            Core.LoadCheckpoint = CheckpointLibrary.Load;
            State.Emitted += StorySignalLog.RaiseSystem;

            StoryBus.Ensure();
            StorySignalLog.Ensure();
            StoryBus.Signal += OnSignal;
            GameClock.OnHourPassed += OnHourPassed;
            SunshineRegistry.OnIdentityChanged += OnIdentityChanged;   // P1: KuriStateSystem 6
            DeathCoordinator.Died += OnDied;                             // D3-A: position / time after a death

            // Clock (P3a): the idle mode owns 'flowing'; the legacy startClockFlow only applies without clock control.
            if (controlClock)
            {
                if (Clock.CheckAvailable("NpcDirector start"))
                {
                    if (startClockFlow) Debug.Log("[Story] NpcDirector: startClockFlow is ignored while controlClock is on (idle mode decides).", this);
                    Clock.SetIdleMode(idleMode);
                }
            }
            else if (startClockFlow && GameClock.I != null)
            {
                GameClock.I.StartFlow(clockMinutesPerSecond);
            }

            ProgressService.Director = this;
            if (sleepTransition) SleepController.Attach(this);   // B2
            MainLine = MainLineCoordinator.Attach(this);          // D3-C (acts only in the formal story from Day 3)
            Social = SocialCoordinator.Attach(this);               // D3-D (Day 3+ free mode; Sandbox only with the panel switch)
            KeyWatch = KeyWatchCoordinator.Attach(this);           // U-B (she sees a key in the player's hand; free mode only)
            if (!managedFarmSession)
            {
                if (loadOnStart) LoadGame();
                ApplyDebugStart();
            }
            if (wristBand) FarmSide.Finale.WristTag.EnsureAmbient(transform, wristBandConfig);   // R2-P1 (was the B2 watch)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            StoryDebugController.Attach(this);   // P0 wrap-up: signal panel (Editor window + VR panel)
#endif
        }

        internal void RetireForEnding()
        {
            autoSave = false;
            StoryBus.Signal -= OnSignal;
            GameClock.OnHourPassed -= OnHourPassed;
            Core?.AbortAll();
            enabled = false;
        }

        internal void ResumeAfterEnding()
        {
            postEndingControl = true;
            endingB = true;   // P1: only the returned ending (B) hands Kuri back to this director
            autoRunStory = false;
            farmStoryStarted = false;
            controlClock = false;
            autoSave = false;
            Clock.ControlClock = false;
            Core.AutoRunStory = false;
            actor.SetPostEndingControl();
            SleepBlocked = false;   // Session E: nothing of the tea / chase sleep block survives into the Ending B life
            StoryBus.Signal += OnSignal;
            GameClock.OnHourPassed += OnHourPassed;
            enabled = true;
        }

        /// <summary>
        /// Session E: Ending B wakes up "the next morning" (MenuSceneFlow put the clock at 08:30 while black). The day service
        /// lost track while the director was retired (the jump may or may not have crossed 08:00 from its point of view), so
        /// the day is set explicitly to day + 1 and announced once (day_tick:&lt;n&gt; for the teammates). Call after
        /// <see cref="ResumeAfterEnding"/>.
        /// </summary>
        internal int BeginEndingBMorning()
        {
            if (Board == null) return 0;
            Days.Resync();
            int day = SleepRules.NextDay(Board);
            Board.Set(SleepRules.DayKey, day);
            ObserveDay();
            Debug.Log($"[Finale] Ending B morning: day {day} ({(GameClock.I != null ? StoryClock.Format(GameClock.I.hour) : "no clock")}).", this);
            return day;
        }

        void OnDisable()
        {
            if (uiPaused) SetPausedForUi(false);
        }

        void OnDestroy()
        {
            StoryBus.Signal -= OnSignal;
            GameClock.OnHourPassed -= OnHourPassed;
            SunshineRegistry.OnIdentityChanged -= OnIdentityChanged;
            DeathCoordinator.Died -= OnDied;
            if (Core != null)
            {
                Core.Emitted -= StorySignalLog.RaiseSystem;
                Core.TaskStarting -= OnStoryStarting;
                if (ProgressService.Director == this) ProgressService.Director = null;
                Core.Story.Abort();
                Core.Reaction.Abort();
                Core.Routine.Abort();
            }
            if (State != null) State.Emitted -= StorySignalLog.RaiseSystem;
        }

        void ApplyReward(string key, double delta)
        {
            if (NpcKeys.TryStat(key, out var stat))
            {
                State.Add(stat, (float)delta);
                State.WriteTo(Board);
            }
            else
            {
                Board.Add(key, delta);
            }
        }

        void OnSignal(string signal)
        {
            if (State == null || loading) return;
            State.OnSignal(signal, Time.timeAsDouble, actor.PlayerDistance);
            // P1: Day 1-2 only the story writes the relationship stats (KuriStateSystem 5); rewards.csv from Day 3 / free sessions.
            if (State.Phase != StatPhase.Story) Rewards.OnSignal(signal, Time.timeAsDouble);
            Core.PostSignal(signal);
        }

        // ------------------------------------------------------------------ P1: phase, identity

        bool endingB;

        /// <summary>KuriStateSystem 5: ending B free life &gt; Farm Life / Sandbox &gt; Day 3+ (mode.free) &gt; Day 1-2.</summary>
        StatPhase ComputePhase()
        {
            if (endingB) return StatPhase.EndingB;
            if (freeSession) return StatPhase.Settled;
            return StoryMode.Compute(false, Board) ? StatPhase.Free : StatPhase.Story;
        }

        void OnIdentityChanged(SunshineIdentity run)
        {
            if (State == null) return;
            State.ResetForIdentity(run.CurrentIndex, run.TeaDeaths);   // D3-A: death protection (caps), no floor
            State.WriteTo(Board);
            Debug.Log($"[Story] identity #{run.CurrentIndex} {run.CurrentName}: affection {State.Get(NpcStat.Affection):0}, trust {State.Get(NpcStat.Trust):0}, " +
                      $"control {State.Get(NpcStat.Control):0}, anxiety {State.Get(NpcStat.Anxiety):0}.", this);
        }

        // ------------------------------------------------------------------ D3-A: deaths, days, free-mode clock

        /// <summary>
        /// D3-A (D-05/06/07): after <see cref="DeathCoordinator"/> changed the identity (wrist tag, grave and death
        /// protection already done): Tea = a sleep to the next 08:30 (eyes close, WakeSpawn, she is at bed_side);
        /// Chase1 = respawn at Chase1_Checkpoint, she goes back to the kitchen (chase1:reset), clock and world unchanged;
        /// Finale = nothing here (FinaleController retries at its checkpoint). No scene reload, nothing else is reset.
        /// </summary>
        void OnDied(DeathCause cause, IdentityRecord record)
        {
            if (!isActiveAndEnabled || State == null || Board == null) return;
            switch (cause)
            {
                case DeathCause.Tea:
                {
                    Board.Set("wake.after_death", true);   // react_good_morning: she already stands by the bed
                    var sleep = GetComponent<SleepController>();
                    if (sleep == null || !sleep.SleepAfterDeath())
                        Debug.LogWarning("[Story] Tea death: no sleep transition could start (SleepController missing or busy).", this);
                    break;
                }
                case DeathCause.Chase1:
                    if (!SleepController.TeleportPlayerToPoint(Chase1CheckpointId))
                        Debug.LogWarning($"[Story] Chase1 death: StoryPoint '{Chase1CheckpointId}' not found; the player stays.", this);
                    actor.WarpToPoint(Settings.cookPoint, false, WarpReason.DeathReset);   // B/C: she waits there a moment before going out again
                    StorySignalLog.RaiseSystem(SignalChase1Reset);
                    break;
            }
            // D-07 "normal recovery": ordinary lights off is skipped (no shared light interface yet, see Handoff).
        }

        public const string Chase1CheckpointId = "Chase1_Checkpoint";
        public const string SignalChase1Reset = "chase1:reset";

        bool wasFreePhase;

        /// <summary>
        /// D3-A: observe the clock for the day service. Day 1-2 only a running sleep transition counts (story / debug
        /// jumps never add a day there); Day 3+ every 08:00 crossing counts. Called every frame and by the sleep
        /// transition right after its jump (the second call in a frame finds nothing).
        /// </summary>
        public void ObserveDay()
        {
            if (Board == null || GameClock.I == null) return;
            var sleep = GetComponent<SleepController>();
            // G: Farm Life / Sandbox (Settled) count every 08:00 like Day 3+, so the teammates' day never stalls there.
            // Session E: the Ending B Farm Life (phase EndingB) counts every 08:00 too: its clock keeps running.
            bool count = Phase == StatPhase.Free || Phase == StatPhase.Settled || Phase == StatPhase.EndingB || (sleep != null && sleep.IsSleeping);
            int day = Days.Observe(GameClock.I.hour, Board.GetInt(SleepRules.DayKey, 1), count);
            if (day > 0)
            {
                Board.Set(SleepRules.DayKey, day);
                Debug.Log($"[Story] day {day} begins ({StoryClock.Format(GameClock.I.hour)}).", this);
                Days.NoteAnnounced(day);
                StorySignalLog.RaiseSystem(DayService.SignalPrefix + day);
                daySavePending = true;
                return;
            }
            // G: the day moved without a tick (script fallback "set day", jump into a later beat, loaded save): tell the teammates once.
            int behind = Days.Announce(Board.GetInt(SleepRules.DayKey, 1));
            if (behind <= 0) return;
            Debug.Log($"[Story] day {behind} announced to the teammates (the day changed without passing 08:00 here).", this);
            StorySignalLog.RaiseSystem(DayService.SignalPrefix + behind);
            daySavePending = true;
        }

        /// <summary>D3-A (D-02): entering the Day 3+ free mode starts the shared flow (freeClockMinPerSec).</summary>
        void UpdateFreeClock()
        {
            bool free = Phase == StatPhase.Free;
            if (free == wasFreePhase) return;
            wasFreePhase = free;
            if (free && controlClock && Clock != null)
                Clock.SetIdleMode(IdleClockMode.Flow, StoryClock.FlowMinutesPerSecond);
        }

        /// <summary>External debug time follows the stage timeline on Days 1–2.</summary>
        public void DebugSetHour(float hour)
        {
            if (GameClock.I == null) { Debug.LogWarning("[Story] debug: no GameClock.", this); return; }
            Core?.SeekToTime(Board.GetInt("day",1),hour,TimeSource.Debug);
        }

        /// <summary>D3-A debug panel: real clock speed now (game min / s, 0 = stopped).</summary>
        public float ClockSpeedNow => GameClock.I != null && GameClock.I.flowing ? GameClock.I.gameMinutesPerSecond : 0f;

        DailyPlanner NewDailyPlanner() => new DailyPlanner(Routine, Settings, managedFarmSession ? CanNavigateRoutine : null)
        {
            MinutesPerSecond = () => GameClock.I != null && GameClock.I.flowing && GameClock.I.gameMinutesPerSecond > 0f
                ? GameClock.I.gameMinutesPerSecond : StoryClock.FlowMinutesPerSecond,
            ClearSky = () => Board == null || string.IsNullOrEmpty(Settings.clearSkyKey) || !Board.TryGet(Settings.clearSkyKey, out var v) || v.AsBool,
            FindTask = id => Library?.Find(id),
        };

        void OnHourPassed(int hour)
        {
            if (jumpingTime) return;   // U-E: the one hour event of a debug-panel jump: no autosave, no schedule line
            if (Planner == null) return;
            var e = Routine.Schedule.Find(hour + 0.001f);
            StoryLog.Info($"[Story] {hour:00}:00 -> {(e != null ? e.ToString() : "no slot")}");
            // Capture after the day service and wake placement have observed the same clock change.
            if (autoSave && !GameplayPaused && ProgressService.CanManualSave(SessionReady, StoryBusy, out _))
                hourSavePending = true;
        }

        // ------------------------------------------------------------------ U-E: jump to a story node (Story Debug Panel)

        bool jumpingTime;

        /// <summary>
        /// U-E: the panel's "jump to task". Besides the quests (Director.JumpToTask) the TIME comes back to what the node looked like at its
        /// start: day (blackboard 'day'), hour and clock mode (Day 1-2 Fixed, Day 3+ Flow) from <see cref="StoryNodeTime"/>. Order, as for a load:
        ///   1. stop her line, the player's caption, the find / key-watch sessions, a stargazing / anchor, every running task (locks and flow
        ///      windows go with the aborted tasks);
        ///   2. day, clock hour (one JumpTo without a blend; the one OnHourPassed it raises does not autosave) and clock mode; the day service
        ///      forgets its last hour (no 08:00 crossing is counted) and the state model sees no clock jump (no sleep simulation);
        ///   3. Director.JumpToTask (keys of the earlier tasks, the task itself);
        ///   4. everything that depends on the time judges again at once: outfit stage, daily routine, the daily music (night / day song).
        /// The sky and the lighting follow the clock every frame. Helper tasks (kuri_social.story) leave day and clock alone.
        /// Returns the summary line (null = no such task).
        /// </summary>
        public string JumpToNode(string taskId, bool prepare = true)
        {
            if (Core == null || Library == null) return null;
            var task = Library.Find(taskId);
            if (task == null) return Core.JumpToTask(taskId, prepare);   // warns, returns null

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (CheckpointLibrary.Load(taskId)) return taskId + " · 精确快照";
#endif
            var node = StoryNodeTime.Resolve(Library, task);

            // 0. from here on the story runs by the FORMAL rules, whatever session the panel was opened in (a Sandbox session has no story
            //    clock control and no auto-run: the jumped task would play alone, the clock would never flow and nothing would follow it)
            if (node.HasTime)
            {
                if (freeSession) SetFreeSession(false);
                controlClock = true;
                if (Clock != null) Clock.ControlClock = true;
                Core.AutoRunStory = autoRunStory = true;   // the next task starts by itself when this one is done (graves -> stars -> goodnight ...)
                if (node.Day >= StoryMode.FreeFromDay) routineEnabled = true;
            }

            // 1. stop what runs
            actor.StopSpeaking();
            if (KuriSubtitle.PlayerVoiceSubtitle.Exists) KuriSubtitle.PlayerVoiceSubtitle.Instance.Hide();
            Social?.Yield("story jump");
            KeyWatch?.AbortNow("story jump");
            if (FarmSide.Comfort.StargazeTwinkle.Active) StorySignalLog.RaiseSystem("stargaze:end");   // brightness back, song clock, anchor end signal
            if (PlayerAnchorController.ActiveName != null) StorySignalLog.RaiseSystem("anchor:release");
            DialogueGate.Set(false, null);
            Core.AbortAll();

            // 2. day, clock hour, clock mode
            string timeNote = node.HasTime ? ApplyNodeStart(node) : "time unchanged (helper task)";

            // 3. the jump
            string summary;
            approximateJump = true;
            try { summary = Core.JumpToTask(taskId, prepare); }
            finally { approximateJump = false; }

            // 4. time-dependent systems judge again now
            MirrorClock();
            Daily?.Reset();
            if (actor.TryGetComponent<NpcOutfit>(out var outfit)) outfit.SyncToStageNow();
            StoryBgmController.Instance?.ReevaluateAfterJump(taskId);
            if (Core.Story.IsActive && Core.Story.Task.Id == taskId) taskStart = CaptureSnapshot();
            return summary == null ? null : summary + " · " + timeNote;
        }

        string ApplyNodeStart(NodeStart node, bool exactDay = false)
        {
            int day = !exactDay && node.Day >= StoryMode.FreeFromDay ? Mathf.Max(node.Day, Board.GetInt(SleepRules.DayKey, 1)) : node.Day;   // a jump never lowers a Day 3+ day
            Board.Set(SleepRules.DayKey, day);
            StoryMode.Mirror(Board, freeSession);
            State.Phase = ComputePhase();
            State.Day = day;

            if (GameClock.I != null)
            {
                jumpingTime = true;
                try { GameClock.I.JumpTo(node.Hour, 0f); }   // no blend: the hour is there at once (it also stops a blend that was running)
                finally { jumpingTime = false; }
                if (controlClock && Clock != null)
                    Clock.SetIdleMode(node.Mode, node.Mode == IdleClockMode.Flow ? StoryClock.FlowMinutesPerSecond : (float?)null);   // also applied now unless a task freezes it
                else if (node.Mode == IdleClockMode.Flow) GameClock.I.StartFlow(StoryClock.FlowMinutesPerSecond);
                else GameClock.I.StopFlow();
            }
            Days.Resync();                // the next frame only records the hour: the jump is not an 08:00 crossing
            lastClockHour = float.NaN;    // and the state model sees no clock jump (no energy / hunger simulation of the skipped hours)
            string note = $"day {day}, {StoryClock.Format(node.Hour)} {(node.Mode == IdleClockMode.Flow ? "flow" : "fixed")} [{node.Source}: {node.Detail}]";
            Debug.Log("[Story] jump time: " + note, this);
            return note;
        }

        // ------------------------------------------------------------------ P3b: save / load

        bool loading;
        bool hourSavePending, daySavePending;
        bool approximateJump;
        public string LastSaveInfo { get; private set; } = "-";

        void FlushIdleSave()
        {
            if (!hourSavePending && !daySavePending) return;
            hourSavePending = false;
            if (!autoSave || GameplayPaused || jumpingTime || !ProgressService.CanManualSave(SessionReady, StoryBusy, out _)) return;
            if (TryGetComponent<SleepController>(out var sleep) && sleep.IsSleeping) return;
            SaveGame(daySavePending ? "day start" : "hour");
            daySavePending = false;
        }

        void OnStoryStarting(StoryTask task)
        {
            if (loading || (task.Priority != TaskPriority.Story &&
                (task.Id != DeathWakeTask || !Board.GetBool("wake.after_death") || Core.Story.IsActive))) return;
            taskStart = CaptureSnapshot();
            taskStart.currentStory = task.Id;
            if (approximateJump) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (task.Priority == TaskPriority.Story) CheckpointLibrary.Record(taskStart);
#endif
            if (!autoSave || freeSession || !SessionReady) return;
            hourSavePending = daySavePending = false;
            WriteSnapshot(taskStart, "task " + task.Id);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal string ActiveCheckpoint => taskStart?.currentStory;

        internal bool SaveDebugCheckpoint()
        {
            if (taskStart == null || !Core.Story.IsActive || Core.Story.Task.Id != taskStart.currentStory) return false;
            return CheckpointLibrary.Record(taskStart);
        }
#endif

        StorySaveData CaptureSnapshot()
        {
            var t = actor.transform;
            var data = StorySave.Capture(Core, Board, State, Rewards, Clock, true, t.position, t.eulerAngles.y,
                SunshineRegistry.Instance, Social?.Fixed, Social?.Board, Time.realtimeSinceStartupAsDouble);
            data.statsModelVersion = NpcStatsConfig.NpcStatsModelVersion;
            if (FarmSide.Finale.FinalePlayer.Exists)
            {
                data.hasPlayer = true;
                data.playerPosition = FarmSide.Finale.FinalePlayer.Feet;
                data.playerYaw = Quaternion.LookRotation(FarmSide.Finale.FinalePlayer.FlatForward).eulerAngles.y;
                float best = 0.25f * 0.25f;
                foreach (var pair in StoryPointPlacement.All)
                {
                    if (!pair.Value.Configured) continue;
                    float distance = (data.playerPosition - pair.Value.transform.position).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    data.playerPointId = pair.Key;
                }
            }
            if (actor.TryGetComponent<NpcOutfit>(out var outfit)) data.outfit = outfit.Current;
            StoryBgmController.Instance?.CaptureMusic(data);
            return data;
        }

        [ContextMenu("Save (F5)")]
        public bool SaveGame() => SaveGame("manual");

        public bool SaveGame(string reason)
        {
            if (Core == null || loading) return false;
            var snapshot = StoryBusy ? taskStart : CaptureSnapshot();
            return snapshot != null && WriteSnapshot(snapshot, reason);
        }

        bool WriteSnapshot(StorySaveData data, string reason)
        {
            bool ok = ProgressService.Store.Change(doc => doc.story = data);
            LastSaveInfo = ok
                ? $"saved {DateTime.Now:HH:mm:ss} ({reason}): {data.completed.Count} done, story '{(data.currentStory.Length > 0 ? data.currentStory : "-")}', hour {StoryClock.Format(data.hour)}"
                : "save FAILED";
            if (ok) Debug.Log($"[Story] {LastSaveInfo} -> {StorySaveFile.Path}", this);
            return ok;
        }

        /// <summary>
        /// Load the save file (F9): blackboard, NPC stats, once / cooldown history, reward records, clock hour and idle
        /// mode, NPC position. Running tasks are aborted; the saved story task starts again from its first step.
        /// </summary>
        [ContextMenu("Load (F9)")]
        public bool LoadGame()
        {
            if (Core == null) return false;
            if (!ProgressService.Store.TryRead(out var document) || document.story == null)
            {
                LastSaveInfo = "no save file";
                Debug.Log($"[Story] no save file at {StorySaveFile.Path}", this);
                return false;
            }
            return ApplySnapshot(document.story);
        }

        internal bool LoadDebugSnapshot(StorySaveData data)
        {
            SetFreeSession(false);
            Clock.ControlClock = controlClock = true;
            Core.AutoRunStory = autoRunStory = farmStoryStarted = true;
            return ApplySnapshot(data);
        }

        internal bool ApplySnapshot(StorySaveData data)
        {
            if (Core == null || data == null || (!string.IsNullOrEmpty(data.currentStory) &&
                Library.Find(data.currentStory)?.Priority != TaskPriority.Story &&
                !(data.currentStory == DeathWakeTask && Library.Find(DeathWakeTask) != null))) return false;
            loading = true;
            try
            {
                actor.StopSpeaking();
                Social?.Yield("load");
                KeyWatch?.AbortNow("load");
                if (FarmSide.Comfort.StargazeTwinkle.Active) StorySignalLog.RaiseSystem("stargaze:end");
                if (PlayerAnchorController.ActiveName != null) StorySignalLog.RaiseSystem("anchor:release");
                DialogueGate.Set(false, null);
                hourSavePending = daySavePending = false;
                Days.Resync();
                lastClockHour = float.NaN;
                StorySave.Apply(data, Core, Board, State, Rewards, Clock, snap =>
                {
                    SunshineRegistry.Restore(snap);
                    return SunshineRegistry.Instance;
                }, Social?.Fixed, Social?.Board, Time.realtimeSinceStartupAsDouble);
                Social?.RestoreBoardDay(Board.GetInt("day", 1));
                Daily.Reset();
                Days.Restore(Board.GetInt("day", 1));
                zoneTracker.Clear();
                heldTracker.Clear();   // P1-a patch: held.* is not saved; items still in hand are announced again next frame
                if (data.hasNpc) actor.WarpTo(data.npcPosition, data.npcYaw, WarpReason.SaveLoad);
                MirrorClock();
                if (data.hasPlayer)
                {
                    var point = StoryPointPlacement.ResolvePoint(data.playerPointId, true);
                    var position = point != null ? point.position : data.playerPosition;
                    if (NavMesh.SamplePosition(position, out var hit, 3f, NavMesh.AllAreas))
                    {
                        if (!FarmSide.Finale.FinalePlayer.TeleportTo(hit.position, Quaternion.Euler(0, data.playerYaw, 0) * Vector3.forward))
                            FindAnyObjectByType<DesktopTestPlayer>()?.Teleport(hit.position, data.playerYaw);
                    }
                    else Debug.LogWarning("[Story] Saved player position is outside the NavMesh.", this);
                }
                if (actor.TryGetComponent<NpcOutfit>(out var outfit)) outfit.RestoreOutfit(data.outfit);
                StoryBgmController.Instance?.RestoreMusic(data);
                State.Phase = ComputePhase();
                State.Day = Board.GetInt("day", 1);
                MainLine?.RestoreCheckpoint(data.currentStory);
                wasFreePhase = State.Phase == StatPhase.Free;
                taskStart = string.IsNullOrEmpty(data.currentStory) ? null : data;
            }
            finally
            {
                loading = false;
            }
            LastSaveInfo = $"loaded {DateTime.Now:HH:mm:ss}: saved {data.savedAt}, {data.completed.Count} done, story '{(data.currentStory.Length > 0 ? data.currentStory : "-")}'";
            Debug.Log($"[Story] {LastSaveInfo}", this);
            return true;
        }

        /// <summary>Delete the save file (Shift+F9).</summary>
        [ContextMenu("Delete Save (Shift+F9)")]
        public void DeleteSave()
        {
            bool deleted = StorySaveFile.Delete();
            LastSaveInfo = deleted ? "save deleted" : "no save to delete";
            Debug.Log($"[Story] {LastSaveInfo} ({StorySaveFile.Path})", this);
        }

        /// <summary>
        /// P1: free mode (Day 3+, Farm Life, Sandbox, ending B) -&gt; the daily routine; Day 1-2 of the formal story -&gt; none
        /// (the story drives her); stand-alone test scenes outside free mode keep the legacy schedule.csv planner.
        /// </summary>
        StoryTask ChooseRoutine()
        {
            if (!routineEnabled) { RoutineMode = "off"; return null; }
            if (Time.time < routineHoldUntil) return null;
            if (postEndingControl || StoryMode.Compute(freeSession, Board))
            {
                RoutineMode = "daily";
                return Daily.Choose(CurrentHour, State.WantsSleep, State.Get(NpcStat.Hunger), State.Get(NpcStat.Affection));
            }
            if (managedFarmSession) { RoutineMode = "off (Day 1-2)"; return null; }
            RoutineMode = "schedule";
            return Planner.Choose(CurrentHour, State.Get(NpcStat.Energy), State.Get(NpcStat.Hunger));
        }

        void RoutineTaskFinished(StoryTask task)
        {
            Planner.OnTaskFinished(task);
            Daily.OnTaskFinished(task);
        }

        public float CurrentHour => GameClock.I != null ? GameClock.I.hour : 12f;

        // ------------------------------------------------------------------ P3a: debug start

        void ApplyDebugStart()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var o = debugStart;
            if (o == null || !o.enabled || managedFarmSession) return;
            routineEnabled = false;   // Debug-lite: a debug session starts without the daily routine (panel toggle "Routine")
            var summary = new List<string>();

            if (o.startHour >= 0f)
            {
                if (GameClock.I != null)
                {
                    float h = Mathf.Repeat(o.startHour, 24f);
                    GameClock.I.JumpTo(h, 0f);
                    MirrorClock();
                    summary.Add("hour " + StoryClock.Format(h));
                }
                else summary.Add("hour skipped (no GameClock)");
            }

            if (o.idleMode != IdleModeOverride.NoChange)
            {
                Clock.SetIdleMode(o.idleMode == IdleModeOverride.Flow ? IdleClockMode.Flow : IdleClockMode.Fixed);
                summary.Add("idle " + o.idleMode.ToString().ToLowerInvariant());
            }

            foreach (var raw in SplitLines(o.blackboard))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) { Debug.LogWarning($"[Story] debugStart: '{raw}' is not key=value.", this); continue; }
                string key = raw.Substring(0, eq).Trim();
                var value = ParseValue(raw.Substring(eq + 1).Trim());
                Board.Set(key, value);
                summary.Add(key + "=" + Board.Get(key).ToLiteral());
            }
            State.WriteTo(Board);

            var done = new List<string>();
            foreach (var id in SplitLines(o.completedOnce))
            {
                if (!Core.MarkCompleted(id)) Debug.LogWarning($"[Story] debugStart: no task '{id}' (marked anyway).", this);
                done.Add(id);
            }
            if (done.Count > 0) summary.Add("done: " + string.Join(",", done));

            if (!string.IsNullOrWhiteSpace(o.startTask))
            {
                if (Core.StartTaskById(o.startTask.Trim())) summary.Add("start " + o.startTask.Trim());
            }

            Debug.Log("[Story] debugStart: " + (summary.Count > 0 ? string.Join(" · ", summary) : "(nothing set)"), this);
#endif
        }

        static IEnumerable<string> SplitLines(string text)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            foreach (var l in text.Replace("\r", "").Split('\n'))
            {
                string t = l.Trim();
                if (t.Length > 0 && !t.StartsWith("#", StringComparison.Ordinal)) yield return t;
            }
        }

        static StoryValue ParseValue(string text)
        {
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"') return StoryValue.From(text.Substring(1, text.Length - 2));
            return StoryValue.TryParseLiteral(text, out var v) ? v : StoryValue.From(text);
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            if (Core == null) return;
            if (GameplayPaused) return;
            if (restoreFlowAfterFade)
            {
                restoreFlowAfterFade = false;
                Clock.ApplyIdle();
            }
            float dt = Time.deltaTime;

            var input = new NpcStateInput
            {
                Now = Time.timeAsDouble,
                IsNight = GameClock.I != null && Settings.IsNight(GameClock.I.hour),
                IsMoving = actor.motor != null && actor.motor.IsMoving,
                IsSpeaking = actor.IsSpeakingNow,
                Activity = actor.CurrentActivity,
                ActivityEnergyPerHour = float.NaN,
                InStoryTask = Core.Story.IsActive && !actor.IsOffstage,   // P1-b: away = not together
                Hour = float.NaN,
            };
            if (input.Activity != null && Routine.Activities.TryGet(input.Activity, out var def))
            {
                input.ActivityEnergyPerHour = def.EnergyPerHour;
                input.ActivityHungerRate = def.HungerRate;
                input.ActivityResetsHunger = def.HungerReset;
            }
            ReadClock(dt, ref input);
            Chase?.Tick(dt);   // D3-B: speed meters (F1)
            if (FindPlayer())
            {
                input.HasPlayer = true;
                input.PlayerPosition = playerHead.position;
                input.PlayerDistance = actor.PlayerDistance;
                // P1-b: hidden (offstage) = sees nothing and is not seen.
                SeesPlayerRaw = input.Activity != "sleep" && !actor.IsOffstage && CanSeePlayer();
                input.SeesPlayer = SeesPlayerRaw;
                PlayerSeesNpc = !actor.IsOffstage && PlayerLooksAtNpc();
                input.PlayerSeesNpc = PlayerSeesNpc;
            }
            else
            {
                SeesPlayerRaw = false;
                PlayerSeesNpc = false;
            }

            State.Phase = ComputePhase();
            ObserveDay();        // D3-A: 08:00 crossings -> day + day_tick
            State.Phase = ComputePhase();
            UpdateFreeClock();   // D3-A: Day 3+ flows at freeClockMinPerSec
            State.Day = Board.GetInt("day", 0);
            TrackZones();       // P1-a patch: StoryZones -> enter:/exit:, player.in.*
            TrackHeldItems();   // P1-a patch: XR selection -> held.*, item_pickup / item_drop
            State.Tick(dt, input);
            State.WriteTo(Board);
            MirrorClock();
            Board.SetSystem(NpcKeys.Activity, StoryValue.From(actor.CurrentActivity ?? ""));

            // Effects of the state on the body.
            float talk = State.TalkDistance;
            actor.defaultApproachDistance = talk;
            actor.approachFrontal = State.TalkFrontal;
            if (actor.follow != null) actor.follow.talkDistance = talk;
            actor.Humming = State.Humming;
            bool speaking = actor.IsSpeakingNow || (actor.linePlayer != null && actor.linePlayer.IsPlaying);
            Face.Tick(State, speaking, Time.time);

            if (Settings.dialoguePacing != null) DialoguePacing.Current = Settings.dialoguePacing;   // H: live Inspector edits
            Core.Bedtime.DrowsySeconds = Settings.bedtimeDrowsySeconds;   // R2-P1: tunable in NpcStatsConfig > Bedtime
            Core.Bedtime.SleepSeconds = Settings.bedtimeSleepSeconds;
            Core.AutoRunStory = autoRunStory && (!managedFarmSession || farmStoryStarted);
            Core.AutoRunReactions = autoRunReactions;
            FlushIdleSave();
            Core.Tick();   // also ticks the StoryClock (time=frozen)
            TraceRoutineGate();
        }

        string lastRoutineGate;

        /// <summary>
        /// S-D diagnosis (editor / development builds): in free mode (Day 3+, Farm Life, Ending B life) one line whenever the reason
        /// why she is (not) in her daily routine changes: who holds the body, a held / parked provider, nothing to do, or the activity.
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void TraceRoutineGate()
        {
            if (Core == null) return;
            bool free = postEndingControl || StoryMode.Compute(freeSession, Board);
            var story = Core.Story.IsActive ? Core.Story.Task : null;
            var reaction = Core.Reaction.IsActive ? Core.Reaction.Task : null;
            string why = RoutineGate.Why(free, routineEnabled, Core.RoutineProvider != null, Core.RoutineProviderParked,
                                         Mathf.Max(0f, routineHoldUntil - Time.time), story?.Id, Core.Story.WaitReason,
                                         reaction?.Id, Core.Reaction.WaitReason, Core.Chase.IsActive,
                                         Daily != null ? Daily.Reason : null, Core.Routine.IsActive ? Core.Routine.Task.Id : null);
            if (why == lastRoutineGate) return;
            lastRoutineGate = why;
            Debug.Log($"[Routine] day {Board.GetInt(SleepRules.DayKey, 1)} {StoryClock.Format(CurrentHour)} ({RoutineMode}): {why}", this);
        }

        /// <summary>P1: game hours since the last frame; a jump (faster than the flow) is simulated with the sleep rules.</summary>
        void ReadClock(float dt, ref NpcStateInput input)
        {
            var clock = GameClock.I;
            if (clock == null) { lastClockHour = float.NaN; return; }
            float hour = clock.hour;
            input.Hour = hour;
            if (!float.IsNaN(lastClockHour))
            {
                float passed = Mathf.Repeat(hour - lastClockHour, 24f);
                if (passed > 23.9f) passed = 0f;   // float noise just below the previous value (the clock only moves forward)
                float expected = clock.flowing ? clock.gameMinutesPerSecond / 60f * dt : 0f;
                input.GameHours = passed;
                input.ClockJumped = passed > expected * 1.5f + 0.005f;
            }
            lastClockHour = hour;
        }

        void MirrorClock()
        {
            float h = CurrentHour;
            Board.SetSystem(NpcKeys.Hour, StoryValue.From(Math.Round(h, 2)));
            Board.SetSystem(NpcKeys.IsNight, StoryValue.From(GameClock.I != null && Settings.IsNight(h)));
        }

        // ------------------------------------------------------------------ P1-a patch: story zones, held items

        readonly ZoneTracker zoneTracker = new ZoneTracker();
        readonly List<KeyValuePair<string, bool>> zoneSamples = new List<KeyValuePair<string, bool>>();
        readonly List<KeyValuePair<string, bool>> zoneChanges = new List<KeyValuePair<string, bool>>();

        /// <summary>
        /// Head camera position inside each StoryZone (3D), debounced (NpcStatsConfig.zoneHysteresis, 0.3 s). Accepted
        /// changes go into the state model (player.in.*) and out as enter:/exit:&lt;zoneId&gt; (when the zone raises them).
        /// </summary>
        void TrackZones(bool immediate = false)
        {
            zoneSamples.Clear();
            zoneChanges.Clear();
            bool hasHead = playerHead != null;
            Vector3 head = hasHead ? playerHead.position : default;
            foreach (var zone in StoryZone.Active)
            {
                if (zone == null || string.IsNullOrWhiteSpace(zone.ZoneId)) continue;
                zoneSamples.Add(new KeyValuePair<string, bool>(zone.ZoneId.Trim(), hasHead && zone.Contains(head)));
            }
            zoneTracker.Hysteresis = immediate ? 0f : Mathf.Max(0f, Settings.zoneHysteresis);
            zoneTracker.Step(zoneSamples, Time.timeAsDouble, zoneChanges);
            foreach (var change in zoneChanges)
            {
                State.SetPlayerZone(change.Key, change.Value);
                var def = StoryZoneCatalog.Find(change.Key);
                bool raise = def == null || (change.Value ? def.raiseEnter : def.raiseExit);
                string signal = (change.Value ? "enter:" : "exit:") + change.Key;
                if (raise) StorySignalLog.RaiseSystem(signal);
                else StoryLog.Info($"[Story] zone {signal} (signal switched off on the StoryZone).");
            }
        }

        readonly HeldItemTracker heldTracker = new HeldItemTracker();
        readonly List<string> heldNow = new List<string>();
        readonly List<string> heldSignals = new List<string>();
        readonly List<XRBaseInteractor> interactors = new List<XRBaseInteractor>();
        float nextInteractorScan;

        /// <summary>
        /// What the player's hands hold: every XR interactor under the player's XR Origin (sockets excluded), its selected
        /// objects identified with ItemCatalog. Changes are raised as item_pickup:&lt;id&gt; / item_drop:&lt;id&gt; (source
        /// System) unless held.&lt;id&gt; already says so (a teammate's interaction sent it).
        /// </summary>
        void TrackHeldItems()
        {
            if (!trackHeldItems) return;
            heldNow.Clear();
            heldSignals.Clear();
            if (Time.unscaledTime >= nextInteractorScan)
            {
                nextInteractorScan = Time.unscaledTime + 2f;
                ScanInteractors();
            }
            var catalog = ItemCatalog.Active;
            foreach (var interactor in interactors)
            {
                if (interactor == null || !interactor.isActiveAndEnabled || !interactor.hasSelection) continue;
                foreach (var selected in interactor.interactablesSelected)
                {
                    var component = selected as Component;
                    if (component == null) continue;
                    var entry = catalog.Identify(component.gameObject);
                    if (entry != null && !string.IsNullOrEmpty(entry.id) && !heldNow.Contains(entry.id)) heldNow.Add(entry.id);
                }
            }
            heldTracker.Step(heldNow, BoardHeld, heldSignals);
            foreach (var signal in heldSignals) StorySignalLog.RaiseSystem(signal);
        }

        bool? BoardHeld(string itemId)
        {
            string key = SignalMemory.HeldKey(itemId);
            return key != null && Board.TryGet(key, out var v) ? v.AsBool : (bool?)null;
        }

        void ScanInteractors()
        {
            interactors.Clear();
            if (playerHead == null) return;
            var origin = playerHead.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
            var root = origin != null ? origin.transform : playerHead.root;
            foreach (var interactor in root.GetComponentsInChildren<XRBaseInteractor>(true))
                if (!(interactor is XRSocketInteractor)) interactors.Add(interactor);
        }

        // ------------------------------------------------------------------ vision

        bool FindPlayer()
        {
            if (playerHead != null) return true;
            var cam = Camera.main;
            if (cam == null) return false;
            playerHead = cam.transform;
            playerRig = playerHead.GetComponentInParent<CharacterController>();
            EnsureGazeProbe(cam);
            return true;
        }

        /// <summary>B1 patch: the look-up probe lives on the XR main camera (created once; it raises player:look_up).</summary>
        void EnsureGazeProbe(Camera cam)
        {
            if (cam.TryGetComponent<PlayerGazeProbe>(out var probe)) probe.Configure(Settings);
            else cam.gameObject.AddComponent<PlayerGazeProbe>().Configure(Settings);
        }

        /// <summary>Head position of the NPC (humanoid head bone if available).</summary>
        Vector3 EyePosition()
        {
            var anim = actor.motor != null ? actor.motor.animator : null;
            if (anim != null && anim.isHuman)
            {
                var head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) return head.position + Vector3.up * 0.08f;
            }
            return actor.transform.position + Vector3.up * 1.5f;
        }

        /// <summary>
        /// Vision cone: within visionRange, inside visionAngle around her body forward (head / eyes cover the rest),
        /// and nothing (non-trigger) between her eyes and the player's head except her own and the player's colliders.
        /// </summary>
        bool CanSeePlayer() => CanSeePlayer(Settings.visionRange, Settings.visionAngle);

        /// <summary>D3-B: the same cone + ray with another range / full angle (the chase uses 25 m / 130 deg).</summary>
        internal bool CanSeePlayer(float range, float angle)
        {
            if (!FindPlayer()) return false;
            Vector3 eye = EyePosition();
            Vector3 to = playerHead.position - eye;
            float dist = to.magnitude;
            if (dist > range || dist < 1e-3f) return dist < 1e-3f;

            Vector3 flat = new Vector3(to.x, 0f, to.z);
            Vector3 fwd = actor.transform.forward;
            fwd.y = 0f;
            if (flat.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, flat) > angle * 0.5f) return false;
            return RayClear(eye, to, dist);
        }

        /// <summary>D3-B (catch): nothing between her eyes and the player's head (no cone).</summary>
        internal bool LineToPlayerClear()
        {
            if (!FindPlayer()) return false;
            Vector3 eye = EyePosition();
            Vector3 to = playerHead.position - eye;
            float dist = to.magnitude;
            return dist < 1e-3f || RayClear(eye, to, dist);
        }

        bool RayClear(Vector3 eye, Vector3 to, float dist)
        {
            Transform playerRoot = playerRig != null ? playerRig.transform : playerHead.root;
            int n = Physics.RaycastNonAlloc(eye, to / dist, hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = hits[i].collider.transform;
                if (t.IsChildOf(actor.transform) || t.IsChildOf(playerRoot)) continue;
                if (hits[i].distance < dist - 0.15f) return false;
            }
            return true;
        }

        /// <summary>D3-B: the player's head camera (null until found).</summary>
        internal Transform PlayerHead => FindPlayer() ? playerHead : null;
        internal CharacterController PlayerRig => FindPlayer() ? playerRig : null;
        /// <summary>D3-B: debounced "player inside zone id" (the same tracker as player.in.*).</summary>
        internal bool ZoneInside(string id) => zoneTracker.IsInside(id);

        /// <summary>P1: her head is within the player's view cone (playerViewAngle). The line of sight is CanSeePlayer's.</summary>
        bool PlayerLooksAtNpc()
        {
            Vector3 to = EyePosition() - playerHead.position;
            if (to.sqrMagnitude < 1e-4f) return true;
            return Vector3.Angle(playerHead.forward, to) <= Settings.playerViewAngle * 0.5f;
        }

        // ------------------------------------------------------------------ debug API (overlay / context menu)

        bool CheckPlaying()
        {
            if (Application.isPlaying && Core != null) return true;
            Debug.LogWarning("[Story] Enter Play mode first.", this);
            return false;
        }

        [ContextMenu("Start Task")]
        public void StartTaskFromField()
        {
            if (CheckPlaying()) Core.StartTaskById(startTask);
        }

        [ContextMenu("Skip Step")]
        public void SkipStep()
        {
            if (CheckPlaying()) Core.SkipStep();
        }

        [ContextMenu("Restart Task")]
        public void RestartTask()
        {
            if (CheckPlaying()) Core.RestartCurrent();
        }

        [ContextMenu("Next Story Task")]
        public void NextTask()
        {
            if (CheckPlaying()) Core.NextStoryTask();
        }

        [ContextMenu("Jump To Next Slot")]
        public void JumpToNextSlot()
        {
            if (!CheckPlaying() || GameClock.I == null) return;
            float target = Routine.Schedule.NextBoundary(CurrentHour);
            Debug.Log($"[Story] clock jump {CurrentHour:0.00} -> {target:0.00}", this);
            Core.SeekToTime(Board.GetInt("day",1), Mathf.Repeat(target + 0.01f,24f),TimeSource.Debug);
        }

        [ContextMenu("Dump Blackboard")]
        public void DumpBlackboard()
        {
            if (!CheckPlaying()) return;
            var sb = new StringBuilder("[Story] blackboard:\n");
            foreach (var kv in Board.Snapshot()) sb.Append("  ").Append(kv.Key).Append(" = ").Append(kv.Value.ToLiteral()).Append('\n');
            Debug.Log(sb.ToString(), this);
        }

        /// <summary>
        /// P3a (F10, Editor only): read every .story, lines.csv, schedule / routes / activities / rewards.csv from disk,
        /// rebuild the task library and the routine, abort running tasks and let the director choose again.
        /// Blackboard, NPC state, once / cooldown history and reward once-records are kept.
        /// On a parse error the old content stays.
        /// </summary>
        [ContextMenu("Hot Reload (F10)")]
        public bool HotReload()
        {
#if UNITY_EDITOR
            if (!CheckPlaying()) return false;
            var content = BuildContent(true);
            if (content.ParseErrors > 0)
            {
                foreach (var e in content.Issues)
                    if (e.IsError) Debug.LogError("[Story] " + e, this);
                Debug.LogError($"[Story] F10 hot reload failed: {content.ParseErrors} parse error(s); the old scripts stay loaded.", this);
                return false;
            }

            Library = content.Library;
            Routine = content.Routine;
            Planner = new RoutinePlanner(Routine, Settings, managedFarmSession ? CanNavigateRoutine : null);
            Daily = NewDailyPlanner();
            Library.ApplyDefaults(Board);
            Rewards.Table = content.Rewards;
            actor.StopSpeaking();
            actor.Lines = Library.Lines;
            actor.Activities = Routine.Activities;
            issues = content.Issues;

            Core.RoutineProvider = ChooseRoutine;
            Core.RoutineFinished = RoutineTaskFinished;
            Core.Reload(Library);
            LogIssues("F10 hot reload");
            return true;
#else
            Debug.LogWarning("[Story] Hot reload (F10) only works in the Editor.", this);
            return false;
#endif
        }

        /// <summary>
        /// P3a (F11): satisfy what the body owner waits for — wait_signal (or any ISignalWait): raise a matching signal
        /// ('*' -&gt; test); wait_player: put the DesktopTestPlayer 1.5 m in front of her; wait_hour: JumpTo that hour.
        /// </summary>
        [ContextMenu("Satisfy Current Wait (F11)")]
        public void SatisfyCurrentWait()
        {
            if (!CheckPlaying()) return;
            var runner = Core.ActiveRunner;
            var step = runner != null && runner.IsActive ? runner.CurrentStep : null;
            switch (step)
            {
                case Steps.ISignalWait wait:
                {
                    string signal = SignalPattern.Example(wait.WaitPattern);
                    Debug.Log($"[Story] F11: raising '{signal}' for {step.Location} ({wait.WaitPattern})", this);
                    StoryBus.Raise(signal);
                    break;
                }
                case Steps.WaitPlayerStep waitPlayer:
                    TeleportPlayer(waitPlayer.Distance >= 1.5f ? 1.5f : Mathf.Max(0.3f, waitPlayer.Distance * 0.8f));
                    break;
                case Steps.LeadStep lead:
                    // P0: bring the player within near= (require= still has to hold; use the signal keys for that).
                    TeleportPlayer(Mathf.Min(1.5f, lead.Near * 0.8f));
                    break;
                case Steps.WaitUntilStep waitUntil:
                    Debug.Log($"[Story] F11: wait_until {waitUntil.Condition} cannot be satisfied automatically; raise the signals it reads (seen.* / held.*) or set the keys.", this);
                    break;
                case Steps.WaitHourStep waitHour:
                    if (GameClock.I == null) { Debug.LogWarning("[Story] F11: no GameClock.", this); break; }
                    Debug.Log($"[Story] F11: clock jump to {StoryClock.Format(waitHour.Hour)}", this);
                    GameClock.I.JumpTo(waitHour.Hour, 1f);
                    break;
                default:
                    Debug.Log("[Story] F11: the active layer is not waiting for a signal, the player or an hour" +
                              (step != null ? $" ({step.Location} {step.Source})." : "."), this);
                    break;
            }
        }

        void TeleportPlayer(float distance)
        {
            var player = FindAnyObjectByType<DesktopTestPlayer>();
            if (player == null)
            {
                Debug.LogWarning("[Story] F11: no DesktopTestPlayer in the scene; teleport only works in test scenes.", this);
                return;
            }
            Vector3 fwd = actor.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 pos = actor.transform.position + fwd * distance;
            player.Teleport(pos, Quaternion.LookRotation(-fwd, Vector3.up).eulerAngles.y);
            Debug.Log($"[Story] F11: player moved {distance:0.0} m in front of {actor.name}.", this);
        }

        /// <summary>Debug: change a stat by delta (the one-way stats may go down here).</summary>
        public void AdjustStat(NpcStat stat, float delta)
        {
            if (State == null) return;
            State.Set(stat, State.Get(stat) + delta, true);
            State.WriteTo(Board);
            Debug.Log($"[Story] debug: {NpcKeys.Key(stat)} = {State.Get(stat):0.#}", this);
        }

        /// <summary>P1 debug (Story Signal Panel sliders): set a stat directly (forced: ignores the one-way rule).</summary>
        public void SetStat(NpcStat stat, float value)
        {
            if (State == null) return;
            State.Set(stat, value, true);
            State.WriteTo(Board);
        }

        /// <summary>
        /// D3-A debug: a death through the single entry <see cref="DeathCoordinator.Die"/> (dedupe, identity / grave /
        /// wrist tag, death protection, then Tea sleep / Chase1 respawn). A second click within 1 s is ignored.
        /// </summary>
        public void SimulateDeath(DeathCause cause)
        {
            var record = DeathCoordinator.Die(cause);
            Debug.Log(record != null
                ? $"[Story] debug: simulated death {record.Value} -> #{SunshineRegistry.CurrentIndex} {SunshineRegistry.CurrentName}"
                : $"[Story] debug: simulated {cause} death ignored (same death within the dedupe window)", this);
        }

        /// <summary>D3-B debug (Story Signal Panel): start the chase core now (from the player's current position).</summary>
        public void StartChase(DeathCause cause)
        {
            if (!CheckPlaying()) return;
            if (Core.Chase.Start(cause, ChaseTask.FromSeen)) Debug.Log($"[Story] debug: chase started (cause {cause}).", this);
        }

        /// <summary>D3-B debug: stop the chase now (chase:end).</summary>
        public void StopChase()
        {
            if (!CheckPlaying()) return;
            if (!Core.Chase.IsActive) { Debug.Log("[Story] debug: no chase running.", this); return; }
            Core.Chase.Stop("debug panel");
        }

#if UNITY_EDITOR
        /// <summary>D3-B: last-seen position (red), current target (cyan), her path (green).</summary>
        void OnDrawGizmos()
        {
            if (!Application.isPlaying || Core == null || !Core.Chase.IsActive) return;
            var chase = Core.Chase;
            Gizmos.color = Color.red;
            if (chase.HasLastSeen) Gizmos.DrawWireSphere(chase.LastSeenPos + Vector3.up * 0.1f, 0.35f);
            if (actor == null) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(actor.transform.position + Vector3.up * 0.2f, chase.TargetPosition + Vector3.up * 0.2f);
            var agent = actor.motor != null ? actor.motor.Agent : null;
            if (agent == null || !agent.hasPath) return;
            Gizmos.color = Color.green;
            var corners = agent.path.corners;
            Vector3 prev = actor.transform.position;
            foreach (var c in corners) { Gizmos.DrawLine(prev + Vector3.up * 0.15f, c + Vector3.up * 0.15f); prev = c; }
        }
#endif

        /// <summary>Debug: flag override cycle none -> forced true -> forced false -> none.</summary>
        public void CycleFlagOverride(NpcFlag flag)
        {
            if (State == null) return;
            bool? o = State.GetOverride(flag);
            bool? next = o == null ? true : o == true ? (bool?)false : null;
            State.SetOverride(flag, next);
            State.WriteTo(Board);
            Debug.Log($"[Story] debug: {NpcKeys.Key(flag)} override = {(next == null ? "off" : next.Value.ToString())}", this);
        }

        /// <summary>Real seconds left in the current schedule slot at the current clock speed (NaN if unknown).</summary>
        public float SlotSecondsLeft
        {
            get
            {
                var clock = GameClock.I;
                var e = Planner?.CurrentEntry;
                if (clock == null || e == null || !clock.flowing || clock.gameMinutesPerSecond <= 0f) return float.NaN;
                return e.HoursLeft(clock.hour) * 60f / clock.gameMinutesPerSecond;
            }
        }
    }
}
