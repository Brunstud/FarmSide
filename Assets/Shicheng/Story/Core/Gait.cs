namespace FarmSide.Story
{
    /// <summary>P0: how the NPC moves between points. D3-B: Jog (chase tiers 1-3; appended so Walk / Run keep their values).</summary>
    public enum NpcGait { Walk, Run, Jog }

    /// <summary>
    /// P0: optional body capability (NpcActor; tests: FakeActor). Steps check "actor is IGaitActor" so older
    /// INpcActor implementations keep working (they simply walk).
    /// Run speed is a playback multiplier of the Run clip; root motion turns it into the real speed.
    /// </summary>
    public interface IGaitActor
    {
        NpcGait Gait { get; }
        /// <summary>Run playback multiplier (1 = clip speed).</summary>
        float GaitSpeed { get; }
        /// <summary>Set the gait; speed &lt;= 0 keeps the current multiplier. Values are clamped to <see cref="GaitLimits"/>.</summary>
        void SetGait(NpcGait gait, float speed);
    }

    /// <summary>
    /// P0: optional capability for the "think" command — the player's inner voice caption (NpcActor uses
    /// KuriSubtitle.PlayerVoiceSubtitle). Inner-voice lines use speaker <see cref="LineTable.PlayerVoiceSpeaker"/>.
    /// </summary>
    public interface IInnerVoice
    {
        /// <summary>Show the line (from the line table) as the player's inner voice. False = unknown line.</summary>
        bool Think(string lineId, out int handle);

        /// <summary>True while that caption is still typing / holding.</summary>
        bool IsThinking(int handle);
    }

    public static class GaitLimits
    {
        public const float MinRunSpeed = 0.8f;
        public const float MaxRunSpeed = 1.25f;
        public const float DefaultRunSpeed = 1f;

        public static float Clamp(float speed) =>
            speed <= 0f ? DefaultRunSpeed : speed < MinRunSpeed ? MinRunSpeed : speed > MaxRunSpeed ? MaxRunSpeed : speed;
    }
}
