using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// Q2: when the player's body must be kept out of her study, and the small bits of geometry that go with it.
    /// Pure logic (the runtime half is StudyEntryBlocker).
    ///   Sealed = Day 1, or Day 2 until the night investigation hands over the key (seen.item_pickup.study_key; a player who
    ///   already opened the safe counts as unlocked too). Day 3 on: never sealed. The editor-only "Unlock Study" switch opens it.
    /// </summary>
    public static class StudyGate
    {
        /// <summary>Blackboard keys read for the unlock (both are latched seen.* keys, saved with the game).</summary>
        public const string KeyPickedKey = "seen.item_pickup.study_key", SafeOpenedKey = "seen.task_done.safe_opened";

        /// <summary>Is the study closed to the player's body right now?</summary>
        public static bool IsSealed(int day, bool keyPicked, bool safeOpened, bool debugUnlock)
        {
            if (debugUnlock) return false;
            if (day <= 1) return true;
            if (day == 2) return !(keyPicked || safeOpened);
            return false;
        }

        /// <summary>A teleport request is refused when the gate is sealed and the landing (feet or head height) is in the study zone.</summary>
        public static bool TeleportBlocked(bool sealedNow, bool feetInZone, bool headInZone) => sealedNow && (feetInZone || headInZone);

        /// <summary>The player's head is in the study while it is sealed: put them back outside (fade, move, fade).</summary>
        public static bool ShouldEject(bool sealedNow, bool headInStudy) => sealedNow && headInStudy;

        /// <summary>+1 / -1: which way along <paramref name="axis"/> leads from the study to the outside (the door is on the study's edge).</summary>
        public static float OutwardSign(Vector3 doorCenter, Vector3 zoneCenter, Vector3 axis)
        {
            axis.y = 0f;
            Vector3 d = doorCenter - zoneCenter;
            d.y = 0f;
            return Vector3.Dot(d, axis) >= 0f ? 1f : -1f;
        }

        /// <summary>The safe point <paramref name="distance"/> m outside the door (flat, on the floor at <paramref name="floorY"/>).</summary>
        public static Vector3 SafePoint(Vector3 doorCenter, Vector3 axis, float outwardSign, float distance, float floorY)
        {
            axis.y = 0f;
            axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;
            Vector3 p = doorCenter + axis * (Mathf.Sign(outwardSign) * Mathf.Abs(distance));
            p.y = floorY;
            return p;
        }
    }
}
