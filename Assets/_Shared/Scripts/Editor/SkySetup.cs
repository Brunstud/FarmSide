using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// FarmSide/Setup Sky: idempotent scene setup for the clock + procedural sky system.
/// Safe to run repeatedly; existing objects, components and materials are reused.
/// Target hierarchy: Sky { Sun, Moon, MoonVisual, Stars }.
/// </summary>
public static class SkySetup
{
    const string MatFolder = "Assets/_Shared/Art/Sky";
    const string SkyMatPath = MatFolder + "/Sky_Procedural.mat";
    const string MoonMatPath = MatFolder + "/Moon_Disc.mat";
    const string StarsMatPath = MatFolder + "/Stars.mat";
    const float MinFarClip = 520f;

    [MenuItem("FarmSide/Setup Sky")]
    static void Setup()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "Main")
        {
            EditorUtility.DisplayDialog("Setup Sky",
                $"Active scene is \"{scene.name}\". Please open the Main scene first.", "OK");
            return;
        }

        // ---- Skybox material ----
        var skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
        if (skyMat == null)
        {
            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) { Debug.LogError("SkySetup: shader Skybox/Procedural not found."); return; }
            EnsureArtFolder();
            skyMat = new Material(shader) { name = "Sky_Procedural" };
            skyMat.SetFloat("_SunDisk", 2f);   // High Quality
            skyMat.SetFloat("_SunSize", 0.04f);
            skyMat.SetFloat("_AtmosphereThickness", 1f);
            skyMat.SetFloat("_Exposure", 1.3f);
            AssetDatabase.CreateAsset(skyMat, SkyMatPath);
        }
        // Render settings are scene data; MarkSceneDirty at the end covers them.
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Skybox;

        // ---- Sky root ----
        GameObject sky = FindRoot(scene, "Sky");
        if (sky == null)
        {
            sky = new GameObject("Sky");
            Undo.RegisterCreatedObjectUndo(sky, "Create Sky");
        }

        // ---- Sun: reuse an existing light whenever possible ----
        Light sun = FindLight(sky.transform, "Sun");                       // 1. child of Sky
        if (sun == null && RenderSettings.sun != null) sun = RenderSettings.sun;   // 2. RenderSettings.sun
        if (sun == null)                                                    // 3. first non-Moon directional
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                {
                    if (l.type == LightType.Directional && l.gameObject.name != "Moon") { sun = l; break; }
                }
                if (sun != null) break;
            }
        }
        if (sun == null)                                                    // 4. create
        {
            var go = new GameObject("Sun");
            sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            go.transform.rotation = Quaternion.Euler(50f, 170f, 0f);
            Undo.RegisterCreatedObjectUndo(go, "Create Sun");
        }
        if (sun.gameObject.name != "Sun")
        {
            Undo.RecordObject(sun.gameObject, "Rename Sun");
            sun.gameObject.name = "Sun";
        }
        ParentUnder(sun.transform, sky.transform);
        Undo.RecordObject(sun, "Configure Sun");
        sun.shadows = LightShadows.Soft;
        EditorUtility.SetDirty(sun);
        RenderSettings.sun = sun;   // procedural sky takes its sun direction from this light

        // ---- Moon light ----
        Light moon = FindLight(sky.transform, "Moon") ?? FindInScene<Light>(scene, "Moon");
        if (moon == null)
        {
            var go = new GameObject("Moon");
            moon = go.AddComponent<Light>();
            Undo.RegisterCreatedObjectUndo(go, "Create Moon");
            moon.type = LightType.Directional;
            moon.intensity = 0f;
        }
        ParentUnder(moon.transform, sky.transform);
        Undo.RecordObject(moon, "Configure Moon");
        moon.type = LightType.Directional;
        ColorUtility.TryParseHtmlString("#9EB5FF", out var moonCol);
        moon.color = moonCol;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.5f;
        EditorUtility.SetDirty(moon);

        // ---- Moon disc ----
        var moonMat = GetOrCreateMaterial(MoonMatPath, "FarmSide/MoonDisc", "Moon_Disc");
        Transform moonVisual = FindChild(sky.transform, "MoonVisual");
        if (moonVisual == null) moonVisual = FindInScene<Transform>(scene, "MoonVisual");
        if (moonVisual == null)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "MoonVisual";
            Undo.RegisterCreatedObjectUndo(quad, "Create MoonVisual");
            moonVisual = quad.transform;
        }
        ParentUnder(moonVisual, sky.transform);
        var moonCollider = moonVisual.GetComponent<Collider>();
        if (moonCollider != null) Undo.DestroyObjectImmediate(moonCollider);
        var moonRenderer = moonVisual.GetComponent<MeshRenderer>();
        if (moonRenderer != null)
        {
            Undo.RecordObject(moonRenderer, "Configure MoonVisual");
            if (moonMat != null) moonRenderer.sharedMaterial = moonMat;
            moonRenderer.shadowCastingMode = ShadowCastingMode.Off;
            moonRenderer.receiveShadows = false;
            EditorUtility.SetDirty(moonRenderer);
        }

        // ---- Stars ----
        var starsMat = GetOrCreateMaterial(StarsMatPath, "FarmSide/Stars", "Stars");
        Transform starsT = FindChild(sky.transform, "Stars");
        if (starsT == null)
        {
            var go = new GameObject("Stars");
            Undo.RegisterCreatedObjectUndo(go, "Create Stars");
            starsT = go.transform;
        }
        ParentUnder(starsT, sky.transform);
        var starsGo = starsT.gameObject;

        var ps = starsGo.GetComponent<ParticleSystem>();
        if (ps == null) ps = Undo.AddComponent<ParticleSystem>(starsGo);
        // Stop the default edit-mode preview; StarField generates the particles at runtime.
        if (ps.isPlaying || ps.particleCount > 0) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Undo.RecordObject(ps, "Configure Stars ParticleSystem");
        var main = ps.main; main.playOnAwake = false;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        EditorUtility.SetDirty(ps);

        var psr = starsGo.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            Undo.RecordObject(psr, "Configure Stars Renderer");
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sortMode = ParticleSystemSortMode.None;
            psr.minParticleSize = 0f;
            psr.maxParticleSize = 1f;
            if (starsMat != null) psr.sharedMaterial = starsMat;
            EditorUtility.SetDirty(psr);
        }

        var stars = starsGo.GetComponent<StarField>();
        if (stars == null) stars = Undo.AddComponent<StarField>(starsGo);

        // ---- Fog ----
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.01f;

        // ---- Components on Sky (explicit null checks: '??' bypasses Unity's null comparison) ----
        var clock = sky.GetComponent<GameClock>();
        if (clock == null) clock = Undo.AddComponent<GameClock>(sky);
        var ctrl = sky.GetComponent<SkyController>();
        if (ctrl == null) ctrl = Undo.AddComponent<SkyController>(sky);
        var rules = sky.GetComponent<TimeRules>();
        if (rules == null) rules = Undo.AddComponent<TimeRules>(sky);

        Undo.RecordObject(ctrl, "Configure SkyController");
        ctrl.clock = clock;
        ctrl.sun = sun;
        ctrl.moon = moon;
        ctrl.moonVisual = moonVisual;
        ctrl.EnsureDefaults();   // fixes components serialized before curves existed
        EditorUtility.SetDirty(ctrl);

        Undo.RecordObject(stars, "Configure StarField");
        stars.sky = ctrl;
        stars.clock = clock;
        EditorUtility.SetDirty(stars);

        if (rules.rules == null || rules.rules.Length == 0)
        {
            Undo.RecordObject(rules, "Fill Time Rules");
            rules.rules = new[]
            {
                MakeRule("task_done:cook_breakfast", 10f, 4f),
                MakeRule("task_done:plant_seeds", 15f, 4f),
                MakeRule("task_done:harvest_veggies", 17.5f, 6f),
                MakeRule("task_done:cook_dinner", 19f, 6f, 2f),
                MakeRule("task_done:basement_reveal", 23f, 3f, 1f),
            };
            EditorUtility.SetDirty(rules);
        }

        // ---- Cameras: must clear to skybox; warn about short far clip planes ----
        var camReport = new StringBuilder();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var cam in root.GetComponentsInChildren<Camera>(true))
            {
                if (cam.targetTexture == null && cam.clearFlags != CameraClearFlags.Skybox)
                {
                    Undo.RecordObject(cam, "Camera Clear Flags");
                    camReport.Append($"{cam.name} ({cam.clearFlags} -> Skybox); ");
                    cam.clearFlags = CameraClearFlags.Skybox;
                    EditorUtility.SetDirty(cam);
                }
                if (cam.farClipPlane < MinFarClip)
                {
                    Debug.LogWarning($"SkySetup: camera \"{cam.name}\" far clip is {cam.farClipPlane} (< {MinFarClip}). " +
                                     "Stars and moon are automatically pulled closer to fit inside it, so they may " +
                                     "render in front of distant scenery. Consider raising far clip to at least " +
                                     $"{MinFarClip}. (Not changed automatically.)", cam);
                }
            }
        }
        if (camReport.Length > 0) Debug.Log("SkySetup: changed camera clear flags: " + camReport);

        DynamicGI.UpdateEnvironment();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        // ---- Report ----
        bool curvesOk = ctrl.sunIntensity.length > 0 && ctrl.moonIntensity.length > 0
                        && ctrl.exposure.length > 0 && ctrl.atmosphere.length > 0;
        var sb = new StringBuilder("SkySetup report:\n");
        sb.AppendLine($"  Skybox: {RenderSettings.skybox.name}, Exposure {RenderSettings.skybox.GetFloat("_Exposure")}, curves filled: {curvesOk}");
        sb.AppendLine("  Sky children:");
        sb.AppendLine("    " + Describe(sky.transform, "Sun"));
        sb.AppendLine("    " + Describe(sky.transform, "Moon"));
        sb.AppendLine("    " + Describe(sky.transform, "MoonVisual"));
        sb.AppendLine("    " + Describe(sky.transform, "Stars"));
        sb.Append("  Scene marked dirty - save manually (Ctrl+S).");
        Debug.Log(sb.ToString());
    }

    // Describes one expected child of Sky: presence plus light type or material.
    static string Describe(Transform sky, string childName)
    {
        var t = sky.Find(childName);
        if (t == null) return $"{childName}: MISSING under Sky";
        var l = t.GetComponent<Light>();
        if (l != null) return $"{childName}: OK (Light {l.type})";
        var r = t.GetComponent<Renderer>();
        string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "no material";
        return $"{childName}: OK (material {mat})";
    }

    // Reparent while keeping world position; skip if already correct.
    static void ParentUnder(Transform child, Transform parent)
    {
        if (child.parent != parent) Undo.SetTransformParent(child, parent, "Parent under Sky");
    }

    static Material GetOrCreateMaterial(string path, string shaderName, string matName)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"SkySetup: shader {shaderName} not found (has it finished importing?).");
            return null;
        }
        EnsureArtFolder();
        mat = new Material(shader) { name = matName };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // flowSpeed > 0 also starts continuous time flow at that many game minutes per second.
    static TimeRules.Rule MakeRule(string id, float hour, float blend, float flowSpeed = 0f) =>
        new TimeRules.Rule
        {
            eventId = id,
            jump = true,
            toHour = hour,
            blendSeconds = blend,
            startFlow = flowSpeed > 0f,
            minutesPerSecond = flowSpeed > 0f ? flowSpeed : 1f,
        };

    static GameObject FindRoot(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    static Transform FindChild(Transform parent, string name) => parent.Find(name);

    static Light FindLight(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t == null) return null;
        var l = t.GetComponent<Light>();
        return l != null && l.type == LightType.Directional ? l : null;
    }

    static T FindInScene<T>(Scene scene, string name) where T : Component
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<T>(true))
                if (c.gameObject.name == name) return c;
        return null;
    }

    static void EnsureArtFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Shared/Art"))
            AssetDatabase.CreateFolder("Assets/_Shared", "Art");
        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder("Assets/_Shared/Art", "Sky");
    }
}
