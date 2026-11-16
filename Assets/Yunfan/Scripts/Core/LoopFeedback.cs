using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// Continuous feedback that is switched on and off: a looping spatial sound that fades,
    /// particle systems that start and stop, and an optional light. Used for running water,
    /// flames, steam and the kettle whistle.
    /// </summary>
    public class LoopFeedback : MonoBehaviour
    {
        public AudioSource source;
        [Range(0f, 1f)] public float volume = 0.6f;
        public float fadeTime = 0.25f;
        public ParticleSystem[] particles;
        public Light glow;
        public float glowIntensity = 2f;

        bool active;
        float level;

        public bool IsActive => active;

        void Awake()
        {
            if (source != null)
            {
                source.loop = true;
                source.playOnAwake = false;
                source.volume = 0f;
            }
            if (glow != null) glow.intensity = 0f;
            if (particles != null)
                foreach (var p in particles)
                    if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void SetActive(bool on)
        {
            if (on == active) return;
            active = on;
            if (particles != null)
                foreach (var p in particles)
                {
                    if (p == null) continue;
                    if (on) p.Play(true);
                    else p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            if (on && source != null && !source.isPlaying) source.Play();
        }

        void Update()
        {
            float goal = active ? 1f : 0f;
            if (Mathf.Approximately(level, goal)) return;
            level = Mathf.MoveTowards(level, goal, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            if (source != null)
            {
                source.volume = volume * level;
                if (level <= 0f && source.isPlaying) source.Stop();
            }
            if (glow != null) glow.intensity = glowIntensity * level;
        }
    }
}
