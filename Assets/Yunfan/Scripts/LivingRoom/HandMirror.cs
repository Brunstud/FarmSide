using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // The glass shows a small camera placed where the player's eye would be behind the mirror.
    // Only renders while held. Seeing the reversed note in it for a moment counts as reading it.
    // With magnifier ticked it is a reading glass instead: the camera looks through the glass with a narrow view.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class HandMirror : MonoBehaviour
    {
        public Renderer glass;          // faces this object's +Z
        public float glassHeight = 0.16f;
        public bool magnifier;
        public Renderer glassBack;      // magnifier: the other face of the lens
        public float lensFov = 8f;
        public Transform note;
        public float noteRange = 1.2f;
        public string taskGroup;
        public string taskId;
        public string foundMessage;
        public float messageSeconds = 3.5f;
        public FeedbackPlayer foundFeedback;

        XRGrabInteractable grab;
        Camera view;
        RenderTexture image;
        float readTime;
        bool found;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            image = new RenderTexture(384, 512, 16);
            var go = new GameObject("MirrorView");
            go.transform.SetParent(transform, false);
            view = go.AddComponent<Camera>();
            view.targetTexture = image;
            view.stereoTargetEye = StereoTargetEyeMask.None;
            view.farClipPlane = 12f;
            view.enabled = false;

            var m = glass.material;
            m.SetTexture("_BaseMap", image);
            if (magnifier)
            {
                glassBack.sharedMaterial = m;
                return;
            }
            // flipped left-right, like a real reflection
            m.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
            m.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
        }

        void OnDestroy() { image.Release(); }

        void LateUpdate()
        {
            var eye = Camera.main;
            Vector3 centre = glass.transform.position, normal = transform.forward;
            float side = eye != null ? Vector3.Dot(eye.transform.position - centre, normal) : 0f;
            view.enabled = grab.isSelected && eye != null && (magnifier || side > 0.02f);
            if (!view.enabled) return;

            if (magnifier)
            {
                Vector3 through = (centre - eye.transform.position).normalized;
                view.transform.SetPositionAndRotation(centre + through * 0.01f, Quaternion.LookRotation(through, eye.transform.up));
                view.fieldOfView = lensFov;
                view.nearClipPlane = 0.02f;
            }
            else
            {
                Vector3 behind = eye.transform.position - 2f * side * normal;
                view.transform.SetPositionAndRotation(behind, Quaternion.LookRotation(centre - behind, transform.up));
                float distance = (centre - behind).magnitude;
                view.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(glassHeight * 0.5f / distance) * Mathf.Rad2Deg, 5f, 100f);
                view.nearClipPlane = Mathf.Max(0.03f, side);
            }

            if (found) return;
            Vector3 p = view.WorldToViewportPoint(note.position);
            bool inView = p.z > 0f && p.x > 0.1f && p.x < 0.9f && p.y > 0.1f && p.y < 0.9f
                          && (note.position - centre).magnitude < noteRange
                          && Vector3.Dot(note.forward, centre - note.position) < 0f;     // looking at the written side
            readTime = inView ? readTime + Time.deltaTime : 0f;
            if (readTime < 1.2f) return;
            found = true;
            foundFeedback.Play();
            HintPanel.Toast(foundMessage, transform.position, false, messageSeconds);
            TutorialPopup.CompleteFor(this);
            TaskTracker.Report(taskGroup, taskId);
        }
    }
}
