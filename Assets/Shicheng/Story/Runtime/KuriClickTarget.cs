using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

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

        XRSimpleInteractable interactable;
        float lastClick = -10f;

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
            interactable = body.GetComponent<XRSimpleInteractable>();
            if (interactable == null) interactable = body.gameObject.AddComponent<XRSimpleInteractable>();
            // only her body capsule (held props have their own interactables): re-register with exactly that collider
            interactable.enabled = false;
            interactable.colliders.Clear();
            interactable.colliders.Add(body);
            interactable.enabled = true;
            interactable.selectEntered.AddListener(OnSelect);
            Debug.Log($"[Click] {name}: clickable (XRSimpleInteractable on '{body.name}', physics layer {LayerMask.LayerToName(body.gameObject.layer)}, " +
                      $"interaction layers {interactable.interactionLayers.value}).", this);
        }

        void OnDestroy()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnSelect);
        }

        bool dropSelection;

        void Update()
        {
            if (!dropSelection || interactable == null) return;
            dropSelection = false;
            // a click, not a grab: let go of her the frame after the select (not inside the select callback)
            var manager = interactable.interactionManager;
            if (manager == null || !interactable.isSelected) return;
            foreach (var interactor in new System.Collections.Generic.List<UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor>(interactable.interactorsSelecting))
                manager.SelectExit(interactor, (IXRSelectInteractable)interactable);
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
            StorySignalLog.RaiseAs(StorySignalLog.Source.Scene, ClickSignal);
        }

        // ------------------------------------------------------------------ V0.5 Part 2: a click must answer

        /// <summary>Blackboard flag (reactions.story): this click was already answered / suppressed here, so react_click_busy stays quiet.</summary>
        public const string AnsweredKey = "click.answered";
        [Tooltip("V0.5: after a voiced answer, further clicks only turn / look for this long (s).")]
        public float voicedCooldown = 8f;
        [Tooltip("Same as react_click_busy's cooldown in reactions.story (s); the busy reply is skipped while it cools down so the pool answers instead.")]
        public float busyCooldown = 90f;
        float lastVoiced = -1000f, lastBusy = -1000f, clearAnsweredAt = -1f;

        void Respond(MainLineCoordinator main)
        {
            if (director == null || director.Core == null || director.Board == null) return;
            var core = director.Core;
            var social = director.GetComponent<SocialCoordinator>();
            var bgm = StoryBgmController.Instance;
            bool fireside = director.Board.GetBool("d2.afternoon_done") && !director.Board.GetBool("d2.fireside_done");
            var ctx = new ClickContext
            {
                Protected = (main != null && main.Logic.Tea.Active) || core.Chase.IsActive || fireside ||
                            (bgm != null && bgm.IsExclusive(Day1Music.StargazeLockId)),
                Rapid = Time.unscaledTime - lastVoiced < voicedCooldown,
                MainHintReady = ClickHints.MainHintReady,
                StoryActive = core.Story.IsActive,
                BusyActivity = director.Board.GetBool("mode.free") && !string.IsNullOrEmpty(director.Board.GetString(NpcKeys.Activity, "")) &&
                               director.Board.GetString(NpcKeys.Activity, "") != "sleep",
                BusyReady = Time.unscaledTime - lastBusy >= busyCooldown,
            };
            bool canTalk = social != null && social.Active && !director.actor.IsSpeakingNow;
            if (canTalk && !ctx.Protected && !ctx.Rapid && !ctx.MainHintReady && !ctx.StoryActive)
            {
                ctx.CommissionLine = social.ClickCommissionLine();
                if (ctx.CommissionLine == null) ctx.PoolLine = social.ClickPoolLine();
            }
            var kind = ClickReplyPlanner.Decide(ctx, out string line);
            switch (kind)
            {
                case ClickReplyKind.MainHint:
                    ClickHints.Request();
                    lastVoiced = Time.unscaledTime;
                    break;
                case ClickReplyKind.Commission:
                case ClickReplyKind.Pool:
                    if (director.actor.Say(line, out _)) lastVoiced = Time.unscaledTime;
                    break;
                case ClickReplyKind.Busy:
                    lastBusy = Time.unscaledTime;   // spoken by react_click_busy (kept BEFORE react_click)
                    lastVoiced = Time.unscaledTime;
                    break;
            }
            // react_click_busy must only speak when this click chose it; every other outcome keeps it quiet for this click
            director.Board.Set(AnsweredKey, kind != ClickReplyKind.Busy);
            clearAnsweredAt = Time.unscaledTime + 0.5f;
            Debug.Log($"[Click] reply: {kind}{(line != null ? " " + line : "")} (hintReady {ctx.MainHintReady}, story {ctx.StoryActive}, protected {ctx.Protected}, rapid {ctx.Rapid}).", this);
        }

        void LateUpdate()
        {
            if (clearAnsweredAt < 0f || Time.unscaledTime < clearAnsweredAt) return;
            clearAnsweredAt = -1f;
            if (director != null && director.Board != null) director.Board.Set(AnsweredKey, false);
        }
    }
}
