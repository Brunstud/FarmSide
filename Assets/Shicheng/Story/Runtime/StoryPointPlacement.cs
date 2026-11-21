using UnityEngine;

namespace FarmSide.Story.Runtime
{
    [DisallowMultipleComponent]
    public sealed class StoryPointPlacement : MonoBehaviour
    {
        [SerializeField] string pointId;
        [SerializeField] bool configured;

        public string PointId => pointId;
        public bool Configured => configured;

        void Awake()
        {
            if (TryGetComponent<NPCPoint>(out var navigation) && (!configured || navigation.id != pointId))
                navigation.enabled = false;
        }
    }
}
