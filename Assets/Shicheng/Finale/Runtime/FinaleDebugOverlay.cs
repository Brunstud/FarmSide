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
    ///   Ctrl+6 light the return door now · Ctrl+7 return ending now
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

        void Awake()
        {
            if (controller == null) controller = GetComponent<FinaleController>();
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null || controller == null) return;
            if (kb.f11Key.wasPressedThisFrame) visible = !visible;
            if (!kb.ctrlKey.isPressed) return;
            if (kb.digit1Key.wasPressedThisFrame) controller.ForceCaught();
            if (kb.digit2Key.wasPressedThisFrame) controller.ForceEscape();
            if (kb.digit3Key.wasPressedThisFrame) controller.RespawnRound();
            if (kb.digit4Key.wasPressedThisFrame && controller.director != null) controller.director.ToggleFreezeAll();
            if (kb.digit5Key.wasPressedThisFrame) GameEvents.Raise("noise");
            if (kb.digit6Key.wasPressedThisFrame) controller.LightReturnDoorNow();
            if (kb.digit7Key.wasPressedThisFrame) controller.ForceReturn();
#endif
        }

        void OnGUI()
        {
            if (!visible || controller == null) return;
            if (style == null || style.fontSize != fontSize)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = fontSize, richText = true, wordWrap = true };
                style.normal.textColor = Color.white;
            }

            var d = controller.director;
            var r = controller.registry;
            sb.Clear();
            sb.Append("<b>FINALE</b>  <color=#aaa>F11 hide · Ctrl+1 caught · 2 escape · 3 respawn · 4 freeze all · 5 noise · 6 light return door · 7 return ending</color>\n");
            sb.Append("State: <b>").Append(controller.State).Append("</b>");
            if (controller.State == FinaleController.FinaleState.Escaped) sb.Append("  <color=#cde>(ending: escaped)</color>");
            if (controller.State == FinaleController.FinaleState.Returned) sb.Append("  <color=#fc8>(ending: returned)</color>");
            sb.Append('\n');
            if (r != null)
                sb.Append("You are: <b>").Append(r.CurrentName).Append("</b>  (copy #").Append(r.CopyNumber).Append(")  deaths ").Append(r.Deaths).Append('\n');
            var door = controller.returnDoor;
            sb.Append("Return door: ").Append(door == null ? "-" : door.IsLit ? "<color=#fc8>lit</color>" : door.IsLighting ? "lighting…" : "dark (open doorway)")
              .Append("   Safe zone: ").Append(controller.PlayerInSafeZone ? "<color=#8f8>player inside</color>" : "outside");
            if (controller.atmosphere != null)
                sb.Append("   Darkness: ").Append(controller.atmosphere.IsApplied ? "on" : "off").Append(controller.atmosphere.ForceOn ? " (dev)" : "");
            sb.Append('\n');
            if (d != null)
            {
                d.CountStates(out int dormant, out int frozen, out int chasing, out int waiting, out int caught);
                sb.Append("Chasers: ").Append(d.Chasers.Count)
                  .Append("  dormant ").Append(dormant).Append(" · frozen ").Append(frozen)
                  .Append(" · chasing ").Append(chasing).Append(" · waiting ").Append(waiting).Append(" · caught ").Append(caught);
                if (d.DebugFreezeAll) sb.Append("  <color=#fc6>(freeze all)</color>");
                sb.Append('\n');
                float next = d.RespawnCountdown;
                sb.Append("Next spawn behind: ").Append(float.IsNaN(next) ? "-" : next.ToString("0.0") + " s").Append('\n');
            }
            if (controller.wristTag != null)
                sb.Append("Wrist tag: ").Append(controller.wristTag.IsAttached ? controller.wristTag.ShownName : controller.wristTag.IsRemoved ? "removed" : "not tied").Append('\n');
            if (FlashlightBeam.All.Count == 0) sb.Append("Flashlight: none\n");
            foreach (var f in FlashlightBeam.All)
            {
                if (f == null) continue;
                sb.Append("Flashlight: ").Append(f.IsOn ? "<color=#8f8>On</color>" : "<color=#888>Off</color>")
                  .Append(" · ").Append(f.Mode).Append(f.Focus ? " · <b>Focus</b>" : "")
                  .Append(f.IsHeld ? " · " + f.Holding + " (" + f.HeldBy + ")" : " · not held")
                  .Append(" · ").Append(f.CurrentSpotAngle.ToString("0")).Append("° ").Append(f.CurrentRange.ToString("0.0")).Append(" m\n");
            }

            var content = new GUIContent(sb.ToString());
            float h = style.CalcHeight(content, width - 16f) + 12f;
            var rect = new Rect(position.x, position.y, width, h);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 8f, rect.y + 6f, rect.width - 16f, rect.height - 12f), content, style);
        }
#endif
    }
}
