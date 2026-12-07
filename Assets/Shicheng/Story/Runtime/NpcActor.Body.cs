using System;
using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B2 body capabilities of NpcActor:
    ///   - Poses (IPoseActor): sit / lie / stand through the Animator triggers Sit / Lie / Stand (FarmSide/Tools/Build/NPC/
    ///     Add Poses To Locomotion Animator). Sitting down: lock the motor, slide (0.5 s) onto the point's position and
    ///     forward (+ per-pose yaw offset), trigger. Standing up: trigger Stand, then slide back to where she stood and unlock.
    ///     Any movement command stands her up first; a teleport ends the pose at once.
    ///     N2: a story point with a placed SeatPoint uses NpcSeatController instead (walk to the approach point, real sit / lie clips).
    ///   - Hands (IHoldActor): attach points created on the humanoid RightHand / LeftHand bones (palm centre = towards the
    ///     middle finger). hold puts an ItemCatalog item / Resources prefab / scene object there (physics off), release lets
    ///     it go (physics restored; spawned props are destroyed).
    ///   - Receive (IReceiveActor): she faces and looks at the player; a zone in front of her hand takes the matching item
    ///     out of the player's hand (forced select exit), attaches it to hers and raises gift:&lt;itemId&gt;.
    /// </summary>
    public partial class NpcActor : IPoseActor, IHoldActor, IReceiveActor, ISeatActor, IForceStandActor, ISubtitleSpotActor
    {
        /// <summary>Q3: "subtitle auto|npc|sky"; NpcSubtitleAnchor reads it at each sentence start.</summary>
        public SubtitleMode SubtitleMode { get; set; } = SubtitleMode.Auto;

        /// <summary>Q3: a get-up that timed out: end the pose now (seat: no clip, agent back on the NavMesh).</summary>
        public void ForceStandNow(string why)
        {
            if (pose == NpcPose.Stand && !poseChanging) return;
            Debug.LogWarning($"[Story] {name}: {why}: she stands up at once (pose {pose}).", this);
            ForceStand();
        }

        /// <summary>S-A diagnosis (editor / development builds): one line per decision of the pose entry.</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void PoseTrace(string message) => Debug.Log($"[Pose] {name}: {message}", this);

        /// <summary>Q3 diagnosis (editor / development builds): who ends a lying / sitting pose.</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void LogPoseEnd(string how)
        {
            if (pose == NpcPose.Stand && !poseChanging) return;
            var trace = new System.Diagnostics.StackTrace(2, false);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < trace.FrameCount && i < 4; i++)
            {
                var m = trace.GetFrame(i).GetMethod();
                if (m != null) sb.Append(i == 0 ? "" : " <- ").Append(m.DeclaringType != null ? m.DeclaringType.Name + "." : "").Append(m.Name);
            }
            Debug.Log($"[Pose] {name}: {how} (pose {pose}{(poseChanging ? ", changing" : "")}{(seats != null ? ", seat " + seats.Phase : "")}) from {sb}", this);
        }

        [Header("B2: poses")]
        [Tooltip("Seconds to slide onto the point before sitting / lying down.")]
        public float poseAlignSeconds = 0.5f;
        [Tooltip("Seconds the sit / lie transition takes before the step continues.")]
        public float poseEnterSeconds = 1.0f;
        [Tooltip("Seconds of the stand-up clip before she slides back to her standing spot.")]
        public float poseExitSeconds = 0.9f;
        [Tooltip("Extra yaw (degrees) on top of the point's forward when sitting.")]
        public float sitYawOffset = 0f;
        [Tooltip("Extra yaw (degrees) on top of the point's forward when lying. The point's blue axis is where her head points; set 180 if the clip lies the other way.")]
        public float lieYawOffset = 0f;
        [Tooltip("Offset from the point (point space) when sitting, e.g. to sit back on the chair.")]
        public Vector3 sitOffset = Vector3.zero;
        public Vector3 lieOffset = Vector3.zero;

        [Header("B2: hands / receive")]
        [Tooltip("Receive zone radius (m) around a spot in front of her hand.")]
        public float receiveRadius = 0.4f;
        [Tooltip("How far in front of her hand (along her forward) the receive zone sits.")]
        public float receiveReach = 0.3f;

        static readonly int SitHash = Animator.StringToHash("Sit");
        static readonly int LieHash = Animator.StringToHash("Lie");
        static readonly int StandHash = Animator.StringToHash("Stand");

        NpcPose pose = NpcPose.Stand;
        string posePoint;
        bool poseChanging;
        Coroutine poseRoutine;
        Vector3 standPosition;
        bool warnedNoPose;

        public NpcPose Pose => pose;
        public bool PoseChanging => poseChanging;

        // ------------------------------------------------------------------ poses

        bool HasTrigger(int hash)
        {
            var anim = motor != null ? motor.animator : null;
            if (anim == null || anim.runtimeAnimatorController == null) return false;
            foreach (var p in anim.parameters)
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Trigger) return true;
            return false;
        }

        public bool SetPose(NpcPose target, string pointId)
        {
            if (motor == null) { PoseTrace($"SetPose {target} at '{pointId}' refused: no NPCMotor"); return false; }
            if (target != NpcPose.Stand) EnsureOnstage("pose");   // P1-b
            if (target != NpcPose.Stand && !HasTrigger(target == NpcPose.Sit ? SitHash : LieHash))
            {
                PoseTrace($"SetPose {target} at '{pointId}' refused: the Animator '{(motor.animator != null ? motor.animator.name : "none")}' has no '{(target == NpcPose.Sit ? "Sit" : "Lie")}' trigger");
                if (!warnedNoPose) Debug.LogWarning($"[Story] {name}: the Animator has no '{(target == NpcPose.Sit ? "Sit" : "Lie")}' trigger. Run FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator.", this);
                warnedNoPose = true;
                return false;
            }
            if (target == pose && !poseChanging) { PoseTrace($"SetPose {target} at '{pointId}': already in that pose"); return true; }
            if (target == NpcPose.Stand) LogPoseEnd("stand requested");
            PoseTrace($"SetPose {target} at '{pointId}': accepted (pose {pose}{(poseChanging ? ", changing" : "")}, seat {(seats != null ? seats.Phase.ToString() : "none yet")})");
            if (poseChanging && seats != null && seats.Busy && target == wantedPose && pointId == wantedPoint) return true;   // N2: already on it
            // N2: cut a pose that is still changing; left half-way the motor would stay locked
            if (poseChanging && (pose == NpcPose.Stand || (seats != null && seats.Busy))) ForceStand();
            wantedPose = target;
            wantedPoint = pointId;
            if (poseRoutine != null) StopCoroutine(poseRoutine);
            poseRoutine = StartCoroutine(PoseRoutine(target, pointId));
            return true;
        }

        IEnumerator PoseRoutine(NpcPose target, string pointId)
        {
            poseChanging = true;
            if (pose != NpcPose.Stand) yield return StandUp();
            if (target != NpcPose.Stand)
            {
                var seat = SeatPoint.Find(pointId, target == NpcPose.Lie);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[Pose] {name}: {(target == NpcPose.Lie ? "lie" : "sit")} at '{pointId}': " +
                          (seat != null ? $"seat '{seat.name}' -> NpcSeatController.{(target == NpcPose.Lie ? "LieDownAt" : "SitAt")}" : "plain pose (" + SeatPoint.Explain(pointId, target == NpcPose.Lie) + ")"), this);
#endif
                if (seat != null) yield return UseSeat(seat, target, pointId);
                else yield return SitOrLie(target, pointId);
            }
            poseChanging = false;
            poseRoutine = null;
        }

        // ------------------------------------------------------------------ N2: seats

        NpcSeatController seats;
        bool seatIssue;   // the seat sequence itself issues a movement command
        NpcPose wantedPose;
        string wantedPoint;

        public bool HasSeat(NpcPose wanted, string pointId) =>
            wanted != NpcPose.Stand && SeatPoint.Find(pointId, wanted == NpcPose.Lie) != null;

        public bool SeatWalking => seats != null && seats.Walking;

        IEnumerator UseSeat(SeatPoint seat, NpcPose target, string pointId)
        {
            if (seats == null && !TryGetComponent(out seats)) seats = gameObject.AddComponent<NpcSeatController>();
            seats.Bind(this, motor);   // S-A: the scene's controller woke up before this run-time component existed
            standPosition = transform.position;
            void Seating() { pose = target; posePoint = pointId; }
            yield return target == NpcPose.Lie ? seats.LieDownAt(seat, Seating) : seats.SitAt(seat, Seating);
        }

        /// <summary>The seat sequence walks (any other movement command cancels it).</summary>
        internal void SeatWalk(Vector3 position)
        {
            seatIssue = true;
            GoToPosition(position, 0.05f);
            seatIssue = false;
        }

        internal void SeatWalkEnd()
        {
            seatIssue = true;
            StopMoving();
            seatIssue = false;
        }

        /// <summary>She is still walking to a seat: forget the seat (chairs go home by themselves).</summary>
        void CancelSeatWalk()
        {
            if (seatIssue || seats == null || !seats.Walking) return;
            LogPoseEnd("walk to the seat cancelled by another movement command");
            if (poseRoutine != null) StopCoroutine(poseRoutine);
            poseRoutine = null;
            poseChanging = false;
            seats.Interrupt();
        }

        bool HasState(string state)
        {
            var anim = motor != null ? motor.animator : null;
            return anim != null && anim.runtimeAnimatorController != null && anim.isActiveAndEnabled &&
                   anim.HasState(0, Animator.StringToHash(anim.GetLayerName(0) + "." + state));
        }

        IEnumerator SitOrLie(NpcPose target, string pointId)
        {
            goal = GoalKind.None;
            status = MoveStatus.Idle;
            motor.Stop();
            standPosition = transform.position;
            motor.SetPoseLock(true);

            Vector3 fromPos = transform.position;
            Quaternion fromRot = transform.rotation;
            Vector3 toPos = fromPos;
            Quaternion toRot = fromRot;
            var p = StoryPointPlacement.ResolvePoint(pointId);
            if (p != null)
            {
                float yaw = p.eulerAngles.y + (target == NpcPose.Sit ? sitYawOffset : lieYawOffset);
                toRot = Quaternion.Euler(0f, yaw, 0f);
                toPos = p.position + toRot * (target == NpcPose.Sit ? sitOffset : lieOffset);
            }

            // A: start the sit/lie animation as position alignment begins (never snap/teleport first and play after).
            var anim = motor.animator;
            bool useSitClip = target == NpcPose.Sit && HasState("StandToSit") && HasState("Sit");
            if (anim != null)
            {
                anim.ResetTrigger(StandHash);
                if (useSitClip) anim.CrossFadeInFixedTime(Animator.StringToHash(anim.GetLayerName(0) + ".StandToSit"), 0.2f, 0, 0f);
                else anim.SetTrigger(target == NpcPose.Sit ? SitHash : LieHash);
            }
            pose = target;
            posePoint = pointId;
            StoryLog.Info($"[Story] {name}: {(target == NpcPose.Sit ? "sits" : "lies")} down{(pointId != null ? " at '" + pointId + "'" : "")}.");

            float alignDur = Mathf.Max(0.01f, poseAlignSeconds);
            for (float t = 0f; t < alignDur; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / alignDur);
                transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
            transform.SetPositionAndRotation(toPos, toRot);

            if (useSitClip && anim != null)
            {
                int downHash = Animator.StringToHash(anim.GetLayerName(0) + ".StandToSit");
                float began = Time.time;
                bool entered = false;
                while (Time.time - began < 4f)
                {
                    bool inTrans = anim.IsInTransition(0);
                    int cur = anim.GetCurrentAnimatorStateInfo(0).fullPathHash;
                    int next = inTrans ? anim.GetNextAnimatorStateInfo(0).fullPathHash : 0;
                    float n = inTrans && next == downHash ? anim.GetNextAnimatorStateInfo(0).normalizedTime
                            : cur == downHash ? anim.GetCurrentAnimatorStateInfo(0).normalizedTime : 0f;
                    if (cur == downHash || next == downHash) entered = true;
                    if (SeatTiming.ReachedOrTransitioningOut(entered, inTrans, cur, next, downHash, n, 0.92f, true)) break;
                    yield return null;
                }
                if (anim.GetCurrentAnimatorStateInfo(0).fullPathHash == downHash && !anim.IsInTransition(0))
                    anim.CrossFadeInFixedTime(Animator.StringToHash(anim.GetLayerName(0) + ".Sit"), 0.25f, 0);
            }
            else
            {
                float rest = Mathf.Max(0f, poseEnterSeconds - poseAlignSeconds);
                if (rest > 0f) yield return new WaitForSeconds(rest);
            }
        }

        IEnumerator StandUp()
        {
            if (seats != null && seats.Seated)   // N2
            {
                yield return seats.StandFrom();
                pose = NpcPose.Stand;
                posePoint = null;
                StoryLog.Info($"[Story] {name}: stands up.");
                yield break;
            }
            var anim = motor.animator;
            if (anim != null && pose == NpcPose.Sit && HasState("SitToStand"))
            {
                anim.ResetTrigger(SitHash);
                anim.ResetTrigger(LieHash);
                var seatCtrl = seats != null ? seats : GetComponent<NpcSeatController>();
                float exitN = SeatTiming.ClampGetOffExitTime(seatCtrl != null ? seatCtrl.getOffExitTime : SeatTiming.DefaultGetOffExitTime);
                float blend = SeatTiming.ClampGetOffBlend(seatCtrl != null ? seatCtrl.getOffBlend : SeatTiming.DefaultGetOffBlend);
                string layer = anim.GetLayerName(0);
                int upHash = Animator.StringToHash(layer + ".SitToStand");
                int idleHash = Animator.StringToHash(layer + ".Idle");
                int walkHash = Animator.StringToHash(layer + ".StartWalk");
                anim.CrossFadeInFixedTime(upHash, 0.25f, 0, 0f);
                Vector3 from = transform.position, to = standPosition;
                float began = Time.time;
                bool entered = false;
                while (Time.time - began < 4f)
                {
                    bool inTrans = anim.IsInTransition(0);
                    int cur = anim.GetCurrentAnimatorStateInfo(0).fullPathHash;
                    int next = inTrans ? anim.GetNextAnimatorStateInfo(0).fullPathHash : 0;
                    float n = inTrans && next == upHash ? anim.GetNextAnimatorStateInfo(0).normalizedTime
                            : cur == upHash ? anim.GetCurrentAnimatorStateInfo(0).normalizedTime : 0f;
                    if (cur == upHash || next == upHash) entered = true;
                    float k = Mathf.Clamp01(n / Mathf.Max(0.1f, exitN));
                    transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                    if (SeatTiming.ReachedOrTransitioningOut(entered, inTrans, cur, next, upHash, n, exitN, true)) break;
                    yield return null;
                }
                transform.position = to;
                bool leaving = anim.IsInTransition(0) && (anim.GetNextAnimatorStateInfo(0).fullPathHash == idleHash || anim.GetNextAnimatorStateInfo(0).fullPathHash == walkHash);
                if (!leaving && anim.GetCurrentAnimatorStateInfo(0).fullPathHash != idleHash)
                    anim.CrossFadeInFixedTime(idleHash, blend, 0);
            }
            else
            {
                if (anim != null)
                {
                    anim.ResetTrigger(SitHash);
                    anim.ResetTrigger(LieHash);
                    if (HasTrigger(StandHash)) anim.SetTrigger(StandHash);
                }
                yield return new WaitForSeconds(poseExitSeconds);
                Vector3 from = transform.position;
                Vector3 to = standPosition;
                const float slide = 0.35f;
                for (float t = 0f; t < slide; t += Time.deltaTime)
                {
                    transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / slide));
                    yield return null;
                }
                transform.position = to;
            }
            motor.SetPoseLock(false);
            pose = NpcPose.Stand;
            posePoint = null;
            StoryLog.Info($"[Story] {name}: stands up.");
        }

        /// <summary>Movement gate used by Issue: false while posed (starts standing up) or changing pose.</summary>
        bool ReadyToWalk()
        {
            if (pose == NpcPose.Stand && !poseChanging) return true;
            if (SeatWalking) return true;   // N2: the walk to the seat itself (any other command has cancelled it)
            if (!poseChanging) SetPose(NpcPose.Stand, null);
            return false;
        }

        /// <summary>End the pose immediately (teleports, loads, a chase).</summary>
        internal void ForceStand()
        {
            if (pose == NpcPose.Stand && !poseChanging) return;
            LogPoseEnd("force stand (instant)");
            if (poseRoutine != null) StopCoroutine(poseRoutine);
            poseRoutine = null;
            poseChanging = false;
            bool atSeat = seats != null && seats.Busy;
            if (atSeat)
            {
                if (seats.Walking) SeatWalkEnd();
                seats.Interrupt();   // N2: no clip, agent back, on the NavMesh
            }
            var anim = motor != null ? motor.animator : null;
            if (anim != null && !atSeat)
            {
                anim.ResetTrigger(SitHash);
                anim.ResetTrigger(LieHash);
                if (HasTrigger(StandHash)) anim.SetTrigger(StandHash);
            }
            if (motor != null) motor.SetPoseLock(false);
            pose = NpcPose.Stand;
            posePoint = null;
        }

        /// <summary>"anim sit / lie / stand" in older scripts means the pose.</summary>
        bool RouteLegacyPoseTag(string tag)
        {
            switch (tag)
            {
                case "sit": SetPose(NpcPose.Sit, null); return true;
                case "lie": SetPose(NpcPose.Lie, null); return true;
                case "stand": SetPose(NpcPose.Stand, null); return true;
                default: return false;
            }
        }

        /// <summary>Body snapshot restore (a paused layer resumes): re-take a pose only when she is still at its point.</summary>
        void RestorePose(NpcPose wanted, string point)
        {
            if (wanted == pose) return;
            if (wanted == NpcPose.Stand) { SetPose(NpcPose.Stand, null); return; }
            var seat = SeatPoint.Find(point, wanted == NpcPose.Lie);   // N2
            if (seat != null)
            {
                if ((seat.seatPoint.position - transform.position).sqrMagnitude <= 2.5f * 2.5f) SetPose(wanted, point);
                return;
            }
            var p = StoryPointPlacement.ResolvePoint(point);
            if (p != null && (p.position - transform.position).sqrMagnitude <= 1f)
                SetPose(wanted, point);
        }

        // ------------------------------------------------------------------ hands

        sealed class HeldProp
        {
            public GameObject Go;
            public string Id;
            public bool Spawned;
            public Transform OldParent;
            public Rigidbody Body;
            public bool WasKinematic, UsedGravity;
            public readonly List<Collider> Colliders = new List<Collider>();
            public readonly List<Behaviour> Interactables = new List<Behaviour>();
        }

        readonly Dictionary<NpcHand, HeldProp> held = new Dictionary<NpcHand, HeldProp>();
        readonly Dictionary<NpcHand, Transform> holdPoints = new Dictionary<NpcHand, Transform>();

        static HumanBodyBones HandBone(NpcHand hand) => hand == NpcHand.Right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;

        /// <summary>Attach point on the hand bone (created on first use); null without a humanoid hand.</summary>
        public Transform HoldPoint(NpcHand hand)
        {
            if (holdPoints.TryGetValue(hand, out var t) && t != null) return t;
            var anim = motor != null ? motor.animator : null;
            if (anim == null || !anim.isHuman) return null;
            var bone = anim.GetBoneTransform(HandBone(hand));
            if (bone == null) return null;
            var middle = anim.GetBoneTransform(hand == NpcHand.Right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            var go = new GameObject(hand == NpcHand.Right ? "HoldPoint_R" : "HoldPoint_L");
            go.transform.SetParent(bone, false);
            go.transform.position = middle != null ? Vector3.Lerp(bone.position, middle.position, 0.6f) : bone.position;
            go.transform.rotation = bone.rotation;
            holdPoints[hand] = go.transform;
            return go.transform;
        }

        public string HeldIn(NpcHand hand) => held.TryGetValue(hand, out var h) && h.Go != null ? h.Id : null;

        public bool Hold(string prop, NpcHand hand)
        {
            if (string.IsNullOrEmpty(prop)) return false;
            var catalog = ItemCatalog.Active;
            var entry = catalog.Find(prop);
            bool isTeaCup = prop == DangerousTeaCup.ItemId || (entry != null && entry.id == DangerousTeaCup.ItemId);
            GameObject go = null;
            bool spawned = false;
            if (entry != null && entry.prefab != null)
            {
                go = Instantiate(entry.prefab);
                spawned = true;
                if (isTeaCup) Debug.Log("[D3] cup source=prefab", this);
            }
            if (go == null && entry != null)
            {
                if (isTeaCup)
                {
                    go = FindTeaCupCandidate(catalog, out float cupDist);
                    if (go != null) Debug.Log($"[D3] cup source=scene(dist={cupDist:0.00}m)", this);
                }
                else
                {
                    go = NearestSceneItem(catalog, prop);
                }
            }
            if (go == null)
            {
                var prefab = Resources.Load<GameObject>(prop);
                if (prefab != null)
                {
                    go = Instantiate(prefab);
                    spawned = true;
                    if (isTeaCup) Debug.Log("[D3] cup source=prefab", this);
                }
            }
            if (go == null && !isTeaCup) go = GameObject.Find(prop);
            if (go == null) return false;
            Attach(go, entry != null ? entry.id : prop, hand, spawned, entry);
            // G: the danger tea uses the scene's one TeaCup (Yunfan's Kitchen.prefab): show it full while she holds it
            if (entry != null && entry.id == DangerousTeaCup.ItemId) TeammateBridge.SetCupFull(go, true);
            return true;
        }

        GameObject FindTeaCupCandidate(ItemCatalog catalog, out float bestDistance)
        {
            bestDistance = float.PositiveInfinity;
            var bodies = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
            if (bodies == null || bodies.Length == 0) return null;
            var stove = StoryPointPlacement.ResolvePoint("kitchen_stove");
            var path = new NavMeshPath();
            var candidates = new List<TeaCupCandidateLogic.Candidate>(bodies.Length);
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (body == null || !body.gameObject.activeInHierarchy || body.transform.IsChildOf(transform) ||
                    !catalog.Is(body.gameObject, DangerousTeaCup.ItemId)) continue;
                bool grabbed = IsGrabbedByPlayer(body.gameObject);
                float dist = grabbed ? float.PositiveInfinity : MinTeaCupNavDistance(body.position, stove, path);
                candidates.Add(new TeaCupCandidateLogic.Candidate(i, grabbed, dist));
            }
            int best = TeaCupCandidateLogic.PickBest(candidates);
            if (best < 0) return null;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Index == best) { bestDistance = candidates[i].NavDistance; break; }
            }
            return bodies[best].gameObject;
        }

        static bool IsGrabbedByPlayer(GameObject go)
        {
            foreach (var interactable in go.GetComponentsInChildren<XRBaseInteractable>(true))
                if (interactable != null && interactable.isSelected) return true;
            foreach (var interactable in go.GetComponentsInParent<XRBaseInteractable>(true))
                if (interactable != null && interactable.isSelected) return true;
            return false;
        }

        float MinTeaCupNavDistance(Vector3 cupPosition, Transform stove, NavMeshPath path)
        {
            float best = NavMeshPathDistance(transform.position, cupPosition, path);
            if (stove != null)
            {
                float fromStove = NavMeshPathDistance(stove.position, cupPosition, path);
                if (fromStove < best) best = fromStove;
            }
            return best;
        }

        static float NavMeshPathDistance(Vector3 from, Vector3 to, NavMeshPath path)
        {
            if (!NavMesh.SamplePosition(from, out var startHit, 2.5f, NavMesh.AllAreas)) return float.PositiveInfinity;
            if (!NavMesh.SamplePosition(to, out var endHit, 2.5f, NavMesh.AllAreas)) return float.PositiveInfinity;
            if (!NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;
            var corners = path.corners;
            if (corners == null || corners.Length == 0) return Vector3.Distance(startHit.position, endHit.position);
            float length = 0f;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        GameObject NearestSceneItem(ItemCatalog catalog, string id)
        {
            GameObject best = null;
            float bestDistance = float.MaxValue;
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (body == null || body.transform.IsChildOf(transform) || !catalog.Is(body.gameObject, id)) continue;
                float d = (body.position - transform.position).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = body.gameObject; }
            }
            return best;
        }

        void Attach(GameObject go, string id, NpcHand hand, bool spawned, ItemCatalog.Entry entry)
        {
            Release(hand);
            var point = HoldPoint(hand);
            if (point == null)
            {
                Debug.LogWarning($"[Story] {name}: no humanoid {hand} hand bone; '{id}' not attached.", this);
                if (spawned) Destroy(go);
                return;
            }
            var h = new HeldProp { Go = go, Id = id, Spawned = spawned, OldParent = go.transform.parent, Body = go.GetComponent<Rigidbody>() };
            if (h.Body != null)
            {
                h.WasKinematic = h.Body.isKinematic;
                h.UsedGravity = h.Body.useGravity;
                h.Body.isKinematic = true;
                h.Body.useGravity = false;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>())
                if (c.enabled) { c.enabled = false; h.Colliders.Add(c); }
            foreach (var i in go.GetComponentsInChildren<XRBaseInteractable>())
                if (i.enabled) { i.enabled = false; h.Interactables.Add(i); }
            go.transform.SetParent(point, true);
            if (entry != null)
            {
                entry.HoldPose(hand, out var position, out var rotation);   // V0.2 B04: per-hand offsets (left = mirrored until tuned)
                go.transform.SetLocalPositionAndRotation(position, rotation);
            }
            else
                go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            held[hand] = h;
            StoryLog.Info($"[Story] {name}: holds '{id}' in the {hand.ToString().ToLowerInvariant()} hand.");
        }

        public bool Release(NpcHand hand)
        {
            if (!held.TryGetValue(hand, out var h)) return false;
            held.Remove(hand);
            if (h.Go == null) return false;
            if (h.Spawned)
            {
                Destroy(h.Go);
            }
            else
            {
                // V0.2 B07: a danger cup that is set down is an ordinary scene cup again (not armed, not grabbable as tea)
                var danger = h.Go.GetComponent<DangerousTeaCup>();
                if (danger != null && danger.Armed) danger.Arm(false);
                h.Go.transform.SetParent(h.OldParent, true);
                // G: a scene item (the one TeaCup) is set down upright on what is below her hand, not dropped; the tea is
                // drunk / poured away (empty again, so it can be filled for the next time)
                SettleOnSurface(h.Go);
                if (h.Id == DangerousTeaCup.ItemId) TeammateBridge.SetCupFull(h.Go, false);
                foreach (var c in h.Colliders) if (c != null) c.enabled = true;
                foreach (var i in h.Interactables) if (i != null) i.enabled = true;
                if (h.Body != null)
                {
                    h.Body.isKinematic = h.WasKinematic;
                    h.Body.useGravity = h.UsedGravity;
                }
            }
            StoryLog.Info($"[Story] {name}: lets go of '{h.Id}'.");
            return true;
        }

        /// <summary>
        /// V0.2 B07: set the item in that hand down where she stands now: straight down from her hand onto the floor / table
        /// (upright, yaw kept), colliders / interactables / Rigidbody back to their state before "hold", a danger cup disarmed
        /// and emptied. A spawned prop (knife, placeholder cup) is removed instead. Same as <see cref="Release"/> (which does
        /// exactly this); returns the placed object (null when nothing was held or it was removed).
        /// </summary>
        public GameObject PlaceHeldProp(NpcHand hand)
        {
            if (!held.TryGetValue(hand, out var h) || h.Go == null) { held.Remove(hand); return null; }
            var go = h.Spawned ? null : h.Go;
            Release(hand);
            if (go != null) StoryLog.Info($"[Story] {name}: set '{h.Id}' down at {go.transform.position.ToString("F2")}.");
            return go;
        }

        /// <summary>
        /// G: put a released scene item upright (yaw kept) on the nearest surface up to 2.5 m below it (her body and the item
        /// itself ignored), its lowest renderer point on the surface. Nothing found = it stays where it is.
        /// </summary>
        void SettleOnSurface(GameObject go)
        {
            if (go == null) return;
            var t = go.transform;
            t.rotation = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
            Vector3 origin = t.position + Vector3.up * 0.05f;
            float best = float.MaxValue;
            float surfaceY = 0f;
            foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(t) || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < best) { best = hit.distance; surfaceY = hit.point.y; }
            }
            if (best == float.MaxValue) return;
            bool any = false;
            Bounds bounds = default;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            float pivotAboveBottom = any ? t.position.y - bounds.min.y : 0f;
            t.position = new Vector3(t.position.x, surfaceY + pivotAboveBottom + 0.005f, t.position.z);
        }

        // ------------------------------------------------------------------ receive

        bool receiving;
        string receiveItem;
        NpcHand receiveHand;
        float nextReceiveScan, nextGrabRefresh;
        readonly List<XRGrabInteractable> grabbables = new List<XRGrabInteractable>();

        public void BeginReceive(string itemId, NpcHand hand)
        {
            receiving = true;
            receiveItem = itemId;
            receiveHand = hand;
            nextGrabRefresh = 0f;
            Face("player");
            Look("player");
            if (linePlayer != null) linePlayer.onAction.Invoke("receive");   // expression hook (open hand / smile)
            TryPlayAnimation("receive");
            StoryLog.Info($"[Story] {name}: reaches out for '{itemId}'.");
        }

        public void EndReceive()
        {
            receiving = false;
            receiveItem = null;
        }

        /// <summary>Centre of the receive zone: in front of her hand (or her chest when there is no hand bone).</summary>
        public Vector3 ReceiveZoneCenter
        {
            get
            {
                var point = HoldPoint(receiveHand);
                Vector3 basePos = point != null ? point.position : transform.position + Vector3.up * 1.0f;
                return basePos + transform.forward * receiveReach;
            }
        }

        void LateUpdate()
        {
            StageLateUpdate();   // P1-b: pending offstage
            if (!receiving || Time.time < nextReceiveScan) return;
            nextReceiveScan = Time.time + 0.1f;
            if (Time.time >= nextGrabRefresh)
            {
                nextGrabRefresh = Time.time + 1f;
                grabbables.Clear();
                grabbables.AddRange(FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None));
            }
            var origin = FinalePlayer.Origin;
            Vector3 center = ReceiveZoneCenter;
            float r2 = receiveRadius * receiveRadius;
            var catalog = ItemCatalog.Active;
            foreach (var g in grabbables)
            {
                if (g == null || !g.isSelected) continue;
                if ((g.transform.position - center).sqrMagnitude > r2) continue;
                if (!HeldByPlayer(g, origin) || !catalog.Is(g.gameObject, receiveItem)) continue;
                TakeFromPlayer(g);
                return;
            }
        }

        static bool HeldByPlayer(XRGrabInteractable g, Unity.XR.CoreUtils.XROrigin origin)
        {
            foreach (var interactor in g.interactorsSelecting)
            {
                if (interactor == null) continue;
                if (origin == null || interactor.transform.IsChildOf(origin.transform)) return true;
            }
            return false;
        }

        void TakeFromPlayer(XRGrabInteractable g)
        {
            string id = receiveItem;
            var manager = g.interactionManager;
            g.throwOnDetach = false;
            var selecting = new List<IXRSelectInteractor>(g.interactorsSelecting);
            foreach (var interactor in selecting)
                if (manager != null) manager.SelectExit(interactor, (IXRSelectInteractable)g);
            Attach(g.gameObject, id, receiveHand, false, ItemCatalog.Active.Find(id));
            receiving = false;
            StoryLog.Info($"[Story] {name}: took '{id}' from the player.");
            StorySignalLog.RaiseSystem(Steps.ReceiveStep.GiftPrefix + id);
        }

        void OnDrawGizmosSelected()
        {
            if (!receiving) return;
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(ReceiveZoneCenter, receiveRadius);
        }
    }
}
