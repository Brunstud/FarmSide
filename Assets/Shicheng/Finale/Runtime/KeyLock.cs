using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    [RequireComponent(typeof(XRSocketInteractor))]
    public sealed class KeyLock : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
    {
        public EntryGate gate;
        public Transform seatedPose;

        XRSocketInteractor socket;
        XRGrabInteractable pending;
        bool occupied;

        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            socket = GetComponent<XRSocketInteractor>();
            if (gate == null || gate.config == null) return;
            float radius = Mathf.Max(0.01f, gate.config.gateSocketRadius);
            socket.hoverSocketSnapping = true;
            socket.socketSnappingRadius = radius;
            if (TryGetComponent<SphereCollider>(out var trigger)) trigger.radius = radius;
        }

        void OnEnable()
        {
            socket.hoverFilters.Add(this);
            socket.selectFilters.Add(this);
            socket.selectEntered.AddListener(OnSelected);
        }

        void OnDisable()
        {
            pending = null;
            if (socket == null) return;
            socket.selectEntered.RemoveListener(OnSelected);
            socket.selectFilters.Remove(this);
            socket.hoverFilters.Remove(this);
        }

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Accepts(interactable.transform);
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Accepts(interactable.transform);

        bool Accepts(Transform candidate)
        {
            return !occupied && gate != null && gate.CanUnlock && gate.config != null
                && !string.IsNullOrEmpty(gate.config.gateKeyId)
                && candidate.TryGetComponent<KeyItem>(out var key)
                && candidate.TryGetComponent<XRGrabInteractable>(out _)
                && string.Equals(key.keyId, gate.config.gateKeyId, StringComparison.Ordinal);
        }

        void OnSelected(SelectEnterEventArgs args) => pending = args.interactableObject as XRGrabInteractable;

        void LateUpdate()
        {
            var grab = pending;
            pending = null;
            if (grab == null || !ReferenceEquals(grab.firstInteractorSelecting, socket) || !Accepts(grab.transform)) return;

            Seat(grab);
        }

        public bool TrySeatImmediately(XRGrabInteractable grab)
        {
            if (grab == null || !Accepts(grab.transform)) return false;
            pending = null;
            Seat(grab);
            return true;
        }

        void Seat(XRGrabInteractable grab)
        {
            // Finish XRI's selection transaction before releasing the socket and permanently seating the key.
            occupied = true;
            if (socket.interactionManager != null && grab.isSelected)
                socket.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            grab.enabled = false;
            socket.socketActive = false;

            var key = grab.transform;
            if (key.TryGetComponent<Rigidbody>(out var body))
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = true;
                body.detectCollisions = false;
                body.interpolation = RigidbodyInterpolation.None;
            }
            key.SetParent(seatedPose != null ? seatedPose : transform, false);
            key.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            gate.Unlock(transform);
        }
    }
}
