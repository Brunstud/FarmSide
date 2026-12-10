using FarmSide.Finale;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    internal static class VrPanelPlacement
    {
        internal static void Follow(Transform root, Vector3 offset, bool snap)
        {
            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            var yaw = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 head = cam.transform.position;
            Vector3 target = head + yaw * offset;

            Vector3 toPanel = root.position - head;
            toPanel.y = 0f;
            bool far = (root.position - target).magnitude > 0.45f;
            bool turned = toPanel.sqrMagnitude > 1e-4f && Vector3.Angle(toPanel, yaw * new Vector3(offset.x, 0f, offset.z)) > 40f;
            if (snap || far || turned)
            {
                root.position = snap ? target : Vector3.Lerp(root.position, target, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            }
            Vector3 look = root.position - head;
            if (look.sqrMagnitude > 1e-4f) root.rotation = Quaternion.LookRotation(look, Vector3.up);
        }

    }
}
