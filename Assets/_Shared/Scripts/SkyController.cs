using UnityEngine;

/// <summary>
/// Drives procedural skybox, sun, moon and fog from GameClock.hour.
/// Curves and gradients use x = hour / 24 (0.25 = 6:00, 0.5 = 12:00, 0.75 = 18:00).
/// Runs in edit mode too, so dragging GameClock.hour previews the time of day.
/// </summary>
[ExecuteAlways]
public class SkyController : MonoBehaviour
{
    public GameClock clock;

    [Header("Sun")]
    public Light sun;
    public Gradient sunColor;
    public AnimationCurve sunIntensity;
    [Tooltip("Fixed horizontal direction of the sun and moon (Y rotation).")]
    public float sunYaw = 170f;

    [Header("Moon")]
    public Light moon;
    public Transform moonVisual;
    public Color moonColor = new Color(0.62f, 0.71f, 1f);
    public AnimationCurve moonIntensity;
    [Tooltip("Distance of the moon disc from the camera. Clamped below the far clip plane.")]
    public float moonDistance = 400f;
    [Tooltip("Apparent size of the moon quad in degrees (disc + glow).")]
    public float moonAngularSize = 6f;

    [Header("Sky and fog")]
    public AnimationCurve exposure;
    public AnimationCurve atmosphere;
    public Gradient fogColor;

    /// <summary>0 during the day, 1 at full night. Read by StarField and the moon disc.</summary>
    public float NightFactor { get; private set; }

    Material runtimeSky;
    Renderer moonRenderer;
    MaterialPropertyBlock mpb;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    void Reset() => EnsureDefaults();
    void OnValidate() => EnsureDefaults();

    void Awake()
    {
        EnsureDefaults();
        // In play mode, work on a copy so the skybox material asset is never modified.
        if (Application.isPlaying && RenderSettings.skybox != null)
        {
            runtimeSky = new Material(RenderSettings.skybox);
            RenderSettings.skybox = runtimeSky;
        }
    }

    void OnEnable()  => GameClock.OnHourPassed += RefreshAmbient;
    void OnDisable() => GameClock.OnHourPassed -= RefreshAmbient;
    void Start()     { if (Application.isPlaying) RefreshAmbient(0); }

    void LateUpdate()
    {
        var c = clock != null ? clock : GameClock.I;
        if (c == null) return;
        EnsureDefaults();   // cheap guard against components serialized before the defaults existed
        float h = c.hour;
        float t = h / 24f;

        // Sun: 6:00 horizon (0 deg), 12:00 overhead (90 deg), 18:00 horizon (180 deg).
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler((h - 6f) * 15f, sunYaw, 0f);
            sun.color = sunColor.Evaluate(t);
            sun.intensity = sunIntensity.Evaluate(t);
            sun.enabled = sun.intensity > 0.001f;   // never light the scene from below the ground
        }

        // Moon: opposite phase to the sun, rises at 18:00 and sets at 6:00.
        float moonI = moonIntensity.Evaluate(t);
        if (moon != null)
        {
            moon.transform.rotation = Quaternion.Euler((h - 18f) * 15f, sunYaw, 0f);
            moon.color = moonColor;
            moon.intensity = moonI;
            moon.enabled = moonI > 0.001f;
        }
        NightFactor = Mathf.Clamp01(moonI / Mathf.Max(0.0001f, MaxValue(moonIntensity)));
        UpdateMoonVisual();

        RenderSettings.fogColor = fogColor.Evaluate(t);
        if (runtimeSky != null)   // play mode only; edit mode keeps the asset untouched
        {
            runtimeSky.SetFloat("_Exposure", exposure.Evaluate(t));
            runtimeSky.SetFloat("_AtmosphereThickness", atmosphere.Evaluate(t));
        }
    }

    void UpdateMoonVisual()
    {
        if (moonVisual == null || moon == null) return;
        if (moonRenderer == null) moonRenderer = moonVisual.GetComponent<Renderer>();
        if (mpb == null) mpb = new MaterialPropertyBlock();

        float alpha = NightFactor;
        if (moonRenderer != null) moonRenderer.enabled = alpha > 0.01f;
        if (alpha <= 0.01f) return;

        var cam = Camera.main;
        if (cam == null) return;
        float dist = Mathf.Min(moonDistance, cam.farClipPlane * 0.9f);
        Vector3 dirToMoon = -moon.transform.forward;

        // Keep the disc at a fixed distance from the camera so it behaves like an object at infinity.
        moonVisual.position = cam.transform.position + dirToMoon * dist;
        moonVisual.rotation = Quaternion.LookRotation(dirToMoon);
        float size = 2f * dist * Mathf.Tan(moonAngularSize * 0.5f * Mathf.Deg2Rad);
        moonVisual.localScale = new Vector3(size, size, 1f);

        if (moonRenderer != null)
        {
            moonRenderer.GetPropertyBlock(mpb);
            var col = moonColor; col.a = alpha;
            mpb.SetColor(ColorId, col);
            moonRenderer.SetPropertyBlock(mpb);
        }
    }

    // Updating environment lighting is expensive, so only do it once per game hour.
    void RefreshAmbient(int _) => DynamicGI.UpdateEnvironment();

    /// <summary>Fills any empty curve or unset gradient with defaults. Never overwrites user edits.</summary>
    public void EnsureDefaults()
    {
        if (IsEmpty(sunIntensity))  sunIntensity  = Curve((0f,0f),(0.23f,0f),(0.27f,0.5f),(0.5f,1.2f),(0.72f,0.7f),(0.77f,0f),(1f,0f));
        if (IsEmpty(moonIntensity)) moonIntensity = Curve((0f,0.3f),(0.22f,0.3f),(0.27f,0f),(0.75f,0f),(0.82f,0.3f),(1f,0.3f));
        if (IsEmpty(exposure))      exposure      = Curve((0f,0.3f),(0.25f,0.9f),(0.5f,1.3f),(0.73f,1.0f),(0.83f,0.35f),(1f,0.3f));
        if (IsEmpty(atmosphere))    atmosphere    = Curve((0f,0.6f),(0.25f,1.6f),(0.5f,1.0f),(0.73f,1.9f),(0.83f,0.6f),(1f,0.6f));
        if (IsUnset(sunColor))      sunColor      = Grad((0f,"#FF9E5E"),(0.25f,"#FFB070"),(0.5f,"#FFF4D6"),(0.73f,"#FF9E5E"),(1f,"#FF9E5E"));
        if (IsUnset(fogColor))      fogColor      = Grad((0f,"#141A26"),(0.25f,"#B89A8A"),(0.5f,"#BFD1E6"),(0.73f,"#997366"),(0.83f,"#141A26"),(1f,"#141A26"));
    }

    static bool IsEmpty(AnimationCurve c) => c == null || c.length == 0;

    // A fresh Gradient is two white keys; treat that as "not configured".
    static bool IsUnset(Gradient g)
    {
        if (g == null) return true;
        foreach (var k in g.colorKeys) if (k.color != Color.white) return false;
        return true;
    }

    static float MaxValue(AnimationCurve c)
    {
        float m = 0f;
        foreach (var k in c.keys) m = Mathf.Max(m, k.value);
        return m;
    }

    static AnimationCurve Curve(params (float t, float v)[] keys)
    {
        var c = new AnimationCurve();
        foreach (var k in keys) c.AddKey(k.t, k.v);
        return c;
    }

    static Gradient Grad(params (float t, string hex)[] keys)
    {
        var ck = new GradientColorKey[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            ColorUtility.TryParseHtmlString(keys[i].hex, out var col);
            ck[i] = new GradientColorKey(col, keys[i].t);
        }
        var g = new Gradient();
        g.SetKeys(ck, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    [ContextMenu("Preview/06:00 Sunrise")] void P6()  => Preview(6f);
    [ContextMenu("Preview/12:00 Noon")]    void P12() => Preview(12f);
    [ContextMenu("Preview/17:30 Dusk")]    void P17() => Preview(17.5f);
    [ContextMenu("Preview/23:00 Night")]   void P23() => Preview(23f);

    void Preview(float h)
    {
        var c = clock != null ? clock : GameClock.I;
        if (c == null) return;
        if (Application.isPlaying) c.JumpTo(h, 3f);
        else c.hour = h;   // edit mode: set directly so the scene view updates
    }
}
