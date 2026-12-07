using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarmSide.Finale
{
    /// <summary>
    /// Finale debug panel and keys (Editor and Development Builds only).
    ///   F11 show / hide the panel
    ///   Ctrl+1 caught now · Ctrl+2 escape now · Ctrl+3 respawn this round · Ctrl+4 freeze / unfreeze all · Ctrl+5 Raise "noise"
    ///   Ctrl+6 light the return door now · Ctrl+7 return ending now · Ctrl+0 simulate one death
    /// Panel: finale state (incl. endings), current name, deaths, return door, safe zone, darkness, robots per state
    /// (incl. Waiting), next spawn-behind countdown, flashlight On / Mode / Focus / hold mode.
    /// </summary>
    public class FinaleDebugOverlay : MonoBehaviour
    {
        public FinaleController controller;
        public bool visible = true;
        public int fontSize = 14;
        public Vector2 position = new Vector2(540f, 8f);
        public float width = 400f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        GUIStyle style;
        readonly StringBuilder sb = new StringBuilder();
        FinaleDevBootstrap bootstrap;
        string debugStatus = "";
        bool IsDebugSession => bootstrap != null && (bootstrap.IsDevMode || bootstrap.StartedAtGate);

        void Awake()
        {
            if (controller == null) controller = GetComponent<FinaleController>();
            bootstrap = GetComponent<FinaleDevBootstrap>();
        }

        void Update()
        {
            if (controller == null || controller.config == null) return;
            var cfg = controller.config;
            var d = controller.director;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.ctrlKey.isPressed && kb.shiftKey.isPressed && kb.mKey.wasPressedThisFrame)
                d?.audioHub?.ToggleMute();
            if (kb != null && kb.ctrlKey.isPressed && kb[cfg.debugLiquidationKey].wasPressedThisFrame)
                controller.SimulateDeath();
            bool managed = kb != null && kb.ctrlKey.isPressed &&
                (kb[cfg.debugEscapeKey].wasPressedThisFrame || kb[cfg.debugReturnKey].wasPressedThisFrame) &&
                FindAnyObjectByType<FarmSide.Menu.MenuSceneFlow>() != null;
            if (managed)
            {
                if (kb[cfg.debugEscapeKey].wasPressedThisFrame) controller.PreviewEndingA();
                else controller.PreviewEndingB();
            }
            if (kb != null && IsDebugSession)
            {
                if (kb[cfg.debugOverlayKey].wasPressedThisFrame) visible = !visible;
                if (kb.ctrlKey.isPressed)
                {
                    if (kb[cfg.debugCaughtKey].wasPressedThisFrame) controller.ForceCaught();
                    if (!managed && kb[cfg.debugEscapeKey].wasPressedThisFrame) controller.ForceEscape();
                    if (kb[cfg.debugRespawnKey].wasPressedThisFrame) controller.RespawnRound();
                    if (kb[cfg.debugFreezeKey].wasPressedThisFrame && d != null) d.ToggleFreezeAll();
                    if (kb[cfg.debugNoiseKey].wasPressedThisFrame) GameEvents.Raise("noise");
                    if (kb[cfg.debugReturnLightKey].wasPressedThisFrame) controller.LightReturnDoorNow();
                    if (!managed && kb[cfg.debugReturnKey].wasPressedThisFrame) controller.ForceReturn();
                    if (kb[cfg.debugChaserKey].wasPressedThisFrame && d != null) d.CycleChaserMode();
                    if (kb[cfg.debugInvincibleKey].wasPressedThisFrame && d != null) d.ToggleInvincibility();
                    if (kb[cfg.debugSurgeKey].wasPressedThisFrame && d != null) d.TriggerSurge();
                }
            }
#endif
            sb.Clear();
            if (d != null && d.ChaserMode != FinaleConfig.ChaserMode.Normal)
                AppendDebug(cfg, cfg.debugChaserLabel + " " + d.ChaserMode);
            if (d != null && d.Invincible) AppendDebug(cfg, cfg.debugInvincibleLabel);
            if (d != null && d.DebugFreezeAll) AppendDebug(cfg, cfg.debugFreezeLabel);
            if (cfg.SkipGateRequirements && controller.entryGate?.RequirePhysicalAccess != true)
                AppendDebug(cfg, cfg.debugSkipGateLabel);
            if (bootstrap != null && bootstrap.StartedAtGate) AppendDebug(cfg, cfg.debugStartAtGateLabel);
            if (bootstrap != null && bootstrap.IsDevMode) AppendDebug(cfg, cfg.debugStandaloneLabel);
            string status = sb.ToString();
            if (status == debugStatus) return;
            debugStatus = status;
            if (debugStatus.Length > 0) Debug.LogWarning("[Finale] " + debugStatus, this);
        }

        void AppendDebug(FinaleConfig config, string label)
        {
            sb.Append(sb.Length == 0 ? config.debugPrefix : " · ").Append(label);
        }

        void OnGUI()
        {
            // Use the overlay in a standalone test or an explicitly configured gate test.
            if (!IsDebugSession || controller == null || controller.config == null
                || (!visible && debugStatus.Length == 0)) return;
            if (style == null || style.fontSize != fontSize)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = fontSize, richText = true, wordWrap = true };
                style.normal.textColor = Color.white;
            }

            var d = controller.director;
            var r = controller.registry;
            sb.Clear();
            if (debugStatus.Length > 0) sb.Append("<color=#fc6><b>").Append(debugStatus).Append("</b></color>\n");
            if (visible)
            {
                string controls = controller.config.debugControls;
                if (!controls.Contains("death cam", System.StringComparison.OrdinalIgnoreCase))
                    controls += " · (Ctrl+1 = Death Cam)";
                if (!controls.Contains("surge", System.StringComparison.OrdinalIgnoreCase))
                    controls += " · Ctrl+G surge";
                sb.Append("<b>FINALE</b>  <color=#aaa>").Append(controls).Append("</color>\n");
                AppendDetails(d, r);
            }

            var content = new GUIContent(sb.ToString());
            float h = style.CalcHeight(content, width - 16f) + 12f;
            var rect = new Rect(position.x, position.y, width, h);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 8f, rect.y + 6f, rect.width - 16f, rect.height - 12f), content, style);
        }

        void AppendDetails(ChaserDirector d, CopyRegistry r)
        {
            sb.Append("State: <b>").Append(controller.State).Append("</b>");
            if (controller.State == FinaleController.FinaleState.Escaped) sb.Append("  <color=#cde>(ending: escaped)</color>");
            if (controller.State == FinaleController.FinaleState.Returned) sb.Append("  <color=#fc8>(ending: returned)</color>");
            sb.Append('\n');
            if (r != null)
            {
                sb.Append("You are: <b>").Append(r.CurrentName).Append("</b> (")
                  .Append(r.CurrentSex == FarmSide.Story.Identity.SunshineSex.Female ? "F" : "M")
                  .Append(", copy #").Append(r.CopyNumber).Append(")  Finale deaths ").Append(r.Deaths).Append('\n');
                // Finale.md M7.3 + V0.5 S3 roster: layer, name and sex of every robot.
                sb.Append("Robots:");
                foreach (var slot in r.Roster)
                    sb.Append(' ').Append(slot.Layer).Append(':').Append(slot.Name)
                      .Append('(').Append(slot.Sex == FarmSide.Story.Identity.SunshineSex.Female ? 'F' : 'M').Append(')');
                sb.Append('\n');
                sb.Append(controller.config.debugUVNotesLabel).Append(": ").Append(r.UVNotesRead).Append(" / ").Append(controller.uvNotes.Length)
                    .Append("   ").Append(controller.config.debugLastWordsLabel).Append(": ").Append(controller.nameWall != null ? controller.nameWall.LastWordsWritten : 0)
                    .Append('\n').Append(controller.config.debugNamePoolLabel).Append(": ").Append(r.PoolPosition).Append(" / ").Append(r.PoolCount).Append('\n');
            }
            if (controller.entryGate != null) sb.Append(controller.config.debugGateLabel).Append(": ").Append(controller.entryGate.State).Append('\n');
            var door = controller.returnDoor;
            sb.Append("Return door: ").Append(door == null ? "-" : door.IsLit ? "<color=#fc8>lit</color>" : door.IsLighting ? "lighting…" : "dark (open doorway)")
              .Append("   Safe zone: ").Append(controller.PlayerInSafeZone ? "<color=#8f8>player inside</color>" : "outside");
            if (controller.atmosphere != null)
                sb.Append("   Darkness: ").Append(controller.atmosphere.IsApplied ? "on" : "off").Append(controller.atmosphere.ForceOn ? " (dev)" : "");
            sb.Append('\n');
            if (d != null && d.audioHub != null)
            {
                sb.Append("Active 3D Audio Sources: ").Append(d.audioHub.Active3DSources);
                if (d.audioHub.IsMuted) sb.Append(" (muted)");
                sb.Append(" · Ctrl+Shift+M\n");
            }
            if (d != null)
            {
                if (controller.config != null)
                {
                    var eff = controller.config.EffectivePacing();
                    float shownCreep = eff.CreepMaxMultiplier;
                    int shownSlots = eff.MaxChasing;
                    if (d.SurgeTriggered)
                        ChaserPacingMath.ApplySurge(shownCreep, shownSlots, controller.config.surgeCreepScale, controller.config.surgeExtraChasing, out shownCreep, out shownSlots);
                    sb.Append("Difficulty: <b>").Append(controller.config.difficulty).Append("</b> <color=#aaa>(creep x")
                      .Append(shownCreep.ToString("0.0#")).Append(", slots ").Append(shownSlots)
                      .Append(", respawn ").Append(eff.RespawnIntervalMin.ToString("0")).Append('-')
                      .Append(eff.RespawnIntervalMax.ToString("0")).Append(" s)</color>\n");
                }
                string tutLabel = d.TutorialChaser != null
                    ? (d.TutorialChaser.characterName + (d.TutorialChaser.IsTutorial ? " (armed)" : " (done)"))
                    : "none";
                sb.Append("Tutorial: ").Append(tutLabel)
                  .Append("   Surge: ").Append(d.SurgeTriggered ? "<color=#f88><b>ACTIVE</b></color>" : "ready").Append('\n');
                d.CountStates(out int dormant, out int frozen, out int chasing, out int reaching, out int waiting, out int caught, out int stunned);
                sb.Append("Chasers: ").Append(d.Chasers.Count)
                  .Append("  dormant ").Append(dormant).Append(" · frozen ").Append(frozen)
                  .Append(" · ").Append(controller.config.debugStunnedLabel).Append(' ').Append(stunned)
                  .Append(" · chasing ").Append(chasing).Append(" · reaching ").Append(reaching)
                  .Append(" · waiting ").Append(waiting).Append(" · caught ").Append(caught);
                if (d.DebugFreezeAll) sb.Append("  <color=#fc6>(freeze all)</color>");
                sb.Append('\n');
                float next = d.RespawnCountdown;
                sb.Append("Next spawn behind: ").Append(float.IsNaN(next) ? "-" : next.ToString("0.0") + " s");
                if (d.IsRespawnPaused(out string pauseReason))
                    sb.Append("  <color=#fc6>[PAUSED: ").Append(pauseReason).Append("]</color>");
                sb.Append('\n');
                for (int i = 0; i < d.Chasers.Count; i++)
                {
                    var c = d.Chasers[i];
                    if (c == null || c.State == Chaser.ChaserState.Dormant) continue;
                    string slotLabel = c.OccupiesChaseSlot ? (c.HasFullSlot ? "full" : "overflow") : "-";
                    sb.Append("  ").Append(c.characterName).Append(" · ").Append(c.State)
                      .Append(" · creep ").Append(c.Creep.ToString("0.00"))
                      .Append(" · watched ").Append(c.IsWatched ? "yes" : "no")
                      .Append(" · slot ").Append(slotLabel)
                      .Append(" · spd ").Append(c.CurrentSpeed.ToString("0.00")).Append(" m/s\n");
                }
            }
            if (controller.wristTag != null)
                sb.Append("Wrist tag: ").Append(controller.wristTag.IsAttached ? controller.wristTag.ShownName : controller.wristTag.IsRemoved ? "removed" : "not tied").Append('\n');
            if (FlashlightBeam.All.Count == 0) sb.Append("Flashlight: none\n");
            foreach (var f in FlashlightBeam.All)
            {
                if (f == null) continue;
                sb.Append("Flashlight: ").Append(f.IsOn ? "<color=#8f8>On</color>" : "<color=#888>Off</color>")
                  .Append(" · ").Append(f.Mode).Append(f.Focus ? " · <b>Focus</b>" : "").Append(f.IsFlashing ? " · " + controller.config.debugFlashLabel : "")
                  .Append(f.IsHeld ? " · " + f.Holding + " (" + f.HeldBy + ")" : " · not held")
                  .Append(" · ").Append(f.CurrentSpotAngle.ToString("0")).Append("° ").Append(f.CurrentRange.ToString("0.0")).Append(" m\n");
            }

        }
#endif
    }
}
