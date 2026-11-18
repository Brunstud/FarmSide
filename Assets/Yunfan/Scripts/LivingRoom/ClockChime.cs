using System.Collections;
using UnityEngine;

namespace Yunfan
{
    // Grandfather clock. The pendulum always swings; it strikes when day turns to night or back.
    public class ClockChime : MonoBehaviour
    {
        public Transform pendulum;
        public float swing = 7f;
        public int strikes = 3;
        public FeedbackPlayer chime;
        public float nightFrom = 18f;
        public float nightTo = 5f;

        bool night;

        void OnEnable() { GameClock.OnHourPassed += OnHour; }
        void OnDisable() { GameClock.OnHourPassed -= OnHour; }

        void Start()
        {
            if (GameClock.I != null) night = IsNight(GameClock.I.hour);
        }

        bool IsNight(float h) { return h >= nightFrom || h < nightTo; }

        void OnHour(int hour)
        {
            if (IsNight(hour) == night) return;
            night = !night;
            StopAllCoroutines();
            StartCoroutine(Strike());
        }

        IEnumerator Strike()
        {
            for (int i = 0; i < strikes; i++)
            {
                chime.Play();
                yield return new WaitForSeconds(1.6f);
            }
        }

        void Update()
        {
            pendulum.localRotation = Quaternion.Euler(0f, 0f, swing * Mathf.Sin(Time.time * Mathf.PI));
        }
    }
}
