using UnityEngine;

namespace Yunfan
{
    // Sound + particles + a little scale bump for an interaction.
    // One-shot: call Play(). Continuous (water, flame, whistle): tick isLoop and call SetLoop().
    public class FeedbackPlayer : MonoBehaviour
    {
        public AudioSource source;
        public AudioClip clip;
        public float volume = 0.8f;
        public ParticleSystem particles;
        public int burstCount = 10;
        public Transform punchTarget;
        public float punchAmount = 0.15f;

        public bool isLoop;
        public Light glow;
        public float glowIntensity = 1.5f;

        Vector3 baseScale;
        float punch = 1f, level;
        bool on;

        void Awake()
        {
            if (punchTarget != null) baseScale = punchTarget.localScale;
            if (!isLoop) return;
            if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (glow != null) glow.intensity = 0f;
            if (source != null)
            {
                source.clip = clip;
                source.loop = true;
                source.volume = 0f;
            }
        }

        public void Play() { PlayAt(transform.position); }

        public void PlayAt(Vector3 position)
        {
            if (source != null && clip != null)
            {
                source.pitch = Random.Range(0.92f, 1.08f);
                source.PlayOneShot(clip, volume);
            }
            if (particles != null)
            {
                particles.transform.position = position;
                particles.Emit(burstCount);
            }
            if (punchTarget != null) punch = 0f;
        }

        public void SetLoop(bool value)
        {
            if (value == on) return;
            on = value;
            if (particles != null)
            {
                if (on) particles.Play(true);
                else particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (on && source != null && !source.isPlaying) source.Play();
        }

        void Update()
        {
            if (punch < 1f)
            {
                punch = Mathf.Min(1f, punch + Time.deltaTime / 0.3f);
                // quick up, slow settle
                float bump = Mathf.Sin(punch * Mathf.PI) * (1f - punch);
                punchTarget.localScale = baseScale * (1f + punchAmount * bump);
            }
            if (!isLoop) return;
            level = Mathf.MoveTowards(level, on ? 1f : 0f, Time.deltaTime * 4f);
            if (glow != null) glow.intensity = glowIntensity * level;
            if (source == null) return;
            source.volume = volume * level;
            if (level <= 0f && source.isPlaying) source.Stop();
        }
    }
}
