using System;
using System.Collections;
using System.Collections.Generic;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using TMPro;
using UnityEngine;

namespace FarmSide.Menu
{
    public sealed class MenuController : MonoBehaviour
    {
        public enum Page { Home, Settings, Credits, Hidden }

        [SerializeField] MenuConfig config;
        [SerializeField] GameObject home, settings, credits;
        [SerializeField] TMP_Text title, subtitle, projectLabel, startStatus;
        [SerializeField] MenuButton startButton;
        [SerializeField] MenuKuriPresenter kuri;
        [SerializeField] CreditsPlayer creditsPlayer;
        [SerializeField] MenuButton creditsPause, creditsBack;
        [Tooltip("Authored Farm Life button (M7 carrot crate). Empty keeps the legacy clone of Start.")]
        [SerializeField] MenuButton farmLifeSign;
        [Tooltip("M7 farm stand. Handles the crate row when Farm Life appears.")]
        [SerializeField] MenuStandAdapter stand;
        [Tooltip("M7 set dressing that changes with the title mode (erased title, second teacup, doodles).")]
        [SerializeField] MenuRevealedProps revealedProps;

        MenuButton[] buttons;
        MenuButton farmLifeButton, continueButton;
        Vector3 startPosition, startScale;

        internal void SetProgress(bool revealed, bool farmLife)
        {
            SetTitleMode(revealed ? MenuTitleMode.Revealed : MenuTitleMode.Initial);
            RefreshContinue();
            if (farmLifeButton == null) return;
            if (stand != null && farmLifeButton == farmLifeSign)
            {
                farmLifeButton.gameObject.SetActive(farmLife);
                stand.SetFarmLifeSlot(farmLife);
                return;
            }
            startButton.transform.localScale = farmLife ? new Vector3(startScale.x * 0.72f, startScale.y, startScale.z) : startScale;
            startButton.transform.localPosition = farmLife ? startPosition + Vector3.left * config.buttonSize.x * 0.38f : startPosition;
            farmLifeButton.transform.localScale = startButton.transform.localScale;
            farmLifeButton.transform.localPosition = startPosition + Vector3.right * config.buttonSize.x * 0.38f;
            farmLifeButton.gameObject.SetActive(farmLife);
        }

        internal Transform KuriTransform => kuri.transform;
        internal Animator KuriAnimator => kuri.GetComponentInChildren<Animator>();
        internal string KuriExpression => kuri.Reaction.ToString();

        internal void RestoreHome()
        {
            ResetEntryFlags();
            ShowPage(Page.Home);
        }

        // S6: each entry to the menu starts with a clean set of one-shot reactions (M05 Settings, M06-M08 Credits, M09-M13 Quit).
        bool settingsHinted, creditsHinted, quitHinted, farewelling;

        void ResetEntryFlags() => settingsHinted = creditsHinted = quitHinted = false;

        /// <summary>
        /// B03: the Ending A credits are over (natural end or skip; both end in CreditsPlayer.Finish). The revealed Home is shown in full:
        /// Home page on (ShowPage handles Credits / Hidden -> Home and the same-page case), buttons interactive, no stale hover or click.
        /// </summary>
        internal void RestoreHomeAfterEnding()
        {
            pendingButton = null;
            automaticCredits = false;
            if (CurrentPage == Page.Home)
            {
                // ShowPage returns early for the same page: make sure the other pages are off and Home is on
                settings.SetActive(false);
                credits.SetActive(false);
                home.SetActive(true);
            }
            else ShowPage(Page.Home);
            hovered.Clear();
            SetHomeInput(!kuri.IsEndingWelcomePlaying && !transitioning);
            RefreshCreditsControls();
            ApplyHover();
        }

        /// <summary>K-B: the player may walk around (MenuMoveBounds) on Home / Settings, outside any transition or welcome.</summary>
        internal bool AllowsRoaming => isActiveAndEnabled && !transitioning && !endingArrival && !kuri.IsEndingWelcomePlaying &&
            (CurrentPage == Page.Home || CurrentPage == Page.Settings);
        readonly List<MenuButton> hovered = new(4);
        MenuButton pendingButton;
        float executeAt, nextClickAt;
        bool automaticCredits;
        bool transitioning;
        VrEyeTransition eyeTransition;
        Func<VrEyeTransition, IEnumerator> prepareFarm;
        MenuSceneFlow sceneFlow;

        public event Action StartRequested;
        public event Action<CreditsMode> CreditsFinished;
        public event Action EndingAWelcomeFinished;
        public event Action FarmEntryCompleted;
        /// <summary>Raised after SetTitleMode has applied texts and props.</summary>
        public event Action<MenuTitleMode> TitleModeChanged;
        public Page CurrentPage { get; private set; }
        public MenuTitleMode TitleMode { get; private set; }
        internal MenuConfig Config => config;

        /// <summary>Reset Progress is offered only on the Settings page of a quiet menu (no credits, ending, welcome or transition).</summary>
        internal bool CanResetProgress => sceneFlow != null && isActiveAndEnabled && CurrentPage == Page.Settings && !automaticCredits &&
            !transitioning && !endingArrival && !farewelling && !kuri.IsEndingWelcomePlaying && sceneFlow.CanResetProgress;

        internal bool TryResetProgress(out ProgressReset.Receipt receipt)
        {
            receipt = default;
            if (!CanResetProgress) return false;
            receipt = sceneFlow.ResetProgress(this);
            return receipt.Ok;
        }

        internal void ClearFarmLifeHint()
        {
            farmLifeHintPending = false;
            farmLifeHintSpoken = null;
        }

        internal void CloseSettings()
        {
            if (CurrentPage == Page.Settings && !transitioning) ShowPage(Page.Home);
        }

        public void Configure(MenuConfig menuConfig, GameObject homePage, GameObject settingsPage,
            GameObject creditsPage, TMP_Text heading, TMP_Text subheading, TMP_Text project, TMP_Text farmStatus,
            MenuButton start, MenuKuriPresenter presenter, CreditsPlayer player, MenuButton pause, MenuButton back)
        {
            config = menuConfig;
            home = homePage;
            settings = settingsPage;
            credits = creditsPage;
            title = heading;
            subtitle = subheading;
            projectLabel = project;
            startStatus = farmStatus;
            startButton = start;
            kuri = presenter;
            creditsPlayer = player;
            creditsPause = pause;
            creditsBack = back;
            SetTitleMode(config.defaultTitleMode);
        }

        void Awake()
        {
            startPosition = startButton.transform.localPosition;
            startScale = startButton.transform.localScale;
            if (farmLifeSign != null)
                farmLifeButton = farmLifeSign;
            else
            {
                farmLifeButton = Instantiate(startButton, startButton.transform.parent);
                farmLifeButton.gameObject.name = "Farm Life Button";
                farmLifeButton.SetCommand(MenuButton.Command.FarmLife, "Farm Life");
            }
            farmLifeButton.gameObject.SetActive(false);
            var template = farmLifeSign != null ? farmLifeSign : startButton;
            continueButton = Instantiate(template, template.transform.parent);
            continueButton.gameObject.name = "Continue Plank";
            continueButton.SetCommand(MenuButton.Command.Continue, "Continue");
            var plank = continueButton.transform;
            plank.localPosition += plank.localRotation * Vector3.up * (farmLifeSign != null ? 0.15f : config.buttonSize.y * 4f + 0.24f);
            RefreshContinue();
            buttons = GetComponentsInChildren<MenuButton>(true);
            eyeTransition = GetComponent<VrEyeTransition>();
            SetTitleMode(config.defaultTitleMode);
        }

        void RefreshContinue()
        {
            if (continueButton == null) return;
            var summary = ProgressService.TryReadSummary();
            continueButton.gameObject.SetActive(MenuProgressRules.ShowContinue(summary.valid));
            if (summary.valid) continueButton.SetCheckpointLabel(summary.checkpointLabel);
        }

        internal void RestoreInitialAfterReset()
        {
            RestoreHome();
            kuri.ReplayInitialWelcome();
        }

        void OnEnable()
        {
            ResetEntryFlags();
            farewelling = false;
            foreach (var button in buttons)
            {
                button.Selected += QueueClick;
                button.HoverChanged += UpdateHover;
                if (button.IsHovered) UpdateHover(button);
            }
            kuri.EndingAWelcomeFinished += NotifyEndingWelcomeFinished;
            SetHomeInput(!kuri.IsEndingWelcomePlaying && !transitioning);
            RefreshCreditsControls();
        }

        void OnDisable()
        {
            farewelling = false;
            foreach (var button in buttons)
            {
                button.Selected -= QueueClick;
                button.HoverChanged -= UpdateHover;
            }
            pendingButton = null;
            automaticCredits = false;
            farmLifeHintPending = false;
            farmLifeHintSpoken = null;
            if (creditsPlayer != null) creditsPlayer.StopCredits();
            kuri.EndingAWelcomeFinished -= NotifyEndingWelcomeFinished;
            SetHomeInput(true);
            hovered.Clear();
            ApplyHover();
        }

        public void SetTitleMode(MenuTitleMode mode)
        {
            TitleMode = mode;
            bool revealed = mode == MenuTitleMode.Revealed;
            title.text = revealed ? config.revealedTitle : config.initialTitle;
            subtitle.text = revealed ? config.revealedSubtitle : config.initialSubtitle;
            projectLabel.gameObject.SetActive(!revealed);
            projectLabel.text = config.initialProjectLabel;
            startButton.SetLabel(revealed ? "Restart" : "Start");
            if (revealedProps != null) revealedProps.Apply(mode);
            TitleModeChanged?.Invoke(mode);
            if (Application.isPlaying)
            {
                kuri.SetTitleMode(mode);
                ApplyHover();
            }
        }

        void UpdateHover(MenuButton button)
        {
            if (CurrentPage != Page.Home || kuri.IsEndingWelcomePlaying || transitioning) return;
            hovered.Remove(button);
            if (button.IsHovered) hovered.Add(button);
            ApplyHover();
            if (button.IsHovered && button.ButtonCommand == MenuButton.Command.Quit) PlayQuitHint();
        }

        /// <summary>M09-M11 (or M12-M13 after clearing): the first touch of Quit per entry. Quit still works at any moment.</summary>
        void PlayQuitHint()
        {
            if (quitHinted || farewelling || automaticCredits || endingArrival) return;
            bool cleared = TitleMode == MenuTitleMode.Revealed;
            if (kuri.PlayScript(cleared ? config.QuitClearedLines : config.QuitFirstLines,
                cleared ? KuriMenuReaction.Calm : KuriMenuReaction.Disappointed, config.idleSmile))
                quitHinted = true;
        }

        void ApplyHover()
        {
            hovered.RemoveAll(button => !button.IsHovered);
            var performances = TitleMode == MenuTitleMode.Revealed ? config.revealed : config.initial;
            var top = hovered.Count == 0 ? null : hovered[^1];
            // S6: the V0.2 lines are click / first-touch driven; hover only changes her face (the Farm Life plank keeps its line)
            bool farmLife = top != null && top.ButtonCommand == MenuButton.Command.FarmLife;
            kuri.SetHover(top == null ? null : performances.For(top.ButtonCommand), config.speakHoverLines || farmLife,
                farmLife ? config.farmLifeHoverDelay : -1f);   // P2: the Farm Life plank answers quickly, once per hover (8 s shared cooldown)
        }

        // ---- P2: the one-time Farm Life announcement (after the first Ending A credits) ----
        Action farmLifeHintSpoken;
        bool farmLifeHintPending;
        float hintGapSince = -1f;

        /// <summary>
        /// The Ending A credits are over and the Revealed Home is back: Kuri announces the new Farm Life plank as soon as she is free
        /// (nothing of hers is playing, Home page, no click pending). <paramref name="started"/> runs once, when the line begins.
        /// </summary>
        internal void RequestFarmLifeHint(Action started)
        {
            farmLifeHintSpoken = started;
            farmLifeHintPending = true;
            hintGapSince = -1f;
        }

        void UpdateFarmLifeHint()
        {
            if (!farmLifeHintPending) return;
            bool plankShown = farmLifeButton != null && farmLifeButton.gameObject.activeInHierarchy;
            bool gap = MenuLogic.IsGap(kuri.IsPerforming, kuri.IsSpeaking || kuri.IsEndingWelcomePlaying, CurrentPage == Page.Home,
                pendingButton != null, transitioning) && !farewelling && !automaticCredits && !endingArrival;
            if (!MenuLogic.ShouldHintFarmLife(TitleMode == MenuTitleMode.Revealed, plankShown, false, true) || !gap) { hintGapSince = -1f; return; }
            if (hintGapSince < 0f) hintGapSince = Time.unscaledTime;
            if (Time.unscaledTime - hintGapSince < Mathf.Max(0.3f, config.welcomeDelay)) return;
            // she turns her eyes and head to the plank (the gaze target), no new animation
            if (!kuri.PlayScript(new[] { config.farmLifeUnlockHint }, KuriMenuReaction.Happy, config.welcomeSmile, false, farmLifeButton.transform)) return;
            farmLifeHintPending = false;
            var spoken = farmLifeHintSpoken;
            farmLifeHintSpoken = null;
            spoken?.Invoke();
        }

        internal bool WelcomePlaying => kuri.IsEndingWelcomePlaying;
        bool endingArrival;
        internal void PrepareEndingArrival()
        {
            endingArrival = true;
            pendingButton = null;
            SetTitleMode(MenuTitleMode.Revealed);
            kuri.DeferArrivalWelcome();
            SetHomeInput(false);
        }

        public void PlayEndingAWelcome()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || automaticCredits || kuri.IsEndingWelcomePlaying || transitioning) return;
            pendingButton = null;
            SetTitleMode(MenuTitleMode.Revealed);
            if (CurrentPage != Page.Home) ShowPage(Page.Home);
            kuri.PlayEndingAWelcome();
            SetHomeInput(!kuri.IsEndingWelcomePlaying);
            hovered.Clear();
            ApplyHover();
        }

        void NotifyEndingWelcomeFinished()
        {
            SetHomeInput(!endingArrival);
            EndingAWelcomeFinished?.Invoke();
        }

        void SetHomeInput(bool enabled)
        {
            foreach (var button in buttons)
                if (button.transform.IsChildOf(home.transform)) button.SetInputEnabled(enabled);
        }

        public bool PlayCredits(CreditsMode mode, Action onComplete = null, bool postEndingHandoff = false)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || creditsPlayer == null ||
                automaticCredits || kuri.IsEndingWelcomePlaying || transitioning) return false;

            pendingButton = null;
            creditsPlayer.StopCredits();
            if (mode == CreditsMode.EndingA && endingArrival)
            {
                endingArrival = false;
                SetHomeInput(true);
            }
            ShowPage(Page.Credits);
            bool started = creditsPlayer.PlayCredits(mode, () =>
            {
                automaticCredits = false;
                RefreshCreditsControls();
                if (mode == CreditsMode.EndingA && !postEndingHandoff) ShowPage(Page.Home);
                try { CreditsFinished?.Invoke(mode); }
                finally { onComplete?.Invoke(); }
            }, TitleMode == MenuTitleMode.Revealed);
            automaticCredits = started && mode != CreditsMode.Manual;
            RefreshCreditsControls();
            return started;
        }

        void RefreshCreditsControls()
        {
            if (creditsPlayer == null) return;
            creditsPause.gameObject.SetActive(creditsPlayer.IsPlaying);
            creditsPause.SetLabel(creditsPlayer.IsPaused ? "Resume" : "Pause");
            creditsBack.gameObject.SetActive(!automaticCredits || creditsPlayer.CanSkip);
            creditsBack.SetLabel(automaticCredits ? "Skip" : "Back");
        }

        bool CanClick(MenuButton button) =>
            !endingArrival && !farewelling && isActiveAndEnabled && button.isActiveAndEnabled && !kuri.IsEndingWelcomePlaying && !transitioning &&
            (!automaticCredits || (CurrentPage == Page.Credits &&
                (button == creditsPause || (button == creditsBack && creditsPlayer.CanSkip))));

        void QueueClick(MenuButton button)
        {
            if (!CanClick(button) || pendingButton != null ||
                Time.unscaledTime < nextClickAt) return;

            float feedback = Mathf.Max(0.05f, config.pressFeedbackSeconds);
            executeAt = Time.unscaledTime + feedback;
            nextClickAt = Time.unscaledTime + Mathf.Max(feedback, config.clickDebounceSeconds);
            pendingButton = button;
            button.ShowPress(feedback);
        }

        void Update()
        {
            UpdateFarmLifeHint();
            if (pendingButton == null || Time.unscaledTime < executeAt) return;
            var button = pendingButton;
            pendingButton = null;
            if (!CanClick(button)) return;

            switch (button.ButtonCommand)
            {
                case MenuButton.Command.Start:
                    StartCoroutine(FarewellThenEnter());
                    break;
                case MenuButton.Command.Continue:
                    RequestFarmEntry(resume: true);
                    break;
                case MenuButton.Command.FarmLife:
                    RequestFarmEntry(farmLife: true);
                    break;
                case MenuButton.Command.Settings:
                    ShowPage(Page.Settings);
                    if (!settingsHinted)
                    {
                        settingsHinted = true;   // M05: the FOV tip, once per entry
                        kuri.PlayScript(new[] { config.settingsHint }, KuriMenuReaction.Curious, config.idleSmile);
                    }
                    break;
                case MenuButton.Command.Credits:
                    // M06 (not cleared) or M07 + M08 (cleared), once per entry; never for the automatic Ending A credits (PlayCredits(EndingA))
                    if (PlayCredits(CreditsMode.Manual) && !creditsHinted)
                    {
                        creditsHinted = true;
                        bool cleared = TitleMode == MenuTitleMode.Revealed;
                        kuri.PlayScript(cleared ? config.CreditsClearedLines : config.CreditsFirstLines,
                            cleared ? KuriMenuReaction.Calm : KuriMenuReaction.Shy, config.idleSmile);
                    }
                    break;
                case MenuButton.Command.ToggleCreditsPause:
                    creditsPlayer.TogglePause();
                    RefreshCreditsControls();
                    break;
                case MenuButton.Command.Back:
                    if (automaticCredits) creditsPlayer.TrySkip();
                    else ShowPage(Page.Home);
                    break;
                case MenuButton.Command.Quit:
#if UNITY_EDITOR
                    Debug.Log("[Menu] Quit requested. Play Mode is still running.", this);
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        public void BindFarmEntry(Func<VrEyeTransition, IEnumerator> prepare) => prepareFarm = prepare;

        /// <summary>
        /// M04: Start / Restart. She waves with the right hand and says the line, then the eyes close and Day 1 begins. Skipped
        /// when the farm cannot be entered anyway (the usual failure message shows at once) or there is no line / voice player.
        /// </summary>
        IEnumerator FarewellThenEnter()
        {
            bool managed = sceneFlow != null && prepareFarm == null;
            bool blocked = managed && sceneFlow.FarmEntryBlocker(false) != null;
            var lines = config.farewell != null && !string.IsNullOrWhiteSpace(config.farewell.text) ? new[] { config.farewell } : null;
            if (!blocked && lines != null && !transitioning && kuri.PlayScript(lines, KuriMenuReaction.Happy, config.congratulationsSmile, wave: true))
            {
                farewelling = true;
                hovered.Clear();
                ApplyHover();
                float timeout = Time.unscaledTime + 8f;   // a line that never finishes must not strand the player on the menu
                while (kuri.IsPerforming && Time.unscaledTime < timeout) yield return null;
                farewelling = false;
            }
            if (!isActiveAndEnabled) yield break;
            RequestFarmEntry();
        }

        internal void BindSceneFlow(MenuSceneFlow flow) => sceneFlow = flow;

        void RequestFarmEntry(bool preview = false, bool farmLife = false, bool resume = false)
        {
            bool managed = sceneFlow != null && prepareFarm == null;
            if (!managed && (prepareFarm == null || farmLife))
            {
                ReportFarmFailure("Farm entry is unavailable.", "This Menu is missing Main's farm entry binding.");
                return;
            }

            var blocker = managed ? sceneFlow.FarmEntryBlocker(farmLife) : null;
            if (blocker != null)
            {
                ReportFarmFailure("Farm entry is unavailable.", blocker);
                return;
            }

            if (!preview && !farmLife)
            {
                if (!managed && !resume) FarmSide.Story.Identity.SunshineRegistry.Reset();
                if (resume) StoryGameplay.BeginFromSave();
                else
                {
                    StoryGameplay.StartNewRun();
                    StartRequested?.Invoke();
                }
            }

            if (!TryEyeTransition(() => managed ? sceneFlow.PrepareFarm(this, eyeTransition, preview, farmLife) : PrepareAndPlace(), success =>
                {
                    if (managed) sceneFlow.FinishFarmEntry(success);
                    if (success) FarmEntryCompleted?.Invoke();
                    else
                    {
                        StoryGameplay.StartNewRun();
                        ReportFarmFailure("Could not enter the farm.", "Farm preparation or placement failed. See the transition error.");
                    }
                }))
            {
                StoryGameplay.StartNewRun();
                ReportFarmFailure("Could not start the transition.", "A camera and an idle, configured VR fader are required.");
            }
        }

        IEnumerator PrepareAndPlace()
        {
            yield return prepareFarm(eyeTransition);
            if (!eyeTransition.CoverCurrentCamera())
                throw new InvalidOperationException("Could not cover the farm camera before Day 1 placement.");
            MenuFarmSpawn.PlaceAtDay1Spawn(config.day1SpawnPath);
        }

        bool TryEyeTransition(Func<IEnumerator> work, Action<bool> completion = null)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || transitioning || CurrentPage != Page.Home ||
                kuri.IsEndingWelcomePlaying || eyeTransition == null) return false;
            if (!eyeTransition.TryPlay(work, success =>
                {
                    transitioning = false;
                    if (isActiveAndEnabled) SetHomeInput(!kuri.IsEndingWelcomePlaying);
                    completion?.Invoke(success);
                })) return false;

            transitioning = true;
            pendingButton = null;
            farmLifeHintPending = false;
            hovered.Clear();
            ApplyHover();
            kuri.StopMenuSpeech();
            // P2: the Menu song fades out together with the eye fade (the game's own music takes over after the load)
            if (StoryBgmController.Instance != null) StoryBgmController.Instance.BeginMenuFadeOut(config.eyeFadeOut);
            SetHomeInput(false);
            if (startStatus != null) startStatus.text = "";
            return true;
        }

        void ReportFarmFailure(string message, string reason)
        {
            if (startStatus != null) startStatus.text = message;
            Debug.LogWarning($"[Menu] {reason}", this);
        }

        void ShowPage(Page page)
        {
            if (page == CurrentPage) return;
            CurrentPage = page;
            hovered.Clear();
            ApplyHover();
            kuri.SetSettingsPage(page == Page.Settings);
            home.SetActive(false);
            settings.SetActive(false);
            credits.SetActive(false);

            switch (page)
            {
                case Page.Home: home.SetActive(true); break;
                case Page.Settings: settings.SetActive(true); break;
                case Page.Credits: credits.SetActive(true); break;
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Preview Farm Handoff (Main Spawn)")]
        void PreviewFarmHandoff()
        {
            if (Application.isPlaying && sceneFlow != null && prepareFarm == null) RequestFarmEntry(true);
        }

        [ContextMenu("Preview Title/Initial")]
        void PreviewInitial() { if (Application.isPlaying) SetTitleMode(MenuTitleMode.Initial); }

        [ContextMenu("Preview Title/Revealed")]
        void PreviewRevealed() { if (Application.isPlaying) SetTitleMode(MenuTitleMode.Revealed); }

        [ContextMenu("Preview Ending A Return")]
        void PreviewEndingA() => PlayEndingAWelcome();

        // Works in Edit Mode too (one Undo step). Switch back to Initial before saving the scene.
        [ContextMenu("Preview Revealed Props/Initial")]
        void PreviewPropsInitial() => PreviewProps(MenuTitleMode.Initial);

        [ContextMenu("Preview Revealed Props/Revealed")]
        void PreviewPropsRevealed() => PreviewProps(MenuTitleMode.Revealed);

        // Revealed here means the full post-Ending-A look: titles, props and the Farm Life plank.
        void PreviewProps(MenuTitleMode mode)
        {
            bool revealed = mode == MenuTitleMode.Revealed;
            if (Application.isPlaying)
            {
                SetProgress(revealed, revealed);
                return;
            }
            var targets = new List<UnityEngine.Object> { title, subtitle, projectLabel, projectLabel.gameObject };
            targets.AddRange(startButton.GetComponentsInChildren<TMP_Text>(true));
            if (revealedProps != null) targets.AddRange(revealedProps.RecordTargets);
            if (farmLifeSign != null) targets.Add(farmLifeSign.gameObject);
            if (stand != null) targets.AddRange(stand.FarmLifeToggled);
            UnityEditor.Undo.RecordObjects(targets.ToArray(), "Preview Revealed Props");
            SetTitleMode(mode);
            if (farmLifeSign != null) farmLifeSign.gameObject.SetActive(revealed);
            if (stand != null) stand.SetFarmLifeSlot(revealed);
        }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [ContextMenu("Preview VR Eye Transition")]
        void PreviewEyeTransition() => TryEyeTransition(PreviewClosed);

        static IEnumerator PreviewClosed()
        {
            double until = Time.realtimeSinceStartupAsDouble + 0.65d;
            while (Time.realtimeSinceStartupAsDouble < until) yield return null;
        }

        void Start()
        {
            if (config.previewEyeOnStart)
            {
                StartCoroutine(PreviewEyesAfterRig());
                return;
            }
            switch (config.creditsPreview)
            {
                case CreditsPreview.InitialManual: PreviewManualCredits(MenuTitleMode.Initial); break;
                case CreditsPreview.RevealedManual: PreviewManualCredits(MenuTitleMode.Revealed); break;
                case CreditsPreview.EndingA: PreviewCredits(CreditsMode.EndingA); break;
                case CreditsPreview.EndingB: PreviewCredits(CreditsMode.EndingB); break;
            }
        }

        IEnumerator PreviewEyesAfterRig()
        {
            yield return null;
            PreviewEyeTransition();
        }

        [ContextMenu("Preview Credits/Initial Manual")]
        void PreviewInitialCredits() => PreviewManualCredits(MenuTitleMode.Initial);

        [ContextMenu("Preview Credits/Revealed Manual")]
        void PreviewRevealedCredits() => PreviewManualCredits(MenuTitleMode.Revealed);

        void PreviewManualCredits(MenuTitleMode mode)
        {
            if (!Application.isPlaying || automaticCredits || kuri.IsEndingWelcomePlaying) return;
            SetTitleMode(mode);
            PreviewCredits(CreditsMode.Manual);
        }

        [ContextMenu("Preview Credits/Ending A Auto")]
        void PreviewEndingACredits() => PreviewCredits(CreditsMode.EndingA);

        [ContextMenu("Preview Credits/Ending B Auto")]
        void PreviewEndingBCredits() => PreviewCredits(CreditsMode.EndingB);

        void PreviewCredits(CreditsMode mode) =>
            PlayCredits(mode, () => Debug.Log($"[Menu] {mode} credits complete.", this));
#endif
    }
}
