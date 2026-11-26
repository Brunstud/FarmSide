using System.Collections;
using FarmSide.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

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

        void Awake()
        {
            if (director == null) director = GetComponent<ChaserDirector>();
            if (registry == null) registry = GetComponent<CopyRegistry>();
            if (atmosphere == null) atmosphere = GetComponent<FinaleAtmosphere>();
            if (fader == null) fader = GetComponent<ScreenFader>();
            if (wristTag == null) wristTag = GetComponent<WristTag>();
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
        }

        void OnDestroy()
        {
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
            StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.Captured));
        }

        /// <summary>Debug Ctrl+1 / external: the player is caught now (only while running).</summary>
        public void ForceCaught()
        {
            if (State == FinaleState.Running) StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.Captured));
            else Debug.Log($"[Finale] ForceCaught ignored in state {State}.", this);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void SimulateDeath()
        {
            if (State == FinaleState.Running) StartCoroutine(CaughtRoutine(CopyRegistry.DeathCause.Debug));
        }
#endif

        IEnumerator CaughtRoutine(CopyRegistry.DeathCause cause)
        {
            State = FinaleState.Resetting;
            director.Running = false;
            if (cause != CopyRegistry.DeathCause.GaveUp) CaughtStarted?.Invoke();
            var death = registry.RecordDeath(cause, FinalePlayer.Feet, FinalePlayer.FlatForward);
            bool gaveUp = cause == CopyRegistry.DeathCause.GaveUp;
            if (wristTag != null) wristTag.SetRestartProgress(0f);
            if (gaveUp) GameEvents.Raise(SignalGiveUp);
            Debug.Log(gaveUp ? "[Finale] Running -> Resetting (gave up)" : "[Finale] Running -> Resetting (caught)", this);

            if (fader != null) yield return fader.FadeOut(Color.black, config.fadeToBlackSeconds);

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
