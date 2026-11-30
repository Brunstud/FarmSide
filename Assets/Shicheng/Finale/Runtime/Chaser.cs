using System;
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
        public enum ChaserState { Dormant, Frozen, Chasing, Waiting, Caught, Stunned }

        public FinaleConfig config;
        public Animator animator;
        [Tooltip("Animator state with the looping walk clip.")]
        public string walkStateName = "Walk";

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
        /// <summary>Finale.md M7.3 layer (A / B / C); the per-layer look is P3.</summary>
        public FarmSide.Story.Identity.RobotLayer Layer { get; set; } = FarmSide.Story.Identity.RobotLayer.C;
        /// <summary>V0.5 S3: saved sex of the Sunshine this robot represents (Male = Player.vrm, Female = Plaxer.vrm).</summary>
        public FarmSide.Story.Identity.SunshineSex Sex { get; set; }

        /// <summary>Standing off the NavMesh (in a niche) until it wakes and steps out.</summary>
        public bool IsOffMesh => agent != null && !agent.enabled;

        /// <summary>Raised once when this robot touches the player.</summary>
        public event Action<Chaser> Caught;

        NavMeshAgent agent;
        Transform head, chest;
        float unlitFor, nextRepath, animBaseSpeed = 1f;
        float nextWhisper, nextFreeze, stepDistance, eyeStart = -1f;
        Vector3 lastAudioPosition;
        FinaleAudio audioHub;
        Renderer[] eyes;
        MaterialPropertyBlock eyeProperties;
        bool woke;
        internal AudioSource ServoSource { get; private set; }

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
            bool chasing = running && State == ChaserState.Chasing && !DebugFrozen;
            if (chasing && sounds.servo.clip != null)
            {
                if (ServoSource == null)
                {
                    ServoSource = audioHub.CreateSource("Servo loop", transform);
                    audioHub.Configure(ServoSource, sounds.servo, true, true);
                }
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
                    audioHub.Play(sounds.footsteps, transform);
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

        int walkHash;
        bool steppingOut;
        Vector3 stepOutTarget;

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        /// <summary>Called right after spawning.</summary>
        public void Init(FinaleConfig cfg, string displayName, float speed, ChaserState initial, System.Random rng, Vector3 facePoint)
        {
            config = cfg;
            characterName = displayName;
            name = "Chaser_" + displayName;
            Speed = speed;

            agent.speed = speed;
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
                walkHash = Animator.StringToHash(walkStateName);
                int fullPath = Animator.StringToHash("Base Layer." + walkStateName);
                bool hasWalk = animator.runtimeAnimatorController != null && animator.layerCount > 0;
                if (hasWalk && !animator.HasState(0, walkHash))
                {
                    if (animator.HasState(0, fullPath)) walkHash = fullPath;
                    else hasWalk = false;
                }
                if (hasWalk)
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
            }

            SetState(initial, true);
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
                    if (hasPlayer) Chase(playerFeet);
                    if (animator != null)
                    {
                        float v = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
                        animator.speed = animBaseSpeed > 0.01f ? v / animBaseSpeed : 1f;
                    }
                    if (hasPlayer && !invincible && !PlayerInSafeZone
                        && FinalePlayer.Flat(transform.position, playerFeet) < Cfg(c => c.catchDistance, 0.7f)
                        && Mathf.Abs(playerFeet.y - transform.position.y) < Cfg(c => c.catchHeight, 1.5f))
                    {
                        SetState(ChaserState.Caught);
                        Caught?.Invoke(this);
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
            if (State != ChaserState.Stunned) beforeStun = State;
            StunTimer = Mathf.Max(StunTimer, seconds);
            SetState(ChaserState.Stunned);
        }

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

        void Hold()
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            if (animator != null) animator.speed = 0f;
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
                case ChaserState.Frozen:
                case ChaserState.Waiting:
                case ChaserState.Caught:
                case ChaserState.Stunned:
                    Hold();
                    break;
                case ChaserState.Chasing:
                    nextRepath = 0f;
                    if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                    break;
            }
            if (!force) Debug.Log($"[Finale] {name}: {previous} -> {next}", this);
            if (audioHub == null || audioHub.config == null) return;
            if (next == ChaserState.Chasing) Wake();
            if (next != ChaserState.Chasing && ServoSource != null) ServoSource.Stop();
            if (woke && next == ChaserState.Frozen && IsLitByFreezingBeam && Time.time >= nextFreeze)
            {
                audioHub.Play(audioHub.config.freeze, transform);
                nextFreeze = Time.time + audioHub.config.freezeCooldown;
            }
            if (next == ChaserState.Stunned && previous != ChaserState.Stunned)
                audioHub.Play(audioHub.config.stun, transform);
        }

        float Cfg(Func<FinaleConfig, float> get, float fallback) => config != null ? get(config) : fallback;
    }
}
