using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    /// <summary>
    /// Where the player is. Player = Camera.main (the XR head); feet = the bottom of the CharacterController above it
    /// at the XR Origin, or the head minus 1.6 m when there is no CharacterController.
    /// </summary>
    public static class FinalePlayer
    {
        public const float FallbackEyeHeight = 1.6f;

        static Camera cachedCamera;
        static CharacterController cachedController;
        static XROrigin cachedOrigin;

        public static Camera Camera
        {
            get
            {
                var cam = Camera.main;
                if (cam != cachedCamera)
                {
                    cachedCamera = cam;
                    cachedOrigin = cam != null ? cam.GetComponentInParent<XROrigin>() : null;
                    cachedController = cam != null ? cam.GetComponentInParent<CharacterController>() : null;
                }
                return cam;
            }
        }

        public static bool Exists => Camera != null;

        public static Vector3 Head => Camera != null ? Camera.transform.position : Vector3.zero;

        /// <summary>Head forward projected on the ground plane (normalised; +Z when looking straight up / down).</summary>
        public static Vector3 FlatForward
        {
            get
            {
                if (Camera == null) return Vector3.forward;
                Vector3 f = Camera.transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            }
        }

        public static Vector3 Feet
        {
            get
            {
                var cam = Camera;
                if (cam == null) return Vector3.zero;
                Vector3 head = cam.transform.position;
                if (cachedController != null && cachedController.enabled)
                {
                    Bounds capsule = cachedController.bounds;
                    return new Vector3(capsule.center.x, capsule.min.y, capsule.center.z);
                }
                return head - Vector3.up * FallbackEyeHeight;
            }
        }

        /// <summary>The XR Origin of the player rig (cached; found in any loaded scene).</summary>
        public static XROrigin Origin
        {
            get
            {
                _ = Camera;
                if (cachedOrigin == null) cachedOrigin = Object.FindAnyObjectByType<XROrigin>();
                return cachedOrigin;
            }
        }

        /// <summary>
        /// The controller transform of one hand under the XR Origin: the first interactor whose handedness matches,
        /// walked up to the child of the camera offset (the object driven by the tracked pose, e.g. "Right Controller").
        /// Falls back to a child named "Left Controller" / "Right Controller". Null when there is no rig.
        /// </summary>
        public static Transform FindController(InteractorHandedness hand)
        {
            var origin = Origin;
            if (origin == null || hand == InteractorHandedness.None) return null;
            Transform offset = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;

            foreach (var interactor in origin.GetComponentsInChildren<XRBaseInteractor>(true))
            {
                if (interactor == null || interactor.handedness != hand) continue;
                Transform t = interactor.transform;
                while (t.parent != null && t.parent != offset && t.parent != origin.transform) t = t.parent;
                return t;
            }

            string wanted = hand == InteractorHandedness.Left ? "Left Controller" : "Right Controller";
            foreach (var t in origin.GetComponentsInChildren<Transform>(true))
                if (t.name == wanted) return t;
            return null;
        }

        /// <summary>Horizontal distance between two points.</summary>
        public static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>
        /// Teleport the rig so the camera stands above feetPosition and looks along forward (horizontal).
        /// Uses XROrigin.MatchOriginUpCameraForward + MoveCameraToWorldLocation; the CharacterController is disabled
        /// during the move so it does not snap the rig back.
        /// </summary>
        public static bool TeleportTo(Vector3 feetPosition, Vector3 forward)
        {
            var origin = Origin;
            if (origin == null || origin.Camera == null)
            {
                Debug.LogWarning("[Finale] no XROrigin in the loaded scenes: cannot move the player.");
                return false;
            }
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;

            var cc = origin.Camera.GetComponentInParent<CharacterController>();
            bool ccWasEnabled = cc != null && cc.enabled;
            float capsuleOffset = ccWasEnabled ? cc.bounds.min.y - origin.Origin.transform.position.y : 0f;
            if (ccWasEnabled) cc.enabled = false;
            try
            {
                origin.MatchOriginUpCameraForward(Vector3.up, forward.normalized);
                float eyeHeight = origin.Camera.transform.position.y - origin.Origin.transform.position.y;
                origin.MoveCameraToWorldLocation(feetPosition + Vector3.up * (eyeHeight - capsuleOffset));
            }
            finally
            {
                if (ccWasEnabled) cc.enabled = true;
            }
            Physics.SyncTransforms();
            return true;
        }
    }
}
