using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>State of the last movement command.</summary>
    public enum MoveStatus
    {
        /// <summary>No movement command (or it was stopped).</summary>
        Idle,
        /// <summary>Walking, path pending, or waiting for the body to be ready.</summary>
        Moving,
        /// <summary>Reached the goal (and, for points, turned toward the point's forward).</summary>
        Arrived,
        /// <summary>Path partial / invalid / stuck. The step gives up after TaskRunner.UnreachableTimeout.</summary>
        Unreachable,
    }

    /// <summary>
    /// What the task runner needs from an NPC's body. Implemented in the Runtime by NpcActor
    /// (wrapping NPCMotor / NPCGaze / NpcLinePlayer / NPCFollowPlayer) and in tests by a fake.
    /// Targets for Face / Look / Approach are strings: "player", "none" or an NPCPoint id.
    /// </summary>
    public interface INpcActor
    {
        /// <summary>True once the body can take commands (e.g. placed on the NavMesh).</summary>
        bool IsReady { get; }

        /// <summary>Clock used for all step timers (seconds).</summary>
        double Now { get; }

        /// <summary>Walk to an NPCPoint; on arrival turn to the point's forward.</summary>
        void GoToPoint(string pointId);

        /// <summary>Walk to a world position and stop within stopDistance.</summary>
        void GoToPosition(Vector3 position, float stopDistance);

        /// <summary>Walk until the path distance to target ("player") is at most distance.</summary>
        void Approach(string target, float distance);

        MoveStatus MoveStatus { get; }
        bool IsArrived { get; }
        void StopMoving();

        /// <summary>Turn the body toward target when standing ("none" = keep the last direction).</summary>
        void Face(string target);

        /// <summary>Head and eyes look at target ("none" = stop looking).</summary>
        void Look(string target);

        /// <summary>Start a line from the line table. handle identifies this playback. False = unknown line / failed.</summary>
        bool Say(string lineId, out int handle);

        /// <summary>True while the line started with this handle is still playing.</summary>
        bool IsSpeaking(int handle);

        void StopSpeaking();

        /// <summary>One-shot action tag (wave, nod, ...).</summary>
        void PlayAction(string tag);

        /// <summary>Show an activity placeholder (e.g. "[浇水]") for the given duration.</summary>
        void BeginActivity(string name, float seconds);

        void EndActivity();

        /// <summary>Hand the body to the follow-player behaviour (true) or take it back (false).</summary>
        void SetFollow(bool on);

        /// <summary>Horizontal straight-line distance to the player (metres); +Infinity when there is no player.</summary>
        float PlayerDistance { get; }

        /// <summary>P3b: walking (NavMesh path) distance to the player; falls back to <see cref="PlayerDistance"/> when no path is known.</summary>
        float PlayerPathDistance { get; }

        /// <summary>P3b: appear (teleport) behind the player, facing the player's back. False when there is no player / no NavMesh spot.</summary>
        bool AppearBehindPlayer(float distance);

        // ---- P2: body ownership between director layers ----

        /// <summary>Snapshot of what a layer set up on the body (follow on/off, face target, look target).</summary>
        object CaptureBody();

        /// <summary>Re-apply a snapshot from <see cref="CaptureBody"/> (when a paused layer resumes).</summary>
        void RestoreBody(object snapshot);

        /// <summary>Neutral body for a layer that starts fresh: follow off, face none, look none, no activity.</summary>
        void ResetBody();
    }
}
