using UnityEngine;

namespace KuriSubtitle
{
    /// <summary>
    /// The player's inner voice (心声): a world-space <see cref="SubtitlePlayer"/> that appears 1.4 m in front of the
    /// player's view and 0.15 m lower. While a line is on screen it FOLLOWS the view softly (lag-follow, comfortable in VR)
    /// and is pulled closer (smaller, same apparent size) when a wall / prop is in the way, so it never sits inside geometry.
    /// Pale blue (#BFD8FF, speaker id <see cref="SpeakerId"/>). One shared instance is created on demand.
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

        [Header("Follow the view / keep out of walls")]
        [Tooltip("The line drifts after the head while it is on screen (off = it stays where it appeared).")]
        public bool follow = true;
        [Tooltip("Seconds the line takes to catch up with the view (larger = lazier, gentler in VR).")]
        [Min(0.01f)] public float followSmoothTime = 0.25f;
        [Tooltip("Pull the line closer when something solid is between the eyes and it.")]
        public bool avoidWalls = true;
        [Tooltip("Layers that count as solid (triggers never do; the player's own colliders are skipped).")]
        public LayerMask occlusionMask = ~0;
        [Tooltip("Never closer than this (metres), even in a corner.")]
        [Min(0.1f)] public float minDistance = 0.45f;
        [Tooltip("Gap kept in front of the wall (metres).")]
        [Min(0f)] public float wallMargin = 0.1f;
        [Tooltip("Half the width of the caption at the default distance (metres): the side rays check the line's ends, not only its middle.")]
        [Min(0f)] public float edgeHalfWidth = 0.55f;
        [Tooltip("Height of the caption above its base at the default distance (metres): a ray checks its top.")]
        [Min(0f)] public float captionHeight = 0.3f;

        static PlayerVoiceSubtitle instance;
        SubtitlePlayer player;
        int lastHandle, currentHandle;
        Transform viewRef;
        float requestedDistance;
        Vector3 moveVelocity;
        readonly RaycastHit[] hits = new RaycastHit[16];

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
            viewRef = view;
            requestedDistance = d;
            moveVelocity = Vector3.zero;
            ComputePose(out var position, out var rotation, out var scale);
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * scale;
            player.Show(text, SpeakerId, null);
            player.FinishCurrent();   // types out, holds, then falls
            currentHandle = ++lastHandle;
            return currentHandle;
        }

        void LateUpdate()
        {
            if (viewRef == null || player == null || !player.HasCurrent) return;
            if (!follow && !avoidWalls) return;
            ComputePose(out var target, out var targetRotation, out var targetScale);
            float dt = Time.unscaledDeltaTime;   // also while the game is paused
            if (!follow)
            {
                // fixed spot: only slide it in front of a wall that appeared (walked into) so it is never buried
                var head = viewRef.position;
                if ((transform.position - head).sqrMagnitude > (target - head).sqrMagnitude)
                {
                    transform.position = target;
                    transform.localScale = Vector3.one * targetScale;
                }
                return;
            }
            // lag-follow; pulled in fast when a wall is closer than where the line is, drifting out slowly
            bool closer = (target - viewRef.position).sqrMagnitude < (transform.position - viewRef.position).sqrMagnitude;
            float smooth = closer ? Mathf.Min(0.06f, followSmoothTime) : followSmoothTime;
            transform.position = Vector3.SmoothDamp(transform.position, target, ref moveVelocity, smooth, Mathf.Infinity, dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 1f - Mathf.Exp(-8f * dt));
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * targetScale, 1f - Mathf.Exp(-10f * dt));
        }

        /// <summary>Where the line should be now: in front of the view, pulled in front of any wall between.</summary>
        void ComputePose(out Vector3 position, out Quaternion rotation, out float scale)
        {
            var head = viewRef.position;
            Vector3 forward = viewRef.forward, right = viewRef.right, up = viewRef.up;
            float baseDistance = Mathf.Max(0.1f, distance);
            float requestedRatio = requestedDistance / baseDistance;
            float d = requestedDistance;

            if (avoidWalls)
            {
                // rays to the middle, both ends and the top of the caption; the nearest block decides how far it may sit
                Vector3 baseCentre = head + forward * requestedDistance + up * (heightOffset * requestedRatio);
                float edge = edgeHalfWidth * requestedRatio, top = captionHeight * requestedRatio;
                float fraction = Mathf.Min(
                    Fraction(head, baseCentre),
                    Fraction(head, baseCentre - right * edge),
                    Fraction(head, baseCentre + right * edge),
                    Fraction(head, baseCentre + up * top));
                if (fraction < 1f) d = Mathf.Max(minDistance, requestedDistance * fraction - wallMargin);
                d = Mathf.Min(d, requestedDistance);
            }

            float ratio = d / baseDistance;   // smaller and lower as it comes closer: the same apparent size
            position = head + forward * d + up * (heightOffset * ratio);
            Vector3 look = Vector3.ProjectOnPlane(forward, Vector3.up);
            rotation = look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward, Vector3.up) : viewRef.rotation;   // upright text
            scale = scaleAtDistance * ratio;
        }

        /// <summary>1 = the way from the head to the target is clear, else the share of it that is free.</summary>
        float Fraction(Vector3 head, Vector3 target)
        {
            Vector3 to = target - head;
            float length = to.magnitude;
            if (length < 0.01f) return 1f;
            int count = Physics.RaycastNonAlloc(head, to / length, hits, length, occlusionMask, QueryTriggerInteraction.Ignore);
            float nearest = length;
            var self = viewRef.root;
            for (int i = 0; i < count; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(self) || c.transform.IsChildOf(transform)) continue;   // the player's own body / this caption
                if (hits[i].distance < nearest) nearest = hits[i].distance;
            }
            return nearest / length;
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
            viewRef = null;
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
