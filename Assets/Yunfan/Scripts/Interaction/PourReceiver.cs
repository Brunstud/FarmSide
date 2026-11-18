using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    // Opening that a PourSource can pour into (cup, pot).
    public class PourReceiver : MonoBehaviour
    {
        public float radius = 0.08f;

        public static readonly List<PourReceiver> All = new List<PourReceiver>();
        public event Action<PourSource, float> Received;    // source, seconds poured

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool IsUnder(Vector3 spout)
        {
            Vector3 d = spout - transform.position;
            return d.y > -0.03f && d.y < 0.6f && d.x * d.x + d.z * d.z < radius * radius;
        }

        public void Receive(PourSource source, float seconds) { Received?.Invoke(source, seconds); }
    }
}
