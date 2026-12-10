using System.Text;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// U-B: she sees the player holding a key (study_key / gate_key by default). The rules and numbers are in Core/KeyWatch.cs
    /// (NpcStatsConfig &gt; settings &gt; keyWatch); the body task and the four lines are in kuri_social.story.
    ///   low Control   : she walks over, asks what it is for (Sunshine tone) and stays near until the player puts it down (item_drop)
    ///   Control rises : she asks outright, follows close, at the top tier jogs after the player
    ///   still held    : every escalateSeconds one level (Suspicion up, a heavier line), capped by maxLevel; she never blocks or holds the player
    ///   put down      : one soothing line, then her routine again (cooldown before she can start again)
    /// Free mode only (Day 3+; Farm Life / Sandbox with allowSettled). Not during a chase, the tea, the Finale or MainLineLogic.Blocked. A running
    /// social find / check is handed over to this (the key comes first); any other story task or chase simply ends the watch.
    /// Signal source: item_pickup / item_drop (held.&lt;id&gt; on the blackboard: NpcDirector reads the XR hands, the debug panel can set it).
    /// </summary>
    [DefaultExecutionOrder(117)]
    public sealed class KeyWatchCoordinator : MonoBehaviour
    {
        public const string Task = "d3_key_hold";
        public const string SignalDone = "keywatch:done";
        public const string LineAsk = "L_d3_key_ask", LineDemand = "L_d3_key_demand", LinePress = "L_d3_key_press", LineRelease = "L_d3_key_release";

        public NpcDirector director;
        public readonly KeyWatch Watch = new KeyWatch();

        bool warnedMissing, releasing, open;   // open = a d3_key_hold session is running (from StartSession to EndSession)
        int handle;
        double releaseStarted, nextMove;
        string lastBusy = "-";

        KeyWatchSettings S => director.Settings != null ? director.Settings.keyWatch : null;
        NpcActor Actor => director.actor;

        public static KeyWatchCoordinator Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<KeyWatchCoordinator>(out var c)) c = director.gameObject.AddComponent<KeyWatchCoordinator>();
            c.director = director;
            return c;
        }

        void OnDisable()
        {
            if (open) EndSession(true, "disabled");
        }

        bool Ready => director != null && director.isActiveAndEnabled && director.Core != null && director.State != null &&
                      director.Board != null && director.actor != null && director.Settings != null && director.Library != null && S != null;

        bool RulesAllow()
        {
            var main = director.MainLine != null ? director.MainLine.Logic : null;
            bool blocked = main != null && main.Blocked;
            bool chase1 = main != null && main.Chase1Loop;
            bool tea = main != null && main.Tea.Active;
            return KeyWatchRules.Allowed(S, director.Phase, blocked, chase1, director.Core.Chase.IsActive, tea);
        }

        bool Holding()
        {
            var keys = S.keyItems;
            if (keys == null) return false;
            foreach (var id in keys)
            {
                string key = SignalMemory.HeldKey(id);
                if (key != null && director.Board.GetBool(key)) return true;
            }
            return false;
        }

        bool PlayerAsleep()
        {
            var sleep = director.GetComponent<SleepController>();
            return sleep != null && sleep.IsSleeping;
        }

        bool SocialSession => director.Social != null && director.Social.Current != SocialCoordinator.Mode.None;

        /// <summary>Why she cannot start now (null = free). A running social session does not count: it is handed over.</summary>
        string BusyReason()
        {
            var core = director.Core;
            if (core.Suspended) return "follow mode";
            if (!SocialSession && core.Story.IsActive) return "story";
            if (core.Reaction.IsActive) return "reaction";
            if (director.SleepBlocked) return "sleep blocked";
            if (!Actor.IsReady) return "body not ready";
            if (Actor.IsOffstage) return "offstage";
            if (Actor.CurrentActivity == "sleep" || Actor.Pose == NpcPose.Lie) return "she sleeps";
            if (PlayerAsleep()) return "player sleeps";
            if (director.PlayerHead == null) return "no player";
            return null;
        }

        bool MyTaskRuns()
        {
            var story = director.Core.Story;
            return story.IsActive && story.Task != null && story.Task.Id == Task;
        }

        void Update()
        {
            if (director != null && director.GameplayPaused) return;
            if (!Ready) return;
            float dt = Time.unscaledDeltaTime;

            if (releasing) { TickRelease(); return; }

            if (Watch.Active)
            {
                if (director.Core.Chase.IsActive || !RulesAllow() || PlayerAsleep() || !MyTaskRuns()) { EndSession(MyTaskRuns(), "taken over / not allowed"); return; }
                // a reaction that interrupts the story layer (react_caught) has the body for a moment: no commands, the timers wait
                if (director.Core.ActiveLayer != Layer.Story || director.Core.SwitchingTo != Layer.None) return;
            }
            else
            {
                string busy = RulesAllow() ? BusyReason() : "off";
                lastBusy = busy ?? "-";
                if (busy != null) { Watch.Tick(dt, default, S); return; }   // not allowed: keeps the notice timer at 0 and the cooldown running
            }

            var input = new KeyWatchInput
            {
                Allowed = true,
                Sees = Watch.Active || director.SeesPlayerRaw,
                Holding = Holding(),
                Arrived = Watch.Active && Watch.Stage == KeyWatchStage.Approach && Reached(),
                Speaking = handle != 0 && Actor.IsSpeaking(handle),
                Control = director.State.Get(NpcStat.Control),
            };
            var r = Watch.Tick(dt, input, S);
            if (r.Started && !StartSession()) { Watch.Cancel(S); return; }
            if (r.SuspicionAdd > 0f) AddSuspicion(r.SuspicionAdd);
            if (r.Cue != KeyWatchCue.None && r.Cue != KeyWatchCue.Release) Speak(r.Cue);
            if (r.Ended)
            {
                if (r.Cue == KeyWatchCue.Release) BeginRelease();
                else EndSession(false, "key put down before she spoke / gave up");
                return;
            }
            if (Watch.Active) TickBody();
        }

        // ------------------------------------------------------------------ session

        bool StartSession()
        {
            if (director.Library.Find(Task) == null)
            {
                if (!warnedMissing) Debug.LogError($"[KeyWatch] task '{Task}' is missing: register kuri_social.story (FarmSide/Tools/Build/Story/Register Day 3 Scripts).", this);
                warnedMissing = true;
                return false;
            }
            director.Social?.Yield("key watch");   // a find / check in progress gives way (it also frees the routine hold)
            director.Core.InterruptRoutine();      // stops the routine activity and cleans the body
            director.HoldRoutine(86400f);          // no routine task starts under the session; released in EndSession
            if (!director.Core.StartTaskById(Task)) { director.HoldRoutine(0f); return false; }
            handle = 0;
            releasing = false;
            open = true;
            nextMove = 0.0;
            Actor.Look("player");
            Debug.Log($"[KeyWatch] started: {Watch.Tier} (control {director.State.Get(NpcStat.Control):0}).", this);
            return true;
        }

        bool Reached()
        {
            float want = S.DistanceFor(Watch.Tier, Watch.Level);
            return Actor.PlayerDistance <= want + 0.35f;
        }

        /// <summary>Keep her near: walk (or jog at the top tier) to the wanted distance whenever the player is farther than that plus the slack.</summary>
        void TickBody()
        {
            if (Time.unscaledTimeAsDouble < nextMove) return;
            nextMove = Time.unscaledTimeAsDouble + 0.4;
            float want = S.DistanceFor(Watch.Tier, Watch.Level);
            float dist = Actor.PlayerDistance;
            bool pursue = Watch.Tier == KeyWatchTier.Pursue && dist > S.jogBeyond;
            Actor.SetGait(pursue ? NpcGait.Jog : NpcGait.Walk, -1f);
            bool walking = Actor.MoveStatus == MoveStatus.Moving;
            if (dist > want + S.slack || (Watch.Stage == KeyWatchStage.Approach && !Reached()))
            {
                if (!walking || Actor.MoveStatus == MoveStatus.Unreachable) Actor.Approach("player", want);
            }
            else if (!walking)
            {
                Actor.Face("player");
            }
        }

        void Speak(KeyWatchCue cue)
        {
            string line = cue == KeyWatchCue.Ask ? LineAsk : cue == KeyWatchCue.Demand ? LineDemand : cue == KeyWatchCue.Press ? LinePress : LineRelease;
            if (!director.Library.Lines.Contains(line)) { Debug.LogWarning($"[KeyWatch] line {line} is missing.", this); return; }
            if (Actor.IsSpeakingNow) Actor.StopSpeaking();   // a heavier line replaces the one before it
            if (Actor.Say(line, out int h)) handle = h;
            Debug.Log($"[KeyWatch] {cue} ({line}), level {Watch.Level}, tier {Watch.Tier}.", this);
        }

        void AddSuspicion(float amount)
        {
            var st = director.State;
            st.Add(NpcStat.Suspicion, amount);
            st.WriteTo(director.Board);
        }

        // ------------------------------------------------------------------ put down

        void BeginRelease()
        {
            Actor.StopMoving();
            Actor.Look("player");
            Actor.Face("player");
            releasing = true;
            releaseStarted = Time.unscaledTimeAsDouble;
            handle = 0;
            Speak(KeyWatchCue.Release);
            if (handle == 0) { EndSession(false, "released (no line)"); }
        }

        void TickRelease()
        {
            bool talking = handle != 0 && Actor.IsSpeaking(handle);
            if (!talking || Time.unscaledTimeAsDouble - releaseStarted > 12.0) EndSession(false, "released");
            else if (!MyTaskRuns()) EndSession(false, "released (taken over)");
        }

        void EndSession(bool abortStory, string why)
        {
            if (!open) return;
            open = false;
            bool mine = MyTaskRuns();
            if (mine)
            {
                StorySignalLog.RaiseSystem(SignalDone);   // ends the d3_key_hold wait_signal; the task finishes by itself
                if (abortStory) director.Core.Story.Abort();
            }
            if (abortStory && handle != 0 && Actor.IsSpeaking(handle)) Actor.StopSpeaking();
            Actor.StopMoving();
            Actor.SetGait(NpcGait.Walk, -1f);
            Actor.Look("none");
            director.HoldRoutine(0f);
            if (Watch.Active) Watch.Cancel(S);   // an end the state machine did not decide itself (taken over) still gets the cooldown
            releasing = false;
            handle = 0;
            Debug.Log($"[KeyWatch] ended ({why}).", this);
        }

        /// <summary>Debug panel / load: stop at once without a line.</summary>
        public void AbortNow(string why) => EndSession(true, why);

        // ------------------------------------------------------------------ debug text

        public string Describe()
        {
            if (!Ready) return "keywatch: not ready";
            var sb = new StringBuilder("keywatch ");
            if (!Watch.Active && !releasing)
                return sb.Append("idle (").Append(lastBusy).Append(Watch.Cooldown > 0f ? ", cooldown " + Watch.Cooldown.ToString("0") + " s" : "").Append(')').ToString();
            sb.Append("<b>").Append(releasing ? "release" : Watch.Stage.ToString()).Append("</b> tier ").Append(Watch.Tier).Append(" level ").Append(Watch.Level)
              .Append('/').Append(S.maxLevel).Append(" · ").Append(Watch.Clock.ToString("0")).Append('/').Append(S.escalateSeconds.ToString("0")).Append(" s");
            return sb.ToString();
        }
    }
}
