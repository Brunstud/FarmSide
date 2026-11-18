using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Grabbable tool (knife, spoon, sponge). ToolTarget zones check the id.
    public class Tool : MonoBehaviour
    {
        public string toolId;
        public Transform tip;   // working end

        public bool IsHeld => grab.isSelected;
        public float Speed { get; private set; }

        XRGrabInteractable grab;
        Vector3 lastTip;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            if (tip == null) tip = transform;
            lastTip = tip.position;
        }

        void Update()
        {
            if (Time.deltaTime <= 0f) return;
            Speed = Mathf.Lerp(Speed, (tip.position - lastTip).magnitude / Time.deltaTime, 0.5f);
            lastTip = tip.position;
        }
    }
}
