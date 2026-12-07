using System.Collections;
using UnityEngine;

namespace Yunfan
{
    // When the safe opens: music turns tense, lights flicker, the bookcase door comes loose.
    public class Reveal : MonoBehaviour
    {
        public string onEvent = "task_done:safe_opened";
        public AudioSource calm;    // both may be left empty: no music then
        public AudioSource tense;
        public float musicVolume = 0.3f;
        public float fadeSeconds = 4f;
        public Light[] lights;
        public float flickerSeconds = 5f;
        public Rigidbody door;
        public Vector3 push;
        public Transform pushAt;
        public FeedbackPlayer doorFeedback;
        public string doorMessage;
        public string raise = "anomaly:conspiracy_revealed";

        bool done;

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        void OnGameEvent(string id)
        {
            if (id != onEvent || done) return;
            done = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            float t = 0f, next = 0f;
            while (t < Mathf.Max(fadeSeconds, flickerSeconds))
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / fadeSeconds);
                if (calm != null) calm.volume = musicVolume * (1f - k);
                if (tense != null) tense.volume = musicVolume * k;
                if (t >= next)
                {
                    bool lit = t >= flickerSeconds || Random.value > 0.5f;
                    foreach (var l in lights) l.enabled = lit;
                    next = t + Random.Range(0.05f, 0.25f);
                }
                yield return null;
            }
            foreach (var l in lights) l.enabled = true;

            KeyLock.Release(door, push, pushAt.position);
            doorFeedback.Play();
            HintPanel.Toast(doorMessage, pushAt.position, false);
            GameEvents.Raise(raise);
        }
    }
}
