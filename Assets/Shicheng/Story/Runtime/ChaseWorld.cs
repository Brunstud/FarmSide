using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-B: the scene side of the chase (<see cref="IChaseWorld"/>), created by NpcDirector. Vision is NpcDirector's
    /// cone + ray with the chase range / angle; the estate is the StoryZone settings.estateZone (debounced like every
    /// zone); speeds come from root motion, tuned per gait by <see cref="ChaseSpeedTuner"/>.
    /// Begin / End switch NPCDoorSensor.ChaseMode, SleepBlocked (previous value restored), the slower chase turns and
    /// the chase playback rates (story run / jog rates restored).
    /// </summary>
    public sealed class ChaseWorld : IChaseWorld, IChaseCatchWorld, IChasePlayerMotion
    {
        readonly NpcDirector director;
        readonly HashSet<string> warned = new HashSet<string>();
        readonly NavMeshPath path = new NavMeshPath();
        ChaseSettings fallback;
        ChaseSpeedTuner jogTuner, runTuner;
        Transform lookTarget;
        bool lookActive, savedSleepBlocked, began;
        float savedRunSpeed, savedJogSpeed, lastRate;
        Vector3 lastNpcPos, lastPlayerPos;
        bool hasLastNpc, hasLastPlayer;

        public ChaseWorld(NpcDirector director) { this.director = director; }

        NpcActor Actor => director.actor;
        NPCMotor Motor => director.actor != null ? director.actor.motor : null;

        public ChaseSettings Settings
        {
            get
            {
                var s = director.Settings != null ? director.Settings.chase : null;
                return s ?? (fallback ??= new ChaseSettings());
            }
        }

        // ------------------------------------------------------------------ debug values

        /// <summary>Filtered real horizontal speed of the NPC (m/s), measured every frame.</summary>
        public float MeasuredSpeed { get; private set; }
        /// <summary>Filtered horizontal speed of the player's head (m/s): calibrate playerRefSpeed with it.</summary>
        public float PlayerSpeed { get; private set; }
        /// <summary>Filtered horizontal velocity of the player's head (m/s): the chase prediction direction.</summary>
        public Vector3 PlayerVelocity { get; private set; }
        /// <summary>Playback rate sent to the motor for Jog / Run (1 = clip speed).</summary>
        public float Rate => lastRate;
        public float JogClipEstimate => jogTuner?.ClipSpeed ?? Settings.jogClipSpeed;
        public float RunClipEstimate => runTuner?.ClipSpeed ?? Settings.runClipSpeed;

        /// <summary>Called by NpcDirector every frame: speed meters (0.4 s smoothing).</summary>
        public void Tick(float dt)
        {
            if (dt <= 1e-5f) return;
            float k = 1f - Mathf.Exp(-dt / 0.4f);
            if (Actor != null)
            {
                Vector3 p = Actor.transform.position;
                if (hasLastNpc) MeasuredSpeed = Mathf.Lerp(MeasuredSpeed, Flat(p - lastNpcPos).magnitude / dt, k);
                lastNpcPos = p;
                hasLastNpc = true;
            }
            var head = director.PlayerHead;
            if (head != null)
            {
                Vector3 p = head.position;
                Vector3 rawV = hasLastPlayer ? Flat(p - lastPlayerPos) / dt : Vector3.zero;
                float raw = rawV.magnitude;
                if (raw < 20f)   // ignore teleports
                {
                    PlayerSpeed = Mathf.Lerp(PlayerSpeed, raw, k);
                    PlayerVelocity = Vector3.Lerp(PlayerVelocity, rawV, k);
                }
                lastPlayerPos = p;
                hasLastPlayer = true;
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ------------------------------------------------------------------ player / vision

        public bool HasPlayer => director.PlayerHead != null;

        public Vector3 PlayerPosition
        {
            get
            {
                var head = director.PlayerHead;
                if (head == null) return NpcPosition;
                Vector3 h = head.position;
                var rig = director.PlayerRig;
                if (rig != null) return new Vector3(h.x, rig.transform.position.y, h.z);
                if (Physics.Raycast(h, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
                return h + Vector3.down * 1.5f;
            }
        }

        public float PlayerDistance => Actor != null ? Actor.PlayerDistance : float.PositiveInfinity;
        public Vector3 NpcPosition => Actor != null ? Actor.transform.position : Vector3.zero;
        public Vector3 NpcForward => Actor != null ? Actor.transform.forward : Vector3.forward;

        public bool CanSeePlayer(float range, float fovDegrees) =>
            Actor != null && !Actor.IsOffstage && director.CanSeePlayer(range, fovDegrees);

        public bool ClearLineToPlayer() => director.LineToPlayerClear();

        public float Anxiety => director.State != null ? director.State.Get(NpcStat.Anxiety) : 0f;

        // ------------------------------------------------------------------ estate

        bool HasEstateZone(out string id)
        {
            id = Settings.estateZone;
            if (string.IsNullOrWhiteSpace(id)) return false;
            foreach (var zone in StoryZone.Active)
                if (zone != null && zone.ZoneId == id) return true;
            return false;
        }

        public bool PlayerInEstate
        {
            get
            {
                if (!HasEstateZone(out string id))
                {
                    WarnOnce("zone:" + id, $"[Chase] no StoryZone '{id}' in the scene: the player counts as inside the estate (patrol, never guard). " +
                                           "Run FarmSide/Tools/Build/NPC/Add Estate Zone (Chase) and size it.");
                    return true;
                }
                return director.ZoneInside(id);
            }
        }

        public bool InEstate(Vector3 groundPosition)
        {
            if (!HasEstateZone(out string id)) return true;
            Vector3 probe = groundPosition + Vector3.up;   // zone boxes cover floor to ceiling
            foreach (var zone in StoryZone.Active)
                if (zone != null && zone.ZoneId == id && zone.Contains(probe)) return true;
            return false;
        }

        // ------------------------------------------------------------------ navigation

        bool AgentReady(out NavMeshAgent agent)
        {
            agent = Motor != null ? Motor.Agent : null;
            return Motor != null && Motor.IsReady && agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        }

        bool Reachable(NavMeshAgent agent, Vector3 target) =>
            agent.CalculatePath(target, path) && path.status == NavMeshPathStatus.PathComplete;

        public bool TryReachablePoint(string pointId, out Vector3 position)
        {
            position = default;
            if (string.IsNullOrWhiteSpace(pointId)) return false;
            var pointTransform = StoryPointPlacement.ResolvePoint(pointId);
            if (pointTransform == null)
                return WarnOnce(pointId, $"[Chase] StoryPoint '{pointId}' not found; skipped. Run FarmSide/Tools/Build/NPC/Add Chase Story Points (fill missing) and place it.");
            position = pointTransform.position;
            if (position.sqrMagnitude < 1e-4f)
                return WarnOnce(pointId, $"[Chase] StoryPoint '{pointId}' is still at (0,0,0) (not placed); skipped.");
            if (!AgentReady(out var agent)) return false;
            if (!NavMesh.SamplePosition(position, out var hit, 0.5f, NavMesh.AllAreas) || !Reachable(agent, hit.position))
                return WarnOnce(pointId, $"[Chase] StoryPoint '{pointId}' is off the NavMesh or unreachable from her; skipped.");
            position = hit.position;
            return true;
        }

        bool WarnOnce(string key, string message)
        {
            if (warned.Add(key)) Debug.LogWarning(message, director);
            return false;
        }

        public bool TryReachablePosition(Vector3 position, out Vector3 onMesh)
        {
            onMesh = position;
            if (!AgentReady(out var agent)) return false;
            if (!NavMesh.SamplePosition(position, out var hit, 1.0f, NavMesh.AllAreas) || !Reachable(agent, hit.position)) return false;
            onMesh = hit.position;
            return true;
        }

        public void GoToMoving(Vector3 position, float stopDistance) => Actor?.GoToMovingPosition(position, stopDistance);

        // ------------------------------------------------------------------ gait / speed

        public void ApplyGait(NpcGait gait, float targetSpeed)
        {
            var motor = Motor;
            if (motor == null) return;
            if (gait == NpcGait.Walk || targetSpeed <= 0f)
            {
                Actor.SetGait(NpcGait.Walk, -1f);
                return;
            }
            var s = Settings;
            jogTuner ??= new ChaseSpeedTuner(s.jogClipSpeed);
            runTuner ??= new ChaseSpeedTuner(s.runClipSpeed);
            var tuner = gait == NpcGait.Run ? runTuner : jogTuner;
            bool steady = (motor.IsRunning || motor.IsJogging) && motor.CurrentGait == NpcActor.ToMotorGait(gait) &&
                          !motor.WaitingAtDoor && !motor.IsBlockedByPlayer;
            if (steady) tuner.Observe(MeasuredSpeed, lastRate, Time.deltaTime);
            lastRate = tuner.RateFor(targetSpeed);
            motor.SetGaitRate(NpcActor.ToMotorGait(gait), lastRate);
        }

        // ------------------------------------------------------------------ look-around

        public void LookAt(Vector3 worldPoint)
        {
            if (Actor == null) return;
            if (lookTarget == null)
            {
                var go = new GameObject("ChaseLookTarget");
                go.transform.SetParent(director.transform, false);   // runtime only, goes with the director
                lookTarget = go.transform;
            }
            lookTarget.position = worldPoint;
            if (lookActive) return;
            lookActive = true;
            Motor?.SetFaceTarget(lookTarget);
            if (Actor.gaze != null) Actor.gaze.LookAt(lookTarget);
        }

        public void ClearLook()
        {
            if (!lookActive) return;
            lookActive = false;
            Motor?.SetFaceTarget(null);
            if (Actor != null && Actor.gaze != null) Actor.gaze.Clear();
        }

        // ------------------------------------------------------------------ V0.2 B06: capture

        public bool CatchReachable(float maxHeight, float maxPath, out string why)
        {
            why = null;
            if (Actor == null || !HasPlayer) { why = "no player / body"; return false; }
            Vector3 from = NpcPosition, to = PlayerPosition;
            float dy = Mathf.Abs(to.y - from.y);
            if (dy > maxHeight) { why = $"height difference {dy:0.00} m > {maxHeight:0.00} m"; return false; }
            var agent = Motor != null ? Motor.Agent : null;
            var filter = new NavMeshQueryFilter
            {
                agentTypeID = agent != null ? agent.agentTypeID : 0,
                areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas,
            };
            if (!NavMesh.SamplePosition(from, out var a, 1.0f, filter) || !NavMesh.SamplePosition(to, out var b, 1.0f, filter))
            {
                why = "her / the player's feet are not on the NavMesh";
                return false;
            }
            if (!NavMesh.CalculatePath(a.position, b.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                why = "no NavMesh path to the player";
                return false;
            }
            float length = 0f;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            if (length > maxPath) { why = $"path {length:0.00} m > {maxPath:0.00} m (wall / floor between)"; return false; }
            return true;
        }

        public void Strike()
        {
            var actor = Actor;
            if (actor == null) return;
            actor.StopMoving();         // drop the actor's goal (nothing re-issues the chase leg)
            Motor?.HardStop();          // no stop clip, no root motion: she stands where the stab starts
            actor.Face("player");
            // straight from Run / Jog into Stabbing (<= 0.1 s), never through Idle / Walk Stop
            if (!actor.CrossFadeState("Stab", 0.08f)) actor.PlayAction("stab");
        }

        // ------------------------------------------------------------------ begin / end

        public void Begin()
        {
            if (began) return;
            began = true;
            savedSleepBlocked = director.SleepBlocked;
            director.SleepBlocked = true;          // D-03: no sleeping during a chase
            NPCDoorSensor.ChaseMode = true;         // doors: 0.8 s chase wait (NPCDoorSensor)
            var motor = Motor;
            if (motor != null)
            {
                savedRunSpeed = motor.runSpeed;
                savedJogSpeed = motor.jogSpeed;
                motor.SetChaseTuning(Settings.chaseTurnSpeedScale, Settings.chaseFastToWalkDistance);
            }
            lastRate = 1f;
            Debug.Log($"[Chase] begin: door chase mode on, SleepBlocked on (was {savedSleepBlocked}), turn x{Settings.chaseTurnSpeedScale:0.##}.", director);
        }

        public void End()
        {
            if (!began) return;
            began = false;
            ClearLook();
            director.SleepBlocked = savedSleepBlocked;
            NPCDoorSensor.ChaseMode = false;
            var motor = Motor;
            if (motor != null)
            {
                motor.SetChaseTuning(1f, -1f);
                motor.runSpeed = savedRunSpeed;
                motor.jogSpeed = savedJogSpeed;
            }
            Actor?.SetGait(NpcGait.Walk, -1f);
            Debug.Log($"[Chase] end: door chase mode off, SleepBlocked back to {savedSleepBlocked}.", director);
        }
    }
}
