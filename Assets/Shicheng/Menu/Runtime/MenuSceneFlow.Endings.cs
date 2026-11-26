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
        // PostCreditsHandoff (black: home, ownership back to the director) -> EpilogueB (two morning lines, ending_b_house) -> FreeRoam.
        // S2 / P1: the Ending B song (CreditsConfig.endingBSong) starts the moment the player is teleported back (WelcomeB, still under the warm
        // cover) under one StoryBgmController lock and plays to its own end through every later stage; nothing here stops, restarts or waits
        // for it. Its prelude runs under the welcome lines and the sealing sounds (3 dB lower, only there); the black cut is kept before the
        // first vocal (EndingBPacing: only waits are compressed).
        public enum EndingStage { None, Transition, WelcomeA, CreditsA, WelcomeB, Sealing, CreditsB, CellarB, PostCreditsHandoff, EpilogueB, FreeRoam, Failed }
        public const string EndingAComplete = "story:ending_a_complete";
        public const string EndingBComplete = "story:ending_b_complete";
        /// <summary>Session E: ending_b.story, started by id after the eyes open at home (endb.manual is never true).</summary>
        internal const string EndingBHouseTask = "ending_b_house";
        internal const string EndingBDoneKey = "endb.done";
        internal const string FarmLifeBegin = "story:farm_life_begin";
        const float CellarSilenceSeconds = 4f, CellarLinePause = 1.2f, CellarOfferSeconds = 15f, CellarAcceptDistance = 1.3f;
        const float CellarFadeOutSeconds = 1.5f, HomeEyeOpenSeconds = 1.6f, HomeEpilogueTimeout = 60f;
        /// <summary>P1: the song sits this many dB lower under the welcome lines and the sealing sounds.</summary>
        const float EndingBDuckDb = 3f;
        /// <summary>U-C: the pause between "Let's live like this, together." and the single line "Forever." (real seconds).</summary>
        const float ForeverPauseSeconds = 1f;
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
            // P1: the song starts at the teleport, so it loads while the cover closes (a compressed clip must not hitch at its first sample)
            var songConfig = returned ? SongConfigOf(finale.config) : null;
            if (songConfig != null && songConfig.endingBSong != null) songConfig.endingBSong.LoadAudioData();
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
                GameEvents.Raise("ending_a:start");   // P1: the Ending A song (StoryBgmController cue ending_a); ended by CompleteEnding / FailEnding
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
            // P1: the song starts here, the moment the player has been put back (still under the warm cover); the prelude carries the welcome
            StartEndingBSong(songConfig);
            float teleportAt = SongSeconds();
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
            NpcTeleport.Warp(actor.transform, null, kuri.position, Quaternion.LookRotation(-Vector3.ProjectOnPlane(toward, Vector3.up)), FarmSide.Story.WarpReason.EndingB);   // N1: Agent is off here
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
            Ending = EndingStage.WelcomeB; GameEvents.Raise("ending_b:welcome");   // V03-B: B12 reunion cue (StoryBgmController; no clip = silent)
            // Session E: declared lines in ending_b.story (same text as the old inline strings), so they reach the TTS export.
            var config = finale.config;
            var pacing = EndingBPacing.Decide(0f, 0f, null, config.endingBSealHold, songConfig != null ? songConfig.endingBBlackSeconds : 0f);   // no song = the old waits
            if (StoryBgmController.Instance != null) StoryBgmController.Instance.SetExclusiveDuck(EndingBDuckDb);   // P1: only for the welcome and the sealing
            try
            {
                foreach (string line in new[] { "L_endb_welcome_1", "L_endb_welcome_2", "L_endb_welcome_3" })
                    yield return SayLine(actor, line);
                // U-C: one more line of her own after "Let's live like this, together.": a ~1 s breath, then "Forever." (soft, slow, a smile with
                // pressure under it). It sits BEFORE PlanSealing below, so the extra seconds are simply part of "now" in the song timeline;
                // the song, the first-vocal sync, the title and the Credits are untouched (only the existing waits can compress).
                yield return Realtime(ForeverPauseSeconds);
                yield return SayLine(actor, "L_endb_forever");
                actor.linePlayer.expressions?.SetExpression("joy", 0.45f);
                Ending = EndingStage.Sealing;
                var sealClips = new[] { config.sealDoorClose, config.sealHammer, config.sealHammer,
                    config.sealTape, config.sealHammer, config.sealTape, config.sealFinalHit };
                pacing = PlanSealing(config, songConfig, speaker != null ? sealClips : null);
                if (speaker != null)
                {
                    foreach (var clip in sealClips)
                    {
                        if (clip == null) continue;
                        speaker.PlayOneShot(clip);
                        yield return new WaitForSecondsRealtime(pacing.Gap);
                    }
                    while (speaker.isPlaying) yield return null;
                }
            }
            finally
            {
                if (StoryBgmController.Instance != null) StoryBgmController.Instance.SetExclusiveDuck(0f);   // the song is back at full level
            }
            yield return new WaitForSecondsRealtime(pacing.Hold);

            // Session E · E-1: full-screen credits. Cut to black right after the sealing; the cover stays opaque the whole time
            // and only moves below the rig's overlay queues, so the cellar is never visible behind the credits. The old basement
            // board (credits, still inside the set) is no longer shown; its CreditsPlayer supplies the content and the speed.
            Ending = EndingStage.CreditsB;
            SetPlayerLocomotion(false);   // the rig is world-fixed: no walking into it; the head turns freely
            GameEvents.Raise("ending_b:blackout");   // V03-B: ends the B12 reunion cue (the song already holds the lock since the teleport)
            if (Debug.isDebugBuild)
            {
                float vocalAt = VocalSeconds(songConfig);
                Debug.Log($"[Finale] Ending B song timeline (song progress, s): teleport {teleportAt:0.00}, black cut {SongSeconds():0.00}, first vocal {vocalAt:0.00} " +
                          $"-> {(vocalAt > 0f ? (vocalAt - SongSeconds()).ToString("0.00") : "n/a")} s of black before the title" +
                          (pacing.Compressed ? $"; waits compressed (seal gap {pacing.GapCompressed}, seal hold {pacing.HoldCompressed}, black part {pacing.BlackCompressed})" : "") +
                          (pacing.Overshoot > 0f ? $"; STILL {pacing.Overshoot:0.00} s later than first vocal - 1 s" : "") + ".", this);
            }
            yield return screen.FadeOut(Color.black, 0.25f);
            screen.SetCoverQueue(ScreenFader.UnderOverlayQueue);
            var rig = Instantiate(config.endingBCreditsRig);
            SceneManager.MoveGameObjectToScene(rig.gameObject, finale.gameObject.scene);   // unloads with the Finale at worst
            bool rolled = false;
            bool playing = rig.Play(credits.Config, FinalePlayer.Head, FinalePlayer.FlatForward, credits.ReferenceFontSize,
                speaker != null ? speaker.outputAudioMixerGroup : null, () => rolled = true, pacing.BlackCompressed ? pacing.Black : -1f);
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

        /// <summary>The Ending B CreditsConfig (the one inside the set prefab, the same one the rig and the board use). Null = none.</summary>
        static CreditsConfig SongConfigOf(FinaleConfig finaleConfig)
        {
            if (finaleConfig == null || finaleConfig.endingBSet == null) return null;
            var player = finaleConfig.endingBSet.GetComponentInChildren<CreditsPlayer>(true);
            return player != null ? player.Config : null;
        }

        /// <summary>S2 / P1: once, at the teleport. No clip (or no player) = Ending B without the song (old timing), nothing else changes.</summary>
        static void StartEndingBSong(CreditsConfig config)
        {
            if (config == null || config.endingBSong == null || StoryBgmController.Instance == null) return;
            StoryBgmController.Instance.PlayExclusiveOnce(config.endingBSong, CreditsConfig.EndingBSongLock, config.endingBSongVolume);
        }

        /// <summary>Progress of the Ending B song in seconds (its own source, not game time); -1 when it is not playing.</summary>
        static float SongSeconds()
        {
            var bgm = StoryBgmController.Instance;
            return bgm != null && bgm.IsExclusive(CreditsConfig.EndingBSongLock) && bgm.ExclusiveClip != null
                ? (float)bgm.ExclusiveTimeSamples / bgm.ExclusiveClip.frequency : -1f;
        }

        /// <summary>Seconds of the first vocal in the playing Ending B song; 0 = no song or the sample is not marked (old timing).</summary>
        static float VocalSeconds(CreditsConfig config)
        {
            var bgm = StoryBgmController.Instance;
            if (config == null || bgm == null || !bgm.IsExclusive(CreditsConfig.EndingBSongLock) || bgm.ExclusiveClip == null) return 0f;
            var clip = bgm.ExclusiveClip;
            return config.firstVocalSample > 0 && config.firstVocalSample < clip.samples ? (float)config.firstVocalSample / clip.frequency : 0f;
        }

        /// <summary>P1: the waits of the sealing phase so the black cut stays before the first vocal (no song / no mark = the old waits).</summary>
        static EndingBPacing.Plan PlanSealing(FinaleConfig config, CreditsConfig songConfig, AudioClip[] sealClips)
        {
            var lengths = new List<float>();
            if (sealClips != null)
                foreach (var clip in sealClips) if (clip != null) lengths.Add(clip.length);
            float now = SongSeconds(), vocal = VocalSeconds(songConfig);
            return EndingBPacing.Decide(now >= 0f ? now : 0f, now >= 0f ? vocal : 0f, lengths, config.endingBSealHold, songConfig != null ? songConfig.endingBBlackSeconds : 0f);
        }

        /// <summary>
        /// Session E · E-2. Starts black, ends black. She is quiet first (no tears, a small calm smile, eyes on the floor) for
        /// <see cref="CellarSilenceSeconds"/> while the player can move and turn (and see the sealed door behind them); then she
        /// looks up, says L_endb_cellar_1, then L_endb_cellar_2 with her left hand out (ReachOut, last frame). Accept = the player comes
        /// within <see cref="CellarAcceptDistance"/> m or clicks her (KuriClickTarget.Interceptor beats every other click use). No answer
        /// in <see cref="CellarOfferSeconds"/> s: the scene goes on by itself (S2: one offer, no second round). She never walks; nobody
        /// pulls the player.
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
                if (!actor.CrossFadeState("ReachOut", 0.3f) && !actor.TryPlayAnimation("ReachOut"))
                    Debug.LogWarning("[Finale] Kuri's Animator has no ReachOut state (FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator); the offer goes on without the arm.", actor);
                KuriClickTarget.Interceptor = () => clicked = true;
                yield return SayLine(actor, "L_endb_cellar_2");
                bool accepted = false;
                // Walking up counts a moment after the line (the return spawn may already be close to her).
                double start = Now, until = start + CellarOfferSeconds;
                while (!accepted && Now < until)
                {
                    accepted = clicked || (Now - start > 1.5 && actor.PlayerDistance <= CellarAcceptDistance);
                    if (!accepted) yield return null;
                }
                KuriClickTarget.Interceptor = null;
                Debug.Log($"[Finale] Ending B cellar: {(clicked ? "the player took her hand (click)" : accepted ? "the player came to her" : $"no answer in {CellarOfferSeconds:0} s, going on")}.", this);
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
        /// ending_b_house runs (two lines, then story:farm_life_begin). The player can move from the moment the eyes open. When it ends
        /// the stage becomes FreeRoam: Routine + Reaction own her.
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
            if (!actor.WarpToPoint("bed_side", true, FarmSide.Story.WarpReason.EndingB))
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
            if (!started) Debug.LogError($"[Finale] '{EndingBHouseTask}' could not start (register ending_b.story). Farm Life begins without the morning lines.", this);
            double deadline = Now + HomeEpilogueTimeout;
            while (started && StoryRuns(EndingBHouseTask) && Now < deadline) yield return null;
            if (started && StoryRuns(EndingBHouseTask))
            {
                Debug.LogWarning($"[Finale] '{EndingBHouseTask}' still running after {HomeEpilogueTimeout:0} s; it is stopped so Farm Life can begin.", this);
                director.Core.Story.Abort();
            }
            SetPlayerLocomotion(true);   // whatever happened above, she never holds the player in the room
            if (director.Board != null && !director.Board.GetBool(EndingBDoneKey))
            {
                // the task sets the key right after its own emit: not set = it never got there
                director.Board.Set(EndingBDoneKey, true);
                GameEvents.Raise(FarmLifeBegin);
            }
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
            GameEvents.Raise("ending_a:end");   // P1: never leave the Ending A song running behind a failed ending
            Ending = EndingStage.Failed;
            Debug.LogError("[Finale] " + message, this);
        }
    }
}
