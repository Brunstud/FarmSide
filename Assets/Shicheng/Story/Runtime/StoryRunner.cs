using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Scene entry point of the story system (P1: one NPC, one task queue).
    /// On Start: parses the .story TextAssets and the line CSV, validates them (results in the Console),
    /// and then every frame lets the scheduler start eligible priority=story tasks and tick the runner.
    /// Signals: GameEvents -> StoryBus -> runner; script emits -> StoryBus.Raise -> GameEvents.
    /// Right-click the component header for Start Task / Pause / Resume / Skip / Restart / Next / Dump Blackboard.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class StoryRunner : MonoBehaviour
    {
        [Header("Content")]
        public NpcActor actor;
        [Tooltip(".story files (imported as TextAsset).")]
        public TextAsset[] scripts;
        [Tooltip("lines.csv (id,speaker,text,audio,note).")]
        public TextAsset lines;

        [Header("Run")]
        [Tooltip("Start eligible priority=story tasks automatically.")]
        public bool autoRun = true;
        [Tooltip("Seconds a goto / approach may stay unreachable before the step is skipped.")]
        public float unreachableTimeout = 15f;
        [Tooltip("Log every step ([Story] task/step/line). Warnings and errors are always logged.")]
        public bool verboseLog = true;
        [Tooltip("Blackboard keys written by code (not by scripts); suppresses 'never set' warnings.")]
        public string[] externalKeys = new string[0];

        [Header("Debug")]
        [Tooltip("Task id for the 'Start Task' context menu.")]
        public string startTask = "test_p1";

        public Blackboard Board { get; private set; }
        public StoryLibrary Library { get; private set; }
        public StoryScheduler Scheduler { get; private set; }
        public TaskRunner Runner => Scheduler?.Runner;
        public IReadOnlyList<StoryError> Issues => issues;

        List<StoryError> issues = new List<StoryError>();

        void Start()
        {
            StoryLog.Verbose = verboseLog;
            if (actor == null) actor = FindAnyObjectByType<NpcActor>();
            if (actor == null)
            {
                Debug.LogError("[Story] StoryRunner: no NpcActor in the scene. Add NpcActor to the NPC root.", this);
                enabled = false;
                return;
            }

            Library = new StoryLibrary();
            if (lines != null) Library.LoadLines(lines.text, lines.name + ".csv");
            else Debug.LogWarning("[Story] StoryRunner: no line table assigned.", this);
            if (scripts != null)
                foreach (var s in scripts)
                    if (s != null) Library.AddScript(s.name + ".story", s.text);

            Board = new Blackboard();
            Library.ApplyDefaults(Board);

            // Only check point ids when the scene has points (they may live in another, not yet loaded scene).
            ICollection<string> points = NPCPoint.All.Count > 0 ? NPCPoint.All.Keys : null;
            issues = StoryValidator.Validate(Library, points, p => Resources.Load<AudioClip>(p) != null, externalKeys);
            int errors = StoryValidator.CountErrors(issues);
            foreach (var e in issues)
            {
                if (e.IsError) Debug.LogError("[Story] " + e, this);
                else Debug.LogWarning("[Story] " + e, this);
            }
            Debug.Log($"[Story] loaded {Library.Tasks.Count} task(s), {Library.Lines.Count} line(s); {errors} error(s), {issues.Count - errors} warning(s).", this);

            actor.Lines = Library.Lines;
            Scheduler = new StoryScheduler(Library, Board, actor) { AutoRun = autoRun };
            Scheduler.Runner.UnreachableTimeout = unreachableTimeout;
            Scheduler.Emitted += StoryBus.Raise;

            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDestroy()
        {
            StoryBus.Signal -= OnSignal;
            if (Scheduler != null)
            {
                Scheduler.Emitted -= StoryBus.Raise;
                Scheduler.Runner.Abort();
            }
        }

        void Update()
        {
            if (Scheduler == null) return;
            Scheduler.AutoRun = autoRun;
            Scheduler.Tick();
        }

        void OnSignal(string signal) => Scheduler?.Runner.PostSignal(signal);

        // ------------------------------------------------------------------ debug controls

        bool CheckPlaying()
        {
            if (Application.isPlaying && Scheduler != null) return true;
            Debug.LogWarning("[Story] Enter Play mode first.", this);
            return false;
        }

        [ContextMenu("Start Task")]
        public void StartTaskFromField()
        {
            if (CheckPlaying()) Scheduler.StartTask(startTask);
        }

        [ContextMenu("Pause")]
        public void Pause()
        {
            if (CheckPlaying()) Runner.Pause();
        }

        [ContextMenu("Resume")]
        public void Resume()
        {
            if (CheckPlaying()) Runner.Resume();
        }

        [ContextMenu("Abort")]
        public void Abort()
        {
            if (CheckPlaying()) Runner.Abort();
        }

        [ContextMenu("Skip Step")]
        public void SkipStep()
        {
            if (CheckPlaying()) Runner.SkipStep();
        }

        [ContextMenu("Restart Task")]
        public void RestartTask()
        {
            if (CheckPlaying()) Scheduler.RestartCurrent();
        }

        [ContextMenu("Next Task")]
        public void NextTask()
        {
            if (CheckPlaying()) Scheduler.NextTask();
        }

        [ContextMenu("Dump Blackboard")]
        public void DumpBlackboard()
        {
            if (!CheckPlaying()) return;
            var sb = new System.Text.StringBuilder("[Story] blackboard:\n");
            foreach (var kv in Board.Snapshot()) sb.Append("  ").Append(kv.Key).Append(" = ").Append(kv.Value.ToLiteral()).Append('\n');
            Debug.Log(sb.ToString(), this);
        }
    }
}
