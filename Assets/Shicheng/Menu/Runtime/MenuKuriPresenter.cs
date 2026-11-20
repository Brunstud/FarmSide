using System;
using System.Collections;
using DeskSide.Avatar;
using UniVRM10;
using UnityEngine;

namespace FarmSide.Menu
{
    public sealed class MenuKuriPresenter : MonoBehaviour
    {
        public const string StandingState = "Base Layer.Standing";
        public const string ShiftState = "Base Layer.Weight Shift";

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
        float hoverSince, nextDialogue, nextShift, shiftEnds;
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

        public void SetHover(MenuConfig.HoverPerformance performance)
        {
            if (pendingHover == performance) return;
            pendingHover = performance;
            hoverSince = Time.unscaledTime;
            hoverSpoken = false;
            if (performance == null && welcome == null) ApplyHover();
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
                foreach (var line in config.EndingWelcomeLines)
                    yield return PlayLineAndWait(line);
            }
            else if (mode == MenuTitleMode.Initial || config.playRevealedWelcome)
            {
                Present(KuriMenuReaction.Happy, config.welcomeSmile, Vector2.zero);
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

        IEnumerator PlayLineAndWait(MenuConfig.Line line)
        {
            if (!PlayLine(line)) yield break;
            while (speech.IsPlaying) yield return null;
        }

        bool PlayLine(MenuConfig.Line line)
        {
            if (speech == null || line == null || string.IsNullOrWhiteSpace(line.text)) return false;
            speech.Play(line.voice, line.text);
            return true;
        }

        void Update()
        {
            if (welcome == null)
            {
                float held = Time.unscaledTime - hoverSince;
                if (activeHover != pendingHover && held >= config.hoverStability) ApplyHover();
                if (!hoverSpoken && activeHover != null && activeHover == pendingHover &&
                    held >= Mathf.Max(config.hoverStability, config.hoverDialogueDelay) &&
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
            if (gazePoint == null || viewer == null) return;
            float glance = Reaction == KuriMenuReaction.Idle
                ? 0.15f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 0.53f)), 8f) : 0f;
            var offset = viewer.right * (aim.x + glance) + viewer.up * aim.y;
            gazePoint.position = Vector3.Lerp(gazePoint.position, viewer.position + offset, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        void ScheduleShift()
        {
            float min = Mathf.Max(1f, config.shiftInterval.x);
            nextShift = Time.time + UnityEngine.Random.Range(min, Mathf.Max(min, config.shiftInterval.y));
        }

        void UpdateIdle()
        {
            if (animator == null || shiftClip == null) return;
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
