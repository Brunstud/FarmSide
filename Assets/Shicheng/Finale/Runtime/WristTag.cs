using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    /// <summary>
    /// The player's ribbon name tag on the left wrist (left controller). Shows CopyRegistry.CurrentName with a faint
    /// glow, so it can be read in total darkness by raising the left hand.
    ///   - Attach(): shown from the start when FinaleConfig.wristTagShowFromStart, otherwise on GameEvents
    ///     "wrist_tag:attach" (later: the NPC story ties it on the player on day 1).
    ///   - SetName(name, animated): after a death the text scrambles for tagGlitchSeconds, then shows the new name (click).
    ///   - RemoveAnimated(): slides off the hand and fades out; also on GameEvents "wrist_tag:remove" (the return ending
    ///     story: she unties your ribbon). Raised by the story system, never by the finale itself.
    /// </summary>
    public class WristTag : MonoBehaviour
    {
        public const string SignalAttach = "wrist_tag:attach";
        public const string SignalRemove = "wrist_tag:remove";

        public FinaleConfig config;
        public CopyRegistry registry;
        [Tooltip("Placeholder click when the name changes (clip: FinaleConfig.tagClickClip).")]
        public AudioSource audioSource;
        internal FinaleAudio audioHub;

        public bool IsAttached => holder != null && !removing;
        public bool IsRemoved { get; private set; }
        public string ShownName { get; private set; } = "";

        Transform holder;
        NameTag visual;
        Coroutine attachRoutine, glitchRoutine;
        bool removing;
        LineRenderer restartRing;

        void OnEnable() => GameEvents.OnEvent += OnGameEvent;
        void OnDisable()
        {
            GameEvents.OnEvent -= OnGameEvent;
            SetRestartProgress(0f);
        }

        void OnDestroy()
        {
            if (restartRing != null) Destroy(restartRing.gameObject);
            if (holder != null) Destroy(holder.gameObject);
        }

        void Start()
        {
            if (config != null && config.wristTagShowFromStart) Attach();
        }

        void OnGameEvent(string id)
        {
            if (id == SignalRemove) RemoveAnimated();
            else if (id == SignalAttach) Attach();
        }

        /// <summary>Tie the tag on the left wrist (waits until the XR rig and its left controller exist).</summary>
        public void Attach()
        {
            if (IsAttached || attachRoutine != null) return;
            IsRemoved = false;
            attachRoutine = StartCoroutine(AttachWhenReady());
        }

        IEnumerator AttachWhenReady()
        {
            bool warned = false;
            while (true)
            {
                var controller = FinalePlayer.FindController(InteractorHandedness.Left);
                if (controller != null)
                {
                    Build(controller);
                    break;
                }
                if (!warned && Time.timeSinceLevelLoad > 5f)
                {
                    warned = true;
                    Debug.LogWarning("[Finale] wrist tag: no left controller under an XR Origin yet; still waiting.", this);
                }
                yield return new WaitForSeconds(0.5f);
            }
            attachRoutine = null;
        }

        void Build(Transform controller)
        {
            var go = new GameObject("WristTag");
            holder = go.transform;
            holder.SetParent(controller, false);
            holder.localPosition = config != null ? config.wristTagLocalPosition : new Vector3(0f, -0.03f, -0.11f);
            holder.localRotation = Quaternion.Euler(config != null ? config.wristTagLocalEuler : Vector3.zero);
            ShownName = registry != null ? registry.CurrentName : "";
            visual = NameTag.Build(holder, config, ShownName, true);
            removing = false;
            Debug.Log($"[Finale] wrist tag tied on the left hand: {ShownName}", this);
        }

        /// <summary>Show a name; animated = scramble first (after a death).</summary>
        public void SetName(string displayName, bool animated)
        {
            ShownName = displayName ?? "";
            if (visual == null || visual.Text == null) return;
            if (glitchRoutine != null) StopCoroutine(glitchRoutine);
            glitchRoutine = null;
            if (!animated)
            {
                visual.Text.text = ShownName;
                return;
            }
            glitchRoutine = StartCoroutine(Glitch(ShownName));
        }

        IEnumerator Glitch(string target)
        {
            PlayClick();
            float seconds = config != null ? config.tagGlitchSeconds : 1f;
            string chars = config != null && !string.IsNullOrEmpty(config.tagGlitchCharacters) ? config.tagGlitchCharacters : "#%&@$*";
            var sb = new StringBuilder();
            int length = Mathf.Max(3, target.Length);
            for (float t = 0f; t < seconds; t += 0.06f)
            {
                sb.Clear();
                // Settle from left to right during the second half.
                int settled = t > seconds * 0.5f ? Mathf.FloorToInt((t - seconds * 0.5f) / (seconds * 0.5f) * target.Length) : 0;
                for (int i = 0; i < length; i++)
                    sb.Append(i < settled && i < target.Length ? target[i] : chars[Random.Range(0, chars.Length)]);
                if (visual != null && visual.Text != null) visual.Text.text = sb.ToString();
                yield return new WaitForSeconds(0.06f);
            }
            if (visual != null && visual.Text != null) visual.Text.text = target;
            PlayClick();
            glitchRoutine = null;
        }

        /// <summary>The ribbon slides off the hand and fades out (then the tag is gone).</summary>
        public void RemoveAnimated()
        {
            if (holder == null || removing) return;
            removing = true;
            StartCoroutine(RemoveRoutine());
        }

        IEnumerator RemoveRoutine()
        {
            Debug.Log("[Finale] wrist tag removed", this);
            Transform t = holder;
            t.SetParent(null, true);
            float seconds = config != null ? config.tagRemoveSeconds : 1.2f;
            Vector3 start = t.position;
            Vector3 slide = t.forward * 0.14f;   // off over the hand
            Vector3 scale = t.localScale;
            for (float e = 0f; e < seconds; e += Time.deltaTime)
            {
                float k = e / seconds;
                float slideK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.45f));
                float fall = k > 0.35f ? (k - 0.35f) * (k - 0.35f) * 0.9f : 0f;
                t.position = start + slide * slideK + Vector3.down * fall;
                float fade = 1f - Mathf.Clamp01((k - 0.4f) / 0.6f);
                t.localScale = scale * Mathf.Lerp(0.2f, 1f, fade);
                if (visual != null && visual.Text != null) visual.Text.alpha = fade;
                yield return null;
            }
            Destroy(t.gameObject);
            holder = null;
            visual = null;
            removing = false;
            IsRemoved = true;
        }

        public void SetRestartProgress(float progress)
        {
            if (progress <= 0f)
            {
                if (restartRing != null) restartRing.enabled = false;
                return;
            }
            if (config == null || config.tagGlowMaterial == null) return;
            Transform parent = IsAttached ? holder : FinalePlayer.FindController(InteractorHandedness.Left);
            if (parent == null) return;

            if (restartRing == null)
            {
                restartRing = new GameObject("Restart Progress").AddComponent<LineRenderer>();
                restartRing.useWorldSpace = false;
                restartRing.sharedMaterial = config.tagGlowMaterial;
                restartRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                restartRing.receiveShadows = false;
                restartRing.widthMultiplier = config.restartRingWidth;
            }
            if (restartRing.transform.parent != parent)
            {
                restartRing.transform.SetParent(parent, false);
                var offset = config.restartRingOffset;
                var rotation = IsAttached ? Quaternion.identity : Quaternion.Euler(config.wristTagLocalEuler);
                var position = IsAttached ? offset : config.wristTagLocalPosition + rotation * offset;
                restartRing.transform.SetLocalPositionAndRotation(position, rotation);
            }

            int segments = Mathf.Max(3, config.restartRingSegments);
            int count = Mathf.Max(2, Mathf.CeilToInt(segments * progress) + 1);
            restartRing.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * Mathf.Min(i / (float)segments, progress);
                restartRing.SetPosition(i, new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f) * config.restartRingRadius);
            }
            restartRing.enabled = true;
        }

        void PlayClick()
        {
            if (audioHub != null && audioHub.config != null)
            {
                audioHub.Play(audioHub.config.tagClick, holder != null ? holder : transform);
                return;
            }
            if (audioSource == null || config == null || config.tagClickClip == null) return;
            if (holder != null) audioSource.transform.position = holder.position;
            audioSource.PlayOneShot(config.tagClickClip);
        }
    }
}
