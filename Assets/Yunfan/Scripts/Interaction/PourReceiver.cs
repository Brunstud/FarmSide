using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// An opening that things can be poured into (a cup, a pot). A <see cref="PourSource"/> held
    /// above it and tilted calls <see cref="Receive"/> every frame while it pours.
    /// The receiving point is this transform's position.
    /// </summary>
    public class PourReceiver : MonoBehaviour
    {
        [Tooltip("Horizontal distance from this point within which a stream lands inside.")]
        public float radius = 0.08f;
        [Tooltip("How far above this point the spout may be.")]
        public float maxHeight = 0.6f;

        public static readonly List<PourReceiver> All = new List<PourReceiver>();

        /// <summary>Source that is pouring, and seconds poured this frame.</summary>
        public event Action<PourSource, float> Received;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool IsUnder(Vector3 spout)
        {
            Vector3 p = transform.position;
            float dy = spout.y - p.y;
            if (dy < -0.03f || dy > maxHeight) return false;
            float dx = spout.x - p.x, dz = spout.z - p.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        public void Receive(PourSource source, float seconds)
        {
            Received?.Invoke(source, seconds);
        }
    }
}
