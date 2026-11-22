using UnityEngine;

namespace Yunfan
{
    // Wall switch: each press toggles the lamp. Can report a task the first time it's switched on.
    [RequireComponent(typeof(PressButton))]
    public class LightSwitch : MonoBehaviour
    {
        public Light lamp;
        public Renderer bulb;
        public bool startOn;
        public string taskGroup;
        public string taskId;
        public string onSignal;     // raised every time it's switched on

        bool on;

        void Awake()
        {
            GetComponent<PressButton>().Pressed += () =>
            {
                Set(!on);
                if (on && !string.IsNullOrEmpty(onSignal)) GameEvents.Raise(onSignal);
            };
            Set(startOn);
        }

        void Set(bool value)
        {
            on = value;
            lamp.enabled = on;
            var block = new MaterialPropertyBlock();
            block.SetColor("_EmissionColor", on ? new Color(2f, 1.8f, 1.2f) : Color.black);
            bulb.SetPropertyBlock(block);
            if (on && taskId != "") TaskTracker.Report(taskGroup, taskId);
        }
    }
}
