using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// A dirty plate. Scrubbing it with the sponge fades the dirt layer; when it is clean it
    /// sparkles. When every plate of the same task is clean the task is reported.
    /// </summary>
    public class DirtyPlate : MonoBehaviour
    {
        public ToolTarget scrubZone;
        public Renderer dirt;
        public string taskGroup;
        public string taskId;

        static readonly List<DirtyPlate> all = new List<DirtyPlate>();

        public bool IsClean { get; private set; }

        MaterialPropertyBlock block;
        Color dirtColor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (dirt != null && dirt.sharedMaterial != null && dirt.sharedMaterial.HasProperty("_BaseColor"))
                dirtColor = dirt.sharedMaterial.GetColor("_BaseColor");
            else
                dirtColor = new Color(0.35f, 0.22f, 0.10f, 0.9f);
        }

        void OnEnable()
        {
            all.Add(this);
            if (scrubZone != null)
            {
                scrubZone.Progressed += OnScrubbed;
                scrubZone.Completed += OnClean;
            }
        }

        void OnDisable()
        {
            all.Remove(this);
            if (scrubZone != null)
            {
                scrubZone.Progressed -= OnScrubbed;
                scrubZone.Completed -= OnClean;
            }
        }

        void OnScrubbed(float progress)
        {
            if (dirt == null) return;
            var c = dirtColor;
            c.a = dirtColor.a * (1f - progress);
            dirt.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            dirt.SetPropertyBlock(block);
        }

        void OnClean()
        {
            IsClean = true;
            if (dirt != null) dirt.enabled = false;
            foreach (var p in all)
                if (p.taskId == taskId && p.taskGroup == taskGroup && !p.IsClean) return;
            TaskTracker.Report(taskGroup, taskId);
        }
    }
}
