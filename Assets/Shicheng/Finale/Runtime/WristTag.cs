using FarmSide.Menu;
using FarmSide.Story.Runtime;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using FarmSide.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    /// <summary>
    /// The player's ribbon name tag on the left wrist (left controller). Shows CopyRegistry.CurrentName with a faint
    /// glow, so it can be read in total darkness by raising the left hand.
    ///   - Attach(): shown from the start when FinaleConfig.wristTagShowFromStart, otherwise on GameEvents
    ///     "wrist_tag:attach" (later: the NPC story ties it on the player on day 1).
    ///   - SetName(name, animated): after a death the text scrambles for tagGlitchSeconds, then shows the new name (click).
    ///   - RemoveAnimated(): slides off the hand and fades out; also on GameEvents "wrist_tag:remove" (the return ending
    ///     story: she unties your ribbon). Raised by the story system, never by the finale itself.
    /// R2-P1: this is the only wrist UI. The old hour-hand watch (PlayerWristWatch) is merged in: the plate shows the dial
    /// (<see cref="WristDial"/>: GameClock.I.hour, hour hand only, 12 ticks) above the name, read with the wrist turned
    /// across the body and the plate facing up; dial and name fade together with the scramble and the removal. The name
    /// follows PlayerIdentity (SunshineRegistry -&gt; CopyRegistry -&gt; blackboard -&gt; "Sunshine"); a change plays the
    /// scramble. The band keeps its size in metres on a scaled rig (1 / the controller's lossy scale, logged once).
    /// Story / Farm Life / Sandbox: NpcDirector calls <see cref="EnsureAmbient"/>. That "ambient" band only shows when the
    /// Finale scene (with its own configured WristTag) is not part of the session (WristBandRules.ShowAmbient), so there
    /// is never a second wrist UI, and nothing comes back after the story untied the ribbon.
    /// </summary>
    public class WristTag : MonoBehaviour
    {
        public const string SignalAttach = "wrist_tag:attach";
        public const string SignalRemove = "wrist_tag:remove";

        public FinaleConfig config;
        public CopyRegistry registry;
        [Tooltip("Placeholder click when the name changes (clip: FinaleConfig.tagClickClip).")]
        public AudioSource audioSource;
        internal FinaleAudio audioHub;
        [Tooltip("R2-P1: created by NpcDirector (story / Farm Life / Sandbox). Yields to the Finale scene's band.")]
        public bool ambient;

        public bool IsAttached => holder != null && !removing;
        public bool IsRemoved { get; private set; }
        public string ShownName { get; private set; } = "";

        Transform holder;
        NameTag visual;
        WristDial dial;
        Coroutine attachRoutine, glitchRoutine;
        bool removing;
        LineRenderer restartRing;
        float nextNameCheck;

        // R2-P1: one wrist UI per session.
        static readonly List<WristTag> Live = new List<WristTag>();
        static bool sceneBandSeen, removedByStory, loggedScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Live.Clear();
            sceneBandSeen = removedByStory = loggedScale = false;
        }

        /// <summary>Number of bands on the wrist right now (debug: never more than 1).</summary>
        public static int AttachedCount
        {
            get
            {
                int n = 0;
                foreach (var t in Live) if (t != null && t.holder != null) n++;
                return n;
            }
        }

        /// <summary>Where the dial reads its time (debug panel / overlay).</summary>
        public static string TimeSource => GameClock.I != null
            ? $"GameClock.I ({GameClock.I.gameObject.scene.name}) {StoryClock.Format(GameClock.I.hour)}" +
              (GameClock.I.flowing ? $", flowing {GameClock.I.gameMinutesPerSecond:0.##} min/s" : ", fixed")
            : "no GameClock (hand hidden)";

        /// <summary>The band on the wrist now (or null).</summary>
        public static WristTag Shown
        {
            get
            {
                foreach (var t in Live) if (t != null && t.holder != null && !t.removing) return t;
                return null;
            }
        }

        /// <summary>
        /// R2-P1 (replaces PlayerWristWatch.Ensure): make sure the player wears the band in story, Farm Life and Sandbox
        /// sessions. Returns the Finale scene's band when one exists, otherwise the single ambient band (created under owner).
        /// </summary>
        public static WristTag EnsureAmbient(Transform owner, FinaleConfig cfg)
        {
            foreach (var t in Live) if (t != null && !t.ambient) return t;
            foreach (var t in Live) if (t != null && t.ambient) return t;
            var go = new GameObject("Player Wrist Band");
            if (owner != null) go.transform.SetParent(owner, false);
            go.SetActive(false);
            var tag = go.AddComponent<WristTag>();
            tag.ambient = true;
            tag.config = cfg;
            go.SetActive(true);
            return tag;
        }

        void OnEnable()
        {
            GameEvents.OnEvent += OnGameEvent;
            if (!Live.Contains(this)) Live.Add(this);
            if (!ambient) sceneBandSeen = true;
        }

        void OnDisable()
        {
            GameEvents.OnEvent -= OnGameEvent;
            SetRestartProgress(0f);
        }

        void OnDestroy()
        {
            Live.Remove(this);
            dial?.Destroy();
            dial = null;
            if (restartRing != null) Destroy(restartRing.gameObject);
            if (holder != null) Destroy(holder.gameObject);
        }

        void Start()
        {
            if (!ambient && config != null && config.wristTagShowFromStart) Attach();
        }

        void Update()
        {
            if (ambient) UpdateAmbient();
            if (holder == null || removing) return;
            bool saveMode = InWristSaveMode();
            if (nameSaveTarget != null && nameSaveTarget.enabled != saveMode) nameSaveTarget.enabled = saveMode;
            if (saveMode) CheckSaveHint();

            if (dial != null)
            {
                bool clock = GameClock.I != null;   // the only time source: no own timer
                dial.SetHandVisible(clock);
                if (clock) dial.SetHour(GameClock.I.hour);
            }

            if (Time.unscaledTime >= nextNameCheck && glitchRoutine == null)
            {
                nextNameCheck = Time.unscaledTime + 1f;
                string n = FarmSide.Story.Runtime.PlayerIdentity.Current;
                if (!string.IsNullOrEmpty(n) && n != ShownName)
                {
                    // V0.2 B11: a death in bed (Tea) changes the name while the eyes are closed. Show the change once the player can see it.
                    if (PlayerSleeping()) nextNameCheck = Time.unscaledTime + 0.2f;
                    else SetName(n, ShownName.Length > 0);
                }
            }
        }

        void UpdateAmbient()
        {
            bool show = WristBandRules.ShowAmbient(sceneBandSeen, FinaleLoading(), removedByStory);
            if (!show && holder != null && !removing)
            {
                // The Finale's band is the wrist UI (or the story untied the ribbon): never a second one.
                Destroy(holder.gameObject);
                holder = null;
                visual = null;
                dial?.Destroy();
                dial = null;
                Debug.Log("[Finale] ambient wrist band hidden: the Finale scene's band is the wrist UI.", this);
            }
            else if (show && holder == null && attachRoutine == null && !removing) Attach();
        }

        /// <summary>True while a FinaleSceneLoader is still bringing the Finale scene in (first 15 s after loading).</summary>
        static bool FinaleLoading()
        {
            if (Time.timeSinceLevelLoad > 15f) return false;
            var loader = FindAnyObjectByType<FinaleSceneLoader>();
            if (loader == null || string.IsNullOrEmpty(loader.sceneName)) return false;
            return !SceneManager.GetSceneByName(loader.sceneName).isLoaded && Application.CanStreamedLevelBeLoaded(loader.sceneName);
        }

        void OnGameEvent(string id)
        {
            if (id == SignalRemove) RemoveAnimated();
            else if (id == SignalAttach)
            {
                removedByStory = false;
                if (!ambient || WristBandRules.ShowAmbient(sceneBandSeen, false, false)) Attach();
            }
        }

        /// <summary>Tie the tag on the left wrist (waits until the XR rig and its left controller exist).</summary>
        public void Attach()
        {
            if (IsAttached || attachRoutine != null) return;
            IsRemoved = false;
            attachRoutine = StartCoroutine(AttachWhenReady());
        }

        IEnumerator AttachWhenReady()
        {
            bool warned = false;
            while (true)
            {
                var controller = FinalePlayer.FindController(InteractorHandedness.Left);
                if (controller != null)
                {
                    Build(controller);
                    break;
                }
                if (!warned && Time.timeSinceLevelLoad > 5f)
                {
                    warned = true;
                    Debug.LogWarning("[Finale] wrist tag: no left controller under an XR Origin yet; still waiting.", this);
                }
                yield return new WaitForSeconds(0.5f);
            }
            attachRoutine = null;
        }

        void Build(Transform controller)
        {
            var go = new GameObject(ambient ? "WristBand (ambient)" : "WristTag");
            holder = go.transform;
            holder.SetParent(controller, false);
            // R2-P1: keep the band's size (and its offset from the controller) in metres on a scaled rig.
            Vector3 lossy = controller.lossyScale;
            bool compensate = config == null || config.wristCompensateRigScale;
            Vector3 k = compensate ? WristBandRules.ScaleCompensation(lossy) : Vector3.one;
            Vector3 position = config != null ? config.wristTagLocalPosition : new Vector3(0f, -0.03f, -0.11f);
            holder.localPosition = Vector3.Scale(position, k);
            holder.localRotation = Quaternion.Euler(config != null ? config.wristTagLocalEuler : Vector3.zero);
            holder.localScale = k;
            if (!loggedScale)
            {
                loggedScale = true;
                Debug.Log($"[Finale] wrist band: left controller lossy scale ({lossy.x:0.###}, {lossy.y:0.###}, {lossy.z:0.###})" +
                          (compensate && !WristBandRules.IsUnitScale(lossy) ? $", compensated by ({k.x:0.###}, {k.y:0.###}, {k.z:0.###})" : ", no compensation needed"), this);
            }
            ShownName = registry != null && !string.IsNullOrEmpty(registry.CurrentName) ? registry.CurrentName : FarmSide.Story.Runtime.PlayerIdentity.Current;
            dial?.Destroy();
            visual = WristDial.BuildPlayerBand(holder, config, ShownName, out dial);
            var label = visual.Text;
            var tap = label.gameObject.AddComponent<BoxCollider>();
            Vector2 area = label.rectTransform.sizeDelta;
            tap.size = new Vector3(area.x, Mathf.Max(area.y, 0.016f), 0.012f);
            tap.isTrigger = true;
            var interactable = nameSaveTarget = label.gameObject.AddComponent<XRSimpleInteractable>();
            var poke = label.gameObject.AddComponent<XRPokeFilter>();
            poke.pokeInteractable = interactable;
            poke.pokeCollider = tap;
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.Z });
            interactable.selectEntered.AddListener(_ => TapSaveName());
            interactable.enabled = InWristSaveMode();
            if (dial != null && GameClock.I != null) dial.SetHour(GameClock.I.hour);
            removing = false;
            nextNameCheck = Time.unscaledTime + 1f;
            Debug.Log($"[Finale] wrist {(ambient ? "band (ambient)" : "tag")} tied on the left hand: {ShownName}; time from {TimeSource}", this);
        }

        bool saveHintShown;
        XRSimpleInteractable nameSaveTarget;
        MenuSceneFlow menuFlow;

        bool InWristSaveMode()
        {
            if (menuFlow == null) menuFlow = FindAnyObjectByType<MenuSceneFlow>();
            return menuFlow != null && menuFlow.CanUseWristSave && !ReturnMenuPanel.IsOpen;
        }

        void CheckSaveHint()
        {
            if (saveHintShown) return;
            var director = ProgressService.Director;
            bool freeTime = ProgressService.CanManualSave(out _) ||
                (director?.Board != null && director.Board.GetString(FarmSide.Story.FreeTime.ActiveKey).Length != 0);
            if (!freeTime) return;
            if (KuriSubtitle.PlayerVoiceSubtitle.Exists && KuriSubtitle.PlayerVoiceSubtitle.Instance.Showing) return;
            bool seen = ProgressService.HasHint("saveTap");
            saveHintShown = seen;
            if (!MenuProgressRules.CanOfferSaveHint(IsAttached, freeTime, seen)) return;
            if (KuriSubtitle.PlayerVoiceSubtitle.Instance.Speak("Tap your name to save.") != 0)
            {
                saveHintShown = true;
                ProgressService.MarkHintShown("saveTap");
            }
        }

        void TapSaveName()
        {
            if (!IsAttached || !InWristSaveMode()) return;
            bool saved = ProgressService.CanManualSave(out _) && ProgressService.ManualSave();
            string text = saved ? "Saved · " + ProgressService.TryReadSummary().checkpointLabel : "Can’t save right now.";
            KuriSubtitle.PlayerVoiceSubtitle.Instance.Speak(text);
        }

        /// <summary>Show a name; animated = scramble first (after a death).</summary>
        public void SetName(string displayName, bool animated)
        {
            ShownName = displayName ?? "";
            if (visual == null || visual.Text == null) return;
            if (glitchRoutine != null) StopCoroutine(glitchRoutine);
            glitchRoutine = null;
            ResetNameStyle();
            if (!animated)
            {
                visual.Text.text = ShownName;
                dial?.SetAlpha(1f);
                return;
            }
            glitchRoutine = StartCoroutine(Glitch(ShownName));
        }

        IEnumerator Glitch(string target)
        {
            PlayClick();
            float seconds = config != null ? config.tagGlitchSeconds : 1f;
            string chars = config != null && !string.IsNullOrEmpty(config.tagGlitchCharacters) ? config.tagGlitchCharacters : "#%&@$*";
            var sb = new StringBuilder();
            int length = Mathf.Max(3, target.Length);
            for (float t = 0f; t < seconds; t += 0.06f)
            {
                sb.Clear();
                // Settle from left to right during the second half.
                int settled = t > seconds * 0.5f ? Mathf.FloorToInt((t - seconds * 0.5f) / (seconds * 0.5f) * target.Length) : 0;
                for (int i = 0; i < length; i++)
                    sb.Append(i < settled && i < target.Length ? target[i] : chars[Random.Range(0, chars.Length)]);
                if (visual != null && visual.Text != null) visual.Text.text = sb.ToString();
                dial?.SetAlpha(WristBandRules.GlitchDialAlpha(t / Mathf.Max(0.01f, seconds)));   // R2-P1: out and back in
                yield return new WaitForSeconds(0.06f);
            }
            if (visual != null && visual.Text != null) visual.Text.text = target;
            dial?.SetAlpha(1f);
            PlayClick();
            yield return NameHighlight();
            glitchRoutine = null;
        }

        /// <summary>V0.2 B11: ~1.5 s colour flash + size pulse of the new name (only after an identity change, never when the hand is raised).</summary>
        IEnumerator NameHighlight()
        {
            float seconds = config != null ? config.wristNamePulseSeconds : 1.5f;
            if (visual == null || visual.Text == null || seconds <= 0f) yield break;
            Color baseColor = WristNameStyle.BaseColor(config);
            Color flash = config != null ? config.wristNameFlashColor : baseColor;
            float peak = config != null ? config.wristNamePulseScale : 1.15f;
            for (float e = 0f; e < seconds; e += Time.unscaledDeltaTime)
            {
                if (visual == null || visual.Text == null) yield break;
                float k = e / seconds;
                float blink = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * (1f - k);   // two blinks that die away
                Color c = Color.Lerp(baseColor, flash, blink);
                c.a = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(k / 0.25f));              // the new name fades in
                visual.Text.color = c;
                visual.Text.transform.localScale = Vector3.one * Mathf.Lerp(1f, peak, blink);
                yield return null;
            }
            ResetNameStyle();
        }

        void ResetNameStyle()
        {
            if (visual == null || visual.Text == null) return;
            visual.Text.color = WristNameStyle.BaseColor(config);
            visual.Text.transform.localScale = Vector3.one;
        }

        static FarmSide.Story.Runtime.SleepController sleepController;

        /// <summary>The sleep transition runs (eyes closed / opening): the name change waits until it is over.</summary>
        static bool PlayerSleeping()
        {
            if (sleepController == null) sleepController = FindAnyObjectByType<FarmSide.Story.Runtime.SleepController>();
            return sleepController != null && sleepController.IsSleeping;
        }

        /// <summary>The ribbon slides off the hand and fades out (then the tag is gone).</summary>
        public void RemoveAnimated()
        {
            removedByStory = true;   // R2-P1: no band (not even the ambient one) comes back after she unties it
            if (holder == null || removing) return;
            removing = true;
            StartCoroutine(RemoveRoutine());
        }

        IEnumerator RemoveRoutine()
        {
            Debug.Log("[Finale] wrist tag removed", this);
            Transform t = holder;
            t.SetParent(null, true);
            float seconds = config != null ? config.tagRemoveSeconds : 1.2f;
            Vector3 start = t.position;
            Vector3 slide = t.forward * 0.14f;   // off over the hand
            Vector3 scale = t.localScale;
            for (float e = 0f; e < seconds; e += Time.deltaTime)
            {
                float k = e / seconds;
                float slideK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.45f));
                float fall = k > 0.35f ? (k - 0.35f) * (k - 0.35f) * 0.9f : 0f;
                t.position = start + slide * slideK + Vector3.down * fall;
                float fade = 1f - Mathf.Clamp01((k - 0.4f) / 0.6f);
                t.localScale = scale * Mathf.Lerp(0.2f, 1f, fade);
                if (visual != null && visual.Text != null) visual.Text.alpha = fade;
                dial?.SetAlpha(fade);
                yield return null;
            }
            Destroy(t.gameObject);
            dial?.Destroy();
            dial = null;
            holder = null;
            visual = null;
            removing = false;
            IsRemoved = true;
        }

        public void SetRestartProgress(float progress)
        {
            if (progress <= 0f)
            {
                if (restartRing != null) restartRing.enabled = false;
                return;
            }
            if (config == null || config.tagGlowMaterial == null) return;
            Transform parent = IsAttached ? holder : FinalePlayer.FindController(InteractorHandedness.Left);
            if (parent == null) return;

            if (restartRing == null)
            {
                restartRing = new GameObject("Restart Progress").AddComponent<LineRenderer>();
                restartRing.useWorldSpace = false;
                restartRing.sharedMaterial = config.tagGlowMaterial;
                restartRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                restartRing.receiveShadows = false;
                restartRing.widthMultiplier = config.restartRingWidth;
            }
            if (restartRing.transform.parent != parent)
            {
                restartRing.transform.SetParent(parent, false);
                var offset = config.restartRingOffset;
                var rotation = IsAttached ? Quaternion.identity : Quaternion.Euler(config.wristTagLocalEuler);
                var position = IsAttached ? offset : config.wristTagLocalPosition + rotation * offset;
                restartRing.transform.SetLocalPositionAndRotation(position, rotation);
            }

            int segments = Mathf.Max(3, config.restartRingSegments);
            int count = Mathf.Max(2, Mathf.CeilToInt(segments * progress) + 1);
            restartRing.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * Mathf.Min(i / (float)segments, progress);
                restartRing.SetPosition(i, new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f) * config.restartRingRadius);
            }
            restartRing.enabled = true;
        }

        void PlayClick()
        {
            if (audioHub != null && audioHub.config != null)
            {
                audioHub.Play(audioHub.config.tagClick, holder != null ? holder : transform);
                return;
            }
            if (audioSource == null || config == null || config.tagClickClip == null) return;
            if (holder != null) audioSource.transform.position = holder.position;
            audioSource.PlayOneShot(config.tagClickClip);
        }
    }
}
