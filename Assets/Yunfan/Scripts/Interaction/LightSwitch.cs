using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// Wall switch: every press of its <see cref="PressButton"/> toggles a set of lights.
    /// Optionally reports a task the first time the lights are switched on.
    /// </summary>
    [RequireComponent(typeof(PressButton))]
    public class LightSwitch : MonoBehaviour
    {
        public Light[] lights;
        [Tooltip("Lamp shades or bulbs that glow while the light is on.")]
        public Renderer[] glowRenderers;
        public Color glowColor = new Color(1f, 0.9f, 0.6f);
        public bool startOn;
        [Tooltip("Rocker that tilts to show the state (optional).")]
        public Transform rocker;
        public float rockerAngle = 12f;

        [Header("Task (optional)")]
        public string taskGroup;
        public string taskId;

        public bool IsOn { get; private set; }

        PressButton button;
        MaterialPropertyBlock block;
        float[] intensities;

        void Awake()
        {
            button = GetComponent<PressButton>();
            block = new MaterialPropertyBlock();
            intensities = new float[lights != null ? lights.Length : 0];
            for (int i = 0; i < intensities.Length; i++)
                intensities[i] = lights[i] != null ? lights[i].intensity : 0f;
            Set(startOn);
        }

        void OnEnable() { button.Pressed += Toggle; }
        void OnDisable() { button.Pressed -= Toggle; }

        void Toggle()
        {
            Set(!IsOn);
            if (IsOn && !string.IsNullOrEmpty(taskId)) TaskTracker.Report(taskGroup, taskId);
        }

        void Set(bool on)
        {
            IsOn = on;
            for (int i = 0; i < intensities.Length; i++)
                if (lights[i] != null) lights[i].enabled = on;
            if (glowRenderers != null)
                foreach (var r in glowRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor("_EmissionColor", on ? glowColor * 2f : Color.black);
                    r.SetPropertyBlock(block);
                }
            if (rocker != null)
                rocker.localRotation = Quaternion.Euler(on ? -rockerAngle : rockerAngle, 0f, 0f);
        }
    }
}
