using UnityEngine;

namespace Yunfan
{
    // Painting whose eyes follow the player. The mood goes up with story events:
    // brows come down, pupils shrink, the picture turns reddish.
    public class Portrait : MonoBehaviour
    {
        public Transform[] pupils;      // each sits under an eye whose +Z points out of the canvas
        public float pupilRange = 0.012f;
        public Transform[] brows;
        public float[] browTilt;        // degrees at full anger, signed per brow
        public float browDrop = 0.006f;
        public Renderer picture;
        public string[] moodEvents;     // moodEvents[i] sets mood i + 1

        int mood;
        float level;
        Vector3[] browRest;
        Vector3 pupilScale;

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        void OnGameEvent(string id)
        {
            int i = System.Array.IndexOf(moodEvents, id);
            if (i >= 0) SetMood(i + 1);
        }

        public void SetMood(int value) { mood = Mathf.Max(mood, value); }

        void Awake()
        {
            browRest = new Vector3[brows.Length];
            for (int i = 0; i < brows.Length; i++) browRest[i] = brows[i].localPosition;
            pupilScale = pupils[0].localScale;
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float full = Mathf.Max(1, moodEvents.Length);
            level = Mathf.MoveTowards(level, mood / full, Time.deltaTime * 0.5f);

            foreach (var pupil in pupils)
            {
                Vector3 d = pupil.parent.InverseTransformPoint(cam.transform.position);
                Vector2 look = d.z > 0.05f ? new Vector2(d.x, d.y) / d.z : Vector2.zero;
                look = Vector2.ClampMagnitude(look * pupilRange * 1.5f, pupilRange);
                var target = new Vector3(look.x, look.y, pupil.localPosition.z);
                pupil.localPosition = Vector3.Lerp(pupil.localPosition, target, Time.deltaTime * 6f);
                pupil.localScale = pupilScale * (1f - 0.35f * level);
            }
            for (int i = 0; i < brows.Length; i++)
            {
                brows[i].localRotation = Quaternion.Euler(0f, 0f, browTilt[i] * level);
                brows[i].localPosition = browRest[i] + Vector3.down * (browDrop * level);
            }
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", Color.Lerp(Color.white, new Color(1f, 0.6f, 0.55f), level));
            picture.SetPropertyBlock(block);
        }
    }
}
