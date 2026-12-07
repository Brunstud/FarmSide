using System;
using System.Collections.Generic;
using FarmSide.Story.Identity;
using UnityEngine;
using UnityEngine.AI;

namespace FarmSide.Finale
{
    /// <summary>
    /// Spawns and drives the chasers.
    ///   - Rounds: the layered roster of CopyRegistry (Finale.md M7.3): A (#1, #2 + Tea deaths, fastest), B (#3 + Chase 1
    ///     deaths), C (Finale deaths, slowest). C robots stand where that death happened (when it happened in this
    ///     scene); A / B robots stand in niches or at free NavMesh positions. Speed = FinaleConfig.LayerSpeed(layer).
    ///   - Excluded areas (spawns and the death-spot push): entranceClearRadius around the entrance, exitClearRadius
    ///     around the exit, and the safe zone.
    ///   - Every frame (while running): light test for each robot (head and chest against every switched-on
    ///     flashlight), the safe-zone flags, then the robot's state machine.
    ///   - Intermittent: every respawnIntervalMin..Max seconds, one Chasing robot behind the player (out of every beam).
    ///   - GameEvents "noise" wakes dormant robots near the player.
    /// </summary>
    public class ChaserDirector : MonoBehaviour
    {
        public FinaleConfig config;
        public Chaser chaserPrefab;
        [Tooltip("Female porcelain robot prefab built from Plaxer.vrm. Falls back to chaserPrefab until assigned.")]
        public Chaser chaserFemalePrefab;
        public CopyRegistry registry;
        [Tooltip("Finale_Root: the room space (local X -width/2..width/2, Z 0..length).")]
        public Transform roomRoot;
        [Tooltip("Parent of the spawned robots.")]
        public Transform container;
        public Transform entrancePoint;
        public Transform exitPoint;
        [Tooltip("The safe zone in front of the entrance (box footprint; not on the NavMesh).")]
        public BoxCollider safeZone;
        [Tooltip("Searched for SpawnAnchors (the niches) - normally Finale_Root/Generated.")]
        public Transform anchorRoot;

        public readonly List<Chaser> Chasers = new List<Chaser>();

        /// <summary>Light tests and state machines run only while true (FinaleController sets it).</summary>
        public bool Running { get; set; }
        public FinaleConfig.ChaserMode ChaserMode => FinaleConfig.DebugEnabled
            ? (chaserModeOverride ?? config?.chaserMode ?? FinaleConfig.ChaserMode.Normal) : FinaleConfig.ChaserMode.Normal;
        public bool Invincible => FinaleConfig.DebugEnabled && (invincibleOverride ?? config?.invincible ?? false);
        FinaleConfig.ChaserMode? chaserModeOverride;
        bool? invincibleOverride;
        bool roundSpawned;
        FinaleConfig.ChaserMode spawnedMode;

        /// <summary>Debug Ctrl+4: hold every robot still.</summary>
        public bool DebugFreezeAll { get; private set; }

        /// <summary>The player (feet) is inside the safe zone (updated every frame while running).</summary>
        public bool PlayerInSafeZone { get; private set; }

        public const string SignalSurge = "finale:surge";

        /// <summary>Seconds until the next spawn behind the player (NaN when not running).</summary>
        public float RespawnCountdown => Running ? Mathf.Max(0f, nextRespawnAt - Time.time) : float.NaN;
        public bool SurgeTriggered { get; private set; }
        public Chaser TutorialChaser { get; private set; }
        public string TutorialChaserName => TutorialChaser != null ? TutorialChaser.characterName : null;

        /// <summary>A robot touched the player.</summary>
        public event Action<Chaser> PlayerCaught;
        public event Action<Chaser> ChaserReachStarted;
        public event Action<Chaser, bool> RobotSpawned;
        public FinaleAudio audioHub;

        static readonly List<Vector3> NoSpots = new List<Vector3>();
        System.Random rng = new System.Random();
        float nextRespawnAt;
        float respawnGraceUntil;
        bool pendingDeathGrace;
        bool tutorialAttemptedThisRound;
        int roundIndex;
        bool warnedMissingFemalePrefab;
        FinaleController cachedController;
        readonly List<Chaser> slotCandidates = new List<Chaser>();
        readonly List<float> slotDistances = new List<float>();
        readonly List<int> slotOrder = new List<int>();
        bool[] slotResults = new bool[FinaleConfig.RobotLimit];

        void Awake()
        {
            cachedController = GetComponent<FinaleController>();
        }

        public Chaser ResolvePrefab(SunshineSex sex) =>
            sex == SunshineSex.Female && chaserFemalePrefab != null ? chaserFemalePrefab : chaserPrefab;

        void OnEnable()
        {
            GameEvents.OnEvent += OnGameEvent;
            FlashlightBeam.Flashed += OnFlash;
        }
        void OnDisable()
        {
            GameEvents.OnEvent -= OnGameEvent;
            FlashlightBeam.Flashed -= OnFlash;
        }

        // ------------------------------------------------------------------ rounds

        public void ResumeRound()
        {
            Running = true;
            RefreshDebugMode();
            ScheduleRespawn();
            if (pendingDeathGrace)
            {
                pendingDeathGrace = false;
                respawnGraceUntil = Time.time + (config != null ? config.respawnGraceAfterDeath : 15f);
                nextRespawnAt = Mathf.Max(nextRespawnAt, respawnGraceUntil);
            }
        }

        /// <summary>Re-create the current roster. The registry is the only source of new death robots.</summary>
        public int SpawnRound() => SpawnRound(0);

        internal int SpawnRound(int newDeathNumber)
        {
            ClearAll();
            if (config == null) return 0;
            pendingDeathGrace = newDeathNumber > 0;
            if (newDeathNumber <= 0) respawnGraceUntil = 0f;
            SurgeTriggered = false;
            TutorialChaser = null;
            tutorialAttemptedThisRound = false;
            roundSpawned = true;
            spawnedMode = ChaserMode;
            if (spawnedMode == FinaleConfig.ChaserMode.None) return 0;
            roundIndex++;
            rng = new System.Random(unchecked(Environment.TickCount * 31 + roundIndex * 7919));

            var roster = registry != null ? new List<RobotSlot>(registry.Roster) : new List<RobotSlot>();
            var entry = new List<RobotSlot>();
            foreach (var slot in roster)
            {
                if (slot.Layer != RobotLayer.C) { entry.Add(slot); continue; }
                // C layer: where that Finale death happened (if it happened in this scene), else a free spot.
                bool known = registry.TryGetDeath(slot.FinaleDeathNumber, out var death);
                Vector3? spot = known ? DeathSpot(death.DeathFeet) : FirstSpot();
                if (!spot.HasValue) continue;
                var c = Spawn(spot.Value, slot.Name, LayerSpeed(slot.Layer), Chaser.ChaserState.Dormant,
                    known ? death.DeathForward : (Vector3?)null, null, newDeathNumber > 0 && slot.FinaleDeathNumber == newDeathNumber, slot.Layer, slot.Sex);
                if (c != null && known && slot.FinaleDeathNumber == newDeathNumber)
                    Debug.Log($"[Finale] {c.name} stands {FinalePlayer.Flat(spot.Value, death.DeathFeet):0.0} m from their death spot.", this);
            }

            // A / B: niches first, the layers mixed across the room.
            Shuffle(entry);
            var anchors = FreeAnchors();
            int onAnchors = Mathf.Min(anchors.Count, Mathf.RoundToInt(entry.Count * config.anchorSpawnFraction));
            for (int i = 0; i < onAnchors; i++)
            {
                var a = anchors[i];
                Spawn(NearestOnMesh(a.position), entry[i].Name, LayerSpeed(entry[i].Layer), Chaser.ChaserState.Dormant, a.forward, a.position,
                    false, entry[i].Layer, entry[i].Sex);
            }

            // The rest at random spots.
            int rest = entry.Count - onAnchors;
            var spots = PickSpots(rest);
            if (spots.Count < rest)
                Debug.LogWarning($"[Finale] only {spots.Count} of {rest} spawn spots found after {config.spawnAttempts} attempts (room too crowded / NavMesh not baked?).", this);
            for (int i = 0; i < spots.Count; i++)
                Spawn(spots[i], entry[onAnchors + i].Name, LayerSpeed(entry[onAnchors + i].Layer), Chaser.ChaserState.Dormant, null, null,
                    false, entry[onAnchors + i].Layer, entry[onAnchors + i].Sex);

            ScheduleRespawn();
            Debug.Log($"[Finale] round {roundIndex}: {Chasers.Count} chaser(s) (A {FinaleRoster.Count(roster, RobotLayer.A)}, " +
                      $"B {FinaleRoster.Count(roster, RobotLayer.B)}, C {FinaleRoster.Count(roster, RobotLayer.C)}) for " +
                      $"{registry?.Deaths ?? 0} Finale death(s) ({onAnchors} in niches).", this);
            return Chasers.Count;
        }

        float LayerSpeed(RobotLayer layer) => config.LayerSpeed(layer, (float)rng.NextDouble());

        Vector3? FirstSpot()
        {
            var spots = PickSpots(1);
            return spots.Count > 0 ? spots[0] : (Vector3?)null;
        }

        void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        List<Transform> FreeAnchors()
        {
            var result = new List<Transform>();
            if (anchorRoot == null) return result;
            foreach (var a in anchorRoot.GetComponentsInChildren<SpawnAnchor>())
            {
                if (a == null) continue;
                if (TooClose(a.transform.position, NoSpots, config.minSpacing)) continue;   // a robot already stands there
                result.Add(a.transform);
            }
            Shuffle(result);
            return result;
        }

        public void ClearAll()
        {
            roundSpawned = false;
            SurgeTriggered = false;
            TutorialChaser = null;
            tutorialAttemptedThisRound = false;
            foreach (var c in Chasers)
                if (c != null)
                {
                    c.Caught -= OnChaserCaught;
                    c.ReachStarted -= OnChaserReachStarted;
                    c.gameObject.SetActive(false);
                    Destroy(c.gameObject);
                }
            Chasers.Clear();
        }

        internal void HoldAll()
        {
            for (int i = 0; i < Chasers.Count; i++)
                if (Chasers[i] != null) Chasers[i].Hold();
        }

        internal Chaser FindBestForDebugDeathCam()
        {
            Vector3 feet = FinalePlayer.Exists ? FinalePlayer.Feet : Vector3.zero;
            Chaser bestActive = null;
            float bestActiveDist = float.PositiveInfinity;
            Chaser bestAny = null;
            float bestAnyDist = float.PositiveInfinity;

            for (int i = 0; i < Chasers.Count; i++)
            {
                var c = Chasers[i];
                if (c == null) continue;
                float d = FinalePlayer.Flat(c.transform.position, feet);
                if (c.IsActivelyChasing && d < bestActiveDist)
                {
                    bestActiveDist = d;
                    bestActive = c;
                }
                if (d < bestAnyDist)
                {
                    bestAnyDist = d;
                    bestAny = c;
                }
            }
            return bestActive != null ? bestActive : bestAny;
        }

        /// <summary>Debug: toggle "hold every robot still".</summary>
        public void ToggleFreezeAll()
        {
            DebugFreezeAll = !DebugFreezeAll;
            foreach (var c in Chasers) if (c != null) c.DebugFrozen = DebugFreezeAll;
            Debug.Log($"[Finale] debug freeze all: {DebugFreezeAll}", this);
        }

        /// <summary>
        /// Instantiate a robot at a NavMesh position. forward = exact facing (else toward the entrance +- spread);
        /// offMeshPosition = stand there with the agent off (a niche) until it wakes.
        /// </summary>
        Chaser Spawn(Vector3 position, string displayName, float speed, Chaser.ChaserState state,
            Vector3? forward, Vector3? offMeshPosition, bool landing = false, RobotLayer layer = RobotLayer.C,
            SunshineSex sex = SunshineSex.Male)
        {
            if (Chasers.Count >= config.RobotCapacity) return null;
            var prefab = ResolvePrefab(sex);
            if (prefab == null)
            {
                Debug.LogError("[Finale] ChaserDirector has no Chaser prefab (run FarmSide/Tools/Build/Finale/Build Chaser Prefab, then Build Finale Scene).", this);
                return null;
            }
            if (sex == SunshineSex.Female && chaserFemalePrefab == null && !warnedMissingFemalePrefab)
            {
                warnedMissingFemalePrefab = true;
                Debug.LogWarning("[Finale] chaserFemalePrefab (Plaxer.vrm) is not assigned yet; falling back to chaserPrefab until Build Chaser Prefab + Build Finale Scene are run.", this);
            }
            var chaser = Instantiate(prefab, position, Quaternion.identity, container != null ? container : transform);
            var agent = chaser.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isActiveAndEnabled) agent.Warp(position);
            Vector3 face = entrancePoint != null ? entrancePoint.position : position + Vector3.back;
            chaser.Init(config, displayName, speed, state, rng, face);
            chaser.Layer = layer;
            chaser.Sex = sex;
            if (SurgeTriggered && config != null) chaser.CreepMaxScale = config.surgeCreepScale;
            if (offMeshPosition.HasValue) chaser.PlaceOffMesh(offMeshPosition.Value, forward ?? chaser.transform.forward);
            else if (forward.HasValue) chaser.SetFacing(forward.Value);
            chaser.AttachNameTag();
            chaser.DebugFrozen = DebugFreezeAll;
            chaser.Caught += OnChaserCaught;
            chaser.ReachStarted += OnChaserReachStarted;
            Chasers.Add(chaser);
            chaser.ConfigureAudio(audioHub);
            RobotSpawned?.Invoke(chaser, landing);
            return chaser;
        }

        void OnChaserCaught(Chaser c)
        {
            if (!Running) return;
            Debug.Log($"[Finale] caught by {c.name} ({c.characterName})", this);
            PlayerCaught?.Invoke(c);
        }

        void OnChaserReachStarted(Chaser c)
        {
            if (Running) ChaserReachStarted?.Invoke(c);
        }

        // ------------------------------------------------------------------ spawn spots and excluded areas

        List<Vector3> PickSpots(int count)
        {
            var spots = new List<Vector3>(count);
            float halfW = config.roomWidth * 0.5f - 0.5f;
            float margin = 0.5f;
            for (int attempt = 0; attempt < config.spawnAttempts && spots.Count < count; attempt++)
            {
                var local = new Vector3(
                    Mathf.Lerp(-halfW, halfW, (float)rng.NextDouble()),
                    0f,
                    Mathf.Lerp(margin, config.roomLength - margin, (float)rng.NextDouble()));
                Vector3 world = RoomToWorld(local);
                if (!NavMesh.SamplePosition(world, out var hit, 1f, NavMesh.AllAreas)) continue;
                Vector3 p = hit.position;
                if (!InsideRoom(p)) continue;
                if (Excluded(p)) continue;
                if (TooClose(p, spots, config.minSpacing)) continue;
                if (NearOccluder(p)) continue;
                spots.Add(p);
            }
            return spots;
        }

        /// <summary>Inside the entrance / exit clear radius or the safe zone (+ 0.3 m).</summary>
        public bool Excluded(Vector3 p)
        {
            if (entrancePoint != null && FinalePlayer.Flat(p, entrancePoint.position) < config.entranceClearRadius) return true;
            if (InExitArea(p)) return true;
            return safeZone != null && FinaleController.OutsideDistanceXZ(safeZone, p) < 0.3f;
        }

        bool InExitArea(Vector3 p) => exitPoint != null && FinalePlayer.Flat(p, exitPoint.position) < config.exitClearRadius;

        /// <summary>The death spot on the NavMesh, with clearance for excluded areas and other death robots.</summary>
        Vector3 DeathSpot(Vector3 feet)
        {
            Vector3 p = NavMesh.SamplePosition(feet, out var first, 1.5f, NavMesh.AllAreas) ? first.position : feet;
            Vector3 roomForward = roomRoot != null ? roomRoot.forward : Vector3.forward;
            Vector3 inward = InExitArea(p) ? -roomForward : roomForward;
            float step = Mathf.Max(0.05f, config.deathSpotPushStep);
            for (int i = 0; i < 200; i++)
            {
                if (!Excluded(p) && NavMesh.SamplePosition(p, out var hit, 0.6f, NavMesh.AllAreas) &&
                    !Excluded(hit.position) && InsideRoom(hit.position) && !TooClose(hit.position, NoSpots, config.deathSpotMinSpacing))
                    return hit.position;
                p += inward * step;
            }
            Debug.LogWarning("[Finale] could not push the death spot out of the excluded areas; using a random spot.", this);
            var fallback = PickSpots(1);
            return fallback.Count > 0 ? fallback[0] : feet;
        }

        static Vector3 NearestOnMesh(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;

        Vector3 RoomToWorld(Vector3 local) => roomRoot != null ? roomRoot.TransformPoint(local) : local;

        bool InsideRoom(Vector3 world)
        {
            Vector3 l = roomRoot != null ? roomRoot.InverseTransformPoint(world) : world;
            return Mathf.Abs(l.x) < config.roomWidth * 0.5f && l.z > 0f && l.z < config.roomLength;
        }

        bool TooClose(Vector3 p, List<Vector3> others, float spacing)
        {
            foreach (var o in others) if (FinalePlayer.Flat(p, o) < spacing) return true;
            foreach (var c in Chasers) if (c != null && FinalePlayer.Flat(p, c.transform.position) < spacing) return true;
            return false;
        }

        /// <summary>Any non-trigger collider (pillar, prop, wall) within occluderClearance, measured at chest height above the floor.</summary>
        bool NearOccluder(Vector3 floorPoint)
        {
            float r = config.occluderClearance;
            Vector3 bottom = floorPoint + Vector3.up * (r + 0.05f);
            Vector3 top = floorPoint + Vector3.up * Mathf.Max(r + 0.05f, 1.7f);
            var hits = Physics.OverlapCapsule(bottom, top, r, config.occluderMask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.GetComponentInParent<Chaser>() != null) continue;
                if (h.GetComponentInParent<FlashlightBeam>() != null) continue;
                if (h.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            RefreshDebugMode();
            if (!Running || ChaserMode != FinaleConfig.ChaserMode.Normal) return;
            bool hasPlayer = FinalePlayer.Exists;
            Vector3 feet = FinalePlayer.Feet;
            float dt = Time.deltaTime;
            PlayerInSafeZone = hasPlayer && safeZone != null && FinaleController.OutsideDistanceXZ(safeZone, feet) <= 0f;
            if (hasPlayer && !PlayerInSafeZone && !tutorialAttemptedThisRound)
            {
                tutorialAttemptedThisRound = true;
                TryTriggerTutorialRobot();
            }
            if (hasPlayer && !SurgeTriggered && config != null && TryGetExitCenter(out Vector3 exitCenter)
                && FinalePlayer.Flat(feet, exitCenter) <= config.surgeExitDistance)
            {
                TriggerSurge();
            }
            float waitDistance = config.waitEdgeDistance;

            for (int i = Chasers.Count - 1; i >= 0; i--)
            {
                var c = Chasers[i];
                if (c == null) { Chasers.RemoveAt(i); continue; }
                UpdateLight(c);
                c.PlayerInSafeZone = PlayerInSafeZone;
                c.NearSafeZone = safeZone != null && FinaleController.OutsideDistanceXZ(safeZone, c.transform.position) < waitDistance;
                c.HasFullSlot = false;
            }

            AssignChaseSlots(hasPlayer, feet);

            for (int i = Chasers.Count - 1; i >= 0; i--)
            {
                var c = Chasers[i];
                if (c == null) continue;
                c.Tick(dt, hasPlayer, feet, Invincible);
                if (!Running) return;   // a catch stopped the round
            }

            if (Time.time >= nextRespawnAt) TrySpawnBehind();
        }

        void AssignChaseSlots(bool hasPlayer, Vector3 feet)
        {
            slotCandidates.Clear();
            slotDistances.Clear();
            for (int i = 0; i < Chasers.Count; i++)
            {
                var c = Chasers[i];
                if (c == null || !c.OccupiesChaseSlot) continue;
                slotCandidates.Add(c);
                slotDistances.Add(hasPlayer ? FinalePlayer.Flat(c.transform.position, feet) : 0f);
            }
            if (slotCandidates.Count == 0) return;
            if (slotResults.Length < slotCandidates.Count) slotResults = new bool[slotCandidates.Count];
            int maxSlots = config != null ? config.EffectivePacing().MaxChasing : 3;
            if (SurgeTriggered && config != null)
                ChaserPacingMath.ApplySurge(1f, maxSlots, config.surgeCreepScale, config.surgeExtraChasing, out _, out maxSlots);
            ChaserPacingMath.AssignFullSlots(slotDistances, maxSlots, slotOrder, slotResults);
            for (int i = 0; i < slotCandidates.Count; i++)
                slotCandidates[i].HasFullSlot = slotResults[i];
        }

        void TryTriggerTutorialRobot()
        {
            if (config == null) return;
            int deaths = registry != null ? registry.Deaths : 0;
            if (!ChaserPacingMath.ShouldTriggerTutorial(config.EffectivePacing().TutorialMode, deaths)) return;

            Vector3 inward = roomRoot != null ? roomRoot.forward : (entrancePoint != null ? entrancePoint.forward : Vector3.forward);
            inward.y = 0f;
            inward = inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward;
            Vector3 origin = entrancePoint != null ? entrancePoint.position : (roomRoot != null ? roomRoot.position : Vector3.zero);
            Vector3 target = origin + inward * config.tutorialTargetDistance;

            var positions = new List<Vector3>(Chasers.Count);
            var isDormant = new List<bool>(Chasers.Count);
            var isLayerA = new List<bool>(Chasers.Count);
            for (int i = 0; i < Chasers.Count; i++)
            {
                var c = Chasers[i];
                positions.Add(c != null ? c.transform.position : Vector3.zero);
                isDormant.Add(c != null && c.State == Chaser.ChaserState.Dormant);
                isLayerA.Add(c != null && c.Layer == RobotLayer.A);
            }

            int idx = ChaserPacingMath.SelectTutorialCandidateIndex(positions, isDormant, isLayerA, target);
            if (idx < 0)
            {
                Debug.Log("[Finale] tutorial robot skipped: no dormant chaser available.", this);
                return;
            }
            var chosen = Chasers[idx];
            chosen.MarkAsTutorial();
            chosen.StartChasing();
            TutorialChaser = chosen;
            Debug.Log($"[Finale] tutorial robot woken: {chosen.name} (layer {chosen.Layer}, {FinalePlayer.Flat(chosen.transform.position, target):0.1} m from target).", this);
        }

        public void TriggerSurge()
        {
            if (SurgeTriggered || config == null) return;
            SurgeTriggered = true;
            int woken = 0;
            for (int i = 0; i < Chasers.Count; i++)
            {
                var c = Chasers[i];
                if (c == null) continue;
                c.CreepMaxScale = config.surgeCreepScale;
                if (c.State == Chaser.ChaserState.Dormant)
                {
                    c.StartChasing();
                    woken++;
                }
            }
            GameEvents.Raise(SignalSurge);
            Debug.Log($"[Finale] exit surge triggered! Woke {woken} dormant chaser(s); creep x{config.surgeCreepScale:0.###}, slots +{config.surgeExtraChasing}.", this);
        }

        void OnFlash(FlashlightBeam beam)
        {
            if (!Running || ChaserMode != FinaleConfig.ChaserMode.Normal) return;
            foreach (var chaser in Chasers)
                if (chaser != null && (beam.FlashIlluminates(chaser.HeadPoint) || beam.FlashIlluminates(chaser.ChestPoint)))
                    chaser.Stun(beam.config.flashStunSeconds);
        }

        public void CycleChaserMode()
        {
            if (!FinaleConfig.DebugEnabled) return;
            chaserModeOverride = ChaserMode switch
            {
                FinaleConfig.ChaserMode.Normal => FinaleConfig.ChaserMode.Peaceful,
                FinaleConfig.ChaserMode.Peaceful => FinaleConfig.ChaserMode.None,
                _ => FinaleConfig.ChaserMode.Normal
            };
            RefreshDebugMode();
        }

        void RefreshDebugMode()
        {
            if (FinaleConfig.DebugEnabled && Running && roundSpawned && spawnedMode != ChaserMode)
                SpawnRound();
        }

        public void ToggleInvincibility()
        {
            if (FinaleConfig.DebugEnabled) invincibleOverride = !Invincible;
        }

        void UpdateLight(Chaser c)
        {
            bool lit = false, freezing = false;
            Vector3 headPoint = c.HeadPoint, chestPoint = c.ChestPoint;
            var beams = FlashlightBeam.Active;
            for (int b = 0; b < beams.Count && !freezing; b++)
            {
                var beam = beams[b];
                if (beam == null) continue;
                if (beam.Illuminates(headPoint) || beam.Illuminates(chestPoint))
                {
                    lit = true;
                    if (beam.Freezes) freezing = true;
                }
            }
            c.IsLit = lit;
            c.IsLitByFreezingBeam = freezing;
        }

        // ------------------------------------------------------------------ spawning behind the player

        void ScheduleRespawn()
        {
            var pacing = config.EffectivePacing();
            nextRespawnAt = Time.time + Mathf.Lerp(pacing.RespawnIntervalMin, pacing.RespawnIntervalMax, (float)rng.NextDouble());
        }

        public bool IsRespawnPaused(out string reason)
        {
            if (!Running || ChaserMode != FinaleConfig.ChaserMode.Normal)
            {
                reason = "not running";
                return true;
            }
            if (config == null)
            {
                reason = "no config";
                return true;
            }
            if (Chasers.Count >= config.RobotCapacity)
            {
                reason = "at capacity";
                return true;
            }
            if (Time.time < respawnGraceUntil)
            {
                reason = $"post-death grace ({respawnGraceUntil - Time.time:0.0} s)";
                return true;
            }
            if (FinalePlayer.Exists)
            {
                int near = CountNearChasing(FinalePlayer.Feet, config.respawnPauseRadius);
                if (near >= config.respawnPauseNearCount)
                {
                    reason = $"{near} chasing within {config.respawnPauseRadius:0.#} m";
                    return true;
                }
            }
            reason = null;
            return false;
        }

        int CountNearChasing(Vector3 feet, float radius)
        {
            int count = 0;
            for (int i = 0; i < Chasers.Count; i++)
            {
                var c = Chasers[i];
                if (c != null && c.IsActivelyChasing && FinalePlayer.Flat(c.transform.position, feet) <= radius)
                    count++;
            }
            return count;
        }

        bool TryGetExitCenter(out Vector3 center)
        {
            if (cachedController != null && cachedController.exitTrigger != null)
            {
                center = cachedController.exitTrigger.bounds.center;
                return true;
            }
            if (exitPoint != null)
            {
                center = exitPoint.position;
                return true;
            }
            center = Vector3.zero;
            return false;
        }

        void TrySpawnBehind()
        {
            ScheduleRespawn();
            if (Chasers.Count >= config.RobotCapacity || !FinalePlayer.Exists) return;
            if (Time.time < respawnGraceUntil)
            {
                nextRespawnAt = Mathf.Max(nextRespawnAt, respawnGraceUntil);
                Debug.Log("[Finale] respawn behind skipped (post-death grace).", this);
                return;
            }

            Vector3 feet = FinalePlayer.Feet;
            if (CountNearChasing(feet, config.respawnPauseRadius) >= config.respawnPauseNearCount)
            {
                Debug.Log("[Finale] respawn behind skipped (nearby chasers).", this);
                return;
            }
            bool hasExit = TryGetExitCenter(out Vector3 exitCenter);
            Vector3 forward = FinalePlayer.FlatForward;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float angle = (float)(rng.NextDouble() * 2.0 - 1.0) * 70f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * -forward;
                float dist = Mathf.Lerp(config.behindDistanceMin, config.behindDistanceMax, (float)rng.NextDouble());
                if (!NavMesh.SamplePosition(feet + dir * dist, out var hit, 1f, NavMesh.AllAreas)) continue;
                Vector3 p = hit.position;
                if (!InsideRoom(p)) continue;
                if (safeZone != null && FinaleController.OutsideDistanceXZ(safeZone, p) < 0.3f) continue;
                if (hasExit && ChaserPacingMath.IsInExitCone(feet, p, exitCenter, config.respawnExitConeAngle)) continue;
                Vector3 to = p - feet;
                to.y = 0f;
                if (to.sqrMagnitude < 1e-4f || Vector3.Dot(forward, to.normalized) >= config.behindDot) continue;
                if (TooClose(p, NoSpots, 1.5f)) continue;
                if (NearOccluder(p)) continue;
                if (AnyBeamLights(p)) continue;

                // A copy of a random robot of the roster, with its layer's speed (appearance = cause = speed).
                var roster = registry != null ? registry.Roster : null;
                RobotSlot slot = roster != null && roster.Count > 0 ? roster[rng.Next(roster.Count)]
                    : new RobotSlot { Layer = RobotLayer.C, Name = "?" };
                Vector3 look = feet - p;
                look.y = 0f;
                var c = Spawn(p, slot.Name, LayerSpeed(slot.Layer), Chaser.ChaserState.Chasing,
                    look.sqrMagnitude > 1e-4f ? look : (Vector3?)null, null, true, slot.Layer, slot.Sex);
                if (c != null) Debug.Log($"[Finale] spawned {c.name} behind the player ({FinalePlayer.Flat(p, feet):0.0} m).", this);
                return;
            }
            Debug.Log("[Finale] no free spot behind the player this time.", this);
        }

        bool AnyBeamLights(Vector3 floorPoint)
        {
            foreach (var beam in FlashlightBeam.Active)
            {
                if (beam == null) continue;
                if (beam.Illuminates(floorPoint + Vector3.up * config.chestFallbackHeight) ||
                    beam.Illuminates(floorPoint + Vector3.up * config.headFallbackHeight)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ signals

        void OnGameEvent(string id)
        {
            if (id != "noise" || !Running || ChaserMode != FinaleConfig.ChaserMode.Normal) return;
            bool hasPlayer = FinalePlayer.Exists;
            Vector3 feet = FinalePlayer.Feet;
            foreach (var c in Chasers) if (c != null) c.OnNoise(hasPlayer, feet);
        }

        /// <summary>Counts per state (debug overlay).</summary>
        public void CountStates(out int dormant, out int frozen, out int chasing, out int waiting, out int caught, out int stunned)
        {
            CountStates(out dormant, out frozen, out int chaseOnly, out int reaching, out waiting, out caught, out stunned);
            chasing = chaseOnly + reaching;
        }

        public void CountStates(out int dormant, out int frozen, out int chasing, out int reaching, out int waiting, out int caught, out int stunned)
        {
            dormant = frozen = chasing = reaching = waiting = caught = stunned = 0;
            foreach (var c in Chasers)
            {
                if (c == null) continue;
                switch (c.State)
                {
                    case Chaser.ChaserState.Dormant: dormant++; break;
                    case Chaser.ChaserState.Frozen: frozen++; break;
                    case Chaser.ChaserState.Chasing: chasing++; break;
                    case Chaser.ChaserState.Reaching: reaching++; break;
                    case Chaser.ChaserState.Waiting: waiting++; break;
                    case Chaser.ChaserState.Stunned: stunned++; break;
                    default: caught++; break;
                }
            }
        }
    }
}
