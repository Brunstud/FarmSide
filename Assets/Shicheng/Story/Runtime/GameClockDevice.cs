namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P3a: IClockDevice over the shared GameClock (Assets/_Shared). Uses only its public API:
    /// hour, flowing, gameMinutesPerSecond, JumpTo, StartFlow, StopFlow. GameClock stays the single time source.
    /// </summary>
    public sealed class GameClockDevice : IClockDevice
    {
        public bool Available => GameClock.I != null;
        public float Hour => GameClock.I != null ? GameClock.I.hour : 12f;
        public bool Flowing => GameClock.I != null && GameClock.I.flowing;
        public float MinutesPerSecond => GameClock.I != null ? GameClock.I.gameMinutesPerSecond : 0f;

        public void JumpTo(float hour, float seconds)
        {
            if (GameClock.I != null) GameClock.I.JumpTo(hour, seconds);
        }

        public void StartFlow(float minutesPerSecond)
        {
            if (GameClock.I != null) GameClock.I.StartFlow(minutesPerSecond);
        }

        public void StopFlow()
        {
            if (GameClock.I != null) GameClock.I.StopFlow();
        }
    }
}
