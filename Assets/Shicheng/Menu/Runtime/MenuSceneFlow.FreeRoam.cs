using System.Linq;
using FarmSide.Finale;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
#endif

namespace FarmSide.Menu
{
    public sealed partial class MenuSceneFlow
    {
        EndingProgress progress;
        EndingProgress Progress => progress ??= EndingProgress.Read();
        public CreditsMode? CompletedEnding { get; private set; }
        internal bool FarmLifeAvailable => Progress.farmLifeUnlocked || simulateUnlock;
        bool simulateUnlock;
        internal bool IsBusy => busy;

        /// <summary>K-B: read-only. Ending A has been completed (saved progress, this session, or the Editor unlock simulation).</summary>
        internal bool EndingAUnlocked => Progress.endingACompleted || CompletedEnding == CreditsMode.EndingA || simulateUnlock;
        GameObject courtyardBounds;

        void ApplyMenuProgress(MenuController menu)
        {
            menu.SetProgress(ProgressReset.TitleModeFor(Progress, revealedThisSession, simulateUnlock) == MenuTitleMode.Revealed, FarmLifeAvailable);
            ApplyMenuMusic(menu.Config);
        }

        /// <summary>Settings "Reset Progress": only at the Menu, never mid-ending, mid-load or in a farm run.</summary>
        internal bool CanResetProgress => !busy && Mode == FarmRunMode.Menu && (Ending == EndingStage.None || Ending == EndingStage.FreeRoam);

        /// <summary>Clears the saved files and every in-memory unlock, then refreshes the Menu (title, Start, Farm Life plank, song).</summary>
        internal ProgressReset.Receipt ResetProgress(MenuController menu)
        {
            var receipt = ProgressReset.ClearFiles();
            if (director != null) director.DeleteSave();   // in-memory story state of a still-loaded farm, if any
            progress = EndingProgress.Fresh();
            revealedThisSession = false;
            endingAArrival = false;
            simulateUnlock = false;
            CompletedEnding = null;
            menu.ClearFarmLifeHint();
            ApplyMenuProgress(menu);   // SetProgress(false, false) + MakenCat
            Debug.Log($"[Menu] Progress reset. Ending files gone={receipt.endingFilesGone}, story file gone={receipt.storyFileGone}. {receipt.teamSave}", this);
            return receipt;
        }

        /// <summary>P2: arriving for the Ending A song (before revealedThisSession is set): the Menu already plays the Revealed song.</summary>
        bool endingAArrival;

        /// <summary>P2: Revealed (cleared Ending A once, now or in an earlier session) = the Ending A song forever, else MakenCat.</summary>
        bool MenuMusicRevealed => revealedThisSession || endingAArrival || Progress.revealedMenuUnlocked || simulateUnlock;

        /// <summary>P2: hands the Menu song of the current state to StoryBgmController's Menu layer (no clip = nothing changes).</summary>
        void ApplyMenuMusic(MenuConfig config)
        {
            var bgm = StoryBgmController.Instance;
            if (bgm == null || config == null) return;
            var song = MenuLogic.PickMenuSong(MenuMusicRevealed, config.menuMusicInitial, config.menuMusicRevealed);
            bgm.SetMenuMusic(song, config.menuMusicVolume, config.menuMusicFade);
        }

        void CompleteEnding(bool returned, EndingEntry entry, MenuController menu)
        {
            // Session E: Ending B hands over at home (RunHomeB, black, after the cellar scene), not when its credits end.
            if (Ending != (returned ? EndingStage.CellarB : EndingStage.CreditsA)) return;
            Ending = EndingStage.PostCreditsHandoff;
            var actor = returned && director != null ? director.actor : null;
            var npc = returned ? actor?.transform : menu.KuriTransform;
            var animator = returned ? actor?.motor.animator : menu.KuriAnimator;
            var expression = returned ? actor?.linePlayer.expressions?.CurrentTag : menu.KuriExpression;
            var before = CaptureHandoffPose(npc, animator, expression);

            // Natural completion and permitted skip share this handoff. It changes ownership, not poses.
            if (returned)
            {
                // Session E: RunHomeB already put her on the NavMesh at bed_side (motor and agent on) while black.
                if (actor != null) director.ResumeAfterEnding();
                else Debug.LogError("[Finale] Kuri's director is unavailable. Player locomotion will still be restored.", this);
            }
            else
            {
                // B03: Ending A ends in the courtyard MENU (Mode.Menu), not in a Home-less free roam. The credits page is replaced by the
                // revealed Home (title, Restart / Settings / Credits / Quit, Farm Life by the unlock rule below). Mode.Menu is what makes
                // Restart work (FarmEntryBlocker) and what lets MenuMoveBounds walk the player over the Ending A radius (courtyard,
                // windmill, manor). The old 5x5 invisible walls (EnsureCourtyardBounds) and the sky hand-over belonged to the XRI free roam
                // and are not used here; MenuMoveBounds is the boundary. The same set and the original Kuri stay.
                menu.RestoreHomeAfterEnding();
                GameEvents.Raise("ending_a:end");   // P1: the Ending A song hands over to the Menu music (revealed Home)
                Debug.Log("[Finale] Ending A returns to the revealed Menu Home in the courtyard (Restart available).", this);
            }

            // Session E: Ending B stays black here; RunHomeB opens the eyes after the handoff.
            var screen = returned ? null : menu.GetComponent<ScreenFader>();
            if (screen != null && screen.Alpha > 0.001f) screen.FadeIn(0f).MoveNext();
            if (returned)
            {
                SetFarmSystems(true, allowLocomotion: false, allowTimeRules: false);
                if (clock != null) clock.StartFlow(sandboxFlowSpeed);
                else Debug.LogError("[Finale] Main's GameClock is unavailable.", this);
            }
            Physics.SyncTransforms();

            CompletedEnding = returned ? CreditsMode.EndingB : CreditsMode.EndingA;
            Mode = returned ? FarmRunMode.EndingBFreeRoam : FarmRunMode.Menu;
            Ending = returned ? EndingStage.EpilogueB : EndingStage.FreeRoam;   // B: FreeRoam once ending_b_house is over
            var after = CaptureHandoffPose(npc, animator, expression);
            after.locked = before.locked;
            if (before != after)
                Debug.LogWarning($"[Finale] Pose changed during the handoff. Before {before}. After {after}.", this);
            Debug.Log($"[Finale] {CompletedEnding} free roam (entry={entry}, previous locomotion lock={before.locked}).", this);
            if (entry == EndingEntry.Door) Progress.RecordCompletion(returned);
            // B03: the completion above may unlock Farm Life; show the sign now (Ending A only: B has no menu).
            if (!returned) ApplyMenuProgress(menu);
            // P2: the credits are over and the Revealed Home is back: Kuri announces the new Farm Life plank once per save (waits for a gap)
            if (!returned && entry == EndingEntry.Door &&
                MenuLogic.ShouldHintFarmLife(true, Progress.farmLifeUnlocked, Progress.farmLifeHinted, true))
                menu.RequestFarmLifeHint(() => Progress.RecordFarmLifeHint());
            if (entry != EndingEntry.Door) return;
            GameEvents.Raise(returned ? EndingBComplete : EndingAComplete);
        }

        (Vector3 rig, Quaternion rigYaw, Vector3 head, Vector3 forward, bool locked, Vector3 npc,
            Quaternion npcRotation, int animation, string expression) CaptureHandoffPose(Transform npc, Animator animator, string expression)
        {
            var rig = origin.Origin.transform;
            int state = animator != null && animator.isInitialized && animator.layerCount > 0
                ? animator.GetCurrentAnimatorStateInfo(0).fullPathHash : 0;
            return (rig.position, rig.rotation, origin.Camera.transform.position, FinalePlayer.FlatForward,
                playerLocomotionLocked, npc != null ? npc.position : default, npc != null ? npc.rotation : default, state, expression);
        }

        void EnsureCourtyardBounds(MenuController menu)
        {
            if (courtyardBounds != null) { courtyardBounds.SetActive(true); return; }
            var court = menu.transform.Find("Environment/Courtyard");
            var ground = court != null ? court.GetComponent<BoxCollider>() : null;
            if (ground == null)
            {
                Debug.LogWarning("[Menu] The courtyard floor collider is unavailable. Verify the free-roam boundary.", menu);
                return;
            }

            courtyardBounds = new GameObject("Free Roam Boundary");
            courtyardBounds.transform.SetParent(court, false);
            courtyardBounds.layer = ground.gameObject.layer;
            var size = ground.size;
            var half = size * 0.5f;
            var groundTop = ground.center + Vector3.up * half.y;
            foreach (float side in new[] { -1f, 1f })
            {
                var x = courtyardBounds.AddComponent<BoxCollider>();
                x.center = groundTop + new Vector3(side * half.x, 1.25f, 0f);
                x.size = new Vector3(0.12f, 2.5f, size.z + 0.12f);
                var z = courtyardBounds.AddComponent<BoxCollider>();
                z.center = groundTop + new Vector3(0f, 1.25f, side * half.z);
                z.size = new Vector3(size.x + 0.12f, 2.5f, 0.12f);
            }
        }

#if UNITY_EDITOR
        public static string EndingProgressPath => EndingProgress.FilePath;

        public void ToggleSimulatedUnlock()
        {
            simulateUnlock = !simulateUnlock;
            var menu = FindInScene<MenuController>(menuScene);
            if (menu != null) ApplyMenuProgress(menu);
        }

        public void ReloadEndingProgress()
        {
            progress = null;
            var menu = FindInScene<MenuController>(menuScene);
            if (menu != null) ApplyMenuProgress(menu);
        }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [ContextMenu("Log Free Roam State")]
        public void LogFreeRoamState()
        {
            var providers = origin.GetComponentsInChildren<LocomotionProvider>(true)
                .Select(item => $"{item.name}/{item.GetType().Name}={item.isActiveAndEnabled}");
            var inputs = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>()
                .SelectMany(manager => manager.actionAssets)
                .Where(asset => asset != null).Distinct()
                .SelectMany(asset => asset.actionMaps)
                .Select(map => $"{map.name}={map.actions.Count(action => action.enabled)}/{map.actions.Count}");
            var body = origin.Camera.GetComponentInParent<CharacterController>();
            string actorOwner = Mode == FarmRunMode.PostEndingFreeRoam && CompletedEnding == CreditsMode.EndingA
                ? "Courtyard presenter" : director == null ? "None" : director.enabled
                    ? director.Core?.ActiveLayer.ToString() ?? "Initializing" : "Ending performance";
            Debug.Log($"[FarmSide] Mode={Mode} Ending={Ending} Source={CompletedEnding} LocomotionLocked={playerLocomotionLocked} " +
                $"CharacterController={body != null && body.enabled} Kuri={actorOwner} " +
                $"SavedA={Progress.endingACompleted} SavedB={Progress.endingBCompleted} FarmLife={Progress.farmLifeUnlocked}\n" +
                $"Locomotion {string.Join(", ", providers)}\nXR actions {string.Join(", ", inputs)}", this);
        }
#endif
    }
}
