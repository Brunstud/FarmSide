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
        // NpcStatsSettings.NpcStatsModelVersion：公式改了就加 1。
        public static int NpcStatsModelVersion => NpcStatsSettings.NpcStatsModelVersion;

        public NpcStatsSettings settings = new NpcStatsSettings();

        [Header("Alarm (B01)")]
        [Tooltip("Front-gate alarm loop (AlarmPlayer). Filled by FarmSide/Tools/Build/NPC/Fill Alarm Clip (only when empty). Not under Resources, so it is referenced here.")]
        public AudioClip alarmClip;
        [Range(0f, 1f)] public float alarmVolume = 0.35f;
    }
}
