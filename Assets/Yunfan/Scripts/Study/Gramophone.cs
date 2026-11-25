using UnityEngine;

namespace Yunfan
{
    // Plays when the story asks. Sounds muffled to a listener outside the room while its doors are shut.
    [RequireComponent(typeof(AudioSource), typeof(AudioLowPassFilter))]
    public class Gramophone : MonoBehaviour
    {
        public Transform[] doors;
        public Vector3 roomCentre;      // local to the parent (the house)
        public Vector3 roomSize;
        public Transform record;
        public float muffledCutoff = 900f;

        AudioSource source;
        AudioLowPassFilter filter;
        Quaternion[] shut;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            filter = GetComponent<AudioLowPassFilter>();
            shut = new Quaternion[doors.Length];
            for (int i = 0; i < doors.Length; i++) shut[i] = doors[i].localRotation;
        }

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        void OnGameEvent(string id)
        {
            if (id == "study_gramophone:play") { if (source.clip != null) source.Play(); }
            else if (id == "study_gramophone:stop") source.Stop();
        }

        void Update()
        {
            if (!source.isPlaying) return;
            if (record != null) record.Rotate(0f, 200f * Time.deltaTime, 0f, Space.Self);
            bool closed = true;
            for (int i = 0; i < doors.Length; i++) closed &= Quaternion.Angle(doors[i].localRotation, shut[i]) < 8f;
            bool outside = false;
            if (Camera.main != null)
            {
                var room = new Bounds(roomCentre, roomSize);
                var p = transform.parent != null ? transform.parent.InverseTransformPoint(Camera.main.transform.position) : Camera.main.transform.position;
                outside = !room.Contains(p);
            }
            float target = closed && outside ? muffledCutoff : 22000f;
            filter.cutoffFrequency = Mathf.Lerp(filter.cutoffFrequency, target, Time.deltaTime * 6f);
        }
    }
}
