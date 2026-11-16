using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    /// <summary>
    /// A zone (trigger collider on this object) that has to be worked on with a specific tool.
    /// Hit mode counts separate strikes (chopping, inserting); Rub mode adds up how far the tool
    /// moves while inside (scrubbing, stirring, sweeping). The wrong tool, or a bare hand, gives a hint.
    /// </summary>
    public class ToolTarget : MonoBehaviour
    {
        public enum Mode { Hit, Rub }

        public string requiredTool;
        public Mode mode = Mode.Hit;
        [Tooltip("Hit mode: strikes needed.")]
        public int hitsNeeded = 4;
        [Tooltip("Hit mode: slowest tool speed that counts as a strike (m/s).")]
        public float minHitSpeed = 0.15f;
        public float hitCooldown = 0.25f;
        [Tooltip("Rub mode: total distance the tool has to travel inside the zone (m).")]
        public float rubDistanceNeeded = 1.5f;
        [Tooltip("The tool only works while it is held.")]
        public bool requireHeld = true;

        [Header("Hints")]
        public string wrongToolHint = "You need the right tool for this.";
        public string emptyHandHint = "";
        [Tooltip("Optional: selecting this with an empty hand shows the empty-hand hint.")]
        public XRBaseInteractable touchInteractable;
        [Tooltip("While locked the right tool does nothing and shows the locked hint.")]
        public bool locked;
        public string lockedHint = "";

        [Tooltip("Key of the tutorial popup (usually on the tool) that the first successful step dismisses.")]
        public string tutorialKey;

        [Header("Feedback")]
        public FeedbackPlayer stepFeedback;
        public FeedbackPlayer completeFeedback;
        [Tooltip("Rub mode: distance between two step feedbacks (m).")]
        public float rubFeedbackEvery = 0.25f;

        /// <summary>Progress 0..1 after each step.</summary>
        public event Action<float> Progressed;
        public event Action Completed;

        public float Progress { get; private set; }
        public bool IsComplete { get; private set; }

        int hits;
        float rubbed, sinceFeedback, lastHit = -10f;
        Tool current;
        Vector3 lastTip;

        void OnEnable()
        {
            if (touchInteractable != null) touchInteractable.selectEntered.AddListener(OnTouched);
        }

        void OnDisable()
        {
            if (touchInteractable != null) touchInteractable.selectEntered.RemoveListener(OnTouched);
            current = null;
        }

        void OnTouched(SelectEnterEventArgs _)
        {
            if (!IsComplete) HintToast.Error(emptyHandHint, transform.position);
        }

        public void ResetProgress()
        {
            hits = 0;
            rubbed = 0f;
            Progress = 0f;
            IsComplete = false;
        }

        Tool Accept(Collider other)
        {
            if (IsComplete) return null;
            var tool = other.GetComponentInParent<Tool>();
            if (tool == null) return null;
            if (requireHeld && !tool.IsHeld) return null;
            if (tool.toolId != requiredTool)
            {
                HintToast.Error(wrongToolHint, transform.position);
                return null;
            }
            if (locked)
            {
                HintToast.Error(lockedHint, transform.position);
                return null;
            }
            return tool;
        }

        void OnTriggerEnter(Collider other)
        {
            var tool = Accept(other);
            if (tool == null) return;
            current = tool;
            lastTip = tool.TipPosition;
            if (mode != Mode.Hit) return;
            if (Time.time - lastHit < hitCooldown || tool.Speed < minHitSpeed) return;
            lastHit = Time.time;
            hits++;
            Step((float)hits / Mathf.Max(1, hitsNeeded), tool.TipPosition);
        }

        void OnTriggerStay(Collider other)
        {
            if (mode != Mode.Rub || IsComplete || locked) return;
            var tool = other.GetComponentInParent<Tool>();
            if (tool == null || tool != current) return;
            if (requireHeld && !tool.IsHeld) return;
            Vector3 tip = tool.TipPosition;
            float moved = (tip - lastTip).magnitude;
            if (moved < 0.0005f) return;   // several colliders of one tool report in the same step
            lastTip = tip;
            moved = Mathf.Min(moved, 0.1f);
            rubbed += moved;
            sinceFeedback += moved;
            bool feedback = sinceFeedback >= rubFeedbackEvery;
            if (feedback) sinceFeedback = 0f;
            Step(rubbed / Mathf.Max(0.01f, rubDistanceNeeded), tip, feedback);
        }

        void OnTriggerExit(Collider other)
        {
            var tool = other.GetComponentInParent<Tool>();
            if (tool != null && tool == current && mode == Mode.Hit) current = null;
        }

        void Step(float progress, Vector3 at, bool feedback = true)
        {
            Progress = Mathf.Clamp01(progress);
            if (feedback && stepFeedback != null) stepFeedback.PlayAt(at);
            TutorialPopup.Complete(tutorialKey);
            Progressed?.Invoke(Progress);
            if (Progress < 1f) return;
            IsComplete = true;
            if (completeFeedback != null) completeFeedback.PlayAt(at);
            Completed?.Invoke();
        }
    }
}
