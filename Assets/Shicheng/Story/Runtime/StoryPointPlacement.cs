using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    [DisallowMultipleComponent]
    public sealed class StoryPointPlacement : MonoBehaviour
    {
        public static readonly Dictionary<string, StoryPointPlacement> All = new Dictionary<string, StoryPointPlacement>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        [SerializeField] string pointId;
        [SerializeField] bool configured;

        public string PointId => pointId;
        public bool Configured => configured;

        void Awake()
        {
            if (TryGetComponent<NPCPoint>(out var navigation) && (!configured || navigation.id != pointId))
                navigation.enabled = false;
        }

        void OnEnable()
        {
            if (!string.IsNullOrEmpty(pointId)) All[pointId] = this;
        }

        void OnDisable()
        {
            if (!string.IsNullOrEmpty(pointId) && All.TryGetValue(pointId, out var current) && current == this)
                All.Remove(pointId);
        }

        /// <summary>Resolves an NPCPoint first, then falls back to an active StoryPointPlacement (e.g. PlayerSpawns / StoryAnchors / EndingAnchors).</summary>
        public static Transform ResolvePoint(string id, bool requireConfiguredPlacement = false)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (NPCPoint.All.TryGetValue(id, out var nav) && nav != null && nav.isActiveAndEnabled) return nav.transform;
            if (All.TryGetValue(id, out var placement) && placement != null && placement.isActiveAndEnabled &&
                (!requireConfiguredPlacement || (placement.Configured && placement.transform.position.sqrMagnitude >= 1e-4f)))
                return placement.transform;
            return null;
        }

        /// <summary>All point ids registered by active NPCPoint or StoryPointPlacement components; null when none are loaded.</summary>
        public static ICollection<string> KnownPointIds()
        {
            if (NPCPoint.All.Count == 0 && All.Count == 0) return null;
            var ids = new HashSet<string>(NPCPoint.All.Keys, StringComparer.Ordinal);
            foreach (var key in All.Keys) ids.Add(key);
            return ids;
        }
    }
}
