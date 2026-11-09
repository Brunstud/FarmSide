using UnityEngine;

/// <summary>
/// Maps GameEvents ids to clock actions (jump to an hour, start or stop time flow).
/// Configure rules in the Inspector; no code needed per story beat.
/// </summary>
public class TimeRules : MonoBehaviour
{
    [System.Serializable]
    public class Rule
    {
        public string eventId;                 // e.g. "task_done:water_plants"
        public bool jump = true;
        [Range(0f, 24f)] public float toHour = 17f;
        public float blendSeconds = 4f;
        public bool startFlow;
        public float minutesPerSecond = 1f;
        public bool stopFlow;
    }

    public Rule[] rules;

    void OnEnable()  => GameEvents.OnEvent += Handle;
    void OnDisable() => GameEvents.OnEvent -= Handle;

    void Handle(string id)
    {
        if (GameClock.I == null || rules == null) return;
        foreach (var r in rules)
        {
            if (r.eventId != id) continue;
            if (r.stopFlow)  GameClock.I.StopFlow();
            if (r.jump)      GameClock.I.JumpTo(r.toHour, r.blendSeconds);
            if (r.startFlow) GameClock.I.StartFlow(r.minutesPerSecond);
        }
    }
}
