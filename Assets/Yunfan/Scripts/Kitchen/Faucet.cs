using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// Kitchen tap. Turning its lever starts the water; a kettle held or standing under the
    /// stream fills up.
    /// </summary>
    public class Faucet : MonoBehaviour
    {
        public TurnHandle lever;
        [Tooltip("Where the water leaves the tap.")]
        public Transform spoutTip;
        public LoopFeedback water;
        [Tooltip("Horizontal distance from the stream within which a kettle is filled.")]
        public float fillRadius = 0.14f;
        [Tooltip("How far below the spout a kettle can be.")]
        public float fillDepth = 0.45f;

        public bool IsRunning => lever != null && lever.IsOn;

        void OnEnable() { if (lever != null) lever.Toggled += OnToggled; }
        void OnDisable() { if (lever != null) lever.Toggled -= OnToggled; }

        void Start() { if (water != null) water.SetActive(IsRunning); }

        void OnToggled(bool on)
        {
            if (water != null) water.SetActive(on);
        }

        void Update()
        {
            if (!IsRunning) return;
            Vector3 s = spoutTip.position;
            foreach (var kettle in Kettle.All)
            {
                Vector3 k = kettle.transform.position;
                float dy = s.y - k.y;
                if (dy < 0f || dy > fillDepth) continue;
                float dx = s.x - k.x, dz = s.z - k.z;
                if (dx * dx + dz * dz > fillRadius * fillRadius) continue;
                kettle.AddWater(Time.deltaTime);
            }
        }
    }
}
