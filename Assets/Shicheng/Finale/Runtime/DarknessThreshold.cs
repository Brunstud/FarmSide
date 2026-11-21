using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace FarmSide.Finale
{
    [DisallowMultipleComponent]
    public sealed class DarknessThreshold : MonoBehaviour, IConstrainedXRBodyManipulator
    {
        public EntryGate gate;

        Camera playerCamera;
        Transform trackingSpace;
        CharacterController capsule;
        XRBodyTransformer transformer;
        IConstrainedXRBodyManipulator originalManipulator;
        Vector3 trackingCorrection;
        Vector3 previousHead;
        bool admitted;
        bool atBoundary;

        FinaleConfig Config => gate != null ? gate.config : null;
        bool GateOpen => gate != null && gate.State == EntryGate.GateState.Open;
        bool HasLight => FlashlightBeam.HeldOnAny || (!gate.RequirePhysicalAccess && Config.SkipDarknessThreshold);
        internal bool UsedDebugAdmission { get; private set; }
        float StopZ => -Config.darknessThresholdSetback;

        void OnEnable() => Application.onBeforeRender += BeforeRender;

        void LateUpdate() => RefreshTracking();

        [BeforeRenderOrder(1000)]
        void BeforeRender() => RefreshTracking();

        void OnDisable()
        {
            Application.onBeforeRender -= BeforeRender;
            Unbind();
        }

        public bool AllowsEntry()
        {
            if (!isActiveAndEnabled) return true;
            RefreshTracking();
            return admitted;
        }

        void RefreshTracking()
        {
            if (Config == null) return;
            var camera = FinalePlayer.Camera;
            if (camera != playerCamera)
            {
                Unbind();
                if (camera == null) return;
                Bind(camera);
            }
            if (playerCamera == null) return;

            // Evaluate the tracked pose before the temporary offset applied to the head and hands.
            Vector3 raw = transform.InverseTransformPoint(playerCamera.transform.position - WorldTrackingCorrection());
            bool inOpening = Mathf.Abs(raw.x) <= Config.entryDoorWidth * 0.5f;
            if (raw.z <= StopZ)
            {
                admitted = false;
                atBoundary = false;
            }
            else if (!admitted)
            {
                atBoundary |= inOpening || CrossesBoundary(previousHead, raw);
                if (GateOpen && HasLight && atBoundary && raw.z >= 0f)
                {
                    UsedDebugAdmission |= !FlashlightBeam.HeldOnAny;
                    admitted = true;
                    atBoundary = false;
                }
            }

            // Tracked poses bypass CharacterController.Move. Hold the tracking space at the same
            // plane as locomotion, without changing the XR Origin's pose.
            bool blockTracking = GateOpen && atBoundary && !HasLight;
            if (blockTracking) Speak();
            bool wasCorrecting = trackingCorrection != Vector3.zero;
            SetTrackingCorrection(blockTracking ? transform.TransformVector(new Vector3(0f, 0f, StopZ - raw.z)) : Vector3.zero);
            if (atBoundary || wasCorrecting || (inOpening && Mathf.Abs(raw.z) <= Config.wallThickness))
                SyncCapsule();
            previousHead = raw;
        }

        void Bind(Camera camera)
        {
            playerCamera = camera;
            previousHead = transform.InverseTransformPoint(camera.transform.position);
            admitted = previousHead.z >= 0f;
            atBoundary = false;
            var origin = camera.GetComponentInParent<XROrigin>();
            if (origin == null) return;
            var offset = origin.CameraFloorOffsetObject;
            if (offset != null && offset != origin.Origin && offset.transform.parent != null
                && camera.transform.IsChildOf(offset.transform))
                trackingSpace = offset.transform;
            capsule = camera.GetComponentInParent<CharacterController>();
            transformer = origin.GetComponentInChildren<XRBodyTransformer>();
            if (transformer != null && transformer.xrOrigin == origin)
            {
                var manipulator = transformer.constrainedBodyManipulator;
                if (manipulator != null && !(manipulator is DarknessThreshold))
                {
                    originalManipulator = manipulator;
                    transformer.constrainedBodyManipulator = this;
                }
            }
            if (trackingSpace == null || originalManipulator == null || capsule == null)
                Debug.LogWarning("[Finale] DarknessThreshold needs an XR tracking offset and a constrained XR body with a CharacterController.", this);
        }

        void Unbind()
        {
            bool wasCorrecting = trackingCorrection != Vector3.zero;
            SetTrackingCorrection(Vector3.zero);
            if (wasCorrecting) SyncCapsule();
            if (transformer != null && ReferenceEquals(transformer.constrainedBodyManipulator, this))
                transformer.constrainedBodyManipulator = originalManipulator;
            transformer = null;
            originalManipulator = null;
            trackingSpace = null;
            capsule = null;
            playerCamera = null;
            admitted = false;
        }

        Vector3 WorldTrackingCorrection() => trackingSpace != null
            ? trackingSpace.parent.TransformVector(trackingCorrection) : Vector3.zero;

        void SetTrackingCorrection(Vector3 worldCorrection)
        {
            if (trackingSpace != null)
            {
                Vector3 next = trackingSpace.parent.InverseTransformVector(worldCorrection);
                if (!next.Equals(trackingCorrection)) trackingSpace.localPosition += next - trackingCorrection;
                trackingCorrection = next;
            }
            else trackingCorrection = Vector3.zero;
        }

        void SyncCapsule()
        {
            if (capsule == null || !capsule.enabled || playerCamera == null) return;
            Vector3 head = capsule.transform.InverseTransformPoint(playerCamera.transform.position);
            Vector3 center = capsule.center;
            var aligned = new Vector3(head.x, center.y, head.z);
            if ((aligned - center).sqrMagnitude > 0.000001f) capsule.center = aligned;
        }

        bool CrossesBoundary(Vector3 from, Vector3 to)
        {
            if (from.z > StopZ || to.z <= StopZ) return false;
            float at = (StopZ - from.z) / (to.z - from.z);
            return Mathf.Abs(Mathf.Lerp(from.x, to.x, at)) <= Config.entryDoorWidth * 0.5f;
        }

        Vector3 LimitInwardMotion(Vector3 motion)
        {
            if (!GateOpen || Config == null || playerCamera == null || admitted || HasLight) return motion;
            Vector3 head = transform.InverseTransformPoint(playerCamera.transform.position);
            Vector3 step = transform.InverseTransformVector(motion);
            if (step.z <= 0f) return motion;
            var target = head + step;
            if (!atBoundary && !CrossesBoundary(head, target)) return motion;
            step.z = Mathf.Min(step.z, Mathf.Max(0f, StopZ - head.z));
            Speak();
            return transform.TransformVector(step);
        }

        void Speak() => gate.Speak(FlashlightBeam.HeldAny
            ? Config.darknessThresholdFlashlightOffText : Config.darknessThresholdNoFlashlightText);

        XRMovableBody IConstrainedXRBodyManipulator.linkedBody => originalManipulator?.linkedBody;
        CollisionFlags IConstrainedXRBodyManipulator.lastCollisionFlags => originalManipulator?.lastCollisionFlags ?? CollisionFlags.None;
        bool IConstrainedXRBodyManipulator.isGrounded => originalManipulator?.isGrounded ?? false;
        void IConstrainedXRBodyManipulator.OnLinkedToBody(XRMovableBody body) => originalManipulator?.OnLinkedToBody(body);
        void IConstrainedXRBodyManipulator.OnUnlinkedFromBody() => originalManipulator?.OnUnlinkedFromBody();
        CollisionFlags IConstrainedXRBodyManipulator.MoveBody(Vector3 motion) =>
            originalManipulator.MoveBody(LimitInwardMotion(motion));
    }
}
