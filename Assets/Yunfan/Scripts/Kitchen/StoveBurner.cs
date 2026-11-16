using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// One gas burner: the knob opens the gas, the igniter button lights it.
    /// A kettle standing on the lit burner heats up.
    /// </summary>
    public class StoveBurner : MonoBehaviour
    {
        public TurnHandle knob;
        public PressButton igniter;
        [Tooltip("Centre of the burner, at the height of the grate.")]
        public Transform heatPoint;
        public float heatRadius = 0.11f;
        public LoopFeedback flame;
        public FeedbackPlayer igniteFeedback;

        public bool GasOn => knob != null && knob.IsOn;
        public bool Lit { get; private set; }

        void OnEnable()
        {
            if (knob != null) knob.Toggled += OnKnobToggled;
            if (igniter != null) igniter.Pressed += OnIgniterPressed;
        }

        void OnDisable()
        {
            if (knob != null) knob.Toggled -= OnKnobToggled;
            if (igniter != null) igniter.Pressed -= OnIgniterPressed;
        }

        void OnKnobToggled(bool on)
        {
            if (!on) SetLit(false);
        }

        void OnIgniterPressed()
        {
            if (!GasOn)
            {
                HintToast.Error("Nothing happens. Turn the knob to open the gas first.", igniter.transform.position);
                return;
            }
            if (Lit) return;
            SetLit(true);
            if (igniteFeedback != null) igniteFeedback.Play();
        }

        void SetLit(bool lit)
        {
            if (Lit == lit) return;
            Lit = lit;
            if (flame != null) flame.SetActive(lit);
        }

        void Update()
        {
            if (!Lit) return;
            Vector3 h = heatPoint.position;
            foreach (var kettle in Kettle.All)
            {
                if (kettle.IsHeld) continue;
                Vector3 k = kettle.transform.position;
                if (Mathf.Abs(k.y - h.y) > 0.08f) continue;
                float dx = h.x - k.x, dz = h.z - k.z;
                if (dx * dx + dz * dz > heatRadius * heatRadius) continue;
                kettle.AddHeat(Time.deltaTime);
            }
        }
    }
}
