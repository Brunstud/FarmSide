using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace FarmSide.Menu
{
    public sealed class MenuSettingsSlider : Slider
    {
        public override void OnDrag(PointerEventData eventData)
        {
            if (eventData is TrackedDeviceEventData)
            {
                // XRI uses the far end of the controller ray as the screen point when no UI is hit.
                // Hold the last value until the pointer is back over this control.
                var hit = eventData.pointerCurrentRaycast.gameObject;
                if (hit == null || (hit != gameObject && !hit.transform.IsChildOf(transform))) return;
            }
            base.OnDrag(eventData);
        }
    }
}
