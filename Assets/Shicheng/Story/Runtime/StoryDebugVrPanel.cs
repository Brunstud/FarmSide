#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using FarmSide.Finale;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P0 wrap-up (Editor and Development Builds only): world-space story debug panel for the headset.
    ///   Toggle: hold the LEFT menu button for <see cref="holdSeconds"/> (not while the Finale chase runs, which uses the
    ///   same button to restart), or press F12.
    ///   Shows what the body owner waits for; buttons: Skip (satisfy the wait and continue), Auto on/off, delay - / +,
    ///   and the first four actions of the current wait. Buttons are XRSimpleInteractables (ray select / activate or poke).
    ///   It floats to the player's front-left and follows lazily (re-centres when the head turns away by 40 degrees).
    /// Everything is built at runtime; colliders are triggers so the rig never bumps into the panel.
    /// </summary>
    public sealed class StoryDebugVrPanel : MonoBehaviour
    {
        public StoryDebugController controller;
        [Min(0.1f)] public float holdSeconds = 0.8f;
        public Vector3 offset = new Vector3(-0.28f, -0.22f, 0.55f);   // right, up, forward from the head (yaw only)
        public float width = 0.46f;

        const int ActionButtons = 4;

        Transform root;
        TextMeshPro body, autoLabel, footer;
        readonly List<(TextMeshPro Label, GameObject Go)> actionButtons = new List<(TextMeshPro, GameObject)>();
        readonly List<WaitAction> shownActions = new List<WaitAction>();
        InputAction menuButton, keyboard;
        float held, nextRefresh;
        bool latched;
        Material plate, button, buttonHot;
        readonly StringBuilder sb = new StringBuilder();

        void OnEnable()
        {
            menuButton = new InputAction("Story Debug Panel (VR)", InputActionType.Button, "<XRController>{LeftHand}/menuButton");
            keyboard = new InputAction("Story Debug Panel (desktop)", InputActionType.Button, "<Keyboard>/f12");
            menuButton.Enable();
            keyboard.Enable();
        }

        void OnDisable()
        {
            menuButton?.Disable();
            keyboard?.Disable();
            menuButton?.Dispose();
            keyboard?.Dispose();
            menuButton = keyboard = null;
            if (root != null) root.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
        }

        void Update()
        {
            if (keyboard != null && keyboard.WasPressedThisFrame()) Toggle();
            if (menuButton != null)
            {
                if (menuButton.IsPressed() && !FinaleUsesMenuButton())
                {
                    held += Time.unscaledDeltaTime;
                    if (!latched && held >= holdSeconds) { latched = true; Toggle(); }
                }
                else { held = 0f; latched = false; }
            }

            if (root == null || !root.gameObject.activeSelf) return;
            Follow(false);
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.25f;
                Refresh();
            }
        }

        static bool FinaleUsesMenuButton()
        {
            foreach (var f in FindObjectsByType<FinaleController>(FindObjectsSortMode.None))
                if (f.isActiveAndEnabled && (f.State == FinaleController.FinaleState.Running || f.State == FinaleController.FinaleState.Resetting))
                    return true;
            return false;
        }

        public void Toggle()
        {
            if (root == null) Build();
            bool show = !root.gameObject.activeSelf;
            root.gameObject.SetActive(show);
            if (show)
            {
                Follow(true);
                Refresh();
            }
        }

        // ------------------------------------------------------------------ placement

        void Follow(bool snap)
        {
            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = cam.transform.up;
            fwd.y = 0f;
            fwd.Normalize();
            var yaw = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 head = cam.transform.position;
            Vector3 target = head + yaw * offset;

            Vector3 toPanel = root.position - head;
            toPanel.y = 0f;
            bool far = (root.position - target).magnitude > 0.45f;
            bool turned = toPanel.sqrMagnitude > 1e-4f && Vector3.Angle(toPanel, yaw * new Vector3(offset.x, 0f, offset.z)) > 40f;
            if (snap || far || turned)
            {
                root.position = snap ? target : Vector3.Lerp(root.position, target, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            }
            Vector3 look = root.position - head;
            if (look.sqrMagnitude > 1e-4f) root.rotation = Quaternion.LookRotation(look, Vector3.up);
        }

        // ------------------------------------------------------------------ content

        void Refresh()
        {
            if (controller == null || !controller.Ready)
            {
                body.text = "<b>Story debug</b>\nNo story director yet.";
                return;
            }
            var needs = controller.Needs();
            sb.Clear();
            sb.Append("<b>Waiting for</b>\n");
            WaitNeed main = null;
            if (needs.Count == 0) sb.Append("(nothing: no active task)\n");
            foreach (var n in needs)
            {
                if (main == null && !n.Paused) main = n;
                sb.Append(n.Paused ? "<color=#888888>" : "<color=#FFE9A8>");
                sb.Append('[').Append(n.Layer.ToString().ToLowerInvariant()).Append(n.Paused ? ", paused" : "").Append("] ");
                sb.Append(n.TaskId).Append("</color>\n  ");
                sb.Append(Trim(n.IsWaiting ? n.What : n.Reason ?? n.Source, 70)).Append('\n');
            }
            body.text = sb.ToString();

            autoLabel.text = controller.autoAdvance ? $"Auto ON ({controller.autoDelay:0.#}s)" : $"Auto off ({controller.autoDelay:0.#}s)";
            shownActions.Clear();
            if (main != null) shownActions.AddRange(main.Actions);
            for (int i = 0; i < actionButtons.Count; i++)
            {
                bool on = i < shownActions.Count;
                actionButtons[i].Go.SetActive(on);
                if (on) actionButtons[i].Label.text = Trim(shownActions[i].Label, 28);
            }
            footer.text = Trim(controller.LastNotice, 80);
        }

        static string Trim(string s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s.Substring(0, max - 1) + "…";

        // ------------------------------------------------------------------ building

        void Build()
        {
            plate = MakeMaterial(new Color(0.08f, 0.09f, 0.12f, 0.92f));
            button = MakeMaterial(new Color(0.22f, 0.28f, 0.38f, 1f));
            buttonHot = MakeMaterial(new Color(0.42f, 0.55f, 0.75f, 1f));

            root = new GameObject("Story Debug Panel (VR)").transform;
            float height = 0.40f;
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(back.GetComponent<Collider>());
            back.name = "Plate";
            back.transform.SetParent(root, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            back.transform.localScale = new Vector3(width, height, 1f);
            back.GetComponent<Renderer>().sharedMaterial = plate;

            body = Text("Body", new Vector3(-width / 2f + 0.015f, height / 2f - 0.015f, 0f), new Vector2(width - 0.03f, 0.20f), 0.16f, TextAlignmentOptions.TopLeft);

            float y = -0.06f;
            float bw = (width - 0.05f) / 4f;
            float x0 = -width / 2f + 0.01f + bw / 2f;
            Button("Skip", new Vector3(x0, y, 0f), bw, () => controller?.SkipCurrent());
            autoLabel = Button("Auto", new Vector3(x0 + (bw + 0.01f), y, 0f), bw, () => { if (controller != null) controller.autoAdvance = !controller.autoAdvance; Refresh(); });
            Button("delay −", new Vector3(x0 + 2 * (bw + 0.01f), y, 0f), bw, () => { if (controller != null) controller.autoDelay = Mathf.Max(0.5f, controller.autoDelay - 0.5f); Refresh(); });
            Button("delay +", new Vector3(x0 + 3 * (bw + 0.01f), y, 0f), bw, () => { if (controller != null) controller.autoDelay += 0.5f; Refresh(); });

            float aw = (width - 0.03f) / 2f;
            for (int i = 0; i < ActionButtons; i++)
            {
                int index = i;
                var pos = new Vector3(-width / 2f + 0.01f + aw / 2f + (i % 2) * (aw + 0.01f), y - 0.055f - (i / 2) * 0.05f, 0f);
                var label = Button("", pos, aw, () => { if (index < shownActions.Count) controller?.Perform(shownActions[index]); Refresh(); });
                actionButtons.Add((label, label.transform.parent.gameObject));
            }

            footer = Text("Footer", new Vector3(-width / 2f + 0.015f, -height / 2f + 0.03f, 0f), new Vector2(width - 0.03f, 0.03f), 0.11f, TextAlignmentOptions.BottomLeft);
            Button("×", new Vector3(width / 2f - 0.025f, height / 2f - 0.025f, 0f), 0.035f, () => root.gameObject.SetActive(false));
            root.gameObject.SetActive(false);
        }

        TextMeshPro Text(string name, Vector3 corner, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            // The root's +Z points away from the head, so TextMeshPro (readable along +Z) needs no flip.
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.pivot = align == TextAlignmentOptions.BottomLeft ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
            t.rectTransform.sizeDelta = size;
            t.rectTransform.localPosition = new Vector3(corner.x, corner.y, -0.001f);
            t.fontSize = fontSize;
            t.alignment = align;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Truncate;
            t.color = Color.white;
            return t;
        }

        TextMeshPro Button(string label, Vector3 center, float w, System.Action onPress)
        {
            const float h = 0.04f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Button " + label;
            go.transform.SetParent(root, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(w, h, 0.012f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = button;
            var col = go.GetComponent<BoxCollider>();
            col.isTrigger = true;

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(go.transform, false);
            var t = textGo.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.rectTransform.localScale = new Vector3(1f / w, 1f / h, 1f);
            t.rectTransform.localPosition = new Vector3(0f, 0f, -0.6f);   // just in front of the cube's face (local units)
            t.fontSize = 0.13f;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.text = label;

            var interactable = go.AddComponent<XRSimpleInteractable>();
            float lastPress = -1f;
            void Press()
            {
                if (Time.unscaledTime - lastPress < 0.3f) return;   // select + activate in the same click
                lastPress = Time.unscaledTime;
                onPress?.Invoke();
            }
            interactable.selectEntered.AddListener(_ => Press());
            interactable.activated.AddListener(_ => Press());
            interactable.hoverEntered.AddListener(_ => r.sharedMaterial = buttonHot);
            interactable.hoverExited.AddListener(_ => r.sharedMaterial = button);
            return t;
        }

        static Material MakeMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (color.a < 0.99f && m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);   // transparent
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return m;
        }
    }
}
#endif
