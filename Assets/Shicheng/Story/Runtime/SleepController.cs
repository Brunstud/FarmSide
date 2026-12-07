using System.Collections;
using FarmSide.Finale;
using FarmSide.Menu;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B2: sleeping and waking up (rules in <see cref="SleepRules"/>). Created by NpcDirector; listens on the story bus:
    ///   player_in_bed  -&gt; bed_locked: bed_refused (reactions.story thinks a line) · before 22:00 without sleep.allowed:
    ///                     bed_too_early · otherwise sleep. Day 3+ the window is SleepRules.FreeSleepFrom-FreeSleepUntil (18:00-05:00);
    ///                     outside it, or while SleepBlocked, only the inner voice plays. The bed (Yunfan) just raises player_in_bed:&lt;day&gt;.
    ///   sleep:request  -&gt; sleep (forced; the Day 1-2 bedtime constraint).
    ///   vision:drowsy  -&gt; the view edges darken slowly (until sleep / player_awake).
    /// Sleep: sleep:start -&gt; eyes close (the menu's VrEyeTransition when it is available, otherwise an own one with the
    /// same fader) -&gt; GameClock to the next 08:30 (D3-A: NpcDirector.ObserveDay settles the 08:00 passed: day + day_tick), player to WakeSpawn -&gt; player_awake while still
    /// black (so the good-morning reaction can place her) -&gt; eyes open.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SleepController : MonoBehaviour
    {
        public NpcDirector director;
        [Min(0f)] public float closeSeconds = 1.6f;
        [Min(0f)] public float openSeconds = 1.6f;
        [Tooltip("Real seconds the screen stays black (clock jump, day change, move to WakeSpawn).")]
        [Min(0f)] public float blackSeconds = 1.5f;
        [Tooltip("Fallback only: NpcStatsConfig > Bedtime (drowsyVignetteSeconds) is used when the director has settings (R2-P1).")]
        [Min(0.1f)] public float drowsySeconds = 25f;
        [Tooltip("Fallback only: NpcStatsConfig > Bedtime (drowsyVignetteStrength) is used when the director has settings (R2-P1).")]
        [Range(0f, 1f)] public float drowsyStrength = 0.85f;

        public bool IsSleeping { get; private set; }

        public static SleepController Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<SleepController>(out var s)) s = director.gameObject.AddComponent<SleepController>();
            s.director = director;
            return s;
        }

        VrEyeTransition ownEye;
        DrowsyVignette vignette;

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            if (vignette != null) vignette.Clear(0f);
        }

        void OnDestroy()
        {
            if (vignette != null) Destroy(vignette.gameObject);
        }

        Blackboard Board => director != null ? director.Board : null;
        float Hour => GameClock.I != null ? GameClock.I.hour : 12f;

        /// <summary>G: Yunfan's bed raises player_in_bed:&lt;n&gt; on every grab: debounce, sleep_day1 never sleeps (BedEntry).</summary>
        readonly BedEntry bedEntry = new BedEntry();

        // The optional demo module registers the sole bed interception; absent module = normal sleep.
        internal static System.Func<SleepController,float,System.Func<VrEyeTransition>,bool,bool> DaytimeRest;
        internal bool TryDaytimeRest(bool fromDebug = false) =>
            DaytimeRest?.Invoke(this, Hour, FindEye, fromDebug) == true;

        void OnSignal(string id)
        {
            switch (id)
            {
                case SignalMemory.SignalInBed:
                    if (!bedEntry.Accept(id, Time.realtimeSinceStartupAsDouble))
                    {
                        Debug.Log("[Sleep] player_in_bed repeated within 1 s: ignored.", this);
                        break;
                    }
                    if (TryDaytimeRest()) { StartCoroutine(ClearInBedNextFrame()); break; }
                    if (BedEntry.ClearsInBed(Request(false))) StartCoroutine(ClearInBedNextFrame());
                    break;
                case SleepRules.SignalRequest: Request(true); break;
                case SleepRules.SignalDrowsy:
                {
                    // R2-P1: the numbers live in NpcStatsConfig (Bedtime), clamped so the view never goes fully black.
                    var s = director != null ? director.Settings : null;
                    float seconds = BedtimeLimits.ClampVignetteSeconds(s != null ? s.drowsyVignetteSeconds : drowsySeconds);
                    float strength = BedtimeLimits.ClampStrength(s != null ? s.drowsyVignetteStrength : drowsyStrength);
                    Vignette().Begin(seconds, strength);
                    break;
                }
                case SignalMemory.SignalAwake:
                case BedtimeCurfew.SignalCancel:
                    ClearDrowsy();
                    break;
            }
        }

        internal void ClearDrowsy()
        {
            if (!IsSleeping && vignette != null) vignette.Clear(0.5f);
        }

        /// <summary>Ask for sleep (forced = the story's sleep:request).</summary>
        public SleepDecision Request(bool forced)
        {
            // D3-A (D-03) / F2b: Day 3+ free mode uses the SleepRules.FreeSleep* window and SleepBlocked; Day 1-2 rules are unchanged.
            bool free = director != null && director.Phase == StatPhase.Free;
            bool blocked = director != null && director.SleepBlocked;
            var decision = SleepRules.Decide(IsSleeping, forced, Hour, Board, free, blocked);
            switch (decision)
            {
                case SleepDecision.Blocked:
                    Debug.Log("[Sleep] SleepBlocked (danger tea / chase): not now.", this);
                    StorySignalLog.RaiseSystem(SleepRules.SignalTooEarly);   // inner voice only (react_bed_early)
                    break;
                case SleepDecision.Locked:
                    Debug.Log("[Sleep] bed_locked: the bed refuses.", this);
                    StorySignalLog.RaiseSystem(SleepRules.SignalRefused);
                    break;
                case SleepDecision.TooEarly:
                    Debug.Log(free
                        ? $"[Sleep] {StoryClock.Format(Hour)} is outside the Day 3 sleep window ({SleepRules.FreeWindowLabel})."
                        : $"[Sleep] {StoryClock.Format(Hour)} is too early to sleep (22:00, or set sleep.allowed).", this);
                    StorySignalLog.RaiseSystem(SleepRules.SignalTooEarly);
                    break;
                case SleepDecision.Held:
                    Debug.Log("[Sleep] sleep.hold: lying in bed, waiting for the story (sleep:request).", this);
                    break;
                case SleepDecision.Sleep:
                    Begin(forced);
                    break;
            }
            return decision;
        }

        /// <summary>
        /// G: the bed has no "got up" signal. A refused grab must not leave player_in_bed true (Day 2 return / bedtime check
        /// would think the player is lying down). One frame later, so the director's own record of the signal comes first.
        /// </summary>
        IEnumerator ClearInBedNextFrame()
        {
            yield return null;
            var board = Board;
            if (board != null && !IsSleeping) board.SetSystem(SignalMemory.PlayerInBedKey, StoryValue.From(false));
        }

        bool afterDeath;

        /// <summary>
        /// D3-A (D-05): the Tea death = a sleep (no window check): eyes close, clock to the next 08:30 (day service),
        /// WakeSpawn, she is warped to bed_side while still black. False when a sleep transition already runs.
        /// </summary>
        public bool SleepAfterDeath()
        {
            if (IsSleeping) return false;
            afterDeath = true;
            Begin(true);
            return true;
        }

        void Begin(bool forced)
        {
            IsSleeping = true;
            Debug.Log($"[Sleep] {(forced ? "sleep:request" : "player_in_bed")} at {StoryClock.Format(Hour)}: eyes closing.", this);
            StorySignalLog.RaiseSystem(SignalMemory.SignalSleepStart);
            var eye = FindEye();
            if (eye == null || !eye.TryPlay(WhileClosed, OnEyesOpen))
            {
                Debug.LogWarning("[Sleep] No eye transition could play; sleeping without the fade.", this);
                StartCoroutine(WithoutFade());
            }
        }

        IEnumerator WithoutFade()
        {
            yield return WhileClosed();
            OnEyesOpen(true);
        }

        IEnumerator WhileClosed()
        {
            if (vignette != null) vignette.Clear(0f);
            float from = Hour;
            if (GameClock.I != null) GameClock.I.JumpTo(SleepRules.WakeHour, 0f);
            // D3-A: the day service settles the 08:00 this jump passed (once; no more "day + 1" here).
            if (director != null) director.ObserveDay();
            var board = Board;
            Debug.Log($"[Sleep] {StoryClock.Format(from)} -> {StoryClock.Format(SleepRules.WakeHour)}, day {(board != null ? board.GetInt(SleepRules.DayKey, 1) : 0)}.", this);
            MovePlayerToWakeSpawn();
            if (afterDeath)
            {
                afterDeath = false;
                // D-05 Tea: she is already standing by the bed when the eyes open (react_good_morning also warps her).
                if (director != null && director.actor != null) director.actor.WarpToPoint("bed_side", true, FarmSide.Story.WarpReason.DeathReset);
            }
            double until = Time.realtimeSinceStartupAsDouble + blackSeconds;
            while (Time.realtimeSinceStartupAsDouble < until) yield return null;
            // O1: she greets the player in the new day's outfit; give a slow load up to 3 s more of black.
            until += 3.0;
            while (NpcOutfit.BlackSyncPending && Time.realtimeSinceStartupAsDouble < until) yield return null;
            // Still black: the good-morning reaction may warp her next to the bed before the eyes open.
            StorySignalLog.RaiseSystem(SignalMemory.SignalAwake);
            yield return null;
            yield return null;
        }

        void OnEyesOpen(bool success)
        {
            IsSleeping = false;
            Debug.Log($"[Sleep] eyes open{(success ? "" : " (transition reported a problem)")}.", this);
        }

        void MovePlayerToWakeSpawn()
        {
            try
            {
                var marker = MenuFarmSpawn.FindDay1Marker(null);
                if (marker == null) { Debug.LogWarning("[Sleep] No WakeSpawn marker; the player stays where they are.", this); return; }
                TeleportPlayer(marker);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Sleep] Could not move the player to WakeSpawn: " + e.Message, this);
            }
        }

        /// <summary>XR rig (FinalePlayer) or the desktop test player to a marker's position / facing.</summary>
        public static void TeleportPlayer(Transform marker)
        {
            if (marker == null) return;
            if (!FinalePlayer.TeleportTo(marker.position, marker.forward))
            {
                var desktop = FindAnyObjectByType<DesktopTestPlayer>();
                if (desktop != null) desktop.Teleport(marker.position, marker.eulerAngles.y);
            }
        }

        /// <summary>
        /// D3-A: the player to a StoryPoints marker by id (e.g. PlayerSpawns/Chase1_Checkpoint). Prefers a configured
        /// StoryPointPlacement, falls back to a GameObject of that name. False when none is found.
        /// </summary>
        public static bool TeleportPlayerToPoint(string pointId)
        {
            Transform marker = null;
            foreach (var p in FindObjectsByType<StoryPointPlacement>(FindObjectsSortMode.None))
                if (p != null && p.PointId == pointId && p.isActiveAndEnabled) { marker = p.transform; break; }
            if (marker == null)
            {
                var go = GameObject.Find(pointId);
                if (go != null) marker = go.transform;
            }
            if (marker == null) return false;
            TeleportPlayer(marker);
            Debug.Log($"[Sleep] player moved to '{pointId}'.");
            return true;
        }

        /// <summary>The menu's eye transition when it is usable, else an own one (created once) with the same fade material.</summary>
        VrEyeTransition FindEye()
        {
            foreach (var e in FindObjectsByType<VrEyeTransition>(FindObjectsSortMode.None))
                if (e != ownEye && e.isActiveAndEnabled && !e.IsRunning) return e;
            if (ownEye != null) return ownEye;

            var go = new GameObject("Sleep Eye Transition");
            go.transform.SetParent(transform, false);
            var fader = go.AddComponent<ScreenFader>();
            foreach (var other in FindObjectsByType<ScreenFader>(FindObjectsSortMode.None))
                if (other != fader && other.fadeMaterial != null) { fader.fadeMaterial = other.fadeMaterial; fader.config = other.config; break; }
            if (fader.fadeMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    fader.fadeMaterial = new Material(shader) { name = "Sleep Fade (runtime)" };
                    ScreenFader.MakeTransparent(fader.fadeMaterial);
                }
            }
            ownEye = go.AddComponent<VrEyeTransition>();
            ownEye.Configure(fader, closeSeconds, openSeconds, 30f);
            return ownEye;
        }

        DrowsyVignette Vignette()
        {
            if (vignette == null) vignette = new GameObject("Drowsy Vignette").AddComponent<DrowsyVignette>();
            return vignette;
        }
    }

    /// <summary>
    /// B2: darkened view edges for "vision:drowsy" — a quad with a procedural radial alpha mask just in front of the main
    /// camera (seen by both eyes, drawn on top, no depth test). Strength ramps up over the given seconds.
    /// </summary>
    public sealed class DrowsyVignette : MonoBehaviour
    {
        const float Distance = 0.15f;
        GameObject quad;
        Material material;
        Texture2D mask;
        Camera attachedTo;
        float strength, target, rate;

        public float Strength => strength;

        public void Begin(float seconds, float max)
        {
            target = Mathf.Clamp01(max);
            rate = target / Mathf.Max(0.1f, seconds);
            enabled = true;
        }

        public void Clear(float seconds)
        {
            target = 0f;
            rate = seconds <= 0f ? 1000f : Mathf.Max(strength, 0.01f) / seconds;
            if (seconds <= 0f) Apply(0f);
        }

        void LateUpdate()
        {
            strength = Mathf.MoveTowards(strength, target, rate * Time.unscaledDeltaTime);
            Apply(strength);
        }

        void Apply(float s)
        {
            strength = s;
            if (s <= 0.001f)
            {
                if (quad != null) quad.SetActive(false);
                return;
            }
            if (!Ensure()) return;
            quad.SetActive(true);
            var c = new Color(1f, 1f, 1f, s);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", c);
            material.color = c;
        }

        bool Ensure()
        {
            var cam = FinalePlayer.Camera;
            if (cam == null) return false;
            if (quad != null && attachedTo == cam) return true;
            if (quad != null) Destroy(quad);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
                if (shader == null) return false;
                material = new Material(shader) { name = "Drowsy Vignette (runtime)" };
                ScreenFader.MakeTransparent(material);
                mask = MakeMask(64);
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", mask);
                material.mainTexture = mask;
            }
            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "DrowsyVignette";
            Destroy(quad.GetComponent<Collider>());
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            float d = Mathf.Max(Distance, cam.nearClipPlane + 0.02f);
            quad.transform.SetParent(cam.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, d);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(d * 3.2f, d * 3.2f, 1f);
            attachedTo = cam;
            return true;
        }

        /// <summary>Black with alpha rising from the centre (clear up to 35 % of the half size) to the edges.</summary>
        static Texture2D MakeMask(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DrowsyMask" };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.8f, r));
                    pixels[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        void OnDestroy()
        {
            if (quad != null) Destroy(quad);
            if (material != null) Destroy(material);
            if (mask != null) Destroy(mask);
        }
    }
}
