using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    /// <summary>
    /// Shows a short instruction next to an object the first time the player meets it.
    /// It appears when the player is close and looking at it (or hovering it with a hand),
    /// and is dismissed for good once the interaction has been performed.
    /// Other scripts call <see cref="CompleteFor"/> or <see cref="Complete"/> when that happens.
    /// Popups sharing the same <see cref="key"/> are dismissed together.
    /// </summary>
    public class TutorialPopup : MonoBehaviour
    {
        [Tooltip("Tutorials with the same key count as one lesson.")]
        public string key;
        [TextArea] public string message;
        [Tooltip("Where the panel floats, relative to this object, in world axes.")]
        public Vector3 worldOffset = new Vector3(0f, 0.25f, 0f);
        public float showDistance = 1.5f;
        [Tooltip("Half angle of the view cone inside which the popup shows.")]
        public float lookAngle = 28f;
        [Tooltip("Optional: hovering this interactable also shows the popup.")]
        public XRBaseInteractable interactable;
        [Tooltip("Dismiss as soon as the interactable is grabbed or selected.")]
        public bool completeOnSelect;

        static readonly HashSet<string> completedKeys = new HashSet<string>();
        static readonly List<TutorialPopup> all = new List<TutorialPopup>();

        HintPanel panel;
        bool hovered;

        public bool IsCompleted => completedKeys.Contains(key);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            completedKeys.Clear();
            all.Clear();
        }

        /// <summary>Marks the lesson with this key as learned.</summary>
        public static void Complete(string key)
        {
            if (string.IsNullOrEmpty(key) || !completedKeys.Add(key)) return;
            foreach (var p in all)
                if (p.key == key && p.panel != null) p.panel.Hide();
        }

        /// <summary>Marks the lesson attached to this object (or its parents or children) as learned.</summary>
        public static void CompleteFor(Component source)
        {
            if (source == null) return;
            var p = source.GetComponentInParent<TutorialPopup>();
            if (p == null) p = source.GetComponentInChildren<TutorialPopup>();
            if (p != null) Complete(p.key);
        }

        void OnEnable()
        {
            all.Add(this);
            if (interactable == null) interactable = GetComponent<XRBaseInteractable>();
            if (interactable != null)
            {
                interactable.hoverEntered.AddListener(OnHoverEntered);
                interactable.hoverExited.AddListener(OnHoverExited);
                interactable.selectEntered.AddListener(OnSelectEntered);
            }
        }

        void OnDisable()
        {
            all.Remove(this);
            if (interactable != null)
            {
                interactable.hoverEntered.RemoveListener(OnHoverEntered);
                interactable.hoverExited.RemoveListener(OnHoverExited);
                interactable.selectEntered.RemoveListener(OnSelectEntered);
            }
            hovered = false;
            if (panel != null) panel.Hide();
        }

        void OnHoverEntered(HoverEnterEventArgs _) { hovered = true; }
        void OnHoverExited(HoverExitEventArgs _) { hovered = interactable != null && interactable.isHovered; }
        void OnSelectEntered(SelectEnterEventArgs _) { if (completeOnSelect) Complete(key); }

        void Update()
        {
            bool show = !IsCompleted && (hovered || PlayerIsLooking());
            if (show)
            {
                if (panel == null) panel = HintPanel.Create("Tutorial_" + key);
                panel.transform.position = transform.position + worldOffset;
                if (!panel.IsShown) panel.Show(message, HintStyle.Tutorial);
            }
            else if (panel != null && panel.IsShown)
            {
                panel.Hide();
            }
        }

        bool PlayerIsLooking()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 to = transform.position + worldOffset * 0.5f - cam.transform.position;
            float limit = panel != null && panel.IsShown ? showDistance * 1.25f : showDistance;
            if (to.magnitude > limit) return false;
            float angle = Vector3.Angle(cam.transform.forward, to);
            return angle < (panel != null && panel.IsShown ? lookAngle * 1.4f : lookAngle);
        }

        void OnDestroy()
        {
            if (panel != null) Destroy(panel.gameObject);
        }
    }
}
