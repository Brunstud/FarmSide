using System;
using System.Collections.Generic;
using DeskSide.Avatar;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P2 scene entry point (replaces StoryRunner): three-layer director (Story &gt; Reaction &gt; Routine) plus the
    /// NPC state model (8 stats, 8 flags) and the daily routine (schedule.csv / routes.csv / activities.csv).
    ///
    /// Each frame: read the scene (player, vision, clock, activity) -> NpcStateModel.Tick -> mirror into the
    /// blackboard (read-only keys) -> apply effects (talk distance, face, humming) -> Director.Tick.
    /// Signals: GameEvents -> StoryBus -> state model + director; emits (scripts, state) -> GameEvents.
    /// Right-click the component header for debug actions.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class NpcDirector : MonoBehaviour
    {
        [Header("Content")]
        public NpcActor actor;
        [Tooltip(".story files: story / reaction tasks (routine tasks come from the schedule).")]
        public TextAsset[] scripts;
        public TextAsset lines;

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

        [Header("Clock (test scenes)")]
        [Tooltip("On Start, make GameClock flow at clockMinutesPerSecond (1 = one game hour per real minute).")]
        public bool startClockFlow;
        public float clockMinutesPerSecond = 1f;

        [Header("Debug")]
        public string startTask = "test_p2_morning";

        public Blackboard Board { get; private set; }
        public StoryLibrary Library { get; private set; }
        public Director Core { get; private set; }
        public NpcStateModel State { get; private set; }
        public RoutineData Routine { get; private set; }
        public RoutinePlanner Planner { get; private set; }
        public NpcFaceDriver Face { get; private set; }
        public NpcStatsSettings Settings { get; private set; }
        public IReadOnlyList<StoryError> Issues => issues;
        /// <summary>Last vision result (before overrides).</summary>
        public bool SeesPlayerRaw { get; private set; }

        List<StoryError> issues = new List<StoryError>();
        readonly RaycastHit[] hits = new RaycastHit[16];
        Transform playerHead;
        CharacterController playerRig;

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

            // Scripts and lines
            Library = new StoryLibrary();
            if (lines != null) Library.LoadLines(lines.text, lines.name + ".csv");
            if (scripts != null)
                foreach (var s in scripts)
                    if (s != null) Library.AddScript(s.name + ".story", s.text);

            // Routine tables
            var routineIssues = new List<StoryError>();
            Routine = new RoutineData();
            if (schedule != null) Routine.Schedule = Schedule.Parse(schedule.text, schedule.name + ".csv", routineIssues);
            if (routes != null) Routine.Routes = RouteTable.Parse(routes.text, routes.name + ".csv", routineIssues);
            if (activities != null) Routine.Activities = ActivityTable.Parse(activities.text, activities.name + ".csv", routineIssues);
            Planner = new RoutinePlanner(Routine, Settings);

            // State + blackboard
            State = new NpcStateModel(Settings, Environment.TickCount);
            Board = new Blackboard();
            Library.ApplyDefaults(Board);
            Board.WriteInterceptor = (key, value) => State.HandleScriptWrite(key, value, Board);
            State.WriteTo(Board);
            MirrorClock();
            Steps.NudgeWaitStep.ImpatienceThreshold = Settings.impatientAbove;

            // Validation
            ICollection<string> points = NPCPoint.All.Count > 0 ? NPCPoint.All.Keys : null;
            issues = StoryValidator.Validate(Library, points, p => Resources.Load<AudioClip>(p) != null, externalKeys);
            issues.AddRange(routineIssues);
            Routine.Validate(points, issues, Settings.sleepPoint);
            int errors = StoryValidator.CountErrors(issues);
            foreach (var e in issues)
            {
                if (e.IsError) Debug.LogError("[Story] " + e, this);
                else Debug.LogWarning("[Story] " + e, this);
            }
            Debug.Log($"[Story] director: {Library.Tasks.Count} task(s), {Library.Lines.Count} line(s), " +
                      $"{Routine.Schedule.Entries.Count} schedule slot(s); {errors} error(s), {issues.Count - errors} warning(s).", this);

            // Body + director
            actor.Lines = Library.Lines;
            actor.Activities = Routine.Activities;
            Face = new NpcFaceDriver(actor.GetComponent<ExpressionController>(), Settings);

            Core = new Director(Library, Board, actor)
            {
                PauseGrace = pauseGrace,
                RoutineProvider = ChooseRoutine,
                RoutineFinished = Planner.OnTaskFinished,
            };
            Core.UnreachableTimeout = unreachableTimeout;
            Core.Emitted += StoryBus.Raise;
            State.Emitted += StoryBus.Raise;

            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
            GameClock.OnHourPassed += OnHourPassed;

            var clock = GameClock.I;
            if (startClockFlow && clock != null) clock.StartFlow(clockMinutesPerSecond);
        }

        void OnDestroy()
        {
            StoryBus.Signal -= OnSignal;
            GameClock.OnHourPassed -= OnHourPassed;
            if (Core != null)
            {
                Core.Emitted -= StoryBus.Raise;
                Core.Story.Abort();
                Core.Reaction.Abort();
                Core.Routine.Abort();
            }
            if (State != null) State.Emitted -= StoryBus.Raise;
        }

        void OnSignal(string signal)
        {
            if (State == null) return;
            State.OnSignal(signal, Time.timeAsDouble, actor.PlayerDistance);
            Core.PostSignal(signal);
        }

        void OnHourPassed(int hour)
        {
            if (Planner == null) return;
            var e = Routine.Schedule.Find(hour + 0.001f);
            StoryLog.Info($"[Story] {hour:00}:00 -> {(e != null ? e.ToString() : "no slot")}");
        }

        StoryTask ChooseRoutine()
        {
            if (!routineEnabled) return null;
            return Planner.Choose(CurrentHour, State.Get(NpcStat.Energy), State.Get(NpcStat.Hunger));
        }

        public float CurrentHour => GameClock.I != null ? GameClock.I.hour : 12f;

        // ------------------------------------------------------------------ frame

        void Update()
        {
            if (Core == null) return;
            float dt = Time.deltaTime;

            var input = new NpcStateInput
            {
                Now = Time.timeAsDouble,
                IsNight = GameClock.I != null && Settings.IsNight(GameClock.I.hour),
                IsMoving = actor.motor != null && actor.motor.IsMoving,
                IsSpeaking = actor.IsSpeakingNow,
                Activity = actor.CurrentActivity,
                ActivityEnergyRate = float.NaN,
            };
            if (input.Activity != null && Routine.Activities.TryGet(input.Activity, out var def))
            {
                input.ActivityEnergyRate = def.EnergyRate;
                input.ActivityHungerRate = def.HungerRate;
                input.ActivityResetsHunger = def.HungerReset;
            }
            if (FindPlayer())
            {
                input.HasPlayer = true;
                input.PlayerPosition = playerHead.position;
                input.PlayerDistance = actor.PlayerDistance;
                SeesPlayerRaw = input.Activity != "sleep" && CanSeePlayer();
                input.SeesPlayer = SeesPlayerRaw;
            }
            else
            {
                SeesPlayerRaw = false;
            }

            State.Tick(dt, input);
            State.WriteTo(Board);
            MirrorClock();
            Board.SetSystem(NpcKeys.Activity, StoryValue.From(actor.CurrentActivity ?? ""));

            // Effects of the state on the body.
            float talk = State.TalkDistance;
            actor.defaultApproachDistance = talk;
            if (actor.follow != null) actor.follow.talkDistance = talk;
            actor.Humming = State.Humming;
            bool speaking = actor.IsSpeakingNow || (actor.linePlayer != null && actor.linePlayer.IsPlaying);
            Face.Tick(State, speaking, Time.time);

            Core.AutoRunStory = autoRunStory;
            Core.AutoRunReactions = autoRunReactions;
            Core.Tick();
        }

        void MirrorClock()
        {
            float h = CurrentHour;
            Board.SetSystem(NpcKeys.Hour, StoryValue.From(Math.Round(h, 2)));
            Board.SetSystem(NpcKeys.IsNight, StoryValue.From(GameClock.I != null && Settings.IsNight(h)));
        }

        // ------------------------------------------------------------------ vision

        bool FindPlayer()
        {
            if (playerHead != null) return true;
            var cam = Camera.main;
            if (cam == null) return false;
            playerHead = cam.transform;
            playerRig = playerHead.GetComponentInParent<CharacterController>();
            return true;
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
        bool CanSeePlayer()
        {
            Vector3 eye = EyePosition();
            Vector3 to = playerHead.position - eye;
            float dist = to.magnitude;
            if (dist > Settings.visionRange || dist < 1e-3f) return dist < 1e-3f;

            Vector3 flat = new Vector3(to.x, 0f, to.z);
            Vector3 fwd = actor.transform.forward;
            fwd.y = 0f;
            if (flat.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, flat) > Settings.visionAngle * 0.5f) return false;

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
            GameClock.I.JumpTo(target + 0.01f, 1f);
        }

        [ContextMenu("Dump Blackboard")]
        public void DumpBlackboard()
        {
            if (!CheckPlaying()) return;
            var sb = new System.Text.StringBuilder("[Story] blackboard:\n");
            foreach (var kv in Board.Snapshot()) sb.Append("  ").Append(kv.Key).Append(" = ").Append(kv.Value.ToLiteral()).Append('\n');
            Debug.Log(sb.ToString(), this);
        }

        /// <summary>Debug: change a stat by delta (mask_crack may go down here).</summary>
        public void AdjustStat(NpcStat stat, float delta)
        {
            if (State == null) return;
            State.Set(stat, State.Get(stat) + delta, true);
            State.WriteTo(Board);
            Debug.Log($"[Story] debug: {NpcKeys.Key(stat)} = {State.Get(stat):0.#}", this);
        }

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
