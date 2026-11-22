using System;
using System.Collections.Generic;
using FarmSide.Finale;
using FarmSide.Story.Runtime;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    public static class MenuFarmSpawn
    {
        public const string NpcScene = "Shicheng_NPC";
        public const string NpcScenePath = "Assets/Shicheng/Scenes/Shicheng_NPC.unity";
        /// <summary>Morning wake, Start / Restart, death respawn and Farm Life spawn (StoryPoints.md).</summary>
        public const string WakeSpawnId = "WakeSpawn";
        /// <summary>Kept for compatibility: Day 1 now starts at <see cref="WakeSpawnId"/>.</summary>
        public const string Day1SpawnId = WakeSpawnId;
        /// <summary>Kept for compatibility: Farm Life now starts at <see cref="WakeSpawnId"/>.</summary>
        public const string FarmLifeSpawnId = WakeSpawnId;
        // Pre-merge IDs. Lookups fall back to them for one version and warn.
        public const string LegacyDay1SpawnId = "Day1_PlayerSpawn";
        public const string LegacyDay2WakeSpawnId = "Day2_WakeSpawn";
        public const string LegacyFarmLifeSpawnId = "FarmLife_PlayerSpawn";
        public const string BedSideId = "bed_side";
        public const string DefaultDay1SpawnPath = "StoryPoints/PlayerSpawns/" + WakeSpawnId;
        public const string LegacyDay1SpawnPath = "StoryPoints/PlayerSpawns/" + LegacyDay1SpawnId;
        public const float Day1StartHour = 6f;
        const float PlacementTolerance = 0.01f;
        const float OverlapTolerance = 0.1f;
        const float NavMeshTolerance = 0.25f;

        public static void PlaceAtDay1Spawn(string path)
        {
            TeleportToDay1Spawn(path);
        }

        internal static Transform TeleportToDay1Spawn(string path)
        {
            var marker = FindDay1Marker(path, out var result);
            if (marker == null)
                throw new InvalidOperationException($"Day 1 spawn lookup failed. {result}");
            var issue = PlayerPlacementIssue(marker);
            if (issue != null)
            {
            if (NeedsPlacement(marker)) Debug.LogWarning($"[Menu] {issue} {result}", marker);
                throw new InvalidOperationException($"{issue} {result}");
            }
            ValidateMainRig();
            if (!FinalePlayer.TeleportTo(marker.position, marker.forward))
                throw new InvalidOperationException($"FinalePlayer.TeleportTo failed. {result}");

            Debug.Log($"[Menu] Day 1 player placed. {result}", marker);
            return marker;
        }

        static void ValidateMainRig()
        {
            var main = SceneManager.GetSceneByName(SceneBootstrap.MainScene);
            if (SceneManager.GetActiveScene() != main)
                throw new InvalidOperationException("Main must be active for Day 1.");
            foreach (var scene in SceneBootstrap.Scenes)
                if (!SceneManager.GetSceneByName(scene).isLoaded)
                    throw new InvalidOperationException($"Farm scene '{scene}' is required for Day 1.");

            var rigs = UnityEngine.Object.FindObjectsByType<XROrigin>();
            if (rigs.Length != 1 || rigs[0].gameObject.scene != main || rigs[0].Camera == null ||
                rigs[0].Camera != Camera.main || !rigs[0].isActiveAndEnabled)
                throw new InvalidOperationException("Day 1 requires a single active Main XR Origin with its tracked camera.");
        }

        internal static void ValidateDay1Story(Transform marker, NpcDirector director)
        {
            var main = SceneManager.GetSceneByName(SceneBootstrap.MainScene);
            var npcScene = SceneManager.GetSceneByPath(NpcScenePath);
            if (GameClock.I == null || GameClock.I.gameObject.scene != main)
                throw new InvalidOperationException("Main's GameClock is not ready.");
            var skies = UnityEngine.Object.FindObjectsByType<SkyController>();
            if (Array.Find(skies, sky => sky.gameObject.scene == main && sky.isActiveAndEnabled &&
                (sky.clock == null || sky.clock == GameClock.I)) == null)
                throw new InvalidOperationException("Main's SkyController is not ready.");

            var directors = UnityEngine.Object.FindObjectsByType<NpcDirector>();
            if (directors.Length != 1 || (director != null && director != directors[0]) ||
                directors[0].gameObject.scene != npcScene || directors[0].Core == null ||
                directors[0].actor == null || !directors[0].isActiveAndEnabled)
                throw new InvalidOperationException("Shicheng_NPC must provide one active director with an actor.");
            if (!NPCPoint.All.TryGetValue(BedSideId, out var npcPoint) || npcPoint == null || npcPoint.gameObject.scene != npcScene ||
                Array.FindAll(UnityEngine.Object.FindObjectsByType<NPCPoint>(), point => point.id == BedSideId && point.isActiveAndEnabled).Length != 1)
                throw new InvalidOperationException("Day 1 needs exactly one registered NPCPoint 'bed_side' in Shicheng_NPC.");
            foreach (var issue in PlacementIssues(marker, npcPoint))
                throw new InvalidOperationException(issue);
        }

        public static IEnumerable<string> PlacementIssues(Transform marker, NPCPoint point)
        {
            var playerIssue = PlayerPlacementIssue(marker);
            if (playerIssue != null) yield return playerIssue;
            if (point == null || !point.isActiveAndEnabled) yield return "Day 1 requires an enabled NPCPoint 'bed_side'.";
            if (point == null) yield break;
            if (NeedsPlacement(point.transform)) yield return "Confirm bed_side placement before starting Day 1.";
            if (marker != null && (marker.position - point.transform.position).sqrMagnitude < OverlapTolerance * OverlapTolerance)
                yield return "Separate the Day 1 player and NPC markers by at least 0.1 m.";
            if (!NavMesh.SamplePosition(point.transform.position, out _, NavMeshTolerance, NavMesh.AllAreas))
                yield return "Place bed_side on the farm NavMesh (within 0.25 m of a baked surface).";
        }

        public static bool IsAtOrigin(Transform marker) => marker.position.sqrMagnitude < PlacementTolerance * PlacementTolerance;

        static bool NeedsPlacement(Transform marker) => marker.TryGetComponent<StoryPointPlacement>(out var placement)
            ? !placement.Configured : IsAtOrigin(marker);

        static string PlayerPlacementIssue(Transform marker)
        {
            if (marker != null && NeedsPlacement(marker)) return $"{marker.name} placement is not confirmed. Place it and confirm it before starting Day 1.";
            if (marker == null || !marker.gameObject.activeInHierarchy || marker.GetComponent<NPCPoint>() != null ||
                Vector3.ProjectOnPlane(marker.forward, Vector3.up).sqrMagnitude < 0.0001f)
                return "Day 1 needs an active player feet marker with a horizontal facing direction.";
            return null;
        }

        static string Day1Path(string path) => string.IsNullOrWhiteSpace(path) ? DefaultDay1SpawnPath : path.Trim().Trim('/');

        public static Transform FindDay1Marker(string configuredPath) => FindDay1Marker(configuredPath, out _);

        static Transform FindDay1Marker(string configuredPath, out string result)
        {
            string path = Day1Path(configuredPath);
            var marker = FindMarker(path, WakeSpawnId, DefaultDay1SpawnPath, out result, out int found);
            if (marker != null || path != DefaultDay1SpawnPath || found != 0) return marker;
            // Compatibility for one version: scenes saved before the WakeSpawn merge (only when WakeSpawn is missing).
            var legacy = FindMarker(LegacyDay1SpawnPath, LegacyDay1SpawnId, LegacyDay1SpawnPath, out string legacyResult, out _);
            if (legacy == null) return null;
            result = legacyResult + $" Fallback: '{WakeSpawnId}' is missing.";
            Debug.LogWarning($"[Menu] Using legacy {LegacyDay1SpawnId} because {WakeSpawnId} is missing. Run FarmSide > Tools > Build > NPC > Setup Story Points to migrate it, then save Shicheng_NPC.", legacy);
            return legacy;
        }

        static Transform FindMarker(string path, string pointId, string defaultPath, out string result, out int found)
        {
            var npc = SceneManager.GetSceneByPath(NpcScenePath);
            result = $"Scene '{NpcScenePath}', requested path '{path}'.";
            found = -1;   // unknown (scene not loaded)
            if (!npc.isLoaded)
            {
                result += " Scene is not loaded.";
                return null;
            }
            string name = path.Substring(path.LastIndexOf('/') + 1);
            var matches = new List<Transform>();
            foreach (var root in npc.GetRootGameObjects())
                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                    if (item.name == name || (path == defaultPath &&
                        item.TryGetComponent<StoryPointPlacement>(out var placement) && placement.PointId == pointId))
                        matches.Add(item);
            found = matches.Count;
            if (matches.Count != 1)
            {
                result += matches.Count == 0 ? $" No object named '{name}'." :
                    $" Ambiguous: {matches.Count} objects named '{name}': {string.Join(", ", matches.ConvertAll(HierarchyPath))}.";
                return null;
            }
            var marker = matches[0];
            string actualPath = HierarchyPath(marker);
            result += $" Found '{actualPath}' at world position {marker.position.ToString("F3")}.";
            if (path == defaultPath || actualPath == path) return marker;
            result += " The configured path does not match.";
            return null;
        }

        static string HierarchyPath(Transform marker) =>
            marker.parent == null ? marker.name : HierarchyPath(marker.parent) + "/" + marker.name;
    }
}
