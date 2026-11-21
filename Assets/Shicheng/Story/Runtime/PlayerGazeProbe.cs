using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B1 patch: raises <c>player:look_up</c> when the player has looked up (camera pitch &gt;= lookUpAngle, default 45 degrees)
    /// for lookUpHoldSeconds (default 3 s). It can fire again after the pitch dropped below lookUpResetAngle (default 30).
    /// NpcDirector adds it to the XR main camera automatically and feeds the numbers from NpcStatsSettings
    /// (NpcStatsConfig asset: "Look up"). The maths is <see cref="LookUpDetector"/> (EditMode tests).
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerGazeProbe : MonoBehaviour
    {
        public const string Signal = "player:look_up";

        readonly LookUpDetector detector = new LookUpDetector();

        /// <summary>Copy thresholds from the config (null keeps the defaults).</summary>
        public void Configure(NpcStatsSettings settings)
        {
            if (settings == null) return;
            detector.TriggerAngle = Mathf.Clamp(settings.lookUpAngle, 1f, 89f);
            detector.ResetAngle = Mathf.Clamp(settings.lookUpResetAngle, 0f, detector.TriggerAngle);
            detector.HoldSeconds = Mathf.Max(0.1f, settings.lookUpHoldSeconds);
        }

        void OnEnable() => detector.Reset();

        void Update()
        {
            // Pitch from the real camera forward, so head tilt and body turn both count (roll does not matter).
            if (detector.Update(LookUpDetector.PitchOf(transform.forward), Time.unscaledDeltaTime))
            {
                StoryLog.Info($"[Story] player looked up for {detector.HoldSeconds:0.#} s -> {Signal}");
                StoryBus.Raise(Signal);
            }
        }
    }
}
