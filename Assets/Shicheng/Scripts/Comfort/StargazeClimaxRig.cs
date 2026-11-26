using System;
using System.Collections.Generic;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEngine;

namespace FarmSide.Comfort
{
    /// <summary>
    /// U-D: the Day 1 stargazing climax, run by <see cref="StargazeTwinkle"/> (it owns the weight fade and the StarField binding).
    /// Pure logic and numbers: Core/StargazeClimax.cs (StargazeClimaxTimeline / Curve / Settings, tested). This class only
    ///   - reads the stargazing song's timeSamples from StoryBgmController (the exclusive stargaze_song) every frame,
    ///   - turns the curve into the StarField's _Fade multiplier (brightness AND apparent size: the additive soft dot grows with it) and,
    ///     while the zenith-to-horizon ripple is still spreading, scales each star's own colour DOWN to its delayed value (colours cannot
    ///     go above 1, so the global fade carries the brightest star),
    ///   - lifts the procedural sky's exposure by a few percent, sends 3-5 slow meteors (pooled trails, no lights, never within 30 degrees
    ///     of where the player looks) and closes the NPC dialogue gate around the first beat,
    ///   - changes nothing but brightness / size: no camera, no FOV, no clock.
    /// Everything is restored exactly by <see cref="Restore"/> (stargaze end, sleep, waking up, a destroyed StarField, a reload).
    /// </summary>
    public sealed class StargazeClimaxRig
    {
        const string Tag = "[StargazeClimax] ";
        static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        StargazeClimaxSettings s;
        StargazeClimaxConfig config;
        StargazeClimaxTimeline timeline;
        bool active, frozen, warnedMismatch, warnedShader;
        float boost = 1f;
        readonly System.Random rng = new System.Random(Environment.TickCount ^ 0x51ad);

        // per-star ripple / size / tint
        ParticleSystem.Particle[] buffer;
        Color32[] baseColor;
        float[] baseSize;
        Vector3[] localDir;
        int starCount;
        bool colorsDirty;

        // sky exposure
        Material exposureMat;
        float exposureBase = float.NaN, exposureWritten = float.NaN, exposureShare;

        // meteors
        float[] meteorTimes;
        int nextMeteor;
        readonly List<Meteor> meteors = new List<Meteor>();
        Material meteorMaterial;

        /// <summary>The climax drives the stars (false = the old constant S6 boost applies).</summary>
        public bool Active => active;
        /// <summary>Multiplier for the StarField's _Fade (the brightest star's value, already capped by maxBoost).</summary>
        public float Boost => boost;
        public StargazeClimaxMode Mode => timeline != null ? timeline.Mode : StargazeClimaxMode.Pending;
        /// <summary>0..1.3 how far up the stars are (see StargazeClimaxCurve.Energy).</summary>
        public float Energy { get; private set; }
        /// <summary>Extra twinkle speed (fraction) for StargazeTwinkle: the sky sparkles as it climbs.</summary>
        public float TwinkleExtra => active && s != null ? s.twinkleGain * Mathf.Pow(Mathf.Min(1f, Energy), Mathf.Max(1f, s.twinkleExponent)) : 0f;

        /// <summary>stargaze:start. False = disabled in the settings (the old behaviour runs).</summary>
        public bool Begin(ParticleSystem stars)
        {
            Restore(stars);
            config = StargazeClimaxConfig.Load();
            s = config != null ? config.Resolve() : new StargazeClimaxSettings();
            Debug.Log(Tag + $"start: {s.peakBoost:0.#}x peak / {s.flashBoost:0.#}x flash / settle {s.settleSeconds:0}s to {s.settleBoost:0.#}x, marks rise {s.riseStartSample} climax {s.climaxSample}, " +
                      $"meteors {(s.meteors ? s.meteorMin + "-" + s.meteorMax : "off")}{(config != null && config.overrideSettings ? " (asset numbers)" : "")}.");
            active = s.enabled;
            frozen = false;
            warnedMismatch = false;
            boost = Mathf.Max(1f, s.preRiseBoost);
            meteorTimes = null;
            nextMeteor = 0;
            if (!active) return false;
            timeline = new StargazeClimaxTimeline(s);
            timeline.Begin();
            if (!s.HasMarks)
                Debug.LogWarning(Tag + "riseStartSample / climaxSample are not set (Song Cue Marker): the stars use the slow time-based rise, no flash.");
            return true;
        }

        /// <summary>Stargazing is over (the 1 s fade-out runs): everything stands still, the dialogue gate opens. <see cref="Restore"/> follows.</summary>
        public void End()
        {
            if (!active) return;
            frozen = true;
            timeline?.End();
            DialogueGate.Set(false, null);
            HideMeteors();
        }

        public void Tick(float dt, ParticleSystem stars, Transform starsTransform)
        {
            if (!active || frozen || timeline == null) return;
            bool suspended = AudioListener.pause || (!Application.isFocused && !Application.runInBackground);
            var frame = timeline.Tick(suspended ? 0f : dt, ReadSong());
            string warning = timeline.TakeWarning();
            if (warning != null)
                Debug.LogWarning(Tag + $"fallback: {warning}; the stars rise slowly over {s.fallbackRiseSeconds:0} s to {s.peakBoost:0.##}x, no flash.");
            DialogueGate.Set(timeline.Quiet, "stargazing climax");
            if (frame.FlashStarted)
            {
                Debug.Log(Tag + $"climax: flash {s.flashBoost:0.##}x -> {s.peakBoost:0.##}x (song {timeline.Time:0.00} s).");
                meteorTimes = s.meteors ? StargazeClimaxCurve.MeteorTimes(s, rng) : null;
                nextMeteor = 0;
                Debug.Log(Tag + $"meteors: {(meteorTimes != null ? meteorTimes.Length : 0)} scheduled in the next {s.meteorWindowSeconds:0} s.");
            }
            TickMeteors();
            ApplyStars(stars, starsTransform);
            Energy = StargazeClimaxCurve.Energy(s, boost);
            exposureShare = Energy;
        }

        StargazeSongFrame ReadSong()
        {
            var bgm = StoryBgmController.Instance;
            var clip = bgm != null && bgm.IsExclusive(Day1Music.StargazeLockId) ? bgm.ExclusiveClip : null;
            if (clip == null) return default;
            if (config != null && config.song != null && config.song != clip)
            {
                if (!warnedMismatch) Debug.LogWarning(Tag + $"the marks belong to '{config.song.name}' but '{clip.name}' plays: ignoring the marks (fallback).");
                warnedMismatch = true;
                return default;
            }
            return new StargazeSongFrame { Playing = true, TimeSamples = bgm.ExclusiveTimeSamples, Frequency = clip.frequency };
        }

        // ------------------------------------------------------------------ stars

        void ApplyStars(ParticleSystem ps, Transform t)
        {
            float g0 = timeline.Eval(0f);
            boost = g0;
            if (ps == null || t == null) { RestoreColors(ps); return; }
            float gmax = g0;
            const int Samples = 8;
            if (s.rippleSeconds > 0f)
                for (int i = 1; i <= Samples; i++) gmax = Mathf.Max(gmax, timeline.Eval(s.rippleSeconds * i / Samples));
            boost = gmax;
            if (gmax < 1.005f) { RestoreColors(ps); return; }   // the normal sky: nothing to write

            if (!EnsureCapture(ps)) return;
            int n = ps.GetParticles(buffer);   // fresh positions: StarField may have rebuilt itself
            if (n != starCount) { starCount = 0; return; }
            Quaternion rot = t.rotation;
            Color tint = s.tint;
            for (int i = 0; i < n; i++)
            {
                float delay = StargazeClimaxCurve.RippleDelay(s.rippleSeconds, (rot * localDir[i]).y);
                float g = timeline.Eval(delay);
                float k = Mathf.Clamp01(g / gmax);                                  // the global fade carries the brightest star; the rest scale DOWN to theirs
                float energy = StargazeClimaxCurve.Energy(s, g);
                var c = baseColor[i];
                float warm = s.tintStrength * Mathf.Clamp01(energy);                 // toward the warm white as they climb
                float r = Mathf.Lerp(c.r / 255f, tint.r, warm) * k, gr = Mathf.Lerp(c.g / 255f, tint.g, warm) * k, b = Mathf.Lerp(c.b / 255f, tint.b, warm) * k;
                buffer[i].startColor = new Color32((byte)(Mathf.Clamp01(r) * 255f + 0.5f), (byte)(Mathf.Clamp01(gr) * 255f + 0.5f), (byte)(Mathf.Clamp01(b) * 255f + 0.5f), c.a);
                buffer[i].startSize = baseSize[i] * (1f + s.sizeGrowth * energy);   // the stars themselves grow
            }
            ps.SetParticles(buffer, n);
            colorsDirty = true;
        }

        bool EnsureCapture(ParticleSystem ps)
        {
            if (starCount > 0 && buffer != null) return true;
            int max = Mathf.Max(1, ps.main.maxParticles);
            buffer = new ParticleSystem.Particle[max];
            int n = ps.GetParticles(buffer);
            if (n <= 0) return false;
            baseColor = new Color32[n];
            baseSize = new float[n];
            localDir = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                baseColor[i] = buffer[i].startColor;
                baseSize[i] = buffer[i].startSize;
                Vector3 p = buffer[i].position;
                localDir[i] = p.sqrMagnitude > 1e-6f ? p.normalized : Vector3.up;
            }
            starCount = n;
            return true;
        }

        void RestoreColors(ParticleSystem ps)
        {
            if (!colorsDirty) return;
            colorsDirty = false;
            if (ps == null || buffer == null || starCount <= 0) return;
            int n = ps.GetParticles(buffer);
            if (n != starCount) return;
            for (int i = 0; i < n; i++)
            {
                buffer[i].startColor = baseColor[i];
                buffer[i].startSize = baseSize[i];
            }
            ps.SetParticles(buffer, n);
        }

        // ------------------------------------------------------------------ sky exposure (after SkyController's LateUpdate)

        /// <summary>LateUpdate (order after SkyController): raise the procedural sky's exposure a little with the boost; weight = the fade in / out.</summary>
        public void LateApply(float weight)
        {
            if (!active || !s.skyExposure || s.skyExposureGain <= 0f) return;
            var mat = RenderSettings.skybox;
            if (mat == null || !mat.HasProperty(ExposureId)) return;
            float cur = mat.GetFloat(ExposureId);
            if (exposureMat != mat || float.IsNaN(exposureWritten) || !Mathf.Approximately(cur, exposureWritten))
            {
                exposureMat = mat;
                exposureBase = cur;   // SkyController (or the first frame) wrote a fresh value
            }
            exposureWritten = exposureBase * (1f + s.skyExposureGain * exposureShare * Mathf.Clamp01(weight));
            mat.SetFloat(ExposureId, exposureWritten);
        }

        void RestoreExposure()
        {
            if (exposureMat != null && !float.IsNaN(exposureWritten) && Mathf.Approximately(exposureMat.GetFloat(ExposureId), exposureWritten))
                exposureMat.SetFloat(ExposureId, exposureBase);
            exposureMat = null;
            exposureBase = exposureWritten = float.NaN;
            exposureShare = 0f;
        }

        // ------------------------------------------------------------------ meteors

        sealed class Meteor
        {
            public GameObject Go;
            public TrailRenderer Trail;
            public Vector3 From, To;
            public float Start, Duration;
            public bool Live;
        }

        void TickMeteors()
        {
            if (!s.meteors || !timeline.ClimaxSeen) return;
            float age = timeline.ClimaxAge;
            while (meteorTimes != null && nextMeteor < meteorTimes.Length && age >= meteorTimes[nextMeteor])
            {
                Spawn(age);
                nextMeteor++;
            }
            var cam = Camera.main;
            if (cam == null) return;
            float radius = MeteorRadius(cam);
            foreach (var m in meteors)
            {
                if (!m.Live) continue;
                float u = (age - m.Start) / m.Duration;
                if (u >= 1f) { Kill(m); continue; }
                Vector3 dir = Vector3.Slerp(m.From, m.To, Mathf.Lerp(u, StargazeClimaxCurve.Smoothstep(u), 0.3f));   // gentle ease, nearly linear
                m.Go.transform.position = cam.transform.position + dir * radius;
                float angle = Vector3.Angle(cam.transform.forward, dir);
                float cone = StargazeClimaxCurve.Smoothstep((angle - s.meteorAvoidDegrees) / 6f);   // inside the cone: invisible
                float env = StargazeClimaxCurve.Smoothstep(u / 0.15f) * StargazeClimaxCurve.Smoothstep((1f - u) / 0.3f);
                float a = 0.85f * env * cone;
                m.Trail.startColor = new Color(0.86f, 0.92f, 1f, a);
                m.Trail.endColor = new Color(0.86f, 0.92f, 1f, 0f);
            }
        }

        static float MeteorRadius(Camera cam) => Mathf.Min(380f, cam.farClipPlane * 0.85f);

        void Spawn(float age)
        {
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning(Tag + "meteor skipped: no main camera."); return; }
            if (meteorMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) { if (!warnedShader) Debug.LogWarning(Tag + "no 'Sprites/Default' shader: meteors skipped."); warnedShader = true; return; }
                meteorMaterial = new Material(shader) { name = "Stargaze Meteor (runtime)" };
            }
            Meteor m = null;
            foreach (var e in meteors) if (!e.Live) { m = e; break; }
            if (m == null)
            {
                if (meteors.Count >= 8) { Debug.LogWarning(Tag + "meteor skipped: all eight trails are still flying."); return; }   // the pool is eight trails
                m = NewMeteor(cam);
                meteors.Add(m);
            }
            Vector3 forward = cam.transform.forward;
            // the path that keeps farthest from where the player looks (a clear one in the first tries; else the best of all, which the
            // per-frame cone fade then hides where it has to: a meteor is never dropped just because the sky in front is crowded)
            Vector3 bestFrom = default, bestTo = default;
            float bestClear = -1f;
            for (int attempt = 0; attempt < 32; attempt++)
            {
                float az = (float)rng.NextDouble() * 360f;
                float el = Mathf.Lerp(18f, 62f, (float)rng.NextDouble());
                float dAz = (rng.Next(2) == 0 ? -1f : 1f) * Mathf.Lerp(22f, 38f, (float)rng.NextDouble());
                float dEl = -Mathf.Lerp(6f, 20f, (float)rng.NextDouble());
                Vector3 from = Dir(az, el), to = Dir(az + dAz, Mathf.Max(6f, el + dEl));
                float clear = PathClearance(from, to, forward);
                if (clear > bestClear) { bestClear = clear; bestFrom = from; bestTo = to; }
                if (clear >= s.meteorAvoidDegrees + 6f) break;
            }
            m.From = bestFrom;
            m.To = bestTo;
            m.Start = age;
            m.Duration = Mathf.Max(1f, s.meteorSeconds);
            m.Live = true;
            m.Go.transform.position = cam.transform.position + bestFrom * MeteorRadius(cam);
            m.Go.SetActive(true);
            m.Trail.Clear();
            Debug.Log(Tag + $"meteor at {age:0.0} s after the climax (path stays {bestClear:0}° from the view direction).");
        }

        /// <summary>The smallest angle (degrees) between the view direction and any sampled point of the path.</summary>
        static float PathClearance(Vector3 from, Vector3 to, Vector3 forward)
        {
            float min = 180f;
            for (int i = 0; i <= 8; i++) min = Mathf.Min(min, Vector3.Angle(forward, Vector3.Slerp(from, to, i / 8f)));
            return min;
        }

        static Vector3 Dir(float azimuth, float elevation)
        {
            float a = azimuth * Mathf.Deg2Rad, e = elevation * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        Meteor NewMeteor(Camera cam)
        {
            var go = new GameObject("Stargaze Meteor");
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = meteorMaterial;
            trail.time = 1.8f;   // a long tail
            trail.minVertexDistance = 0.5f;
            trail.widthMultiplier = 2f * MeteorRadius(cam) * Mathf.Tan(0.2f * Mathf.Deg2Rad);   // about 0.4 degrees wide
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            trail.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            trail.alignment = LineAlignment.View;
            go.SetActive(false);
            return new Meteor { Go = go, Trail = trail };
        }

        static void Kill(Meteor m)
        {
            m.Live = false;
            if (m.Go != null) m.Go.SetActive(false);
        }

        void HideMeteors()
        {
            foreach (var m in meteors) Kill(m);
            meteorTimes = null;
        }

        // ------------------------------------------------------------------ restore

        /// <summary>Back to the sky exactly as StarField / SkyController write it: colours, exposure, gate, meteors.</summary>
        public void Restore(ParticleSystem stars = null)
        {
            RestoreColors(stars);
            RestoreExposure();
            DialogueGate.Set(false, null);
            foreach (var m in meteors) if (m.Go != null) UnityEngine.Object.Destroy(m.Go);
            meteors.Clear();
            meteorTimes = null;
            if (meteorMaterial != null) { UnityEngine.Object.Destroy(meteorMaterial); meteorMaterial = null; }
            buffer = null;
            baseColor = null;
            baseSize = null;
            localDir = null;
            starCount = 0;
            colorsDirty = false;
            active = false;
            frozen = false;
            boost = 1f;
        }
    }
}
