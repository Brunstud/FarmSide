using System;
using System.Text;
using TMPro;
using UnityEngine;

namespace FarmSide.Menu
{
    public enum CreditsMode { Manual, EndingA, EndingB }

    public sealed class CreditsPlayer : MonoBehaviour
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

        string BuildText(bool revealed)
        {
            var content = new StringBuilder();
            content.Append("<size=128%><b>").Append(revealed ? config.revealedTitle : config.initialTitle).AppendLine("</b></size>");
            if (revealed) content.AppendLine(config.tribute);
            content.AppendLine(config.course).AppendLine(config.project);
            foreach (var section in config.sections)
            {
                if (section == null || section.entries == null) continue;
                content.AppendLine().Append("<b>").Append(section.title).AppendLine("</b>");
                foreach (var entry in section.entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
                    content.AppendLine().Append("<b>").Append(entry.name).AppendLine("</b>");
                    if (!string.IsNullOrWhiteSpace(entry.contribution)) content.AppendLine(entry.contribution);
                    if (!string.IsNullOrWhiteSpace(entry.description)) content.AppendLine(entry.description);
                }
            }
            return content.ToString().TrimEnd();
        }
    }
}
