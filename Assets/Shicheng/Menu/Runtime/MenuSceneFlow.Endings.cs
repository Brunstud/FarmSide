using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using FarmSide.Story.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    public sealed partial class MenuSceneFlow
    {
        public enum EndingStage { None, Transition, WelcomeA, CreditsA, CompleteA, WelcomeB, Sealing, CreditsB, CompleteB, Failed }
        public const string EndingAComplete = "story:ending_a_complete";
        public const string EndingBComplete = "story:ending_b_complete";
        public EndingStage Ending { get; private set; }
        bool revealedThisSession;

        internal string StartEnding(FinaleController finale, bool returned, bool preview)
        {
            if (busy || Ending != EndingStage.None) return "A scene change or ending is already in progress.";
            if (Mode != FarmRunMode.StoryGameplay && !(preview && Mode == FarmRunMode.SandboxGameplay))
                return "Start Story Gameplay or use an explicit Sandbox preview.";
            if (finale.fader == null || finale.config == null || finale.director == null || origin.Camera == null || FinalePlayer.Camera != origin.Camera)
                return "The Finale fader, director, configuration and Main XR camera are required.";
            if (!returned && SceneManager.GetSceneByPath(MenuPath).isLoaded) return "Menu is already loaded.";
            if (!returned && !CanLoad(MenuPath)) return "Enable " + MenuPath + " in the active Build Profile.";

            Transform player = null, kuri = null;
            if (returned)
            {
                var issues = new List<string>();
                player = EndingPoint(finale.config.endingReturnSpawnPointId, "PlayerSpawns", issues);
                kuri = EndingPoint("ending_b_kuri_wait", "EndingAnchors", issues);
                if (!SceneManager.GetSceneByName("Yunfan_Indoor").isLoaded) issues.Add("Load Yunfan_Indoor.");
                if (finale.entryGate == null || finale.entryGate.leaf == null) issues.Add("Assign the Finale EntryGate and its leaf.");
                if (director == null || director.actor == null || director.actor.motor == null || director.actor.motor.Agent == null ||
                    director.actor.linePlayer == null || director.actor.linePlayer.subtitles == null)
                    issues.Add("Shicheng_NPC requires its actor and spatial subtitle player.");
                if (finale.config.endingBSet == null || finale.config.endingBSet.GetComponentInChildren<CreditsPlayer>(true) == null)
                    issues.Add("Run FarmSide/Tools/Build/Finale/Setup Ending B Presentation.");
                if (player != null && kuri != null && finale.entryGate != null)
                {
                    var gate = finale.entryGate.transform;
                    var facing = Vector3.ProjectOnPlane(kuri.position - player.position, Vector3.up);
                    var behind = Vector3.ProjectOnPlane(gate.position - player.position, Vector3.up);
                    if (gate.InverseTransformPoint(player.position).z >= 0 || facing.magnitude < 0.65f ||
                        Vector3.Dot(facing.normalized, behind.normalized) > -0.35f)
                        issues.Add("Place the return spawn on the cellar side with Kuri ahead and EntryGate behind.");
                }
                if (issues.Count != 0) return string.Join("\n\n", issues);
            }

            Ending = EndingStage.Transition;
            if (preview && director != null) director.autoSave = false;
            finale.CommitEnding(returned, preview);
            StartCoroutine(RunEnding(finale, returned, preview, player, kuri));
            return null;
        }

        static Transform EndingPoint(string id, string group, List<string> issues)
        {
            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            StoryPointPlacement result = null;
            if (scene.isLoaded)
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var marker in root.GetComponentsInChildren<StoryPointPlacement>(true))
                        if (marker.PointId == id)
                        {
                            if (result != null) { issues.Add($"Duplicate StoryPoints ID '{id}'."); return null; }
                            result = marker;
                        }
            if (result != null && result.Configured && result.isActiveAndEnabled) return result.transform;
            string path = $"Shicheng_NPC/StoryPoints/{group}/{id}";
            if (result == null)
                issues.Add($"Missing {path}. Exit Play Mode and run FarmSide > Tools > Build > NPC > Setup Story Points. Place the point, then use Confirm Selected Story Points and save Shicheng_NPC.");
            else
                issues.Add($"{path} must be active and confirmed. Exit Play Mode, select the placed point, run FarmSide > Tools > Build > NPC > Confirm Selected Story Points and save Shicheng_NPC.");
            return null;
        }

        IEnumerator RunEnding(FinaleController finale, bool returned, bool preview, Transform player, Transform kuri)
        {
            var screen = finale.fader;
            float openSeconds = finale.config.fadeFromEndingSeconds;
            yield return screen.FadeOut(returned ? finale.config.returnFadeColor : finale.config.escapeFadeColor,
                finale.config.fadeToEndingSeconds);
            if (screen.Alpha < 1f) { FailEnding("Could not cover Main's camera."); yield break; }
            finale.RetireEndingEffects();
            if (!returned)
            {
                MenuController menu = null;
                if (!preview) GameEvents.Raise(FinaleController.SignalEscaped);
                // Main drives both coroutines and the opaque quad stays on Main's camera.
                yield return EnterMenu(screen);
                if (Mode == FarmRunMode.Menu) menu = FindInScene<MenuController>(menuScene);
                if (menu == null)
                {
                    if (screen != null) yield return screen.FadeIn(openSeconds);
                    FailEnding("Could not activate the destination Menu.");
                    yield break;
                }
                // Room-scale offsets can survive a scene change. Centre the tracked player in the authored menu layout.
                bool placed = FinalePlayer.TeleportTo(menu.transform.position, menu.transform.forward);
                revealedThisSession = true;
                yield return menu.GetComponent<ScreenFader>().FadeIn(openSeconds);
                if (!placed) { FailEnding("Could not position Main's XR Origin at Menu_root."); yield break; }
                Ending = EndingStage.WelcomeA;
                bool finished = false;
                void WelcomeFinished() => finished = true;
                menu.EndingAWelcomeFinished += WelcomeFinished;
                try
                {
                    menu.PlayEndingAWelcome();
                    while (!finished && menu != null && menu.isActiveAndEnabled && menu.WelcomePlaying) yield return null;
                }
                finally { if (menu != null) menu.EndingAWelcomeFinished -= WelcomeFinished; }
                Ending = EndingStage.CreditsA;
                if (!finished || !menu.PlayCredits(CreditsMode.EndingA, () => Complete(false, preview)))
                    FailEnding("Ending A welcome or credits could not play.");
                yield break;
            }

            var actor = director.actor;
            var toward = kuri.position - player.position;
            director.RetireForEnding();
            actor.ResetBody();
            actor.TakeControl();
            if (!FinalePlayer.TeleportTo(player.position, toward))
            {
                yield return screen.FadeIn(openSeconds);
                FailEnding("Could not place Kuri and the Main XR Origin at the confirmed return points.");
                yield break;
            }
            // This is a standing performance mark; the cellar does not need a baked navigation surface.
            actor.StopMoving();
            actor.StopSpeaking();
            actor.motor.StopAllCoroutines();
            actor.motor.Agent.enabled = false;
            actor.motor.enabled = false;
            var animator = actor.motor.animator;
            if (animator != null && animator.runtimeAnimatorController != null)
                foreach (var parameter in animator.parameters)
                {
                    if (parameter.name == actor.motor.isMovingParam && parameter.type == AnimatorControllerParameterType.Bool)
                        animator.SetBool(parameter.nameHash, false);
                    if (parameter.name == actor.motor.speedParam && parameter.type == AnimatorControllerParameterType.Float)
                        animator.SetFloat(parameter.nameHash, 0f);
                    if (parameter.name == actor.motor.turnParam && parameter.type == AnimatorControllerParameterType.Int)
                        animator.SetInteger(parameter.nameHash, 0);
                }
            actor.transform.SetPositionAndRotation(kuri.position, Quaternion.LookRotation(-Vector3.ProjectOnPlane(toward, Vector3.up)));
            actor.Look("player");
            actor.linePlayer.expressions?.SetExpression("sad", 0.4f);
            var gate = finale.entryGate;
            gate.SealForEnding();
            if (finale.returnDoor != null) finale.returnDoor.gameObject.SetActive(false);
            var set = Instantiate(finale.config.endingBSet, gate.transform, false);
            var credits = set.GetComponentInChildren<CreditsPlayer>(true);
            var speaker = set.GetComponent<AudioSource>();
            if (!preview) GameEvents.Raise(FinaleController.SignalReturned);
            yield return screen.FadeIn(openSeconds);
            Ending = EndingStage.WelcomeB;
            foreach (string line in new[] { "[surprised]You came back.", "[fun]I'm so glad.", "[joy]Let's live like this, together." })
            {
                actor.linePlayer.Play(null, line);
                while (actor.linePlayer.IsPlaying) yield return null;
            }
            actor.linePlayer.expressions?.SetExpression("joy", 0.45f);
            Ending = EndingStage.Sealing;
            var config = finale.config;
            if (speaker != null)
            {
                foreach (var clip in new[] { config.sealDoorClose, config.sealHammer, config.sealHammer,
                    config.sealTape, config.sealHammer, config.sealTape, config.sealFinalHit })
                {
                    if (clip == null) continue;
                    speaker.PlayOneShot(clip);
                    yield return new WaitForSecondsRealtime(0.18f);
                }
                while (speaker.isPlaying) yield return null;
            }
            yield return new WaitForSecondsRealtime(6f);
            var board = credits.transform.parent;
            PlaceBasementCredits(board);
            board.gameObject.SetActive(true);
            Ending = EndingStage.CreditsB;
            if (!credits.PlayCredits(CreditsMode.EndingB, () =>
            {
                board.gameObject.SetActive(false);
                Complete(true, preview);
            })) FailEnding("Ending B credits could not play.");
        }

        void PlaceBasementCredits(Transform board)
        {
            // A player watching the sealed door may be standing close to it. Keep the panel on the visible side.
            var head = FinalePlayer.Head;
            var forward = FinalePlayer.FlatForward;
            var rotation = Quaternion.LookRotation(forward);
            const float desiredDistance = 1.65f;
            float distance = desiredDistance;
            foreach (var hit in Physics.BoxCastAll(head, new Vector3(0.62f, 0.52f, 0.025f), forward,
                rotation, desiredDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(origin.transform)) continue;
                distance = Mathf.Min(distance, Mathf.Max(origin.Camera.nearClipPlane + 0.1f, hit.distance - 0.06f));
            }
            board.localScale *= distance / desiredDistance;
            board.SetPositionAndRotation(head + forward * distance, rotation);
        }

        void Complete(bool returned, bool preview)
        {
            if (Ending != (returned ? EndingStage.CreditsB : EndingStage.CreditsA)) return;
            Ending = returned ? EndingStage.CompleteB : EndingStage.CompleteA;
            if (!preview) GameEvents.Raise(returned ? EndingBComplete : EndingAComplete);
            Debug.Log($"[Finale] {Ending} (preview={preview}).", this);
        }

        void FailEnding(string message)
        {
            Ending = EndingStage.Failed;
            Debug.LogError("[Finale] " + message, this);
        }
    }
}
