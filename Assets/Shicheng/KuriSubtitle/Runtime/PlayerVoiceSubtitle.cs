using UnityEngine;

namespace KuriSubtitle
{
    /// <summary>
    /// The player's inner voice (心声): a world-space <see cref="SubtitlePlayer"/> that appears 1.4 m in front of the
    /// player's view and 0.15 m lower, then stays where it appeared (it does not follow the head). Pale blue
    /// (#BFD8FF, speaker id <see cref="SpeakerId"/>). One shared instance is created on demand.
    ///
    /// Story: the "think" command (NpcActor). Finale: <see cref="Speak(string, Transform, float?)"/> takes the same
    /// inputs as EntryGate's own inner-voice caption (view + optional shorter distance), so the gate can switch to it
    /// later by calling <c>PlayerVoiceSubtitle.Instance.Configure(...)</c> once and then <c>Speak(line, view, distance)</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerVoiceSubtitle : MonoBehaviour
    {
        public const string SpeakerId = "player_voice";
        public static readonly Color DefaultColor = new Color32(0xBF, 0xD8, 0xFF, 0xFF);

        [Tooltip("English / Chinese styles; empty = SubtitlePlayer defaults. NpcActor copies the NPC subtitle styles on first use.")]
        public SubtitleStyle styleEn;
        public SubtitleFontSet fontSet;
        public Color color = DefaultColor;
        [Tooltip("Metres in front of the eyes.")]
        [Min(0.1f)] public float distance = 1.4f;
        [Tooltip("Metres along the view's up axis (negative = lower).")]
        public float heightOffset = -0.15f;
        [Tooltip("World scale of the canvas at the default distance (canvas pixels -> metres).")]
        public float scaleAtDistance = 0.0015f;

        static PlayerVoiceSubtitle instance;
        SubtitlePlayer player;
        int lastHandle, currentHandle;

        /// <summary>The shared instance (created in the active scene and kept across scene loads).</summary>
        public static PlayerVoiceSubtitle Instance
        {
            get
            {
                if (instance != null) return instance;
                instance = FindAnyObjectByType<PlayerVoiceSubtitle>();
                if (instance != null) return instance;
                var go = new GameObject("Player Voice Subtitle");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<PlayerVoiceSubtitle>();
                return instance;
            }
        }

        public static bool Exists => instance != null;

        /// <summary>Set styles once (null arguments keep the current values).</summary>
        public void Configure(SubtitleStyle english, SubtitleFontSet fonts, Color? tint = null)
        {
            if (english != null) styleEn = english;
            if (fonts != null) fontSet = fonts;
            if (tint.HasValue) color = tint.Value;
            if (player != null) Apply();
        }

        /// <summary>
        /// Finale adapter: the same values as FinaleConfig's "Inner voice" block (innerVoiceDistance,
        /// innerVoiceHeightOffset) plus EntryGate's English-only captions. Not called by anything yet.
        /// </summary>
        public void ConfigureLayout(float distanceMetres, float heightOffsetMetres, bool forceEnglish = false)
        {
            distance = Mathf.Max(0.1f, distanceMetres);
            heightOffset = heightOffsetMetres;
            this.forceEnglish = forceEnglish;
            if (player != null) Apply();
        }

        bool forceEnglish;

        /// <summary>Show a line in front of Camera.main. Returns a handle for <see cref="IsShowing"/> (0 = nothing shown).</summary>
        public int Speak(string text) => Speak(text, Camera.main != null ? Camera.main.transform : null, null);

        /// <summary>
        /// Show a line in front of view. distanceOverride (metres) pulls it closer, e.g. in front of a door; the height
        /// offset and scale shrink with it, like EntryGate's caption.
        /// </summary>
        public int Speak(string text, Transform view, float? distanceOverride)
        {
            if (view == null || string.IsNullOrWhiteSpace(text)) return 0;
            EnsurePlayer();
            float d = Mathf.Max(0.05f, distanceOverride ?? distance);
            float ratio = d / Mathf.Max(0.1f, distance);
            transform.SetPositionAndRotation(view.position + view.forward * d + view.up * (heightOffset * ratio), view.rotation);
            transform.localScale = Vector3.one * (scaleAtDistance * ratio);
            player.Show(text, SpeakerId, null);
            player.FinishCurrent();   // types out, holds, then falls
            currentHandle = ++lastHandle;
            return currentHandle;
        }

        /// <summary>True while the line with this handle is still typing or holding (not yet falling).</summary>
        public bool IsShowing(int handle) => handle != 0 && handle == currentHandle && player != null && player.HasCurrent;

        /// <summary>Q3: any inner-voice line is on screen (typing or holding); her sky caption steps aside.</summary>
        public bool Showing => player != null && player.HasCurrent;

        /// <summary>Drop the current line at once.</summary>
        public void Hide()
        {
            if (player != null) player.FinishCurrent(true);
            currentHandle = 0;
        }

        void EnsurePlayer()
        {
            if (player != null) return;
            var go = new GameObject("Captions", typeof(RectTransform), typeof(Canvas), typeof(SubtitlePlayer));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(800f, 400f);
            player = go.GetComponent<SubtitlePlayer>();
            Apply();
        }

        void Apply()
        {
            player.ConfigureEnglish(styleEn, fontSet);
            player.SpeakerTintOverride = color;
            player.ForcedLanguage = forceEnglish ? SubtitleLanguage.En : (SubtitleLanguage?)null;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
