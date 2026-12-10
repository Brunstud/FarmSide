using FarmSide.Finale;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// The player SEES a key story item: close enough, inside the view cone, nothing solid in between, for a short moment.
    /// Then <see cref="signal"/> (for the old-door key: "sight:old_door_key") is raised on the story bus, and a reaction task in
    /// d3_main.story answers with the player's inner voice. It repeats at most every <see cref="repeatSeconds"/> while the item is
    /// still unseen-by-the-story (the task is "once ... when d3.active", so an early sighting cannot use it up) and stops for good
    /// when the item is grabbed. Added at run time by the StoryItemOutline scanner (no scene / prefab is edited). Paused game = no count.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemSightSignal : MonoBehaviour
    {
        [Tooltip("Signal raised when the item has been in view for seenSeconds.")]
        public string signal = "";
        [Min(0.5f)] public float maxDistance = 5f;
        [Range(5f, 80f)] public float viewAngle = 32f;
        [Min(0.05f)] public float seenSeconds = 0.4f;
        [Min(1f)] public float repeatSeconds = 20f;

        float inView, nextAllowed, boundsAt;
        bool done;
        Vector3 aim;
        XRGrabInteractable grab;
        readonly RaycastHit[] hits = new RaycastHit[24];

        void OnEnable()
        {
            StoryBus.Ensure();
            grab = GetComponent<XRGrabInteractable>();
            if (grab != null) grab.selectEntered.AddListener(OnGrabbed);
        }

        void OnDisable()
        {
            if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
            inView = 0f;
        }

        void OnGrabbed(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args) => done = true;

        void Update()
        {
            if (done || string.IsNullOrEmpty(signal) || Time.timeScale <= 0f) return;
            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            if (Time.unscaledTime >= boundsAt)
            {
                boundsAt = Time.unscaledTime + 1f;
                aim = Centre();
            }
            if (Visible(cam, aim)) inView += Time.unscaledDeltaTime; else inView = 0f;
            if (inView < seenSeconds || Time.unscaledTime < nextAllowed) return;
            nextAllowed = Time.unscaledTime + repeatSeconds;
            inView = 0f;
            Debug.Log($"[Sight] {name}: seen -> {signal}", this);
            StoryBus.Raise(signal);
        }

        Vector3 Centre()
        {
            bool any = false;
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var r in GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            return any ? bounds.center : transform.position;
        }

        bool Visible(Camera cam, Vector3 target)
        {
            Vector3 head = cam.transform.position;
            Vector3 to = target - head;
            float distance = to.magnitude;
            if (distance > maxDistance || distance < 0.05f) return false;
            Vector3 direction = to / distance;
            if (Vector3.Angle(cam.transform.forward, direction) > viewAngle) return false;
            int count = Physics.RaycastNonAlloc(head, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = hits[i].collider;
                if (c == null || hits[i].distance > distance - 0.12f) continue;   // the item itself / just in front of it
                if (c.transform.IsChildOf(transform) || c.transform.IsChildOf(cam.transform.root)) continue;
                return false;   // something solid between the head and the item
            }
            return true;
        }
    }
}
