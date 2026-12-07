using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Finale
{
    /// <summary>
    /// One porcelain robot (Chaser.prefab). State machine, driven by ChaserDirector every frame (it sets the light
    /// flags and the safe-zone flags first, then calls <see cref="Tick"/>):
    ///   Dormant  - still, posed (Animator.speed 0). Lit by a freezing beam -> Frozen; player within wakeDistance or a
    ///              "noise" within noiseWakeDistance -> Chasing.
    ///   Frozen   - stopped while lit; unlit for longer than unfreezeDelay -> Chasing.
    ///   Chasing  - re-targets the player's feet every repathInterval; lit -> Frozen; touches the player -> Caught.
    ///              Player in the safe zone: walks to the NavMesh point nearest to the player (the zone's edge) and,
    ///              once within waitEdgeDistance of the zone -> Waiting.
    ///   Waiting  - (sub-state of Chasing) agent stopped, Animator.speed 0, body turning to face the player; lit -> Frozen;
    ///              the player leaves the safe zone -> Chasing.
    ///   Caught   - reported to the director once.
    /// A robot placed in a niche (<see cref="PlaceOffMesh"/>) has its agent off; when it wakes it first steps out to the
    /// nearest NavMesh point, then the agent takes over.
    /// It wears a name tag (its characterName) on the left wrist: not lit, readable only under the flashlight.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Chaser : MonoBehaviour
    {
        public enum ChaserState { Dormant, Frozen, Chasing, Waiting, Caught, Stunned, Reaching }

        public FinaleConfig config;
        public Animator animator;
        [Tooltip("Animator state with the looping walk clip.")]
        public string walkStateName = "Walk";
        [Tooltip("Optional looping Animator state for the Reaching wind-up.")]
        public string reachStateName = "Reach";
        [Tooltip("Optional one-shot Animator state for the DeathCam Grab pose.")]
        public string grabStateName = "Grab";

        /// <summary>The character this robot used to be (assigned by CopyRegistry; shown on its wrist tag).</summary>
        public string characterName;

        public float StunTimer { get; private set; }
        ChaserState beforeStun;

        public ChaserState State { get; private set; } = ChaserState.Dormant;

        /// <summary>Visible flag: lit by any switched-on flashlight this frame (White or UV).</summary>
        public bool IsLit { get; internal set; }

        /// <summary>Lit by a beam that freezes (White; UV only when FinaleConfig.uvFreezes).</summary>
        public bool IsLitByFreezingBeam { get; internal set; }

        /// <summary>Set by the director each frame: the player stands in the safe zone.</summary>
        public bool PlayerInSafeZone { get; internal set; }

        /// <summary>Set by the director each frame: this robot is within waitEdgeDistance of the safe zone.</summary>
        public bool NearSafeZone { get; internal set; }

        /// <summary>Debug (Ctrl+4): forced still regardless of light.</summary>
        public bool DebugFrozen { get; set; }

        public float Speed { get; private set; }
        public float Creep { get; private set; }
        public bool IsWatched { get; private set; }
        public bool HasFullSlot { get; internal set; } = true;
        public float CurrentSpeed => agent != null ? agent.speed : Speed;
        public bool IsTutorial { get; private set; }
        internal float CreepMaxScale { get; set; } = 1f;
        internal bool IsActivelyChasing => State == ChaserState.Chasing || State == ChaserState.Reaching;
        internal bool OccupiesChaseSlot => IsActivelyChasing && !IsLitByFreezingBeam && !DebugFrozen;
        /// <summary>Finale.md M7.3 layer (A / B / C); the per-layer look is P3.</summary>
        public FarmSide.Story.Identity.RobotLayer Layer { get; set; } = FarmSide.Story.Identity.RobotLayer.C;
        /// <summary>V0.5 S3: saved sex of the Sunshine this robot represents (Male = Player.vrm, Female = Plaxer.vrm).</summary>
        public FarmSide.Story.Identity.SunshineSex Sex { get; set; }

        /// <summary>Standing off the NavMesh (in a niche) until it wakes and steps out.</summary>
        public bool IsOffMesh => agent != null && !agent.enabled;

        /// <summary>Raised once when this robot touches the player.</summary>
        public event Action<Chaser> Caught;
        /// <summary>Raised when this robot enters Reaching.</summary>
        public event Action<Chaser> ReachStarted;

        NavMeshAgent agent;
        Transform head, chest;
        float unlitFor, nextRepath, nextWatchCheck, animBaseSpeed = 1f;
        float servoBaseVolume = 1f, servoBasePitch = 1f;
        float nextWhisper, nextFreeze, stepDistance, eyeStart = -1f;
        float reachElapsed, ikReachWeight, forcedFreezeTimer;
        bool hasWalkState, hasReachState, hasGrabState;
        bool ikReachActive, grabPoseActive, ikCallbackSeen;
        Vector3 ikLeftTarget, ikRightTarget, ikLookTarget;
        ChaserIKRelay ikRelay;
        static bool warnedMissingReachClip;
        Vector3 lastAudioPosition;
        FinaleAudio audioHub;
        Renderer[] eyes;
        MaterialPropertyBlock eyeProperties;
        bool woke;
        static readonly RaycastHit[] WatchHits = new RaycastHit[16];
        internal AudioSource ServoSource { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => warnedMissingReachClip = false;

        internal void ConfigureAudio(FinaleAudio hub)
        {
            audioHub = hub;
            ResetAudioMotion();
            if (hub == null || hub.config == null) return;
            if (State == ChaserState.Chasing) Wake();
        }

        internal void ResetAudioMotion()
        {
            lastAudioPosition = transform.position;
            stepDistance = 0f;
        }

        void OnDisable()
        {
            if (ServoSource != null) ServoSource.Stop();
            ResetAudioMotion();
            HideWakeEyes();
        }

        internal void HideWakeEyes()
        {
            eyeStart = -1f;
            if (eyes == null) return;
            foreach (var eye in eyes)
                if (eye != null) eye.enabled = false;
        }

        internal void UpdateAudio(bool running, Vector3 listener)
        {
            if (audioHub == null || audioHub.config == null) return;
            var sounds = audioHub.config;
            Vector3 movement = transform.position - lastAudioPosition;
            lastAudioPosition = transform.position;
            movement.y = 0f;
            float distance = movement.magnitude;
            bool chasing = running && IsActivelyChasing && !DebugFrozen;
            float volScale = ChaserPacingMath.AudioVolumeScale(Creep, Cfg(c => c.creepAudioVolumeBoost, 0.2f));
            float pitchScale = ChaserPacingMath.AudioPitchScale(Creep, Cfg(c => c.creepAudioPitchBoost, 0.15f));
            if (chasing && sounds.servo.clip != null)
            {
                if (ServoSource == null)
                {
                    ServoSource = audioHub.CreateSource("Servo loop", transform);
                    audioHub.Configure(ServoSource, sounds.servo, true, true);
                    servoBaseVolume = ServoSource.volume;
                    servoBasePitch = ServoSource.pitch;
                }
                ServoSource.volume = Mathf.Clamp01(servoBaseVolume * volScale);
                ServoSource.pitch = Mathf.Clamp(servoBasePitch * pitchScale, 0.1f, 3f);
                if (!ServoSource.isPlaying) ServoSource.Play();
            }
            else if (ServoSource != null && ServoSource.isPlaying) ServoSource.Stop();

            if (chasing && distance > sounds.movementThreshold * Time.deltaTime)
            {
                stepDistance += distance;
                float step = Mathf.Max(0.05f, sounds.stepLength);
                if (stepDistance >= step)
                {
                    stepDistance %= step;
                    audioHub.Play(sounds.footsteps, transform, pitchScale, volScale);
                }
            }
            else if (!chasing) stepDistance = 0f;

            if (chasing && Time.time >= nextWhisper &&
                (HeadPoint - listener).sqrMagnitude <= sounds.whisperDistance * sounds.whisperDistance)
            {
                if (audioHub.PlayWhisper(head != null ? head : transform) || sounds.whisper.clip == null)
                    ScheduleWhisper();
                else nextWhisper = Time.time + 0.5f;
            }

            if (eyeStart < 0f || eyes == null) return;
            float fade = Mathf.Max(0.01f, sounds.eyeFadeSeconds);
            float intensity = 1f - Mathf.Clamp01((Time.time - eyeStart - sounds.eyeHoldSeconds) / fade);
            eyeProperties.SetFloat("_Intensity", intensity);
            foreach (var eye in eyes)
            {
                if (eye == null) continue;
                eye.enabled = intensity > 0f;
                eye.SetPropertyBlock(eyeProperties);
            }
            if (intensity <= 0f) eyeStart = -1f;
        }

        void ScheduleWhisper()
        {
            var interval = audioHub.config.whisperInterval;
            float minimum = Mathf.Max(0.1f, interval.x);
            nextWhisper = Time.time + UnityEngine.Random.Range(minimum, Mathf.Max(minimum, interval.y));
        }

        void Wake()
        {
            if (woke) return;
            woke = true;
            ScheduleWhisper();
            audioHub.Play(audioHub.config.wake, head != null ? head : transform);
            if (head == null || config == null || config.tagGlowMaterial == null) return;

            var sounds = audioHub.config;
            eyeStart = Time.time;
            eyeProperties = new MaterialPropertyBlock();
            eyeProperties.SetColor("_BaseColor", sounds.eyeColor);
            eyeProperties.SetFloat("_Intensity", 1f);
            eyes = new Renderer[2];
            for (int i = 0; i < eyes.Length; i++)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = "Wake eye";
                eye.transform.SetParent(transform, false);
                Vector3 offset = sounds.eyeOffset;
                if (i == 0) offset.x = -offset.x;
                eye.transform.position = head.position + transform.TransformVector(offset);
                eye.transform.localScale = Vector3.one * sounds.eyeDiameter;
                eye.transform.SetParent(head, true);
                var collider = eye.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                var renderer = eye.GetComponent<Renderer>();
                renderer.sharedMaterial = config.tagGlowMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.SetPropertyBlock(eyeProperties);
                eyes[i] = renderer;
            }
        }

        int walkHash, reachHash, grabHash;
        bool steppingOut;
        Vector3 stepOutTarget;

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        void OnDestroy()
        {
            if (ikRelay != null) ikRelay.OnIK -= HandleAnimatorIK;
        }

        /// <summary>Called right after spawning.</summary>
        public void Init(FinaleConfig cfg, string displayName, float speed, ChaserState initial, System.Random rng, Vector3 facePoint)
        {
            config = cfg;
            characterName = displayName;
            name = "Chaser_" + displayName;
            Speed = speed;
            Creep = 0f;
            IsWatched = false;
            HasFullSlot = true;
            IsTutorial = false;
            CreepMaxScale = 1f;
            forcedFreezeTimer = 0f;
            reachElapsed = 0f;
            ikReachActive = false;
            grabPoseActive = false;
            ikReachWeight = 0f;
            nextWatchCheck = Time.time + (float)rng.NextDouble() * Cfg(c => c.watchedCheckInterval, 0.1f);

            agent.speed = Mathf.Min(speed, Cfg(c => c.maxRobotSpeed, 2.2f));
            agent.angularSpeed = 240f;
            agent.acceleration = 6f;
            agent.stoppingDistance = 0f;
            agent.radius = 0.3f;
            agent.height = 1.7f;
            agent.autoBraking = false;
            if (agent.isOnNavMesh) agent.isStopped = true;

            // Face roughly toward the entrance (+- spread degrees).
            Vector3 to = facePoint - transform.position;
            to.y = 0f;
            float yaw = to.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(to).eulerAngles.y : 0f;
            float spread = cfg != null ? cfg.initialYawSpread : 60f;
            yaw += (float)(rng.NextDouble() * 2.0 - 1.0) * spread;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (animator != null)
            {
                animator.applyRootMotion = false;
                hasWalkState = ResolveAnimatorState(walkStateName, out walkHash);
                hasReachState = ResolveAnimatorState(reachStateName, out reachHash);
                hasGrabState = ResolveAnimatorState(grabStateName, out grabHash);
                if (hasWalkState)
                {
                    animator.Play(walkHash, 0, (float)rng.NextDouble());   // a different frozen pose for each one
                    animator.Update(0f);
                }
                else
                {
                    Debug.LogWarning($"[Finale] {name}: Animator has no '{walkStateName}' state (run FarmSide/Tools/Build/Finale/Build Chaser Prefab).", this);
                }
                head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                chest = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
                animBaseSpeed = MeasureAnimSpeed();

                ikRelay = animator.GetComponent<ChaserIKRelay>();
                if (ikRelay == null) ikRelay = animator.gameObject.AddComponent<ChaserIKRelay>();
                ikRelay.OnIK -= HandleAnimatorIK;
                ikRelay.OnIK += HandleAnimatorIK;
            }

            SetState(initial, true);
        }

        bool ResolveAnimatorState(string stateName, out int hash)
        {
            hash = 0;
            if (animator == null || string.IsNullOrEmpty(stateName) ||
                animator.runtimeAnimatorController == null || animator.layerCount <= 0)
                return false;
            int shortHash = Animator.StringToHash(stateName);
            if (animator.HasState(0, shortHash)) { hash = shortHash; return true; }
            int fullHash = Animator.StringToHash("Base Layer." + stateName);
            if (animator.HasState(0, fullHash)) { hash = fullHash; return true; }
            return false;
        }

        /// <summary>Exact facing (death spot: the dead player's yaw; niche: the anchor's forward).</summary>
        public void SetFacing(Vector3 forward)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(forward.normalized);
        }

        /// <summary>Stand at a spot that is not on the NavMesh (a niche): the agent is off until the robot wakes.</summary>
        public void PlaceOffMesh(Vector3 position, Vector3 forward)
        {
            agent.enabled = false;
            transform.position = position;
            SetFacing(forward);
        }

        /// <summary>Hang the (unlit) name tag on the left wrist. Call after Init (the pose is set).</summary>
        public void AttachNameTag()
        {
            if (animator == null || !animator.isHuman || config == null) return;
            var hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if (hand == null || lower == null) return;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            NameTag.AttachToWrist(hand, lower, hips, config, characterName);
        }

        float MeasureAnimSpeed()
        {
            if (config != null && config.walkAnimBaseSpeed > 0.05f) return config.walkAnimBaseSpeed;
            var controller = animator != null ? animator.runtimeAnimatorController : null;
            if (controller != null)
                foreach (var clip in controller.animationClips)
                {
                    if (clip == null) continue;
                    Vector3 v = clip.averageSpeed;
                    float s = new Vector2(v.x, v.z).magnitude;
                    if (s > 0.1f) return s;
                }
            return 1f;
        }

        // ------------------------------------------------------------------ light check points

        public Vector3 HeadPoint => head != null ? head.position : transform.position + Vector3.up * (config != null ? config.headFallbackHeight : 1.55f);
        public Vector3 ChestPoint => chest != null ? chest.position : transform.position + Vector3.up * (config != null ? config.chestFallbackHeight : 1.2f);

        // ------------------------------------------------------------------ state machine

        /// <summary>Advance the state machine. The director has set the light and safe-zone flags for this frame.</summary>
        public void Tick(float deltaTime, bool hasPlayer, Vector3 playerFeet, bool invincible)
        {
            if (State == ChaserState.Caught) return;
            bool lit = IsLitByFreezingBeam || DebugFrozen;
            if (State == ChaserState.Stunned)
            {
                StunTimer = Mathf.Max(0f, StunTimer - deltaTime);
                if (StunTimer > 0f) return;
                SetState(lit ? ChaserState.Frozen : beforeStun);
            }

            switch (State)
            {
                case ChaserState.Dormant:
                    if (lit) SetState(ChaserState.Frozen);
                    else if (hasPlayer && FinalePlayer.Flat(transform.position, playerFeet) < Cfg(c => c.wakeDistance, 3f)) SetState(ChaserState.Chasing);
                    break;

                case ChaserState.Frozen:
                    if (forcedFreezeTimer > 0f)
                    {
                        forcedFreezeTimer = Mathf.Max(0f, forcedFreezeTimer - deltaTime);
                        unlitFor = 0f;
                        Hold();
                        if (forcedFreezeTimer <= 0f && !lit)
                            SetState(ChaserState.Chasing);
                        break;
                    }
                    if (lit)
                    {
                        unlitFor = 0f;
                        Hold();
                    }
                    else
                    {
                        unlitFor += deltaTime;
                        if (unlitFor > Cfg(c => c.unfreezeDelay, 0.25f)) SetState(ChaserState.Chasing);
                        else Hold();
                    }
                    break;

                case ChaserState.Chasing:
                    if (lit)
                    {
                        SetState(ChaserState.Frozen);
                        break;
                    }
                    if (steppingOut || IsOffMesh)
                    {
                        StepOut(deltaTime);
                        break;
                    }
                    if (PlayerInSafeZone && NearSafeZone)
                    {
                        SetState(ChaserState.Waiting);
                        break;
                    }
                    UpdateWatched(hasPlayer);
                    Creep = ChaserPacingMath.StepCreep(Creep, deltaTime, Cfg(c => c.creepRampSeconds, 4f),
                        canGrow: !IsWatched && HasFullSlot, shouldReset: false);
                    ApplyDynamicSpeed();
                    if (hasPlayer) Chase(playerFeet);
                    if (animator != null)
                    {
                        float v = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
                        animator.speed = animBaseSpeed > 0.01f ? v / animBaseSpeed : 1f;
                    }
                    if (!ikReachActive)
                        ikReachWeight = Mathf.MoveTowards(ikReachWeight, 0f, deltaTime / Mathf.Max(0.05f, Cfg(c => c.reachIkBlendSeconds, 0.25f)));
                    if (hasPlayer && !PlayerInSafeZone
                        && FinalePlayer.Flat(transform.position, playerFeet) <= Cfg(c => c.reachDistance, 1.3f)
                        && Mathf.Abs(playerFeet.y - transform.position.y) < Cfg(c => c.catchHeight, 1.5f))
                    {
                        SetState(ChaserState.Reaching);
                    }
                    break;

                case ChaserState.Reaching:
                    if (lit)
                    {
                        SetState(ChaserState.Frozen);
                        break;
                    }
                    if (PlayerInSafeZone)
                    {
                        SetState(ChaserState.Chasing);
                        break;
                    }
                    UpdateWatched(hasPlayer);
                    Creep = ChaserPacingMath.StepCreep(Creep, deltaTime, Cfg(c => c.creepRampSeconds, 4f),
                        canGrow: !IsWatched && HasFullSlot, shouldReset: false);
                    ApplyDynamicSpeed(Cfg(c => c.reachSpeedMultiplier, 0.5f));
                    if (hasPlayer) Chase(playerFeet);
                    if (animator != null)
                    {
                        if (hasReachState) animator.speed = 1f;
                        else
                        {
                            float v = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
                            animator.speed = animBaseSpeed > 0.01f ? v / animBaseSpeed : 1f;
                        }
                    }
                    if (!hasReachState)
                    {
                        ikReachWeight = Mathf.MoveTowards(ikReachWeight, 1f, deltaTime / Mathf.Max(0.05f, Cfg(c => c.reachIkBlendSeconds, 0.25f)));
                        UpdateReachIKTargets();
                    }
                    reachElapsed += deltaTime;
                    float reachDur = config != null ? config.EffectivePacing().ReachSeconds : 0.4f;
                    if (IsTutorial)
                    {
                        if (reachElapsed >= reachDur)
                        {
                            IsTutorial = false;
                            forcedFreezeTimer = Cfg(c => c.tutorialFreezeSeconds, 2f);
                            Debug.Log($"[Finale] {name}: tutorial first reach ended -> frozen for {forcedFreezeTimer:0.0} s (now normal robot).", this);
                            SetState(ChaserState.Frozen);
                        }
                        break;
                    }
                    float flatDist = hasPlayer ? FinalePlayer.Flat(transform.position, playerFeet) : float.PositiveInfinity;
                    float dy = hasPlayer ? Mathf.Abs(playerFeet.y - transform.position.y) : float.PositiveInfinity;
                    var outcome = ChaserPacingMath.EvaluateReach(
                        reachElapsed, reachDur, flatDist, dy,
                        Cfg(c => c.reachCatchDistance, 0.8f), Cfg(c => c.catchHeight, 1.5f),
                        invincible, lit: false);
                    if (outcome == ReachOutcome.Catch)
                    {
                        SetState(ChaserState.Caught);
                        Caught?.Invoke(this);
                    }
                    else if (outcome == ReachOutcome.Miss)
                    {
                        SetState(ChaserState.Chasing);
                    }
                    break;

                case ChaserState.Waiting:
                    if (lit)
                    {
                        SetState(ChaserState.Frozen);
                        break;
                    }
                    if (!PlayerInSafeZone)
                    {
                        SetState(ChaserState.Chasing);
                        break;
                    }
                    Hold();
                    if (hasPlayer) TurnToward(playerFeet, deltaTime);
                    break;
            }
        }

        public void Stun(float seconds)
        {
            if (seconds <= 0f || State == ChaserState.Caught) return;
            forcedFreezeTimer = 0f;
            if (State != ChaserState.Stunned) beforeStun = State == ChaserState.Reaching ? ChaserState.Chasing : State;
            StunTimer = Mathf.Max(StunTimer, seconds);
            SetState(ChaserState.Stunned);
        }

        internal void MarkAsTutorial() => IsTutorial = true;

        /// <summary>A "noise" signal: wakes a dormant robot that is close enough to the player.</summary>
        public void OnNoise(bool hasPlayer, Vector3 playerFeet)
        {
            if (State != ChaserState.Dormant || !hasPlayer) return;
            if (FinalePlayer.Flat(transform.position, playerFeet) < Cfg(c => c.noiseWakeDistance, 8f))
            {
                Debug.Log($"[Finale] {name}: woken by noise", this);
                SetState(ChaserState.Chasing);
            }
        }

        /// <summary>Wake straight into Chasing (spawns behind the player).</summary>
        public void StartChasing() => SetState(ChaserState.Chasing);

        void Chase(Vector3 playerFeet)
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = false;
            if (Time.time < nextRepath) return;
            nextRepath = Time.time + Cfg(c => c.repathInterval, 0.25f);
            // In the safe zone the player is off the NavMesh: head for the nearest point on it (the zone's edge).
            float radius = PlayerInSafeZone ? Cfg(c => c.safeZoneSampleRadius, 8f) : 2f;
            if (NavMesh.SamplePosition(playerFeet, out var hit, radius, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        /// <summary>Niche robots: walk (no agent) to the nearest NavMesh point, then hand over to the agent.</summary>
        void StepOut(float deltaTime)
        {
            if (!steppingOut)
            {
                if (!NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas))
                {
                    Hold();
                    return;   // no NavMesh nearby (not baked?): stay put
                }
                stepOutTarget = hit.position;
                steppingOut = true;
            }
            Vector3 to = stepOutTarget - transform.position;
            float speed = Cfg(c => c.stepOutSpeed, 1f);
            float step = speed * deltaTime;
            if (to.magnitude <= step + 0.01f)
            {
                transform.position = stepOutTarget;
                steppingOut = false;
                agent.enabled = true;
                agent.Warp(stepOutTarget);
                nextRepath = 0f;
                return;
            }
            transform.position += to.normalized * step;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 360f * deltaTime);
            if (animator != null) animator.speed = animBaseSpeed > 0.01f ? speed / animBaseSpeed : 1f;
        }

        void TurnToward(Vector3 point, float deltaTime)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to),
                Cfg(c => c.waitTurnSpeed, 120f) * deltaTime);
        }

        internal void Hold()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            if (ServoSource != null && ServoSource.isPlaying) ServoSource.Stop();
            if (animator != null) animator.speed = 0f;
        }

        internal void PositionForDeathCam(Vector3 worldPos, Vector3 playerHead)
        {
            steppingOut = false;
            if (agent != null) agent.enabled = false;
            transform.position = worldPos;
            Vector3 toHead = playerHead - worldPos;
            toHead.y = 0f;
            if (toHead.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(toHead.normalized);
            if (animator != null) animator.speed = 1f;
        }

        void SetState(ChaserState next, bool force = false)
        {
            if (!force && next == State) return;
            var previous = State;
            State = next;
            unlitFor = 0f;
            switch (next)
            {
                case ChaserState.Dormant:
                case ChaserState.Waiting:
                case ChaserState.Stunned:
                    Creep = 0f;
                    IsWatched = false;
                    ikReachActive = false;
                    grabPoseActive = false;
                    ikReachWeight = 0f;
                    Hold();
                    break;
                case ChaserState.Frozen:
                case ChaserState.Caught:
                    Creep = 0f;
                    IsWatched = false;
                    Hold();
                    break;
                case ChaserState.Chasing:
                    nextRepath = 0f;
                    nextWatchCheck = 0f;
                    ikReachActive = false;
                    grabPoseActive = false;
                    if (previous == ChaserState.Reaching && hasWalkState && hasReachState && animator != null)
                        animator.CrossFade(walkHash, 0.12f, 0);
                    if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                    break;
                case ChaserState.Reaching:
                    reachElapsed = 0f;
                    nextRepath = 0f;
                    if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                    if (hasReachState && animator != null)
                    {
                        ikReachActive = false;
                        animator.CrossFade(reachHash, 0.1f, 0);
                    }
                    else
                    {
                        ikReachActive = true;
                        UpdateReachIKTargets();
                    }
                    break;
            }
            if (!force) Debug.Log($"[Finale] {name}: {previous} -> {next}", this);
            if (next == ChaserState.Reaching)
            {
                if (audioHub != null && audioHub.config != null)
                {
                    if (audioHub.config.reach.clip != null) audioHub.PlayAt(audioHub.config.reach, HeadPoint);
                    else if (!warnedMissingReachClip)
                    {
                        warnedMissingReachClip = true;
                        Debug.LogWarning("[Finale] FinaleAudioConfig.reach clip is missing; Reaching plays silently.", this);
                    }
                }
                ReachStarted?.Invoke(this);
            }
            if (audioHub == null || audioHub.config == null) return;
            if (next == ChaserState.Chasing) Wake();
            if (!IsActivelyChasing && ServoSource != null) ServoSource.Stop();
            if (woke && next == ChaserState.Frozen && IsLitByFreezingBeam && Time.time >= nextFreeze)
            {
                audioHub.Play(audioHub.config.freeze, transform);
                nextFreeze = Time.time + audioHub.config.freezeCooldown;
            }
            if (next == ChaserState.Stunned && previous != ChaserState.Stunned)
                audioHub.Play(audioHub.config.stun, transform);
        }

        void ApplyDynamicSpeed(float extraMultiplier = 1f)
        {
            if (agent == null || !agent.enabled) return;
            float creepMax = (config != null ? config.EffectivePacing().CreepMaxMultiplier : 1.6f) * Mathf.Max(1f, CreepMaxScale);
            float computed = ChaserPacingMath.ComputeSpeed(
                Speed,
                Creep,
                creepMax,
                IsWatched,
                Cfg(c => c.watchedMultiplier, 0.6f),
                HasFullSlot,
                Cfg(c => c.overflowMultiplier, 0.4f),
                Cfg(c => c.maxRobotSpeed, 2.2f));
            agent.speed = Mathf.Min(computed * extraMultiplier, Cfg(c => c.maxRobotSpeed, 2.2f));
        }

        internal void PlayGrabPose()
        {
            if (animator != null) animator.speed = 1f;
            if (hasGrabState && animator != null)
            {
                grabPoseActive = false;
                animator.CrossFade(grabHash, 0.08f, 0);
            }
            else
            {
                grabPoseActive = true;
                ikReachWeight = 1f;
                UpdateReachIKTargets();
            }
        }

        void UpdateReachIKTargets()
        {
            if (FinalePlayer.Exists && FinalePlayer.Camera != null)
            {
                Transform cam = FinalePlayer.Camera.transform;
                float sideOffset = Cfg(c => c.reachIkHeadSideOffset, 0.15f);
                Vector3 headPos = cam.position;
                Vector3 right = Vector3.Cross(Vector3.up, (headPos - transform.position).normalized);
                if (right.sqrMagnitude < 1e-4f) right = cam.right;
                right.y = 0f;
                right.Normalize();
                ikLeftTarget = headPos - right * sideOffset;
                ikRightTarget = headPos + right * sideOffset;
                ikLookTarget = headPos;
            }
            else
            {
                Vector3 center = HeadPoint + transform.forward * 0.55f;
                float sideOffset = Cfg(c => c.reachIkHeadSideOffset, 0.15f);
                ikLeftTarget = center - transform.right * sideOffset;
                ikRightTarget = center + transform.right * sideOffset;
                ikLookTarget = center;
            }
        }

        void HandleAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || animator == null || !animator.isHuman) return;
            ikCallbackSeen = true;
            if (ikReachWeight <= 0.001f)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                animator.SetLookAtWeight(0f);
                return;
            }
            if (State == ChaserState.Reaching || grabPoseActive) UpdateReachIKTargets();
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, ikReachWeight);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, ikReachWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, ikLeftTarget);
            animator.SetIKPosition(AvatarIKGoal.RightHand, ikRightTarget);
            animator.SetLookAtWeight(ikReachWeight * 0.8f, ikReachWeight * 0.25f, ikReachWeight * 0.8f);
            animator.SetLookAtPosition(ikLookTarget);
        }

        void LateUpdate()
        {
            // Procedural lean + head look fallback when Animator IK Pass is not active.
            if ((State != ChaserState.Reaching && !grabPoseActive) || hasReachState || ikCallbackSeen ||
                ikReachWeight <= 0.001f || !FinalePlayer.Exists)
                return;
            if (chest != null)
                chest.localRotation = chest.localRotation * Quaternion.Euler(18f * ikReachWeight, 0f, 0f);
            if (head != null && FinalePlayer.Camera != null)
            {
                Vector3 toCam = FinalePlayer.Camera.transform.position - head.position;
                if (toCam.sqrMagnitude > 1e-4f)
                    head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(toCam), ikReachWeight);
            }
        }

        void UpdateWatched(bool hasPlayer)
        {
            if (!hasPlayer || FinalePlayer.Camera == null)
            {
                IsWatched = false;
                return;
            }
            if (Time.time < nextWatchCheck) return;
            nextWatchCheck = Time.time + Cfg(c => c.watchedCheckInterval, 0.1f);
            IsWatched = CheckWatchedLineOfSight(FinalePlayer.Camera.transform);
        }

        bool CheckWatchedLineOfSight(Transform cam)
        {
            Vector3 origin = cam.position;
            Vector3 toHead = HeadPoint - origin;
            if (toHead.sqrMagnitude < 1e-4f) return true;
            if (Vector3.Angle(cam.forward, toHead) > Cfg(c => c.watchedAngle, 50f)) return false;
            return HasClearSightRay(origin, HeadPoint) || HasClearSightRay(origin, ChestPoint);
        }

        bool HasClearSightRay(Vector3 origin, Vector3 target)
        {
            Vector3 to = target - origin;
            float distance = to.magnitude;
            if (distance < 1e-3f) return true;
            int mask = config != null ? config.beamBlockMask.value : ~0;
            int n = Physics.RaycastNonAlloc(origin, to / distance, WatchHits, distance, mask, QueryTriggerInteraction.Ignore);
            var blockers = WatchHits;
            if (n == WatchHits.Length)
            {
                blockers = Physics.RaycastAll(origin, to / distance, distance, mask, QueryTriggerInteraction.Ignore);
                n = blockers.Length;
            }
            for (int i = 0; i < n; i++)
            {
                var col = blockers[i].collider;
                if (col == null || IgnoredWatchBlocker(col)) continue;
                return false;
            }
            return true;
        }

        bool IgnoredWatchBlocker(Collider col)
        {
            if (col.transform.IsChildOf(transform) || col.GetComponentInParent<Chaser>() == this) return true;
            if (col.GetComponentInParent<FlashlightBeam>() != null) return true;
            if (col.GetComponentInParent<XROrigin>() != null) return true;
            if (col.GetComponentInParent<CharacterController>() != null) return true;
            return false;
        }

        float Cfg(Func<FinaleConfig, float> get, float fallback) => config != null ? get(config) : fallback;
    }

    internal sealed class ChaserIKRelay : MonoBehaviour
    {
        public event Action<int> OnIK;
        void OnAnimatorIK(int layerIndex) => OnIK?.Invoke(layerIndex);
    }
}
