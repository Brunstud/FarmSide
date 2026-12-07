#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using FarmSide.Finale;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P0 wrap-up (Editor and Development Builds only): world-space story debug panel for the headset.
    ///   Toggle: hold the LEFT menu button for 0.8 s (not while the Finale chase runs, which uses the
    ///   same button to restart), or press F12.
    ///   Shows what the body owner waits for; buttons: Skip (satisfy the wait and continue), Auto on/off, delay - / +,
    ///   and the first four actions of the current wait. Buttons are XRSimpleInteractables (ray select / activate or poke).
    ///   It floats to the player's front-left and follows lazily (re-centres when the head turns away by 40 degrees).
    /// Everything is built at runtime; colliders are triggers so the rig never bumps into the panel.
    /// </summary>
    public sealed class StoryDebugVrPanel : MonoBehaviour
    {
        public StoryDebugController controller;
        public Vector3 offset = new Vector3(-0.28f, -0.22f, 0.55f);   // right, up, forward from the head (yaw only)
        public float width = 0.46f;

        const int ActionButtons = 4;

        Transform root;
        GameObject waitPage, checkpointPage;
        TextMeshPro checkpointHeader, checkpointFooter;
        readonly List<TextMeshPro> checkpointRows = new List<TextMeshPro>();
        HashSet<string> stars = new HashSet<string>();
        int checkpointPageIndex, selectedCheckpoint;
        string checkpointNotice = "";
        float nextCheckpointScan;
        const int CheckpointRows = 4;
        TextMeshPro body, autoLabel, footer;
        readonly List<(TextMeshPro Label, GameObject Go)> actionButtons = new List<(TextMeshPro, GameObject)>();
        readonly List<WaitAction> shownActions = new List<WaitAction>();
        InputAction menuButton, keyboard;
        float nextRefresh;
        double holdUntil;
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
            if (ReturnMenuPanel.IsOpen) { holdUntil = 0; latched = true; return; }
            if (keyboard != null && keyboard.WasPressedThisFrame()) Toggle();
            if (menuButton != null)
            {
                if (menuButton.IsPressed() && !FinaleUsesMenuButton())
                {
                    double now = Time.unscaledTimeAsDouble;
                    if (holdUntil == 0) holdUntil = now + FarmSide.Menu.MenuProgressRules.HoldSeconds;
                    if (!latched && now >= holdUntil) { latched = true; Toggle(); }
                }
                else { holdUntil = 0; latched = false; }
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

        internal bool IsOpen => root != null && root.gameObject.activeSelf;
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

        void Follow(bool snap) => VrPanelPlacement.Follow(root, offset, snap);

        // ------------------------------------------------------------------ content

        void Refresh()
        {
            if (controller == null || !controller.Ready)
            {
                body.text = "<b>Story debug</b>\nNo story director yet.";
                return;
            }
            if (stagePage.activeSelf) { RefreshStage(); return; }
            if (checkpointPage.activeSelf) { RefreshCheckpoints(); return; }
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

            waitPage = new GameObject("Waits");
            waitPage.transform.SetParent(root, false);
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
            foreach (Transform child in new List<Transform>(Children(root)))
                if (child.gameObject != waitPage && child.gameObject != back) child.SetParent(waitPage.transform, false);
            BuildCheckpoints();
            BuildStages();
            Button("Stages", new Vector3(0.13f,-0.177f,0f),0.15f,() => { stagePage.SetActive(true); checkpointPage.SetActive(false); waitPage.SetActive(false); Refresh(); });
            Button("Checkpoints / Waits", new Vector3(-0.09f, -0.177f, 0f), 0.22f, () =>
            {
                stagePage.SetActive(false);
                bool show = !checkpointPage.activeSelf;
                waitPage.SetActive(!show);
                checkpointPage.SetActive(show);
                Refresh();
            });
            root.gameObject.SetActive(false);
        }

        static IEnumerable<Transform> Children(Transform parent)
        {
            foreach (Transform child in parent) yield return child;
        }

        GameObject stagePage;
        TextMeshPro stageHeader, assumptionLabel;
        int stageIndex, seekDay = 1, seekMinute = 510;
        string stageNotice;
        bool stageExact;
        float stageScan;
        readonly HashSet<string> assumedStages = new HashSet<string>();

        void BuildStages()
        {
            var parent = root;
            stagePage = new GameObject("Stages");
            stagePage.transform.SetParent(parent,false);
            root = stagePage.transform;
            stageHeader = Text("Stage",new Vector3(-0.212f,0.19f,0),new Vector2(0.43f,0.16f),0.13f,TextAlignmentOptions.TopLeft);
            Button("‹",new Vector3(-0.18f,0.045f,0),0.07f,() => StepStage(-1));
            Button("Enter",new Vector3(0,0.045f,0),0.22f,() => {
                var stage=controller.Core.Timeline.Rows[stageIndex];
                stageNotice=controller.Core.EnterStage(stage.Id,assumedStages.Contains(stage.Id)); RefreshStage();
            });
            Button("›",new Vector3(0.18f,0.045f,0),0.07f,() => StepStage(1));
            assumptionLabel=Button("Assume",new Vector3(0,-0.002f,0),0.40f,() => {
                string id=controller.Core.Timeline.Rows[stageIndex].Id;
                if (!assumedStages.Add(id)) assumedStages.Remove(id); RefreshStage();
            });
            Button("D−",new Vector3(-0.17f,-0.053f,0),0.065f,() => { seekDay=Mathf.Max(1,seekDay-1); RefreshStage(); });
            Button("D+",new Vector3(-0.095f,-0.053f,0),0.065f,() => { seekDay++; RefreshStage(); });
            Button("H+",new Vector3(-0.017f,-0.053f,0),0.065f,() => { seekMinute=(seekMinute+60)%1440; RefreshStage(); });
            Button("M−",new Vector3(0.065f,-0.053f,0),0.065f,() => { seekMinute=(seekMinute+1439)%1440; RefreshStage(); });
            Button("M+",new Vector3(0.15f,-0.053f,0),0.065f,() => { seekMinute=(seekMinute+1)%1440; RefreshStage(); });
            Button("Set Time",new Vector3(-0.14f,-0.105f,0),0.13f,() => {
                stageNotice=controller.Core.SeekToTime(seekDay,seekMinute/60f,TimeSource.Debug); RefreshStage();
            });
            Button("Skip Today",new Vector3(0f,-0.105f,0),0.135f,() => {
                stageNotice=controller.Core.SkipToNextMorning(); RefreshStage();
            });
            Button("Daytime Bed",new Vector3(0.145f,-0.105f,0),0.135f,() => {
                if (controller.OpenDaytimeRest()) parent.gameObject.SetActive(false);
                else { stageNotice="Available in daytime, Days 1–2"; RefreshStage(); }
            });
            root=parent;
            stagePage.SetActive(false);
        }

        void StepStage(int delta)
        {
            int count=controller.Core.Timeline.Rows.Count;
            stageIndex=(stageIndex+delta+count)%count;
            stageScan=0;
            stageNotice=null;
            RefreshStage();
        }

        void RefreshStage()
        {
            var rows=controller.Core.Timeline?.Rows;
            if (rows==null || rows.Count==0) return;
            var s=rows[stageIndex];
            if (Time.unscaledTime>=stageScan) { stageScan=Time.unscaledTime+1; stageExact=CheckpointLibrary.Valid(s.Task); }
            stageHeader.text=$"D{s.Day} {StoryClock.Format(s.Hour)}  {s.Label}  {(stageExact ? "exact" : "approx")}\n"+
                (s.WorldDeps.Length>0 ? "⚠ "+s.WorldDeps+"\n" : "")+$"Set Time   Day {seekDay}   {seekMinute/60:00}:{seekMinute%60:00}\n"+stageNotice;
            assumptionLabel.text=assumedStages.Contains(s.Id) ? "[x] Assume occurred" : "[ ] Assume occurred";
        }

        void BuildCheckpoints()
        {
            checkpointPage = new GameObject("Checkpoints");
            checkpointPage.transform.SetParent(root, false);
            var panelRoot = root;
            root = checkpointPage.transform;
            checkpointHeader = Text("Jump To Checkpoint", new Vector3(-0.21f, 0.19f, 0), new Vector2(0.42f, 0.09f), 0.105f, TextAlignmentOptions.TopLeft);
            for (int i = 0; i < CheckpointRows; i++)
            {
                int row = i;
                checkpointRows.Add(Button("", new Vector3(0, 0.085f - i * 0.044f, 0), 0.42f, () =>
                {
                    selectedCheckpoint = row;
                    RefreshCheckpoints();
                }));
            }
            Button("‹", new Vector3(-0.20f, -0.095f, 0), 0.05f, () => StepCheckpointPage(-1));
            Button("Jump", new Vector3(-0.11f, -0.095f, 0), 0.1f, () => WithSelection(id => controller.JumpTo(id)));
            Button("☆ / ★", new Vector3(0, -0.095f, 0), 0.09f, () => WithSelection(id =>
            {
                CheckpointLibrary.ToggleFavorite(id);
                nextCheckpointScan = 0;
                RefreshCheckpoints();
            }));
            Button("Save snapshot now", new Vector3(0.11f, -0.095f, 0), 0.13f, () =>
            {
                checkpointNotice = CheckpointLibrary.SaveCurrent() ? "Checkpoint saved." : "No active story checkpoint.";
                nextCheckpointScan = 0;
                RefreshCheckpoints();
            });
            Button("›", new Vector3(0.20f, -0.095f, 0), 0.05f, () => StepCheckpointPage(1));
            Button("Open checkpoint folder", new Vector3(-0.105f, -0.137f, 0), 0.22f, () =>
            {
                checkpointNotice = CheckpointLibrary.OpenFolder();
                RefreshCheckpoints();
            });
            Button("Close", new Vector3(0.15f, -0.137f, 0), 0.13f, () => panelRoot.gameObject.SetActive(false));
            checkpointFooter = Text("Status", new Vector3(-0.21f, -0.203f, 0), new Vector2(0.42f, 0.08f), 0.08f, TextAlignmentOptions.TopLeft);
            root = panelRoot;
            checkpointPage.SetActive(false);
        }

        readonly List<List<CheckpointLibrary.Entry>> pages = new List<List<CheckpointLibrary.Entry>>();

        void RefreshCheckpoints()
        {
            if (Time.unscaledTime >= nextCheckpointScan)
            {
                nextCheckpointScan = Time.unscaledTime + 1f;
                stars = CheckpointLibrary.FavoriteTasks();
                pages.Clear();
                foreach (var entry in CheckpointLibrary.List())
                {
                    if (pages.Count == 0 || pages[pages.Count - 1][0].day != entry.day || pages[pages.Count - 1].Count == CheckpointRows)
                        pages.Add(new List<CheckpointLibrary.Entry>());
                    pages[pages.Count - 1].Add(entry);
                }
                checkpointPageIndex = Mathf.Clamp(checkpointPageIndex, 0, Mathf.Max(0, pages.Count - 1));
            }
            var page = pages.Count > 0 ? pages[checkpointPageIndex] : null;
            string group = page == null ? "" : $" · Day {page[0].day} · {checkpointPageIndex + 1}/{pages.Count}";
            checkpointHeader.text = "Jump To Checkpoint" + group + "\n" + CheckpointLibrary.Status +
                "\nAuto Advance 从头跑一遍会录满";
            for (int i = 0; i < checkpointRows.Count; i++)
            {
                var label = checkpointRows[i];
                bool visible = page != null && i < page.Count;
                label.transform.parent.gameObject.SetActive(visible);
                if (visible)
                    label.text = (i == selectedCheckpoint ? "› " : "") + CheckpointLibrary.EntryLabel(page[i], stars.Contains(page[i].taskId));
            }
            checkpointFooter.text = string.IsNullOrEmpty(checkpointNotice) ? controller.LastNotice : checkpointNotice;
        }

        void StepCheckpointPage(int direction)
        {
            if (pages.Count == 0) return;
            checkpointPageIndex = (checkpointPageIndex + direction + pages.Count) % pages.Count;
            selectedCheckpoint = 0;
            RefreshCheckpoints();
        }

        void WithSelection(System.Action<string> action)
        {
            if (pages.Count == 0) return;
            var page = pages[checkpointPageIndex];
            if (selectedCheckpoint >= page.Count) return;
            checkpointNotice = "";
            action(page[selectedCheckpoint].taskId);
            RefreshCheckpoints();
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
            var poke = go.AddComponent<XRPokeFilter>();
            poke.pokeInteractable = interactable;
            poke.pokeCollider = col;
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.Z });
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
