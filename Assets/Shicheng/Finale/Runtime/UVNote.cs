using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FarmSide.Finale
{
    public class UVNote : MonoBehaviour
    {
        public TextMeshPro label;
        [TextArea] public string text;
        public int signerIndex;
        public bool IsRead { get; private set; }

        readonly List<Vector3> glyphSamples = new List<Vector3>();
        Renderer[] renderers;
        Bounds textBounds;
        int index;
        float litSeconds;
        bool visible;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            SetVisible(false);
        }

        internal void Initialize(FinaleConfig config, CopyRegistry registry, int noteIndex)
        {
            index = noteIndex;
            IsRead = false;
            litSeconds = 0f;
            glyphSamples.Clear();
            if (label == null || label.font == null || signerIndex < 0 || signerIndex >= registry.InitialNames.Count)
                return;

            label.text = string.Format(config.messageFormat, text, registry.InitialNames[signerIndex]);
            label.ForceMeshUpdate();
            renderers = GetComponentsInChildren<Renderer>(true);
            SetVisible(false);
            textBounds = label.textBounds;

            // Sample actual glyphs across each line for the read test. The bounding grid below
            // also tests the margins between glyphs conservatively for beam blockers.
            var info = label.textInfo;
            for (int line = 0; line < info.lineCount; line++)
            {
                var textLine = info.lineInfo[line];
                int first = Mathf.Max(0, textLine.firstVisibleCharacterIndex);
                int last = Mathf.Min(textLine.lastVisibleCharacterIndex, info.characterCount - 1);
                int step = Mathf.Max(1, (last - first) / Mathf.Max(2, config.uvOcclusionSamplesAcross - 1));
                for (int i = first; i <= last; i += step)
                {
                    var glyph = info.characterInfo[i];
                    if (glyph.isVisible) glyphSamples.Add((glyph.bottomLeft + glyph.topRight) * 0.5f);
                }
            }
        }

        internal void Evaluate(FlashlightBeam beam, Transform head, FinaleConfig config, CopyRegistry registry)
        {
            bool exposed = beam != null && glyphSamples.Count > 0 && HasClearBeam(beam, config);
            if (visible != exposed) SetVisible(exposed);
            if (IsRead) return;

            if (!exposed || head == null || (head.position - transform.position).sqrMagnitude >=
                config.uvReadDistance * config.uvReadDistance ||
                Vector3.Dot(label.transform.forward, head.position - label.transform.position) >= 0f)
            {
                litSeconds = 0f;
                return;
            }

            foreach (Vector3 sample in glyphSamples)
            {
                Vector3 point = label.transform.TransformPoint(sample);
                if (beam.UVExposure(point) < config.uvReadMinimumLight || !beam.HasUVLineOfSight(point) ||
                    !beam.HasReaderLineOfSight(head.position, point))
                    continue;
                litSeconds += Time.deltaTime;
                if (litSeconds >= config.uvReadSeconds)
                {
                    IsRead = true;
                    registry.MarkNoteRead(index);
                }
                return;
            }
            litSeconds = 0f;
        }

        bool HasClearBeam(FlashlightBeam beam, FinaleConfig config)
        {
            Transform plane = label.transform;
            Vector3 scale = plane.lossyScale;
            float radius = Vector3.Scale(textBounds.extents, scale).magnitude;
            if (!beam.UVCanReach(plane.TransformPoint(textBounds.center), radius))
                return false;

            // Reject the entire inscription if any sampled part is shadowed. This remains
            // available with mobile additional-light shadows disabled.
            int across = Mathf.Max(3, config.uvOcclusionSamplesAcross);
            Vector3 min = textBounds.min, max = textBounds.max;
            for (int x = 0; x < across; x++)
            {
                float u = Mathf.Lerp(min.x, max.x, x / (float)(across - 1));
                for (int y = 0; y <= 2; y++)
                {
                    float v = Mathf.Lerp(min.y, max.y, y * 0.5f);
                    if (!beam.HasUVLineOfSight(plane.TransformPoint(new Vector3(u, v, textBounds.center.z))))
                        return false;
                }
            }
            return true;
        }

        void SetVisible(bool show)
        {
            visible = show;
            foreach (var renderer in renderers)
                if (renderer != null) renderer.forceRenderingOff = !show;
        }
    }
}
