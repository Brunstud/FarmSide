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
        [Tooltip("Player feet/forward path in Shicheng_NPC. Leave blank to use StoryPoints/PlayerSpawns/WakeSpawn (falls back to the legacy Day1_PlayerSpawn with a warning).")]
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
        [Tooltip("Revealed: FarmSide in warm yellow chalk, one row below the wiped-out initial title.")]
        public Color revealedTitleColor = new(1f, 0.878f, 0.541f);
        [Tooltip("Revealed FarmSide candy gradient: top (light) and bottom (deep) pink.")]
        public Color revealedGradientTop = new(1f, 0.604f, 0.816f);       // #FF9AD0
        public Color revealedGradientBottom = new(1f, 0.239f, 0.561f);    // #FF3D8F
        [Tooltip("Revealed title size relative to the initial title.")]
        [Min(1.3f)] public float revealedTitleScale = 1.32f;
        [Min(0.1f)] public float revealedSubtitleSize = 0.36f;
        [Tooltip("The wiped-out initial title left in place (pale grey; alpha = opacity).")]
        public Color erasedTitleColor = new(0.80f, 0.80f, 0.76f, 0.35f);

        [Header("M7 Farm Stand (metres, Menu_root space)")]
        [Tooltip("Farm Stand root. The crate arc is centred here, so keep it at the player spawn.")]
        public Vector3 standPosition = Vector3.zero;
        [Tooltip("Inner (front) and outer (back) radius of the curved counter.")]
        public Vector2 counterRadii = new(0.53f, 1.03f);
        [Range(30f, 80f)] public float counterHalfAngle = 60f;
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
        [Tooltip("Farm Life plank on the tomato basket (Revealed). Angle in degrees from straight ahead; the plank face sits on the crate arc.")]
        public float farmLifeAngle = -51.5f;
        public Vector2 farmLifeSignSize = new(0.16f, 0.10f);
        [Tooltip("Radius of the tomato basket's centre on the counter.")]
        [Min(0.55f)] public float basketRadius = 0.66f;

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

        [Header("M7 Meadow (metres)")]
        [Tooltip("Ground dip just outside the free-roam boundary, so the walkable courtyard ends naturally.")]
        [Min(0f)] public float boundaryDip = 0.15f;
        [Tooltip("How far the hilltop falls away to the valley floor.")]
        [Min(0f)] public float meadowDescent = 22f;
        [Min(0f)] public float meadowRolling = 3f;
        [Min(0f)] public float meadowFarHills = 28f;
        [Min(100f)] public float meadowHorizon = 420f;
        public Color meadowTint = new(0.86f, 0.95f, 0.78f);
        [Tooltip("Low-frequency meadow colour the ground fades to with distance, so mipmapped grass never averages to grey.")]
        public Color meadowFarColor = new(0.40f, 0.58f, 0.22f);
        [Tooltip("Distance (m) where the ground starts and finishes blending to the far colour.")]
        public Vector2 meadowFarBlend = new(12f, 80f);
        [Tooltip("Extra saturation at full distance, applied before fog.")]
        [Range(0f, 1f)] public float meadowFarSaturation = 0.35f;

        [Header("M7 Grass and Flowers")]
        [Tooltip("Instanced grass is drawn within this radius of the arc centre; the textured ground continues beyond.")]
        [Min(2f)] public float grassRadius = 12f;
        [Tooltip("Grass clumps per square metre at the edge of the field. The centre is denser.")]
        [Min(0f)] public float grassDensity = 5f;
        [Tooltip("Hard cap. Each clump is 18 triangles.")]
        [Range(0, 6000)] public int grassMaxClumps = 2200;
        public Vector2 grassHeight = new(0.22f, 0.38f);
        [Tooltip("Extra grass height around the free-roam boundary (1 = twice as tall).")]
        [Min(0f)] public float boundaryGrassBoost = 1.1f;
        [Range(0, 1500)] public int wildflowerCount = 360;
        public Color grassBase = new(0.20f, 0.36f, 0.14f);
        public Color grassTip = new(0.64f, 0.78f, 0.36f);
        public Vector2 windDirection = new(0.8f, 0.6f);
        [Range(0f, 0.5f)] public float windStrength = 0.12f;
        [Min(0f)] public float windSpeed = 1.3f;

        [Header("M7 Landmarks (polar: degrees from straight ahead, metres)")]
        public Vector2 treePlacement = new(-58f, 8.5f);
        [Tooltip("Clear of Kuri (about +22..+43 degrees from the spawn).")]
        public Vector2 windmillPlacement = new(53f, 70f);
        [Tooltip("Clear of the signboard and posts (about -30..+20 degrees) and the tree canopy, within a small head turn.")]
        public Vector2 manorPlacement = new(-42f, 165f);
        [Tooltip("Dirt road control points (x, z), from beside the stand towards the valley manor.")]
        public Vector2[] roadPoints =
        {
            new(1.35f, 1.0f), new(2.2f, 3.6f), new(2.6f, 8f), new(0.5f, 14f), new(-4f, 21f),
            new(-14f, 34f), new(-32f, 52f), new(-56f, 74f), new(-82f, 98f), new(-110f, 122f),
        };
        [Min(0.3f)] public float roadWidth = 1.3f;
        [Tooltip("Replaces the procedural tree. The swing stays and can be moved to a branch.")]
        public GameObject treePrefab;
        [Tooltip("Replaces the windmill tower. A child named \"Blades\" is spun instead of the procedural sails.")]
        public GameObject windmillPrefab;
        [Tooltip("Replaces the manor. Move the generated Window Glow onto a window.")]
        public GameObject manorPrefab;

        [Header("M7 Atmosphere")]
        [Tooltip("Exponential squared, like Main. Fog colour follows Main's SkyController gradient at device time.")]
        [Range(0f, 0.02f)] public float fogDensity = 0.0045f;
        [Tooltip("Fog follows the sky's own horizon colour, mixed towards these tints (warm green-blue by day, deep blue at night).")]
        public Color fogDayTint = new(0.70f, 0.82f, 0.76f);
        public Color fogNightTint = new(0.07f, 0.10f, 0.22f);
        [Tooltip("How much of the tint is mixed into the horizon colour: x by day, y at night.")]
        public Vector2 fogTintBlend = new(0.2f, 0.7f);
        [Tooltip("Flat ambient at full night. The day value is the scene's authored ambient.")]
        public Color nightAmbient = new(0.26f, 0.29f, 0.40f);
        [Range(0f, 1f)] public float nightThreshold = 0.35f;
        public Color windowGlow = new(1f, 0.74f, 0.38f);
        [Tooltip("Extra ambient for the menu Kuri only, scaled by night (no light source, VRM assets untouched).")]
        public Color kuriNightFill = new(0.42f, 0.40f, 0.40f);
        [Range(0, 200)] public int dandelionMax = 40;
        [Range(0, 200)] public int fireflyMax = 30;
        public AudioClip ambienceDay;
        public AudioClip ambienceNight;
        [Range(0f, 1f)] public float ambienceVolume = 0.55f;

        public MenuMeadowShape.Shape MeadowShape => new()
        {
            courtCentre = new Vector2(0f, 0.6f),
            courtHalf = groundSize * 0.5f,
            dip = boundaryDip,
            descent = meadowDescent,
            rolling = meadowRolling,
            farHills = meadowFarHills,
        };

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

        /// <summary>
        /// One Kuri line. P2: <see cref="id"/> (L_menu_*) names the declaration in menu.story (the single source of text, tone and
        /// voice file); <see cref="text"/> is only the fallback when menu.story is not available. voice empty = Resources/StoryAudio/&lt;id&gt;.
        /// </summary>
        [System.Serializable]
        public sealed class Line
        {
            [Tooltip("L_menu_* id of the line in menu.story. Filled by the config itself when empty.")]
            public string id;
            [TextArea] public string text;
            [Tooltip("Empty = Resources/StoryAudio/<id> (the generated voice). A clip here wins.")]
            public AudioClip voice;
            public Line(string text) => this.text = text;
            public Line(string id, string text) { this.id = id; this.text = text; }
        }

        [System.Serializable]
        public sealed class HoverPerformance
        {
            public KuriMenuReaction reaction;
            [Range(0f, 1f)] public float strength;
            public Vector2 gazeOffset;
            public Line line;

            public HoverPerformance(KuriMenuReaction reaction, float strength, Vector2 gazeOffset, string text, string id = null)
            {
                this.reaction = reaction;
                this.strength = strength;
                this.gazeOffset = gazeOffset;
                line = new Line(id, text);
            }

            /// <summary>False for an entry Unity created empty when loading an older asset.</summary>
            public bool IsSet => reaction != KuriMenuReaction.Idle || (line != null && !string.IsNullOrWhiteSpace(line.text));
        }

        [System.Serializable]
        public sealed class ButtonPerformances
        {
            public HoverPerformance start, settings, credits, quit;
            [Tooltip("Farm Life plank (normally only in Revealed). Leave empty for no reaction.")]
            public HoverPerformance farmLife;

            public HoverPerformance For(MenuButton.Command command) => command switch
            {
                MenuButton.Command.Start => start,
                MenuButton.Command.Settings => settings,
                MenuButton.Command.Credits => credits,
                MenuButton.Command.Quit => quit,
                MenuButton.Command.FarmLife => farmLife != null && farmLife.IsSet ? farmLife : null,
                _ => null,
            };
        }

        // P2: every line text below is only the FALLBACK. To change a line, edit Story/Data/Scripts/menu.story (same id, same text there).
        [Header("Button Performances")]
        public ButtonPerformances initial = new()
        {
            start = new(KuriMenuReaction.Happy, 0.67f, new(0f, 0.05f), "Ready, Sunshine?", MenuLineIds.HoverInitialStart),
            settings = new(KuriMenuReaction.Curious, 0.38f, new(0.13f, -0.04f), "Take your time!", MenuLineIds.HoverInitialSettings),
            credits = new(KuriMenuReaction.Shy, 0.9f, new(-0.24f, -0.10f), "We made this with love.", MenuLineIds.HoverInitialCredits),
            quit = new(KuriMenuReaction.Disappointed, 0.34f, new(0f, -0.15f), "Oh... leaving already?", MenuLineIds.HoverInitialQuit),
        };
        public ButtonPerformances revealed = new()
        {
            start = new(KuriMenuReaction.Happy, 0.9f, new(0f, 0.08f), "Another day together?", MenuLineIds.HoverRevealedStart),
            settings = new(KuriMenuReaction.Calm, 0.43f, new(0.07f, -0.03f), "Make yourself comfortable.", MenuLineIds.HoverRevealedSettings),
            credits = new(KuriMenuReaction.Proud, 0.58f, new(-0.09f, 0.07f), "That was quite an adventure, wasn't it?", MenuLineIds.HoverRevealedCredits),
            quit = new(KuriMenuReaction.Serious, 0.32f, Vector2.zero, "Leaving again?", MenuLineIds.HoverRevealedQuit),
            farmLife = new(KuriMenuReaction.Calm, 0.62f, new(0.04f, -0.02f), "[joy]The whole farm is yours! [shy]...Well, ours. [fun]Hehe~", MenuLineIds.HoverRevealedFarmLife),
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
        [Tooltip("P2: the Farm Life plank answers a hover after this many seconds (the other buttons use Hover Dialogue Delay).")]
        [Min(0f)] public float farmLifeHoverDelay = 0.6f;
        public Line initialWelcome = new(MenuLineIds.WelcomeInitial, "Welcome to FarmSide. I've been waiting for you so long.");
        public bool playRevealedWelcome;
        public Line revealedWelcome = new(MenuLineIds.WelcomeRevealed, "Welcome back, Sunshine.");
        public Line[] endingAWelcome = DefaultEndingWelcome();
        internal Line[] EndingWelcomeLines => endingAWelcome != null && endingAWelcome.Length != 0 ? endingAWelcome : DefaultEndingWelcome();

        static Line[] DefaultEndingWelcome() => new Line[]
        {
            // M14 (the right-hand wave is played by the presenter) / M15
            new(MenuLineIds.M14, "[joy]You made it, Sunshine! I'm so proud of you."),   // tone: real delighted relief, brighter than the ordinary welcome. 中文：你做到了，Sunshine！我真为你骄傲。
            new(MenuLineIds.M15, "[shy]Welcome back."),                                 // tone: soft, intimate, small warm smile. 中文：欢迎回来。
        };

        // ---- S6 / V0.2 menu lines (V02_Plot_TTS.md 3-01). Candidates, not approved; no voice yet. Tags carry the expression. ----
        [Header("V0.2 Menu lines (M01-M13)")]
        [Tooltip("Off: hovering a button still changes her face and gaze but she stays silent; the lines below are driven by clicks and by the first touch of Quit. The Farm Life plank keeps its hover line.")]
        public bool speakHoverLines;
        [Tooltip("Title mode Initial (first time): M01 (with the right-hand wave) M02 M03. Empty (the default, keeps the opening foreshadowing) = the single Initial Welcome above. M01-M03 candidates: see CandidateFirstWelcome().")]
        public Line[] firstWelcome = new Line[0];
        [Tooltip("M04: Start / Restart is clicked (right-hand wave), then the eyes close and Day 1 begins.")]
        public Line farewell = new(MenuLineIds.M04, "[joy]Ready? Then let's make a lovely day of it!");   // tone: light upward energy on Ready, a short happy exhale. 中文：准备好了吗？那我们一起度过美好的一天吧！
        [Tooltip("M05: the first Settings click after entering the menu (both title modes). FOV is an existing setting.")]
        public Line settingsHint = new(MenuLineIds.M05, "[fun]Oh, the settings? If you're playing in VR, try turning the FOV up a little. It can feel much nicer that way~");   // tone: casual personal tip, brisk, a tiny smile at the end. 中文：噢，要调整设置吗？如果你用的是VR，可以试着把FOV调高一点。体验可能会舒服很多哦～
        [Tooltip("M06: first Credits click, not cleared yet (no new animation, expression only).")]
        public Line[] creditsFirst = DefaultCreditsFirst();
        [Tooltip("M07 + M08: first Credits click after clearing the game (title mode Revealed).")]
        public Line[] creditsCleared = DefaultCreditsCleared();
        [Tooltip("M09 M10 M11: the first touch of Quit, not cleared yet. Quit itself is never blocked.")]
        public Line[] quitFirst = DefaultQuitFirst();
        [Tooltip("M12 M13: the first touch of Quit after clearing the game (she may call her Sunshine here).")]
        public Line[] quitCleared = DefaultQuitCleared();

        [Tooltip("P2: Kuri announces the new Farm Life sign once per save, after the first Ending A credits (Revealed only).")]
        public Line farmLifeUnlockHint = new(MenuLineIds.FarmLifeUnlock, "[joy]Oh, and one more thing, Sunshine! I've saved a little something for you — [fun]Farm Life! A little peace and quiet. You've earned it~");   // tone: bright, playful, pleasantly excited, a light smile at the end; she cares that the player is tired. 中文：噢，对了，还有一件事，Sunshine！我给你留了一份小礼物——Farm Life！终于可以安安静静地休息一下啦。这可是你应得的哦~

        // ---- P2 Menu music (Initial = first time, Revealed = after Ending A was cleared once, forever) ----
        [Header("V0.3 Menu music (P2)")]
        [Tooltip("Menu song while Ending A was never cleared. FarmSide > Tools > Build > Menu > Assign Menu Music fills it (MusicMenu-MakenCat).")]
        public AudioClip menuMusicInitial;
        [Tooltip("Menu song from the first cleared Ending A on, every time the Menu opens. The SAME clip as Main's ending_a cue (米塔の小曲).")]
        public AudioClip menuMusicRevealed;
        [Range(0f, 1f)] public float menuMusicVolume = 0.5f;
        [Min(0f)] public float menuMusicFade = 1.5f;

        internal Line[] FirstWelcomeLines => firstWelcome != null && firstWelcome.Length != 0 ? firstWelcome : null;
        internal Line[] CreditsFirstLines => creditsFirst != null && creditsFirst.Length != 0 ? creditsFirst : DefaultCreditsFirst();
        internal Line[] CreditsClearedLines => creditsCleared != null && creditsCleared.Length != 0 ? creditsCleared : DefaultCreditsCleared();
        internal Line[] QuitFirstLines => quitFirst != null && quitFirst.Length != 0 ? quitFirst : DefaultQuitFirst();
        internal Line[] QuitClearedLines => quitCleared != null && quitCleared.Length != 0 ? quitCleared : DefaultQuitCleared();

        /// <summary>Every V0.2 line, so the builder adds lip sync as soon as any of them gets a voice.</summary>
        public System.Collections.Generic.IEnumerable<Line> ScriptedLines()
        {
            var all = new System.Collections.Generic.List<Line>();
            foreach (var group in new[] { firstWelcome, creditsFirst, creditsCleared, quitFirst, quitCleared })
                if (group != null) all.AddRange(group);
            all.Add(farewell);
            all.Add(settingsHint);
            all.Add(farmLifeUnlockHint);
            return all;
        }

        void OnEnable() => EnsureIds();

        /// <summary>P2: fills the empty line ids by slot (assets saved before P2 have none). Never overwrites an id.</summary>
        public void EnsureIds()
        {
            SetId(initialWelcome, MenuLineIds.WelcomeInitial);
            SetId(revealedWelcome, MenuLineIds.WelcomeRevealed);
            SetId(farewell, MenuLineIds.M04);
            SetId(settingsHint, MenuLineIds.M05);
            SetId(farmLifeUnlockHint, MenuLineIds.FarmLifeUnlock);
            SetIds(firstWelcome, MenuLineIds.FirstWelcome);
            SetIds(creditsFirst, MenuLineIds.CreditsFirst);
            SetIds(creditsCleared, MenuLineIds.CreditsCleared);
            SetIds(quitFirst, MenuLineIds.QuitFirst);
            SetIds(quitCleared, MenuLineIds.QuitCleared);
            SetIds(endingAWelcome, MenuLineIds.EndingWelcome);
            SetHover(initial?.start, MenuLineIds.HoverInitialStart);
            SetHover(initial?.settings, MenuLineIds.HoverInitialSettings);
            SetHover(initial?.credits, MenuLineIds.HoverInitialCredits);
            SetHover(initial?.quit, MenuLineIds.HoverInitialQuit);
            SetHover(revealed?.start, MenuLineIds.HoverRevealedStart);
            SetHover(revealed?.settings, MenuLineIds.HoverRevealedSettings);
            SetHover(revealed?.credits, MenuLineIds.HoverRevealedCredits);
            SetHover(revealed?.quit, MenuLineIds.HoverRevealedQuit);
            SetHover(revealed?.farmLife, MenuLineIds.HoverRevealedFarmLife);
        }

        static void SetId(Line line, string id) { if (line != null && string.IsNullOrEmpty(line.id)) line.id = id; }
        static void SetHover(HoverPerformance performance, string id) { if (performance != null) SetId(performance.line, id); }
        static void SetIds(Line[] lines, string[] ids)
        {
            if (lines == null) return;
            for (int i = 0; i < lines.Length && i < ids.Length; i++) SetId(lines[i], ids[i]);
        }

        /// <summary>Every line of the Menu (welcomes, M01-M15, hovers, the Farm Life hint), for the voice tools and the lip-sync check.</summary>
        public System.Collections.Generic.List<Line> AllLines()
        {
            EnsureIds();
            var all = new System.Collections.Generic.List<Line> { initialWelcome, revealedWelcome };
            if (endingAWelcome != null) all.AddRange(endingAWelcome);
            all.AddRange(ScriptedLines());
            foreach (var set in new[] { initial, revealed })
                if (set != null)
                    foreach (var performance in new[] { set.start, set.settings, set.credits, set.quit, set.farmLife })
                        if (performance != null && performance.line != null) all.Add(performance.line);
            all.RemoveAll(line => line == null);
            return all;
        }

        /// <summary>M01-M03 candidates (not used by default: the author kept the "Welcome to FarmSide" opening). Copy into firstWelcome to try them.</summary>
        internal static Line[] CandidateFirstWelcome() => new Line[]
        {
            new(MenuLineIds.M01, "[joy]Oh! Hello there! Welcome to Sunshine Farm!"),   // M01 tone: bright, genuinely pleased, buoyant start, gentle landing on the farm name; right-hand wave, a slight lean. 中文：噢！你好呀！欢迎来到阳光庄园！
            new(MenuLineIds.M02, "[joy]These tomatoes and carrots are fresh from the field. And the milk and wool are from our animals!"),   // M02 tone: proud of ordinary farm work, playful lift on milk and wool, no sales pitch. 中文：这些番茄和胡萝卜刚从田里收来。牛奶和羊毛也是我们养的小动物带来的哦！
            new(MenuLineIds.M03, "[shy]There's so much to do inside. I've been looking forward to sharing it with you."),   // M03 tone: sincere anticipation, softer on the second sentence, inviting never needy. 中文：庄园里有好多事情可以做。我一直很期待和你一起体验。
        };

        // P2: the default texts below are the fallback copy of Story/Data/Scripts/menu.story. To change a line, edit menu.story, not this file.
        static Line[] DefaultCreditsFirst() => new Line[]
        {
            new(MenuLineIds.M06, "[shy]These are the people who helped me build this little farm. I couldn't have done it without them."),   // M06 tone: quiet pride and gratitude, stress helped and without them. 中文：这些是帮我一起建造这座小农场的人。没有他们，我可做不到。
        };

        static Line[] DefaultCreditsCleared() => new Line[]
        {
            new(MenuLineIds.M07, "[neutral]These were the first people to visit our farm. I caught every single one of them."),   // M07 tone: first sentence fond; second flat, precise, matter-of-fact, not sinister. 中文：这些是最早来到我们庄园的人。我把他们一个不落地全抓住了。
            new(MenuLineIds.M08, "[fun]...Hehe. I'm kidding! I didn't scare you, did I?"),   // M08 tone: a small natural giggle, teasing warmth returns quickly, not villainous. 中文：……嘿嘿。开玩笑的啦！我没吓到你吧？
        };

        static Line[] DefaultQuitFirst() => new Line[]
        {
            new(MenuLineIds.M09, "[neutral]Oh... leaving already?"),   // M09 tone: brightness drops at once, a short breath, low and unforced, not angry. 中文：噢……这么快就要走了吗？
            new(MenuLineIds.M10, "[sad]I was hoping we'd have a little more time."),   // M10 tone: tender disappointment, no crying, no guilt-trip. 中文：我还想着，我们能再多待一会儿呢。
            new(MenuLineIds.M11, "[shy]It's alright. I'll be right here."),   // M11 tone: quiet recovery, a faint smile, tiny weight on here, no ominous reverb. 中文：没关系。我就在这里。
        };

        static Line[] DefaultQuitCleared() => new Line[]
        {
            new(MenuLineIds.M12, "[neutral]Going so soon, Sunshine?"),   // M12 tone: familiar, a small disappointed dip, no accusation. 中文：这么快就要走了吗，Sunshine？
            new(MenuLineIds.M13, "[shy]Then... I'll see you again."),    // M13 tone: a small sincere promise rather than a threat, slow but not creepy. 中文：那……我们下次再见。
        };
    }
}
