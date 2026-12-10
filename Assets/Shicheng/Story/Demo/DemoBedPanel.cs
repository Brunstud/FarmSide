using System;
using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using FarmSide.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Demo-only daytime bed panel (DemoOptions.bedSkip, or the debug panel's "Daytime Bed").
    /// Main view: [Rest a while] [Skip to next morning (Day N, 08:30)] [Cancel]; stage view: paged list (4 per page) with
    /// Prev / Next / Back / Go. Console tag [DemoBed]: open, hover, press, close and "not shown: reason".
    /// T6 click fix: the panel is built while the game is paused (Time.timeScale = 0). With autoSyncTransforms off and no
    /// FixedUpdate, new / moved colliders are never pushed to PhysX, so the XR ray hit nothing on the Quest. The panel now
    /// calls Physics.SyncTransforms() after every build and every follow step. Rebuilds run one frame after the press
    /// (never inside the interactable's own select event), presses are debounced and ignored for 0.3 s after opening.
    /// </summary>
    public sealed class DemoBedPanel : MonoBehaviour
    {
        // right, up, forward from the head (yaw only): about 0.9 m ahead, a little below eye level
        static readonly Vector3 Offset = new Vector3(0f, -0.16f, 0.9f);
        const float PanelW = 0.62f, PanelH = 0.42f, Corner = 0.035f, Border = 0.006f;
        const float OpenGrace = 0.3f, Debounce = 0.25f, FlashSeconds = 0.12f;

        static readonly Color PlateFill = new Color(0.15f, 0.10f, 0.075f);
        static readonly Color PlateEdge = new Color(0.72f, 0.55f, 0.33f);
        static readonly Color ButtonFill = new Color(0.33f, 0.22f, 0.14f);
        static readonly Color ButtonHover = new Color(0.55f, 0.38f, 0.22f);
        static readonly Color ButtonPressed = new Color(0.86f, 0.64f, 0.36f);
        static readonly Color ButtonSelected = new Color(0.62f, 0.44f, 0.20f);
        static readonly Color ButtonEdge = new Color(0.52f, 0.38f, 0.24f);
        static readonly Color Cream = new Color(1f, 0.95f, 0.84f);
        static readonly Color CreamDim = new Color(0.85f, 0.78f, 0.66f);
        static readonly Color CreamFaint = new Color(0.58f, 0.52f, 0.44f);

        List<StoryStage> choices;
        NpcDirector director;
        VrEyeTransition eye;
        Transform panel, content;
        int selection, page, day;
        float hour, openedAt, lastPress = -10f;
        bool choosingStage, paused, fading, skipToday, redrawQueued;
        string destination, notice;

        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        readonly List<Mesh> meshes = new List<Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SleepController.DaytimeRest = TryOpen;

        static bool TryOpen(SleepController sleep, float hour, Func<VrEyeTransition> transition, bool fromDebug)
        {
            var options = Resources.Load<DemoOptions>("DemoOptions");
            var d = sleep.director;
            if (!d || d.Core?.Timeline == null) { Debug.Log("[DemoBed] not shown: no director / timeline"); return false; }
            if (sleep.TryGetComponent<DemoBedPanel>(out var existing) && (existing.paused || existing.fading)) return true;
            bool finaleActive = false;
            foreach (var f in FindObjectsByType<FinaleController>(FindObjectsSortMode.None))
                if (f.State == FinaleController.FinaleState.Running || f.State == FinaleController.FinaleState.Resetting)
                {
                    finaleActive = true;
                    break;
                }
            int day = d.Board.GetInt("day",1);
            var targets = d.Core.Timeline.DemoAfter(day,hour,d.Core.Story.IsActive ? d.Core.Story.Task.Id : null,d.Core.Completed);
            string reason = DemoStages.BedPanelBlockReason(options && options.bedSkip, fromDebug, day, hour, sleep.IsSleeping,
                d.SessionReady, d.GameplayPaused, d.Phase == StatPhase.Story, d.SleepBlocked,
                d.Core.Chase.IsActive, finaleActive, d.Board, targets.Count);
            if (reason != null)
            {
                Debug.Log($"[DemoBed] not shown: {reason}", sleep);
                return false;
            }
            var ui = existing ? existing : sleep.gameObject.AddComponent<DemoBedPanel>();
            ui.director = d;
            ui.eye = transition();
            ui.choices = targets;
            ui.day = day;
            ui.hour = hour;
            ui.selection = ui.page = 0;
            ui.choosingStage = ui.skipToday = false;
            ui.destination = null;
            ui.notice = null;
            ui.paused = true;
            ui.openedAt = float.MaxValue;   // set when the panel actually appears
            d.SetPausedForUi(true, freezeTime: false);
            Debug.Log($"[DemoBed] open: day {day} {StoryClock.Format(hour)}, {targets.Count} stage(s), debug={fromDebug}", sleep);
            ui.RequestRedraw();             // next frame: never build inside the bed's select event
            return true;
        }

        void Update()
        {
            if (!panel) return;
            VrPanelPlacement.Follow(panel,Offset,false);
            Physics.SyncTransforms();       // paused game: no FixedUpdate, so keep the button colliders where they are drawn
        }

        void OnDisable() => Close("component disabled");

        void OnDestroy()
        {
            ClearPanel();
            foreach (var m in materials.Values) if (m) Destroy(m);
            materials.Clear();
            foreach (var m in meshes) if (m) Destroy(m);
            meshes.Clear();
        }

        // ------------------------------------------------------------------ flow

        void RequestRedraw()
        {
            if (redrawQueued || !isActiveAndEnabled) return;
            redrawQueued = true;
            StartCoroutine(RedrawNextFrame());
        }

        IEnumerator RedrawNextFrame()
        {
            yield return null;
            redrawQueued = false;
            if (paused && !fading) Draw();
        }

        IEnumerator NextFrame(Action action)
        {
            yield return null;
            action?.Invoke();
        }

        void ClearPanel()
        {
            if (panel) { panel.gameObject.SetActive(false); Destroy(panel.gameObject); }
            panel = content = null;
        }

        void Close(string why)
        {
            bool wasOpen = panel || paused;
            ClearPanel();
            if (paused && director) director.SetPausedForUi(false, freezeTime: false);
            paused = false;
            if (wasOpen) Debug.Log($"[DemoBed] close: {why}", this);
        }

        void Confirm()
        {
            if (fading) return;
            fading = true;
            Debug.Log(skipToday ? "[DemoBed] confirm: skip to next morning" : $"[DemoBed] confirm: enter stage {destination}", this);
            if (eye && eye.TryPlay(Jump,_ => { fading = false; Close("transition finished"); })) { ClearPanel(); return; }
            fading = false;
            notice = "The transition is not available right now.";
            RequestRedraw();
        }

        IEnumerator Jump()
        {
            Close(skipToday ? "skip to next morning" : "enter stage " + destination);
            if (skipToday) director.Core.SkipToNextMorning();
            else director.Core.EnterStage(destination);
            yield break;
        }

        /// <summary>Every button lands here (select or activate). The action itself runs one frame later.</summary>
        void Press(string name, Action action, Renderer face)
        {
            float now = Time.unscaledTime;
            if (now - openedAt < OpenGrace) { Debug.Log($"[DemoBed] press ignored (just opened): {name}", this); return; }
            if (now - lastPress < Debounce) return;   // select + activate of one click, or a double fire
            lastPress = now;
            Debug.Log($"[DemoBed] press: {name}", this);
            if (face) face.sharedMaterial = Mat(ButtonPressed);
            StartCoroutine(NextFrame(action));
        }

        // ------------------------------------------------------------------ drawing

        void Draw()
        {
            ClearPanel();
            panel = new GameObject("Demo Bed Panel").transform;   // scene root: no inherited NpcDirector transform
            content = panel;
            Plate();
            if (!choosingStage) DrawMain();
            else DrawStages();
            VrPanelPlacement.Follow(panel,Offset,true);
            Physics.SyncTransforms();
            openedAt = Mathf.Min(openedAt, Time.unscaledTime);
        }

        void DrawMain()
        {
            Label(DemoStages.Title, new Vector3(0f, 0.145f, 0f), new Vector2(0.56f, 0.075f), 0.30f, 0.50f, Cream, FontStyles.Bold);
            Label(notice ?? DemoStages.Subtitle(hour), new Vector3(0f, 0.088f, 0f), new Vector2(0.56f, 0.04f), 0.14f, 0.22f, CreamDim, FontStyles.Italic);
            const float w = 0.48f, h = 0.062f;
            Button("Rest a while", new Vector3(0f, 0.015f, 0f), w, h, false, () =>
            {
                choosingStage = true;
                notice = null;
                page = DemoStages.PageOf(selection);
                RequestRedraw();
            });
            Button(DemoStages.SkipCaption(day), new Vector3(0f, -0.06f, 0f), w, h, false, () =>
            {
                skipToday = true;
                destination = null;
                Confirm();
            });
            Button("Cancel", new Vector3(0f, -0.135f, 0f), w, h, false, () => Close("cancel"));
        }

        void DrawStages()
        {
            int count = choices.Count;
            page = Mathf.Clamp(page, 0, DemoStages.PageCount(count) - 1);
            Label(notice ?? DemoStages.StageTitle, new Vector3(-0.07f, 0.168f, 0f), new Vector2(0.40f, 0.05f), 0.20f, 0.32f, Cream, FontStyles.Bold, TextAlignmentOptions.Left);
            Label(DemoStages.PageCaption(page, count), new Vector3(0.20f, 0.168f, 0f), new Vector2(0.16f, 0.04f), 0.12f, 0.18f, CreamDim, FontStyles.Normal, TextAlignmentOptions.Right);
            int rows = DemoStages.RowsOnPage(page, count);
            for (int i = 0; i < rows; i++)
            {
                int index = page * DemoStages.PageSize + i;
                var s = choices[index];
                Button(DemoStages.StageCaption(s.Day, s.Hour, s.Label), new Vector3(0f, 0.105f - i * 0.058f, 0f), 0.56f, 0.05f, index == selection, () =>
                {
                    selection = index;
                    RequestRedraw();
                }, TextAlignmentOptions.Left);
            }
            const float bw = 0.128f, gap = 0.012f, y = -0.15f;
            float x0 = -1.5f * (bw + gap);
            bool many = DemoStages.PageCount(count) > 1;
            Button("Prev", new Vector3(x0, y, 0f), bw, 0.058f, false, () => { page = DemoStages.StepPage(page, -1, count); RequestRedraw(); }, dim: !many);
            Button("Next", new Vector3(x0 + (bw + gap), y, 0f), bw, 0.058f, false, () => { page = DemoStages.StepPage(page, 1, count); RequestRedraw(); }, dim: !many);
            Button("Back", new Vector3(x0 + 2f * (bw + gap), y, 0f), bw, 0.058f, false, () => { choosingStage = false; notice = null; RequestRedraw(); });
            Button("Go", new Vector3(x0 + 3f * (bw + gap), y, 0f), bw, 0.058f, true, () =>
            {
                if (selection < 0 || selection >= choices.Count) return;
                skipToday = false;
                destination = choices[selection].Id;
                Confirm();
            });
        }

        void Plate()
        {
            Shape("Plate Edge", PanelW, PanelH, Corner, PlateEdge, new Vector3(0f, 0f, 0.012f), content);
            Shape("Plate", PanelW - 2f * Border, PanelH - 2f * Border, Corner - Border, PlateFill, new Vector3(0f, 0f, 0.010f), content);
        }

        TextMeshPro Label(string text, Vector3 center, Vector2 size, float min, float max, Color color, FontStyles style,
            TextAlignmentOptions align = TextAlignmentOptions.Center, Transform parent = null)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent ? parent : content, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = size;
            t.rectTransform.localPosition = new Vector3(center.x, center.y, center.z - 0.002f);
            t.enableAutoSizing = true;
            t.fontSizeMin = min;
            t.fontSizeMax = max;
            t.fontStyle = style;
            t.alignment = align;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.color = color;
            t.text = DemoStages.Ascii(text);
            return t;
        }

        void Button(string text, Vector3 center, float w, float h, bool selected, Action action,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool dim = false)
        {
            var root = new GameObject("Button " + DemoStages.Ascii(text));
            root.transform.SetParent(content, false);
            root.transform.localPosition = center;

            float r = h * 0.5f;   // pill
            Shape("Edge", w, h, r, selected ? PlateEdge : ButtonEdge, new Vector3(0f, 0f, 0.002f), root.transform);
            var face = Shape("Face", w - 0.006f, h - 0.006f, r - 0.003f, selected ? ButtonSelected : ButtonFill, Vector3.zero, root.transform);
            var idle = Mat(selected ? ButtonSelected : ButtonFill);
            var label = Label(text, new Vector3(align == TextAlignmentOptions.Left ? 0.012f : 0f, 0f, 0f), new Vector2(w - 2f * r, h * 0.8f),
                0.12f, h * 3.6f, dim ? CreamFaint : Cream, selected ? FontStyles.Bold : FontStyles.Normal, align, root.transform);

            // Collider first (XRSimpleInteractable collects colliders in Awake), a bit larger than the visual and 3 cm deep.
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(w + 0.01f, h + 0.008f, 0.03f);
            col.center = new Vector3(0f, 0f, 0.005f);
            var xr = root.AddComponent<XRSimpleInteractable>();
            var poke = root.AddComponent<XRPokeFilter>();
            poke.pokeInteractable = xr;
            poke.pokeCollider = col;
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.Z });

            string name = DemoStages.Ascii(text);
            var faceTransform = face.transform;
            xr.hoverEntered.AddListener(_ =>
            {
                if (!face) return;
                face.sharedMaterial = Mat(ButtonHover);
                faceTransform.localScale = new Vector3(1.03f, 1.06f, 1f);
                label.color = Color.white;
                Debug.Log($"[DemoBed] hover: {name}", this);
            });
            xr.hoverExited.AddListener(_ =>
            {
                if (!face) return;
                face.sharedMaterial = idle;
                faceTransform.localScale = Vector3.one;
                label.color = dim ? CreamFaint : Cream;
            });
            if (dim) return;
            xr.selectEntered.AddListener(_ => Press(name, action, face));
            xr.activated.AddListener(_ => Press(name, action, face));
            xr.selectExited.AddListener(_ => { if (face && isActiveAndEnabled) StartCoroutine(Unflash(face, idle, xr)); });
        }

        IEnumerator Unflash(Renderer face, Material idle, XRSimpleInteractable xr)
        {
            float until = Time.unscaledTime + FlashSeconds;
            while (Time.unscaledTime < until) yield return null;
            if (face) face.sharedMaterial = xr && xr.isHovered ? Mat(ButtonHover) : idle;
        }

        // ------------------------------------------------------------------ rounded shapes

        Renderer Shape(string name, float w, float h, float radius, Color color, Vector3 local, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<MeshFilter>().sharedMesh = RoundedRect(w, h, radius);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        readonly Dictionary<Vector3, Mesh> meshCache = new Dictionary<Vector3, Mesh>();

        /// <summary>Flat rounded rectangle in the XY plane, facing -Z (towards the head), as a triangle fan.</summary>
        Mesh RoundedRect(float w, float h, float radius)
        {
            var key = new Vector3(w, h, radius);
            if (meshCache.TryGetValue(key, out var cached) && cached) return cached;
            const int seg = 8;
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(w, h) * 0.5f);
            var verts = new List<Vector3> { Vector3.zero };
            var centers = new[]
            {
                new Vector2(w / 2f - radius, h / 2f - radius), new Vector2(-w / 2f + radius, h / 2f - radius),
                new Vector2(-w / 2f + radius, -h / 2f + radius), new Vector2(w / 2f - radius, -h / 2f + radius)
            };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (c * 90f + i * 90f / seg) * Mathf.Deg2Rad;   // counter-clockwise
                    verts.Add(new Vector3(centers[c].x + Mathf.Cos(a) * radius, centers[c].y + Mathf.Sin(a) * radius, 0f));
                }
            int ring = verts.Count - 1;
            var tris = new List<int>();
            for (int i = 0; i < ring; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % ring;
                tris.Add(0); tris.Add(b); tris.Add(a);   // clockwise seen from -Z
            }
            var mesh = new Mesh { name = "DemoBed Rounded" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            meshCache[key] = mesh;
            return mesh;
        }

        Material Mat(Color color)
        {
            if (materials.TryGetValue(color, out var m) && m) return m;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            m = new Material(shader) { name = "DemoBed", color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // visible from both sides
            materials[color] = m;
            return m;
        }
    }
}
