using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P1-a patch: a story zone under Shicheng_NPC/StoryZones (created by FarmSide/Tools/Build/NPC/Setup Story Zones,
    /// sized and placed by hand, see StoryPoints.md "StoryZones").
    ///   - Shape: the BoxColliders on this object and its children (several boxes make an L-shaped room). Each box should
    ///     cover the room from its floor to its ceiling.
    ///   - Test: the player's head camera world position inside any box (3D, Y included; the basement and the room above
    ///     never mix). Pure math on the box transforms: the colliders are switched off in Play, so they never take part in
    ///     physics, raycasts or XR interaction.
    ///   - NpcDirector samples every zone each frame, debounces enter / exit by 0.3 s, raises enter:&lt;zoneId&gt; /
    ///     exit:&lt;zoneId&gt; (when switched on) and keeps player.in.&lt;zoneId&gt; on the blackboard.
    ///   - forbidden + severity: being caught here by her writes that much suspicion (KuriStateSystem 3.5).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryZone : MonoBehaviour
    {
        [Tooltip("Stable id: enter:<zoneId> / exit:<zoneId>, blackboard player.in.<zoneId>.")]
        [SerializeField] string zoneId = "";
        [Tooltip("Suspicion written when she catches the player here (forbidden zones only).")]
        [SerializeField] float severity;
        [Tooltip("A place she never took the player to (KuriStateSystem 3.5).")]
        [SerializeField] bool forbidden;
        [SerializeField] bool raiseEnterSignal = true;
        [SerializeField] bool raiseExitSignal = true;
        [Tooltip("Set by Confirm Selected Story Zones after the boxes were placed.")]
        [SerializeField] bool configured;

        static readonly List<StoryZone> active = new List<StoryZone>();
        /// <summary>Enabled zones (loaded scenes).</summary>
        public static IReadOnlyList<StoryZone> Active => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => active.Clear();

        readonly List<BoxCollider> boxes = new List<BoxCollider>();
        StoryZoneDef def;

        public string ZoneId => zoneId;
        public float Severity => severity;
        public bool Forbidden => forbidden;
        public bool RaiseEnterSignal => raiseEnterSignal;
        public bool RaiseExitSignal => raiseExitSignal;
        public bool Configured => configured;
        public IReadOnlyList<BoxCollider> Boxes
        {
            get
            {
                if (boxes.Count == 0) CollectBoxes();
                return boxes;
            }
        }

        void Awake()
        {
            CollectBoxes();
            // The shape is read from the transforms; the colliders themselves must never block or trigger anything.
            if (Application.isPlaying)
                foreach (var b in boxes) b.enabled = false;
        }

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            if (string.IsNullOrWhiteSpace(zoneId)) return;
            def = new StoryZoneDef(zoneId.Trim(), severity, forbidden, null, raiseEnterSignal, raiseExitSignal);
            StoryZoneCatalog.Register(def);
        }

        void OnDisable()
        {
            active.Remove(this);
            if (def != null) StoryZoneCatalog.Unregister(def);
            def = null;
        }

        void CollectBoxes()
        {
            boxes.Clear();
            GetComponentsInChildren(true, boxes);
        }

        /// <summary>Is the world point inside any of the zone's boxes (3D)?</summary>
        public bool Contains(Vector3 worldPoint)
        {
            foreach (var b in Boxes)
                if (b != null && InsideBox(b, worldPoint)) return true;
            return false;
        }

        /// <summary>World point inside a BoxCollider's box (its center / size in the collider's local space).</summary>
        public static bool InsideBox(BoxCollider box, Vector3 worldPoint)
        {
            return StoryZoneMath.InsideLocalBox(box.transform.InverseTransformPoint(worldPoint), box.center, box.size);
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            var color = forbidden ? new Color(1f, 0.25f, 0.2f) : new Color(0.3f, 0.6f, 1f);
            foreach (var b in Boxes)
            {
                if (b == null) continue;
                Gizmos.matrix = b.transform.localToWorldMatrix;
                Gizmos.color = new Color(color.r, color.g, color.b, configured ? 0.06f : 0.15f);
                Gizmos.DrawCube(b.center, b.size);
                Gizmos.color = new Color(color.r, color.g, color.b, 0.9f);
                Gizmos.DrawWireCube(b.center, b.size);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }

        void OnValidate()
        {
            boxes.Clear();
            if (!isActiveAndEnabled || def == null) return;
            // Inspector edits in Play mode take effect at once.
            StoryZoneCatalog.Unregister(def);
            def = new StoryZoneDef(zoneId.Trim(), severity, forbidden, null, raiseEnterSignal, raiseExitSignal);
            StoryZoneCatalog.Register(def);
        }
#endif
    }
}
