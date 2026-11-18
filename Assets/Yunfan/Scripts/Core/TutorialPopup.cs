using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Shows an instruction next to an object until the player has done the thing once.
    // Popups with the same key go away together. Only one shows at a time: the one nearest
    // the middle of the view, so a crowded counter doesn't fill up with text.
    public class TutorialPopup : MonoBehaviour
    {
        public string key;
        [TextArea] public string message;
        public Vector3 offset = new Vector3(0f, 0.25f, 0f);
        public float distance = 1.5f;
        public bool completeOnGrab;

        static readonly HashSet<string> done = new HashSet<string>();
        static readonly List<TutorialPopup> all = new List<TutorialPopup>();
        static TutorialPopup current;
        static int pickedFrame = -1;
        HintPanel panel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            done.Clear();
            all.Clear();
            current = null;
            pickedFrame = -1;
        }

        public static void Complete(string key)
        {
            if (!string.IsNullOrEmpty(key)) done.Add(key);
        }

        // for scripts that sit on the same object as the popup (or below it)
        public static void CompleteFor(Component c)
        {
            var popup = c.GetComponentInParent<TutorialPopup>();
            if (popup != null) Complete(popup.key);
        }

        void Start()
        {
            var interactable = GetComponent<XRBaseInteractable>();
            if (completeOnGrab && interactable != null)
                interactable.selectEntered.AddListener(_ => Complete(key));
        }

        void OnEnable() { all.Add(this); }
        void OnDisable() { all.Remove(this); }

        void Update()
        {
            if (pickedFrame != Time.frameCount)
            {
                pickedFrame = Time.frameCount;
                current = Pick();
            }
            bool show = current == this;
            if (show && panel == null) panel = HintPanel.Create("Tutorial_" + key);
            if (panel == null) return;
            panel.transform.position = transform.position + offset;
            if (show && !panel.Visible) panel.Show(message);
            if (!show && panel.Visible) panel.Hide();
        }

        static TutorialPopup Pick()
        {
            var cam = Camera.main;
            if (cam == null) return null;
            TutorialPopup best = null;
            float bestAngle = 25f;
            foreach (var p in all)
            {
                if (done.Contains(p.key)) continue;
                Vector3 to = p.transform.position - cam.transform.position;
                float angle = Vector3.Angle(cam.transform.forward, to);
                // the one already showing gets a few degrees head start so it doesn't flicker
                if (p == current) angle -= 5f;
                if (to.magnitude < p.distance && angle < bestAngle)
                {
                    best = p;
                    bestAngle = angle;
                }
            }
            return best;
        }

        void OnDestroy()
        {
            if (panel != null) Destroy(panel.gameObject);
        }
    }
}
