using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    public sealed partial class MenuSceneFlow
    {
        // Session E: Ending B = WelcomeB -> Sealing -> CreditsB (full-screen rig) -> CellarB (she offers her hand) ->
        // PostCreditsHandoff (black: home, ownership back to the director) -> EpilogueB (breakfast, ending_b_house) -> FreeRoam.
        public enum EndingStage { None, Transition, WelcomeA, CreditsA, WelcomeB, Sealing, CreditsB, CellarB, PostCreditsHandoff, EpilogueB, FreeRoam, Failed }
        public const string EndingAComplete = "story:ending_a_complete";
        public const string EndingBComplete = "story:ending_b_complete";
        /// <summary>Session E: ending_b.story, started by id after the eyes open at home (endb.manual is never true).</summary>
        internal const string EndingBHouseTask = "ending_b_house";
        internal const string EndingBDoneKey = "endb.done";
        const float CellarSilenceSeconds = 10f, CellarLinePause = 1.2f, CellarOfferSeconds = 20f, CellarAcceptDistance = 1.3f;
        const float CellarFadeOutSeconds = 1.5f, HomeEyeOpenSeconds = 1.6f, HomeEpilogueTimeout = 300f;
        public EndingStage Ending { get; private set; }
        bool revealedThisSession;

        enum EndingEntry { Door, DebugDoor, Preview }

        internal string StartEnding(FinaleController finale, bool returned, bool preview)
        {
            if (busy || Ending != EndingStage.None) return "A scene change or ending is already in progress.";
            if (Mode != FarmRunMode.StoryGameplay && Mode != FarmRunMode.SandboxGameplay)
                return "Finale endings require Story Gameplay or Sandbox Gameplay.";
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
                if (finale.config.endingBCreditsRig == null)
                    issues.Add("Run FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig.");
                if (director != null && director.Library != null && director.Library.Find(EndingBHouseTask) == null)
                    issues.Add("ending_b.story is not registered: run FarmSide/Tools/Build/Story/Register Day 3 Scripts and save Shicheng_NPC.");
                if (!NPCPoint.All.ContainsKey("bed_side"))
                    issues.Add("Ending B wakes up at home: Shicheng_NPC needs its bed_side StoryPoint.");
                if (MenuFarmSpawn.FindDay1Marker(null) == null)
                    issues.Add($"Ending B wakes up at home: Shicheng_NPC needs its {MenuFarmSpawn.WakeSpawnId} marker.");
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
            var entry = preview ? EndingEntry.Preview : finale.UsedDebugAccess(returned) ? EndingEntry.DebugDoor : EndingEntry.Door;
            if (entry != EndingEntry.Door && director != null) director.autoSave = false;
            finale.CommitEnding(returned, preview);
            StartCoroutine(RunEnding(finale, returned, entry, player, kuri));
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

        IEnumerator RunEnding(FinaleController finale, bool returned, EndingEntry entry, Transform player, Transform kuri)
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
                if (entry == EndingEntry.Door) GameEvents.Raise(FinaleController.SignalEscaped);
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
                if (!finished || !menu.PlayCredits(CreditsMode.EndingA, () => CompleteEnding(false, entry, menu), postEndingHandoff: true))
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
            if (entry == EndingEntry.Door) GameEvents.Raise(FinaleController.SignalReturned);
            yield return screen.FadeIn(openSeconds);
            Ending = EndingStage.WelcomeB;
            // Session E: declared lines in ending_b.story (same text as the old inline strings), so they reach the TTS export.
            foreach (string line in new[] { "L_endb_welcome_1", "L_endb_welcome_2", "L_endb_welcome_3" })
                yield return SayLine(actor, line);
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
            yield return new WaitForSecondsRealtime(config.endingBSealHold);

            // Session E · E-1: full-screen credits. Cut to black right after the sealing; the cover stays opaque the whole time
            // and only moves below the rig's overlay queues, so the cellar is never visible behind the credits. The old basement
            // board (credits, still inside the set) is no longer shown; its CreditsPlayer supplies the content and the speed.
            Ending = EndingStage.CreditsB;
            SetPlayerLocomotion(false);   // the rig is world-fixed: no walking into it; the head turns freely
            yield return screen.FadeOut(Color.black, 0.25f);
            screen.SetCoverQueue(ScreenFader.UnderOverlayQueue);
            var rig = Instantiate(config.endingBCreditsRig);
            SceneManager.MoveGameObjectToScene(rig.gameObject, finale.gameObject.scene);   // unloads with the Finale at worst
            bool rolled = false;
            bool playing = rig.Play(credits.Config, FinalePlayer.Head, FinalePlayer.FlatForward, credits.ReferenceFontSize,
                speaker != null ? speaker.outputAudioMixerGroup : null, () => rolled = true);
            if (playing) finale.SetEndingCredits(rig);
            else Debug.LogError("[Finale] Ending B credits could not play; going on to the cellar scene.", this);
            while (playing && !rolled && rig != null && rig.IsPlaying) yield return null;
            finale.SetEndingCredits(null);
            if (rig != null) Destroy(rig.gameObject);
            screen.RestoreCoverQueue();

            // E-2 cellar (still in the Finale, she stands at ending_b_kuri_wait without a NavMesh), then E-3 home.
            yield return RunCellarB(screen, actor, openSeconds);
            yield return RunHomeB(screen, actor, entry);
        }

        /// <summary>
        /// Session E · E-2. Starts black, ends black. She is quiet first (no tears, a small calm smile, eyes on the floor) for
        /// <see cref="CellarSilenceSeconds"/> while the player can move and turn (and see the sealed door behind them); then she
        /// looks up, says L_endb_cellar_1/2 and holds out her left hand (ReachOut, last frame). Accept = the player comes within
        /// <see cref="CellarAcceptDistance"/> m or clicks her (KuriClickTarget.Interceptor beats every other click use). No answer
        /// in 20 s: L_endb_cellar_3 and 20 s more; then the scene goes on by itself. She never walks; nobody pulls the player.
        /// </summary>
        IEnumerator RunCellarB(ScreenFader screen, NpcActor actor, float openSeconds)
        {
            Ending = EndingStage.CellarB;
            actor.StopSpeaking();
            actor.ResetBody();
            if (!actor.ReturnToIdle(0.2f)) Debug.LogWarning("[Finale] Kuri's Animator has no Idle state; the cry pose may remain.", actor);
            actor.linePlayer.expressions?.SetExpression("joy", 0.3f);
            var floor = new GameObject("Kuri Floor Gaze (Ending B)").transform;
            SceneManager.MoveGameObjectToScene(floor.gameObject, actor.gameObject.scene);
            floor.position = actor.transform.position + actor.transform.forward * 0.9f;
            actor.LookAt(floor);
            SetPlayerLocomotion(true);   // move and turn only: clock, sky and time rules wait for the home handoff
            Physics.SyncTransforms();

            bool clicked = false;
            try
            {
                yield return screen.FadeIn(openSeconds);
                // No line, no subtitle: the player may turn round and look at the locked door.
                yield return Realtime(CellarSilenceSeconds);
                actor.Look("player");
                Destroy(floor.gameObject);
                yield return Realtime(0.8f);
                yield return SayLine(actor, "L_endb_cellar_1");
                yield return Realtime(CellarLinePause);
                yield return SayLine(actor, "L_endb_cellar_2");
                if (!actor.CrossFadeState("ReachOut", 0.3f) && !actor.TryPlayAnimation("ReachOut"))
                    Debug.LogWarning("[Finale] Kuri's Animator has no ReachOut state (FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator); the offer goes on without the arm.", actor);
                KuriClickTarget.Interceptor = () => clicked = true;
                bool accepted = false;
                for (int round = 0; round < 2 && !accepted; round++)
                {
                    if (round == 1) yield return SayLine(actor, "L_endb_cellar_3");
                    // Walking up counts once the hand has been out a moment (the return spawn may already be close to her).
                    double start = Now, until = start + CellarOfferSeconds;
                    while (!accepted && Now < until)
                    {
                        accepted = clicked || (Now - start > 1.5 && actor.PlayerDistance <= CellarAcceptDistance);
                        if (!accepted) yield return null;
                    }
                }
                KuriClickTarget.Interceptor = null;
                Debug.Log($"[Finale] Ending B cellar: {(clicked ? "the player took her hand (click)" : accepted ? "the player came to her" : "no answer in 40 s, going on")}.", this);
                yield return SayLine(actor, "L_endb_cellar_4");
            }
            finally
            {
                KuriClickTarget.Interceptor = null;
                if (floor != null) Destroy(floor.gameObject);
            }
            SetPlayerLocomotion(false);
            yield return screen.FadeOut(Color.black, CellarFadeOutSeconds);
        }

        /// <summary>
        /// Session E · E-3. Starts black (the only teleport of Ending B happens here). Next morning 08:30 at home: the player at
        /// WakeSpawn in bed, Kuri back on the NavMesh at bed_side, the director owns her again (CompleteEnding), the eyes open and
        /// ending_b_house runs (breakfast, "every day"). When it ends the stage becomes FreeRoam: Routine + Reaction own her.
        /// </summary>
        IEnumerator RunHomeB(ScreenFader screen, NpcActor actor, EndingEntry entry)
        {
            // Farm systems first (time rules stay off, as before), so nothing reacts to the clock jump below.
            SetFarmSystems(true, allowLocomotion: false, allowTimeRules: false);
            if (clock != null) clock.JumpTo(SleepRules.WakeHour, 0f);
            else Debug.LogError("[Finale] Main's GameClock is unavailable.", this);

            var wake = MenuFarmSpawn.FindDay1Marker(null);
            if (wake != null) SleepController.TeleportPlayer(wake);
            else Debug.LogError($"[Finale] No {MenuFarmSpawn.WakeSpawnId} marker: the player stays where they are.", this);

            actor.StopSpeaking();
            actor.ResetBody();
            actor.ReturnToIdle(0f);
            actor.Release(NpcHand.Left);
            actor.Release(NpcHand.Right);
            actor.linePlayer.expressions?.SetExpression("neutral", 1f);
            if (!actor.WarpToPoint("bed_side", true))
                Debug.LogError("[Finale] Kuri could not be placed at bed_side (point or NavMesh missing).", actor);
            if (!actor.motor.ResumeAtCurrentPose())
            {
                Debug.LogWarning("[Finale] Kuri's bed_side mark is off the NavMesh; the motor binds itself.", actor);
                actor.motor.enabled = true;
            }
            Physics.SyncTransforms();

            CompleteEnding(true, entry, null);   // ownership back to the director, progress recorded once, stage EpilogueB
            if (Ending != EndingStage.EpilogueB) yield break;
            director.BeginEndingBMorning();

            // Eyes open (the same fade as VrEyeTransition / SleepController: the cover is this ScreenFader, already black).
            SetPlayerLocomotion(true);
            yield return screen.FadeIn(HomeEyeOpenSeconds);

            bool started = director.Core != null && director.Core.StartTaskById(EndingBHouseTask);
            if (!started) Debug.LogError($"[Finale] '{EndingBHouseTask}' could not start (register ending_b.story). Farm Life begins without breakfast.", this);
            double deadline = Now + HomeEpilogueTimeout;
            while (started && StoryRuns(EndingBHouseTask) && Now < deadline) yield return null;
            if (started && StoryRuns(EndingBHouseTask))
            {
                Debug.LogWarning($"[Finale] '{EndingBHouseTask}' still running after {HomeEpilogueTimeout:0} s; it is stopped so Farm Life can begin.", this);
                director.Core.Story.Abort();
            }
            if (director.Board != null && !director.Board.GetBool(EndingBDoneKey)) director.Board.Set(EndingBDoneKey, true);
            Ending = EndingStage.FreeRoam;
            Debug.Log("[Finale] Ending B Farm Life: Routine + Reaction own Kuri; the clock runs.", this);
        }

        bool StoryRuns(string taskId)
        {
            var runner = director != null && director.Core != null ? director.Core.Story : null;
            return runner != null && runner.IsActive && runner.Task != null && runner.Task.Id == taskId;
        }

        static double Now => Time.realtimeSinceStartupAsDouble;

        static IEnumerator Realtime(float seconds)
        {
            double until = Now + seconds;
            while (Now < until) yield return null;
        }

        /// <summary>A declared line by id (ending_b.story), to its end (guarded: 20 s). Missing line: a short pause, logged.</summary>
        static IEnumerator SayLine(NpcActor actor, string lineId)
        {
            if (!actor.Say(lineId, out int handle))
            {
                yield return Realtime(1.5f);
                yield break;
            }
            double until = Now + 20.0;
            while (actor.IsSpeaking(handle) && Now < until) yield return null;
        }

        void FailEnding(string message)
        {
            Ending = EndingStage.Failed;
            Debug.LogError("[Finale] " + message, this);
        }
    }
}
