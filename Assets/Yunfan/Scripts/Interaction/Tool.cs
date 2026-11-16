using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    /// <summary>
    /// Marks a grabbable object as a tool of a given kind (knife, spoon, sponge, broom...).
    /// <see cref="ToolTarget"/> zones react when the right tool touches them.
    /// </summary>
    public class Tool : MonoBehaviour
    {
        [Tooltip("Lower-case kind of tool, matched against ToolTarget.requiredTool.")]
        public string toolId;
        [Tooltip("Working end of the tool (blade, spoon bowl). Defaults to this transform.")]
        public Transform tip;

        public bool IsHeld => grab != null && grab.isSelected;
        /// <summary>Speed of the working end in metres per second, smoothed.</summary>
        public float Speed { get; private set; }
        public Vector3 TipPosition => tip.position;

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
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float instant = (tip.position - lastTip).magnitude / dt;
            lastTip = tip.position;
            Speed = Mathf.Lerp(Speed, instant, 0.5f);
        }
    }
}
