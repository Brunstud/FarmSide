using System;
using System.Collections;
using FarmSide.Menu;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;

namespace FarmSide.Finale
{
    /// <summary>
    /// Session E: Ending B's full-screen credits. Built by FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig as
    /// Finale/Prefabs/EndingB_CreditsRig.prefab (FinaleConfig.endingBCreditsRig); MenuSceneFlow instantiates it after the
    /// sealing, places it at the head facing the player's flat forward and never moves it again (world-fixed, no head follow).
    ///   Phase 0 black (endingBBlackSeconds, heartbeat at 60 bpm, optional). S2, with the Ending B song (started by MenuSceneFlow at the
    ///           teleport back, P1; already running when this rig starts; StoryBgmController lock): then slow petals / dust carry the rest of
    ///           the prelude until the first vocal (the song's own progress decides), and the title starts on
    ///           the first frame whose timeSamples reach CreditsConfig.firstVocalSample. This rig never stops, seeks or ducks the song.
    ///   Phase 1 title card: candy "FarmSide" over a struck-out chalk "Sunshine Farm" (endingBTitleSeconds, fade in / hold / out)
    ///   Phase 2 scroll: CreditsPlayer.BuildText(revealed) on a cylinder (endingBRadius, endingBArcDegrees) with soft top / bottom
    ///           edges, slow petals / light dust behind it (one particle system, no flicker)
    ///   Phase 3 closing card (endingBClosing, endingBClosingHold) then everything fades to black in 2 s.
    /// Rendering: the ScreenFader cover stays opaque (alpha 1) and drops to queue 4990 while this plays; every renderer here is
    /// ZTest Always at 4994-4998, so it is drawn over the black and nothing of the cellar shows. Comfort: nothing moves the
    /// camera; all brightness changes are fades of 1.2 s or longer (well under 3 Hz); body text em 0.14 m at 2.4 m.
    /// Skip (FinaleController, menu button) and the natural end share <see cref="Finish"/>: one callback, once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EndingBCreditsRig : MonoBehaviour, ISkippableCredits
    {
        public const int DustQueue = 4994, BodyQueue = 4996, CardQueue = 4998;

        [Header("Parts (filled by the builder)")]
        public CurvedCreditsText title;
        public CurvedCreditsText erased;
        public CurvedCreditsText body;
        public CurvedCreditsText closing;
        public ParticleSystem dust;
        public AudioSource heartbeatSource;
        public AudioSource ambienceSource;
        [Tooltip("Optional; the shared CreditsConfig. When empty the Ending B set's CreditsPlayer config is used.")]
        public CreditsConfig credits;

        [Header("Layout (metres, rig space: origin = head, +Z = the player's forward at the start)")]
        public float titleHeight = 0.22f;
        public float erasedHeight = -0.52f;
        [Tooltip("Vertical centre of the scroll window relative to the head.")]
        public float windowCentre = -0.05f;
        [Tooltip("Half height of the visible scroll window.")]
        public float windowHalfHeight = 0.85f;
        [Tooltip("Soft fade band at the top and bottom edge of the window.")]
        public float windowFadeBand = 0.38f;
        [Tooltip("Body text em size in metres (cap height about 0.7 of it). 0.14 m = 9.8 cm capitals at 2.4 m.")]
        public float bodyEm = 0.14f;
        [Tooltip("Largest arc the title may take; it shrinks when the word would be wider.")]
        public float titleMaxArcDegrees = 120f;
        [Tooltip("Pink of section titles in the scroll.")]
        public Color sectionColor = new Color32(0xFF, 0x7D, 0xB8, 0xFF);

        [Header("Fades (seconds)")]
        [Min(0.6f)] public float cardFade = 1.5f;
        [Min(0.6f)] public float finalFade = 2f;

        public bool IsPlaying { get; private set; }
        public bool CanSkip => credits == null || credits.allowEndingBSkip;

        Action onComplete;
        float blackOverride = -1f;   // P1: >= 0 = MenuSceneFlow compressed the black part (EndingBPacing step 3)
        Material dustMaterial;
        Coroutine routine;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>
        /// Start the sequence. head / forward = where the player is and looks now (the rig stays there).
        /// referenceFontSize = the board's font size (scrollSpeed is in board units, kept here as lines per second).
        /// </summary>
        public bool Play(CreditsConfig config, Vector3 head, Vector3 forward, float referenceFontSize, AudioMixerGroup mixer, Action completed, float blackSeconds = -1f)
        {
            if (IsPlaying) return false;
            if (config != null) credits = config;
            if (credits == null || title == null || body == null || closing == null)
            {
                Debug.LogError("[Finale] Ending B credits rig is incomplete (run FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig).", this);
                return false;
            }
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            transform.SetPositionAndRotation(head, Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward));
            transform.localScale = Vector3.one;
            foreach (var source in new[] { heartbeatSource, ambienceSource })
                if (source != null) { source.outputAudioMixerGroup = mixer; source.spatialBlend = 0f; source.playOnAwake = false; }

            Layout(referenceFontSize, out float scrollSpeed, out float scrollFrom, out float scrollTo);
            onComplete = completed;
            blackOverride = blackSeconds;
            IsPlaying = true;
            routine = StartCoroutine(Run(scrollSpeed, scrollFrom, scrollTo));
            return true;
        }

        public bool TrySkip()
        {
            if (!IsPlaying || !CanSkip) return false;
            Debug.Log("[Finale] Ending B credits skipped.", this);
            Finish();
            return true;
        }

        void OnDisable()
        {
            // Unloaded / destroyed mid-way: no callback (MenuSceneFlow owns the recovery), but stop the sound.
            onComplete = null;
            IsPlaying = false;
            StopAudio();
        }

        void OnDestroy()
        {
            if (dustMaterial != null) Destroy(dustMaterial);
        }

        // ------------------------------------------------------------------ layout

        void Layout(float referenceFontSize, out float speed, out float from, out float to)
        {
            float radius = Mathf.Max(1.2f, credits.endingBRadius);
            float arc = Mathf.Clamp(credits.endingBArcDegrees, 60f, 220f) * Mathf.Deg2Rad;

            foreach (var part in new[] { title, erased, body, closing })
            {
                if (part == null) continue;
                part.radius = radius;
                part.Alpha = 0f;
                part.gameObject.SetActive(false);
            }

            // Title card: the revealed title over the struck-out initial one; shrink the em until the word fits the allowed arc.
            Place(title, titleHeight, radius);
            title.Text.text = string.IsNullOrWhiteSpace(credits.revealedTitle) ? "FarmSide" : credits.revealedTitle;
            float titleArc = title.Text.GetPreferredValues(title.Text.text).x / radius * Mathf.Rad2Deg;
            if (titleArc > titleMaxArcDegrees && titleArc > 0f) title.Text.fontSize *= titleMaxArcDegrees / titleArc;
            if (erased != null)
            {
                Place(erased, erasedHeight, radius);
                erased.Text.text = $"<s>{(string.IsNullOrWhiteSpace(credits.initialTitle) ? "Sunshine Farm" : credits.initialTitle)}</s>";
            }

            // Scroll body: same content as the board, pink section titles. fontSize = em / 0.1 (TextMeshPro 3D scale).
            var style = new CreditsTextStyle
            {
                titleOpen = "<size=150%><b>", titleClose = "</b></size>",
                sectionOpen = $"<size=118%><b><color=#{ColorUtility.ToHtmlStringRGB(sectionColor)}>", sectionClose = "</color></b></size>",
                nameOpen = "<b>", nameClose = "</b>",
            };
            body.Text.text = CreditsPlayer.BuildText(credits, true, style);
            body.Text.fontSize = bodyEm / 0.1f;
            body.Text.alignment = TextAlignmentOptions.Top;
            body.Text.textWrappingMode = TextWrappingModes.Normal;
            body.Text.overflowMode = TextOverflowModes.Overflow;
            var rect = body.Text.rectTransform;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(radius * arc * 0.8f, 1f);
            float height = Mathf.Max(0.5f, body.Text.GetPreferredValues(body.Text.text, rect.sizeDelta.x, Mathf.Infinity).y);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            float low = windowCentre - windowHalfHeight, high = windowCentre + windowHalfHeight;
            body.SetWindow(low, high, windowFadeBand);
            from = low;               // the first line enters at the bottom edge
            to = high + height;       // the last line leaves at the top edge
            Place(body, from, radius);

            // board units per second / board font size = em per second, kept for the new em size (lines per second unchanged)
            float boardEm = Mathf.Max(1f, referenceFontSize);
            speed = Mathf.Max(0.02f, credits.scrollSpeed / boardEm * bodyEm * Mathf.Max(0.1f, credits.endingBScrollScale));

            closing.Text.text = string.IsNullOrWhiteSpace(credits.endingBClosing) ? "Good night, Sunshine." : credits.endingBClosing;
            Place(closing, windowCentre + 0.05f, radius);

            if (dust != null)
            {
                dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                int count = Mathf.Clamp(credits.endingBParticles, 0, 80);
                var main = dust.main;
                main.maxParticles = Mathf.Max(1, count);
                main.prewarm = true;
                var emission = dust.emission;
                float life = (main.startLifetime.constantMin + main.startLifetime.constantMax) * 0.5f;
                emission.rateOverTime = count / Mathf.Max(1f, life);
                var shape = dust.shape;
                float half = Mathf.Min(arc, 170f * Mathf.Deg2Rad) * 0.5f;
                shape.scale = new Vector3(2f * radius * Mathf.Sin(half), windowHalfHeight * 2.6f, radius * 0.55f);
                shape.position = new Vector3(0f, windowCentre, radius * 0.72f);
                var r = dust.GetComponent<ParticleSystemRenderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    dustMaterial = new Material(r.sharedMaterial);
                    r.sharedMaterial = dustMaterial;
                    SetDustAlpha(0f);
                }
                dust.gameObject.SetActive(count > 0);
            }
        }

        static void Place(CurvedCreditsText part, float height, float radius)
        {
            if (part == null) return;
            part.transform.SetLocalPositionAndRotation(new Vector3(0f, height, radius), Quaternion.identity);
            part.transform.localScale = Vector3.one;
        }

        // ------------------------------------------------------------------ sequence

        IEnumerator Run(float speed, float from, float to)
        {
            // S2: the song is optional. Without it (or with an unmarked vocal) the timing below is the old one.
            var bgm = StoryBgmController.Instance;
            bool song = bgm != null && bgm.IsExclusive(CreditsConfig.EndingBSongLock) && bgm.ExclusiveClip != null;
            int vocal = song && credits.firstVocalSample < bgm.ExclusiveClip.samples ? credits.firstVocalSample : 0;
            bool sync = vocal > 0;
            float vocalSeconds = sync ? (float)vocal / bgm.ExclusiveClip.frequency : 0f;
            if (song && !sync)
                Debug.LogWarning("[Finale] CreditsConfig.firstVocalSample is not set (or past the end): the title keeps the old timing. Use FarmSide/Tools/Debug/Song Cue Marker.", credits);
            var card = erased != null ? new[] { title, erased } : new[] { title };
            if (sync)   // build the title meshes now, invisible, so the vocal frame has nothing left to load
                foreach (var part in card) part.gameObject.SetActive(true);

            // Phase 0: black, heartbeat at 60 bpm (the first beat after a short breath); with the song, petals until the first vocal.
            float black = Mathf.Max(0f, blackOverride >= 0f ? blackOverride : credits.endingBBlackSeconds);
            // P1: the song already plays when the rig starts (it began at the teleport): what is left of the prelude is vocal - progress now.
            float vocalLeft = sync ? Mathf.Max(0f, vocalSeconds - (float)bgm.ExclusiveTimeSamples / bgm.ExclusiveClip.frequency) : 0f;
            var dustPlan = EndingBPacing.DustPlan(vocalLeft, black);
            float dustIn = 0f, dustSeconds = dustPlan.Seconds;
            bool dustOn = false;
            int beats = credits.endingBHeartbeat != null ? Mathf.Clamp(credits.endingBHeartbeats, 0, 6) : 0;
            if (blackOverride >= 0f) beats = Mathf.Min(beats, Mathf.CeilToInt(black));
            for (float t = 0f, next = 0.5f; ; t += Dt())
            {
                if (!sync) { if (t >= black) break; }
                else
                {
                    // the song's own position decides; leave also when the song is gone or (audio device trouble) never advances
                    if (!bgm.IsExclusive(CreditsConfig.EndingBSongLock) || bgm.ExclusiveTimeSamples >= vocal || t > vocalLeft + 5f) break;
                    if (t >= dustPlan.From)
                    {
                        if (!dustOn) { dustOn = true; StartDust(); }
                        SetDustAlpha(dustIn = Mathf.Min(1f, dustIn + Dt() / dustSeconds));
                    }
                }
                if (beats > 0 && t >= next && heartbeatSource != null)
                {
                    heartbeatSource.PlayOneShot(credits.endingBHeartbeat);
                    beats--;
                    next += 1f;
                }
                yield return null;
            }

            // Phase 1: title card.
            if (!song) StartAmbience();   // the song replaces the ambience bed
            if (sync)
            {
                if (Debug.isDebugBuild && bgm.ExclusiveClip != null)
                {
                    float shown = (float)bgm.ExclusiveTimeSamples / bgm.ExclusiveClip.frequency;
                    Debug.Log($"[Finale] title shown at {shown:0.000} s, vocal at {vocalSeconds:0.000} s, delta {(shown - vocalSeconds) * 1000f:0.0} ms (frame {Time.unscaledDeltaTime * 1000f:0.0} ms).", this);
                }
                yield return Fade(card, 0f, 1f, Mathf.Max(0.02f, credits.titleFadeIn), true);
                yield return Wait(credits.endingBTitleSeconds);
            }
            else
            {
                float titleTotal = Mathf.Max(cardFade * 2f + 0.5f, credits.endingBTitleSeconds);
                yield return Fade(card, 0f, 1f, cardFade);
                yield return Wait(titleTotal - cardFade * 2f);
            }
            yield return Fade(card, 1f, 0f, cardFade);
            foreach (var part in card) part.gameObject.SetActive(false);

            // Phase 2: scroll (petals fade in with the first lines).
            body.Alpha = 1f;
            body.gameObject.SetActive(true);
            if (!dustOn) StartDust();
            float y = from;
            while (y < to)
            {
                float dt = Dt();
                y = Mathf.MoveTowards(y, to, speed * dt);
                var p = body.transform.localPosition;
                body.transform.localPosition = new Vector3(p.x, y, p.z);
                if (dustIn < 1f) SetDustAlpha(dustIn = Mathf.Min(1f, dustIn + dt / 2.5f));
                yield return null;
            }
            body.gameObject.SetActive(false);

            // Phase 3: closing card, hold, then the whole rig fades to black.
            yield return Fade(new[] { closing }, 0f, 1f, cardFade);
            yield return Wait(credits.endingBClosingHold);
            float volume = ambienceSource != null ? ambienceSource.volume : 0f;
            for (float t = 0f; t < finalFade; t += Dt())
            {
                float k = 1f - t / finalFade;
                closing.Alpha = k;
                SetDustAlpha(k);
                if (ambienceSource != null) ambienceSource.volume = volume * k;
                yield return null;
            }
            Finish();
        }

        void StartDust()
        {
            if (dust != null && dust.gameObject.activeSelf) dust.Play(true);
        }

        /// <summary>visibleAtOnce: the first step is applied in the frame of the call (the title must start on the vocal's own frame).</summary>
        IEnumerator Fade(CurvedCreditsText[] parts, float from, float to, float seconds, bool visibleAtOnce = false)
        {
            foreach (var part in parts)
            {
                part.Alpha = from;
                part.gameObject.SetActive(true);
            }
            for (float t = visibleAtOnce ? Dt() : 0f; t < seconds; t += Dt())
            {
                float k = Mathf.SmoothStep(from, to, t / seconds);
                foreach (var part in parts) part.Alpha = k;
                yield return null;
            }
            foreach (var part in parts) part.Alpha = to;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt()) yield return null;
        }

        static float Dt() => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        void StartAmbience()
        {
            if (ambienceSource == null || credits.endingBAmbience == null) return;
            ambienceSource.clip = credits.endingBAmbience;
            ambienceSource.loop = true;
            ambienceSource.volume = 0f;
            ambienceSource.Play();
            StartCoroutine(RaiseAmbience(Mathf.Clamp01(credits.endingBAmbienceVolume), 3f));
        }

        IEnumerator RaiseAmbience(float target, float seconds)
        {
            for (float t = 0f; t < seconds && IsPlaying && ambienceSource != null; t += Dt())
            {
                ambienceSource.volume = target * t / seconds;
                yield return null;
            }
            if (IsPlaying && ambienceSource != null) ambienceSource.volume = target;
        }

        void SetDustAlpha(float a)
        {
            if (dustMaterial == null || !dustMaterial.HasProperty(BaseColorId)) return;
            var c = dustMaterial.GetColor(BaseColorId);
            c.a = Mathf.Clamp01(a);
            dustMaterial.SetColor(BaseColorId, c);
        }

        void StopAudio()
        {
            if (heartbeatSource != null) heartbeatSource.Stop();
            if (ambienceSource != null) ambienceSource.Stop();
        }

        void Finish()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            if (routine != null) StopCoroutine(routine);
            routine = null;
            StopAllCoroutines();
            StopAudio();
            if (dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var part in new[] { title, erased, body, closing })
                if (part != null) part.gameObject.SetActive(false);
            var callback = onComplete;
            onComplete = null;
            callback?.Invoke();
        }
    }
}
