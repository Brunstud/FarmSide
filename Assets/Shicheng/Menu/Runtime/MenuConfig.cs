using TMPro;
using UnityEngine;
using UnityEngine.Audio;

namespace FarmSide.Menu
{
    public enum MenuTitleMode { Initial, Revealed }
    public enum KuriMenuReaction { Idle, Happy, Disappointed, EndingCongratulations, Curious, Shy, Calm, Proud, Serious }
    public enum CreditsPreview { Off, InitialManual, RevealedManual, EndingA, EndingB }

    public sealed class MenuConfig : ScriptableObject
    {
        [Header("Scene References")]
        public GameObject kuriModel;
        public RuntimeAnimatorController kuriAnimator;
        public Material skybox;
        public TMP_FontAsset font;

        [Header("Settings and Credits")]
        public AudioMixer houseMixer;
        public TMP_FontAsset settingsHandFont;
        public CreditsConfig credits;
        [Tooltip("Starts this preview only in the Editor and Development builds.")]
        public CreditsPreview creditsPreview;

        [Header("Local Time Sky")]
        [Min(10f)] public float skySyncSeconds = 60f;
        public Color nightSkyTint = new(0.18f, 0.24f, 0.45f);
        public Color nightGroundTint = new(0.08f, 0.10f, 0.18f);
        [Tooltip("Used only in the Editor and Development builds.")]
        public MenuLocalSky.PreviewTime skyPreview;

        [Header("Layout (metres)")]
        public Vector3 boardPosition = new(-0.18f, 1.35f, 1.14f);
        public Vector2 boardSize = new(0.92f, 0.72f);
        [Min(0.015f)] public float frameWidth = 0.042f;
        [Min(0.01f)] public float boardDepth = 0.050f;
        [Min(0.01f)] public float frameDepth = 0.076f;
        public Vector2 buttonSize = new(0.53f, 0.10f);
        [Min(0.01f)] public float buttonDepth = 0.032f;
        [Min(0f)] public float buttonGap = 0.018f;
        public Vector3 kuriPosition = new(0.62f, 0f, 1.27f);
        public float kuriYawOffset;
        [Min(0.1f)] public float kuriScale = 1f;
        public Vector2 groundSize = new(5f, 5f);
        [Min(0.01f)] public float groundDepth = 0.18f;

        [Header("Courtyard")]
        [Min(30f)] public float meadowRadius = 95f;
        [Min(0f)] public float meadowRise = 5f;
        [Min(0.2f)] public float fenceHeight = 0.66f;
        [Range(0, 24)] public int borderPlants = 12;

        [Header("Farm Entry")]
        [Tooltip("Player feet/forward path in Shicheng_NPC. Leave blank to use StoryPoints/PlayerSpawns/Day1_PlayerSpawn.")]
        public string day1SpawnPath;
        [Min(0f)] public float eyeFadeOut = 1.2f;
        [Min(0f)] public float eyeFadeIn = 1.2f;
        [Min(1f)] public float eyeClosedTimeout = 35f;
        [Tooltip("Plays a standalone eye transition on entry in Editor and Development builds.")]
        public bool previewEyeOnStart;

        [Header("Colors")]
        public Color grass = new(0.39f, 0.54f, 0.25f);
        public Color wood = new(0.48f, 0.28f, 0.15f);
        public Color slate = new(0.075f, 0.19f, 0.15f);
        public Color chalk = new(1f, 0.94f, 0.80f);
        public Color buttonRest = new(0.19f, 0.32f, 0.24f);
        public Color buttonHover = new(0.31f, 0.46f, 0.30f);
        public Color buttonPressed = new(0.43f, 0.29f, 0.15f);

        [Header("Titles")]
        public MenuTitleMode defaultTitleMode = MenuTitleMode.Initial;
        public string initialTitle = "Sunshine Farm";
        public string initialSubtitle = "a cozy farm life sim";
        public string initialProjectLabel = "CS 417 Project";
        public string revealedTitle = "FarmSide";
        public string revealedSubtitle = "A Tribute to MiSide";

        [Header("M7 Farm Stand (metres, Menu_root space)")]
        [Tooltip("Farm Stand root. The crate arc is centred here, so keep it at the player spawn.")]
        public Vector3 standPosition = Vector3.zero;
        [Tooltip("Inner (front) and outer (back) radius of the curved counter.")]
        public Vector2 counterRadii = new(0.53f, 1.03f);
        [Range(30f, 80f)] public float counterHalfAngle = 56f;
        [Min(0.02f)] public float counterThickness = 0.05f;
        [Tooltip("Distance from the arc centre to the face of each crate sign.")]
        [Min(0.3f)] public float crateArcRadius = 0.55f;
        [Range(12f, 30f)] public float crateSlotDegrees = 21f;
        public Vector3 crateSize = new(0.20f, 0.12f, 0.16f);
        public Vector2 crateSignSize = new(0.20f, 0.11f);
        [Range(0f, 40f)] public float crateSignTilt = 20f;
        [Tooltip("x and z of the chalk signboard. Its height comes from the height fit.")]
        public Vector3 signboardPosition = new(-0.12f, 0f, 1.12f);
        public Vector2 signboardSize = new(1.00f, 0.74f);
        [Min(0.015f)] public float signboardFrame = 0.04f;
        [Tooltip("Kuri's spot as the shopkeeper, behind the right side of the counter.")]
        public Vector3 standKuriPosition = new(0.74f, 0f, 1.16f);
        public Vector3 signHoverOffset = new(0f, 0.012f, -0.004f);
        public Vector3 signPressedOffset = new(0f, -0.006f, 0.006f);
        public Color standWood = new(0.62f, 0.42f, 0.26f);
        public Color signWood = new(0.93f, 0.80f, 0.62f);
        public Color signWoodHover = new(1f, 0.90f, 0.70f);
        public Color signWoodPressed = new(0.70f, 0.55f, 0.38f);
        public Color signHighlight = new(1f, 0.66f, 0.24f);
        public Color signInk = new(0.24f, 0.13f, 0.06f);

        [Header("M7 Height Fit")]
        [Tooltip("Eye height the generated layout is authored for.")]
        [Min(0.5f)] public float fitDesignEyeHeight = 1.65f;
        public float fitCounterBelowEye = 0.45f;
        public Vector2 fitCounterRange = new(0.80f, 1.15f);
        public float fitSignAboveEye = 0.10f;
        [Tooltip("Minimum gap between the counter top and the bottom of the signboard.")]
        public float fitSignClearance = 0.30f;
        [Min(0f)] public float fitStableSeconds = 1f;
        [Min(0.005f)] public float fitStableTolerance = 0.03f;
        [Tooltip("Head heights outside this range are treated as untracked.")]
        public Vector2 fitTrackedEyeRange = new(0.9f, 2.3f);
        [Min(0.01f)] public float fitBlendSeconds = 0.5f;

        [Header("M7 Art (empty = procedural)")]
        [Tooltip("Static chalk SDF font. The builder creates one from PatrickHand when empty.")]
        public TMP_FontAsset chalkFont;
        public AudioClip buttonPressClip;
        [Tooltip("Replaces the counter body. Pivot at the counter-top surface above the arc centre.")]
        public GameObject counterPrefab;
        [Tooltip("Replaces each crate box. Pivot at the crate bottom centre, front facing -Z.")]
        public GameObject cratePrefab;
        [Tooltip("Replaces the teacup. Pivot at the cup bottom.")]
        public GameObject teacupPrefab;

        public MenuStandAdapter.Fit StandFit => new()
        {
            counterBelowEye = fitCounterBelowEye,
            counterMin = fitCounterRange.x,
            counterMax = fitCounterRange.y,
            signAboveEye = fitSignAboveEye,
            signClearance = fitSignClearance,
            signHalfHeight = signboardSize.y * 0.5f,
        };

        [Header("Input and Kuri")]
        [Min(0.05f)] public float pressFeedbackSeconds = 0.12f;
        [Min(0.05f)] public float clickDebounceSeconds = 0.32f;
        public KuriMenuReaction defaultReaction = KuriMenuReaction.Idle;
        [Range(0f, 1f)] public float idleSmile = 0.25f;
        [Min(0.01f)] public float expressionFade = 0.28f;
        [Range(0f, 1f)] public float welcomeSmile = 0.58f;
        [Range(0f, 1f)] public float congratulationsSmile = 0.9f;
        public AnimationClip standingIdle;
        public AnimationClip weightShiftIdle;
        public Vector2 shiftInterval = new(15f, 25f);
        [Min(0.01f)] public float animationFade = 0.45f;

        [System.Serializable]
        public sealed class Line
        {
            [TextArea] public string text;
            public AudioClip voice;
            public Line(string text) => this.text = text;
        }

        [System.Serializable]
        public sealed class HoverPerformance
        {
            public KuriMenuReaction reaction;
            [Range(0f, 1f)] public float strength;
            public Vector2 gazeOffset;
            public Line line;

            public HoverPerformance(KuriMenuReaction reaction, float strength, Vector2 gazeOffset, string text)
            {
                this.reaction = reaction;
                this.strength = strength;
                this.gazeOffset = gazeOffset;
                line = new Line(text);
            }
        }

        [System.Serializable]
        public sealed class ButtonPerformances
        {
            public HoverPerformance start, settings, credits, quit;

            public HoverPerformance For(MenuButton.Command command) => command switch
            {
                MenuButton.Command.Start => start,
                MenuButton.Command.Settings => settings,
                MenuButton.Command.Credits => credits,
                MenuButton.Command.Quit => quit,
                _ => null,
            };
        }

        [Header("Button Performances")]
        public ButtonPerformances initial = new()
        {
            start = new(KuriMenuReaction.Happy, 0.67f, new(0f, 0.05f), "Ready, Sunshine?"),
            settings = new(KuriMenuReaction.Curious, 0.38f, new(0.13f, -0.04f), "Take your time!"),
            credits = new(KuriMenuReaction.Shy, 0.9f, new(-0.24f, -0.10f), "We made this with love."),
            quit = new(KuriMenuReaction.Disappointed, 0.34f, new(0f, -0.15f), "Oh... leaving already?"),
        };
        public ButtonPerformances revealed = new()
        {
            start = new(KuriMenuReaction.Happy, 0.9f, new(0f, 0.08f), "Another day together?"),
            settings = new(KuriMenuReaction.Calm, 0.43f, new(0.07f, -0.03f), "Make yourself comfortable."),
            credits = new(KuriMenuReaction.Proud, 0.58f, new(-0.09f, 0.07f), "That was quite an adventure, wasn't it?"),
            quit = new(KuriMenuReaction.Serious, 0.32f, Vector2.zero, "Leaving again?"),
        };

        [Header("Dialogue")]
        [Min(0f)] public float welcomeDelay = 0.8f;
        [Min(0f)] public float hoverStability = 0.18f;
        [Min(0f)] public float hoverDialogueDelay = 2.2f;
        [Min(0f)] public float dialogueCooldown = 8f;
        [Tooltip("Above the counter and below the awning when Kuri stands behind the farm stand.")]
        [Min(0.25f)] public float subtitleHeight = 1.65f;
        [Min(0.1f)] public float subtitleRadius = 0.32f;
        [Min(0.2f)] public float subtitleReferenceDistance = 1.6f;
        [Min(1f)] public float subtitleMaxScale = 1.7f;
        [Min(0.0001f)] public float subtitleScale = 0.0015f;
        public Line initialWelcome = new("Welcome to FarmSide. I've been waiting for you so long.");
        public bool playRevealedWelcome;
        public Line revealedWelcome = new("Welcome back, Sunshine.");
        public Line[] endingAWelcome = DefaultEndingWelcome();
        internal Line[] EndingWelcomeLines => endingAWelcome != null && endingAWelcome.Length != 0 ? endingAWelcome : DefaultEndingWelcome();

        static Line[] DefaultEndingWelcome() => new Line[]
        {
            new("You made it, Sunshine!"),
            new("I'm so proud of you."),
            new("Welcome back."),
        };
    }
}
