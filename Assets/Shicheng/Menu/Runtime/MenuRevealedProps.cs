using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FarmSide.Menu
{
    // Set dressing that changes once the menu is Revealed (after Ending A). The old "Sunshine Farm"
    // stays where it was as a pale, smeared chalk ghost; FarmSide is written larger in warm yellow
    // chalk one row below, with the tribute line under it. A second teacup waits on the counter and
    // the nursery-rhyme doodles gain a flower by the cat and a chalk circle around the sheep.
    // Driven by MenuController.SetTitleMode.
    public sealed class MenuRevealedProps : MonoBehaviour
    {
        [Serializable]
        public struct TextLayout
        {
            public Vector3 position;
            public float size;
            public Color color;
            public Vector2 box;
            [Tooltip("Optional: font and material for this layout (null = leave the text as it is).")]
            public TMP_FontAsset font;
            public Material material;
            [Tooltip("Vertical gradient over the glyphs (top to bottom). The text colour is then ignored by TMP.")]
            public bool gradient;
            public Color gradientTop, gradientBottom;
            [Tooltip("Candy-sticker jitter: every letter gets a small rotation and height offset.")]
            public bool candy;

            public bool IsSet => size > 0f;
        }

        [SerializeField] MenuConfig config;
        [Tooltip("Shown only in Revealed mode.")]
        [SerializeField] GameObject[] revealedOnly = Array.Empty<GameObject>();
        [Tooltip("Shown only in Initial mode.")]
        [SerializeField] GameObject[] initialOnly = Array.Empty<GameObject>();
        [Tooltip("The wiped-out initial title left in the title row.")]
        [SerializeField] TMP_Text erasedTitle;
        [SerializeField] TMP_Text title, subtitle;
        [SerializeField] TextLayout initialTitle, revealedTitle, initialSubtitle, revealedSubtitle;

        public MenuTitleMode Mode { get; private set; }

        public void Configure(MenuConfig settings, GameObject[] revealed, GameObject[] initial, TMP_Text erased)
        {
            config = settings;
            revealedOnly = revealed;
            initialOnly = initial;
            erasedTitle = erased;
        }

        public void ConfigureTitles(TMP_Text heading, TMP_Text subheading, TextLayout headingInitial, TextLayout headingRevealed,
            TextLayout subheadingInitial, TextLayout subheadingRevealed)
        {
            title = heading;
            subtitle = subheading;
            initialTitle = headingInitial;
            revealedTitle = headingRevealed;
            initialSubtitle = subheadingInitial;
            revealedSubtitle = subheadingRevealed;
        }

        public TextLayout InitialTitle => initialTitle;
        public TextLayout RevealedTitle => revealedTitle;
        public TextLayout InitialSubtitle => initialSubtitle;
        public TextLayout RevealedSubtitle => revealedSubtitle;

        public IEnumerable<GameObject> Targets
        {
            get
            {
                foreach (var item in revealedOnly) if (item != null) yield return item;
                foreach (var item in initialOnly) if (item != null) yield return item;
            }
        }

        /// <summary>Everything Apply changes, for editor Undo.</summary>
        public IEnumerable<UnityEngine.Object> RecordTargets
        {
            get
            {
                foreach (var item in Targets) yield return item;
                foreach (var text in new[] { title, subtitle, erasedTitle })
                {
                    if (text == null) continue;
                    yield return text;
                    yield return text.rectTransform;
                }
            }
        }

        /// <summary>True when the titles sit in their Initial layout (the state the scene should be saved in).</summary>
        public bool ShowsInitialLayout =>
            title == null || !initialTitle.IsSet || (title.rectTransform.localPosition - initialTitle.position).sqrMagnitude < 1e-6f;

        public void Apply(MenuTitleMode mode)
        {
            Mode = mode;
            bool revealed = mode == MenuTitleMode.Revealed;
            foreach (var item in revealedOnly)
                if (item != null && item.activeSelf != revealed) item.SetActive(revealed);
            foreach (var item in initialOnly)
                if (item != null && item.activeSelf == revealed) item.SetActive(!revealed);
            if (erasedTitle != null && config != null && erasedTitle.text != config.initialTitle) erasedTitle.text = config.initialTitle;
            Layout(title, revealed ? revealedTitle : initialTitle);
            Layout(subtitle, revealed ? revealedSubtitle : initialSubtitle);
            // The jittered title is rich text built from the plain config string; MenuController keeps writing the plain one.
            if (title != null && config != null && revealed && revealedTitle.IsSet && revealedTitle.candy)
                title.text = MenuTitleStyle.Candy(config.revealedTitle);
            else if (title != null && config != null && !revealed && title.text != null && title.text.Contains("<rotate="))
                title.text = config.initialTitle;
        }

        static void Layout(TMP_Text text, TextLayout layout)
        {
            if (text == null || !layout.IsSet) return;
            var rect = text.rectTransform;
            rect.localPosition = layout.position;
            rect.sizeDelta = layout.box;
            text.fontSizeMax = layout.size;
            text.fontSizeMin = layout.size * 0.55f;
            text.fontSize = layout.size;
            text.color = layout.color;
            // Font first (it resets the material), then the material, then the gradient.
            if (layout.font != null && text.font != layout.font) text.font = layout.font;
            if (layout.material != null && text.fontSharedMaterial != layout.material) text.fontSharedMaterial = layout.material;
            text.enableVertexGradient = layout.gradient;
            if (layout.gradient)
                text.colorGradient = new VertexGradient(layout.gradientTop, layout.gradientTop, layout.gradientBottom, layout.gradientBottom);
        }
    }
}
