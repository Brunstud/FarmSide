using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-C: red glowing eyes while she hunts. Two tiny unlit red spheres follow the Humanoid LeftEye / RightEye bones (no
    /// bones: the Head bone plus a local offset, warned once). No real-time light (Quest): an unlit HDR colour, faded in and
    /// out in <see cref="fadeSeconds"/> by colour and scale on this component's own material instance (shared materials are
    /// never touched). On: chase:start. Off: chase:end and finale:gate_unlocked. Public <see cref="SetGlow"/> for anything else.
    /// Added to the NPC root at run time by MainLineCoordinator.Attach (no prefab change).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NpcEyeGlow : MonoBehaviour
    {
        public NpcActor actor;
        [Header("Look")]
        public Color color = new Color(1f, 0.04f, 0.02f, 1f);
        [Tooltip("HDR multiplier of the colour (above 1 blooms when the camera has Bloom).")]
        [Min(0.1f)] public float intensity = 3f;
        [Tooltip("Sphere radius in metres at full glow (about 1.2 cm).")]
        [Min(0.001f)] public float radius = 0.012f;
        [Tooltip("Metres in front of the eye bone along her forward direction (keeps the sphere off the eye mesh: no Z-fighting).")]
        public float forwardOffset = 0.012f;
        [Min(0.01f)] public float fadeSeconds = 0.3f;
        [Header("No eye bones: Head bone + offset (right / up / forward in her own axes, metres)")]
        public Vector3 headFallbackOffset = new Vector3(0.032f, 0.085f, 0.09f);

        Transform left, right, head;
        Animator boundTo;
        Transform leftSphere, rightSphere;
        Material material;
        float level, target, nextResolve;
        bool warnedFallback, usingHead;

        public bool Glowing => target > 0.5f;

        public static NpcEyeGlow Attach(NpcDirector director)
        {
            if (director == null || director.actor == null) return null;
            var go = director.actor.gameObject;
            if (!go.TryGetComponent<NpcEyeGlow>(out var glow)) glow = go.AddComponent<NpcEyeGlow>();
            glow.actor = director.actor;
            return glow;
        }

        public void SetGlow(bool on) => target = on ? 1f : 0f;

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            Hide();
        }

        void OnDestroy()
        {
            if (leftSphere != null) Destroy(leftSphere.gameObject);
            if (rightSphere != null) Destroy(rightSphere.gameObject);
            if (material != null) Destroy(material);
        }

        void OnSignal(string signal)
        {
            if (signal == ChaseTask.SignalStart) SetGlow(true);
            else if (signal == ChaseTask.SignalEnd || signal == MainLineCoordinator.SignalGateUnlocked) SetGlow(false);
        }

        void LateUpdate()
        {
            if (level <= 0f && target <= 0f) return;
            level = Mathf.MoveTowards(level, target, Time.deltaTime / fadeSeconds);
            if (level <= 0f) { Hide(); return; }
            if (!Resolve()) return;
            EnsureSpheres();
            if (leftSphere == null) return;

            Vector3 fwd = actor != null ? Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized : transform.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = transform.forward;
            Vector3 up = Vector3.up, side = Vector3.Cross(up, fwd);
            if (usingHead)
            {
                Vector3 centre = head.position + up * headFallbackOffset.y + fwd * headFallbackOffset.z;
                leftSphere.position = centre - side * headFallbackOffset.x;
                rightSphere.position = centre + side * headFallbackOffset.x;
            }
            else
            {
                leftSphere.position = left.position + fwd * forwardOffset;
                rightSphere.position = right.position + fwd * forwardOffset;
            }
            float d = radius * 2f * level;   // fade by scale and by colour
            leftSphere.localScale = rightSphere.localScale = new Vector3(d, d, d);
            Color c = color * (intensity * level);
            c.a = 1f;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", c);
            if (material.HasProperty("_Color")) material.SetColor("_Color", c);
            leftSphere.gameObject.SetActive(true);
            rightSphere.gameObject.SetActive(true);
        }

        void Hide()
        {
            level = 0f;
            if (leftSphere != null) leftSphere.gameObject.SetActive(false);
            if (rightSphere != null) rightSphere.gameObject.SetActive(false);
        }

        /// <summary>The VRM is loaded at run time: look for the bones again (once a second) until they exist.</summary>
        bool Resolve()
        {
            var anim = actor != null && actor.motor != null ? actor.motor.animator : null;
            if (anim != boundTo) { boundTo = anim; left = right = head = null; usingHead = false; }
            if (left != null && right != null) return true;
            if (head != null && usingHead && Time.time < nextResolve) return true;
            if (Time.time < nextResolve) return false;
            nextResolve = Time.time + 1f;
            if (anim == null || !anim.isHuman) return false;
            left = anim.GetBoneTransform(HumanBodyBones.LeftEye);
            right = anim.GetBoneTransform(HumanBodyBones.RightEye);
            if (left != null && right != null) { usingHead = false; return true; }
            left = right = null;
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) return false;
            usingHead = true;
            if (!warnedFallback)
            {
                warnedFallback = true;
                Debug.LogWarning("[D3] NpcEyeGlow: no LeftEye / RightEye bones in the humanoid avatar; using the Head bone + offset (tune 'Head Fallback Offset').", this);
            }
            return true;
        }

        void EnsureSpheres()
        {
            if (leftSphere != null && rightSphere != null && material != null) return;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            if (shader == null) { Debug.LogWarning("[D3] NpcEyeGlow: no unlit shader found; no glow.", this); enabled = false; return; }
            material = new Material(shader) { name = "NpcEyeGlow (instance)" };
            leftSphere = MakeSphere("EyeGlow_L");
            rightSphere = MakeSphere("EyeGlow_R");
        }

        Transform MakeSphere(string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }
    }
}
