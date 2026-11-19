using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Torch or blacklight: pull the trigger while holding it to switch it.
    // The blacklight also tells the HiddenInk shader where it is and where it points.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class HandLight : MonoBehaviour
    {
        public Light beam;          // shines along its forward
        public Renderer lens;
        public Color glow = Color.white;
        public bool ultraviolet;
        public FeedbackPlayer click;
        public string taskGroup;
        public string taskId;

        static readonly int LampPos = Shader.PropertyToID("_InkLampPos");
        static readonly int LampDir = Shader.PropertyToID("_InkLampDir");

        bool on;

        void Awake()
        {
            GetComponent<XRGrabInteractable>().activated.AddListener(_ =>
            {
                click.Play();
                TutorialPopup.CompleteFor(this);
                Set(!on);
                if (on && taskId != "") TaskTracker.Report(taskGroup, taskId);
            });
            Set(false);
        }

        void Set(bool value)
        {
            on = value;
            beam.enabled = on;
            var block = new MaterialPropertyBlock();
            block.SetColor("_EmissionColor", on ? glow * 2f : Color.black);
            lens.SetPropertyBlock(block);
        }

        void Update()
        {
            if (!ultraviolet) return;
            Vector3 p = beam.transform.position;
            Shader.SetGlobalVector(LampPos, new Vector4(p.x, p.y, p.z, on ? 1f : 0f));
            Shader.SetGlobalVector(LampDir, beam.transform.forward);
        }
    }
}
