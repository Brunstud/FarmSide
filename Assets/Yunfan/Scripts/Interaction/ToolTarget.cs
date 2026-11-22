using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Trigger zone that has to be worked on with one kind of tool.
    // Hit counts strikes (chopping), Rub adds up tool movement inside the zone (scrubbing, stirring).
    public class ToolTarget : MonoBehaviour
    {
        public enum Mode { Hit, Rub }

        public string requiredTool;
        public Mode mode;
        public int hitsNeeded = 4;
        public float minHitSpeed = 0.15f;
        public float rubDistance = 1.5f;

        public string wrongToolHint;
        public string emptyHandHint;
        public XRBaseInteractable touchInteractable;    // grabbing this with no tool shows emptyHandHint
        public bool locked;
        public string lockedHint;
        public string tutorialKey;

        public FeedbackPlayer stepFeedback;
        public FeedbackPlayer doneFeedback;

        public event Action<float> Progressed;
        public event Action Completed;

        float progress, lastStep = -1f;
        Vector3 lastTip;

        void Start()
        {
            if (touchInteractable != null)
                touchInteractable.selectEntered.AddListener(_ => { if (progress < 1f) HintPanel.Toast(emptyHandHint, transform.position); });
        }

        // returns the tool only if it's allowed to work on this zone right now
        Tool Check(Collider other, bool hint)
        {
            var tool = other.GetComponentInParent<Tool>();
            if (tool == null || !tool.IsHeld || progress >= 1f) return null;
            string problem = tool.toolId != requiredTool ? wrongToolHint : (locked ? lockedHint : null);
            if (problem == null) return tool;
            if (hint) HintPanel.Toast(problem, transform.position);
            return null;
        }

        void OnTriggerEnter(Collider other)
        {
            var tool = Check(other, true);
            if (tool == null) return;
            lastTip = tool.tip.position;
            if (mode != Mode.Hit || tool.Speed < minHitSpeed || Time.time - lastStep < 0.25f) return;
            Step(1f / hitsNeeded, tool.tip.position, true);
        }

        void OnTriggerStay(Collider other)
        {
            if (mode != Mode.Rub) return;
            var tool = Check(other, false);
            if (tool == null) return;
            float moved = Mathf.Min((tool.tip.position - lastTip).magnitude, 0.1f);
            lastTip = tool.tip.position;
            if (moved > 0.0005f) Step(moved / rubDistance, lastTip, Time.time - lastStep > 0.2f);
        }

        public void ResetProgress()
        {
            progress = 0f;
            Progressed?.Invoke(0f);
        }

        void Step(float amount, Vector3 at, bool feedback)
        {
            progress = Mathf.Min(1f, progress + amount);
            if (feedback)
            {
                lastStep = Time.time;
                if (stepFeedback != null) stepFeedback.PlayAt(at);
            }
            TutorialPopup.Complete(tutorialKey);
            Progressed?.Invoke(progress);
            if (progress < 1f) return;
            if (doneFeedback != null) doneFeedback.PlayAt(at);
            Completed?.Invoke();
        }
    }
}
