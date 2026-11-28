using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// V0.2 B04 (#005, the click entry that never existed): makes Kuri clickable. Added at run time to her NpcActor object by
    /// MainLineCoordinator.Attach (no prefab change). It puts an XRSimpleInteractable on her own body CapsuleCollider
    /// (physics layer Default, interaction layer Default) so the player's ray / near interactors can select her.
    /// A select = one click:
    ///   1. while the danger tea is held out (TeaFlow Offering) it is "take the tea and drink it" (tea:accepted through
    ///      MainLineCoordinator.TryAcceptByClick); nothing else sees that click;
    ///   2. otherwise npc:click is raised (free time "found her", d2_fridge_hint, react_click).
    /// Clicks closer together than <see cref="minInterval"/> count once. The selection is dropped right away, so the player's
    /// hand does not keep "holding" her.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KuriClickTarget : MonoBehaviour
    {
        public const string ClickSignal = FreeTime.ClickSignal;

        public NpcDirector director;
        [Tooltip("Seconds between two counted clicks.")]
        public float minInterval = 0.5f;
        [Tooltip("Max raycast distance (m) for desktop / Editor mouse clicks on Kuri.")]
        public float mouseClickMaxDistance = 12f;

        CapsuleCollider bodyCollider;
        XRSimpleInteractable interactable;
        float lastClick = -10f;
        bool raisingClick;

        public static KuriClickTarget Attach(NpcDirector director)
        {
            if (director == null || director.actor == null) return null;
            var go = director.actor.gameObject;
            if (!go.TryGetComponent<KuriClickTarget>(out var target)) target = go.AddComponent<KuriClickTarget>();
            target.director = director;
            target.Build();
            return target;
        }

        void Build()
        {
            if (interactable != null) return;
            var body = GetComponent<CapsuleCollider>();
            if (body == null) body = GetComponentInChildren<CapsuleCollider>();
            if (body == null)
            {
                Debug.LogWarning($"[Click] {name}: no CapsuleCollider on Kuri; she cannot be clicked.", this);
                return;
            }
            bodyCollider = body;
            interactable = body.GetComponent<XRSimpleInteractable>();
            if (interactable == null) interactable = body.gameObject.AddComponent<XRSimpleInteractable>();
            // only her body capsule (held props have their own interactables): re-register with exactly that collider
            interactable.enabled = false;
            interactable.colliders.Clear();
            interactable.colliders.Add(body);
            interactable.enabled = true;
            interactable.selectEntered.AddListener(OnSelect);
            Debug.Log($"[Click] {name}: clickable (XRSimpleInteractable + mouse raycast on '{body.name}', physics layer {LayerMask.LayerToName(body.gameObject.layer)}, " +
                      $"interaction layers {interactable.interactionLayers.value}).", this);
        }

        void OnEnable() => StoryBus.Signal += OnBusSignal;

        void OnDisable() => StoryBus.Signal -= OnBusSignal;

        void OnDestroy()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnSelect);
        }

        void OnBusSignal(string signal)
        {
            if (raisingClick || signal != ClickSignal) return;
            Respond(director != null ? director.MainLine : null);
        }

        bool dropSelection;

        void Update()
        {
            PollMouseClick();
            if (!dropSelection || interactable == null) return;
            dropSelection = false;
            // a click, not a grab: let go of her the frame after the select (not inside the select callback)
            var manager = interactable.interactionManager;
            if (manager == null || !interactable.isSelected) return;
            foreach (var interactor in new System.Collections.Generic.List<UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor>(interactable.interactorsSelecting))
                manager.SelectExit(interactor, (IXRSelectInteractable)interactable);
        }

        void PollMouseClick()
        {
            if (bodyCollider == null) return;
            bool down = false;
            Vector2 pos = default;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                down = true;
                pos = mouse.position.ReadValue();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(0))
            {
                down = true;
                pos = Input.mousePosition;
            }
#endif
            if (!down) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            var cam = Camera.main;
            if (cam == null) return;
            var ray = cam.ScreenPointToRay(pos);
            if (!bodyCollider.Raycast(ray, out _, mouseClickMaxDistance)) return;
            if (Time.unscaledTime - lastClick < minInterval) return;
            lastClick = Time.unscaledTime;
            Click();
        }

        void OnSelect(SelectEnterEventArgs args)
        {
            dropSelection = true;
            if (Time.unscaledTime - lastClick < minInterval) return;
            lastClick = Time.unscaledTime;
            Click();
        }

        /// <summary>
        /// Session E: an exclusive click owner (Ending B cellar: "take her hand"). While set, a click goes here first and
        /// nothing else sees it when it returns true. The owner must clear it.
        /// </summary>
        public static System.Func<bool> Interceptor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Interceptor = null;

        /// <summary>One click (also callable from debug tools).</summary>
        public void Click()
        {
            if (Interceptor != null && Interceptor())
            {
                Debug.Log("[Click] Kuri clicked: taken by the exclusive owner (Ending B cellar).", this);
                return;
            }
            var main = director != null ? director.MainLine : null;
            if (main != null && main.TryAcceptByClick())
            {
                Debug.Log("[Click] Kuri clicked while she holds out the tea: accepted (drink).", this);
                return;
            }
            Respond(main);
            raisingClick = true;
            try { StorySignalLog.RaiseAs(StorySignalLog.Source.Scene, ClickSignal); }
            finally { raisingClick = false; }
        }

        // ------------------------------------------------------------------ V0.5 Part 2: a click must answer

        /// <summary>Blackboard flag (reactions.story): this click was already answered / suppressed here, so react_click_busy stays quiet.</summary>
        public const string AnsweredKey = "click.answered";
        /// <summary>Blackboard flag (reactions.story): Kuri is mid-walk, so react_click / react_click_busy must not pause her movement.</summary>
        public const string WalkingKey = "click.walking";
        static readonly string[] WalkFollowFallbacks = { "L_r_study_this_way", "L_d1_lead_wait", "L_d1_lead_back", "L_seek_call" };

        [Tooltip("V0.5: after a voiced answer, further clicks only turn / look for this long (s).")]
        public float voicedCooldown = 8f;
        [Tooltip("Same as react_click_busy's cooldown in reactions.story (s); the busy reply is skipped while it cools down so the pool answers instead.")]
        public float busyCooldown = 90f;
        float lastVoiced = -1000f, lastBusy = -1000f, clearAnsweredAt = -1f;

        void Respond(MainLineCoordinator main)
        {
            if (director == null || director.Core == null || director.Board == null) return;
            var core = director.Core;
            var social = director.Social != null ? director.Social : director.GetComponent<SocialCoordinator>();
            var bgm = StoryBgmController.Instance;
            bool fireside = director.Board.GetBool("d2.afternoon_done") && !director.Board.GetBool("d2.fireside_done");

            var activeRunner = core.ActiveRunner;
            var step = activeRunner?.CurrentStep;
            var stepCtx = activeRunner?.CurrentContext;
            var walkStep = step as IWalkStep;
            bool walking = walkStep != null && walkStep.IsWalkingNow(stepCtx);

            bool choppingOwner = director.Board.GetBool("d2.chopping") && IsReactionOffCooldown(core, "d2_fridge_hint");
            bool freeTimeArrived = step is Steps.FreeTimeStep && Steps.FreeTimeStep.PhaseOf(stepCtx) == Steps.FreeTimeStep.Phase.Doing;
            bool cutsceneBeat = core.Story.IsActive && (step is Steps.SayStep || step is Steps.ThinkStep || step is Steps.WaitStep);

            var ctx = new ClickContext
            {
                Protected = (main != null && main.Logic.Tea.Active) || core.Chase.IsActive || fireside ||
                            (bgm != null && bgm.IsExclusive(Day1Music.StargazeLockId)),
                Rapid = Time.unscaledTime - lastVoiced < voicedCooldown,
                Walking = walking,
                MainHintReady = ClickHints.MainHintReady,
                MainHintLine = ClickHints.CurrentHintLine,
                WalkFollowLine = walking ? PickWalkFollowLine(walkStep) : null,
                ScriptedClickOwner = choppingOwner || freeTimeArrived || cutsceneBeat,
                BusyActivity = director.Board.GetBool("mode.free") && !string.IsNullOrEmpty(director.Board.GetString(NpcKeys.Activity, "")) &&
                               director.Board.GetString(NpcKeys.Activity, "") != "sleep",
                BusyReady = Time.unscaledTime - lastBusy >= busyCooldown,
            };
            bool notSpeaking = !director.actor.IsSpeakingNow;
            if (notSpeaking && !ctx.Protected && !ctx.Rapid && !ctx.Walking && !ctx.ScriptedClickOwner && !ctx.MainHintReady)
            {
                if (social != null && social.Active) ctx.CommissionLine = social.ClickCommissionLine();
                if (ctx.CommissionLine == null && social != null) ctx.PoolLine = social.ClickPoolLine();
            }
            var kind = ClickReplyPlanner.Decide(ctx, out string line);
            switch (kind)
            {
                case ClickReplyKind.WalkOverlay:
                    walkStep?.OnWalkClick(stepCtx);
                    if (notSpeaking && !string.IsNullOrEmpty(line) && director.actor.Say(line, out _))
                        lastVoiced = Time.unscaledTime;
                    break;
                case ClickReplyKind.MainHint:
                    ClickHints.Request();
                    lastVoiced = Time.unscaledTime;
                    break;
                case ClickReplyKind.Commission:
                case ClickReplyKind.Pool:
                    if (notSpeaking && director.actor.Say(line, out _)) lastVoiced = Time.unscaledTime;
                    break;
                case ClickReplyKind.Busy:
                    lastBusy = Time.unscaledTime;   // spoken by react_click_busy (kept BEFORE react_click)
                    lastVoiced = Time.unscaledTime;
                    break;
            }
            // react_click_busy must only speak when this click chose it; mid-walk clicks never pause movement
            director.Board.Set(WalkingKey, ctx.Walking);
            director.Board.Set(AnsweredKey, kind != ClickReplyKind.Busy);
            clearAnsweredAt = Time.unscaledTime + 0.5f;
            Debug.Log($"[Click] reply: {kind}{(line != null ? " " + line : "")} (walk {ctx.Walking}, hintReady {ctx.MainHintReady}, scripted {ctx.ScriptedClickOwner}, protected {ctx.Protected}, rapid {ctx.Rapid}).", this);
        }

        string PickWalkFollowLine(IWalkStep walkStep)
        {
            var lines = director?.Library?.Lines;
            if (lines == null) return null;
            if (!string.IsNullOrEmpty(walkStep?.WalkFollowLine) && lines.Contains(walkStep.WalkFollowLine))
                return walkStep.WalkFollowLine;
            foreach (string id in WalkFollowFallbacks)
                if (lines.Contains(id)) return id;
            return null;
        }

        static bool IsReactionOffCooldown(Director core, string taskId)
        {
            var t = core?.Library?.Find(taskId);
            if (t == null) return false;
            // Temporarily check eligibility ignoring the signal trigger (signal is about to be posted)
            if (t.Once && System.Linq.Enumerable.Contains(core.Completed, t.Id)) return false;
            return t.When == null || t.When.Evaluate(core.Board);
        }

        void LateUpdate()
        {
            if (clearAnsweredAt < 0f || Time.unscaledTime < clearAnsweredAt) return;
            clearAnsweredAt = -1f;
            if (director != null && director.Board != null)
            {
                director.Board.Set(AnsweredKey, false);
                director.Board.Set(WalkingKey, false);
            }
        }
    }
}
