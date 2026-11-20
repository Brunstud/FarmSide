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
        public const string Day1SpawnId = "Day1_PlayerSpawn";
        public const string BedSideId = "bed_side";
        public const string DefaultDay1SpawnPath = "StoryPoints/PlayerSpawns/" + Day1SpawnId;
        public const float Day1StartHour = 6f;
        const float PlacementTolerance = 0.01f;
        const float OverlapTolerance = 0.1f;
        const float NavMeshTolerance = 0.25f;

        public static void PlaceAtDay1Spawn(string path)
        {
            PlaceAtDay1Spawn(path, null);
        }

        internal static void PlaceAtDay1Spawn(string path, NpcDirector director)
        {
            var marker = FindDay1Marker(path);
            if (marker == null)
                throw new InvalidOperationException($"Day 1 needs a unique player marker in Shicheng_NPC at '{Day1Path(path)}'.");
            var point = ValidateDay1(director);
            foreach (var issue in PlacementIssues(marker, point))
                throw new InvalidOperationException(issue);
            if (!FinalePlayer.TeleportTo(marker.position, marker.forward))
                throw new InvalidOperationException("The existing XROrigin placement API could not position the player.");

            Debug.Log($"[Menu] Day 1 player placed at '{marker.name}' in {marker.gameObject.scene.name}.");
        }

        static NPCPoint ValidateDay1(NpcDirector director)
        {
            var main = SceneManager.GetSceneByName(SceneBootstrap.MainScene);
            var npcScene = SceneManager.GetSceneByPath(NpcScenePath);
            if (SceneManager.GetActiveScene() != main)
                throw new InvalidOperationException("Main must be active for Day 1.");
            foreach (var scene in SceneBootstrap.Scenes)
                if (!SceneManager.GetSceneByName(scene).isLoaded)
                    throw new InvalidOperationException($"Farm scene '{scene}' is required for Day 1.");

            var rigs = UnityEngine.Object.FindObjectsByType<XROrigin>();
            if (rigs.Length != 1 || rigs[0].gameObject.scene != main || rigs[0].Camera == null ||
                rigs[0].Camera != Camera.main || !rigs[0].isActiveAndEnabled)
                throw new InvalidOperationException("Day 1 requires a single active Main XR Origin with its tracked camera.");
            if (GameClock.I == null || GameClock.I.gameObject.scene != main)
                throw new InvalidOperationException("Main's GameClock is not ready.");
            var skies = UnityEngine.Object.FindObjectsByType<SkyController>();
            if (Array.Find(skies, sky => sky.gameObject.scene == main && sky.isActiveAndEnabled &&
                (sky.clock == null || sky.clock == GameClock.I)) == null)
                throw new InvalidOperationException("Main's SkyController is not ready.");

            var directors = UnityEngine.Object.FindObjectsByType<NpcDirector>();
            if (directors.Length != 1 || (director != null && director != directors[0]) ||
                directors[0].gameObject.scene != npcScene || directors[0].Core == null ||
                directors[0].actor == null || directors[0].Library?.Find("intro_wake") == null || !directors[0].isActiveAndEnabled)
                throw new InvalidOperationException("Shicheng_NPC must provide one active director with an actor and intro_wake.");
            if (!NPCPoint.All.TryGetValue(BedSideId, out var npcPoint) || npcPoint == null || npcPoint.gameObject.scene != npcScene ||
                Array.FindAll(UnityEngine.Object.FindObjectsByType<NPCPoint>(), point => point.id == BedSideId && point.isActiveAndEnabled).Length != 1)
                throw new InvalidOperationException("Day 1 needs exactly one registered NPCPoint 'bed_side' in Shicheng_NPC.");
            return npcPoint;
        }

        public static IEnumerable<string> PlacementIssues(Transform marker, NPCPoint point)
        {
            if (marker == null || !marker.gameObject.activeInHierarchy || marker.GetComponent<NPCPoint>() != null ||
                Vector3.ProjectOnPlane(marker.forward, Vector3.up).sqrMagnitude < 0.0001f)
                yield return "Day 1 needs an active player feet marker with a horizontal facing direction.";
            if (marker != null && IsAtOrigin(marker)) yield return "Move Day1_PlayerSpawn off the world origin before starting Day 1.";
            if (point == null || !point.isActiveAndEnabled) yield return "Day 1 requires an enabled NPCPoint 'bed_side'.";
            if (point == null) yield break;
            if (IsAtOrigin(point.transform)) yield return "Move bed_side off the world origin before starting Day 1.";
            if (marker != null && (marker.position - point.transform.position).sqrMagnitude < OverlapTolerance * OverlapTolerance)
                yield return "Separate the Day 1 player and NPC markers by at least 0.1 m.";
            if (!NavMesh.SamplePosition(point.transform.position, out _, NavMeshTolerance, NavMesh.AllAreas))
                yield return "Place bed_side on the farm NavMesh (within 0.25 m of a baked surface).";
        }

        public static bool IsAtOrigin(Transform marker) => marker.position.sqrMagnitude < PlacementTolerance * PlacementTolerance;

        static string Day1Path(string path) => string.IsNullOrWhiteSpace(path) ? DefaultDay1SpawnPath : path.Trim().Trim('/');

        public static Transform FindDay1Marker(string configuredPath)
        {
            string path = Day1Path(configuredPath);
            var npc = SceneManager.GetSceneByPath(NpcScenePath);
            var marker = FindMarker(npc, path);
            if (path == DefaultDay1SpawnPath)
            {
                // Reuse an existing, uniquely named marker even when its authored hierarchy differs.
                Transform match = null;
                if (!npc.isLoaded) return null;
                foreach (var root in npc.GetRootGameObjects())
                    foreach (var item in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (item.name != Day1SpawnId) continue;
                        if (match != null) return null;
                        match = item;
                    }
                return marker != null ? marker : match;
            }

            return marker;
        }

        static Transform FindMarker(Scene scene, string path)
        {
            if (!scene.isLoaded) return null;
            var segments = path.Trim('/').Split('/');
            Transform current = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != segments[0]) continue;
                if (current != null) return null;
                current = root.transform;
            }

            for (int i = 1; i < segments.Length && current != null; i++)
            {
                Transform match = null;
                foreach (Transform child in current)
                {
                    if (child.name != segments[i]) continue;
                    if (match != null) return null;
                    match = child;
                }
                current = match;
            }
            return current;
        }
    }
}
