using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    // Dirt that fades as it is worked on (plates, dust piles, the foggy window).
    // The task is reported when everything with the same task id is clean.
    public class Cleanable : MonoBehaviour
    {
        public ToolTarget scrubZone;
        public Renderer dirt;
        public string taskGroup;
        public string taskId;
        public GameObject reveal;       // hidden under the dirt, shows up when it's gone
        public string revealMessage;
        public string wetMessage;
        public string doneSignal;       // this one is clean
        public string revealSignal;
        public bool daily;              // dirty again every new day

        static readonly List<Cleanable> left = new List<Cleanable>();

        bool clean, revealed;

        void OnEnable()
        {
            if (!clean) left.Add(this);
            if (daily) TaskTracker.NewDay += Dirty;
        }

        void OnDisable()
        {
            left.Remove(this);
            TaskTracker.NewDay -= Dirty;
        }

        void Dirty()
        {
            if (!clean) return;
            clean = false;
            left.Add(this);
            dirt.enabled = true;
            scrubZone.ResetProgress();
            TaskTracker.ResetTask(taskId);
        }

        void Awake()
        {
            scrubZone.Progressed += Fade;
            scrubZone.Completed += Done;
        }

        // the spray bottle unlocks a zone that starts locked
        public void Wet()
        {
            if (!scrubZone.locked) return;
            scrubZone.locked = false;
            HintPanel.Toast(wetMessage, transform.position, false);
        }

        void Fade(float progress)
        {
            Color c = dirt.sharedMaterial.GetColor("_BaseColor");
            c.a *= 1f - progress;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            dirt.SetPropertyBlock(block);
        }

        void Done()
        {
            dirt.enabled = false;
            clean = true;
            left.Remove(this);
            if (reveal != null && !revealed)
            {
                revealed = true;
                reveal.SetActive(true);
                HintPanel.Toast(revealMessage, reveal.transform.position, false);
                if (!string.IsNullOrEmpty(revealSignal)) GameEvents.Raise(revealSignal);
            }
            if (!string.IsNullOrEmpty(doneSignal)) GameEvents.Raise(doneSignal);
            if (!left.Exists(c => c.taskId == taskId)) TaskTracker.Report(taskGroup, taskId);
        }
    }
}
