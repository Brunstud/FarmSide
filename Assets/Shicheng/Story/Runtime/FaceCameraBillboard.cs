using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>Turns a world-space text (TextMeshPro) so it reads correctly from the main camera. Yaw only.</summary>
    public class FaceCameraBillboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 away = transform.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
