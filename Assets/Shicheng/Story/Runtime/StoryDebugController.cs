#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using FarmSide.Finale;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P0 wrap-up (Editor and Development Builds only): the actions behind the Story Signal Panel (Editor window) and the
    /// VR debug panel. Attached at runtime by NpcDirector (never saved in a scene).
    ///   - Needs: what the director's layers wait for (<see cref="WaitInspector"/>), with the actions that satisfy them.
    ///   - Perform: raise a signal (logged as "panel"), write a key, move the player in front of her, jump the clock.
    ///   - SkipCurrent: satisfy the body owner's wait and continue (falls back to skipping the step).
    ///   - Auto Advance: every wait is satisfied <see cref="autoDelay"/> seconds after it started.
    ///   - JumpTo: <see cref="Director.JumpToTask"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryDebugController : MonoBehaviour
    {
        public static StoryDebugController Instance { get; private set; }

        public NpcDirector director;
        [Tooltip("Satisfy every wait this many seconds after it starts.")]
        public bool autoAdvance;
        [Min(0f)] public float autoDelay = 2f;
        [Tooltip("Create the world-space VR panel (left menu button held 0.8 s, or F12).")]
        public bool vrPanel = true;

        public event Action<string> Notice;
        /// <summary>Last action, for the panels.</summary>
        public string LastNotice { get; private set; } = "";

        readonly AutoAdvanceTimer timer = new AutoAdvanceTimer();
        StoryLibrary catalogFor;
        SignalCatalog catalog;
        List<string> known = new List<string>();

        public static StoryDebugController Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<StoryDebugController>(out var c)) c = director.gameObject.AddComponent<StoryDebugController>();
            c.director = director;
            return c;
        }

        void OnEnable()
        {
            Instance = this;
            StorySignalLog.Ensure();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (followMode && Core != null) Core.Suspended = false;
        }

        void Start()
        {
            if (vrPanel && GetComponent<StoryDebugVrPanel>() == null) gameObject.AddComponent<StoryDebugVrPanel>().controller = this;
        }

        public bool OpenDaytimeRest() => director && director.TryGetComponent<SleepController>(out var sleep)
            && sleep.TryDaytimeRest(fromDebug:true);

        public Director Core => director != null ? director.Core : null;
        public bool Ready => Application.isPlaying && Core != null;

        /// <summary>Signals named in the loaded scripts (used to map seen.* keys back to signals).</summary>
        public SignalCatalog Catalog
        {
            get
            {
                var lib = director != null ? director.Library : null;
                if (lib != catalogFor || catalog == null)
                {
                    catalogFor = lib;
                    catalog = SignalCatalog.FromLibrary(lib);
                    known = catalog.ConcreteSignals();
                }
                return catalog;
            }
        }

        public List<WaitNeed> Needs()
        {
            if (!Ready) return new List<WaitNeed>();
            _ = Catalog;
            return WaitInspector.Inspect(Core, known);
        }

        public WaitNeed CurrentNeed()
        {
            if (!Ready) return null;
            _ = Catalog;
            return WaitInspector.Current(Core, known);
        }

        void Update()
        {
            if (!Ready || director.GameplayPaused) return;
            timer.Delay = autoDelay;
            if (!autoAdvance) { timer.Reset(); return; }
            var need = CurrentNeed();
            if (timer.Update(need, Time.timeAsDouble)) Satisfy(need, "auto");
        }

        /// <summary>Seconds the body owner's current wait has been running (auto advance clock).</summary>
        public double AutoWaited => timer.WaitingFor(Time.timeAsDouble);

        // ------------------------------------------------------------------ Debug-lite: routine switch, interrupt, follow mode

        bool followMode, routineBeforeFollow;

        public bool FollowMode => followMode;
        public bool RoutineOn => director != null && director.routineEnabled;

        /// <summary>"Routine On/Off · Follow On/Off" for the panels.</summary>
        public string ModeText => $"Routine {(RoutineOn ? "On" : "Off")} · Follow {(followMode ? "On" : "Off")}";

        /// <summary>Routine switch. Off also stops the running activity at once. Ignored while Follow Mode owns it.</summary>
        public void SetRoutine(bool on)
        {
            if (!Ready || followMode || director.routineEnabled == on) return;
            director.routineEnabled = on;
            if (!on) Core.InterruptRoutine();
            Report("routine " + (on ? "on" : "off"));
        }

        /// <summary>Interrupt Routine button: stop the current activity (walk, wait, pose, label, props) and start nothing.</summary>
        public void InterruptRoutine()
        {
            if (!Ready) return;
            if (followMode) { Report("follow mode is on: nothing to interrupt"); return; }
            bool had = Core.InterruptRoutine();
            director.HoldRoutine(5f);   // with Routine On she picks her next activity after 5 s, not in the same frame
            Report(had ? "routine interrupted" : "no routine activity running");
        }

        /// <summary>
        /// Call before any panel action that can start a Story / Reaction task: leaves Follow Mode and stops the routine
        /// activity at once (no "wait until the routine is done").
        /// </summary>
        public void BeforeStart()
        {
            if (!Ready) return;
            if (followMode) SetFollowMode(false);
            Core.InterruptRoutine();
        }

        /// <summary>
        /// Follow Mode: interrupt everything (routine / reaction / story movement), suspend the director and only follow the
        /// player (NPCFollowPlayer, follow distance from NPCMotor.tuning). Off: back to the Routine switch from before, she stops.
        /// </summary>
        public void SetFollowMode(bool on)
        {
            if (!Ready || followMode == on) return;
            var actor = director.actor;
            if (on)
            {
                routineBeforeFollow = director.routineEnabled;
                director.routineEnabled = false;
                actor.StopSpeaking();
                Core.AbortAll();
                actor.ForceClearBody();
                Core.Suspended = true;
                followMode = true;
                actor.SetFollow(true);
            }
            else
            {
                followMode = false;
                actor.SetFollow(false);   // NPCFollowPlayer.OnDisable stops her where she stands
                Core.Suspended = false;
                director.routineEnabled = routineBeforeFollow;
            }
            timer.Reset();
            Report("follow mode " + (on ? "on" : "off"));
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Skip Current Step: satisfy the owner's wait (signals / keys / teleport / clock), or skip the step.</summary>
        public void SkipCurrent()
        {
            if (!Ready) return;
            var need = CurrentNeed();
            if (need != null && need.IsWaiting && need.CanSatisfy) Satisfy(need, "skip");
            else
            {
                string what = need != null ? $"{need.Location} {need.Source}" : "-";
                Core.SkipStep();
                Report("skipped step " + what);
            }
        }

        void Satisfy(WaitNeed need, string why)
        {
            foreach (var a in need.Satisfy) Perform(a, null, false);
            Report($"{why}: {need.What} ← {string.Join(", ", need.Satisfy.ConvertAll(a => a.ToString()))}");
        }

        /// <summary>Run one action. signalOverride replaces the signal (edited wildcard parameters).</summary>
        public void Perform(WaitAction action, string signalOverride = null, bool report = true)
        {
            if (!Ready || action == null) return;
            switch (action.Kind)
            {
                case WaitActionKind.Signal:
                    Raise(string.IsNullOrEmpty(signalOverride) ? action.Signal : signalOverride, report);
                    break;
                case WaitActionKind.SetKey:
                    BeforeStart();
                    WaitInspector.ApplyKey(action, Core.Board);
                    director.State?.WriteTo(Core.Board);
                    if (report) Report(action.ToString());
                    break;
                case WaitActionKind.TeleportPlayer:
                    TeleportPlayer(action.Distance);
                    break;
                case WaitActionKind.JumpHour:
                    if (GameClock.I == null) { Report("no GameClock"); return; }
                    BeforeStart();
                    if (report) Core.SeekToTime(Core.Board.GetInt("day",1),action.Hour,TimeSource.Debug);
                    else GameClock.I.JumpTo(action.Hour,1f); // satisfy an active scripted wait
                    if (report) Report("clock → " + StoryClock.Format(action.Hour));
                    break;
            }
            // P1-b: chained actions (e.g. "seen in the study" = enter:study, then the forced sighting).
            if (action.Then != null) Perform(action.Then, null, report);
        }

        /// <summary>Raise a signal through GameEvents (logged as "panel").</summary>
        public void Raise(string signal, bool report = true)
        {
            if (string.IsNullOrEmpty(signal)) return;
            BeforeStart();
            StorySignalLog.RaiseAs(StorySignalLog.Source.Panel, signal.Trim());
            if (report) Report("sent " + signal.Trim());
        }

        /// <summary>held.&lt;item&gt;: true = item_pickup:&lt;item&gt;, false = item_drop:&lt;item&gt;.</summary>
        public void SetHeld(string item, bool held) => Raise((held ? SignalMemory.PickupPrefix : SignalMemory.DropPrefix) + item);

        /// <summary>R1: id of the free-time block running now ("" when none).</summary>
        public string FreeTimeId => Ready ? Core.Board.GetString(FreeTime.ActiveKey) : "";

        /// <summary>R1: the running free-time window (remaining time), or null.</summary>
        public ClockWindow FreeTimeWindow => Ready && Core.Story.IsActive ? Core.Story.ClockWindow : null;

        /// <summary>R1: end the running free-time block early (as if found) or jump to its end (time-out, she comes).</summary>
        public void EndFreeTime(bool timeout)
        {
            if (!Ready) return;
            Report(Core.RequestFreeTimeEnd(timeout)
                ? (timeout ? "free time → time-out (clock to the end hour)" : "free time ended early (contact)")
                : "no free time is running");
        }

        /// <summary>R2-P1: the Day 1-2 bedtime count ("drowsy in 0:42" / "eyes close in 0:37" / "off").</summary>
        public string BedtimeStatus => Ready ? Core.Bedtime.Describe() : "-";

        /// <summary>R2-P1: true while the bedtime count runs.</summary>
        public bool BedtimeRunning => Ready && Core.Bedtime.Current != BedtimeCurfew.Phase.Off;

        /// <summary>R2-P1: jump the bedtime count to its next stage (drowsy now / eyes close now).</summary>
        public void SkipBedtimeStage()
        {
            if (!Ready) return;
            Core.Bedtime.SkipStage(Core.Board);
            Report("bedtime → next stage (" + Core.Bedtime.Describe() + ")");
        }

        /// <summary>R2-P1: where the wrist band's dial reads its time, and what it shows.</summary>
        public string WristStatus
        {
            get
            {
                var band = FarmSide.Finale.WristTag.Shown;
                int n = FarmSide.Finale.WristTag.AttachedCount;
                string who = band == null ? "no band on the wrist" : $"{(band.ambient ? "ambient band" : "Finale band")} '{band.ShownName}'";
                return $"{who}{(n > 1 ? $" (WARNING: {n} bands)" : "")} · time from {FarmSide.Finale.WristTag.TimeSource}";
            }
        }

        public string JumpTo(string taskId, bool prepare = true)
        {
            if (!Ready) return null;
            BeforeStart();
            director.actor.StopSpeaking();
            string summary = director.JumpToNode(taskId, prepare);   // U-E: quests AND day / time / clock mode of the node
            timer.Reset();
            Report(summary ?? $"no task '{taskId}'");
            return summary;
        }

        /// <summary>Put the player <paramref name="distance"/> m in front of her, facing her (desktop test player or the XR rig).</summary>
        public void TeleportPlayer(float distance)
        {
            var actor = director != null ? director.actor : null;
            if (actor == null) return;
            Vector3 fwd = actor.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 feet = actor.transform.position + fwd * distance;
            var desktop = FindAnyObjectByType<DesktopTestPlayer>();
            bool ok;
            if (desktop != null)
            {
                desktop.Teleport(feet, Quaternion.LookRotation(-fwd, Vector3.up).eulerAngles.y);
                ok = true;
            }
            else ok = FinalePlayer.TeleportTo(feet, -fwd);
            Report(ok ? $"player moved {distance:0.0} m in front of {actor.name}" : "could not move the player (no rig)");
        }

        /// <summary>U-E: the day and start time a jump to this task restores ("Day 1 21:00 · fixed").</summary>
        public NodeStart StartOf(StoryTask task) => director != null && director.Library != null ? StoryNodeTime.Resolve(director.Library, task) : default;

        public List<StoryTask> StoryTasks()
        {
            var list = new List<StoryTask>();
            if (director == null || director.Library == null) return list;
            foreach (var t in director.Library.Tasks)
                if (t.Priority == TaskPriority.Story) list.Add(t);
            return list;
        }

        void Report(string text)
        {
            LastNotice = $"{DateTime.Now:HH:mm:ss} {text}";
            Debug.Log("[StoryDebug] " + text, this);
            Notice?.Invoke(LastNotice);
        }
    }
}
#endif
