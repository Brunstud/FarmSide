using UnityEngine;

/// <summary>
/// Camera-centred star sphere built from a paused ParticleSystem.
/// - Follows the camera position (not rotation) so stars behave as if infinitely far away.
/// - Fades with SkyController.NightFactor.
/// - Rotates around the same axis as the sun and moon at 15 degrees per game hour.
/// Stars are generated once at runtime with a fixed seed, so the sky looks the same every play.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class StarField : MonoBehaviour
{
    public SkyController sky;
    public GameClock clock;

    [Header("Generation")]
    public int starCount = 1200;
    [Tooltip("Sphere radius. Must be larger than the moon distance so stars render behind the moon.")]
    public float radius = 480f;
    [Tooltip("Apparent star size range in degrees. Keep the minimum >= 0.15 so stars do not flicker in VR.")]
    public Vector2 angularSize = new Vector2(0.15f, 0.4f);
    public int seed = 417;

    [Header("Look")]
    [Range(0f, 1f)] public float twinkle = 0.3f;

    ParticleSystem ps;
    ParticleSystemRenderer psr;
    MaterialPropertyBlock mpb;
    float builtRadius = -1f;

    static readonly int FadeId = Shader.PropertyToID("_Fade");
    static readonly int TwinkleId = Shader.PropertyToID("_Twinkle");

    void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        psr = GetComponent<ParticleSystemRenderer>();
        mpb = new MaterialPropertyBlock();

        // Static particles: no emission, no movement, effectively infinite lifetime.
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = Mathf.Max(1, starCount);
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.duration = 1f;
        main.startLifetime = 1e6f;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
    }

    void Start()
    {
        if (sky == null) Debug.LogWarning("[StarField] Missing reference: 'sky' (SkyController). Stars will not fade with the night.", this);
        if (clock == null) Debug.LogWarning("[StarField] Missing reference: 'clock' (GameClock). Falling back to GameClock.I if available.", this);

        var cam = Camera.main;
        Build(cam != null ? EffectiveRadius(cam) : radius);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;

        // Rebuild only if the camera far clip forced a different radius.
        float r = EffectiveRadius(cam);
        if (Mathf.Abs(r - builtRadius) > 1f) Build(r);

        // Infinitely far: follow position only.
        transform.position = cam.transform.position;

        // Rotate around the same axis the sun and moon travel around.
        var c = clock != null ? clock : GameClock.I;
        float hour = c != null ? c.hour : 0f;
        float yaw = sky != null ? sky.sunYaw : 170f;
        Vector3 axis = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        transform.rotation = Quaternion.AngleAxis(hour * 15f, axis);

        // Fade with the night.
        float fade = sky != null ? sky.NightFactor : 0f;
        psr.enabled = fade > 0.01f;
        if (!psr.enabled) return;
        psr.GetPropertyBlock(mpb);
        mpb.SetFloat(FadeId, fade);
        mpb.SetFloat(TwinkleId, twinkle);
        psr.SetPropertyBlock(mpb);
    }

    float EffectiveRadius(Camera cam) => Mathf.Min(radius, cam.farClipPlane * 0.95f);

    void Build(float r)
    {
        var rng = new System.Random(seed);
        int count = Mathf.Max(1, starCount);
        var particles = new ParticleSystem.Particle[count];

        for (int i = 0; i < count; i++)
        {
            Vector3 dir = RandomOnSphere(rng);
            // Bias towards small stars: most are faint, a few are bright.
            float t = Mathf.Pow((float)rng.NextDouble(), 3f);
            float angle = Mathf.Lerp(angularSize.x, angularSize.y, t);

            var p = new ParticleSystem.Particle();
            p.position = dir * r;
            p.startSize = 2f * r * Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad);
            p.velocity = Vector3.zero;
            p.startLifetime = 1e6f;
            p.remainingLifetime = 1e6f;

            // RGB = star tint and brightness. Alpha = random twinkle phase read by the shader,
            // NOT transparency (global transparency comes from _Fade).
            Color tint = PickTint(rng) * Mathf.Lerp(0.6f, 1f, t);
            tint.a = (float)rng.NextDouble();
            p.startColor = tint;

            particles[i] = p;
        }

        // Write all particles at once; Play is required before SetParticles takes effect.
        ps.Clear();
        ps.Play();
        ps.SetParticles(particles, particles.Length);
        ps.Pause();   // paused particles keep rendering but never move or die
        builtRadius = r;
        // Debug.Log($"[StarField] Built {ps.particleCount} stars at radius {r}");
    }

    static Vector3 RandomOnSphere(System.Random rng)
    {
        float y = 2f * (float)rng.NextDouble() - 1f;
        float a = 2f * Mathf.PI * (float)rng.NextDouble();
        float s = Mathf.Sqrt(1f - y * y);
        return new Vector3(s * Mathf.Cos(a), y, s * Mathf.Sin(a));
    }

    static Color PickTint(System.Random rng)
    {
        double p = rng.NextDouble();
        if (p < 0.70) return new Color(1f, 1f, 1f);          // white
        if (p < 0.85) return new Color(0.8f, 0.88f, 1f);     // blue-white
        return new Color(1f, 0.92f, 0.8f);                   // warm
    }
}
