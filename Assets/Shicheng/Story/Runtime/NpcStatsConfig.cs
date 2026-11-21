using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Tunable numbers of the NPC state model (8 stats, 8 flags, routine needs). All rates are per real second.
    /// Create via Assets > Create > FarmSide > NPC Stats Config (FarmSide/Tools/Debug/Story/Create Story Test Scene makes one at
    /// Assets/Shicheng/Story/Data/NpcStatsConfig.asset).
    /// </summary>
    [CreateAssetMenu(fileName = "NpcStatsConfig", menuName = "FarmSide/NPC Stats Config")]
    public class NpcStatsConfig : ScriptableObject
    {
        public NpcStatsSettings settings = new NpcStatsSettings();
    }
}
