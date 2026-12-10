using System;
using System.Text;
using TMPro;
using UnityEngine;

namespace FarmSide.Menu
{
    public enum CreditsMode { Manual, EndingA, EndingB }

    /// <summary>Session E: anything FinaleController may skip with the menu button (the board player, the Ending B rig).</summary>
    public interface ISkippableCredits
    {
        bool IsPlaying { get; }
        bool TrySkip();
    }

    /// <summary>Session E: rich-text wrappers for the credits text; the defaults are the board's original output.</summary>
    public sealed class CreditsTextStyle
    {
        public string titleOpen = "<size=128%><b>", titleClose = "</b></size>";
        public string sectionOpen = "<b>", sectionClose = "</b>";
        public string nameOpen = "<b>", nameClose = "</b>";
        public string compactOpen = "<size=78%>", compactClose = "</size>";
        public static readonly CreditsTextStyle Board = new CreditsTextStyle();
    }

    public sealed class CreditsPlayer : MonoBehaviour, ISkippableCredits
    {
        [SerializeField] CreditsConfig config;
        [SerializeField] RectTransform viewport;
        [SerializeField] TextMeshProUGUI text;

        Action onComplete;
        string initialText, revealedText;
        float timeLeft, travel, position;
        bool ending;

        public CreditsMode Mode { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool IsPaused { get; private set; }
        public bool CanSkip => Mode switch
        {
            CreditsMode.EndingA => config.allowEndingASkip,
            CreditsMode.EndingB => config.allowEndingBSkip,
            _ => true,
        };

        public void Configure(CreditsConfig settings, RectTransform clipRect, TextMeshProUGUI content)
        {
            config = settings;
            viewport = clipRect;
            text = content;
        }

        public bool PlayCredits(CreditsMode mode, Action completed = null, bool revealed = false)
        {
            if (IsPlaying || !isActiveAndEnabled || config == null || viewport == null || text == null) return false;

            bool showRevealed = mode != CreditsMode.Manual || revealed;
            text.text = showRevealed ? (revealedText ??= BuildText(true)) : (initialText ??= BuildText(false));
            float width = Mathf.Max(1f, viewport.rect.width - 16f);
            float height = Mathf.Ceil(text.GetPreferredValues(text.text, width, Mathf.Infinity).y) + 8f;
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            travel = Mathf.Max(0f, height - viewport.rect.height);
            SetPosition(0f);

            Mode = mode;
            onComplete = completed;
            timeLeft = config.openingHold;
            ending = false;
            IsPaused = false;
            IsPlaying = true;
            return true;
        }

        public void TogglePause()
        {
            if (IsPlaying) IsPaused = !IsPaused;
        }

        public bool TrySkip()
        {
            if (!IsPlaying || !CanSkip) return false;
            Finish();
            return true;
        }

        public void StopCredits()
        {
            onComplete = null;
            IsPlaying = false;
            IsPaused = false;
        }

        void OnDisable() => StopCredits();

        void Update()
        {
            if (!IsPlaying || IsPaused) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (timeLeft > 0f)
            {
                timeLeft -= dt;
                return;
            }

            if (ending)
            {
                Finish();
                return;
            }

            SetPosition(Mathf.MoveTowards(position, travel, Mathf.Max(1f, config.scrollSpeed) * dt));
            if (position >= travel)
            {
                ending = true;
                timeLeft = config.endingHold;
            }
        }

        void SetPosition(float value)
        {
            position = value;
            text.rectTransform.anchoredPosition = new Vector2(0f, position);
        }

        void Finish()
        {
            var callback = onComplete;
            StopCredits();
            callback?.Invoke();
        }

        /// <summary>Session E: the content this player shows (the Ending B rig reads the same asset).</summary>
        public CreditsConfig Config => config;
        /// <summary>Session E: the board's font size, so the Ending B rig can keep "scrollSpeed" in lines per second.</summary>
        public float ReferenceFontSize => text != null && text.fontSize > 0f ? text.fontSize : 33f;

        string BuildText(bool revealed) => BuildText(config, revealed, CreditsTextStyle.Board);

        /// <summary>The credits text (same content for every presentation; only the rich-text wrappers differ).</summary>
        public static string BuildText(CreditsConfig config, bool revealed, CreditsTextStyle style)
        {
            style ??= CreditsTextStyle.Board;
            var content = new StringBuilder();
            content.Append(style.titleOpen).Append(revealed ? config.revealedTitle : config.initialTitle).AppendLine(style.titleClose);
            if (revealed) content.AppendLine(config.tribute);
            if (!string.IsNullOrWhiteSpace(config.course)) content.AppendLine(config.course);
            if (!string.IsNullOrWhiteSpace(config.project)) content.AppendLine(config.project);
            foreach (var section in config.sections)
            {
                if (section == null || section.entries == null) continue;
                if (!string.IsNullOrWhiteSpace(section.title))
                    content.AppendLine().Append(style.sectionOpen).Append(section.title).AppendLine(style.sectionClose);
                else content.AppendLine();
                foreach (var entry in section.entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
                    if (section.compact)
                    {
                        // one small line, no blank line: "name \u2014 contribution" (description is not shown here)
                        content.Append(style.compactOpen).Append(entry.name);
                        if (!string.IsNullOrWhiteSpace(entry.contribution)) content.Append(" \u2014 ").Append(entry.contribution);
                        content.AppendLine(style.compactClose);
                        continue;
                    }
                    content.AppendLine().Append(style.nameOpen).Append(entry.name).AppendLine(style.nameClose);
                    if (!string.IsNullOrWhiteSpace(entry.contribution)) content.AppendLine(entry.contribution);
                    if (!string.IsNullOrWhiteSpace(entry.description)) content.AppendLine(entry.description);
                }
            }
            return content.ToString().TrimEnd();
        }
    }
}
