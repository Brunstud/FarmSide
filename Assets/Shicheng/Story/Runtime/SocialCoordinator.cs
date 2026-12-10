using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-D (D-17 / D-18 / D-19): her active social behaviour in the Day 3+ free mode. The rules and numbers are in
    /// Core/SocialLogic.cs (NpcStatsConfig &gt; settings &gt; social); the three body tasks and the lines are in kuri_social.story.
    ///   find timer  (90-240 s by affection)  -> she walks to the player (d3_social_find), a chat line, maybe a commission
    ///   check timer (30-150 s by pressure P) -> she walks to ~5 m (d3_social_check), looks, a request / reminder line if the player
    ///                                           is doing something suspicious (forbidden zone / suspicious item / detection)
    ///   Control 60-79 / 80-99 -> a find becomes a stalk: she follows 3-5 m behind, outside the player's view cone; seen for 1 s in a
    ///                            row = she covers ("Oh! There you are, Sunshine.") and it becomes a normal find; 25 s = gives up
    ///   task board: commissions handed out during a find; completion signals only count after the posting
    /// Both timers count REAL seconds and stand still while the Story layer, a reaction, a chase, the tea, her sleep, the player's
    /// sleep or SleepBlocked is active. Only the formal story from Day 3 (StatPhase.Free) runs it; Sandbox / Farm Life (Settled)
    /// only when the panel switch "Day3 Social" is On (default Off). The body is held by a Story-layer task so no reaction or routine
    /// takes it; any chase / tea / other story task simply takes the layer over and ends the session.
    /// Signal sources: real = day_tick (A) and the commission completion signals once teammates deliver them; panel otherwise.
    /// </summary>
    [DefaultExecutionOrder(115)]
    public sealed class SocialCoordinator : MonoBehaviour
    {
        public const string FindTask = "d3_social_find";
        public const string CheckTask = "d3_social_check";
        public const string HoldTask = "d3_social_hold";
        public const string SignalArrived = "social:arrived";
        public const string SignalDone = "social:done";
        const string DayTickPrefix = DayService.SignalPrefix;
        const string DayStartPrefix = "day_start:";
        int lastDayRefresh;

        public enum Mode { None, Find, Check, Stalk }
        enum Phase { Going, Following, Looking, Talking }

        public NpcDirector director;
        /// <summary>The task board (rules + lines). Read by the panel / F1.</summary>
        public readonly CommissionBoard Board = new CommissionBoard();
        /// <summary>I-C: the board in the formal Day 1-2 story (fixed optional list with counters; no commissions are handed out then).</summary>
        public readonly FixedTaskBoard Fixed = new FixedTaskBoard();
        public readonly SocialTimers Timers = new SocialTimers();

        /// <summary>Panel switch "Day3 Social": lets Sandbox / Farm Life (Settled) sessions run it. Formal Day 3+ ignores it.</summary>
        public bool SandboxOn { get; set; }
        public Mode Current { get; private set; }
        public StalkWatch Stalk { get; private set; }
        public TaskBoardView View { get; private set; }

        readonly System.Random rng = new System.Random(Environment.TickCount ^ 0x5bd1);
        readonly Queue<(string Line, Action OnStart)> queue = new Queue<(string, Action)>();
        readonly List<CommissionKind> pendingReplies = new List<CommissionKind>();
        readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();
        Phase phase;
        string taskId;
        double started, phaseStart, nextViewScan;
        bool arrived, coverPending, warnedMissing;
        int violationStreak;                 // V0.5 #17: suspicious check-ins in a row (reset by a clean check)
        bool covering;                       // V0.5 #19: caught while tailing: holding the surprised face before the cover story
        double coverHoldUntil;
        int handle;
        float stalkDistance, nextRetarget;
        string lastBusy = "-";
        string routineBefore = "";
        string lastChat;
        readonly Dictionary<string, double> saidAt = new Dictionary<string, double>();

        // V03-R: chat variety (real seconds). Any chat line is not said again within ChatRepeatSeconds while another is left;
        // the situational lines (sheep / fireside memory / boundary) are rarer still.
        const double ChatRepeatSeconds = 300.0;
        const double SpiceRepeatSeconds = 900.0;
        public const string LineSheep = "L_d3_chat_sheep";
        public const string LineFire = "L_d3_chat_fire";
        public const string LineBoundary = "L_d3_boundary_1";
        public const string FiresideKey = "d2.fireside_done";

        SocialSettings S => director.Settings != null ? director.Settings.social : null;
        NpcActor Actor => director.actor;
        static double RealNow => Time.realtimeSinceStartupAsDouble;

        public static SocialCoordinator Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<SocialCoordinator>(out var c)) c = director.gameObject.AddComponent<SocialCoordinator>();
            c.director = director;
            return c;
        }

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            if (Current != Mode.None && director != null) EndSession(true, "disabled");
        }

        // ------------------------------------------------------------------ gates

        bool Ready => director != null && director.isActiveAndEnabled && director.Core != null && director.State != null &&
                      director.Board != null && director.actor != null && director.Settings != null && director.Library != null;

        /// <summary>V03-R: script key set by ending_b_house when the morning lines are done (the Ending B Farm Life starts).</summary>
        public const string EndingBDoneKey = "endb.done";

        /// <summary>
        /// The formal story from Day 3 (Free), a Sandbox / Farm Life session with the panel switch On, or (V03-R) the Ending B
        /// Farm Life once its morning scene is over (endb.done): the same social life as Day 3 — chat, finds, the task board
        /// and commissions — without stalking and without the reminder / request lines. Not during the Finale (Released).
        /// MainLineLogic.Blocked is true in Ending B (no tea, alarm, Chase 1 or old-door plea there); that must not switch her social life off.
        /// </summary>
        public bool Active
        {
            get
            {
                if (!Ready) return false;
                var phase = director.Phase;
                if (phase == StatPhase.EndingB) return director.Board.GetBool(EndingBDoneKey);
                if (director.MainLine != null && director.MainLine.Logic.Blocked) return false;
                return phase == StatPhase.Free || (phase == StatPhase.Settled && SandboxOn);
            }
        }

        /// <summary>V03-R: the Ending B Farm Life (shares the Day 3 routine and social code, minus the dangerous parts).</summary>
        bool EndingBLife => director != null && director.Phase == StatPhase.EndingB;

        bool HerAsleep() => Actor.CurrentActivity == "sleep" || Actor.Pose == NpcPose.Lie;

        bool PlayerAsleep()
        {
            var sleep = director.GetComponent<SleepController>();
            return sleep != null && sleep.IsSleeping;
        }

        /// <summary>Why the timers stand still (null = they run). Order: the cheap, common reasons first.</summary>
        public string BusyReason()
        {
            if (!Ready) return "not ready";
            if (!Active) return "off (not Day 3+ free mode / switch Off)";
            var core = director.Core;
            if (core.Suspended) return "follow mode";
            if (core.Story.IsActive) return "story";
            if (core.Reaction.IsActive) return "reaction";
            if (core.Chase.IsActive) return "chase";
            if (director.MainLine != null && director.MainLine.Logic.Tea.Active) return "tea";
            if (director.SleepBlocked) return "sleep blocked";
            if (!Actor.IsReady) return "body not ready";
            if (Actor.IsOffstage) return "offstage";
            if (HerAsleep()) return "she sleeps";
            if (PlayerAsleep()) return "player sleeps";
            if (director.PlayerHead == null) return "no player";
            return null;
        }

        // ------------------------------------------------------------------ tick

        void Update()
        {
            if (director != null && director.GameplayPaused) return;
            if (!Ready) return;
            var s = S;
            Board.Capacity = Mathf.Clamp(s.boardCapacity, 1, 5);
            Board.MaxActive = Mathf.Max(1, s.maxActive);
            SyncFixedMode();
            EnsureView();
            if (!Timers.Armed) ArmTimers();
            WatchTeaHandOver();

            if (Current != Mode.None)
            {
                lastBusy = "session";
                TickSession();
                return;
            }

            string busy = BusyReason();
            lastBusy = busy ?? "-";
            Timers.Tick(Time.unscaledDeltaTime, busy != null);
            if (busy != null) return;

            FlushReply();
            if (Timers.FindDue) BeginFind(false);
            else if (Timers.CheckDue) BeginCheck();
        }

        void ArmTimers()
        {
            Timers.ScheduleFind(S, director.State.Get(NpcStat.Affection), Rand());
            Timers.ScheduleCheck(S, director.State.CheckP, Rand());
        }

        float Rand() => (float)rng.NextDouble();

        // ------------------------------------------------------------------ starting

        void BeginFind(bool forceStalk)
        {
            Timers.ScheduleFind(S, director.State.Get(NpcStat.Affection), Rand());
            float control = director.State.Get(NpcStat.Control);
            bool stalk = !EndingBLife && (forceStalk || StalkRules.ShouldStalk(S, control, rng.NextDouble()));   // never in the Ending B life
            StartSession(stalk ? Mode.Stalk : Mode.Find);
        }

        void BeginCheck()
        {
            Timers.ScheduleCheck(S, director.State.CheckP, Rand());
            StartSession(Mode.Check);
        }

        bool StartSession(Mode mode)
        {
            string id = mode == Mode.Find ? FindTask : mode == Mode.Check ? CheckTask : HoldTask;
            if (director.Library.Find(id) == null)
            {
                if (!warnedMissing) Debug.LogError($"[Social] task '{id}' is missing: register kuri_social.story (FarmSide/Tools/Build/Story/Register Day 3 Scripts).", this);
                warnedMissing = true;
                return false;
            }
            routineBefore = director.Board.GetString(NpcKeys.Activity, "");   // what she was doing (V03-R: a sheep remark only after the sheep)
            director.Core.InterruptRoutine();   // Debug-lite entry: stops the routine activity and cleans the body
            director.HoldRoutine(86400f);       // no routine task starts under the session; released in EndSession
            if (!director.Core.StartTaskById(id)) return false;
            Current = mode;
            taskId = id;
            started = phaseStart = RealNow;
            arrived = false;
            handle = 0;
            queue.Clear();
            Stalk = null;
            if (mode == Mode.Stalk)
            {
                phase = Phase.Following;
                Stalk = new StalkWatch(S.stalkSeenSeconds, S.stalkMaxSeconds);
                stalkDistance = Mathf.Lerp(S.stalkMinDistance, S.stalkMaxDistance, Rand());
                nextRetarget = 0f;
                Actor.SetGait(NpcGait.Walk, -1f);
                Actor.Look("player");
            }
            else phase = Phase.Going;
            Debug.Log($"[Social] {mode} started (affection {director.State.Get(NpcStat.Affection):0}, control {director.State.Get(NpcStat.Control):0}).", this);
            return true;
        }

        // ------------------------------------------------------------------ session

        bool MyTaskRuns()
        {
            var story = director.Core.Story;
            return story.IsActive && story.Task != null && story.Task.Id == taskId;
        }

        void TickSession()
        {
            // someone else took the body (a chase, the tea, a story task, a debug interrupt): the session is over
            if (director.Core.Chase.IsActive || (director.MainLine != null && director.MainLine.Logic.Tea.Active) || !MyTaskRuns())
            {
                EndSession(false, "taken over");
                return;
            }
            // an interrupting reaction (react_caught) has the body for a moment: no commands from here until the layer is back
            if (director.Core.ActiveLayer != Layer.Story || director.Core.SwitchingTo != Layer.None) return;
            switch (Current)
            {
                case Mode.Stalk: TickStalk(); break;
                case Mode.Find: TickFind(); break;
                case Mode.Check: TickCheck(); break;
            }
        }

        void TickFind()
        {
            if (phase == Phase.Going)
            {
                if (arrived) EnterTalk(BuildFindTalk());
                else if (RealNow - started > S.findGiveUpSeconds) { Debug.Log("[Social] find: could not reach the player in time, giving up.", this); EndSession(true, "give up"); }
                return;
            }
            TickTalk();
        }

        void TickCheck()
        {
            if (phase == Phase.Going)
            {
                if (arrived) { phase = Phase.Looking; phaseStart = RealNow; }
                else if (RealNow - started > S.findGiveUpSeconds) { Debug.Log("[Social] check: could not get in sight in time, giving up.", this); EndSession(true, "give up"); }
                return;
            }
            if (phase == Phase.Looking)
            {
                double looked = RealNow - phaseStart;
                if (looked < 1.0) return;                                   // she looks at what the player is doing
                if (!director.SeesPlayerRaw && looked < 3.0) return;        // no line of sight yet: give it a moment
                EnterTalk(BuildCheckTalk());
                return;
            }
            TickTalk();
        }

        void EnterTalk(List<(string, Action)> lines)
        {
            phase = Phase.Talking;
            phaseStart = RealNow;
            foreach (var l in lines) queue.Enqueue(l);
        }

        void TickTalk()
        {
            if (handle != 0 && Actor.IsSpeaking(handle) && RealNow - phaseStart < 40.0) return;
            handle = 0;
            while (queue.Count > 0)
            {
                var (line, onStart) = queue.Dequeue();
                onStart?.Invoke();
                if (!string.IsNullOrEmpty(line) && director.Library.Lines.Contains(line) && Actor.Say(line, out int h))
                {
                    handle = h;
                    return;
                }
            }
            Finish("done");
        }

        void Finish(string why)
        {
            StorySignalLog.RaiseSystem(SignalDone);   // ends the d3_social_* wait_signal; the task finishes by itself
            EndSession(false, why);
        }

        void EndSession(bool abortStory, string why)
        {
            if (Current == Mode.None) return;
            var mode = Current;
            if (abortStory && MyTaskRuns()) director.Core.Story.Abort();
            if (abortStory && handle != 0 && Actor.IsSpeaking(handle)) Actor.StopSpeaking();
            if (mode == Mode.Stalk) { Actor.StopMoving(); Actor.Look("none"); }
            director.HoldRoutine(0f);
            Current = Mode.None;
            Stalk = null;
            queue.Clear();
            handle = 0;
            coverPending = false;
            if (covering) { covering = false; ClearCoverFace(); }
            Debug.Log($"[Social] {mode} ended ({why}).", this);
        }

        // ------------------------------------------------------------------ talk content

        string Pick(string prefix, int count)
        {
            lastPick.TryGetValue(prefix, out int last);
            if (!lastPick.ContainsKey(prefix)) last = -1;
            int n = LinePick.Next(count, last, rng.NextDouble());
            lastPick[prefix] = n;
            return prefix + (n + 1);
        }

        /// <summary>V0.5: a random id of an explicit pool, never the one just played from the same pool.</summary>
        string PickFrom(string memoryKey, string[] pool)
        {
            lastPick.TryGetValue(memoryKey, out int last);
            if (!lastPick.ContainsKey(memoryKey)) last = -1;
            int n = LinePick.Next(pool.Length, last, rng.NextDouble());
            lastPick[memoryKey] = n;
            return pool[n];
        }

        List<(string, Action)> BuildFindTalk()
        {
            var list = new List<(string, Action)>();
            foreach (var kind in pendingReplies) list.Add((DoneLine(kind), null));
            pendingReplies.Clear();
            if (coverPending) { list.Add((Pick("L_d3_cover_", 3), null)); coverPending = false; }
            bool close = director.State.Get(NpcStat.Affection) >= S.closeAffection;
            list.Add((PickChat(close), null));

            // a commission when there is room (never at Control 100 / during the tea / a chase)
            var st = director.State;
            bool may = CommissionGate.MayPost(st.Get(NpcStat.Control), director.MainLine != null && director.MainLine.Logic.Tea.Active, director.Core.Chase.IsActive);
            var postable = Board.Postable();
            if (may && postable.Count > 0 && rng.NextDouble() < S.postChance)
            {
                var kind = postable[rng.Next(postable.Count)];
                var def = CommissionCatalog.Of(kind);
                list.Add((Pick("L_d3_post_" + def.Id + "_", 2), () => PostCommission(kind)));
            }
            return list;
        }

        /// <summary>V0.5 Part 2: the line a click on her repeats for the oldest open commission (its existing "post" line), or null.</summary>
        public string ClickCommissionLine()
        {
            if (!Ready) return null;
            foreach (var entry in Board.Entries)
            {
                if (entry.Done) continue;
                for (int n = 1; n <= 2; n++)
                {
                    string id = "L_d3_post_" + entry.Def.Id + "_" + n;
                    if (director.Library.Lines.Contains(id)) return id;
                }
            }
            return null;
        }

        /// <summary>V0.5 Part 2: a random line of the existing chat pool for a click (never new voiced lines), or null.</summary>
        public string ClickPoolLine() => Ready ? PickChat(director.State.Get(NpcStat.Affection) >= S.closeAffection) : null;

        bool Cooled(string id, double seconds) => !saidAt.TryGetValue(id, out double at) || RealNow - at >= seconds;

        /// <summary>
        /// V03-R: one chat line. Pool = every existing L_d3_chat_c_* / _f_* (close / familiar) plus the general "there you are"
        /// line and the situational ones that only use signals / keys that already exist: the sheep remark (she was just with the
        /// sheep: routine activity feed / tend_sheep), the fireside memory (d2.fireside_done, close only). Never the previous
        /// line; no line twice within 5 min (15 min for the situational ones) while another is left.
        /// </summary>
        string PickChat(bool close)
        {
            var lines = director.Library.Lines;
            var fresh = new List<string>();
            var any = new List<string>();
            void Add(string id, double repeat)
            {
                if (!lines.Contains(id) || id == lastChat) return;
                any.Add(id);
                if (Cooled(id, repeat)) fresh.Add(id);
            }
            string prefix = close ? "L_d3_chat_c_" : "L_d3_chat_f_";
            for (int n = 1; n <= 9; n++) Add(prefix + n, ChatRepeatSeconds);
            Add("L_d3_chat_g_1", ChatRepeatSeconds);
            if (routineBefore == "feed" || routineBefore == "tend_sheep") Add(LineSheep, SpiceRepeatSeconds);
            if (close && director.Board.GetBool(FiresideKey)) Add(LineFire, SpiceRepeatSeconds);
            var pool = fresh.Count > 0 ? fresh : any;
            if (pool.Count == 0) return null;
            string pick = pool[Math.Min(pool.Count - 1, (int)(rng.NextDouble() * pool.Count))];
            lastChat = pick;
            saidAt[pick] = RealNow;
            return pick;
        }

        List<(string, Action)> BuildCheckTalk()
        {
            var list = new List<(string, Action)>();
            var st = director.State;
            bool sees = director.SeesPlayerRaw;
            if (EndingBLife)
            {
                // V03-R: Ending B keeps one soft private boundary (never the request / reminder escalation of Day 3), said rarely
                bool boundary = sees && st.GetFlag(NpcFlag.InForbiddenZone) && director.Library.Lines.Contains(LineBoundary) && Cooled(LineBoundary, SpiceRepeatSeconds);
                if (boundary) { list.Add((LineBoundary, null)); saidAt[LineBoundary] = RealNow; }
                else if (rng.NextDouble() < S.checkRemarkChance) list.Add((Pick("L_d3_check_ok_", 3), null));
                Debug.Log($"[Social] check (Ending B): sees {sees}, boundary {boundary} -> {(list.Count == 0 ? "silent" : list[0].Item1)}.", this);
                return list;
            }
            bool suspicious = sees && IsSuspicious();
            if (suspicious)
            {
                // V0.5 #16 / #17: request (zone / item by context) below Control remindControl, else a reminder; the "high" reminder
                // only from remindHighControl on a repeated violation (suspicious checks in a row). Thresholds: SocialSettings.
                violationStreak++;
                float control = st.Get(NpcStat.Control);
                var pool = CheckLines.Pool(S, control, st.GetFlag(NpcFlag.InForbiddenZone), st.GetFlag(NpcFlag.HoldingSuspiciousItem), violationStreak, out string memory);
                string id = PickFrom(memory, pool);
                if (!director.Library.Lines.Contains(id)) id = CheckLines.RequestZone;
                list.Add((id, null));
            }
            else
            {
                violationStreak = 0;
                if (rng.NextDouble() < S.checkRemarkChance) list.Add((Pick("L_d3_check_ok_", 3), null));
            }
            Debug.Log($"[Social] check: sees {sees}, suspicious {suspicious}, Control {st.Get(NpcStat.Control):0} -> {(list.Count == 0 ? "silent" : list[0].Item1)}.", this);
            return list;
        }

        /// <summary>Existing judgement only: forbidden zone, suspicious item, a suspicious act just now, detection above 0.</summary>
        bool IsSuspicious()
        {
            var st = director.State;
            return st.GetFlag(NpcFlag.InForbiddenZone) || st.GetFlag(NpcFlag.HoldingSuspiciousItem) ||
                   st.SuspiciousActNow(Time.timeAsDouble) > 0f || st.Get(NpcStat.Detection) > 0f;
        }

        // ------------------------------------------------------------------ stalk

        /// <summary>Seen = inside the player's view cone, within notice range and with a clear line (the player really can see her).</summary>
        bool SeenByPlayer()
        {
            var head = director.PlayerHead;
            if (head == null) return false;
            Vector3 to = Actor.transform.position - head.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.magnitude > S.stalkNoticeRange) return false;
            if (!StalkRules.InViewCone(head.forward, flat, director.Settings.playerViewAngle)) return false;
            return director.LineToPlayerClear();
        }

        void TickStalk()
        {
            float dt = Time.unscaledDeltaTime;
            if (covering)
            {
                // V0.5 #19: ~0.5 s of the caught expression, then the cover story (never reached in Ending B: no stalk there)
                if (RealNow < coverHoldUntil) return;
                covering = false;
                ClearCoverFace();
                Cover();
                return;
            }
            switch (Stalk.Tick(dt, SeenByPlayer()))
            {
                case StalkEvent.Busted: BeginCover(); return;
                case StalkEvent.GaveUp: Debug.Log("[Social] stalk: gave up after the time limit.", this); Finish("gave up"); return;
            }
            nextRetarget -= dt;
            if (nextRetarget > 0f) return;
            nextRetarget = S.stalkRetargetSeconds;
            Retarget();
        }

        /// <summary>A reachable point 3-5 m from the player, off to the side-back, outside the view cone (either side, her own side first).</summary>
        void Retarget()
        {
            var head = director.PlayerHead;
            if (head == null) return;
            Vector3 origin = head.position;
            Vector3 fwd = head.forward;
            fwd.y = 0f;
            Vector3 toNpc = Actor.transform.position - origin;
            toNpc.y = 0f;
            float side = Vector3.Cross(fwd.sqrMagnitude < 1e-6f ? Vector3.forward : fwd.normalized, toNpc).y >= 0f ? 1f : -1f;
            float fov = director.Settings.playerViewAngle;
            for (int i = 0; i < 2; i++)
            {
                Vector3 dir = StalkRules.BehindDirection(fwd, fov, S.stalkAngleMargin, i == 0 ? side : -side);
                Vector3 want = new Vector3(origin.x, Actor.transform.position.y, origin.z) + dir * stalkDistance;
                if (!NavMesh.SamplePosition(want, out var hit, 2f, NavMesh.AllAreas)) continue;
                if (StalkRules.InViewCone(fwd, hit.position - origin, fov)) continue;   // still in view: try the other side
                Actor.GoToPosition(hit.position, 0.5f);
                return;
            }
            // nowhere out of view to go: she keeps still (the watch decides what happens)
            Actor.StopMoving();
        }

        /// <summary>V0.5 #19: busted while tailing: she stops and holds a surprised face for coverHoldSeconds, then <see cref="Cover"/>.</summary>
        void BeginCover()
        {
            float hold = S.coverHoldSeconds;
            if (EndingBLife || hold <= 0f) { Cover(); return; }
            Actor.StopMoving();
            if (director.Face != null) director.Face.Override = "surprised";
            covering = true;
            coverHoldUntil = RealNow + hold;
        }

        void ClearCoverFace()
        {
            if (director.Face != null && director.Face.Override == "surprised") director.Face.Override = null;
        }

        /// <summary>The player saw her: she walks up as if she had been looking for them (cover line on arrival), then a normal find.</summary>
        void Cover()
        {
            Debug.Log("[Social] stalk: seen by the player — cover story, turning into a normal find.", this);
            Actor.StopMoving();
            if (!director.Core.StartTaskById(FindTask)) { EndSession(true, "no find task"); return; }
            Current = Mode.Find;
            taskId = FindTask;
            started = phaseStart = RealNow;
            arrived = false;
            coverPending = true;
            Stalk = null;
            phase = Phase.Going;
        }

        // ------------------------------------------------------------------ signals / board

        void OnSignal(string signal)
        {
            if (!Ready || string.IsNullOrEmpty(signal)) return;
            if (signal == SignalArrived) { if (Current == Mode.Find || Current == Mode.Check) arrived = true; return; }
            if (signal.StartsWith(DayTickPrefix, StringComparison.Ordinal)) { OnDayRefreshSignal(signal.Substring(DayTickPrefix.Length)); return; }
            if (signal.StartsWith(DayStartPrefix, StringComparison.Ordinal)) { OnDayRefreshSignal(signal.Substring(DayStartPrefix.Length)); return; }
            if (Fixed.Active) OnFixedSignal(signal);
            var entry = Board.OnSignal(signal, RealNow);
            if (entry != null) OnCompleted(entry);
        }

        // ------------------------------------------------------------------ I-C: Day 1-2 fixed list

        /// <summary>Fixed-list mode: the formal story on Day 1-2 (phase Story, blackboard day 1-2). Else 0 = the commission pool (Day 3+, Sandbox, Farm Life).</summary>
        int WantedFixedDay()
        {
            if (director.Phase != StatPhase.Story) return 0;
            int day = Mathf.Max(1, director.Board.GetInt("day", 1));
            return day <= BoardTaskCatalog.LastFixedDay ? day : 0;
        }

        void SyncFixedMode()
        {
            int want = WantedFixedDay();
            if (want == Fixed.Day) return;
            if (want == 0) Fixed.Off();
            else if (Fixed.Day > 0 && want > Fixed.Day) Fixed.RefreshDay(want);
            else Fixed.Reset(want);
            RefreshView();
            Debug.Log(want == 0 ? "[Social] board: fixed Day 1-2 list off (commission mode)." : $"[Social] board: fixed list for Day {want}.", this);
        }

        /// <summary>08:00 (day_tick / day_start): completed tasks leave the board, unfinished tasks remain for the new day.</summary>
        void OnDayRefreshSignal(string dayToken)
        {
            if (int.TryParse(dayToken, out int day) && day > 0)
            {
                if (day == lastDayRefresh) return;
                lastDayRefresh = day;
                ClearDoneNow();
                if (Fixed.Active && day <= BoardTaskCatalog.LastFixedDay) Fixed.RefreshDay(day);
                RefreshView();
                return;
            }
            ClearDoneNow();
            RefreshView();
        }

        readonly List<BoardTaskEntry> fixedDone = new List<BoardTaskEntry>();

        void OnFixedSignal(string signal)
        {
            fixedDone.Clear();
            if (!Fixed.OnSignal(signal, fixedDone)) return;
            foreach (var e in fixedDone)
            {
                // affection +2 from the reward table (rewards.csv row board_done:*); no new line, the board only ticks the line off
                director.Rewards?.OnSignal(BoardTaskCatalog.RewardPrefix + e.Def.Id, Time.timeAsDouble);
                Debug.Log($"[Social] fixed board: {BoardTaskText.Line(e)} done.", this);
            }
            RefreshView();
        }

        public bool PostCommission(CommissionKind kind)
        {
            var entry = Board.Post(kind, RealNow);
            if (entry == null) return false;
            RefreshView();
            Debug.Log($"[Social] commission posted: {entry.Def.Label} ({Board.ActiveCount} open, {Board.Entries.Count}/{Board.Capacity} on the board).", this);
            return true;
        }

        void OnCompleted(CommissionEntry entry)
        {
            var reward = CommissionReward.Compute(S, entry.DoneAt - entry.PostedAt, rng.NextDouble());
            var st = director.State;
            if (reward.Affection != 0) st.Add(NpcStat.Affection, reward.Affection);
            if (reward.Trust != 0) st.Add(NpcStat.Trust, reward.Trust);
            if (reward.ControlDelta < 0f) st.Set(NpcStat.Control, Mathf.Max(0f, st.Get(NpcStat.Control) + reward.ControlDelta), true);
            st.WriteTo(director.Board);
            RefreshView();
            if (pendingReplies.Count < 3) pendingReplies.Add(entry.Kind);
            Debug.Log($"[Social] commission done: {entry.Def.Label} in {entry.DoneAt - entry.PostedAt:0} s -> affection +{reward.Affection}, trust +{reward.Trust}, " +
                      $"control {(reward.ControlDelta < 0f ? reward.ControlDelta.ToString("0.#") : "unchanged (D-19)")}.", this);
        }

        /// <summary>The thank-you line of a commission. V03-R: when a second, more specific variant "..._2" exists (the house plant), half the time it is used.</summary>
        string DoneLine(CommissionKind kind)
        {
            string id = "L_d3_done_" + CommissionCatalog.Of(kind).Id;
            string alt = id + "_2";
            return director.Library.Lines.Contains(alt) && rng.NextDouble() < 0.5 ? alt : id;
        }

        /// <summary>G: hand-over distance for the tea commission (player's head to her, m).</summary>
        const float TeaHandOverDistance = 1.5f;
        float nextTeaCheck;

        /// <summary>
        /// G: in free mode no "receive" step runs, so gift:tea_cup would never come. While a tea commission is open, the
        /// player bringing the scene's tea cup (held.tea_cup, from the XR selection) to within 1.5 m of her counts as giving
        /// it to her: gift:tea_cup once (the line is then done). Whether the cup is full is not checked (Yunfan's TeaCup has
        /// no signal for it; simplest rule, see Handoff G).
        /// </summary>
        void WatchTeaHandOver()
        {
            if (Time.unscaledTime < nextTeaCheck) return;
            nextTeaCheck = Time.unscaledTime + 0.25f;
            bool open = false;
            foreach (var e in Board.Entries) if (e.Kind == CommissionKind.Tea && !e.Done) { open = true; break; }
            if (!open || Actor == null || Actor.IsOffstage) return;
            string heldKey = SignalMemory.HeldKey(DangerousTeaCup.ItemId);
            if (heldKey == null || !director.Board.GetBool(heldKey) || Actor.PlayerDistance > TeaHandOverDistance) return;
            Debug.Log("[Social] the player brought her the tea cup: gift:tea_cup.", this);
            StorySignalLog.RaiseSystem(Steps.ReceiveStep.GiftPrefix + DangerousTeaCup.ItemId);
        }

        /// <summary>A completed commission is answered at once when she is free and the player is near, else at the next find.</summary>
        void FlushReply()
        {
            if (pendingReplies.Count == 0 || Actor.IsSpeakingNow || Actor.PlayerDistance > 15f) return;
            var kind = pendingReplies[0];
            pendingReplies.RemoveAt(0);
            string line = DoneLine(kind);
            if (director.Library.Lines.Contains(line)) Actor.Say(line, out _);
        }

        /// <summary>08:00 (day_tick) or the panel: completed lines leave the board, open ones stay.</summary>
        public void ClearDoneNow()
        {
            int n = Board.ClearDone();
            if (n > 0) { RefreshView(); Debug.Log($"[Social] board: {n} completed line(s) cleared.", this); }
        }

        public void ClearBoard()
        {
            Board.Clear();
            pendingReplies.Clear();
            RefreshView();
        }

        void EnsureView()
        {
            if (View != null) return;
            if (Time.unscaledTime < nextViewScan) return;
            nextViewScan = Time.unscaledTime + 3f;
            View = FindFirstObjectByType<TaskBoardView>(FindObjectsInactive.Include);
            if (View != null) RefreshView();
        }

        internal void RestoreBoardDay(int day)
        {
            lastDayRefresh = day;
            RefreshView();
        }

        public void RefreshViewNow() => RefreshView();

        void RefreshView()
        {
            if (View == null) return;
            if (Fixed.Active) View.ShowText(BoardTaskText.Format(Fixed.Entries));
            else View.Show(Board.Entries, Board.Capacity);
        }

        /// <summary>U-B: the key watch takes her over: a running find / check / stalk ends at once (its routine hold is released here).</summary>
        public void Yield(string why)
        {
            if (Current != Mode.None) EndSession(true, why);
        }

        // ------------------------------------------------------------------ debug entries (panel)

        bool CanForce(out string why)
        {
            why = null;
            if (!Ready) why = "not ready";
            else if (Current != Mode.None) why = "a session is running";
            else if (director.Core.Story.IsActive) why = "a story task is active";
            else if (director.Core.Chase.IsActive) why = "a chase is running";
            else if (director.MainLine != null && director.MainLine.Logic.Tea.Active) why = "the tea is running";
            else if (!Actor.IsReady) why = "body not ready";
            return why == null;
        }

        public void ForceFind() { if (CanForce(out var why)) { Timers.ScheduleFind(S, director.State.Get(NpcStat.Affection), Rand()); StartSession(Mode.Find); } else Debug.Log($"[Social] force find ignored: {why}.", this); }
        public void ForceCheck() { if (CanForce(out var why)) { Timers.ScheduleCheck(S, director.State.CheckP, Rand()); StartSession(Mode.Check); } else Debug.Log($"[Social] force check ignored: {why}.", this); }
        public void ForceStalk() { if (CanForce(out var why)) { Timers.ScheduleFind(S, director.State.Get(NpcStat.Affection), Rand()); StartSession(Mode.Stalk); } else Debug.Log($"[Social] force stalk ignored: {why}.", this); }

        // ------------------------------------------------------------------ debug text (F1 overlay / panel)

        public string Describe()
        {
            var sb = new StringBuilder();
            sb.Append("find ").Append(Left(Timers.FindLeft)).Append(" · check ").Append(Left(Timers.CheckLeft));
            sb.Append(" · ").Append(Current == Mode.None ? "idle (" + lastBusy + ")" : "<b>" + Current + "</b> " + phase);
            if (Current == Mode.Stalk && Stalk != null)
                sb.Append(" · seen ").Append(Stalk.SeenFor.ToString("0.0")).Append('/').Append(S.stalkSeenSeconds.ToString("0.0")).Append(" s · ")
                  .Append(Stalk.Elapsed.ToString("0")).Append('/').Append(S.stalkMaxSeconds.ToString("0")).Append(" s");
            if (Fixed.Active)
            {
                sb.Append("\nfixed board (Day ").Append(Fixed.Day).Append(')');
                foreach (var e in Fixed.Entries) sb.Append(" · ").Append(e.Done ? "<color=#8f8>" + CommissionBoardText.Check + "</color> " : "").Append(BoardTaskText.Line(e));
                return sb.ToString();
            }
            sb.Append("\nboard ").Append(Board.Entries.Count).Append('/').Append(Board.Capacity).Append(" (").Append(Board.ActiveCount).Append(" open)");
            foreach (var e in Board.Entries) sb.Append(" · ").Append(e.Done ? "<color=#8f8>" + CommissionBoardText.Check + "</color> " : "").Append(e.Def.Label);
            return sb.ToString();
        }

        static string Left(double seconds) => double.IsInfinity(seconds) ? "-" : Math.Max(0.0, seconds).ToString("0") + " s";
    }
}
