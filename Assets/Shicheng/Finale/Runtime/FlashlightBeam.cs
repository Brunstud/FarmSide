using System;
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
    /// <summary>A grabbed or attached flashlight. The holding hand controls the shared light and detection cone.</summary>
    [DefaultExecutionOrder(-20)]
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

        public static bool HeldOnAny
        {
            get
            {
                foreach (var beam in Active)
                    if (beam != null && beam.IsHeld) return true;
                return false;
            }
        }

        public static event Action<FlashlightBeam> Flashed;
        internal enum SoundCue { Toggle, Mode, Flash, Ready }
        internal static event Action<FlashlightBeam, SoundCue> AudioCue;
        bool flashReadyPending;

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
        public bool IsHeld => IsAttached || (grab != null && grab.isSelected && HeldBy != InteractorHandedness.None);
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
        InputAction leftFlash, rightFlash, leftAxis, rightAxis;
        InputAction keyPrimary, keySecondary, keyToggle, keyFlash, keyNarrow, keyWiden;
        float focusBlend, beamWidth;
        float flashUntil = float.NegativeInfinity;
        float flashReadyAt = float.NegativeInfinity;
        public bool IsFlashing => IsOn && Mode == BeamMode.White && Time.time < flashUntil;
        readonly RaycastHit[] hits = new RaycastHit[8];
        static readonly int UVPositionId = Shader.PropertyToID("_FinaleUVPosition");
        static readonly int UVDirectionId = Shader.PropertyToID("_FinaleUVDirection");
        static readonly int UVConeId = Shader.PropertyToID("_FinaleUVCone");
        static readonly int UVEnabledId = Shader.PropertyToID("_FinaleUVEnabled");
        static bool uvPublished;
        Vector3 uvPosition, uvDirection;
        float uvCosInner, uvCosOuter, uvFadeStart;

        float InnerAngleRatio => config != null ? Mathf.Clamp(config.beamInnerAngleRatio, 0.01f, 0.99f) : 0.6f;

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
            leftFlash = Button("FlashlightLeftFlash", "<XRController>{LeftHand}/primary2DAxisClick");
            rightFlash = Button("FlashlightRightFlash", "<XRController>{RightHand}/primary2DAxisClick");
            leftAxis = new InputAction("FlashlightLeftAxis", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
            rightAxis = new InputAction("FlashlightRightAxis", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
            if (FinaleConfig.DebugEnabled && config != null)
            {
                keyPrimary = Button("FlashlightKeyPrimary", config.keyboardPrimary);
                keySecondary = Button("FlashlightKeySecondary", config.keyboardSecondary);
                keyToggle = Button("FlashlightKeyToggle", config.keyboardToggle);
                keyFlash = Button("FlashlightKeyFlash", config.keyboardFlash);
                keyNarrow = Button("FlashlightKeyNarrow", config.keyboardBeamNarrow);
                keyWiden = Button("FlashlightKeyWiden", config.keyboardBeamWiden);
            }

            SetupShadowTier();
            if (config != null)
                beamWidth = config.DefaultBeamWidth;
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
            yield return leftFlash;
            yield return rightFlash;
            yield return leftAxis;
            yield return rightAxis;
            if (keyPrimary == null) yield break;
            yield return keyPrimary;
            yield return keySecondary;
            yield return keyToggle;
            yield return keyFlash;
            yield return keyNarrow;
            yield return keyWiden;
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

        void OnActivated(ActivateEventArgs args)
        {
            if (!IsAttached && grab.firstInteractorSelecting == args.interactorObject
                && HeldBy != InteractorHandedness.None)
                SetOn(!IsOn);
        }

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
            if (flashReadyPending && Time.time >= flashReadyAt)
            {
                flashReadyPending = false;
                if (IsHeld) AudioCue?.Invoke(this, SoundCue.Ready);
            }
            if (!IsHeld)
            {
                Focus = false;
                ApplyLight(false);
                return;
            }

            bool primary = keyPrimary?.WasPressedThisFrame() == true;
            bool secondary = keySecondary?.IsPressed() == true;
            bool toggle = keyToggle?.WasPressedThisFrame() == true;
            bool flash = keyFlash?.WasPressedThisFrame() == true;
            float y = 0f;
            if (HeldBy == InteractorHandedness.Left)
            {
                primary |= leftPrimary.WasPressedThisFrame();
                secondary |= leftSecondary.IsPressed();
                toggle |= IsAttached && leftTrigger.WasPressedThisFrame();
                flash |= leftFlash.WasPressedThisFrame();
                y = leftAxis.ReadValue<Vector2>().y;
            }
            else if (HeldBy == InteractorHandedness.Right)
            {
                primary |= rightPrimary.WasPressedThisFrame();
                secondary |= rightSecondary.IsPressed();
                toggle |= IsAttached && rightTrigger.WasPressedThisFrame();
                flash |= rightFlash.WasPressedThisFrame();
                y = rightAxis.ReadValue<Vector2>().y;
            }

            if (toggle) SetOn(!IsOn);
            if (primary) SetMode(Mode == BeamMode.White ? BeamMode.UV : BeamMode.White);
            Focus = secondary;
            if (config != null)
            {
                if (Mathf.Abs(y) < config.beamWidthDeadzone) y = 0f;
                if (keyWiden?.IsPressed() == true) y += 1f;
                if (keyNarrow?.IsPressed() == true) y -= 1f;
                beamWidth = Mathf.Clamp01(beamWidth + Mathf.Clamp(y, -1f, 1f) * config.beamWidthAdjustSpeed * Time.deltaTime);
                if (flash) TryFlash();
            }
            ApplyLight(false);
        }

        void TryFlash()
        {
            if (!IsOn || Mode != BeamMode.White || Time.time < flashReadyAt) return;
            flashUntil = Time.time + config.flashSeconds;
            flashReadyAt = Time.time + config.flashCooldown;
            flashReadyPending = true;
            AudioCue?.Invoke(this, SoundCue.Flash);
            Flashed?.Invoke(this);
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
            if (!on) flashUntil = float.NegativeInfinity;
            RefreshActiveList();
            ApplyLight(true);
            AudioCue?.Invoke(this, SoundCue.Toggle);
            Debug.Log($"[Finale] flashlight {(on ? "on" : "off")} ({Mode})", this);
        }

        public void SetMode(BeamMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            if (mode == BeamMode.UV) flashUntil = float.NegativeInfinity;
            ApplyLight(true);
            AudioCue?.Invoke(this, SoundCue.Mode);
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

        float BaseAngle => config != null ? Mathf.Lerp(config.beamNarrowAngle, config.beamWideAngle, beamWidth) : 32f;
        float BaseRange => config != null ? Mathf.Lerp(config.beamNarrowRange, config.beamWideRange, beamWidth) : 12f;
        float FocusAngle => config != null ? config.focusSpotAngle : 16f;
        float FocusRange => config != null ? config.focusRange : 18f;

        void ApplyLight(bool immediate)
        {
            float target = Focus ? 1f : 0f;
            float speed = config != null ? config.focusBlendSpeed : 8f;
            focusBlend = immediate ? target : Mathf.MoveTowards(focusBlend, target, speed * Time.deltaTime);
            CurrentSpotAngle = Mathf.Lerp(BaseAngle, FocusAngle, focusBlend);
            CurrentRange = Mathf.Lerp(BaseRange, FocusRange, focusBlend);
            if (IsFlashing)
            {
                CurrentSpotAngle = config.flashSpotAngle;
                CurrentRange = config.flashRange;
            }

            if (spot == null) return;
            spot.enabled = IsOn;
            if (!IsOn) return;
            spot.type = LightType.Spot;
            spot.shadows = config != null ? config.beamShadows : LightShadows.Hard;
            spot.shadowNearPlane = config != null ? config.beamShadowNearPlane : 0.1f;
            spot.spotAngle = CurrentSpotAngle;
            spot.innerSpotAngle = CurrentSpotAngle * InnerAngleRatio;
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
            spot.intensity = IsFlashing ? intensity * config.flashIntensityMultiplier : intensity;
        }

        /// <summary>
        /// True when the beam is on and lights worldPoint: inside the current cone and range, with nothing between the
        /// lamp and the point (FinaleConfig.beamBlockMask; triggers, the player rig, flashlights and chasers are ignored).
        /// </summary>
        public bool Illuminates(Vector3 worldPoint) => Illuminates(worldPoint, CurrentSpotAngle, CurrentRange);

        public bool FlashIlluminates(Vector3 worldPoint) =>
            config != null && Illuminates(worldPoint, config.flashSpotAngle, config.flashRange);

        /// <summary>Publish one beam, and use the same pose for the note ray tests during this frame.</summary>
        internal static FlashlightBeam PublishUV(bool inFinale, FinaleConfig cfg)
        {
            FlashlightBeam beam = null;
            if (inFinale)
            {
                beam = LastHeld != null && LastHeld.isActiveAndEnabled && LastHeld.IsHeld ? LastHeld : null;
                for (int i = 0; beam == null && i < All.Count; i++)
                    if (All[i] != null && All[i].IsHeld) beam = All[i];
                for (int i = 0; beam == null && i < Active.Count; i++)
                    if (Active[i] != null && Active[i].Mode == BeamMode.UV) beam = Active[i];
            }

            if (beam == null || !beam.IsOn || beam.Mode != BeamMode.UV || beam.spot == null || beam.CurrentRange <= 0f)
            {
                if (uvPublished) Shader.SetGlobalFloat(UVEnabledId, 0f);
                uvPublished = false;
                return null;
            }

            Transform lamp = beam.spot.transform;
            float halfAngle = beam.CurrentSpotAngle * 0.5f * Mathf.Deg2Rad;
            beam.uvPosition = lamp.position;
            beam.uvDirection = lamp.forward;
            beam.uvCosInner = Mathf.Cos(halfAngle * beam.InnerAngleRatio);
            beam.uvCosOuter = Mathf.Cos(halfAngle);
            beam.uvFadeStart = Mathf.Clamp(cfg.uvRangeFadeStart, 0.01f, 0.99f);
            Shader.SetGlobalVector(UVPositionId, beam.uvPosition);
            Shader.SetGlobalVector(UVDirectionId, beam.uvDirection);
            Shader.SetGlobalVector(UVConeId, new Vector4(beam.uvCosInner, beam.uvCosOuter, beam.CurrentRange, beam.uvFadeStart));
            if (!uvPublished) Shader.SetGlobalFloat(UVEnabledId, 1f);
            uvPublished = true;
            return beam;
        }

        internal bool UVCanReach(Vector3 centre, float radius)
        {
            Vector3 to = centre - uvPosition;
            float distance = to.magnitude;
            if (distance - radius >= CurrentRange) return false;
            if (distance <= radius) return true;
            float slack = Mathf.Asin(radius / distance) * Mathf.Rad2Deg;
            return Vector3.Angle(uvDirection, to) <= CurrentSpotAngle * 0.5f + slack;
        }

        internal float UVExposure(Vector3 worldPoint)
        {
            Vector3 to = worldPoint - uvPosition;
            float distance = to.magnitude;
            float cosine = Vector3.Dot(uvDirection, to) / Mathf.Max(distance, 0.0001f);
            float angle = Mathf.InverseLerp(uvCosOuter, uvCosInner, cosine);
            float range = Mathf.InverseLerp(CurrentRange * uvFadeStart, CurrentRange, distance);
            return Mathf.SmoothStep(0f, 1f, angle) * Mathf.SmoothStep(1f, 0f, range);
        }

        internal bool HasUVLineOfSight(Vector3 worldPoint) => HasClearPath(uvPosition, worldPoint - uvPosition);

        internal bool HasReaderLineOfSight(Vector3 head, Vector3 worldPoint) => HasClearPath(head, worldPoint - head);

        bool Illuminates(Vector3 worldPoint, float angle, float range)
        {
            if (!IsOn || spot == null) return false;
            Transform lamp = spot.transform;
            Vector3 origin = lamp.position;
            Vector3 to = worldPoint - origin;
            float distance = to.magnitude;
            if (distance < 1e-3f) return true;
            if (distance > range) return false;
            if (Vector3.Angle(lamp.forward, to) > angle * 0.5f) return false;
            return HasClearPath(origin, to);
        }

        bool HasClearPath(Vector3 origin, Vector3 to)
        {
            float distance = to.magnitude;
            if (distance < 1e-3f) return true;
            int mask = config != null ? config.beamBlockMask.value : ~0;
            int n = Physics.RaycastNonAlloc(origin, to / distance, hits, distance, mask, QueryTriggerInteraction.Ignore);
            var blockers = hits;
            if (n == hits.Length)
            {
                blockers = Physics.RaycastAll(origin, to / distance, distance, mask, QueryTriggerInteraction.Ignore);
                n = blockers.Length;
            }
            for (int i = 0; i < n; i++)
            {
                var col = blockers[i].collider;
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
