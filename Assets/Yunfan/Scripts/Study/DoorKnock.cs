using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Yunfan
{
    // A hand that hits the door leaf fast enough is a knock. The sound always plays;
    // the event is only raised between two hours of the game clock.
    public class DoorKnock : MonoBehaviour
    {
        public Vector3 centre;          // leaf box, local
        public Vector3 size;
        public float minSpeed = 0.6f;
        public string signal = "knock:study";
        public float fromHour = 16f;
        public float toHour = 18f;
        public FeedbackPlayer knock;

        readonly List<Transform> hands = new List<Transform>();
        readonly Dictionary<Transform, Vector3> last = new Dictionary<Transform, Vector3>();
        readonly HashSet<Transform> inside = new HashSet<Transform>();
        float nextLook, lastKnock = -1f;

        void Update()
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 2f;
                hands.Clear();
                foreach (var i in FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None))
                    if (!hands.Contains(i.transform)) hands.Add(i.transform);
            }
            var box = new Bounds(centre, size);
            foreach (var hand in hands)
            {
                if (hand == null) continue;
                Vector3 p = hand.position;
                bool now = box.Contains(transform.InverseTransformPoint(p));
                bool was = inside.Contains(hand);
                if (now && !was && last.TryGetValue(hand, out var before) && Time.deltaTime > 0f
                    && (p - before).magnitude / Time.deltaTime >= minSpeed && Time.time - lastKnock > 0.25f)
                    Knock(p);
                if (now) inside.Add(hand); else inside.Remove(hand);
                last[hand] = p;
            }
        }

        void Knock(Vector3 at)
        {
            lastKnock = Time.time;
            if (knock != null) knock.PlayAt(at);
            if (GameClock.I == null) return;
            float h = GameClock.I.hour;
            if (h >= fromHour && h < toHour) GameEvents.Raise(signal);
        }
    }
}
