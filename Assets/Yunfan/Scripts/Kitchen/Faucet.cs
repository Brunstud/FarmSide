using UnityEngine;

namespace Yunfan
{
    // Sits at the spout. Lever on -> water runs and fills a kettle held or standing under it.
    public class Faucet : MonoBehaviour
    {
        public TurnHandle lever;
        public FeedbackPlayer water;
        public float fillRadius = 0.14f;

        void Awake() { lever.Toggled += water.SetLoop; }

        void Update()
        {
            if (!lever.IsOn) return;
            foreach (var kettle in Kettle.All)
            {
                Vector3 d = transform.position - kettle.transform.position;
                if (d.y > 0f && d.y < 0.45f && d.x * d.x + d.z * d.z < fillRadius * fillRadius)
                    kettle.AddWater(Time.deltaTime);
            }
        }
    }
}
