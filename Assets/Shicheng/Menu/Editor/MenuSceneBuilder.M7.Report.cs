using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FarmSide.Finale;
using KuriSubtitle;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Menu
{
    static partial class MenuSceneBuilder
    {
        const int DrawCallBudget = 150;
        const int TriangleBudget = 150000;

        [MenuItem("FarmSide/Tools/Validation/Menu Scene (M7)", false, 1022)]
        static void ValidateM7Menu()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            var root = scene.isLoaded ? FindMenuControllerRoot(scene) : null;
            var config = AssetDatabase.LoadAssetAtPath<MenuConfig>(ConfigPath);
            if (root == null || config == null)
            {
                Debug.LogWarning("[Menu M7] Open Shicheng_Menu (FarmSide > Open Menu Scenes) before validating.");
                return;
            }
            ReportM7(root, config);
        }

        // Logs reference integrity, the button command table and a Home-page render budget estimate.
        static void ReportM7(GameObject root, MenuConfig config)
        {
            var issues = new List<string>();
            var controller = root.GetComponent<MenuController>();
            CheckReferences(controller, issues, "startStatus");
            CheckReferences(root.GetComponent<MenuRig>(), issues);
            CheckReferences(root.GetComponent<VrEyeTransition>(), issues);
            var fader = root.GetComponent<ScreenFader>();
            if (fader == null || fader.fadeMaterial == null) issues.Add("Menu_root needs a ScreenFader with its eye fade material.");
            foreach (var item in root.GetComponentsInChildren<MenuKuriPresenter>(true)) CheckReferences(item, issues, "blink", "shiftClip");
            foreach (var item in root.GetComponentsInChildren<MenuAudioSettings>(true)) CheckReferences(item, issues);
            foreach (var item in root.GetComponentsInChildren<CreditsPlayer>(true)) CheckReferences(item, issues);
            foreach (var item in root.GetComponentsInChildren<MenuStandAdapter>(true)) CheckReferences(item, issues);
            foreach (var item in root.GetComponentsInChildren<MenuButton>(true)) CheckReferences(item, issues, "hoverHighlight", "pressSource", "pressClip");
            foreach (var item in root.GetComponentsInChildren<NpcLinePlayer>(true))
                if (item.subtitles == null || item.subtitlesAlt == null || item.speech == null)
                    issues.Add($"{Path(item.transform)}: NpcLinePlayer needs both subtitle players and its SpeechPlayer.");
            if (root.GetComponentInChildren<MenuLocalSky>(true) == null) issues.Add("MenuLocalSky is missing under Menu_root.");
            foreach (var item in root.GetComponentsInChildren<MenuLocalSky>(true)) CheckReferences(item, issues);
            foreach (var item in root.GetComponentsInChildren<MenuAtmosphere>(true)) CheckReferences(item, issues);
            foreach (var item in root.GetComponentsInChildren<MenuGrassField>(true)) CheckReferences(item, issues);
            if (root.GetComponentInChildren<MenuAtmosphere>(true) == null) issues.Add("Environment has no MenuAtmosphere (run the M7 build).");
            foreach (var legacy in new[] { "Low Wooden Fence", "Meadow Border", "Distant Tree Silhouettes" })
                if (root.transform.Find("Environment/Courtyard/" + legacy) != null)
                    issues.Add($"Legacy courtyard '{legacy}' is still present (kept because it was customised).");
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
                if (source.outputAudioMixerGroup == null && source.GetComponentInParent<MenuAtmosphere>(true) != null)
                    issues.Add($"{Path(source.transform)} is not routed to HouseMixer.");
            var courtyard = root.transform.Find("Environment/Courtyard");
            if (courtyard == null || courtyard.GetComponent<BoxCollider>() == null)
                issues.Add("Environment/Courtyard with its BoxCollider is required by the Ending A free-roam boundary.");

            var report = new StringBuilder("[Menu M7] Validation\n");
            report.AppendLine(issues.Count == 0 ? "References: complete." : $"References: {issues.Count} issue(s).");
            ButtonTable(root, controller, report, issues);
            Budget(root, report, issues);
            SubtitleClearance(root, config, report, issues);
            LandmarkVisibility(root, config, report, issues);
            FarmLifeReach(root, config, report, issues);
            RevealedTitleLayout(root, config, report, issues);
            KuriNight(root, config, report, issues);
            foreach (var props in root.GetComponentsInChildren<MenuRevealedProps>(true))
            {
                foreach (var item in props.Targets)
                    if (item.activeSelf)
                        issues.Add($"{Path(item.transform)} is saved in its Revealed state. Use MenuController > Preview Revealed Props/Initial before saving.");
                if (!props.ShowsInitialLayout)
                    issues.Add("The titles are saved in their Revealed layout. Use MenuController > Preview Revealed Props/Initial before saving.");
            }

            foreach (var issue in issues) Debug.LogWarning("[Menu M7] " + issue, root);
            Debug.Log(report.ToString(), root);
        }

        static void CheckReferences(Component component, List<string> issues, params string[] optional)
        {
            if (component == null) return;
            var property = new SerializedObject(component).GetIterator();
            bool enter = true;
            while (property.NextVisible(enter))
            {
                enter = property.propertyType == SerializedPropertyType.Generic || property.isArray;
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.name == "m_Script") continue;
                string field = property.propertyPath.Split('.')[0];
                if (optional.Contains(field) || property.objectReferenceValue != null) continue;
                issues.Add($"{Path(component.transform)}: {component.GetType().Name}.{property.propertyPath} is empty.");
            }
        }

        static string Path(Transform item) => item.parent == null ? item.name : Path(item.parent) + "/" + item.name;

        static void ButtonTable(GameObject root, MenuController controller, StringBuilder report, List<string> issues)
        {
            var references = new SerializedObject(controller);
            var pages = new[] { "home", "settings", "credits" }
                .Select(name => references.FindProperty(name).objectReferenceValue as GameObject).ToArray();
            var buttons = root.GetComponentsInChildren<MenuButton>(true);
            report.AppendLine("Buttons:");
            report.AppendLine("  Command            | Label      | Page     | Saved active | Collider (m)        | Poke");
            foreach (var button in buttons.OrderBy(item => item.ButtonCommand))
            {
                var label = new SerializedObject(button).FindProperty("label").objectReferenceValue as TMP_Text;
                int page = Array.FindIndex(pages, item => item != null && button.transform.IsChildOf(item.transform));
                var collider = button.GetComponent<BoxCollider>();
                var interactable = button.GetComponent<XRSimpleInteractable>();
                var poke = button.GetComponent<XRPokeFilter>();
                bool pokeReady = poke != null && poke.pokeCollider == collider && (object)poke.pokeInteractable == interactable;
                bool rayReady = interactable != null && interactable.colliders.Contains(collider);
                report.AppendLine($"  {button.ButtonCommand,-18} | {(label != null ? label.text : "-"),-10} | " +
                    $"{(page >= 0 ? new[] { "Home", "Settings", "Credits" }[page] : "-"),-8} | {button.gameObject.activeSelf,-12} | " +
                    $"{(collider != null ? collider.size.ToString("F3") : "missing"),-19} | {(pokeReady ? "yes" : "NO")}");
                if (!pokeReady) issues.Add($"{Path(button.transform)}: XRPokeFilter is not wired to its collider and interactable.");
                if (!rayReady) issues.Add($"{Path(button.transform)}: XRSimpleInteractable does not list its collider (ray hover).");
            }

            foreach (MenuButton.Command command in Enum.GetValues(typeof(MenuButton.Command)))
            {
                int count = buttons.Count(item => item.ButtonCommand == command);
                if (count != 1) issues.Add($"Command {command} appears {count} time(s); expected exactly one MenuButton.");
            }
            var home = pages[0];
            foreach (var command in new[] { MenuButton.Command.Start, MenuButton.Command.Settings, MenuButton.Command.Credits,
                MenuButton.Command.Quit, MenuButton.Command.FarmLife })
            {
                var button = buttons.FirstOrDefault(item => item.ButtonCommand == command);
                if (button != null && home != null && !button.transform.IsChildOf(home.transform))
                    issues.Add($"{command} must stay under the Home page so page changes disable it.");
            }
        }

        static void Budget(GameObject root, StringBuilder report, List<string> issues)
        {
            var kuri = root.GetComponentInChildren<MenuKuriPresenter>(true);
            int draws = 0, shadows = 0, triangles = 0, kuriDraws = 0, kuriShadows = 0, kuriTriangles = 0;
            var groups = new SortedDictionary<string, (int draws, int triangles)>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                bool isKuri = kuri != null && renderer.transform.IsChildOf(kuri.transform);
                int calls = 1, tris = 0;
                if (renderer is ParticleSystemRenderer) tris = 0;
                else
                {
                    var mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                        : renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    if (mesh != null)
                    {
                        calls = Mathf.Max(1, Mathf.Min(mesh.subMeshCount, renderer.sharedMaterials.Length));
                        for (int i = 0; i < mesh.subMeshCount; i++)
                            if (mesh.GetTopology(i) == MeshTopology.Triangles) tris += (int)(mesh.GetIndexCount(i) / 3);
                    }
                }
                bool casts = renderer.shadowCastingMode != ShadowCastingMode.Off && !(renderer is ParticleSystemRenderer);
                // MenuKuriLook forces Kuri's shadows on at runtime.
                if (isKuri && renderer is SkinnedMeshRenderer or MeshRenderer) casts = true;
                draws += calls;
                triangles += tris;
                if (casts) shadows += calls;
                if (isKuri)
                {
                    kuriDraws += calls;
                    kuriTriangles += tris;
                    if (casts) kuriShadows += calls;
                }
                string group = GroupName(root.transform, renderer.transform);
                groups.TryGetValue(group, out var total);
                groups[group] = (total.draws + calls, total.triangles + tris);
            }

            // Instanced grass has no Renderer; count its worst case (every sector in view).
            foreach (var field in root.GetComponentsInChildren<MenuGrassField>(false))
            {
                var (grassDraws, grassTriangles, clumps, flowers) = field.Estimate();
                draws += grassDraws;
                triangles += grassTriangles;
                groups[$"{GroupName(root.transform, field.transform)} ({clumps} clumps, {flowers} flowers)"] = (grassDraws, grassTriangles);
            }

            // Main's skybox, plus Kuri's subtitle canvas while she speaks.
            const int sky = 1, subtitle = 2;
            int estimate = draws + shadows + sky + subtitle;
            report.AppendLine("Render budget (Initial Home page, edit-mode estimate):");
            foreach (var group in groups)
                report.AppendLine($"  {group.Key,-28} {group.Value.draws,4} draws {group.Value.triangles,8:N0} tris");
            report.AppendLine($"  Kuri (forward / shadow)      {kuriDraws,4} + {kuriShadows} draws {kuriTriangles,8:N0} tris (MToon outline off in Menu)");
            report.AppendLine($"  Forward {draws} + shadow casters {shadows} + sky {sky} + subtitles {subtitle} = ~{estimate} draw calls " +
                $"(budget {DrawCallBudget}); {triangles:N0} triangles (budget {TriangleBudget:N0}).");
            report.AppendLine("  Settings adds ~10 UI batches while Home is hidden; Revealed adds the Farm Life plank (+2).");
            report.AppendLine("  Worst case: every grass sector in view and both particle systems counted. Static batching merges");
            report.AppendLine("  the tree, windmill tower and manor (one shared material) in the build, so the real count is lower.");
            if (estimate > DrawCallBudget) issues.Add($"Estimated draw calls {estimate} exceed {DrawCallBudget}.");
            if (triangles > TriangleBudget) issues.Add($"Triangles {triangles:N0} exceed {TriangleBudget:N0}.");
        }

        static string GroupName(Transform root, Transform item)
        {
            var path = new List<string>();
            for (var node = item; node != null && node != root; node = node.parent) path.Insert(0, node.name);
            return path.Count == 0 ? root.name : path.Count == 1 ? path[0] : path[0] + "/" + path[1];
        }

        // The valley manor (and windmill) must read as a silhouette from the spawn with a small head turn,
        // clear of the signboard, posts, awning and Kuri, standing and seated.
        static void LandmarkVisibility(GameObject root, MenuConfig config, StringBuilder report, List<string> issues)
        {
            var stand = root.GetComponentInChildren<MenuStandAdapter>(true);
            var kuri = root.GetComponentInChildren<MenuKuriPresenter>(true);
            var tree = root.transform.Find("Environment/Lone Tree");
            if (stand == null) return;
            var design = MenuStandAdapter.Compute(config.fitDesignEyeHeight, config.StandFit);
            var shape = config.MeadowShape;
            report.AppendLine("Landmarks from the spawn (azimuth 0 = straight ahead):");

            foreach (var (name, path) in new[] { ("Manor", "Environment/Valley Manor"), ("Windmill", "Environment/Windmill") })
            {
                var landmark = root.transform.Find(path);
                if (landmark == null) continue;
                var renderers = landmark.GetComponentsInChildren<Renderer>(true).Where(item => item.name != "Window Glow").ToArray();
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var item in renderers) bounds.Encapsulate(item.bounds);

                foreach (var (label, eyeHeight) in new[] { ("standing", config.fitDesignEyeHeight), ("seated", 1.20f) })
                {
                    var layout = MenuStandAdapter.Compute(eyeHeight, config.StandFit);
                    float signShift = layout.sign - design.sign, counterShift = layout.counter - design.counter;
                    var eye = root.transform.TransformPoint(new Vector3(0f, eyeHeight, 0f));
                    float minAz = float.MaxValue, maxAz = float.MinValue, minEl = float.MaxValue, maxEl = float.MinValue;
                    var corners = Corners(bounds);
                    foreach (var corner in corners)
                    {
                        var local = root.transform.InverseTransformDirection(corner - eye);
                        float az = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                        float el = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
                        minAz = Mathf.Min(minAz, az); maxAz = Mathf.Max(maxAz, az);
                        minEl = Mathf.Min(minEl, el); maxEl = Mathf.Max(maxEl, el);
                    }

                    // Sample the silhouette and test each sight line against the stand, Kuri, the tree trunk and the ground.
                    int clear = 0, total = 0;
                    for (int ix = 0; ix <= 4; ix++)
                        for (int iy = 0; iy <= 4; iy++)
                        {
                            var target = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, ix / 4f),
                                Mathf.Lerp(bounds.min.y, bounds.max.y, 0.15f + 0.85f * iy / 4f), bounds.center.z);
                            target = bounds.center + Vector3.ProjectOnPlane(target - bounds.center, (bounds.center - eye).normalized);
                            total++;
                            if (!Blocked(root, stand.transform, kuri, tree, eye, target, signShift, counterShift, shape, null)) clear++;
                        }
                    float centre = (minAz + maxAz) * 0.5f;
                    float visible = clear / (float)total;
                    report.AppendLine($"  {name,-8} {label,-8} azimuth {centre,6:F1} deg, size {maxAz - minAz:F1} x {maxEl - minEl:F1} deg " +
                        $"(elevation {minEl:F1}..{maxEl:F1}), {visible:P0} of the silhouette unobstructed");
                    if (Mathf.Abs(centre) > 60f) issues.Add($"{name} sits {centre:F0} degrees off the spawn view; keep it within +-60.");
                    if (maxAz - minAz < 2f) issues.Add($"{name} is only {maxAz - minAz:F1} degrees wide; it may not read as a building on Quest.");
                    if (visible < 0.8f) issues.Add($"{name} is {1f - visible:P0} hidden when {label}. Move it in MenuConfig.");
                }
            }
        }

        static Vector3[] Corners(Bounds b) => new[]
        {
            new Vector3(b.min.x, b.min.y, b.min.z), new Vector3(b.max.x, b.min.y, b.min.z), new Vector3(b.min.x, b.max.y, b.min.z),
            new Vector3(b.max.x, b.max.y, b.min.z), new Vector3(b.min.x, b.min.y, b.max.z), new Vector3(b.max.x, b.min.y, b.max.z),
            new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.max.y, b.max.z),
        };

        static bool Blocked(GameObject root, Transform stand, MenuKuriPresenter kuri, Transform tree, Vector3 eye, Vector3 target,
            float signShift, float counterShift, MenuMeadowShape.Shape shape, Func<Transform, bool> ignore)
        {
            var ray = new Ray(eye, (target - eye).normalized);
            float distance = Vector3.Distance(eye, target);
            var occluders = stand.GetComponentsInChildren<Renderer>(true).AsEnumerable();
            if (kuri != null) occluders = occluders.Concat(kuri.GetComponentsInChildren<Renderer>(true));
            foreach (var item in occluders)
            {
                if (!item.enabled || !item.gameObject.activeInHierarchy) continue;
                if (ignore != null && ignore(item.transform)) continue;
                var box = item.bounds;
                // Approximate the seated layout: sign followers and counter followers move with the height fit.
                if (UnderAny(item.transform, "Signboard", "Awning", "Sign Face")) box.center += Vector3.up * signShift;
                else if (UnderAny(item.transform, "Counter", "Crate Signs")) box.center += Vector3.up * counterShift;
                if (box.IntersectRay(ray, out float hit) && hit < distance) return true;
            }
            if (tree != null)
            {
                // Trunk only: the canopy is well above any sight line to the valley.
                var trunk = new Vector2(tree.position.x, tree.position.z);
                var from = new Vector2(eye.x, eye.z);
                var to = new Vector2(target.x, target.z);
                var along = to - from;
                float t = Mathf.Clamp01(Vector2.Dot(trunk - from, along) / along.sqrMagnitude);
                float y = Mathf.Lerp(eye.y, target.y, t);
                if (Vector2.Distance(from + along * t, trunk) < 0.3f && y < tree.position.y + 2.6f) return true;
            }
            var local = root.transform.InverseTransformPoint(eye);
            var end = root.transform.InverseTransformPoint(target);
            for (int s = 1; s < 120; s++)
            {
                var p = Vector3.Lerp(local, end, s / 120f);
                if (MenuMeadowShape.Height(p, shape) > p.y + 0.05f) return true;
            }
            return false;
        }

        static bool UnderAny(Transform item, params string[] names)
        {
            for (var node = item; node != null; node = node.parent)
                if (names.Contains(node.name)) return true;
            return false;
        }

        // The Farm Life plank must be within reach of the spawn and must not overlap a crate sign.
        static void FarmLifeReach(GameObject root, MenuConfig config, StringBuilder report, List<string> issues)
        {
            var stand = root.GetComponentInChildren<MenuStandAdapter>(true);
            var buttons = root.GetComponentsInChildren<MenuButton>(true);
            var farmLife = buttons.FirstOrDefault(item => item.ButtonCommand == MenuButton.Command.FarmLife);
            if (stand == null || farmLife == null) return;

            (float from, float to, float reach) Span(MenuButton button)
            {
                var box = button.GetComponent<BoxCollider>();
                if (box == null) return (0f, 0f, float.MaxValue);
                float from = float.MaxValue, to = float.MinValue;
                foreach (float x in new[] { -0.5f, 0.5f })
                    foreach (float y in new[] { -0.5f, 0.5f })
                    {
                        var corner = box.center + Vector3.Scale(new Vector3(x, y, -0.5f), box.size);
                        var local = stand.transform.InverseTransformPoint(button.transform.TransformPoint(corner));
                        float azimuth = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                        from = Mathf.Min(from, azimuth);
                        to = Mathf.Max(to, azimuth);
                    }
                var face = stand.transform.InverseTransformPoint(button.transform.TransformPoint(box.center + Vector3.back * box.size.z * 0.5f));
                return (from, to, new Vector2(face.x, face.z).magnitude);
            }

            var plank = Span(farmLife);
            float gap = float.MaxValue;
            foreach (var crate in buttons.Where(item => item.ButtonCommand is MenuButton.Command.Start or MenuButton.Command.Settings
                or MenuButton.Command.Credits or MenuButton.Command.Quit))
            {
                var other = Span(crate);
                gap = Mathf.Min(gap, plank.to < other.from ? other.from - plank.to : plank.from > other.to ? plank.from - other.to : -1f);
            }
            report.AppendLine($"Farm Life plank: {plank.reach:F2} m from the spawn (max 0.55), azimuth {plank.from:F1}..{plank.to:F1} deg, " +
                $"{gap:F1} deg clear of the nearest crate sign; counter ends at -{config.counterHalfAngle:F0} deg.");
            if (plank.reach > 0.555f) issues.Add($"The Farm Life plank is {plank.reach:F2} m away; keep it within 0.55 m of the spawn.");
            if (gap < 0.5f) issues.Add("The Farm Life plank overlaps a crate sign; poke and ray targets would be ambiguous.");
            if (-plank.from > config.counterHalfAngle + 1f) issues.Add("The Farm Life plank hangs past the end of the counter.");
        }

        // Revealed: wiped title row, FarmSide one row below, tribute one row below that. Rows must not overlap
        // each other, the doodles or the status line, must clear the board edge, and must not be hidden behind
        // the counter goods or crate signs, standing or seated.
        static void RevealedTitleLayout(GameObject root, MenuConfig config, StringBuilder report, List<string> issues)
        {
            var props = root.GetComponentInChildren<MenuRevealedProps>(true);
            var stand = root.GetComponentInChildren<MenuStandAdapter>(true);
            var controller = root.GetComponent<MenuController>();
            var title = controller != null ? new SerializedObject(controller).FindProperty("title").objectReferenceValue as TMP_Text : null;
            if (props == null || stand == null || title == null || !props.InitialTitle.IsSet) return;
            var font = title.font;
            var face = title.transform.parent;

            var rows = new (string name, Rect rect)[]
            {
                ("erased Sunshine Farm", Row(font, config.initialTitle, props.InitialTitle)),
                ("FarmSide", Row(props.RevealedTitle.font != null ? props.RevealedTitle.font : font, config.revealedTitle, props.RevealedTitle)),
                ("A Tribute to MiSide", Row(props.RevealedSubtitle.font != null ? props.RevealedSubtitle.font : font, config.revealedSubtitle, props.RevealedSubtitle)),
            };
            float innerBottom = -(config.signboardSize.y * 0.5f - config.signboardFrame);
            report.AppendLine("Revealed title rows (signboard space, m):");
            foreach (var (name, rect) in rows)
                report.AppendLine($"  {name,-22} y {rect.yMin:F3}..{rect.yMax:F3}, width {rect.width:F2}");
            report.AppendLine($"  FarmSide size {props.RevealedTitle.size:F2} = {props.RevealedTitle.size / props.InitialTitle.size:F2} x the initial title; " +
                $"lowest row {rows[2].rect.yMin - innerBottom:F2} m above the board edge.");

            for (int a = 0; a < rows.Length; a++)
                for (int b = a + 1; b < rows.Length; b++)
                    if (rows[a].rect.Overlaps(rows[b].rect)) issues.Add($"Revealed rows '{rows[a].name}' and '{rows[b].name}' overlap.");
            var obstacles = HomeDoodles.Select(item => (item.doodle.ToString(), new Rect(item.centre - Vector2.one * item.size * 0.5f, Vector2.one * item.size)))
                .Append(("flower", new Rect(0.38f, 0.055f, 0.07f, 0.07f)))
                .Append(("Start Status", new Rect(HomeStatusPosition.x - 0.3f, HomeStatusPosition.y - 0.02f, 0.6f, 0.04f)));
            foreach (var (row, rect) in rows.Skip(1))
                foreach (var (name, other) in obstacles)
                    if (rect.Overlaps(other)) issues.Add($"Revealed row '{row}' overlaps {name}.");
            if (rows[2].rect.yMin - innerBottom < 0.05f) issues.Add("The Revealed tribute line is too close to the bottom of the signboard.");
            if (props.RevealedTitle.size < props.InitialTitle.size * 1.3f - 1e-3f) issues.Add("FarmSide is smaller than 1.3 x the initial title.");

            var design = MenuStandAdapter.Compute(config.fitDesignEyeHeight, config.StandFit);
            foreach (var (label, eyeHeight) in new[] { ("standing", config.fitDesignEyeHeight), ("seated", 1.20f) })
            {
                var layout = MenuStandAdapter.Compute(eyeHeight, config.StandFit);
                float signShift = layout.sign - design.sign;
                var eye = root.transform.TransformPoint(new Vector3(0f, eyeHeight, 0f));
                int hidden = 0, total = 0;
                foreach (var (_, rect) in rows)
                    foreach (float x in new[] { rect.xMin, rect.center.x, rect.xMax })
                    {
                        total++;
                        var target = face.TransformPoint(new Vector3(x, rect.yMin, 0f)) + Vector3.up * signShift;
                        if (Blocked(root, stand.transform, null, null, eye, target, signShift, layout.counter - design.counter,
                            config.MeadowShape, item => UnderAny(item, "Signboard", "Sign Face", "Awning", "Sign Posts")))
                            hidden++;
                    }
                report.AppendLine($"  {label}: {total - hidden}/{total} row sample points in clear view.");
                if (hidden > 0) issues.Add($"Part of the Revealed title rows is hidden behind the counter when {label}.");
            }

            // Width and height from the font's glyph metrics (TextMeshPro: 0.1 world units per point at scale 1).
            static Rect Row(TMP_FontAsset font, string text, MenuRevealedProps.TextLayout layout)
            {
                float scale = layout.size / font.faceInfo.pointSize * font.faceInfo.scale * 0.1f;
                float width = 0f;
                foreach (char c in text)
                    if (font.characterLookupTable.TryGetValue(c, out var character) && character.glyph != null)
                        width += character.glyph.metrics.horizontalAdvance * character.glyph.scale * scale;
                float height = (font.faceInfo.ascentLine - font.faceInfo.descentLine) * scale;
                // Auto-size shrinks a line that is wider than its box.
                float fit = width > layout.box.x ? layout.box.x / width : 1f;
                width *= fit;
                height *= fit;
                return new Rect(layout.position.x - width * 0.5f, layout.position.y - height * 0.5f, width, height);
            }
        }

        // Rough face-brightness estimate under the menu's night lighting, with and without Kuri's night fill.
        static void KuriNight(GameObject root, MenuConfig config, StringBuilder report, List<string> issues)
        {
            const float minimum = 0.40f;
            var kuri = root.GetComponentInChildren<MenuKuriPresenter>(true);
            if (kuri == null) return;
            var look = kuri.GetComponent<MenuKuriLook>();
            var sky = UnityEngine.Object.FindAnyObjectByType<SkyController>();
            float moonPeak = 0.3f, sunPeak = 1.2f;
            var moonColour = new Color(0.62f, 0.71f, 1f);
            var sunColour = new Color(1f, 0.96f, 0.84f);
            if (sky != null)
            {
                sky.EnsureDefaults();
                moonPeak = sky.moonIntensity.keys.Max(key => key.value);
                sunPeak = sky.sunIntensity.keys.Max(key => key.value);
                moonColour = sky.moonColor;
                sunColour = sky.sunColor.Evaluate(0.5f);
            }
            // Skin: the face material's lit colour times a typical texture mean (0.8 sRGB).
            var face = kuri.GetComponentsInChildren<Renderer>(true).SelectMany(item => item.sharedMaterials)
                .FirstOrDefault(material => material != null && material.HasProperty("_Color") &&
                    (material.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0 || material.name.IndexOf("skin", StringComparison.OrdinalIgnoreCase) >= 0));
            var albedo = (face != null ? face.GetColor("_Color") : Color.white).linear * Mathf.GammaToLinearSpace(0.8f);
            const float facing = 0.6f; // average N.L towards a high moon / sun
            var dayAmbient = new Color(0.67f, 0.65f, 0.60f).linear;
            var nightAmbient = config.nightAmbient.linear;
            var fill = look != null ? config.kuriNightFill.linear : Color.black;

            float Brightness(Color light) => (albedo * light).grayscale > 0f
                ? Mathf.LinearToGammaSpace(Mathf.Clamp01(0.2126f * albedo.r * light.r + 0.7152f * albedo.g * light.g + 0.0722f * albedo.b * light.b))
                : 0f;
            float day = Brightness(sunColour.linear * sunPeak * facing + dayAmbient);
            float nightBare = Brightness(moonColour.linear * moonPeak * facing + nightAmbient);
            float nightFilled = Brightness(moonColour.linear * moonPeak * facing + nightAmbient + fill);
            report.AppendLine("Kuri at night (estimated face brightness, sRGB 0..1):");
            report.AppendLine($"  day {day:F2}; night without fill {nightBare:F2}; night with fill {nightFilled:F2} (target >= {minimum:F2}).");
            report.AppendLine($"  Material: {(face != null ? face.name : "no face material found, white assumed")}. Fill applies only to the menu Kuri's renderers.");
            if (look == null) issues.Add("Kuri has no MenuKuriLook; the night fill is unavailable.");
            else if (nightFilled < minimum) issues.Add($"Kuri may read too dark at night ({nightFilled:F2}). Raise MenuConfig.kuriNightFill.");
        }

        // Kuri's FollowAround subtitles must sit above the counter and below the awning, standing and seated.
        static void SubtitleClearance(GameObject root, MenuConfig config, StringBuilder report, List<string> issues)
        {
            var kuri = root.GetComponentInChildren<MenuKuriPresenter>(true);
            var anchor = kuri != null ? kuri.GetComponentInChildren<NpcSubtitleAnchor>(true) : null;
            var stand = root.GetComponentInChildren<MenuStandAdapter>(true);
            var board = stand != null ? stand.transform.Find("Signboard") : null;
            if (anchor == null || stand == null || board == null) return;

            var local = stand.transform.InverseTransformPoint(kuri.transform.position);
            var flat = new Vector2(local.x, local.z);
            var toward = flat.magnitude > anchor.radius ? flat * (1f - anchor.radius / flat.magnitude) : Vector2.zero;
            float bottom = local.y + anchor.height;
            const float lines = 0.12f;

            var design = MenuStandAdapter.Compute(config.fitDesignEyeHeight, config.StandFit);
            float postTop = board.localPosition.y + config.signboardSize.y * 0.5f + 0.10f;
            float frontZ = 0.42f, backZ = board.localPosition.z + 0.08f;
            float Underside(float eye)
            {
                float shift = MenuStandAdapter.Compute(eye, config.StandFit).sign - design.sign;
                float y = Mathf.Lerp(postTop - 0.16f, postTop + 0.02f, Mathf.InverseLerp(frontZ, backZ, toward.y));
                // The scalloped valance only hangs along the front edge.
                return y + shift - (toward.y < frontZ + 0.08f ? 0.09f : 0f);
            }
            report.AppendLine("Subtitles vs awning:");
            foreach (var (label, eye) in new[] { ("standing", config.fitDesignEyeHeight), ("seated", 1.20f) })
            {
                float counter = MenuStandAdapter.Compute(eye, config.StandFit).counter;
                float gap = Underside(eye) - (bottom + lines);
                report.AppendLine($"  {label,-8} eye {eye:F2} m: text {bottom:F2}-{bottom + lines:F2} m, counter {counter:F2} m, " +
                    $"awning above {Underside(eye):F2} m, clearance {gap:F2} m");
                if (gap < 0.05f) issues.Add($"Kuri's subtitles may touch the awning when {label} (clearance {gap:F2} m).");
                if (bottom < counter + 0.05f) issues.Add($"Kuri's subtitles start below the counter top when {label}.");
            }
        }
    }
}
