using Unity.XR.CoreUtils;
using UnityEngine;

namespace FarmSide.Comfort
{
    /// <summary>
    /// I-B: comfort vignette. While the player is moved ARTIFICIALLY (thumbstick walk, smooth / snap turn, teleport, climb,
    /// grab move, story warps) a dark ring closes in from the edge of the view; it opens again when the motion stops.
    /// Real head / body movement never triggers it.
    ///
    /// How motion is measured: the XR Origin ROOT, not the head. Each frame the head's world position is predicted from last
    /// frame's head position in rig space under the root's new pose: that is the part of the head's motion caused by the rig
    /// alone (a smooth turn around the camera therefore reads as ~0 m/s, a head shake or lean as 0). Speed is horizontal
    /// (gravity is not "movement"); yaw rate comes from the root's yaw. A one-frame jump (teleport > <see cref="teleportJump"/> m,
    /// snap turn > <see cref="snapTurnDegrees"/>) gives a short pulse instead of a speed.
    ///
    /// The mask is a quad parented to Camera.main, <see cref="maskDistance"/> m ahead, shader FarmSide/FovRestriction
    /// (radial alpha from the per-eye view direction: same in both eyes under Single Pass Instanced). Strength comes from
    /// <see cref="ComfortSettings.FovRestriction"/> (Menu Settings); 0 = the quad is switched off (not rendered, no work).
    /// No scene change: the component creates itself after the first scene load (DontDestroyOnLoad) and re-parents the mask
    /// whenever Camera.main changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FovRestrictor : MonoBehaviour
    {
        public const string ShaderName = "FarmSide/FovRestriction";

        [Header("Triggers")]
        [Tooltip("Rig speed above this (m/s, horizontal) starts closing the view. Thumbstick walking is ~1-2 m/s.")]
        [Min(0f)] public float speedThreshold = 0.2f;
        [Tooltip("Rig speed above threshold + this reaches the full effect (m/s).")]
        [Min(0.05f)] public float speedRange = 1f;
        [Tooltip("Rig yaw rate above this (deg/s) starts closing the view (smooth turn).")]
        [Min(0f)] public float yawRateThreshold = 20f;
        [Tooltip("Rig yaw rate above threshold + this reaches the full effect (deg/s).")]
        [Min(1f)] public float yawRateRange = 60f;
        [Tooltip("A one-frame rig move longer than this (m) counts as a teleport / warp: short pulse.")]
        [Min(0.1f)] public float teleportJump = 0.75f;
        [Tooltip("A one-frame rig yaw change larger than this (deg) counts as a snap turn: short pulse.")]
        [Min(1f)] public float snapTurnDegrees = 20f;
        [Tooltip("How closed the view gets on a pulse (0..1 of the full effect).")]
        [Range(0f, 1f)] public float pulseAmount = 0.7f;

        [Header("Timing")]
        [Min(0.01f)] public float closeSeconds = 0.15f;
        [Min(0.01f)] public float openSeconds = 0.4f;

        [Header("Look (half-angles from the view axis, degrees)")]
        [Tooltip("Aperture with no restriction. Beyond the headset's field of view, so nothing shows.")]
        [Range(60f, 89f)] public float openDegrees = 85f;
        [Tooltip("Aperture at full effect with strength 1 (the 'aperture floor'). Quest eyes see roughly +-50 deg.")]
        [Range(15f, 80f)] public float floorDegrees = 35f;
        [Tooltip("Soft edge width inside the aperture (degrees).")]
        [Range(1f, 40f)] public float featherDegrees = 20f;
        public Color maskColor = Color.black;
        [Tooltip("Distance of the mask quad in front of the camera (m). Kept beyond the camera's near clip plane.")]
        [Min(0.1f)] public float maskDistance = 0.3f;
        [Tooltip("Mask quad width / height (m); at 0.3 m, 2 m covers +-73 degrees.")]
        [Min(0.5f)] public float maskSize = 2f;

        static FovRestrictor instance;
        static bool suppressedByOthers;
        static readonly int InnerId = Shader.PropertyToID("_Inner");
        static readonly int OuterId = Shader.PropertyToID("_Outer");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Other systems (story-locked movement) can hold the mask off by setting this true; reset it when done.</summary>
        public static bool Suppress { set => suppressedByOthers = value; }

        /// <summary>0..1 how closed the view is right now (for debugging).</summary>
        public float Amount => amount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; suppressedByOthers = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => GetOrAdd();

        public static FovRestrictor GetOrAdd()
        {
            if (instance != null) return instance;
            var go = new GameObject("Shicheng FOV Restrictor");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FovRestrictor>();
            return instance;
        }

        Camera cam;
        Transform root;
        GameObject mask;
        MeshRenderer maskRenderer;
        Material material;
        Mesh mesh;
        Vector3 prevLocalHead, prevHeadWorld;
        float prevYaw, amount, pulse;
        bool havePrev, shaderMissing;

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (mask != null) Destroy(mask);
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
            if (instance == this) instance = null;
            ComfortSettings.Save();
        }

        void OnApplicationPause(bool paused) { if (paused) ComfortSettings.Save(); }
        void OnApplicationQuit() => ComfortSettings.Save();

        void LateUpdate()
        {
            if (shaderMissing) return;
            float strength = ComfortSettings.FovRestriction;
            if (strength <= 0.001f)
            {
                // Off: no mask, no measuring.
                amount = 0f;
                havePrev = false;
                SetMaskVisible(false);
                return;
            }
            if (!EnsureCamera() || !EnsureMask()) return;

            float dt = Time.unscaledDeltaTime;
            float target = Measure(dt);
            // Story-locked movement (stargazing), other systems' hold and a paused game keep the view open.
            bool blocked = StargazeTwinkle.Active || suppressedByOthers || Time.timeScale < 0.01f;
            if (blocked) { target = 0f; pulse = 0f; }

            float rate = target > amount ? 1f / closeSeconds : 1f / openSeconds;
            amount = Mathf.MoveTowards(amount, target, rate * dt);
            if (pulse > amount) amount = pulse;   // a pulse closes at once, then opens at the normal speed
            pulse = 0f;

            Apply(strength);
        }

        /// <summary>Target amount (0..1) from the rig's own motion this frame; sets <see cref="pulse"/> on a jump.</summary>
        float Measure(float dt)
        {
            Vector3 headWorld = cam.transform.position;
            Vector3 localHead = root.InverseTransformPoint(headWorld);
            float yaw = root.eulerAngles.y;
            float target = 0f;
            if (havePrev && dt > 1e-4f)
            {
                // Where last frame's head point would be under the root's NEW pose: only the rig's contribution.
                Vector3 rigDelta = root.TransformPoint(prevLocalHead) - prevHeadWorld;
                rigDelta.y = 0f;
                float yawDelta = Mathf.DeltaAngle(prevYaw, yaw);
                if (rigDelta.magnitude > teleportJump || Mathf.Abs(yawDelta) > snapTurnDegrees)
                {
                    pulse = pulseAmount;
                }
                else
                {
                    float speed = rigDelta.magnitude / dt;
                    float rate = Mathf.Abs(yawDelta) / dt;
                    target = Mathf.Max(Mathf.InverseLerp(speedThreshold, speedThreshold + speedRange, speed),
                                       Mathf.InverseLerp(yawRateThreshold, yawRateThreshold + yawRateRange, rate));
                }
            }
            prevLocalHead = localHead;
            prevHeadWorld = headWorld;
            prevYaw = yaw;
            havePrev = true;
            return target;
        }

        void Apply(float strength)
        {
            if (amount < 0.005f) { SetMaskVisible(false); return; }
            float closed = Mathf.Lerp(openDegrees, floorDegrees, strength);   // strongest aperture for this setting
            float outer = Mathf.Lerp(openDegrees, closed, amount);
            float inner = outer - featherDegrees * Mathf.Min(1f, amount * 2f);
            material.SetFloat(OuterId, Mathf.Tan(outer * Mathf.Deg2Rad));
            material.SetFloat(InnerId, Mathf.Tan(Mathf.Max(0f, inner) * Mathf.Deg2Rad));
            material.SetColor(ColorId, maskColor);
            SetMaskVisible(true);
        }

        void SetMaskVisible(bool on)
        {
            if (maskRenderer != null && maskRenderer.enabled != on) maskRenderer.enabled = on;
        }

        bool EnsureCamera()
        {
            var main = Camera.main;
            if (main == null) return false;
            if (main != cam)
            {
                cam = main;
                var origin = cam.GetComponentInParent<XROrigin>();
                root = origin != null ? origin.transform : cam.transform.root;
                havePrev = false;
                if (mask != null)
                {
                    mask.transform.SetParent(cam.transform, false);
                    PlaceMask();
                }
            }
            return true;
        }

        bool EnsureMask()
        {
            if (mask != null) return true;
            var shader = Shader.Find(ShaderName);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning($"[FovRestrictor] Shader '{ShaderName}' not found / unsupported; FOV restriction is disabled for this session.", this);
                shaderMissing = true;
                return false;
            }
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
            material = new Material(shader) { name = "FOV Restriction (runtime)", hideFlags = HideFlags.HideAndDontSave };
            mesh = new Mesh { name = "FOV Restriction Quad", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(4f, 4f, 1f));   // never frustum-culled by a tiny bound
            mesh.UploadMeshData(true);

            mask = new GameObject("FOV Restriction Mask") { hideFlags = HideFlags.DontSave };
            mask.layer = 0;
            mask.AddComponent<MeshFilter>().sharedMesh = mesh;
            maskRenderer = mask.AddComponent<MeshRenderer>();
            maskRenderer.sharedMaterial = material;
            maskRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            maskRenderer.receiveShadows = false;
            maskRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            maskRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            maskRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            maskRenderer.enabled = false;
            mask.transform.SetParent(cam.transform, false);
            PlaceMask();
            return true;
        }

        void PlaceMask()
        {
            float d = Mathf.Max(maskDistance, cam.nearClipPlane * 1.5f + 0.02f);
            mask.transform.localPosition = new Vector3(0f, 0f, d);
            mask.transform.localRotation = Quaternion.identity;
            mask.transform.localScale = new Vector3(maskSize, maskSize, 1f);
        }
    }
}
