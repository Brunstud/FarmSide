using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// One-shot direct feedback for an interaction: a spatial sound, a particle burst and a
    /// short eased "punch" of a transform. Any of the three can be left empty.
    /// </summary>
    public class FeedbackPlayer : MonoBehaviour
    {
        [Header("Sound")]
        public AudioSource source;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Range(0f, 0.5f)] public float pitchJitter = 0.08f;

        [Header("Particles")]
        public ParticleSystem particles;
        public int burstCount = 12;

        [Header("Motion ease")]
        public Transform punchTarget;
        public float punchAmount = 0.15f;
        public float punchTime = 0.3f;

        Vector3 baseScale;
        float punchT = 1f;
        bool hasBase;

        public void Play()
        {
            PlayAt(particles != null ? particles.transform.position : transform.position);
        }

        /// <summary>Plays the feedback with the particle burst moved to a world position.</summary>
        public void PlayAt(Vector3 worldPosition)
        {
            if (source != null && clips != null && clips.Length > 0)
            {
                var clip = clips[Random.Range(0, clips.Length)];
                if (clip != null)
                {
                    source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
                    source.PlayOneShot(clip, volume);
                }
            }
            if (particles != null)
            {
                particles.transform.position = worldPosition;
                particles.Emit(burstCount);
            }
            if (punchTarget != null)
            {
                if (!hasBase) { baseScale = punchTarget.localScale; hasBase = true; }
                punchT = 0f;
            }
        }

        void Update()
        {
            if (punchTarget == null || punchT >= 1f) return;
            punchT = Mathf.Min(1f, punchT + Time.deltaTime / Mathf.Max(0.01f, punchTime));
            punchTarget.localScale = baseScale * (1f + punchAmount * Ease.Punch(punchT));
            if (punchT >= 1f) punchTarget.localScale = baseScale;
        }
    }
}
