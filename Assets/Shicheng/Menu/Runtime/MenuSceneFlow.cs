using System;
using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace FarmSide.Menu
{
    public enum FarmRunMode { Menu, StoryGameplay, SandboxGameplay, PostEndingFreeRoam, FarmLife, EndingBFreeRoam }

    // Owns Main's scene transitions and reuses SceneBootstrap's farm scene list.
    public sealed partial class MenuSceneFlow : MonoBehaviour
    {
        public const string MainPath = "Assets/Scenes/Main.unity";
        public const string MenuPath = "Assets/Shicheng/Scenes/Shicheng_Menu.unity";
#if UNITY_EDITOR
        public const string PlayIntentKey = "FarmSide.Menu.PlayIntent";
#endif
        const string FinalePath = "Assets/Shicheng/Scenes/Shicheng_Finale.unity";

        readonly Dictionary<Behaviour, bool> farmBehaviours = new();
        readonly Dictionary<ControllerInputActionManager, bool> smoothMotionModes = new();
        readonly Dictionary<GameObject, bool> menuPresentation = new();
        XROrigin origin;
        GameClock clock;
        SkyController sky;
        StarField stars;
        Scene main, menuScene;
        Vector3 mainPosition;
        Quaternion mainRotation;
        float sandboxHour, sandboxFlowSpeed;
        AsyncOperation farmLoad;
        NpcDirector director;
        Exception farmLoadError;
        FarmRunMode loadingMode;
        bool busy, rollingBack;

        FarmRunMode runMode;
        /// <summary>P1: the Menu music (StoryBgmController.menuClip) follows Mode == Menu.</summary>
        public FarmRunMode Mode
        {
            get => runMode;
            private set { runMode = value; StoryBgmController.MenuMode = value == FarmRunMode.Menu; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void GuardInitialBootstrap()
        {
            SceneManager.sceneLoaded -= SuppressInitialBootstrap;
            SceneManager.sceneLoaded += SuppressInitialBootstrap;
        }

        static void SuppressInitialBootstrap(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneBootstrap.MainScene) return;
            var bootstrap = FindInScene<SceneBootstrap>(scene);
            if (bootstrap != null) bootstrap.enabled = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartMain()
        {
            SceneManager.sceneLoaded -= SuppressInitialBootstrap;
            var main = SceneManager.GetSceneByName(SceneBootstrap.MainScene);
            if (!main.isLoaded) return;
            var menu = SceneManager.GetSceneByPath(MenuPath);
            var intent = FarmRunMode.Menu;
#if UNITY_EDITOR
            var sceneIntent = menu.isLoaded ? FarmRunMode.Menu : FarmRunMode.SandboxGameplay;
            intent = (FarmRunMode)UnityEditor.SessionState.GetInt(PlayIntentKey, (int)sceneIntent);
#endif
            // Initial scene callbacks run before MonoBehaviour.Start. Suppress the shared one-shot Start
            // before booting Menu, even when the Menu scene itself needs to load or fails validation.
            var flow = FindOrCreate(main);
            if (flow == null) return;
            flow.Mode = intent;
            if (intent == FarmRunMode.SandboxGameplay)
            {
                SceneManager.SetActiveScene(main);
                flow.StartCoroutine(flow.BootSandbox());
                return;
            }

            flow.SetFarmSystems(false);
            if (SceneManager.GetSceneByPath(FinalePath).isLoaded ||
                Array.Exists(SceneBootstrap.Scenes, name => SceneManager.GetSceneByName(name).isLoaded))
            {
                Debug.LogError("[Menu] Open Menu Scenes before playing Menu. The current setup already contains farm scenes.");
                return;
            }
            flow.StartCoroutine(flow.BootMenu(menu));
        }

        static MenuSceneFlow FindOrCreate(Scene main)
        {
            var bootstrap = FindInScene<SceneBootstrap>(main);
            if (bootstrap != null) bootstrap.enabled = false;
            var origin = FindInScene<XROrigin>(main);
            if (bootstrap == null || origin == null || origin.Camera == null)
            {
                Debug.LogError("[Menu] Main must provide SceneBootstrap and its XR Origin camera.");
                return null;
            }
            if (bootstrap.TryGetComponent<MenuSceneFlow>(out var existing)) return existing;

            var flow = bootstrap.gameObject.AddComponent<MenuSceneFlow>();
            flow.main = main;
            flow.gameObject.AddComponent<ReturnMenuPanel>().Bind(flow);
            flow.origin = origin;
            flow.clock = FindInScene<GameClock>(main);
            if (flow.clock != null)
            {
                flow.sandboxHour = flow.clock.hour;
                flow.sandboxFlowSpeed = flow.clock.gameMinutesPerSecond;
            }
            flow.mainPosition = origin.Origin.transform.position;
            flow.mainRotation = origin.Origin.transform.rotation;
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
                flow.farmBehaviours.Add(provider, provider.enabled);
            foreach (var input in origin.GetComponentsInChildren<ControllerInputActionManager>(true))
                flow.smoothMotionModes.Add(input, input.smoothMotionEnabled);

            flow.sky = FindInScene<SkyController>(main);
            if (flow.sky != null) flow.farmBehaviours.Add(flow.sky, flow.sky.enabled);
            flow.stars = FindInScene<StarField>(main);
            var timeRules = FindInScene<TimeRules>(main);
            if (timeRules != null) flow.farmBehaviours.Add(timeRules, timeRules.enabled);
            if (flow.clock != null)
                flow.farmBehaviours.TryAdd(flow.clock, flow.clock.enabled);
            return flow;
        }

        IEnumerator BootMenu(Scene scene)
        {
            busy = true;
            try
            {
#if UNITY_EDITOR
                if (!scene.isLoaded)
                {
                    // The Editor can still be restoring the additive scene setup at the startup callback.
                    yield return null;
                    scene = SceneManager.GetSceneByPath(MenuPath);
                }
#endif
                if (!scene.isLoaded)
                {
                    if (!CanLoad(MenuPath))
                    {
                        Debug.LogError("[Menu] Enable Shicheng_Menu in the active Build Profile to start the game.");
                        yield break;
                    }
                    yield return LoadAdditive(MenuPath);
                    scene = SceneManager.GetSceneByPath(MenuPath);
                }

                ActivateMenu(scene);
            }
            finally
            {
                busy = false;
            }
        }

        bool ActivateMenu(Scene scene)
        {
            var menu = FindInScene<MenuController>(scene);
            if (menu == null || !SceneManager.SetActiveScene(scene))
            {
                Debug.LogError("[Menu] Could not activate Shicheng_Menu with its MenuController.");
                return false;
            }
            menuScene = scene;

            // Align Main's rig with the authored menu layout.
            origin.Origin.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Physics.SyncTransforms();
            menu.BindSceneFlow(this);
            ApplyMenuProgress(menu);
            if (menu.TryGetComponent<MenuRig>(out var rig)) rig.BindMain(origin, sky, stars);
            MenuMoveBounds.GetOrAdd(menu, this, origin);
            RouteMainMusic(menu.Config);
            return true;
        }

        void RouteMainMusic(MenuConfig config)
        {
            if (config.houseMixer == null) return;
            var groups = config.houseMixer.FindMatchingGroups("Music");
            if (groups.Length == 0) return;
            foreach (var root in main.GetRootGameObjects())
                foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
                    if (source.name == "BGM_Player" && source.outputAudioMixerGroup == null)
                        source.outputAudioMixerGroup = groups[0];
        }

        void SetFarmSystems(bool enabled, bool allowLocomotion = true, bool allowTimeRules = true)
        {
            if (!enabled && clock != null)
            {
                clock.StopAllCoroutines();
                clock.StopFlow();
            }
            foreach (var item in farmBehaviours)
                if (item.Key != null && item.Key is not LocomotionProvider)
                    item.Key.enabled = enabled && item.Value && (allowTimeRules || item.Key is not TimeRules);
            SetPlayerLocomotion(enabled && allowLocomotion);
        }

        bool playerLocomotionLocked;

        void SetPlayerLocomotion(bool allowed)
        {
            // XRI's action manager switches the move/teleport bindings. Leave tracking, rays and grabs alone.
            foreach (var item in smoothMotionModes)
                if (item.Key != null) item.Key.smoothMotionEnabled = !allowed || item.Value;
            foreach (var item in farmBehaviours)
                if (item.Key is LocomotionProvider provider && provider != null)
                    provider.enabled = allowed && item.Value;
            playerLocomotionLocked = !allowed;
        }

        string FarmLoadBlocker(bool includeFinale = true)
        {
            foreach (var name in SceneBootstrap.Scenes)
                if (!SceneManager.GetSceneByName(name).isLoaded && !Application.CanStreamedLevelBeLoaded(name))
                    return $"Add the enabled farm scene '{name}' to the active Build Profile.";
            if (includeFinale && !SceneManager.GetSceneByPath(FinalePath).isLoaded && !CanLoad(FinalePath))
                return "Enable Shicheng_Finale in the active Build Profile.";
            return null;
        }

        internal string FarmEntryBlocker(bool farmLife = false) => busy || Mode != FarmRunMode.Menu
            ? "A scene change is still in progress."
            : farmLife && !FarmLifeAvailable ? "Farm Life is locked." : FarmLoadBlocker(!farmLife);

        IEnumerator BootSandbox()
        {
            busy = true;
            try
            {
                SetFarmSystems(true, allowTimeRules: false);
                StartSandboxClock();
                StageFarmLoad(FarmRunMode.SandboxGameplay);
                // Let the Editor finish restoring any scenes already open for Play.
                yield return null;
                yield return LoadFarm();
                if (farmLoadError != null) Debug.LogException(farmLoadError, this);
            }
            finally
            {
                SceneManager.sceneLoaded -= StageFarmScene;
                busy = false;
            }
        }

        internal IEnumerator PrepareFarm(MenuController menu, VrEyeTransition eye, bool preview, bool farmLife = false)
        {
            busy = true;
            bool ready = false;
            try
            {
                HideMenuPresentation(menu);
                SceneManager.SetActiveScene(main);
                SetFarmSystems(true, allowLocomotion: false, allowTimeRules: false);
                if (preview || farmLife) StartSandboxClock();
                else if (clock != null) clock.JumpTo(MenuFarmSpawn.Day1StartHour, 0f);

                StageFarmLoad(farmLife ? FarmRunMode.FarmLife : preview ? FarmRunMode.SandboxGameplay : FarmRunMode.StoryGameplay);
                yield return LoadFarm();
                if (farmLoadError != null) throw farmLoadError;

                if (!eye.CoverCurrentCamera()) throw new InvalidOperationException("Could not cover the Main XR camera.");

                if (preview)
                {
                    origin.Origin.transform.SetPositionAndRotation(mainPosition, mainRotation);
                    Physics.SyncTransforms();
                }
                else if (farmLife)
                {
                    var issues = new List<string>();
                    var marker = EndingPoint(MenuFarmSpawn.WakeSpawnId, "PlayerSpawns", issues);
                    if (marker == null)
                    {
                        // Compatibility for one version: scenes saved before the WakeSpawn merge.
                        foreach (var legacyId in new[] { MenuFarmSpawn.LegacyFarmLifeSpawnId, MenuFarmSpawn.LegacyDay1SpawnId })
                        {
                            marker = EndingPoint(legacyId, "PlayerSpawns", new List<string>());
                            if (marker == null) continue;
                            Debug.LogWarning($"[Menu] Farm Life uses legacy {legacyId} because {MenuFarmSpawn.WakeSpawnId} is missing. Run FarmSide > Tools > Build > NPC > Setup Story Points to migrate it, then save Shicheng_NPC.", marker);
                            break;
                        }
                    }
                    if (marker == null) throw new InvalidOperationException(string.Join(" ", issues));
                    if (Vector3.ProjectOnPlane(marker.forward, Vector3.up).sqrMagnitude < 0.0001f ||
                        !FinalePlayer.TeleportTo(marker.position, marker.forward))
                        throw new InvalidOperationException($"Could not place Main's XR Origin at {marker.name}.");
                }
                else
                {
                    yield return null;
                    if (director == null || director.Core == null)
                        throw new InvalidOperationException("Shicheng_NPC did not initialize its NPC director.");
                    bool continued = false;
                    if (StoryGameplay.ContinueRequested)
                    {
                        while (!director.actor.IsReady) yield return null;
                        continued = director.TryBeginContinue(() => MenuFarmSpawn.TeleportToDay1Spawn(menu.Config.day1SpawnPath));
                    }
                    if (!continued)
                    {
                        AffectionMemory.Run.Clear();
                        FarmSide.Story.Identity.SunshineRegistry.Reset();
                        director.ResetNewRunStats();
                        var marker = MenuFarmSpawn.TeleportToDay1Spawn(menu.Config.day1SpawnPath);
                        if (director.Day1Intro == null)
                        {
                            if (!warnedAboutDay1Intro) Debug.LogWarning("[Story] Formal Day 1 has no intro_wake yet. The player is at the Day 1 spawn. Skipping the opening.", director);
                            warnedAboutDay1Intro = true;
                        }
                        else
                        {
                            MenuFarmSpawn.ValidateDay1Story(marker, director);
                            while (!director.actor.IsReady) yield return null;
                            if (!director.BeginDay1()) throw new InvalidOperationException("The Day 1 director could not start intro_wake.");
                        }
                    }
                    SetFarmSystems(true, allowLocomotion: false);
                }

                Ending = EndingStage.None;
                CompletedEnding = null;
                Mode = loadingMode;
                ready = true;
            }
            finally
            {
                SceneManager.sceneLoaded -= StageFarmScene;
                if (!ready) RestoreMenu();
            }
        }

        bool warnedAboutDay1Intro;

        void StartSandboxClock()
        {
            if (clock == null) return;
            clock.JumpTo(sandboxHour, 0f);
            clock.StartFlow(sandboxFlowSpeed);
        }

        void StageFarmLoad(FarmRunMode mode)
        {
            loadingMode = mode;
            farmLoadError = null;
            SceneManager.sceneLoaded += StageFarmScene;
            StageFarmScene(SceneManager.GetSceneByName(MenuFarmSpawn.NpcScene), LoadSceneMode.Additive);
            StageFarmScene(SceneManager.GetSceneByPath(FinalePath), LoadSceneMode.Additive);
        }

        void StageFarmScene(Scene scene, LoadSceneMode mode)
        {
            if (!scene.isLoaded) return;
            if (scene.path == FinalePath && loadingMode == FarmRunMode.StoryGameplay)
            {
                var devBootstrap = FindInScene<FinaleDevBootstrap>(scene);
                if (devBootstrap != null) devBootstrap.enabled = false;
            }
            if (scene.name != MenuFarmSpawn.NpcScene) return;
            try
            {
                bool sandbox = loadingMode != FarmRunMode.StoryGameplay;
                bool debugLite = loadingMode == FarmRunMode.SandboxGameplay;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (loadingMode == FarmRunMode.FarmLife)
                        foreach (var loader in root.GetComponentsInChildren<FinaleSceneLoader>(true)) loader.enabled = false;
                    foreach (var runner in root.GetComponentsInChildren<StoryRunner>(true)) runner.enabled = false;
                    foreach (var candidate in root.GetComponentsInChildren<NpcDirector>(true))
                    {
                        candidate.ConfigureFarmSession(sandbox, debugLite);
                        if (director == null) director = candidate;
                        else if (director != candidate)
                            farmLoadError ??= new InvalidOperationException("Shicheng_NPC must contain only one NpcDirector.");
                    }
                }

                if (director == null)
                {
                    var motor = FindInScene<NPCMotor>(scene);
                    if (motor == null) throw new InvalidOperationException("Shicheng_NPC must contain its farm NPC.");
                    director = FarmNpcContent.Bind(motor, !sandbox);
                    director.ConfigureFarmSession(sandbox, debugLite);
                }
            }
            catch (Exception error)
            {
                farmLoadError = error;
            }
        }

        IEnumerator LoadFarm()
        {
            bool includeFinale = loadingMode != FarmRunMode.FarmLife;
            var blocker = FarmLoadBlocker(includeFinale);
            if (blocker != null) farmLoadError ??= new InvalidOperationException(blocker);
            if (farmLoadError != null) yield break;

            foreach (var name in SceneBootstrap.Scenes)
            {
                if (SceneManager.GetSceneByName(name).isLoaded) continue;
                yield return LoadFarmScene(name);
                if (farmLoadError != null) yield break;
            }
            if (includeFinale && !SceneManager.GetSceneByPath(FinalePath).isLoaded) yield return LoadFarmScene(FinalePath);
            if (farmLoadError == null && loadingMode == FarmRunMode.SandboxGameplay)
                FindInScene<FinaleDevBootstrap>(SceneManager.GetSceneByPath(FinalePath))?.PrepareSandboxAccess();
        }

        IEnumerator LoadFarmScene(string id)
        {
            bool finale = id == FinalePath;
            try
            {
                farmLoad = finale ? LoadAdditive(id) : SceneManager.LoadSceneAsync(id, LoadSceneMode.Additive);
                if (farmLoad == null) throw new InvalidOperationException($"Could not start loading '{id}'.");
            }
            catch (Exception error)
            {
                farmLoadError = error;
            }

            if (farmLoad == null) yield break;
            yield return farmLoad;
            farmLoad = null;
            var scene = finale ? SceneManager.GetSceneByPath(id) : SceneManager.GetSceneByName(id);
            if (!scene.isLoaded) farmLoadError ??= new InvalidOperationException($"Farm scene '{id}' did not load.");
        }

        internal void FinishFarmEntry(bool success)
        {
            if (success)
            {
                SetFarmSystems(true, allowTimeRules: Mode == FarmRunMode.StoryGameplay);
                StartCoroutine(UnloadMenu());
            }
            else if (!rollingBack && menuPresentation.Count != 0) RestoreMenu();
        }

        IEnumerator UnloadMenu()
        {
            // The existing fader lives in the generated root and must survive through FadeIn.
            try
            {
                if (menuScene.isLoaded) yield return SceneManager.UnloadSceneAsync(menuScene);
            }
            finally
            {
                menuPresentation.Clear();
                busy = false;
            }
        }

        void ShowMenuPresentation()
        {
            foreach (var item in menuPresentation)
                if (item.Key != null) item.Key.SetActive(item.Value);
            menuPresentation.Clear();
        }

        void HideMenuPresentation(MenuController menu)
        {
            foreach (var root in menuScene.GetRootGameObjects())
            {
                if (root != menu.gameObject) HideMenuObject(root);
                else
                    foreach (Transform child in root.transform) HideMenuObject(child.gameObject);
            }
        }

        void HideMenuObject(GameObject item)
        {
            menuPresentation.Add(item, item.activeSelf);
            item.SetActive(false);
        }

        void RestoreMenu()
        {
            if (this == null || !isActiveAndEnabled || !main.isLoaded || !menuScene.isLoaded) return;
            rollingBack = true;
            Mode = FarmRunMode.Menu;
            SceneManager.sceneLoaded += HideLateFarmScene;
            director?.Core?.AbortAll();
            foreach (var name in SceneBootstrap.Scenes)
                HideRoots(SceneManager.GetSceneByName(name));
            HideRoots(SceneManager.GetSceneByPath(FinalePath));
            SetFarmSystems(false);
            ShowMenuPresentation();
            ActivateMenu(menuScene);
            StartCoroutine(FinishRollback());
        }

        void HideLateFarmScene(Scene scene, LoadSceneMode mode)
        {
            if (scene.path == FinalePath || Array.IndexOf(SceneBootstrap.Scenes, scene.name) >= 0) HideRoots(scene);
        }

        static void HideRoots(Scene scene)
        {
            if (!scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects()) root.SetActive(false);
        }

        IEnumerator FinishRollback()
        {
            // Unity cannot cancel the scene activation already queued before a fade timed out.
            if (farmLoad != null && !farmLoad.isDone) yield return farmLoad;
            yield return UnloadFarm();
            SceneManager.sceneLoaded -= HideLateFarmScene;
            director = null;
            farmLoad = null;
            rollingBack = busy = false;
        }

        /// <summary>
        /// Return from Gameplay while the caller covers Main's camera. Run this on a host
        /// that survives the farm unload and apply the desired menu presentation in onReady.
        /// </summary>
        public static IEnumerator ReturnToMenu(Action<MenuController> onReady = null) => ReturnToMenu(onReady, null);

        static IEnumerator ReturnToMenu(Action<MenuController> onReady, ScreenFader cover)
        {
            var main = SceneManager.GetSceneByName(SceneBootstrap.MainScene);
            if (!main.isLoaded || !CanLoad(MenuPath))
                throw new InvalidOperationException("A loaded Main and an available Menu scene are required.");

            var flow = FindOrCreate(main);
            if (flow == null || flow.busy || (flow.Ending != EndingStage.None && flow.Ending != EndingStage.FreeRoam))
                throw new InvalidOperationException("Main is unavailable or is already changing modes.");

            if (SceneManager.GetSceneByPath(MenuPath).isLoaded)
            {
                if (flow.Mode != FarmRunMode.PostEndingFreeRoam || flow.CompletedEnding != CreditsMode.EndingA)
                    throw new InvalidOperationException("Menu is already loaded.");
                var courtyardMenu = FindInScene<MenuController>(flow.menuScene);
                if (courtyardMenu == null) throw new InvalidOperationException("The courtyard MenuController is unavailable.");
                flow.SetFarmSystems(false);
                if (flow.courtyardBounds != null) flow.courtyardBounds.SetActive(false);
                // MenuLocalSky lives on Environment, below Menu_root.
                var localSky = courtyardMenu.GetComponentInChildren<MenuLocalSky>(true);
                if (localSky != null) localSky.enabled = true;
                flow.Mode = FarmRunMode.Menu;
                flow.ApplyMenuProgress(courtyardMenu);
                courtyardMenu.RestoreHome();
                onReady?.Invoke(courtyardMenu);
                yield break;
            }

            flow.StartCoroutine(flow.EnterMenu(cover, false));
            while (flow.busy) yield return null;
            var scene = SceneManager.GetActiveScene();
            var menu = scene.path == MenuPath ? FindInScene<MenuController>(scene) : null;
            if (menu == null) throw new InvalidOperationException("Shicheng_Menu did not become active.");
            onReady?.Invoke(menu);
        }

        internal bool CanOpenReturnPanel
        {
            get
            {
                if (busy || panelReturning || Mode == FarmRunMode.Menu ||
                    (Ending != EndingStage.None && Ending != EndingStage.FreeRoam)) return false;
                if (director != null && director.TryGetComponent<SleepController>(out var sleep) && sleep.IsSleeping) return false;
                foreach (var finale in FindObjectsByType<FinaleController>(FindObjectsSortMode.None))
                    if (finale.State is FinaleController.FinaleState.Running or FinaleController.FinaleState.Resetting) return false;
                return true;
            }
        }

        internal bool CanUseWristSave => Mode == FarmRunMode.StoryGameplay && CanOpenReturnPanel;

        bool panelReturning;
        internal void BeginPanelReturn()
        {
            if (CanOpenReturnPanel) StartCoroutine(ReturnWithCover());
        }

        IEnumerator ReturnWithCover()
        {
            panelReturning = true;
            var departingDirector = director;
            if (departingDirector != null) departingDirector.ReturningToMenu = true;
            var cover = gameObject.AddComponent<ScreenFader>();
            SetPlayerLocomotion(false);
            MenuController destination = null;
            try
            {
                yield return cover.FadeOut(Color.black, 0.35f);
                yield return ReturnToMenu(menu => destination = menu, cover);
                var fader = destination != null ? destination.GetComponent<ScreenFader>() : null;
                if (fader != null) yield return fader.FadeIn(0.45f);
                else yield return cover.FadeIn(0.45f);
            }
            finally
            {
                if (departingDirector != null) departingDirector.ReturningToMenu = false;
                Destroy(cover);
                panelReturning = false;
                if (Mode != FarmRunMode.Menu) SetPlayerLocomotion(true);
            }
        }

        IEnumerator EnterMenu(ScreenFader endingCover) => EnterMenu(endingCover, endingCover != null);

        IEnumerator EnterMenu(ScreenFader endingCover, bool endingReturn)
        {
            // Main owns the scene operations so unloading the caller cannot strand a partial return.
            busy = true;
            SceneManager.sceneLoaded += StageMenuForReturn;
            try
            {
                yield return LoadAdditive(MenuPath);
                var scene = SceneManager.GetSceneByPath(MenuPath);
                var destination = FindInScene<MenuController>(scene);
                if (destination == null || (endingCover != null && !destination.TryGetComponent<ScreenFader>(out _)))
                {
                    if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
                    yield break;
                }

                if (endingCover != null) destination.GetComponent<ScreenFader>().TakeCover(endingCover);
                SceneManager.SetActiveScene(main);
                director?.Core?.AbortAll();
                HideRoots(SceneManager.GetSceneByPath(FinalePath));
                foreach (var name in SceneBootstrap.Scenes) HideRoots(SceneManager.GetSceneByName(name));
                SetFarmSystems(false);
                // P2: the farm unload resets the music to "the music of now": make that the Menu song (the right one for the state) already,
                // so the game's default music never flashes in between. After an Ending A the Revealed song is the very clip of the ending cue.
                if (endingReturn) endingAArrival = true;
                ApplyMenuMusic(destination.Config);
                StoryBgmController.MenuMode = true;
                yield return UnloadFarm();
                director = null;
                if (ActivateMenu(scene))
                {
                    Mode = FarmRunMode.Menu;
                    ShowMenuPresentation();
                    if (endingReturn) destination.PrepareEndingArrival();
                    else if (endingCover != null)
                        destination.GetComponent<ScreenFader>().FadeOut(Color.black, 0f).MoveNext();
                }
                else StoryBgmController.MenuMode = Mode == FarmRunMode.Menu;
            }
            finally
            {
                menuPresentation.Clear();
                SceneManager.sceneLoaded -= StageMenuForReturn;
                busy = false;
            }
        }

        void StageMenuForReturn(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != MenuPath) return;
            foreach (var root in scene.GetRootGameObjects()) HideMenuObject(root);
        }

        static IEnumerator UnloadFarm()
        {
            var finale = SceneManager.GetSceneByPath(FinalePath);
            if (finale.isLoaded) yield return SceneManager.UnloadSceneAsync(finale);
            foreach (var name in SceneBootstrap.Scenes)
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        static bool CanLoad(string path)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path) != null;
#else
            return Application.CanStreamedLevelBeLoaded(path);
#endif
        }

        static AsyncOperation LoadAdditive(string path)
        {
#if UNITY_EDITOR
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                path, new LoadSceneParameters(LoadSceneMode.Additive));
#else
            return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
#endif
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            if (!scene.isLoaded) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var item = root.GetComponentInChildren<T>(true);
                if (item != null) return item;
            }
            return null;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= StageFarmScene;
            SceneManager.sceneLoaded -= HideLateFarmScene;
            SceneManager.sceneLoaded -= StageMenuForReturn;
        }
    }
}
