using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Finale
{
    public enum ReachOutcome { Continue, Catch, Miss }

    /// <summary>
    /// Pure pacing calculations for Finale chasers (creep ramp, watched slow, speed cap, chasing slot assignment,
    /// behind-player respawn exit-cone rejection, creep audio scaling, and Reaching/proximity feedback).
    /// </summary>
    public static class ChaserPacingMath
    {
        public static float StepCreep(float currentCreep, float deltaTime, float rampSeconds, bool canGrow, bool shouldReset)
        {
            if (shouldReset) return 0f;
            float clamped = Mathf.Clamp01(currentCreep);
            if (!canGrow || deltaTime <= 0f) return clamped;
            return Mathf.Clamp01(clamped + deltaTime / Mathf.Max(0.01f, rampSeconds));
        }

        public static float CreepMultiplier(float creep, float maxMultiplier) =>
            Mathf.Lerp(1f, Mathf.Max(1f, maxMultiplier), Mathf.Clamp01(creep));

        public static float ComputeSpeed(
            float baseSpeed,
            float creep,
            float creepMaxMultiplier,
            bool watched,
            float watchedMultiplier,
            bool hasFullSlot,
            float overflowMultiplier,
            float maxRobotSpeed)
        {
            float raw = Mathf.Max(0f, baseSpeed)
                * CreepMultiplier(creep, creepMaxMultiplier)
                * (watched ? watchedMultiplier : 1f)
                * (hasFullSlot ? 1f : overflowMultiplier);
            return Mathf.Min(raw, Mathf.Max(0.05f, maxRobotSpeed));
        }

        public static bool[] AssignFullSlots(IReadOnlyList<float> distances, int maxChasing)
        {
            int count = distances != null ? distances.Count : 0;
            var results = new bool[count];
            if (count == 0) return results;
            AssignFullSlots(distances, maxChasing, new List<int>(count), results);
            return results;
        }

        public static void AssignFullSlots(IReadOnlyList<float> distances, int maxChasing, List<int> scratchIndices, bool[] results)
        {
            if (results == null) return;
            int count = distances != null ? distances.Count : 0;
            for (int i = 0; i < count && i < results.Length; i++) results[i] = false;
            if (count == 0 || maxChasing <= 0 || scratchIndices == null) return;

            scratchIndices.Clear();
            for (int i = 0; i < count; i++) scratchIndices.Add(i);
            scratchIndices.Sort((a, b) =>
            {
                int cmp = distances[a].CompareTo(distances[b]);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });

            int granted = Mathf.Min(maxChasing, Mathf.Min(count, results.Length));
            for (int i = 0; i < granted; i++)
                results[scratchIndices[i]] = true;
        }

        public static bool IsInExitCone(Vector3 playerPos, Vector3 candidatePos, Vector3 exitPos, float coneHalfAngleDegrees)
        {
            if (coneHalfAngleDegrees <= 0f) return false;
            Vector3 toExit = exitPos - playerPos;
            toExit.y = 0f;
            Vector3 toCandidate = candidatePos - playerPos;
            toCandidate.y = 0f;
            if (toExit.sqrMagnitude < 1e-4f || toCandidate.sqrMagnitude < 1e-4f) return false;
            return Vector3.Angle(toExit, toCandidate) < coneHalfAngleDegrees;
        }

        public static float AudioVolumeScale(float creep, float volumeBoost) =>
            1f + Mathf.Max(0f, volumeBoost) * Mathf.Clamp01(creep);

        public static float AudioPitchScale(float creep, float pitchBoost) =>
            1f + Mathf.Max(0f, pitchBoost) * Mathf.Clamp01(creep);

        public static ReachOutcome EvaluateReach(
            float elapsed,
            float reachSeconds,
            float flatDistance,
            float heightDiff,
            float catchDistance,
            float catchHeight,
            bool invincible,
            bool lit)
        {
            if (lit) return ReachOutcome.Miss;
            if (elapsed < Mathf.Max(0f, reachSeconds)) return ReachOutcome.Continue;
            if (!invincible && flatDistance <= catchDistance && heightDiff < catchHeight)
                return ReachOutcome.Catch;
            return ReachOutcome.Miss;
        }

        public static float HeartbeatBpm(float distance, float maxDistance, float minDistance, float bpmMin, float bpmMax)
        {
            float t = Mathf.InverseLerp(maxDistance, minDistance, distance);
            return Mathf.Lerp(bpmMin, bpmMax, t);
        }

        public static float HeartbeatVolume(float distance, float maxDistance, float minDistance, float volMin, float volMax)
        {
            float t = Mathf.InverseLerp(maxDistance, minDistance, distance);
            return Mathf.Lerp(volMin, volMax, t);
        }

        public static float HapticStrength(float distance, float maxDistance, float minDistance, float strengthMin, float strengthMax)
        {
            if (distance > maxDistance) return 0f;
            float t = Mathf.InverseLerp(maxDistance, minDistance, distance);
            return Mathf.Lerp(strengthMin, strengthMax, t);
        }

        public static void SplitStereoHaptic(float baseStrength, float side, float offSideScale, out float left, out float right)
        {
            float s = Mathf.Clamp(side, -1f, 1f);
            float amp = Mathf.Max(0f, baseStrength);
            left = amp * Mathf.Lerp(1f, offSideScale, Mathf.Max(0f, s));
            right = amp * Mathf.Lerp(1f, offSideScale, Mathf.Max(0f, -s));
        }

        public static Vector3 ComputeDeathCamDirection(Vector3 flatForward, Vector3 headPos, Vector3 chaserPos, float keepAngleDegrees)
        {
            flatForward.y = 0f;
            Vector3 fwd = flatForward.sqrMagnitude > 1e-4f ? flatForward.normalized : Vector3.forward;
            Vector3 toChaser = chaserPos - headPos;
            toChaser.y = 0f;
            if (toChaser.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, toChaser) <= keepAngleDegrees)
                return toChaser.normalized;
            return fwd;
        }

        public static float ClampDeathCamDistance(
            float desiredDistance,
            float minDistance,
            bool wallHit,
            float wallHitDistance,
            float wallClearance = 0.1f)
        {
            float lo = Mathf.Min(minDistance, desiredDistance);
            if (!wallHit) return desiredDistance;
            return Mathf.Clamp(wallHitDistance - wallClearance, lo, desiredDistance);
        }

        public static bool ShouldTriggerTutorial(TutorialRobotMode mode, int finaleDeaths)
        {
            switch (mode)
            {
                case TutorialRobotMode.EveryRound: return true;
                case TutorialRobotMode.FirstRoundOnly: return finaleDeaths <= 0;
                default: return false;
            }
        }

        public static int SelectTutorialCandidateIndex(
            IReadOnlyList<Vector3> positions,
            IReadOnlyList<bool> isDormant,
            IReadOnlyList<bool> isLayerA,
            Vector3 targetPoint)
        {
            if (positions == null || isDormant == null || isLayerA == null) return -1;
            int count = Mathf.Min(positions.Count, Mathf.Min(isDormant.Count, isLayerA.Count));
            int bestA = -1;
            float bestADistSq = float.PositiveInfinity;
            int bestFallback = -1;
            float bestFallbackDistSq = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                if (!isDormant[i]) continue;
                float dx = positions[i].x - targetPoint.x;
                float dz = positions[i].z - targetPoint.z;
                float distSq = dx * dx + dz * dz;
                if (isLayerA[i])
                {
                    if (distSq < bestADistSq) { bestADistSq = distSq; bestA = i; }
                }
                else if (distSq < bestFallbackDistSq)
                {
                    bestFallbackDistSq = distSq;
                    bestFallback = i;
                }
            }
            return bestA >= 0 ? bestA : bestFallback;
        }

        public static void ApplySurge(
            float baseCreepMax,
            int baseMaxChasing,
            float surgeCreepScale,
            int surgeExtraChasing,
            out float surgeCreepMax,
            out int surgeMaxChasing)
        {
            surgeCreepMax = baseCreepMax * Mathf.Max(1f, surgeCreepScale);
            surgeMaxChasing = baseMaxChasing + Mathf.Max(0, surgeExtraChasing);
        }
    }
}
