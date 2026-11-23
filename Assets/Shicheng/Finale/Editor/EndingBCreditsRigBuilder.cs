using System.Collections.Generic;
using FarmSide.Menu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarmSide.Finale
{
    /// <summary>
    /// Session E: FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig. Idempotent and fill-only:
    ///   - overlay materials in Finale/Materials (EndingB_Title / _Erased / _Body / _Closing / _Dust) are created only when missing
    ///     (copies of the session M Fredoka materials and the menu chalk font, switched to TextMeshPro/Distance Field Overlay =
    ///     ZTest Always, queues 4994-4998 so they draw over the ScreenFader cover while it sits at 4990);
    ///   - Finale/Prefabs/EndingB_CreditsRig.prefab is created only when missing (an existing prefab is never rebuilt; delete it
    ///     to regenerate);
    ///   - FinaleConfig.endingBCreditsRig is assigned only when empty (Undo).
    /// Needs FarmSide/Tools/Build/Menu/Build Fredoka Title Font first (the Fredoka SDF assets of session M). Touches no scene.
    /// </summary>
    static class EndingBCreditsRigBuilder
    {
        const string Command = "FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig";
        const string FinaleConfigPath = "Assets/Shicheng/Finale/Data/FinaleConfig.asset";
        const string MenuConfigPath = "Assets/Shicheng/Menu/MenuConfig.asset";
        const string CreditsPath = "Assets/Shicheng/Menu/CreditsConfig.asset";
        const string MaterialFolder = "Assets/Shicheng/Finale/Materials";
        const string PrefabFolder = "Assets/Shicheng/Finale/Prefabs";
        const string PrefabPath = PrefabFolder + "/EndingB_CreditsRig.prefab";
        const string OverlayShader = "TextMeshPro/Distance Field Overlay";
        const string DustShader = "FarmSide/Finale/Overlay Dust";
        const int SortingOrder = 100;

        [MenuItem(Command, false, 1021)]
        static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Setup Ending B Credits Rig", "Exit Play Mode first.", "OK");
                return;
            }
            var finale = AssetDatabase.LoadAssetAtPath<FinaleConfig>(FinaleConfigPath);
            var menu = AssetDatabase.LoadAssetAtPath<MenuConfig>(MenuConfigPath);
            var credits = menu != null && menu.credits != null ? menu.credits : AssetDatabase.LoadAssetAtPath<CreditsConfig>(CreditsPath);
            var titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MenuFredokaTitleTools.TitleFontPath);
            var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MenuFredokaTitleTools.SubtitleFontPath);
            var overlay = Shader.Find(OverlayShader);
            var dustShader = Shader.Find(DustShader);
            var problems = new List<string>();
            if (finale == null) problems.Add(FinaleConfigPath + " is missing.");
            if (credits == null) problems.Add("The shared CreditsConfig (MenuConfig.credits or " + CreditsPath + ") is missing.");
            if (titleFont == null || bodyFont == null) problems.Add("Run FarmSide/Tools/Build/Menu/Build Fredoka Title Font first (" + MenuFredokaTitleTools.FontFolder + ").");
            if (overlay == null) problems.Add("Shader '" + OverlayShader + "' is missing (TextMesh Pro Essential Resources).");
            if (dustShader == null) problems.Add("Shader '" + DustShader + "' is missing (Finale/Shaders/FinaleOverlayDust.shader not imported yet).");
            if (problems.Count > 0)
            {
                Debug.LogError("[Finale] Setup Ending B Credits Rig: " + string.Join(" ", problems));
                EditorUtility.DisplayDialog("Setup Ending B Credits Rig", string.Join("\n\n", problems), "OK");
                return;
            }

            var log = new List<string>();
            var chalkFont = menu != null && menu.chalkFont != null ? menu.chalkFont : null;
            if (chalkFont == null) log.Add("MenuConfig.chalkFont is empty: 'Sunshine Farm' uses Fredoka SemiBold.");

            var titleSource = AssetDatabase.LoadAssetAtPath<Material>(MenuFredokaTitleTools.TitleMaterialPath) ?? titleFont.material;
            var closingSource = AssetDatabase.LoadAssetAtPath<Material>(MenuFredokaTitleTools.SubtitleMaterialPath) ?? bodyFont.material;
            var titleMat = OverlayMaterial("EndingB_Title", titleSource, overlay, EndingBCreditsRig.CardQueue, log);
            var erasedMat = OverlayMaterial("EndingB_Erased", (chalkFont ?? bodyFont).material, overlay, EndingBCreditsRig.CardQueue, log);
            var bodyMat = OverlayMaterial("EndingB_Body", bodyFont.material, overlay, EndingBCreditsRig.BodyQueue, log);
            var closingMat = OverlayMaterial("EndingB_Closing", closingSource, overlay, EndingBCreditsRig.CardQueue, log);
            var dustMat = DustMaterial(dustShader, log);

            var prefab = AssetDatabase.LoadAssetAtPath<EndingBCreditsRig>(PrefabPath);
            if (prefab == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(PrefabPath) != null)
                {
                    EditorUtility.DisplayDialog("Setup Ending B Credits Rig", PrefabPath + " exists but has no EndingBCreditsRig. Move or delete it, then run again.", "OK");
                    return;
                }
                if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Shicheng/Finale", "Prefabs");
                prefab = BuildPrefab(credits, menu, titleFont, chalkFont ?? bodyFont, bodyFont, titleMat, erasedMat, bodyMat, closingMat, dustMat, overlay);
                if (prefab == null) return;
                log.Add("created " + PrefabPath);
            }
            else log.Add(PrefabPath + " already exists (kept; delete it to rebuild).");

            if (finale.endingBCreditsRig == null)
            {
                Undo.RecordObject(finale, "Setup Ending B Credits Rig");
                finale.endingBCreditsRig = prefab;
                EditorUtility.SetDirty(finale);
                AssetDatabase.SaveAssetIfDirty(finale);
                log.Add("FinaleConfig.endingBCreditsRig assigned");
            }
            else log.Add("FinaleConfig.endingBCreditsRig already set (" + AssetDatabase.GetAssetPath(finale.endingBCreditsRig) + ")");
            if (finale.endingBSet == null) log.Add("FinaleConfig.endingBSet is still empty: run FarmSide/Tools/Build/Finale/Setup Ending B Presentation too.");

            Debug.Log("[Finale] Setup Ending B Credits Rig:\n  " + string.Join("\n  ", log), finale);
            Selection.activeObject = prefab;
        }

        static Material OverlayMaterial(string name, Material source, Shader overlay, int queue, List<string> log)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(source) { name = name };
            material.shader = overlay;   // the overlay variant shares TMP_SDF's properties: atlas, outline, underlay, bevel are kept
            material.renderQueue = queue;
            AssetDatabase.CreateAsset(material, path);
            Undo.RegisterCreatedObjectUndo(material, "Setup Ending B Credits Rig");
            log.Add($"created {path} (from {source.name}, queue {queue})");
            return material;
        }

        static Material DustMaterial(Shader shader, List<string> log)
        {
            string path = $"{MaterialFolder}/EndingB_Dust.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(shader) { name = "EndingB_Dust", renderQueue = EndingBCreditsRig.DustQueue };
            material.SetColor("_BaseColor", new Color(1f, 0.74f, 0.86f, 1f));
            material.SetFloat("_Softness", 0.65f);
            AssetDatabase.CreateAsset(material, path);
            Undo.RegisterCreatedObjectUndo(material, "Setup Ending B Credits Rig");
            log.Add($"created {path} (queue {EndingBCreditsRig.DustQueue})");
            return material;
        }

        static EndingBCreditsRig BuildPrefab(CreditsConfig credits, MenuConfig menu, TMP_FontAsset titleFont, TMP_FontAsset erasedFont,
            TMP_FontAsset bodyFont, Material titleMat, Material erasedMat, Material bodyMat, Material closingMat, Material dustMat, Shader overlay)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("EndingB Credits Rig");
                SceneManager.MoveGameObjectToScene(root, scene);
                var rig = root.AddComponent<EndingBCreditsRig>();
                rig.credits = credits;

                var gradientTop = menu != null ? menu.revealedGradientTop : new Color(1f, 0.604f, 0.816f);
                var gradientBottom = menu != null ? menu.revealedGradientBottom : new Color(1f, 0.239f, 0.561f);
                rig.title = Text(root.transform, "Title · FarmSide", titleFont, titleMat, 10f, Color.white, overlay, EndingBCreditsRig.CardQueue);
                rig.title.Text.enableVertexGradient = true;
                rig.title.Text.colorGradient = new VertexGradient(gradientTop, gradientTop, gradientBottom, gradientBottom);
                rig.title.Text.text = credits.revealedTitle;

                var chalk = menu != null ? menu.chalk : new Color(1f, 0.94f, 0.8f);
                chalk.a = 0.85f;
                rig.erased = Text(root.transform, "Title · Sunshine Farm (struck)", erasedFont, erasedMat, 3.2f, chalk, overlay, EndingBCreditsRig.CardQueue);
                rig.erased.Text.text = "<s>" + credits.initialTitle + "</s>";

                rig.body = Text(root.transform, "Scroll", bodyFont, bodyMat, 1.4f, Color.white, overlay, EndingBCreditsRig.BodyQueue);
                rig.body.Text.alignment = TextAlignmentOptions.Top;
                rig.body.Text.textWrappingMode = TextWrappingModes.Normal;
                rig.body.Text.lineSpacing = 8f;

                rig.closing = Text(root.transform, "Closing", bodyFont, closingMat, 2.4f, new Color(1f, 0.93f, 0.96f, 1f), overlay, EndingBCreditsRig.CardQueue);
                rig.closing.Text.text = credits.endingBClosing;

                rig.dust = Dust(root.transform, dustMat);
                rig.heartbeatSource = Audio(root.transform, "Heartbeat");
                rig.ambienceSource = Audio(root.transform, "Ambience");

                var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (saved == null)
                {
                    Debug.LogError("[Finale] Could not save " + PrefabPath);
                    return null;
                }
                Undo.RegisterCreatedObjectUndo(saved, "Setup Ending B Credits Rig");
                return saved.GetComponent<EndingBCreditsRig>();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static CurvedCreditsText Text(Transform parent, string name, TMP_FontAsset font, Material material, float fontSize, Color color,
            Shader overlay, int queue)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshPro>();
            text.font = font;
            text.fontSharedMaterial = material;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = true;
            text.rectTransform.sizeDelta = new Vector2(12f, 2f);
            var r = text.renderer;
            r.sortingOrder = SortingOrder;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var curved = go.AddComponent<CurvedCreditsText>();
            curved.overlayShader = overlay;
            curved.overlayQueue = queue;
            go.SetActive(false);
            return curved;
        }

        static ParticleSystem Dust(Transform parent, Material material)
        {
            var go = new GameObject("Dust (petals)");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = true;
            main.duration = 12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.70f, 0.84f, 0.45f), new Color(1f, 0.90f, 0.95f, 0.28f));
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 40f / 17f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, -0.05f, 1.7f);
            shape.scale = new Vector3(4.6f, 2.2f, 1.3f);

            // slow drift up, a little sideways; constant per particle (no oscillation, nothing that could flicker)
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.015f, 0.05f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.01f, 0.01f);

            // fade in over the first 15 % and out over the last 20 % of a 14-20 s life
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(gradient);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = SortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return ps;
        }

        static AudioSource Audio(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = false;
            return source;
        }
    }
}
