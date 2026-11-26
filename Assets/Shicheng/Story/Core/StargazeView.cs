using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>Q3: where her subtitles appear. Npc = the usual canvas at her chest; Sky = up where the lying player looks.</summary>
    public enum SubtitleSpot { Npc, Sky }

    /// <summary>Q3: script override ("subtitle auto|npc|sky"). Auto = Sky while the player is held by the stargaze anchor.</summary>
    public enum SubtitleMode { Auto, Npc, Sky }

    /// <summary>Q3: optional body capability for "subtitle" (NpcActor; read by NpcSubtitleAnchor at each sentence start).</summary>
    public interface ISubtitleSpotActor
    {
        SubtitleMode SubtitleMode { get; set; }
    }

    /// <summary>Q3: optional body capability: end a pose at once (no clip). Used when a get-up never finishes.</summary>
    public interface IForceStandActor
    {
        void ForceStandNow(string why);
    }

    /// <summary>Q3: pure rules for the stargazing subtitles (tested in Q3StargazeTests).</summary>
    public static class SubtitleSpotRules
    {
        /// <summary>The PlayerAnchorController anchor that switches Auto to Sky.</summary>
        public const string SkyAnchor = "stargaze";
        public const float DefaultPitch = 50f;
        public const float MinPitch = 0f, MaxPitch = 80f;

        public static bool TryParse(string word, out SubtitleMode mode)
        {
            switch (word)
            {
                case "auto": mode = SubtitleMode.Auto; return true;
                case "npc": mode = SubtitleMode.Npc; return true;
                case "sky": mode = SubtitleMode.Sky; return true;
                default: mode = SubtitleMode.Auto; return false;
            }
        }

        /// <param name="anchored">Name of the anchor holding the player right now (null = none, skipped or not placed).</param>
        /// <param name="hasView">A player camera exists (no camera = nowhere to put the sky caption).</param>
        public static SubtitleSpot Resolve(SubtitleMode mode, string anchored, bool hasView)
        {
            if (!hasView || mode == SubtitleMode.Npc) return SubtitleSpot.Npc;
            if (mode == SubtitleMode.Sky) return SubtitleSpot.Sky;
            return string.Equals(anchored, SkyAnchor, System.StringComparison.OrdinalIgnoreCase) ? SubtitleSpot.Sky : SubtitleSpot.Npc;
        }

        /// <summary>
        /// World direction of the sky caption: the player's heading (from the view; when the view points almost straight up,
        /// from the top of the head) raised by <paramref name="pitchDegrees"/> (clamped 0-80, never the zenith).
        /// </summary>
        public static Vector3 SkyDirection(Vector3 viewForward, Vector3 viewUp, float pitchDegrees)
        {
            Vector3 flat = new Vector3(viewForward.x, 0f, viewForward.z);
            if (flat.sqrMagnitude < 0.04f) flat = new Vector3(-viewUp.x, 0f, -viewUp.z);   // looking up: the head's top points back
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
            flat.Normalize();
            float p = Mathf.Clamp(pitchDegrees, MinPitch, MaxPitch) * Mathf.Deg2Rad;
            return flat * Mathf.Cos(p) + Vector3.up * Mathf.Sin(p);
        }

        /// <summary>Extra lift (m) of her sky caption: more while the player's own inner voice is on screen.</summary>
        public static float Lift(float baseLift, float stagger, bool innerVoiceShowing) => baseLift + (innerVoiceShowing ? stagger : 0f);
    }

    /// <summary>Q3: pure pose / seat rules.</summary>
    public static class PoseRules
    {
        /// <summary>A plain sit / lie (no seat): safety limit for the step.</summary>
        public const float SettleTimeout = 8f;
        /// <summary>N2: walking to a seat plus the sit / lie clip.</summary>
        public const float SeatSettleTimeout = 45f;
        /// <summary>Q3: getting up (lie-up clip about 6 s); after this she stands at once so the story never hangs.</summary>
        public const float StandSettleTimeout = 20f;
        /// <summary>Q3: a seat point farther than this (m) above / below the NavMesh standing spot is taken at the floor height.</summary>
        public const float MaxSeatHeightGap = 0.5f;

        public static float SettleLimit(NpcPose pose, bool hasSeat) =>
            pose == NpcPose.Stand ? StandSettleTimeout : hasSeat ? SeatSettleTimeout : SettleTimeout;

        /// <summary>The real seat sequence (NpcSeatController.SitAt / LieDownAt) runs instead of the plain pose.</summary>
        public static bool UsesSeat(NpcPose pose, string pointId, bool seatPlaced) =>
            pose != NpcPose.Stand && !string.IsNullOrEmpty(pointId) && seatPlaced;

        /// <summary>The step gave up waiting: stand her up at once (only for "pose stand").</summary>
        public static bool ForceStandOnTimeout(NpcPose pose) => pose == NpcPose.Stand;

        /// <summary>Seat height to use: the seat's own unless it is more than maxGap from the floor she stands on.</summary>
        public static float SeatHeight(float seatY, float floorY, float maxGap, out bool corrected)
        {
            corrected = Mathf.Abs(seatY - floorY) > maxGap;
            return corrected ? floorY : seatY;
        }
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// Q3: subtitle auto|npc|sky. Where her subtitles appear from now on: auto (default) = up in the sky while the player is
    /// anchored at PlayerAnchor_Stargaze, else at her chest; npc / sky force one. Voice, lips and face stay on her.
    /// </summary>
    public sealed class SubtitleStep : Step
    {
        public SubtitleMode Mode;
        static bool warned;

        public override StepStatus Enter(StepContext c)
        {
            if (c.Actor is ISubtitleSpotActor body)
            {
                body.SubtitleMode = Mode;
                StoryLog.Info($"[Story] {Location} subtitle {Mode.ToString().ToLowerInvariant()}");
            }
            else
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} subtitle: this NPC body has no subtitle placement (no ISubtitleSpotActor); ignored.");
                warned = true;
            }
            return StepStatus.Done;
        }
    }
}
