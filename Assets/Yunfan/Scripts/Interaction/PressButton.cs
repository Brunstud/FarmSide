using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    /// <summary>
    /// A push button. It sits on an XRSimpleInteractable: with a poke filter on the same object it
    /// is pressed by pushing a fingertip (or controller tip) into it, and it can also be pressed
    /// by pointing at it and squeezing the grip. The cap moves in and eases back out.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PressButton : MonoBehaviour
    {
        [Tooltip("Visual part that moves when pressed. Moves along its local -Y.")]
        public Transform cap;
        public float pressDepth = 0.008f;
        public float cooldown = 0.35f;
        public FeedbackPlayer feedback;

        /// <summary>Raised once per press.</summary>
        public event Action Pressed;

        XRSimpleInteractable interactable;
        Vector3 capRest;
        float lastPress = -10f;
        float anim = 1f;

        void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            if (cap != null) capRest = cap.localPosition;
        }

        void OnEnable() { interactable.selectEntered.AddListener(OnSelect); }
        void OnDisable() { interactable.selectEntered.RemoveListener(OnSelect); }

        void OnSelect(SelectEnterEventArgs _) { Press(); }

        public void Press()
        {
            if (Time.time - lastPress < cooldown) return;
            lastPress = Time.time;
            anim = 0f;
            if (feedback != null) feedback.Play();
            TutorialPopup.CompleteFor(this);
            Pressed?.Invoke();
        }

        void Update()
        {
            if (cap == null || anim >= 1f) return;
            anim = Mathf.Min(1f, anim + Time.deltaTime / 0.3f);
            // Goes in quickly, comes back with a small overshoot.
            float inAmount = anim < 0.25f ? anim / 0.25f : 1f - Ease.OutBack((anim - 0.25f) / 0.75f);
            cap.localPosition = capRest - Vector3.up * (pressDepth * inAmount);
        }
    }
}
