using System.Collections;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// A door of light: an opaque glowing plane filling the doorway (FarmSide/Finale/Glow shader: unlit, not fogged,
    /// so it reads the same at any distance in the black fog) plus a small point light. You never see what is behind it.
    ///   Exit door (cold white, isReturnDoor = false): lit from the start.
    ///   Return door (warm amber, isReturnDoor = true): the entrance is an ordinary open doorway until
    ///     <see cref="LightUp"/> - plane and light fade from 0 to their target, a low hum plays, and the blocker closes
    ///     the doorway for good (from then on the entrance is an ending, not the way to the basement).
    /// Both doors share size, glow intensity and light settings (FinaleConfig); only the colour differs.
    /// </summary>
    public class GlowDoor : MonoBehaviour
    {
        public FinaleConfig config;
        public bool isReturnDoor;
        public Renderer glow;
        public Light doorLight;
        [Tooltip("Solid collider in the doorway, enabled once the door is lit.")]
        public Collider blocker;
        [Tooltip("Placeholder hum when the return door lights up (clip: FinaleConfig.returnHumClip).")]
        public AudioSource audioSource;
        internal FinaleAudio audioHub;

        public bool IsLit { get; private set; }
        public bool IsLighting { get; private set; }
        public float Level { get; private set; }

        Material instance;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        Color DoorColor => config == null ? Color.white : (isReturnDoor ? config.returnDoorColor : config.exitDoorColor);

        void Awake()
        {
            if (glow != null)
            {
                instance = glow.material;   // own copy: the level animates per door
                instance.name = name + " (glow)";
            }
            if (isReturnDoor) SetLevel(0f);
            else
            {
                SetLevel(1f);
                IsLit = true;
            }
        }

        void OnDestroy()
        {
            if (instance != null) Destroy(instance);
        }

        /// <summary>Fade the door in over the given seconds (return door: also the hum and the blocker).</summary>
        public void LightUp(float seconds)
        {
            if (IsLit || IsLighting) return;
            StartCoroutine(LightRoutine(seconds));
        }

        /// <summary>Lit immediately (after a death the entrance is already the warm door).</summary>
        public void SetLitImmediate()
        {
            if (IsLit) return;
            if (!IsLighting && audioHub != null && audioHub.config != null) PlayActivation();
            StopAllCoroutines();
            IsLighting = false;
            IsLit = true;
            if (blocker != null) blocker.enabled = true;
            SetLevel(1f);
            Debug.Log($"[Finale] {name} lit (immediate)", this);
        }

        IEnumerator LightRoutine(float seconds)
        {
            IsLighting = true;
            if (blocker != null) blocker.enabled = true;
            PlayActivation();
            Debug.Log($"[Finale] {name} lighting up ({seconds:0.0} s)", this);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetLevel(Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            SetLevel(1f);
            IsLighting = false;
            IsLit = true;
            Debug.Log($"[Finale] {name} lit", this);
        }

        /// <summary>0 = an ordinary dark doorway (plane hidden, light off) .. 1 = full glow.</summary>
        void SetLevel(float k)
        {
            Level = k;
            bool show = k > 0f || IsLighting;
            if (glow != null)
            {
                glow.enabled = show || !isReturnDoor;
                SetGlowMultiplier(1f);
            }
            if (doorLight != null)
            {
                doorLight.color = DoorColor;
                doorLight.range = config != null ? Mathf.Min(config.doorLightRange, 3.5f) : 3f;
                doorLight.intensity = k * (config != null ? config.doorLightIntensity : 1.2f);
                doorLight.enabled = k > 0.001f;
            }
            if (blocker != null && !IsLighting && !IsLit) blocker.enabled = !isReturnDoor;
        }

        internal void SetGlowMultiplier(float multiplier)
        {
            if (instance == null) return;
            float intensity = Level * multiplier * (config != null ? config.doorGlowIntensity : 3f);
            if (instance.HasProperty(IntensityId))
            {
                instance.SetColor(BaseColorId, DoorColor);
                instance.SetFloat(IntensityId, intensity);
            }
            else if (instance.HasProperty(BaseColorId))
                instance.SetColor(BaseColorId, DoorColor * intensity);
        }

        void PlayActivation()
        {
            if (audioHub != null && audioHub.config != null) audioHub.Play(audioHub.config.returnDoor, transform);
            else if (audioSource != null && config != null && config.returnHumClip != null)
                audioSource.PlayOneShot(config.returnHumClip);
        }
    }
}
