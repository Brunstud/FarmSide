using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// INpcActor for a real NPC: wraps NPCMotor (walking / facing), NPCGaze (looking), NpcLinePlayer (lines)
    /// and NPCFollowPlayer (the follow behaviour). Put it on the NPC root next to NPCMotor.
    ///
    /// Behaviour rule ("one behaviour at a time"): while the story owns the NPC, NPCFollowPlayer is disabled
    /// and this component sets / clears the motor goal, face target and gaze target. "follow on" clears them
    /// and enables NPCFollowPlayer; any later movement / face / look command disables it again.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NPCMotor))]
    public partial class NpcActor : MonoBehaviour, INpcActor, IGaitActor, ILeadActor, IInnerVoice, IWarpActor, IWaypointActor,
        ITalkDistanceActor, IPointQuery, IViaGoalActor, IDebugBodyActor, ILeadTuningActor, IDoorTraversalActor, ILeadRouteEstimator
    {
        /// <summary>Patch J + V0.5: global lead tuning from NPCMotor.tuning; 0 = field not initialised in an old instance.</summary>
        public float LeadWaitDistance => motor != null ? motor.tuning.leadWaitDistance : 0f;
        public float LeadResumeDistance => motor != null ? motor.tuning.leadResumeDistance : 0f;
        public float LeadMinPersonalSpace => motor != null ? motor.tuning.leadMinPersonalSpace : 0f;
        public float LeadChatFirstDelay => motor != null ? motor.tuning.leadChatFirstDelay : -1f;
        public float LeadChatMinSeconds => motor != null ? motor.tuning.leadChatMinSeconds : 0f;
        public float LeadChatMaxSeconds => motor != null ? motor.tuning.leadChatMaxSeconds : 0f;
        public float LeadChatMinRouteSeconds => motor != null ? motor.tuning.leadChatMinRouteSeconds : -1f;
        public bool IsTraversingDoorway => motor != null && motor.IsTraversingDoorway;

        [Header("Wiring (auto-filled from this GameObject when empty)")]
        public NPCMotor motor;
        public NPCGaze gaze;
        public NPCFollowPlayer follow;
        public NpcLinePlayer linePlayer;
        public ActivityLabel activityLabel;

        [Header("Story control")]
        [Tooltip("Disable NPCFollowPlayer on Start so the story owns the body.")]
        public bool takeControlOnStart = true;

        [Header("Arrival")]
        [Tooltip("Extra slack (m) on top of the stop distance: the stop clip may end a little short or long.")]
        public float arriveTolerance = 0.6f;
        [Tooltip("Not moving and not arrived for this long = stuck (reported as unreachable).")]
        public float stuckSeconds = 4f;
        [Tooltip("After reaching a point, wait at most this long for the turn toward the point's forward (capped by NpcStatsConfig > Dialogue Pacing > turnWait).")]
        public float faceSettleSeconds = 2.5f;
        [Tooltip("Re-plan interval (s) while approaching the (moving) player.")]
        public float approachRepath = 0.3f;

        [Header("Activity label")]
        public float labelHeight = 2.05f;
        [Tooltip("Activity name -> label text. Unknown names show the name itself.")]
        public List<ActivityName> activityNames = new List<ActivityName>
        {
            new ActivityName("water", "Watering"), new ActivityName("cook", "Cooking"), new ActivityName("sweep", "Sweeping"),
            new ActivityName("feed", "Feeding"), new ActivityName("harvest", "Harvesting"), new ActivityName("eat", "Eating"),
            new ActivityName("sleep", "Sleeping"), new ActivityName("read", "Reading"), new ActivityName("wash", "Washing"),
            new ActivityName("rest", "Resting"), new ActivityName("plant", "Planting"), new ActivityName("clean", "Cleaning"),
        };

        [Serializable]
        public struct ActivityName
        {
            public string name;
            public string label;
            public ActivityName(string n, string l) { name = n; label = l; }
        }

        /// <summary>Line table used by Say (set by StoryRunner).</summary>
        public LineTable Lines { get; set; }

        public bool IsReady => motor != null && motor.IsReady;
        public double Now => Time.timeAsDouble;
        public MoveStatus MoveStatus => status;
        public bool IsArrived => status == MoveStatus.Arrived;
        public bool IsFollowing => follow != null && follow.enabled;

        /// <summary>Activity currently shown (null = none).</summary>
        public string CurrentActivity { get; private set; }

        // ---- P2 ----

        [Header("P2")]
        [Tooltip("Stop distance for 'approach player' without a distance. NpcDirector drives it from affection and control (P1-a patch).")]
        public float defaultApproachDistance = 1.5f;
        [Tooltip("P1-a patch: 0 = stop wherever she reaches the talk distance; 1 = come round to stand right in front of the " +
                 "player's face. NpcDirector drives it from control above 40.")]
        [Range(0f, 1f)] public float approachFrontal;

        /// <summary>activities.csv (labels and animator tags), set by NpcDirector. Falls back to activityNames.</summary>
        public ActivityTable Activities { get; set; }

        /// <summary>Humming (good mood): adds a note to the activity label.</summary>
        public bool Humming
        {
            get => humming;
            set
            {
                if (humming == value) return;
                humming = value;
                RefreshLabel();
            }
        }

        /// <summary>True while a line started by this actor is playing.</summary>
        public bool IsSpeakingNow => speakingHandle != 0 && IsSpeaking(speakingHandle);

        bool humming;
        string faceTargetName, lookTargetName, labelText;

        enum GoalKind { None, Point, Position, Player }

        GoalKind goal;
        string goalPoint;
        bool goalVia;
        Vector3 goalPosition;
        float goalStop;
        bool issued;
        // P1-a patch: approach target in front of the player (frontal approach), valid while frontalIssued.
        bool frontalIssued;
        Vector3 frontalSpot;
        const float FrontalStop = 0.15f;
        MoveStatus status = MoveStatus.Idle;
        float nextRepath, reachedAt = -1f;


        int lastHandle, speakingHandle;
        float fallbackSpeechEnd = -1f;

        Transform playerHead;
        CharacterController playerRig;
        readonly Vector3[] corners = new Vector3[32];
        static readonly Regex TagRegex = new Regex(@"\[[^\]]*\]");

        void Awake()
        {
            if (motor == null) motor = GetComponent<NPCMotor>();
            if (gaze == null) gaze = GetComponent<NPCGaze>();
            if (follow == null) follow = GetComponent<NPCFollowPlayer>();
            if (linePlayer == null) linePlayer = GetComponent<NpcLinePlayer>();
        }

        // Start (not Awake): every Awake / OnEnable has run, so NPCFollowPlayer.OnDisable can safely clear the motor.
        void Start()
        {
            if (takeControlOnStart) TakeControl();
        }

        /// <summary>Story owns the body: switch the follow behaviour off.</summary>
        public void TakeControl()
        {
            if (follow != null && follow.enabled)
            {
                follow.enabled = false;
                StoryLog.Info($"[Story] {name}: story takes control (NPCFollowPlayer disabled).");
            }
        }

        // ------------------------------------------------------------------ player

        bool FindPlayer()
        {
            if (playerHead != null) return true;
            var cam = Camera.main;
            if (cam == null) return false;
            playerHead = cam.transform;
            playerRig = playerHead.GetComponentInParent<CharacterController>();
            return true;
        }

        Transform PlayerHead => FindPlayer() ? playerHead : null;

        /// <summary>Player feet: XR rig / CharacterController root height under the head.</summary>
        Vector3 PlayerFeet()
        {
            Vector3 head = playerHead.position;
            if (playerRig != null) return new Vector3(head.x, playerRig.transform.position.y, head.z);
            if (Physics.Raycast(head, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return head + Vector3.down * 1.5f;
        }

        public float PlayerDistance
        {
            get
            {
                if (!FindPlayer()) return float.PositiveInfinity;
                Vector3 d = playerHead.position - transform.position;
                d.y = 0f;
                return d.magnitude;
            }
        }

        // ------------------------------------------------------------------ movement

        void ReleaseFollow(string why)
        {
            if (follow != null && follow.enabled)
            {
                follow.enabled = false;   // its OnDisable clears motor goal / face / gaze
                faceTargetName = null;
                lookTargetName = null;
                StoryLog.Info($"[Story] {name}: follow off ({why}).");
            }
        }

        bool postEndingControl;

        internal void SetPostEndingControl() => postEndingControl = true;

        void SetGoal(GoalKind kind)
        {
            CancelSeatWalk();   // N2: a new command while she walks to a seat
            EnsureOnstage("story movement");   // P1-b
            ReleaseFollow("story movement");
            if (postEndingControl && !motor.CanNavigate)
            {
                // Stationary performances still deliver the remaining reaction steps.
                StopMoving();
                status = MoveStatus.Arrived;
                return;
            }
            goal = kind;
            issued = false;
            status = MoveStatus.Moving;
            reachedAt = -1f;
            nextRepath = 0f;
            Issue();
        }

        /// <summary>M1-lite (IViaGoalActor): the next GoToPoint is a waypoint she passes without stopping (lead via).</summary>
        public bool NextGoalIsVia { get; set; }

        public void GoToPoint(string pointId)
        {
            goalVia = NextGoalIsVia;
            NextGoalIsVia = false;
            goalPoint = pointId;
            if (StoryPointPlacement.ResolvePoint(pointId) == null)
            {
                Debug.LogWarning($"[Story] {name}: NPCPoint '{pointId}' not found.", this);
                ReleaseFollow("story movement");
                StopMoving();
                status = MoveStatus.Unreachable;
                return;
            }
            SetGoal(GoalKind.Point);
        }

        public void GoToPosition(Vector3 position, float stopDistance)
        {
            goalPosition = position;
            goalStop = Mathf.Max(0f, stopDistance);
            goalMoving = false;
            SetGoal(GoalKind.Position);
        }

        bool goalMoving;

        /// <summary>
        /// D3-B (chase): walk toward a moving goal (the player's last-seen position, re-issued every 0.2 s). Not a
        /// behaviour point: no settle, no final turn; the motor treats it like a follow goal.
        /// </summary>
        public void GoToMovingPosition(Vector3 position, float stopDistance)
        {
            bool continuing = goal == GoalKind.Position && goalMoving && issued;
            goalPosition = position;
            goalStop = Mathf.Max(0f, stopDistance);
            goalMoving = true;
            if (continuing) { Issue(); return; }
            ForceStand();   // N2: the chase never waits for a get-up clip
            SetGoal(GoalKind.Position);
        }

        /// <summary>R2-P1 (seek): the talk distance NpcDirector writes every frame (defaultApproachDistance).</summary>
        public float TalkDistance => defaultApproachDistance;

        public void Approach(string target, float distance)
        {
            if (target != "player") Debug.LogWarning($"[Story] {name}: approach '{target}' not supported, approaching the player.", this);
            goalStop = distance < 0f ? defaultApproachDistance : distance;   // negative = talk distance (P2)
            SetGoal(GoalKind.Player);
        }

        public void StopMoving()
        {
            CancelSeatWalk();   // N2
            goal = GoalKind.None;
            status = MoveStatus.Idle;
            if (motor != null) motor.Stop();
        }

        /// <summary>Send the goal to the motor. Waits (stays Moving) while the motor is not on the NavMesh yet.</summary>
        void Issue()
        {
            if (!motor.IsReady) return;
            if (!ReadyToWalk()) return;   // B2: sitting / lying -> stand up first, issue afterwards
            bool ok;
            switch (goal)
            {
                case GoalKind.Point: ok = motor.GoTo(goalPoint, goalVia); break;
                case GoalKind.Position: ok = goalMoving ? motor.GoToMoving(goalPosition, goalStop) : motor.GoTo(goalPosition, goalStop, true); break;
                case GoalKind.Player:
                    if (!FindPlayer()) { status = MoveStatus.Unreachable; return; }
                    frontalIssued = approachFrontal > 0.01f && FrontalSpot(out frontalSpot);
                    ok = frontalIssued ? motor.GoTo(frontalSpot, FrontalStop) : motor.GoTo(PlayerFeet(), goalStop);
                    nextRepath = Time.time + approachRepath;
                    break;
                default: return;
            }
            issued = true;
            if (!ok)
            {
                if (postEndingControl && !motor.NavigationFailed)
                {
                    StopMoving();
                    status = MoveStatus.Arrived;
                }
                else status = MoveStatus.Unreachable;
            }
        }

        void Update()
        {
            if (goal == GoalKind.None || motor == null) return;
            if (!motor.IsReady) { status = MoveStatus.Moving; return; }
            if (!issued) { Issue(); if (!issued) return; }

            if (motor.NavigationFailed) { status = MoveStatus.Unreachable; return; }
            if (goal == GoalKind.Player && Time.time >= nextRepath)
            {
                // Player already close enough: done without walking (frontal approach: once in front of the player).
                if (!motor.TraversalPending && PlayerDistance <= goalStop + 0.05f && !motor.IsMoving && (!frontalIssued || NearFrontalSpot())) { Arrive(); return; }
                Issue();
            }

            var agent = motor.Agent;
            if (agent == null || !agent.isActiveAndEnabled) return;
            if (agent.pathPending) return;

            if (!agent.isOnNavMesh || (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete))
            { status = MoveStatus.Unreachable; return; }
            bool close = IsClose(agent);
            if (close && !motor.IsMoving)
            {
                if (goal == GoalKind.Point && !FacingPoint())
                {
                    if (reachedAt < 0f) reachedAt = Time.time;
                    if (Time.time - reachedAt < Mathf.Min(faceSettleSeconds, DialoguePacing.Current.turnWait)) { status = MoveStatus.Moving; return; }
                }
                Arrive();
                return;
            }

            status = motor.NavigationFailed ? MoveStatus.Unreachable : MoveStatus.Moving;
        }

        void Arrive()
        {
            goal = GoalKind.None;
            status = MoveStatus.Arrived;
        }

        /// <summary>
        /// P1-a patch: where to stand when approaching with approachFrontal &gt; 0: goalStop from the player's feet, in a
        /// direction between "from the player towards her" (0) and "straight ahead of the player's face" (1); on the NavMesh.
        /// </summary>
        bool FrontalSpot(out Vector3 spot)
        {
            spot = default;
            Vector3 feet = PlayerFeet();
            Vector3 toHer = transform.position - feet;
            toHer.y = 0f;
            Vector3 ahead = playerHead.forward;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 1e-4f) return false;
            ahead.Normalize();
            Vector3 dir = toHer.sqrMagnitude > 1e-4f
                ? Vector3.Slerp(toHer.normalized, ahead, Mathf.Clamp01(approachFrontal)) : ahead;
            if (!NavMesh.SamplePosition(feet + dir.normalized * goalStop, out var hit, 0.6f, NavMesh.AllAreas)) return false;
            spot = hit.position;
            return true;
        }

        bool NearFrontalSpot()
        {
            Vector3 d = frontalSpot - transform.position;
            d.y = 0f;
            return d.magnitude <= Mathf.Max(arriveTolerance, FrontalStop + 0.35f);
        }

        bool IsClose(NavMeshAgent agent)
        {
            if (motor != null && (motor.TraversalPending || motor.NavigationFailed)) return false;   // P3: on the way to door_in, not at the goal yet
            if (goal == GoalKind.Player && frontalIssued)
            {
                // Frontal approach: arrived when standing on the spot in front of the player.
                float frontalLimit = FrontalStop + Mathf.Max(arriveTolerance, motor.brakeDistance + motor.RestartMargin + 0.05f);
                return agent.hasPath ? PathRemaining(agent) <= frontalLimit : NearFrontalSpot();
            }
            var floorPoint = goal == GoalKind.Point ? StoryPointPlacement.ResolvePoint(goalPoint) : null;
            if (floorPoint != null && Mathf.Abs(floorPoint.position.y - transform.position.y) > 0.5f) return false;
            if (goal == GoalKind.Position && Mathf.Abs(goalPosition.y - transform.position.y) > 0.5f) return false;
            // M1-lite patch: she braked for this point, stands still and the motor will not restart (arrival latch).
            if ((goal == GoalKind.Point || goal == GoalKind.Position) && motor.ArrivalLatched) return true;
            float stop = goal == GoalKind.Point ? 0.1f : goalStop;
            // NPCMotor never starts walking when the goal is within brakeDistance + restartMargin, so anything
            // inside that band must count as arrived or the step would wait forever.
            float limit = stop + Mathf.Max(arriveTolerance, motor.brakeDistance + motor.RestartMargin + 0.05f);
            if (agent.hasPath) return PathRemaining(agent) <= limit;

            Vector3 target;
            switch (goal)
            {
                case GoalKind.Point:
                    var p = StoryPointPlacement.ResolvePoint(goalPoint);
                    if (p == null) return false;
                    target = p.position;
                    break;
                case GoalKind.Position: target = goalPosition; break;
                case GoalKind.Player: return PlayerDistance <= limit;
                default: return false;
            }
            Vector3 d = target - transform.position;
            d.y = 0f;
            return d.magnitude <= limit;
        }

        bool FacingPoint()
        {
            var p = StoryPointPlacement.ResolvePoint(goalPoint);
            if (p == null) return true;
            Vector3 f = p.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) return true;
            // M1-lite #009: the motor turns her to the final facing itself (capped speed, snap after 0.8 s standing).
            return motor.FinalFacingSettled;
        }

        float PathRemaining(NavMeshAgent agent)
        {
            float r = agent.remainingDistance;
            if (!float.IsInfinity(r) && !float.IsNaN(r)) return r;
            int n = agent.path.GetCornersNonAlloc(corners);
            float sum = 0f;
            Vector3 prev = transform.position;
            for (int i = 0; i < n; i++) { sum += Vector3.Distance(prev, corners[i]); prev = corners[i]; }
            return sum;
        }

        // ------------------------------------------------------------------ face / look

        Transform ResolveTarget(string target, string verb)
        {
            if (target == "player") return PlayerHead;
            if (target == "none" || string.IsNullOrEmpty(target)) return null;
            if (NPCPoint.All.TryGetValue(target, out var p)) return p.transform;
            if (StoryPointPlacement.All.ContainsKey(target))
            {
                var placed = StoryPointPlacement.ResolvePoint(target, requireConfiguredPlacement: true);
                if (placed == null) StoryLog.Info($"[Story] {name}: {verb} '{target}': unplaced or unconfirmed, skipped.");
                return placed;
            }
            if (target.StartsWith(Steps.TargetNames.ObjectPrefix, StringComparison.Ordinal))   // S5: a scene object by name; not there = quietly nothing
            {
                var go = GameObject.Find(target.Substring(Steps.TargetNames.ObjectPrefix.Length));
                // O2: a story point (e.g. grave_sora_focus) that is still at the origin or not confirmed counts as missing: no turn of the head
                if (go != null && go.TryGetComponent<StoryPointPlacement>(out var placement) &&
                    (!placement.Configured || go.transform.position.sqrMagnitude < 1e-4f)) go = null;
                if (go == null) StoryLog.Info($"[Story] {name}: {verb} '{target}': no such object, skipped.");
                return go != null ? go.transform : null;
            }
            Debug.LogWarning($"[Story] {name}: {verb} target '{target}' not found (player / none / NPCPoint id).", this);
            return null;
        }

        public void Face(string target)
        {
            ReleaseFollow("story face");
            var t = ResolveTarget(target, "face");
            motor.SetFaceTarget(t);
            faceTargetName = t != null ? target : null;
        }

        public void Look(string target)
        {
            ReleaseFollow("story look");
            if (gaze == null) return;
            var t = ResolveTarget(target, "look");
            if (t != null) gaze.LookAt(t);
            else gaze.Clear();
            lookTargetName = t != null ? target : null;
        }

        /// <summary>Session E (Ending B cellar): look at any transform (e.g. a spot on the floor in front of her).</summary>
        public void LookAt(Transform target)
        {
            ReleaseFollow("story look");
            if (gaze == null) return;
            if (target != null) gaze.LookAt(target);
            else gaze.Clear();
            lookTargetName = target != null ? target.name : null;
        }

        // ------------------------------------------------------------------ speech

        public bool Say(string lineId, out int handle)
        {
            handle = 0;
            if (Lines == null || !Lines.TryGet(lineId, out var line))
            {
                Debug.LogWarning($"[Story] {name}: unknown line id '{lineId}'.", this);
                return false;
            }

            // Manual audio takes precedence over explicit and generated clips.
            AudioClip clip = StoryAudioPaths.LoadManualById(lineId);
            if (clip == null && !string.IsNullOrEmpty(line.Audio))
            {
                clip = StoryAudioPaths.LoadResource(line.Audio);
                if (clip == null) Debug.LogWarning($"[Story] audio '{line.Audio}' for line '{lineId}' not found under Resources; trying StoryAudio/{lineId}.", this);
            }
            if (clip == null) clip = StoryAudioPaths.LoadById(lineId);

            handle = ++lastHandle;
            speakingHandle = handle;
            StoryLog.Info($"[Story]   say {lineId} ({line.Speaker}): {line.Text}");
            // V1.0: the BGM ducking follows the voice itself (NpcLinePlayer.BeginVoice / EndVoice), so a cut line never leaves the music down

            if (linePlayer != null && linePlayer.isActiveAndEnabled)
            {
                fallbackSpeechEnd = -1f;
                linePlayer.Play(clip, line.Text, lineId);
            }
            else
            {
                string plain = TagRegex.Replace(line.Text ?? "", "");
                fallbackSpeechEnd = Time.time + (clip != null ? clip.length + DialoguePacing.Current.AudioTail : DialoguePacing.Current.TextSeconds(plain));
            }
            return true;
        }

        public bool IsSpeaking(int handle)
        {
            if (handle == 0 || handle != speakingHandle) return false;
            if (fallbackSpeechEnd >= 0f) return Time.time < fallbackSpeechEnd;
            return linePlayer != null && linePlayer.IsPlaying;
        }

        public void StopSpeaking()
        {
            speakingHandle = 0;
            fallbackSpeechEnd = -1f;
            if (linePlayer != null && linePlayer.IsPlaying) linePlayer.Stop();
        }

        public void PlayAction(string tag)
        {
            StoryLog.Info($"[Story]   anim {tag}");
            if (RouteLegacyPoseTag(tag)) return;   // B2: anim sit / lie / stand = pose (backward compatible)
            if (linePlayer != null) linePlayer.onAction.Invoke(tag);
            if (!TryPlayAnimation(tag) && string.Equals(tag, "waveleft", StringComparison.OrdinalIgnoreCase))
                TryPlayAnimation("nod");   // S5: no WaveLeft state yet (Add Poses To Locomotion Animator) = a nod if there is one, and the line's smile
        }

        // ------------------------------------------------------------------ activity / follow

        public void BeginActivity(string activity, float seconds)
        {
            CurrentActivity = activity;
            if (activityLabel == null)
            {
                var go = new GameObject("ActivityLabel");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, labelHeight, 0f);
                activityLabel = go.AddComponent<ActivityLabel>();
            }
            labelText = ActivityText(activity);   // P1: plain English label in the subtitle font, e.g. "Cooking…"
            activityLabel.Show(LabelWithHumming(), seconds);
            if (Activities != null && Activities.TryGet(activity, out var def)) TryPlayAnimation(def.AnimTag);
        }

        public void EndActivity()
        {
            CurrentActivity = null;
            labelText = null;
            if (activityLabel != null) activityLabel.Hide();
        }

        string ActivityText(string activity)
        {
            if (Activities != null && Activities.TryGet(activity, out var def) && !string.IsNullOrEmpty(def.Label)) return def.Label;
            foreach (var a in activityNames)
                if (a.name == activity) return a.label;
            return activity;
        }

        public void SetFollow(bool on)
        {
            if (follow == null)
            {
                Debug.LogWarning($"[Story] {name}: no NPCFollowPlayer, 'follow {(on ? "on" : "off")}' ignored.", this);
                return;
            }
            if (on)
            {
                EnsureOnstage("follow on");   // P1-b
                // Hand the body over: clear what the story owns, then let the behaviour take it.
                CancelSeatWalk();   // N2
                if (pose != NpcPose.Stand && !poseChanging) SetPose(NpcPose.Stand, null);
                goal = GoalKind.None;
                status = MoveStatus.Idle;
                motor.Stop();
                motor.SetFaceTarget(null);
                if (gaze != null) gaze.Clear();
                faceTargetName = null;
                lookTargetName = null;
                follow.enabled = true;
                StoryLog.Info($"[Story] {name}: follow on.");
            }
            else
            {
                ReleaseFollow("follow off");
            }
        }

        // ------------------------------------------------------------------ P3b: path distance, warping

        NavMeshPath playerPath;
        float pathDistance, pathDistanceAt = -10f;

        /// <summary>
        /// Walking distance to the player (NavMesh path from the agent), refreshed every 0.25 s.
        /// Falls back to the straight line when there is no path (no player, not on the NavMesh, partial path).
        /// </summary>
        public float PlayerPathDistance
        {
            get
            {
                if (!FindPlayer()) return float.PositiveInfinity;
                if (Time.time - pathDistanceAt < 0.25f) return pathDistance;
                pathDistanceAt = Time.time;
                float straight = PlayerDistance;
                pathDistance = straight;

                var agent = motor != null && motor.IsReady ? motor.Agent : null;
                if (agent == null || !agent.isOnNavMesh) return pathDistance;
                if (!NavMesh.SamplePosition(PlayerFeet(), out var hit, 2f, NavMesh.AllAreas)) return pathDistance;
                if (playerPath == null) playerPath = new NavMeshPath();
                if (!agent.CalculatePath(hit.position, playerPath) || playerPath.status != NavMeshPathStatus.PathComplete) return pathDistance;

                int n = playerPath.GetCornersNonAlloc(corners);
                if (n < 2 || n >= corners.Length) return pathDistance;   // no / truncated path: keep the straight line
                float sum = 0f;
                for (int i = 1; i < n; i++) sum += Vector3.Distance(corners[i - 1], corners[i]);
                pathDistance = Mathf.Max(straight, sum);
                return pathDistance;
            }
        }

        /// <summary>
        /// Teleport to (the nearest NavMesh point to) position and face yawDegrees. Stops the current movement.
        /// Used by loading a save and by "appear behind player".
        /// </summary>
        public bool WarpTo(Vector3 position, float yawDegrees) => WarpTo(position, yawDegrees, WarpContext.Pending);

        /// <summary>N1: same, with the reason NpcTeleport checks against the whitelist.</summary>
        public bool WarpTo(Vector3 position, float yawDegrees, WarpReason reason)
        {
            if (motor == null || motor.Agent == null) return false;
            ForceStand();   // B2: a teleport ends any pose at once
            if (!NavMesh.SamplePosition(position, out var hit, 2.5f, NavMesh.AllAreas))
            {
                Debug.LogWarning($"[Story] {name}: no NavMesh near {position}, warp skipped.", this);
                return false;
            }
            StopMoving();
            // NPCMotor places itself on the NavMesh once it is ready (it samples around transform.position), so moving the
            // transform is enough before that; afterwards the agent is warped too.
            NpcTeleport.Warp(transform, motor.Agent.isOnNavMesh ? motor.Agent : null, hit.position, Quaternion.Euler(0f, yawDegrees, 0f), reason);
            return true;
        }

        /// <summary>A spot 'distance' metres behind the player (opposite to where the head looks), on the NavMesh; she then faces the player.</summary>
        public bool AppearBehindPlayer(float distance)
        {
            if (!FindPlayer()) return false;
            Vector3 back = -playerHead.forward;
            back.y = 0f;
            if (back.sqrMagnitude < 1e-4f) back = -(playerRig != null ? playerRig.transform.forward : playerHead.root.forward);
            back.y = 0f;
            back.Normalize();

            Vector3 feet = PlayerFeet();
            Vector3 spot = feet + back * Mathf.Max(0.3f, distance);
            float yaw = Quaternion.LookRotation(feet - spot, Vector3.up).eulerAngles.y;
            if (!WarpTo(spot, yaw, WarpReason.AppearBehind)) return false;

            ReleaseFollow("appear");
            if (motor != null) motor.SetFaceTarget(playerHead);
            faceTargetName = "player";
            StoryLog.Info($"[Story] {name}: appears {distance:0.0} m behind the player.");
            return true;
        }

        // ------------------------------------------------------------------ P2: body snapshot / animation

        // ------------------------------------------------------------------ P0: player's inner voice (think)

        bool innerVoiceConfigured;

        public bool Think(string lineId, out int handle)
        {
            handle = 0;
            if (Lines == null || !Lines.TryGet(lineId, out var line))
            {
                Debug.LogWarning($"[Story] {name}: unknown inner-voice line id '{lineId}'.", this);
                return false;
            }
            var caption = KuriSubtitle.PlayerVoiceSubtitle.Instance;
            if (!innerVoiceConfigured)
            {
                // Same English style and fonts as her own subtitles; the colour stays the inner-voice blue.
                innerVoiceConfigured = true;
                var own = linePlayer != null ? linePlayer.subtitles : null;
                if (own != null) caption.Configure(own.StyleFor(KuriSubtitle.SubtitleLanguage.En), own.FontSet);
            }
            string text = TagRegex.Replace(line.Text ?? "", "").Trim();
            handle = caption.Speak(text);
            StoryLog.Info($"[Story]   think {lineId}: {text}");
            return handle != 0;
        }

        public bool IsThinking(int handle) => KuriSubtitle.PlayerVoiceSubtitle.Exists && KuriSubtitle.PlayerVoiceSubtitle.Instance.IsShowing(handle);

        // ------------------------------------------------------------------ B1 patch: warp

        readonly RaycastHit[] viewHits = new RaycastHit[16];

        /// <summary>True when the world point is in the player's view cone (55 degrees) and no collider blocks the line of sight.</summary>
        bool InPlayerView(Vector3 world)
        {
            var head = playerHead.position;
            if (!ViewCone.Contains(head, playerHead.forward, world)) return false;
            Vector3 to = world - head;
            float distance = to.magnitude;
            if (distance < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(head, to / distance, viewHits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var other = viewHits[i].collider.transform;
                if (other.IsChildOf(transform)) continue;                                  // her own body
                if (playerRig != null && other.IsChildOf(playerRig.transform)) continue;   // the player's own rig
                return false;                                                              // something is in the way
            }
            return true;
        }

        /// <summary>R2-P1 (goto ... optional): the NPCPoint exists, is active, is not at the origin and (when it has a
        /// StoryPointPlacement) its placement is confirmed.</summary>
        public bool IsPointPlaced(string pointId)
        {
            var point = StoryPointPlacement.ResolvePoint(pointId);
            if (point == null) return false;
            if (point.position.sqrMagnitude < 1e-4f) return false;
            var placement = point.GetComponent<StoryPointPlacement>();
            return placement == null || placement.Configured;
        }

        public bool IsOutOfPlayerView(string pointId)
        {
            if (!FindPlayer()) return true;
            const float chest = 1.0f;   // aim at the torso, not the feet
            // P1-b: while offstage she is invisible, so only the target point matters.
            if (!offstage && InPlayerView(transform.position + Vector3.up * chest)) return false;
            var point = StoryPointPlacement.ResolvePoint(pointId);
            if (point != null && InPlayerView(point.position + Vector3.up * chest)) return false;
            return true;
        }

        public bool WarpToPoint(string pointId, bool facePlayer) => WarpToPoint(pointId, facePlayer, WarpContext.Pending);

        /// <summary>N1: same, with the reason NpcTeleport checks against the whitelist (the story steps pass it via WarpContext).</summary>
        public bool WarpToPoint(string pointId, bool facePlayer, WarpReason reason)
        {
            var point = StoryPointPlacement.ResolvePoint(pointId);
            if (point == null)
            {
                Debug.LogWarning($"[Story] {name}: NPCPoint '{pointId}' not found, warp skipped.", this);
                return false;
            }
            if (!WarpTo(point.position, point.eulerAngles.y, reason)) return false;
            ReleaseFollow("warp");
            if (facePlayer) Face("player");
            else Face("none");   // the point's forward is already applied; do not keep turning toward an old target
            StoryLog.Info($"[Story] {name}: warped to '{pointId}'{(facePlayer ? " facing the player" : "")}.");
            return true;
        }

        // ------------------------------------------------------------------ P0: lead query

        NavMeshPath leadPath;
        string leadPoint;
        float leadDistance = float.PositiveInfinity, leadDistanceAt = -10f;

        /// <summary>R1 ("lead ... via"): horizontal distance from her to an NPCPoint; +Infinity when the point is unknown.</summary>
        public float DistanceToPoint(string pointId)
        {
            var point = StoryPointPlacement.ResolvePoint(pointId);
            if (point == null)
                return float.PositiveInfinity;
            if (motor && goal == GoalKind.Point && goalPoint == pointId && (motor.TraversalPending || motor.NavigationFailed))
                return float.PositiveInfinity;
            return Vector3.Distance(point.position, transform.position);
        }

        /// <summary>V0.5: estimate travel seconds across one or more chained lead waypoints (returns +Infinity when unknown).</summary>
        public float EstimateLeadSeconds(IReadOnlyList<string> pointIds, bool run)
        {
            if (pointIds == null || pointIds.Count == 0) return float.PositiveInfinity;
            float total = 0f;
            Vector3 from = transform.position;
            bool any = false;
            for (int i = 0; i < pointIds.Count; i++)
            {
                var p = StoryPointPlacement.ResolvePoint(pointIds[i]);
                if (p == null) continue;
                any = true;
                Vector3 to = p.position;
                Vector3 delta = to - from;
                delta.y = 0f;
                total += delta.magnitude;
                from = to;
            }
            if (!any) return float.PositiveInfinity;
            float speed = motor != null ? (run ? motor.runAgentSpeed * motor.runSpeed : motor.walkSpeed) : 1.2f;
            return total / Mathf.Max(0.2f, speed);
        }

        /// <summary>Walking distance from the player's feet to an NPCPoint (refreshed every 0.25 s); +Infinity when unknown.</summary>
        public float PlayerPathDistanceTo(string pointId)
        {
            var point = FindPlayer() ? StoryPointPlacement.ResolvePoint(pointId) : null;
            if (point == null)
                return float.PositiveInfinity;
            if (pointId == leadPoint && Time.time - leadDistanceAt < 0.25f) return leadDistance;
            leadPoint = pointId;
            leadDistanceAt = Time.time;
            leadDistance = float.PositiveInfinity;

            var agent = motor != null ? motor.Agent : null;
            var filter = new NavMeshQueryFilter
            {
                agentTypeID = agent != null ? agent.agentTypeID : 0,
                areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas,
            };
            if (!NavMesh.SamplePosition(PlayerFeet(), out var from, 2f, filter) ||
                !NavMesh.SamplePosition(point.position, out var to, 2f, filter)) return leadDistance;
            if (leadPath == null) leadPath = new NavMeshPath();
            if (!NavMesh.CalculatePath(from.position, to.position, filter, leadPath) || leadPath.status != NavMeshPathStatus.PathComplete)
                return leadDistance;
            int n = leadPath.GetCornersNonAlloc(corners);
            if (n < 2 || n >= corners.Length) return leadDistance;
            float sum = 0f;
            for (int i = 1; i < n; i++) sum += Vector3.Distance(corners[i - 1], corners[i]);
            leadDistance = sum;
            return leadDistance;
        }

        // ------------------------------------------------------------------ P0: gait

        public NpcGait Gait => motor == null ? NpcGait.Walk
            : motor.CurrentGait == NPCMotor.Gait.Run ? NpcGait.Run
            : motor.CurrentGait == NPCMotor.Gait.Jog ? NpcGait.Jog : NpcGait.Walk;

        public float GaitSpeed => motor == null ? GaitLimits.DefaultRunSpeed
            : motor.CurrentGait == NPCMotor.Gait.Jog ? motor.jogSpeed : motor.runSpeed;

        public void SetGait(NpcGait gait, float speed)
        {
            if (motor == null) return;
            var before = motor.CurrentGait;
            motor.SetGait(ToMotorGait(gait), speed > 0f ? GaitLimits.Clamp(speed) : -1f);
            if (motor.CurrentGait != before) StoryLog.Info($"[Story] {name}: gait {gait.ToString().ToLowerInvariant()} (run x{motor.runSpeed:0.##})");
        }

        /// <summary>D3-B: story gait -&gt; motor gait (Jog added).</summary>
        public static NPCMotor.Gait ToMotorGait(NpcGait gait) =>
            gait == NpcGait.Run ? NPCMotor.Gait.Run : gait == NpcGait.Jog ? NPCMotor.Gait.Jog : NPCMotor.Gait.Walk;

        sealed class BodySnapshot
        {
            public bool Follow;
            public string Face;
            public string Look;
            public NpcGait Gait;
            public float RunSpeed;
            public NpcPose Pose;
            public string PosePoint;
        }

        public object CaptureBody() => new BodySnapshot
        {
            Follow = IsFollowing, Face = faceTargetName, Look = lookTargetName, Gait = Gait, RunSpeed = GaitSpeed,
            Pose = pose, PosePoint = posePoint,
        };

        public void RestoreBody(object snapshot)
        {
            if (!(snapshot is BodySnapshot b)) { ResetBody(); return; }
            SetGait(b.Gait, b.RunSpeed);
            RestorePose(b.Pose, b.PosePoint);
            if (b.Follow)
            {
                SetFollow(true);
                return;
            }
            ReleaseFollow("restore");
            Face(b.Face ?? "none");
            Look(b.Look ?? "none");
        }

        /// <summary>Debug (panel interrupt): stop walking, stand up, clear label / held props / follow / face / look.</summary>
        public void ForceClearBody()
        {
            StopMoving();
            ResetBody();
            if (pose != NpcPose.Stand) SetPose(NpcPose.Stand, null);
            else if (poseChanging) ForceStand();   // cut a sit / lie that is still sliding in (unlocks the motor)
            Release(NpcHand.Right);
            Release(NpcHand.Left);
        }

        public void ResetBody()
        {
            SetGait(NpcGait.Walk, -1f);
            ReleaseFollow("layer change");
            if (motor != null) motor.SetFaceTarget(null);
            if (gaze != null) gaze.Clear();
            faceTargetName = null;
            lookTargetName = null;
            EndActivity();
        }

        string LabelWithHumming() => humming ? labelText + " \u266A" : labelText;

        void RefreshLabel()
        {
            if (activityLabel != null && labelText != null && activityLabel.Visible) activityLabel.SetText(LabelWithHumming());
        }

        /// <summary>
        /// V0.2 B06: cut straight into a base-layer state (no Any State trigger, so no Idle / Walk Stop in between).
        /// The state's trigger is reset so it cannot fire again later. False when the controller has no such state.
        /// </summary>
        public bool CrossFadeState(string state, float seconds)
        {
            if (string.IsNullOrEmpty(state) || motor == null) return false;
            var anim = motor.animator;
            if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return false;
            int full = Animator.StringToHash(anim.GetLayerName(0) + "." + state);
            if (!anim.HasState(0, full)) return false;
            foreach (var p in anim.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger && string.Equals(p.name, state, StringComparison.OrdinalIgnoreCase))
                    anim.ResetTrigger(p.nameHash);
            anim.CrossFadeInFixedTime(full, Mathf.Max(0f, seconds), 0);
            return true;
        }

        /// <summary>V0.2 B04: the base layer is in (or blending into) this state.</summary>
        public bool InAnimState(string state)
        {
            var anim = motor != null ? motor.animator : null;
            if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return false;
            int full = Animator.StringToHash(anim.GetLayerName(0) + "." + state);
            if (anim.GetCurrentAnimatorStateInfo(0).fullPathHash == full) return true;
            return anim.IsInTransition(0) && anim.GetNextAnimatorStateInfo(0).fullPathHash == full;
        }

        /// <summary>
        /// V0.2 B04: end the held-out arm (ReachOut, holds its last frame) or a drink: back to Idle now, pending triggers
        /// dropped. Nothing happens in any other state (walking ends ReachOut by itself through IsMoving).
        /// </summary>
        public void EndHoldOut()
        {
            var anim = motor != null ? motor.animator : null;
            if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return;
            foreach (var p in anim.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger && (p.name == "ReachOut" || p.name == "Drink")) anim.ResetTrigger(p.nameHash);
            if (InAnimState("ReachOut") || InAnimState("Drinking")) CrossFadeState("Idle", 0.3f);
        }

        /// <summary>
        /// Session E: back to Idle from any performance state (Cry, ReachOut, Drinking, Stab ...): every pending trigger is
        /// dropped first so none of them fires later. False when the controller has no Idle state.
        /// </summary>
        public bool ReturnToIdle(float seconds)
        {
            var anim = motor != null ? motor.animator : null;
            if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return false;
            foreach (var p in anim.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger) anim.ResetTrigger(p.nameHash);
            return CrossFadeState("Idle", seconds);
        }

        /// <summary>
        /// Play an Animator trigger or state named tag if the controller has one (activity / anim tags are
        /// placeholders until the clips exist). Does nothing and returns false otherwise.
        /// </summary>
        public bool TryPlayAnimation(string tag)
        {
            if (string.IsNullOrEmpty(tag) || motor == null) return false;
            var anim = motor.animator;
            if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return false;
            int hash = Animator.StringToHash(tag);
            foreach (var p in anim.parameters)
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Trigger)
                {
                    anim.SetTrigger(hash);
                    return true;
                }
            // B2: "anim stab" / "anim cry" -> triggers Stab / Cry (case-insensitive fallback).
            foreach (var p in anim.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger && string.Equals(p.name, tag, StringComparison.OrdinalIgnoreCase))
                {
                    anim.SetTrigger(p.nameHash);
                    return true;
                }
            for (int layer = 0; layer < anim.layerCount; layer++)
            {
                int full = Animator.StringToHash(anim.GetLayerName(layer) + "." + tag);
                if (anim.HasState(layer, full)) { anim.CrossFadeInFixedTime(full, 0.2f, layer); return true; }
                if (anim.HasState(layer, hash)) { anim.CrossFadeInFixedTime(hash, 0.2f, layer); return true; }
            }
            return false;
        }
    }
}
