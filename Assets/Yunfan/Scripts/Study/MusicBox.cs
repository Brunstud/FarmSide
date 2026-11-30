using UnityEngine;

namespace Yunfan
{
    // Push the button: the lid lifts, the tune plays, and after a moment the key pops out.
    // It stays shut until the diary has been found.
    public class MusicBox : MonoBehaviour
    {
        public PressButton button;
        public Transform lid;
        public float lidAngle = 70f;
        public AudioSource music;
        public GameObject key;
        public float keyDelay = 3f;
        public string keyMessage;
        public FeedbackPlayer popFeedback;
        public string requiredEvent = "task_done:clue_diary";
        public string lockedHint = "The lid won't lift. Whoever shut it kept a diary - find it first.";

        float t = -1f;
        bool popped, unlocked;

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        void OnGameEvent(string id)
        {
            if (id == requiredEvent) unlocked = true;
        }

        void Awake()
        {
            button.Pressed += () =>
            {
                if (!unlocked && requiredEvent != "")
                {
                    HintPanel.Toast(lockedHint, transform.position);
                    return;
                }
                if (!music.isPlaying) music.Play();
                if (t < 0f) t = 0f;
            };
        }

        void Update()
        {
            if (t < 0f || popped) return;
            t += Time.deltaTime;
            lid.localRotation = Quaternion.Euler(lidAngle *Mathf.SmoothStep(0f, 1f, t), 0f, 0f);
            if (t < keyDelay) return;
            popped = true;
            key.SetActive(true);
            key.GetComponent<Rigidbody>().linearVelocity = Vector3.up * 1.2f;
            popFeedback.Play();
            HintPanel.Toast(keyMessage, key.transform.position, false);
        }
    }
}
