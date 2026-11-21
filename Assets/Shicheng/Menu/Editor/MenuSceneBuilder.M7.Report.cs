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
            var courtyard = root.transform.Find("Environment/Courtyard");
            if (courtyard == null || courtyard.GetComponent<BoxCollider>() == null)
                issues.Add("Environment/Courtyard with its BoxCollider is required by the Ending A free-roam boundary.");

            var report = new StringBuilder("[Menu M7] Validation\n");
            report.AppendLine(issues.Count == 0 ? "References: complete." : $"References: {issues.Count} issue(s).");
            ButtonTable(root, controller, report, issues);
            Budget(root, report, issues);
            SubtitleClearance(root, config, report, issues);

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

            // Main's skybox, plus Kuri's subtitle canvas while she speaks.
            const int sky = 1, subtitle = 2;
            int estimate = draws + shadows + sky + subtitle;
            report.AppendLine("Render budget (Initial Home page, edit-mode estimate):");
            foreach (var group in groups)
                report.AppendLine($"  {group.Key,-28} {group.Value.draws,4} draws {group.Value.triangles,8:N0} tris");
            report.AppendLine($"  Kuri (forward / shadow)      {kuriDraws,4} + {kuriShadows} draws {kuriTriangles,8:N0} tris (MToon outline off in Menu)");
            report.AppendLine($"  Forward {draws} + shadow casters {shadows} + sky {sky} + subtitles {subtitle} = ~{estimate} draw calls " +
                $"(budget {DrawCallBudget}); {triangles:N0} triangles (budget {TriangleBudget:N0}).");
            report.AppendLine("  Settings adds ~10 UI batches while Home is hidden; Revealed adds the Farm Life crate (+3).");
            if (estimate > DrawCallBudget) issues.Add($"Estimated draw calls {estimate} exceed {DrawCallBudget}.");
            if (triangles > TriangleBudget) issues.Add($"Triangles {triangles:N0} exceed {TriangleBudget:N0}.");
        }

        static string GroupName(Transform root, Transform item)
        {
            var path = new List<string>();
            for (var node = item; node != null && node != root; node = node.parent) path.Insert(0, node.name);
            return path.Count == 0 ? root.name : path.Count == 1 ? path[0] : path[0] + "/" + path[1];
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
