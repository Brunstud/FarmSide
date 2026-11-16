using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    /// <summary>
    /// Kettle: filled under a running tap, heated on a lit burner, whistles when it boils and
    /// keeps whistling until it is picked up, then pours hot water when tilted.
    /// </summary>
    [RequireComponent(typeof(PourSource))]
    public class Kettle : MonoBehaviour
    {
        public const string HotWater = "hot_water";
        public const string ColdWater = "cold_water";

        public float fillSeconds = 3f;
        public float boilSeconds = 8f;
        [Tooltip("Seconds of pouring a full kettle holds.")]
        public float pourSeconds = 8f;
        public LoopFeedback whistle;
        public LoopFeedback steam;
        public FeedbackPlayer fullFeedback;

        public static readonly List<Kettle> All = new List<Kettle>();

        /// <summary>0 empty .. 1 full.</summary>
        public float Water { get; private set; }
        /// <summary>0 cold .. 1 boiling.</summary>
        public float Heat { get; private set; }
        public bool Boiled { get; private set; }
        public bool IsHeld => grab != null && grab.isSelected;

        PourSource pour;
        XRGrabInteractable grab;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); }

        void Awake()
        {
            pour = GetComponent<PourSource>();
            grab = GetComponent<XRGrabInteractable>();
            Refresh();
        }

        void OnEnable()
        {
            All.Add(this);
            pour.Pouring += OnPouring;
            if (grab != null) grab.selectEntered.AddListener(OnGrabbed);
        }

        void OnDisable()
        {
            All.Remove(this);
            pour.Pouring -= OnPouring;
            if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
        }

        void OnGrabbed(SelectEnterEventArgs _)
        {
            if (whistle != null) whistle.SetActive(false);
        }

        /// <summary>Called by a running tap while the kettle is under it.</summary>
        public void AddWater(float seconds)
        {
            if (Water >= 1f) return;
            Water = Mathf.Min(1f, Water + seconds / fillSeconds);
            // Cold water cools the kettle down again.
            Heat = Mathf.Max(0f, Heat - seconds / fillSeconds);
            if (Heat < 0.95f) SetBoiled(false);
            if (Water >= 1f)
            {
                if (fullFeedback != null) fullFeedback.Play();
                HintToast.Info("The kettle is full.", transform.position);
            }
            Refresh();
        }

        /// <summary>Called by a lit burner while the kettle stands on it.</summary>
        public void AddHeat(float seconds)
        {
            if (Water <= 0.05f)
            {
                HintToast.Error("The kettle is empty. Fill it at the tap first.", transform.position);
                return;
            }
            if (Boiled) return;
            Heat = Mathf.Min(1f, Heat + seconds / boilSeconds);
            if (Heat >= 1f)
            {
                SetBoiled(true);
                if (whistle != null && !IsHeld) whistle.SetActive(true);
            }
            Refresh();
        }

        void OnPouring(float seconds)
        {
            Water = Mathf.Max(0f, Water - seconds / pourSeconds);
            if (Water <= 0f)
            {
                Heat = 0f;
                SetBoiled(false);
            }
            Refresh();
        }

        void SetBoiled(bool boiled)
        {
            if (Boiled == boiled) return;
            Boiled = boiled;
            if (!boiled && whistle != null) whistle.SetActive(false);
        }

        void Refresh()
        {
            pour.hasContent = Water > 0f;
            pour.contentId = Boiled ? HotWater : ColdWater;
            if (steam != null) steam.SetActive(Boiled);
        }
    }
}
