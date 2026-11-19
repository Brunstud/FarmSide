using System.Collections;
using TMPro;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// Invisible box in the entry doorway (BoxCollider, no renderer): blocks the CharacterController while the player
    /// holds no flashlight (<see cref="FlashlightBeam.HeldAny"/> false). It only switches on while the camera is outside
    /// the room (local z below the doorway), so a player inside is never trapped.
    /// Bumping into it (camera closer than tooDarkDistance while it is on): a quiet placeholder sound and a very faint
    /// line in front of the camera (FinaleConfig.tooDarkText, default "……太黑了。"; empty = off) for tooDarkSeconds,
    /// then a fade; at most once every tooDarkCooldown seconds.
    /// </summary>
    public class EntryBarrier : MonoBehaviour
    {
        public FinaleConfig config;
        [Tooltip("Finale_Root (room space).")]
        public Transform roomRoot;
        public BoxCollider barrier;
        [Tooltip("Placeholder bump sound (clip: FinaleConfig.tooDarkClip), placed at the barrier.")]
        public AudioSource audioSource;

        public bool IsBlocking => barrier != null && barrier.enabled;

        TextMeshPro text;
        Coroutine routine;
        float nextHintAt;

        void Awake()
        {
            if (barrier == null) barrier = GetComponent<BoxCollider>();
            if (barrier != null) barrier.isTrigger = false;
        }

        void Update()
        {
            if (barrier == null || config == null) return;
            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            Vector3 head = cam.transform.position;
            float localZ = roomRoot != null ? roomRoot.InverseTransformPoint(head).z : head.z;
            float t = config.wallThickness;

            bool held = FlashlightBeam.HeldAny;
            if (held) barrier.enabled = false;
            else if (localZ < -t - 0.05f) barrier.enabled = true;   // outside: block
            else if (localZ > 0.05f) barrier.enabled = false;       // inside: never trap the player

            if (barrier.enabled && Time.time >= nextHintAt && DistanceTo(head) < config.tooDarkDistance) Hint();
        }

        float DistanceTo(Vector3 world)
        {
            Vector3 closest = barrier.ClosestPoint(world);
            return Vector3.Distance(closest, world);
        }

        void Hint()
        {
            nextHintAt = Time.time + config.tooDarkCooldown;
            if (audioSource != null && config.tooDarkClip != null) audioSource.PlayOneShot(config.tooDarkClip);
            if (string.IsNullOrEmpty(config.tooDarkText)) return;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(ShowLine());
        }

        IEnumerator ShowLine()
        {
            var cam = FinalePlayer.Camera;
            if (cam == null) yield break;
            if (text == null)
            {
                text = FinaleText.Create(transform, "TooDark", config, config.tooDarkText, config.tooDarkFontSize,
                    config.tooDarkColor, false, TextAlignmentOptions.Center, new Vector2(3f, 0.6f));
            }
            text.text = config.tooDarkText;
            text.color = config.tooDarkColor;
            Vector3 pos = cam.transform.position + FinalePlayer.FlatForward * config.tooDarkTextDistance + Vector3.up * config.tooDarkHeightOffset;
            text.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - cam.transform.position));
            text.gameObject.SetActive(true);
            text.alpha = config.tooDarkColor.a;
            Debug.Log("[Finale] too dark: " + config.tooDarkText, this);

            yield return new WaitForSeconds(config.tooDarkSeconds);
            float fade = Mathf.Max(0.01f, config.tooDarkFadeSeconds);
            float a0 = config.tooDarkColor.a;
            for (float e = 0f; e < fade; e += Time.deltaTime)
            {
                text.alpha = a0 * (1f - e / fade);
                yield return null;
            }
            text.gameObject.SetActive(false);
            routine = null;
        }
    }
}
