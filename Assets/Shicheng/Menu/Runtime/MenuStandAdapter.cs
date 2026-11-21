using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace FarmSide.Menu
{
    // Fits the farm stand to the player's head height. The generated layout is authored for
    // MenuConfig.fitDesignEyeHeight; at runtime only height deltas are applied on top of the
    // authored transforms, so manual layout tweaks survive as offsets. Kuri stays on the ground.
    [DefaultExecutionOrder(60)]
    public sealed class MenuStandAdapter : MonoBehaviour
    {
        [System.Serializable]
        public struct Fit
        {
            public float counterBelowEye, counterMin, counterMax, signAboveEye, signClearance, signHalfHeight;
        }

        public readonly struct Layout
        {
            public readonly float counter, sign;
            public Layout(float counterHeight, float signCentre)
            {
                counter = counterHeight;
                sign = signCentre;
            }
        }

        /// <summary>Counter top and signboard centre heights (metres above the stand floor) for an eye height.</summary>
        public static Layout Compute(float eyeHeight, Fit fit)
        {
            float counter = Mathf.Clamp(eyeHeight - fit.counterBelowEye, fit.counterMin, fit.counterMax);
            float sign = Mathf.Max(eyeHeight + fit.signAboveEye, counter + fit.signClearance + fit.signHalfHeight);
            return new Layout(counter, sign);
        }

        public static bool IsTrackedEye(float eyeHeight, Vector2 range) => eyeHeight >= range.x && eyeHeight <= range.y;

        [SerializeField] MenuConfig config;
        [SerializeField] MenuController menu;
        [Tooltip("Moved with the counter top height.")]
        [SerializeField] Transform[] counterFollowers = System.Array.Empty<Transform>();
        [Tooltip("Moved with the signboard centre height.")]
        [SerializeField] Transform[] signFollowers = System.Array.Empty<Transform>();
        [Tooltip("Pivot on the floor; Y scale follows the counter height (legs, skirt).")]
        [SerializeField] Transform[] counterScaled = System.Array.Empty<Transform>();
        [Tooltip("Pivot on the floor; Y scale follows the signboard top (posts).")]
        [SerializeField] Transform[] signScaled = System.Array.Empty<Transform>();
        [Tooltip("Pivots at the crate arc centre. Rotated by half a slot when Farm Life is shown.")]
        [SerializeField] Transform[] rowPivots = System.Array.Empty<Transform>();
        [SerializeField] GameObject farmLifeCrate;
        [Tooltip("Enabled only while the menu pages are hidden (Ending A free roam), so they never block rays.")]
        [SerializeField] GameObject[] freeRoamColliders = System.Array.Empty<GameObject>();
        [Tooltip("Height of the post tops above the signboard top.")]
        [SerializeField] float postCap = 0.10f;

        static readonly List<XRInputSubsystem> inputs = new();

        Vector3[] counterBase, signBase, counterScaleBase, signScaleBase;
        Quaternion[] rowBase;
        Layout design;
        float shownEye, targetEye, candidateEye, candidateSince = -1f, blendSpeed;
        int colliderState = -1;
        bool captured, farmLifeShown, previewLocked;

        public float CurrentEyeHeight => shownEye;

        public void Configure(MenuConfig settings, MenuController controller, Transform[] counter, Transform[] sign,
            Transform[] scaledWithCounter, Transform[] scaledWithSign, Transform[] pivots, GameObject farmLifeProp,
            GameObject[] colliders, float postTopAboveSign)
        {
            config = settings;
            menu = controller;
            counterFollowers = counter;
            signFollowers = sign;
            counterScaled = scaledWithCounter;
            signScaled = scaledWithSign;
            rowPivots = pivots;
            farmLifeCrate = farmLifeProp;
            freeRoamColliders = colliders;
            postCap = postTopAboveSign;
        }

        void Awake()
        {
            Capture();
            SetColliders(false);
        }

        void OnEnable()
        {
            SubsystemManager.GetSubsystems(inputs);
            foreach (var input in inputs) input.trackingOriginUpdated += TrackingOriginUpdated;
        }

        void OnDisable()
        {
            SubsystemManager.GetSubsystems(inputs);
            foreach (var input in inputs) input.trackingOriginUpdated -= TrackingOriginUpdated;
        }

        // A recentre or floor change restarts the stability window.
        void TrackingOriginUpdated(XRInputSubsystem input) => candidateSince = -1f;

        void Capture()
        {
            if (captured || config == null) return;
            captured = true;
            design = Compute(config.fitDesignEyeHeight, config.StandFit);
            shownEye = targetEye = config.fitDesignEyeHeight;
            counterBase = Positions(counterFollowers);
            signBase = Positions(signFollowers);
            counterScaleBase = Scales(counterScaled);
            signScaleBase = Scales(signScaled);
            rowBase = new Quaternion[rowPivots.Length];
            for (int i = 0; i < rowPivots.Length; i++)
                rowBase[i] = rowPivots[i] != null ? rowPivots[i].localRotation : Quaternion.identity;

            static Vector3[] Positions(Transform[] items)
            {
                var result = new Vector3[items.Length];
                for (int i = 0; i < items.Length; i++) if (items[i] != null) result[i] = items[i].localPosition;
                return result;
            }

            static Vector3[] Scales(Transform[] items)
            {
                var result = new Vector3[items.Length];
                for (int i = 0; i < items.Length; i++) if (items[i] != null) result[i] = items[i].localScale;
                return result;
            }
        }

        /// <summary>Shows the carrot crate and recentres the crate row by half a slot.</summary>
        public void SetFarmLifeSlot(bool visible)
        {
            Capture();
            if (config == null) return;
            farmLifeShown = visible;
            if (farmLifeCrate != null) farmLifeCrate.SetActive(visible);
            var turn = Quaternion.Euler(0f, visible ? config.crateSlotDegrees * 0.5f : 0f, 0f);
            for (int i = 0; i < rowPivots.Length; i++)
                if (rowPivots[i] != null) rowPivots[i].localRotation = turn * rowBase[i];
        }

        internal bool FarmLifeShown => farmLifeShown;

        void Update()
        {
            if (config == null || menu == null) return;
            var page = menu.CurrentPage;
            SetColliders(page == MenuController.Page.Hidden);

            // Sample only on Home. Settings changes (Player Height) are applied after the player leaves Settings.
            if (page == MenuController.Page.Home && !previewLocked) Sample();
            else candidateSince = -1f;

            if (!Mathf.Approximately(shownEye, targetEye))
            {
                shownEye = Mathf.MoveTowards(shownEye, targetEye, blendSpeed * Time.unscaledDeltaTime);
                Apply(shownEye);
            }
        }

        void Sample()
        {
            var viewer = Camera.main;
            if (viewer == null) return;
            float eye = viewer.transform.position.y - transform.position.y;
            if (!IsTrackedEye(eye, config.fitTrackedEyeRange))
            {
                candidateSince = -1f;
                return;
            }

            float now = Time.unscaledTime;
            if (candidateSince < 0f || Mathf.Abs(eye - candidateEye) > config.fitStableTolerance)
            {
                candidateEye = eye;
                candidateSince = now;
                return;
            }
            if (now - candidateSince < config.fitStableSeconds) return;
            if (Mathf.Abs(candidateEye - targetEye) <= config.fitStableTolerance * 0.5f) return;

            targetEye = candidateEye;
            blendSpeed = Mathf.Abs(targetEye - shownEye) / Mathf.Max(0.01f, config.fitBlendSeconds);
        }

        void Apply(float eye)
        {
            var layout = Compute(eye, config.StandFit);
            float counterShift = layout.counter - design.counter;
            float signShift = layout.sign - design.sign;
            Shift(counterFollowers, counterBase, counterShift);
            Shift(signFollowers, signBase, signShift);
            Stretch(counterScaled, counterScaleBase, layout.counter / Mathf.Max(0.01f, design.counter));
            float postTop = config.StandFit.signHalfHeight + postCap;
            Stretch(signScaled, signScaleBase, (layout.sign + postTop) / Mathf.Max(0.01f, design.sign + postTop));
        }

        void Shift(Transform[] items, Vector3[] basePositions, float shift)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null) continue;
                // Followers may sit under rotated parents; shift along the stand's up axis.
                var offset = item.parent != null ? item.parent.InverseTransformVector(transform.up * shift) : Vector3.up * shift;
                item.localPosition = basePositions[i] + offset;
            }
        }

        static void Stretch(Transform[] items, Vector3[] baseScales, float ratio)
        {
            for (int i = 0; i < items.Length; i++)
                if (items[i] != null) items[i].localScale = new Vector3(baseScales[i].x, baseScales[i].y * ratio, baseScales[i].z);
        }

        void SetColliders(bool enabled)
        {
            int state = enabled ? 1 : 0;
            if (colliderState == state) return;
            colliderState = state;
            foreach (var group in freeRoamColliders)
                if (group != null && group.activeSelf != enabled) group.SetActive(enabled);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [ContextMenu("Preview Height/Seated 1.20 m")] void PreviewSeated() => PreviewEye(1.20f);
        [ContextMenu("Preview Height/Short 1.45 m")] void PreviewShort() => PreviewEye(1.45f);
        [ContextMenu("Preview Height/Design")] void PreviewDesign() => PreviewEye(config.fitDesignEyeHeight);
        [ContextMenu("Preview Height/Tall 1.85 m")] void PreviewTall() => PreviewEye(1.85f);
        [ContextMenu("Preview Height/Live Headset")] void PreviewLive() { previewLocked = false; candidateSince = -1f; }

        void PreviewEye(float eye)
        {
            if (!Application.isPlaying) return;
            Capture();
            previewLocked = true;
            targetEye = eye;
            blendSpeed = Mathf.Abs(targetEye - shownEye) / Mathf.Max(0.01f, config.fitBlendSeconds);
            candidateSince = -1f;
        }
#endif
    }
}
