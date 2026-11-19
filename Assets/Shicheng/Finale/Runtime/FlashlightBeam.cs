using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    /// <summary>
    /// The hand-held flashlight (Flashlight.prefab). Two ways of holding it:
    ///   Grabbed  - picked up with the XRGrabInteractable (trigger = XRI activate = on / off);
    ///   Attached - <see cref="AttachToHand"/>: parented to that hand's controller, kinematic, grab disabled; the trigger
    ///              of that hand toggles it. <see cref="Detach"/> goes back to Grabbed (free object).
    /// While held (either way), only the holding hand counts:
    ///   primary button (A / X) = White / UV; secondary button (B / Y) held = Focus (narrower, longer beam).
    /// Keyboard (desktop / XR Device Simulator, while held): primary Q, secondary E, on / off T (FinaleConfig).
    /// <see cref="Illuminates"/> is the light test used by the chasers (angle, range and a line-of-sight raycast);
    /// the spot casts hard shadows so what you see matches that test (if the URP asset allows additional light shadows).
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class FlashlightBeam : MonoBehaviour
    {
        public enum BeamMode { White, UV }
        public enum HoldMode { Grabbed, Attached }

        /// <summary>All flashlights that are switched on (and enabled).</summary>
        public static readonly List<FlashlightBeam> Active = new List<FlashlightBeam>();

        /// <summary>Every enabled flashlight, on or off.</summary>
        public static readonly List<FlashlightBeam> All = new List<FlashlightBeam>();

        /// <summary>The flashlight the player held last.</summary>
        public static FlashlightBeam LastHeld { get; private set; }

        /// <summary>True when the player holds any flashlight (grabbed or attached).</summary>
        public static bool HeldAny
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                    if (All[i] != null && All[i].IsHeld) return true;
                return false;
            }
        }

        public FinaleConfig config;
        [Tooltip("Spot light child pointing forward (+Z).")]
        public Light spot;
        public bool startOn;

        public bool IsOn { get; private set; }
        public BeamMode Mode { get; private set; } = BeamMode.White;
        public bool Focus { get; private set; }
        public HoldMode Holding { get; private set; } = HoldMode.Grabbed;
        public bool IsAttached => Holding == HoldMode.Attached;
        /// <summary>Held by the player: grabbed (selected) or attached to a hand.</summary>
        public bool IsHeld => IsAttached || (grab != null && grab.isSelected);
        /// <summary>Hand that holds it (None when not held or unknown).</summary>
        public InteractorHandedness HeldBy { get; private set; }

        /// <summary>Current (blended) cone angle and range used by <see cref="Illuminates"/>.</summary>
        public float CurrentSpotAngle { get; private set; }
        public float CurrentRange { get; private set; }

        /// <summary>True when this beam is a freezing light (White, or UV when FinaleConfig.uvFreezes).</summary>
        public bool Freezes => IsOn && (Mode == BeamMode.White || (config != null && config.uvFreezes));

        XRGrabInteractable grab;
        Rigidbody body;
        Collider[] colliders;
        bool savedKinematic;
        RigidbodyInterpolation savedInterpolation;
        InputAction leftPrimary, rightPrimary, leftSecondary, rightSecondary, leftTrigger, rightTrigger;
        InputAction keyPrimary, keySecondary, keyToggle;
        float focusBlend;
        readonly RaycastHit[] hits = new RaycastHit[8];

        // ------------------------------------------------------------------ life cycle

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
            if (spot == null) spot = GetComponentInChildren<Light>(true);
            if (config == null) Debug.LogWarning("[Finale] FlashlightBeam has no FinaleConfig; using built-in values.", this);

            leftPrimary = Button("FlashlightLeftPrimary", "<XRController>{LeftHand}/primaryButton");
            rightPrimary = Button("FlashlightRightPrimary", "<XRController>{RightHand}/primaryButton");
            leftSecondary = Button("FlashlightLeftSecondary", "<XRController>{LeftHand}/secondaryButton");
            rightSecondary = Button("FlashlightRightSecondary", "<XRController>{RightHand}/secondaryButton");
            leftTrigger = Button("FlashlightLeftTrigger", "<XRController>{LeftHand}/triggerPressed");
            rightTrigger = Button("FlashlightRightTrigger", "<XRController>{RightHand}/triggerPressed");
            keyPrimary = Button("FlashlightKeyPrimary", config != null ? config.keyboardPrimary : "<Keyboard>/q");
            keySecondary = Button("FlashlightKeySecondary", config != null ? config.keyboardSecondary : "<Keyboard>/e");
            keyToggle = Button("FlashlightKeyToggle", config != null ? config.keyboardToggle : "<Keyboard>/t");

            SetupShadowTier();
            CurrentSpotAngle = BaseAngle;
            CurrentRange = BaseRange;
            IsOn = startOn;
            ApplyLight(true);
        }

        static InputAction Button(string name, string binding)
        {
            var a = new InputAction(name, InputActionType.Button);
            if (!string.IsNullOrEmpty(binding)) a.AddBinding(binding);
            return a;
        }

        IEnumerable<InputAction> Actions()
        {
            yield return leftPrimary;
            yield return rightPrimary;
            yield return leftSecondary;
            yield return rightSecondary;
            yield return leftTrigger;
            yield return rightTrigger;
            yield return keyPrimary;
            yield return keySecondary;
            yield return keyToggle;
        }

        void OnEnable()
        {
            grab.activated.AddListener(OnActivated);
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
            foreach (var a in Actions()) a.Enable();
            if (!All.Contains(this)) All.Add(this);
            RefreshActiveList();
        }

        void OnDisable()
        {
            grab.activated.RemoveListener(OnActivated);
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
            foreach (var a in Actions()) a.Disable();
            All.Remove(this);
            Active.Remove(this);
        }

        void OnDestroy()
        {
            foreach (var a in Actions()) a.Dispose();
            if (LastHeld == this) LastHeld = null;
        }

        /// <summary>URP shadow resolution tier of the spot (can only be set in play mode).</summary>
        void SetupShadowTier()
        {
            if (spot == null || !Application.isPlaying) return;
            var data = spot.GetUniversalAdditionalLightData();
            if (data != null) data.additionalLightsShadowResolutionTier = config != null ? config.beamShadowTier : 1;
        }

        // ------------------------------------------------------------------ input

        void OnActivated(ActivateEventArgs args) => SetOn(!IsOn);

        void OnGrabbed(SelectEnterEventArgs args)
        {
            LastHeld = this;
            HeldBy = args.interactorObject != null ? args.interactorObject.handedness : InteractorHandedness.None;
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (IsAttached) return;   // released because we attached it
            HeldBy = grab.isSelected && grab.firstInteractorSelecting != null ? grab.firstInteractorSelecting.handedness : InteractorHandedness.None;
            if (!grab.isSelected) Focus = false;
        }

        void Update()
        {
            if (IsHeld)
            {
                var hand = HeldBy;
                if (!IsAttached && grab.firstInteractorSelecting != null)
                {
                    hand = grab.firstInteractorSelecting.handedness;
                    HeldBy = hand;
                }
                bool primary = keyPrimary.WasPressedThisFrame();
                bool secondary = keySecondary.IsPressed();
                bool toggle = keyToggle.WasPressedThisFrame();
                if (hand != InteractorHandedness.Right)   // Left, or unknown: accept the left controller
                {
                    primary |= leftPrimary.WasPressedThisFrame();
                    secondary |= leftSecondary.IsPressed();
                    if (IsAttached) toggle |= leftTrigger.WasPressedThisFrame();
                }
                if (hand != InteractorHandedness.Left)
                {
                    primary |= rightPrimary.WasPressedThisFrame();
                    secondary |= rightSecondary.IsPressed();
                    if (IsAttached) toggle |= rightTrigger.WasPressedThisFrame();
                }
                if (toggle) SetOn(!IsOn);   // Grabbed: the trigger arrives through XRI activate instead
                if (primary) SetMode(Mode == BeamMode.White ? BeamMode.UV : BeamMode.White);
                Focus = secondary;
            }
            else
            {
                Focus = false;
            }
            ApplyLight(false);
        }

        // ------------------------------------------------------------------ holding

        /// <summary>
        /// Put the flashlight in a hand: parented to that hand's controller (found under the XR Origin by interactor
        /// handedness), aligned with its Attach point, kinematic, grab and colliders off. Returns false (and keeps the
        /// current state) when there is no such controller.
        /// </summary>
        public bool AttachToHand(InteractorHandedness hand)
        {
            if (hand == InteractorHandedness.None) hand = InteractorHandedness.Right;
            var controller = FinalePlayer.FindController(hand);
            if (controller == null)
            {
                Debug.LogWarning($"[Finale] flashlight: no {hand} controller under the XR Origin; cannot attach.", this);
                return false;
            }

            if (!IsAttached)
            {
                CancelGrab();
                savedKinematic = body != null && body.isKinematic;
                savedInterpolation = body != null ? body.interpolation : RigidbodyInterpolation.None;
            }
            if (body != null)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;   // interpolation would lag behind the moving hand
            }
            grab.enabled = false;
            foreach (var c in colliders) if (c != null) c.enabled = false;

            transform.SetParent(controller, false);
            // The grip (XRGrabInteractable attach point) sits on the controller origin, beam along its forward.
            Transform grip = grab.attachTransform != null ? grab.attachTransform : transform;
            Quaternion gripRot = Quaternion.Inverse(transform.rotation) * grip.rotation;
            Vector3 gripPos = transform.InverseTransformPoint(grip.position);
            Quaternion offsetRot = Quaternion.Euler(config != null ? config.attachLocalEuler : Vector3.zero);
            Vector3 offsetPos = config != null ? config.attachLocalPosition : Vector3.zero;
            Quaternion local = offsetRot * Quaternion.Inverse(gripRot);
            transform.localRotation = local;
            transform.localPosition = offsetPos - local * gripPos;

            Holding = HoldMode.Attached;
            HeldBy = hand;
            LastHeld = this;
            Debug.Log($"[Finale] flashlight attached to the {hand} hand", this);
            return true;
        }

        /// <summary>Back to a free object (Grabbed mode): unparented, physics and grab restored. Stays where it is.</summary>
        public void Detach()
        {
            if (!IsAttached) return;
            transform.SetParent(null, true);
            if (body != null)
            {
                body.isKinematic = savedKinematic;
                body.interpolation = savedInterpolation;
            }
            foreach (var c in colliders) if (c != null) c.enabled = true;
            grab.enabled = true;
            Holding = HoldMode.Grabbed;
            HeldBy = InteractorHandedness.None;
            Focus = false;
            Debug.Log("[Finale] flashlight detached", this);
        }

        /// <summary>
        /// Let go of the flashlight (detach / cancel every selection), optionally switch it off, and put it at
        /// position / rotation with no velocity. Used by the endings.
        /// </summary>
        public void PlaceAt(Vector3 position, Quaternion rotation, bool switchOff = true)
        {
            Detach();
            CancelGrab();
            if (switchOff) SetOn(false);
            Focus = false;
            HeldBy = InteractorHandedness.None;
            if (body != null)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.position = position;
                body.rotation = rotation;
            }
            transform.SetPositionAndRotation(position, rotation);
        }

        void CancelGrab()
        {
            if (!grab.isSelected) return;
            var manager = grab.interactionManager;
            if (manager != null) manager.CancelInteractableSelection((IXRSelectInteractable)grab);
        }

        // ------------------------------------------------------------------ state

        public void SetOn(bool on)
        {
            if (IsOn == on) return;
            IsOn = on;
            RefreshActiveList();
            ApplyLight(true);
            Debug.Log($"[Finale] flashlight {(on ? "on" : "off")} ({Mode})", this);
        }

        public void SetMode(BeamMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            ApplyLight(true);
            Debug.Log($"[Finale] flashlight mode {mode}", this);
        }

        void RefreshActiveList()
        {
            bool shouldBeActive = IsOn && isActiveAndEnabled;
            bool listed = Active.Contains(this);
            if (shouldBeActive && !listed) Active.Add(this);
            else if (!shouldBeActive && listed) Active.Remove(this);
        }

        // ------------------------------------------------------------------ light

        float BaseAngle => config != null ? config.beamSpotAngle : 32f;
        float BaseRange => config != null ? config.beamRange : 12f;
        float FocusAngle => config != null ? config.focusSpotAngle : 16f;
        float FocusRange => config != null ? config.focusRange : 18f;

        void ApplyLight(bool immediate)
        {
            float target = Focus ? 1f : 0f;
            float speed = config != null ? config.focusBlendSpeed : 8f;
            focusBlend = immediate ? target : Mathf.MoveTowards(focusBlend, target, speed * Time.deltaTime);
            CurrentSpotAngle = Mathf.Lerp(BaseAngle, FocusAngle, focusBlend);
            CurrentRange = Mathf.Lerp(BaseRange, FocusRange, focusBlend);

            if (spot == null) return;
            spot.enabled = IsOn;
            if (!IsOn) return;
            spot.type = LightType.Spot;
            spot.shadows = config != null ? config.beamShadows : LightShadows.Hard;
            spot.shadowNearPlane = config != null ? config.beamShadowNearPlane : 0.1f;
            spot.spotAngle = CurrentSpotAngle;
            spot.innerSpotAngle = CurrentSpotAngle * 0.6f;
            spot.range = CurrentRange;

            float intensity = config != null ? config.beamIntensity : 8f;
            intensity *= Mathf.Lerp(1f, config != null ? config.focusIntensityMultiplier : 1.4f, focusBlend);
            if (Mode == BeamMode.UV)
            {
                spot.color = config != null ? config.uvColor : new Color(0.55f, 0.25f, 1f);
                intensity *= config != null ? config.uvIntensityMultiplier : 0.35f;
            }
            else
            {
                spot.color = config != null ? config.beamWhiteColor : Color.white;
            }
            spot.intensity = intensity;
        }

        /// <summary>
        /// True when the beam is on and lights worldPoint: inside the current cone and range, with nothing between the
        /// lamp and the point (FinaleConfig.beamBlockMask; triggers, the player rig, flashlights and chasers are ignored).
        /// </summary>
        public bool Illuminates(Vector3 worldPoint)
        {
            if (!IsOn || spot == null) return false;
            Transform lamp = spot.transform;
            Vector3 origin = lamp.position;
            Vector3 to = worldPoint - origin;
            float distance = to.magnitude;
            if (distance < 1e-3f) return true;
            if (distance > CurrentRange) return false;
            if (Vector3.Angle(lamp.forward, to) > CurrentSpotAngle * 0.5f) return false;

            int mask = config != null ? config.beamBlockMask.value : ~0;
            int n = Physics.RaycastNonAlloc(origin, to / distance, hits, distance - 0.05f, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = hits[i].collider;
                if (col == null || IgnoredBlocker(col)) continue;
                return false;
            }
            return true;
        }

        bool IgnoredBlocker(Collider col)
        {
            Transform t = col.transform;
            if (t.IsChildOf(transform)) return true;                         // this flashlight
            if (col.GetComponentInParent<FlashlightBeam>() != null) return true;   // another flashlight
            if (col.GetComponentInParent<Chaser>() != null) return true;     // chasers never hide each other
            if (col.GetComponentInParent<XROrigin>() != null) return true;   // the player's own body / hands
            return false;
        }
    }
}
