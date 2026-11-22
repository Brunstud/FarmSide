using UnityEngine;

namespace Yunfan
{
    // Sits at the burner. Knob opens the gas, igniter lights it, a kettle on top heats up.
    public class StoveBurner : MonoBehaviour
    {
        public TurnHandle knob;
        public PressButton igniter;
        public FeedbackPlayer flame;
        public FeedbackPlayer igniteFeedback;
        public float heatRadius = 0.11f;

        bool lit;

        void Awake()
        {
            knob.Toggled += on => { if (!on) SetLit(false); };
            igniter.Pressed += () =>
            {
                if (knob.IsOn) SetLit(true);
                else HintPanel.Toast("Nothing happens. Turn the knob to open the gas first.", igniter.transform.position);
            };
        }

        void SetLit(bool value)
        {
            if (value == lit) return;
            lit = value;
            flame.SetLoop(lit);
            if (!lit) return;
            igniteFeedback.Play();
            GameEvents.Raise("stove_on");
        }

        void Update()
        {
            if (!lit) return;
            foreach (var kettle in Kettle.All)
            {
                Vector3 d = kettle.transform.position - transform.position;
                if (!kettle.IsHeld && Mathf.Abs(d.y) < 0.08f && d.x * d.x + d.z * d.z < heatRadius * heatRadius)
                    kettle.AddHeat(Time.deltaTime);
            }
        }
    }
}
