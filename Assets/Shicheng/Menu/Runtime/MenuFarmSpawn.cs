using System;
using FarmSide.Finale;
using FarmSide.Story.Runtime;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    static class MenuFarmSpawn
    {
        public const string IndoorScene = "Yunfan_Indoor";
        public const string NpcScene = "Shicheng_NPC";
        public const float Day1StartHour = 6f;

        public static void PlaceAtDay1Spawn(string path)
        {
            ValidateDay1();
            PlaceInIndoor(SceneManager.GetSceneByName(IndoorScene), path);
        }

        public static void ValidateDay1(NpcDirector director = null)
        {
            var main = SceneManager.GetSceneByName(SceneBootstrap.MainScene);
            var indoor = SceneManager.GetSceneByName(IndoorScene);
            var npcScene = SceneManager.GetSceneByName(NpcScene);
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
            if (!NPCPoint.All.TryGetValue("bed_side", out var npcPoint) || npcPoint == null ||
                (npcPoint.gameObject.scene != indoor && npcPoint.gameObject.scene != npcScene))
                throw new InvalidOperationException("Day 1 needs the NPCPoint 'bed_side' in Yunfan_Indoor or Shicheng_NPC.");
        }

        public static void PlaceInIndoor(Scene indoor, string path)
        {
            var marker = FindMarker(indoor, path);
            if (marker == null || !marker.gameObject.activeInHierarchy || marker.GetComponent<NPCPoint>() != null ||
                Vector3.ProjectOnPlane(marker.forward, Vector3.up).sqrMagnitude < 0.0001f)
                throw new InvalidOperationException($"Expected a unique active player feet/forward marker in Yunfan_Indoor at '{path}'.");

            if (!FinalePlayer.TeleportTo(marker.position, marker.forward))
                throw new InvalidOperationException("The existing XROrigin placement API could not position the player.");

            Debug.Log($"[Menu] Day 1 player placed at '{path}'.");
        }

        static Transform FindMarker(Scene scene, string path)
        {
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
