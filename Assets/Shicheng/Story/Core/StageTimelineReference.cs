using UnityEngine;

namespace FarmSide.Story
{
    public sealed class StageTimelineReference : ScriptableObject
    {
        public TextAsset table;
        public static StageTimeline Read()
        {
            var reference = Resources.Load<StageTimelineReference>("ShichengStageTimeline");
            return reference && reference.table ? new StageTimeline(reference.table.text) : null;
        }
    }
}
