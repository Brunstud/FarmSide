using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Poke button. The XRPokeFilter on the same object turns a fingertip push into a select.
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PressButton : MonoBehaviour
    {
        public Transform cap;       // moves along its local -Y
        public float pressDepth = 0.008f;
        public FeedbackPlayer feedback;

        public event Action Pressed;

        Vector3 capRest;
        float lastPress = -1f;

        void Awake()
        {
            capRest = cap.localPosition;
            GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Press());
        }

        void Press()
        {
            if (Time.time - lastPress < 0.35f) return;
            lastPress = Time.time;
            if (feedback != null) feedback.Play();
            TutorialPopup.CompleteFor(this);
            Pressed?.Invoke();
        }

        void Update()
        {
            // cap dips and comes back over 0.3 s
            float t = Mathf.Clamp01((Time.time - lastPress) / 0.3f);
            cap.localPosition = capRest - Vector3.up * (pressDepth * Mathf.Sin(t * Mathf.PI));
        }
    }
}
