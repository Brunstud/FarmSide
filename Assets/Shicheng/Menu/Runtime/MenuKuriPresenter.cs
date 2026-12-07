using System;
using System.Collections;
using DeskSide.Avatar;
using FarmSide.Story.Runtime;
using UniVRM10;
using UnityEngine;

namespace FarmSide.Menu
{
    public sealed class MenuKuriPresenter : MonoBehaviour
    {
        public const string StandingState = "Base Layer.Standing";
        public const string ShiftState = "Base Layer.Weight Shift";
        /// <summary>S6: the right-hand wave (X Bot@Waving). Added to MenuKuriIdle.controller by "Add Wave To Menu Kuri Controller".</summary>
        public const string WaveState = "Base Layer.Wave";
        const float FallbackWaveSeconds = 2.4f;

        [SerializeField] MenuConfig config;
        [SerializeField] Vrm10Instance model;
        [SerializeField] ExpressionController expressions;
        [SerializeField] BlinkController blink;
        [SerializeField] NPCGaze gaze;
        [SerializeField] NpcLinePlayer speech;
        [SerializeField] Animator animator;
        [SerializeField] AnimationClip shiftClip;
        [SerializeField] Transform gazePoint;

        MenuConfig.HoverPerformance pendingHover, activeHover;
        Transform viewer;
        MenuTitleMode mode;
        Coroutine welcome;
        float hoverSince, nextDialogue, nextShift, shiftEnds, waveEnds;
        bool hoverSpeaks = true;
        float hoverDelay = -1f;
        Transform glanceTarget;
        Vector2 aim;
        bool ready, hoverSpoken, endingRequested, showingSettings;

        public KuriMenuReaction Reaction { get; private set; }
        public event Action<KuriMenuReaction> ReactionChanged;
        public event Action EndingAWelcomeFinished;
        public bool IsEndingWelcomePlaying { get; private set; }

        public void Configure(MenuConfig menuConfig, Vrm10Instance vrm, ExpressionController face,
            BlinkController blinkController, NPCGaze gazeController, Transform aimPoint,
            NpcLinePlayer linePlayer, Animator body, AnimationClip shift)
        {
            config = menuConfig;
            model = vrm;
            expressions = face;
            blink = blinkController;
            gaze = gazeController;
            gazePoint = aimPoint;
            speech = linePlayer;
            animator = body;
            shiftClip = shift;
        }

        bool deferWelcome;
        internal void DeferArrivalWelcome() { deferWelcome = true; StopMenuSpeech(); }

        void Start()
        {
            expressions.Bind(model);
            if (blink != null) blink.Bind(model);
            ready = true;
            ApplyHover();
            ScheduleShift();
            if (speech != null && welcome == null && (!deferWelcome || endingRequested))
                welcome = StartCoroutine(WelcomeSequence(endingRequested));
        }

        void OnDisable()
        {
            StopMenuSpeech();
            IsEndingWelcomePlaying = false;
        }

        public void StopMenuSpeech()
        {
            if (welcome != null) StopCoroutine(welcome);
            welcome = null;
            glanceTarget = null;
            if (speech != null)
            {
                speech.Stop();
                if (speech.subtitles != null) speech.subtitles.Clear();
                if (speech.subtitlesAlt != null) speech.subtitlesAlt.Clear();
            }
        }

        public void SetTitleMode(MenuTitleMode titleMode) => mode = titleMode;

        public void SetSettingsPage(bool open)
        {
            if (showingSettings == open) return;
            showingSettings = open;
            if (welcome == null) ApplyHover();
        }

        public void SetLookTarget(Transform target)
        {
            viewer = target;
            if (gaze == null) return;
            if (target != null && gazePoint != null) gazePoint.position = target.position;
            gaze.LookAt(target != null && gazePoint != null ? gazePoint : target);
        }

        /// <summary>True while a voice / subtitle line of hers is running (scripted or hover).</summary>
        public bool IsSpeaking => speech != null && speech.IsPlaying;

        /// <param name="dialogueDelay">Seconds of steady hover before the line (negative = MenuConfig.hoverDialogueDelay).</param>
        public void SetHover(MenuConfig.HoverPerformance performance, bool speak = true, float dialogueDelay = -1f)
        {
            hoverSpeaks = speak;
            hoverDelay = dialogueDelay;
            if (pendingHover == performance) return;
            pendingHover = performance;
            hoverSince = Time.unscaledTime;
            hoverSpoken = false;
            if (performance == null && welcome == null) ApplyHover();
        }

        internal void ReplayInitialWelcome()
        {
            StopMenuSpeech();
            deferWelcome = false;
            endingRequested = false;
            if (isActiveAndEnabled && speech != null) welcome = StartCoroutine(WelcomeSequence(false));
        }

        public void PlayEndingAWelcome()
        {
            if (endingRequested || !isActiveAndEnabled || speech == null) return;
            endingRequested = true;
            IsEndingWelcomePlaying = true;
            if (!ready) return;
            StopMenuSpeech();
            welcome = StartCoroutine(WelcomeSequence(true));
        }

        IEnumerator WelcomeSequence(bool ending)
        {
            yield return new WaitForSeconds(ending ? 0.1f : config.welcomeDelay);
            if (ending)
            {
                Present(KuriMenuReaction.EndingCongratulations, config.congratulationsSmile, new Vector2(0f, 0.06f));
                PlayWave();   // M14: the right hand lifts and waves to the player
                foreach (var line in config.EndingWelcomeLines)
                    yield return PlayLineAndWait(line);
            }
            else if (mode == MenuTitleMode.Initial || config.playRevealedWelcome)
            {
                Present(KuriMenuReaction.Happy, config.welcomeSmile, Vector2.zero);
                var first = mode == MenuTitleMode.Initial ? config.FirstWelcomeLines : null;
                if (first != null)
                {
                    PlayWave();   // M01: the right-hand wave
                    foreach (var line in first) yield return PlayLineAndWait(line);
                }
                else
                    yield return PlayLineAndWait(mode == MenuTitleMode.Initial ? config.initialWelcome : config.revealedWelcome);
            }

            welcome = null;
            ApplyHover();
            hoverSince = Time.unscaledTime;
            if (ending)
            {
                IsEndingWelcomePlaying = false;
                EndingAWelcomeFinished?.Invoke();
            }
        }

        /// <summary>True while one of her scripted lines (welcome, M04-M13) is being performed.</summary>
        public bool IsPerforming => welcome != null;

        /// <summary>
        /// S6: perform lines now (the previous speech is cut). False when the ending welcome owns her. The line tags carry the
        /// expression; reaction / strength is the base face before the first tag. wave = the right-hand wave (M04).
        /// </summary>
        public bool PlayScript(MenuConfig.Line[] lines, KuriMenuReaction reaction, float strength, bool wave = false, Transform glance = null)
        {
            if (!isActiveAndEnabled || speech == null || IsEndingWelcomePlaying || lines == null || lines.Length == 0) return false;
            StopMenuSpeech();
            welcome = StartCoroutine(Script(lines, reaction, strength, wave, glance));
            return true;
        }

        IEnumerator Script(MenuConfig.Line[] lines, KuriMenuReaction reaction, float strength, bool wave, Transform glance)
        {
            Present(reaction, strength, Vector2.zero);
            if (wave) PlayWave();
            glanceTarget = glance;   // P2: eyes and head turn to this point while she speaks (the Farm Life plank); no new animation
            foreach (var line in lines) yield return PlayLineAndWait(line);
            glanceTarget = null;
            welcome = null;
            ApplyHover();
            hoverSince = Time.unscaledTime;
        }

        /// <summary>
        /// S6: the right-hand wave, only when MenuKuriIdle.controller has the "Wave" state (otherwise the face and the line alone).
        /// Back to Standing when it has played; the weight-shift idle waits until then.
        /// </summary>
        public void PlayWave()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash(WaveState);
            if (!animator.HasState(0, hash)) return;
            float seconds = FallbackWaveSeconds;
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name.IndexOf("wav", StringComparison.OrdinalIgnoreCase) >= 0) { seconds = clip.length; break; }
            animator.CrossFadeInFixedTime(hash, config.animationFade, 0);
            waveEnds = Time.time + Mathf.Max(0.5f, seconds - config.animationFade);
            shiftEnds = 0f;
        }

        IEnumerator PlayLineAndWait(MenuConfig.Line line)
        {
            if (!PlayLine(line)) yield break;
            while (speech.IsPlaying) yield return null;
        }

        bool PlayLine(MenuConfig.Line line)
        {
            // P2: text and voice by id (menu.story / Resources/StoryAudio/<id>); MenuConfig's own text and clip are the fallback
            string text = MenuLineBook.TextOf(line);
            if (speech == null || line == null || string.IsNullOrWhiteSpace(text)) return false;
            var clip = MenuLineBook.VoiceOf(line);
            speech.Play(clip, text, line.id);   // subtitles, expression tags and lip sync (LipSyncDriver on the voice source) follow this clip
            // V1.0: the Menu music dips while she speaks: NpcLinePlayer.Play ducks (BeginVoice / EndVoice), the same path as the story
            return true;
        }

        void Update()
        {
            if (welcome == null)
            {
                float held = Time.unscaledTime - hoverSince;
                if (activeHover != pendingHover && held >= config.hoverStability) ApplyHover();
                if (!hoverSpoken && hoverSpeaks && activeHover != null && activeHover == pendingHover &&
                    held >= Mathf.Max(config.hoverStability, hoverDelay >= 0f ? hoverDelay : config.hoverDialogueDelay) &&
                    Time.unscaledTime >= nextDialogue && speech != null && !speech.IsPlaying)
                {
                    hoverSpoken = true;
                    if (PlayLine(activeHover.line)) nextDialogue = Time.unscaledTime + config.dialogueCooldown;
                }
            }

            UpdateGaze();
            UpdateIdle();
        }

        void ApplyHover()
        {
            activeHover = pendingHover;
            if (showingSettings)
            {
                SetReaction(KuriMenuReaction.Calm, config.idleSmile, Vector2.zero);
                return;
            }
            SetReaction(activeHover?.reaction ?? config.defaultReaction,
                activeHover?.strength ?? config.idleSmile, activeHover?.gazeOffset ?? Vector2.zero);
        }

        public void SetReaction(KuriMenuReaction reaction) => SetReaction(reaction, config.idleSmile, Vector2.zero);

        void SetReaction(KuriMenuReaction reaction, float strength, Vector2 offset)
        {
            if (ready) Present(reaction, strength, offset);
        }

        void Present(KuriMenuReaction reaction, float strength, Vector2 offset)
        {
            aim = offset;
            if (gaze != null) gaze.headWeight = reaction == KuriMenuReaction.Serious ? 0.86f : 0.68f;
            if (animator != null) animator.speed = reaction == KuriMenuReaction.Serious ? 0.68f : 1f;
            var clips = model.Vrm.Expression;
            string tag = reaction switch
            {
                KuriMenuReaction.Disappointed => clips.Sad != null ? "sad" : "neutral",
                KuriMenuReaction.Serious => clips.Angry != null ? "angry" : "neutral",
                KuriMenuReaction.Calm or KuriMenuReaction.Proud => clips.Relaxed != null ? "fun" : clips.Happy != null ? "joy" : "neutral",
                KuriMenuReaction.Shy => clips.Happy != null ? "shy" : "neutral",
                _ => clips.Happy != null ? "joy" : "neutral",
            };
            expressions.SetExpression(tag, strength, config.expressionFade);
            if (Reaction == reaction) return;
            Reaction = reaction;
            ReactionChanged?.Invoke(reaction);
        }

        void UpdateGaze()
        {
            if (gazePoint == null || (viewer == null && glanceTarget == null)) return;
            float glance = Reaction == KuriMenuReaction.Idle
                ? 0.15f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 0.53f)), 8f) : 0f;
            var focus = glanceTarget != null ? glanceTarget.position : viewer.position + viewer.right * (aim.x + glance) + viewer.up * aim.y;
            gazePoint.position = Vector3.Lerp(gazePoint.position, focus, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        void ScheduleShift()
        {
            float min = Mathf.Max(1f, config.shiftInterval.x);
            nextShift = Time.time + UnityEngine.Random.Range(min, Mathf.Max(min, config.shiftInterval.y));
        }

        void UpdateIdle()
        {
            if (animator != null && waveEnds > 0f && Time.time >= waveEnds)
            {
                waveEnds = 0f;
                animator.CrossFadeInFixedTime(StandingState, config.animationFade, 0);
                ScheduleShift();
            }
            if (animator == null || shiftClip == null || waveEnds > 0f) return;
            if (shiftEnds > 0f)
            {
                if (Time.time < shiftEnds && Reaction != KuriMenuReaction.Serious) return;
                animator.CrossFadeInFixedTime(StandingState, config.animationFade, 0);
                shiftEnds = 0f;
                ScheduleShift();
            }
            else if (Time.time >= nextShift && (Reaction == KuriMenuReaction.Idle || showingSettings) && welcome == null)
            {
                animator.CrossFadeInFixedTime(ShiftState, config.animationFade, 0);
                shiftEnds = Time.time + Mathf.Max(0.1f, shiftClip.length - config.animationFade);
            }
        }
    }
}
