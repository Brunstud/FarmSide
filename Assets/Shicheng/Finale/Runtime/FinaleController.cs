using System.Collections;
using System.Collections.Generic;
using FarmSide.Menu;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace FarmSide.Finale
{
    /// <summary>
    /// Finale flow: Idle -> Running -> (caught) Resetting -> Running ... -> Escaped | Returned.
    ///   Idle -> Running : the camera enters EntryTrigger. Raise story:finale_enter, spawn the round, refresh the name wall.
    ///   Running         : the first time the camera is deeper than returnDoorLightZ, the entrance becomes the warm
    ///                     ReturnDoor (lights up in returnDoorLightSeconds, hum; the basement is closed from then on).
    ///                     Before that the doorway is an ordinary opening and the player may walk back (no ending).
    ///   caught          : record the death, fade and wake the next character at the name wall. Rebuild dormant robots
    ///                     from the death records and keep them paused until the wall finishes the liquidation.
    ///   escape          : the camera enters ExitTrigger (cold white door) -> fade to white ... story:finale_escaped.
    ///   return          : the return door is lit and the camera enters ReturnTrigger -> fade to warm amber, clear the
    ///                     robots, darkness off, rig to NPCPoint ending_return_spawn (else ending_spawn, else stay),
    ///                     flashlight to ending_flashlight (else at the player's feet), story:finale_returned, fade back.
    /// Triggers and zones are tested every frame against Camera.main's position (box bounds; no tags / physics events).
    /// </summary>
    public class FinaleController : MonoBehaviour
    {
        public enum FinaleState { Idle, Running, Resetting, Escaped, Returned }

        public const string SignalEnter = "story:finale_enter";
        public const string SignalCaught = "finale:caught";
        public const string SignalGiveUp = "finale:give_up";
        public const string SignalRestart = "finale:restart";
        public const string SignalLiquidationDone = "finale:liquidation_done";
        public event System.Action CaughtStarted;
        public event System.Action WokeAfterDeath;
        /// <summary>V1.0 (music): the entrance has closed behind the player (return door lit), the underground escape begins; raised again after every restart.</summary>
        public const string SignalDeep = "finale:deep";
        public const string SignalEscaped = "story:finale_escaped";
        public const string SignalReturned = "story:finale_returned";

        public FinaleConfig config;
        public ChaserDirector director;
        public CopyRegistry registry;
        public FinaleAtmosphere atmosphere;
        public ScreenFader fader;
        public NameWall nameWall;
        public UVNote[] uvNotes = System.Array.Empty<UVNote>();
        public WristTag wristTag;
        public EntryGate entryGate;
        public DarknessThreshold darknessThreshold;
        public FinaleVignette vignette;
        public ChaserProximityFeedback proximityFeedback;
        [Tooltip("Finale_Root (room space).")]
        public Transform roomRoot;
        public BoxCollider entryTrigger;
        public BoxCollider exitTrigger;
        public BoxCollider returnTrigger;
        public BoxCollider safeZone;
        [Tooltip("The entrance's warm light door.")]
        public GlowDoor returnDoor;
        public Transform entrancePoint;

        public FinaleState State { get; private set; } = FinaleState.Idle;
        public bool ReturnDoorLit => returnDoor != null && (returnDoor.IsLit || returnDoor.IsLighting);
        public bool PlayerInSafeZone => safeZone != null && FinalePlayer.Exists && OutsideDistanceXZ(safeZone, FinalePlayer.Feet) <= 0f;

        InputAction restartMenu, restartKeyboard;
        float restartHeldTime;
        bool restartRequiresRelease;
        readonly List<(LocomotionProvider Provider, bool WasEnabled)> lockedLocomotion = new List<(LocomotionProvider, bool)>();
        GameObject deathCamVolumeGo;
        Volume deathCamVolume;
        VolumeProfile deathCamProfile;
        static readonly RaycastHit[] DeathCamHits = new RaycastHit[16];
        static bool warnedPostProcessingOff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetControllerStatics() => warnedPostProcessingOff = false;

        void Awake()
        {
            if (director == null) director = GetComponent<ChaserDirector>();
            if (registry == null) registry = GetComponent<CopyRegistry>();
            if (atmosphere == null) atmosphere = GetComponent<FinaleAtmosphere>();
            if (fader == null) fader = GetComponent<ScreenFader>();
            if (wristTag == null) wristTag = GetComponent<WristTag>();
            if (proximityFeedback == null) proximityFeedback = GetComponent<ChaserProximityFeedback>();
            if (proximityFeedback == null) proximityFeedback = gameObject.AddComponent<ChaserProximityFeedback>();
            proximityFeedback.Configure(this, director, config);
            restartMenu = new InputAction("Finale Restart", InputActionType.Button, "<XRController>{LeftHand}/menuButton");
            if (FinaleConfig.DebugEnabled && config != null && !string.IsNullOrEmpty(config.keyboardRestart))
                restartKeyboard = new InputAction("Finale Restart (desktop)", InputActionType.Button, config.keyboardRestart);
        }

        void OnEnable()
        {
            if (director != null) director.PlayerCaught += OnPlayerCaught;
            restartMenu.Enable();
            restartKeyboard?.Enable();
        }

        void OnDisable()
        {
            if (director != null) director.PlayerCaught -= OnPlayerCaught;
            restartMenu.Disable();
            restartKeyboard?.Disable();
            restartHeldTime = 0f;
            restartRequiresRelease = true;
            if (wristTag != null) wristTag.SetRestartProgress(0f);
            if (uvNotes.Length > 0) FlashlightBeam.PublishUV(false, config);
            CleanupDesaturationVolume();
            RestoreLocomotion();
        }

        void OnDestroy()
        {
            CleanupDesaturationVolume();
            RestoreLocomotion();
            restartMenu?.Dispose();
            restartKeyboard?.Dispose();
        }

        // Session E: the board player (Ending A) or the full-screen Ending B rig; the menu button skips either.
        FarmSide.Menu.ISkippableCredits endingCredits;
        internal void SetEndingCredits(FarmSide.Menu.ISkippableCredits credits) => endingCredits = credits;

        void Update()
        {
            if (State == FinaleState.Returned && endingCredits is Object alive && alive != null && endingCredits.IsPlaying &&
                (restartMenu.WasPressedThisFrame() || restartKeyboard?.WasPressedThisFrame() == true))
                endingCredits.TrySkip();
            var cam = FinalePlayer.Camera;
            if (UpdateRestart(cam != null) || cam == null || config == null) return;
            Vector3 head = cam.transform.position;

            switch (State)
            {
                case FinaleState.Idle:
                    if ((entryGate == null || entryGate.State == EntryGate.GateState.Open) && Inside(entryTrigger, head)
                        && (darknessThreshold == null || darknessThreshold.AllowsEntry())) Enter();
                    break;

                case FinaleState.Running:
                    if (returnDoor != null && !ReturnDoorLit && LocalZ(head) > config.returnDoorLightZ)
                    {
                        returnDoor.LightUp(config.returnDoorLightSeconds);
                        GameEvents.Raise(SignalDeep);
                    }
                    if (Inside(exitTrigger, head)) ChooseDoor(false);
                    else if (ReturnDoorLit && Inside(returnTrigger, head)) ChooseDoor(true);
                    else lastDoorIssue = null;
                    break;
            }
        }

        void LateUpdate()
        {
            if (uvNotes.Length == 0 || config == null || registry == null) return;
            bool inPlay = State == FinaleState.Running || State == FinaleState.Resetting;
            var beam = FlashlightBeam.PublishUV(inPlay, config);
            var camera = State == FinaleState.Running && beam != null ? FinalePlayer.Camera : null;
            foreach (var note in uvNotes)
                if (note != null) note.Evaluate(beam, camera != null ? camera.transform : null, config, registry);
        }

        bool UpdateRestart(bool hasCamera)
        {
            bool pressed = restartMenu.IsPressed() || restartKeyboard?.IsPressed() == true;
            bool running = State == FinaleState.Running && hasCamera && config != null;
            if (!pressed || !running || restartRequiresRelease)
            {
                if (!pressed || !running) restartRequiresRelease = pressed;
                restartHeldTime = 0f;
                if (wristTag != null) wristTag.SetRestartProgress(0f);
                return false;
            }

            restartHeldTime += Time.unscaledDeltaTime;
            float progress = config.restartHoldSeconds > 0f ? Mathf.Clamp01(restartHeldTime / config.restartHoldSeconds) : 1f;
            if (wristTag != null) wristTag.SetRestartProgress(progress);
            if (progress < 1f) return false;

            restartRequiresRelease = true;
            restartHeldTime = 0f;
            if (wristTag != null) wristTag.SetRestartProgress(0f);
            StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.GaveUp));
            return true;
        }

        // ------------------------------------------------------------------ enter

        void Enter()
        {
            Debug.Log("[Finale] Idle -> Running (entered)", this);
            State = FinaleState.Running;
            for (int i = 0; i < uvNotes.Length; i++)
                if (uvNotes[i] != null) uvNotes[i].Initialize(config, registry, i);
            GameEvents.Raise(SignalEnter);
            director.SpawnRound();
            director.ResumeRound();
            registry.BeginRound();
            if (nameWall != null) nameWall.Rebuild();
            if (wristTag != null) wristTag.SetName(registry.CurrentName, false);
        }

        // ------------------------------------------------------------------ return door

        /// <summary>Debug Ctrl+6 / external: light the return door now.</summary>
        public void LightReturnDoorNow()
        {
            if (returnDoor == null || ReturnDoorLit) return;
            debugReturnLight = true;
            returnDoor.LightUp(config.returnDoorLightSeconds);
            GameEvents.Raise(SignalDeep);
        }

        // ------------------------------------------------------------------ caught

        void OnPlayerCaught(Chaser by)
        {
            if (State != FinaleState.Running) return;
            if (config != null && config.deathCamEnabled) StartCoroutine(DeathCamRoutine(by));
            else StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.Captured));
        }

        /// <summary>Debug Ctrl+1 / external: the player is caught now (only while running; demonstrates Death Cam when enabled).</summary>
        public void ForceCaught()
        {
            if (State != FinaleState.Running)
            {
                Debug.Log($"[Finale] ForceCaught ignored in state {State}.", this);
                return;
            }
            if (config != null && config.deathCamEnabled)
            {
                var by = director != null ? director.FindBestForDebugDeathCam() : null;
                StartCoroutine(DeathCamRoutine(by));
            }
            else
            {
                StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.Captured));
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void SimulateDeath()
        {
            if (State == FinaleState.Running) StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.Debug));
        }
#endif

        void LockLocomotion()
        {
            if (lockedLocomotion.Count > 0) return;
            var origin = FinalePlayer.Origin;
            if (origin == null) return;
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                if (provider == null) continue;
                lockedLocomotion.Add((provider, provider.enabled));
                provider.enabled = false;
            }
        }

        void RestoreLocomotion()
        {
            for (int i = 0; i < lockedLocomotion.Count; i++)
            {
                var entry = lockedLocomotion[i];
                if (entry.Provider != null) entry.Provider.enabled = entry.WasEnabled;
            }
            lockedLocomotion.Clear();
        }

        void CreateDesaturationVolume()
        {
            CleanupDesaturationVolume();
            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData == null || !camData.renderPostProcessing)
            {
                if (!warnedPostProcessingOff)
                {
                    warnedPostProcessingOff = true;
                    Debug.LogWarning("[Finale] Camera Post Processing is disabled; DeathCam uses dark-red edge without URP desaturation.", this);
                }
                return;
            }
            deathCamVolumeGo = new GameObject("FinaleDeathCamVolume");
            deathCamVolume = deathCamVolumeGo.AddComponent<Volume>();
            deathCamVolume.isGlobal = true;
            deathCamVolume.priority = 100f;
            deathCamVolume.weight = 0f;
            deathCamProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var colorAdj = deathCamProfile.Add<ColorAdjustments>(true);
            colorAdj.saturation.Override(config != null ? config.deathCamSaturation : -70f);
            deathCamVolume.profile = deathCamProfile;
        }

        void CleanupDesaturationVolume()
        {
            if (deathCamVolumeGo != null) Destroy(deathCamVolumeGo);
            if (deathCamProfile != null) Destroy(deathCamProfile);
            deathCamVolumeGo = null;
            deathCamVolume = null;
            deathCamProfile = null;
        }

        bool TryPlaceChaserForDeathCam(Chaser by)
        {
            try
            {
                if (by == null || !FinalePlayer.Exists || config == null) return false;
                Vector3 head = FinalePlayer.Head;
                Vector3 feet = FinalePlayer.Feet;
                Vector3 f = FinalePlayer.FlatForward;
                Vector3 dir = ChaserPacingMath.ComputeDeathCamDirection(f, head, by.transform.position, config.deathCamKeepAngle);

                bool wallHit = false;
                float nearestWall = config.deathCamDistance;
                int mask = config.beamBlockMask.value;
                int n = Physics.RaycastNonAlloc(head, dir, DeathCamHits, config.deathCamDistance, mask, QueryTriggerInteraction.Ignore);
                var hits = DeathCamHits;
                if (n == DeathCamHits.Length)
                {
                    hits = Physics.RaycastAll(head, dir, config.deathCamDistance, mask, QueryTriggerInteraction.Ignore);
                    n = hits.Length;
                }
                for (int i = 0; i < n; i++)
                {
                    var col = hits[i].collider;
                    if (col == null) continue;
                    if (col.GetComponentInParent<XROrigin>() != null) continue;
                    if (col.GetComponentInParent<CharacterController>() != null) continue;
                    if (col.GetComponentInParent<FlashlightBeam>() != null) continue;
                    if (col.GetComponentInParent<Chaser>() != null) continue;
                    if (hits[i].distance < nearestWall)
                    {
                        nearestWall = hits[i].distance;
                        wallHit = true;
                    }
                }

                float dist = ChaserPacingMath.ClampDeathCamDistance(config.deathCamDistance, config.deathCamMinDistance, wallHit, nearestWall);
                Vector3 target = new Vector3(head.x + dir.x * dist, feet.y, head.z + dir.z * dist);
                if (NavMesh.SamplePosition(target, out var navHit, 1.5f, NavMesh.AllAreas)) target.y = navHit.position.y;
                by.PositionForDeathCam(target, head);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Finale] DeathCam placement failed: {ex.Message}", this);
                return false;
            }
        }

        IEnumerator DeathCamRoutine(Chaser by)
        {
            bool handedOff = false;
            bool caughtFired = false;
            try
            {
                State = FinaleState.Resetting;
                if (director != null)
                {
                    director.Running = false;
                    director.HoldAll();
                }
                if (proximityFeedback != null) proximityFeedback.StopFeedback();
                LockLocomotion();

                if (by == null)
                {
                    handedOff = true;
                    yield return CaughtRoutine(CopyRegistry.DeathCause.Captured, skipFadeOut: false, caughtStartedAlreadyFired: false);
                    yield break;
                }

                if (fader != null) yield return fader.FadeOut(Color.black, config.blinkSeconds);

                if (by == null || !TryPlaceChaserForDeathCam(by))
                {
                    handedOff = true;
                    yield return CaughtRoutine(CopyRegistry.DeathCause.Captured, skipFadeOut: true, caughtStartedAlreadyFired: false);
                    yield break;
                }

                try { CreateDesaturationVolume(); }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[Finale] DeathCam Volume failed: {ex.Message}", this);
                }

                Coroutine fadeIn = fader != null ? StartCoroutine(fader.FadeIn(config.deathCamFadeIn)) : null;
                float visualElapsed = 0f;
                float fadeInSeconds = Mathf.Max(0.01f, config.deathCamFadeIn);
                while (visualElapsed < config.deathCamFadeIn)
                {
                    if (by == null) break;
                    visualElapsed += Time.unscaledDeltaTime;
                    if (deathCamVolume != null)
                        deathCamVolume.weight = Mathf.Clamp01(visualElapsed / Mathf.Max(0.01f, config.deathCamDesatRampSeconds));
                    if (proximityFeedback != null)
                        proximityFeedback.SetEdgeOverride(Mathf.Lerp(0f, config.deathCamEdgeAlpha, Mathf.Clamp01(visualElapsed / fadeInSeconds)));
                    yield return null;
                }
                if (fadeIn != null) yield return fadeIn;
                if (proximityFeedback != null) proximityFeedback.SetEdgeOverride(config.deathCamEdgeAlpha);

                if (by != null)
                {
                    by.PlayGrabPose();
                    caughtFired = true;
                    CaughtStarted?.Invoke();
                    if (director != null && director.audioHub != null) director.audioHub.PlayGrabWhisper();
                    if (proximityFeedback != null)
                        proximityFeedback.SendDualHaptic(config.deathCamHapticStrong, config.deathCamHapticStrongSeconds);

                    float holdElapsed = 0f;
                    bool weakSent = false;
                    while (holdElapsed < config.deathCamHold && by != null)
                    {
                        float dt = Time.unscaledDeltaTime;
                        holdElapsed += dt;
                        visualElapsed += dt;
                        if (deathCamVolume != null && deathCamVolume.weight < 1f)
                            deathCamVolume.weight = Mathf.Clamp01(visualElapsed / Mathf.Max(0.01f, config.deathCamDesatRampSeconds));
                        if (!weakSent && holdElapsed >= config.deathCamHapticStrongSeconds)
                        {
                            weakSent = true;
                            if (proximityFeedback != null)
                                proximityFeedback.SendDualHaptic(config.deathCamHapticWeak, config.deathCamHapticWeakSeconds);
                        }
                        yield return null;
                    }
                }

                if (fader != null) yield return fader.FadeOut(Color.black, config.deathCamFadeOut);

                CleanupDesaturationVolume();
                if (proximityFeedback != null) proximityFeedback.SetEdgeOverride(0f);
                handedOff = true;
                yield return CaughtRoutine(CopyRegistry.DeathCause.Captured, skipFadeOut: true, caughtStartedAlreadyFired: caughtFired);
            }
            finally
            {
                CleanupDesaturationVolume();
                if (proximityFeedback != null) proximityFeedback.SetEdgeOverride(0f);
                if (!handedOff)
                {
                    RestoreLocomotion();
                    if (this != null && isActiveAndEnabled && State == FinaleState.Resetting)
                        StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.Captured, skipFadeOut: fader != null && fader.Alpha >= 0.99f, caughtStartedAlreadyFired: caughtFired));
                }
            }
        }

        IEnumerator CaughtRoutine(CopyRegistry.DeathCause cause, bool skipFadeOut = false, bool caughtStartedAlreadyFired = false)
        {
            try
            {
                State = FinaleState.Resetting;
                if (director != null) director.Running = false;
                if (cause != CopyRegistry.DeathCause.GaveUp && !caughtStartedAlreadyFired) CaughtStarted?.Invoke();
                var death = registry.RecordDeath(cause, FinalePlayer.Feet, FinalePlayer.FlatForward);
                bool gaveUp = cause == CopyRegistry.DeathCause.GaveUp;
                if (wristTag != null) wristTag.SetRestartProgress(0f);
                if (gaveUp) GameEvents.Raise(SignalGiveUp);
                Debug.Log(gaveUp ? "[Finale] Running -> Resetting (gave up)" : "[Finale] Running -> Resetting (caught)", this);

                if (!skipFadeOut && fader != null) yield return fader.FadeOut(Color.black, config.fadeToBlackSeconds);

                director.ClearAll();
                if (nameWall != null) nameWall.Rebuild(death.DeathNumber);

                KeepFlashlightInHand();
                Vector3 face = nameWall != null ? nameWall.NewestNamePosition - (entrancePoint != null ? entrancePoint.position : FinalePlayer.Feet)
                                                : (roomRoot != null ? -roomRoot.right : Vector3.left);
                if (entrancePoint != null) FinalePlayer.TeleportTo(entrancePoint.position, face);
                if (returnDoor != null) returnDoor.SetLitImmediate();
                yield return null;   // let the rig settle before spawning around it

                director.SpawnRound(death.DeathNumber);
                GameEvents.Raise(SignalDeep);   // V1.0: the door is lit from the start now: the escape music goes on (or returns after a give-up)
                if (wristTag != null) wristTag.SetName(registry.CurrentName, true);
                WokeAfterDeath?.Invoke();
                if (fader != null) yield return fader.FadeIn(config.fadeFromBlackSeconds);

                registry.BeginRound();
                if (nameWall != null) yield return nameWall.PlayLiquidation();
                else yield return new WaitForSecondsRealtime(config.liquidationSeconds);

                State = FinaleState.Running;
                director.ResumeRound();
                Debug.Log("[Finale] Resetting -> Running", this);
                if (!gaveUp) GameEvents.Raise(SignalCaught);
                GameEvents.Raise(SignalRestart);
                GameEvents.Raise(SignalLiquidationDone);
            }
            finally
            {
                RestoreLocomotion();
            }
        }

        /// <summary>The flashlight stays with the player: attached to the hand that held it (right by default), on.</summary>
        static void KeepFlashlightInHand()
        {
            var lamp = HeldOrLastFlashlight();
            if (lamp == null)
            {
                Debug.Log("[Finale] no flashlight to keep in hand.");
                return;
            }
            var hand = lamp.HeldBy != InteractorHandedness.None ? lamp.HeldBy : InteractorHandedness.Right;
            if (!lamp.IsAttached) lamp.AttachToHand(hand);
            lamp.SetOn(true);
        }

        // ------------------------------------------------------------------ endings

        /// <summary>Debug Ctrl+2 / external: escape now (from Idle or Running).</summary>
        public void ForceEscape() => ForceEnding(false);

        /// <summary>Debug Ctrl+7 / external: return ending now (from Idle or Running).</summary>
        public void ForceReturn() => ForceEnding(true);

        string lastDoorIssue;
        bool debugReturnLight;
        internal bool UsedDebugAccess(bool returned) =>
            (returned && debugReturnLight) ||
            (entryGate != null && entryGate.UsedDebugUnlock) ||
            (darknessThreshold != null && darknessThreshold.UsedDebugAdmission) ||
            (TryGetComponent<FinaleDevBootstrap>(out var bootstrap) && (bootstrap.IsDevMode || bootstrap.StartedAtGate));

        void ChooseDoor(bool returned)
        {
            if (lastDoorIssue != null) return;
            var flow = FindAnyObjectByType<MenuSceneFlow>();
            if (flow == null) { ForceEnding(returned); return; }
            string issue = flow.StartEnding(this, returned, preview: false);
            if (issue != null) Debug.LogWarning("[Finale] " + issue, this);
            lastDoorIssue = issue;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [ContextMenu("Preview Ending A")]
        public void PreviewEndingA() => ReportPreviewIssue(false);
        [ContextMenu("Preview Ending B")]
        public void PreviewEndingB() => ReportPreviewIssue(true);

        void ReportPreviewIssue(bool returned)
        {
            var issue = TryPreviewEnding(returned);
            if (issue != null) Debug.LogWarning($"[Finale] Preview Ending {(returned ? "B" : "A")}: {issue}", this);
        }

        public string TryPreviewEnding(bool returned)
        {
            if (!Application.isPlaying) return "Enter Play Mode from FarmSide > Open All Scenes.";
            if (State != FinaleState.Idle && State != FinaleState.Running)
                return $"Finale is in state {State}. Start a new Play session if an ending already ran.";

            var flow = FindAnyObjectByType<MenuSceneFlow>();
            return flow != null
                ? flow.StartEnding(this, returned, true)
                : "Main's MenuSceneFlow is unavailable. Enter Play Mode from FarmSide > Open All Scenes.";
        }
#endif

        internal void CommitEnding(bool returned, bool preview)
        {
            bool running = State == FinaleState.Running;
            State = returned ? FinaleState.Returned : FinaleState.Escaped;
            RestoreLocomotion();
            CleanupDesaturationVolume();
            if (proximityFeedback != null) proximityFeedback.StopFeedback();
            director.Running = false;
            director.ClearAll();
            if (running && !preview) registry.EndRound();
            if (vignette != null) vignette.Suppress();
            if (darknessThreshold != null) darknessThreshold.enabled = false;
        }

        internal void RetireEndingEffects()
        {
            if (atmosphere != null) { atmosphere.Suppressed = true; atmosphere.Restore(); }
            if (wristTag != null) Destroy(wristTag);
            var lamp = HeldOrLastFlashlight();
            PlaceFlashlightForEnding(FinalePlayer.Feet, FinalePlayer.FlatForward);
            if (lamp != null && lamp.transform.parent == null && lamp.gameObject.scene != gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lamp.gameObject, gameObject.scene);
        }

        void ForceEnding(bool returned)
        {
            if (State == FinaleState.Idle || State == FinaleState.Running) StartCoroutine(EndingRoutine(returned));
            else Debug.Log($"[Finale] Force{(returned ? "Return" : "Escape")} ignored in state {State}.", this);
        }

        IEnumerator EndingRoutine(bool returned)
        {
            var from = State;
            State = FinaleState.Resetting;   // blocks the triggers while fading
            RestoreLocomotion();
            CleanupDesaturationVolume();
            if (proximityFeedback != null) proximityFeedback.StopFeedback();
            if (wristTag != null) wristTag.SetRestartProgress(0f);
            if (vignette != null) vignette.Suppress();
            director.Running = false;
            Debug.Log($"[Finale] {from} -> {(returned ? "returning" : "escaping")}", this);

            Color fadeColor = returned ? config.returnFadeColor : config.escapeFadeColor;
            if (fader != null) yield return fader.FadeOut(fadeColor, config.fadeToEndingSeconds);

            director.ClearAll();
            if (from == FinaleState.Running) registry.EndRound();
            if (atmosphere != null)
            {
                atmosphere.Suppressed = true;
                atmosphere.Restore();
            }

            Vector3 spawnFeet = FinalePlayer.Feet;
            Vector3 spawnForward = FinalePlayer.FlatForward;
            var spawn = FindEndingSpawn(returned);
            if (spawn != null)
            {
                spawnFeet = spawn.position;
                spawnForward = spawn.forward;
                FinalePlayer.TeleportTo(spawnFeet, spawnForward);
            }

            PlaceFlashlightForEnding(spawnFeet, spawnForward);
            GameEvents.Raise(returned ? SignalReturned : SignalEscaped);
            if (fader != null) yield return fader.FadeIn(config.fadeFromEndingSeconds);
            State = returned ? FinaleState.Returned : FinaleState.Escaped;
            Debug.Log($"[Finale] -> {State}", this);
        }

        Transform FindEndingSpawn(bool returned)
        {
            if (returned)
            {
                if (TryPoint(config.endingReturnSpawnPointId, out var r)) return r;
                Debug.LogWarning($"[Finale] NPCPoint '{config.endingReturnSpawnPointId}' not found: using '{config.endingSpawnPointId}'.", this);
            }
            if (TryPoint(config.endingSpawnPointId, out var e)) return e;
            Debug.LogWarning($"[Finale] NPCPoint '{config.endingSpawnPointId}' not found: the player stays where they are.", this);
            return null;
        }

        static bool TryPoint(string id, out Transform point)
        {
            point = null;
            if (string.IsNullOrEmpty(id)) return false;
            if (NPCPoint.All.TryGetValue(id, out var p) && p != null) point = p.transform;
            return point != null;
        }

        /// <summary>Detach the flashlight and put it at NPCPoint ending_flashlight (else lying at the player's feet), off.</summary>
        void PlaceFlashlightForEnding(Vector3 feet, Vector3 forward)
        {
            var lamp = HeldOrLastFlashlight();
            if (lamp == null)
            {
                Debug.Log("[Finale] no flashlight to put down.", this);
                return;
            }
            if (TryPoint(config.endingFlashlightPointId, out var point))
            {
                lamp.PlaceAt(point.position + Vector3.up * 0.06f, Facing(point) * Quaternion.Euler(0f, 0f, 90f));
                return;
            }
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
            lamp.PlaceAt(feet + forward.normalized * 0.4f + side * 0.3f + Vector3.up * 0.06f,
                Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, 90f));
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Debug Ctrl+3: spawn the current round again from the current roster, and redraw the name wall (P1-a patch:
        /// deaths simulated from the Story Signal Panel show up without re-entering).
        /// </summary>
        public void RespawnRound()
        {
            if (State != FinaleState.Running)
            {
                Debug.Log($"[Finale] respawn ignored in state {State}.", this);
                return;
            }
            director.SpawnRound();
            if (nameWall != null) nameWall.Rebuild();
        }

        static Quaternion Facing(Transform t) => t != null ? Quaternion.Euler(0f, t.eulerAngles.y, 0f) : Quaternion.identity;

        static FlashlightBeam HeldOrLastFlashlight()
        {
            foreach (var f in FlashlightBeam.All)
                if (f != null && f.IsHeld) return f;
            if (FlashlightBeam.LastHeld != null) return FlashlightBeam.LastHeld;
            return FlashlightBeam.All.Count > 0 ? FlashlightBeam.All[0] : null;
        }

        float LocalZ(Vector3 world) => roomRoot != null ? roomRoot.InverseTransformPoint(world).z : world.z;

        /// <summary>Point inside a box collider (its own rotated / scaled space), ignoring whether it is a trigger or enabled.</summary>
        public static bool Inside(BoxCollider box, Vector3 world)
        {
            if (box == null) return false;
            Vector3 p = box.transform.InverseTransformPoint(world) - box.center;
            Vector3 h = box.size * 0.5f;
            return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z;
        }

        /// <summary>Horizontal distance from a point to a box footprint (0 inside; the box's y extent is ignored).</summary>
        public static float OutsideDistanceXZ(BoxCollider box, Vector3 world)
        {
            if (box == null) return float.PositiveInfinity;
            Vector3 p = box.transform.InverseTransformPoint(world) - box.center;
            Vector3 h = box.size * 0.5f;
            float dx = Mathf.Max(0f, Mathf.Abs(p.x) - h.x);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z) - h.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
