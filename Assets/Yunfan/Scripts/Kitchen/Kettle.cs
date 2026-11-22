using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Fill at the tap, heat on a lit burner, whistles when it boils until picked up.
    [RequireComponent(typeof(PourSource))]
    public class Kettle : MonoBehaviour
    {
        public const string HotWater = "hot_water";
        public const string ColdWater = "cold_water";

        public float fillSeconds = 3f;
        public float boilSeconds = 8f;
        public FeedbackPlayer whistle;
        public FeedbackPlayer fullFeedback;

        public static readonly List<Kettle> All = new List<Kettle>();

        public bool IsHeld => grab.isSelected;

        PourSource pour;
        XRGrabInteractable grab;
        float water, heat;

        void Awake()
        {
            pour = GetComponent<PourSource>();
            grab = GetComponent<XRGrabInteractable>();
            grab.selectEntered.AddListener(_ => whistle.SetLoop(false));
            pour.hasContent = false;
            pour.contentId = ColdWater;
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        // called by the tap while the kettle is under it
        public void AddWater(float seconds)
        {
            if (water >= 1f) return;
            water += seconds / fillSeconds;
            pour.hasContent = true;
            if (water < 1f) return;
            fullFeedback.Play();
            GameEvents.Raise("kettle_filled");
            HintPanel.Toast("The kettle is full.", transform.position, false);
        }

        // called by a lit burner while the kettle stands on it
        public void AddHeat(float seconds)
        {
            if (water < 1f)
            {
                HintPanel.Toast("The kettle needs water. Fill it at the tap first.", transform.position);
                return;
            }
            if (heat >= 1f) return;
            heat += seconds / boilSeconds;
            if (heat < 1f) return;
            pour.contentId = HotWater;
            whistle.SetLoop(true);
            GameEvents.Raise("kettle_boiled");
        }
    }
}
